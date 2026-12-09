namespace D3B.Bot.Smithmagic;

/// <summary>Why a rune is chosen: to bring a line back, to raise it toward its floor, to spend the pool, or for an exo (D615).</summary>
public enum StrategyPhase
{
    /// <summary>A line is brought back, an overmage paid for.</summary>
    Recovery,

    /// <summary>A line is raised toward its floor.</summary>
    Progressive,

    /// <summary>The magic pool left is spent toward the lines' maxima.</summary>
    Precision,

    /// <summary>An exo is tried.</summary>
    Exo,
}
