namespace D3B.App.ViewModels.Characters;

/// <summary>A target a smithmagic setup's preset gives every line at once (D618).</summary>
internal enum LinePreset
{
    /// <summary>The line's natural maximum.</summary>
    Max,

    /// <summary>The middle of its natural range, the earlier tool's default.</summary>
    Mid,

    /// <summary>Its value in the workshop now, so that the run keeps it.</summary>
    Keep,

    /// <summary>Its natural minimum.</summary>
    Min,
}
