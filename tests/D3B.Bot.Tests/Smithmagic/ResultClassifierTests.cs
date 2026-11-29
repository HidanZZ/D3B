using D3B.Bot.Smithmagic;
using static D3B.Bot.Tests.Smithmagic.Samples;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>The earlier tool's <c>ResultClassificationTests</c>, ported.</summary>
public sealed class ResultClassifierTests
{
    private static readonly StrategyAction _action = new()
    {
        Snapshot = Snap([(11, 20), (18, 5)], reliquatUnits: 100, liveRunes: [(1, 100, 5)]),
        CharacteristicId = 11,
        RuneTemplateId = 1,
        RuneTier = RuneTier.Normal,
        CurrentValue = 20,
        ProjectedValue = 25,
        Floor = 30,
        NaturalMax = 40,
        RuneBonus = 5,
        RuneWeightUnits = 100,
        Phase = StrategyPhase.Progressive,
        Reason = "test",
    };

    private static ForgeResult Result(int outcome, int value = 25, int templateId = 8253, int instanceId = 1001, int transition = 0)
    {
        return new ForgeResult(outcome, new ForgeTarget(new ForgeItem { TemplateId = templateId, InstanceId = instanceId, Effects = [new(125, value)] }, 1.0), transition);
    }

    private static StrategySnapshot After((int Characteristic, int Value)[] values, int? reliquatUnits = null)
    {
        var current = _action.Snapshot.CurrentValues.ToDictionary(line => line.CharacteristicId, line => line.Value);

        foreach (var (characteristic, value) in values)
            current[characteristic] = value;

        return _action.Snapshot with
        {
            ReliquatUnits = reliquatUnits ?? _action.Snapshot.ReliquatUnits,
            CurrentValues = [.. current.OrderBy(pair => pair.Key).Select(pair => new LineValue(pair.Key, pair.Value))],
        };
    }

    private static StrategySnapshot Elsewhere()
    {
        return Snap([(11, 20), (18, 5)], reliquatUnits: 100, targetTemplateId: 9999, targetInstanceId: 9999);
    }

    private static StrategySnapshot OtherAfter()
    {
        return Snap([(11, 25), (18, 5)], reliquatUnits: 100, liveRunes: [(1, 100, 5)], targetTemplateId: 8888, targetInstanceId: 8888);
    }

    [Fact]
    public void Outcome1IsAFailure()
    {
        Assert.Equal(ForgeOutcome.EC, ResultClassifier.Classify(_action.Snapshot, _action, Result(1), After([(11, 25)])));
    }

    [Fact]
    public void ALandedRuneWithNothingElseMovedIsACriticalSuccess()
    {
        Assert.Equal(ForgeOutcome.SC, ResultClassifier.Classify(_action.Snapshot, _action, Result(2), After([(11, 25)])));
    }

    [Fact]
    public void ALandedRunePaidForByAnotherLineIsANeutralSuccess()
    {
        Assert.Equal(ForgeOutcome.SN, ResultClassifier.Classify(_action.Snapshot, _action, Result(2), After([(11, 25), (18, 3)])));
    }

    [Fact]
    public void ALandedRuneWhoseCollateralLossRaisedThePoolIsANeutralSuccess()
    {
        Assert.Equal(ForgeOutcome.SN, ResultClassifier.Classify(_action.Snapshot, _action, Result(2, transition: 1), After([(11, 25), (18, 3)], reliquatUnits: 180)));
    }

    [Fact]
    public void ALandedRunePaidForByThePoolIsANeutralSuccess()
    {
        Assert.Equal(ForgeOutcome.SN, ResultClassifier.Classify(_action.Snapshot, _action, Result(2, transition: -10), After([(11, 25)], reliquatUnits: 90)));
    }

    [Fact]
    public void ALandedRunePaidForByALineOfEqualWeightIsANeutralSuccess()
    {
        Assert.Equal(ForgeOutcome.SN, ResultClassifier.Classify(_action.Snapshot, _action, Result(2), After([(11, 25), (18, 0)])));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void AnotherItemBeforeIsRefused(int outcome)
    {
        Assert.Throws<ArgumentException>(() => ResultClassifier.Classify(Elsewhere(), _action, Result(outcome), After([(11, 25)])));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void AnotherItemAfterIsRefused(int outcome)
    {
        Assert.Throws<ArgumentException>(() => ResultClassifier.Classify(_action.Snapshot, _action, Result(outcome), OtherAfter()));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void AResultOfAnotherItemIsRefused(int outcome)
    {
        Assert.Throws<ArgumentException>(() => ResultClassifier.Classify(_action.Snapshot, _action, Result(outcome, templateId: 9999, instanceId: 9999), After([(11, 25)])));
    }

    [Fact]
    public void TheRunesLineGoingDownOnASuccessIsRefused()
    {
        Assert.Throws<ArgumentException>(() => ResultClassifier.Classify(_action.Snapshot, _action, Result(2, value: 19), After([(11, 19)])));
    }

    [Fact]
    public void APoolRisenUnexplainedIsRefused()
    {
        Assert.Throws<ArgumentException>(() => ResultClassifier.Classify(_action.Snapshot, _action, Result(2), After([(11, 25)], reliquatUnits: 110)));
    }

    [Fact]
    public void AnotherLineRisenIsRefused()
    {
        var exception = Assert.Throws<ArgumentException>(() => ResultClassifier.Classify(_action.Snapshot, _action, Result(2), After([(11, 25), (18, 6)])));

        Assert.Contains("Collateral characteristic 18 increased", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRunesLineGoingDownOnAFailureIsAFailure()
    {
        Assert.Equal(ForgeOutcome.EC, ResultClassifier.Classify(_action.Snapshot, _action, Result(1, value: 19), After([(11, 19)])));
    }
}
