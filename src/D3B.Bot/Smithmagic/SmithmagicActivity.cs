using System.Collections.Immutable;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Localization;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Data;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Smithmagic;

/// <summary>Forges the item the player put in the smithmagic workshop, one rune at a time, as the DofusFM strategy chooses them (D590).</summary>
/// <remarks>
/// <para>
/// The player opens the workshop and puts the item in by hand; the activity plays in it as it finds it
/// (<see cref="PlaysInOpenDialog"/>). Each step reads the workshop, chooses a rune, applies it and waits for the server's
/// result, then tells what it did (<see cref="ResultClassifier"/>): the next step chooses again from what the item became.
/// </para>
/// <para>
/// It fails closed, as the owner's earlier tool did: a workshop it does not understand, another item, a rune stack it cannot
/// tell, a result that contradicts itself, or none, ends it with the reason. A rune sent is never cut: a stop asked meanwhile
/// waits for its result and takes effect before the next rune. The player's hand in the workshop, the connection closing or
/// a fight ends it too. An exo run stops once its line is on the item; a standard run may stop once a line it watches went
/// down (<see cref="SmithmagicSettings.StopOnDrop"/>).
/// </para>
/// </remarks>
public sealed class SmithmagicActivity : BotActivity
{
    private readonly SmithmagicSettings _settings;
    private readonly GameTables _tables;
    private SmithmagicTables? _smithmagic;
    private ImmutableArray<LinePlan> _plans = [];
    private IReadOnlyList<NaturalRange> _ranges = [];
    private HashSet<int> _readOnly = [];
    private (int TemplateId, int InstanceId)? _target;
    private int _runes;
    private int _criticals;
    private int _neutrals;
    private int _failures;
    private ActivityReport? _report;

    /// <summary>Initializes a new instance of the <see cref="SmithmagicActivity"/> class.</summary>
    /// <param name="settings">The profile's settings.</param>
    /// <param name="tables">The pack's tables.</param>
    public SmithmagicActivity(SmithmagicSettings settings, GameTables tables)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(tables);

