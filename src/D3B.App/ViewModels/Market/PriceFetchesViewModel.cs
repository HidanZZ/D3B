using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.App.Localization;
using D3B.Bot.Market;

namespace D3B.App.ViewModels.Market;

/// <summary>The three ways the craft and farming pages fetch their items on a price trip: what lacks a price or a history or has an old one, every item again ignoring what is known, and every item's sales history alone (D628).</summary>
/// <remarks>
/// <para>
/// A press fetches every item of its way's list on one trip, the items without a price first, then the most valuable; its
/// tooltip says how many and about how long they take at the pace chosen in the settings (D631).
/// </para>
/// <para>
/// One trip at a time: while one goes, the three wait and <see cref="Progress"/> says how many of its items were read so far,
/// and <see cref="StopCommand"/> ends its reading, the character coming back with what it read (D631); once back, the page
/// reads again, every price and history the trip read at once (D630).
/// </para>
/// </remarks>
internal sealed partial class PriceFetchesViewModel : ObservableObject
{
    private readonly Localizer _localizer;
    private readonly Toasts? _toasts;
    private readonly Action _fetched;
    private IItemPriceTrips? _trips;
    private ProfitCharacterViewModel? _character;
    private PriceBook? _book;
    private Trip? _trip;
    private CancellationTokenSource? _stop;

    /// <summary>Initializes a new instance of the <see cref="PriceFetchesViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="toasts">What the app says briefly, if it says.</param>
    /// <param name="fetched">Reads the page again once a trip is over.</param>
    public PriceFetchesViewModel(Localizer localizer, Toasts? toasts, Action fetched)
    {
        _localizer = localizer;
        _toasts = toasts;
        _fetched = fetched;
        Prices = new PriceFetchViewModel(ItemFetchMode.Prices, FetchAsync);
        Forced = new PriceFetchViewModel(ItemFetchMode.PricesForced, FetchAsync);
        Histories = new PriceFetchViewModel(ItemFetchMode.Histories, FetchAsync);
    }

    /// <summary>Gets the fetch of what lacks a price or a history, or has an old one.</summary>
    public PriceFetchViewModel Prices { get; }

    /// <summary>Gets the fetch of every item's price and history again, however recent.</summary>
    public PriceFetchViewModel Forced { get; }

    /// <summary>Gets the fetch of every item's sales history alone, however recent.</summary>
    public PriceFetchViewModel Histories { get; }

    /// <summary>Gets how many of the trip's items were read so far, « 34 / 100 », while one goes, else an empty text.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFetching))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    public partial string Progress { get; private set; } = "";

    /// <summary>Gets whether a trip goes.</summary>
    public bool IsFetching => Progress.Length > 0;

    /// <summary>Gets whether the trip going may be told to stop reading: it goes, and was not told yet.</summary>
    public bool CanStop => _stop is { IsCancellationRequested: false };

    /// <summary>Ranks items as a trip reads them: those without a value first, in their order, then the most valuable.</summary>
    /// <param name="items">Each item once, with its value on the page, none without a price.</param>
    /// <returns>The items ranked.</returns>
    public static IReadOnlyList<int> Ranked(IEnumerable<(int ItemId, double? Value)> items)
    {
        return [.. items.OrderBy(item => item.Value is null ? 0 : 1).ThenByDescending(item => item.Value ?? 0).Select(item => item.ItemId)];
    }

    /// <summary>Reads the page's items and the character again, and how far the trip going is.</summary>
    /// <param name="trips">The price trips, if the host makes any.</param>
    /// <param name="character">The character chosen, if one is.</param>
    /// <param name="needed">The items lacking a price or a history, or with an old one, ranked (<see cref="Ranked"/>).</param>
    /// <param name="all">Every item the page shows, ranked.</param>
    /// <param name="nothingNeeded">What the page says when none lacks anything.</param>
    /// <param name="histories">The items whose sales histories the page reads, ranked: every item it shows, or only those it sells.</param>
    /// <param name="book">The page's prices and histories, which say how far a trip is and show what it read once over, if the page reads any.</param>
    public void Update(IItemPriceTrips? trips, ProfitCharacterViewModel? character, IReadOnlyList<int> needed, IReadOnlyList<int> all, string nothingNeeded, IReadOnlyList<int> histories, PriceBook? book = null)
    {
        ArgumentNullException.ThrowIfNull(needed);
        ArgumentNullException.ThrowIfNull(all);
        ArgumentNullException.ThrowIfNull(histories);

        _trips = trips;
        _character = character;
        _book = book;

        string? whyNot = null;
        var free = _trip is null && trips is not null && character is not null && trips.CanFetch(character.Key, out whyNot);

        Update(Prices, needed, "ProfitFetchTip", nothingNeeded, free, whyNot);
        Update(Forced, all, "PriceFetchForcedTip", _localizer["PriceFetchNoItems"], free, whyNot);
        Update(Histories, histories, "PriceFetchHistoriesTip", _localizer["PriceFetchNoItems"], free, whyNot);

        if (_trip is { } trip)
            Progress = ProgressOf(trip);
    }

