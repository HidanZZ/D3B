using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Characters;
using D3B.App.Views;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Pages;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Bot.Smithmagic;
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
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace D3B.App.Tests.Views;

public sealed class SmithmagicViewsTests : IAsyncDisposable
{
    private const int AmuletUid = 900;

    private readonly TestPlay _play = new();
    private readonly TestGameData _game = new();
    private readonly TemporaryDirectory _directory = new();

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
            tab.Setup!.Rows[1].Ignored = true;
            tab.Setup.SaveCommand.Execute(null);
            window.Close();

            return (profile, waiting, setups.Find(TestPlay.AmuletId));
        });

        Assert.DoesNotContain("Lines", profile);
        Assert.Contains("Not saved", waiting);
        Assert.Contains("Waiting for the item's setup: the bot passes no rune until you save it.", waiting);
        Assert.Contains("Vitality", waiting);
        Assert.Contains("16–20", waiting);
        Assert.Contains("Ignore", waiting);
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

        var (running, lines) = await OnTheUIThreadAsync(() =>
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

            return (running, tab.Setup!.Rows.Select(row => row.Current).ToList());
        });

        run.Stop();
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Failure, Details = new SmithmagicDetails { Item = Amulet(17, 18, 1), MagicPool = 0.4f } });
        await run.Completion;

        Assert.Equal(["17", "18", "1"], lines);
        Assert.Contains("Saved", running);
        Assert.Contains("Runes 1", running);
        Assert.Contains("Reliquat 0.4", running);
    }

    private static ObjectItem Ring(IReadOnlyDictionary<int, int> values)
    {
        var item = new ObjectItem { Uid = AmuletUid + 50, ItemId = TestPlay.RingId, Quantity = 1 };

        foreach (var (effect, value) in values)
            item.Effects.Add(new ObjectEffect { ActionId = effect, Integer = value });

        return item;
    }

    /// <summary>
    /// Opens the character's tab in a window at the owner's size, draws it in French then in English, and returns the
    /// French texts. It all runs in one dispatch: the headless session resets the application between two.
    /// </summary>
    private static Task<List<string>> DrawAsync(HostRunner runner, BotActor bot, string name, Action<CharacterTabViewModel, MainWindow>? then = null)
    {
        return OnTheUIThreadAsync(() =>
        {
            Localizer.Instance.Use(Localizer.French);

            var main = new MainViewModel(runner, Localizer.Instance);
            var window = new MainWindow { DataContext = main, Width = 1568, Height = 846 };
            var french = new List<string>();

            main.Refresh();
            window.Show();
            main.Refresh();
            main.OpenCharacter(bot.Key);

            foreach (var language in new[] { Localizer.French, Localizer.English })
            {
                Localizer.Instance.Use(language);
                main.Refresh();
                Dispatcher.UIThread.RunJobs();
                main.Refresh();
                Slides.Finish();
                Drawings.Draw(window, $"{name}-{(language.Equals(Localizer.French) ? "fr" : "en")}");

                if (language.Equals(Localizer.French))
                    french = Texts(window);
            }

            then?.Invoke((CharacterTabViewModel)main.Editor.Items.Single(item => item.Content is CharacterTabViewModel).Content, window);
            window.Close();

            return french;
        });
    }

    [Fact]
    public async Task TheWorkspaceTakesTheMapsPlaceClosedWaitingForTheRingsSetupThenRunningWithItsHistory()
    {
        using var host = await HostAsync();
        var setups = host.Services.GetRequiredService<SmithmagicSetups>();
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await _play.EnterAsync(301);
        var activity = new SmithmagicActivity(_play.Tables, setups);
        var run = bot.StartActivity(activity, "Forgemagie");

        await Polling.UntilAsync(() => activity.Report is not null);

        var closed = await DrawAsync(runner, bot, "smithmagic-closed");

        Assert.Contains("Aucun objet dans un atelier", closed);
        Assert.Empty(connection.Sent);

        // The ring in the workshop, each line rolled toward its middle, a stack of each line's runes in the bags.
        var values = TestPlay.RingLines.ToDictionary(line => line.Effect, line => line.Least + ((Math.Max(line.Most, line.Least) - line.Least) / 3));
        var stacks = TestPlay.RingLines.Select(line => (line.Effect, line.Rune, line.Bonus))
            .Concat(TestPlay.RingPaRunes)
            .Append((TestPlay.VitalityEffect, TestPlay.PaVitalityRuneId, 15))
            .Select((rune, index) => (Uid: 700 + index, Rune: rune.Item2, Effect: rune.Item1, Bonus: rune.Item3))
            .ToList();
        var inventory = new InventoryContentEvent();

        inventory.Objects.Add(stacks.Select(stack => new InventoryObject { Item = new ObjectItem { Uid = stack.Uid, ItemId = stack.Rune, Quantity = 40 }, Position = InventoryItem.NotWorn }));
        connection.Server(inventory);
        connection.Server(new WorkshopStartedEvent { SkillId = 164 });

        var added = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        added.Objects.Add(new InventoryObject { Item = Ring(values), Position = InventoryItem.NotWorn });
        connection.Server(added);
        await bot.ProcessedAsync();

        // Range ignored, its single value already reached, then saved: the run starts.
        var waiting = await DrawAsync(runner, bot, "smithmagic-waiting", (tab, _) =>
        {
            tab.Setup!.Rows.Single(row => row.Name == "Range").Ignored = true;
            tab.Setup.SaveCommand.Execute(null);
        });

        Assert.Contains("Non enregistré", waiting);
        Assert.Contains("101–200", waiting);
        Assert.Contains("Initiative", waiting);
        Assert.Empty(connection.Sent);

        // Six runes: each lands every other time, its line raised by its bonus.
        for (var rune = 1; rune <= 6; rune++)
        {
            var sent = connection.Sent.Count;

            await Polling.UntilAsync(() =>
            {
                _play.Time.Advance(TimeSpan.FromSeconds(1));

                return connection.Sent.Count > sent;
            });

            var request = (ExchangeObjectUseInWorkshopRequest)connection.Sent[^1];
            var used = stacks.Single(stack => stack.Uid == request.Uid);

            if (rune % 2 == 1)
                values[used.Effect] += used.Bonus;

            connection.Server(new SmithmagicResultEvent { Result = rune % 2 == 1 ? SmithmagicResult.Success : SmithmagicResult.Failure, Details = new SmithmagicDetails { Item = Ring(values), MagicPool = 0 } });
            await bot.ProcessedAsync();
        }

        await Polling.UntilAsync(() => activity.Runes == 6);

        // The switch under the workspace brings the map back for as long as the workshop lasts.
        var clean = false;
        var map = false;
        var running = await DrawAsync(runner, bot, "smithmagic-running", (tab, window) =>
        {
            // The setup made again in English, its lists bound anew, is still the one saved.
            clean = !tab.Setup!.IsDirty;
            tab.ShowMapCommand.Execute(null);
            Slides.Finish();
            Drawings.Draw(window, "smithmagic-map-en");
            map = window.GetVisualDescendants().OfType<Panel>().Single(panel => panel.Name == "Surface").IsEffectivelyVisible && !tab.ShowsWorkshop;
        });

        run.Stop();
        await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion);

        Assert.Contains("Enregistré", running);
        Assert.Contains("Dernières runes", running);
        Assert.Contains("Runes 6", running);
        Assert.Contains("Atelier", running);
        Assert.True(clean);
        Assert.True(map);
    }
}
