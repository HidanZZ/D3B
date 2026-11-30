using D3B.Bot.Characters;
using D3B.Bot.Fights;
using D3B.Data.Tests;
using D3B.Storage.Fights;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Fights;

public sealed class LootRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public async Task EveryFightsLootIsKnownFromTheNextRunsStartEachCharactersApart()
    {
        var path = _directory.Combine("d3b.db");
        var at = new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.FromHours(1));
        var first = new LootRecord(at, 88_212_481, [101, 101, 31], [(384, 2), (2_455, 1)], TimeSpan.FromSeconds(95.5), 120);
        var second = new LootRecord(at.AddMinutes(3), 88_212_481, [101], [], TimeSpan.FromSeconds(40), 0);
        var other = new LootRecord(at.AddMinutes(1), 154_010_371, [31], [(16_518, 1)], TimeSpan.FromMinutes(2), 300);
        var character = new CharacterKey(7, 70_001);
        var otherCharacter = new CharacterKey(7, 70_002);

        await using (var started = await new TestStorage(path).StartedAsync())
        {
            var history = started.Services.GetRequiredService<LootHistory>();

            history.Record(character, first);
            history.Record(otherCharacter, other);
            history.Record(character, second);
            await started.Services.GetRequiredService<LootRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var known = next.Services.GetRequiredService<LootHistory>();
        var fights = known.Of(character);

        Assert.Equal(2, fights.Count);
        Assert.Equal((first.At, first.MapId, first.Duration, first.Prospection), (fights[0].At, fights[0].MapId, fights[0].Duration, fights[0].Prospection));
        Assert.Equal(first.MonsterIds, fights[0].MonsterIds);
        Assert.Equal(first.Items, fights[0].Items);
        Assert.Empty(fights[1].Items);
        Assert.Equal([31], Assert.Single(known.Of(otherCharacter)).MonsterIds);
        Assert.Contains(next.Log.GetSnapshot(), record => record.Message.Contains(", 3 fights' loot,", StringComparison.Ordinal));
    }
}
