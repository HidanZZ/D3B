using D3B.Bot.Characters;
using D3B.Bot.Interactives;
using D3B.Bot.Market;
using D3B.Bot.Movement;
using D3B.Bot.Runtime;
using D3B.Data;
using D3B.Engine.Maps;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Smithmagic;

/// <summary>A restock's trip: out of the workshop, to the nearest runes' marketplace, the runes bought, back, the item in again (D594).</summary>
/// <remarks>
/// <para>
/// The workshop is remembered first: its map, the element of the map offering the skill it opened with, and the item in it. A
/// trip that could not come back, or reach a marketplace, does not leave. Leaving the workshop gives the item back to the
/// bags (measured on the captures of D590: the exchange's end, then the inventory whole); the journey goes as the bank's
/// does, zaaps allowed by the character's rules.
/// </para>
/// <para>
/// Each rune is listed once to choose its lot (<see cref="RestockLots"/>), then each lot is listed again and bought only at
/// that price (<see cref="MarketBuying"/>), within the rune's cap and what the spending limit and the kamas budget leave. A
/// rune refused, too dear or unpriced, is left for the next; the spending limit, the budget, the purse or the pods stop the
/// purchases. The marketplace closing, or a journey or the workshop failing, ends the trip where it stands.
/// </para>
/// </remarks>
internal sealed class RestockTrip
{
    private readonly BotContext _context;
    private readonly GameTables _tables;
    private readonly SmithmagicSetup _setup;
    private readonly IReadOnlyDictionary<int, long> _known;
    private readonly Action<SmithmagicRestocking?> _show;
    private readonly Action<SmithmagicPurchase> _bought;
    private readonly Func<SmithmagicSession> _session;

    /// <summary>Initializes a new instance of the <see cref="RestockTrip"/> class.</summary>
    /// <param name="context">The run's context.</param>
    /// <param name="tables">The pack's tables: the runes' weights and the marketplaces' places.</param>
    /// <param name="setup">The item's setup, its restock and its kamas budget.</param>
    /// <param name="known">The runes' prices of one known before the trip, which an automatic cap reads, not those the trip lists.</param>
    /// <param name="show">Tells where the trip stands, none once over.</param>
    /// <param name="bought">Tells a lot bought.</param>
    /// <param name="session">Gives the run's session now, its kamas spent and bought.</param>
    public RestockTrip(BotContext context, GameTables tables, SmithmagicSetup setup, IReadOnlyDictionary<int, long> known, Action<SmithmagicRestocking?> show, Action<SmithmagicPurchase> bought, Func<SmithmagicSession> session)
    {
        _context = context;
        _tables = tables;
        _setup = setup;
        _known = known;
        _show = show;
        _bought = bought;
        _session = session;
    }

