using Avalonia.Headless;
using D3B.App.Localization;
using D3B.App.ViewModels.Farming;
using D3B.Bot.Market;
using Microsoft.Extensions.Time.Testing;

namespace D3B.App.Tests.ViewModels.Farming;

public sealed class FarmingViewModelTests : IDisposable
{
    private static readonly DateTimeOffset _now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private readonly ProfitTestData _data = new();
    private readonly FakeTimeProvider _time = new(_now);
    private readonly Localizer _localizer = new(Localizer.English);

    public FarmingViewModelTests()
    {
        _data.PriceTheCraft(_now);
    }

    public void Dispose()
    {
        _data.Dispose();
    }

    private static Task<T> OnTheUIThreadAsync<T>(Func<T> action)
    {
        return HeadlessUnitTestSession.GetOrStartForAssembly(typeof(FarmingViewModelTests).Assembly).Dispatch(action, TestContext.Current.CancellationToken);
    }

    private Task<List<string>> RankedAsync(Action<FarmingViewModel>? set = null)
    {
        return OnTheUIThreadAsync(() =>
        {
            var farming = new FarmingViewModel(_localizer);

            farming.Use(_data.Sources(_time));
            set?.Invoke(farming);

            return farming.Monsters.Select(monster => monster.Name).ToList();
        });
    }

    [Fact]
    public async Task TheMonstersAreRankedByWhatTheirDropsAreWorthOverAThousandFightsOfOneOfThem()
    {
        var (names, value, heading) = await OnTheUIThreadAsync(() =>
        {
            var farming = new FarmingViewModel(_localizer);

            farming.Use(_data.Sources(_time));

            return (farming.Monsters.Select(monster => monster.Name).ToList(), farming.Monsters[0].Value, farming.ValueHeading);
        });

        // The black gobbly: 490 wools at 23 and 170 leathers at 190; the gobball: 340 wools, 100 leathers and 14 horns at 640.
        Assert.Equal(["Black Gobbly", "Gobball", "Royal Gobball", "Blue Piwi", "Tofu"], names);
        Assert.Equal(_localizer.Format("KamasAmount", 43_570L), value);
        Assert.Equal(_localizer.Format("FarmingValueHeading", "1,000"), heading);
    }

    [Fact]
    public async Task MoreProspectingPassesTheRoyalGobballsHornThreshold()
    {
        Assert.Equal(["Royal Gobball", "Black Gobbly", "Gobball", "Blue Piwi", "Tofu"], await RankedAsync(farming => farming.ProspectingText = "200"));
    }

    [Fact]
    public async Task ADropUnderItsThresholdIsSaidSoAndOneWithConditionsIsLeftOut()
    {
        var (royal, gobball, tofu) = await OnTheUIThreadAsync(() =>
        {
            var farming = new FarmingViewModel(_localizer);

            farming.Use(_data.Sources(_time));

            return (farming.Monsters.Single(monster => monster.Name == "Royal Gobball"), farming.Monsters.Single(monster => monster.Name == "Gobball"), farming.Monsters.Single(monster => monster.Name == "Tofu"));
        });

        Assert.True(royal.Drops.Single(drop => drop.ItemId == ProfitTestData.Horn).IsUnderThreshold);
        Assert.DoesNotContain(gobball.Drops, drop => drop.ItemId == ProfitTestData.Horn);
        Assert.Equal(_localizer.Plural("FarmingUnpriced", 1), tofu.Unpriced);
    }

    [Fact]
    public async Task TheLevelsTheAreaAndTheSearchFilterTheMonsters()
    {
        Assert.Equal(["Gobball", "Blue Piwi", "Tofu"], await RankedAsync(farming => farming.MaxLevelText = "10"));
        Assert.Equal(["Gobball", "Tofu"], await RankedAsync(farming => farming.Areas.Single(area => area.Name == "Astrub").SelectCommand.Execute(null)));
        Assert.Equal(["Black Gobbly", "Gobball", "Royal Gobball"], await RankedAsync(farming => farming.Search = "wool"));
    }

