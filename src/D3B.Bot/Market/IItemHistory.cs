using System.Diagnostics.CodeAnalysis;

namespace D3B.Bot.Market;

/// <summary>The items' sales histories the marketplaces last gave, of the server <see cref="IItemPrices"/> gives, kept across runs (D625).</summary>
public interface IItemHistory
{
    /// <summary>Raised with the item's id when a history of it is recorded, on the thread that recorded it.</summary>
    event EventHandler<int>? Changed;

    /// <summary>Gets an item's last history.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>The history, or <see langword="null"/> when no bot ever read one.</returns>
    [SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "The name the farming page reads, as ILootHistory's (D625); no Visual Basic implements it.")]
    ItemHistory? Of(int itemId);
}
