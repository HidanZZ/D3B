using System.Globalization;
using System.Text.Json.Nodes;
using D3B.Bot.Activities;
using D3B.Bot.Groups;
using D3B.Bot.Localization;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Core.Modules;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Bot.Dungeons;

/// <summary>Dungeons: the activity that runs the dungeons a profile lists, in turn, from their door to their exit (D520 to D527).</summary>
/// <remarks>Registers <see cref="DungeonActivity"/> as <c>dungeon</c>. Requires the bots module.</remarks>
public sealed class DungeonsModule : IModule
{
    /// <summary>The activity's id in the host's catalogue, which profiles name.</summary>
    public const string ActivityId = "dungeon";

    // The most rooms a dungeon of the table has, 15 measured on 3.8.2.5: one is left after the 14th at most (D650).
    private const int MostRoomsWon = 14;

    /// <summary>Registers what the module brings, for a host that builds its services apart, such as a test's.</summary>
    /// <param name="services">The host's services, which hold the installed build's tables.</param>
    public static void Register(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddActivity<DungeonActivity, DungeonSettings>(ActivityId, DungeonTexts.Text("Name"), Describe);
    }

    private static void Describe(ActivitySettingsBuilder<DungeonSettings> settings)
    {
        settings.Section(DungeonTexts.Text("SectionWhat"));
        settings.Dungeons(s => s.Dungeons, DungeonTexts.Text("Dungeons")).Help(DungeonTexts.Text("DungeonsHelp"));
        settings.Number(s => s.Runs, DungeonTexts.Text("Runs"), 0, 1_000).Unit(DungeonTexts.Text("RunsUnit")).Help(DungeonTexts.Text("RunsHelp"));
        settings.Choice(s => s.Exit, DungeonTexts.Text("Exit"), exit => DungeonTexts.Text($"Exit{exit}")).Help(DungeonTexts.Text("ExitHelp")).Note(RoomsNote);
        settings.Number(s => s.ExitAfterRoom, DungeonTexts.Text("ExitRoom"), 1, MostRoomsWon)
            .Help(DungeonTexts.Text("ExitRoomHelp"))
            .Note(WholeNote)
            .VisibleWhen(s => s.Exit is DungeonExit.AfterRoom);
        settings.Flag(s => s.Challenges, DungeonTexts.Text("Challenges")).Help(DungeonTexts.Text("ChallengesHelp"));

        settings.Section(DungeonTexts.Text("SectionBank"));
        settings.Flag(s => s.GoOnFull, DungeonTexts.Text("GoOnFull")).Help(DungeonTexts.Text("GoOnFullHelp"));
        settings.Flag(s => s.KeepEquipment, DungeonTexts.Text("KeepEquipment")).Help(DungeonTexts.Text("KeepEquipmentHelp")).VisibleWhen(s => !s.GoOnFull);

        settings.Section(DungeonTexts.Text("SectionCare"));
        settings.Number(s => s.LifeShare, DungeonTexts.Text("LifeShare"), 10, 100).Percent().Help(DungeonTexts.Text("LifeShareHelp"));
        settings.Items(s => s.Consumables, DungeonTexts.Text("Consumables")).Ordered().OfBoosts().Help(DungeonTexts.Text("ConsumablesHelp"));
        settings.Flag(s => s.Mule, DungeonTexts.Text("Mule")).Help(DungeonTexts.Text("MuleHelp"));
        settings.Flag(s => s.UseZaaps, DungeonTexts.Text("UseZaaps")).Help(DungeonTexts.Text("UseZaapsHelp")).Advanced();
        settings.Flag(s => s.RestartAfterFailure, DungeonTexts.Text("RestartAfterFailure")).Help(DungeonTexts.Text("RestartAfterFailureHelp")).Advanced();

        settings.Section(GroupTexts.Text("SectionGroup"));
        settings.Choice(s => s.Group, GroupTexts.Text("GroupMode"), mode => GroupTexts.Text($"GroupMode{mode}")).Help(GroupTexts.Text("GroupModeHelp"));
        settings.Text(s => s.Leader, GroupTexts.Text("Leader")).Help(GroupTexts.Text("LeaderHelp")).VisibleWhen(s => s.Group is GroupMode.Follower);
        settings.Number(s => s.GroupWait, GroupTexts.Text("GroupWait"), 0, 60).Unit(GroupTexts.Text("GroupWaitUnit")).Help(GroupTexts.Text("GroupWaitHelp")).VisibleWhen(s => s.Group is GroupMode.Leader);

        settings.Rule(s => s.Dungeons.Count > 0, DungeonTexts.Text("RuleDungeons"));
        settings.Rule(s => s.Group is not GroupMode.Follower || s.Leader.Trim().Length > 0, GroupTexts.Text("RuleLeader"));
        settings.ReadsEarlier(ReadEarlier);
    }

    // Before D650 the profile skipped the boss or did not: on, it leaves before the boss; off, never.
    private static void ReadEarlier(DungeonSettings settings, JsonObject stored)
    {
        if (!stored.ContainsKey(nameof(DungeonSettings.Exit))
            && stored.TryGetPropertyValue("SkipBoss", out var node)
            && node is JsonValue value
            && value.TryGetValue(out bool skip)
            && skip)
        {
            settings.Exit = DungeonExit.BeforeBoss;
        }
    }

    // The fight rooms of the profile's dungeons, from their table (D650): one dungeon's count, or each's in the profile's order.
    private static GameText? RoomsNote(DungeonSettings settings, GameReferences game)
    {
        var counts = settings.Dungeons.Select(game.RoomCountOf).OfType<int>().ToArray();

        return counts.Length switch
        {
            0 => null,
            1 => GameText.Counted(DungeonTexts.Text("NoteRoomsOne"), DungeonTexts.Text("NoteRoomsMany"), counts[0], GameTextValue.Number(counts[0])),
            _ => GameText.Of(DungeonTexts.Text("NoteRoomsEach"), GameTextValue.Of(string.Join(", ", counts.Select(count => count.ToString(CultureInfo.InvariantCulture))))),
        };
    }

    // A room too far for a dungeon of the profile, which is then fought whole, its boss included (D650).
    private static GameText? WholeNote(DungeonSettings settings, GameReferences game)
    {
        var fewest = settings.Dungeons.Select(game.RoomCountOf).OfType<int>().DefaultIfEmpty(int.MaxValue).Min();

        return settings.ExitAfterRoom >= fewest ? GameText.Of(DungeonTexts.Text("NoteWhole"), GameTextValue.Number(fewest - 1)) : null;
    }

    /// <inheritdoc/>
    public void Build(BotBuilder bot)
    {
        ArgumentNullException.ThrowIfNull(bot);

        bot.AddModule<BotsModule>();
        Register(bot.Services);
    }
}
