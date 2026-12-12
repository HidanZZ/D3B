namespace D3B.Engine.Brisage;

/// <summary>An item's line as breaking reads it: its characteristic, its roll's bounds, its rune, and whether it is an exo.</summary>
/// <param name="CharacteristicId">The characteristic.</param>
/// <param name="From">The roll's first bound, below 0 for a malus.</param>
/// <param name="To">The roll's other bound, 0 when the line rolls one value, its first.</param>
/// <param name="Rune">The rune it gives.</param>
/// <param name="IsExo">Whether the line is not one of the item's own: its runes count without focus only.</param>
public sealed record BrisageEffect(int CharacteristicId, int From, int To, BrisageRune Rune, bool IsExo = false);
