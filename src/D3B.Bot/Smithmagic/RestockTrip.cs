using D3B.Bot.Characters;
using D3B.Bot.Market;
using D3B.Bot.Runtime;
using D3B.Data;

namespace D3B.Bot.Smithmagic;

/// <summary>A restock's trip: out of the workshop, to the nearest runes' marketplace, the runes bought and every price of the setup read, back, the item in again (D594, D595).</summary>
/// <remarks>
/// <para>
/// The trip is a <see cref="MarketTrip"/>, which remembers the workshop, does not leave when it could not come back or reach a
/// marketplace, and comes back to the same workshop with the same item. At the marketplace, each rune is listed once to
/// choose its lot (<see cref="RestockLots"/>), then each lot is listed again and bought only at that price
/// (<see cref="MarketBuying"/>), within the rune's cap and what the spending limit and the kamas budget leave. A rune
/// refused, too dear or unpriced, is left for the next; the spending limit, the budget, the purse or the pods stop the
/// purchases. Then the setup's other runes have their prices read, so that its costs stay fresh. The marketplace closing,
/// or a journey or the workshop failing, ends the trip where it stands.
/// </para>
/// </remarks>
internal sealed class RestockTrip
{
    private readonly BotContext _context;
    private readonly GameTables _tables;
    private readonly SmithmagicSetup _setup;
    private readonly IReadOnlyDictionary<int, long> _known;
    private readonly Action<MarketTripStep?> _show;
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
    public RestockTrip(BotContext context, GameTables tables, SmithmagicSetup setup, IReadOnlyDictionary<int, long> known, Action<MarketTripStep?> show, Action<SmithmagicPurchase> bought, Func<SmithmagicSession> session)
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
    /// <param name="prices">The setup's runes, whose prices are read once the purchases are over, those listed by them aside.</param>
    /// <param name="cancellationToken">The run's token.</param>
    /// <returns>Why the trip ended the run, if it did, and whether it ended away from the workshop.</returns>
    public async Task<RestockResult> RunAsync(int missing, IEnumerable<int> others, IReadOnlyCollection<int> prices, CancellationToken cancellationToken)
    {
        if (_context.State is not { Workshop.Item: not null })
            return new RestockResult(RestockEnd.NoWorkshop, missing, false);

        // A rune lacking that may not be bought is not worth the trip.
        if (_setup.Restock.MaxUnitPrice(missing, _known.TryGetValue(missing, out var known) ? known : null) is null)
            return new RestockResult(RestockEnd.NoPrice, missing, false);

        RestockEnd? stop = null;
        RestockEnd? refused = null;

        async Task<IReadOnlySet<int>?> BuyAsync(CancellationToken token)
        {
            var listed = new HashSet<int>();

            (stop, refused) = await BuyAllAsync(missing, others, listed, token).ConfigureAwait(false);

            return stop is RestockEnd.Closed ? null : listed;
        }

        var trip = new MarketTrip(_context, RuneMarketplaces.Maps(_tables), true, _show);
        var result = await trip.RunAsync(BuyAsync, prices, cancellationToken).ConfigureAwait(false);

        if (result.End is { } end)
            return new RestockResult(EndOf(end), missing, result.Away);

        // Back in the workshop: a stop of the purchases ends the run, so does the rune still lacking; else the run goes on.
        if (stop is { } stopped)
            return new RestockResult(stopped, missing, false);

        return Held(_context.State, missing) > 0 ? new RestockResult(null, null, false) : new RestockResult(refused ?? RestockEnd.NoOffer, missing, false);
    }

    private static int Held(CharacterState state, int itemId)
    {
        return state.Inventory.Values.Where(stack => stack.ItemId == itemId).Sum(stack => stack.Quantity);
    }

    private static RestockEnd EndOf(MarketTripEnd end)
    {
        return end switch
        {
            MarketTripEnd.NoWorkshop => RestockEnd.NoWorkshop,
            MarketTripEnd.NoMarketplace => RestockEnd.NoMarketplace,
            MarketTripEnd.NotLeft => RestockEnd.NotLeft,
            MarketTripEnd.Travel => RestockEnd.Travel,
            MarketTripEnd.NotOpened => RestockEnd.NotOpened,
            MarketTripEnd.NotBack => RestockEnd.NotBack,
            _ => RestockEnd.Closed,
        };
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

    // Buys each rune in turn, the one lacking first: what stopped every purchase, if anything did, and why the one lacking was not bought.
    private async Task<(RestockEnd? Stop, RestockEnd? Refused)> BuyAllAsync(int missing, IEnumerable<int> others, HashSet<int> listed, CancellationToken cancellationToken)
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

            var (stop, end) = await BuyRuneAsync(rune, restock.Quantity - held, listed, cancellationToken).ConfigureAwait(false);

            if (rune == missing)
                refused = end;

            if (stop is not null)
                return (stop, refused);
        }

        return (null, refused);
    }

    // Buys a rune up to the restock's quantity: what stopped every purchase, if anything did, and why it was not bought whole.
    private async Task<(RestockEnd? Stop, RestockEnd? End)> BuyRuneAsync(int rune, int needed, HashSet<int> listed, CancellationToken cancellationToken)
    {
        var context = _context;
        var restock = _setup.Restock;

        if (restock.MaxUnitPrice(rune, _known.TryGetValue(rune, out var known) ? known : null) is not { } cap)
            return (null, RestockEnd.NoPrice);

        _show(new MarketTripStep(MarketTripPhase.Buying, true, rune));

        if (await context.ListAsync(rune, cancellationToken).ConfigureAwait(false) is not { } lots)
            return (RestockEnd.Closed, RestockEnd.Closed);

        // Listed, its price recorded: it is not asked again with the setup's others.
        listed.Add(rune);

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

            _show(new MarketTripStep(MarketTripPhase.Buying, true, rune, lot, choice.Count));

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
}
