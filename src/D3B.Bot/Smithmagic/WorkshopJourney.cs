using D3B.Bot.Market;
using D3B.Bot.Movement;
using D3B.Bot.Runtime;
using D3B.Data;

namespace D3B.Bot.Smithmagic;

/// <summary>The walk of a run started from a saved setup to the nearest smithmagic workshop for its item, which it opens and puts the item in (D609).</summary>
/// <remarks>
/// The workshop is one offering the item's skill (<see cref="SmithmagicWorkshops.TryGetSkill"/>): the one the character
/// stands in, or one of its map, at once; else the nearest of the workshops' maps (<see cref="SmithmagicWorkshops.Maps"/>),
/// by the world graph, the zaaps allowed as the bank's journey allows them. A walk that could not reach one does not leave.
/// Any failure ends it where it stands, saying why, never a second try.
/// </remarks>
internal sealed class WorkshopJourney
{
    private readonly BotContext _context;
    private readonly GameTables _tables;
    private readonly Action<WorkshopPhase?> _show;

    /// <summary>Initializes a new instance of the <see cref="WorkshopJourney"/> class.</summary>
    /// <param name="context">The run's context.</param>
    /// <param name="tables">The pack's tables: the items' types, their skills and the workshops' hints.</param>
    /// <param name="show">Tells where the walk stands, none once over.</param>
    public WorkshopJourney(BotContext context, GameTables tables, Action<WorkshopPhase?> show)
    {
        _context = context;
        _tables = tables;
        _show = show;
    }

    /// <summary>Takes the item to the workshop and puts it in.</summary>
    /// <param name="start">The item.</param>
    /// <param name="cancellationToken">The run's token.</param>
    /// <returns><see langword="null"/> once the item is in the workshop, else why not, and whether the character left where it stood.</returns>
    public async Task<(WorkshopEnd? End, bool Away)> RunAsync(SmithmagicStart start, CancellationToken cancellationToken)
    {
        try
        {
            return await WalkAsync(start, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _show(null);
        }
    }

    private async Task<(WorkshopEnd? End, bool Away)> WalkAsync(SmithmagicStart start, CancellationToken cancellationToken)
    {
        var context = _context;

        if (SmithmagicWorkshops.TryGetSkill(_tables, start.ItemId, out var skill) is { } unknown)
            return (unknown, false);

        // In an empty workshop of the item's skill: the item goes in at once.
        if (context.State.Workshop is { Item: null } workshop && workshop.SkillId == skill && WorkshopEntry.ElementOf(context, skill) is { } here)
        {
            _show(WorkshopPhase.PuttingIn);

            return (await WorkshopEntry.PutInAsync(context, here, skill, start.ItemUid, cancellationToken).ConfigureAwait(false), false);
        }

        if (!context.State.Inventory.ContainsKey(start.ItemUid) && context.State.Workshop?.Item?.InstanceId != start.ItemUid)
            return (WorkshopEnd.NoItem, false);

        var maps = WorkshopEntry.ElementOf(context, skill) is null ? SmithmagicWorkshops.Maps(_tables, context.World.Graph, context.World.Atlas) : null;

        if (maps is not null && (maps.Count is 0 || !CanReach(maps)))
            return (WorkshopEnd.NoWorkshop, false);

        if (context.State.IsInDialog)
        {
            _show(WorkshopPhase.Travelling);

            // Out of another workshop, or with the item in a workshop of another skill: it comes back to the bags.
            if (!await context.LeaveAsync(cancellationToken).ConfigureAwait(false)
                || !await context.WaitUntilAsync(now => now.Inventory.ContainsKey(start.ItemUid), context.Delays.Answer, cancellationToken).ConfigureAwait(false))
                return (WorkshopEnd.NotLeft, false);
        }

        if (maps is not null)
        {
            _show(WorkshopPhase.Travelling);

            if (await context.TravelAsync(maps, null, true, cancellationToken).ConfigureAwait(false) is not TravelOutcome.Arrived)
                return (WorkshopEnd.Travel, true);
        }

        if (WorkshopEntry.ElementOf(context, skill) is not { } element)
            return (WorkshopEnd.NoElement, maps is not null);

        _show(WorkshopPhase.PuttingIn);

        return (await WorkshopEntry.PutInAsync(context, element, skill, start.ItemUid, cancellationToken).ConfigureAwait(false), maps is not null);
    }

    private bool CanReach(IReadOnlySet<long> maps)
    {
        var context = _context;
        var state = context.State;

        return state.MapId is { } mapId && state.Cell is { } cell && context.Maps.TryGet(mapId, out var map)
            && context.World.TryGetVertex(map, cell, out var vertex) && context.World.TryFind(vertex, maps, WorldTravel.RulesOf(context), out _);
    }
}
