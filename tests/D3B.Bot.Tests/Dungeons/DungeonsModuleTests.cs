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
    public void ADungeonsProfileMaySkipTheBossLeavingWithTeleportPotionsShownOnlyThen()
    {
        // D621: off by default; the recall potion and its bound one picked among the teleport potions, at least one when on.
        var settings = Dungeons().Settings;
        var leave = Assert.Single(settings.All, setting => setting.Key == nameof(DungeonSettings.LeaveItems));

        Assert.Equal(SettingKind.Flag, Assert.Single(settings.All, setting => setting.Key == nameof(DungeonSettings.SkipBoss)).Kind);
        Assert.Equal((SettingKind.Item, true), (leave.Kind, leave.IsList));
        Assert.Equal([DungeonSettings.TeleportPotionType], leave.ItemTypes!);
        Assert.Equal([DungeonSettings.RecallPotionId, DungeonSettings.BoundRecallPotionId], new DungeonSettings().LeaveItems);
        Assert.False(leave.IsVisible(new DungeonSettings()));
        Assert.True(leave.IsVisible(new DungeonSettings { SkipBoss = true }));
        Assert.NotEmpty(settings.Check(new DungeonSettings { Dungeons = [1], SkipBoss = true, LeaveItems = [] }));
        Assert.Empty(settings.Check(new DungeonSettings { Dungeons = [1], SkipBoss = true }));
    }
}
