using D3B.Bot.Activities;
using D3B.Bot.Localization;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Core.Modules;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Bot.Smithmagic;

/// <summary>Smithmagic: the activity that forges, rune after rune, the item the player put in the workshop (D590).</summary>
/// <remarks>Registers <see cref="SmithmagicActivity"/> as <c>smithmagic</c>. Requires the bots module.</remarks>
public sealed class SmithmagicModule : IModule
{
    /// <summary>The activity's id in the host's catalogue, which profiles name.</summary>
    public const string ActivityId = "smithmagic";

    // The types smithmagic forges, as client 3.7.14.18's tables number them: amulets, rings, belts, boots, hats, cloaks,
    // shields and every type of weapon, tools and the magic weapons among them; never a pet, a mount or a Dofus.
    private static readonly int[] _forged = [1, 9, 10, 11, 16, 17, 82, 2, 3, 4, 5, 6, 7, 8, 19, 20, 21, 22, 114, 271];

    /// <summary>Registers what the module brings, for a host that builds its services apart, such as a test's.</summary>
    /// <param name="services">The host's services, which hold the installed build's tables.</param>
    public static void Register(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddActivity<SmithmagicActivity, SmithmagicSettings>(ActivityId, SmithmagicTexts.Text("Name"), Describe, playsInOpenDialog: true);
    }

    private static void Describe(ActivitySettingsBuilder<SmithmagicSettings> settings)
    {
        settings.Section(SmithmagicTexts.Text("SectionItem"));
        settings.Item(s => s.Item, SmithmagicTexts.Text("Item")).OfItemTypes(_forged).Required().Help(SmithmagicTexts.Text("ItemHelp"));
        settings.RuneLines(s => s.Lines, SmithmagicTexts.Text("Lines")).Within(s => s.Item).Help(SmithmagicTexts.Text("LinesHelp"));

        settings.Section(SmithmagicTexts.Text("SectionRun"));
        settings.Choice(s => s.Run, SmithmagicTexts.Text("Run"), run => SmithmagicTexts.Text("Run" + run)).Help(SmithmagicTexts.Text("RunHelp"));
        settings.Choice(s => s.Exo, SmithmagicTexts.Text("Exo"), exo => SmithmagicTexts.Text("Exo" + exo)).Help(SmithmagicTexts.Text("ExoHelp")).VisibleWhen(s => s.Run is SmithmagicRun.Exo);
        settings.Choice(s => s.StopOnDrop, SmithmagicTexts.Text("StopOnDrop"), drop => SmithmagicTexts.Text("Drop" + drop)).Help(SmithmagicTexts.Text("StopOnDropHelp")).VisibleWhen(s => s.Run is SmithmagicRun.Standard);

        // No map, no zone: the run plays where the player opened the workshop.
        settings.Preview((_, _) => new SettingsPreview { Message = GameText.Of(SmithmagicTexts.Text("PreviewMessage")) });
    }

    /// <inheritdoc/>
    public void Build(BotBuilder bot)
    {
        ArgumentNullException.ThrowIfNull(bot);

        bot.AddModule<BotsModule>();
        Register(bot.Services);
    }
}
