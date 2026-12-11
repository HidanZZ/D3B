using D3B.Bot.Characters;
using D3B.Bot.Runtime;
using D3B.Data.Dungeons;
using D3B.Protocol.Game;

namespace D3B.Bot.Dungeons;

/// <summary>A dungeon left from its boss's room, the boss not fought, by the game's leave button, by a character alone or each member of a group by itself (D635, D645).</summary>
/// <remarks>
/// Measured on the owner's captures of client 3.7.14.18: the boss's room is the one whose group holds a boss of the
/// dungeon's table, in all of the 139 times each room was shown (D635). The player's leave button of the map's bar sends
/// <see cref="DungeonExitRequest"/>, no field set; three times out of three the server answered 64 to 74 ms later with the
/// map of the dungeon's door, twice from the boss's room of dungeon 37 before its fight and once from its first room (D645).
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

    /// <summary>Leaves the dungeon the character is in, as the player's leave button does, and waits for it to change maps.</summary>
    /// <param name="context">The character's behavior context, in the dungeon.</param>
    /// <param name="cancellationToken">The step's token.</param>
    /// <returns><see cref="DoorOutcome.Through"/> once on another map, the dungeon's door; else <see cref="DoorOutcome.Unanswered"/>.</returns>
    public static async Task<DoorOutcome> LeaveAsync(BotContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        var mapId = context.State.MapId;

        await context.SendAsync(new DungeonExitRequest(), cancellationToken).ConfigureAwait(false);
        await context.WaitUntilAsync(state => state.MapId != mapId, context.Delays.Placed, cancellationToken).ConfigureAwait(false);

        return context.State.MapId != mapId ? DoorOutcome.Through : DoorOutcome.Unanswered;
    }
}
