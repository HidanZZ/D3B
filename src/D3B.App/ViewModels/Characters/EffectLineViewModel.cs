using Avalonia.Media;

namespace D3B.App.ViewModels.Characters;

/// <summary>An effect of an item as the game's tooltip shows it: its characteristic's picture and its line, such as « 246 Vitalité » (D641).</summary>
internal sealed class EffectLineViewModel
{
    /// <summary>Initializes a new instance of the <see cref="EffectLineViewModel"/> class.</summary>
    /// <param name="text">The line.</param>
    /// <param name="icon">Its characteristic's picture, if the pack holds it.</param>
    /// <param name="isMalus">Whether it lowers the characteristic.</param>
    /// <param name="isExo">Whether it is none of the item's natural lines, an exo.</param>
    public EffectLineViewModel(string text, IImage? icon, bool isMalus, bool isExo)
    {
        Text = text;
        Icon = icon;
        IsMalus = isMalus;
        IsExo = isExo;
    }

    /// <summary>Gets the line.</summary>
    public string Text { get; }

    /// <summary>Gets its characteristic's picture, if the pack holds it.</summary>
    public IImage? Icon { get; }

    /// <summary>Gets whether it lowers the characteristic, shown in red as the game does.</summary>
    public bool IsMalus { get; }

    /// <summary>Gets whether it is an exo, shown in the accent.</summary>
    public bool IsExo { get; }

    /// <summary>Gets whether it is an ordinary bonus, shown in green as the game does.</summary>
    public bool IsBonus => !IsMalus && !IsExo;
}
