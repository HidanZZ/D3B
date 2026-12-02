using System.Collections.Immutable;

namespace D3B.Bot.Market;

/// <summary>An item's sales on a server's marketplaces, as its history last gave them: by hour over the last day, by day over the last month (D600).</summary>
/// <remarks>
/// Measured on the owner's capture of 2026-11-29: a period without sales is left out, so that the day held 21 hours; each
/// period is an hour or a calendar day of UTC, its time that of its last sale, and the month's 30 days end with today's,
/// whose quantity is the sum of today's hours so far. The averages divide by the days the series covers up to
/// <see cref="SeenAt"/>, today's counted as the part of it gone by, so that today's sales so far do not lower them.
/// </remarks>
/// <param name="ItemId">The item.</param>
/// <param name="SeenAt">When the marketplace gave it.</param>
/// <param name="Hours">The sales by hour, the oldest first.</param>
/// <param name="Days">The sales by day, the oldest first.</param>
public sealed record ItemHistory(int ItemId, DateTimeOffset SeenAt, ImmutableArray<MarketSale> Hours, ImmutableArray<MarketSale> Days)
{
    /// <summary>The days of the longer average, the month the history gives.</summary>
    public const int Month = 30;

    /// <summary>The days of the shorter average.</summary>
    public const int Week = 7;

    // A window that starts at midnight is never shorter than an hour, so that the first sales of a day do not count as a day's.
    private static readonly TimeSpan _shortestWindow = TimeSpan.FromHours(1);

    /// <summary>Gets how many were sold over the 24 hours before <see cref="SeenAt"/>.</summary>
    public long SoldLastDay => Hours.Where(sale => sale.Time > SeenAt.AddDays(-1)).Sum(sale => (long)sale.Quantity);

    /// <summary>Gets how many sold over the last days.</summary>
    /// <param name="days">The days: today and the days before it, as UTC counts them.</param>
    /// <returns>The quantity; 0 when none sold.</returns>
    public long Sold(int days)
    {
        var (start, _) = Window(days);

        return Days.Where(sale => sale.Time >= start).Sum(sale => (long)sale.Quantity);
    }

    /// <summary>Gets how many sell a day, averaged over the last days.</summary>
    /// <param name="days">The days: today and the days before it, as UTC counts them.</param>
    /// <returns>The average a day; 0 when none sold.</returns>
    public double SoldPerDay(int days)
    {
        return Sold(days) / Window(days).Length.TotalDays;
    }

    /// <summary>Gets the average price of one over the last days, each day weighed by how many sold.</summary>
    /// <param name="days">The days: today and the days before it, as UTC counts them.</param>
    /// <returns>The price, in kamas, or <see langword="null"/> when none sold.</returns>
    public double? AveragePrice(int days)
    {
        var (start, _) = Window(days);
        var sales = Days.Where(sale => sale.Time >= start && sale.Quantity > 0).ToList();
        var sold = sales.Sum(sale => (double)sale.Quantity);

        return sold > 0 ? sales.Sum(sale => (double)sale.AveragePrice * sale.Quantity) / sold : null;
    }

    /// <summary>Gets how many days the marketplace takes to sell a count of the item, at the rate it sold over the month.</summary>
    /// <param name="count">How many to sell.</param>
    /// <returns>The days; 0 for none to sell, <see cref="double.PositiveInfinity"/> when none sold over the month.</returns>
    public double DaysToSell(double count)
    {
        if (count <= 0)
            return 0;

        var perDay = SoldPerDay(Month);

        return perDay > 0 ? count / perDay : double.PositiveInfinity;
    }

    /// <inheritdoc/>
    public bool Equals(ItemHistory? other)
    {
        return other is not null && ItemId == other.ItemId && SeenAt == other.SeenAt && Hours.SequenceEqual(other.Hours) && Days.SequenceEqual(other.Days);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(ItemId, SeenAt, Hours.Length, Days.Length);
    }

    // From today's midnight, UTC, back days - 1 days, to SeenAt.
    private (DateTimeOffset Start, TimeSpan Length) Window(int days)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);

        var seen = SeenAt.ToUniversalTime();
        var start = new DateTimeOffset(seen.Date, TimeSpan.Zero).AddDays(1 - days);
        var length = seen - start;

        return (start, length < _shortestWindow ? _shortestWindow : length);
    }
}
