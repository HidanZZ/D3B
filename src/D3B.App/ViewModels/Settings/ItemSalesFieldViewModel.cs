using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using D3B.Bot.Settings;

namespace D3B.App.ViewModels.Settings;

/// <summary>The items a seller keeps on sale, each once, a row each with its floor price, its lots and its stock, added from a box that searches the items by name (D687).</summary>
internal sealed partial class ItemSalesFieldViewModel : SettingFieldViewModel
{
    private IReadOnlyList<OptionViewModel> _options;

    /// <summary>Gets the items, in order.</summary>
    public ObservableCollection<ItemSaleRowViewModel> Rows { get; } = [];

    /// <summary>Gets whether no item is chosen.</summary>
    [ObservableProperty]
    public partial bool IsEmpty { get; private set; } = true;

    /// <summary>Gets the items offered and not chosen yet.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OptionViewModel> Available { get; private set; } = [];

    /// <summary>Gets or sets the item to add: chosen, it is added at the end with no floor yet, and the box empties again.</summary>
    [ObservableProperty]
    public partial OptionViewModel? ToAdd { get; set; }

    /// <summary>Gets or sets what is typed in the box.</summary>
    [ObservableProperty]
    public partial string? Search { get; set; }

    /// <summary>Gets whether the host has the game's items to offer.</summary>
    public bool HasGame => Editor.Game is not null;

    /// <inheritdoc/>
    public override bool IsWide => true;

    /// <summary>Initializes a new instance of the <see cref="ItemSalesFieldViewModel"/> class.</summary>
    /// <param name="definition">The setting.</param>
    /// <param name="editor">The editor it belongs to.</param>
    public ItemSalesFieldViewModel(SettingDefinition definition, SettingsEditor editor)
        : base(definition, editor)
    {
        _options = editor.OptionsOf(definition, null);
        ReadRows();
    }

    /// <inheritdoc/>
    public override void Relabel()
    {
        base.Relabel();
        _options = Editor.OptionsOf(Definition, null);
        ReadRows();
    }

    /// <summary>Writes a row as its owner changed it.</summary>
    /// <param name="index">Its place.</param>
    /// <param name="sale">The item as the row now says.</param>
    internal void Change(int index, ItemSale sale)
    {
        var sales = Sales();

        if (index < 0 || index >= sales.Count)
            return;

        sales[index] = sale;
        Write(sales.Cast<object>().ToList());
    }

    /// <summary>Removes a row.</summary>
    /// <param name="index">Its place.</param>
    internal void Remove(int index)
    {
        var sales = Sales();

        if (index < 0 || index >= sales.Count)
            return;

        sales.RemoveAt(index);
        Write(sales.Cast<object>().ToList());
        ReadRows();
    }

    private List<ItemSale> Sales()
    {
        return [.. Definition.GetValues(Draft).Cast<ItemSale>()];
    }

    private OptionViewModel OptionOf(int itemId)
    {
        return _options.FirstOrDefault(option => (int)option.Value == itemId) ?? Editor.OptionOf(Definition, itemId);
    }

    private void ReadRows()
    {
        var sales = Sales();
        var chosen = sales.Select(sale => sale.ItemId).ToHashSet();

        Rows.Clear();

        for (var index = 0; index < sales.Count; index++)
            Rows.Add(new ItemSaleRowViewModel(this, OptionOf(sales[index].ItemId), index, sales[index]));

        IsEmpty = Rows.Count == 0;
        Available = [.. _options.Where(option => !chosen.Contains((int)option.Value))];
    }

    partial void OnToAddChanged(OptionViewModel? value)
    {
        if (value is null)
            return;

        // No floor yet: the profile does not hold until the owner names one, never selling for less than meant.
        Write(Sales().Append(new ItemSale((int)value.Value, 0, ItemSaleLots.One | ItemSaleLots.Ten | ItemSaleLots.Hundred, false, ItemSale.DefaultMostLots)).Cast<object>().ToList());
        ReadRows();
        Quiet(() =>
        {
            ToAdd = null;
            Search = "";
        });
    }
}
