using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Farming;

/// <summary>A value of one of the farming page's menus: an area, a sub-area or a grade, or none for every one (D598).</summary>
internal sealed partial class FarmingChoiceViewModel : ObservableObject
{
    private readonly Action<FarmingChoiceViewModel> _select;

    /// <summary>Gets the value, or <see langword="null"/> for every one.</summary>
    public int? Id { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets or sets whether it is chosen.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Initializes a new instance of the <see cref="FarmingChoiceViewModel"/> class.</summary>
    /// <param name="id">The value, or <see langword="null"/> for every one.</param>
    /// <param name="name">Its name.</param>
    /// <param name="select">Chooses it.</param>
    public FarmingChoiceViewModel(int? id, string name, Action<FarmingChoiceViewModel> select)
    {
        Id = id;
        Name = name;
        _select = select;
    }

    [RelayCommand]
    private void Select()
    {
        _select(this);
    }
}
