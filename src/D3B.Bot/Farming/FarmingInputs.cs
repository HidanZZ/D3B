namespace D3B.Bot.Farming;

/// <summary>What a farming forecast assumes: how many fights, the character's prospecting, its bonus to drops and the monsters' grade (D598).</summary>
public sealed record FarmingInputs
{
    /// <summary>The fights counted when none is said.</summary>
    public const int DefaultFights = 1_000;

    /// <summary>The prospecting a character has with no equipment, which the game gives every one.</summary>
    public const int BaseProspecting = 100;

    /// <summary>Gets how many fights, each against a group holding exactly one of the monster.</summary>
    public int Fights { get; init; } = DefaultFights;

    /// <summary>Gets the character's prospecting.</summary>
    public int Prospecting { get; init; } = BaseProspecting;

    /// <summary>Gets the bonus to drops, in percent, such as a challenge's or an event's.</summary>
    public double BonusPercent { get; init; }

    /// <summary>Gets the monsters' grade, 1 first, or <see langword="null"/> for the average of the drop's grades.</summary>
    public int? Grade { get; init; }
}
