using D3B.Bot.Activities;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Core.Modules;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace D3B.Bot.Selling;

/// <summary>Selling: the activity that keeps the character's own lots competitive in a marketplace's sell tab (D687).</summary>
/// <remarks>
/// Registers <see cref="SellerActivity"/> as <c>seller</c>, with its settings, and the host's <see cref="SalesBook"/>, which
/// D3B's database keeps. The activity plays in a marketplace the player left open. Requires the bots module.
/// </remarks>
public sealed class SellerModule : IModule
{
    /// <summary>The activity's id in the host's catalogue, which profiles name.</summary>
    public const string ActivityId = "seller";

    /// <summary>Registers what the module brings, for a host that builds its services apart, such as a test's.</summary>
    /// <param name="services">The host's services.</param>
    public static void Register(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<SalesBook>();
        services.AddActivity<SellerActivity, SellerSettings>(ActivityId, SellerTexts.Text("Name"), Describe, playsInOpenDialog: true);
    }

    /// <inheritdoc/>
    public void Build(BotBuilder bot)
    {
        ArgumentNullException.ThrowIfNull(bot);

        bot.AddModule<BotsModule>();
        Register(bot.Services);
    }

    private static void Describe(ActivitySettingsBuilder<SellerSettings> settings)
    {
        settings.Section(SellerTexts.Text("SectionItems"));
        settings.ItemSales(s => s.Items, SellerTexts.Text("Items")).Required().Help(SellerTexts.Text("ItemsHelp"));

        settings.Section(SellerTexts.Text("SectionChecks"));
        settings.Number(s => s.CheckSeconds, SellerTexts.Text("CheckSeconds"), SellerSettings.LeastCheckSeconds, SellerSettings.MostCheckSeconds)
            .Unit(SellerTexts.Text("CheckSecondsUnit"))
            .Help(SellerTexts.Text("CheckSecondsHelp"));
        settings.Number(s => s.MostChangesPerHour, SellerTexts.Text("MostChangesPerHour"), 1, SellerSettings.MostChangesLimit)
            .Unit(SellerTexts.Text("MostChangesPerHourUnit"))
            .Help(SellerTexts.Text("MostChangesPerHourHelp"));
    }
}
