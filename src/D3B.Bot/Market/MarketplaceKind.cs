namespace D3B.Bot.Market;

/// <summary>A kind of marketplace (« hôtel de vente »): each sells its own item types, and the client's hints draw each with its own picture (D622).</summary>
public enum MarketplaceKind
{
    /// <summary>The resources' marketplace.</summary>
    Resources,

    /// <summary>The equipment's marketplace, weapons included.</summary>
    Equipment,

    /// <summary>The consumables' marketplace.</summary>
    Consumables,

    /// <summary>The runes' marketplace.</summary>
    Runes,

    /// <summary>The creatures' marketplace: pets and mounts.</summary>
    Creatures,

    /// <summary>The souls' marketplace.</summary>
    Souls,

    /// <summary>The cosmetics' marketplace.</summary>
    Cosmetics,
}
