using System.Text.Json.Nodes;
using D3B.Bot.Characters;
using D3B.Bot.Fighting;
using D3B.App.ViewModels.Market;
using D3B.Studio.Assets;

namespace D3B.App.ViewModels.Farming;

/// <summary>The sub-areas a character's fighting profile hunts in, when its settings name them (D611).</summary>
/// <remarks>
/// A profile of the fighting activity whose place is chosen names its sub-areas, or an area whose sub-areas are all
/// hunted; one whose place is a zone of the project names the zone's sub-areas and its maps'. The automatic place is
/// chosen again at each tour, and a profile of another behavior names none: their zones are not known ahead.
/// </remarks>
internal static class ProfileZones
{
    /// <summary>Reads a character's hunting grounds.</summary>
    /// <param name="sources">What the host gives.</param>
    /// <param name="character">The character.</param>
    /// <param name="subAreas">The sub-areas, when known.</param>
    /// <returns>The key of the text saying why they are not known, or <see langword="null"/> when they are.</returns>
    public static string? Of(ProfitSources sources, CharacterKey character, out IReadOnlySet<int> subAreas)
    {
        ArgumentNullException.ThrowIfNull(sources);

        subAreas = new HashSet<int>();

        if (sources.Accounts?.Find(character)?.Profile is not { } id || sources.Assets?.Find<ProfileAsset>(id) is not { } profile)
            return "FarmingZonesNoProfile";

        if (profile.Behavior != FightingModule.ActivityId)
            return "FarmingZonesNotFighting";

        var place = Text(profile.Values.GetValueOrDefault("Place")) ?? nameof(FightPlace.Automatic);
        var found = new HashSet<int>();

        if (place == nameof(FightPlace.Chosen))
        {
            found.UnionWith(Numbers(profile.Values.GetValueOrDefault("SubAreas")));

            if (found.Count == 0 && Number(profile.Values.GetValueOrDefault("Area")) is { } area && sources.World is { } world)
            {
                foreach (var subArea in world.Atlas.SubAreas.Span)
                {
                    if (subArea.AreaId == area)
                        found.Add(subArea.Id);
                }
            }
        }
        else if (place == nameof(FightPlace.Zone) && Text(profile.Values.GetValueOrDefault("Zone")) is { } zoneId && sources.Assets.Find<ZoneAsset>(zoneId) is { } zone)
        {
            found.UnionWith(zone.SubAreas);

            foreach (var map in zone.Maps)
            {
                if (sources.World?.Atlas.TryGetPosition(map, out var position) == true)
                    found.Add(position.SubAreaId);
            }
        }
        else
        {
            return "FarmingZonesAutomatic";
        }

        if (found.Count == 0)
            return "FarmingZonesNone";

        subAreas = found;

        return null;
    }

    private static string? Text(JsonNode? node)
    {
        return node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
    }

    private static int? Number(JsonNode? node)
    {
        return node is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;
    }

    private static IEnumerable<int> Numbers(JsonNode? node)
    {
        return node is JsonArray array ? array.Select(Number).OfType<int>() : [];
    }
}
