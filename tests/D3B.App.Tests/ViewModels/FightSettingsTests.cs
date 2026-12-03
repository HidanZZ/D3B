using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.Bot.Fights;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using Microsoft.Extensions.Hosting;

namespace D3B.App.Tests.ViewModels;

[UiThread]
public sealed class FightSettingsTests : IAsyncDisposable
{
    private static readonly string[] _texts =
        ["GroupFights", "SettingFightClose", "SettingFightCloseDetail", "SettingFightSpectators", "SettingFightSpectatorsDetail", "SettingFightParty", "SettingFightPartyDetail"];

    private readonly TestPlay _play = new();
    private readonly TemporaryDirectory _directory = new();
    private readonly Localizer _localizer = new(Localizer.English);
    private readonly List<IHost> _hosts = [];

    private string PreferencesPath => _directory.Combine("app.json");

    public async ValueTask DisposeAsync()
    {
        foreach (var host in _hosts)
            host.Dispose();

        await _play.DisposeAsync();
        _directory.Dispose();
    }

    private async Task<SettingsViewModel> RunningAsync(AppPreferences preferences)
    {
        var host = TestHosts.Of(_play);

        _hosts.Add(host);

        var main = new MainViewModel(await TestHosts.RunningAsync(host), _localizer, preferences);

        main.Refresh();

        return main.Settings;
    }

    [Fact]
    public async Task EachFightSettingIsOnByDefaultAndTheBotsUseOneTurnedOffAtOnce()
    {
        var settings = await RunningAsync(AppPreferences.Load(PreferencesPath));
        var live = _play.Bots.FightPreferences;

        Assert.Equal((true, true, true), (settings.FightCloses, settings.FightRefusesSpectators, settings.FightOpensToParty));
        Assert.False(settings.Bots.HasChanges);

        settings.FightCloses = false;
        settings.FightOpensToParty = false;

        Assert.Equal((false, true, false), (live.Closes, live.RefusesSpectators, live.OpensToParty));
        Assert.True(settings.Bots.HasChanges);

        settings.ResetFightCloseCommand.Execute(null);
        settings.ResetFightPartyCommand.Execute(null);

        Assert.Equal((true, true, true), (live.Closes, live.RefusesSpectators, live.OpensToParty));
        Assert.False(settings.Bots.HasChanges);
        Assert.DoesNotContain(FightPreferences.ClosesKey, AppPreferences.Load(PreferencesPath).Host.Keys);
    }

    [Fact]
    public async Task ASettingTurnedOffIsSavedAndReadBackAtTheNextStart()
    {
        var settings = await RunningAsync(AppPreferences.Load(PreferencesPath));

        settings.FightRefusesSpectators = false;

        Assert.Equal("False", AppPreferences.Load(PreferencesPath).Host[FightPreferences.RefusesSpectatorsKey]);

        var reloaded = new SettingsViewModel(_localizer, AppPreferences.Load(PreferencesPath), _ => { }, new Toasts());

        Assert.Equal((true, false, true), (reloaded.FightCloses, reloaded.FightRefusesSpectators, reloaded.FightOpensToParty));
        Assert.True(reloaded.IsFightSpectatorsOff);
    }

    [Fact]
    public async Task TheSearchFindsTheFightRowsAndTheirTextsAreInEachLanguage()
    {
        var settings = await RunningAsync(AppPreferences.Load(PreferencesPath));

        settings.Filter = "spectators";

        Assert.True(settings.IsFightsShown);
        Assert.False(settings.FightCloseRow.IsShown);
        Assert.True(settings.FightSpectatorsRow.IsShown);

        Assert.All(_texts, key =>
        {
            Assert.NotEqual($"[{key}]", new Localizer(Localizer.English)[key]);
            Assert.NotEqual($"[{key}]", new Localizer(Localizer.French)[key]);
            Assert.NotEqual($"[{key}]", new Localizer(Localizer.Spanish)[key]);
            Assert.NotEqual(new Localizer(Localizer.English)[key], new Localizer(Localizer.French)[key]);
        });
    }
}
