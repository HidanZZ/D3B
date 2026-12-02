using System.Collections.Immutable;
using D3B.Bot.Market;

namespace D3B.Bot.Smithmagic;

/// <summary>An equipment item's listing read against its natural lines: each object's roll, exos and overmages, the cheapest object with a stat and the cheapest base to add it to (D605).</summary>
/// <remarks>
/// <para>
/// A line's value is the sum of the object's effects that change its characteristic, a malus's taken away. An exo is a
/// characteristic a smith adds (<see cref="ExoTarget"/>) above 0 on an item whose natural lines lack it or give it no more
/// than 0, a malus; an overmage is a natural line above both its maximum and 0, so that a malus made smaller is none.
/// </para>
/// <para>
/// An object's roll is the mean, over the natural lines that roll, of where its value lies between the line's minimum and
/// maximum, each kept within 0 and 1: a malus at its least is at its maximum. An item whose lines do not roll is at 1.
/// </para>
/// </remarks>
public sealed class ExoListing
{
    private readonly ImmutableArray<ExoObject> _objects;
    private readonly ImmutableArray<ExoStat> _stats;

    private ExoListing(int itemId, DateTimeOffset seenAt, ImmutableArray<ExoObject> objects)
    {
        ItemId = itemId;
        SeenAt = seenAt;
        _objects = objects;
        _stats = [.. objects.SelectMany(read => read.Stats).Distinct().OrderBy(stat => stat.IsExo ? 0 : 1).ThenBy(stat => stat.Characteristic)];
    }

    /// <summary>Gets the item.</summary>
    public int ItemId { get; }

    /// <summary>Gets when the marketplace listed its objects.</summary>
    public DateTimeOffset SeenAt { get; }

    /// <summary>Gets the objects, read, in the listing's order.</summary>
    public IReadOnlyList<ExoObject> Objects => _objects;

    /// <summary>Gets the exos and overmages the listing's objects have, each once, the exos first.</summary>
    public IReadOnlyList<ExoStat> Stats => _stats;

    /// <summary>Reads a listing against its item's natural lines.</summary>
    /// <param name="listing">The listing.</param>
    /// <param name="ranges">The item's natural lines, a malus below 0.</param>
    /// <param name="effects">The characteristic each effect changes and which way; an effect left out changes none.</param>
    /// <returns>The listing, read.</returns>
    public static ExoListing Read(ItemListing listing, IReadOnlyList<NaturalRange> ranges, IReadOnlyDictionary<int, SignedCharacteristic> effects)
    {
        ArgumentNullException.ThrowIfNull(listing);
        ArgumentNullException.ThrowIfNull(ranges);
        ArgumentNullException.ThrowIfNull(effects);

        var objects = ImmutableArray.CreateBuilder<ExoObject>(listing.Objects.Length);

        foreach (var listed in listing.Objects)
        {
            var values = ValuesOf(listed, effects);

            objects.Add(new ExoObject(listed, RollOf(values, ranges), StatsOf(values, ranges)));
        }

        return new ExoListing(listing.ItemId, listing.SeenAt, objects.MoveToImmutable());
    }

    /// <summary>Gets whether a smith can add a characteristic to an item as an exo: an exo's own the item lacks, or has only as a malus.</summary>
    /// <param name="ranges">The item's natural lines.</param>
    /// <param name="characteristic">The characteristic.</param>
    /// <returns>Whether it is an exo of the item.</returns>
    public static bool CanExo(IReadOnlyList<NaturalRange> ranges, int characteristic)
    {
        ArgumentNullException.ThrowIfNull(ranges);

        return Enum.IsDefined((ExoTarget)characteristic) && !ranges.Any(range => range.CharacteristicId == characteristic && TopOf(range) > 0);
    }

    /// <summary>Gets a line's most: its maximum, or its one value; a malus's least.</summary>
    /// <param name="range">The line.</param>
    /// <returns>The most it rolls.</returns>
    public static int TopOf(NaturalRange range)
    {
        return Math.Max(range.Minimum, range.Maximum);
    }

    /// <summary>Gets the cheapest object with a stat, whatever its roll.</summary>
    /// <param name="stat">The exo or overmage.</param>
    /// <returns>The object, or <see langword="null"/> when none has it.</returns>
    public ExoObject? Cheapest(ExoStat stat)
    {
        return Cheapest(read => read.Stats.Contains(stat));
    }

    /// <summary>Gets the cheapest base to add a stat to: an object of no exo, without the stat, rolled at least as asked.</summary>
    /// <param name="stat">The exo or overmage to add.</param>
    /// <param name="minimumRoll">The least roll, from 0 to 1.</param>
    /// <returns>The object, or <see langword="null"/> when none is.</returns>
    /// <remarks>An overmage of another line is let be: the smith's runes may well take it away, and it costs no more than the base's price.</remarks>
    public ExoObject? Base(ExoStat stat, double minimumRoll)
    {
        return Cheapest(read => !read.HasExo && !read.Stats.Contains(stat) && read.Roll >= minimumRoll);
    }

    private static Dictionary<int, int> ValuesOf(ListedObject listed, IReadOnlyDictionary<int, SignedCharacteristic> effects)
    {
        var values = new Dictionary<int, int>();

        foreach (var effect in listed.Effects)
        {
            if (effects.TryGetValue(effect.EffectId, out var changed))
                values[changed.Characteristic] = values.GetValueOrDefault(changed.Characteristic) + (changed.Sign * effect.Value);
        }

        return values;
    }

    private static double RollOf(Dictionary<int, int> values, IReadOnlyList<NaturalRange> ranges)
    {
        var sum = 0d;
        var count = 0;

        foreach (var range in ranges)
        {
            var top = TopOf(range);
            var bottom = Math.Min(range.Minimum, range.Maximum);

            if (top <= bottom)
                continue;

            sum += Math.Clamp((values.GetValueOrDefault(range.CharacteristicId) - bottom) / (double)(top - bottom), 0, 1);
            count++;
        }

        return count > 0 ? sum / count : 1;
    }

    private static ImmutableArray<ExoStat> StatsOf(Dictionary<int, int> values, IReadOnlyList<NaturalRange> ranges)
    {
        var stats = ImmutableArray.CreateBuilder<ExoStat>();

        foreach (var (characteristic, value) in values.OrderBy(pair => pair.Key))
        {
            if (value <= 0)
                continue;

            if (CanExo(ranges, characteristic))
                stats.Add(new ExoStat(characteristic, true));
            else if (ranges.FirstOrDefault(range => range.CharacteristicId == characteristic) is { CharacteristicId: > 0 } range && value > Math.Max(TopOf(range), 0))
                stats.Add(new ExoStat(characteristic, false));
        }

        return stats.ToImmutable();
    }

    private ExoObject? Cheapest(Func<ExoObject, bool> kept)
    {
        ExoObject? cheapest = null;

        foreach (var read in _objects)
        {
            if (kept(read) && (cheapest is null || read.Price < cheapest.Price))
                cheapest = read;
        }

        return cheapest;
    }
}
