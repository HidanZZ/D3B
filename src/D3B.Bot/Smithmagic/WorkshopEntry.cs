using D3B.Bot.Interactives;
using D3B.Bot.Runtime;
using D3B.Engine.Maps;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Smithmagic;

/// <summary>Opening a smithmagic workshop and putting an item in, as the player does: back from a trip to the marketplace, or at the end of the walk to one (D607, D609).</summary>
/// <remarks>
/// Measured on the first smithmagic capture of 2026-11-29: the player uses the workshop's element with its skill
/// (<see cref="InteractiveUseRequest"/>), the server opens it (<see cref="WorkshopStartedEvent"/>), then the player puts the
/// item in (<see cref="ExchangeObjectMoveRequest"/>), which the server shows in the workshop.
/// </remarks>
internal static class WorkshopEntry
{
    /// <summary>Finds the element of the character's map offering a skill, the nearest to the character.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="skillId">The workshop's skill.</param>
    /// <returns>The element, or <see langword="null"/> when the map shows none.</returns>
    public static int? ElementOf(BotContext context, int skillId)
    {
        var state = context.State;

        if (state.MapId is not { } mapId || !context.Maps.TryGet(mapId, out var map))
            return null;

        var cell = state.Cell ?? 0;
        var offering = state.Elements.Values
            .Where(element => element.TryGetEnabled(skillId, out _) && ElementUse.TryGetCell(map, element.ElementId, out _))
            .OrderBy(element => ElementUse.TryGetCell(map, element.ElementId, out var at) ? MapGeometry.Distance(cell, at) : int.MaxValue)
            .FirstOrDefault();

        return offering?.ElementId;
    }

    /// <summary>Opens the workshop, unless it is open, and puts an item of the bags in.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="elementId">The workshop's element.</param>
    /// <param name="skillId">The skill that opens it.</param>
    /// <param name="itemUid">The item's own id in the bags.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns><see langword="null"/> once the item is in, else why not.</returns>
    public static async Task<WorkshopEnd?> PutInAsync(BotContext context, int elementId, int skillId, int itemUid, CancellationToken cancellationToken)
    {
        if (context.State.Workshop is not { } open || open.SkillId != skillId)
        {
            var opened = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is WorkshopStartedEvent);

            if (await context.UseAsync(elementId, skillId, cancellationToken).ConfigureAwait(false) is not UseOutcome.Used
                || (context.State.Workshop is null && await opened.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) is null))
                return WorkshopEnd.NotOpened;

            // The client shows the workshop before the item goes in, as the player puts it.
            await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
        }

        if (!context.State.Inventory.ContainsKey(itemUid))
            return WorkshopEnd.NoItem;

        await context.SendAsync(new ExchangeObjectMoveRequest { Uid = itemUid, Quantity = 1 }, cancellationToken).ConfigureAwait(false);

        return await context.WaitUntilAsync(now => now.Workshop?.Item?.InstanceId == itemUid, context.Delays.Answer, cancellationToken).ConfigureAwait(false)
            ? null
            : WorkshopEnd.NotPut;
    }

    /// <summary>Takes the workshop's item back to the bags, the workshop left open for the next (D629).</summary>
    /// <remarks>
    /// Not measured: the bank takes an item back with a move of a negative quantity, which the workshop is asked the same way.
    /// Without the server's answer in time, the caller leaves the workshop instead, which gives the item back as measured (D609).
    /// </remarks>
    /// <param name="context">The behavior's context.</param>
    /// <param name="itemUid">The item's own id.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>Whether the workshop is empty and the item back in the bags.</returns>
    public static async Task<bool> TakeOutAsync(BotContext context, int itemUid, CancellationToken cancellationToken)
    {
        await context.SendAsync(new ExchangeObjectMoveRequest { Uid = itemUid, Quantity = -1 }, cancellationToken).ConfigureAwait(false);

        return await context.WaitUntilAsync(now => now.Workshop is { Item: null } && now.Inventory.ContainsKey(itemUid), context.Delays.Answer, cancellationToken).ConfigureAwait(false);
    }
}
