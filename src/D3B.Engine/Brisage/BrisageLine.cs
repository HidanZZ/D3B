namespace D3B.Engine.Brisage;

/// <summary>A line's runes and their worth, without focus and with a focus on its characteristic.</summary>
/// <param name="Effect">The line.</param>
/// <param name="Jet">The roll read.</param>
/// <param name="Factor">The line's factor: 3 × jet × weight × level ÷ (200 × value) + 1.</param>
/// <param name="RunePrice">The rune's price.</param>
/// <param name="WithoutFocusQuantity">The runes it gives without focus.</param>
/// <param name="WithoutFocusRevenue">What they are worth, rounded to the kama.</param>
/// <param name="FocusedQuantity">The runes a focus on its characteristic gives, none for a malus, an exo or a hunting line.</param>
/// <param name="FocusedRevenue">What they are worth, rounded to the kama.</param>
public sealed record BrisageLine(BrisageEffect Effect, int Jet, double Factor, double RunePrice, double WithoutFocusQuantity, long WithoutFocusRevenue, double? FocusedQuantity, long? FocusedRevenue);
