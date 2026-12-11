using System.Collections.Immutable;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.App.Localization;
using D3B.App.ViewModels.Settings;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Market;
using D3B.Bot.Runtime;
using D3B.Bot.Smithmagic;
using D3B.Data;
using D3B.Data.Packs;
using D3B.Data.Texts;
using D3B.Data.World;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Characters;

/// <summary>A character's smithmagic queue: the objects of its bags smithmagic works on, which it queues each with a setup of its item, and the queue the run cycles through, one attempt an object, until each is done (D643).</summary>
/// <remarks>
/// The queue is saved per character as soon as changed, the run reads it before each attempt: an object added, moved, removed or
/// given another setup while the run goes on counts from its next attempt. Paused, the queue keeps the object it was at and goes
/// on from it; stopped, it starts again from its first object waiting.
/// </remarks>
internal sealed partial class SmithmagicQueueViewModel : ObservableObject
{
    private readonly Localizer _localizer;
    private readonly CharacterKey _key;
    private readonly Toasts? _toasts;
    private readonly Dialogs? _dialogs;
    private readonly Dictionary<int, Guid> _picked = [];
    private readonly Dictionary<int, bool> _forgeable = [];
    private GameTables? _tables;
    private GameTexts? _texts;
    private GameWorld? _world;
    private SmithmagicSetups? _setups;
    private SmithmagicQueues? _queues;
    private SmithmagicItems? _items;
    private ExoRuns? _exoRuns;
    private IItemPrices? _prices;
    private GameIcons? _icons;
    private SmithmagicTables? _smithmagic;
    private BotActor? _bot;
    private ActivityRun? _started;
    private int _setupsVersion;
    private int _queueVersion;
    private string? _cardsKey;
    private string? _rowsKey;

    /// <summary>Initializes a new instance of the <see cref="SmithmagicQueueViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="key">The character.</param>
    /// <param name="toasts">What the app says briefly, if it says.</param>
    /// <param name="dialogs">The window's dialogs, which emptying the queue is confirmed in, if the app shows them.</param>
    public SmithmagicQueueViewModel(Localizer localizer, CharacterKey key, Toasts? toasts = null, Dialogs? dialogs = null)
    {
        _localizer = localizer;
        _key = key;
        _toasts = toasts;
        _dialogs = dialogs;
    }

    /// <summary>Gets or sets what opens the editor on an object's setup: its item, its uid, and the setup, or <see langword="null"/> for its item's chosen one.</summary>
    public Action<int, int, Guid?>? EditSetup { get; set; }

    /// <summary>Gets the objects of the bags smithmagic works on that the search and the type keep.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoMatch))]
    public partial IReadOnlyList<InventoryCardViewModel> Cards { get; private set; } = [];

    /// <summary>Gets or sets the search: a part of the item's or its set's name.</summary>
    [ObservableProperty]
    public partial string Filter { get; set; } = "";

    /// <summary>Gets the types of the objects listed, all of them first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OptionViewModel> Types { get; private set; } = [];

    /// <summary>Gets or sets the type the list keeps.</summary>
    [ObservableProperty]
    public partial OptionViewModel? ChosenType { get; set; }

    /// <summary>Gets the object whose card is open, its effects listed.</summary>
    [ObservableProperty]
    public partial InventoryCardViewModel? SelectedCard { get; private set; }

    /// <summary>Gets the queue's objects, in its order.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRows), nameof(ShowsNoRows))]
    [NotifyCanExecuteChangedFor(nameof(ClearCommand))]
    public partial IReadOnlyList<QueueRowViewModel> Rows { get; private set; } = [];

    /// <summary>Gets how many objects the queue holds, said.</summary>
    [ObservableProperty]
    public partial string Total { get; private set; } = "";

    /// <summary>Gets how many are done, said.</summary>
    [ObservableProperty]
    public partial string DoneCount { get; private set; } = "";

    /// <summary>Gets the kamas their runes cost so far, said (D641).</summary>
    [ObservableProperty]
    public partial string Kamas { get; private set; } = "";

    /// <summary>Gets whether a run plays the queue.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PauseCommand), nameof(StopCommand))]
    public partial bool IsRunning { get; private set; }