    [Fact]
    public async Task AnArchmonsterIsHiddenUntilTheBoxIsUnchecked()
    {
        Assert.DoesNotContain("Gobbalix", await RankedAsync());
        Assert.Contains("Gobbalix", await RankedAsync(farming => farming.HideArchmonsters = false));
    }

    [Fact]
    public async Task AColumnPressedSortsByItAndPressedAgainTurnsTheOrder()
    {
        Assert.Equal(["Black Gobbly", "Blue Piwi", "Gobball", "Royal Gobball", "Tofu"], await RankedAsync(farming => farming.SortByCommand.Execute(FarmingSort.Name)));
        Assert.Equal(["Tofu", "Blue Piwi", "Royal Gobball", "Gobball", "Black Gobbly"], await RankedAsync(farming => farming.SortByCommand.Execute(FarmingSort.Value)));
    }

    [Fact]
    public async Task EachResourceGoesToTheMonsterThatDropsItTheMost()
    {
        var resources = await OnTheUIThreadAsync(() =>
        {
            var farming = new FarmingViewModel(_localizer);

            farming.Use(_data.Sources(_time));

            return farming.Resources.Select(resource => (resource.Name, resource.Monster)).ToList();
        });

        // The horn is gone: the gobball's has conditions, and the royal gobball's is out of reach at 100 prospecting.
        Assert.Equal(
            [("Gobball Leather", "Black Gobbly"), ("Gobball Wool", "Royal Gobball"), ("Piwi Feather", "Blue Piwi"), ("Tofu Beak", "Tofu")],
            resources);
    }

