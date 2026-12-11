using D3B.Bot.Fights;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Fights;

/// <summary>Every fight's end recorded with what it brought, the enemy monsters and how long it lasted (D624).</summary>
public sealed class LootHistoryTests
{
    private static readonly DateTimeOffset _at = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private static Actor Monster(long id, int monsterId, FightTeam team = FightTeam.Defender, long? summoner = null)
    {
        var stats = new FightCharacteristics();

        if (summoner is { } master)
        {
            stats.Summoned = true;
            stats.SummonerId = master;
        }

        return new Actor
        {
            Id = id,
            Disposition = new ActorDisposition { CellId = 345 },
            Information = new ActorInformation
            {
                Fighter = new FightFighter
                {
                    Ai = new AiFighter { Monster = new MonsterFighter { MonsterId = monsterId, Grade = 2, Level = 10 } },
                    Stats = stats,
                    Spawn = new FighterSpawn { Alive = true, Team = team },
                },
            },
        };
    }

    [Fact]
    public async Task AFightsEndIsRecordedOnceWithItsMapMonstersItemsAndDuration()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await play.EnterAsync(300);
        var recorded = new List<Bot.Characters.CharacterKey>();
        var won = new FightResult
        {
            Outcome = FightOutcome.Won,
            Fighter = new FightResultFighter { FighterId = TestPlay.CharacterId },
            Loot = new FightLoot { Objects = { new FightLootObjects { MonsterId = 101, Objects = { new FightLootObject { ItemId = 384, Quantity = 2 }, new FightLootObject { ItemId = 2_455, Quantity = 1 } } } } },
        };

        play.Bots.Loot.Recorded += (_, character) => recorded.Add(character);
        connection.Server(new ContextCreationEvent { Context = ContextCreationEvent.Types.GameContext.Fight });
        connection.Server(new FightFighterShowEvent { Fighter = Monster(-1, 101) });
        connection.Server(new FightFighterShowEvent { Fighter = Monster(-2, 101) });
        connection.Server(new FightFighterShowEvent { Fighter = Monster(-3, 31) });
        connection.Server(new FightFighterShowEvent { Fighter = Monster(-4, 3_112, summoner: -1) });
        await bot.ProcessedAsync();
        play.Time.Advance(TimeSpan.FromSeconds(95));
        connection.Server(new FightEndEvent { Results = { won } });
        connection.Server(new FightEndEvent { Results = { won } });
        connection.Server(new ContextCreationEvent { Context = ContextCreationEvent.Types.GameContext.Roleplay });
        await bot.ProcessedAsync();

        var fight = Assert.Single(play.Bots.Loot.Of(TestPlay.Key));

        Assert.Equal((int)TestPlay.MapId, fight.MapId);
        Assert.Equal([31, 101, 101], fight.MonsterIds.Order());
        Assert.Equal([(384, 2), (2_455, 1)], fight.Items);
        Assert.Equal(TimeSpan.FromSeconds(95), fight.Duration);
        Assert.Equal([TestPlay.Key], recorded);
    }

    [Fact]
    public void FightsRememberedOutOfOrderAreGivenOldestFirstAndRaiseNothing()
    {
        var history = new LootHistory();
        var raised = 0;

        history.Recorded += (_, _) => raised++;
        history.Kept += (_, _) => raised++;
        history.Remember(TestPlay.Key, new LootRecord(_at.AddMinutes(5), 1, [101], [], TimeSpan.FromMinutes(1), 100));
        history.Remember(TestPlay.Key, new LootRecord(_at, 1, [31], [(384, 1)], TimeSpan.FromMinutes(2), 100));

        Assert.Equal([_at, _at.AddMinutes(5)], history.Of(TestPlay.Key).Select(fight => fight.At));
        Assert.Empty(history.Of(new Bot.Characters.CharacterKey(TestPlay.AccountId, 1)));
        Assert.Equal(0, raised);
    }
}
