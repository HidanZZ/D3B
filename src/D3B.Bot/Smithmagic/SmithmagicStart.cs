namespace D3B.Bot.Smithmagic;

/// <summary>The item a run started from a saved setup forges, which it takes to the nearest workshop for it first (D621).</summary>
/// <param name="ItemId">The item, by its identifier in the client's table: the setup's.</param>
/// <param name="ItemUid">The item's own id in the bags: the one the run puts in the workshop.</param>
public sealed record SmithmagicStart(int ItemId, int ItemUid);
