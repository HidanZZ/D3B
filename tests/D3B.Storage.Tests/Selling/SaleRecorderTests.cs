using D3B.Bot.Characters;
using D3B.Bot.Selling;
using D3B.Data.Tests;
using D3B.Storage.Selling;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Selling;

public sealed class SaleRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public async Task EverySaleIsKnownFromTheNextRunsStartEachCharactersApart()
    {
        var path = _directory.Combine("d3b.db");
        var at = new DateTimeOffset(2026, 12, 13, 9, 40, 0, TimeSpan.FromHours(1));
        var first = new SoldLot(at, 1, 27_735, 100, 265_471);
        var second = new SoldLot(at.AddMinutes(5), 1, 27_735, 10, 25_999);
        var other = new SoldLot(at.AddMinutes(1), 1, 303, 1, 12);
        var character = new CharacterKey(7, 70_001);
        var otherCharacter = new CharacterKey(7, 70_002);

        await using (var started = await new TestStorage(path).StartedAsync())
        {
            var sales = started.Services.GetRequiredService<SalesBook>();

            sales.Record(character, first);
            sales.Record(otherCharacter, other);
            sales.Record(character, second);
            await started.Services.GetRequiredService<SaleRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var known = next.Services.GetRequiredService<SalesBook>();

        Assert.Equal([first, second], known.Of(character));
        Assert.Equal([other], known.Of(otherCharacter));
        Assert.Equal(110, known.SoldSince(character, 27_735, at));
        Assert.Contains(next.Log.GetSnapshot(), record => record.Message.Contains(", 3 marketplace sales", StringComparison.Ordinal));
    }
}
