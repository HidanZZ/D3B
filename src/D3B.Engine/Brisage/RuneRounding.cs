namespace D3B.Engine.Brisage;

/// <summary>How a line's runes are counted before their price: as the fraction the formula gives, or rounded to whole runes.</summary>
public enum RuneRounding
{
    /// <summary>The fraction, an expectation over many breaks.</summary>
    Default,

    /// <summary>Rounded down.</summary>
    Floor,

    /// <summary>Rounded up.</summary>
    Ceil,
}
