using Avalonia;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.Bot.Crafting;

namespace D3B.App.ViewModels.Crafting;

/// <summary>An ingredient of the craft's tree, a row indented by its depth: its quantity, price, the way chosen and its cost (D598).</summary>
internal sealed partial class CraftRowViewModel : ObservableObject
{
    private readonly Action<CraftRowViewModel> _toggle;
    private readonly Action<CraftRowViewModel> _alwaysBuy;

    /// <summary>Gets the row's place in the tree, the items from the root down, which keeps its fold.</summary>
    public required string Path { get; init; }

    /// <summary>Gets the item.</summary>
    public required int ItemId { get; init; }

    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets its icon, if the pack keeps one.</summary>
    public IImage? Icon { get; init; }

    /// <summary>Gets the margin its depth puts before it.</summary>
    public Thickness Indent { get; init; }

    /// <summary>Gets how many the craft needs, said.</summary>
    public required string Quantity { get; init; }

    /// <summary>Gets the price of one, said, or a dash.</summary>
    public required string Unit { get; init; }

    /// <summary>Gets how long ago its price was seen.</summary>
    public string Age { get; init; } = "";

    /// <summary>Gets whether its price is older than the pages allow.</summary>
    public bool IsStale { get; init; }

    /// <summary>Gets whether its lots are only the cheapest one known: an estimate.</summary>
    public bool IsEstimated { get; init; }

    /// <summary>Gets the way chosen.</summary>
    public CraftChoice Choice { get; init; }

    /// <summary>Gets the way chosen, said.</summary>
    public required string ChoiceText { get; init; }

    /// <summary>Gets what the way chosen costs, said.</summary>
    public required string Cost { get; init; }

    /// <summary>Gets the lots it is bought by and what buying and crafting it cost, for its tooltip.</summary>
    public required string Tip { get; init; }

    /// <summary>Gets whether it has a recipe whose ingredients the tree shows under it.</summary>
    public bool HasChildren { get; init; }

    /// <summary>Gets whether its ingredients show.</summary>
    public bool IsExpanded { get; init; }

    /// <summary>Gets whether the player may have it bought rather than crafted: it has a recipe.</summary>
    public bool CanAlwaysBuy { get; init; }

    /// <summary>Gets whether the player has it bought, never crafted.</summary>
    public bool IsAlwaysBought { get; init; }

    /// <summary>Gets whether it is bought.</summary>
    public bool IsBuy => Choice is CraftChoice.Buy;

    /// <summary>Gets whether it is crafted.</summary>
    public bool IsCraft => Choice is CraftChoice.Craft;

    /// <summary>Gets whether no price of it is known.</summary>
    public bool IsMissing => Choice is CraftChoice.Missing;

    /// <summary>Initializes a new instance of the <see cref="CraftRowViewModel"/> class.</summary>
    /// <param name="toggle">Shows or hides its ingredients.</param>
    /// <param name="alwaysBuy">Has it bought always, or the cheaper way again.</param>
    public CraftRowViewModel(Action<CraftRowViewModel> toggle, Action<CraftRowViewModel> alwaysBuy)
    {
        _toggle = toggle;
        _alwaysBuy = alwaysBuy;
    }

    [RelayCommand]
    private void Toggle()
    {
        _toggle(this);
    }

    [RelayCommand]
    private void AlwaysBuy()
    {
        _alwaysBuy(this);
    }
}
