using D3B.Bot.Market;
using D3B.Bot.Smithmagic;

namespace D3B.Bot.Tests.Smithmagic;

public sealed class ExoListingTests
{
    private const int Vitality = 11;
    private const int Chance = 13;
    private const int Action = 1;
    private const int VitalityEffect = 125;
    private const int ChanceEffect = 123;
    private const int ActionEffect = 111;
    private const int ActionLossEffect = 168;

    private static readonly DateTimeOffset _seen = new(2026, 12, 2, 18, 0, 0, TimeSpan.Zero);

    private static readonly Dictionary<int, SignedCharacteristic> _effects = new()
    {
        [VitalityEffect] = new(Vitality, 1),
        [ChanceEffect] = new(Chance, 1),
        [ActionEffect] = new(Action, 1),
        [ActionLossEffect] = new(Action, -1),
    };

    // An amulet of 300 to 350 vitality and 40 to 60 chance.
    private static readonly NaturalRange[] _amulet = [new(Vitality, 300, 350), new(Chance, 40, 60)];

    private static ListedObject Object(int uid, long price, int vitality, int chance, int action = 0, int actionLoss = 0)
    {
        var effects = new List<ListedEffect> { new(VitalityEffect, vitality), new(ChanceEffect, chance) };

        if (action > 0)
            effects.Add(new(ActionEffect, action));

        if (actionLoss > 0)
            effects.Add(new(ActionLossEffect, actionLoss));

        return new ListedObject(uid, price, [.. effects]);
    }

    private static ExoListing Read(IReadOnlyList<NaturalRange> ranges, params ListedObject[] objects)
    {
        return ExoListing.Read(new ItemListing(8_253, _seen, [.. objects]), ranges, _effects);
    }

    [Fact]
    public void AStatTheItemLacksIsAnExoAndTheCheapestObjectWithItIsFound()
    {
        var listing = Read(_amulet, Object(1, 9_000_000, 340, 55, action: 1), Object(2, 7_500_000, 310, 41, action: 1), Object(3, 1_000_000, 350, 60));

        Assert.Equal([new ExoStat(Action, true)], listing.Stats);
        Assert.Equal(2, listing.Cheapest(new ExoStat(Action, true))!.Offer.Uid);
    }

    [Fact]
    public void AValuePastTheLinesTopIsAnOvermageAndOneWithinItIsNot()
    {
        var listing = Read(_amulet, Object(1, 2_000_000, 380, 60), Object(2, 1_000_000, 350, 60));

        Assert.Equal([new ExoStat(Vitality, false)], listing.Stats);
        Assert.Equal(1, listing.Cheapest(new ExoStat(Vitality, false))!.Offer.Uid);
        Assert.False(listing.Objects[1].HasExo);
    }

    [Fact]
    public void AnItemWhoseLineIsAMalusStillTakesItsExoAndTheMalusIsNoStat()
    {
        NaturalRange[] cloak = [.. _amulet, new(Action, -1, -1)];
        var listing = Read(cloak, Object(1, 3_000_000, 320, 50, action: 1), Object(2, 500_000, 320, 50, actionLoss: 1));

        Assert.True(ExoListing.CanExo(cloak, Action));
        Assert.False(ExoListing.CanExo(_amulet, Vitality));
        Assert.Equal([new ExoStat(Action, true)], listing.Objects[0].Stats);
        Assert.Empty(listing.Objects[1].Stats);
    }

    [Fact]
    public void TheRollIsTheMeanOfEachLinesPlaceBetweenItsBoundsClampedAtThem()
    {
        var listing = Read(_amulet, Object(1, 1, 325, 60), Object(2, 1, 280, 70));

        Assert.Equal(0.75, listing.Objects[0].Roll, 6);
        Assert.Equal(0.5, listing.Objects[1].Roll, 6);
    }

    [Fact]
    public void TheBaseIsTheCheapestObjectOfNoExoWithoutTheStatWhoseRollReachesTheLeastAsked()
    {
        var listing = Read(_amulet, Object(1, 100_000, 325, 50), Object(2, 400_000, 350, 60), Object(3, 50_000, 350, 60, action: 1));
        var exo = new ExoStat(Action, true);

        Assert.Equal(1, listing.Base(exo, 0.4)!.Offer.Uid);
        Assert.Equal(2, listing.Base(exo, 0.8)!.Offer.Uid);
        Assert.Null(listing.Base(exo, 1.01));
    }
}
