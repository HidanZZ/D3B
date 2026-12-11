using D3B.Bot.Activities;
using D3B.Bot.Runtime;
using D3B.Core.Modules;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace D3B.Bot.Smithmagic;

/// <summary>Smithmagic: the activity that forges, rune after rune, the item the player put in the workshop (D617).</summary>
/// <remarks>
/// Registers <see cref="SmithmagicActivity"/> as <c>smithmagic</c>, a profile with no setting: what it does of an item is the
/// item's setup, saved once for every item of its kind (<see cref="SmithmagicSetups"/>), which the studio's module registers in
/// the project's folder, <see cref="ExoRuns"/>, which its exo runs are recorded in and D3B's database keeps (D632), and
/// <see cref="SmithmagicItems"/>, which each object's totals are kept in, by its uid, and D3B's database too (D641).
/// Requires the bots module.
/// </remarks>
public sealed class SmithmagicModule : IModule
{
    /// <summary>The activity's id in the host's catalogue, which profiles name.</summary>
    public const string ActivityId = "smithmagic";

    /// <summary>Registers what the module brings, for a host that builds its services apart, such as a test's.</summary>
    /// <param name="services">The host's services, which hold the installed build's tables.</param>
    public static void Register(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<ExoRuns>();
        services.TryAddSingleton<SmithmagicItems>();
        services.AddActivity<SmithmagicActivity>(ActivityId, SmithmagicTexts.Text("Name"), playsInOpenDialog: true);
    }

    /// <inheritdoc/>
    public void Build(BotBuilder bot)
    {
        ArgumentNullException.ThrowIfNull(bot);

        bot.AddModule<BotsModule>();
        Register(bot.Services);
    }
}
