using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.Views;
using D3B.Bot.Activities;
using D3B.Bot.Pages;
using D3B.Bot.Runtime;
using D3B.Bot.Selling;
using D3B.Bot.Settings;
using D3B.Bot.Tests;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Data;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using D3B.Storage;
using D3B.Studio.Assets;
using D3B.Studio.Behaviors;
using D3B.Studio.Tests.Behaviors;
using Google.Protobuf;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace D3B.App.Tests.Views;

/// <summary>The seller's profile and its run, in French (D687).</summary>
public sealed class SellerViewsTests : IAsyncDisposable
{
    private const int Rune = TestPlay.PaVitalityRuneId;

    private readonly TestPlay _play = new();
    private readonly TestGameData _game = new();
    private readonly TemporaryDirectory _directory = new();

    private static List<string> Texts(Visual root)
    {
        return [.. root.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).Select(block => block.Text ?? string.Concat(block.Inlines?.OfType<Avalonia.Controls.Documents.Run>().Select(run => run.Text) ?? [])).Where(text => text.Length > 0)];
    }

    private static Task<T> OnTheUIThreadAsync<T>(Func<T> action)
    {
        return HeadlessUnitTestSession.GetOrStartForAssembly(typeof(SellerViewsTests).Assembly).Dispatch(action, TestContext.Current.CancellationToken);
    }

    /// <summary>Opens a page in a language, then draws it and reads its texts.</summary>
    private static List<string> Draw(MainViewModel main, MainWindow window, CultureInfo language, Action open, string name)
    {
        Localizer.Instance.Use(language);
        open();
        main.Refresh();
        Dispatcher.UIThread.RunJobs();

        var texts = Texts(window);

        Drawings.Draw(window, name);

        return texts;
    }

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
        _game.Dispose();
        _directory.Dispose();
    }

    private async Task<IHost> HostAsync()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });

        builder.Services.AddSingleton(_play.Bots);
        builder.Services.AddSingleton(_play.Maps);
        builder.Services.AddSingleton(_play.World);
        builder.Services.AddSingleton(_play.Tables);
        builder.Services.AddSingleton(_play.Places);
        builder.Services.AddSingleton(_game.Texts);
        builder.Services.AddSingleton(new ClientBuild(TestInstall.Version, null));
        builder.Services.AddSingleton(new GameReferences(_play.World.Atlas, _play.Tables.Jobs, _play.Tables.Items, _play.World.Graph));
        builder.Services.AddSingleton<TimeProvider>(_play.Time);
        SellerModule.Register(builder.Services);
        builder.Services.AddSingleton(services => new ActivityCatalog(services.GetServices<ActivityDefinition>()));
        builder.Services.AddSingleton(new PageCatalog([]));
        StorageModule.Register(builder.Services, new StorageSettings { Path = _directory.Combine("d3b.db") });
        BehaviorsModule.Register(builder.Services, new StudioSettings { Path = _directory.Combine("studio") });

        var host = builder.Build();

        await TestHosts.PreparedAsync(host);

        return host;
    }

    /// <summary>
    /// The runes' marketplace open on its sell tab, at the owner's prices: two lots of 100 Pa runes near 270,000 kamas and one
    /// of 10 at 26,000, as his Beau cadeau's of 13 December 2026.
    /// </summary>
    private async Task<(TestConnection Connection, BotActor Bot)> InTheSellTabAsync()
    {
        var (connection, bot) = await _play.EnterAsync(300, TestPlay.MapId);
        var inventory = new InventoryContentEvent { Kamas = 10_000_000 };
        var started = new MarketSellerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1_000 }, ItemTypes = { TestPlay.RuneType }, TaxPercent = 2, ChangeTaxPercent = 2, MostLots = 432 } };

        started.Lots.Add(new MarketOwnLot { Price = 270_000, SecondsLeft = 2_000_000, Object = new MarketLotObject { Uid = 7_001, ItemId = Rune, Quantity = 100 } });
        started.Lots.Add(new MarketOwnLot { Price = 271_500, SecondsLeft = 2_000_000, Object = new MarketLotObject { Uid = 7_002, ItemId = Rune, Quantity = 100 } });
        started.Lots.Add(new MarketOwnLot { Price = 26_000, SecondsLeft = 2_000_000, Object = new MarketLotObject { Uid = 7_003, ItemId = Rune, Quantity = 10 } });
        connection.Server(inventory);
        connection.Server(started);
        await bot.ProcessedAsync();

        return (connection, bot);
    }

    /// <summary>Lets the bot go on until it sends the request sought, among the next few.</summary>
    private async Task<int> SentAsync(TestConnection connection, int from, Func<IMessage, bool> sought)
    {
        for (var count = from; count < from + 6; count++)
        {
            if (sought(await TestWalks.SentAsync(_play, connection, count)))
                return count;
        }

        throw new InvalidOperationException($"No request sought among the {from}th to the {from + 5}th.");
    }

    [Fact]
    public async Task TheSellersProfileListsEachItemsFloorLotsAndStockAndItsRunShowsEachItemsLeadInFrenchAndEnglish()
    {
        var french = CultureInfo.GetCultureInfo("fr");

        // The app runs in French as the owner's does: the given behavior's state and the journal's notes are named in its language
        // as the host starts and as the run starts. An async method's culture is its own, so the other tests keep theirs.
        CultureInfo.CurrentUICulture = french;

        using var host = await HostAsync();
        var definition = host.Services.GetRequiredService<ActivityCatalog>().All.Single();
        var settings = new SellerSettings
        {
            Items = [new ItemSale(Rune, 2_000, ItemSaleLots.Ten | ItemSaleLots.Hundred, false, ItemSale.DefaultMostLots), new ItemSale(TestPlay.VitalityRuneId, 150, ItemSaleLots.One, true, 3)],
            CheckSeconds = 20,
            MostChangesPerHour = 6,
        };
        var profile = await host.Services.GetRequiredService<AssetLibrary>().SaveProfileAsync("Vente des runes", SellerModule.ActivityId, definition.Settings.Write(settings), TestContext.Current.CancellationToken);
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await InTheSellTabAsync();
        var run = host.Services.GetRequiredService<ProfileStarter>().Start(bot, profile).Run!;

        // The lot of 10 leads at 26,000; the lead of 100 is undercut at 265,472 and repriced 1 kama under; nobody else sells the vitality rune by 1 but at 180.
        var asked = await SentAsync(connection, 1, sent => sent is MarketSellerPricesRequest { ItemId: Rune });

        connection.Server(new MarketSellerPricesEvent { ItemId = Rune, AveragePrice = 2_715, Lots = new MarketLotPrices { Prices = { 0, 26_000, 265_472, 0 } } });

        var changed = await SentAsync(connection, asked + 1, sent => sent is MarketPriceChangeRequest);

        connection.Server(new KamasUpdateEvent { Kamas = 10_000_000 - 5_309 });
        connection.Server(new MarketPricesChangedEvent { Lots = { new MarketLotChanged { Uid = 7_001, Price = 265_471, Quantity = 100, SecondsLeft = 2_419_200 } } });

        await SentAsync(connection, changed + 1, sent => sent is MarketSellerPricesRequest { ItemId: TestPlay.VitalityRuneId });
        connection.Server(new MarketSellerPricesEvent { ItemId = TestPlay.VitalityRuneId, AveragePrice = 190, Lots = new MarketLotPrices { Prices = { 180, 0, 0, 0 } } });
        await bot.ProcessedAsync();

        // The vitality rune's line says the competitor's price once its answer is read.
        await Polling.UntilAsync(() => run.Activity.Report is { Counts: [.., { Text.Values.Length: 2 }] });

        var (form, live, english) = await OnTheUIThreadAsync(() =>
        {
            var localizer = Localizer.Instance;
            var main = new MainViewModel(runner, localizer);
            var window = new MainWindow { DataContext = main, Width = 1280, Height = 1000 };

            localizer.Use(Localizer.French);
            main.Refresh();
            window.Show();
            main.Refresh();

            var form = Draw(main, window, Localizer.French, () => main.OpenProfile(main.Profiles.Items.Single(item => item.Name == "Vente des runes").Id), "seller-profile-fr");
            var live = Draw(main, window, Localizer.French, () => main.OpenCharacter(bot.Key), "seller-live-fr");
            var english = Draw(main, window, Localizer.English, () => main.OpenCharacter(bot.Key), "seller-live-en");

            window.Close();

            return (form, live, english);
        });

        Assert.Contains("Plancher à l'unité", form);
        Assert.Contains("Lots de", form);
        Assert.Contains("Lots max", form);
        Assert.Contains($"Lot de 100 : le mien {265_471.ToString("N0", french)} K · concurrent {265_472.ToString("N0", french)} K", live);
        Assert.Contains("Vendeur", live);
        Assert.Contains($"Lot de 10 : le mien {26_000.ToString("N0", french)} K, le moins cher du marché", live);
        Assert.Contains("Lot de 1 : aucun des miens · concurrent 180 K", live);
        Assert.Contains("« Vente des runes » démarre", live);
        Assert.Contains($"Rune Pa Vi, lot de 100 : prix changé de {270_000.ToString("N0", french)} K à {265_471.ToString("N0", french)} K, taxe {5_309.ToString("N0", french)} K", live);
        Assert.DoesNotContain(live, text => text.StartsWith("Combats", StringComparison.Ordinal) || text.StartsWith("Dépôts", StringComparison.Ordinal));
        Assert.Contains("Lot of 100: mine 265,471 K · competitor 265,472 K", english);

        run.Stop();
        await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion);
    }
}
