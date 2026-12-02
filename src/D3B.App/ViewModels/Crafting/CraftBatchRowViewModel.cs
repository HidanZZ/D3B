using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Crafting;

/// <summary>An item of the craft page's batch: what one craft costs, what the item sells for, the difference and how much of it the marketplace sells (D602).</summary>
internal sealed partial class CraftBatchRowViewModel
{
    private readonly Action<int> _open;

    /// <summary>Gets the item.</summary>
    public required int ItemId { get; init; }

    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets its icon, if the pack keeps one.</summary>
    public IImage? Icon { get; init; }

    /// <summary>Gets its level, said.</summary>
    public required string Level { get; init; }

    /// <summary>Gets its type, named.</summary>
    public required string Type { get; init; }

    /// <summary>Gets what one craft costs, said, a least amount while an ingredient lacks a price.</summary>
    public required string Cost { get; init; }

    /// <summary>Gets how many ingredients lack a price, said, or an empty text when none does.</summary>
    public string Missing { get; init; } = "";

    /// <summary>Gets the item's price on the marketplace, said, or a dash.</summary>
    public required string Sell { get; init; }

    /// <summary>Gets what one craft earns over its cost, said, or a dash.</summary>
    public required string Profit { get; init; }

    /// <summary>Gets the profit over the cost, in percent, said, or a dash.</summary>
    public required string Margin { get; init; }

    /// <summary>Gets how many the marketplace sold over the last 24 hours, said, or a dash without a history.</summary>
    public required string SoldDay { get; init; }

    /// <summary>Gets how many it sold over the last 7 days, said, or a dash.</summary>
    public required string SoldWeek { get; init; }

    /// <summary>Gets how many it sold over the last 30 days, said, or a dash.</summary>
    public required string SoldMonth { get; init; }

    /// <summary>Gets the profit a day at the marketplace's pace, said, or a dash.</summary>
    public required string ProfitPerDay { get; init; }

    /// <summary>Gets how old the item's price and its history are, for the row's tooltip.</summary>
    public string Tip { get; init; } = "";

    /// <summary>Gets whether a price the cost needs is missing.</summary>
    public bool IsIncomplete => Missing.Length > 0;

    /// <summary>Gets whether no price of the item itself is known.</summary>
    public bool IsUnpriced { get; init; }

    /// <summary>Gets whether no sales history of the item is known.</summary>
    public bool IsUnknownSales { get; init; }

    /// <summary>Gets whether the craft earns more than it costs.</summary>
    public bool IsProfitable { get; init; }

    /// <summary>Gets whether it costs more than it earns.</summary>
    public bool IsLoss { get; init; }

    /// <summary>Initializes a new instance of the <see cref="CraftBatchRowViewModel"/> class.</summary>
    /// <param name="open">Shows the item's craft on the page's other tab.</param>
    public CraftBatchRowViewModel(Action<int> open)
    {
        _open = open;
    }

    [RelayCommand]
    private void Open()
    {
        _open(ItemId);
    }
}
