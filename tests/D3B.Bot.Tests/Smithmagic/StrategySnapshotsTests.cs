using D3B.Bot.Settings;
using D3B.Bot.Smithmagic;
using static D3B.Bot.Tests.Smithmagic.Samples;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>The earlier tool's <c>NormalizationTests</c>, ported.</summary>
public sealed class StrategySnapshotsTests
{
    private static readonly RuneDefinition[] _catalog =
    [
        Definition(1, 11, RuneTier.Normal, 5, 100),
        Definition(2, 11, RuneTier.Pa, 15, 300),
        Definition(3, 11, RuneTier.Ra, 50, 1000),
        Definition(4, 18, RuneTier.Normal, 1, 50),
    ];

    private static readonly LinePlan[] _plans = [new(11, 0, 15, 40, 35, AllowPa: true), new(18, 1, 1, 2, 2)];

    private static readonly Dictionary<int, int> _vitalityAndCritical = new() { [125] = 11, [115] = 18 };

    private static readonly Dictionary<int, int> _vitality = new() { [125] = 11 };

    private static StrategySnapshot Read(SnapshotReading reading)
    {
        Assert.Null(reading.Pause);

        return Assert.IsType<StrategySnapshot>(reading.Snapshot);
    }

    private static StrategyPause Paused(SnapshotReading reading)
    {
        Assert.Null(reading.Snapshot);

        return Assert.IsType<StrategyPause>(reading.Pause);
    }

    private static (int, int)[] Values(StrategySnapshot snapshot)
    {
        return [.. snapshot.CurrentValues.Select(line => (line.CharacteristicId, line.Value))];
    }

    [Fact]
    public void ABasicSnapshotReads()
    {
        var snapshot = Read(StrategySnapshots.Normalize(Target(8253, 0.8000000119, new ForgeEffect(125, 20)), [], _plans, _catalog, _vitalityAndCritical));

        Assert.Equal((8253, 1001, 80), (snapshot.TargetTemplateId, snapshot.TargetInstanceId, snapshot.ReliquatUnits));
        Assert.Equal([(11, 20), (18, 0)], Values(snapshot));
    }

