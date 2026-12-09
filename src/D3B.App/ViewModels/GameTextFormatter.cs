using D3B.App.Localization;
using D3B.Bot.Localization;
using D3B.Data;
using D3B.Data.Packs;
using D3B.Data.Texts;
using D3B.Data.World;

namespace D3B.App.ViewModels;

/// <summary>Says a module's <see cref="GameText"/> in the app's language, the game's values named from the pack (D112, D131).</summary>
/// <remarks>An item, a profession, a monster, an area, a sub-area and a characteristic by their names, a map by its coordinates; what the pack does not name, by its id.</remarks>
internal sealed class GameTextFormatter
{
    private readonly Localizer _localizer;
    private readonly GameWorld? _world;
    private readonly GameTexts? _texts;
    private readonly GameTables? _tables;

    /// <summary>Initializes a new instance of the <see cref="GameTextFormatter"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="world">The pack's world, which places the maps, if the host has one.</param>
    /// <param name="texts">The pack's texts, if the host has them.</param>
    /// <param name="tables">The pack's tables, which name the items and professions, if the host has them.</param>
    public GameTextFormatter(Localizer localizer, GameWorld? world, GameTexts? texts, GameTables? tables)
    {
        _localizer = localizer;
        _world = world;
        _texts = texts;
        _tables = tables;
    }

    /// <summary>Says a text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>It, in the app's language.</returns>
    public string Say(GameText text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var culture = _localizer.Culture;

        // French counts 0 as singular, English and Spanish as plural, as the app's own texts do.
        var one = culture.Equals(Localizer.French) ? text.Count is 0 or 1 : text.Count is 1;
        var format = text.Many is { } many && !one ? many : text.Format;

        try
        {
            return string.Format(culture, format.In(culture), [.. text.Values.Select(Name)]);
        }
        catch (FormatException)
        {
            // A module's format whose placeholders its values do not fill must not throw in the app (D91).
            return format.In(culture);
        }
    }

    /// <summary>Names a value of a text.</summary>
    /// <param name="value">The value.</param>
    /// <returns>Its name, or the number written as the app's language writes it.</returns>
    public string Name(GameTextValue value)
    {
        var culture = _localizer.Culture;

        return value.Kind switch
        {
            GameTextKind.Number => value.Id.ToString("N0", culture),
            GameTextKind.Text => value.Text ?? "",
            GameTextKind.Item => Item((int)value.Id),
            GameTextKind.Job => Job((int)value.Id),
            GameTextKind.SubArea => SubArea((int)value.Id),
            GameTextKind.Characteristic => Characteristic((int)value.Id),
            GameTextKind.Hundredths => (value.Id / 100.0).ToString("0.##", culture),
            _ => Map(value.Id),
        };
    }

    /// <summary>Names an item.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>Its name in the pack's texts, else its id.</returns>
    public string Item(int itemId)
    {
        return _tables is not null && _tables.Items.TryGetItem(itemId, out var item) && Text(item.NameId) is { } name ? name : _localizer.Format("ResourceNamed", itemId);
    }

    /// <summary>Names a type of item, such as the amulets.</summary>
    /// <param name="typeId">The type.</param>
    /// <returns>Its name in the pack's texts, else its id.</returns>
    public string ItemType(int typeId)
    {
        return _tables is not null && _tables.Items.TryGetType(typeId, out var type) && Text(type.NameId) is { } name ? name : _localizer.Format("ItemTypeNamed", typeId);
    }

    /// <summary>Names a characteristic.</summary>
    /// <param name="characteristicId">The characteristic.</param>
    /// <returns>Its name in the pack's texts, else its id.</returns>
    public string Characteristic(int characteristicId)
    {
        return _tables is not null && _tables.Characteristics.TryGetCharacteristic(characteristicId, out var characteristic) && Text(characteristic.NameId) is { } name
            ? name
            : _localizer.Format("CharacteristicNamed", characteristicId);
    }

    /// <summary>Names a monster.</summary>
    /// <param name="monsterId">The monster.</param>
    /// <returns>Its name in the pack's texts, else its id.</returns>
    public string Monster(int monsterId)
    {
        return _tables is not null && _tables.Monsters.TryGetMonster(monsterId, out var monster) && Text(monster.NameId) is { } name ? name : _localizer.Format("MonsterNamed", monsterId);
    }

    /// <summary>Names an area.</summary>
    /// <param name="areaId">The area.</param>
    /// <returns>Its name in the pack's texts, else its id.</returns>
    public string Area(int areaId)
    {
        return _world is not null && _world.Atlas.TryGetArea(areaId, out var area) && Text(area.NameId) is { } name ? name : _localizer.Format("AreaNamed", areaId);
    }

    /// <summary>Names a sub-area.</summary>
    /// <param name="subAreaId">The sub-area.</param>
    /// <returns>Its name in the pack's texts, else its id.</returns>
    public string SubAreaName(int subAreaId)
    {
        return SubArea(subAreaId);
    }

    /// <summary>Names the set an item belongs to, such as « Panoplie de Padgref ».</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>Its set's name, or <see langword="null"/> when it is in none, or the pack was written before the sets (D641).</returns>
    public string? ItemSet(int itemId)
    {
        if (_tables is null)
            return null;

        try
        {
            return _tables.ItemSets.TryGetSetOf(itemId, out var set) ? Text(set.NameId) : null;
        }
        catch (Exception exception) when (exception is KeyNotFoundException or PackFormatException)
        {
            return null;
        }
    }

    /// <summary>Says an item's effect as the game's tooltip does, such as « 246 Vitalité » or « 10% Résistance Neutre ».</summary>
    /// <param name="effectId">The effect.</param>
    /// <param name="value">Its value, as the server sent it.</param>
    /// <returns>Its line, from the effect's description in the pack's texts, else its id and value.</returns>
    public string Effect(int effectId, int value)
    {
        var culture = _localizer.Culture;

        if (_tables is null || !_tables.Effects.TryGetEffect(effectId, out var effect) || Text(effect.DescriptionId) is not { } template)
            return _localizer.Format("EffectNamed", effectId, value.ToString("N0", culture));

        return EffectTemplate.Fill(template, Math.Abs(value), culture);
    }

    private string Job(int jobId)
    {
        return _tables is not null && _tables.Jobs.TryGetJob(jobId, out var job) && Text(job.NameId) is { } name ? name : _localizer.Format("JobNamed", jobId);
    }

    private string SubArea(int subAreaId)
    {
        return _world is not null && _world.Atlas.TryGetSubArea(subAreaId, out var subArea) && Text(subArea.NameId) is { } name ? name : _localizer.Format("SubArea", subAreaId);
    }

    private string Map(long mapId)
    {
        return _world is not null && _world.Atlas.TryGetPosition(mapId, out var position)
            ? _localizer.Format("Coordinates", position.X, position.Y)
            : _localizer.Format("MapNumber", mapId);
    }

    private string? Text(int nameId)
    {
        return _texts is not null && nameId != 0 && _texts.TryGet(_localizer.GameLanguage, nameId, out var text) ? text : null;
    }
}
