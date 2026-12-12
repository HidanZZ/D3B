namespace D3B.Engine.Brisage;

/// <summary>Why a listed object's breaking could not be reckoned.</summary>
public enum OpportunityProblem
{
    /// <summary>An effect the table lacks.</summary>
    MissingEffectMetadata,

    /// <summary>An effect that changes no characteristic and is neither a hunting line nor a weapon's damage.</summary>
    UnmappedEffect,

    /// <summary>A line without a value.</summary>
    MissingValue,

    /// <summary>A characteristic no rune comes from.</summary>
    MissingRune,

    /// <summary>A rune without a price.</summary>
    MissingRunePrice,

    /// <summary>The item has no coefficient.</summary>
    MissingCoefficient,

    /// <summary>The object has no line that gives a rune.</summary>
    NoRuneEffects,
}