    [Fact]
    public void AKnownLineTheItemLacksReadsAsZero()
    {
        var snapshot = Read(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(125, 20)), [], _plans, _catalog, _vitalityAndCritical));

        Assert.Equal([(11, 20), (18, 0)], Values(snapshot));
    }

    [Fact]
    public void AnEffectNoRuneRaisesBecomesNoLine()
    {
        var snapshot = Read(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(125, 20), new ForgeEffect(999, null)), [], [new(11, 0, 15, 40, 35)], [Definition(1, 11, RuneTier.Normal, 5, 100)], new Dictionary<int, int> { [125] = 11, [999] = 99 }));

        Assert.Equal([(11, 20)], Values(snapshot));
    }

    [Fact]
    public void AWeaponsDamageRollKnownToNoLineIsOnlyRead()
    {
        var snapshot = Read(StrategySnapshots.Normalize(Target(9117, 2.2, new ForgeEffect(100, null, IsComplex: true), new ForgeEffect(125, 20)), [], [new(11, 0, 15, 40, 35)], [Definition(1, 11, RuneTier.Normal, 5, 100)], new Dictionary<int, int> { [100] = 0, [125] = 11 }));

        Assert.Equal([(11, 20)], Values(snapshot));
    }

    [Fact]
    public void AFloorAboveTheRangePauses()
    {
        Paused(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(125, 20)), [], [new(11, 0, 15, 40, 50)], _catalog, _vitality));
    }

    [Fact]
    public void AFloorBelowTheNaturalMinimumReads()
    {
        Read(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(125, 12)), [], [new(11, 0, 15, 40, 12, Priority: LinePriority.C)], _catalog, _vitality));
    }

    [Fact]
    public void ANegativeNaturalMinimumPauses()
    {
        Paused(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(125, 20)), [], [new(11, 0, -1, 10, 5)], _catalog, _vitality));
    }

    [Fact]
    public void AContradictoryNaturalRangePauses()
    {
        Paused(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(125, 20)), [], [new(11, 0, 20, 10, 15)], _catalog, _vitality));
    }

    [Fact]
    public void TwoEffectsOfOneCharacteristicPause()
    {
        Paused(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(125, 20), new ForgeEffect(126, 30)), [], _plans, _catalog, new Dictionary<int, int> { [125] = 11, [126] = 11, [115] = 18 }));
    }

    [Fact]
    public void AnotherEffectOfALineRaisedByItsRunesIsIgnored()
    {
        var snapshot = Read(StrategySnapshots.Normalize(Target(12112, 0, new ForgeEffect(111, 1), new ForgeEffect(101, 1)), [], [new(1, 0, 1, 1, 1)], [Definition(1, 1, RuneTier.Normal, 1, 10000, effectId: 111)], new Dictionary<int, int> { [101] = 1, [111] = 1 }));

        Assert.Equal([(1, 1)], Values(snapshot));
    }

    [Fact]
    public void AnotherEffectOfALineDoesNotStandForTheLine()
    {
        var snapshot = Read(StrategySnapshots.Normalize(Target(12112, 0, new ForgeEffect(101, 1)), [], [new(1, 0, 1, 1, 1)], [Definition(1, 1, RuneTier.Normal, 1, 10000, effectId: 111)], new Dictionary<int, int> { [101] = 1, [111] = 1 }));

        Assert.Equal([(1, 0)], Values(snapshot));
    }

    [Fact]
    public void ALineAboveItsNaturalMaximumPauses()
    {
        Paused(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(115, 99)), [], _plans, _catalog, new Dictionary<int, int> { [115] = 18 }));
    }

    [Fact]
    public void TheDofusFmReadingAllowsAnOvermage()
    {
        var snapshot = Read(StrategySnapshots.Normalize(Target(8253, 0, new ForgeEffect(125, 41)), [], [new(11, 0, 15, 40, 30)], [Definition(1, 11, RuneTier.Normal, 5, 100)], _vitality, allowOvermage: true));

        Assert.Equal([(11, 41)], Values(snapshot));
    }

    [Fact]
    public void ALineOfPriorityDAboveItsMaximumStillPauses()
    {
        Paused(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(115, 3)), [], [new(18, 0, 1, 2, 1, Priority: LinePriority.D)], _catalog, new Dictionary<int, int> { [115] = 18 }));
    }

    [Fact]
    public void AnOrdinaryExoNoPlanNamesPauses()
    {
        Paused(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(200, 10)), [], [new(11, 0, 15, 40, 35)], [Definition(1, 11, RuneTier.Normal, 5, 100), Definition(2, 99, RuneTier.Normal, 1, 50)], new Dictionary<int, int> { [200] = 99, [125] = 11 }));
    }

    [Fact]
    public void AComplexEffectOfALinePauses()
    {
        Paused(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(125, null, IsComplex: true)), [], _plans, _catalog, _vitality));
    }

    [Fact]
    public void AComplexEffectOfNoKnownCharacteristicPauses()
    {
        Paused(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(125, 20), new ForgeEffect(999, null, IsComplex: true)), [], _plans, _catalog, _vitality));
    }

    [Fact]
    public void AnEndlessPoolPauses()
    {
        Paused(StrategySnapshots.Normalize(Target(8253, double.PositiveInfinity, new ForgeEffect(125, 20)), [], _plans, _catalog, _vitality));
    }

    [Fact]
    public void ANegativePoolPauses()
    {
        Paused(StrategySnapshots.Normalize(Target(8253, -0.5, new ForgeEffect(125, 20)), [], _plans, _catalog, _vitality));
    }

    [Fact]
    public void ATinyNegativePoolPauses()
    {
        Paused(StrategySnapshots.Normalize(Target(8253, -0.0005, new ForgeEffect(125, 20)), [], _plans, _catalog, _vitality));
    }

    [Fact]
    public void APoolOfNoWholeHundredthsPauses()
    {
        Paused(StrategySnapshots.Normalize(Target(8253, 0.001234, new ForgeEffect(125, 20)), [], _plans, _catalog, _vitality));
    }

    [Fact]
    public void TwoPlansOfOneCharacteristicPause()
    {
        Paused(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(125, 20)), [], [new(11, 0, 15, 40, 35), new(11, 1, 1, 10, 5)], _catalog, _vitality));
    }

    [Fact]
    public void TheValuesAreSortedByCharacteristic()
    {
        var snapshot = Read(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(115, 2)), [], [new(18, 0, 1, 2, 2), new(11, 1, 15, 40, 35, AllowPa: true)], _catalog, _vitalityAndCritical));

        Assert.Equal([(11, 0), (18, 2)], Values(snapshot));
    }

    [Fact]
    public void ANegativeValuePauses()
    {
        Assert.Contains("Negative", Paused(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(125, -5)), [], _plans, _catalog, _vitalityAndCritical)).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownNumericEffectPauses()
    {
        Assert.Contains("Unmapped", Paused(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(125, 20), new ForgeEffect(999, 10)), [], _plans, _catalog, _vitalityAndCritical)).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void ANumericEffectKnownToNoLineIsOnlyRead()
    {
        var snapshot = Read(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(125, 20), new ForgeEffect(200, 10)), [], [new(11, 0, 15, 40, 35)], [Definition(1, 11, RuneTier.Normal, 5, 100)], new Dictionary<int, int> { [125] = 11, [200] = 0 }));

        Assert.Equal([(11, 20)], Values(snapshot));
    }

    [Fact]
    public void ANaturalMalusRangeIsOnlyReadAndItsRuneNeverChosen()
    {
        RuneDefinition[] catalog =
        [
            Definition(1, 11, RuneTier.Normal, 5, 100, effectId: 125),
            Definition(2, 11, RuneTier.Pa, 15, 300, effectId: 125),
            Definition(3, 11, RuneTier.Ra, 50, 1000, effectId: 125),
            Definition(7438, 19, RuneTier.Normal, 1, 5100, effectId: 117),
        ];
        var plans = LinePlans.Build([new(11, 301, 350), new(19, -1, 0)], [new RuneLine { Characteristic = 11, Floor = 320 }], catalog);
        var reading = StrategySnapshots.Normalize(
            new ForgeTarget(new ForgeItem { TemplateId = 26011, InstanceId = 1001, Effects = [new(125, 300), new(116, 1)] }, 0),
            [Stack(1, 2001, 10), Stack(2, 2003, 10), Stack(3, 2004, 10), Stack(7438, 2002, 10)],
            plans,
            catalog,
            new Dictionary<int, int> { [116] = 19, [117] = 19, [125] = 11 },
            readOnlyCharacteristics: [19]);
        var snapshot = Read(reading);

        Assert.Equal([(11, 300)], Values(snapshot));

        var decision = Assert.IsType<StrategyAction>(DofusFm.Choose(snapshot, plans, catalog));

        Assert.Equal(11, decision.CharacteristicId);
        Assert.NotEqual(7438, decision.RuneTemplateId);
    }

    [Fact]
    public void TheRunesAreSortedByItemThenStack()
    {
        var snapshot = Read(StrategySnapshots.Normalize(Target(8253, 0.5, new ForgeEffect(125, 20)), [Stack(3, 300, 5), Stack(1, 100, 10)], _plans, _catalog, _vitalityAndCritical));

        Assert.Equal([new LiveRune(1, 100, 10), new LiveRune(3, 300, 5)], snapshot.LiveRunes);
    }
}
