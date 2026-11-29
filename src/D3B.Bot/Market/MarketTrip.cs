using System.Runtime.CompilerServices;
using D3B.Bot.Characters;
using D3B.Bot.Interactives;
using D3B.Bot.Movement;
using D3B.Bot.Runtime;
using D3B.Engine.Maps;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Market;

/// <summary>A trip to the nearest runes' marketplace and back, within a behavior: there, purchases if the caller makes any, then the prices read (D594, D595).</summary>
/// <remarks>
/// <para>
/// Where it started is remembered first: the map, and from a workshop with an item in it, the element of the map offering
/// the skill it opened with and the item. A trip that could not come back, or reach a marketplace, does not leave. Leaving
/// the workshop gives the item back to the bags (measured on the captures of D590: the exchange's end, then the inventory
/// whole); the journey goes as the bank's does, zaaps allowed by the character's rules.
/// </para>
/// <para>
/// At the marketplace, the caller's purchases come first, then each price not listed by them is asked as
/// <see cref="MarketRefresh"/> asks it, one request at a time with the bot's delays. Back on the map it started from, the
/// trip opens the workshop again and puts the same item in. The marketplace closing, or a journey or the workshop failing,
/// ends the trip where it stands, never a second try.
/// </para>
/// </remarks>
internal sealed class MarketTrip
{
    private readonly BotContext _context;
    private readonly IReadOnlySet<long> _marketplaces;
    private readonly bool _buys;
    private readonly Action<MarketTripStep?> _show;

    /// <summary>Initializes a new instance of the <see cref="MarketTrip"/> class.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="marketplaces">The maps of the runes' marketplaces (<see cref="RuneMarketplaces.Maps"/>).</param>
    /// <param name="buys">Whether the caller buys there, which the steps tell.</param>
    /// <param name="show">Tells where the trip stands, none once over.</param>
    public MarketTrip(BotContext context, IReadOnlySet<long> marketplaces, bool buys, Action<MarketTripStep?> show)
    {
        _context = context;
        _marketplaces = marketplaces;
        _buys = buys;
        _show = show;
    }

