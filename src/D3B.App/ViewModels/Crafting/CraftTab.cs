namespace D3B.App.ViewModels.Crafting;

/// <summary>What the craft page shows: one item's craft, every craft the filters keep, ranked, or every exo and overmage of the equipment, ranked (D625, D629, D632).</summary>
internal enum CraftTab
{
    /// <summary>One item's recipe as a tree.</summary>
    Item,

    /// <summary>Every item with a recipe the filters keep, a row each.</summary>
    Batch,

    /// <summary>Every exo and overmage of the equipment the filters keep, a row each.</summary>
    Exo,
}
