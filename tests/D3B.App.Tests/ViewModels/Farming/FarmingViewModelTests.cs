using Avalonia.Headless;
using D3B.App.Localization;
using D3B.App.ViewModels.Farming;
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
