using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Crafting;
using D3B.App.ViewModels.Farming;
using D3B.App.Views;
using D3B.Bot.Brisage;
using D3B.Bot.Characters;
using D3B.Bot.Fights;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;

namespace D3B.App.Tests.Views;

public sealed class CraftFarmViewsTests : IAsyncDisposable
{
    private readonly TestPlay _play = new();
    private readonly ProfitTestData _data = new();

    private static List<string> Texts(Visual root)
    {
        return [.. root.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).Select(block => block.Text ?? "").Where(text => text.Length > 0)];
    }

    private static Task<T> OnTheUIThreadAsync<T>(Func<T> action)
    {
        return HeadlessUnitTestSession.GetOrStartForAssembly(typeof(CraftFarmViewsTests).Assembly).Dispatch(action, TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
        _data.Dispose();
    }

    /// <summary>The character online with 5 wools and a horn in its bags, 24 fights won against gobballs behind it, the craft priced.</summary>
    private async Task<(HostRunner Runner, BotActor Bot)> ReadyAsync()
    {
        var host = TestHosts.Of(_play);
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await _play.EnterAsync(301);
        var inventory = new InventoryContentEvent();

        inventory.Objects.Add(new InventoryObject { Item = new ObjectItem { Uid = 1, ItemId = ProfitTestData.Wool, Quantity = 5 }, Position = InventoryItem.NotWorn });
        inventory.Objects.Add(new InventoryObject { Item = new ObjectItem { Uid = 2, ItemId = ProfitTestData.Horn, Quantity = 1 }, Position = InventoryItem.NotWorn });
        connection.Server(inventory);
        await bot.ProcessedAsync();

        var now = _play.Time.GetUtcNow();

        _data.SellTheResources(now);

        _data.PriceTheCraft(now);

        for (var fight = 0; fight < 24; fight++)
        {
            (int, int)[] loot = fight % 3 == 0 ? [(ProfitTestData.Wool, 2), (ProfitTestData.Leather, 1)] : [(ProfitTestData.Wool, 1)];

            _data.Loot.Add(bot.Key, new LootRecord(now.AddMinutes(-fight * 2), 5, [ProfitTestData.Gobball, ProfitTestData.Gobball], loot, TimeSpan.FromSeconds(70 + (fight % 5 * 5)), 120));
        }

        return (runner, bot);
    }

    /// <summary>
    /// Opens the studio at the owner's size, shows a page, draws it in French then in English and returns the French texts;
    /// then does what follows, which may draw again in both. It all runs in one dispatch: the headless session resets the
    /// application between two.
    /// </summary>
    private Task<List<string>> DrawAsync(HostRunner runner, BotActor bot, string name, Action<MainViewModel> open, Action<MainViewModel, Func<string, List<string>>>? then = null)
    {
        return OnTheUIThreadAsync(() =>
        {
            Localizer.Instance.Use(Localizer.French);

            var main = new MainViewModel(runner, Localizer.Instance);
            var window = new MainWindow { DataContext = main, Width = 1568, Height = 846 };
            var sources = _data.Sources(_play.Time, _play.Bots);

            main.Refresh();
            window.Show();
            main.Craft.Use(sources);
            main.Farming.Use(sources);
            main.Refresh();
            open(main);
            main.Craft.ChooseCharacter(bot.Key);
            main.Farming.ChooseCharacter(bot.Key);

            List<string> Both(string drawing)
            {
                var french = new List<string>();

                foreach (var language in new[] { Localizer.French, Localizer.English })
                {
                    Localizer.Instance.Use(language);
                    main.Refresh();
                    Dispatcher.UIThread.RunJobs();
                    main.Refresh();
                    Slides.Finish();
                    Drawings.Draw(window, $"{drawing}-{(language.Equals(Localizer.French) ? "fr" : "en")}");

                    if (language.Equals(Localizer.French))
                        french = Texts(window);
                }

                return french;
            }

            var french = Both(name);

            then?.Invoke(main, Both);
            window.Close();

            return french;
        });
    }

    [Fact]
    public async Task TheCraftPageShowsTheRecipeTreeItsCostItsProfitAndWhatToBuyAgainstTheBags()
    {
        var (runner, bot) = await ReadyAsync();
        List<string> bought = [];

        var french = await DrawAsync(runner, bot, "craft", main =>
        {
            main.ShowCraft();
            main.Craft.Show(ProfitTestData.Headgear);
        }, (main, both) =>
        {
            main.Craft.Rows.Single(row => row.ItemId == ProfitTestData.Thread).AlwaysBuyCommand.Execute(null);
            bought = both("craft-thread-bought");
        });

        Assert.Contains("Coiffe du Bouftou", french);
        Assert.Contains("Relever les prix", french);
        Assert.Contains("Relever l'historique", french);
        Assert.Contains("Fil de Laine", french);
        Assert.Contains("Crafter", french);
        Assert.Contains("Liste d'achats", french);
        Assert.Contains("Tailleur niveau 20 · 4 ingrédients", french);
        Assert.DoesNotContain(bought, text => text == "Plume de Piou");
    }

    [Fact]
    public async Task TheCraftPagesBatchListsTheRingsAndAmuletsOfTheHighLevelsBySalesOfTheMonth()
    {
        var (runner, bot) = await ReadyAsync();
        var now = _play.Time.GetUtcNow();

        _data.PriceTheBatch(now);
        _data.SellTheBatch(now);

        var french = await DrawAsync(runner, bot, "craft-batch", main =>
        {
            main.ShowCraft();
            main.Craft.ShowTabCommand.Execute(CraftTab.Batch);

            var batch = main.Craft.Batch;

            batch.Chips.Single(chip => chip.Ids.SequenceEqual([ProfitTestData.Ring])).SelectCommand.Execute(null);
            batch.Chips.Single(chip => chip.Ids.SequenceEqual([ProfitTestData.Amulet])).SelectCommand.Execute(null);
            batch.MinLevelText = "190";
            batch.MaxLevelText = "200";
            batch.SortByCommand.Execute(CraftBatchSort.SoldMonth);
        });

        Assert.Contains("En lot", french);
        Assert.Contains("Anneau Glours", french);
        Assert.Contains("Amulette Sram", french);
        Assert.Contains("Vendus", french);
        Assert.Contains("30 j", french);
        Assert.DoesNotContain("Amulette du Bouftou", french);
        Assert.DoesNotContain("Ceinture du Bouftou", french);
    }

    [Fact]
    public async Task TheCraftPagesExosRankTheRingsAndAmuletsOfTheHighLevelsByMargin()
    {
        var (runner, bot) = await ReadyAsync();
        var now = _play.Time.GetUtcNow();

        _data.PriceTheRunes(now);
        _data.ListTheExos(now);
        _data.SellTheBatch(now);

        var french = await DrawAsync(runner, bot, "craft-exos", main =>
        {
            main.ShowCraft();
            main.Craft.ShowTabCommand.Execute(CraftTab.Exo);

            var exos = main.Craft.Exos;

            exos.Chips.Single(chip => chip.Ids.SequenceEqual([ProfitTestData.Ring])).SelectCommand.Execute(null);
            exos.Chips.Single(chip => chip.Ids.SequenceEqual([ProfitTestData.Amulet])).SelectCommand.Execute(null);
            exos.MinLevelText = "190";
            exos.MaxLevelText = "200";
        });

        Assert.Contains("Exos", french);
        Assert.Contains("Amulette du Craqueleur", french);
        Assert.Contains("Exo PA", french);
        Assert.Contains("Over Vitalité", french);
        Assert.Contains("Votre coût", french);
        Assert.Contains("Vendus 30 j", french);
        Assert.DoesNotContain("Amulette du Bouftou", french);
        Assert.DoesNotContain("Ceinture du Bouftou", french);
    }

    [Fact]
    public async Task TheCraftPagesBrisageShowsEachItemsRunesAgainstItsCostAndTheItemsWithoutCoefficient()
    {
        var (runner, bot) = await ReadyAsync();
        var now = _play.Time.GetUtcNow();
        var coefficients = new Coefficients();

        _data.PriceTheRunes(now);
        _data.PriceTheBatch(now);
        coefficients.Import(new CoefficientReading([new ObservedCoefficient("Dakal", ProfitTestData.RoyalRing, 100, now.AddDays(-1), 1), new ObservedCoefficient("Dakal", ProfitTestData.GloursRing, 50, now.AddDays(-1), 1)], 1, 0), HarCoefficientSource.SourceName, now);

        List<string> closed = [];

        var french = await DrawAsync(runner, bot, "craft-brisage", main =>
        {
            main.ShowCraft();
            main.Craft.Use(_data.Sources(_play.Time, _play.Bots) with { Coefficients = coefficients });
            main.Craft.ShowTabCommand.Execute(CraftTab.Brisage);
            main.Craft.Brisage.Select(ProfitTestData.RoyalRing);
        }, (main, both) =>
        {
            main.Craft.Brisage.CloseDetailCommand.Execute(null);
            closed = both("craft-brisage-closed");
        });

        Assert.Contains("Brisage", french);
        Assert.Contains("Anneau du Bouftou Royal", french);
        Assert.Contains("Manquant", french);
        Assert.Contains("Sans focus", french);
        Assert.Contains("Importer un export HAR", french);
        Assert.Contains("Jeton DoFocus (récupération en direct)", french);
        Assert.DoesNotContain("Réinitialiser les jets", closed);
        Assert.Contains("Amulette du Craqueleur", closed);
    }

    [Fact]
    public async Task TheFarmingPageRanksTheMonstersShowsTheResourcesAndSetsTheFightsAgainstTheForecast()
    {
        var (runner, bot) = await ReadyAsync();
        List<string> resources = [];
        List<string> calibration = [];

        var french = await DrawAsync(runner, bot, "farming", main =>
        {
            main.ShowFarming();
            main.Farming.Monsters[1].IsExpanded = true;
        }, (main, both) =>
        {
            main.Farming.ShowTabCommand.Execute(FarmingTab.Resources);
            resources = both("farming-resources");
            main.Farming.ShowTabCommand.Execute(FarmingTab.Calibration);
            calibration = both("farming-calibration");
        });

        Assert.Contains("Bouftou Noir", french);
        Assert.Contains("Relever les prix", french);
        Assert.Contains("Relever l'historique", french);
        Assert.Contains("Pour 1 000 combats", french.Select(text => text.Replace('\u202f', ' ').Replace('\u00a0', ' ')));
        Assert.Contains(french, text => text.StartsWith("Un combat dure", StringComparison.Ordinal));
        Assert.Contains("Meilleur monstre", resources);
        Assert.Contains("Vendus/jour", french);
        Assert.Contains("Jours de vente", resources);
        Assert.Contains("∞", resources);
        Assert.Contains("Bouftou", calibration);
        Assert.Contains("Vu / combat", calibration);
    }
}
