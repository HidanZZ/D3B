using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Characters;

/// <summary>An item whose smithmagic setup is saved, as the workspace lists them: its picture, its name, what the setup does, and what may be done of it (D590, D593).</summary>
internal sealed partial class SavedSetupViewModel
{
    private readonly Action _delete;
    private readonly Action? _copyHere;

    /// <summary>Gets the item, by its identifier in the client's table.</summary>
    public int ItemId { get; }

    /// <summary>Gets the item's name.</summary>
    public string Name { get; }

    /// <summary>Gets the item's picture, if the pack holds it.</summary>
    public IImage? Icon { get; init; }

    /// <summary>Gets what the setup does, said short: its level, run and lines.</summary>
    public string Detail { get; init; } = "";

    /// <summary>Gets whether it is the setup of the item in the workshop.</summary>
    public bool IsCurrent { get; init; }

    /// <summary>Gets whether it may be copied to the item in the workshop, another of its type.</summary>
    public bool CanCopyHere => _copyHere is not null;

    /// <summary>Gets the copy's tooltip.</summary>
    public string CopyTip { get; init; } = "";

    /// <summary>Initializes a new instance of the <see cref="SavedSetupViewModel"/> class.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="name">The item's name.</param>
    /// <param name="delete">Deletes the item's setup.</param>
    /// <param name="copyHere">Copies it to the item in the workshop, if it may be.</param>
    public SavedSetupViewModel(int itemId, string name, Action delete, Action? copyHere = null)
    {
        ItemId = itemId;
        Name = name;
        _delete = delete;
        _copyHere = copyHere;
    }

    [RelayCommand]
    private void Delete()
    {
        _delete();
    }

    [RelayCommand]
    private void CopyHere()
    {
        _copyHere?.Invoke();
    }
}