    /// <summary>Gets whether the queue was paused, to go on from the object it was at.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    public partial bool IsPaused { get; private set; }

    /// <summary>Gets whether a run of the queue may start now.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    public partial bool CanStart { get; private set; }

    /// <summary>Gets what starting does, or why it cannot now.</summary>
    [ObservableProperty]
    public partial string StartTip { get; private set; } = "";

    /// <summary>Gets whether the bags were read: before the character connects, they are not.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsNoInventory), nameof(ShowsNoEquipment), nameof(HasNoMatch), nameof(ShowsCards))]
    public partial bool HasInventory { get; private set; }

    /// <summary>Gets whether the bags hold an object smithmagic works on.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsNoEquipment), nameof(HasNoMatch), nameof(ShowsCards))]
    public partial bool HasEquipment { get; private set; }

    /// <summary>Gets whether the queue holds an object.</summary>
    public bool HasRows => Rows.Count > 0;

    /// <summary>Gets whether the queue says it is empty.</summary>
    public bool ShowsNoRows => Rows.Count == 0;

    /// <summary>Gets whether the inventory says the bags are not read yet.</summary>
    public bool ShowsNoInventory => !HasInventory;

    /// <summary>Gets whether the inventory says the bags hold nothing smithmagic works on.</summary>
    public bool ShowsNoEquipment => HasInventory && !HasEquipment;

    /// <summary>Gets whether the list shows objects, the search and the type keeping some.</summary>
    public bool ShowsCards => HasInventory && HasEquipment;

    /// <summary>Gets whether the search and the type keep none of the objects.</summary>
    public bool HasNoMatch => ShowsCards && Cards.Count == 0;

    /// <summary>Gets the start button's text: going on when paused.</summary>
    public string StartText => IsPaused ? _localizer["QueueResume"] : _localizer["QueueStart"];

    /// <summary>Reads the character's bags and queue again.</summary>
    /// <param name="services">The host's services while it runs, else <see langword="null"/>: what was shown stays.</param>
    /// <param name="bot">The character's bot.</param>
    public void Refresh(IServiceProvider? services, BotViewModel bot)
    {
        ArgumentNullException.ThrowIfNull(bot);

        if (services is not null && _tables is null)
        {
            _tables = services.GetService<GameTables>();
            _texts = services.GetService<GameTexts>();
            _world = services.GetService<GameWorld>();
            _setups = services.GetService<SmithmagicSetups>();
            _queues = services.GetService<SmithmagicQueues>();
            _items = services.GetService<SmithmagicItems>();
            _exoRuns = services.GetService<ExoRuns>();
            _prices = services.GetService<IItemPrices>();
            _icons = GameIcons.Of(_tables);

            // Changed from the app and the bots' threads alike: the lists are made again on the next read.
            if (_setups is not null)
                _setups.Changed += (_, _) => Interlocked.Increment(ref _setupsVersion);

            if (_queues is not null)
                _queues.Changed += (_, key) =>
                {
                    if (key == _key)
                        Interlocked.Increment(ref _queueVersion);
                };
        }

        if (_tables is null || _setups is null || _queues is null)
            return;

        _smithmagic ??= new SmithmagicTables(_tables);
        _bot = bot.Bot;

        var state = bot.Bot.State;
        var queue = _queues.Of(_key);
        var run = bot.Bot.Activity is { IsOver: false, Activity.Playing: SmithmagicActivity playing } current && (playing.PlaysQueue || current == _started) ? playing : null;
        var says = new GameTextFormatter(_localizer, _world, _texts, _tables);

        IsRunning = run is not null;
        IsPaused = !IsRunning && queue.Paused;
        OnPropertyChanged(nameof(StartText));
        HasInventory = state.Inventory.Count > 0;
        RefreshCards(state, queue, says);
        RefreshRows(state, queue, run?.QueueItemUid ?? (IsRunning ? queue.Current : null), says);
        AllowStart(bot.Bot, queue);
    }

    /// <summary>Gives an object of the queue another setup of its item, from its next attempt.</summary>
    /// <param name="uid">The object.</param>
    /// <param name="setupId">The setup.</param>
    public void Choose(int uid, Guid setupId)
    {
        _queues?.Update(_key, queue => queue.With(uid, entry => entry with { SetupId = setupId }));
    }

