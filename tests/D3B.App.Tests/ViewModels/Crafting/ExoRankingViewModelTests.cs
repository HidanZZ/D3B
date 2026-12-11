using Avalonia.Headless;
using D3B.App.Localization;
using D3B.App.ViewModels.Crafting;
using D3B.Bot.Smithmagic;
using Microsoft.Extensions.Time.Testing;

namespace D3B.App.Tests.ViewModels.Crafting;

/// <summary>The craft page's exos (D632): each item and exo or overmage, the cheapest object with it, the cost of making it and the margin.</summary>
public sealed class ExoRankingViewModelTests : IDisposable
{
    private static readonly DateTimeOffset _now = new(2026, 12, 2, 18, 0, 0, TimeSpan.Zero);

    private readonly ProfitTestData _data = new();
    private readonly FakeTimeProvider _time = new(_now);
    private readonly Localizer _localizer = new(Localizer.English);

    public ExoRankingViewModelTests()
    {
        _data.PriceTheRunes(_now);
        _data.ListTheExos(_now);
        _data.SellTheBatch(_now);
    }

    public void Dispose()
    {
        _data.Dispose();
    }

    private static Task<T> OnTheUIThreadAsync<T>(Func<T> action)
    {
        return HeadlessUnitTestSession.GetOrStartForAssembly(typeof(ExoRankingViewModelTests).Assembly).Dispatch(action, TestContext.Current.CancellationToken);
    }

    private static List<string> Shown(CraftViewModel craft)
    {
        return [.. craft.Exos.Rows.Select(row => $"{row.Name} {row.Stat} {row.Margin}")];
    }

    private static List<string> Named(CraftViewModel craft)
    {
        return [.. craft.Exos.Rows.Select(row => $"{row.Name} {row.Stat}")];
    }

    private string Kamas(long kamas)
    {
        return (kamas > 0 ? "+" : "") + _localizer.Format("KamasAmount", kamas);
    }

    private CraftViewModel Exos(ExoFilter? filter = null, Action<ExoFilter>? changed = null, ExoDefaults? defaults = null)
    {
        var craft = new CraftViewModel(_localizer, null, null, null, defaults, filter ?? new ExoFilter { MinLevel = 190 }, changed);

        craft.Use(_data.Sources(_time));
        craft.ShowTabCommand.Execute(CraftTab.Exo);

        return craft;
    }

