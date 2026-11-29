using System.Runtime.CompilerServices;
using D3B.Bot.Characters;
using D3B.Bot.Runtime;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Market;

/// <summary>Asks the marketplace a character has open for items' prices, one request at a time, as a player clicking them would (D592).</summary>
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

    /// <summary>Asks the open marketplace for each item's price, one request at a time with the bot's delays, within a behavior.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="itemIds">The items, each once.</param>
    /// <param name="recorded">Counts the prices recorded, kept when the behavior is interrupted.</param>
    /// <param name="asking">Told the index of each item as it is asked, if given.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>How many prices were recorded: the asking stops as the marketplace closes.</returns>
    internal static async Task<int> AskAsync(BotContext context, IReadOnlyList<int> itemIds, StrongBox<int> recorded, Action<int>? asking, CancellationToken cancellationToken)
    {
        int? followed = null;

        for (var index = 0; index < itemIds.Count; index++)
        {
            var itemId = itemIds[index];

            if (context.State.Marketplace is not { IsBuying: true })
                return recorded.Value;

            asking?.Invoke(index);

            var answered = context.Expect((side, message, state) => side is RelayDirection.FromServer
                && (message is MarketItemPricesEvent listed && listed.ItemId == itemId || state.Marketplace is not { IsBuying: true }));

            if (followed is { } shown)
                await context.SendAsync(new MarketItemPricesRequest { ItemId = shown }, cancellationToken).ConfigureAwait(false);

            await context.SendAsync(new MarketItemPricesRequest { ItemId = itemId, Follow = true }, cancellationToken).ConfigureAwait(false);
            followed = itemId;

            // An item the marketplace does not sell gets no answer: the next is asked once the delay passed.
            if (await answered.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) is MarketItemPricesEvent { Offers.Count: > 0 })
                recorded.Value++;

            await Task.Delay(context.Delays.BetweenSteps, context.Time, cancellationToken).ConfigureAwait(false);
        }

        if (followed is { } last && context.State.Marketplace is { IsBuying: true })
            await context.SendAsync(new MarketItemPricesRequest { ItemId = last }, cancellationToken).ConfigureAwait(false);

        return recorded.Value;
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
            return await bot.RunAsync((context, token) => AskAsync(context, items, recorded, null, token), cancellationToken).ConfigureAwait(false);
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
