using System.Collections.Frozen;
using D3B.Bot.Characters;
using D3B.Bot.Movement;
using D3B.Bot.Runtime;
using D3B.Data;
using D3B.Data.Packs;
using D3B.Engine.World;

namespace D3B.Bot.Market;

/// <summary>Every kind of marketplace: where the pack's hints place each, the element the server names it by, and the item types it sells (D624, D626).</summary>
/// <remarks>
/// <para>
/// Measured on client 3.7.14.18: the hints of category 2 (« Hôtels de vente ») draw seven kinds, each its own picture, and
/// the client's interactives name each its own element: resources 226 and 313, equipment 227 and 314, consumables 228 and
/// 315, runes 220 and 318, creatures 218 and 319, souls 217 and 320, cosmetics 229 and 381.
/// </para>
/// <para>
/// The client holds no table of the types each sells: the server names them as the marketplace opens. The owner's captures of
/// 2026-11-29 and 2026-11-30 opened four kinds, whose lists are kept here as they came: the runes' 8 types, the resources' 68,
/// the equipment's 31 and the consumables' 38. An item of a type none of them lists is sold by no marketplace D3B knows of:
/// the three kinds never opened are not guessed, since a guess sent a trip to a marketplace that sells nothing it asked (D626).
/// </para>
/// <para>
/// A hint stands on the map in front of its marketplace, not always on the map that holds it: in Astrub the cosmetics' hint
/// stands on map 191105028, whose information names no marketplace, and doors lead from it into two insides. The trip looks
/// on the hint's map, then one door away (D626).
/// </para>
/// </remarks>
public static class Marketplaces
{
    /// <summary>The hints' category of the marketplaces.</summary>
    public const int HintCategory = 2;

    /// <summary>The skill that opens a marketplace to buy from, measured on the runes' and taken for every kind's.</summary>
    public const int SkillId = 355;

    private static readonly FrozenDictionary<MarketplaceKind, (int HintGfx, int InteractiveId)> _places = new Dictionary<MarketplaceKind, (int, int)>
    {
        [MarketplaceKind.Resources] = (226, 313),
        [MarketplaceKind.Equipment] = (227, 314),
        [MarketplaceKind.Consumables] = (228, 315),
        [MarketplaceKind.Runes] = (RuneMarketplaces.HintGfx, RuneMarketplaces.InteractiveId),
        [MarketplaceKind.Creatures] = (218, 319),
        [MarketplaceKind.Souls] = (217, 320),
        [MarketplaceKind.Cosmetics] = (229, 381),
    }.ToFrozenDictionary();

    // As the marketplaces opened, in the owner's captures.
    private static readonly FrozenSet<int> _runes = [26, 78, 189, 211, 233, 258, 335, 336];

    private static readonly FrozenSet<int> _resources =
    [
        15, 34, 35, 36, 38, 39, 40, 41, 46, 47, 48, 50, 51, 53, 54, 55, 56, 57, 58, 59, 60, 63, 65, 66, 68, 70, 71, 84, 87, 95, 96, 98,
        103, 104, 105, 106, 107, 108, 109, 110, 111, 119, 152, 153, 158, 159, 160, 161, 162, 163, 164, 174, 175, 178, 179, 182, 183,
        185, 195, 219, 228, 229, 231, 232, 238, 241, 262, 266,
    ];

