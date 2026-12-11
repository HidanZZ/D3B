using System.Globalization;
using System.Threading.Channels;
using D3B.Bot.Characters;
using D3B.Bot.Fights;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Fights;

/// <summary>Keeps every fight's loot the host's characters recorded, so that the next run knows them from its start (D624).</summary>
/// <remarks>
/// As the marketplaces' prices are kept (D619): read back before the host starts, a fight recorded on a relay's read loop
/// queued and written by the recorder's own loop. A write that fails is logged, and the history keeps the fight until the
/// host stops.
/// </remarks>
internal sealed class LootRecorder : BackgroundService
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly LootHistory _history;
    private readonly ILogger<LootRecorder> _log;
    private readonly Channel<(CharacterKey Character, LootRecord? Record, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<(CharacterKey, LootRecord?, TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    public LootRecorder(IDbContextFactory<StorageContext> contexts, LootHistory history, ILogger<LootRecorder> log)
    {
        _contexts = contexts;
        _history = history;
        _log = log;
        _history.Kept += OnKept;
    }

    private static KeptLoot RowOf(CharacterKey character, LootRecord record)
    {
        return new KeptLoot
        {
            AccountId = character.AccountId,
            CharacterId = character.CharacterId,
            At = record.At,
            MapId = record.MapId,
            Monsters = string.Join(',', record.MonsterIds.Select(monster => monster.ToString(CultureInfo.InvariantCulture))),
            Items = string.Join(';', record.Items.Select(item => string.Create(CultureInfo.InvariantCulture, $"{item.ItemId}:{item.Quantity}"))),
            DurationMs = (long)record.Duration.TotalMilliseconds,
            Prospection = record.Prospection,
        };
    }

    // A row this version cannot read is left out, the others kept.
    private static LootRecord? RecordOf(KeptLoot row)
    {
        var monsters = new List<int>();
        var items = new List<(int ItemId, int Quantity)>();

        foreach (var monster in row.Monsters.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!int.TryParse(monster, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
                return null;

            monsters.Add(id);
        }

        foreach (var pair in row.Items.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split(':');

            if (parts.Length is not 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var item) || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var quantity))
                return null;

            items.Add((item, quantity));
        }

        return new LootRecord(row.At, row.MapId, monsters, items, TimeSpan.FromMilliseconds(row.DurationMs), row.Prospection);
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>How many fights, every character's.</returns>
    public async Task<int> LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var rows = await context.Loots.AsNoTracking().OrderBy(row => row.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
            var count = 0;

            foreach (var row in rows)
            {
                if (RecordOf(row) is not { } record)
                    continue;

                _history.Remember(new CharacterKey(row.AccountId, row.CharacterId), record);
                count++;
            }

            return count;
        }
    }

    /// <summary>Waits until every fight recorded so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((default, null, written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _history.Kept -= OnKept;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new List<KeptLoot>();
        var waiting = new List<TaskCompletionSource>();

        while (await _queue.Reader.WaitToReadAsync(stoppingToken).ConfigureAwait(false))
        {
            while (_queue.Reader.TryRead(out var item))
            {
                if (item.Written is { } written)
                    waiting.Add(written);
                else if (item.Record is { } record)
                    batch.Add(RowOf(item.Character, record));
            }

            try
            {
                if (batch.Count > 0)
                    await WriteAsync(batch, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                StorageLog.LootFailed(_log, exception);
            }

            batch.Clear();

            foreach (var written in waiting)
                written.SetResult();

            waiting.Clear();
        }
    }

    private void OnKept(CharacterKey character, LootRecord record)
    {
        _queue.Writer.TryWrite((character, record, null));
    }

    private async Task WriteAsync(List<KeptLoot> batch, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            context.Loots.AddRange(batch);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
