using System.Collections.Immutable;
using D3B.Bot.Smithmagic;
using D3B.Data.Tests;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>A setup's restock: off unless turned on, its caps, and the lot each rune is bought by (D621, D623).</summary>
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
        Assert.Equal((RestockPrice.Auto, 20, 100_000L), (read.Restock.Price, read.Restock.Margin, read.Restock.SpendLimit));
        Assert.Equal(10, read.Restock.LotOf(1_548));
        Assert.Equal(RestockSetup.DefaultTopUpBelow, read.Restock.TopUpBelow);
    }

    [Fact]
    public void ARestockSavedWithAQuantityBeforeLotsReadsWithEveryRuneByTheDefaultLotAndKeepsTheRest()
    {
        var folder = _directory.Combine("smithmagic");

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "8253.json"), """
            {
              "ItemId": 8253,
              "Lines": [ { "Characteristic": 11, "Floor": 19, "Ignored": false } ],
              "Run": "Exo",
              "MaxKamas": 50000,
              "Pace": "X2",
              "Restock": { "Enabled": true, "Quantity": 60, "Price": "Fixed", "Margin": 35, "Caps": { "1548": 1200 }, "SpendLimit": 250000 },
              "RefreshPrices": false,
              "PricesMaxHours": 6
            }
            """);

        var read = new SmithmagicSetups(folder).Find(8_253)!;

        Assert.Equal((true, RestockPrice.Fixed, 35, 250_000L, 1_200L), (read.Restock.Enabled, read.Restock.Price, read.Restock.Margin, read.Restock.SpendLimit, read.Restock.Caps[1_548]));
        Assert.Empty(read.Restock.Lots);
        Assert.Equal((10, 10), (read.Restock.LotOf(1_548), read.Restock.LotOf(1_550)));

        // Saved before D644, the restock tops up under a quarter of a lot.
        Assert.Equal(25, read.Restock.TopUpBelow);
        Assert.Equal((SmithmagicRun.Exo, 50_000L, SmithmagicPace.X2, false, 6), (read.Run, read.MaxKamas!.Value, read.Pace, read.RefreshPrices, read.PricesMaxHours));
        Assert.Equal(new RuneLine { Characteristic = 11, Floor = 19 }, Assert.Single(read.Lines));
    }

    [Fact]
    public void ARestockSavedIsReadBackWhole()
    {
        var folder = _directory.Combine("smithmagic");
        var restock = new RestockSetup
        {
            Enabled = true,
            Lots = ImmutableSortedDictionary<int, int>.Empty.Add(1_548, 100).Add(1_550, 1),
            Price = RestockPrice.Fixed,
            Margin = 35,
            Caps = ImmutableSortedDictionary<int, long>.Empty.Add(1_548, 1_200),
            SpendLimit = 250_000,
            TopUpBelow = 40,
        };

        new SmithmagicSetups(folder).Save(new SmithmagicSetup { ItemId = 8_253, Restock = restock });

        var read = new SmithmagicSetups(folder).Find(8_253)!;

        Assert.Equal(restock, read.Restock);
        Assert.Equal((100, 1, 10), (read.Restock.LotOf(1_548), read.Restock.LotOf(1_550), read.Restock.LotOf(1_554)));
    }

    [Fact]
    public void ALotOfAnotherSizeThanOneTenOrAHundredIsBoughtByTen()
    {
        var restock = new RestockSetup { Lots = ImmutableSortedDictionary<int, int>.Empty.Add(1_548, 1_000).Add(1_550, 7) };

        Assert.Equal((10, 10), (restock.LotOf(1_548), restock.LotOf(1_550)));
    }

    [Theory]
    [InlineData(1_000, 20, 1_200L)]
    [InlineData(1_001, 0, 1_001L)]
    [InlineData(250, 50, 375L)]
    public void AnAutomaticCapIsThePricePlusItsMargin(long known, int margin, long cap)
    {
        Assert.Equal(cap, new RestockSetup { Margin = margin }.MaxUnitPrice(1_548, known));
    }

    [Fact]
    public void ARuneOfNoPriceIsNotCappedAutomaticallyAndOneWithNoCapSetIsNotCappedByHand()
    {
        var caps = new RestockSetup { Price = RestockPrice.Fixed, Caps = ImmutableSortedDictionary<int, long>.Empty.Add(1_548, 900) };

        Assert.Null(new RestockSetup().MaxUnitPrice(1_548, null));
        Assert.Equal(900, caps.MaxUnitPrice(1_548, 5_000));
        Assert.Null(caps.MaxUnitPrice(1_550, 5_000));
    }
}
