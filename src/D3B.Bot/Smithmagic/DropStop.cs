namespace D3B.Bot.Smithmagic;

/// <summary>Which line going down stops a standard run, each value its characteristic's id in the client's table, as <see cref="ExoTarget"/>'s (D590).</summary>
public enum DropStop
{
    /// <summary>No line stops it.</summary>
    Never = 0,

    /// <summary>Action points.</summary>
    ActionPoints = 1,

    /// <summary>Movement points.</summary>
    MovementPoints = 23,

    /// <summary>Range.</summary>
    Range = 19,
}
