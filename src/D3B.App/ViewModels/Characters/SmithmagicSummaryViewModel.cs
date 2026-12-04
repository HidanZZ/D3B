using D3B.App.Controls;

namespace D3B.App.ViewModels.Characters;

/// <summary>What a smithmagic run did once it is over, as the workspace's card says it: why it stopped, how long it ran, its runes by kind and outcome, the kamas they cost, the runes bought, and the lines against their targets (D606, D607).</summary>
internal sealed record SmithmagicSummaryViewModel
{
    /// <summary>Gets why the run stopped, said.</summary>
    public required string Title { get; init; }

    /// <summary>Gets what the run said of its end, if it said.</summary>
    public string Detail { get; init; } = "";

    /// <summary>Gets the end's tone: success for a goal met, warning for a stop, danger for a pause.</summary>
    public Tone Tone { get; init; }

    /// <summary>Gets how long the run lasted and how many runes it passed, said.</summary>
    public required string Figures { get; init; }

    /// <summary>Gets the runes' outcomes.</summary>
    public IReadOnlyList<OutcomeShareViewModel> Outcomes { get; init; } = [];

    /// <summary>Gets the runes used, the most used first.</summary>
    public IReadOnlyList<UsedRuneViewModel> Runes { get; init; } = [];

    /// <summary>Gets the kamas the runes cost, said, with those of no known price.</summary>
    public string Kamas { get; init; } = "";

    /// <summary>Gets the exo runes an exo run passed and the kamas its runes cost, said, or nothing for a standard run (D623).</summary>
    public string Exo { get; init; } = "";

    /// <summary>Gets the object's totals over its runs, this one with them, said, or nothing when it has none (D627).</summary>
    public string ItemTotals { get; init; } = "";

    /// <summary>Gets the runes bought, the most bought first, apart from those used (D607).</summary>
    public IReadOnlyList<UsedRuneViewModel> Purchases { get; init; } = [];

    /// <summary>Gets the kamas the purchases cost, said, or nothing when the run bought none.</summary>
    public string Bought { get; init; } = "";

    /// <summary>Gets the item's lines against their targets.</summary>
    public IReadOnlyList<SummaryLineViewModel> Lines { get; init; } = [];

    /// <summary>Gets how many lines reached their target, said.</summary>
    public string Reached { get; init; } = "";

    /// <summary>Gets whether the run met its goal.</summary>
    public bool IsSuccess => Tone is Tone.Success;

    /// <summary>Gets whether the run stopped before its goal.</summary>
    public bool IsWarning => Tone is Tone.Warning;

    /// <summary>Gets whether the run paused, failing.</summary>
    public bool IsDanger => Tone is Tone.Danger;

    /// <summary>Gets whether the runes' cost is said.</summary>
    public bool HasKamas => Kamas.Length > 0;

    /// <summary>Gets whether the card says the exo runes passed.</summary>
    public bool HasExo => Exo.Length > 0;

    /// <summary>Gets whether the card says the object's totals (D627).</summary>
    public bool HasItemTotals => ItemTotals.Length > 0;

    /// <summary>Gets whether the run bought runes.</summary>
    public bool HasPurchases => Purchases.Count > 0;

    /// <summary>Gets whether the card says the end's detail.</summary>
    public bool HasDetail => Detail.Length > 0;
}
