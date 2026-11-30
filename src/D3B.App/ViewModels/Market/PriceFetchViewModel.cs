using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.Bot.Market;

namespace D3B.App.ViewModels.Market;

/// <summary>One way a page fetches its items: what the next press sends the character to read, whether it may go, and why not (D601).</summary>
internal sealed partial class PriceFetchViewModel : ObservableObject
{
    private readonly Func<PriceFetchViewModel, Task> _fetch;

    /// <summary>Initializes a new instance of the <see cref="PriceFetchViewModel"/> class.</summary>
    /// <param name="mode">What the trip reads of each item.</param>
    /// <param name="fetch">Makes the trip for this way.</param>
    public PriceFetchViewModel(ItemFetchMode mode, Func<PriceFetchViewModel, Task> fetch)
    {
        Mode = mode;
        _fetch = fetch;
    }

    /// <summary>Gets what the trip reads of each item.</summary>
    public ItemFetchMode Mode { get; }

    /// <summary>Gets the items the next press fetches, at most <see cref="PriceFetchesViewModel.AtMost"/>.</summary>
    public IReadOnlyList<int> Items { get; internal set; } = [];

    /// <summary>Gets whether the character may go now.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FetchCommand))]
    public partial bool CanFetch { get; internal set; }

    /// <summary>Gets what a press does, or why it may not.</summary>
    [ObservableProperty]
    public partial string Tip { get; internal set; } = "";

    // The items a press of this way read since the page's whole list was last covered: they come after the others.
    internal HashSet<int> Done { get; } = [];

    [RelayCommand(CanExecute = nameof(CanFetch))]
    private Task FetchAsync()
    {
        return _fetch(this);
    }
}
