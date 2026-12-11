using System.Collections.Immutable;
using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Journal;
using D3B.Bot.Localization;
using D3B.Bot.Market;
using D3B.Bot.Runtime;
using D3B.Data;
using D3B.Data.Texts;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Smithmagic;

/// <summary>Forges the item the player put in the smithmagic workshop, one rune at a time, as the DofusFM strategy chooses them, with the item's saved setup (D617).</summary>
/// <remarks>
/// <para>
/// The player opens the workshop and puts the item in by hand; the activity plays in it as it finds it
/// (<see cref="PlaysInOpenDialog"/>). Each step finds the item in the workshop and its setup, saved once for every item of its
/// kind (<see cref="SmithmagicSetups"/>), read against the item's lines now: without one, no rune is spent, and the run waits
/// for the player to save it from the character's tab. With one, the step chooses a rune, applies it, waits for the server's
/// result and tells what it did (<see cref="ResultClassifier"/>). Each step reads the setup and the item again: a setup
/// changed, or another item put in, is the next rune's, never the one in flight.
/// </para>
/// <para>
/// Until a workshop is open with an item in, it waits too. It fails closed, as the owner's earlier tool did: a workshop it does not understand, a rune stack it cannot tell, a result
/// that contradicts itself, or none, ends it with the reason. A rune sent is never cut: a stop asked meanwhile waits for its
/// result and takes effect before the next rune. A rune the player applies, the connection closing or a fight ends it. An
/// exo run is done once its line is on the item; a standard run may stop once a line it watches went down.
/// </para>
/// <para>
/// Its setup may also bound it (D620): a number of runes, and the kamas its runes cost at their marketplace prices
/// (<see cref="IItemPrices"/>), the next rune never passed when it would go past either; and its pace sets the pause after
/// each rune, one rune in flight at a time (<see cref="PauseOf(SmithmagicSetup, BotDelays)"/>, D637, D638). What it did so far is its <see cref="Session"/>.
/// </para>
/// <para>
/// A rune it chose and the bags lack stops it, unless the setup restocks (D621, D623): then, in one trip, it leaves the
/// workshop, buys on the nearest runes' marketplace one lot of that rune and of each other rune DofusFM may pick for the
/// setup that is out, or under the restock's share of its lot (<see cref="SmithmagicSetup.RunesOf"/>, D637, D644), the queue's
/// other objects' runes too (D643), each by its own lot, within their caps and its
/// spending limit, listing only those it buys (D640), comes back once, puts the item in again and goes on
/// (<see cref="RestockTrip"/>); any failure ends it with the reason, never a second try. Without a restock, a line whose rune
/// is out stops the run, naming the rune and the line, to be restocked by hand (D639).
/// </para>
/// <para>
/// A rune the server answers as impossible, or one it leaves in the workshop's rune slot, is the client's stale view of the
/// workshop (D637): the run leaves the workshop and opens it again with the item, which reads every stack again, notes it in
/// the journal, then tries once more. A second impossible answer in a row stops it.
/// </para>
/// <para>
/// Its prices are kept fresh by trips to the runes' marketplace that buy nothing (D622, <see cref="MarketTrip"/>): before
/// its first rune on an item, when its setup says so and a rune of it has no price or one older than its setup allows, unless
/// a restock is due then, whose trip reads them (D623); and between two runes, when the app asks (<see cref="RefreshPrices"/>),
/// never with a rune in flight. Each comes back to the same workshop with the same item, or ends the run saying why, never a
/// second try for the same item.
/// </para>
/// <para>
/// A run started from a saved setup (D623) is given its item (<see cref="SmithmagicStart"/>): unless it is in a workshop
/// already, the run first takes it to the nearest workshop for it and puts it in (<see cref="WorkshopJourney"/>), or ends
/// saying why.
/// </para>
/// <para>
/// An exo run is recorded in <see cref="ExoRuns"/> as it goes (D632), once its first exo rune is passed: its exo runes on one
/// object, the kamas its runes cost so far, and whether the exo took. A run stopped, cut or crashed is kept as it was, its
/// exo not taken. A run started again on the same object goes on with its exo run, which <see cref="SmithmagicItems"/> names.
/// </para>
/// <para>
/// Given the characters' queues (D643), a run of a character whose queue holds objects to forge plays the queue: it takes each
/// object in turn to the workshop, the one it held taken back to the bags, and makes one attempt on it with its setup, the whole
/// run for a standard setup, the lines then one exo rune for an exo setup; then it goes on to the next object still waiting, from
/// the queue's start again past its end, until each is done. An object neither the bags nor the workshop holds is passed, noted
/// in the journal. Each object has its own session, so that its budgets are its own; a budget, a drop or a rune out stops the
/// queue as it stops a run, its cycle kept where it was.
/// </para>
/// <para>
/// Each rune passed is added, as it is passed, to the totals of its object, by its uid (D641): a run that stops on an error and
/// is started again on the same object goes on with them, until the player sets them back to zero.
/// </para>
/// </remarks>
public sealed class SmithmagicActivity : BotActivity
{
    private readonly GameTables _tables;
    private readonly SmithmagicSetups _setups;
    private readonly IItemPrices? _prices;
    private readonly ExoRuns? _exoRuns;
    private readonly SmithmagicItems? _items;
    private readonly SmithmagicQueues? _queues;
    private readonly Dictionary<int, SmithmagicSession> _sessions = [];
    private readonly GameTexts? _texts;

    // The exo runs of the objects in the workshop, by uid, recorded as they go (D632): each its run, the kamas spent before its
    // first rune as this run counts them, and its exo runes and kamas from the runs before this one on the object (D641).
    private readonly Dictionary<int, (ExoRun Run, long KamasBefore, int AttemptsBefore, long ExoKamasBefore)> _exoRunOf = [];
    private SmithmagicTables? _smithmagic;
    private (int TemplateId, int InstanceId)? _target;
    private int _runes;
    private int _criticals;
    private int _neutrals;
    private int _failures;
    private ActivityReport? _report;
    private ImmutableArray<ActivityRecent> _recent = [];
    private SmithmagicSession _session = new();
    private int? _priced;
    private IReadOnlyCollection<int>? _pricesAsked;
    private SmithmagicStart? _start;
    private TimeSpan? _pause;
    private int _impossible;
    private bool? _queued;
    private SmithmagicQueueEntry? _current;
    private bool _attempted;

