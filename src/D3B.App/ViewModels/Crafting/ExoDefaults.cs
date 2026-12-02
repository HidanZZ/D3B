namespace D3B.App.ViewModels.Crafting;

/// <summary>What an exo's profit is reckoned with when an item's setup does not say: the chance an exo rune takes and the least roll of a base (D605).</summary>
/// <remarks>The craft page's exos tab sets them, the app remembers them with its filters, and the smithmagic workspace reads them.</remarks>
internal sealed class ExoDefaults
{
    /// <summary>The chance an exo rune takes, in percent, until the player sets another: the owner's 1 %.</summary>
    public const decimal DefaultChance = 1;

    /// <summary>The least roll of a base, in percent, until the player sets another.</summary>
    public const int DefaultMinimumRoll = 80;

    /// <summary>Gets or sets the chance an exo rune takes, in percent.</summary>
    public decimal Chance { get; set; } = DefaultChance;

    /// <summary>Gets or sets the least roll of a base, in percent.</summary>
    public int MinimumRoll { get; set; } = DefaultMinimumRoll;
}
