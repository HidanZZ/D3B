namespace D3B.Bot.Smithmagic;

/// <summary>A restock's trip as it goes: where it stands and, while buying, the rune and its lots (D594).</summary>
/// <param name="Phase">Where it stands.</param>
/// <param name="Rune">The rune bought, while buying.</param>
/// <param name="Lot">The lot bought now, from 1.</param>
/// <param name="Lots">How many lots of the rune it means to buy.</param>
public sealed record SmithmagicRestocking(RestockPhase Phase, int? Rune = null, int Lot = 0, int Lots = 0);
