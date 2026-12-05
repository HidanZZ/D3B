using System.Collections.Immutable;

namespace D3B.Bot.Smithmagic;

/// <summary>A character's smithmagic queue: objects of its bags, each with a setup of its item, which a run forges in turn, one attempt each, until each is done (D629).</summary>
/// <remarks>
/// An attempt is the whole run to the setup's lines for a standard setup, which leaves the object done; for an exo setup, the
/// lines brought back to their targets then one exo rune, the object done once its exo took, else the cycle goes on to the next.
/// </remarks>
public sealed record SmithmagicQueueState
{
    /// <summary>Gets an empty queue.</summary>
    public static SmithmagicQueueState Empty { get; } = new();

    /// <summary>Gets its objects, in the order the cycle takes them.</summary>
    public ImmutableArray<SmithmagicQueueEntry> Entries { get; init; } = [];

    /// <summary>Gets the object the cycle is at, by its uid, which a run started again goes on with; none before the first.</summary>
    public int? Current { get; init; }

    /// <summary>Gets whether the player paused it: the next start goes on from <see cref="Current"/>.</summary>
    public bool Paused { get; init; }

    /// <summary>Gets whether an object is still to forge.</summary>
    public bool HasWaiting => Entries.Any(entry => entry.Status is SmithmagicQueueStatus.Waiting);

    /// <summary>Finds an object.</summary>
    /// <param name="itemUid">Its uid.</param>
    /// <returns>It, or <see langword="null"/> when the queue does not hold it.</returns>
    public SmithmagicQueueEntry? Find(int itemUid)
    {
        return Entries.FirstOrDefault(entry => entry.ItemUid == itemUid);
    }

    /// <summary>Gets the queue with an object at its end, waiting; one it holds already takes the setup.</summary>
    /// <param name="entry">The object.</param>
    /// <returns>The queue.</returns>
    public SmithmagicQueueState Add(SmithmagicQueueEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var waiting = entry with { Status = SmithmagicQueueStatus.Waiting };

        return Find(entry.ItemUid) is { } held
            ? this with { Entries = Entries.Replace(held, waiting) }
            : this with { Entries = Entries.Add(waiting) };
    }

    /// <summary>Gets the queue without an object.</summary>
    /// <param name="itemUid">Its uid.</param>
    /// <returns>The queue.</returns>
    public SmithmagicQueueState Remove(int itemUid)
    {
        return Find(itemUid) is { } held
            ? this with { Entries = Entries.Remove(held), Current = Current == itemUid ? null : Current }
            : this;
    }

    /// <summary>Gets the queue with an object moved to another place.</summary>
    /// <param name="itemUid">Its uid.</param>
    /// <param name="index">Its new place, kept within the queue.</param>
    /// <returns>The queue.</returns>
    public SmithmagicQueueState Move(int itemUid, int index)
    {
        if (Find(itemUid) is not { } held)
            return this;

        var without = Entries.Remove(held);

        return this with { Entries = without.Insert(Math.Clamp(index, 0, without.Length), held) };
    }

    /// <summary>Gets the queue with an object changed.</summary>
    /// <param name="itemUid">Its uid.</param>
    /// <param name="change">What changes of it.</param>
    /// <returns>The queue.</returns>
    public SmithmagicQueueState With(int itemUid, Func<SmithmagicQueueEntry, SmithmagicQueueEntry> change)
    {
        ArgumentNullException.ThrowIfNull(change);

        return Find(itemUid) is { } held ? this with { Entries = Entries.Replace(held, change(held)) } : this;
    }

    /// <summary>Gets the object the cycle takes after one: the next waiting one in the queue's order, from its start again past its end.</summary>
    /// <param name="after">The object it leaves, by its uid, which is taken last; none to start from the queue's start.</param>
    /// <returns>The object, or <see langword="null"/> when none waits.</returns>
    public SmithmagicQueueEntry? NextAfter(int? after)
    {
        var start = after is { } uid ? Entries.IndexOf(Find(uid)!) + 1 : 0;

        for (var i = 0; i < Entries.Length; i++)
        {
            var entry = Entries[(start + i) % Entries.Length];

            if (entry.Status is SmithmagicQueueStatus.Waiting)
                return entry;
        }

        return null;
    }
}