    [Fact]
    public async Task EachDropAndResourceSaysWhatTheMarketplaceSellsADayAndHowLongSellingWhatTheFightsBringTakes()
    {
        _data.SellTheResources(_now);

        var (black, resources, issues) = await OnTheUIThreadAsync(() =>
        {
            var farming = new FarmingViewModel(_localizer);

            farming.Use(_data.Sources(_time));

            return (farming.Monsters.Single(monster => monster.Name == "Black Gobbly"), farming.Resources, farming.Issues);
        });

        var wool = black.Drops.Single(drop => drop.ItemId == ProfitTestData.Wool).Volume;
        var leather = black.Drops.Single(drop => drop.ItemId == ProfitTestData.Leather).Volume;

        // 590 wools a day over 29.5 days gone by: 600 a day, which sells the 490 wools of 1 000 fights in 0.82 day.
        Assert.Equal(("600", _localizer.Format("FarmingDaysValue", "0.82"), false), (wool.SoldPerDay, wool.DaysToSell, wool.IsOversupplied));
        Assert.StartsWith(_localizer.Format("FarmingVolumeTip", "600", "600", "600", "—", "—", "").Split('\n')[0], wool.Tip, StringComparison.Ordinal);
        Assert.Equal(30, wool.Days.Count);

        // One leather a day: the 170 of the fights take 167 days, past the week the page allows.
        Assert.Equal((_localizer.Format("FarmingDaysValue", "167"), true), (leather.DaysToSell, leather.IsOversupplied));

        var beak = resources.Single(resource => resource.ItemId == ProfitTestData.Beak).Volume;
        var feather = resources.Single(resource => resource.ItemId == ProfitTestData.Feather).Volume;

        Assert.Equal(("0", "∞", true), (beak.SoldPerDay, beak.DaysToSell, beak.IsOversupplied));
        Assert.Equal(("—", "—", true), (feather.SoldPerDay, feather.DaysToSell, feather.IsUnknown));
        Assert.Contains(_localizer.Plural("ProfitHistoriesMissing", 1), issues, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheResourcesSortByWhatTheMarketplaceSellsAndByTheDaysToSellThoseWithoutAHistoryLast()
    {
        _data.SellTheResources(_now);

        Task<List<string>> SortedAsync(params FarmingResourceSort[] presses)
        {
            return OnTheUIThreadAsync(() =>
            {
                var farming = new FarmingViewModel(_localizer);

                farming.Use(_data.Sources(_time));

                foreach (var press in presses)
                    farming.SortResourcesByCommand.Execute(press);

                return farming.Resources.Select(resource => resource.Name).ToList();
            });
        }

        Assert.Equal(["Gobball Wool", "Gobball Leather", "Tofu Beak", "Piwi Feather"], await SortedAsync(FarmingResourceSort.Volume));
        Assert.Equal(["Tofu Beak", "Gobball Leather", "Gobball Wool", "Piwi Feather"], await SortedAsync(FarmingResourceSort.DaysToSell));
        Assert.Equal(["Gobball Wool", "Gobball Leather", "Tofu Beak", "Piwi Feather"], await SortedAsync(FarmingResourceSort.DaysToSell, FarmingResourceSort.DaysToSell));

        // The worth's ranking is the page's own, whatever the resources' order.
        Assert.Equal(["Gobball Leather", "Gobball Wool", "Piwi Feather", "Tofu Beak"], await SortedAsync(FarmingResourceSort.Volume, FarmingResourceSort.Value));
        Assert.Equal(["Black Gobbly", "Gobball", "Royal Gobball", "Blue Piwi", "Tofu"], await RankedAsync(farming => farming.SortResourcesByCommand.Execute(FarmingResourceSort.DaysToSell)));
    }

    [Fact]
    public async Task AnItemLackingOnlyItsSalesHistoryCountsInTheMissingNotice()
    {
        var asked = await OnTheUIThreadAsync(() =>
        {
            _data.Price(ProfitTestData.Feather, _now, new LotPrice(1, 25));
            _data.Price(ProfitTestData.Beak, _now, new LotPrice(1, 60));
            _data.Price(ProfitTestData.Horn, _now, new LotPrice(1, 640));
            _data.SellTheResources(_now);

            var farming = new FarmingViewModel(_localizer);

            farming.Use(_data.Sources(_time));

            return farming.Issues;
        });

        // Every price is known and recent: only the feather's history is missing.
        Assert.Equal(_localizer.Plural("ProfitHistoriesMissing", 1), asked);
    }

    [Fact]
    public async Task EachFetchTakesTheShownDropsWithoutAPriceFirstThenTheMostValuable()
    {
        _data.SellTheResources(_now);

        var (prices, forced, histories, tip) = await OnTheUIThreadAsync(() =>
        {
            var farming = new FarmingViewModel(_localizer);

            farming.Use(_data.Sources(_time));

            return (farming.Fetches.Prices.Items, farming.Fetches.Forced.Items, farming.Fetches.Histories.Items, farming.Fetches.Forced.Tip);
        });

        // The beak has no price, the feather no history; the rest is fresh. Worth over 1 000 fights, for the monster each is
        // worth most to: 170 leathers 32 300, 800 wools of the royal gobball 18 400, the piwi's feathers under 10 000.
        Assert.Equal([ProfitTestData.Beak, ProfitTestData.Feather], prices);
        Assert.Equal([ProfitTestData.Beak, ProfitTestData.Leather, ProfitTestData.Wool, ProfitTestData.Feather], forced);
        Assert.Equal(forced, histories);
        Assert.Equal(_localizer["ProfitFetchNoCharacter"], tip);
    }

    [Fact]
    public async Task WithoutDropsInThePackThePageAsksToUpdateTheGameData()
    {
        var farming = await OnTheUIThreadAsync(() =>
        {
            var page = new FarmingViewModel(_localizer);

            page.Use(_data.Sources(_time) with { Drops = null });

            return page;
        });

        Assert.False(farming.IsAvailable);
        Assert.Equal(_localizer["FarmingNoDrops"], farming.Unavailable);
    }
}
