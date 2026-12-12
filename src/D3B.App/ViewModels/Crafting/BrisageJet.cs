namespace D3B.App.ViewModels.Crafting;

/// <summary>Which roll of its range each line of an item is read with, unless the player typed one (D686).</summary>
internal enum BrisageJet
{
    /// <summary>The middle, rounded half up, as the earlier tool read it.</summary>
    Middle,

    /// <summary>The least.</summary>
    Low,

    /// <summary>The most.</summary>
    High,
}
