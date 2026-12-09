using System.Collections.Concurrent;
using D3B.Bot.Characters;
using D3B.Bot.Runtime;
using D3B.Data;

namespace D3B.Bot.Market;

/// <summary>Sends a character, its bot idle, to the nearest runes' marketplace to read prices, then back where it started (D620).</summary>
/// <remarks>
/// The trip is a behavior of the character's bot (<see cref="BotActor.RunAsync{T}"/>), made by <see cref="MarketTrip"/>, which
/// buys nothing: from a workshop with an item in it, the item comes back in the same workshop. It goes only when the bot
/// is idle: connected, not fighting, not taken over, running no activity nor behavior; a smithmagic run refreshes its prices
/// itself, between two runes. A fight, the player or the connection interrupting it ends it where it stands, never a
/// second try.
/// </remarks>
internal sealed class PriceTrips : IPriceTrips
{
    private readonly Bots _bots;
    private readonly Lazy<IReadOnlySet<long>> _marketplaces;
    private readonly ConcurrentDictionary<CharacterKey, MarketTripStep> _steps = new();

    public PriceTrips(Bots bots, GameTables tables)
    {
        _bots = bots;
        _marketplaces = new Lazy<IReadOnlySet<long>>(() => RuneMarketplaces.Maps(tables));
    }

    public PriceTripBlock? BlockOf(CharacterKey character)
    {
        if (!_bots.TryGet(character, out var bot) || !bot.IsConnected)
            return PriceTripBlock.Disconnected;

        if (bot.State.IsFighting)
            return PriceTripBlock.Fighting;

        if (bot.IsPaused)
            return PriceTripBlock.TakenOver;

        if (bot.IsActing || bot.Activity is { IsOver: false } || _steps.ContainsKey(character))
            return PriceTripBlock.Busy;

        return _marketplaces.Value.Count is 0 ? PriceTripBlock.NoMarketplace : null;
    }

    public MarketTripStep? StepOf(CharacterKey character)
    {
        return _steps.TryGetValue(character, out var step) ? step : null;
    }

    public async Task<MarketTripResult> RunAsync(CharacterKey character, IEnumerable<int> itemIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(itemIds);

        var items = itemIds.Distinct().ToList();
        var blocked = BlockOf(character);

        if (blocked is not null || !_bots.TryGet(character, out var bot))
            return new MarketTripResult(blocked is PriceTripBlock.NoMarketplace ? MarketTripEnd.NoMarketplace : MarketTripEnd.Busy, false, 0, items.Count);

        // Shown at once, so that a second ask finds the trip going before its behavior starts.
        _steps[character] = new MarketTripStep(MarketTripPhase.Leaving, false);

        void Show(MarketTripStep? step)
        {
            if (step is not null)
                _steps[character] = step;
        }

        try
        {
            return await bot.RunAsync((context, token) => new MarketTrip(context, _marketplaces.Value, false, Show).RunAsync(null, items, token), cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            return new MarketTripResult(MarketTripEnd.Busy, false, 0, items.Count);
        }
        catch (BotInterruptedException) when (!cancellationToken.IsCancellationRequested)
        {
            return new MarketTripResult(MarketTripEnd.Interrupted, true, 0, items.Count);
        }
        finally
        {
            _steps.TryRemove(character, out _);
        }
    }
}