    /// <summary>Makes the trip.</summary>
    /// <param name="buy">The purchases, made first at the marketplace: the items they listed, or <see langword="null"/> when the marketplace closed on them.</param>
    /// <param name="prices">The items whose prices are read there, those the purchases listed aside.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>How it ended.</returns>
    public async Task<MarketTripResult> RunAsync(Func<CancellationToken, Task<IReadOnlySet<int>?>>? buy, IReadOnlyCollection<int> prices, CancellationToken cancellationToken)
    {
        try
        {
            return await TripAsync(buy, prices, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _show(null);
        }
    }

    // The element of the map offering the workshop's skill, the nearest to the character, which stands beside the one it used.
    private static int? WorkshopOf(BotContext context, CharacterState state, int skillId)
    {
        if (state.MapId is not { } mapId || !context.Maps.TryGet(mapId, out var map))
            return null;

        var cell = state.Cell ?? 0;
        var offering = state.Elements.Values
            .Where(element => element.TryGetEnabled(skillId, out _) && ElementUse.TryGetCell(map, element.ElementId, out _))
            .OrderBy(element => ElementUse.TryGetCell(map, element.ElementId, out var at) ? MapGeometry.Distance(cell, at) : int.MaxValue)
            .FirstOrDefault();

        return offering?.ElementId;
    }

    private async Task<MarketTripResult> TripAsync(Func<CancellationToken, Task<IReadOnlySet<int>?>>? buy, IReadOnlyCollection<int> prices, CancellationToken cancellationToken)
    {
        var context = _context;
        var state = context.State;
        var asked = prices.Count;
        Origin origin;

        if (state.Workshop is { Item: { } item } workshop)
        {
            if (state.MapId is not { } workshopMap || WorkshopOf(context, state, workshop.SkillId) is not { } element)
                return new MarketTripResult(MarketTripEnd.NoWorkshop, false, 0, asked);

            origin = new Origin(workshopMap, new WorkshopPlace(element, workshop.SkillId, item.InstanceId));
        }
        else if (state.MapId is { } mapId)
        {
            origin = new Origin(mapId, null);
        }
        else
        {
            return new MarketTripResult(MarketTripEnd.NoMarketplace, false, 0, asked);
        }

        // The trip leaves only for a marketplace it can reach, the zaaps allowed as the bank's journey allows them.
        if (_marketplaces.Count is 0 || !CanReach())
            return new MarketTripResult(MarketTripEnd.NoMarketplace, false, 0, asked);

        var fromWorkshop = origin.Workshop is not null;

        if (state.IsInDialog)
        {
            Show(MarketTripPhase.Leaving);

            if (!await context.LeaveAsync(cancellationToken).ConfigureAwait(false)
                || (origin.Workshop is { } left && !await context.WaitUntilAsync(now => now.Inventory.ContainsKey(left.ItemUid), context.Delays.Answer, cancellationToken).ConfigureAwait(false)))
                return new MarketTripResult(MarketTripEnd.NotLeft, fromWorkshop, 0, asked);
        }

        Show(MarketTripPhase.Travelling);

        if (await context.TravelAsync(_marketplaces, null, true, cancellationToken).ConfigureAwait(false) is not TravelOutcome.Arrived)
            return new MarketTripResult(MarketTripEnd.Travel, true, 0, asked);

        if (!RuneMarketplaces.TryFind(context.State, out var marketplace)
            || !await context.OpenMarketplaceAsync(marketplace, RuneMarketplaces.SkillId, cancellationToken).ConfigureAwait(false)
            || context.State.Marketplace?.Sells(RuneMarketplaces.RuneType) is not true)
            return new MarketTripResult(MarketTripEnd.NotOpened, true, 0, asked);

        IReadOnlySet<int> listed = new HashSet<int>();

        if (buy is not null)
        {
            if (await buy(cancellationToken).ConfigureAwait(false) is not { } bought)
                return new MarketTripResult(MarketTripEnd.Closed, true, 0, asked);

            listed = bought;
        }

        return await ReadAndComeBackAsync(origin, prices, listed, cancellationToken).ConfigureAwait(false);
    }

    private bool CanReach()
    {
        var context = _context;
        var state = context.State;

        return state.MapId is { } mapId && state.Cell is { } cell && context.Maps.TryGet(mapId, out var map)
            && context.World.TryGetVertex(map, cell, out var vertex) && context.World.TryFind(vertex, _marketplaces, WorldTravel.RulesOf(context), out _);
    }

    private void Show(MarketTripPhase phase, int? item = null, int done = 0, int total = 0)
    {
        _show(new MarketTripStep(phase, _buys, item, done, total));
    }

    private async Task<MarketTripResult> ReadAndComeBackAsync(Origin origin, IReadOnlyCollection<int> prices, IReadOnlySet<int> listed, CancellationToken cancellationToken)
    {
        var context = _context;
        var items = prices.Distinct().Where(item => !listed.Contains(item)).ToList();
        var recorded = new StrongBox<int>();

        if (items.Count > 0)
        {
            await MarketRefresh.AskAsync(context, items, recorded, index => Show(MarketTripPhase.Reading, items[index], index, items.Count), cancellationToken).ConfigureAwait(false);

            if (context.State.Marketplace is not { IsBuying: true })
                return new MarketTripResult(MarketTripEnd.Closed, true, recorded.Value, prices.Count);
        }

        if (!await context.LeaveAsync(cancellationToken).ConfigureAwait(false))
            return new MarketTripResult(MarketTripEnd.Closed, true, recorded.Value, prices.Count);

        Show(MarketTripPhase.Returning);

        if (!await ComeBackAsync(origin, cancellationToken).ConfigureAwait(false))
            return new MarketTripResult(MarketTripEnd.NotBack, true, recorded.Value, prices.Count);

        return new MarketTripResult(null, false, recorded.Value, prices.Count);
    }

    private async Task<bool> ComeBackAsync(Origin origin, CancellationToken cancellationToken)
    {
        var context = _context;

        if (context.State.MapId != origin.MapId && await context.TravelAsync(new HashSet<long> { origin.MapId }, null, true, cancellationToken).ConfigureAwait(false) is not TravelOutcome.Arrived)
            return false;

        if (origin.Workshop is not { } workshop)
            return true;

        var opened = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is WorkshopStartedEvent);

        if (await context.UseAsync(workshop.ElementId, workshop.SkillId, cancellationToken).ConfigureAwait(false) is not UseOutcome.Used
            || (context.State.Workshop is null && await opened.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) is null))
            return false;

        // The client shows the workshop before the item goes in, as the player puts it.
        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

        if (!context.State.Inventory.ContainsKey(workshop.ItemUid))
            return false;

        await context.SendAsync(new ExchangeObjectMoveRequest { Uid = workshop.ItemUid, Quantity = 1 }, cancellationToken).ConfigureAwait(false);

        return await context.WaitUntilAsync(now => now.Workshop?.Item?.InstanceId == workshop.ItemUid, context.Delays.Answer, cancellationToken).ConfigureAwait(false);
    }

    // Where the trip started: the map, and the workshop it took the item out of, if it did.
    private sealed record Origin(long MapId, WorkshopPlace? Workshop);

    // The workshop's element and skill on the map, and the item to put in again.
    private sealed record WorkshopPlace(int ElementId, int SkillId, int ItemUid);
}
