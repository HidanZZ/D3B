using D3B.Bot.Smithmagic;
using static D3B.Bot.Tests.Smithmagic.Samples;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>The earlier tool's <c>CatalogTests</c>, ported.</summary>
public sealed class RuneCatalogTests
{
    [Fact]
    public void TheCatalogAssignsNormalPaRaByIncreasingBonusAndExcludesOtherTypes()
    {
        var catalog = RuneCatalog.BuildOrdinary([Rune(3, 11, 50, 10), Rune(1, 11, 5, 1), Rune(2, 11, 15, 3), Rune(99, 11, 25, 20, typeId: 211)]);

        Assert.Equal([(1, RuneTier.Normal), (2, RuneTier.Pa), (3, RuneTier.Ra)], catalog.Select(rune => (rune.TemplateId, rune.Tier)));
    }

    [Fact]
    public void TheCatalogRejectsADuplicateBonus()
    {
        var exception = Assert.Throws<ArgumentException>(() => RuneCatalog.BuildOrdinary([Rune(1, 11, 5, 1), Rune(2, 11, 5, 1)]));

        Assert.Contains("ordinary rune family", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCatalogRejectsMoreThanThreeTiers()
    {
        var exception = Assert.Throws<ArgumentException>(() => RuneCatalog.BuildOrdinary([Rune(1, 11, 5, 1), Rune(2, 11, 15, 3), Rune(3, 11, 50, 10), Rune(4, 11, 100, 20)]));

        Assert.Contains("ordinary rune family", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCatalogExcludesANonPositiveCharacteristic()
    {
        Assert.Empty(RuneCatalog.BuildOrdinary([Rune(1, 0, 5, 1), Rune(2, -1, 5, 1)]));
    }

    [Fact]
    public void TheCatalogExcludesANonPositiveBonus()
    {
        Assert.Empty(RuneCatalog.BuildOrdinary([Rune(1, 11, 0, 1), Rune(2, 11, -5, 1)]));
    }

    [Fact]
    public void TheCatalogExcludesANonPositiveWeight()
    {
        Assert.Empty(RuneCatalog.BuildOrdinary([Rune(1, 11, 5, 0), Rune(2, 11, 10, -1)]));
    }

    [Fact]
    public void TheCatalogConvertsAFractionalWeightToHundredths()
    {
        Assert.Equal(25, RuneCatalog.BuildOrdinary([Rune(1, 11, 5, 0.25)])[0].WeightUnits);
    }

    [Fact]
    public void TheCatalogSortsByCharacteristicThenBonusThenItem()
    {
        var catalog = RuneCatalog.BuildOrdinary([Rune(3, 18, 10, 2), Rune(2, 11, 15, 3), Rune(1, 11, 5, 1)]);

        Assert.Equal([(11, 1), (11, 2), (18, 3)], catalog.Select(rune => (rune.CharacteristicId, rune.TemplateId)));
    }
}
