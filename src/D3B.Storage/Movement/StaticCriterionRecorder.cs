using System.Threading.Channels;
using D3B.Bot.Movement;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Movement;

/// <summary>Keeps the server's static criteria the host's characters were seen past, so that the next run's journeys know them from its start (D677).</summary>
/// <remarks>
/// As the fights' loot is kept (D624): read back before the host starts, a change seen on a relay's read loop queued and
/// written by the recorder's own loop, a criterion forgotten deleted. A write that fails is logged, and the host goes on
/// knowing it until it stops.
/// </remarks>
internal sealed class StaticCriterionRecorder : BackgroundService
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly StaticCriteria _criteria;
    private readonly ILogger<StaticCriterionRecorder> _log;
    private readonly Channel<(int Id, DateTimeOffset? MetAt, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<(int, DateTimeOffset?, TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    public StaticCriterionRecorder(IDbContextFactory<StorageContext> contexts, StaticCriteria criteria, ILogger<StaticCriterionRecorder> log)
    {
        _contexts = contexts;
        _criteria = criteria;
        _log = log;
        _criteria.Changed += OnChanged;
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>How many criteria.</returns>
    public async Task<int> LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var rows = await context.StaticCriteria.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

            foreach (var row in rows)
                _criteria.Remember(row.Id, row.MetAt);

            return rows.Count;
        }
    }

    /// <summary>Waits until every change seen so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((0, null, written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _criteria.Changed -= OnChanged;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // The last change of each criterion: a later one replaces what came before it in the batch.
        var batch = new Dictionary<int, DateTimeOffset?>();
        var waiting = new List<TaskCompletionSource>();

        while (await _queue.Reader.WaitToReadAsync(stoppingToken).ConfigureAwait(false))
        {
            while (_queue.Reader.TryRead(out var item))
            {
                if (item.Written is { } written)
                    waiting.Add(written);
                else
                    batch[item.Id] = item.MetAt;
            }

            try
            {
                if (batch.Count > 0)
                    await WriteAsync(batch, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                StorageLog.StaticCriteriaFailed(_log, exception);
            }

            batch.Clear();

            foreach (var written in waiting)
                written.SetResult();

            waiting.Clear();
        }
    }

    private void OnChanged(int id, DateTimeOffset? metAt)
    {
        _queue.Writer.TryWrite((id, metAt, null));
    }

    private async Task WriteAsync(Dictionary<int, DateTimeOffset?> batch, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            foreach (var (id, metAt) in batch)
            {
                var known = await context.StaticCriteria.FindAsync([id], cancellationToken).ConfigureAwait(false);

                if (metAt is not { } at)
                {
                    if (known is not null)
                        context.StaticCriteria.Remove(known);
                }
                else if (known is null)
                {
                    context.StaticCriteria.Add(new LearnedStaticCriterion { Id = id, MetAt = at });
                }
                else
                {
                    known.MetAt = at;
                }
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
