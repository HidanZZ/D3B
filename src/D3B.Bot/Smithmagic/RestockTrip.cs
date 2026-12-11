using D3B.Bot.Characters;
using D3B.Bot.Market;
using D3B.Bot.Runtime;
using D3B.Data;

namespace D3B.Bot.Smithmagic;

/// <summary>A restock's trip: out of the workshop, to the nearest runes' marketplace, a lot of each rune out or low bought, back once, the item in again (D621, D622, D623, D640, D644).</summary>
/// <remarks>
/// <para>
/// The trip is one <see cref="MarketTrip"/>, which remembers the workshop, does not leave when it could not come back or reach
/// a marketplace, and comes back once to the same workshop with the same item. Which runes it buys is settled before it
/// leaves: the one the run lacks, then each other usable rune the bags hold none of, or less than its restock's share of its
/// lot (<see cref="RestockSetup.IsLow"/>, D644): the setup's, then those of the other objects of the queue whose restock is on
/// (D643), each read by its own restock. At the marketplace each is bought once, one lot of its own size
/// (<see cref="RestockSetup.LotOf"/>), never split into smaller lots nor bought twice, and only at the price listed just
/// before (<see cref="MarketBuying"/>), within the rune's cap and what the run's spending limit and kamas budget leave. An automatic cap reads the price known before the trip; a rune of no price ever known is listed first,
/// and capped by the price of its lot just listed. A rune refused, too dear or unpriced, is left for the next; the spending
/// limit, the budget, the purse or the pods stop the purchases. Only the runes bought are listed, each just before its
/// purchase (D640); the prices too old before an item's first rune, when given, are read after them, before the one way
/// back (D623). The marketplace closing, or a journey or the workshop failing, ends the
/// trip where it stands.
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

    /// <summary>Gets the runes a trip may buy, each with the restock it is bought by: the setup's usable runes, then those of the other setups given whose restock is on, each once (D644).</summary>
    /// <param name="setup">The run's setup.</param>
    /// <param name="ranges">Its item's natural lines.</param>
    /// <param name="others">The setups of the queue's other objects not done (D643), none out of a queue.</param>
    /// <param name="tables">The pack's tables, which give the other items' lines.</param>
    /// <param name="catalog">The ordinary runes.</param>
    /// <returns>The runes, in that order.</returns>
    public static IReadOnlyList<(int Rune, RestockSetup Restock)> RunesOf(SmithmagicSetup setup, IReadOnlyList<NaturalRange> ranges, IEnumerable<SmithmagicSetup> others, GameTables tables, IReadOnlyList<RuneDefinition> catalog)
    {
        var runes = new List<(int Rune, RestockSetup Restock)>();
        var seen = new HashSet<int>();

        void Add(SmithmagicSetup from, IEnumerable<int> usable)
        {
            foreach (var rune in usable)
            {
                if (seen.Add(rune))
                    runes.Add((rune, from.Restock));
            }
        }

        Add(setup, setup.RunesOf(ranges, catalog));

        foreach (var other in others)
        {
            if (!other.Restock.Enabled || SmithmagicTables.RangesOf(tables, other.ItemId) is not { Count: > 0 } lines)
                continue;

            try
            {
                Add(other, other.RunesOf(lines, catalog));
            }
            catch (ArgumentException)
            {
                // Lines the pack no longer agrees with pause that object's own run; its runes wait for it.
            }
        }

        return runes;
    }

    /// <summary>Gets the runes a trip buys: the one lacking first, then each other the bags hold none of, or too few by its restock (<see cref="RestockSetup.IsLow"/>, D644).</summary>
    /// <param name="state">The character now.</param>
    /// <param name="missing">The rune the run lacks.</param>
    /// <param name="runes">The runes the trip may buy, each with its restock (<see cref="RunesOf"/>).</param>
    /// <returns>The runes, each once.</returns>
    public static IReadOnlyList<int> Buying(CharacterState state, int missing, IReadOnlyList<(int Rune, RestockSetup Restock)> runes)
    {
        return [missing, .. runes.Where(rune => rune.Rune != missing && rune.Restock.IsLow(rune.Rune, Held(state, rune.Rune))).Select(rune => rune.Rune)];
    }

    /// <summary>Makes the trip.</summary>
    /// <param name="missing">The rune the run lacks, bought first.</param>
    /// <param name="runes">The runes the trip may buy, each with its restock (<see cref="RunesOf"/>), each bought when it is low as the trip starts.</param>
    /// <param name="prices">The runes whose prices are read once the purchases are over, those listed by them aside: the prices too old before an item's first rune (D623), or none (D640).</param>
    /// <param name="cancellationToken">The run's token.</param>
    /// <returns>Why the trip ended the run, if it did, and whether it ended away from the workshop.</returns>
    public async Task<RestockResult> RunAsync(int missing, IReadOnlyList<(int Rune, RestockSetup Restock)> runes, IReadOnlyCollection<int> prices, CancellationToken cancellationToken)
    {
        if (_context.State is not { Workshop.Item: not null } state)
            return new RestockResult(RestockEnd.NoWorkshop, missing, false);

        // A rune lacking with no cap set by hand is not worth the trip; an automatic cap may read the price listed there.
        if (_setup.Restock.Price is RestockPrice.Fixed && _setup.Restock.MaxUnitPrice(missing, null) is null)
            return new RestockResult(RestockEnd.NoPrice, missing, false);

        var buying = Buying(state, missing, runes);
        var restocks = runes.Where(rune => rune.Rune != missing).ToDictionary(rune => rune.Rune, rune => rune.Restock);
        RestockEnd? stop = null;
        RestockEnd? refused = null;

        async Task<IReadOnlySet<int>?> BuyAsync(CancellationToken token)
        {
            var listed = new HashSet<int>();

            (stop, refused) = await BuyAllAsync(missing, buying, restocks, listed, token).ConfigureAwait(false);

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
    private async Task<(RestockEnd? Stop, RestockEnd? Refused)> BuyAllAsync(int missing, IReadOnlyList<int> runes, Dictionary<int, RestockSetup> restocks, HashSet<int> listed, CancellationToken cancellationToken)
    {
        RestockEnd? refused = null;

        for (var index = 0; index < runes.Count; index++)
        {
            var rune = runes[index];
            var restock = restocks.GetValueOrDefault(rune, _setup.Restock);

            _show(new MarketTripStep(MarketTripPhase.Buying, true, rune, index + 1, runes.Count, restock.LotOf(rune)));

            if (index > 0)
                await Task.Delay(_context.Delays.BetweenSteps, _context.Time, cancellationToken).ConfigureAwait(false);

            var (stop, end) = await BuyRuneAsync(rune, restock, listed, cancellationToken).ConfigureAwait(false);

            if (rune == missing)
                refused = end;

            if (stop is not null)
                return (stop, refused);
        }

        return (null, refused);
    }

    // Buys one lot of a rune, of its own size and within its own cap: what stopped every purchase, if anything did, and why it
    // was not bought. The run's spending limit and budget bound every purchase, whichever setup the rune is bought by.
    private async Task<(RestockEnd? Stop, RestockEnd? End)> BuyRuneAsync(int rune, RestockSetup restock, HashSet<int> listed, CancellationToken cancellationToken)
    {
        var context = _context;
        var size = restock.LotOf(rune);
        var cap = restock.MaxUnitPrice(rune, _known.TryGetValue(rune, out var known) ? known : null);

        // No price ever known: the automatic cap reads the price of its lot listed now.
        if (cap is null && restock.Price is RestockPrice.Auto)
        {
            if (await context.ListAsync(rune, cancellationToken).ConfigureAwait(false) is not { } lots)
                return (RestockEnd.Closed, RestockEnd.Closed);

            listed.Add(rune);

            if (lots.FirstOrDefault(lot => lot.Size == size) is not { } listing)
                return (null, RestockEnd.NoOffer);

            cap = restock.MaxUnitPrice(rune, listing.UnitPrice);
            await Task.Delay(context.Delays.BetweenSteps, context.Time, cancellationToken).ConfigureAwait(false);
        }

        if (cap is not { } most)
            return (null, RestockEnd.NoPrice);

        var session = _session();
        var leftToSpend = _setup.Restock.SpendLimit - session.KamasBought;
        var leftInBudget = _setup.MaxKamas is { } kamas ? kamas - session.KamasSpent - session.KamasBought : long.MaxValue;
        var limit = Math.Min(leftToSpend, leftInBudget);
        var limitEnd = leftInBudget < leftToSpend ? RestockEnd.KamasBudget : RestockEnd.SpendLimit;

        if (limit <= 0)
            return (limitEnd, limitEnd);

        var weight = _tables.Items.TryGetItem(rune, out var item) ? item.Weight : 0;
        var purchase = await context.BuyAsync(rune, size, most, limit, weight, cancellationToken).ConfigureAwait(false);

        // Listed to be bought, its price recorded: it is not asked again with the setup's others.
        if (purchase.Outcome is not (PurchaseOutcome.NotOpen or PurchaseOutcome.Closed or PurchaseOutcome.NoAnswer))
            listed.Add(rune);

        switch (purchase.Outcome)
        {
            case PurchaseOutcome.Bought:
                _bought(new SmithmagicPurchase(rune, purchase.Quantity, purchase.Paid, context.Time.GetUtcNow()));
                return (null, null);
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
}
