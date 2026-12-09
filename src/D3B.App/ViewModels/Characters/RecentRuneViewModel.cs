using Avalonia.Media;
using D3B.Bot.Smithmagic;

namespace D3B.App.ViewModels.Characters;

/// <summary>A rune the run passed lately, as the smithmagic workspace lists them: the rune and its picture, its line, how the line moved, how it went and what it cost (D615, D618).</summary>
/// <param name="Icon">The rune's picture, if the pack holds it.</param>
/// <param name="Rune">The rune's name.</param>
/// <param name="Line">The line's name.</param>
/// <param name="Change">How the line moved: « 16 → 20 ».</param>
/// <param name="Delta">By how much, signed: « +4 ».</param>
/// <param name="Outcome">How it went, short: SC, SN or EC.</param>
/// <param name="Kind">How it went.</param>
/// <param name="Cost">What the rune cost, said, or nothing when its price is not known.</param>
/// <param name="Tip">How it went, said whole.</param>
internal sealed record RecentRuneViewModel(IImage? Icon, string Rune, string Line, string Change, string Delta, string Outcome, ForgeOutcome Kind, string Cost, string Tip)
{
    /// <summary>Gets or sets by how much the line moved: above 0 up, below down.</summary>
    public int Moved { get; init; }

    /// <summary>Gets whether the line went up.</summary>
    public bool IsUp => Moved > 0;

    /// <summary>Gets whether the line went down.</summary>
    public bool IsDown => Moved < 0;

    /// <summary>Gets whether the line stayed.</summary>
    public bool IsSame => Moved == 0;

    /// <summary>Gets whether it was a critical success.</summary>
    public bool IsCritical => Kind is ForgeOutcome.SC;

    /// <summary>Gets whether it was a neutral success.</summary>
    public bool IsNeutral => Kind is ForgeOutcome.SN;

    /// <summary>Gets whether it failed.</summary>
    public bool IsFailure => Kind is ForgeOutcome.EC;

    /// <summary>Gets whether its cost is known.</summary>
    public bool HasCost => Cost.Length > 0;
}
