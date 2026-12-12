using D3B.Bot.Brisage;
using D3B.Bot.Fights;
using D3B.Bot.Market;
using D3B.Bot.Runtime;
using D3B.Bot.Smithmagic;
using D3B.Data;
using D3B.Data.Monsters;
using D3B.Data.Packs;
using D3B.Data.Recipes;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Storage.Accounts;
using D3B.Studio.Assets;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Market;

/// <summary>What the craft and farming pages read from the host: the game's tables, the prices and the sales histories, the equipment's listings and exo runs, the trips that fetch them, the characters and their loot (D625, D627, D632).</summary>
internal sealed record ProfitSources
{
    /// <summary>Gets the game's tables.</summary>
    public required GameTables Tables { get; init; }

    /// <summary>Gets the marketplace's prices.</summary>
    public required PriceBook Prices { get; init; }

    /// <summary>Gets the items' sales histories on the marketplace, if the host keeps them (D627).</summary>
    public IItemHistory? History { get; init; }

    /// <summary>Gets the equipment items' objects the marketplaces listed, if the host keeps them (D632).</summary>
    public IItemListings? Listings { get; init; }

    /// <summary>Gets the smithmagic activity's exo runs, if the host keeps them (D632).</summary>
    public ExoRuns? ExoRuns { get; init; }

    /// <summary>Gets the items' smithmagic setups, whose exo chance and base roll stand over the page's (D632).</summary>
    public SmithmagicSetups? Setups { get; init; }

    /// <summary>Gets the items' coefficients the player imported or fetched, by server, if the host keeps them (D686).</summary>
    public Coefficients? Coefficients { get; init; }

    /// <summary>Gets the recipes, or <see langword="null"/> when the pack holds none: one written before them.</summary>
    public RecipeCatalog? Recipes { get; init; }

    /// <summary>Gets the monsters' drops, or <see langword="null"/> when the pack holds none.</summary>
    public MonsterDropCatalog? Drops { get; init; }

    /// <summary>Gets the monsters of each sub-area, or <see langword="null"/> when the pack holds none.</summary>
    public SubAreaMonsters? SubAreaMonsters { get; init; }

    /// <summary>Gets the game's texts, its names.</summary>
    public GameTexts? Texts { get; init; }

    /// <summary>Gets the game's world, its areas and sub-areas.</summary>
    public GameWorld? World { get; init; }

    /// <summary>Gets the trips that read prices at the marketplaces.</summary>
    public IItemPriceTrips? Trips { get; init; }

    /// <summary>Gets the loot of the fights each character won.</summary>
    public ILootHistory? Loot { get; init; }

    /// <summary>Gets the bots, the characters online.</summary>
    public Bots? Bots { get; init; }

    /// <summary>Gets the characters played through D3B, online or not.</summary>
    public AccountBook? Accounts { get; init; }

    /// <summary>Gets the project's assets, the characters' profiles.</summary>
    public AssetLibrary? Assets { get; init; }

    /// <summary>Gets the host's clock.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>Reads what the pages need from the host's services.</summary>
    /// <param name="services">The host's services.</param>
    /// <returns>The sources, or <see langword="null"/> while the host has no game tables.</returns>
    public static ProfitSources? Of(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (services.GetService<GameTables>() is not { } tables)
            return null;

        var time = services.GetService<TimeProvider>() ?? TimeProvider.System;
        var history = services.GetService<IItemHistory>();
        var listings = services.GetService<IItemListings>();

        return new ProfitSources
        {
            Tables = tables,
            Recipes = Optional(() => tables.Recipes),
            Drops = Optional(() => tables.MonsterDrops),
            SubAreaMonsters = Optional(() => tables.SubAreaMonsters),
            Prices = new PriceBook(services.GetService<IItemPrices>(), services.GetService<IItemLotPrices>(), time, history, listings),
            History = history,
            Listings = listings,
            ExoRuns = services.GetService<ExoRuns>(),
            Setups = services.GetService<SmithmagicSetups>(),
            Coefficients = services.GetService<Coefficients>(),
            Texts = services.GetService<GameTexts>(),
            World = services.GetService<GameWorld>(),
            Trips = services.GetService<IItemPriceTrips>(),
            Loot = services.GetService<ILootHistory>(),
            Bots = services.GetService<Bots>(),
            Accounts = services.GetService<AccountBook>(),
            Assets = services.GetService<AssetLibrary>(),
            Time = time,
        };
    }

    /// <summary>Reads a table the pack may lack, as one written before it.</summary>
    /// <typeparam name="T">The table.</typeparam>
    /// <param name="read">Reads it.</param>
    /// <returns>It, or <see langword="null"/> when the pack holds none or a damaged one.</returns>
    public static T? Optional<T>(Func<T> read)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(read);

        try
        {
            return read();
        }
        catch (Exception exception) when (exception is KeyNotFoundException or PackFormatException)
        {
            return null;
        }
    }
}
