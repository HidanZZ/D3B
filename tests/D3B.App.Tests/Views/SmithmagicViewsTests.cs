using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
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
    public async Task TheSmithmagicProfileListsTheItemsLinesWithTheirRangeTheirValueNowAndWhatTheRunDoesOfThem()
    {
        using var host = await HostAsync();
        var definition = host.Services.GetRequiredService<ActivityCatalog>().All.Single();
        var settings = new SmithmagicSettings
        {
            Item = TestPlay.AmuletId,
            Lines = [new() { Characteristic = 11, Floor = 20, AllowPa = true }, new() { Characteristic = 13, Floor = 18, Priority = LinePriority.B }],
            StopOnDrop = DropStop.MovementPoints,
        };

        await host.Services.GetRequiredService<AssetLibrary>().SaveProfileAsync("Moss amulet", SmithmagicModule.ActivityId, definition.Settings.Write(settings), TestContext.Current.CancellationToken);

        var runner = await TestHosts.RunningAsync(host);

        await InTheWorkshopAsync();

        var (english, french) = await OnTheUIThreadAsync(() =>
        {
            var localizer = Localizer.Instance;

            localizer.Use(Localizer.English);

            var main = new MainViewModel(runner, localizer);
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 1000 };

            main.Refresh();
            window.Show();
            main.Refresh();
            main.OpenProfile(main.Profiles.Items.Single(profile => profile.Name == "Moss amulet").Id);
            Dispatcher.UIThread.RunJobs();

            var english = Texts(window);

            Drawings.Draw(window, "smithmagic-profile-en");
            main.Settings.UseFrenchCommand.Execute(null);
            main.Refresh();
            Dispatcher.UIThread.RunJobs();

            var french = Texts(window);

            Drawings.Draw(window, "smithmagic-profile-fr");
            localizer.Use(Localizer.English);
            window.Close();

            return (english, french);
        });

        Assert.Contains("Vitality", english);
        Assert.Contains("16–20", english);
        Assert.Contains("Target", english);
        Assert.Contains("Priority", english);
        Assert.Contains("Current values: Character's workshop.", english);
        Assert.Contains("When MP drops", english);
        Assert.Contains("Lignes", french);
        Assert.Contains("Objectif", french);
        Assert.Contains("Si les PM baissent", french);
    }

    [Fact]
    public async Task TheCharactersTabShowsTheItemsLinesAgainstTheirTargetsAndWhatTheRunCounted()
    {
        using var host = await HostAsync();
        var runner = await TestHosts.RunningAsync(host);
        var (connection, bot) = await InTheWorkshopAsync();
        var settings = new SmithmagicSettings { Item = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }] };
        var run = bot.StartActivity(new SmithmagicActivity(settings, _play.Tables), "Moss amulet");

        // Chance 19 of 20: Pa Cha lands, vitality pays for it; the run then goes back to vitality, its rune left in flight.
        await TestWalks.SentAsync(_play, connection, 1);
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Success, Details = new SmithmagicDetails { Item = Amulet(14, 20, 1), MagicPool = 0.4f } });
        await TestWalks.SentAsync(_play, connection, 2);

        var (english, lines) = await OnTheUIThreadAsync(() =>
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
            var english = Texts(window);

            Drawings.Draw(window, "smithmagic-run-en");
            main.Settings.UseFrenchCommand.Execute(null);
            main.Refresh();
            Dispatcher.UIThread.RunJobs();
            Drawings.Draw(window, "smithmagic-run-fr");
            localizer.Use(Localizer.English);
            window.Close();

            return (english, tab.Lines.Select(line => line.Value).ToList());
        });

        run.Stop();
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Failure, Details = new SmithmagicDetails { Item = Amulet(14, 20, 1), MagicPool = 0.4f } });
        await run.Completion;

        Assert.Equal(["14 / 20", "20 / 20", "1"], lines);
        Assert.Contains("Item lines", english);
        Assert.Contains("Vitality", english);
        Assert.Contains("Runes 1", english);
        Assert.Contains("SN 1", english);
        Assert.Contains("Reliquat 0.4", english);
    }
}
