using D3B.Bot.Market;
using D3B.Data.Tests;
using D3B.Storage.Market;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Market;

public sealed class HistoryRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public async Task TheSalesHistoriesAreKnownFromTheNextRunsStartEachServersApartTheLastReplacingTheItems()
    {
        var path = _directory.Combine("d3b.db");
        var seen = new DateTimeOffset(2026, 11, 29, 21, 26, 0, TimeSpan.Zero);
        var hour = new MarketSale(new DateTimeOffset(2026, 11, 29, 20, 44, 43, 70, TimeSpan.Zero), 175, 610);
        var day = new MarketSale(new DateTimeOffset(2026, 11, 28, 23, 51, 23, 674, TimeSpan.Zero), 168, 19_996);
        var later = new ItemHistory(1_550, seen.AddMinutes(5), [hour], [day, new MarketSale(seen, 164, 18_287)]);
        var never = new ItemHistory(1_550, seen.AddMinutes(1), [], []);

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var histories = first.Services.GetRequiredService<ItemHistories>();

            histories.Record(401, new ItemHistory(1_550, seen, [new MarketSale(seen, 1, 1)], []));
            histories.Record(401, later);
            histories.Record(402, never);
            await first.Services.GetRequiredService<HistoryRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var known = next.Services.GetRequiredService<ItemHistories>();

        Assert.Equal(2, known.Count);
        Assert.Equal(later, known.Find(401, 1_550));
        Assert.Equal(never, known.Find(402, 1_550));
        Assert.Contains(next.Log.GetSnapshot(), record => record.Message.Contains(", 2 sales histories,", StringComparison.Ordinal));
    }
}
