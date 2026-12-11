using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using D3B.Bot.Characters;

namespace D3B.Bot.Fights;

/// <summary>Every fight's loot of the host's characters, oldest first, kept across runs (D624).</summary>
/// <remarks>
/// One per host, which <see cref="Runtime.Bots"/> holds and each bot records into as its fight ends, and D3B's database keeps
/// from one run to the next. Safe across threads: the relay's read loops record, the app reads.
/// </remarks>
public sealed class LootHistory : ILootHistory
{
    /// <summary>The characteristic of prospecting, as the client numbers it.</summary>
    public const int Prospecting = 48;

    private readonly ConcurrentDictionary<CharacterKey, ImmutableList<LootRecord>> _records = new();

    /// <inheritdoc/>
    public event EventHandler<CharacterKey>? Recorded;

    /// <summary>Raised with the character and its fight when one is recorded, not when one is remembered (<see cref="Remember"/>).</summary>
    /// <remarks>Raised on the thread that recorded it, a relay's read loop: a handler must not wait.</remarks>
    public event Action<CharacterKey, LootRecord>? Kept;

    /// <inheritdoc/>
    [SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "The name the craft and farming pages share (D624); no Visual Basic implements it.")]
    public IReadOnlyList<LootRecord> Of(CharacterKey character)
    {
        return _records.TryGetValue(character, out var records) ? records : [];
    }

    /// <summary>Takes back a fight recorded before, such as what the database kept, in the order of its end, without raising an event.</summary>
    /// <param name="character">The character that fought.</param>
    /// <param name="record">The fight.</param>
    public void Remember(CharacterKey character, LootRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        Add(character, record);
    }

    /// <summary>Records a fight that just ended.</summary>
    /// <param name="character">The character that fought.</param>
    /// <param name="record">The fight.</param>
    public void Record(CharacterKey character, LootRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        Add(character, record);
        Kept?.Invoke(character, record);
        Recorded?.Invoke(this, character);
    }

    private void Add(CharacterKey character, LootRecord record)
    {
        _records.AddOrUpdate(
            character,
            static (_, record) => [record],
            static (_, records, record) =>
            {
                // Mostly at the end: a fight ends after those before it.
                var index = records.Count;

                while (index > 0 && records[index - 1].At > record.At)
                    index--;

                return records.Insert(index, record);
            },
            record);
    }
}