        _settings = settings;
        _tables = tables;
    }

    /// <inheritdoc/>
    public override string Name => "Smithmagic";

    /// <inheritdoc/>
    public override ActivityReport? Report => Volatile.Read(ref _report);

    /// <inheritdoc/>
    public override bool PlaysInOpenDialog => true;

    /// <summary>Gets how many runes the activity applied.</summary>
    public int Runes => Volatile.Read(ref _runes);

    private int? ExoCharacteristic => _settings.Run is SmithmagicRun.Exo ? (int)_settings.Exo : null;

    /// <inheritdoc/>
    public override InterruptionResponse OnInterrupted(Interruption reason)
    {
        // Fail-closed: the player's hand in the workshop, the connection or a fight may have changed the item under the run.
        return InterruptionResponse.Stop;
    }

    /// <inheritdoc/>
    public override async Task<bool> StepAsync(BotContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (_target is null)
            Begin(context.State);

        var before = Read(context.State);
        var decision = Decide(before);

        switch (decision)
        {
            case StrategyPause pause:
                throw Paused(context, before, GameText.Of(SmithmagicTexts.Text("PauseWorkshop"), GameTextValue.Of(pause.Reason)), pause.Reason);
            case StrategyDone done:
                {
                    var ended = _settings.Run is SmithmagicRun.Exo
                        ? GameText.Of(SmithmagicTexts.Text("EndedExo"), Exo(), GameTextValue.Number(Runes))
                        : GameText.Of(SmithmagicTexts.Text("EndedDone"), GameTextValue.Number(Runes));

                    SmithmagicLog.Over(context.Log, context.State.Key.CharacterId, Runes, done.Reason);
                    Show(before, ended, ended);

                    return false;
                }
        }

        var action = (StrategyAction)decision;
        var stack = context.State.Inventory.Values.Single(stack => stack.ItemId == action.RuneTemplateId && stack.Quantity > 0);
        var rune = GameText.Of(SmithmagicTexts.Text("Applying"), GameTextValue.Item(action.RuneTemplateId), GameTextValue.Characteristic(action.CharacteristicId));

        Show(before, rune, null);
        SmithmagicLog.Applying(context.Log, context.State.Key.CharacterId, action.RuneTemplateId, action.CharacteristicId, action.CurrentValue, action.ProjectedValue, action.Reason);

        var answered = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is SmithmagicResultEvent);

        await context.SendAsync(new ExchangeObjectUseInWorkshopRequest { Uid = stack.Uid, Flag2 = true, Quantity = 1 }, cancellationToken).ConfigureAwait(false);

        // A rune sent is never cut (D590): a stop asked meanwhile waits for its result, and takes effect before the next rune.
        if (await answered.WaitAsync(context.Delays.Answer, CancellationToken.None).ConfigureAwait(false) is null)
            throw Paused(context, before, GameText.Of(SmithmagicTexts.Text("PauseNoResult")), "No forge result came for the rune.");

        Interlocked.Increment(ref _runes);

        var state = context.State;
        var after = Read(state);

        if (after.Pause is { } afterPause)
            throw Paused(context, before, GameText.Of(SmithmagicTexts.Text("PauseWorkshop"), GameTextValue.Of(afterPause.Reason)), afterPause.Reason);

        ForgeOutcome outcome;

        try
        {
            outcome = ResultClassifier.Classify(action.Snapshot, action, state.Workshop!.LastResult!, after.Snapshot!);
        }
        catch (ArgumentException exception)
        {
            throw Paused(context, after, GameText.Of(SmithmagicTexts.Text("PauseWorkshop"), GameTextValue.Of(exception.Message)), exception.Message);
        }

        Count(outcome);
        SmithmagicLog.Applied(context.Log, state.Key.CharacterId, action.RuneTemplateId, action.CharacteristicId, outcome, after.Snapshot!.ReliquatUnits);

        var applied = GameText.Of(SmithmagicTexts.Text("Applied" + outcome), GameTextValue.Item(action.RuneTemplateId), GameTextValue.Characteristic(action.CharacteristicId));

        if (action.IsExo && ExoCharacteristic is { } exo && after.Snapshot.ValueOf(exo) > 0)
        {
            var found = GameText.Of(SmithmagicTexts.Text("EndedExo"), Exo(), GameTextValue.Number(Runes));

            SmithmagicLog.ExoFound(context.Log, state.Key.CharacterId, Runes, exo);
            Show(after, applied, found);

            return false;
        }

        if (_settings.Run is SmithmagicRun.Standard && _settings.StopOnDrop is not DropStop.Never)
        {
            var watched = (int)_settings.StopOnDrop;

            if (after.Snapshot.ValueOf(watched) < action.Snapshot.ValueOf(watched))
            {
                var dropped = GameText.Of(SmithmagicTexts.Text("EndedDrop"), GameTextValue.Characteristic(watched), GameTextValue.Number(Runes));

                SmithmagicLog.Dropped(context.Log, state.Key.CharacterId, Runes, watched);
                Show(after, applied, dropped);

                // Stopped as the player's stop does: the run ends between runes, before the next one.
                context.Actor.Activity?.Stop();

                return true;
            }
        }

        Show(after, applied, null);

        return true;
    }

    private GameTextValue Exo()
    {
        return GameTextValue.Characteristic((int)_settings.Exo);
    }

    // The workshop as the activity starts in it: the item, its lines, the plans of the profile.
    private void Begin(CharacterState state)
    {
        if (state.Workshop is not { } workshop)
            throw Paused(state, GameText.Of(SmithmagicTexts.Text("PauseNoWorkshop")), "The smithmagic workshop is not open.");

        if (workshop.Item is not { } item)
            throw Paused(state, GameText.Of(SmithmagicTexts.Text("PauseNoItem")), "No item is in the workshop.");

        if (_settings.Item is not { } wanted || item.TemplateId != wanted)
        {
            throw Paused(
                state,
                GameText.Of(SmithmagicTexts.Text("PauseOtherItem"), GameTextValue.Item(item.TemplateId), GameTextValue.Item(_settings.Item ?? 0)),
                $"The workshop holds item {item.TemplateId}, not the profile's {_settings.Item}.");
        }

        _ranges = SmithmagicTables.RangesOf(_tables, item.TemplateId);

        if (_ranges.Count == 0)
            throw Paused(state, GameText.Of(SmithmagicTexts.Text("PauseNoLines"), GameTextValue.Item(item.TemplateId)), $"The pack gives item {item.TemplateId} no line.");

        if (ExoCharacteristic is { } exo && _ranges.Any(range => range.CharacteristicId == exo))
            throw Paused(state, GameText.Of(SmithmagicTexts.Text("PauseExoNatural"), Exo(), GameTextValue.Item(item.TemplateId)), $"Characteristic {exo} is a natural line of item {item.TemplateId}.");

        try
        {
            _smithmagic = new SmithmagicTables(_tables);
            _plans = LinePlans.Build(_ranges, Completed(_settings.Lines, _ranges, _smithmagic.Catalog), _smithmagic.Catalog);
        }
        catch (ArgumentException exception)
        {
            throw Paused(state, GameText.Of(SmithmagicTexts.Text("PauseLines"), GameTextValue.Of(exception.Message)), exception.Message);
        }

        // Read and never worked on: what changes no characteristic, and a malus line.
        _readOnly = [0, .. _ranges.Where(range => range.Minimum < 0).Select(range => range.CharacteristicId)];
        _target = (item.TemplateId, item.InstanceId);
    }

    /// <summary>Gives every line of the item a rune raises one target: the profile's, else the middle of its range, with neither Pa nor Ra, at priority A, as the earlier tool did.</summary>
    /// <remarks>A profile's line the item lacks, as one of another item it named before, is left out: the studio shows only the item's lines.</remarks>
    /// <param name="lines">The profile's lines.</param>
    /// <param name="ranges">The item's natural lines.</param>
    /// <param name="catalog">The ordinary runes.</param>
    /// <returns>The targets.</returns>
    public static IReadOnlyList<RuneLine> Completed(IReadOnlyList<RuneLine> lines, IReadOnlyList<NaturalRange> ranges, IReadOnlyList<RuneDefinition> catalog)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(ranges);
        ArgumentNullException.ThrowIfNull(catalog);

        var raised = catalog.Select(rune => rune.CharacteristicId).ToHashSet();
        var eligible = ranges.Where(range => raised.Contains(range.CharacteristicId) && range.Minimum >= 0).ToList();
        var kept = lines.Where(line => eligible.Exists(range => range.CharacteristicId == line.Characteristic)).ToList();

        return [.. kept, .. eligible.Where(range => !kept.Exists(line => line.Characteristic == range.CharacteristicId)).Select(DefaultOf)];
    }

    /// <summary>Gets the target of a line the profile does not name: the middle of its range, with neither Pa nor Ra, at priority A.</summary>
    /// <param name="range">The line.</param>
    /// <returns>Its target.</returns>
    public static RuneLine DefaultOf(NaturalRange range)
    {
        var maximum = range.Maximum == 0 ? range.Minimum : range.Maximum;

        return new RuneLine { Characteristic = range.CharacteristicId, Floor = range.Minimum + ((maximum - range.Minimum) / 2) };
    }

    private SnapshotReading Read(CharacterState state)
    {
        if (state.Workshop is not { Item: { } item } workshop)
            return new SnapshotReading(null, new StrategyPause("The workshop closed, or its item was taken out."));

        if ((item.TemplateId, item.InstanceId) != _target)
            return new SnapshotReading(null, new StrategyPause("The item in the workshop changed during the run."));

        var runes = _smithmagic!.Runes;
        // The workshop may use the inventory's stacks, the bank's among them once the player ticked it (D590).
        var live = state.Inventory.Values.Where(stack => runes.Contains(stack.ItemId)).Select(stack => new ForgeItem { TemplateId = stack.ItemId, InstanceId = stack.Uid, Quantity = stack.Quantity }).ToList();

        return StrategySnapshots.Normalize(
            new ForgeTarget(item, workshop.MagicPool),
            live,
            _plans,
            _smithmagic.Catalog,
            _smithmagic.EffectCharacteristics,
            allowOvermage: true,
            readOnlyCharacteristics: _readOnly,
            trackedCharacteristics: ExoCharacteristic is { } exo ? [exo] : null);
    }

    private StrategyDecision Decide(SnapshotReading reading)
    {
        if (reading.Snapshot is not { } snapshot)
            return reading.Pause!;

        var decision = DofusFm.Choose(snapshot, _plans, _smithmagic!.Catalog);

        // Once nothing is left to raise, an exo run applies its rune until the item has the line.
        return decision is StrategyDone && ExoCharacteristic is { } exo ? DofusFm.ChooseExo(snapshot, exo, _smithmagic.Catalog) : decision;
    }

    private void Count(ForgeOutcome outcome)
    {
        switch (outcome)
        {
            case ForgeOutcome.SC:
                Interlocked.Increment(ref _criticals);
                break;
            case ForgeOutcome.SN:
                Interlocked.Increment(ref _neutrals);
                break;
            default:
                Interlocked.Increment(ref _failures);
                break;
        }
    }

    private ActivityException Paused(BotContext context, SnapshotReading reading, GameText reason, string message)
    {
        SmithmagicLog.Paused(context.Log, context.State.Key.CharacterId, Runes, message);
        // The reason is the run's failure, which the app says as its problem: the report keeps the lines as they were.
        Show(reading, Report?.Doing ?? reason, null);

        return new ActivityException($"Smithmagic paused: {message}", reason) { IsFinal = true };
    }

    private ActivityException Paused(CharacterState state, GameText reason, string message)
    {
        Volatile.Write(ref _report, new ActivityReport { Doing = reason });

        return new ActivityException($"Smithmagic paused for character {state.Key.CharacterId}: {message}", reason) { IsFinal = true };
    }

    // The report replaced whole: the lines as the reading gave them, else as last shown.
    private void Show(SnapshotReading reading, GameText doing, GameText? ended)
    {
        var lines = reading.Snapshot is { } snapshot ? LinesOf(snapshot) : Report?.Lines ?? [];
        var pool = reading.Snapshot?.ReliquatUnits ?? 0;

        Volatile.Write(ref _report, new ActivityReport
        {
            Doing = doing,
            Lines = lines,
            Ended = ended,
            Counts =
            [
                new ActivityCount(GameText.Of(SmithmagicTexts.Text("CountRunes"), GameTextValue.Number(Runes))),
                new ActivityCount(GameText.Of(SmithmagicTexts.Text("CountCritical"), GameTextValue.Number(Volatile.Read(ref _criticals)))),
                new ActivityCount(GameText.Of(SmithmagicTexts.Text("CountNeutral"), GameTextValue.Number(Volatile.Read(ref _neutrals)))),
                new ActivityCount(GameText.Of(SmithmagicTexts.Text("CountFailure"), GameTextValue.Number(Volatile.Read(ref _failures)))),
                new ActivityCount(GameText.Of(SmithmagicTexts.Text("CountPool"), GameTextValue.Hundredths(pool))),
            ],
        });
    }

    private ImmutableArray<ActivityLine> LinesOf(StrategySnapshot snapshot)
    {
        var lines = _plans.Select(plan => new ActivityLine(
            GameText.Of(SmithmagicTexts.Text("Line"), GameTextValue.Characteristic(plan.CharacteristicId)),
            snapshot.ValueOf(plan.CharacteristicId),
            plan.Priority is LinePriority.D || plan.Floor is 0 ? null : plan.Floor,
            plan.NaturalMin,
            plan.NaturalMax));

        return ExoCharacteristic is { } exo
            ? [.. lines, new ActivityLine(GameText.Of(SmithmagicTexts.Text("LineExo"), GameTextValue.Characteristic(exo)), snapshot.ValueOf(exo), 1, 0, 1)]
            : [.. lines];
    }
}