    [Fact]
    public async Task TheExosGoByMarginTheIncompleteLastAndTheItemsNeverListedAreCounted()
    {
        var (shown, summary, issues, tip) = await OnTheUIThreadAsync(() =>
        {
            var craft = Exos();

            return (Shown(craft), craft.Exos.Summary, craft.Exos.Issues, craft.Exos.Rows[0].Tip);
        });

        // The Crackler's action exo: a base at 5,000,000 and 100 tries of a rune at 40,000 and 2,000 of strength runes, 9,200,000.
        Assert.Equal(
            [
                $"Crackler Amulet Exo AP {Kamas(2_800_000)}",
                $"Royal Gobball Ring Exo AP {Kamas(1_800_000)}",
                $"Royal Gobball Ring Over Vitality {Kamas(995_000)}",
                $"Royal Gobball Ring Exo MP {Kamas(320_000)}",
                $"Glours Ring Exo AP {Kamas(-3_300_000)}",
                "Crackler Amulet Exo MP —",
                "Tofu Ring Exo AP —",
                "Tofu Ring Exo MP —",
            ],
            shown);
        Assert.Equal("8 exos", summary);
        Assert.StartsWith("2 items never read", issues, StringComparison.Ordinal);
        Assert.Contains("Cost: base + 100 tries × (rune + weight restored) = 9,200,000 K", tip, StringComparison.Ordinal);
        Assert.Contains("The marketplace's tax is not counted.", tip, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryColumnSortsBothWaysAndTheIncompleteStayLast()
    {
        var (byName, byListed) = await OnTheUIThreadAsync(() =>
        {
            var craft = Exos();

            craft.Exos.SortByCommand.Execute(ExoSort.Name);

            var byName = Named(craft);

            craft.Exos.SortByCommand.Execute(ExoSort.Listed);
            craft.Exos.SortByCommand.Execute(ExoSort.Listed);

            return (byName, Named(craft));
        });

        Assert.Equal(["Crackler Amulet Exo AP", "Glours Ring Exo AP", "Royal Gobball Ring Exo AP", "Royal Gobball Ring Exo MP", "Royal Gobball Ring Over Vitality"], byName.Take(5));
        Assert.Equal("Tofu Ring Exo MP", byName[^1]);
        Assert.Equal(["Royal Gobball Ring Over Vitality", "Glours Ring Exo AP", "Royal Gobball Ring Exo MP"], byListed.Take(3));
        Assert.Equal(["Crackler Amulet Exo MP", "Tofu Ring Exo AP", "Tofu Ring Exo MP"], byListed[^3..]);
    }

    [Fact]
    public async Task TheStatChipsTheChanceAndTheRunsRecordedReckonTheRowsAgainAndTheFiltersAreRemembered()
    {
        var remembered = new List<ExoFilter>();
        var defaults = new ExoDefaults();
        var (actionOnly, doubled, measured) = await OnTheUIThreadAsync(() =>
        {
            var craft = Exos(changed: remembered.Add, defaults: defaults);

            craft.Exos.StatChips.Single(chip => chip.Name == "AP").SelectCommand.Execute(null);

            var actionOnly = Shown(craft);

            // Twice the chance: 50 tries of the Royal ring's 42,000.
            craft.Exos.ChanceText = "2";

            var doubled = Shown(craft);

            // One success in 25 tries recorded of the Royal ring: 4 % stands over the page's 2 %.
            craft.Exos.ChanceText = "1";
            _data.ExoRuns.Record(new ExoRun { Id = Guid.NewGuid(), ItemId = ProfitTestData.RoyalRing, Characteristic = 1, Attempts = 25, Kamas = 1_000_000, Success = true, StartedAt = _now, EndedAt = _now });
            craft.Exos.Refresh(null);

            return (actionOnly, doubled, craft.Exos.Rows.Single(row => row.ItemId == ProfitTestData.RoyalRing).Tip);
        });

        Assert.Equal([$"Crackler Amulet Exo AP {Kamas(2_800_000)}", $"Royal Gobball Ring Exo AP {Kamas(1_800_000)}", $"Glours Ring Exo AP {Kamas(-3_300_000)}", "Tofu Ring Exo AP —"], actionOnly);
        Assert.Equal($"Royal Gobball Ring Exo AP {Kamas(3_900_000)}", doubled[1]);
        Assert.Contains("Chance a try takes: 4%, based on 25 tries over 1 run, 1 took", measured, StringComparison.Ordinal);
        Assert.Equal([1], remembered[^1].Stats);
        Assert.Equal((1m, 190), (remembered[^1].Chance, remembered[^1].MinLevel));
        Assert.Equal((1m, 80), (defaults.Chance, defaults.MinimumRoll));
    }

    [Fact]
    public async Task TheLeastRollOfTheBaseChoosesTheCheapestBaseThatReachesIt()
    {
        var tips = await OnTheUIThreadAsync(() =>
        {
            var craft = Exos(new ExoFilter { MinLevel = 195, MaxLevel = 195, Stats = [1], MinimumRoll = 10 });

            return craft.Exos.Rows.Select(row => row.Tip).ToList();
        });

        // The poor base, rolled 15 %, at 1,500,000.
        Assert.Contains("Cheapest base, no exo, roll ≥ 10%: 1,500,000 K, roll 15%", Assert.Single(tips), StringComparison.Ordinal);
    }
}
