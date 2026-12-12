using D3B.Bot.Brisage;

namespace D3B.Bot.Tests.Brisage;

public sealed class CoefficientsTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _older = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _newer = new(2026, 12, 9, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TheLatestSourceDateStandsAndTheOthersStayInTheHistory()
    {
        var coefficients = new Coefficients();

        coefficients.Import(ReadingOf(new ObservedCoefficient("Dakal", 44, 201, _newer, 3)), HarCoefficientSource.SourceName, _now);
        coefficients.Import(ReadingOf(new ObservedCoefficient("dakal", 44, 150, _older, 2)), DofocusCoefficientSource.SourceName, _now.AddHours(1));

        Assert.Equal(201, coefficients.Find("DAKAL", 44)!.Value);
        Assert.Equal([150, 201], coefficients.HistoryOf("Dakal", 44).Select(value => value.Value));
    }

    [Fact]
    public void AValueAlreadyKeptIsCountedAsKnownAndRaisesNothing()
    {
        var coefficients = new Coefficients();
        var recorded = new List<KeptCoefficient>();

        coefficients.Recorded += recorded.Add;
        coefficients.Import(ReadingOf(new ObservedCoefficient("Dakal", 44, 201, _newer, 3)), HarCoefficientSource.SourceName, _now);

        var again = coefficients.Import(ReadingOf(new ObservedCoefficient("Dakal", 44, 201, _newer, 3), new ObservedCoefficient("Dakal", 58, 29, _older, 9)), DofocusCoefficientSource.SourceName, _now);

        Assert.Equal((1, 1), (again.Added, again.Known));
        Assert.Equal([44, 58], recorded.Select(value => value.ItemId));
        Assert.Equal(HarCoefficientSource.SourceName, coefficients.Find("Dakal", 44)!.Source);
        Assert.Equal(DofocusCoefficientSource.SourceName, coefficients.Find("Dakal", 58)!.Source);
    }

    [Fact]
    public void ServersAreNeverMixedAndTheLastImportedComesFirst()
    {
        var coefficients = new Coefficients();

        coefficients.Import(ReadingOf(new ObservedCoefficient("Dakal", 44, 201, _newer, 3)), HarCoefficientSource.SourceName, _now);
        coefficients.Import(ReadingOf(new ObservedCoefficient("Ombre", 44, 90, _newer, 1)), HarCoefficientSource.SourceName, _now.AddMinutes(1));

        Assert.Equal(["Ombre", "Dakal"], coefficients.Servers);
        Assert.Equal(201, coefficients.Find("Dakal", 44)!.Value);
        Assert.Null(coefficients.Find("Tylezia", 44));
    }

    [Fact]
    public void ImportsAddUpWhatEachPartKept()
    {
        var first = new CoefficientImport(2, 1, ["Dakal"], 1, 0);
        var second = new CoefficientImport(3, 0, ["dakal", "Ombre"], 1, 1);

        var total = first.With(second);

        Assert.Equal((5, 1, 2, 1), (total.Added, total.Known, total.Answers, total.Skipped));
        Assert.Equal(["Dakal", "Ombre"], total.Servers);
    }

    private static CoefficientReading ReadingOf(params ObservedCoefficient[] coefficients)
    {
        return new CoefficientReading([.. coefficients], 1, 0);
    }
}
