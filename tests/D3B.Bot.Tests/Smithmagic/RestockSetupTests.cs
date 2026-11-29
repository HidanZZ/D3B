using System.Collections.Immutable;
using D3B.Bot.Market;
using D3B.Bot.Smithmagic;
using D3B.Data.Tests;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>A setup's restock: off unless turned on, its caps, its reorder point and the lot it buys by (D594).</summary>
public sealed class RestockSetupTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public void ASetupSavedBeforeRestocksNothing()
    {
        var folder = _directory.Combine("smithmagic");

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "8253.json"), """{ "ItemId": 8253, "Lines": [], "Run": "Standard", "MaxKamas": 50000 }""");

        var read = new SmithmagicSetups(folder).Find(8_253)!;

        Assert.False(read.Restock.Enabled);
        Assert.Equal((100, RestockPrice.Auto, 20, 100_000L), (read.Restock.Quantity, read.Restock.Price, read.Restock.Margin, read.Restock.SpendLimit));
    }

    [Fact]
    public void ARestockSavedIsReadBackWhole()
    {
        var folder = _directory.Combine("smithmagic");
        var restock = new RestockSetup { Enabled = true, Quantity = 60, Price = RestockPrice.Fixed, Margin = 35, Caps = ImmutableSortedDictionary<int, long>.Empty.Add(1_548, 1_200), SpendLimit = 250_000 };

        new SmithmagicSetups(folder).Save(new SmithmagicSetup { ItemId = 8_253, Restock = restock });

        var read = new SmithmagicSetups(folder).Find(8_253)!;

        Assert.Equal(restock, read.Restock);
        Assert.Equal(1_200, read.Restock.Caps[1_548]);
    }

    [Theory]
    [InlineData(1_000, 20, 1_200L)]
    [InlineData(1_001, 0, 1_001L)]
    [InlineData(250, 50, 375L)]
    public void AnAutomaticCapIsTheKnownPricePlusItsMargin(long known, int margin, long cap)
    {
        Assert.Equal(cap, new RestockSetup { Margin = margin }.MaxUnitPrice(1_548, known));
    }

    [Fact]
    public void ARuneOfNoKnownPriceIsNotCappedAutomaticallyAndOneWithNoCapSetIsNotCappedByHand()
    {
        var caps = new RestockSetup { Price = RestockPrice.Fixed, Caps = ImmutableSortedDictionary<int, long>.Empty.Add(1_548, 900) };

        Assert.Null(new RestockSetup().MaxUnitPrice(1_548, null));
        Assert.Equal(900, caps.MaxUnitPrice(1_548, 5_000));
        Assert.Null(caps.MaxUnitPrice(1_550, 5_000));
    }

    [Theory]
    [InlineData(100, 20)]
    [InlineData(12, 2)]
    [InlineData(3, 1)]
    public void ARuneIsRestockedBelowAFifthOfItsQuantity(int quantity, int point)
    {
        Assert.Equal(point, new RestockSetup { Quantity = quantity }.ReorderPoint);
    }

    [Fact]
    public void TheLotChosenReachesTheQuantityForTheFewestKamasWithinTheCap()
    {
        MarketLot[] lots = [new(1, 1_100, 1), new(10, 10_500, 1), new(100, 100_000, 1)];

        // 100 lacking: ten tens cost 105,000, a hundred 100,000. 30 lacking: three tens cost 31,500, a hundred 100,000.
        Assert.Equal((lots[2], 1), RestockLots.Choose(lots, 100, 1_200));
        Assert.Equal((lots[1], 3), RestockLots.Choose(lots, 30, 1_200));
        Assert.Equal((lots[0], 5), RestockLots.Choose(lots, 5, 1_200));

        // Above the cap of 1,060 a rune, the lot of one is left out.
        Assert.Equal((lots[1], 1), RestockLots.Choose(lots, 5, 1_060));
        Assert.Null(RestockLots.Choose(lots, 30, 999));
        Assert.Null(RestockLots.Choose(lots, 0, 1_200));
    }
}
