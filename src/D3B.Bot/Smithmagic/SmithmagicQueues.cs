using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using D3B.Bot.Characters;

namespace D3B.Bot.Smithmagic;

/// <summary>The characters' smithmagic queues, a JSON file by character in a folder of the project (D643).</summary>
/// <remarks>
/// A queue is the player's own work, as an item's setups are (D617): it sits beside them, under <c>smithmagic/queues</c>, in a
/// file named by the character, <c>12-34.json</c> for account 12 and character 34. A file is read when its queue is first asked
/// for, then kept in memory; a queue saved is written aside then moved, so that it is never half written. The app changes it
/// and a run moves its cycle on, from their own threads: each change is made under one lock, on the queue as it is then.
/// </remarks>
public sealed class SmithmagicQueues
{
    private static readonly JsonSerializerOptions _json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    private readonly string _directory;
    private readonly ConcurrentDictionary<CharacterKey, SmithmagicQueueState> _queues = new();
    private readonly Lock _writing = new();

    /// <summary>Initializes a new instance of the <see cref="SmithmagicQueues"/> class.</summary>
    /// <param name="directory">The folder, made on the first save.</param>
    public SmithmagicQueues(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        _directory = directory;
    }

    /// <summary>Occurs once a character's queue changed, with the character, from the thread that changed it.</summary>
    public event EventHandler<CharacterKey>? Changed;

    /// <summary>Gets a character's queue.</summary>
    /// <param name="character">The character.</param>
    /// <returns>Its queue; an empty one when it has none, or its file does not read.</returns>
    public SmithmagicQueueState Of(CharacterKey character)
    {
        return _queues.GetOrAdd(character, Read);
    }

    /// <summary>Changes a character's queue, on the queue as it is then, and saves it.</summary>
    /// <param name="character">The character.</param>
    /// <param name="change">What changes of it.</param>
    /// <returns>The queue as saved.</returns>
    public SmithmagicQueueState Update(CharacterKey character, Func<SmithmagicQueueState, SmithmagicQueueState> change)
    {
        ArgumentNullException.ThrowIfNull(change);

        SmithmagicQueueState changed;

        lock (_writing)
        {
            var queue = Of(character);

            changed = change(queue);

            if (ReferenceEquals(changed, queue))
                return queue;

            Directory.CreateDirectory(_directory);

            var path = PathOf(character);
            var temporary = path + ".tmp";

            File.WriteAllText(temporary, JsonSerializer.Serialize(changed, _json));
            File.Move(temporary, path, true);
            _queues[character] = changed;
        }

        Changed?.Invoke(this, character);

        return changed;
    }

    private SmithmagicQueueState Read(CharacterKey character)
    {
        var path = PathOf(character);

        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<SmithmagicQueueState>(File.ReadAllText(path), _json) ?? SmithmagicQueueState.Empty : SmithmagicQueueState.Empty;
        }
        catch (Exception exception) when (exception is JsonException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            // A queue that does not read is the player's to mend: the character starts with an empty one, which a change writes over it.
            return SmithmagicQueueState.Empty;
        }
    }

    private string PathOf(CharacterKey character)
    {
        return Path.Combine(_directory, string.Create(CultureInfo.InvariantCulture, $"{character.AccountId}-{character.CharacterId}.json"));
    }
}
