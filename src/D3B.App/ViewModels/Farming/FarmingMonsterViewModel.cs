using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Farming;

/// <summary>A monster in the farming page's ranking: what its drops are worth over the fights, and each drop when unfolded (D623).</summary>
internal sealed partial class FarmingMonsterViewModel : ObservableObject
{
    /// <summary>Gets the monster.</summary>
    public required int MonsterId { get; init; }

    /// <summary>Gets its rank, said.</summary>
    public required string Rank { get; init; }

    /// <summary>Gets its icon, if the pack keeps one.</summary>
    public IImage? Icon { get; init; }

    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets its levels, said.</summary>
    public required string Levels { get; init; }

    /// <summary>Gets where it lives, said: its first sub-area, and how many more.</summary>
    public required string Place { get; init; }

    /// <summary>Gets what its drops are worth over the fights, said.</summary>
    public required string Value { get; init; }

    /// <summary>Gets what they are worth an hour, said, or a dash without a fight's duration.</summary>
    public required string PerHour { get; init; }

    /// <summary>Gets its most worth drops' icons, three at most.</summary>
    public IReadOnlyList<IImage?> TopDrops { get; init; } = [];

    /// <summary>Gets how many of its drops lack a price, said, or nothing.</summary>
    public string Unpriced { get; init; } = "";

    /// <summary>Gets its drops.</summary>
    public IReadOnlyList<FarmingDropViewModel> Drops { get; init; } = [];

    /// <summary>Gets whether a drop lacks a price.</summary>
    public bool HasUnpriced => Unpriced.Length > 0;

    /// <summary>Gets or sets whether its drops show.</summary>
    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [RelayCommand]
    private void Toggle()
    {
        IsExpanded = !IsExpanded;
    }
}