    /// <summary>Moves an object of the queue up or down.</summary>
    /// <param name="uid">The object.</param>
    /// <param name="by">How many places, down when above 0.</param>
    public void Move(int uid, int by)
    {
        _queues?.Update(_key, queue => queue.Find(uid) is { } entry ? queue.Move(uid, queue.Entries.IndexOf(entry) + by) : queue);
    }

    /// <summary>Moves an object of the queue to a place, as a drag drops it.</summary>
    /// <param name="uid">The object.</param>
    /// <param name="index">Its new place, from 0.</param>
    public void MoveTo(int uid, int index)
    {
        _queues?.Update(_key, queue => queue.Move(uid, index));
    }

    /// <summary>Takes an object out of the queue.</summary>
    /// <param name="uid">The object.</param>
    public void Remove(int uid)
    {
        _queues?.Update(_key, queue => queue.Remove(uid));
    }

    /// <summary>Opens the editor on an object's setup.</summary>
    /// <param name="itemId">Its item.</param>
    /// <param name="uid">The object.</param>
    /// <param name="setupId">The setup, or <see langword="null"/> for its item's chosen one, a new one when it has none.</param>
    public void Edit(int itemId, int uid, Guid? setupId)
    {
        EditSetup?.Invoke(itemId, uid, setupId);
    }

    private void RefreshCards(CharacterState state, SmithmagicQueueState queue, GameTextFormatter says)
    {
        var stacks = state.Inventory.Values.Where(stack => !stack.IsWorn && Forgeable(stack.ItemId)).ToList();
        var types = stacks.Select(stack => TypeOf(stack.ItemId)).Distinct().ToList();
        var typeId = ChosenType?.Value is int chosen ? chosen : 0;

        HasEquipment = stacks.Count > 0;

        // Made again only when the objects, their effects, the setups, the queue, the search or the language changed: read every 250 ms.
        var key = string.Join(';', stacks.Select(stack => $"{stack.Uid}:{stack.ItemId}:{EffectsKey(stack.Effects)}"))
            + $"|{Volatile.Read(ref _setupsVersion)}|{Volatile.Read(ref _queueVersion)}|{Filter}|{typeId}|{_localizer.Culture.Name}";

        if (key == _cardsKey)
            return;

        _cardsKey = key;

        var compare = StringComparer.Create(_localizer.Culture, true);
        IReadOnlyList<OptionViewModel> typeOptions = [new OptionViewModel(0, _localizer["QueueAllTypes"]), .. types.Select(type => new OptionViewModel(type, says.ItemType(type))).OrderBy(option => option.Name, compare)];

        if (!typeOptions.Select(option => (option.Value, option.Name)).SequenceEqual(Types.Select(option => (option.Value, option.Name))))
        {
            Types = typeOptions;
            ChosenType = typeOptions.FirstOrDefault(option => (int)option.Value == typeId) ?? typeOptions[0];
        }

        var filter = Filter.Trim();
        var selected = SelectedCard?.Uid;
        var cards = stacks
            .Where(stack => typeId == 0 || TypeOf(stack.ItemId) == typeId)
            .Select(stack => (Stack: stack, Card: CardOf(stack.ItemId, stack.Effects, says)))
            .Where(pair => filter.Length == 0 || pair.Card.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase) || pair.Card.SetName.Contains(filter, StringComparison.CurrentCultureIgnoreCase))
            .OrderBy(pair => says.ItemType(TypeOf(pair.Stack.ItemId)), compare)
            .ThenByDescending(pair => LevelOf(pair.Stack.ItemId))
            .ThenBy(pair => pair.Card.Name, compare)
            .ThenBy(pair => pair.Stack.Uid)
            .Select(pair => InventoryCardOf(pair.Stack, pair.Card, queue))
            .ToList();

        Cards = cards;
        SelectedCard = cards.FirstOrDefault(card => card.Uid == selected);

