using System.Threading.Channels;
using D3B.Bot.Characters;
using D3B.Bot.Selling;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Selling;

/// <summary>Keeps every lot the sellers saw sold, so that a later report reads them all (D687).</summary>
/// <remarks>
/// As the fights' loot is kept (D624): read back before the host starts, a sale recorded on a bot's loop queued and written
/// by the recorder's own loop. A write that fails is logged, and the host knows the sale until it stops.
/// </remarks>
internal sealed class SaleRecorder : BackgroundService
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly SalesBook _sales;
    private readonly ILogger<SaleRecorder> _log;
    private readonly Channel<(CharacterKey Character, SoldLot? Sale, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<(CharacterKey, SoldLot?, TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    public SaleRecorder(IDbContextFactory<StorageContext> contexts, SalesBook sales, ILogger<SaleRecorder> log)
    {
        _contexts = contexts;
        _sales = sales;
        _log = log;
        _sales.Kept += OnKept;
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>How many sales, every character's.</returns>
    public async Task<int> LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var rows = await context.Sales.AsNoTracking().OrderBy(row => row.Id).ToListAsync(cancellationToken).ConfigureAwait(false);

            foreach (var row in rows)
                _sales.Remember(new CharacterKey(row.AccountId, row.CharacterId), new SoldLot(row.SoldAt, row.ServerId, row.ItemId, row.Quantity, row.Price));

            return rows.Count;
        }
    }

    /// <summary>Waits until every sale recorded so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((default, null, written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _sales.Kept -= OnKept;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new List<KeptSale>();
        var waiting = new List<TaskCompletionSource>();

        while (await _queue.Reader.WaitToReadAsync(stoppingToken).ConfigureAwait(false))
        {
            while (_queue.Reader.TryRead(out var item))
            {
                if (item.Written is { } written)
                    waiting.Add(written);
                else if (item.Sale is { } sale)
                    batch.Add(new KeptSale { AccountId = item.Character.AccountId, CharacterId = item.Character.CharacterId, ServerId = sale.ServerId, ItemId = sale.ItemId, Quantity = sale.Quantity, Price = sale.Price, SoldAt = sale.At });
            }

            try
            {
                if (batch.Count > 0)
                    await WriteAsync(batch, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                StorageLog.SalesFailed(_log, exception);
            }

            batch.Clear();

            foreach (var written in waiting)
                written.SetResult();

            waiting.Clear();
        }
    }

    private void OnKept(CharacterKey character, SoldLot sale)
    {
        _queue.Writer.TryWrite((character, sale, null));
    }

    private async Task WriteAsync(List<KeptSale> batch, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            context.Sales.AddRange(batch);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
