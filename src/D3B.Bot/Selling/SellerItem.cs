using D3B.Bot.Characters;
using D3B.Bot.Localization;
using D3B.Bot.Settings;

namespace D3B.Bot.Selling;

/// <summary>What the seller knows of one item of its profile while it runs (D687).</summary>
internal sealed class SellerItem
{
    /// <summary>Gets the item as the profile says.</summary>
    public ItemSale Sale { get; }

    /// <summary>Gets when each price change of the last hour was made, oldest first.</summary>
    public Queue<DateTimeOffset> Changes { get; } = new();

    /// <summary>Gets the character's lots of the item as the last check left them, by uid: one missing at the next is sold.</summary>
    public Dictionary<int, SellerLot> Known { get; } = [];

    /// <summary>Gets the lots seen sold though the tab still lists them, never touched again.</summary>
    public HashSet<int> Gone { get; } = [];

    /// <summary>Gets the cheapest lot of each size the marketplace listed at the last check, 0 for none.</summary>
    public Dictionary<int, long> Cheapest { get; } = [];

    /// <summary>Gets what each size warns of now, such as a competitor at the floor.</summary>
    public Dictionary<int, GameText> Warnings { get; } = [];

    /// <summary>Gets what was written to the journal once already, so that each is written once until the market moves.</summary>
    public HashSet<(string Key, int Size, long Price)> Noted { get; } = [];

    /// <summary>Gets or sets the war guard's warning while it holds the item.</summary>
    public GameText? Guard { get; set; }

    /// <summary>Gets or sets why the item stopped, once it did.</summary>
    public GameText? Stopped { get; set; }

    /// <summary>Gets or sets how many were sold while the host knows no <see cref="SalesBook"/>.</summary>
    public int Sold { get; set; }

    public SellerItem(ItemSale sale)
    {
        Sale = sale;
    }
}
