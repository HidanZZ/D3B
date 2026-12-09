using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.ViewModels.Settings;

namespace D3B.App.ViewModels.Characters;

/// <summary>An object of the bags smithmagic works on, as the queue's inventory lists them: its card, the setup it would be queued with, and the way to queue it or to make it a setup (D641).</summary>
internal sealed partial class InventoryCardViewModel : ObservableObject
{
    private readonly Action<InventoryCardViewModel> _add;
    private readonly Action<InventoryCardViewModel> _create;
    private readonly Action<InventoryCardViewModel> _open;

    /// <summary>Initializes a new instance of the <see cref="InventoryCardViewModel"/> class.</summary>
    /// <param name="uid">The object's uid.</param>
    /// <param name="itemId">Its item, by its identifier in the client's table.</param>
    /// <param name="card">How the game's tooltip shows it.</param>
    /// <param name="add">Queues it with the setup chosen.</param>
    /// <param name="create">Opens the editor on a new setup for its item.</param>
    /// <param name="open">Opens its card, or closes it when open.</param>
    public InventoryCardViewModel(int uid, int itemId, ItemCardViewModel card, Action<InventoryCardViewModel> add, Action<InventoryCardViewModel> create, Action<InventoryCardViewModel> open)
    {
        Uid = uid;
        ItemId = itemId;
        Card = card;
        _add = add;
        _create = create;
        _open = open;
    }

    /// <summary>Gets the object's uid.</summary>
    public int Uid { get; }

    /// <summary>Gets its item, by its identifier in the client's table.</summary>
    public int ItemId { get; }

    /// <summary>Gets how the game's tooltip shows it.</summary>
    public ItemCardViewModel Card { get; }

    /// <summary>Gets its item's setups, which it may be queued with.</summary>
    public IReadOnlyList<OptionViewModel> Setups { get; init; } = [];

    /// <summary>Gets whether the queue holds it already.</summary>
    public bool IsQueued { get; init; }

    /// <summary>Gets the name of the setup the queue holds it with, empty when it does not.</summary>
    public string QueuedSetup { get; init; } = "";

    /// <summary>Gets whether it may be queued: its item has a setup saved, and the queue does not hold it.</summary>
    public bool CanQueue => Setups.Count > 0 && !IsQueued;

    /// <summary>Gets whether its item has no setup saved, which it must be given before it is queued.</summary>
    public bool NeedsSetup => Setups.Count == 0 && !IsQueued;

    /// <summary>Gets or sets the setup it would be queued with.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    public partial OptionViewModel? ChosenSetup { get; set; }

    /// <summary>Gets or sets whether its card is open, its effects listed as the game's tooltip lists them.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    private bool CanAdd => !IsQueued && ChosenSetup is not null;

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void Add()
    {
        _add(this);
    }

    [RelayCommand]
    private void CreateSetup()
    {
        _create(this);
    }

    [RelayCommand]
    private void Open()
    {
        _open(this);
    }
}
