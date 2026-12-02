namespace D3B.App.ViewModels.Crafting;

/// <summary>What the craft page shows: one item's craft, or every craft the filters keep, ranked (D598, D602).</summary>
internal enum CraftTab
{
    /// <summary>One item's recipe as a tree.</summary>
    Item,

    /// <summary>Every item with a recipe the filters keep, a row each.</summary>
    Batch,
}
