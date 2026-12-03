using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Crafting;

/// <summary>An item with a recipe, as the craft page's search finds it (D611).</summary>
internal sealed partial class CraftItemViewModel : ObservableObject
{
    private readonly Action<CraftItemViewModel> _select;

    /// <summary>Gets the item.</summary>
    public int ItemId { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets its recipe's profession and level, said.</summary>
    public string Detail { get; }

    /// <summary>Gets its icon, if the pack keeps one.</summary>
    public IImage? Icon { get; }

    /// <summary>Gets or sets whether the page shows its craft.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Initializes a new instance of the <see cref="CraftItemViewModel"/> class.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="name">Its name.</param>
    /// <param name="detail">Its recipe's profession and level.</param>
    /// <param name="icon">Its icon.</param>
    /// <param name="select">Shows its craft.</param>
    public CraftItemViewModel(int itemId, string name, string detail, IImage? icon, Action<CraftItemViewModel> select)
    {
        ItemId = itemId;
        Name = name;
        Detail = detail;
        Icon = icon;
        _select = select;
    }

    [RelayCommand]
    private void Select()
    {
        _select(this);
    }
}
