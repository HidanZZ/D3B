using System.Diagnostics.CodeAnalysis;
using D3B.Bot.Characters;

namespace D3B.Bot.Fights;

/// <summary>Every fight's loot of each character, kept across runs (D624).</summary>
public interface ILootHistory
{
    /// <summary>Raised with the character when one of its fights is recorded, on the thread that recorded it.</summary>
    event EventHandler<CharacterKey>? Recorded;

    /// <summary>Gets a character's fights, oldest first.</summary>
    /// <param name="character">The character.</param>
    /// <returns>Its fights, a copy, none when it never fought through D3B.</returns>
    [SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "The name the craft and farming pages share (D624); no Visual Basic implements it.")]
    IReadOnlyList<LootRecord> Of(CharacterKey character);
}
