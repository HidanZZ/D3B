namespace D3B.Bot.Selling;

/// <summary>What a seller does of its leading lot of an item and a size, at a check (D687).</summary>
public enum SellerMoveKind
{
    /// <summary>No lot of the size is on sale.</summary>
    None,

    /// <summary>The lot is the cheapest, or ties: left as it is.</summary>
    Leads,

    /// <summary>Repriced at 1 kama under the cheapest competitor.</summary>
    Reprice,

    /// <summary>A competitor sells at the floor or under: the lot is left, waiting for the market to come back above it.</summary>
    AtFloor,

    /// <summary>The change's tax costs more than the lot would bring above the floor: the lot is left.</summary>
    TaxOverGain,
}
