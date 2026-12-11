using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace D3B.Bot.Smithmagic;

/// <summary>The items' smithmagic setups, several by item, each named, kept as a JSON file by item in a folder of the project (D617, D643).</summary>
/// <remarks>
/// <para>
/// The studio keeps the player's own work, profiles, routes and behaviors, a JSON file each in the project's folder (D296); an
/// item's setups are the player's too, so they sit beside them, under <c>smithmagic</c>, in a file named by the item:
/// <c>8253.json</c>, which holds its setups and the one chosen last. Read whole as the store is made, then kept in memory; a
/// file saved is written aside then moved, so that it is never half written. The app writes it and the bots read it, from their
/// own threads.
/// </para>
/// <para>
/// A file written before D643 holds one setup alone: it is read as the item's first setup, given an id and named from its run,
/// « Exo PM » or « Standard », and written again at once in the new shape, so that the id a queue names it by holds.
/// </para>
/// </remarks>
public sealed class SmithmagicSetups
{
    private static readonly JsonSerializerOptions _json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    private readonly string _directory;
    private readonly ConcurrentDictionary<int, ItemSetups> _items = new();
    private readonly Lock _writing = new();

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
                if (!int.TryParse(Path.GetFileNameWithoutExtension(path), NumberStyles.None, CultureInfo.InvariantCulture, out var itemId) || Read(File.ReadAllText(path), itemId) is not { } read)
                    continue;

                _items[itemId] = read.Setups;

