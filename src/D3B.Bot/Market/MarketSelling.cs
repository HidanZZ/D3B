using D3B.Bot.Characters;
using D3B.Bot.Runtime;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Market;

/// <summary>Sells in a marketplace's sell tab, as the player does (D687): opens the tab, reads an item's cheapest lots, puts a lot on sale and reprices one.</summary>
/// <remarks>
/// Measured on the owner's capture of 13 December 2026, client 3.8.4.8: the tab opens from the marketplace open to buy, by
/// the action 5 asked of no NPC; a lot put on sale is answered in one millisecond, kamas first, then the lot, then the
/// result; a price change is answered by the kamas and the lots as they now are, with no result.
/// </remarks>
public static class MarketSelling
{
    /// <summary>The action, asked of no NPC, that turns a marketplace open to buy to its sell tab.</summary>
    public const int SellTabAction = 5;

    /// <summary>The action that turns it back to buy.</summary>
    public const int BuyTabAction = 6;

    /// <summary>Turns the marketplace open to buy to its sell tab, within a behavior.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>Whether the sell tab is open.</returns>
    public static async Task<bool> OpenSellTabAsync(this BotContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.State.Marketplace is { IsBuying: false })
            return true;

        if (context.State.Marketplace is not { IsBuying: true } || context.State.MapId is not { } mapId)
            return false;

        // Measured: the server closes the buy tab (ExchangeLeaveEvent) before it opens the sell tab, in the same answer.
        var opened = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is MarketSellerStartedEvent);

        await context.SendAsync(new NpcActionRequest { NpcActorId = -1, MapId = mapId, Action = SellTabAction }, cancellationToken).ConfigureAwait(false);
        await opened.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false);

        if (context.State.Marketplace is not { IsBuying: false })
            return false;

        // The client shows the tab and its lots before anything is asked of it.
        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

        return context.State.Marketplace is { IsBuying: false };
    }

    /// <summary>Reads an item's cheapest lots in the sell tab, as the player choosing it does: follows it, the item followed before no longer, then asks.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="followed">The item followed before, if any, which the marketplace stops following.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>The item's average price and the cheapest lot of each size, the character's own lots among them; <see langword="null"/> when the tab closed or did not answer.</returns>
    public static async Task<MarketSellerPricesEvent?> SellerPricesAsync(this BotContext context, int itemId, int? followed, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.State.Marketplace is not { IsBuying: false })
            return null;

        if (followed is { } before && before != itemId)
        {
            await context.SendAsync(new MarketItemPricesRequest { ItemId = before }, cancellationToken).ConfigureAwait(false);
            await Task.Delay(context.Delays.BetweenSteps, context.Time, cancellationToken).ConfigureAwait(false);
        }

        if (followed != itemId)
        {
            await context.SendAsync(new MarketItemPricesRequest { ItemId = itemId, Follow = true }, cancellationToken).ConfigureAwait(false);
            await Task.Delay(context.Delays.BetweenSteps, context.Time, cancellationToken).ConfigureAwait(false);
        }

        var listed = context.Expect((side, message, state) => side is RelayDirection.FromServer
            && (message is MarketSellerPricesEvent prices && prices.ItemId == itemId || state.Marketplace is not { IsBuying: false }));

        await context.SendAsync(new MarketSellerPricesRequest { ItemId = itemId }, cancellationToken).ConfigureAwait(false);

        return await listed.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) is MarketSellerPricesEvent answer
            && context.State.Marketplace is { IsBuying: false }
            ? answer
            : null;
    }

    /// <summary>Stops following an item, as the player leaving it does.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="itemId">The item followed.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>A task that completes once asked.</returns>
    public static async Task UnfollowAsync(this BotContext context, int itemId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.State.Marketplace is not null)
            await context.SendAsync(new MarketItemPricesRequest { ItemId = itemId }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Puts a lot on sale from a stack the tab offers, the bags' or the bank's.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="stackUid">The stack.</param>
    /// <param name="quantity">The lot's size.</param>
    /// <param name="price">The lot's price.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>The answer, and the kamas the listing cost, its tax, as the purse fell.</returns>
    public static async Task<(SellerAnswer Answer, long Paid)> SellAsync(this BotContext context, int stackUid, int quantity, long price, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.State.Marketplace is not { IsBuying: false })
            return (SellerAnswer.Closed, 0);

        var kamas = context.State.Kamas;
        var answered = context.Expect((side, message, state) => side is RelayDirection.FromServer && (message is MarketSellResultEvent || state.Marketplace is not { IsBuying: false }));

        await context.SendAsync(new MarketSellRequest { Uid = stackUid, Quantity = quantity, Price = price }, cancellationToken).ConfigureAwait(false);

        var answer = await answered.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false);
        var paid = Math.Max(0, kamas - context.State.Kamas);

        return answer switch
        {
            MarketSellResultEvent { Success: true } => (SellerAnswer.Done, paid),
            MarketSellResultEvent => (SellerAnswer.Refused, paid),
            null => (SellerAnswer.NoAnswer, paid),
            _ => (SellerAnswer.Closed, paid),
        };
    }

    /// <summary>Reprices one of the character's lots.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="lot">The lot, as the tab lists it.</param>
    /// <param name="price">Its new price.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>The answer, and the kamas the change cost, its tax, as the purse fell.</returns>
    public static async Task<(SellerAnswer Answer, long Paid)> ChangePriceAsync(this BotContext context, SellerLot lot, long price, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(lot);

        if (context.State.Marketplace is not { IsBuying: false })
            return (SellerAnswer.Closed, 0);

        var kamas = context.State.Kamas;
        var answered = context.Expect((side, message, state) => side is RelayDirection.FromServer
            && (message is MarketPricesChangedEvent changed && changed.Lots.Any(listed => listed.Uid == lot.Uid) || state.Marketplace is not { IsBuying: false }));

        await context.SendAsync(new MarketPriceChangeRequest { Lots = { new MarketPriceChange { Uid = lot.Uid, Quantity = lot.Quantity, Price = price } } }, cancellationToken).ConfigureAwait(false);

        var answer = await answered.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false);
        var paid = Math.Max(0, kamas - context.State.Kamas);

        // No result is sent: the lot as the server lists it now says whether it took the price.
        return answer switch
        {
            MarketPricesChangedEvent changed => (changed.Lots.Any(listed => listed.Uid == lot.Uid && listed.Price == price) ? SellerAnswer.Done : SellerAnswer.Refused, paid),
            null => (SellerAnswer.NoAnswer, paid),
            _ => (SellerAnswer.Closed, paid),
        };
    }
}
