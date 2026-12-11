using D3B.Bot.Network;
using D3B.Bot.Runtime;
using D3B.Core.Modules;
using D3B.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace D3B.Bot.Market;

/// <summary>The marketplaces' prices: those every marketplace browsed through D3B lists, kept by server with each lot's, and the items' sales histories, the refresh of a list of items in the one a character has open, and the trips to the runes' marketplace, or to every kind a list of items needs, to refresh them (D619, D622, D624, D627).</summary>
/// <remarks>
/// Registers <see cref="ItemPrices"/>, given as <see cref="IItemPrices"/> and <see cref="IItemLotPrices"/>, and
/// <see cref="ItemHistories"/>, given as <see cref="IItemHistory"/>, and <see cref="ItemListings"/>, given as
/// <see cref="IItemListings"/> (D632), which D3B's database keeps, the observer that records
/// what the marketplaces list and their histories, and <see cref="IMarketRefresh"/>, <see cref="IPriceTrips"/> and
/// <see cref="IItemPriceTrips"/>, which the app asks. Requires the bots module.
/// </remarks>
public sealed class MarketModule : IModule
{
    /// <summary>Registers what the module brings, for a host that builds its services apart, such as a test's.</summary>
    /// <param name="services">The host's services, which hold the bots and the installed build's tables.</param>
    public static void Register(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // The storage module keeps it; a test's host without one gets it empty.
        services.TryAddSingleton<ItemPrices>();
        services.TryAddSingleton<IItemPrices>(services => services.GetRequiredService<ItemPrices>());
        services.TryAddSingleton<IItemLotPrices>(services => services.GetRequiredService<ItemPrices>());
        services.TryAddSingleton<ItemHistories>();
        services.TryAddSingleton<IItemHistory>(services => services.GetRequiredService<ItemHistories>());
        services.TryAddSingleton<ItemListings>();
        services.TryAddSingleton<IItemListings>(services => services.GetRequiredService<ItemListings>());
        services.AddSingleton<IGameObserver>(services => new MarketObserver(services.GetRequiredService<ItemPrices>(), services.GetRequiredService<ItemHistories>(), services.GetRequiredService<ItemListings>(), services.GetRequiredService<TimeProvider>()));
        services.TryAddSingleton<IMarketRefresh>(services => new MarketRefresh(services.GetRequiredService<Bots>()));
        services.TryAddSingleton<IPriceTrips>(services => new PriceTrips(services.GetRequiredService<Bots>(), services.GetRequiredService<GameTables>()));
        services.TryAddSingleton<IItemPriceTrips>(services => new ItemPriceTrips(services.GetRequiredService<Bots>(), services.GetRequiredService<GameTables>(), services.GetRequiredService<ItemHistories>()));
    }

    /// <inheritdoc/>
    public void Build(BotBuilder bot)
    {
        ArgumentNullException.ThrowIfNull(bot);

        bot.AddModule<BotsModule>();
        Register(bot.Services);
    }
}
