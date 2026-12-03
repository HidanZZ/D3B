using D3B.Bot.Characters;
using D3B.Bot.Inventory;
using D3B.Bot.Runtime;
using D3B.Data.Dungeons;

namespace D3B.Bot.Dungeons;

/// <summary>A dungeon left from its boss's room, the boss not fought, with an item such as the recall potion, by a character alone or each member of a group by itself (D608).</summary>
/// <remarks>
/// Measured on the owner's captures of client 3.7.14.18: the rooms of dungeon 36 hold no NPC and no element, so the client
/// offers no way out before the boss's room but an item; the boss's room is the one whose group holds a boss of the
/// dungeon's table, in all of the 139 times each room was shown. No capture holds a teleport potion used: that the server
/// answers the object's use, as food's, with the stack's quantity and moves the character to another map, is not measured.
/// </remarks>
internal static class DungeonLeave
{
    /// <summary>Tells whether the character stands in a dungeon's boss's room: a room whose groups hold one of the dungeon's bosses.</summary>
    /// <param name="state">The character.</param>
    /// <param name="dungeons">The dungeons.</param>
    /// <param name="dungeon">The dungeon.</param>
    /// <returns>Whether it does; never for a dungeon whose table names no boss.</returns>
    public static bool InBossRoom(CharacterState state, DungeonCatalog dungeons, Dungeon dungeon)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(dungeons);

        if (state.MapId is not { } mapId || !dungeons.RoomsOf(dungeon).Contains(mapId))
            return false;

        var bosses = dungeons.BossesOf(dungeon);

        foreach (var group in state.MonsterGroups.Values)
        {
            foreach (var monster in group.Monsters)
            {
                if (bosses.Contains(monster.MonsterId))
                    return true;
            }
        }

        return false;
    }

    /// <summary>Gets the stack the character leaves with: of the first item it carries, the stack of the lowest id.</summary>
    /// <param name="state">The character.</param>
    /// <param name="items">The items, in the order of preference.</param>
    /// <returns>The stack; none when it carries none of them.</returns>
    public static InventoryItem? StackOf(CharacterState state, IReadOnlyList<int> items)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(items);

        foreach (var item in items)
        {
            InventoryItem? found = null;

            foreach (var stack in state.Inventory.Values)
            {
                if (stack.ItemId == item && !stack.IsWorn && stack.Quantity > 0 && (found is null || stack.Uid < found.Uid))
                    found = stack;
            }

            if (found is not null)
                return found;
        }

        return null;
    }

    /// <summary>Uses a stack's item and waits for the character to change maps.</summary>
    /// <param name="context">The character's behavior context, in the dungeon.</param>
    /// <param name="stack">The stack of the item it leaves with.</param>
    /// <param name="cancellationToken">The step's token.</param>
    /// <returns><see cref="DoorOutcome.Through"/> once on another map; <see cref="DoorOutcome.Refused"/> when the server refused the use; else <see cref="DoorOutcome.Unanswered"/>.</returns>
    public static async Task<DoorOutcome> LeaveAsync(BotContext context, InventoryItem stack, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(stack);

        var mapId = context.State.MapId;
        var used = await context.UseObjectAsync(stack.Uid, cancellationToken).ConfigureAwait(false);

        if (used is ObjectUseOutcome.Refused)
            return DoorOutcome.Refused;

        if (used is ObjectUseOutcome.NotCarried or ObjectUseOutcome.Busy)
            return DoorOutcome.Unanswered;

        // Unmeasured: the new map may come before the stack's quantity, or without it, so the map is waited for whatever the answer.
        if (context.State.MapId == mapId)
            await context.WaitUntilAsync(state => state.MapId != mapId, context.Delays.Placed, cancellationToken).ConfigureAwait(false);

        return context.State.MapId != mapId ? DoorOutcome.Through : DoorOutcome.Unanswered;
    }
}
