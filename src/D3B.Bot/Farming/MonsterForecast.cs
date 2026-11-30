using System.Collections.Immutable;

namespace D3B.Bot.Farming;

/// <summary>What fighting a monster brings over the fights a forecast counts: each drop, and their worth (D598).</summary>
/// <param name="MonsterId">The monster.</param>
/// <param name="Fights">The fights counted.</param>
/// <param name="Drops">Its drops, the most worth first, those without a price last.</param>
public sealed record MonsterForecast(int MonsterId, int Fights, ImmutableArray<DropForecast> Drops)
{
    /// <summary>Gets what the fights' drops are worth, those without a price counted as nothing.</summary>
    public double Value => Drops.Sum(drop => drop.Value ?? 0);

    /// <summary>Gets how many of its drops that may come have no price known.</summary>
    public int Unpriced => Drops.Count(drop => drop.UnitPrice is null && drop.Chance > 0);

    /// <summary>Gets what the fights bring an hour, given how long a fight lasts.</summary>
    /// <param name="fight">How long a fight lasts on average.</param>
    /// <returns>The kamas an hour, or <see langword="null"/> for no duration.</returns>
    public double? PerHour(TimeSpan fight)
    {
        return fight > TimeSpan.Zero && Fights > 0 ? Value / (Fights * fight.TotalHours) : null;
    }

    /// <inheritdoc/>
    public bool Equals(MonsterForecast? other)
    {
        return other is not null && MonsterId == other.MonsterId && Fights == other.Fights && Drops.SequenceEqual(other.Drops);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(MonsterId, Fights, Drops.Length);
    }
}