    private void Update(PriceFetchViewModel action, IReadOnlyList<int> ranked, string tip, string nothing, bool free, string? whyNot)
    {
        action.Items = ranked;
        action.CanFetch = free && ranked.Count > 0;
        action.Tip = _trips is not { } trips ? _localizer["ProfitFetchUnavailable"]
            : _character is null ? _localizer["ProfitFetchNoCharacter"]
            : ranked.Count == 0 ? nothing
            : !free ? whyNot ?? _localizer["ProfitFetchBlocked"]
            : _localizer.Format(tip, ranked.Count) + Environment.NewLine + _localizer.Format("PriceFetchEstimate", _localizer.Plural("PriceFetchItems", ranked.Count), DurationText(trips.DurationOf(ranked.Count)));
    }

    // About a minute or more in minutes, less in seconds, rounded: an estimate, the journeys aside.
    private string DurationText(TimeSpan duration)
    {
        return duration < TimeSpan.FromSeconds(59.5)
            ? _localizer.Format("PriceFetchSeconds", Math.Max(1, Math.Round(duration.TotalSeconds, MidpointRounding.AwayFromZero)))
            : _localizer.Format("PriceFetchMinutes", Math.Round(duration.TotalMinutes, MidpointRounding.AwayFromZero));
    }

    // The items read since the trip left: a price seen since, or a history for a trip of histories alone.
    private string ProgressOf(Trip trip)
    {
        var read = _book is not { } book ? 0
            : trip.Items.Count(item => (trip.Histories ? book.HistorySeenAt(item) : book.SeenAt(item)) >= trip.Since);

        return _localizer.Format("PriceFetchProgress", read, trip.Items.Count);
    }

    private async Task FetchAsync(PriceFetchViewModel action)
    {
        if (_trips is not { } trips || _character is not { } character)
            return;

        var items = action.Items;
        var histories = action.Mode is ItemFetchMode.Histories;

        using var stop = new CancellationTokenSource();

        _stop = stop;
        _trip = new Trip(items, histories, _book?.Now ?? DateTimeOffset.MaxValue);
        Progress = ProgressOf(_trip);
        OnPropertyChanged(nameof(CanStop));
        Prices.CanFetch = Forced.CanFetch = Histories.CanFetch = false;
        _toasts?.Show(new Toast(_localizer.Format(histories ? "PriceFetchingHistories" : "ProfitFetching", items.Count), Tone.Info));

        try
        {
            var fetched = await trips.FetchAsync(character.Key, [.. items], action.Mode, stop.Token);
            var said = histories ? _localizer.Format("PriceFetchedHistories", fetched.Histories, items.Count) : _localizer.Format("ProfitFetched", fetched.Recorded, items.Count);

            _toasts?.Show(new Toast(said, fetched.Notes.Count > 0 ? Tone.Warning : Tone.Success));

            foreach (var note in fetched.Notes)
                _toasts?.Show(new Toast(note, Tone.Warning));
        }
        catch (InvalidOperationException exception)
        {
            _toasts?.Show(new Toast(exception.Message, Tone.Warning));
        }
        finally
        {
            _stop = null;
            _trip = null;
            Progress = "";
            OnPropertyChanged(nameof(CanStop));
        }

        _book?.Settle();
        _fetched();
    }

    [RelayCommand(CanExecute = nameof(CanStop))]
    private void Stop()
    {
        if (_stop is not { IsCancellationRequested: false } stop)
            return;

        stop.Cancel();
        OnPropertyChanged(nameof(CanStop));
        StopCommand.NotifyCanExecuteChanged();
        _toasts?.Show(new Toast(_localizer["PriceFetchStopping"], Tone.Info));
    }

    // The trip going: its items, whether it reads their histories alone, and when it left on the book's clock.
    private sealed record Trip(IReadOnlyList<int> Items, bool Histories, DateTimeOffset Since);
}