    private static readonly FrozenSet<int> _equipment = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 16, 17, 19, 21, 22, 23, 82, 114, 151, 169, 217, 240, 271, 273, 274, 275, 276, 277, 279, 280];

    private static readonly FrozenSet<int> _consumables =
    [
        12, 13, 25, 33, 37, 42, 43, 49, 69, 74, 75, 76, 79, 86, 89, 94, 100, 112, 165, 166, 172, 173, 176, 184, 188, 200, 214, 216, 218,
        223, 226, 236, 261, 291, 293, 302, 303, 310,
    ];

    /// <summary>Gets the hints' picture of a kind of marketplace.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The picture.</returns>
    public static int HintGfxOf(MarketplaceKind kind)
    {
        return _places[kind].HintGfx;
    }

    /// <summary>Gets the interactive the server names a kind of marketplace by.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The interactive.</returns>
    public static int InteractiveIdOf(MarketplaceKind kind)
    {
        return _places[kind].InteractiveId;
    }

    /// <summary>Gets the kind of marketplace that sells an item type, as the marketplaces opened listed them.</summary>
    /// <param name="typeId">The item type.</param>
    /// <returns>The kind, or <see langword="null"/> when no marketplace D3B saw open lists the type.</returns>
    public static MarketplaceKind? KindOf(int typeId)
    {
        if (_runes.Contains(typeId))
            return MarketplaceKind.Runes;

        if (_resources.Contains(typeId))
            return MarketplaceKind.Resources;

        if (_equipment.Contains(typeId))
            return MarketplaceKind.Equipment;

        return _consumables.Contains(typeId) ? MarketplaceKind.Consumables : null;
    }

    /// <summary>Gets the kind of marketplace that sells an item, as the pack types it.</summary>
    /// <param name="tables">The pack's tables.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="typeId">The item's type, when the pack holds the item.</param>
    /// <returns>The kind, or <see langword="null"/> when the pack lacks the item or no marketplace D3B saw open lists its type.</returns>
    public static MarketplaceKind? KindOf(GameTables tables, int itemId, out int typeId)
    {
        ArgumentNullException.ThrowIfNull(tables);

        typeId = 0;

        if (!tables.Items.TryGetItem(itemId, out var item))
            return null;

        typeId = item.TypeId;

        return KindOf(item.TypeId);
    }

    /// <summary>Gets the maps the pack's hints place a kind of marketplace on.</summary>
    /// <param name="tables">The pack's tables.</param>
    /// <param name="kind">The kind.</param>
    /// <returns>The maps, none when the pack holds no hints.</returns>
    public static IReadOnlySet<long> Maps(GameTables tables, MarketplaceKind kind)
    {
        ArgumentNullException.ThrowIfNull(tables);

        var gfx = HintGfxOf(kind);

        try
        {
            return tables.Hints.Hints.ToArray().Where(hint => hint.CategoryId == HintCategory && hint.Gfx == gfx).Select(hint => hint.MapId).ToHashSet();
        }
        catch (Exception exception) when (exception is KeyNotFoundException or PackFormatException)
        {
            return new HashSet<long>();
        }
    }

    /// <summary>Finds a kind of marketplace on the character's map, as the map's information names its elements.</summary>
    /// <param name="state">The character's state.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="elementId">The marketplace's element, when found.</param>
    /// <returns>Whether the map holds one that opens to buy from now.</returns>
    public static bool TryFind(CharacterState state, MarketplaceKind kind, out int elementId)
    {
        ArgumentNullException.ThrowIfNull(state);

        var interactive = InteractiveIdOf(kind);
        var element = state.Elements.Values.FirstOrDefault(element => element.InteractiveId == interactive && element.TryGetEnabled(SkillId, out _));

        elementId = element?.ElementId ?? 0;

        return element is not null;
    }

    /// <summary>Finds a kind of marketplace from its hint, within a behavior: on the map the character stands on first, then on the hint's map and in each inside a door of it leads into, waiting at each for the map's information for the bot's answer delay (D626).</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="hint">The map of the hint that places it.</param>
    /// <param name="travelling">Told before each journey.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>The marketplace's element on the map the character stands on, or <see langword="null"/> when none was found.</returns>
    internal static async Task<int?> FindAsync(BotContext context, MarketplaceKind kind, long hint, Action travelling, CancellationToken cancellationToken)
    {
        var here = context.State.MapId;
        var places = WorldInsides.Of(context.World.Graph, context.World.Atlas, hint).Prepend(hint).OrderBy(map => map == here ? 0 : 1);

        foreach (var map in places)
        {
            if (context.State.MapId != map)
            {
                travelling();

                if (await context.TravelAsync(new HashSet<long> { map }, null, false, cancellationToken).ConfigureAwait(false) is not TravelOutcome.Arrived)
                    continue;
            }

            if (await context.WaitUntilAsync(state => TryFind(state, kind, out _), context.Delays.Answer, cancellationToken).ConfigureAwait(false)
                && TryFind(context.State, kind, out var element))
                return element;
        }

        return null;
    }
}
