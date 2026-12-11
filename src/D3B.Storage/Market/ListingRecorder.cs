using System.Collections.Immutable;
using System.Globalization;
using System.Threading.Channels;
using D3B.Bot.Market;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Market;

/// <summary>Keeps the equipment items' objects the host's bots saw listed, by server and item, so that the next run knows them from its start (D632).</summary>
/// <remarks>
/// As the histories are kept (D627): read back before the host starts, a listing recorded on a relay's read loop queued and
/// written by the recorder's own loop with what the host knows of it then, replacing the item's. A write that fails is
/// logged, and the bots go on knowing it until the host stops.
/// </remarks>
internal sealed class ListingRecorder : BackgroundService
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly ItemListings _listings;
    private readonly ILogger<ListingRecorder> _log;
    private readonly Channel<((int ServerId, int ItemId) Key, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<((int, int), TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    public ListingRecorder(IDbContextFactory<StorageContext> contexts, ItemListings listings, ILogger<ListingRecorder> log)
    {
        _contexts = contexts;
        _listings = listings;
        _log = log;
        _listings.Recorded += OnRecorded;
    }

    // The objects kept as text: "87654321:1200000:111=1,125=350;…".
    private static string TextOf(ImmutableArray<ListedObject> objects)
    {
        return string.Join(';', objects.Select(listed => string.Create(CultureInfo.InvariantCulture, $"{listed.Uid}:{listed.Price}:{string.Join(',', listed.Effects.Select(effect => string.Create(CultureInfo.InvariantCulture, $"{effect.EffectId}={effect.Value}")))}")));
    }

    private static ImmutableArray<ListedObject>? ObjectsOf(string text)
    {
        if (text.Length is 0)
            return [];

        var objects = ImmutableArray.CreateBuilder<ListedObject>();

        foreach (var entry in text.Split(';'))
        {
            var parts = entry.Split(':');

            // A row this version cannot read is left out: the next visit lists the item again.
            if (parts.Length is not 3
                || !int.TryParse(parts[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var uid)
                || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var price))
                return null;

            var effects = ImmutableArray.CreateBuilder<ListedEffect>();

            foreach (var pair in parts[2].Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var sides = pair.Split('=');

                if (sides.Length is not 2
                    || !int.TryParse(sides[0], NumberStyles.None, CultureInfo.InvariantCulture, out var effect)
                    || !int.TryParse(sides[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
                    return null;

                effects.Add(new ListedEffect(effect, value));
            }

            objects.Add(new ListedObject(uid, price, effects.ToImmutable()));
        }

        return objects.ToImmutable();
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>How many listings, every server's.</returns>
    public async Task<int> LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var listings = await context.Listings.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
            var read = 0;

            foreach (var listing in listings)
            {
                if (ObjectsOf(listing.Objects) is not { } objects)
                    continue;

                _listings.Remember(listing.ServerId, new ItemListing(listing.ItemId, listing.SeenAt, objects));
                read++;
            }

            return read;
        }
    }

    /// <summary>Waits until every listing recorded so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((default, written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _listings.Recorded -= OnRecorded;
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
                StorageLog.ListingsFailed(_log, exception);
            }

            batch.Clear();

            foreach (var written in waiting)
                written.SetResult();

            waiting.Clear();
        }
    }

    private void OnRecorded(int serverId, ItemListing listing)
    {
        _queue.Writer.TryWrite(((serverId, listing.ItemId), null));
    }

    private async Task WriteAsync(HashSet<(int ServerId, int ItemId)> batch, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var servers = batch.Select(key => key.ServerId).Distinct().ToList();
            var items = batch.Select(key => key.ItemId).Distinct().ToList();
            var known = await context.Listings.Where(listing => servers.Contains(listing.ServerId) && items.Contains(listing.ItemId)).ToDictionaryAsync(listing => (listing.ServerId, listing.ItemId), cancellationToken).ConfigureAwait(false);

            foreach (var key in batch)
            {
                if (_listings.Find(key.ServerId, key.ItemId) is not { } listing)
                    continue;

                if (!known.TryGetValue(key, out var learned))
                    context.Listings.Add(learned = new LearnedListing { ServerId = key.ServerId, ItemId = key.ItemId });

                learned.SeenAt = listing.SeenAt;
                learned.Objects = TextOf(listing.Objects);
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
