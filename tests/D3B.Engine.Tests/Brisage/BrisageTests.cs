using D3B.Engine.Brisage;
using BrisageMaths = D3B.Engine.Brisage.Brisage;

namespace D3B.Engine.Tests.Brisage;

/// <summary>The figures expected are those the automation tool's Python gives for the same lines, prices and coefficients.</summary>
public sealed class BrisageTests
{
    private const long Cost = 50000;

    public static TheoryData<int, int, double, RuneRounding, long, long, int?> Revenues => new()
    {
        { 181, 51, 107, RuneRounding.Default, 251478, 364064, 14 },
        { 181, 51, 107, RuneRounding.Floor, 232839, 359244, 14 },
        { 181, 51, 107, RuneRounding.Ceil, 261444, 364527, 14 },
        { 233, 104, 92, RuneRounding.Default, 738204, 1313655, 11 },
        { 233, 104, 92, RuneRounding.Floor, 725100, 1312977, 11 },
        { 233, 104, 92, RuneRounding.Ceil, 766254, 1318250, 11 },
        { 58, 21, 29, RuneRounding.Default, 2344, 2382, 18 },
        { 58, 21, 29, RuneRounding.Floor, 0, 0, null },
        { 58, 21, 29, RuneRounding.Ceil, 5436, 5436, null },
        { 156, 31, 90, RuneRounding.Default, 116434, 134165, 13 },
        { 156, 31, 90, RuneRounding.Floor, 102167, 132325, 13 },
        { 156, 31, 90, RuneRounding.Ceil, 124239, 137618, 13 },
        { 160, 61, 50, RuneRounding.Default, 94158, 284313, 15 },
        { 160, 61, 50, RuneRounding.Floor, 84168, 284202, 15 },
        { 160, 61, 50, RuneRounding.Ceil, 110173, 289465, 15 },
    };

    [Theory]
    [MemberData(nameof(Revenues))]
    public void TheRevenueIsThePythonToolsInEachRounding(int itemId, int level, double coefficient, RuneRounding rounding, long withoutFocus, long best, int? focus)
    {
        var effects = EffectsOf(itemId);

        var revenue = BrisageMaths.Revenue(effects, level, coefficient, null, PricesOf(effects), rounding);

        Assert.Equal(withoutFocus, revenue.TotalWithoutFocus);
        Assert.Equal(best, revenue.BestRevenue);
        Assert.Equal(focus, revenue.BestFocus?.Effect.CharacteristicId);
    }

    [Fact]
    public void ALineGivesThePythonToolsQuantitiesAndRevenues()
    {
        var effects = EffectsOf(181);

        var line = BrisageMaths.Revenue(effects, 51, 107, null, PricesOf(effects)).Lines[0];

        Assert.Equal(51, line.Jet);
        Assert.Equal(1523, line.Effect.Rune.RuneId);
        Assert.Equal(5273, line.RunePrice);
        Assert.Equal(9.41921, line.WithoutFocusQuantity, 5);
        Assert.Equal(49667, line.WithoutFocusRevenue);
        Assert.Equal(58.352985, line.FocusedQuantity!.Value, 6);
        Assert.Equal(307695, line.FocusedRevenue);
    }

    [Theory]
    [InlineData(181, 51, 107, 364064, 314064, 628.1279999999999, 14.695218423134394)]
    [InlineData(233, 104, 92, 1313655, 1263655, 2527.31, 3.501680425987036)]
    [InlineData(58, 21, 29, 2382, -47618, -95.236, 608.7321578505457)]
    [InlineData(156, 31, 90, 134165, 84165, 168.33, 33.540789326575485)]
    [InlineData(160, 61, 50, 284313, 234313, 468.626, 8.793125885907433)]
    public void TheProfitReturnAndBreakEvenAreThePythonTools(int itemId, int level, double coefficient, long best, long profit, double roi, double breakEven)
    {
        var effects = EffectsOf(itemId);

        Assert.Equal(best, BrisageMaths.Revenue(effects, level, coefficient, null, PricesOf(effects)).BestRevenue);
        Assert.Equal(new BrisageProfit(profit, roi, breakEven), BrisageMaths.Profit(best, Cost, coefficient));
    }

    [Fact]
    public void NoRunesGivesNoBreakEvenCoefficient()
    {
        Assert.Null(BrisageMaths.Profit(0, Cost, 29).BreakEvenCoefficient);
        Assert.Equal(266.7402501839588, BrisageMaths.Profit(5436, Cost, 29).BreakEvenCoefficient);
    }

    [Fact]
    public void AnItemAboveTheBreakEvenLimitIsNotListed()
    {
        Assert.True(BrisageMaths.WithinBreakEvenLimit(null));
        Assert.True(BrisageMaths.WithinBreakEvenLimit(4000));
        Assert.False(BrisageMaths.WithinBreakEvenLimit(4000.01));
    }