        if (SelectedCard is { } open)
            open.IsOpen = true;
    }

    /// <summary>Opens an object's card, the one open before closed; closes it when it is the one open.</summary>
    /// <param name="card">The object.</param>
    public void Open(InventoryCardViewModel card)
    {
        ArgumentNullException.ThrowIfNull(card);

        var open = SelectedCard == card ? null : card;

        if (SelectedCard is { } before)
            before.IsOpen = false;

        SelectedCard = open;

        if (open is not null)
            open.IsOpen = true;
    }

    private InventoryCardViewModel InventoryCardOf(InventoryItem stack, ItemCardViewModel card, SmithmagicQueueState queue)
    {
        var setups = SetupOptions(stack.ItemId);

        // The item's setup picked for it before, else the one used last: its chosen one.
        var picked = _picked.TryGetValue(stack.Uid, out var id) ? id : _setups!.Find(stack.ItemId)?.Id;
        var made = new InventoryCardViewModel(stack.Uid, stack.ItemId, card, Add, Create, Open)
        {
            Setups = setups,
            IsQueued = queue.Find(stack.Uid) is not null,
            QueuedSetup = queue.Find(stack.Uid) is { } queued ? setups.FirstOrDefault(option => (Guid)option.Value == queued.SetupId)?.Name ?? "" : "",
        };

        made.ChosenSetup = setups.FirstOrDefault(option => (Guid)option.Value == picked) ?? (setups.Count > 0 ? setups[^1] : null);
        made.PropertyChanged += (_, changed) =>
        {
            if (changed.PropertyName == nameof(InventoryCardViewModel.ChosenSetup) && made.ChosenSetup is { } option)
                _picked[made.Uid] = (Guid)option.Value;
        };

        return made;
    }

    private void RefreshRows(CharacterState state, SmithmagicQueueState queue, int? running, GameTextFormatter says)
    {
        // The object in the workshop has its lines as forged, the others as the bags hold them.
        ImmutableArray<ForgeEffect> EffectsOf(SmithmagicQueueEntry entry)
        {
            return state.Workshop?.Item is { } held && held.InstanceId == entry.ItemUid ? held.Effects
                : state.Inventory.TryGetValue(entry.ItemUid, out var stack) ? stack.Effects
                : [];
        }

        var key = string.Join(';', queue.Entries.Select(entry => $"{entry.ItemUid}:{entry.SetupId}:{entry.Status}:{EffectsKey(EffectsOf(entry))}"))
            + $"|{running}|{IsRunning}|{Volatile.Read(ref _setupsVersion)}|{_items?.Version}|{_localizer.Culture.Name}";

        if (key == _rowsKey)
            return;

        _rowsKey = key;

        var culture = _localizer.Culture;
        var count = queue.Entries.Length;
        var spent = 0L;
        var rows = new List<QueueRowViewModel>(count);

        for (var index = 0; index < count; index++)
        {
            var entry = queue.Entries[index];
            var effects = EffectsOf(entry);
            var setups = SetupOptions(entry.ItemId);
            var setup = _setups!.Find(entry.SetupId) is { } own && own.ItemId == entry.ItemId ? own : _setups.Find(entry.ItemId);
            var totals = _items?.Find(new SmithmagicItemKey(entry.ItemUid, entry.ItemId));
            var (reached, aimed) = ReachedOf(entry.ItemId, effects, setup);

            spent += totals?.KamasSpent ?? 0;
            rows.Add(new QueueRowViewModel(this, entry.ItemUid, entry.ItemId, CardOf(entry.ItemId, effects, says), setups, setups.FirstOrDefault(option => (Guid)option.Value == setup?.Id))
            {
                Place = (index + 1).ToString(culture),
                Reached = setup is null ? _localizer["QueueNoSetup"] : _localizer.Format("LinesReached", reached, aimed),
                IsAllReached = setup is not null && reached == aimed,
                Figures = FiguresOf(totals),
                IsRunning = entry.ItemUid == running && entry.Status is SmithmagicQueueStatus.Waiting,
                IsDone = entry.Status is SmithmagicQueueStatus.Done,
                IsMissing = entry.Status is SmithmagicQueueStatus.Missing,
                Status = entry.Status switch
                {
                    SmithmagicQueueStatus.Done => _localizer["QueueStatusDone"],
                    SmithmagicQueueStatus.Missing => _localizer["QueueStatusMissing"],
                    _ when entry.ItemUid == running => _localizer["QueueStatusRunning"],
                    _ => _localizer["QueueStatusWaiting"],
                },
                CanMoveUp = index > 0,
                CanMoveDown = index < count - 1,
            });
        }

        Rows = rows;
        Total = _localizer.Plural("QueueTotal", count);
        DoneCount = _localizer.Format("QueueDoneCount", queue.Entries.Count(entry => entry.Status is SmithmagicQueueStatus.Done), count);
        Kamas = _localizer.Format("KamasAmount", spent);
    }

    // How many of the setup's lines, those it does not ignore, the object's values reached.
    private (int Reached, int Aimed) ReachedOf(int itemId, ImmutableArray<ForgeEffect> effects, SmithmagicSetup? setup)
    {
        if (setup is null)
            return (0, 0);

        var values = _smithmagic!.ValuesOf(new ForgeItem { TemplateId = itemId, InstanceId = 0, Effects = effects });
        var aimed = setup.Lines.Where(line => !line.Ignored).ToList();

        return (aimed.Count(line => values.GetValueOrDefault(line.Characteristic) >= line.Floor), aimed.Count);
    }

    private string FiguresOf(SmithmagicItemTotals? totals)
    {
        if (totals is null)
            return _localizer["QueueNoRune"];

        var parts = new List<string> { _localizer.Plural("ItemTotalsRunes", totals.Count) };

        if (totals.ExoAttempts > 0)
            parts.Add(_localizer.Plural("ItemTotalsExo", totals.ExoAttempts));

        if (totals.KamasSpent > 0)
            parts.Add(_localizer.Format("KamasAmount", totals.KamasSpent));

        return string.Join(" · ", parts);
    }

    private IReadOnlyList<OptionViewModel> SetupOptions(int itemId)
    {
        var culture = _localizer.Culture;

        return [.. _setups!.Of(itemId).Select(setup => new OptionViewModel(setup.Id, setup.Name.Length > 0 ? setup.Name : setup.DefaultName(culture)))];
    }

    // The object as the game's tooltip shows it.
    private ItemCardViewModel CardOf(int itemId, ImmutableArray<ForgeEffect> effects, GameTextFormatter says)
    {
        var natural = SmithmagicTables.RangesOf(_tables!, itemId).Select(range => range.CharacteristicId).ToHashSet();
        var lines = new List<EffectLineViewModel>();

        foreach (var effect in effects)
        {
            if (effect.Value is not { } value || effect.IsComplex || !_tables!.Effects.TryGetEffect(effect.EffectId, out var known))
                continue;

            var characteristic = _smithmagic!.EffectCharacteristics.TryGetValue(effect.EffectId, out var own) ? own : known.Characteristic;

            lines.Add(new EffectLineViewModel(says.Effect(effect.EffectId, value), _icons?.Characteristic(known.Characteristic), known.Operator == '-', !natural.Contains(characteristic)));
        }

        var level = LevelOf(itemId);
        var typeId = TypeOf(itemId);
        var summary = string.Join(" · ", lines.Take(3).Select(line => line.Text));

        if (lines.Count > 3)
            summary += " " + _localizer.Format("QueueMoreEffects", lines.Count - 3);

        return new ItemCardViewModel
        {
            Icon = _icons?.Item(itemId),
            Name = says.Item(itemId),
            Detail = $"{_localizer.Format("ItemLevel", level)} · {says.ItemType(typeId)}",
            TypeIcon = TypeIconOf(typeId),
            SetName = says.ItemSet(itemId) ?? "",
            Effects = lines,
            Summary = summary,
        };
    }

    // The type's picture: its smithmagic profession's, as no picture of the types is in the pack.
    private IImage? TypeIconOf(int typeId)
    {
        try
        {
            return _icons is not null && _tables!.Forgemagus.TryGetSkill(typeId, out var skillId) && _tables.Jobs.TryGetSkill(skillId, out var skill) ? _icons.Job(skill.JobId) : null;
        }
        catch (Exception exception) when (exception is KeyNotFoundException or PackFormatException)
        {
            return null;
        }
    }

    private bool Forgeable(int itemId)
    {
        if (!_forgeable.TryGetValue(itemId, out var forgeable))
        {
            forgeable = SmithmagicTables.RangesOf(_tables!, itemId).Count > 0 && SmithmagicWorkshops.TryGetSkill(_tables!, itemId, out _) is null;
            _forgeable[itemId] = forgeable;
        }

        return forgeable;
    }

    private int TypeOf(int itemId)
    {
        return _tables!.Items.TryGetItem(itemId, out var item) ? item.TypeId : 0;
    }

    private int LevelOf(int itemId)
    {
        return _tables!.Items.TryGetItem(itemId, out var item) ? item.Level : 0;
    }

    // An object's effects said short, so that a change of a line makes its card again.
    private static string EffectsKey(ImmutableArray<ForgeEffect> effects)
    {
        return string.Join(',', effects.Select(effect => $"{effect.EffectId}={effect.Value}"));
    }

    private void Add(InventoryCardViewModel card)
    {
        if (_queues is null || _setups is null || card.ChosenSetup?.Value is not Guid setupId)
            return;

        _queues.Update(_key, queue => queue.Add(new SmithmagicQueueEntry { ItemUid = card.Uid, ItemId = card.ItemId, SetupId = setupId }));

        // The setup used last is the one the next object of its item is offered.
        _setups.Choose(setupId);
    }

    private void Create(InventoryCardViewModel card)
    {
        Edit(card.ItemId, card.Uid, null);
    }

    private void AllowStart(BotActor bot, SmithmagicQueueState queue)
    {
        var block = !bot.IsConnected ? "QueueStartOffline"
            : bot.State.IsFighting ? "SetupStartFighting"
            : bot.IsPaused ? "SetupStartTakenOver"
            : IsRunning ? "QueueStartRunning"
            : bot.IsActing || bot.Activity is { IsOver: false } ? "SetupStartBusy"
            : queue.Entries.All(entry => entry.Status is SmithmagicQueueStatus.Done) ? "QueueStartNothing"
            : null;

        CanStart = block is null;
        StartTip = block is null ? _localizer[IsPaused ? "QueueResumeTip" : "QueueStartTip"] : _localizer[block];
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void Start()
    {
        if (_bot is not { } bot || _tables is null || _setups is null || _queues is null)
            return;

        try
        {
            _started = bot.StartActivity(new SmithmagicActivity(_tables, _setups, _prices, null, _exoRuns, _texts, _items, _queues));
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
        {
            _toasts?.Show(new Toast(_localizer.Format("SetupStartFailed", exception.Message), Tone.Danger));

            return;
        }

        IsRunning = true;
        CanStart = false;
    }

    // Paused, the queue goes on from the object it was at.
    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void Pause()
    {
        StopRun();
        _queues?.Update(_key, queue => queue with { Paused = true });
    }

    private bool CanStop => IsRunning || IsPaused;

    // Stopped, it starts again from its first object waiting.
    [RelayCommand(CanExecute = nameof(CanStop))]
    private void Stop()
    {
        StopRun();
        _queues?.Update(_key, queue => queue with { Paused = false, Current = null });
        IsPaused = false;
    }

    private void StopRun()
    {
        if (_bot?.Activity is { IsOver: false, Activity.Playing: SmithmagicActivity } run && IsRunning)
            run.Stop();

        IsRunning = false;
    }

    // A row dragged to another place, or moved by Alt and the arrows.
    [RelayCommand]
    private void Reorder(ReorderRequest request)
    {
        if (request.From >= 0 && request.From < Rows.Count)
            MoveTo(Rows[request.From].Uid, request.To);
    }

    [RelayCommand(CanExecute = nameof(HasRows))]
    private void Clear()
    {
        void Empty()
        {
            StopRun();
            _queues?.Update(_key, _ => SmithmagicQueueState.Empty);
        }

        if (_dialogs is null)
        {
            Empty();

            return;
        }

        _dialogs.Ask(new QuestionViewModel(
            _dialogs,
            _localizer["QueueClearTitle"],
            _localizer.Plural("QueueClearDetail", Rows.Count),
            _localizer["QueueClearConfirm"],
            _localizer["Cancel"],
            Empty,
            destructive: true));
    }
}
