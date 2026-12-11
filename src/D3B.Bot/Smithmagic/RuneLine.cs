namespace D3B.Bot.Smithmagic;

/// <summary>What smithmagic does of one line of an item (D617): the value it raises it to, or none when the player ignores it.</summary>
/// <remarks>An item's setup holds a list of them, a line each, in the item's order (<see cref="SmithmagicSetup"/>).</remarks>
public sealed record RuneLine
{
    /// <summary>Gets the characteristic the line gives, by its identifier in the client's table.</summary>
    public required int Characteristic { get; init; }

    /// <summary>Gets the value the line is raised to, at least 0 and at most its natural maximum, or past it as far as the game lets the line go, an overmage (D653).</summary>
    public int Floor { get; init; }

    /// <summary>Gets whether the run leaves the line as it is: no rune is chosen to raise it, as the earlier tool's priority D.</summary>
    public bool Ignored { get; init; }
}
