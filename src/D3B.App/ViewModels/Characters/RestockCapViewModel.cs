using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using D3B.App.ViewModels.Settings;
using D3B.Bot.Smithmagic;

namespace D3B.App.ViewModels.Characters;

/// <summary>A rune of the setup, as its restock lists it: its picture and name, its price known said, the lot it is bought by once none is left, and the most one may cost (D607, D609).</summary>
internal sealed partial class RestockCapViewModel : ObservableObject
{
    private readonly Action<int, decimal?> _changed;
    private readonly Action<int, int> _lotChanged;

    /// <summary>Gets the rune, by its identifier in the client's table.</summary>
    public int Rune { get; }

    /// <summary>Gets the rune's picture, if the pack holds it.</summary>
    public IImage? Icon { get; }

    /// <summary>Gets the rune's name.</summary>
    public string Name { get; }

    /// <summary>Gets the rune's name, and its price known, said.</summary>
    public string Tip { get; }

    /// <summary>Gets what the lot does, said.</summary>
    public string LotTip { get; }

    /// <summary>Gets or sets the most one may cost, empty for none: the rune is then not bought.</summary>
    [ObservableProperty]
    public partial decimal? Cap { get; set; }

    /// <summary>Gets the lot the rune is bought by: 1, 10 or 100.</summary>
    [ObservableProperty]
    public partial int Lot { get; private set; }

    /// <summary>Gets the lots, as segments, the one chosen marked.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SegmentViewModel> Lots { get; private set; } = [];

    /// <summary>Gets or sets whether the restock caps the runes by hand, so that the cap shows.</summary>
    [ObservableProperty]
    public partial bool IsFixed { get; set; }

    /// <summary>Initializes a new instance of the <see cref="RestockCapViewModel"/> class.</summary>
    /// <param name="rune">The rune.</param>
    /// <param name="icon">Its picture.</param>
    /// <param name="name">Its name.</param>
    /// <param name="tip">Its name and price known, said.</param>
    /// <param name="lotTip">What its lot does, said.</param>
    /// <param name="cap">The cap saved, if any.</param>
    /// <param name="lot">The lot saved.</param>
    /// <param name="changed">Tells the setup the cap changed.</param>
    /// <param name="lotChanged">Tells the setup the lot changed.</param>
    public RestockCapViewModel(int rune, IImage? icon, string name, string tip, string lotTip, decimal? cap, int lot, Action<int, decimal?> changed, Action<int, int> lotChanged)
    {
        Rune = rune;
        Icon = icon;
        Name = name;
        Tip = tip;
        LotTip = lotTip;
        Cap = cap;
        _changed = changed;
        _lotChanged = lotChanged;
        Show(lot);
    }

    /// <summary>Shows a lot as chosen, as the setup read it, without telling the setup.</summary>
    /// <param name="lot">The lot.</param>
    public void Show(int lot)
    {
        Lot = lot;
        Lots = [.. RestockSetup.LotSizes.Select(size => new SegmentViewModel(new OptionViewModel(size, size.ToString(System.Globalization.CultureInfo.InvariantCulture)), size == lot, Choose))];
    }

    private void Choose(OptionViewModel chosen)
    {
        var lot = (int)chosen.Value;

        Show(lot);
        _lotChanged(Rune, lot);
    }

    partial void OnCapChanged(decimal? value)
    {
        // Set by the constructor before the setup listens.
        _changed?.Invoke(Rune, value);
    }
}
