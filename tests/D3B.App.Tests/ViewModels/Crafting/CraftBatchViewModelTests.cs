using Avalonia.Headless;
using D3B.App.Localization;
using D3B.App.ViewModels.Crafting;
using D3B.Bot.Market;
using Microsoft.Extensions.Time.Testing;

namespace D3B.App.Tests.ViewModels.Crafting;

/// <summary>The craft page's batch (D602): every craft the filters keep, costed as one item's tab costs it, sorted by any column.</summary>
public sealed class CraftBatchViewModelTests : IDisposable
{
    private const int RoyalRing = ProfitTestData.RoyalRing;
    private const int GloursRing = ProfitTestData.GloursRing;
    private const int CracklerAmulet = ProfitTestData.CracklerAmulet;
    private const int SramAmulet = ProfitTestData.SramAmulet;
    private const int TofuRing = ProfitTestData.TofuRing;

    private static readonly DateTimeOffset _now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private readonly ProfitTestData _data = new();
    private readonly FakeTimeProvider _time = new(_now);
    private readonly Localizer _localizer = new(Localizer.English);

    public CraftBatchViewModelTests()
    {
        _data.PriceTheCraft(_now);
        _data.PriceTheBatch(_now);
        _data.SellTheBatch(_now);
    }

    public void Dispose()
    {
        _data.Dispose();
    }

    private static Task<T> OnTheUIThreadAsync<T>(Func<T> action)
    {
        return HeadlessUnitTestSession.GetOrStartForAssembly(typeof(CraftBatchViewModelTests).Assembly).Dispatch(action, TestContext.Current.CancellationToken);
    }

    private static List<int> Shown(CraftViewModel craft)
    {
        return [.. craft.Batch.Rows.Select(row => row.ItemId)];
    }

    private string Kamas(long kamas)
    {
        return _localizer.Format("KamasAmount", kamas);
    }

    private CraftViewModel Batch(CraftBatchFilter? filter = null, Action<CraftBatchFilter>? changed = null)
    {
        var craft = new CraftViewModel(_localizer, null, filter, changed);

        craft.Use(_data.Sources(_time));
        craft.ShowTabCommand.Execute(CraftTab.Batch);

        return craft;
    }

    // The owner's example: the rings and amulets of levels 190 to 200.
    private CraftViewModel RingsAndAmulets()
    {
        var craft = Batch();

        craft.Batch.Chips.Single(chip => chip.Name == "Ring").SelectCommand.Execute(null);
        craft.Batch.Chips.Single(chip => chip.Name == "Amulet").SelectCommand.Execute(null);
        craft.Batch.MinLevelText = "190";
        craft.Batch.MaxLevelText = "200";

        return craft;
    }

    [Fact]
    public async Task TheTypesAndTheLevelsKeepOnlyTheRingsAndAmuletsBetweenThem()
    {
        var (shown, summary, typesText) = await OnTheUIThreadAsync(() =>
        {
            var craft = RingsAndAmulets();

            return (Shown(craft).Order().ToList(), craft.Batch.Summary, craft.Batch.TypesText);
        });

        // The level-150 amulet and the belt are left out.
        Assert.Equal([ProfitTestData.RoyalRing, ProfitTestData.GloursRing, ProfitTestData.CracklerAmulet, ProfitTestData.SramAmulet, ProfitTestData.TofuRing], shown);
        Assert.Equal(_localizer.Plural("CraftBatchSummary", 5), summary);
        Assert.Equal("Amulet, Ring", typesText);
    }

    [Fact]
    public async Task TheProfessionKeepsOnlyItsCrafts()
    {
        var shown = await OnTheUIThreadAsync(() =>
        {
            var craft = Batch();

            craft.Batch.Jobs.Single(job => job.Name == "Tailor").SelectCommand.Execute(null);

            return Shown(craft).Order().ToList();
        });

        Assert.Equal([ProfitTestData.Headgear, ProfitTestData.Thread, ProfitTestData.GobballBelt], shown);
    }

    [Fact]
    public async Task TheSearchKeepsTheItemsWhoseNameHoldsIt()
    {
        var shown = await OnTheUIThreadAsync(() =>
        {
            var craft = Batch();

            craft.Batch.Search = "ring";

            return Shown(craft).Order().ToList();
        });

        Assert.Equal([ProfitTestData.RoyalRing, ProfitTestData.GloursRing, ProfitTestData.TofuRing], shown);
    }

    [Fact]
    public async Task OnlyTheItemsWithAKnownSalePriceAreKeptWhenAsked()
    {
        var shown = await OnTheUIThreadAsync(() =>
        {
            var craft = RingsAndAmulets();

            craft.Batch.OnlyPriced = true;

            return Shown(craft);
        });

        Assert.DoesNotContain(ProfitTestData.SramAmulet, shown);
        Assert.Equal(4, shown.Count);
    }

