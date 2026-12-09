using System.Runtime.CompilerServices;
using D3B.Bot.Characters;
using D3B.Bot.Runtime;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Market;

/// <summary>Asks the marketplace a character has open for items' prices, one request at a time, as a player clicking them would (D617).</summary>
/// <remarks>
/// <para>
/// The refresh is a behavior of the character's bot (<see cref="BotActor.RunAsync{T}"/>): as the client does, measured, it stops
/// following the item it showed and follows the next, then waits for the server's answer, at most <see cref="BotDelays.Answer"/>,
/// and lets <see cref="BotDelays.BetweenSteps"/> pass before the next item, so that it never bursts; the last item is no longer
/// followed once answered. <see cref="MarketObserver"/> records each answer, as it records the player's.
/// </para>
/// <para>
/// It stops, its prices kept, as soon as the marketplace closes, whoever closes it, or the bot is interrupted: a fight, the
/// connection closing. The player closing it does not take the character over (<see cref="PlayerActions"/>).
/// </para>
/// </remarks>
internal sealed class MarketRefresh : IMarketRefresh
{
    private readonly Bots _bots;

    public event EventHandler<CharacterKey>? CanRefreshChanged;

    public MarketRefresh(Bots bots)
    {
        _bots = bots;
        _bots.Added += OnAdded;

        foreach (var bot in _bots.All)
            _ = WatchAsync(bot);
    }

    private static bool IsBuying(BotActor bot)
    {
        return bot.IsConnected && bot.State.Marketplace is { IsBuying: true };
    }

    /// <summary>Asks the open marketplace for each item's price, one request at a time with the bot's delays, within a behavior; and, if asked, each item's sales history right after its price (D625).</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="itemIds">The items, each once.</param>
    /// <param name="recorded">Counts the prices recorded, kept when the behavior is interrupted.</param>
    /// <param name="asking">Told the index of each item as it is asked, if given.</param>
    /// <param name="history">Tells whether an item's history is wanted, if given: it is asked once the item's price is answered, while the item is still followed, as the player's client asks it.</param>
    /// <param name="histories">Counts the histories answered, if given, kept when the behavior is interrupted.</param>
    /// <param name="between">How long to let pass after each answer: a price trip's pace, read as it left (<see cref="BotDelays.BetweenMarketRequests"/>, D629), or <see langword="null"/> for the bot's <see cref="BotDelays.BetweenSteps"/> at each wait.</param>
    /// <param name="stop">Stops the asking before the next item, the item shown no longer followed, the marketplace left open.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>How many prices were recorded: the asking stops as the marketplace closes.</returns>
    internal static async Task<int> AskAsync(BotContext context, IReadOnlyList<int> itemIds, StrongBox<int> recorded, Action<int>? asking, Func<int, bool>? history, StrongBox<int>? histories, TimeSpan? between, CancellationToken stop, CancellationToken cancellationToken)
    {
        int? followed = null;

        for (var index = 0; index < itemIds.Count && !stop.IsCancellationRequested; index++)
        {
            var itemId = itemIds[index];

            if (context.State.Marketplace is not { IsBuying: true })
                return recorded.Value;

            asking?.Invoke(index);

            var answered = context.Expect((side, message, state) => side is RelayDirection.FromServer
                && (message is MarketItemPricesEvent listed && MarketPrices.Lists(listed, itemId) || state.Marketplace is not { IsBuying: true }));

            if (followed is { } shown)
                await context.SendAsync(new MarketItemPricesRequest { ItemId = shown }, cancellationToken).ConfigureAwait(false);

            await context.SendAsync(new MarketItemPricesRequest { ItemId = itemId, Follow = true }, cancellationToken).ConfigureAwait(false);
            followed = itemId;

            // An item the marketplace does not sell gets no answer: the next is asked once the delay passed.
            var listed = await answered.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) as MarketItemPricesEvent;

            if (listed is { Offers.Count: > 0 })
                recorded.Value++;

            await Task.Delay(between ?? context.Delays.BetweenSteps, context.Time, cancellationToken).ConfigureAwait(false);

            if (listed is not null && history?.Invoke(itemId) is true && await AskHistoryAsync(context, itemId, between, cancellationToken).ConfigureAwait(false) && histories is not null)
                histories.Value++;
        }

        if (followed is { } last && context.State.Marketplace is { IsBuying: true })
            await context.SendAsync(new MarketItemPricesRequest { ItemId = last }, cancellationToken).ConfigureAwait(false);

        return recorded.Value;
    }

    // The answer comes 60 ms later in the capture; MarketObserver records it. An item never sold is answered too, with no period.
    // Whether it was answered.
    private static async Task<bool> AskHistoryAsync(BotContext context, int itemId, TimeSpan? between, CancellationToken cancellationToken)
    {
        if (context.State.Marketplace is not { IsBuying: true })
            return false;

        var answered = context.Expect((side, message, state) => side is RelayDirection.FromServer && (message is MarketItemHistoryEvent || state.Marketplace is not { IsBuying: true }));

        await context.SendAsync(new MarketItemHistoryRequest { ItemId = itemId }, cancellationToken).ConfigureAwait(false);

        var history = await answered.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false);

        await Task.Delay(between ?? context.Delays.BetweenSteps, context.Time, cancellationToken).ConfigureAwait(false);

        return history is MarketItemHistoryEvent;
    }

    public bool CanRefresh(CharacterKey character)
    {
        return _bots.TryGet(character, out var bot) && IsBuying(bot);
    }

    public async Task<int> RefreshAsync(CharacterKey character, IEnumerable<int> itemIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(itemIds);

        if (!_bots.TryGet(character, out var bot) || !IsBuying(bot))
            throw new InvalidOperationException("The character has no marketplace open to buy from.");

        var items = itemIds.Distinct().ToList();
        var recorded = new StrongBox<int>();

        try
        {
            return await bot.RunAsync((context, token) => AskAsync(context, items, recorded, null, null, null, null, CancellationToken.None, token), cancellationToken).ConfigureAwait(false);
        }
        catch (BotInterruptedException) when (!cancellationToken.IsCancellationRequested)
        {
            return recorded.Value;
        }
    }

    private void OnAdded(object? sender, BotActor bot)
    {
        _ = WatchAsync(bot);
    }

    private async Task WatchAsync(BotActor bot)
    {
        var buying = false;

        try
        {
            while (true)
            {
                var was = buying;

                await bot.WaitUntilAsync(actor => IsBuying(actor) != was).ConfigureAwait(false);
                buying = !was;
                CanRefreshChanged?.Invoke(this, bot.Key);
            }
        }
        catch (ObjectDisposedException)
        {
            // The bot was stopped: nothing of it changes any more.
        }
    }
}
