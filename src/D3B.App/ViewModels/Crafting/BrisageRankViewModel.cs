using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Crafting;

/// <summary>An item of the brisage's top: its rank, its name and the figure it is ranked by (D686).</summary>
internal sealed partial class BrisageRankViewModel
{
    private readonly Action<int> _select;

    /// <summary>Gets the item.</summary>
    public required int ItemId { get; init; }

    /// <summary>Gets its rank, said.</summary>
    public required string Rank { get; init; }

    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the figure it is ranked by, said.</summary>
    public required string Value { get; init; }

    /// <summary>Initializes a new instance of the <see cref="BrisageRankViewModel"/> class.</summary>
    /// <param name="select">Shows the item in the detail.</param>
    public BrisageRankViewModel(Action<int> select)
    {
        _select = select;
    }

    [RelayCommand]
    private void Select()
    {
        _select(ItemId);
    }
}