    /// <summary>Initializes a new instance of the <see cref="SmithmagicActivity"/> class.</summary>
    /// <param name="tables">The pack's tables.</param>
    /// <param name="setups">The items' saved setups.</param>
    /// <param name="prices">The marketplace's prices the bots saw, which a run's kamas are counted at, if the host keeps them.</param>
    /// <param name="start">The item a run started from a saved setup takes to the nearest workshop for it first, if any (D623).</param>
    /// <param name="exoRuns">The exo runs, which an exo run is recorded in as it goes, if the host keeps them (D632).</param>
    /// <param name="texts">The game's texts, which name the runes and lines of the journal's notes, if the host has them (D637).</param>
    /// <param name="items">The objects' totals, which each rune is added to as it is passed, if the host keeps them (D641).</param>
    /// <param name="queues">The characters' smithmagic queues, which a run plays when its character's holds an object to forge, if the host keeps them (D643).</param>
    public SmithmagicActivity(GameTables tables, SmithmagicSetups setups, IItemPrices? prices = null, SmithmagicStart? start = null, ExoRuns? exoRuns = null, GameTexts? texts = null, SmithmagicItems? items = null, SmithmagicQueues? queues = null)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(setups);

        _tables = tables;
        _setups = setups;
        _prices = prices;
        _start = start;
        _exoRuns = exoRuns;
        _items = items;
        _texts = texts;
        _queues = queues;
    }

    /// <summary>Gets the least pause after a rune, whatever the pace: above the server's slowest answer measured, 137 ms (D637).</summary>
    public static TimeSpan LeastAfterRune { get; } = TimeSpan.FromMilliseconds(150);

    /// <summary>Gets the longest pause a custom pace waits after a rune (D638).</summary>
    public static TimeSpan MostAfterRune { get; } = TimeSpan.FromSeconds(10);

    /// <inheritdoc/>
    public override string Name => "Smithmagic";

    /// <inheritdoc/>
    public override ActivityReport? Report => Volatile.Read(ref _report);

    /// <inheritdoc/>
    public override bool PlaysInOpenDialog => true;

    /// <summary>Gets how many runes the activity applied.</summary>
    public int Runes => Volatile.Read(ref _runes);

    /// <summary>Gets what the run did so far: its runes, their outcomes and cost, its latest runes, and why it ended (D620).</summary>
    public SmithmagicSession Session => Volatile.Read(ref _session);

    /// <summary>Gets whether the app asked the run for a price trip it has not made yet (<see cref="RefreshPrices"/>).</summary>
    public bool IsRefreshAsked => Volatile.Read(ref _pricesAsked) is not null;

    /// <summary>Gets whether the run plays its character's queue (D643); known from its first step.</summary>
    public bool PlaysQueue => _queued is true;

    /// <summary>Gets the object of the queue the run is at, by its uid, or <see langword="null"/> before its first or out of a queue.</summary>
    public int? QueueItemUid => Volatile.Read(ref _current)?.ItemUid;

    /// <summary>Gets the pause a preset lets pass after a rune's result, before the next rune: one rune in flight at a time (D637).</summary>
    /// <param name="pace">The preset: x1, x2 or x3.</param>
    /// <param name="delays">The bot's delays.</param>
    /// <returns>
    /// The pause: three times D3B's pause between two steps at x1, as before; once at x2, which was x3's; two fifths of it at
    /// x3, about half x3's time per rune before; never under <see cref="LeastAfterRune"/>.
    /// </returns>
    public static TimeSpan PauseOf(SmithmagicPace pace, BotDelays delays)
    {
        ArgumentNullException.ThrowIfNull(delays);

        var pause = pace switch
        {
            SmithmagicPace.X1 => delays.BetweenSteps * 3,
            SmithmagicPace.X2 => delays.BetweenSteps,
            SmithmagicPace.X3 => delays.BetweenSteps * 2 / 5,
            _ => throw new ArgumentOutOfRangeException(nameof(pace), pace, "Only a preset follows D3B's pause."),
        };

        return pause < LeastAfterRune ? LeastAfterRune : pause;
    }

    /// <summary>Gets the pause a setup's run lets pass after a rune's result: its preset's, or its own custom pause (D638).</summary>
    /// <param name="setup">The setup.</param>
    /// <param name="delays">The bot's delays.</param>
    /// <returns>The pause.</returns>
    public static TimeSpan PauseOf(SmithmagicSetup setup, BotDelays delays)
    {
        ArgumentNullException.ThrowIfNull(setup);

        return setup.Pace is SmithmagicPace.Custom ? TimeSpan.FromMilliseconds(CustomPauseOf(setup.CustomPause)) : PauseOf(setup.Pace, delays);
    }

    /// <summary>Gets a custom pause kept within its bounds: raised to <see cref="LeastAfterRune"/>, lowered to <see cref="MostAfterRune"/> (D638).</summary>
    /// <param name="milliseconds">The pause asked, in milliseconds.</param>
    /// <returns>The pause a run waits, in milliseconds.</returns>
    public static int CustomPauseOf(int milliseconds)
    {
        return Math.Clamp(milliseconds, (int)LeastAfterRune.TotalMilliseconds, (int)MostAfterRune.TotalMilliseconds);
    }

    // The first line the setup takes past its maximum that has not reached its target, if any (D653).
    private static LinePlan? OvermageOf(StrategySnapshot snapshot, IReadOnlyList<LinePlan> plans)
    {
        return plans.FirstOrDefault(plan => plan.Overmage is { } target && snapshot.ValueOf(plan.CharacteristicId) < target);
    }

    private static ImmutableArray<ActivityLine> LinesOf(SmithmagicSetup setup, IReadOnlyList<NaturalRange> ranges, IReadOnlyDictionary<int, int> values)
    {
        var lines = setup.Lines.Select(line =>
        {
            var range = ranges.First(range => range.CharacteristicId == line.Characteristic);
            var maximum = range.Maximum == 0 ? range.Minimum : range.Maximum;

            return new ActivityLine(
                GameText.Of(SmithmagicTexts.Text("Line"), GameTextValue.Characteristic(line.Characteristic)),
                values.GetValueOrDefault(line.Characteristic),
                line.Ignored || line.Floor is 0 ? null : line.Floor,
                range.Minimum,
                maximum);
        });

        return setup.Run is SmithmagicRun.Exo
            ? [.. lines, new ActivityLine(GameText.Of(SmithmagicTexts.Text("LineExo"), GameTextValue.Characteristic((int)setup.Exo)), values.GetValueOrDefault((int)setup.Exo), 1, 0, 1)]
            : [.. lines];
    }

    /// <summary>Asks the run for a price trip, made between two runes before the next is chosen, never with one in flight (D622).</summary>
    /// <param name="itemIds">The items whose prices are read, such as the runes of every setup.</param>
    public void RefreshPrices(IEnumerable<int> itemIds)
    {
        ArgumentNullException.ThrowIfNull(itemIds);

        IReadOnlyCollection<int> items = [.. itemIds.Distinct()];

        Volatile.Write(ref _pricesAsked, items);
    }

    /// <inheritdoc/>
    public override InterruptionResponse OnInterrupted(Interruption reason)
    {
        // Fail-closed: the player's rune, the connection or a fight may have changed the item under the run.
        return InterruptionResponse.Stop;
    }

    /// <inheritdoc/>
    public override TimeSpan PauseAfterStep(BotDelays delays)
    {
        ArgumentNullException.ThrowIfNull(delays);

        return _pause ?? delays.BetweenSteps;
    }

    /// <inheritdoc/>
    public override async Task<bool> StepAsync(BotContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        var state = context.State;

        _pause = null;

        // A price trip the app asked for is made between two runes, before the next is chosen (D622).
        if (Interlocked.Exchange(ref _pricesAsked, null) is { } asked)
            return await PriceTripAsync(context, asked, (Report?.Lines ?? [], 0), cancellationToken).ConfigureAwait(false);

        // Started from a saved setup, its item not in a workshop yet: the run takes it to the nearest one first, once (D623).
        if (Interlocked.Exchange(ref _start, null) is { } start && state.Workshop?.Item?.InstanceId != start.ItemUid)
            return await ToWorkshopAsync(context, start, cancellationToken).ConfigureAwait(false);

        // A queue takes its next object to the workshop when the attempt on the one there is over (D643).
        if (Queued(context) && await QueueStepAsync(context, cancellationToken).ConfigureAwait(false) is { } moved)
            return moved;

        state = context.State;

        // Until the player opens the workshop and puts an item in, or saves the setup of the one there, the run spends nothing and waits.
        if (state.Workshop is not { Item: { } item })
            return await WaitAsync(context, GameText.Of(SmithmagicTexts.Text("WaitingItem")), now => now.Workshop?.Item is not null, cancellationToken).ConfigureAwait(false);

        var smithmagic = _smithmagic ??= Tables(context);
        var ranges = SmithmagicTables.RangesOf(_tables, item.TemplateId);

        if (ranges.Count == 0)
            throw Paused(context, null, GameText.Of(SmithmagicTexts.Text("PauseNoLines"), GameTextValue.Item(item.TemplateId)), $"The pack gives item {item.TemplateId} no line.");

        if (SetupOf(item) is not { } saved)
        {
            var waiting = GameText.Of(SmithmagicTexts.Text("WaitingSetup"), GameTextValue.Item(item.TemplateId));

            return await WaitAsync(context, waiting, now => now.Workshop?.Item?.InstanceId != item.InstanceId || SetupOf(item) is not null, cancellationToken).ConfigureAwait(false);
        }

        var setup = saved.Reconcile(ranges, smithmagic.Catalog);
        var exo = setup.Run is SmithmagicRun.Exo ? (int?)setup.Exo : null;

        if (exo is { } natural && ranges.Any(range => range.CharacteristicId == natural))
            throw Paused(context, null, GameText.Of(SmithmagicTexts.Text("PauseExoNatural"), GameTextValue.Characteristic(natural), GameTextValue.Item(item.TemplateId)), $"Characteristic {natural} is a natural line of item {item.TemplateId}.");

        ImmutableArray<LinePlan> plans;

        try
        {
            plans = LinePlans.Build(ranges, setup.Lines, smithmagic.Catalog);
        }
        catch (ArgumentException exception)
        {
            throw Paused(context, null, GameText.Of(SmithmagicTexts.Text("PauseLines"), GameTextValue.Of(exception.Message)), exception.Message);
        }

        if (_target != (item.TemplateId, item.InstanceId))
        {
            _target = (item.TemplateId, item.InstanceId);
            SmithmagicLog.Forging(context.Log, state.Key.CharacterId, item.TemplateId);
        }

        var reading = new Reading(setup, plans, ranges, exo, [0, .. ranges.Where(range => range.Minimum < 0).Select(range => range.CharacteristicId)]);
        var before = Read(state, reading);

        var decision = Decide(before, reading);

        // Before its first rune on an item, the run reads its runes' prices once when one has none or is too old (D622); a
        // restock due now reads them on its own trip, so that the run goes there once (D623). Any other restock reads only the
        // runes it buys (D640).
        IReadOnlyCollection<int> stale = [];

        if (_priced != item.InstanceId)
        {
            _priced = item.InstanceId;
            stale = Stale(setup, ranges, smithmagic, context.Time.GetUtcNow());

            if (stale.Count > 0 && (decision is not StrategyPause { MissingRune: not null } || !setup.Restock.Enabled))
                return await PriceTripAsync(context, stale, Shown(before, reading), cancellationToken).ConfigureAwait(false);
        }

        switch (decision)
        {
            // A rune lacking is bought rather than stopped on, when the setup says so (D621).
            case StrategyPause { MissingRune: { } missing } when setup.Restock.Enabled:
                return await RestockAsync(context, setup, ranges, missing, smithmagic, stale, Shown(before, reading), cancellationToken).ConfigureAwait(false);
            case StrategyPause { MissingRune: { } missing } pause:
                throw RuneOut(context, Shown(before, reading), missing, smithmagic.Catalog.FirstOrDefault(rune => rune.TemplateId == missing)?.CharacteristicId ?? exo ?? 0, pause.Reason);
            case StrategyPause pause:
                throw Paused(context, Shown(before, reading), GameText.Of(SmithmagicTexts.Text("PauseWorkshop"), GameTextValue.Of(pause.Reason)), pause.Reason);
            // In a queue, the object is done and the cycle goes on with the next (D643).
            case StrategyDone when IsQueued(item):
                Finish(context, item.InstanceId);

                return true;
            case StrategyDone done:
                {
                    // Nothing left to do: an overmage run's lines are past their targets, as an exo run's has its exo (D653).
                    var overmaged = exo is null ? plans.LastOrDefault(plan => plan.Overmage is not null)?.CharacteristicId : null;
                    var ended = exo is { } found
                        ? GameText.Of(SmithmagicTexts.Text("EndedExo"), GameTextValue.Characteristic(found), GameTextValue.Number(Runes))
                        : overmaged is { } reached
                            ? GameText.Of(SmithmagicTexts.Text("EndedOvermage"), GameTextValue.Characteristic(reached), GameTextValue.Number(Runes))
                            : GameText.Of(SmithmagicTexts.Text("EndedDone"), GameTextValue.Number(Runes));

                    SmithmagicLog.Over(context.Log, state.Key.CharacterId, Runes, done.Reason);
                    Ends(exo is not null ? SmithmagicEnd.ExoFound : overmaged is not null ? SmithmagicEnd.OvermageReached : SmithmagicEnd.Done, exo ?? overmaged);
                    Show(Shown(before, reading), ended, ended);

                    return false;
                }
        }

        var action = (StrategyAction)decision;
        var stack = state.Inventory.Values.Single(stack => stack.ItemId == action.RuneTemplateId && stack.Quantity > 0);
        var price = _prices?.Find(action.RuneTemplateId)?.UnitPrice;

        // A budget is never gone past: the rune that would is not passed, and the run stops as the player's stop does.
        if (Budget(setup, price) is { } budget)
        {
            var spent = Session.KamasSpent;
            var over = budget is SmithmagicEnd.RunesBudget
                ? GameText.Of(SmithmagicTexts.Text("EndedRunesBudget"), GameTextValue.Number(Runes))
                : GameText.Of(SmithmagicTexts.Text("EndedKamasBudget"), GameTextValue.Number(Runes), GameTextValue.Number(spent));

            SmithmagicLog.Budget(context.Log, state.Key.CharacterId, Runes, spent, budget);
            Ends(budget, null);
            Show(Shown(before, reading), over, over);
            context.Actor.Activity?.Stop();

            return true;
        }

        Show(Shown(before, reading), GameText.Of(SmithmagicTexts.Text("Applying"), GameTextValue.Item(action.RuneTemplateId), GameTextValue.Characteristic(action.CharacteristicId)), null);
        SmithmagicLog.Applying(context.Log, state.Key.CharacterId, action.RuneTemplateId, action.CharacteristicId, action.CurrentValue, action.ProjectedValue, action.Reason);

        // The workshop as the result left it: the player may take the item out right after, before this step reads it. The
        // runes the rune slot took and did not give back are its own: one left there makes the server refuse the next (D637).
        CharacterState? forged = null;
        SmithmagicResultEvent? answer = null;
        var slot = new HashSet<int>();
        var answered = context.Expect((side, message, now) =>
        {
            if (side is not RelayDirection.FromServer)
                return false;

            switch (message)
            {
                case ExchangeObjectsAddedEvent added:
                    slot.UnionWith(added.Objects.Where(put => put.Item is not null && put.Item.Uid != item.InstanceId).Select(put => put.Item.Uid));

                    return false;
                case ExchangeObjectRemovedEvent removed:
                    slot.Remove(removed.Uid);

                    return false;
                case SmithmagicResultEvent result:
                    answer = result;
                    forged = now;

                    return true;
                default:
                    return false;
            }
        });

        await context.SendAsync(new ExchangeObjectUseInWorkshopRequest { Uid = stack.Uid, Flag2 = true, Quantity = 1 }, cancellationToken).ConfigureAwait(false);

        // A rune sent is never cut (D617): a stop asked meanwhile waits for its result, and takes effect before the next rune.
        if (await answered.WaitAsync(context.Delays.Answer, CancellationToken.None).ConfigureAwait(false) is null)
            throw Paused(context, Shown(before, reading), GameText.Of(SmithmagicTexts.Text("PauseNoResult")), "No forge result came for the rune.");

        // Measured on 2026-12-04: "impossible", no item, no rune spent, when the client's view of the workshop is stale. The
        // workshop opened again reads every stack anew; the rune is tried once more, a second refusal stopping the run (D637).
        if (answer is not { Result: not SmithmagicResult.Value0, Details.Item: not null })
        {
            if (++_impossible > 1)
                throw Paused(context, Shown(before, reading), GameText.Of(SmithmagicTexts.Text("PauseImpossible"), GameTextValue.Item(action.RuneTemplateId)), $"The workshop refused rune {action.RuneTemplateId} again, after it was opened again.");

            SmithmagicLog.Impossible(context.Log, state.Key.CharacterId, action.RuneTemplateId);
            Note(context, "NoteImpossible", ItemName(action.RuneTemplateId, CultureInfo.CurrentUICulture));

            return await ToWorkshopAsync(context, new SmithmagicStart(item.TemplateId, item.InstanceId), cancellationToken).ConfigureAwait(false);
        }

        _impossible = 0;
        Interlocked.Increment(ref _runes);

        var now = forged!;
        var after = Read(now, reading);

        if (after.Pause is { } afterPause)
            throw Paused(context, Shown(before, reading), GameText.Of(SmithmagicTexts.Text("PauseWorkshop"), GameTextValue.Of(afterPause.Reason)), afterPause.Reason);

        ForgeOutcome outcome;

        try
        {
            outcome = ResultClassifier.Classify(action.Snapshot, action, now.Workshop!.LastResult!, after.Snapshot!);
        }
        catch (ArgumentException exception)
        {
            throw Paused(context, Shown(after, reading), GameText.Of(SmithmagicTexts.Text("PauseWorkshop"), GameTextValue.Of(exception.Message)), exception.Message);
        }

        Count(outcome);

        var spentBefore = Session.KamasSpent;
        var passedAt = context.Time.GetUtcNow();
        var sinceLast = Session.LastAt is { } last ? passedAt - last : TimeSpan.Zero;
        var passed = new SmithmagicStep(action.RuneTemplateId, action.CharacteristicId, action.CurrentValue, after.Snapshot!.ValueOf(action.CharacteristicId), outcome, after.Snapshot.ReliquatUnits, price, passedAt);

        Volatile.Write(ref _session, Session.With(item.TemplateId, passed) with { ItemUid = item.InstanceId });
        SmithmagicLog.Applied(context.Log, now.Key.CharacterId, action.RuneTemplateId, action.CharacteristicId, outcome, after.Snapshot!.ReliquatUnits);

        var applied = GameText.Of(SmithmagicTexts.Text("Applied" + outcome), GameTextValue.Item(action.RuneTemplateId), GameTextValue.Characteristic(action.CharacteristicId));
        var change = GameText.Of(SmithmagicTexts.Text("Recent"), GameTextValue.Item(action.RuneTemplateId), GameTextValue.Characteristic(action.CharacteristicId), GameTextValue.Number(action.CurrentValue), GameTextValue.Number(after.Snapshot.ValueOf(action.CharacteristicId)));

        // The last ten runes, newest first, as the workspace lists them.
        _recent = [new ActivityRecent(change, GameText.Of(SmithmagicTexts.Text("Outcome" + outcome)), outcome is not ForgeOutcome.EC), .. _recent.Take(9)];

        // The exo's or the overmage's run counts each rune, its tries those of its own rune, kept apart by their line: an exo's
        // is never a natural line of the item, an overmage's always is (D653).
        var overmage = OvermageOf(action.Snapshot, plans);
        var lucky = action.IsExo || action.IsOvermage;
        var luckyFound = action.IsExo
            ? after.Snapshot.ValueOf(exo!.Value) > 0
            : action.IsOvermage && after.Snapshot.ValueOf(action.CharacteristicId) >= overmage!.Overmage;
        var exoAdded = (exo ?? overmage?.CharacteristicId) is { } luckyLine ? RecordExo(item, luckyLine, lucky, luckyFound, spentBefore, passedAt) : null;

        _items?.Add(new SmithmagicItemKey(item.InstanceId, item.TemplateId), passed, sinceLast, exoAdded);

        // An overmage reached, the next one, if any, is tried for; the last one ends the run as an exo found does.
        if (action.IsOvermage && luckyFound && OvermageOf(after.Snapshot, plans) is null)
        {
            var reached = GameText.Of(SmithmagicTexts.Text("EndedOvermage"), GameTextValue.Characteristic(action.CharacteristicId), GameTextValue.Number(Runes));

            SmithmagicLog.OvermageReached(context.Log, now.Key.CharacterId, Runes, action.CharacteristicId);
            Ends(SmithmagicEnd.OvermageReached, action.CharacteristicId);
            Show(Shown(after, reading), applied, reached);

            if (!IsQueued(item))
                return false;

            Finish(context, item.InstanceId);
            _pause = PauseOf(setup, context.Delays);

            return true;
        }

        if (action.IsExo && luckyFound && exo is { } line)
        {
            var found = GameText.Of(SmithmagicTexts.Text("EndedExo"), GameTextValue.Characteristic(line), GameTextValue.Number(Runes));

            SmithmagicLog.ExoFound(context.Log, now.Key.CharacterId, Runes, line);
            Ends(SmithmagicEnd.ExoFound, line);
            Show(Shown(after, reading), applied, found);

            if (!IsQueued(item))
                return false;

            Finish(context, item.InstanceId);
            _pause = PauseOf(setup, context.Delays);

            return true;
        }

        // An exo or overmage rune that did not take ends the object's attempt: the cycle goes on with the next (D643, D653).
        if (lucky && IsQueued(item))
            _attempted = true;

        // An overmage's failures take from its lines by design: only its budgets stop it, as an exo run's (D653).
        if (setup.Run is SmithmagicRun.Standard && setup.StopOnDrop is not DropStop.Never && !plans.Any(plan => plan.Overmage is not null))
        {
            var watched = (int)setup.StopOnDrop;

            if (after.Snapshot.ValueOf(watched) < action.Snapshot.ValueOf(watched))
            {
                var dropped = GameText.Of(SmithmagicTexts.Text("EndedDrop"), GameTextValue.Characteristic(watched), GameTextValue.Number(Runes));

                SmithmagicLog.Dropped(context.Log, now.Key.CharacterId, Runes, watched);
                Ends(SmithmagicEnd.Dropped, watched);
                Show(Shown(after, reading), applied, dropped);

                // Stopped as the player's stop does: the run ends between runes, before the next one.
                context.Actor.Activity?.Stop();

                return true;
            }
        }

        Show(Shown(after, reading), applied, null);

        // A rune the slot kept would make the server refuse the next one: the workshop is opened again first (D637).
        if (slot.Count > 0)
        {
            SmithmagicLog.SlotLeft(context.Log, now.Key.CharacterId, action.RuneTemplateId, slot.Count);
            Note(context, "NoteSlotLeft", ItemName(action.RuneTemplateId, CultureInfo.CurrentUICulture));

            return await ToWorkshopAsync(context, new SmithmagicStart(item.TemplateId, item.InstanceId), cancellationToken).ConfigureAwait(false);
        }

        // The pace's pause, which the run lets pass after this step: a stop asked meanwhile ends it, no rune in flight (D637).
        _pause = PauseOf(setup, context.Delays);

        return true;
    }

    // The budget the next rune would go past, if any: its number of runes, or the kamas, a rune of no known price costing none.
    private SmithmagicEnd? Budget(SmithmagicSetup setup, long? price)
    {
        if (setup.MaxRunes is { } most && Session.Runes >= most)
            return SmithmagicEnd.RunesBudget;

        return setup.MaxKamas is { } kamas && Session.KamasSpent + Session.KamasBought + (price ?? 0) > kamas ? SmithmagicEnd.KamasBudget : null;
    }

    // Buys a lot of the rune lacking and of the other usable runes out or low, the queue's other objects' too, reads the prices
    // of the stale runes it is given, then goes on; or ends the run, saying why (D621, D622, D623, D637, D640, D644).
    private async Task<bool> RestockAsync(BotContext context, SmithmagicSetup setup, IReadOnlyList<NaturalRange> ranges, int missing, SmithmagicTables smithmagic, IReadOnlyCollection<int> stale, (ImmutableArray<ActivityLine> Lines, int Pool) shown, CancellationToken cancellationToken)
    {
        // An automatic cap reads the prices known before the trip, which its own listings would otherwise raise as they are recorded.
        var runes = RestockTrip.RunesOf(setup, ranges, QueuedSetups(context), _tables, smithmagic.Catalog);
        var known = runes.Select(rune => rune.Rune).Append(missing).Distinct().Select(rune => (Rune: rune, Price: _prices?.Find(rune)?.UnitPrice)).Where(rune => rune.Price is not null).ToDictionary(rune => rune.Rune, rune => rune.Price!.Value);
        var toppedUp = new List<int>();

        void Buying(SmithmagicPurchase purchase)
        {
            Bought(purchase);

            if (purchase.Rune != missing)
                toppedUp.Add(purchase.Rune);
        }

        var trip = new RestockTrip(context, _tables, setup, known, step => Tripping(shown, step), Buying, () => Session);
        var others = RestockTrip.Buying(context.State, missing, runes).Count - 1;

        SmithmagicLog.Restocking(context.Log, context.State.Key.CharacterId, missing, others);

        // Only the runes bought are listed, each just before its purchase, which records its price (D640): the prices too old
        // before the item's first rune aside, which the restock due then reads in their trip's stead (D623).
        var result = await trip.RunAsync(missing, runes, stale, cancellationToken).ConfigureAwait(false);

        if (toppedUp.Count > 0)
            Note(context, "NoteToppedUp", string.Join(", ", toppedUp.Select(rune => ItemName(rune, CultureInfo.CurrentUICulture))));

        if (result.End is not { } end)
            return true;

        var ended = GameText.Of(SmithmagicTexts.Text("EndedRestock" + end), GameTextValue.Number(Runes), GameTextValue.Item(result.Rune ?? missing), GameTextValue.Number(Session.KamasBought));

        SmithmagicLog.RestockEnded(context.Log, context.State.Key.CharacterId, Runes, Session.KamasBought, end);
        Volatile.Write(ref _session, Session with { End = SmithmagicEnd.Restock, RestockEnd = end, RestockRune = result.Rune });
        Show(shown, ended, ended);

        // Away from the workshop, the item in the bags: the run fails there, saying why. Back in it, it stops as a budget does.
        if (result.Away)
            throw new ActivityException($"Smithmagic's restock ended the run: {end}", ended) { IsFinal = true };

        context.Actor.Activity?.Stop();

        return true;
    }

    // Takes the item to the nearest workshop for it and puts it in, then goes on; or ends the run, saying why (D623).
    private async Task<bool> ToWorkshopAsync(BotContext context, SmithmagicStart start, CancellationToken cancellationToken)
    {
        void Walking(WorkshopPhase? phase)
        {
            Volatile.Write(ref _session, Session with { Workshop = phase });

            if (phase is { } now)
                Show((Report?.Lines ?? [], 0), GameText.Of(SmithmagicTexts.Text("Workshop" + now), GameTextValue.Item(start.ItemId)), null);
        }

        SmithmagicLog.ToWorkshop(context.Log, context.State.Key.CharacterId, start.ItemId, start.ItemUid);

        var (end, _) = await new WorkshopJourney(context, _tables, Walking).RunAsync(start, cancellationToken).ConfigureAwait(false);

        if (end is not { } ended)
            return true;

        var said = GameText.Of(SmithmagicTexts.Text("EndedWorkshop" + ended), GameTextValue.Item(start.ItemId));

        SmithmagicLog.WorkshopEnded(context.Log, context.State.Key.CharacterId, ended);
        Volatile.Write(ref _session, Session with { End = SmithmagicEnd.Workshop, WorkshopEnd = ended });
        Show((Report?.Lines ?? [], 0), said, said);

        throw new ActivityException($"Smithmagic's walk to a workshop ended the run: {ended}", said) { IsFinal = true };
    }

    private void Bought(SmithmagicPurchase purchase)
    {
        Volatile.Write(ref _session, Session.With(purchase));
    }

    // Reads the prices of runes at the runes' marketplace and comes back, then goes on; or ends the run, saying why (D622).
    private async Task<bool> PriceTripAsync(BotContext context, IReadOnlyCollection<int> runes, (ImmutableArray<ActivityLine> Lines, int Pool) shown, CancellationToken cancellationToken)
    {
        var trip = new MarketTrip(context, RuneMarketplaces.Maps(_tables), false, step => Tripping(shown, step));

        SmithmagicLog.PriceTrip(context.Log, context.State.Key.CharacterId, runes.Count);

        var result = await trip.RunAsync(null, runes, cancellationToken).ConfigureAwait(false);

        if (result.End is not { } end)
        {
            SmithmagicLog.PricesRead(context.Log, context.State.Key.CharacterId, result.Recorded, result.Asked);

            return true;
        }

        var ended = GameText.Of(SmithmagicTexts.Text("EndedPrices" + end), GameTextValue.Number(Runes));

        SmithmagicLog.PriceTripEnded(context.Log, context.State.Key.CharacterId, Runes, end);
        Volatile.Write(ref _session, Session with { End = SmithmagicEnd.Prices, PricesEnd = end });
        Show(shown, ended, ended);

        // Away from where it started, the item in the bags when it came from the workshop: the run fails there, saying why.
        if (result.Away)
            throw new ActivityException($"Smithmagic's price trip ended the run: {end}", ended) { IsFinal = true };

        context.Actor.Activity?.Stop();

        return true;
    }

    // The setup's usable runes when one of them has no price or one older than its setup allows, its setup refreshing them; none otherwise (D637).
    private IReadOnlyCollection<int> Stale(SmithmagicSetup setup, IReadOnlyList<NaturalRange> ranges, SmithmagicTables smithmagic, DateTimeOffset now)
    {
        if (_prices is null || !setup.RefreshPrices)
            return [];

        var runes = setup.RunesOf(ranges, smithmagic.Catalog);
        var oldest = now - TimeSpan.FromHours(Math.Max(1, setup.PricesMaxHours));

        return runes.Any(rune => _prices.Find(rune) is not { } price || price.SeenAt < oldest) ? [.. runes] : [];
    }

    // Tells where the trip stands, in the session and as what the run does.
    private void Tripping((ImmutableArray<ActivityLine> Lines, int Pool) shown, MarketTripStep? step)
    {
        Volatile.Write(ref _session, Session with { Trip = step });

        if (step is null)
            return;

        var kind = step.Buys ? "Restock" : "Prices";
        var doing = step switch
        {
            { Phase: MarketTripPhase.Buying, Item: { } rune } => GameText.Of(SmithmagicTexts.Text("RestockBuying"), GameTextValue.Item(rune), GameTextValue.Number(step.Lot), GameTextValue.Number(step.Done), GameTextValue.Number(step.Total)),
            { Phase: MarketTripPhase.Reading, Item: { } item } => GameText.Of(SmithmagicTexts.Text(kind + "Reading"), GameTextValue.Item(item), GameTextValue.Number(step.Done + 1), GameTextValue.Number(step.Total)),
            _ => GameText.Of(SmithmagicTexts.Text(kind + step.Phase)),
        };

        Show(shown, doing, null);
    }

    // Each rune of an exo run counts toward its record, written again as it goes, so that a run that stops anyhow is kept; the
    // session says its exo runes and kamas so far (D637). The object's exo run not over goes on, as its totals name it (D641).
    // Returns what the rune added to the run as recorded, for the object's totals, or null while no exo rune was passed.
    private (int Attempts, long Kamas, Guid Run)? RecordExo(ForgeItem item, int characteristic, bool isExo, bool found, long spentBefore, DateTimeOffset now)
    {
        if (!_exoRunOf.TryGetValue(item.InstanceId, out var current) || current.Run.Characteristic != characteristic || current.Run.Success)
        {
            var kept = _items?.Find(new SmithmagicItemKey(item.InstanceId, item.TemplateId))?.ExoRunId is { } id ? _exoRuns?.Find(id) : null;

            current = kept is { Success: false } && kept.ItemId == item.TemplateId && kept.Characteristic == characteristic
                ? (kept, spentBefore - kept.Kamas, kept.Attempts, kept.Kamas)
                : (new ExoRun { Id = Guid.NewGuid(), ItemId = item.TemplateId, Characteristic = characteristic, Attempts = 0, Kamas = 0, Success = false, StartedAt = now, EndedAt = now }, spentBefore, 0, 0);
        }

        var run = current.Run with
        {
            Attempts = current.Run.Attempts + (isExo ? 1 : 0),
            Kamas = Session.KamasSpent - current.KamasBefore,
            Success = found,
            EndedAt = now,
        };

        _exoRunOf[item.InstanceId] = (run, current.KamasBefore, current.AttemptsBefore, current.ExoKamasBefore);
        Volatile.Write(ref _session, Session with { ExoAttempts = run.Attempts - current.AttemptsBefore, ExoKamas = run.Kamas - current.ExoKamasBefore });

        // The lines' runes before the first exo rune are its run's too, but no record is written until an exo rune is passed.
        if (run.Attempts <= 0)
            return null;

        _exoRuns?.Record(run);

        return (run.Attempts - current.Run.Attempts, run.Kamas - (current.Run.Attempts > 0 ? current.Run.Kamas : 0), run.Id);
    }

    // Whether the run plays its character's queue: decided on its first step, an object not found before found again (D643).
    private bool Queued(BotContext context)
    {
        if (_queued is { } queued)
            return queued;

        var key = context.State.Key;
        var playing = _queues is not null && _queues.Of(key).Entries.Any(entry => entry.Status is not SmithmagicQueueStatus.Done);

        if (playing)
        {
            _queues!.Update(key, queue => queue with
            {
                Entries = [.. queue.Entries.Select(entry => entry.Status is SmithmagicQueueStatus.Missing ? entry with { Status = SmithmagicQueueStatus.Waiting } : entry)],
                Paused = false,
            });
        }

        _queued = playing;

        return playing;
    }

    // The setups of the queue's objects not done but the one in the workshop, whose runes a restock tops up too (D644); none out of a queue.
    private IEnumerable<SmithmagicSetup> QueuedSetups(BotContext context)
    {
        if (_queued is not true)
            return [];

        var inWorkshop = context.State.Workshop?.Item?.InstanceId;

        return _queues!.Of(context.State.Key).Entries
            .Where(entry => entry.Status is not SmithmagicQueueStatus.Done && entry.ItemUid != inWorkshop)
            .Select(entry => _setups.Find(entry.SetupId) ?? _setups.Find(entry.ItemId))
            .OfType<SmithmagicSetup>();
    }

    // Whether the object in the workshop is the queue's own, whose attempt is the run's.
    private bool IsQueued(ForgeItem item)
    {
        return _current?.ItemUid == item.InstanceId;
    }

    // The setup a step reads: the queue's for its object, its item's chosen one when it is deleted; its item's chosen one otherwise.
    private SmithmagicSetup? SetupOf(ForgeItem item)
    {
        return (IsQueued(item) ? _setups.Find(_current!.SetupId) : null) ?? _setups.Find(item.TemplateId);
    }

    // Goes on with the queue's object, or takes the next to the workshop, passing those not found; null to forge the one in it,
    // else the step's outcome: true once one was put in, false once none is left to forge (D643).
    private async Task<bool?> QueueStepAsync(BotContext context, CancellationToken cancellationToken)
    {
        var key = context.State.Key;
        var queues = _queues!;

        if (!_attempted && _current is { } current && queues.Of(key).Find(current.ItemUid) is { Status: SmithmagicQueueStatus.Waiting } still)
        {
            // Its setup may have been changed in the app meanwhile.
            _current = still;

            return context.State.Workshop?.Item?.InstanceId == still.ItemUid ? null : await PutInAsync(context, still, cancellationToken).ConfigureAwait(false);
        }

        var queue = queues.Of(key);
        var after = _current?.ItemUid;
        var next = after is null && queue.Current is { } resumed && queue.Find(resumed) is { Status: SmithmagicQueueStatus.Waiting } at ? at : queue.NextAfter(after ?? queue.Current);

        while (next is not null && !context.State.Inventory.ContainsKey(next.ItemUid) && context.State.Workshop?.Item?.InstanceId != next.ItemUid)
        {
            var missing = next;

            SmithmagicLog.QueueMissing(context.Log, key.CharacterId, missing.ItemId, missing.ItemUid);
            Note(context, "NoteQueueMissing", ItemName(missing.ItemId, CultureInfo.CurrentUICulture));
            queue = queues.Update(key, now => now.With(missing.ItemUid, entry => entry with { Status = SmithmagicQueueStatus.Missing }));
            next = queue.NextAfter(missing.ItemUid);
        }

        if (next is null)
        {
            var done = queue.Entries.Count(entry => entry.Status is SmithmagicQueueStatus.Done);
            var ended = GameText.Of(SmithmagicTexts.Text("EndedQueue"), GameTextValue.Number(done), GameTextValue.Number(Runes));

            SmithmagicLog.QueueDone(context.Log, key.CharacterId, done, Runes);
            queues.Update(key, now => now with { Current = null });
            Ends(SmithmagicEnd.QueueDone, null);
            Show((Report?.Lines ?? [], 0), ended, ended);

            return false;
        }

        // Each object has its own session: its budgets, its counts and its exo's are its own.
        if (_current is { } left)
            _sessions[left.ItemUid] = Session;

        Volatile.Write(ref _session, _sessions.GetValueOrDefault(next.ItemUid) ?? new SmithmagicSession());
        Volatile.Write(ref _current, next);
        _attempted = false;
        _impossible = 0;
        queues.Update(key, now => now with { Current = next.ItemUid, Paused = false });

        return context.State.Workshop?.Item?.InstanceId == next.ItemUid ? null : await PutInAsync(context, next, cancellationToken).ConfigureAwait(false);
    }

    // Takes the workshop's object back to the bags, the workshop left open, then puts the queue's in; the walk to a workshop
    // leaves it instead when the server does not answer, or the object needs a workshop of another skill (D623, D643).
    private async Task<bool> PutInAsync(BotContext context, SmithmagicQueueEntry entry, CancellationToken cancellationToken)
    {
        if (context.State.Workshop is { Item: { } held } && held.InstanceId != entry.ItemUid)
            await WorkshopEntry.TakeOutAsync(context, held.InstanceId, cancellationToken).ConfigureAwait(false);

        return await ToWorkshopAsync(context, new SmithmagicStart(entry.ItemId, entry.ItemUid), cancellationToken).ConfigureAwait(false);
    }

    // The queue's object is done: the cycle passes it from now on (D643).
    private void Finish(BotContext context, int itemUid)
    {
        var key = context.State.Key;

        SmithmagicLog.QueueItemDone(context.Log, key.CharacterId, itemUid);
        _queues!.Update(key, queue => queue.With(itemUid, entry => entry with { Status = SmithmagicQueueStatus.Done }));
        _attempted = true;
    }

    // Writes a note in the character's journal, in the app's language (D637).
    private void Note(BotContext context, string key, params object[] values)
    {
        var culture = CultureInfo.CurrentUICulture;
        var text = string.Format(culture, SmithmagicTexts.Text(key).In(culture), values);

        context.Actor.Journal.Add(new NoteEntry(context.Time.GetUtcNow(), context.Actor.Activity?.Activity.Name ?? Name, text));
    }

    private string ItemName(int itemId, CultureInfo culture)
    {
        return _texts is not null && _tables.Items.TryGetItem(itemId, out var item) && _texts.TryGet(TextLanguages.Of(culture.TwoLetterISOLanguageName), item.NameId, out var name)
            ? name
            : itemId.ToString(culture);
    }

    private string CharacteristicName(int characteristicId, CultureInfo culture)
    {
        return _texts is not null && _tables.Characteristics.TryGetCharacteristic(characteristicId, out var characteristic) && _texts.TryGet(TextLanguages.Of(culture.TwoLetterISOLanguageName), characteristic.NameId, out var name)
            ? name
            : characteristicId.ToString(culture);
    }

    private void Ends(SmithmagicEnd end, int? characteristic)
    {
        Volatile.Write(ref _session, Session with { End = end, EndCharacteristic = characteristic });
    }

    private SmithmagicTables Tables(BotContext context)
    {
        try
        {
            return new SmithmagicTables(_tables);
        }
        catch (ArgumentException exception)
        {
            throw Paused(context, null, GameText.Of(SmithmagicTexts.Text("PauseLines"), GameTextValue.Of(exception.Message)), exception.Message);
        }
    }

    // Says what the run waits for, then waits, at most the answer's delay, for the workshop to change: the next step looks again.
    private async Task<bool> WaitAsync(BotContext context, GameText waiting, Func<CharacterState, bool> changed, CancellationToken cancellationToken)
    {
        Volatile.Write(ref _report, new ActivityReport { Doing = waiting, Counts = Counts(0), Recent = _recent });
        await context.WaitUntilAsync(changed, context.Delays.Answer, cancellationToken).ConfigureAwait(false);

        return true;
    }

    private SnapshotReading Read(CharacterState state, Reading reading)
    {
        if (state.Workshop is not { Item: { } item } workshop)
            return new SnapshotReading(null, new StrategyPause("The workshop closed, or its item was taken out."));

        if ((item.TemplateId, item.InstanceId) != _target)
            return new SnapshotReading(null, new StrategyPause("The item in the workshop changed while a rune was applied."));

        var runes = _smithmagic!.Runes;

        // The workshop may use the inventory's stacks, the bank's among them once the player ticked it (D617).
        var live = state.Inventory.Values.Where(stack => runes.Contains(stack.ItemId)).Select(stack => new ForgeItem { TemplateId = stack.ItemId, InstanceId = stack.Uid, Quantity = stack.Quantity }).ToList();

        return StrategySnapshots.Normalize(
            new ForgeTarget(item, workshop.MagicPool),
            live,
            reading.Plans,
            _smithmagic.Catalog,
            _smithmagic.EffectCharacteristics,
            allowOvermage: true,
            readOnlyCharacteristics: reading.ReadOnly,
            trackedCharacteristics: reading.Exo is { } exo ? [exo] : null);
    }

    private StrategyDecision Decide(SnapshotReading snapshot, Reading reading)
    {
        if (snapshot.Snapshot is not { } read)
            return snapshot.Pause!;

        // An overmaged line at its maximum or past it is the overmage's, not one DofusFM pays for; until every overmage is
        // reached, the reliquat is kept, as it takes an overmage rune's failure before any line (D653).
        var overmage = OvermageOf(read, reading.Plans);
        var lines = reading.Plans.Where(plan => plan.Overmage is null || read.ValueOf(plan.CharacteristicId) < plan.NaturalMax).ToList();
        var decision = DofusFm.Choose(read, lines, _smithmagic!.Catalog, keepPool: overmage is not null);

        if (decision is StrategyDone && overmage is not null)
            return DofusFm.ChooseOvermage(read, overmage, reading.Plans, _smithmagic.Catalog);

        // Once nothing is left to raise, an exo run applies its rune until the item has the line.
        return decision is StrategyDone && reading.Exo is { } exo ? DofusFm.ChooseExo(read, exo, _smithmagic.Catalog) : decision;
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

    private ActivityException Paused(BotContext context, (ImmutableArray<ActivityLine> Lines, int Pool)? shown, GameText reason, string message)
    {
        SmithmagicLog.Paused(context.Log, context.State.Key.CharacterId, Runes, message);
        Ends(SmithmagicEnd.Paused, null);

        // The reason is the run's failure, which the app says as its problem: the report keeps the lines as they were.
        Show(shown ?? (Report?.Lines ?? [], 0), Report?.Doing ?? reason, null);

        return new ActivityException($"Smithmagic paused: {message}", reason) { IsFinal = true };
    }

    // A rune the run chose and the bags lack, the setup not restocking: the run stops, saying which rune and which line, in the
    // run's status, its summary and the journal's line for the run's end (D639).
    private ActivityException RuneOut(BotContext context, (ImmutableArray<ActivityLine> Lines, int Pool) shown, int rune, int characteristic, string reason)
    {
        var culture = CultureInfo.CurrentUICulture;
        var said = GameText.Of(SmithmagicTexts.Text("PauseRuneOut"), GameTextValue.Item(rune), GameTextValue.Characteristic(characteristic));

        SmithmagicLog.RuneOut(context.Log, context.State.Key.CharacterId, Runes, rune, characteristic, reason);
        Ends(SmithmagicEnd.RuneOut, characteristic);
        Show(shown, said, said);

        return new ActivityException(string.Format(culture, SmithmagicTexts.Text("PauseRuneOut").In(culture), ItemName(rune, culture), CharacteristicName(characteristic, culture)), said) { IsFinal = true };
    }

    private (ImmutableArray<ActivityLine> Lines, int Pool) Shown(SnapshotReading snapshot, Reading reading)
    {
        if (snapshot.Snapshot is not { } read)
            return (Report?.Lines ?? [], 0);

        var values = read.CurrentValues.ToDictionary(line => line.CharacteristicId, line => line.Value);

        return (LinesOf(reading.Setup, reading.Ranges, values), read.ReliquatUnits);
    }

    // The report replaced whole, from the thread that runs the activity.
    private void Show((ImmutableArray<ActivityLine> Lines, int Pool) shown, GameText doing, GameText? ended)
    {
        Volatile.Write(ref _report, new ActivityReport { Doing = doing, Lines = shown.Lines, Ended = ended, Counts = Counts(shown.Pool), Recent = _recent });
    }

    private ImmutableArray<ActivityCount> Counts(int pool)
    {
        return
        [
            new ActivityCount(GameText.Of(SmithmagicTexts.Text("CountRunes"), GameTextValue.Number(Runes))),
            new ActivityCount(GameText.Of(SmithmagicTexts.Text("CountCritical"), GameTextValue.Number(Volatile.Read(ref _criticals)))),
            new ActivityCount(GameText.Of(SmithmagicTexts.Text("CountNeutral"), GameTextValue.Number(Volatile.Read(ref _neutrals)))),
            new ActivityCount(GameText.Of(SmithmagicTexts.Text("CountFailure"), GameTextValue.Number(Volatile.Read(ref _failures)))),
            new ActivityCount(GameText.Of(SmithmagicTexts.Text("CountPool"), GameTextValue.Hundredths(pool))),
        ];
    }

    // What one step reads the workshop with: the item's setup now, its plans and lines, its exo, and what is only read.
    private sealed record Reading(SmithmagicSetup Setup, ImmutableArray<LinePlan> Plans, IReadOnlyList<NaturalRange> Ranges, int? Exo, HashSet<int> ReadOnly);
}