                // A setup written before D643 is given its id and name for good, so that a queue keeps naming it.
                if (read.Migrated)
                    Write(itemId, read.Setups);
            }
            catch (Exception exception) when (exception is JsonException or IOException or NotSupportedException or UnauthorizedAccessException)
            {
                // A setup that does not read is the player's to mend: the item then waits for a new one.
            }
        }
    }

    /// <summary>Occurs once a setup was saved, chosen, renamed or deleted, with its item, from the thread that did it.</summary>
    public event EventHandler<int>? Changed;

    /// <summary>Gets every setup saved, by item, each item's in the order they were made.</summary>
    public IReadOnlyList<SmithmagicSetup> All => [.. _items.OrderBy(item => item.Key).SelectMany(item => item.Value.Setups)];

    /// <summary>Writes a setup to a file of the player's, to share it or keep it aside (D620).</summary>
    /// <param name="setup">The setup.</param>
    /// <param name="path">The file.</param>
    public static void Export(SmithmagicSetup setup, string path)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        File.WriteAllText(path, JsonSerializer.Serialize(setup, _json));
    }

    /// <summary>Reads a setup from a file written by <see cref="Export"/>, before D643 too, as a new setup of its item: an id of its own, and its name, or one made from its run.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The setup, for the item it names.</returns>
    /// <exception cref="InvalidDataException">The file holds no setup.</exception>
    public static SmithmagicSetup Import(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            return JsonSerializer.Deserialize<SmithmagicSetup>(File.ReadAllText(path), _json) is { ItemId: > 0 } setup
                ? setup with { Id = Guid.NewGuid(), Name = NameOf(setup) }
                : throw new InvalidDataException($"'{path}' holds no smithmagic setup.");
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            throw new InvalidDataException($"'{path}' holds no smithmagic setup: {exception.Message}", exception);
        }
    }

    // The name a setup is given when it has none: its run's, in the app's language.
    private static string NameOf(SmithmagicSetup setup)
    {
        return string.IsNullOrWhiteSpace(setup.Name) ? setup.DefaultName(CultureInfo.CurrentUICulture) : setup.Name.Trim();
    }

    private static (ItemSetups Setups, bool Migrated)? Read(string json, int itemId)
    {
        using var document = JsonDocument.Parse(json);

        // Before D643, a file held one setup, its lines at its root.
        if (!document.RootElement.TryGetProperty(nameof(ItemSetupsFile.Setups), out _))
        {
            return document.RootElement.Deserialize<SmithmagicSetup>(_json) is { } alone && alone.ItemId == itemId
                ? (new ItemSetups([alone with { Id = alone.Id == Guid.Empty ? Guid.NewGuid() : alone.Id, Name = NameOf(alone) }], null), true)
                : null;
        }

        if (document.RootElement.Deserialize<ItemSetupsFile>(_json) is not { ItemId: var id } file || id != itemId)
            return null;

        var named = file.Setups.Where(setup => setup.ItemId == itemId).ToList();
        var migrated = named.Exists(setup => setup.Id == Guid.Empty || string.IsNullOrWhiteSpace(setup.Name));
        ImmutableArray<SmithmagicSetup> setups = [.. named.Select(setup => setup with { Id = setup.Id == Guid.Empty ? Guid.NewGuid() : setup.Id, Name = NameOf(setup) })];

        return setups.IsEmpty ? null : (new ItemSetups(setups, file.Chosen), migrated);
    }

    /// <summary>Gets an item's setups, in the order they were made.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>Its setups; none when none is saved.</returns>
    public IReadOnlyList<SmithmagicSetup> Of(int itemId)
    {
        return _items.TryGetValue(itemId, out var item) ? item.Setups : [];
    }

    /// <summary>Finds an item's setup chosen last: the one a run on it reads, and a queued object is given first.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>Its setup as saved, the one chosen or saved last, or <see langword="null"/> when none is.</returns>
    public SmithmagicSetup? Find(int itemId)
    {
        return _items.TryGetValue(itemId, out var item) ? item.ChosenSetup : null;
    }

    /// <summary>Finds a setup by its id.</summary>
    /// <param name="id">The setup's id.</param>
    /// <returns>It as saved, or <see langword="null"/> when no item has it any longer.</returns>
    public SmithmagicSetup? Find(Guid id)
    {
        foreach (var item in _items.Values)
        {
            foreach (var setup in item.Setups)
            {
                if (setup.Id == id)
                    return setup;
            }
        }

        return null;
    }

    /// <summary>Saves a setup, in place of the one of its id, and makes it its item's chosen one.</summary>
    /// <param name="setup">The setup. Without an id, it takes the place of its item's chosen setup, its id and name kept, or is its item's first.</param>
    /// <returns>The setup as saved, its id and name given.</returns>
    public SmithmagicSetup Save(SmithmagicSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);

        lock (_writing)
        {
            var item = _items.GetValueOrDefault(setup.ItemId) ?? new ItemSetups([], null);
            var replaced = setup.Id == Guid.Empty ? item.ChosenSetup : item.Setups.FirstOrDefault(saved => saved.Id == setup.Id);
            var saved = setup with
            {
                Id = setup.Id == Guid.Empty ? replaced?.Id ?? Guid.NewGuid() : setup.Id,
                Name = string.IsNullOrWhiteSpace(setup.Name) && replaced is not null ? replaced.Name : NameOf(setup),
            };
            var index = item.Setups.IndexOf(replaced!);
            var setups = replaced is null ? item.Setups.Add(saved) : item.Setups.SetItem(index, saved);

            Store(setup.ItemId, new ItemSetups(setups, saved.Id));

            return saved;
        }
    }

    /// <summary>Makes a setup its item's chosen one, which a run on the item reads.</summary>
    /// <param name="id">The setup's id.</param>
    public void Choose(Guid id)
    {
        lock (_writing)
        {
            if (Find(id) is not { } setup || _items[setup.ItemId] is not { } item || item.Chosen == id)
                return;

            Store(setup.ItemId, item with { Chosen = id });
        }
    }

    /// <summary>Renames a setup.</summary>
    /// <param name="id">The setup's id.</param>
    /// <param name="name">Its new name; an empty one is refused.</param>
    /// <returns>Whether it was renamed.</returns>
    public bool Rename(Guid id, string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (string.IsNullOrWhiteSpace(name))
            return false;

        lock (_writing)
        {
            if (Find(id) is not { } setup)
                return false;

            var item = _items[setup.ItemId];

            Store(setup.ItemId, item with { Setups = item.Setups.Replace(setup, setup with { Name = name.Trim() }) });

            return true;
        }
    }

    /// <summary>Deletes a setup; its item's chosen one is then its first left.</summary>
    /// <param name="id">The setup's id.</param>
    public void Delete(Guid id)
    {
        lock (_writing)
        {
            if (Find(id) is not { } setup)
                return;

            var item = _items[setup.ItemId];
            var left = item.Setups.Remove(setup);

            if (left.IsEmpty)
            {
                Delete(setup.ItemId);

                return;
            }

            Store(setup.ItemId, new ItemSetups(left, item.Chosen == id ? null : item.Chosen));
        }
    }

    /// <summary>Deletes every setup of an item.</summary>
    /// <param name="itemId">The item.</param>
    public void Delete(int itemId)
    {
        lock (_writing)
        {
            if (!_items.TryRemove(itemId, out _))
                return;

            File.Delete(PathOf(itemId));
        }

        Changed?.Invoke(this, itemId);
    }

    private void Store(int itemId, ItemSetups item)
    {
        Write(itemId, item);
        _items[itemId] = item;
        Changed?.Invoke(this, itemId);
    }

    private void Write(int itemId, ItemSetups item)
    {
        Directory.CreateDirectory(_directory);

        var path = PathOf(itemId);
        var temporary = path + ".tmp";

        File.WriteAllText(temporary, JsonSerializer.Serialize(new ItemSetupsFile { ItemId = itemId, Chosen = item.ChosenSetup?.Id, Setups = [.. item.Setups] }, _json));
        File.Move(temporary, path, true);
    }

    private string PathOf(int itemId)
    {
        return Path.Combine(_directory, itemId.ToString(CultureInfo.InvariantCulture) + ".json");
    }

    // An item's setups in memory, replaced whole: the one chosen, else its first.
    private sealed record ItemSetups(ImmutableArray<SmithmagicSetup> Setups, Guid? Chosen)
    {
        public SmithmagicSetup? ChosenSetup => Setups.FirstOrDefault(setup => setup.Id == Chosen) ?? (Setups.IsEmpty ? null : Setups[0]);
    }

    // An item's file, as D643 writes it.
    private sealed record ItemSetupsFile
    {
        public int ItemId { get; init; }

        public Guid? Chosen { get; init; }

        public List<SmithmagicSetup> Setups { get; init; } = [];
    }
}
