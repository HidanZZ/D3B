using System.Globalization;
using System.Threading.Channels;
using D3B.Bot.Market;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Market;

/// <summary>Keeps the marketplaces' prices the host's bots saw, by server and item, so that the next run knows them from its start (D619).</summary>
/// <remarks>
/// As the resources' growing back is kept (D145): read back before the host starts, a price recorded on a relay's read loop
/// queued and written by the recorder's own loop with what the host knows of it then. A write that fails is logged, and the
/// bots go on knowing it until the host stops.
/// </remarks>
internal sealed class PriceRecorder : BackgroundService
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly ItemPrices _prices;
    private readonly ILogger<PriceRecorder> _log;
    private readonly Channel<((int ServerId, int ItemId) Key, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<((int, int), TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    public PriceRecorder(IDbContextFactory<StorageContext> contexts, ItemPrices prices, ILogger<PriceRecorder> log)
    {
        _contexts = contexts;
        _prices = prices;
        _log = log;
        _prices.Recorded += OnRecorded;
    }

    // Lots kept as text, a few pairs an item: "1:120;10:1100".
    private static string? TextOf(IReadOnlyList<LotPrice>? lots)
    {
        return lots is { Count: > 0 } ? string.Join(';', lots.Select(lot => string.Create(CultureInfo.InvariantCulture, $"{lot.Size}:{lot.Price}"))) : null;
    }

    private static List<LotPrice>? LotsOf(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return null;

        var lots = new List<LotPrice>();

        foreach (var pair in text.Split(';'))
        {
            var parts = pair.Split(':');

            // A row this version cannot read keeps its price and loses its lots.
            if (parts.Length is not 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var size) || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var price))
                return null;

            lots.Add(new LotPrice(size, price));
        }

        return lots;
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>How many prices, every server's.</returns>
    public async Task<int> LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var prices = await context.Prices.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

            foreach (var price in prices)
                _prices.Remember(price.ServerId, new ItemPrice(price.ItemId, price.UnitPrice, price.LotSize, price.SeenAt), LotsOf(price.Lots));

            return prices.Count;
        }
    }

    /// <summary>Waits until every price recorded so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((default, written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _prices.Recorded -= OnRecorded;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new HashSet<(int ServerId, int ItemId)>();
        var waiting = new List<TaskCompletionSource>();

        while (await _queue.Reader.WaitToReadAsync(stoppingToken).ConfigureAwait(false))
        {
            while (_queue.Reader.TryRead(out var item))
            {
                if (item.Written is { } written)
                    waiting.Add(written);
                else
                    batch.Add(item.Key);
            }

            try
            {
                if (batch.Count > 0)
                    await WriteAsync(batch, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                StorageLog.PricesFailed(_log, exception);
            }

            batch.Clear();

            foreach (var written in waiting)
                written.SetResult();

            waiting.Clear();
        }
    }

    private void OnRecorded(int serverId, ItemPrice price)
    {
        _queue.Writer.TryWrite(((serverId, price.ItemId), null));
    }

    private async Task WriteAsync(HashSet<(int ServerId, int ItemId)> batch, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var servers = batch.Select(key => key.ServerId).Distinct().ToList();
            var items = batch.Select(key => key.ItemId).Distinct().ToList();
            var known = await context.Prices.Where(price => servers.Contains(price.ServerId) && items.Contains(price.ItemId)).ToDictionaryAsync(price => (price.ServerId, price.ItemId), cancellationToken).ConfigureAwait(false);

            foreach (var key in batch)
            {
                if (_prices.Find(key.ServerId, key.ItemId) is not { } price)
                    continue;

                if (!known.TryGetValue(key, out var learned))
                    context.Prices.Add(learned = new LearnedPrice { ServerId = key.ServerId, ItemId = key.ItemId });

                learned.UnitPrice = price.UnitPrice;
                learned.LotSize = price.LotSize;
                learned.SeenAt = price.SeenAt;
                learned.Lots = TextOf(_prices.FindLots(key.ServerId, key.ItemId));
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
