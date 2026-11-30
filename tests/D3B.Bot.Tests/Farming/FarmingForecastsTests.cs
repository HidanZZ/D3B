using D3B.Bot.Farming;
using D3B.Data.Monsters;

namespace D3B.Bot.Tests.Farming;

public sealed class FarmingForecastsTests
{
    private const int Gobball = 1;
    private const int Piwi = 2;
    private const int Tofu = 3;
    private const int Wool = 10;
    private const int Feather = 11;
    private const int Horn = 12;
    private const int Beak = 13;

    private static readonly MonsterDropCatalog _drops = new([
        new MonsterDrop(Gobball, Wool, [30], 0, 0, false),
        new MonsterDrop(Gobball, Horn, [2], 100, 0, true),
        new MonsterDrop(Piwi, Feather, [50], 0, 0, false),
        new MonsterDrop(Piwi, Wool, [10], 0, 0, false),
        new MonsterDrop(Tofu, Beak, [40], 0, 0, false),
    ]);

    private static readonly Dictionary<int, long> _prices = new() { [Wool] = 20, [Feather] = 10, [Horn] = 1_000 };

    private static long? PriceOf(int item)
    {
        return _prices.TryGetValue(item, out var price) ? price : null;
    }

    [Fact]
    public void AMonsterIsWorthItsDropsCountOverTheFightsTimesTheirPrice()
    {
        var forecast = FarmingForecasts.Of(Gobball, _drops.OfMonster(Gobball), new FarmingInputs { Fights = 1_000, Prospecting = 100 }, PriceOf);

        // 300 wools at 20, and 20 horns at 1,000.
        Assert.Equal(6_000 + 20_000, forecast.Value, 6);
        Assert.Equal([Horn, Wool], forecast.Drops.Select(drop => drop.ItemId));
        Assert.Equal(300, forecast.Drops[1].Expected, 6);
    }

    [Fact]
    public void ADropUnderItsThresholdIsWorthNothingAndSaidSo()
    {
        var forecast = FarmingForecasts.Of(Gobball, _drops.OfMonster(Gobball), new FarmingInputs { Fights = 1_000, Prospecting = 99 }, PriceOf);
        var horn = forecast.Drops.Single(drop => drop.ItemId == Horn);

        Assert.True(horn.IsUnderThreshold);
        Assert.Equal(0, horn.Expected);
        Assert.Equal(300 * 0.99 * 20, forecast.Value, 6);
    }

    [Fact]
    public void TheMonstersAreRankedByWorthAndADropWithoutPriceCountsAsNothing()
    {
        var ranked = FarmingForecasts.Rank(_drops, [Tofu, Piwi, Gobball, 99], new FarmingInputs(), PriceOf);

        // Piwi 500 feathers at 10 and 100 wools at 20, 7,000; Gobball 300 wools at 20, its horn left out; Tofu's beaks have no price.
        Assert.Equal([Piwi, Gobball, Tofu], ranked.Select(forecast => forecast.MonsterId));
        Assert.Equal(7_000, ranked[0].Value, 6);
        Assert.Equal(0, ranked[2].Value);
        Assert.Equal(1, ranked[2].Unpriced);
    }

    [Fact]
    public void ADropWithConditionsIsLeftOutOfTheRanking()
    {
        var gobball = FarmingForecasts.Rank(_drops, [Gobball], new FarmingInputs(), PriceOf).Single();

        Assert.Equal([Wool], gobball.Drops.Select(drop => drop.ItemId));
        Assert.Equal(6_000, gobball.Value, 6);
    }

    [Fact]
    public void AnHoursWorthDividesByTheHoursTheFightsTake()
    {
        var forecast = FarmingForecasts.Of(Piwi, _drops.OfMonster(Piwi), new FarmingInputs { Fights = 1_000 }, PriceOf);

        // 1,000 fights of 72 seconds are 20 hours.
        Assert.Equal(350, forecast.PerHour(TimeSpan.FromSeconds(72))!.Value, 6);
        Assert.Null(forecast.PerHour(TimeSpan.Zero));
    }

    [Fact]
    public void EachResourceGoesToTheMonsterThatDropsItTheMost()
    {
        var ranked = FarmingForecasts.Rank(_drops, [Gobball, Piwi, Tofu], new FarmingInputs(), PriceOf);
        var sources = FarmingForecasts.BestByResource(ranked);
        var wool = sources.Single(source => source.ItemId == Wool);

        Assert.Equal(Gobball, wool.MonsterId);
        Assert.Equal(2, wool.Sources);
        Assert.Equal([Wool, Feather, Beak], sources.Select(source => source.ItemId));
    }

    [Fact]
    public void TheBonusAndTheGradeChangeTheChance()
    {
        var drops = new[] { new MonsterDrop(Gobball, Wool, [10, 30], 0, 0, false) };
        var average = FarmingForecasts.Of(Gobball, drops, new FarmingInputs { Fights = 100 }, PriceOf);
        var second = FarmingForecasts.Of(Gobball, drops, new FarmingInputs { Fights = 100, Grade = 2, BonusPercent = 100 }, PriceOf);

        Assert.Equal(20, average.Drops[0].Expected, 6);
        Assert.Equal(60, second.Drops[0].Expected, 6);
    }
}
