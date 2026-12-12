using System.Collections.Immutable;

namespace D3B.Engine.Brisage;

/// <summary>What breaking an item brings: each line's runes, the whole without focus, and the best of that and every focus.</summary>
/// <param name="Lines">The lines, in the item's order.</param>
/// <param name="TotalWithoutFocus">What every line's runes are worth without focus.</param>
/// <param name="BestRevenue">The most of the total without focus and each focus.</param>
/// <param name="BestFocus">The line whose focus brings the most, or <see langword="null"/> when breaking without focus does.</param>
public sealed record BrisageRevenue(ImmutableArray<BrisageLine> Lines, long TotalWithoutFocus, long BestRevenue, BrisageLine? BestFocus);
