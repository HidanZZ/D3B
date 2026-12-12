using System.Threading.Channels;
using D3B.Bot.Brisage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Brisage;

/// <summary>Writes each coefficient an import kept into the database, and reads them back before the host starts (D686).</summary>
internal sealed class CoefficientRecorder : BackgroundService
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly Coefficients _coefficients;
    private readonly ILogger<CoefficientRecorder> _log;
    private readonly Channel<(KeptCoefficient? Value, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<(KeptCoefficient?, TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    public CoefficientRecorder(IDbContextFactory<StorageContext> contexts, Coefficients coefficients, ILogger<CoefficientRecorder> log)
    {
        _contexts = contexts;
        _coefficients = coefficients;
        _log = log;
        _coefficients.Recorded += OnRecorded;
    }

    public async Task<int> LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var rows = await context.Coefficients.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

            foreach (var row in rows)
                _coefficients.Remember(new KeptCoefficient(row.Server, row.ItemId, row.Value, row.SourceDate, row.Revision, row.ImportedAt, row.Source));

            return rows.Count;
        }
    }

    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((null, written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _coefficients.Recorded -= OnRecorded;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new List<KeptCoefficient>();
        var waiting = new List<TaskCompletionSource>();

        while (await _queue.Reader.WaitToReadAsync(stoppingToken).ConfigureAwait(false))
        {
            while (_queue.Reader.TryRead(out var item))
            {
                if (item.Written is { } written)
                    waiting.Add(written);
                else if (item.Value is { } value)
                    batch.Add(value);
            }

            try
            {
                if (batch.Count > 0)
                    await WriteAsync(batch, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                StorageLog.CoefficientsFailed(_log, exception);
            }

            batch.Clear();

            foreach (var written in waiting)
                written.SetResult();

            waiting.Clear();
        }
    }

    private void OnRecorded(KeptCoefficient value)
    {
        _queue.Writer.TryWrite((value, null));
    }

    private async Task WriteAsync(List<KeptCoefficient> batch, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            foreach (var value in batch)
                context.Coefficients.Add(new ImportedCoefficient { Server = value.Server, ItemId = value.ItemId, Value = value.Value, SourceDate = value.SourceDate, Revision = value.Revision, ImportedAt = value.ImportedAt, Source = value.Source });

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