    [Fact]
    public async Task ARowSaysTheCostThePriceTheProfitTheMarginAndTheSales()
    {
        var (royal, sram, tofu) = await OnTheUIThreadAsync(() =>
        {
            var rows = RingsAndAmulets().Batch.Rows;

            return (rows.Single(row => row.ItemId == ProfitTestData.RoyalRing), rows.Single(row => row.ItemId == ProfitTestData.SramAmulet), rows.Single(row => row.ItemId == ProfitTestData.TofuRing));
        });

        // 10 wools in a lot of 10, 250, and 2 horns at 640: 1 530 for a ring sold 2 000.
        Assert.Equal(
            (Kamas(1_530), Kamas(2_000), "+" + Kamas(470), (470.0 / 1_530).ToString("P0", _localizer.Culture), "3", "14", "60", "Ring", "195"),
            (royal.Cost, royal.Sell, royal.Profit, royal.Margin, royal.SoldDay, royal.SoldWeek, royal.SoldMonth, royal.Type, royal.Level));
        Assert.True(royal.IsProfitable);
        Assert.False(royal.IsIncomplete);

        Assert.Equal(("—", "—", "—", "—", "—"), (sram.Sell, sram.Profit, sram.Margin, sram.SoldMonth, sram.SoldDay));
        Assert.True(sram.IsUnpriced);
        Assert.True(sram.IsUnknownSales);

        // The beaks have no price: the cost is the wool's alone, a least amount.
        Assert.Equal((_localizer.Format("CraftAtLeast", Kamas(30)), _localizer.Plural("CraftBatchMissing", 1), "—"), (tofu.Cost, tofu.Missing, tofu.Profit));
        Assert.True(tofu.IsIncomplete);
    }

    [Fact]
    public async Task ACraftThatLosesSaysItsLoss()
    {
        var glours = await OnTheUIThreadAsync(() => RingsAndAmulets().Batch.Rows.Single(row => row.ItemId == ProfitTestData.GloursRing));

        // 3 leathers at 210 for a ring sold 600.
        Assert.Equal((Kamas(630), Kamas(-30)), (glours.Cost, glours.Profit));
        Assert.True(glours.IsLoss);
    }

    [Theory]
    [InlineData(nameof(CraftBatchSort.Profit), new[] { CracklerAmulet, RoyalRing, GloursRing, SramAmulet, TofuRing }, new[] { GloursRing, RoyalRing, CracklerAmulet, SramAmulet, TofuRing })]
    [InlineData(nameof(CraftBatchSort.Name), new[] { CracklerAmulet, GloursRing, RoyalRing, SramAmulet, TofuRing }, new[] { RoyalRing, GloursRing, CracklerAmulet, TofuRing, SramAmulet })]
    [InlineData(nameof(CraftBatchSort.Level), new[] { CracklerAmulet, RoyalRing, GloursRing, TofuRing, SramAmulet }, new[] { GloursRing, RoyalRing, CracklerAmulet, SramAmulet, TofuRing })]
    [InlineData(nameof(CraftBatchSort.Type), new[] { CracklerAmulet, GloursRing, RoyalRing, SramAmulet, TofuRing }, new[] { GloursRing, RoyalRing, CracklerAmulet, TofuRing, SramAmulet })]
    [InlineData(nameof(CraftBatchSort.Cost), new[] { RoyalRing, GloursRing, CracklerAmulet, SramAmulet, TofuRing }, new[] { CracklerAmulet, GloursRing, RoyalRing, SramAmulet, TofuRing })]
    [InlineData(nameof(CraftBatchSort.Sell), new[] { CracklerAmulet, RoyalRing, GloursRing, TofuRing, SramAmulet }, new[] { GloursRing, RoyalRing, CracklerAmulet, TofuRing, SramAmulet })]
    [InlineData(nameof(CraftBatchSort.Margin), new[] { CracklerAmulet, RoyalRing, GloursRing, SramAmulet, TofuRing }, new[] { GloursRing, RoyalRing, CracklerAmulet, SramAmulet, TofuRing })]
    [InlineData(nameof(CraftBatchSort.SoldDay), new[] { GloursRing, RoyalRing, CracklerAmulet, TofuRing, SramAmulet }, new[] { CracklerAmulet, RoyalRing, GloursRing, TofuRing, SramAmulet })]
    [InlineData(nameof(CraftBatchSort.SoldWeek), new[] { GloursRing, RoyalRing, CracklerAmulet, TofuRing, SramAmulet }, new[] { CracklerAmulet, RoyalRing, GloursRing, TofuRing, SramAmulet })]
    [InlineData(nameof(CraftBatchSort.SoldMonth), new[] { GloursRing, RoyalRing, CracklerAmulet, TofuRing, SramAmulet }, new[] { CracklerAmulet, RoyalRing, GloursRing, TofuRing, SramAmulet })]
    public async Task EachColumnSortsBothWaysTheRowsLackingACostOrAPriceLast(string column, int[] first, int[] again)
    {
        var sort = Enum.Parse<CraftBatchSort>(column);

        var (once, twice) = await OnTheUIThreadAsync(() =>
        {
            var craft = RingsAndAmulets();

            // The profit is the order the page starts in: its heading turns it.
            if (sort is not CraftBatchSort.Profit)
                craft.Batch.SortByCommand.Execute(sort);

            var once = Shown(craft);

            craft.Batch.SortByCommand.Execute(sort);

            return (once, Shown(craft));
        });

        Assert.Equal(first, once);
        Assert.Equal(again, twice);
    }

