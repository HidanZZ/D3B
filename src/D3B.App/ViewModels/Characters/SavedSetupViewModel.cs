using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Characters;

/// <summary>An item whose smithmagic setup is saved, as the character's tab lists them: its name, and its deletion (D590).</summary>
internal sealed partial class SavedSetupViewModel
{
    private readonly Action _delete;

    /// <summary>Gets the item's name.</summary>
    public string Name { get; }

    /// <summary>Initializes a new instance of the <see cref="SavedSetupViewModel"/> class.</summary>
    /// <param name="name">The item's name.</param>
    /// <param name="delete">Deletes the item's setup.</param>
    public SavedSetupViewModel(string name, Action delete)
    {
        Name = name;
        _delete = delete;
    }

    [RelayCommand]
    private void Delete()
    {
        _delete();
    }
}
