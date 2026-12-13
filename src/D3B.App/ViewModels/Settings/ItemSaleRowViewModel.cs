using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.Bot.Settings;

namespace D3B.App.ViewModels.Settings;

/// <summary>An item a seller keeps on sale, as a row of its list: its floor price, its lots, whether new stock is put on sale and how many lots at most (D687).</summary>
internal sealed partial class ItemSaleRowViewModel : ObservableObject
{
    private readonly ItemSalesFieldViewModel _field;
    private readonly bool _ready;

    /// <summary>Gets the most lots a row may name.</summary>
    public static decimal MostLotsLimit => ItemSale.MostLotsLimit;

    /// <summary>Gets the item.</summary>
    public OptionViewModel Option { get; }

    /// <summary>Gets its place, from 0.</summary>
    public int Index { get; }

    /// <summary>Gets or sets the least one of the item is sold at, in kamas; empty or 0 until named.</summary>
    [ObservableProperty]
    public partial decimal? Floor { get; set; }

    /// <summary>Gets or sets whether it is sold by lots of 1.</summary>
    [ObservableProperty]
    public partial bool One { get; set; }

    /// <summary>Gets or sets whether it is sold by lots of 10.</summary>
    [ObservableProperty]
    public partial bool Ten { get; set; }

    /// <summary>Gets or sets whether it is sold by lots of 100.</summary>
    [ObservableProperty]
    public partial bool Hundred { get; set; }

    /// <summary>Gets or sets whether new lots are put on sale from the bags and the bank.</summary>
    [ObservableProperty]
    public partial bool ListsStock { get; set; }

    /// <summary>Gets or sets the most lots of it on sale at once.</summary>
    [ObservableProperty]
    public partial decimal? MostLots { get; set; }

    /// <summary>Initializes a new instance of the <see cref="ItemSaleRowViewModel"/> class.</summary>
    /// <param name="field">The list it belongs to.</param>
    /// <param name="option">The item, named.</param>
    /// <param name="index">Its place.</param>
    /// <param name="sale">The item as the settings hold it.</param>
    public ItemSaleRowViewModel(ItemSalesFieldViewModel field, OptionViewModel option, int index, ItemSale sale)
    {
        ArgumentNullException.ThrowIfNull(sale);

        _field = field;
        Option = option;
        Index = index;
        Floor = sale.Floor > 0 ? sale.Floor : null;
        One = sale.Lots.HasFlag(ItemSaleLots.One);
        Ten = sale.Lots.HasFlag(ItemSaleLots.Ten);
        Hundred = sale.Lots.HasFlag(ItemSaleLots.Hundred);
        ListsStock = sale.ListsStock;
        MostLots = sale.MostLots;
        _ready = true;
    }

    [RelayCommand]
    private void Remove()
    {
        _field.Remove(Index);
    }

    private void Changed()
    {
        if (!_ready)
            return;

        var lots = (One ? ItemSaleLots.One : ItemSaleLots.None) | (Ten ? ItemSaleLots.Ten : ItemSaleLots.None) | (Hundred ? ItemSaleLots.Hundred : ItemSaleLots.None);
        var floor = Floor is { } kamas ? (long)Math.Round(Math.Clamp(kamas, 0, long.MaxValue)) : 0;
        var most = MostLots is { } count ? (int)Math.Round(Math.Clamp(count, 0, int.MaxValue)) : 0;

        _field.Change(Index, new ItemSale((int)Option.Value, floor, lots, ListsStock, most));
    }

    partial void OnFloorChanged(decimal? value)
    {
        Changed();
    }

    partial void OnOneChanged(bool value)
    {
        Changed();
    }

    partial void OnTenChanged(bool value)
    {
        Changed();
    }

    partial void OnHundredChanged(bool value)
    {
        Changed();
    }

    partial void OnListsStockChanged(bool value)
    {
        Changed();
    }

    partial void OnMostLotsChanged(decimal? value)
    {
        Changed();
    }
}
