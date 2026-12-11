using D3B.Bot.Groups;

namespace D3B.Bot.Dungeons;

/// <summary>The dungeon activity's settings: which dungeons, how the character goes there (D520, D524), and where it leaves them (D635, D650).</summary>
public sealed class DungeonSettings
{
    /// <summary>Gets or sets the dungeons, by their ids in the client's table, entered in turn in this order (D524).</summary>
    public IReadOnlyList<int> Dungeons { get; set; } = [];

    /// <summary>Gets or sets how many runs the activity makes, a dungeon left by its exit each; 0 goes on until no dungeon of the profile can be entered (D526).</summary>
    public int Runs { get; set; }

    /// <summary>Gets or sets where the character leaves each dungeon by the game's leave button, its run counted (D635, D645, D650): never, from the boss's room before its fight, or after a room.</summary>
    /// <remarks>Never by default; a profile stored before with <c>SkipBoss</c> on reads <see cref="DungeonExit.BeforeBoss"/>.</remarks>
    public DungeonExit Exit { get; set; }

    /// <summary>Gets or sets, for <see cref="DungeonExit.AfterRoom"/>, how many of the run's rooms the character wins before it leaves, from the next room before its fight (D650).</summary>
    /// <remarks>A dungeon of no more rooms than this is fought whole, its boss included.</remarks>
    public int ExitAfterRoom { get; set; } = 1;

    /// <summary>Gets or sets whether the AI tries the fights' simple challenges, those the hunts' Easy plays for (D466, D497), leaving them once the character's life falls under 40 % (D647).</summary>
    /// <remarks>Off by default; a profile stored before reads it off.</remarks>
    public bool Challenges { get; set; }

    /// <summary>Gets or sets the share of its life, in percent, the character regenerates to before each room's fight (D525).</summary>
    public int LifeShare { get; set; } = 80;

    /// <summary>Gets or sets the consumables whose buff the character keeps up, such as a drop rate's: before each room's fight, one is used when none of its alterations is active (D646).</summary>
    /// <remarks>Empty by default, the option off; a profile stored before reads it empty.</remarks>
    public IReadOnlyList<int> Consumables { get; set; } = [];

    /// <summary>Gets or sets whether the journey to the dungeon's door may teleport to a zaap.</summary>
    public bool UseZaaps { get; set; } = true;

    /// <summary>Gets or sets whether the activity never leaves for the bank on the pods and goes on full, the fights still dropping (D578).</summary>
    public bool GoOnFull { get; set; }

    /// <summary>Gets or sets whether the character keeps the equipment it carries and does not wear through every banking, whatever goes to the bank: amulets to shields, weapons, pets and mounts, Dofus and trophies (D592).</summary>
    /// <remarks>On by default, the owner's choice; a profile stored before reads it on. At a master's group's bank, its followers keep theirs too.</remarks>
    public bool KeepEquipment { get; set; } = true;

    /// <summary>Gets or sets whether the character fights as a mule: placed, ready, each turn ended at once (D579).</summary>
    public bool Mule { get; set; }

    /// <summary>Gets or sets the character's part in a party whose members each run their own D3B, such as on two PCs (D665).</summary>
    /// <remarks>Off by default; a profile stored before reads it off.</remarks>
    public GroupMode Group { get; set; }

    /// <summary>Gets or sets the leader's character name, which a follower's party and fights are of (D665).</summary>
    public string Leader { get; set; } = string.Empty;

    /// <summary>Gets or sets the minutes a leader waits for a member missing from its map before it goes on without it, until the member is back; zero never waits (D665).</summary>
    public int GroupWait { get; set; } = 5;

    /// <summary>Gets or sets whether a failed or stalled run is put in order and restarted (D519).</summary>
    public bool RestartAfterFailure { get; set; } = true;
}
