using System.Collections.Immutable;
using System.Globalization;
using System.Threading.Channels;
using D3B.Bot.Smithmagic;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Smithmagic;

/// <summary>Keeps what the smithmagic runs did to each object, so that a run started again on it goes on with its totals (D627).</summary>
/// <remarks>
/// As the exo runs are kept (D618): read back before the host starts, an object changed on a bot's loop queued and written by
/// the recorder's own loop as the host knows it then, after each rune; an object set back to zero is deleted. A write that
/// fails is logged, and the host goes on knowing it until it stops.
/// </remarks>
internal sealed class SmithmagicItemRecorder : BackgroundService
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly SmithmagicItems _items;
    private readonly ILogger<SmithmagicItemRecorder> _log;
    private readonly Channel<(SmithmagicItemKey Key, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<(SmithmagicItemKey, TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    public SmithmagicItemRecorder(IDbContextFactory<StorageContext> contexts, SmithmagicItems items, ILogger<SmithmagicItemRecorder> log)
    {
        _contexts = contexts;
        _items = items;
        _log = log;
        _items.Changed += OnChanged;
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>How many objects.</returns>
    public async Task<int> LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var items = await context.SmithmagicItems.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

            foreach (var item in items)
            {
                _items.Remember(new SmithmagicItemTotals
                {
                    Key = new SmithmagicItemKey(item.Uid, item.ItemId),
                    Runes = RunesOf(item.Runes),
                    Criticals = item.Criticals,
                    Neutrals = item.Neutrals,
                    Failures = item.Failures,
                    KamasSpent = item.KamasSpent,
                    Unpriced = item.Unpriced,
                    ExoAttempts = item.ExoAttempts,
                    ExoKamas = item.ExoKamas,
                    ExoRunId = item.ExoRunId,
                    Duration = item.Duration,
                    FirstAt = item.FirstAt,
                    LastAt = item.LastAt,
                });
            }

            return items.Count;
        }
    }

    /// <summary>Waits until every object changed so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((default, written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _items.Changed -= OnChanged;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new HashSet<SmithmagicItemKey>();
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
                StorageLog.SmithmagicItemsFailed(_log, exception);
            }

            batch.Clear();

            foreach (var written in waiting)
                written.SetResult();

            waiting.Clear();
        }
    }

    private static ImmutableDictionary<int, SmithmagicRuneTotal> RunesOf(string text)
    {
        var runes = ImmutableDictionary.CreateBuilder<int, SmithmagicRuneTotal>();

        foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = part.Split(':');

            if (fields.Length == 3
                && int.TryParse(fields[0], CultureInfo.InvariantCulture, out var rune)
                && int.TryParse(fields[1], CultureInfo.InvariantCulture, out var count)
                && long.TryParse(fields[2], CultureInfo.InvariantCulture, out var kamas))
            {
                runes[rune] = new SmithmagicRuneTotal(count, kamas);
            }
        }

        return runes.ToImmutable();
    }

    private static string TextOf(ImmutableDictionary<int, SmithmagicRuneTotal> runes)
    {
        return string.Join(';', runes.OrderBy(rune => rune.Key).Select(rune => string.Create(CultureInfo.InvariantCulture, $"{rune.Key}:{rune.Value.Count}:{rune.Value.Kamas}")));
    }

    private void OnChanged(SmithmagicItemKey key)
    {
        _queue.Writer.TryWrite((key, null));
    }

    private async Task WriteAsync(HashSet<SmithmagicItemKey> batch, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            foreach (var key in batch)
            {
                var kept = await context.SmithmagicItems.FindAsync([key.Uid, key.ItemId], cancellationToken).ConfigureAwait(false);

                // Set back to zero: forgotten.
                if (_items.Find(key) is not { } totals)
                {
                    if (kept is not null)
                        context.SmithmagicItems.Remove(kept);

                    continue;
                }

                if (kept is null)
                    context.SmithmagicItems.Add(kept = new KeptSmithmagicItem { Uid = key.Uid, ItemId = key.ItemId });

                kept.Runes = TextOf(totals.Runes);
                kept.Criticals = totals.Criticals;
                kept.Neutrals = totals.Neutrals;
                kept.Failures = totals.Failures;
                kept.KamasSpent = totals.KamasSpent;
                kept.Unpriced = totals.Unpriced;
                kept.ExoAttempts = totals.ExoAttempts;
                kept.ExoKamas = totals.ExoKamas;
                kept.ExoRunId = totals.ExoRunId;
                kept.Duration = totals.Duration;
                kept.FirstAt = totals.FirstAt;
                kept.LastAt = totals.LastAt;
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
