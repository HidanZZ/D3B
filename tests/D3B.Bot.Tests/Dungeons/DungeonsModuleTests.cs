using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Dungeons;
using D3B.Bot.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Bot.Tests.Dungeons;

public sealed class DungeonsModuleTests
{
    private static ActivityDefinition Dungeons()
    {
        var services = new ServiceCollection();

        DungeonsModule.Register(services);

        return Assert.Single(services.Select(descriptor => descriptor.ImplementationInstance).OfType<ActivityDefinition>());
    }

    [Fact]
    public void TheModuleRegistersTheDungeonsWithTheirListOfDungeons()
    {
        var dungeons = Dungeons();
        var listed = Assert.Single(dungeons.Settings.All, setting => setting.Key == nameof(DungeonSettings.Dungeons));

        Assert.Equal(DungeonsModule.ActivityId, dungeons.Id);
        Assert.Equal((SettingKind.Dungeon, true), (listed.Kind, listed.IsList));
        Assert.Equal("Donjons", dungeons.Name.In(CultureInfo.GetCultureInfo("fr")));
    }

    [Fact]
    public void ADungeonsProfileMayGoOnFullAndMakeItsCharacterAMule()
    {
        // The owner's choices (D578, D579): two flags, off by default.
        var settings = Dungeons().Settings.All;

        Assert.Equal(SettingKind.Flag, Assert.Single(settings, setting => setting.Key == nameof(DungeonSettings.GoOnFull)).Kind);
        Assert.Equal(SettingKind.Flag, Assert.Single(settings, setting => setting.Key == nameof(DungeonSettings.Mule)).Kind);
        Assert.False(new DungeonSettings().GoOnFull || new DungeonSettings().Mule);
    }

    [Fact]
    public void ADungeonsProfileKeepsItsEquipmentUnlessItSaysOtherwise()
    {
        // The owner's choice (D592): a flag, on by default, a profile stored before included.
        var settings = Dungeons().Settings;

        Assert.Equal(SettingKind.Flag, Assert.Single(settings.All, setting => setting.Key == nameof(DungeonSettings.KeepEquipment)).Kind);
        Assert.True(Assert.IsType<DungeonSettings>(settings.Read("""{ "Dungeons": [1] }""").Settings).KeepEquipment);
    }

    [Fact]
    public void AProfileThatListsNoDungeonBreaksItsRule()
    {
        var settings = Dungeons().Settings;

        Assert.NotEmpty(settings.Check(new DungeonSettings()));
        Assert.Empty(settings.Check(new DungeonSettings { Dungeons = [1] }));
    }

    [Fact]
    public void ADungeonsProfileMaySkipTheBossWithNoItemToPick()
    {
        // D621, D631: off by default; the game's leave request takes the character out, so no leave item is asked for.
        var settings = Dungeons().Settings;

        Assert.Equal(SettingKind.Flag, Assert.Single(settings.All, setting => setting.Key == nameof(DungeonSettings.SkipBoss)).Kind);
        Assert.False(new DungeonSettings().SkipBoss);
        Assert.DoesNotContain(settings.All, setting => setting.Kind is SettingKind.Item && setting.Key != nameof(DungeonSettings.Consumables));
        Assert.Empty(settings.Check(new DungeonSettings { Dungeons = [1], SkipBoss = true }));
    }

    [Fact]
    public void ADungeonsProfileMayTryTheSimpleChallengesOffForAProfileStoredBefore()
    {
        // D633: a flag, off by default; the owner's « dj noel » profile as stored before the option reads it off.
        var settings = Dungeons().Settings;

        Assert.Equal(SettingKind.Flag, Assert.Single(settings.All, setting => setting.Key == nameof(DungeonSettings.Challenges)).Kind);
        Assert.False(Assert.IsType<DungeonSettings>(settings.Read("""{ "Dungeons": [36], "LifeShare": 55 }""").Settings).Challenges);
        Assert.True(Assert.IsType<DungeonSettings>(settings.Read("""{ "Dungeons": [36], "Challenges": true }""").Settings).Challenges);
        Assert.Equal("Tenter les défis simples", Assert.Single(settings.All, setting => setting.Key == nameof(DungeonSettings.Challenges)).Name.In(CultureInfo.GetCultureInfo("fr")));
    }

    [Fact]
    public void ADungeonsProfileMayKeepUpALootConsumableOffForAProfileStoredBefore()
    {
        // D632: the consumables granting a buff alone are offered; a profile stored before the option reads none, the option off.
        var settings = Dungeons().Settings;
        var consumables = Assert.Single(settings.All, setting => setting.Key == nameof(DungeonSettings.Consumables));

        Assert.Equal((SettingKind.Item, true, true), (consumables.Kind, consumables.IsList, consumables.IsBoosts));
        Assert.Equal("Consommable de butin", consumables.Name.In(CultureInfo.GetCultureInfo("fr")));
        Assert.Empty(Assert.IsType<DungeonSettings>(settings.Read("""{ "Dungeons": [36], "LifeShare": 55 }""").Settings).Consumables);
        Assert.Equal([29_469], Assert.IsType<DungeonSettings>(settings.Read("""{ "Dungeons": [36], "Consumables": [29469] }""").Settings).Consumables);
    }
}
