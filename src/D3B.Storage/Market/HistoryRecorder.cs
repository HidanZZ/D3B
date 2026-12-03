using System.Collections.Immutable;
using System.Globalization;
using System.Threading.Channels;
using D3B.Bot.Market;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Market;

/// <summary>Keeps the items' sales histories the host's bots read, by server and item, so that the next run knows them from its start (D613).</summary>
/// <remarks>
/// As the prices are kept (D605): read back before the host starts, a history recorded on a relay's read loop queued and
/// written by the recorder's own loop with what the host knows of it then, replacing the item's. A write that fails is
/// logged, and the bots go on knowing it until the host stops.
/// </remarks>
internal sealed class HistoryRecorder : BackgroundService
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly ItemHistories _histories;
    private readonly ILogger<HistoryRecorder> _log;
    private readonly Channel<((int ServerId, int ItemId) Key, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<((int, int), TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    public HistoryRecorder(IDbContextFactory<StorageContext> contexts, ItemHistories histories, ILogger<HistoryRecorder> log)
    {
        _contexts = contexts;
        _histories = histories;
        _log = log;
        _histories.Recorded += OnRecorded;
    }

    // A series kept as text, 21 or 30 triples: "1764453978866:157:1420;…".
    private static string TextOf(ImmutableArray<MarketSale> sales)
    {
        return string.Join(';', sales.Select(sale => string.Create(CultureInfo.InvariantCulture, $"{sale.Time.ToUnixTimeMilliseconds()}:{sale.AveragePrice}:{sale.Quantity}")));
    }

    private static ImmutableArray<MarketSale>? SalesOf(string text)
    {
        if (text.Length is 0)
            return [];

        var sales = ImmutableArray.CreateBuilder<MarketSale>();

        foreach (var triple in text.Split(';'))
        {
            var parts = triple.Split(':');

            // A row this version cannot read is left out: the next trip reads the item's history again.
            if (parts.Length is not 3
                || !long.TryParse(parts[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var time)
                || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var price)
                || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var quantity))
                return null;

            sales.Add(new MarketSale(DateTimeOffset.FromUnixTimeMilliseconds(time), price, quantity));
        }

        return sales.ToImmutable();
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>How many histories, every server's.</returns>
    public async Task<int> LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var histories = await context.Histories.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
            var read = 0;

            foreach (var history in histories)
            {
                if (SalesOf(history.Hours) is not { } hours || SalesOf(history.Days) is not { } days)
                    continue;

                _histories.Remember(history.ServerId, new ItemHistory(history.ItemId, history.SeenAt, hours, days));
                read++;
            }

            return read;
        }
    }

    /// <summary>Waits until every history recorded so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((default, written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _histories.Recorded -= OnRecorded;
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
                StorageLog.HistoriesFailed(_log, exception);
            }

            batch.Clear();

            foreach (var written in waiting)
                written.SetResult();

            waiting.Clear();
        }
    }

    private void OnRecorded(int serverId, ItemHistory history)
    {
        _queue.Writer.TryWrite(((serverId, history.ItemId), null));
    }

    private async Task WriteAsync(HashSet<(int ServerId, int ItemId)> batch, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var servers = batch.Select(key => key.ServerId).Distinct().ToList();
            var items = batch.Select(key => key.ItemId).Distinct().ToList();
            var known = await context.Histories.Where(history => servers.Contains(history.ServerId) && items.Contains(history.ItemId)).ToDictionaryAsync(history => (history.ServerId, history.ItemId), cancellationToken).ConfigureAwait(false);

            foreach (var key in batch)
            {
                if (_histories.Find(key.ServerId, key.ItemId) is not { } history)
                    continue;

                if (!known.TryGetValue(key, out var learned))
                    context.Histories.Add(learned = new LearnedHistory { ServerId = key.ServerId, ItemId = key.ItemId });

                learned.SeenAt = history.SeenAt;
                learned.Hours = TextOf(history.Hours);
                learned.Days = TextOf(history.Days);
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
