using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Market;
using D3B.Bot.Market;
using D3B.Bot.Tests.Runtime;
using D3B.Bot.Tests.Smithmagic;
using Microsoft.Extensions.Time.Testing;

namespace D3B.App.Tests.ViewModels.Market;

/// <summary>The three price trips of the craft and farming pages, every item of a list on one trip, the most valuable first, which a press can stop (D626, D629).</summary>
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
    public async Task AWholeListOf250ItemsIsFetchedOnOneTripAndTheNextPressTakesItWholeAgain()
    {
        var fetches = new PriceFetchesViewModel(_localizer, new Toasts(), () => { });
        IReadOnlyList<int> all = [.. Enumerable.Range(1, 250)];

        fetches.Update(_trips, _character, [], all, "Nothing", all);

        Assert.Equal(all, fetches.Forced.Items);

        await fetches.Forced.FetchCommand.ExecuteAsync(null);
        fetches.Update(_trips, _character, [], all, "Nothing", all);

        // No turn to take: the list read whole is offered whole, in its order, the histories' too.
        Assert.Equal(all, fetches.Forced.Items);
        Assert.Equal(all, fetches.Histories.Items);
        Assert.Equal(all, Assert.Single(_trips.Asked).Items);
        Assert.Equal(ItemFetchMode.PricesForced, _trips.Asked[0].Mode);
    }

    [Fact]
    public void EachTipSaysHowManyItemsAndAboutHowLongTheyTakeAtThePaceChosen()
    {
        var fetches = new PriceFetchesViewModel(_localizer, null, () => { });
        IReadOnlyList<int> all = [.. Enumerable.Range(1, 600)];
        IReadOnlyList<int> few = [.. Enumerable.Range(1, 30)];

        // The normal pace: 1.12 s an item, 672 s for 600.
        fetches.Update(_trips, _character, few, all, "Nothing", all);

        Assert.Equal(_localizer.Format("PriceFetchForcedTip", 600) + Environment.NewLine + "600 items, about 11 min", fetches.Forced.Tip);
        Assert.Equal(_localizer.Format("ProfitFetchTip", 30) + Environment.NewLine + "30 items, about 34 s", fetches.Prices.Tip);

        // The fastest pace: 0.36 s an item, 216 s for 600.
        _trips.PerItem = TimeSpan.FromSeconds(0.36);
        fetches.Update(_trips, _character, [7], all, "Nothing", all);

        Assert.Equal(_localizer.Format("PriceFetchHistoriesTip", 600) + Environment.NewLine + "600 items, about 4 min", fetches.Histories.Tip);
        Assert.Equal(_localizer.Format("ProfitFetchTip", 1) + Environment.NewLine + "1 item, about 1 s", fetches.Prices.Tip);
    }

    [Fact]
    public async Task StoppingATripEndsItsReadingOnceAndItsItemsStayReadable()
    {
        var back = new TaskCompletionSource();
        var fetches = new PriceFetchesViewModel(_localizer, null, () => { });
        IReadOnlyList<int> items = [1, 2, 3];

        Assert.False(fetches.StopCommand.CanExecute(null));

        _trips.Back = back.Task;
        fetches.Update(_trips, _character, items, items, "Nothing", items);

        var going = fetches.Prices.FetchCommand.ExecuteAsync(null);

        Assert.True(fetches.StopCommand.CanExecute(null));
        Assert.False(_trips.Stop.IsCancellationRequested);

        fetches.StopCommand.Execute(null);

        // The trip is told once; it comes back on its own, with what it read.
        Assert.True(_trips.Stop.IsCancellationRequested);
        Assert.False(fetches.StopCommand.CanExecute(null));
        Assert.True(fetches.IsFetching);

        back.SetResult();
        await going;
        fetches.Update(_trips, _character, items, items, "Nothing", items);

        Assert.False(fetches.IsFetching);
        Assert.False(fetches.StopCommand.CanExecute(null));
        Assert.Equal((true, items), (fetches.Prices.CanFetch, fetches.Prices.Items));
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

        // The pages wait a few seconds before drawing again what a trip reads (D628).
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
        Assert.Equal((true, _localizer.Format("PriceFetchForcedTip", 1) + Environment.NewLine + "1 item, about 1 s"), Of(fetches.Forced));
        Assert.Equal((true, _localizer.Format("PriceFetchHistoriesTip", 1) + Environment.NewLine + "1 item, about 1 s"), Of(fetches.Histories));

        fetches.Update(_trips, _character, [], [], "Nothing", []);
        Assert.Equal((false, _localizer["PriceFetchNoItems"]), Of(fetches.Forced));

        _trips.Block = "Busy";
        fetches.Update(_trips, _character, [1], [1], "Nothing", [1]);
        Assert.All([fetches.Prices, fetches.Forced, fetches.Histories], fetch => Assert.Equal((false, "Busy"), Of(fetch)));
    }
}
