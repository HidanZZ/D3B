using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Crafting;

/// <summary>A row of the craft page's exos tab: an item and an exo or overmage, the cheapest object with it, the base, the cost and the margin (D605).</summary>
internal sealed partial class ExoRowViewModel
{
    private readonly Action<int> _open;

    /// <summary>Initializes a new instance of the <see cref="ExoRowViewModel"/> class.</summary>
    /// <param name="open">Shows the item's craft on the page's first tab.</param>
    public ExoRowViewModel(Action<int> open)
    {
        _open = open;
    }

    /// <summary>Gets the item.</summary>
    public required int ItemId { get; init; }

    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets its picture.</summary>
    public IImage? Icon { get; init; }

    /// <summary>Gets its level.</summary>
    public required string Level { get; init; }

    /// <summary>Gets its type.</summary>
    public required string Type { get; init; }

    /// <summary>Gets the exo or overmage, named.</summary>
    public required string Stat { get; init; }

    /// <summary>Gets whether it is an overmage.</summary>
    public bool IsOvermage { get; init; }

    /// <summary>Gets the cheapest object with it, or a dash.</summary>
    public required string Listed { get; init; }

    /// <summary>Gets the cheapest base, or a dash.</summary>
    public required string Base { get; init; }

    /// <summary>Gets what making it costs, or a dash.</summary>
    public required string Cost { get; init; }

    /// <summary>Gets the margin, signed, or a dash.</summary>
    public required string Margin { get; init; }

    /// <summary>Gets the margin over the cost, or a dash.</summary>
    public required string MarginRate { get; init; }

    /// <summary>Gets how many of the item sold over the month, or a dash.</summary>
    public required string SoldMonth { get; init; }

    /// <summary>Gets what its figures are made of, said.</summary>
    public required string Tip { get; init; }

    /// <summary>Gets whether a figure it needs is unknown.</summary>
    public bool IsIncomplete { get; init; }

    /// <summary>Gets whether no object with it is listed.</summary>
    public bool IsUnlisted { get; init; }

    /// <summary>Gets whether its month's sales are unknown.</summary>
    public bool IsUnknownSales { get; init; }

    /// <summary>Gets whether it makes kamas.</summary>
    public bool IsProfitable { get; init; }

    /// <summary>Gets whether it loses kamas.</summary>
    public bool IsLoss { get; init; }

    [RelayCommand]
    private void Open()
    {
        _open(ItemId);
    }
}
