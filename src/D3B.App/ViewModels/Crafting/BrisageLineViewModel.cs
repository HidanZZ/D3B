using CommunityToolkit.Mvvm.ComponentModel;

namespace D3B.App.ViewModels.Crafting;

/// <summary>A line of the item the brisage's detail shows: its roll, which the player may type, its rune and the rune's price, which the player may set, and what it brings without focus and focused (D686).</summary>
/// <remarks>The figures are set again in place when a roll or a price changes, so that the box being typed in keeps its focus.</remarks>
internal sealed partial class BrisageLineViewModel : ObservableObject
{
    private readonly Action<BrisageLineViewModel> _jetChanged;
    private readonly Action<BrisageLineViewModel> _priceChanged;
    private bool _setting;

    /// <summary>Gets or sets the roll read, as typed.</summary>
    [ObservableProperty]
    public partial string JetText { get; set; } = "";

    /// <summary>Gets or sets the rune's price the player gave, as typed, or an empty text for the marketplace's.</summary>
    [ObservableProperty]
    public partial string PriceText { get; set; } = "";

    /// <summary>Gets the rune's price read, and where from, said.</summary>
    [ObservableProperty]
    public partial string PriceNote { get; private set; } = "";

    /// <summary>Gets whether the rune's price is old or missing.</summary>
    [ObservableProperty]
    public partial bool IsPriceStale { get; private set; }

    /// <summary>Gets the runes breaking without focus gives, said.</summary>
    [ObservableProperty]
    public partial string WithoutQuantity { get; private set; } = "";

    /// <summary>Gets what they are worth, said.</summary>
    [ObservableProperty]
    public partial string WithoutRevenue { get; private set; } = "";

    /// <summary>Gets the runes a focus on the line gives, said, or a dash.</summary>
    [ObservableProperty]
    public partial string FocusQuantity { get; private set; } = "";

    /// <summary>Gets what they are worth, said, or a dash.</summary>
    [ObservableProperty]
    public partial string FocusRevenue { get; private set; } = "";

    /// <summary>Gets whether focusing the line is the best way to break the item.</summary>
    [ObservableProperty]
    public partial bool IsBest { get; private set; }

    /// <summary>Gets the line's place among the item's.</summary>
    public required int Index { get; init; }

    /// <summary>Gets the line's characteristic, named.</summary>
    public required string Characteristic { get; init; }

    /// <summary>Gets the line's range, said.</summary>
    public required string Range { get; init; }

    /// <summary>Gets the rune's item.</summary>
    public required int RuneId { get; init; }

    /// <summary>Gets the rune, named.</summary>
    public required string Rune { get; init; }

    /// <summary>Initializes a new instance of the <see cref="BrisageLineViewModel"/> class.</summary>
    /// <param name="jetChanged">Reckons again once the roll is typed.</param>
    /// <param name="priceChanged">Reckons again once the price is typed.</param>
    public BrisageLineViewModel(Action<BrisageLineViewModel> jetChanged, Action<BrisageLineViewModel> priceChanged)
    {
        _jetChanged = jetChanged;
        _priceChanged = priceChanged;
    }

    /// <summary>Sets what the line reads and brings, without taking it for the player's typing.</summary>
    /// <param name="jet">The roll read.</param>
    /// <param name="price">The price the player gave, or an empty text.</param>
    /// <param name="priceNote">The price read and where from.</param>
    /// <param name="isPriceStale">Whether it is old or missing.</param>
    /// <param name="withoutQuantity">The runes without focus.</param>
    /// <param name="withoutRevenue">What they are worth.</param>
    /// <param name="focusQuantity">The runes focused.</param>
    /// <param name="focusRevenue">What they are worth.</param>
    /// <param name="isBest">Whether focusing the line is best.</param>
    public void Set(string? jet, string? price, string priceNote, bool isPriceStale, string withoutQuantity, string withoutRevenue, string focusQuantity, string focusRevenue, bool isBest)
    {
        _setting = true;

        if (jet is not null)
            JetText = jet;

        if (price is not null)
            PriceText = price;

        _setting = false;
        PriceNote = priceNote;
        IsPriceStale = isPriceStale;
        WithoutQuantity = withoutQuantity;
        WithoutRevenue = withoutRevenue;
        FocusQuantity = focusQuantity;
        FocusRevenue = focusRevenue;
        IsBest = isBest;
    }

    partial void OnJetTextChanged(string value)
    {
        if (!_setting)
            _jetChanged(this);
    }

    partial void OnPriceTextChanged(string value)
    {
        if (!_setting)
            _priceChanged(this);
    }
}
