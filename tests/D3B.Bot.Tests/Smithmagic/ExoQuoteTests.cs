using D3B.Bot.Market;
using D3B.Bot.Smithmagic;

namespace D3B.Bot.Tests.Smithmagic;

public sealed class ExoQuoteTests
{
    private const int Vitality = 11;
    private const int Action = 1;
    private const int VitalityRune = 1_523;
    private const int ActionRune = 1_557;

    private static readonly NaturalRange[] _amulet = [new(Vitality, 300, 350)];

    private static readonly RuneDefinition[] _catalog = [new(VitalityRune, Vitality, RuneTier.Normal, 5, 5), new(ActionRune, Action, RuneTier.Normal, 1, 100)];

    private static readonly Dictionary<int, SignedCharacteristic> _effects = new() { [125] = new(Vitality, 1), [111] = new(Action, 1) };

    private static readonly ExoStat _exo = new(Action, true);

    // The cheapest exo at 1,500,000; a base of 350 vitality at 1,000,000 and one of 300 at 600,000.
    private static ExoListing Listing()
    {
        ListedObject[] objects =
        [
            new(1, 1_500_000, [new(125, 330), new(111, 1)]),
            new(2, 1_000_000, [new(125, 350)]),
            new(3, 600_000, [new(125, 300)]),
        ];

        return ExoListing.Read(new ItemListing(8_253, DateTimeOffset.UnixEpoch, [.. objects]), _amulet, _effects);
    }

    private static long? PriceOf(int itemId)
    {
        return itemId switch
        {
            ActionRune => 1_000,
            VitalityRune => 50,
            _ => null,
        };
    }

    [Fact]
    public void TheCostIsTheBasePlusOneOverTheChanceTimesTheRuneAndTheWeightItTakesBack()
    {
        var quote = ExoQuote.Of(Listing(), _exo, _amulet, _catalog, PriceOf, ExoRate.DefaultChance, 0.8, null);

        // The rune's 100 weight taken back by vitality runes of 5 weight at 50: 1,000 a try; 100 tries of 2,000.
        Assert.Equal((1_000L, 1_000_000L), (quote.RestorePrice, quote.Base!.Price));
        Assert.Equal((1_200_000L, 300_000L, 0.25), (quote.Cost, quote.Margin, quote.MarginRate));
        Assert.Equal(ActionRune, quote.Rune!.TemplateId);
        Assert.True(quote.IsComplete);
    }

    [Fact]
    public void TheRunsRecordedSetTheChanceAndRunsWithNoneTakenKeepItUnderOneOverTheirTries()
    {
        Assert.Equal(0.02, ExoQuote.Of(Listing(), _exo, _amulet, _catalog, PriceOf, 0.01, 0.8, new ExoRate(3, 150, 3)).Chance, 6);
        Assert.Equal(0.005, new ExoRate(1, 199, 0).ChanceOf(0.01), 6);
        Assert.Equal(0.01, new ExoRate(1, 20, 0).ChanceOf(0.01), 6);
    }

    [Fact]
    public void ARunesPriceUnknownOrNoObjectListedLeavesTheMarginUnknown()
    {
        var unpriced = ExoQuote.Of(Listing(), _exo, _amulet, _catalog, _ => null, 0.01, 0.8, null);
        var unlisted = ExoQuote.Of(null, _exo, _amulet, _catalog, PriceOf, 0.01, 0.8, null);

        Assert.Equal(((long?)null, (long?)null, false), (unpriced.Cost, unpriced.Margin, unpriced.IsComplete));
        Assert.Equal(((long?)null, (long?)null), (unlisted.Cost, unlisted.Margin));
    }
}
