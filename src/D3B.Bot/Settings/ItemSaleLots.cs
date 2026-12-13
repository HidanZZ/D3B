namespace D3B.Bot.Settings;

/// <summary>The lots an item is sold by on the marketplace, as a seller's profile chooses them (D687).</summary>
[Flags]
public enum ItemSaleLots
{
    /// <summary>None.</summary>
    None = 0,

    /// <summary>Lots of 1.</summary>
    One = 1,

    /// <summary>Lots of 10.</summary>
    Ten = 2,

    /// <summary>Lots of 100.</summary>
    Hundred = 4,
}
