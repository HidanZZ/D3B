using D3B.Bot.Market;
using D3B.Data.Tests;
using D3B.Storage.Market;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Market;

public sealed class ListingRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public async Task TheEquipmentsListingsAreKnownFromTheNextRunsStartEachServersApartTheLastReplacingTheItems()
    {
        var path = _directory.Combine("d3b.db");
        var seen = new DateTimeOffset(2026, 12, 2, 18, 0, 0, TimeSpan.Zero);
        var later = new ItemListing(8_253, seen.AddMinutes(5), [new ListedObject(7, 9_000_000, [new ListedEffect(125, 340), new ListedEffect(111, 1)]), new ListedObject(8, 1_000_000, [new ListedEffect(125, -3)])]);
        var other = new ItemListing(8_253, seen.AddMinutes(1), [new ListedObject(9, 500_000, [])]);

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var listings = first.Services.GetRequiredService<ItemListings>();

            listings.Record(401, new ItemListing(8_253, seen, [new ListedObject(1, 1, [new ListedEffect(125, 300)])]));
            listings.Record(401, later);
            listings.Record(402, other);
            await first.Services.GetRequiredService<ListingRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var known = next.Services.GetRequiredService<ItemListings>();

        Assert.Equal(2, known.Count);
        Assert.Equal(later, known.Find(401, 8_253));
        Assert.Equal(other, known.Find(402, 8_253));
        Assert.Contains(next.Log.GetSnapshot(), record => record.Message.Contains(", 2 equipment listings,", StringComparison.Ordinal));
    }
}
