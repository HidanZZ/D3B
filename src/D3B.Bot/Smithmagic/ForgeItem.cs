using System.Collections.Immutable;

namespace D3B.Bot.Smithmagic;

/// <summary>An item of the workshop as the server sent it: the item, its own id, its quantity and its effects (D615).</summary>
public sealed record ForgeItem
{
    /// <summary>Gets the item, by its identifier in the client's table.</summary>
    public required int TemplateId { get; init; }

    /// <summary>Gets the item's own id.</summary>
    public required int InstanceId { get; init; }

    /// <summary>Gets how many it is.</summary>
    public int Quantity { get; init; } = 1;

    /// <summary>Gets its effects, in the server's order.</summary>
    public ImmutableArray<ForgeEffect> Effects { get; init; } = [];
}
