using D3B.Bot.Characters;
using D3B.Bot.Interactives;
using D3B.Bot.Runtime;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Market;

/// <summary>Buying on a marketplace: opening one, listing an item's lots, buying a lot only at the price just listed and within its caps, and leaving it (D619).</summary>
/// <remarks>
/// <para>
/// Measured on the owner's capture of 2026-11-29, client 3.7.14.18: the client follows the item clicked
/// (<see cref="MarketItemPricesRequest"/>), which the server lists 60 ms later, then buys a lot of the offer listed
/// (<see cref="MarketBuyRequest"/>: the lot's size, the offer, the lot's price), which the server answers in one millisecond
/// with the offer as it now is, the kamas left, the stack bought, the weight and a text, then the purchase's result
/// (<see cref="MarketBuyResultEvent"/>). The client stops following an item as it shows another.
/// </para>
/// <para>
/// A purchase never goes blind: the item is listed again just before, and the lot bought only when its price there is within
/// the price of one allowed and the kamas the caller may still spend. One request at a time: the time between two steps
/// passes between the listing and the purchase (<see cref="BotDelays.BetweenSteps"/>), and each answer is waited for at most
/// <see cref="BotDelays.Answer"/>. The item is no longer followed once done, so that the next listing is the server's
/// answer to its own request, as when the client moves from one item to the next.
/// </para>
/// </remarks>
public static class MarketBuying
{
    /// <summary>Buys one lot of an item from the marketplace the character has open, at the price listed just before, as the bot's behavior.</summary>
    /// <param name="bot">The bot.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="lotSize">The lot's size, one the marketplace sells by.</param>
    /// <param name="maxUnitPrice">The most one of the item may cost: the lot is bought only if its price is at most this times its size.</param>
    /// <param name="cancellationToken">Stops the purchase; a request sent is still answered.</param>
    /// <returns>What the purchase did.</returns>
    /// <exception cref="InvalidOperationException">The bot cannot act now: see <see cref="BotActor.RunAsync"/>.</exception>
    /// <exception cref="BotInterruptedException">The player acted, the game connection closed, or the host is stopping.</exception>
    public static Task<MarketPurchase> BuyAsync(this BotActor bot, int itemId, int lotSize, long maxUnitPrice, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bot);

