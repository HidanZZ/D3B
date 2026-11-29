using CommunityToolkit.Mvvm.ComponentModel;
using D3B.Bot.Settings;
using D3B.Bot.Smithmagic;

namespace D3B.App.ViewModels.Settings;

/// <summary>An item's lines as smithmagic raises them: a row each, its natural range, its value now and what the run does of it (D590).</summary>
/// <remarks>
/// The rows are the lines of the item the setting is sought within that a rune raises, as the pack gives them; a line the
/// profile does not name shows its default, the middle of its range. A line's value now is the one a bot's workshop holds,
/// when one holds the item. A change writes every row, so that the profile names each line it shows.
/// </remarks>
internal sealed partial class RuneLinesFieldViewModel : SettingFieldViewModel
{
    private int? _item;

    /// <summary>Gets the item's lines.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRows))]
    public partial IReadOnlyList<RuneLineRowViewModel> Rows { get; private set; } = [];

    /// <summary>Gets what the table says while it has no row: that the item is to be chosen, or has no line.</summary>
    [ObservableProperty]
    public partial string Empty { get; private set; } = "";

    /// <summary>Gets where the lines' values now come from, a bot's workshop, or that none holds the item.</summary>
    [ObservableProperty]
    public partial string CurrentNote { get; private set; } = "";

    /// <summary>Gets whether the item has lines to show.</summary>
    public bool HasRows => Rows.Count > 0;

    /// <inheritdoc/>
    public override bool IsWide => true;

    /// <inheritdoc/>
    public override bool IsTable => true;

    /// <summary>Initializes a new instance of the <see cref="RuneLinesFieldViewModel"/> class.</summary>
    /// <param name="definition">The setting.</param>
    /// <param name="editor">The editor it belongs to.</param>
    public RuneLinesFieldViewModel(SettingDefinition definition, SettingsEditor editor)
        : base(definition, editor)
    {
        _item = editor.WithinOf(definition);
        Quiet(Read);
    }

    /// <inheritdoc/>
    public override void Relabel()
    {
        base.Relabel();
        Quiet(Read);
    }

    /// <inheritdoc/>
    protected override void RefreshOptions()
    {
        var item = Editor.WithinOf(Definition);

        if (item == _item)
            return;

        _item = item;
        Read();
    }

    private void Read()
    {
        var localizer = Editor.Localizer;

        if (_item is not { } item)
        {
            Rows = [];
            Empty = localizer["RuneLinesChooseItem"];
            CurrentNote = "";

            return;
        }

        if (Editor.Tables is not { } tables)
        {
            Rows = [];
            Empty = localizer["NoGameData"];
            CurrentNote = "";

            return;
        }

        var smithmagic = new SmithmagicTables(tables);
        var ranges = SmithmagicTables.RangesOf(tables, item);
        var saved = ((IReadOnlyList<RuneLine>)Definition.GetValue(Draft)!).ToDictionary(line => line.Characteristic);
        var (holder, current) = CurrentOf(item, smithmagic);
        var raised = smithmagic.Catalog.Select(rune => rune.CharacteristicId).ToHashSet();

        Rows = [.. ranges.Where(range => raised.Contains(range.CharacteristicId) && range.Minimum >= 0).Select(range =>
        {
            var maximum = range.Maximum == 0 ? range.Minimum : range.Maximum;
            var line = saved.GetValueOrDefault(range.CharacteristicId) ?? SmithmagicActivity.DefaultOf(range);
            var name = Editor.Says?.Characteristic(range.CharacteristicId) ?? localizer.Format("CharacteristicNamed", range.CharacteristicId);

            return new RuneLineRowViewModel(line, name, range.Minimum, maximum, holder is null ? null : current.GetValueOrDefault(range.CharacteristicId), RowChanged);
        })];
        Empty = localizer["RuneLinesNone"];
        CurrentNote = holder is null ? localizer["RuneLinesNoWorkshop"] : localizer.Format("RuneLinesFrom", holder);
    }

    // The lines of the item a bot's workshop holds, by characteristic, read from their runes' own effects.
    private (string? Holder, Dictionary<int, int> Values) CurrentOf(int item, SmithmagicTables smithmagic)
    {
        var values = new Dictionary<int, int>();
        var bot = Editor.Bots?.All.FirstOrDefault(bot => bot.State.Workshop?.Item?.TemplateId == item);

        if (bot?.State.Workshop?.Item is not { } forged)
            return (null, values);

        var own = smithmagic.Catalog.Where(rune => rune.EffectId is not null).GroupBy(rune => rune.CharacteristicId).ToDictionary(family => family.Key, family => family.Select(rune => rune.EffectId!.Value).ToHashSet());

        foreach (var effect in forged.Effects)
        {
            if (effect.Value is { } value && smithmagic.EffectCharacteristics.TryGetValue(effect.EffectId, out var characteristic) && own.TryGetValue(characteristic, out var effects) && effects.Contains(effect.EffectId))
                values[characteristic] = value;
        }

        return (bot.State.Name, values);
    }

    private void RowChanged()
    {
        Write(Rows.Select(row => row.Line).ToArray());
    }
}
