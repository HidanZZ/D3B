using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Controls;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Characters;
using D3B.App.Views;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Market;
using D3B.Bot.Pages;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Bot.Smithmagic;
using D3B.Bot.Tests;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Bot.Tests.Smithmagic;
using D3B.Data;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using D3B.Storage;
using D3B.Studio.Assets;
using D3B.Studio.Behaviors;
using D3B.Studio.Tests.Behaviors;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace D3B.App.Tests.Views;

public sealed class SmithmagicViewsTests : IAsyncDisposable
{
    private const int AmuletUid = 900;

    private readonly TestPlay _play = new();
    private readonly TestGameData _game = new();
    private readonly TemporaryDirectory _directory = new();
    private readonly TestItemPrices _prices = new();
    private readonly TestMarketRefresh _market = new();
    private float _pool;

    private static List<string> Texts(Visual root)
    {
        return [.. root.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).Select(block => block.Text ?? string.Concat(block.Inlines?.OfType<Avalonia.Controls.Documents.Run>().Select(run => run.Text) ?? [])).Where(text => text.Length > 0)];
    }

    private static Task<T> OnTheUIThreadAsync<T>(Func<T> action)
    {
        return HeadlessUnitTestSession.GetOrStartForAssembly(typeof(SmithmagicViewsTests).Assembly).Dispatch(action, TestContext.Current.CancellationToken);
    }

    private static ObjectItem Amulet(int vitality, int chance, int movement)
    {
        var item = new ObjectItem { Uid = AmuletUid, ItemId = TestPlay.AmuletId, Quantity = 1 };

        item.Effects.Add(new ObjectEffect { ActionId = TestPlay.VitalityEffect, Integer = vitality });
        item.Effects.Add(new ObjectEffect { ActionId = TestPlay.ChanceEffect, Integer = chance });
        item.Effects.Add(new ObjectEffect { ActionId = TestPlay.MovementEffect, Integer = movement });

        return item;
    }

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
        _game.Dispose();
        _directory.Dispose();
    }

    private async Task<IHost> HostAsync(bool listings = false)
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
        builder.Services.AddSingleton<IItemPrices>(_prices);
        builder.Services.AddSingleton<IMarketRefresh>(_market);
        builder.Services.AddSingleton<IPriceTrips>(new PriceTrips(_play.Bots, _play.Tables));

        // The equipment's listings the marketplace's observer keeps (D632), which the workspace prices an exo against.
        if (listings)
            builder.Services.AddSingleton<IItemListings>(services => services.GetRequiredService<ItemListings>());

        SmithmagicModule.Register(builder.Services);
        builder.Services.AddSingleton(services => new ActivityCatalog(services.GetServices<ActivityDefinition>()));
        builder.Services.AddSingleton(new PageCatalog([]));
        StorageModule.Register(builder.Services, new StorageSettings { Path = _directory.Combine("d3b.db") });
        BehaviorsModule.Register(builder.Services, new StudioSettings { Path = _directory.Combine("studio") });

        var host = builder.Build();

        await TestHosts.PreparedAsync(host);

        return host;
    }

    /// <summary>The player opened the workshop and put the amulet in, the runes of the bags listed.</summary>
    private async Task<(TestConnection Connection, BotActor Bot)> InTheWorkshopAsync()
    {
        var (connection, bot) = await _play.EnterAsync(301);
        var inventory = new InventoryContentEvent();

        foreach (var (uid, rune) in new[] { (501, TestPlay.VitalityRuneId), (502, TestPlay.PaVitalityRuneId), (504, TestPlay.ChanceRuneId), (505, TestPlay.PaChanceRuneId) })
            inventory.Objects.Add(new InventoryObject { Item = new ObjectItem { Uid = uid, ItemId = rune, Quantity = 40 }, Position = InventoryItem.NotWorn });

        connection.Server(inventory);
        connection.Server(new WorkshopStartedEvent { SkillId = 168 });

        var added = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        added.Objects.Add(new InventoryObject { Item = Amulet(16, 19, 1), Position = InventoryItem.NotWorn });
        connection.Server(added);
        await bot.ProcessedAsync();

        return (connection, bot);
    }

    [Fact]
    public async Task TheSmithmagicProfileIsGenericAndTheCharactersTabEditsTheItemsSetupUntilItIsSavedThenFollowsTheRun()
    {
        using var host = await HostAsync();
        var setups = host.Services.GetRequiredService<SmithmagicSetups>();

        await host.Services.GetRequiredService<AssetLibrary>().SaveProfileAsync("Smithmagic", SmithmagicModule.ActivityId, "{}", TestContext.Current.CancellationToken);

        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await InTheWorkshopAsync();
        var activity = new SmithmagicActivity(_play.Tables, setups);
        var run = bot.StartActivity(activity, "Smithmagic");

        await Polling.UntilAsync(() => activity.Report is not null);

        var (profile, waiting, saved) = await OnTheUIThreadAsync(() =>
        {
            var localizer = Localizer.Instance;

            localizer.Use(Localizer.English);

            var main = new MainViewModel(runner, localizer);
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 1000 };

            main.Refresh();
            window.Show();
            main.Refresh();
            main.OpenProfile(main.Profiles.Items.Single(item => item.Name == "Smithmagic").Id);
            Dispatcher.UIThread.RunJobs();

            var profile = Texts(window);

            Drawings.Draw(window, "smithmagic-profile-en");
            Drawings.Draw(window, "smithmagic-profile-fr");
            main.OpenCharacter(bot.Key);
            main.Refresh();
            Dispatcher.UIThread.RunJobs();

            var tab = (CharacterTabViewModel)main.Editor.Items.Single(item => item.Content is CharacterTabViewModel).Content;
            var waiting = Texts(window);

            localizer.Use(Localizer.English);
            main.Refresh();
            Dispatcher.UIThread.RunJobs();

            // Chance ignored, then saved: the run starts with it.
            tab.Workshop.Setup!.Rows[1].Ignored = true;
            tab.Workshop.Setup.SaveCommand.Execute(null);
            window.Close();

            return (profile, waiting, setups.Find(TestPlay.AmuletId));
        });

        Assert.DoesNotContain("Lines", profile);
        Assert.Contains("Not saved", waiting);
        Assert.Contains("Waiting for the item's setup: the bot passes no rune until you save it.", waiting);
        Assert.Contains("Vitality", waiting);
        Assert.Contains(waiting, text => text.EndsWith("16–20", StringComparison.Ordinal));
        Assert.Contains("Targets", waiting);
        Assert.Contains("Waiting for Moss Amulet's setup: save it in the character's tab", waiting);
        Assert.NotNull(saved);
        Assert.True(saved.Lines[1].Ignored);

        // The run looks again for the setup each time its wait ends.
        await Polling.UntilAsync(() =>
        {
            _play.Time.Advance(TimeSpan.FromSeconds(1));

            return connection.Sent.Count > 0;
        });
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Success, Details = new SmithmagicDetails { Item = Amulet(17, 18, 1), MagicPool = 0.4f } });
        await TestWalks.SentAsync(_play, connection, 2);

        var (running, lines, figures) = await OnTheUIThreadAsync(() =>
        {
            var localizer = Localizer.Instance;

            localizer.Use(Localizer.English);

            var main = new MainViewModel(runner, localizer);
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 1000 };

            main.Refresh();
            window.Show();
            main.OpenCharacter(bot.Key);
            main.Refresh();
            Dispatcher.UIThread.RunJobs();

            var tab = (CharacterTabViewModel)main.Editor.Items.Single(item => item.Content is CharacterTabViewModel).Content;
            var running = Texts(window);

            window.Close();

            return (running, tab.Workshop.Setup!.Rows.Select(row => row.Current).ToList(), (tab.Workshop.RuneCount, tab.Workshop.Pool));
        });

        run.Stop();
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Failure, Details = new SmithmagicDetails { Item = Amulet(17, 18, 1), MagicPool = 0.4f } });
        await run.Completion;

        Assert.Equal(["17", "18", "1"], lines);
        Assert.Contains("Saved", running);
        Assert.Contains("Reliquat", running);
        Assert.Equal(("1", "0.4"), figures);
    }

    private static ObjectItem Ring(IReadOnlyDictionary<int, int> values)
    {
        var item = new ObjectItem { Uid = AmuletUid + 50, ItemId = TestPlay.RingId, Quantity = 1 };

        foreach (var (effect, value) in values)
            item.Effects.Add(new ObjectEffect { ActionId = effect, Integer = value });

        return item;
    }

    /// <summary>
    /// Opens the character's tab in a window, at the owner's size unless told, draws it in French then in English, and
    /// returns the French texts; then does what follows, which may draw again in both. It all runs in one dispatch: the
    /// headless session resets the application between two.
    /// </summary>
    private static Task<List<string>> DrawAsync(HostRunner runner, BotActor bot, string name, Action<CharacterTabViewModel, MainWindow, Func<string, List<string>>>? then = null, int width = 1568, int height = 846)
    {
        return OnTheUIThreadAsync(() =>
        {
            Localizer.Instance.Use(Localizer.French);

            var main = new MainViewModel(runner, Localizer.Instance);
            var window = new MainWindow { DataContext = main, Width = width, Height = height };

            main.Refresh();
            window.Show();
            main.Refresh();
            main.OpenCharacter(bot.Key);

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

            then?.Invoke((CharacterTabViewModel)main.Editor.Items.Single(item => item.Content is CharacterTabViewModel).Content, window, Both);
            window.Close();

            return french;
        });
    }

    /// <summary>The ring in the workshop, each line rolled a third of its range, a stack of each line's normal and Pa runes in the bags.</summary>
    private static async Task<(TestConnection Connection, Dictionary<int, int> Values, List<(int Uid, int Rune, int Effect, int Bonus)> Stacks)> RingInTheWorkshopAsync(TestConnection connection, BotActor bot)
    {
        var values = TestPlay.RingLines.ToDictionary(line => line.Effect, line => line.Least + ((Math.Max(line.Most, line.Least) - line.Least) / 3));
        var stacks = TestPlay.RingLines.Select(line => (line.Effect, line.Rune, line.Bonus))
            .Concat(TestPlay.RingPaRunes)
            .Append((TestPlay.VitalityEffect, TestPlay.PaVitalityRuneId, 15))
            .Select((rune, index) => (Uid: 700 + index, Rune: rune.Item2, Effect: rune.Item1, Bonus: rune.Item3))
            .ToList();
        var inventory = new InventoryContentEvent();

        // Fewer of some, none of the damage's: a line with no rune at hand says so.
        inventory.Objects.Add(stacks.Where(stack => stack.Effect != 112).Select(stack => new InventoryObject { Item = new ObjectItem { Uid = stack.Uid, ItemId = stack.Rune, Quantity = stack.Rune > 7_000 ? 12 : 140 }, Position = InventoryItem.NotWorn }));
        connection.Server(inventory);
        connection.Server(new WorkshopStartedEvent { SkillId = 164 });

        var added = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        added.Objects.Add(new InventoryObject { Item = Ring(values), Position = InventoryItem.NotWorn });
        connection.Server(added);
        await bot.ProcessedAsync();

        return (connection, values, stacks);
    }

    [Fact]
    public async Task TheWorkspaceTakesTheMapsPlaceClosedWaitingForTheRingsSetupThenRunningWithItsCostsAndHistoryThenSummedUp()
    {
        using var host = await HostAsync();
        var setups = host.Services.GetRequiredService<SmithmagicSetups>();
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await _play.EnterAsync(301);
        var activity = new SmithmagicActivity(_play.Tables, setups, _prices);
        var run = bot.StartActivity(activity, "Forgemagie");
        var now = _play.Time.GetUtcNow();

        // The ring's runes priced an hour ago, but the initiative's, two days ago, and the prospecting's, never.
        foreach (var line in TestPlay.RingLines.Where(line => line.Rune is not 7_451))
            _prices.Set(line.Rune, line.Rune is 7_448 ? 400 : 1_500 + line.Bonus, line.Rune is 7_448 ? now.AddDays(-2) : now.AddHours(-1));

        foreach (var rune in TestPlay.RingPaRunes)
            _prices.Set(rune.Rune, 6_000, now.AddHours(-1));

        _prices.Set(TestPlay.PaVitalityRuneId, 4_200, now.AddHours(-1));
        _prices.Set(TestPlay.RaVitalityRuneId, 16_000, now.AddHours(-1));

        await Polling.UntilAsync(() => activity.Report is not null);

        var closed = await DrawAsync(runner, bot, "smithmagic-closed");

        Assert.Contains("Aucun objet dans un atelier", closed);
        Assert.Empty(connection.Sent);

        var (_, values, stacks) = await RingInTheWorkshopAsync(connection, bot);
        var stock = new List<string>();
        var unsaved = new List<string>();
        var lacking = false;

        // Not saved: the run waits. Then range ignored, six runes at most, saved; then initiative raised, not saved.
        var waiting = await DrawAsync(runner, bot, "smithmagic-waiting", (tab, _, both) =>
        {
            var setup = tab.Workshop.Setup!;

            stock = [.. setup.Rows.Single(row => row.Name == "Prospecting").Stock.Select(rune => rune.CountText)];
            setup.Rows.Single(row => row.Name == "Range").Ignored = true;
            setup.MaxRunes = 6;
            setup.RefreshPrices = false;
            setup.SaveCommand.Execute(null);

            // The damage raised to its maximum, of which no rune is at hand: its line says so.
            setup.Rows.Single(row => row.Name == "Damage").Floor = 5;
            setup.Rows.Single(row => row.Name == "Initiative").Floor = 190;
            lacking = setup.Rows.Single(row => row.Name == "Damage").LacksRunes;
            unsaved = both("smithmagic-unsaved");
            setup.RevertCommand.Execute(null);
        });

        Assert.Contains("Non enregistré", waiting);
        Assert.Contains(waiting, text => text.EndsWith("101–200", StringComparison.Ordinal));
        Assert.Contains("Initiative", waiting);
        Assert.Contains("Objectifs", waiting);
        Assert.Contains("1 rune sans prix · 1 prix de plus de 12 h", waiting);
        Assert.Equal(["12", "12"], stock);
        Assert.True(lacking);
        Assert.Contains("Modifications non enregistrées : l'exécution lit toujours le réglage enregistré", unsaved);
        Assert.Equal(6, setups.Find(TestPlay.RingId)!.MaxRunes);
        Assert.Empty(connection.Sent);

        await RunesAsync(connection, bot, values, stacks, 1, 4);

        // Running: the runes' pictures and costs, the history; a refresh asked now would be made between two runes.
        var refreshed = false;
        var tip = "";
        var running = await DrawAsync(runner, bot, "smithmagic-running", (tab, window, _) =>
        {
            refreshed = tab.Workshop.HasRecent && tab.Workshop.Recent[0].Icon is not null && tab.Workshop.Setup!.Rows[0].Icon is not null;
            tip = tab.Workshop.CanRefreshPrices ? tab.Workshop.RefreshPricesTip : "";
            tab.ShowMapCommand.Execute(null);
            Slides.Finish();
            Drawings.Draw(window, "smithmagic-map-en");
        });

        Assert.Contains("Enregistré", running);
        Assert.Contains("Dernières runes", running);
        Assert.Contains("Coûts", running);
        Assert.Contains("Atelier", running);
        Assert.True(refreshed);
        Assert.StartsWith("After the rune in flight", tip, StringComparison.Ordinal);

        // The sixth rune reaches the setup's budget: the run stops before a seventh, and sums itself up.
        await RunesAsync(connection, bot, values, stacks, 5, 6);
        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        Assert.Equal(6, connection.Sent.Count);

        var summary = await DrawAsync(runner, bot, "smithmagic-summary");
        var narrow = await DrawAsync(runner, bot, "smithmagic-narrow", (_, window, both) =>
        {
            // Too narrow for both columns: the run's goes under the setup, its summary a scroll away.
            window.GetVisualDescendants().OfType<ScrollViewer>().Single(scroller => scroller.Name == "Scroller").ScrollToEnd();
            both("smithmagic-narrow-scrolled");
        }, 1280, 720);

        Assert.Contains("Arrêté : budget de runes atteint", summary);
        Assert.Contains("Runes utilisées", summary);
        Assert.Contains("Arrêté : budget de runes atteint", narrow);
    }

    // Each rune its result: those of the first, third and fifth land, raising their line by their bonus, the later ones
    // paying half a weight of the magic pool; the others fail, the pool growing by 1.4 each time.
    private async Task RunesAsync(TestConnection connection, BotActor bot, Dictionary<int, int> values, List<(int Uid, int Rune, int Effect, int Bonus)> stacks, int first, int last)
    {
        for (var rune = first; rune <= last; rune++)
        {
            var sent = rune;

            await Polling.UntilAsync(() =>
            {
                _play.Time.Advance(TimeSpan.FromSeconds(1));

                return connection.Sent.Count >= sent;
            });

            var request = (ExchangeObjectUseInWorkshopRequest)connection.Sent[^1];
            var used = stacks.Single(stack => stack.Uid == request.Uid);

            if (rune % 2 == 1)
                values[used.Effect] += used.Bonus;

            _pool += rune % 2 == 0 ? 1.4f : _pool >= 0.5f ? -0.5f : 0;
            connection.Server(new SmithmagicResultEvent { Result = rune % 2 == 1 ? SmithmagicResult.Success : SmithmagicResult.Failure, Details = new SmithmagicDetails { Item = Ring(values), MagicPool = _pool } });
            await bot.ProcessedAsync();
        }
    }

    // A line of 3 to 5 critical hits, as the Bottes Cycloïdes roll them: 7 is an overmage the editor keeps, 11 more than the
    // 101 of weight the game lets a line reach, lowered to 10 with why (D653).
    [Fact]
    public async Task ALineOfFiveCriticalHitsAtMostTakesSevenAsAnOvermageAndRefusesMoreThanTheGameAllows()
    {
        using var host = await HostAsync();
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await _play.EnterAsync(301);

        await RingInTheWorkshopAsync(connection, bot);

        var accepted = (Floor: (decimal?)null, Badge: false, Overmage: false, DropStop: true);
        var refused = (Floor: (decimal?)null, Field: (decimal?)null, Refusal: "");
        var french = new List<string>();

        await DrawAsync(runner, bot, "smithmagic-overmage", (tab, window, _) =>
        {
            var main = (MainViewModel)window.DataContext!;

            Localizer.Instance.Use(Localizer.French);
            main.Refresh();
            Dispatcher.UIThread.RunJobs();
            main.Refresh();

            var setup = tab.Workshop.Setup!;
            var critical = setup.Rows.Single(row => row.Characteristic == 18);

            critical.Floor = 7;
            accepted = (critical.Floor, critical.IsOvermageTarget, setup.HasOvermage, setup.HasDropStop);
            Dispatcher.UIThread.RunJobs();

            // Typed in the target's field, as the player does.
            var field = window.GetVisualDescendants().OfType<NumericUpDown>().Single(field => field.Classes.Contains("Target") && ReferenceEquals(field.DataContext, critical));

            field.Value = 11;
            Dispatcher.UIThread.RunJobs();
            main.Refresh();
            Slides.Finish();
            refused = (critical.Floor, field.Value, critical.Refusal);
            Drawings.Draw(window, "smithmagic-overmage-edited-fr");
            french = Texts(window);
        });

        Assert.Equal(((decimal?)7, true, true, false), accepted);
        Assert.Equal(((decimal?)10, (decimal?)10, "11 refusé : 10 au plus, la limite d'overmage du jeu (101 de poids sur la ligne, overmages des autres lignes compris)"), refused);
        Assert.Contains("Overmage", french);
        Assert.Contains(refused.Refusal, french);
        Assert.Empty(connection.Sent);
    }

    [Fact]
    public async Task ASetupIsCopiedToAnotherRingExportedImportedAndKeptAsADraftWhileItsItemIsOut()
    {
        using var host = await HostAsync();
        var setups = host.Services.GetRequiredService<SmithmagicSetups>();
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await _play.EnterAsync(301);
        var (_, values, _) = await RingInTheWorkshopAsync(connection, bot);
        var exported = _directory.Combine("twin.json");
        var amulet = _directory.Combine("amulet.json");

        SmithmagicSetups.Export(new SmithmagicSetup { ItemId = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 19 }], MaxKamas = 50_000 }, amulet);

        await OnTheUIThreadAsync(() =>
        {
            Localizer.Instance.Use(Localizer.English);

            var main = new MainViewModel(runner, Localizer.Instance);

            main.Refresh();
            main.OpenCharacter(bot.Key);
            main.Refresh();

            var setup = Tab(main).Workshop.Setup!;

            // The ring's setup saved, then changed again, not saved.
            setup.Rows.Single(row => row.Name == "Range").Ignored = true;
            setup.Rows.Single(row => row.Name == "Initiative").Floor = 180;
            setup.MaxRunes = 40;
            setup.SaveCommand.Execute(null);
            setup.Rows.Single(row => row.Name == "Strength").Floor = 40;

            return true;
        });

        // The ring out, its twin in.
        connection.Server(new ExchangeObjectRemovedEvent { Uid = AmuletUid + 50 });

        var twin = Ring(values);

        twin.ItemId = TestPlay.RingTwinId;
        twin.Uid = AmuletUid + 51;

        var added = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        added.Objects.Add(new InventoryObject { Item = twin, Position = InventoryItem.NotWorn });
        connection.Server(added);
        await bot.ProcessedAsync();

        var (copied, imported, toasts) = await OnTheUIThreadAsync(() =>
        {
            var main = new MainViewModel(runner, Localizer.Instance);

            main.Refresh();
            main.OpenCharacter(bot.Key);
            main.Refresh();

            var workspace = Tab(main).Workshop;
            var ring = workspace.SavedSetups.Single(saved => saved.ItemId == TestPlay.RingId);

            Assert.True(ring.CanCopyHere);
            ring.CopyHereCommand.Execute(null);

            var copied = workspace.Setup!;
            var read = (copied.ItemId, copied.IsSaved, copied.IsDirty, copied.MaxRunes, copied.Rows.Single(row => row.Name == "Initiative").Floor, copied.Rows.Single(row => row.Name == "Range").Ignored);

            // Exported, then changed, then read back: the file's floor comes back. An amulet's file is saved as the amulet's.
            workspace.ExportSetup(exported);
            workspace.ImportSetup(amulet);
            copied.Rows.Single(row => row.Name == "Initiative").Floor = 120;
            workspace.ImportSetup(exported);

            return (read, copied.Rows.Single(row => row.Name == "Initiative").Floor, main.Toasts.Recent.Select(toast => toast.Text).ToList());
        });

        Assert.Equal((TestPlay.RingTwinId, false, true, (decimal?)40, (decimal?)180, true), copied);
        Assert.Equal(TestPlay.RingTwinId, SmithmagicSetups.Import(exported).ItemId);
        Assert.Equal(50_000, setups.Find(TestPlay.AmuletId)!.MaxKamas);
        Assert.Contains("Setup of Meulou Ring copied to Padgref Ring: save it to keep it", toasts);
        Assert.Contains("Setup of Moss Amulet imported", toasts);
        Assert.Contains("Setup of Padgref Ring loaded for Padgref Ring: save it to keep it", toasts);
        Assert.Equal(180, imported);
    }

    [Fact]
    public async Task AChangedSetupIsKeptAsADraftWhileItsItemIsOutAndComesBackWithIt()
    {
        using var host = await HostAsync();
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await _play.EnterAsync(301);
        var (_, values, _) = await RingInTheWorkshopAsync(connection, bot);

        var (kept, back) = await OnTheUIThreadAsync(() =>
        {
            Localizer.Instance.Use(Localizer.English);

            var main = new MainViewModel(runner, Localizer.Instance);

            main.Refresh();
            main.OpenCharacter(bot.Key);
            main.Refresh();

            var tab = Tab(main);
            var setup = tab.Workshop.Setup!;

            setup.SaveCommand.Execute(null);
            setup.Rows.Single(row => row.Name == "Strength").Floor = 40;

            // The ring out a moment, the workshop empty, then in again: the tab reads the bot as it does every 250 ms.
            connection.Server(new ExchangeObjectRemovedEvent { Uid = AmuletUid + 50 });
            Waiting(bot);
            main.Refresh();

            var kept = (tab.Workshop.Setup, main.Toasts.Recent.Select(toast => toast.Text).ToList());
            var added = new ExchangeObjectsAddedEvent { MagicPool = 0 };

            added.Objects.Add(new InventoryObject { Item = Ring(values), Position = InventoryItem.NotWorn });
            connection.Server(added);
            Waiting(bot);
            main.Refresh();

            var again = tab.Workshop.Setup!;

            return (kept, (again.HasUnsavedChanges, again.Rows.Single(row => row.Name == "Strength").Floor));
        });

        Assert.Null(kept.Setup);
        Assert.Contains("Unsaved changes of Meulou Ring kept: they come back with the item", kept.Item2);
        Assert.Equal((true, (decimal?)40), back);
    }

    [Fact]
    public async Task EachPresetSaysItsPauseAtTheBotsPauseAndAPauseTypedChoosesPersoNeverUnderTheLeast()
    {
        using var host = await HostAsync();
        var setups = host.Services.GetRequiredService<SmithmagicSetups>();
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await _play.EnterAsync(301);

        await RingInTheWorkshopAsync(connection, bot);
        _play.Bots.Delays = BotDelays.Measured;

        var (presets, slower, custom, row) = await OnTheUIThreadAsync(() =>
        {
            Localizer.Instance.Use(Localizer.French);

            var main = new MainViewModel(runner, Localizer.Instance);
            var window = new MainWindow { DataContext = main, Width = 1568, Height = 846 };

            void Read()
            {
                main.Refresh();
                Dispatcher.UIThread.RunJobs();
                main.Refresh();
                Slides.Finish();
            }

            main.Refresh();
            window.Show();
            main.OpenCharacter(bot.Key);
            Read();

            var setup = Tab(main).Workshop.Setup!;
            var presets = setup.Paces.Select(pace => (pace.Option.Name, pace.Option.Detail, pace.IsSelected)).ToList();

            // The settings slow the bot down: the presets say it on the tab's next read.
            _play.Bots.Delays = BotDelays.Measured with { BetweenSteps = TimeSpan.FromSeconds(1) };
            Read();

            var slower = setup.Paces.Select(pace => pace.Option.Detail).ToList();

            // Saved, then a pause under the least typed: raised to it, Perso chosen and saved alone.
            setup.SaveCommand.Execute(null);
            setup.CustomPause = 100;
            Read();

            var custom = (setup.CustomPause, setup.Paces.Single(pace => pace.IsSelected).Option.Name, setup.HasUnsavedChanges);
            var row = window.GetVisualDescendants().OfType<StackPanel>().Single(panel => panel.Name == "PaceRow");
            var card = row.GetVisualAncestors().OfType<Border>().First(border => border.Classes.Contains("Panel"));

            // The row is no wider than its card leaves: its last control, the custom pause's field, ends inside the card's padding.
            var field = row.Children[^1];
            var right = field.TranslatePoint(new Point(field.Bounds.Width, field.Bounds.Height), card)!.Value;
            var shown = (Texts(row), right.X <= card.Bounds.Width - card.Padding.Right, right.Y <= card.Bounds.Height);

            Drawings.Draw(window, "smithmagic-pace-fr");
            Drawings.DrawPart(row, "smithmagic-pace-row-fr");
            window.Close();

            return (presets, slower, custom, shown);
        });

        Assert.Equal([("x1", "1500 ms", false), ("x2", "500 ms", false), ("x3", "200 ms", true), ("Perso", (string?)null, false)], presets);
        Assert.Equal(["3000 ms", "1000 ms", "400 ms", null], slower);
        Assert.Equal(((decimal?)150, "Perso", false), custom);
        Assert.Equal((SmithmagicPace.Custom, 150), (setups.Find(TestPlay.RingId)!.Pace, setups.Find(TestPlay.RingId)!.CustomPause));
        Assert.Equal(["Vitesse", "x1", "3000 ms", "x2", "1000 ms", "x3", "400 ms", "Perso", "ms"], row.Item1);
        Assert.True(row.Item2 && row.Item3, "The pace row goes past its card.");
    }

    [Fact]
    public async Task ARunThatStopsOnItsBudgetIsToastedAsSuch()
    {
        using var host = await HostAsync();
        var setups = host.Services.GetRequiredService<SmithmagicSetups>();
        var (connection, bot) = await InTheWorkshopAsync();
        var toasts = new Toasts();

        // Made on the UI thread, which draws the bots' glyphs.
        var page = await OnTheUIThreadAsync(() => new BotsViewModel(new Localizer(Localizer.English), toasts: toasts));

        setups.Save(new SmithmagicSetup { ItemId = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }], MaxRunes = 1 });

        var run = bot.StartActivity(new SmithmagicActivity(_play.Tables, setups));

        await TestWalks.SentAsync(_play, connection, 1);
        await OnTheUIThreadAsync(() =>
        {
            page.Refresh(host.Services);

            return true;
        });
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Failure, Details = new SmithmagicDetails { Item = Amulet(16, 19, 1), MagicPool = 0 } });
        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        await OnTheUIThreadAsync(() =>
        {
            page.Refresh(host.Services);

            return true;
        });

        var toast = Assert.Single(toasts.Recent);

        Assert.Equal(("Character: smithmagic stopped, runes budget reached", Tone.Warning), (toast.Text, toast.Tone));
    }

    [Fact]
    public async Task TheRestockSectionSetsTheSetupsRestockAndTheRunSaysItsTripAndItsPurchases()
    {
        using var host = await HostAsync();
        var setups = host.Services.GetRequiredService<SmithmagicSetups>();
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await _play.EnterAsync(TestPlay.TreeCell + 14);

        // The workshop is the tree of the map; the bags lack the Pa Vi, which DofusFM chooses for vitality 16 of 20.
        connection.Server(Beside(TestPlay.TreeCell + 14));
        connection.Server(RunesBut(TestPlay.PaVitalityRuneId, withAmulet: false));
        connection.Server(new WorkshopStartedEvent { SkillId = 168 });

        var added = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        added.Objects.Add(new InventoryObject { Item = Amulet(16, 20, 1), Position = InventoryItem.NotWorn });
        connection.Server(added);
        await bot.ProcessedAsync();

        foreach (var (rune, price) in new[] { (TestPlay.VitalityRuneId, 310L), (TestPlay.PaVitalityRuneId, 1_000L), (TestPlay.RaVitalityRuneId, 9_800L), (TestPlay.ChanceRuneId, 120L), (TestPlay.PaChanceRuneId, 640L), (TestPlay.RaChanceRuneId, 2_300L) })
            _prices.Set(rune, price, _play.Time.GetUtcNow().AddHours(-1));

        // The prices are fresh but the movement rune's, which the run's own trip would read first: that trip is another test's (D622).
        setups.Save(new SmithmagicSetup { ItemId = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }], RefreshPrices = false });

        RestockSetup? saved = null;
        decimal? topUpShown = null;
        var caps = 0;
        var lots = new List<int>();
        var runes = new List<int>();

        // The restock turned on, the Pa Vi bought by a hundred, a margin of 25 %, then caps by hand, one set; saved. Listed, the
        // runes DofusFM may pick only: no Ra rune, which would go past 20, nor the movement's, its target 0 (D637).
        var section = await DrawAsync(runner, bot, "smithmagic-restock", (tab, window, both) =>
        {
            var setup = tab.Workshop.Setup!;

            setup.Restock = true;
            setup.RestockCaps.Single(rune => rune.Rune == TestPlay.PaVitalityRuneId).Lots.Single(lot => (int)lot.Option.Value == 100).ChooseCommand.Execute(null);
            setup.RestockMargin = 25;
            setup.RestockSpendLimit = 50_000;
            topUpShown = setup.RestockTopUpBelow;
            setup.RestockTopUpBelow = 40;
            ScrollTo(window, "RestockPanel");
            both("smithmagic-restock-auto");

            // Drawn in each language, the setup shown was made again in the last, its edits kept.
            setup = tab.Workshop.Setup!;
            lots = [.. setup.RestockCaps.Select(rune => rune.Lot)];
            runes = [.. setup.RestockCaps.Select(rune => rune.Rune)];
            setup.RestockPrices.Single(segment => (RestockPrice)segment.Option.Value is RestockPrice.Fixed).ChooseCommand.Execute(null);
            setup.RestockCaps.Single(cap => cap.Rune == TestPlay.PaVitalityRuneId).Cap = 1_250;
            caps = setup.RestockCaps.Count;
            setup.SaveCommand.Execute(null);
            saved = setups.Find(TestPlay.AmuletId)?.Restock;
            ScrollTo(window, "RestockPanel");
            both("smithmagic-restock-fixed");
        });

        Assert.Contains("Réapprovisionnement", section);
        Assert.Contains("Acheter les runes manquantes", section);
        Assert.Contains("Compléter sous", section);
        Assert.Contains("% du lot", section);

        // A setup naming no share shows the default one, 25 % of a lot (D644).
        Assert.Equal(25m, topUpShown);
        Assert.Equal([TestPlay.VitalityRuneId, TestPlay.PaVitalityRuneId, TestPlay.ChanceRuneId, TestPlay.PaChanceRuneId], runes);
        Assert.Equal(4, caps);
        Assert.Equal([10, 100, 10, 10], lots);
        Assert.Equal(
            new RestockSetup
            {
                Enabled = true,
                Lots = System.Collections.Immutable.ImmutableSortedDictionary<int, int>.Empty.Add(TestPlay.PaVitalityRuneId, 100),
                Price = RestockPrice.Fixed,
                Margin = 25,
                SpendLimit = 50_000,
                TopUpBelow = 40,
                Caps = System.Collections.Immutable.ImmutableSortedDictionary<int, long>.Empty.Add(TestPlay.PaVitalityRuneId, 1_250),
            },
            saved);

        // The run lacks the Pa Vi: out of the workshop, to the marketplace, its one lot of a hundred bought; the movement rune, out
        // too, is not one DofusFM picks, and not bought.
        var activity = new SmithmagicActivity(_play.Tables, setups, _prices);
        var run = bot.StartActivity(activity, "Forgemagie");
        var read = 0;

        async Task<Google.Protobuf.IMessage> NextAsync()
        {
            while (true)
            {
                var request = await TestWalks.SentAsync(_play, connection, ++read);

                if (request is not MapMovementRequest)
                    return request;

                await TestWalks.WalkedAsync(_play, connection, read);
            }
        }

        Assert.IsType<DialogLeaveRequest>(await NextAsync());
        connection.Server(new ExchangeLeaveEvent());
        connection.Server(RunesBut(TestPlay.PaVitalityRuneId, withAmulet: true));
        await TestWalks.WalkedAsync(_play, connection, ++read, new MapCurrentEvent { MapId = TestPlay.EastMapId });

        var marketplace = TestPlay.Information(253, TestPlay.EastMapId);

        marketplace.InteractiveElements.Add(new InteractiveElement { ElementId = TestPlay.BushElementId, InteractiveId = 318, OnCurrentMap = true, EnabledSkills = { new InteractiveSkill { SkillId = 355, InstanceId = TestPlay.MarketplaceInstanceId } } });
        connection.Server(marketplace);
        Assert.IsType<InteractiveUseRequest>(await NextAsync());
        connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.BushElementId, ActorId = TestPlay.CharacterId, SkillId = 355 });
        connection.Server(new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { TestPlay.RuneType } } });

        var listed = new MarketItemPricesEvent { ItemId = TestPlay.PaVitalityRuneId, ItemType = TestPlay.RuneType, Offers = { new MarketOffer { ItemId = TestPlay.PaVitalityRuneId, Prices = { 1_100, 10_500, 45_000, 0 }, Uid = 5_269 } } };

        Assert.IsType<MarketItemPricesRequest>(await NextAsync());
        connection.Server(listed);

        var buy = Assert.IsType<MarketBuyRequest>(await NextAsync());
        var restocking = await DrawAsync(runner, bot, "smithmagic-restocking");

        Assert.Equal((100, 45_000L), (buy.Quantity, buy.Price));
        Assert.Contains("Réapprovisionnement : achat d'un lot de 100 Rune Pa Vi, rune 1 sur 1", restocking);
        Assert.Contains("Réapprovisionnement en cours", restocking);
        Assert.Contains("Achats", restocking);
        Assert.Contains("Rune 1/1", restocking);

        connection.Server(new KamasUpdateEvent { Kamas = 55_000 });
        connection.Server(new ObjectAddedEvent { Object = new InventoryObject { Item = new ObjectItem { Uid = 600, ItemId = TestPlay.PaVitalityRuneId, Quantity = 100 }, Position = InventoryItem.NotWorn } });
        connection.Server(new MarketBuyResultEvent { Uid = 5_269, Success = true });
        Assert.IsType<MarketItemPricesRequest>(await NextAsync());
        await Polling.UntilAsync(() => activity.Session.Purchases.Length > 0);
        Assert.Equal((100, 45_000L), (activity.Session.Purchases.Single().Quantity, activity.Session.KamasBought));

        run.Stop();
        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
    }

    [Fact]
    public async Task ARuneOutWithNoRestockStopsTheRunSayingWhichRuneAndLineToRestockByHand()
    {
        using var host = await HostAsync();
        var setups = host.Services.GetRequiredService<SmithmagicSetups>();
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await _play.EnterAsync(301);

        // The bags lack the Pa Vi, which DofusFM chooses for vitality 16 of 20, and the setup does not restock.
        connection.Server(RunesBut(TestPlay.PaVitalityRuneId, withAmulet: false));
        connection.Server(new WorkshopStartedEvent { SkillId = 168 });

        var added = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        added.Objects.Add(new InventoryObject { Item = Amulet(16, 20, 1), Position = InventoryItem.NotWorn });
        connection.Server(added);
        await bot.ProcessedAsync();
        setups.Save(new SmithmagicSetup { ItemId = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }], RefreshPrices = false });

        var run = bot.StartActivity(new SmithmagicActivity(_play.Tables, setups, _prices), "Forgemagie");

        Assert.Equal(ActivityOutcome.Failed, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        Assert.Empty(connection.Sent);

        // The summary says it, and the card's problem, in the player's words (D639).
        var stopped = await DrawAsync(runner, bot, "smithmagic-rune-out");

        Assert.Contains("Arrêté : plus de runes pour Vitalité", stopped);
        Assert.Contains("Plus de Rune Pa Vi pour la ligne Vitalité : réapprovisionne-la à la main puis relance.", stopped);
    }

    [Fact]
    public async Task AProfilesSmithmagicShowsTheKamasItsRunesCostWhileItRunsAndOnceItStopped()
    {
        using var host = await HostAsync();
        var setups = host.Services.GetRequiredService<SmithmagicSetups>();
        var profile = await host.Services.GetRequiredService<AssetLibrary>().SaveProfileAsync("fm", SmithmagicModule.ActivityId, "{}", TestContext.Current.CancellationToken);
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await InTheWorkshopAsync();
        var now = _play.Time.GetUtcNow();
        var stacks = new Dictionary<int, (int Rune, long Price)>
        {
            [501] = (TestPlay.VitalityRuneId, 1_500),
            [502] = (TestPlay.PaVitalityRuneId, 4_200),
            [504] = (TestPlay.ChanceRuneId, 900),
            [505] = (TestPlay.PaChanceRuneId, 3_800),
        };

        // As the owner's « fm » profile of 4 December 2026: its runes priced a minute before, the run played by the profile's
        // behavior, whose panel said « 0 K » while its runes cost kamas (D640).
        foreach (var (rune, price) in stacks.Values)
            _prices.Set(rune, price, now.AddMinutes(-1));

        setups.Save(new SmithmagicSetup { ItemId = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }], RefreshPrices = false });

        var run = host.Services.GetRequiredService<ProfileStarter>().Start(bot, profile).Run!;

        // Two runes, each failing and leaving the amulet as it was, whichever DofusFM picked.
        Assert.IsNotType<SmithmagicActivity>(run.Activity);
        await TestWalks.SentAsync(_play, connection, 1);
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Failure, Details = new SmithmagicDetails { Item = Amulet(16, 19, 1), MagicPool = 0 } });
        await TestWalks.SentAsync(_play, connection, 2);
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Failure, Details = new SmithmagicDetails { Item = Amulet(16, 19, 1), MagicPool = 0 } });
        await Polling.UntilAsync(() => run.Activity.Playing is SmithmagicActivity { Session.Runes: 2 });

        var spent = connection.Sent.OfType<ExchangeObjectUseInWorkshopRequest>().Take(2).Sum(use => stacks[use.Uid].Price);
        var cost = string.Format(Localizer.English, "{0:N0} K", spent);
        var running = "";

        // Read once drawn, the last drawing English; the texts are the French one's.
        await DrawAsync(runner, bot, "smithmagic-profile-costs", (tab, _, _) => running = tab.Workshop.Spent);
        run.Stop();
        await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion);

        var over = "";
        var summary = await DrawAsync(runner, bot, "smithmagic-profile-stopped", (tab, _, _) => over = tab.Workshop.Spent);

        Assert.True(spent > 0);
        Assert.Equal((cost, cost), (running, over));
        Assert.Contains(summary, text => text.Contains(string.Format(Localizer.French, "{0:N0} K", spent), StringComparison.Ordinal));
    }

    [Fact]
    public async Task AnExoRunCountsItsTriesAndTheirKamasWhileItRunsAndInItsSummary()
    {
        using var host = await HostAsync();
        var setups = host.Services.GetRequiredService<SmithmagicSetups>();
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await _play.EnterAsync(301);
        var inventory = new InventoryContentEvent();

        // The amulet's lines at their targets: the run passes the action rune, priced 30,000, from the first rune on.
        inventory.Objects.Add(new InventoryObject { Item = new ObjectItem { Uid = 508, ItemId = TestPlay.ActionRuneId, Quantity = 40 }, Position = InventoryItem.NotWorn });
        connection.Server(inventory);
        connection.Server(new WorkshopStartedEvent { SkillId = 168 });

        var added = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        added.Objects.Add(new InventoryObject { Item = Amulet(20, 20, 1), Position = InventoryItem.NotWorn });
        connection.Server(added);
        await bot.ProcessedAsync();
        _prices.Set(TestPlay.ActionRuneId, 30_000, _play.Time.GetUtcNow());
        setups.Save(new SmithmagicSetup { ItemId = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }], Run = SmithmagicRun.Exo, Exo = ExoTarget.ActionPoints, RefreshPrices = false });

        var activity = new SmithmagicActivity(_play.Tables, setups, _prices);
        var run = bot.StartActivity(activity, "Forgemagie");
        var failed = new SmithmagicResultEvent { Result = SmithmagicResult.Failure, Details = new SmithmagicDetails { Item = Amulet(20, 20, 1), MagicPool = 0 } };

        Assert.IsType<ExchangeObjectUseInWorkshopRequest>(await TestWalks.SentAsync(_play, connection, 1));
        connection.Server(failed);
        Assert.IsType<ExchangeObjectUseInWorkshopRequest>(await TestWalks.SentAsync(_play, connection, 2));

        // One exo rune passed, the second in flight: the counter beside the runes (D637).
        var running = await DrawAsync(runner, bot, "smithmagic-exo-run");

        Assert.Contains(running, text => text.StartsWith("Essais d'exo : 1 · 30", StringComparison.Ordinal) && text.EndsWith(" dépensés", StringComparison.Ordinal));

        // Stopped after the second: the summary keeps the count.
        run.Stop();
        connection.Server(failed);
        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));

        var summary = await DrawAsync(runner, bot, "smithmagic-exo-summary");

        Assert.Contains(summary, text => text.StartsWith("Essais d'exo : 2 · 60", StringComparison.Ordinal) && text.EndsWith(" dépensés en runes", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ARunStartedAgainOnTheSameAmuletShowsItsTotalsBesideTheRunsOwnAndAResetAskedFirstForgetsThem()
    {
        using var host = await HostAsync();
        var setups = host.Services.GetRequiredService<SmithmagicSetups>();
        var items = host.Services.GetRequiredService<SmithmagicItems>();
        var exoRuns = host.Services.GetRequiredService<ExoRuns>();
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await _play.EnterAsync(301);
        var inventory = new InventoryContentEvent();

        inventory.Objects.Add(new InventoryObject { Item = new ObjectItem { Uid = 508, ItemId = TestPlay.ActionRuneId, Quantity = 40 }, Position = InventoryItem.NotWorn });
        connection.Server(inventory);
        connection.Server(new WorkshopStartedEvent { SkillId = 168 });

        void PutIn()
        {
            var added = new ExchangeObjectsAddedEvent { MagicPool = 0 };

            added.Objects.Add(new InventoryObject { Item = Amulet(20, 20, 1), Position = InventoryItem.NotWorn });
            connection.Server(added);
        }

        PutIn();
        await bot.ProcessedAsync();
        _prices.Set(TestPlay.ActionRuneId, 30_000, _play.Time.GetUtcNow());
        setups.Save(new SmithmagicSetup { ItemId = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }], Run = SmithmagicRun.Exo, Exo = ExoTarget.ActionPoints, RefreshPrices = false });

        var failed = new SmithmagicResultEvent { Result = SmithmagicResult.Failure, Details = new SmithmagicDetails { Item = Amulet(20, 20, 1), MagicPool = 0 } };
        var first = bot.StartActivity(new SmithmagicActivity(_play.Tables, setups, _prices, exoRuns: exoRuns, items: items), "Forgemagie");

        // Two exo runes, then the server answers the third for another object: the run fails closed.
        await TestWalks.SentAsync(_play, connection, 1);
        connection.Server(failed);
        await TestWalks.SentAsync(_play, connection, 2);
        connection.Server(failed);
        await TestWalks.SentAsync(_play, connection, 3);

        var other = Amulet(20, 20, 1);

        other.Uid = AmuletUid + 1;
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Failure, Details = new SmithmagicDetails { Item = other, MagicPool = 0 } });
        Assert.Equal(ActivityOutcome.Failed, await TestWalks.AdvanceUntilDoneAsync(_play.Time, first.Completion));

        // The player puts the same amulet back and starts again: one exo rune passed, the next in flight.
        connection.Server(new ExchangeObjectRemovedEvent { Uid = AmuletUid + 1 });
        PutIn();
        await bot.ProcessedAsync();

        var run = bot.StartActivity(new SmithmagicActivity(_play.Tables, setups, _prices, exoRuns: exoRuns, items: items), "Forgemagie");

        await TestWalks.SentAsync(_play, connection, 4);
        connection.Server(failed);
        await TestWalks.SentAsync(_play, connection, 5);

        var running = await DrawAsync(runner, bot, "smithmagic-item-totals");

        // The amulet's three runes under its title, beside the run's own exo try.
        Assert.Contains("Cet objet", running);
        Assert.Contains($"3 runes · {string.Format(Localizer.French, "{0:N0} K", 90_000)} · 3 essais d'exo", running);
        Assert.Contains(running, text => text.StartsWith("Essais d'exo : 1 · 30", StringComparison.Ordinal));

        run.Stop();
        connection.Server(failed);
        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));

        // The summary says the run's own two and the amulet's four; the reset asks first, then forgets them.
        var asked = "";
        var after = true;
        var summary = await DrawAsync(runner, bot, "smithmagic-item-totals-summary", (tab, window, both) =>
        {
            var main = (MainViewModel)window.DataContext!;

            tab.Workshop.ResetItemTotalsCommand.Execute(null);

            var question = Assert.IsType<QuestionViewModel>(main.Dialogs.Current);

            asked = question.Title;
            question.ConfirmCommand.Execute(null);
            main.Refresh();
            after = tab.Workshop.HasItemTotals;
        });

        Assert.Contains(summary, text => text.StartsWith("Essais d'exo : 2 · 60", StringComparison.Ordinal));
        Assert.Contains(summary, text => text == $"Cet objet : 4 runes · {string.Format(Localizer.French, "{0:N0} K", 120_000)} · 4 essais d'exo");
        Assert.Equal("Reset this item's totals?", asked);
        Assert.False(after);
        Assert.Null(items.Find(new SmithmagicItemKey(AmuletUid, TestPlay.AmuletId)));
        Assert.Equal(new ExoRate(1, 4, 0), exoRuns.RateOf(TestPlay.AmuletId, 1));
    }

    [Fact]
    public async Task AnExoSetupSaysBesideTheCraftWhatItsExoEarnsAgainstTheMarketplaceAndItsOwnChanceReckonsItAgain()
    {
        using var host = await HostAsync(listings: true);
        var setups = host.Services.GetRequiredService<SmithmagicSetups>();
        var listings = host.Services.GetRequiredService<ItemListings>();
        var runner = await TestHosts.RunningAsync(host);
        var (_, bot) = await InTheWorkshopAsync();
        var now = _play.Time.GetUtcNow();

        // An amulet with the action exo at 5,500,000, a base rolled 92 % at 500,000; the action rune at 30,000, vitality at 50.
        _prices.Set(TestPlay.ActionRuneId, 30_000, now);
        _prices.Set(TestPlay.VitalityRuneId, 50, now);
        listings.Remember(0, new ItemListing(TestPlay.AmuletId, now, [
            new ListedObject(1, 5_500_000, [new(TestPlay.VitalityEffect, 20), new(TestPlay.ChanceEffect, 20), new(TestPlay.ActionEffect, 1)]),
            new ListedObject(2, 500_000, [new(TestPlay.VitalityEffect, 20), new(TestPlay.ChanceEffect, 19), new(TestPlay.MovementEffect, 1)]),
        ]));
        setups.Save(new SmithmagicSetup { ItemId = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }], Run = SmithmagicRun.Exo, Exo = ExoTarget.ActionPoints, RefreshPrices = false });

        var (chip, tip, own) = ("", "", "");
        var french = await DrawAsync(runner, bot, "smithmagic-exo", (tab, window, _) =>
        {
            var setup = tab.Workshop.Setup!;

            (chip, tip) = (setup.ExoProfit, setup.ExoProfitTip);

            // Twice the page's chance on this item: 50 tries.
            setup.ExoChance = 2;
            ((MainViewModel)window.DataContext!).Refresh();
            Dispatcher.UIThread.RunJobs();
            own = tab.Workshop.Setup!.ExoProfit;
        });

        // 100 tries of the rune and of the 5,000 of vitality runes its weight takes back: 4,000,000 with the base.
        Assert.StartsWith("Exo AP: market 5,500,000 K · cost 4,000,000 K · margin +1,500,000 K (38%) · base ≥ 80%", chip, StringComparison.Ordinal);
        Assert.Contains("The marketplace's tax is not counted.", tip, StringComparison.Ordinal);
        Assert.Contains("Chance a try takes: 1%, assumed until tries are recorded", tip, StringComparison.Ordinal);
        Assert.StartsWith("Exo AP: market 5,500,000 K · cost 2,250,000 K · margin +3,250,000 K", own, StringComparison.Ordinal);
        Assert.Contains(french, text => text.StartsWith("Exo PA : HDV ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ASavedSetupStartsOnTheFirstOfItsItemInTheBagsIsRefusedWithoutOneAndWaitsWhileTheCharacterIsBusy()
    {
        using var host = await HostAsync();
        var setups = host.Services.GetRequiredService<SmithmagicSetups>();
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(_play, bought: 10);

        // Two rings in the bags, no sword: the amulet is in the workshop.
        foreach (var uid in new[] { 952, 951 })
            connection.Server(new ObjectAddedEvent { Object = new InventoryObject { Item = new ObjectItem { Uid = uid, ItemId = TestPlay.RingId, Quantity = 1 }, Position = InventoryItem.NotWorn } });

        await bot.ProcessedAsync();
        setups.Save(new SmithmagicSetup { ItemId = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }], RefreshPrices = false });
        setups.Save(new SmithmagicSetup { ItemId = TestPlay.RingId, RefreshPrices = false });
        setups.Save(new SmithmagicSetup { ItemId = TestPlay.SwordItemId, RefreshPrices = false });

        var (idle, refused, started, busy) = (new List<(bool, string)>(), "", "", new List<(bool, string)>());

        await DrawAsync(runner, bot, "smithmagic-saved", (tab, window, both) =>
        {
            var main = (MainViewModel)window.DataContext!;

            ScrollTo(window, "SavedPanel");
            both("smithmagic-saved-start");

            // Drawn in French then English: the rows were made again in English.
            var rows = tab.Workshop.SavedSetups;

            idle = [.. rows.Select(row => (row.CanStart, row.StartTip))];
            rows.Single(row => row.ItemId == TestPlay.SwordItemId).StartCommand.Execute(null);
            refused = main.Toasts.Recent[^1].Text;
            rows.Single(row => row.ItemId == TestPlay.RingId).StartCommand.Execute(null);
            started = main.Toasts.Recent[^1].Text;
            main.Refresh();
            Dispatcher.UIThread.RunJobs();
            busy = [.. tab.Workshop.SavedSetups.Select(row => (row.CanStart, row.StartTip))];
        });

        Assert.Equal(3, idle.Count);
        Assert.All(idle, row => Assert.True(row.Item1));
        Assert.Contains(idle, row => row.Item2.StartsWith("Start a run of Moss Amulet · Standard from here", StringComparison.Ordinal));
        Assert.EndsWith(" is not in the bags: put one there first, it is not taken from the bank", refused, StringComparison.Ordinal);
        Assert.EndsWith(": 2 in the bags, the first one taken (id 951)", started, StringComparison.Ordinal);
        Assert.All(busy, row => Assert.Equal((false, "The character is busy with another activity or a trip"), row));

        // The ring's run takes it out of the amulet's workshop first.
        var run = Assert.IsType<SmithmagicActivity>(bot.Activity?.Activity);

        Assert.IsType<DialogLeaveRequest>(await TestWalks.SentAsync(_play, connection, 1));
        bot.Activity!.Stop();
        connection.Server(new ExchangeLeaveEvent());
        await TestWalks.AdvanceUntilDoneAsync(_play.Time, bot.Activity.Completion);
        Assert.Equal(0, run.Runes);
    }

    [Fact]
    public async Task WithTheRunesMarketplaceOpenTheRefreshAsksItInPlaceWithoutWalking()
    {
        using var host = await HostAsync();
        var setups = host.Services.GetRequiredService<SmithmagicSetups>();
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await _play.EnterAsync(301);

        setups.Save(new SmithmagicSetup { ItemId = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }, new() { Characteristic = 23, Floor = 0 }] });
        connection.Server(new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { TestPlay.RuneType } } });
        await bot.ProcessedAsync();
        _market.IsOpen = true;

        var (label, can) = ("", false);

        await DrawAsync(runner, bot, "smithmagic-refresh-in-place", (tab, _, _) =>
        {
            (label, can) = (tab.Workshop.RefreshPricesLabel, tab.Workshop.CanRefreshPrices);
            tab.Workshop.RefreshPricesCommand.Execute(null);
        });

        // The saved setup's runes, asked of the marketplace open: no walk, no dialog left.
        _play.Time.Advance(TimeSpan.FromMinutes(1));
        await bot.ProcessedAsync();

        Assert.Equal(("Refresh rune prices", true), (label, can));
        Assert.Equal(TestRuneTrip.AmuletRunes, Assert.Single(_market.Asked));
        Assert.DoesNotContain(connection.Sent, request => request is MapMovementRequest or DialogLeaveRequest);
    }

    [Fact]
    public async Task WithNoMarketplaceOpenTheRefreshWalksToTheNearestReadsEachRuneSaysHowFarItIsAndPutsTheItemBack()
    {
        using var host = await HostAsync();
        var setups = host.Services.GetRequiredService<SmithmagicSetups>();
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(_play);
        var now = _play.Time.GetUtcNow();

        setups.Save(new SmithmagicSetup { ItemId = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }, new() { Characteristic = 23, Floor = 0 }] });

        // Every rune priced an hour ago, but the vitality rune's, three.
        foreach (var rune in TestRuneTrip.AmuletRunes)
            _prices.Set(rune, 500, now.AddHours(rune is TestPlay.VitalityRuneId ? -3 : -1));

        var (label, tip) = ("", "");

        // No marketplace open: the button says it walks there, and the costs say how old the oldest price is.
        var costs = await DrawAsync(runner, bot, "smithmagic-costs-age", (tab, _, _) =>
        {
            (label, tip) = (tab.Workshop.RefreshPricesLabel, tab.Workshop.RefreshPricesTip);
            tab.Workshop.RefreshPricesCommand.Execute(null);
        });

        Assert.Contains("Prix le plus ancien vu il y a 3 h", costs);
        Assert.Contains("Relever les prix à l'HDV", costs);
        Assert.Equal("Fetch prices at the HDV", label);
        Assert.StartsWith("No runes' marketplace is open", tip, StringComparison.Ordinal);

        // Out of the workshop, to the marketplace, each rune of the setup read: drawn as the third is asked.
        var trip = new TestRuneTrip(_play, connection);
        var reading = new List<string>();

        await trip.LeaveTheWorkshopAsync();
        await trip.ToTheMarketplaceAsync();
        await trip.ReadAsync(new Dictionary<int, long> { [TestPlay.VitalityRuneId] = 480 }, TestRuneTrip.AmuletRunes, async index =>
        {
            if (index == 2)
                reading = await DrawAsync(runner, bot, "smithmagic-price-trip");
        });
        await trip.BackAsync();
        await Polling.UntilAsync(() =>
        {
            _play.Time.Advance(TimeSpan.FromMilliseconds(100));

            return bot.State.Workshop?.Item?.InstanceId == TestRuneTrip.AmuletUid && host.Services.GetRequiredService<IPriceTrips>().StepOf(bot.Key) is null;
        });

        Assert.Contains("Relevé des prix en cours", reading);
        Assert.Contains("Relevé des prix 2/4", reading);
        Assert.Contains("Prix le plus ancien vu il y a 3 h", reading);
        Assert.Contains(reading, text => text.StartsWith("Relevé des prix : ", StringComparison.Ordinal) && text.EndsWith(", 3 sur 4", StringComparison.Ordinal));
        Assert.DoesNotContain(connection.Sent, request => request is MarketBuyRequest);
    }

    // A Padgref ring of the bags, each line rolled at a share of its range.
    private static ObjectItem Padgref(int uid, double share)
    {
        var item = new ObjectItem { Uid = uid, ItemId = TestPlay.RingTwinId, Quantity = 1 };

        foreach (var line in TestPlay.RingLines)
            item.Effects.Add(new ObjectEffect { ActionId = line.Effect, Integer = line.Least + (int)Math.Round((Math.Max(line.Most, line.Least) - line.Least) * share) });

        return item;
    }

    // The Padgref ring's setup: each line to the middle of its range, then an exo.
    private static SmithmagicSetup PadgrefSetup(string name, ExoTarget exo)
    {
        return new SmithmagicSetup
        {
            Id = Guid.NewGuid(),
            Name = name,
            ItemId = TestPlay.RingTwinId,
            Lines = [.. TestPlay.RingLines.Select(line => new RuneLine { Characteristic = line.Characteristic, Floor = line.Least + ((Math.Max(line.Most, line.Least) - line.Least + 1) / 2) })],
            Run = SmithmagicRun.Exo,
            Exo = exo,
            RefreshPrices = false,
        };
    }

    [Fact]
    public async Task TheQueueListsTheBagsObjectsWithTheirCardAndCyclesFiveRingsOnTwoSetupsAndSaysEachEmptyState()
    {
        using var host = await HostAsync();
        var setups = host.Services.GetRequiredService<SmithmagicSetups>();
        var queues = host.Services.GetRequiredService<SmithmagicQueues>();
        var items = host.Services.GetRequiredService<SmithmagicItems>();
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await _play.EnterAsync(TestPlay.TreeCell + 14);

        connection.Server(Beside(TestPlay.TreeCell + 14));
        await bot.ProcessedAsync();

        // Before the bags are read: the queue asks to connect.
        var unread = new List<string>();

        await DrawAsync(runner, bot, "smithmagic-queue-map", (tab, _, both) =>
        {
            tab.ShowQueueCommand.Execute(null);
            unread = both("smithmagic-queue-unread");
        });

        // Runes alone in the bags: nothing to forge.
        var bags = new InventoryContentEvent { Kamas = 4_000_000 };

        bags.Objects.Add(new[] { (508, TestPlay.ActionRuneId), (509, TestPlay.MovementRuneId) }.Select(rune => new InventoryObject { Item = new ObjectItem { Uid = rune.Item1, ItemId = rune.Item2, Quantity = 40 }, Position = InventoryItem.NotWorn }));
        connection.Server(bags);
        await bot.ProcessedAsync();

        var runesOnly = new List<string>();

        await DrawAsync(runner, bot, "smithmagic-queue-runes", (tab, _, both) =>
        {
            tab.ShowQueueCommand.Execute(null);
            runesOnly = both("smithmagic-queue-no-equipment");
        });

        // Five Padgref rings and the amulet: the ring's two setups, none of the amulet's.
        var rings = new[] { (1_001, 1.0), (1_002, 0.2), (1_003, 0.6), (1_004, 0.4), (1_005, 0.8) };

        foreach (var (uid, share) in rings)
            connection.Server(new ObjectAddedEvent { Object = new InventoryObject { Item = Padgref(uid, share), Position = InventoryItem.NotWorn } });

        connection.Server(new ObjectAddedEvent { Object = new InventoryObject { Item = Amulet(16, 19, 1), Position = InventoryItem.NotWorn } });
        await bot.ProcessedAsync();

        var action = setups.Save(PadgrefSetup("Exo PA", ExoTarget.ActionPoints));
        var movement = setups.Save(PadgrefSetup("Exo PM", ExoTarget.MovementPoints));
        var (empty, card, open) = (new List<string>(), new List<string>(), (InventoryCardViewModel?)null);

        await DrawAsync(runner, bot, "smithmagic-queue-bags", (tab, _, both) =>
        {
            tab.ShowQueueCommand.Execute(null);
            empty = both("smithmagic-queue-empty");
            open = tab.Queue.Cards.Single(card => card.Uid == 1_001);
            open.OpenCommand.Execute(null);
            card = both("smithmagic-queue-card");
        });

        // Queued on its two setups, one ring done, one no longer in the bags; their totals so far.
        foreach (var (uid, index) in rings.Select((ring, index) => (ring.Item1, index)))
            queues.Update(bot.State.Key, queue => queue.Add(new SmithmagicQueueEntry { ItemUid = uid, ItemId = TestPlay.RingTwinId, SetupId = index % 2 == 0 ? action.Id : movement.Id }));

        queues.Update(bot.State.Key, queue => queue.With(1_005, entry => entry with { Status = SmithmagicQueueStatus.Done }).Add(new SmithmagicQueueEntry { ItemUid = 1_006, ItemId = TestPlay.RingTwinId, SetupId = movement.Id }));

        var at = _play.Time.GetUtcNow();

        foreach (var (uid, runes) in new[] { (1_001, 6), (1_002, 3), (1_005, 9) })
        {
            for (var rune = 0; rune < runes; rune++)
                items.Add(new SmithmagicItemKey(uid, TestPlay.RingTwinId), new SmithmagicStep(TestPlay.ActionRuneId, 1, 0, 0, ForgeOutcome.EC, 0, 180_000, at), TimeSpan.FromSeconds(2), (1, 180_000, Guid.Empty));
        }

        // The queue's run: the first ring put in the open workshop, its exo rune passed, its result not back yet.
        connection.Server(new WorkshopStartedEvent { SkillId = TestPlay.JewelmagusSkillId });
        await bot.ProcessedAsync();

        var activity = new SmithmagicActivity(_play.Tables, setups, _prices, null, null, _game.Texts, items, queues);
        var run = bot.StartActivity(activity);

        Assert.Equal(new ExchangeObjectMoveRequest { Uid = 1_001, Quantity = 1 }, await TestWalks.SentAsync(_play, connection, 1));

        var added = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        added.Objects.Add(new InventoryObject { Item = Padgref(1_001, 1.0), Position = InventoryItem.NotWorn });
        connection.Server(added);
        Assert.Equal(508, Assert.IsType<ExchangeObjectUseInWorkshopRequest>(await TestWalks.SentAsync(_play, connection, 2)).Uid);

        // The sixth was not found as the cycle passed it.
        queues.Update(bot.State.Key, queue => queue.With(1_006, entry => entry with { Status = SmithmagicQueueStatus.Missing }));

        var (queued, rows, picker) = (new List<string>(), (IReadOnlyList<QueueRowViewModel>)[], new List<string>());

        await DrawAsync(runner, bot, "smithmagic-queue-workshop", (tab, _, both) =>
        {
            tab.ShowQueueCommand.Execute(null);
            queued = both("smithmagic-queue-running");
            rows = tab.Queue.Rows;

            // The second ring's setup, opened from its row: the editor, its setup picker above it.
            rows[1].EditSetupCommand.Execute(null);
            picker = both("smithmagic-queue-picker");
        });

        run.Stop();
        connection.Server(Result(SmithmagicResult.Failure, Padgref(1_001, 1.0)));
        await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion);

        Assert.Contains("Sac pas encore lu", unread);
        Assert.Contains("Rien à forgemager", runesOnly);
        Assert.Contains("La file est vide", empty);
        Assert.Equal(["Amulette en Mousse", "Anneau de Padgref"], empty.Where(text => text is "Anneau de Padgref" or "Amulette en Mousse").Distinct());
        Assert.Contains("Créer un réglage", empty);

        // The open card, as the game's tooltip: its set in yellow, then its effects.
        Assert.NotNull(open);
        Assert.Contains("Panoplie de Padgref", card);
        Assert.Contains("EFFETS", card);
        Assert.Contains("100 Vitalité", card);
        Assert.Contains("Niveau 110 · Anneau", card);

        // The rows in the queue's order, the first running, the last done.
        Assert.Equal([1_001, 1_002, 1_003, 1_004, 1_005, 1_006], rows.Select(row => row.Uid));
        Assert.Equal((true, false, true, true), (rows[0].IsRunning, rows[1].IsRunning, rows[4].IsDone, rows[5].IsMissing));
        Assert.Contains("Introuvable", queued);
        Assert.Contains("En cours", queued);
        Assert.Contains("Terminé", queued);
        Assert.Contains("10/10 à l'objectif", queued);
        Assert.Contains("Exo PM", queued);
        Assert.Contains("Exo PM", picker);
        Assert.Contains("Retour à la file", picker);
    }

    private static SmithmagicResultEvent Result(SmithmagicResult result, ObjectItem item)
    {
        return new SmithmagicResultEvent { Result = result, Details = new SmithmagicDetails { Item = item, MagicPool = 0, Change = SmithmagicDetails.Types.MagicPoolChange.Unchanged } };
    }

    // What is on the workshop's map, the character beside its tree, which the tests list as the workshop.
    private static MapInformationEvent Beside(int cell)
    {
        var information = TestPlay.Information(cell);

        information.InteractiveElements.Add(new InteractiveElement { ElementId = TestPlay.TreeElementId, InteractiveId = 120, OnCurrentMap = true, EnabledSkills = { new InteractiveSkill { SkillId = 168, InstanceId = 523_832 } } });

        return information;
    }

    // The bags: each of the amulet's runes but one, ten of each, kamas, and the amulet when it is out of the workshop.
    private static InventoryContentEvent RunesBut(int lacking, bool withAmulet)
    {
        var inventory = new InventoryContentEvent { Kamas = 100_000 };
        int[] runes = [TestPlay.VitalityRuneId, TestPlay.PaVitalityRuneId, TestPlay.RaVitalityRuneId, TestPlay.ChanceRuneId, TestPlay.PaChanceRuneId, TestPlay.RaChanceRuneId];

        inventory.Objects.Add(runes.Where(rune => rune != lacking).Select((rune, index) => new InventoryObject { Item = new ObjectItem { Uid = 501 + index, ItemId = rune, Quantity = 10 }, Position = InventoryItem.NotWorn }));

        if (withAmulet)
            inventory.Objects.Add(new InventoryObject { Item = Amulet(16, 20, 1), Position = InventoryItem.NotWorn });

        return inventory;
    }

    private static void ScrollTo(MainWindow window, string name)
    {
        window.GetVisualDescendants().OfType<Control>().Single(control => control.Name == name).BringIntoView();
        Dispatcher.UIThread.RunJobs();
    }

    private static CharacterTabViewModel Tab(MainViewModel main)
    {
        return (CharacterTabViewModel)main.Editor.Items.Single(item => item.Content is CharacterTabViewModel).Content;
    }

    // The bot's loop takes in what the server sent, while the UI thread waits for it.
    private static void Waiting(BotActor bot)
    {
        bot.ProcessedAsync().GetAwaiter().GetResult();
    }
}
