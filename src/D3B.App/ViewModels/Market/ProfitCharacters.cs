using D3B.App.Localization;
using D3B.Bot.Characters;

namespace D3B.App.ViewModels.Market;

/// <summary>Lists the characters the craft and farming pages may read, online first (D611).</summary>
internal static class ProfitCharacters
{
    /// <summary>The characteristic of prospecting, as the client numbers it.</summary>
    public const int Prospecting = 48;

    /// <summary>Lists the characters.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="sources">What the host gives.</param>
    /// <param name="select">Chooses one on the page.</param>
    /// <returns>The characters online by name, then the others by name.</returns>
    public static IReadOnlyList<ProfitCharacterViewModel> Of(Localizer localizer, ProfitSources sources, Action<ProfitCharacterViewModel> select)
    {
        ArgumentNullException.ThrowIfNull(sources);

        var online = (sources.Bots?.All ?? []).Where(bot => bot.State.Name.Length > 0).ToList();
        var keys = online.Select(bot => bot.Key).ToHashSet();
        var list = online
            .OrderBy(bot => bot.State.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(bot => new ProfitCharacterViewModel(bot.Key, bot.State.Name, DetailOf(localizer, bot.State.Level, true), bot.State.Level, ProspectingOf(bot.State), true, select))
            .ToList();

        foreach (var known in (sources.Accounts?.Characters ?? []).Where(known => !keys.Contains(known.Key)).OrderBy(known => known.Name, StringComparer.CurrentCultureIgnoreCase))
            list.Add(new ProfitCharacterViewModel(known.Key, known.Name, DetailOf(localizer, known.Level, false), known.Level, null, false, select));

        return list;
    }

    private static int? ProspectingOf(CharacterState state)
    {
        return state.Characteristics.TryGetValue(Prospecting, out var value) && value > 0 ? value : null;
    }

    private static string DetailOf(Localizer localizer, int? level, bool online)
    {
        var said = level is { } known ? localizer.Format("ProfitLevel", known) : "";

        return online ? said : string.Join(" · ", new[] { said, localizer["Disconnected"] }.Where(part => part.Length > 0));
    }
}
