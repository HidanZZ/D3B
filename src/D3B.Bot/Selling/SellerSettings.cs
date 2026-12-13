using D3B.Bot.Settings;

namespace D3B.Bot.Selling;

/// <summary>The seller's settings: the items it keeps on sale, how often it checks their prices and how often it may reprice one (D687).</summary>
public sealed class SellerSettings
{
    /// <summary>The least seconds between two checks.</summary>
    public const int LeastCheckSeconds = 5;

    /// <summary>The most seconds between two checks.</summary>
    public const int MostCheckSeconds = 600;

    /// <summary>The most price changes per hour a profile may allow an item.</summary>
    public const int MostChangesLimit = 60;

    /// <summary>Gets or sets the items it keeps on sale, each with its floor price, its lots and its stock.</summary>
    public IReadOnlyList<ItemSale> Items { get; set; } = [];

    /// <summary>Gets or sets the seconds between two checks of the prices, a quarter more or less drawn at random each time.</summary>
    public int CheckSeconds { get; set; } = 20;

    /// <summary>Gets or sets the most price changes of one item in an hour, against an undercut war.</summary>
    public int MostChangesPerHour { get; set; } = 6;
}