        return bot.RunAsync((context, token) => context.BuyAsync(itemId, lotSize, maxUnitPrice, null, 0, token), cancellationToken);
    }

    /// <summary>Lists an item's lots in the open marketplace, as the player clicking it does, then stops following it.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>The cheapest offer of each lot sold, smallest lot first, none when nobody sells it; <see langword="null"/> when no marketplace is open to buy from, it closed, or it did not answer.</returns>
    public static async Task<IReadOnlyList<MarketLot>?> ListAsync(this BotContext context, int itemId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        var lots = await FollowAsync(context, itemId, cancellationToken).ConfigureAwait(false);

        await UnfollowAsync(context, itemId, cancellationToken).ConfigureAwait(false);

        return lots;
    }

    /// <summary>Buys one lot of an item from the open marketplace, within a behavior: lists it again, and buys only within the caps.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="lotSize">The lot's size, one the marketplace sells by.</param>
    /// <param name="maxUnitPrice">The most one of the item may cost: the lot is bought only if its price is at most this times its size.</param>
    /// <param name="mostKamas">The most the lot may cost, such as what a spending limit leaves, or <see langword="null"/> for no limit but the purse.</param>
    /// <param name="unitWeight">What one of the item weighs, in pods, to refuse a lot the character cannot carry; 0 when not known.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>What the purchase did: the lot bought, or why not.</returns>
    public static async Task<MarketPurchase> BuyAsync(this BotContext context, int itemId, int lotSize, long maxUnitPrice, long? mostKamas, int unitWeight, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        MarketPurchase Ended(PurchaseOutcome outcome, long price = 0)
        {
            return new MarketPurchase(outcome, itemId, lotSize, price, 0, 0);
        }

        if (context.State.Marketplace is not { IsBuying: true } marketplace)
            return Ended(PurchaseOutcome.NotOpen);

        if (!marketplace.LotSizes.Contains(lotSize))
            return Ended(PurchaseOutcome.NoOffer);

        // Never blind: the price bought at is the one the marketplace lists now.
        var lots = await FollowAsync(context, itemId, cancellationToken).ConfigureAwait(false);
        var outcome = lots?.FirstOrDefault(lot => lot.Size == lotSize) is not { } lot
            ? Ended(lots is null ? Lost(context) : PurchaseOutcome.NoOffer)
            : await BuyListedAsync(context, itemId, lot, maxUnitPrice, mostKamas, unitWeight, cancellationToken).ConfigureAwait(false);

        await UnfollowAsync(context, itemId, cancellationToken).ConfigureAwait(false);
        MarketLog.Purchase(context.Log, context.State.Key.CharacterId, itemId, lotSize, outcome.Price, outcome.Outcome);

        return outcome;
    }

    /// <summary>Opens a marketplace of the character's map to buy from: uses its element with a skill, then waits for the server to open it.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="elementId">The marketplace's element on the map.</param>
    /// <param name="skillId">The skill that opens it to buy.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>Whether the marketplace is open to buy from.</returns>
    public static async Task<bool> OpenMarketplaceAsync(this BotContext context, int elementId, int skillId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Measured: the use, of no duration, and the marketplace's opening come in the same millisecond.
        var opened = context.Expect((side, message, state) => side is RelayDirection.FromServer && message is MarketBuyerStartedEvent);

        if (await context.UseAsync(elementId, skillId, cancellationToken).ConfigureAwait(false) is not UseOutcome.Used)
            return false;

        if (context.State.Marketplace is not { IsBuying: true } && await opened.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) is null)
            return false;

        // The client shows the marketplace before anything is asked of it.
        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

        return context.State.Marketplace is { IsBuying: true };
    }

    /// <summary>Leaves the exchange or dialog the character is in, such as a marketplace or a workshop; a marketplace once the client's display time passed (D638).</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>Whether the character is in none once the server answered, or was in none.</returns>
    public static async Task<bool> LeaveAsync(this BotContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!context.State.IsInDialog)
            return true;

        // Measured on the owner's captures of 3 and 4 December 2026: left in the millisecond the server stopped following the
        // last item read, every marketplace stayed on the client's screen, the workshop opened over it, while the player's own
        // leave closed it. As D132's bank, the client is given its display time to draw the last answer before it is closed.
        if (context.State.Marketplace is not null)
            await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

        var left = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is ExchangeLeaveEvent or DialogLeaveEvent);

        await context.SendAsync(new DialogLeaveRequest(), cancellationToken).ConfigureAwait(false);

        return await left.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) is not null && !context.State.IsInDialog;
    }

    // The result names the offer in one of two fields, the other unset in 3.7's captures: which is not measured on 3.8.2.5 (D646).
    private static bool Answers(MarketBuyResultEvent result, MarketLot lot)
    {
        return result.Number1 == lot.Uid || result.Number3 == lot.Uid;
    }

    private static PurchaseOutcome Lost(BotContext context)
    {
        return context.State.Marketplace is { IsBuying: true } ? PurchaseOutcome.NoAnswer : PurchaseOutcome.Closed;
    }

    private static async Task<IReadOnlyList<MarketLot>?> FollowAsync(BotContext context, int itemId, CancellationToken cancellationToken)
    {
        if (context.State.Marketplace is not { IsBuying: true })
            return null;

        var listed = context.Expect((side, message, state) => side is RelayDirection.FromServer
            && (message is MarketItemPricesEvent prices && MarketPrices.Lists(prices, itemId) || state.Marketplace is not { IsBuying: true }));

        await context.SendAsync(new MarketItemPricesRequest { ItemId = itemId, Follow = true }, cancellationToken).ConfigureAwait(false);

        if (await listed.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) is not MarketItemPricesEvent answer
            || context.State.Marketplace is not { IsBuying: true } open)
            return null;

        return LotsOf(answer, open.LotSizes.IsDefaultOrEmpty ? MarketPrices.DefaultLotSizes : open.LotSizes);
    }

    private static async Task UnfollowAsync(BotContext context, int itemId, CancellationToken cancellationToken)
    {
        if (context.State.Marketplace is { IsBuying: true })
            await context.SendAsync(new MarketItemPricesRequest { ItemId = itemId }, cancellationToken).ConfigureAwait(false);
    }

    // Each lot's cheapest offer: an offer lists a price for each of the marketplace's lots, in their order, 0 for one it does not sell.
    private static List<MarketLot> LotsOf(MarketItemPricesEvent listed, IReadOnlyList<int> sizes)
    {
        var lots = new List<MarketLot>();

        for (var index = 0; index < sizes.Count; index++)
        {
            var size = sizes[index];
            var cheapest = listed.Offers.Where(offer => index < offer.Prices.Count && offer.Prices[index] > 0).MinBy(offer => offer.Prices[index]);

            if (size > 0 && cheapest is not null)
                lots.Add(new MarketLot(size, cheapest.Prices[index], cheapest.Uid));
        }

        return lots;
    }

    private static async Task<MarketPurchase> BuyListedAsync(BotContext context, int itemId, MarketLot lot, long maxUnitPrice, long? mostKamas, int unitWeight, CancellationToken cancellationToken)
    {
        MarketPurchase Ended(PurchaseOutcome outcome)
        {
            return new MarketPurchase(outcome, itemId, lot.Size, lot.Price, 0, 0);
        }

        if (lot.Price > maxUnitPrice * lot.Size)
            return Ended(PurchaseOutcome.TooExpensive);

        if (mostKamas is { } most && lot.Price > most)
            return Ended(PurchaseOutcome.OverBudget);

        // A player clicks the price once it shows: one request at a time, never a burst.
        await Task.Delay(context.Delays.BetweenSteps, context.Time, cancellationToken).ConfigureAwait(false);

        var state = context.State;

        if (state.Marketplace is not { IsBuying: true })
            return Ended(PurchaseOutcome.Closed);

        if (state.Kamas < lot.Price)
            return Ended(PurchaseOutcome.NotEnoughKamas);

        if (unitWeight > 0 && state.MaxWeight > 0 && state.Weight + ((long)unitWeight * lot.Size) > state.MaxWeight)
            return Ended(PurchaseOutcome.PodsFull);

        var kamas = state.Kamas;
        var held = Held(state, itemId);
        var paid = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is KamasUpdateEvent);
        var answered = context.Expect((side, message, now) => side is RelayDirection.FromServer
            && (message is MarketBuyResultEvent result && Answers(result, lot) || now.Marketplace is not { IsBuying: true }));

        await context.SendAsync(new MarketBuyRequest { Quantity = lot.Size, Uid = lot.Uid, Price = lot.Price }, cancellationToken).ConfigureAwait(false);

        // A purchase sent is answered: a stop asked meanwhile waits for it, so that what was paid is known.
        switch (await answered.WaitAsync(context.Delays.Answer, CancellationToken.None).ConfigureAwait(false))
        {
            case null:
                return Ended(PurchaseOutcome.NoAnswer);
            case MarketBuyResultEvent { Success: false }:
                return Ended(PurchaseOutcome.Refused);
            case not MarketBuyResultEvent:
                return Ended(PurchaseOutcome.Closed);
        }

        // Measured: the kamas come before the result, in the same millisecond.
        if (context.State.Kamas == kamas)
            await paid.WaitAsync(context.Delays.BankFollow, CancellationToken.None).ConfigureAwait(false);

        var now = context.State;
        var spent = kamas - now.Kamas;

        return new MarketPurchase(PurchaseOutcome.Bought, itemId, lot.Size, lot.Price, spent > 0 ? spent : lot.Price, Math.Max(0, Held(now, itemId) - held));
    }

    private static int Held(CharacterState state, int itemId)
    {
        return state.Inventory.Values.Where(stack => stack.ItemId == itemId).Sum(stack => stack.Quantity);
    }
}
