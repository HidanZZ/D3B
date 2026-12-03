namespace D3B.Bot.Smithmagic;

/// <summary>Tells what a rune did from the workshop before it, the server's result and the workshop after it (D603).</summary>
/// <remarks>Ported from the owner's earlier tool, <c>classify_result</c>.</remarks>
public static class ResultClassifier
{
    /// <summary>The server's outcome of a rune whose effect did not land.</summary>
    public const int Failure = 1;

    /// <summary>The server's outcome of a rune whose effect landed.</summary>
    public const int Success = 2;

    /// <summary>Classifies a rune's result.</summary>
    /// <param name="before">The workshop before the rune.</param>
    /// <param name="action">The rune.</param>
    /// <param name="result">The server's result.</param>
    /// <param name="after">The workshop after it.</param>
    /// <returns>Failure (<see cref="ForgeOutcome.EC"/>) when the server says so; a critical success (<see cref="ForgeOutcome.SC"/>) when only the rune's line moved and the pool kept; a neutral one (<see cref="ForgeOutcome.SN"/>) when another line or the pool paid.</returns>
    /// <exception cref="ArgumentException">The four do not name the same item, or the result contradicts itself: the rune's line went down on a success, another line or the pool rose unexplained, or an outcome not measured.</exception>
    public static ForgeOutcome Classify(StrategySnapshot before, StrategyAction action, ForgeResult result, StrategySnapshot after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(after);

        if (before.TargetTemplateId != action.Snapshot.TargetTemplateId || before.TargetInstanceId != action.Snapshot.TargetInstanceId)
            throw new ArgumentException("Contradictory target identity between before and action.snapshot", nameof(before));

        if (action.Snapshot.TargetTemplateId != result.Target.Item.TemplateId || action.Snapshot.TargetInstanceId != result.Target.Item.InstanceId)
            throw new ArgumentException("Contradictory target identity between action.snapshot and result", nameof(result));

        if (result.Target.Item.TemplateId != after.TargetTemplateId || result.Target.Item.InstanceId != after.TargetInstanceId)
            throw new ArgumentException("Contradictory target identity between result and after", nameof(after));

        if (result.Outcome == Failure)
            return ForgeOutcome.EC;

        if (after.ValueOf(action.CharacteristicId) < before.ValueOf(action.CharacteristicId))
            throw new ArgumentException("Target characteristic value decreased", nameof(after));

        if (result.Outcome != Success)
            throw new ArgumentException($"Unexpected forge outcome: {result.Outcome}", nameof(result));

        // A landed rune is neutral when known collateral pays for it. An oversized collateral loss may also create new
        // reliquat, so that increase is explained.
        var collateralLost = false;

        foreach (var line in before.CurrentValues)
        {
            if (line.CharacteristicId == action.CharacteristicId)
                continue;

            var now = after.ValueOf(line.CharacteristicId);

            if (now > line.Value)
                throw new ArgumentException($"Collateral characteristic {line.CharacteristicId} increased", nameof(after));

            if (now < line.Value)
                collateralLost = true;
        }

        if (collateralLost)
            return ForgeOutcome.SN;

        if (after.ReliquatUnits > before.ReliquatUnits)
            throw new ArgumentException("Reliquat increased without corresponding explanation", nameof(after));

        return after.ReliquatUnits == before.ReliquatUnits ? ForgeOutcome.SC : ForgeOutcome.SN;
    }
}
