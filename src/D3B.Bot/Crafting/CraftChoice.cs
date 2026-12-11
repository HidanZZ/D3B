namespace D3B.Bot.Crafting;

/// <summary>How an item of a recipe is had, the cheaper way the prices known allow (D625).</summary>
public enum CraftChoice
{
    /// <summary>Bought on the marketplace in whole lots.</summary>
    Buy,

    /// <summary>Crafted from its own recipe's ingredients.</summary>
    Craft,

    /// <summary>Neither: no price known, and no recipe whose ingredients are all priced.</summary>
    Missing,
}
