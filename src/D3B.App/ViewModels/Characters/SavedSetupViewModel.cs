using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Characters;

/// <summary>A saved smithmagic setup, as the workspace lists them under their item: its item's picture, name and level above its item's first, its own name, what it does, and what may be done of it: started from anywhere, copied, deleted (D615, D618, D621, D641).</summary>
internal sealed partial class SavedSetupViewModel : ObservableObject
{
    private readonly Action _delete;
    private readonly Action? _copyHere;
    private readonly Action _start;

    /// <summary>Gets the item, by its identifier in the client's table.</summary>
    public int ItemId { get; }

    /// <summary>Gets the item's name.</summary>
    public string Name { get; }

    /// <summary>Gets the item's picture, if the pack holds it.</summary>
    public IImage? Icon { get; init; }

    /// <summary>Gets the item's level, said.</summary>
    public string Level { get; init; } = "";

    /// <summary>Gets the setup's own name, such as « Exo PM ».</summary>
    public string SetupName { get; init; } = "";

    /// <summary>Gets whether the row says its item above it: the first of its item's setups.</summary>
    public bool ShowsItem { get; init; }

    /// <summary>Gets what the setup does, said short: its run and lines.</summary>
    public string Detail { get; init; } = "";

    /// <summary>Gets whether it is the setup the workshop's editor shows.</summary>
    public bool IsCurrent { get; init; }

    /// <summary>Gets whether it may be copied to the item in the workshop, another of its type.</summary>
    public bool CanCopyHere => _copyHere is not null;

    /// <summary>Gets the copy's tooltip.</summary>
    public string CopyTip { get; init; } = "";

    /// <summary>Gets whether a run of the setup may start now: the character idle, wherever it stands.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    public partial bool CanStart { get; private set; }

    /// <summary>Gets what starting does, or why it cannot now.</summary>
    [ObservableProperty]
    public partial string StartTip { get; private set; } = "";

    /// <summary>Initializes a new instance of the <see cref="SavedSetupViewModel"/> class.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="name">The item's name.</param>
    /// <param name="delete">Deletes the item's setup.</param>
    /// <param name="start">Starts a run of the setup, the item taken to the nearest workshop for it.</param>
    /// <param name="copyHere">Copies it to the item in the workshop, if it may be.</param>
    public SavedSetupViewModel(int itemId, string name, Action delete, Action start, Action? copyHere = null)
    {
        ItemId = itemId;
        Name = name;
        _delete = delete;
        _start = start;
        _copyHere = copyHere;
    }

    /// <summary>Says whether a run may start now, and what starting does or why not.</summary>
    /// <param name="can">Whether it may.</param>
    /// <param name="tip">What it does, or why not.</param>
    public void Allow(bool can, string tip)
    {
        CanStart = can;
        StartTip = tip;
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

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void Start()
    {
        _start();
    }
}
