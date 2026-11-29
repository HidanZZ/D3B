using D3B.Bot.Smithmagic;

namespace D3B.App.ViewModels.Characters;

/// <summary>An outcome of a run's runes, as its chip says it: SC, SN or EC, how many and their share (D593).</summary>
/// <param name="Kind">The outcome.</param>
/// <param name="Label">Its short name.</param>
/// <param name="Count">How many runes had it, said.</param>
/// <param name="Share">Their share of the runes, said: « 40 % ».</param>
/// <param name="Tip">The outcome's name, said whole.</param>
internal sealed record OutcomeShareViewModel(ForgeOutcome Kind, string Label, string Count, string Share, string Tip)
{
    /// <summary>Gets whether it is the critical success.</summary>
    public bool IsCritical => Kind is ForgeOutcome.SC;

    /// <summary>Gets whether it is the neutral success.</summary>
    public bool IsNeutral => Kind is ForgeOutcome.SN;

    /// <summary>Gets whether it is the failure.</summary>
    public bool IsFailure => Kind is ForgeOutcome.EC;
}
