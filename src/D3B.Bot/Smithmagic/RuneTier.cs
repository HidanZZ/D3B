namespace D3B.Bot.Smithmagic;

/// <summary>Which of its family's runes a rune is, by its bonus: the smallest the normal one, then Pa, then Ra (D590).</summary>
public enum RuneTier
{
    /// <summary>The family's smallest bonus.</summary>
    Normal,

    /// <summary>The family's second bonus.</summary>
    Pa,

    /// <summary>The family's third bonus.</summary>
    Ra,
}
