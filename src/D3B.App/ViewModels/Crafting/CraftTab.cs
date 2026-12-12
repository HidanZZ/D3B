namespace D3B.App.ViewModels.Crafting;

/// <summary>What the craft page shows: one item's craft, every craft the filters keep, ranked, every exo and overmage of the equipment, ranked, or what breaking each item brings (D625, D629, D632, D686).</summary>
internal enum CraftTab
{
    /// <summary>One item's recipe as a tree.</summary>
    Item,

    /// <summary>Every item with a recipe the filters keep, a row each.</summary>
    Batch,

    /// <summary>Every exo and overmage of the equipment the filters keep, a row each.</summary>
    Exo,

    /// <summary>Every item whose lines give runes, what breaking it brings against what it costs, a row each.</summary>
    Brisage,
}
