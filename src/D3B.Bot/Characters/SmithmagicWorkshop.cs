using D3B.Bot.Smithmagic;

namespace D3B.Bot.Characters;

/// <summary>The craft workshop the character is in, the smithmagic one among them, from its opening to the exchange's end (D615).</summary>
/// <remarks>
/// Measured on the owner's capture of 2026-11-29, client 3.7.14.18: the server sends the inventory whole as the workshop opens,
/// then says it opened; it sends the inventory whole again each time the player ticks or unticks the bank's resources, which
/// it then holds too, so that the runes the workshop may use are the inventory's stacks (<see cref="CharacterState.Inventory"/>).
/// The item the player puts in comes with its magic pool, and so does each rune applied, put in the workshop before the
/// result: the item is the first object put in, and each rune's result gives it back whole, with the pool left.
/// </remarks>
public sealed record SmithmagicWorkshop
{
    /// <summary>Gets the skill the workshop was opened with.</summary>
    public int SkillId { get; init; }

    /// <summary>Gets the item the player put in, as the server last gave it, if any.</summary>
    public ForgeItem? Item { get; init; }

    /// <summary>Gets the item's magic pool, as the server last gave it.</summary>
    public double MagicPool { get; init; }

    /// <summary>Gets how many runes' results the server gave since the workshop opened.</summary>
    public int Results { get; init; }

    /// <summary>Gets the last rune's result, if any.</summary>
    public ForgeResult? LastResult { get; init; }
}
