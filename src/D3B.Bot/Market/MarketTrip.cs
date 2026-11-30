using System.Runtime.CompilerServices;
using D3B.Bot.Movement;
using D3B.Bot.Runtime;
using D3B.Bot.Smithmagic;

namespace D3B.Bot.Market;

/// <summary>A trip to marketplaces and back, within a behavior: the nearest runes' marketplace, purchases if the caller makes any, then the prices read (D594, D595); or the nearest of each kind of marketplace the items need, their prices read (D597).</summary>
/// <remarks>
/// <para>
/// Where it started is remembered first: the map, and from a workshop with an item in it, the element of the map offering
/// the skill it opened with and the item. A trip that could not come back, or reach a marketplace, does not leave. Leaving
/// the workshop gives the item back to the bags (measured on the captures of D590: the exchange's end, then the inventory
/// whole); the journey goes as the bank's does, zaaps allowed by the character's rules.
/// </para>
/// <para>
/// A trip of several stops goes each time to the nearest marketplace of a kind it has yet to visit, so that the stops come in
/// the order of the shortest next step, and visits every kind it can reach once. At each, the caller's purchases come
/// first, at the first stop only, then each price not listed by them is asked as <see cref="MarketRefresh"/> asks it, one
/// request at a time with the bot's delays, the items of a type the marketplace did not open with left out. Back on the map
/// it started from, the trip opens the workshop again and puts the same item in. A marketplace not opening or closing, or a
/// journey or the workshop failing, ends the trip where it stands, never a second try.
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
    /// <param name="marketplaces">The maps of the runes' marketplaces (<see cref="RuneMarketplaces.Maps"/>), which <see cref="RunAsync(Func{CancellationToken, Task{IReadOnlySet{int}?}}?, IReadOnlyCollection{int}, CancellationToken)"/> goes to.</param>
    /// <param name="buys">Whether the caller buys there, which the steps tell.</param>
    /// <param name="show">Tells where the trip stands, none once over.</param>
    public MarketTrip(BotContext context, IReadOnlySet<long> marketplaces, bool buys, Action<MarketTripStep?> show)
    {
        _context = context;
        _marketplaces = marketplaces;
        _buys = buys;
        _show = show;
    }

    /// <summary>Initializes a new instance of the <see cref="MarketTrip"/> class, for a trip of several stops that buys nothing (<see cref="RunAsync(IReadOnlyList{MarketStop}, CancellationToken)"/>).</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="show">Tells where the trip stands, none once over.</param>
    public MarketTrip(BotContext context, Action<MarketTripStep?> show)
        : this(context, new HashSet<long>(), false, show)
    {
    }

    /// <summary>Makes the trip to the nearest runes' marketplace.</summary>
    /// <param name="buy">The purchases, made first at the marketplace: the items they listed, or <see langword="null"/> when the marketplace closed on them.</param>
    /// <param name="prices">The items whose prices are read there, those the purchases listed aside.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>How it ended.</returns>
    public Task<MarketTripResult> RunAsync(Func<CancellationToken, Task<IReadOnlySet<int>?>>? buy, IReadOnlyCollection<int> prices, CancellationToken cancellationToken)
    {
        var runes = new MarketStop(MarketplaceKind.Runes, _marketplaces, RuneMarketplaces.RuneType, [.. prices], null);

        return RunAsync([runes], buy, cancellationToken);
    }

    /// <summary>Makes a trip of several stops, reading prices only.</summary>
    /// <param name="stops">The marketplaces to stop at, a kind each, in any order.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>How it ended.</returns>
    public Task<MarketTripResult> RunAsync(IReadOnlyList<MarketStop> stops, CancellationToken cancellationToken)
    {
        return RunAsync(stops, null, cancellationToken);
    }

    private async Task<MarketTripResult> RunAsync(IReadOnlyList<MarketStop> stops, Func<CancellationToken, Task<IReadOnlySet<int>?>>? buy, CancellationToken cancellationToken)
    {
        try
        {
            return await TripAsync(stops, buy, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _show(null);
        }
    }

    private async Task<MarketTripResult> TripAsync(IReadOnlyList<MarketStop> stops, Func<CancellationToken, Task<IReadOnlySet<int>?>>? buy, CancellationToken cancellationToken)
    {
        var context = _context;
        var state = context.State;
        var asked = stops.Sum(stop => stop.Items.Distinct().Count());
        Origin origin;

        if (state.Workshop is { Item: { } item } workshop)
        {
            if (state.MapId is not { } workshopMap || WorkshopEntry.ElementOf(context, workshop.SkillId) is not { } element)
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

        // The trip leaves only for marketplaces it can reach, the zaaps allowed as the bank's journey allows them.
        var remaining = stops.Where(stop => stop.Maps.Count > 0 && CanReach(stop.Maps)).ToList();

        if (remaining.Count is 0)
            return new MarketTripResult(MarketTripEnd.NoMarketplace, false, 0, asked);

        var fromWorkshop = origin.Workshop is not null;

        if (state.IsInDialog)
        {
            Show(MarketTripPhase.Leaving);

            if (!await context.LeaveAsync(cancellationToken).ConfigureAwait(false)
                || (origin.Workshop is { } left && !await context.WaitUntilAsync(now => now.Inventory.ContainsKey(left.ItemUid), context.Delays.Answer, cancellationToken).ConfigureAwait(false)))
                return new MarketTripResult(MarketTripEnd.NotLeft, fromWorkshop, 0, asked);
        }

        var recorded = new StrongBox<int>();

        while (remaining.Count > 0)
        {
            Show(MarketTripPhase.Travelling);

            var maps = remaining.SelectMany(stop => stop.Maps).ToHashSet();

            if (await context.TravelAsync(maps, null, true, cancellationToken).ConfigureAwait(false) is not TravelOutcome.Arrived)
                return new MarketTripResult(MarketTripEnd.Travel, true, recorded.Value, asked);

            var here = remaining.Where(stop => context.State.MapId is { } arrived && stop.Maps.Contains(arrived)).ToList();

            if (here.Count is 0)
                return new MarketTripResult(MarketTripEnd.Travel, true, recorded.Value, asked);

            foreach (var stop in here)
            {
                remaining.Remove(stop);

                if (await VisitAsync(stop, buy, recorded, cancellationToken).ConfigureAwait(false) is { } end)
                    return new MarketTripResult(end, true, recorded.Value, asked);

                buy = null;
            }
        }

        Show(MarketTripPhase.Returning);

        if (!await ComeBackAsync(origin, cancellationToken).ConfigureAwait(false))
            return new MarketTripResult(MarketTripEnd.NotBack, true, recorded.Value, asked);

        return new MarketTripResult(null, false, recorded.Value, asked);
    }

    private bool CanReach(IReadOnlySet<long> marketplaces)
    {
        var context = _context;
        var state = context.State;

        return state.MapId is { } mapId && state.Cell is { } cell && context.Maps.TryGet(mapId, out var map)
            && context.World.TryGetVertex(map, cell, out var vertex) && context.World.TryFind(vertex, marketplaces, WorldTravel.RulesOf(context), out _);
    }

    private void Show(MarketTripPhase phase, int? item = null, int done = 0, int total = 0)
    {
        _show(new MarketTripStep(phase, _buys, item, done, total));
    }

    // Opens the stop's marketplace, buys if asked, reads the prices and leaves it: why the trip ends there, if it does.
    private async Task<MarketTripEnd?> VisitAsync(MarketStop stop, Func<CancellationToken, Task<IReadOnlySet<int>?>>? buy, StrongBox<int> recorded, CancellationToken cancellationToken)
    {
        var context = _context;

        if (!Marketplaces.TryFind(context.State, stop.Kind, out var marketplace)
            || !await context.OpenMarketplaceAsync(marketplace, Marketplaces.SkillId, cancellationToken).ConfigureAwait(false)
            || context.State.Marketplace?.Sells(stop.SoldType) is not true)
            return MarketTripEnd.NotOpened;

        IReadOnlySet<int> listed = new HashSet<int>();

        if (buy is not null)
        {
            if (await buy(cancellationToken).ConfigureAwait(false) is not { } bought)
                return MarketTripEnd.Closed;

            listed = bought;
        }

        var open = context.State.Marketplace;
        var items = stop.Items.Distinct()
            .Where(item => !listed.Contains(item) && (stop.Types is null || (stop.Types.TryGetValue(item, out var type) && open?.Sells(type) is true)))
            .ToList();

        if (items.Count > 0)
        {
            await MarketRefresh.AskAsync(context, items, recorded, index => Show(MarketTripPhase.Reading, items[index], index, items.Count), cancellationToken).ConfigureAwait(false);

            if (context.State.Marketplace is not { IsBuying: true })
                return MarketTripEnd.Closed;
        }

        return await context.LeaveAsync(cancellationToken).ConfigureAwait(false) ? null : MarketTripEnd.Closed;
    }

    private async Task<bool> ComeBackAsync(Origin origin, CancellationToken cancellationToken)
    {
        var context = _context;

        if (context.State.MapId != origin.MapId && await context.TravelAsync(new HashSet<long> { origin.MapId }, null, true, cancellationToken).ConfigureAwait(false) is not TravelOutcome.Arrived)
            return false;

        if (origin.Workshop is not { } workshop)
            return true;

        return await WorkshopEntry.PutInAsync(context, workshop.ElementId, workshop.SkillId, workshop.ItemUid, cancellationToken).ConfigureAwait(false) is null;
    }

    // Where the trip started: the map, and the workshop it took the item out of, if it did.
    private sealed record Origin(long MapId, WorkshopPlace? Workshop);

    // The workshop's element and skill on the map, and the item to put in again.
    private sealed record WorkshopPlace(int ElementId, int SkillId, int ItemUid);
}
