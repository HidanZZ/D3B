namespace D3B.Bot.Smithmagic;

/// <summary>A rune to apply, and why (D615).</summary>
public sealed record StrategyAction : StrategyDecision
{
    /// <summary>Gets the snapshot the rune was chosen from.</summary>
    public required StrategySnapshot Snapshot { get; init; }

    /// <summary>Gets the line the rune raises.</summary>
    public required int CharacteristicId { get; init; }

    /// <summary>Gets the rune.</summary>
    public required int RuneTemplateId { get; init; }

    /// <summary>Gets its tier.</summary>
    public required RuneTier RuneTier { get; init; }

    /// <summary>Gets the line's value before the rune.</summary>
    public required int CurrentValue { get; init; }

    /// <summary>Gets the line's value should the rune land.</summary>
    public required int ProjectedValue { get; init; }

    /// <summary>Gets the line's floor.</summary>
    public required int Floor { get; init; }

    /// <summary>Gets the line's natural maximum.</summary>
    public required int NaturalMax { get; init; }

    /// <summary>Gets the rune's bonus.</summary>
    public required int RuneBonus { get; init; }

    /// <summary>Gets the rune's weight, in hundredths.</summary>
    public required int RuneWeightUnits { get; init; }

    /// <summary>Gets why the rune was chosen.</summary>
    public required StrategyPhase Phase { get; init; }

    /// <summary>Gets why, in English, for the journal.</summary>
    public required string Reason { get; init; }

    /// <summary>Gets whether the rune tries an exo.</summary>
    public bool IsExo { get; init; }

    /// <summary>Gets whether the rune tries an overmage: its line past its maximum, toward its target (D651).</summary>
    public bool IsOvermage { get; init; }
}