    [Fact]
    public void ARuneWithoutAPriceIsRefused()
    {
        var effects = EffectsOf(181);

        Assert.Throws<ArgumentException>(() => BrisageMaths.Revenue(effects, 51, 107, null, new Dictionary<int, double>()));
    }

    [Fact]
    public void TheDefaultRollIsTheRangesMiddleAndALineOfOneValueIsThatValue()
    {
        Assert.Equal((46, 55), BrisageMaths.JetRange(46, 55));
        Assert.Equal((2, 2), BrisageMaths.JetRange(2, 0));
        Assert.Equal(51, BrisageMaths.DefaultJet(46, 55));
        Assert.Equal(-10, BrisageMaths.DefaultJet(-10, 0));
    }

    [Fact]
    public void TheHuntingLineIsItsOwnRune()
    {
        var hunting = BrisageRunes.Of(BrisageRunes.HuntingCharacteristicId)!;

        Assert.Equal(10057, hunting.RuneId);
        Assert.Equal(5, hunting.Weight);
        Assert.Equal(1523, BrisageRunes.Of(11)!.RuneId);
        Assert.Equal(7443, BrisageRunes.Of(40)!.RuneId);
    }

    [Fact]
    public void TheCheaperOfTheCraftAndTheItemIsWhatItCosts()
    {
        var bought = new BrisageDeal(80000, 60000, 100000, 100);
        var crafted = new BrisageDeal(50000, null, 100000, 100);

        Assert.Equal(60000, bought.AcquisitionCost);
        Assert.True(bought.IsDirectBuy);
        Assert.Equal(40000, bought.Profit);
        Assert.Equal(60, bought.BreakEvenCoefficient);
        Assert.Equal(50000, crafted.AcquisitionCost);
        Assert.False(crafted.IsDirectBuy);
        Assert.Equal(100, crafted.Roi);
    }

    [Fact]
    public void AnOfferOutOfItsNaturalLinesIsReadAsAnExoAndAWeaponsDamageIsSkipped()
    {
        var lines = new[] { new OfferLine(118, 10, false, 30), new OfferLine(128, 19, false, 1), new OfferLine(99, 0, false, null) };
        var prices = new Dictionary<int, double> { [BrisageRunes.Of(10)!.RuneId] = 100, [BrisageRunes.Of(19)!.RuneId] = 1000 };

        var opportunity = BrisageOpportunity.Of(100, new HashSet<int> { 10 }, 1000, lines, prices, 100);

        Assert.Empty(opportunity.Problems);
        Assert.Equal([false, true], opportunity.Calculation!.Lines.Select(line => line.Effect.IsExo));
    }

    [Fact]
    public void AnOfferWithAProblemSaysEachOnceAndGivesNoRevenue()
    {
        var lines = new[] { new OfferLine(118, 10, false, 30), new OfferLine(999, 0, false, null), new OfferLine(1, null, false, 1), new OfferLine(2, null, false, 1) };
        var prices = new Dictionary<int, double> { [BrisageRunes.Of(10)!.RuneId] = 100 };

        var opportunity = BrisageOpportunity.Of(100, new HashSet<int> { 10 }, 1000, lines, prices, null);

        Assert.Equal([OpportunityProblem.UnmappedEffect, OpportunityProblem.MissingEffectMetadata, OpportunityProblem.MissingCoefficient], opportunity.Problems);
        Assert.Null(opportunity.Revenue);
    }

    private static List<BrisageEffect> EffectsOf(int itemId)
    {
        (int Characteristic, int From, int To)[] lines = itemId switch
        {
            181 => [(11, 46, 55), (10, -10, 0), (15, -10, 0), (13, -10, 0), (14, 31, 40), (19, 1, 0), (79, 2, 3), (78, 2, 3)],
            233 => [(11, 101, 150), (10, 16, 20), (12, 16, 20), (25, 16, 20), (18, 2, 3), (16, 4, 6), (33, 2, 3), (86, 5, 8)],
            58 => [(BrisageRunes.HuntingCharacteristicId, 1, 1), (18, 4, 6)],
            156 => [(11, 31, 40), (13, 31, 40), (14, -30, 0), (18, 2, 0), (90, 2, 0)],
            _ => [(11, 16, 20), (15, 16, 20), (12, 11, 15), (1, 1, 0)],
        };
        var effects = lines.Select(line => new BrisageEffect(line.Characteristic, line.From, line.To, BrisageRunes.Of(line.Characteristic)!)).ToList();

        if (itemId == 160)
            effects.Add(new BrisageEffect(19, 1, 1, BrisageRunes.Of(19)!, true));

        return effects;
    }

    // The tool's test prices: any rune's price follows from its item, so that every rune has a different one.
    private static Dictionary<int, double> PricesOf(IEnumerable<BrisageEffect> effects)
    {
        return effects.Select(effect => effect.Rune.RuneId).Distinct().ToDictionary(id => id, id => (double)((id % 997 * 10) + 13));
    }
}
