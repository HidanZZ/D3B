using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Crafting;

/// <summary>An item of the craft page's brisage: its coefficient, what breaking it brings at its best, what getting it costs, the profit, the return and the break-even coefficient (D686).</summary>
internal sealed partial class BrisageRowViewModel : ObservableObject
{
    private readonly Action<BrisageRowViewModel> _select;

    /// <summary>Gets or sets whether the detail shows it.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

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

    /// <summary>Gets its level then its type, the line under its name.</summary>
    public string Kind => $"{Level} · {Type}";

    /// <summary>Gets its coefficient, said, or the page's word for a missing one.</summary>
    public required string Coefficient { get; init; }

    /// <summary>Gets how old the coefficient is and of which server, said, or an empty text.</summary>
    public string CoefficientAge { get; init; } = "";

    /// <summary>Gets what breaking brings at its best, or a dash.</summary>
    public required string Revenue { get; init; }

    /// <summary>Gets the best way to break it: without focus or the line focused, or a dash.</summary>
    public required string Strategy { get; init; }

    /// <summary>Gets what getting it costs, or a dash.</summary>
    public required string Cost { get; init; }

    /// <summary>Gets whether it is crafted or bought, or empty when its cost is unknown.</summary>
    public string CostKind { get; init; } = "";

    /// <summary>Gets the profit, signed, or a dash.</summary>
    public required string Profit { get; init; }

    /// <summary>Gets the return, or a dash.</summary>
    public required string Roi { get; init; }

    /// <summary>Gets the break-even coefficient, or a dash.</summary>
    public required string BreakEven { get; init; }

    /// <summary>Gets why a figure is missing, said, or an empty text.</summary>
    public string Status { get; init; } = "";

    /// <summary>Gets what its figures are made of, said.</summary>
    public required string Tip { get; init; }

    /// <summary>Gets whether the coefficient is missing.</summary>
    public bool IsMissingCoefficient { get; init; }

    /// <summary>Gets whether the coefficient is older than a week.</summary>
    public bool IsOldCoefficient { get; init; }

    /// <summary>Gets whether a figure it needs is unknown.</summary>
    public bool IsIncomplete => Status.Length > 0;

    /// <summary>Gets whether it makes kamas.</summary>
    public bool IsProfitable { get; init; }

    /// <summary>Gets whether it loses kamas.</summary>
    public bool IsLoss { get; init; }

    /// <summary>Initializes a new instance of the <see cref="BrisageRowViewModel"/> class.</summary>
    /// <param name="select">Shows the item in the detail.</param>
    public BrisageRowViewModel(Action<BrisageRowViewModel> select)
    {
        _select = select;
    }

    [RelayCommand]
    private void Select()
    {
        _select(this);
    }
}
