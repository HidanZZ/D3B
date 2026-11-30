using Avalonia.Headless;
using D3B.App.Localization;
using D3B.App.ViewModels.Crafting;
using D3B.Bot.Crafting;
using D3B.Bot.Market;
using Microsoft.Extensions.Time.Testing;

namespace D3B.App.Tests.ViewModels.Crafting;

public sealed class CraftViewModelTests : IDisposable
{
    private static readonly DateTimeOffset _now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private readonly ProfitTestData _data = new();
    private readonly FakeTimeProvider _time = new(_now);
    private readonly Localizer _localizer = new(Localizer.English);

    public void Dispose()
    {
        _data.Dispose();
    }

    private static Task<T> OnTheUIThreadAsync<T>(Func<T> action)
    {
        return HeadlessUnitTestSession.GetOrStartForAssembly(typeof(CraftViewModelTests).Assembly).Dispatch(action, TestContext.Current.CancellationToken);
    }

    private string Kamas(long kamas)
    {
        return _localizer.Format("KamasAmount", kamas);
    }

    private CraftViewModel Shown()
    {
        var craft = new CraftViewModel(_localizer);

        craft.Use(_data.Sources(_time));
        craft.Show(ProfitTestData.Headgear);

        return craft;
    }

    [Fact]
    public async Task EachIngredientIsHadTheCheaperWayAndTheCraftSumsThem()
    {
        _data.PriceTheCraft(_now);

        var (rows, total, profit, roi) = await OnTheUIThreadAsync(() =>
        {
            var craft = Shown();

            return (craft.Rows.Select(row => (row.Name, row.Choice, row.Cost)).ToList(), craft.Total, craft.Profit, craft.Roi);
        });

        // 4 wools 120, 2 leathers 420, 3 threads crafted of 6 wools and 3 feathers 255 rather than bought 420, a horn 640.
        Assert.Equal(
            [
                ("Gobball Wool", CraftChoice.Buy, Kamas(120)),
                ("Gobball Leather", CraftChoice.Buy, Kamas(420)),
                ("Wool Thread", CraftChoice.Craft, Kamas(255)),
                ("Gobball Wool", CraftChoice.Buy, Kamas(180)),
                ("Piwi Feather", CraftChoice.Buy, Kamas(75)),
                ("Gobball Horn", CraftChoice.Buy, Kamas(640)),
            ],
            rows);
        Assert.Equal(Kamas(1_435), total);
        Assert.Equal("+" + Kamas(2_900 - 1_435), profit);
        Assert.Equal(_localizer.Format("CraftRoi", (1_465.0 / 1_435).ToString("P0", _localizer.Culture)), roi);
    }

    [Fact]
    public async Task AnIngredientAlwaysBoughtIsBoughtAndItsRecipeFolds()
    {
        _data.PriceTheCraft(_now);

        var (rows, total) = await OnTheUIThreadAsync(() =>
        {
            var craft = Shown();

            craft.Rows.Single(row => row.ItemId == ProfitTestData.Thread).AlwaysBuyCommand.Execute(null);

            return (craft.Rows.Select(row => row.Name).ToList(), craft.Total);
        });

        Assert.Equal(["Gobball Wool", "Gobball Leather", "Wool Thread", "Gobball Horn"], rows);
        Assert.Equal(Kamas(120 + 420 + 420 + 640), total);
    }

    [Fact]
    public async Task TheRowSaysItsLotsLargestFirstExactlyTheQuantity()
    {
        _data.PriceTheCraft(_now);

        var tip = await OnTheUIThreadAsync(() =>
        {
            var craft = Shown();

            craft.QuantityText = "18";

            // 72 wools: 7 lots of 10 and 2 of 1, never a lot of 100.
            return craft.Rows.First(row => row.ItemId == ProfitTestData.Wool).Tip;
        });

        Assert.StartsWith(_localizer.Format("CraftLotsTip", $"7 × 10 + 2 × 1 = {Kamas(1_810)}"), tip, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnIngredientWithoutAPriceIsListedAndTheTotalIsALeastAmount()
    {
        _data.Price(ProfitTestData.Wool, _now, new LotPrice(1, 30));
        _data.Price(ProfitTestData.Leather, _now, new LotPrice(1, 210));
        _data.Price(ProfitTestData.Thread, _now, new LotPrice(1, 140));
        _data.Price(ProfitTestData.Feather, _now, new LotPrice(1, 25));
        _data.Price(ProfitTestData.Headgear, _now, new LotPrice(1, 2_900));

        var craft = await OnTheUIThreadAsync(Shown);

        Assert.Equal(_localizer.Format("CraftAtLeast", Kamas(795)), craft.Total);
        Assert.True(craft.IsIncomplete);
        Assert.Equal("—", craft.Profit);
        Assert.Equal(ProfitTestData.Horn, Assert.Single(craft.Issues).ItemId);
        Assert.Equal(CraftChoice.Missing, craft.Rows.Single(row => row.ItemId == ProfitTestData.Horn).Choice);
    }

    [Fact]
    public async Task AnOldPriceIsListedAsSuch()
    {
        _data.PriceTheCraft(_now);

        var issues = await OnTheUIThreadAsync(() => Shown().Issues);

        var horn = Assert.Single(issues);

        Assert.Equal(ProfitTestData.Horn, horn.ItemId);
        Assert.False(horn.IsMissing);
    }

    [Fact]
    public async Task WithoutRecipesInThePackThePageAsksToUpdateTheGameData()
    {
        var craft = await OnTheUIThreadAsync(() =>
        {
            var page = new CraftViewModel(_localizer);

            page.Use(_data.Sources(_time) with { Recipes = null });

            return page;
        });

        Assert.False(craft.IsAvailable);
        Assert.Equal(_localizer["CraftNoRecipes"], craft.Unavailable);
    }

    [Fact]
    public async Task TheSearchFindsTheItemsWithARecipeByName()
    {
        var names = await OnTheUIThreadAsync(() =>
        {
            var craft = new CraftViewModel(_localizer);

            craft.Use(_data.Sources(_time));
            craft.Search = "thread";

            return craft.Results.Select(result => result.Name).ToList();
        });

        Assert.Equal(["Wool Thread"], names);
    }
}
