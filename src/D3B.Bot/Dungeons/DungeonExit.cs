namespace D3B.Bot.Dungeons;

/// <summary>Where a dungeon profile leaves each dungeon, by the game's leave button rather than the exit's NPC (D650).</summary>
public enum DungeonExit
{
    /// <summary>Never: every room is fought, the boss's included, and the exit's NPC lets the character out.</summary>
    Never,

    /// <summary>From the boss's room, the boss not fought, in a dungeon whose table names a boss (D635, D645).</summary>
    BeforeBoss,

    /// <summary>Once a given number of the run's rooms are won, from the next before its fight (<see cref="DungeonSettings.ExitAfterRoom"/>).</summary>
    AfterRoom,
}
