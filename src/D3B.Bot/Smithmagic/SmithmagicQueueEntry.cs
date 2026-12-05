namespace D3B.Bot.Smithmagic;

/// <summary>An object of a smithmagic queue: the object, by its uid, and the setup of its item it is forged with (D629).</summary>
public sealed record SmithmagicQueueEntry
{
    /// <summary>Gets the object's own id in the bags, which stays the same in and out of the workshop (D627).</summary>
    public required int ItemUid { get; init; }

    /// <summary>Gets the item, by its identifier in the client's table.</summary>
    public required int ItemId { get; init; }

    /// <summary>Gets the setup it is forged with, one of its item's (<see cref="SmithmagicSetups.Find(Guid)"/>); its item's chosen one when it is deleted.</summary>
    public Guid SetupId { get; init; }

    /// <summary>Gets where it stands.</summary>
    public SmithmagicQueueStatus Status { get; init; }
}
