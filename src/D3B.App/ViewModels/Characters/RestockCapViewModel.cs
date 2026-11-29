using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace D3B.App.ViewModels.Characters;

/// <summary>A rune of the setup, as its restock's caps list it: its picture and name, its price known said, and the most one may cost (D594).</summary>
internal sealed partial class RestockCapViewModel : ObservableObject
{
    private readonly Action<int, decimal?> _changed;

    /// <summary>Gets the rune, by its identifier in the client's table.</summary>
    public int Rune { get; }

    /// <summary>Gets the rune's picture, if the pack holds it.</summary>
    public IImage? Icon { get; }

    /// <summary>Gets the rune's name.</summary>
    public string Name { get; }

    /// <summary>Gets the rune's name, and its price known, said.</summary>
    public string Tip { get; }

    /// <summary>Gets or sets the most one may cost, empty for none: the rune is then not bought.</summary>
    [ObservableProperty]
    public partial decimal? Cap { get; set; }

    /// <summary>Initializes a new instance of the <see cref="RestockCapViewModel"/> class.</summary>
    /// <param name="rune">The rune.</param>
    /// <param name="icon">Its picture.</param>
    /// <param name="name">Its name.</param>
    /// <param name="tip">Its name and price known, said.</param>
    /// <param name="cap">The cap saved, if any.</param>
    /// <param name="changed">Tells the setup the cap changed.</param>
    public RestockCapViewModel(int rune, IImage? icon, string name, string tip, decimal? cap, Action<int, decimal?> changed)
    {
        Rune = rune;
        Icon = icon;
        Name = name;
        Tip = tip;
        Cap = cap;
        _changed = changed;
    }

    partial void OnCapChanged(decimal? value)
    {
        // Set by the constructor before the setup listens.
        _changed?.Invoke(Rune, value);
    }
}
