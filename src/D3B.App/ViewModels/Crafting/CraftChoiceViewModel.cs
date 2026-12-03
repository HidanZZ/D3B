using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Crafting;

/// <summary>A value of the batch's filters: an item type, a group of them such as the weapons, or a profession (D615).</summary>
internal sealed partial class CraftChoiceViewModel : ObservableObject
{
    private readonly Action<CraftChoiceViewModel> _select;

    /// <summary>Gets the values it stands for: the types of a chip, one profession, or none for every one.</summary>
    public IReadOnlyList<int> Ids { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets or sets whether it is chosen.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Initializes a new instance of the <see cref="CraftChoiceViewModel"/> class.</summary>
    /// <param name="ids">The values it stands for.</param>
    /// <param name="name">Its name.</param>
    /// <param name="select">Chooses it, or turns it off.</param>
    public CraftChoiceViewModel(IReadOnlyList<int> ids, string name, Action<CraftChoiceViewModel> select)
    {
        Ids = ids;
        Name = name;
        _select = select;
    }

    [RelayCommand]
    private void Select()
    {
        _select(this);
    }
}
