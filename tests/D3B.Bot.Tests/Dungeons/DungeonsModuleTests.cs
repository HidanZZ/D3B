using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Dungeons;
using D3B.Bot.Settings;
using D3B.Bot.Tests.Runtime;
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
    public void ADungeonsProfileChoosesWhereItLeavesWithNoItemToPickAnOldProfileReadByItsSkippedBoss()
    {
        // D648: a choice, never by default, and the room after which it leaves while that choice is made; D643: no leave item.
        var settings = Dungeons().Settings;
        var exit = Assert.Single(settings.All, setting => setting.Key == nameof(DungeonSettings.Exit));
        var room = Assert.Single(settings.All, setting => setting.Key == nameof(DungeonSettings.ExitAfterRoom));
        var french = CultureInfo.GetCultureInfo("fr");

        Assert.Equal(SettingKind.Choice, exit.Kind);
        Assert.Equal("Quitter le donjon", exit.Name.In(french));
        Assert.Equal(["Jamais", "Avant le boss", "Après la salle N"], exit.Options.Select(option => option.Text.In(french)));
        Assert.Equal((SettingKind.Number, 1, 14), (room.Kind, room.Minimum, room.Maximum));
        Assert.False(settings.IsVisible(room, new DungeonSettings { Exit = DungeonExit.BeforeBoss }));
        Assert.True(settings.IsVisible(room, new DungeonSettings { Exit = DungeonExit.AfterRoom }));
        Assert.DoesNotContain(settings.All, setting => setting.Kind is SettingKind.Item && setting.Key != nameof(DungeonSettings.Consumables));
        Assert.Empty(settings.Check(new DungeonSettings { Dungeons = [1], Exit = DungeonExit.AfterRoom, ExitAfterRoom = 3 }));

        // The owner's « dj noel » profile as stored before: the boss skipped leaves before it, else never.
        Assert.Equal(DungeonExit.BeforeBoss, Assert.IsType<DungeonSettings>(settings.Read("""{ "Dungeons": [36], "SkipBoss": true }""").Settings).Exit);
        Assert.Equal(DungeonExit.Never, Assert.IsType<DungeonSettings>(settings.Read("""{ "Dungeons": [36], "SkipBoss": false }""").Settings).Exit);
        Assert.Equal(DungeonExit.Never, Assert.IsType<DungeonSettings>(settings.Read("""{ "Dungeons": [36] }""").Settings).Exit);
        Assert.Equal(
            (DungeonExit.AfterRoom, 2),
            Assert.IsType<DungeonSettings>(settings.Read("""{ "Dungeons": [36], "Exit": "AfterRoom", "ExitAfterRoom": 2 }""").Settings) is var read ? (read.Exit, read.ExitAfterRoom) : default);
    }

    [Fact]
    public async Task TheExitSaysTheDungeonsRoomsFromItsTable()
    {
        // D648: the rooms the table lists, each a fight; a room past a dungeon's last leaves it fought whole.
        await using var play = new TestPlay();
        var game = new GameReferences(play.World.Atlas, play.Tables.Jobs, play.Tables.Items, dungeons: play.Tables.Dungeons);
        var settings = Dungeons().Settings;
        var exit = Assert.Single(settings.All, setting => setting.Key == nameof(DungeonSettings.Exit));
        var room = Assert.Single(settings.All, setting => setting.Key == nameof(DungeonSettings.ExitAfterRoom));
        var english = CultureInfo.GetCultureInfo("en");

        string? Said(SettingDefinition setting, DungeonSettings dungeon)
        {
            return setting.Note(dungeon, game) is { } note ? string.Format(english, (note.Count is 1 ? note.Format : note.Many ?? note.Format).In(english), [.. note.Values.Select(value => value.Text ?? (object)value.Id)]) : null;
        }

        Assert.Null(Said(exit, new DungeonSettings()));
        Assert.Equal("This dungeon has 2 fight rooms.", Said(exit, new DungeonSettings { Dungeons = [TestPlay.DungeonId] }));
        Assert.Equal("Fight rooms of the dungeons, in the profile's order: 2, 1.", Said(exit, new DungeonSettings { Dungeons = [TestPlay.DungeonId, TestPlay.OtherDungeonId] }));
        Assert.Null(Said(room, new DungeonSettings { Dungeons = [TestPlay.DungeonId], ExitAfterRoom = 1 }));
        Assert.Equal("Past room 1, a dungeon of the profile is fought whole, its boss included.", Said(room, new DungeonSettings { Dungeons = [TestPlay.DungeonId], ExitAfterRoom = 2 }));
    }

    [Fact]
    public void ADungeonsProfileMayTryTheSimpleChallengesOffForAProfileStoredBefore()
    {
        // D645: a flag, off by default; the owner's « dj noel » profile as stored before the option reads it off.
        var settings = Dungeons().Settings;

        Assert.Equal(SettingKind.Flag, Assert.Single(settings.All, setting => setting.Key == nameof(DungeonSettings.Challenges)).Kind);
        Assert.False(Assert.IsType<DungeonSettings>(settings.Read("""{ "Dungeons": [36], "LifeShare": 55 }""").Settings).Challenges);
        Assert.True(Assert.IsType<DungeonSettings>(settings.Read("""{ "Dungeons": [36], "Challenges": true }""").Settings).Challenges);
        Assert.Equal("Tenter les défis simples", Assert.Single(settings.All, setting => setting.Key == nameof(DungeonSettings.Challenges)).Name.In(CultureInfo.GetCultureInfo("fr")));
    }

    [Fact]
    public void ADungeonsProfileMayKeepUpALootConsumableOffForAProfileStoredBefore()
    {
        // D644: the consumables granting a buff alone are offered; a profile stored before the option reads none, the option off.
        var settings = Dungeons().Settings;
        var consumables = Assert.Single(settings.All, setting => setting.Key == nameof(DungeonSettings.Consumables));

        Assert.Equal((SettingKind.Item, true, true), (consumables.Kind, consumables.IsList, consumables.IsBoosts));
        Assert.Equal("Consommable de butin", consumables.Name.In(CultureInfo.GetCultureInfo("fr")));
        Assert.Empty(Assert.IsType<DungeonSettings>(settings.Read("""{ "Dungeons": [36], "LifeShare": 55 }""").Settings).Consumables);
        Assert.Equal([29_469], Assert.IsType<DungeonSettings>(settings.Read("""{ "Dungeons": [36], "Consumables": [29469] }""").Settings).Consumables);
    }
}