    /// <summary>Makes the trip.</summary>
    /// <param name="missing">The rune the run lacks, bought first.</param>
    /// <param name="others">The run's other runes, each bought when the bags hold fewer than the reorder point.</param>
    /// <param name="cancellationToken">The run's token.</param>
    /// <returns>Why the trip ended the run, if it did, and whether it ended away from the workshop.</returns>
    public async Task<RestockResult> RunAsync(int missing, IEnumerable<int> others, CancellationToken cancellationToken)
    {
        try
        {
            return await TripAsync(missing, others, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _show(null);
        }
    }

    private static int Held(CharacterState state, int itemId)
    {
        return state.Inventory.Values.Where(stack => stack.ItemId == itemId).Sum(stack => stack.Quantity);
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

    private static RestockEnd? EndOf(PurchaseOutcome outcome)
    {
        return outcome switch
        {
            PurchaseOutcome.Bought => null,
            PurchaseOutcome.NoOffer => RestockEnd.NoOffer,
            PurchaseOutcome.TooExpensive => RestockEnd.TooExpensive,
            PurchaseOutcome.NotEnoughKamas => RestockEnd.NotEnoughKamas,
            PurchaseOutcome.PodsFull => RestockEnd.PodsFull,
            PurchaseOutcome.Refused => RestockEnd.Refused,
            _ => RestockEnd.Closed,
        };
    }

    private async Task<RestockResult> TripAsync(int missing, IEnumerable<int> others, CancellationToken cancellationToken)
    {
        var context = _context;
        var state = context.State;

        if (state is not { Workshop: { Item: { } item } workshop, MapId: { } workshopMap } || WorkshopOf(context, state, workshop.SkillId) is not { } element)
            return new RestockResult(RestockEnd.NoWorkshop, missing, false);

        // A rune lacking that may not be bought is not worth the trip.
        if (_setup.Restock.MaxUnitPrice(missing, _known.TryGetValue(missing, out var known) ? known : null) is null)
            return new RestockResult(RestockEnd.NoPrice, missing, false);

        var marketplaces = RuneMarketplaces.Maps(_tables);

        // The trip leaves only for a marketplace it can reach, the zaaps allowed as the bank's journey allows them.
        if (marketplaces.Count is 0 || !CanReach(marketplaces))
            return new RestockResult(RestockEnd.NoMarketplace, missing, false);

        var uid = item.InstanceId;

        _show(new SmithmagicRestocking(RestockPhase.Leaving));

        if (!await context.LeaveAsync(cancellationToken).ConfigureAwait(false)
            || !await context.WaitUntilAsync(now => now.Inventory.ContainsKey(uid), context.Delays.Answer, cancellationToken).ConfigureAwait(false))
            return new RestockResult(RestockEnd.NotLeft, missing, true);

        _show(new SmithmagicRestocking(RestockPhase.Travelling));

        if (await context.TravelAsync(marketplaces, null, true, cancellationToken).ConfigureAwait(false) is not TravelOutcome.Arrived)
            return new RestockResult(RestockEnd.Travel, missing, true);

        if (!RuneMarketplaces.TryFind(context.State, out var marketplace)
            || !await context.OpenMarketplaceAsync(marketplace, RuneMarketplaces.SkillId, cancellationToken).ConfigureAwait(false)
            || context.State.Marketplace?.Sells(RuneMarketplaces.RuneType) is not true)
            return new RestockResult(RestockEnd.NotOpened, missing, true);

        var (stop, refused) = await BuyAsync(missing, others, cancellationToken).ConfigureAwait(false);

        if (stop is RestockEnd.Closed)
            return new RestockResult(RestockEnd.Closed, missing, true);

        if (!await context.LeaveAsync(cancellationToken).ConfigureAwait(false))
            return new RestockResult(RestockEnd.Closed, missing, true);

        _show(new SmithmagicRestocking(RestockPhase.Returning));

        if (!await ComeBackAsync(workshopMap, element, workshop.SkillId, uid, cancellationToken).ConfigureAwait(false))
            return new RestockResult(RestockEnd.NotBack, missing, true);

        // Back in the workshop: a stop of the purchases ends the run, so does the rune still lacking; else the run goes on.
        if (stop is { } stopped)
            return new RestockResult(stopped, missing, false);

        return Held(context.State, missing) > 0 ? new RestockResult(null, null, false) : new RestockResult(refused ?? RestockEnd.NoOffer, missing, false);
    }

    private bool CanReach(IReadOnlySet<long> maps)
    {
        var state = _context.State;

        return state.MapId is { } mapId && state.Cell is { } cell && _context.Maps.TryGet(mapId, out var map)
            && _context.World.TryGetVertex(map, cell, out var vertex) && _context.World.TryFind(vertex, maps, WorldTravel.RulesOf(_context), out _);
    }

    // Buys each rune in turn, the one lacking first: what stopped every purchase, if anything did, and why the one lacking was not bought.
    private async Task<(RestockEnd? Stop, RestockEnd? Refused)> BuyAsync(int missing, IEnumerable<int> others, CancellationToken cancellationToken)
    {
        var restock = _setup.Restock;
        RestockEnd? refused = null;
        var first = true;

        foreach (var rune in others.Prepend(missing).Distinct())
        {
            var held = Held(_context.State, rune);

            if (rune != missing && held >= restock.ReorderPoint)
                continue;

            if (!first)
                await Task.Delay(_context.Delays.BetweenSteps, _context.Time, cancellationToken).ConfigureAwait(false);

            first = false;

            var (stop, end) = await BuyRuneAsync(rune, restock.Quantity - held, cancellationToken).ConfigureAwait(false);

            if (rune == missing)
                refused = end;

            if (stop is not null)
                return (stop, refused);
        }

        return (null, refused);
    }

    // Buys a rune up to the restock's quantity: what stopped every purchase, if anything did, and why it was not bought whole.
    private async Task<(RestockEnd? Stop, RestockEnd? End)> BuyRuneAsync(int rune, int needed, CancellationToken cancellationToken)
    {
        var context = _context;
        var restock = _setup.Restock;

        if (restock.MaxUnitPrice(rune, _known.TryGetValue(rune, out var known) ? known : null) is not { } cap)
            return (null, RestockEnd.NoPrice);

        _show(new SmithmagicRestocking(RestockPhase.Buying, rune));

        if (await context.ListAsync(rune, cancellationToken).ConfigureAwait(false) is not { } lots)
            return (RestockEnd.Closed, RestockEnd.Closed);

        if (RestockLots.Choose(lots, needed, cap) is not { } choice)
            return (null, lots.Count is 0 ? RestockEnd.NoOffer : RestockEnd.TooExpensive);

        var weight = _tables.Items.TryGetItem(rune, out var item) ? item.Weight : 0;
        var target = Held(context.State, rune) + needed;

        for (var lot = 1; lot <= choice.Count && Held(context.State, rune) < target; lot++)
        {
            var session = _session();
            var leftToSpend = restock.SpendLimit - session.KamasBought;
            var leftInBudget = _setup.MaxKamas is { } most ? most - session.KamasSpent - session.KamasBought : long.MaxValue;
            var limit = Math.Min(leftToSpend, leftInBudget);
            var limitEnd = leftInBudget < leftToSpend ? RestockEnd.KamasBudget : RestockEnd.SpendLimit;

            if (limit <= 0)
                return (limitEnd, limitEnd);

            _show(new SmithmagicRestocking(RestockPhase.Buying, rune, lot, choice.Count));

            await Task.Delay(context.Delays.BetweenSteps, context.Time, cancellationToken).ConfigureAwait(false);

            var purchase = await context.BuyAsync(rune, choice.Lot.Size, cap, limit, weight, cancellationToken).ConfigureAwait(false);

            switch (purchase.Outcome)
            {
                case PurchaseOutcome.Bought:
                    _bought(new SmithmagicPurchase(rune, purchase.Quantity, purchase.Paid, context.Time.GetUtcNow()));
                    break;
                case PurchaseOutcome.OverBudget:
                    return (limitEnd, limitEnd);
                case PurchaseOutcome.NotEnoughKamas or PurchaseOutcome.PodsFull:
                    return (EndOf(purchase.Outcome), EndOf(purchase.Outcome));
                case PurchaseOutcome.NoOffer or PurchaseOutcome.TooExpensive or PurchaseOutcome.Refused:
                    return (null, EndOf(purchase.Outcome));
                default:
                    return (RestockEnd.Closed, RestockEnd.Closed);
            }
        }

        return (null, null);
    }

    private async Task<bool> ComeBackAsync(long mapId, int element, int skillId, int uid, CancellationToken cancellationToken)
    {
        var context = _context;

        if (context.State.MapId != mapId && await context.TravelAsync(new HashSet<long> { mapId }, null, true, cancellationToken).ConfigureAwait(false) is not TravelOutcome.Arrived)
            return false;

        var opened = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is WorkshopStartedEvent);

        if (await context.UseAsync(element, skillId, cancellationToken).ConfigureAwait(false) is not UseOutcome.Used
            || (context.State.Workshop is null && await opened.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) is null))
            return false;

        // The client shows the workshop before the item goes in, as the player puts it.
        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

        if (!context.State.Inventory.ContainsKey(uid))
            return false;

        await context.SendAsync(new ExchangeObjectMoveRequest { Uid = uid, Quantity = 1 }, cancellationToken).ConfigureAwait(false);

        return await context.WaitUntilAsync(now => now.Workshop?.Item?.InstanceId == uid, context.Delays.Answer, cancellationToken).ConfigureAwait(false);
    }
}
