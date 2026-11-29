namespace D3B.Bot.Smithmagic;

/// <summary>The item in the smithmagic workshop, and its magic pool (D590).</summary>
/// <param name="Item">The item.</param>
/// <param name="Reliquat">The magic pool, in weight, as the server sends it.</param>
public sealed record ForgeTarget(ForgeItem Item, double Reliquat);
