using System.Threading.Channels;
using D3B.Bot.Smithmagic;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Smithmagic;

/// <summary>Keeps the smithmagic activity's exo runs, so that the chance an exo rune takes is measured over every run (D632).</summary>
/// <remarks>
/// As the histories are kept (D627): read back before the host starts, a run recorded on a bot's loop queued and written by
/// the recorder's own loop as the host knows it then, replacing what was written of it. A write that fails is logged, and the
/// host goes on knowing it until it stops.
/// </remarks>
internal sealed class ExoRunRecorder : BackgroundService
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly ExoRuns _runs;
    private readonly ILogger<ExoRunRecorder> _log;
    private readonly Channel<(Guid Id, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<(Guid, TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    public ExoRunRecorder(IDbContextFactory<StorageContext> contexts, ExoRuns runs, ILogger<ExoRunRecorder> log)
    {
        _contexts = contexts;
        _runs = runs;
        _log = log;
        _runs.Recorded += OnRecorded;
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>How many runs.</returns>
    public async Task<int> LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var runs = await context.ExoRuns.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

            foreach (var run in runs)
            {
                _runs.Remember(new ExoRun
                {
                    Id = run.Id,
                    ItemId = run.ItemId,
                    Characteristic = run.Characteristic,
                    Attempts = run.Attempts,
                    Kamas = run.Kamas,
                    Success = run.Success,
                    StartedAt = run.StartedAt,
                    EndedAt = run.EndedAt,
                });
            }

            return runs.Count;
        }
    }

    /// <summary>Waits until every run recorded so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((default, written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _runs.Recorded -= OnRecorded;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new HashSet<Guid>();
        var waiting = new List<TaskCompletionSource>();

        while (await _queue.Reader.WaitToReadAsync(stoppingToken).ConfigureAwait(false))
        {
            while (_queue.Reader.TryRead(out var item))
            {
                if (item.Written is { } written)
                    waiting.Add(written);
                else
                    batch.Add(item.Id);
            }

            try
            {
                if (batch.Count > 0)
                    await WriteAsync(batch, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                StorageLog.ExoRunsFailed(_log, exception);
            }

            batch.Clear();

            foreach (var written in waiting)
                written.SetResult();

            waiting.Clear();
        }
    }

    private void OnRecorded(ExoRun run)
    {
        _queue.Writer.TryWrite((run.Id, null));
    }

    private async Task WriteAsync(HashSet<Guid> batch, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var ids = batch.ToList();
            var known = await context.ExoRuns.Where(run => ids.Contains(run.Id)).ToDictionaryAsync(run => run.Id, cancellationToken).ConfigureAwait(false);

            foreach (var id in batch)
            {
                if (_runs.Find(id) is not { } run)
                    continue;

                if (!known.TryGetValue(id, out var kept))
                    context.ExoRuns.Add(kept = new KeptExoRun { Id = run.Id, ItemId = run.ItemId, Characteristic = run.Characteristic, StartedAt = run.StartedAt });

                kept.Attempts = run.Attempts;
                kept.Kamas = run.Kamas;
                kept.Success = run.Success;
                kept.EndedAt = run.EndedAt;
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
