namespace D3B.Bot.Settings;

/// <summary>What smithmagic does of one line of an item (D590): the value it raises it to, the runes it may use, and how much it matters.</summary>
/// <remarks>The value of a <see cref="SettingKind.RuneLines"/> setting is a list of them, a line each, in the item's order.</remarks>
public sealed record RuneLine
{
    /// <summary>Gets the characteristic the line gives, by its identifier in the client's table.</summary>
    public required int Characteristic { get; init; }

    /// <summary>Gets the value the line is raised to, at least 0 and at most its natural maximum.</summary>
    public int Floor { get; init; }

    /// <summary>Gets whether the line's Pa rune, its second, may be used.</summary>
    public bool AllowPa { get; init; }

    /// <summary>Gets whether the line's Ra rune, its third, may be used.</summary>
    public bool AllowRa { get; init; }

    /// <summary>Gets how much the line matters.</summary>
    public LinePriority Priority { get; init; }
}
