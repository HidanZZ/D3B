using D3B.Bot.Market;
using D3B.Data.Tests;
using D3B.Storage.Market;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Market;

public sealed class PriceRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public async Task TheMarketplacesPricesAreKnownFromTheNextRunsStartEachServersApart()
    {
        var path = _directory.Combine("d3b.db");
        var seen = new DateTimeOffset(2026, 11, 29, 14, 0, 0, TimeSpan.FromHours(1));

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var prices = first.Services.GetRequiredService<ItemPrices>();

            prices.Record(401, new ItemPrice(1_523, 120, 10, seen));
            prices.Record(401, new ItemPrice(1_523, 110, 100, seen.AddMinutes(5)), [new LotPrice(1, 130), new LotPrice(100, 11_000)]);
            prices.Record(402, new ItemPrice(1_523, 900, 1, seen.AddMinutes(1)));
            prices.Record(401, new ItemPrice(1_557, 95_000, 1, seen.AddMinutes(2)));
            await first.Services.GetRequiredService<PriceRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var known = next.Services.GetRequiredService<ItemPrices>();

        Assert.Equal(3, known.Count);
        Assert.Equal(new ItemPrice(1_523, 110, 100, seen.AddMinutes(5)), known.Find(401, 1_523));
        Assert.Equal(new ItemPrice(1_523, 900, 1, seen.AddMinutes(1)), known.Find(402, 1_523));
        Assert.Equal([new LotPrice(1, 130), new LotPrice(100, 11_000)], known.FindLots(401, 1_523));
        Assert.Null(known.FindLots(402, 1_523));

        // No character chosen yet: the server of the freshest price is the one given.
        Assert.Equal(401, known.ServerId);
        Assert.Equal([1_523, 1_557], known.All.Keys.Order());
        Assert.Contains(next.Log.GetSnapshot(), record => record.Message.Contains(", 3 marketplace prices,", StringComparison.Ordinal));
    }
}
