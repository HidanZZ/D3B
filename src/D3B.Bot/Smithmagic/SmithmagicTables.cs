using System.Collections.Frozen;
using System.Collections.Immutable;
using D3B.Data;
using D3B.Data.Items;

namespace D3B.Bot.Smithmagic;

/// <summary>What smithmagic reads of the pack: the ordinary runes, the characteristic each effect changes, and an item's natural lines (D590).</summary>
/// <remarks>
/// A rune's bonus is its first effect raising a characteristic, its weight that bonus times the effect's power rate, as the
/// earlier tool read them from DofusDB. The tool's one override, the hunting rune's, is no longer needed: its effect raises
/// no characteristic in the client's table, so the catalog leaves it out.
/// </remarks>
public sealed class SmithmagicTables
{
    /// <summary>Gets the ordinary runes.</summary>
    public ImmutableArray<RuneDefinition> Catalog { get; }

    /// <summary>Gets the characteristic each effect the client knows changes, 0 for one that changes none.</summary>
    public FrozenDictionary<int, int> EffectCharacteristics { get; }

    /// <summary>Gets the runes' items, every rune the client has, ordinary or not.</summary>
    public FrozenSet<int> Runes { get; }

    /// <summary>Initializes a new instance of the <see cref="SmithmagicTables"/> class.</summary>
    /// <param name="tables">The pack's tables.</param>
    /// <exception cref="ArgumentException">The pack's ordinary runes do not form families of up to three tiers of their own bonus and whole hundredths of weight.</exception>
    public SmithmagicTables(GameTables tables)
    {
        ArgumentNullException.ThrowIfNull(tables);

        var effects = tables.Effects;
        var raw = new List<RawRune>();
        var runes = new HashSet<int>();

        foreach (var item in tables.Items.Items.Span)
        {
            if (item.TypeId != RuneCatalog.RuneTypeId)
                continue;

            runes.Add(item.Id);

            foreach (var possible in tables.ItemEffects.EffectsOf(item.Id))
            {
                if (!effects.TryGetEffect(possible.EffectId, out var effect) || effect.Characteristic <= 0)
                    continue;

                // The power rate is a float of the client's table: read through decimal, so that 0.2 weighs 0.2 and not 0.200000003.
                var weight = possible.DiceNum * (decimal)effect.PowerRate;

                raw.Add(new RawRune(item.Id, item.TypeId, effect.Characteristic, possible.DiceNum, (double)weight, possible.EffectId));

                break;
            }
        }

        Catalog = RuneCatalog.BuildOrdinary(raw);
        Runes = runes.ToFrozenSet();

        var characteristics = new Dictionary<int, int>();

        foreach (var effect in effects.Effects.Span)
            characteristics[effect.Id] = effect.Characteristic;

        EffectCharacteristics = characteristics.ToFrozenDictionary();
    }

    /// <summary>Gets an item's natural lines: each characteristic its possible effects give, once, in its order, a malus below 0.</summary>
    /// <param name="tables">The pack's tables.</param>
    /// <param name="itemId">The item.</param>
    /// <returns>Its lines; none for an item the pack gives no effect.</returns>
    public static IReadOnlyList<NaturalRange> RangesOf(GameTables tables, int itemId)
    {
        ArgumentNullException.ThrowIfNull(tables);

        var ranges = new List<NaturalRange>();

        foreach (var possible in tables.ItemEffects.EffectsOf(itemId))
            Add(ranges, tables, possible);

        return ranges;
    }

    private static void Add(List<NaturalRange> ranges, GameTables tables, ItemEffect possible)
    {
        if (!tables.Effects.TryGetEffect(possible.EffectId, out var effect) || effect.Characteristic <= 0 || ranges.Exists(range => range.CharacteristicId == effect.Characteristic))
            return;

        ranges.Add(effect.Operator is '-'
            ? new NaturalRange(effect.Characteristic, -possible.Most, -possible.Least)
            : new NaturalRange(effect.Characteristic, possible.Least, possible.Most));
    }
}
