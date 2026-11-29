using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace D3B.Bot.Smithmagic;

/// <summary>The items' smithmagic setups, one by item, kept as a JSON file each in a folder of the project (D590).</summary>
/// <remarks>
/// The studio keeps the player's own work, profiles, routes and behaviors, a JSON file each in the project's folder (D296); an
/// item's setup is the player's too, so it sits beside them, under <c>smithmagic</c>, named by the item: <c>8253.json</c>. Read
/// whole as the store is made, then kept in memory; a setup saved is written aside then moved, so that a file is never half
/// written. The app writes it and the bots read it, from their own threads.
/// </remarks>
public sealed class SmithmagicSetups
{
    private static readonly JsonSerializerOptions _json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    private readonly string _directory;
    private readonly ConcurrentDictionary<int, SmithmagicSetup> _setups = new();

    /// <summary>Initializes a new instance of the <see cref="SmithmagicSetups"/> class, reading the setups the folder holds.</summary>
    /// <param name="directory">The folder, made on the first save.</param>
    /// <remarks>A file that does not read is left out, and left as it is.</remarks>
    public SmithmagicSetups(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        _directory = directory;

        if (!Directory.Exists(directory))
            return;

        foreach (var path in Directory.EnumerateFiles(directory, "*.json"))
        {
            try
            {
                if (JsonSerializer.Deserialize<SmithmagicSetup>(File.ReadAllText(path), _json) is { } setup && Path.GetFileNameWithoutExtension(path) == setup.ItemId.ToString(System.Globalization.CultureInfo.InvariantCulture))
                    _setups[setup.ItemId] = setup;
            }
            catch (Exception exception) when (exception is JsonException or IOException or NotSupportedException)
            {
                // A setup that does not read is the player's to mend: the item then waits for a new one.
            }
        }
    }

    /// <summary>Writes a setup to a file of the player's, to share it or keep it aside, as the folder keeps it (D593).</summary>
    /// <param name="setup">The setup.</param>
    /// <param name="path">The file.</param>
    public static void Export(SmithmagicSetup setup, string path)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        File.WriteAllText(path, JsonSerializer.Serialize(setup, _json));
    }

    /// <summary>Reads a setup from a file written by <see cref="Export"/>, or taken from the folder.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The setup, for the item it names.</returns>
    /// <exception cref="InvalidDataException">The file holds no setup.</exception>
    public static SmithmagicSetup Import(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            return JsonSerializer.Deserialize<SmithmagicSetup>(File.ReadAllText(path), _json) is { ItemId: > 0 } setup
                ? setup
                : throw new InvalidDataException($"'{path}' holds no smithmagic setup.");
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            throw new InvalidDataException($"'{path}' holds no smithmagic setup: {exception.Message}", exception);
        }
    }

    /// <summary>Occurs once a setup was saved or deleted, from the thread that did it.</summary>
    public event EventHandler<int>? Changed;

    /// <summary>Gets every setup saved, by item.</summary>
    public IReadOnlyList<SmithmagicSetup> All => [.. _setups.Values.OrderBy(setup => setup.ItemId)];

    /// <summary>Finds an item's setup.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>Its setup as saved, or <see langword="null"/> when none is.</returns>
    public SmithmagicSetup? Find(int itemId)
    {
        return _setups.GetValueOrDefault(itemId);
    }

    /// <summary>Saves an item's setup, in place of the one it had.</summary>
    /// <param name="setup">The setup.</param>
    public void Save(SmithmagicSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);

        Directory.CreateDirectory(_directory);

        var path = PathOf(setup.ItemId);
        var temporary = path + ".tmp";

        File.WriteAllText(temporary, JsonSerializer.Serialize(setup, _json));
        File.Move(temporary, path, true);
        _setups[setup.ItemId] = setup;
        Changed?.Invoke(this, setup.ItemId);
    }

    /// <summary>Deletes an item's setup, if it has one.</summary>
    /// <param name="itemId">The item.</param>
    public void Delete(int itemId)
    {
        if (!_setups.TryRemove(itemId, out _))
            return;

        File.Delete(PathOf(itemId));
        Changed?.Invoke(this, itemId);
    }

    private string PathOf(int itemId)
    {
        return Path.Combine(_directory, itemId.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".json");
    }
}
