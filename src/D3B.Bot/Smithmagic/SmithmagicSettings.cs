using D3B.Bot.Settings;

namespace D3B.Bot.Smithmagic;

/// <summary>The smithmagic activity's settings: the item, its lines, and what the run does (D590).</summary>
public sealed class SmithmagicSettings
{
    /// <summary>Gets or sets the item forged, by its id in the client's table: the run stops at once when the workshop holds another.</summary>
    public int? Item { get; set; }

    /// <summary>Gets or sets what the run does of each of the item's lines; a line left out is raised to the middle of its range, with neither Pa nor Ra, at priority A.</summary>
    public IReadOnlyList<RuneLine> Lines { get; set; } = [];

    /// <summary>Gets or sets what the run does.</summary>
    public SmithmagicRun Run { get; set; }

    /// <summary>Gets or sets the characteristic an exo run adds.</summary>
    public ExoTarget Exo { get; set; } = ExoTarget.ActionPoints;

    /// <summary>Gets or sets which line going down stops a standard run.</summary>
    public DropStop StopOnDrop { get; set; }
}
