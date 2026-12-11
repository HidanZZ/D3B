using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.ViewModels.Settings;

namespace D3B.App.ViewModels.Characters;

/// <summary>An object of the smithmagic queue, as its list shows it: its card, its setup, chosen in place, how far its lines are, its totals, its status, and the ways to move or remove it (D641, D643).</summary>
internal sealed partial class QueueRowViewModel : ObservableObject
{
    private readonly SmithmagicQueueViewModel _queue;
    private bool _reading;

    /// <summary>Initializes a new instance of the <see cref="QueueRowViewModel"/> class.</summary>
    /// <param name="queue">The queue it is in, which its commands change.</param>
    /// <param name="uid">The object's uid.</param>
    /// <param name="itemId">Its item.</param>
    /// <param name="card">How the game's tooltip shows it.</param>
    /// <param name="setups">Its item's setups.</param>
    /// <param name="chosen">The one it is forged with, among them.</param>
    public QueueRowViewModel(SmithmagicQueueViewModel queue, int uid, int itemId, ItemCardViewModel card, IReadOnlyList<OptionViewModel> setups, OptionViewModel? chosen)
    {
        _queue = queue;
        Uid = uid;
        ItemId = itemId;
        Card = card;
        Setups = setups;
        _reading = true;
        ChosenSetup = chosen;
        _reading = false;
    }

    /// <summary>Gets the object's uid.</summary>
    public int Uid { get; }

    /// <summary>Gets its item.</summary>
    public int ItemId { get; }

    /// <summary>Gets how the game's tooltip shows it.</summary>
    public ItemCardViewModel Card { get; }

    /// <summary>Gets its item's setups.</summary>
    public IReadOnlyList<OptionViewModel> Setups { get; }

    /// <summary>Gets its place in the queue, from 1, said.</summary>
    public string Place { get; init; } = "";

    /// <summary>Gets how many of its setup's lines reached their target, said: « 5/13 à l'objectif ».</summary>
    public string Reached { get; init; } = "";

    /// <summary>Gets whether every line reached its target.</summary>
    public bool IsAllReached { get; init; }

    /// <summary>Gets what it cost so far, its exo's attempts and kamas, from its totals (D641).</summary>
    public string Figures { get; init; } = "";

    /// <summary>Gets its status, said.</summary>
    public string Status { get; init; } = "";

    /// <summary>Gets whether it is the object the run forges now.</summary>
    public bool IsRunning { get; init; }

    /// <summary>Gets whether it is done.</summary>
    public bool IsDone { get; init; }

    /// <summary>Gets whether the run did not find it in the bags.</summary>
    public bool IsMissing { get; init; }

    /// <summary>Gets whether it waits its turn.</summary>
    public bool IsWaiting => !IsRunning && !IsDone && !IsMissing;

    /// <summary>Gets whether it may move up.</summary>
    public bool CanMoveUp { get; init; }

    /// <summary>Gets whether it may move down.</summary>
    public bool CanMoveDown { get; init; }

    /// <summary>Gets or sets the setup it is forged with; another chosen applies from its next attempt.</summary>
    [ObservableProperty]
    public partial OptionViewModel? ChosenSetup { get; set; }

    partial void OnChosenSetupChanged(OptionViewModel? value)
    {
        if (!_reading && value is not null)
            _queue.Choose(Uid, (Guid)value.Value);
    }

    [RelayCommand(CanExecute = nameof(CanMoveUp))]
    private void MoveUp()
    {
        _queue.Move(Uid, -1);
    }

    [RelayCommand(CanExecute = nameof(CanMoveDown))]
    private void MoveDown()
    {
        _queue.Move(Uid, 1);
    }

    [RelayCommand]
    private void Remove()
    {
        _queue.Remove(Uid);
    }

    [RelayCommand]
    private void EditSetup()
    {
        _queue.Edit(ItemId, Uid, ChosenSetup?.Value as Guid?);
    }
}
