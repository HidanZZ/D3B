namespace D3B.App.ViewModels.Farming;

/// <summary>What the farming page shows: the monsters ranked, the resources, or the fights set against the forecast (D625).</summary>
internal enum FarmingTab
{
    /// <summary>The monsters, ranked.</summary>
    Monsters,

    /// <summary>The resources, each with the monster that drops it the most.</summary>
    Resources,

    /// <summary>The monsters the character fought, their drops observed against predicted.</summary>
    Calibration,
}
