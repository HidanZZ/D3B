using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Settings;
using D3B.App.Views;
using D3B.Bot.Activities;
using D3B.Bot.Dungeons;
using D3B.Bot.Settings;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Studio.Assets;
using D3B.Studio.Tests.Behaviors;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.Tests.Views;

public sealed class DungeonViewsTests : IAsyncDisposable
{
    private readonly TestPlay _play = new();
    private readonly TestGameData _game = new();
    private readonly TemporaryDirectory _directory = new();

    private static List<string> Texts(Visual root)
    {
        return [.. root.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).Select(block => block.Text ?? string.Concat(block.Inlines?.OfType<Avalonia.Controls.Documents.Run>().Select(run => run.Text) ?? [])).Where(text => text.Length > 0)];
    }

    private static Task<T> OnTheUIThreadAsync<T>(Func<T> action)
    {
        return HeadlessUnitTestSession.GetOrStartForAssembly(typeof(DungeonViewsTests).Assembly).Dispatch(action, TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
        _game.Dispose();
        _directory.Dispose();
    }

    [Fact]
    public async Task TheDungeonProfileShowsItsOptionsInFrenchAtTheOwnersSize()
    {
        var services = new ServiceCollection();

        DungeonsModule.Register(services);

        var definition = services.Select(descriptor => descriptor.ImplementationInstance).OfType<ActivityDefinition>().Single();

        using var host = await TestHosts.WithStorageAsync(_play, _directory.Combine("d3b.db"), _game, definition);

        // The owner's « dj noel » as stored before D645: the challenges' option reads off.
        await host.Services.GetRequiredService<AssetLibrary>().SaveProfileAsync("dj noel", DungeonsModule.ActivityId, """{ "Dungeons": [36], "LifeShare": 55 }""", TestContext.Current.CancellationToken);

        var runner = await TestHosts.RunningAsync(host);
        var (french, challenges) = await OnTheUIThreadAsync(() =>
        {
            Localizer.Instance.Use(Localizer.French);

            var main = new MainViewModel(runner, Localizer.Instance);
            var window = new MainWindow { DataContext = main, Width = 1568, Height = 846 };

            main.Refresh();
            window.Show();
            main.Refresh();
            main.OpenProfile(main.Profiles.Items.Single(profile => profile.Name == "dj noel").Id);
            Dispatcher.UIThread.RunJobs();
            ProfileFolds.Open(main);

            var french = Texts(window);
            var challenges = main.Profiles.Editing!.Editor!.Sections.SelectMany(section => section.Fields).OfType<FlagFieldViewModel>()
                .Single(field => field.Label == "Tenter les défis simples").Value;

            Drawings.Draw(window, "dungeon-profile-fr");
            Localizer.Instance.Use(Localizer.English);
            window.Close();

            return (french, challenges);
        });

        Assert.Contains("Tenter les défis simples", french);
        Assert.Contains("Consommable de butin", french);
        Assert.DoesNotContain(french, text => text.StartsWith('[') && text.EndsWith(']'));
        Assert.False(challenges);
    }

    [Fact]
    public async Task TheDungeonProfileSaysWhereItLeavesWithTheDungeonsRoomsInFrench()
    {
        var services = new ServiceCollection();

        DungeonsModule.Register(services);

        var definition = services.Select(descriptor => descriptor.ImplementationInstance).OfType<ActivityDefinition>().Single();

        // The play's dungeon table, so the setting can tell the dungeon's rooms.
        using var game = new TestGameData { References = new GameReferences(_play.World.Atlas, _play.Tables.Jobs, _play.Tables.Items, dungeons: _play.Tables.Dungeons) };
        using var host = await TestHosts.WithStorageAsync(_play, _directory.Combine("d3b.db"), game, definition);

        // D648: leaving after room 1 of the test's dungeon, whose table lists 2 fight rooms.
        await host.Services.GetRequiredService<AssetLibrary>().SaveProfileAsync("dj noel", DungeonsModule.ActivityId, """{ "Dungeons": [1], "Exit": "AfterRoom", "ExitAfterRoom": 1 }""", TestContext.Current.CancellationToken);

        var runner = await TestHosts.RunningAsync(host);
        var french = await OnTheUIThreadAsync(() =>
        {
            Localizer.Instance.Use(Localizer.French);

            var main = new MainViewModel(runner, Localizer.Instance);
            var window = new MainWindow { DataContext = main, Width = 1568, Height = 846 };

            main.Refresh();
            window.Show();
            main.Refresh();
            main.OpenProfile(main.Profiles.Items.Single(profile => profile.Name == "dj noel").Id);
            Dispatcher.UIThread.RunJobs();
            ProfileFolds.Open(main);

            var french = Texts(window);

            Drawings.Draw(window, "dungeon-exit-fr");
            Localizer.Instance.Use(Localizer.English);
            window.Close();

            return french;
        });

        Assert.Contains("Quitter le donjon", french);
        Assert.Contains("Après la salle N", french);
        Assert.Contains("Ce donjon compte 2 salles de combat.", french);
        Assert.Contains("Dernière salle combattue", french);
    }
}
