using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Market;
using D3B.Bot.Market;
using D3B.Bot.Tests.Runtime;
using D3B.Bot.Tests.Smithmagic;
using Microsoft.Extensions.Time.Testing;

namespace D3B.App.Tests.ViewModels.Market;

/// <summary>The three price trips of the craft and farming pages, a hundred items a press, the most valuable first (D601).</summary>
public sealed class PriceFetchesViewModelTests
{
    private readonly Localizer _localizer = new(Localizer.English);
    private readonly ProfitTestData.TestPriceTrips _trips = new();
    private readonly ProfitCharacterViewModel _character = new(TestPlay.Key, "Character", "", 200, 100, true, static _ => { });

    [Fact]
    public void ItemsWithoutAPriceComeFirstInTheirOrderThenTheMostValuable()
    {
        Assert.Equal([2, 4, 3, 1, 5], PriceFetchesViewModel.Ranked([(1, 10), (2, null), (3, 300), (4, null), (5, 1)]));
    }

    [Fact]
    public async Task APressTakesAHundredItemsAndTheNextTheRestUntilAllWereReadThenStartsAgain()
    {
        var fetches = new PriceFetchesViewModel(_localizer, new Toasts(), () => { });
        IReadOnlyList<int> all = [.. Enumerable.Range(1, 250)];

        fetches.Update(_trips, _character, [], all, "Nothing", all);

        Assert.Equal(Enumerable.Range(1, 100), fetches.Forced.Items);
        Assert.Equal(_localizer.Format("PriceFetchForcedTip", 100) + Environment.NewLine + _localizer.Format("PriceFetchCapped", 100, 250), fetches.Forced.Tip);

        await fetches.Forced.FetchCommand.ExecuteAsync(null);
        fetches.Update(_trips, _character, [], all, "Nothing", all);

        // The histories' button keeps its own turn: it starts from the most valuable.
        Assert.Equal(Enumerable.Range(101, 100), fetches.Forced.Items);
        Assert.Equal(Enumerable.Range(1, 100), fetches.Histories.Items);

        await fetches.Forced.FetchCommand.ExecuteAsync(null);
        fetches.Update(_trips, _character, [], all, "Nothing", all);

        Assert.Equal(Enumerable.Range(201, 50).Concat(Enumerable.Range(1, 50)), fetches.Forced.Items);

        await fetches.Forced.FetchCommand.ExecuteAsync(null);
        fetches.Update(_trips, _character, [], all, "Nothing", all);

        Assert.Equal(Enumerable.Range(1, 100), fetches.Forced.Items);
        Assert.Equal([ItemFetchMode.PricesForced, ItemFetchMode.PricesForced, ItemFetchMode.PricesForced], _trips.Asked.Select(asked => asked.Mode));
        Assert.Equal(100, _trips.Asked[^1].Items.Count);
    }

    [Fact]
    public async Task WhileATripGoesItSaysHowManyOfItsItemsWereReadAndOnceBackShowsThemAllAtOnce()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 2, 16, 8, 0, TimeSpan.Zero));
        var prices = new TestItemPrices();
        var book = new PriceBook(prices, null, time);
        var back = new TaskCompletionSource();
        var shown = -1;
        var fetches = new PriceFetchesViewModel(_localizer, null, () => shown = book.Version);
        IReadOnlyList<int> items = [1, 2, 3];

        // The third item was priced a second before the trip left: it is not one the trip read.
        prices.Set(3, 30, time.GetUtcNow());
        Assert.Equal(1, book.Version);
        time.Advance(TimeSpan.FromSeconds(1));
        _trips.Back = back.Task;
        fetches.Update(_trips, _character, items, items, "Nothing", items, book);

        var going = fetches.Prices.FetchCommand.ExecuteAsync(null);

        prices.Set(1, 10, time.GetUtcNow());
        prices.Set(2, 20, time.GetUtcNow());
        fetches.Update(_trips, _character, items, items, "Nothing", items, book);

        // The pages wait a few seconds before drawing again what a trip reads (D603).
        Assert.Equal(("2 / 3 read", true, false, 1), (fetches.Progress, fetches.IsFetching, fetches.Forced.CanFetch, book.Version));

        back.SetResult();
        await going;

        Assert.Equal(("", false, 3), (fetches.Progress, fetches.IsFetching, shown));
    }

    [Fact]
    public void EachSaysWhyItMayNotGo()
    {
        var fetches = new PriceFetchesViewModel(_localizer, null, () => { });

        (bool, string) Of(PriceFetchViewModel fetch)
        {
            return (fetch.CanFetch, fetch.Tip);
        }

        fetches.Update(null, _character, [1], [1], "Nothing", [1]);
        Assert.Equal((false, _localizer["ProfitFetchUnavailable"]), Of(fetches.Prices));

        fetches.Update(_trips, null, [1], [1], "Nothing", [1]);
        Assert.Equal((false, _localizer["ProfitFetchNoCharacter"]), Of(fetches.Histories));

        fetches.Update(_trips, _character, [], [1], "Nothing", [1]);
        Assert.Equal((false, "Nothing"), Of(fetches.Prices));
        Assert.Equal((true, _localizer.Format("PriceFetchForcedTip", 1)), Of(fetches.Forced));
        Assert.Equal((true, _localizer.Format("PriceFetchHistoriesTip", 1)), Of(fetches.Histories));

        fetches.Update(_trips, _character, [], [], "Nothing", []);
        Assert.Equal((false, _localizer["PriceFetchNoItems"]), Of(fetches.Forced));

        _trips.Block = "Busy";
        fetches.Update(_trips, _character, [1], [1], "Nothing", [1]);
        Assert.All([fetches.Prices, fetches.Forced, fetches.Histories], fetch => Assert.Equal((false, "Busy"), Of(fetch)));
    }
}
