using D3B.Bot.Farming;
using D3B.Bot.Fights;
using D3B.Data.Monsters;

namespace D3B.Bot.Tests.Farming;

public sealed class LootCalibrationTests
{
    [Fact]
    public void AMonsterFoughtSetsItsDropsAFightAgainstTheForecastAtEachFightsProspecting()
    {
        var drops = new MonsterDropCatalog([new MonsterDrop(1, 10, [20], 0, 0, false), new MonsterDrop(2, 11, [50], 0, 0, false)]);
        var at = DateTimeOffset.UnixEpoch;
        LootRecord[] fights =
        [
            new(at, 5, [1, 1], [(10, 1)], TimeSpan.FromSeconds(60), 100),
            new(at, 5, [1], [], TimeSpan.FromSeconds(60), 200),
            new(at, 5, [1, 2], [(10, 2), (11, 1)], TimeSpan.FromSeconds(60), 100),
        ];

        var lines = LootCalibration.Of(fights, drops, 0, null);
        var wool = lines.Single(line => line.MonsterId == 1);

        Assert.Equal(3, wool.Fights);
        Assert.Equal(1.0, wool.Observed, 6);

        // Two of it at 20 %, one at 40 %, one at 20 %: 0.4 + 0.4 + 0.2 over three fights.
        Assert.Equal(1.0 / 3, wool.Predicted, 6);
        Assert.Equal(1, lines.Single(line => line.MonsterId == 2).Fights);
        Assert.Equal(1, lines[0].MonsterId);
    }
}
