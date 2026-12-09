using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.Bot.Characters;

namespace D3B.App.ViewModels.Market;

/// <summary>A character the craft and farming pages may read: its bags, level, prospecting and fights (D623).</summary>
internal sealed partial class ProfitCharacterViewModel : ObservableObject
{
    private readonly Action<ProfitCharacterViewModel> _select;

    /// <summary>Gets the character.</summary>
    public CharacterKey Key { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets its level and whether it is online, said.</summary>
    public string Detail { get; }

    /// <summary>Gets its level, once known.</summary>
    public int? Level { get; }

    /// <summary>Gets its prospecting, once the server gave its characteristics.</summary>
    public int? Prospecting { get; }

    /// <summary>Gets whether a game connection plays it now.</summary>
    public bool IsOnline { get; }

    /// <summary>Gets or sets whether the page reads it.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Initializes a new instance of the <see cref="ProfitCharacterViewModel"/> class.</summary>
    /// <param name="key">The character.</param>
    /// <param name="name">Its name.</param>
    /// <param name="detail">Its level and whether it is online, said.</param>
    /// <param name="level">Its level, once known.</param>
    /// <param name="prospecting">Its prospecting, once known.</param>
    /// <param name="isOnline">Whether it is online.</param>
    /// <param name="select">Chooses it on the page.</param>
    public ProfitCharacterViewModel(CharacterKey key, string name, string detail, int? level, int? prospecting, bool isOnline, Action<ProfitCharacterViewModel> select)
    {
        Key = key;
        Name = name;
        Detail = detail;
        Level = level;
        Prospecting = prospecting;
        IsOnline = isOnline;
        _select = select;
    }

    [RelayCommand]
    private void Select()
    {
        _select(this);
    }
}