    [Fact]
    public async Task ASortTheAppNoLongerHasGivesTheProfitOrderBack()
    {
        // The profit a day, the eleventh column, was removed (D603): an app.json may still remember it.
        var (sort, ascending, shown) = await OnTheUIThreadAsync(() =>
        {
            var craft = Batch(new CraftBatchFilter { Types = [ProfitTestData.Amulet, ProfitTestData.Ring], MinLevel = 190, Sort = (CraftBatchSort)10, Ascending = true });

            return (craft.Batch.Sort, craft.Batch.IsAscending, Shown(craft));
        });

        Assert.Equal((CraftBatchSort.Profit, false), (sort, ascending));
        Assert.Equal([CracklerAmulet, RoyalRing, GloursRing, SramAmulet, TofuRing], shown);
    }

    [Fact]
    public async Task APriceRecordedSoonAfterAnotherShowsOnlyOnceAFewSecondsPassed()
    {
        // A trip records a price or a history about every half second: drawing the rows again at each kept the app busy (D603).
        var (first, held, later) = await OnTheUIThreadAsync(() =>
        {
            var craft = RingsAndAmulets();

            string Sell()
            {
                craft.Refresh(null);

                return craft.Batch.Rows.Single(row => row.ItemId == RoyalRing).Sell;
            }

            _data.Price(RoyalRing, _now, new LotPrice(1, 2_100));

            var first = Sell();

            _data.Price(RoyalRing, _now, new LotPrice(1, 2_200));
            _time.Advance(TimeSpan.FromSeconds(2));

            var held = Sell();

            _time.Advance(TimeSpan.FromSeconds(1));

            return (first, held, Sell());
        });

        Assert.Equal((Kamas(2_100), Kamas(2_100), Kamas(2_200)), (first, held, later));
    }

    [Fact]
    public async Task EachTripTakesItsList()
    {
        var (prices, forced, histories) = await OnTheUIThreadAsync(() =>
        {
            var fetches = RingsAndAmulets().Batch.Fetches;

            return (fetches.Prices.Items, fetches.Forced.Items, fetches.Histories.Items);
        });

        // The prices: the Sram amulet and the beaks have none, the horns' are three days old; the Sram amulet has no history.
        Assert.Equal([ProfitTestData.SramAmulet, ProfitTestData.Beak, ProfitTestData.Horn], prices);

        // Every one again: the items and their ingredients, those without a price first.
        Assert.Equal([ProfitTestData.SramAmulet, ProfitTestData.Beak], forced.Take(2));
        Assert.Equal(
            new[] { ProfitTestData.RoyalRing, ProfitTestData.GloursRing, ProfitTestData.CracklerAmulet, ProfitTestData.SramAmulet, ProfitTestData.TofuRing, ProfitTestData.Wool, ProfitTestData.Horn, ProfitTestData.Leather, ProfitTestData.Thread, ProfitTestData.Feather, ProfitTestData.Beak }.Order(),
            forced.Order());

        // The histories: the items alone, the unpriced first, then the dearest.
        Assert.Equal([ProfitTestData.SramAmulet, ProfitTestData.CracklerAmulet, ProfitTestData.RoyalRing, ProfitTestData.TofuRing, ProfitTestData.GloursRing], histories);
    }

    [Fact]
    public async Task ARowOpensItsCraftOnTheOtherTab()
    {
        var (tab, item) = await OnTheUIThreadAsync(() =>
        {
            var craft = RingsAndAmulets();

            craft.Batch.Rows.Single(row => row.ItemId == ProfitTestData.CracklerAmulet).OpenCommand.Execute(null);

            return (craft.Tab, craft.Item?.ItemId);
        });

        Assert.Equal((CraftTab.Item, ProfitTestData.CracklerAmulet), (tab, item));
    }

    [Fact]
    public async Task TheFiltersAndTheSortAreRememberedAndComeBack()
    {
        CraftBatchFilter? remembered = null;

        var (shown, chips) = await OnTheUIThreadAsync(() =>
        {
            var first = Batch(null, filter => remembered = filter);

            first.Batch.Chips.Single(chip => chip.Name == "Ring").SelectCommand.Execute(null);
            first.Batch.MinLevelText = "195";
            first.Batch.SortByCommand.Execute(CraftBatchSort.SoldMonth);

            var again = Batch(remembered);

            return (Shown(again), again.Batch.Chips.Where(chip => chip.IsSelected).Select(chip => chip.Name).ToList());
        });

        Assert.Equal(new CraftBatchFilter { Types = remembered!.Types, MinLevel = 195, Sort = CraftBatchSort.SoldMonth }, remembered);
        Assert.Equal([ProfitTestData.Ring], remembered.Types);
        Assert.Equal([ProfitTestData.RoyalRing, ProfitTestData.TofuRing], shown);
        Assert.Equal(["Ring"], chips);
    }
}
