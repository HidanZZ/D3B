using System.Collections.Immutable;
using System.Globalization;

namespace D3B.Bot.Smithmagic;

/// <summary>What smithmagic does of an item, one of the setups of its kind, each named: each line's floor or that it is ignored, the run, its exo, the line whose drop stops it, its budgets, its pace, its restock and how fresh its prices must be (D603, D606, D607, D608, D629).</summary>
/// <remarks>
/// As the owner's earlier tool kept one setup by item, a setup is read against the item's lines as the pack gives them now
/// (<see cref="Reconcile"/>): a line the item no longer has is left out, a new one takes its default. An item may have several,
/// such as « Exo PA » and « Exo PM » for one ring, each its own <see cref="Id"/> (D629).
/// </remarks>
public sealed record SmithmagicSetup
{
    /// <summary>The custom pause of a setup that names none, in milliseconds: D3B's default pause between two steps (D624).</summary>
    public const int DefaultCustomPause = 500;

    /// <summary>Gets the item, by its identifier in the client's table.</summary>
    public required int ItemId { get; init; }

    /// <summary>Gets the setup's own id among its item's, which a queued object names; none for a setup not saved yet, nor one written before (D629).</summary>
    public Guid Id { get; init; }

    /// <summary>Gets the player's name for it, such as « Exo PM »; empty for a setup written before, which <see cref="SmithmagicSetups"/> names from its run (D629).</summary>
    public string Name { get; init; } = "";

    /// <summary>Gets what the run does of each line a rune raises, in the item's order.</summary>
    public ImmutableArray<RuneLine> Lines { get; init; } = [];

    /// <summary>Gets what the run does.</summary>
    public SmithmagicRun Run { get; init; }

    /// <summary>Gets the characteristic an exo run adds.</summary>
    public ExoTarget Exo { get; init; } = ExoTarget.ActionPoints;

    /// <summary>Gets the chance an exo rune takes on the item, in percent, which its exo's profit is reckoned at before any run is recorded, or <see langword="null"/> for the app's (D618).</summary>
    public decimal? ExoChance { get; init; }

    /// <summary>Gets the least roll of a base its exo's profit is reckoned on, in percent, or <see langword="null"/> for the app's (D618).</summary>
    public int? ExoMinimumRoll { get; init; }

    /// <summary>Gets which line going down stops a standard run.</summary>
    public DropStop StopOnDrop { get; init; }

    /// <summary>Gets the most runes a run passes before it stops, or <see langword="null"/> for no limit.</summary>
    public int? MaxRunes { get; init; }

    /// <summary>Gets the most kamas a run may cost, its runes at their marketplace prices and its purchases, or <see langword="null"/> for no limit.</summary>
    /// <remarks>A rune of no known price costs nothing toward it; a rune bought counts as bought, then again as used, so that the budget is never passed (D607).</remarks>
    public long? MaxKamas { get; init; }

    /// <summary>Gets how fast the run passes its runes; a setup saved before had the fastest, as D3B's runs did.</summary>
    public SmithmagicPace Pace { get; init; } = SmithmagicPace.X3;

    /// <summary>Gets the pause after a rune of the <see cref="SmithmagicPace.Custom"/> pace, in milliseconds, which a run keeps between <see cref="SmithmagicActivity.LeastAfterRune"/> and <see cref="SmithmagicActivity.MostAfterRune"/>; a setup saved before has D3B's default pause (D624).</summary>
    public int CustomPause { get; init; } = DefaultCustomPause;

    /// <summary>Gets whether and how the run buys the runes it lacks; a setup saved before has it off (D607).</summary>
    public RestockSetup Restock { get; init; } = new();

    /// <summary>Gets whether a run goes and reads its runes' prices at the runes' marketplace before its first rune on an item, when one has none or one older than <see cref="PricesMaxHours"/>; on unless the player turns it off, a setup saved before too (D608).</summary>
    public bool RefreshPrices { get; init; } = true;

    /// <summary>Gets how old a rune's price may be, in hours, before <see cref="RefreshPrices"/> goes and reads it again.</summary>
    public int PricesMaxHours { get; init; } = 12;

    /// <summary>Gets the setup an item has before one is saved, as the earlier tool offered it: each line raised to the middle of its range, none ignored, a standard run that no drop stops.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="ranges">Its natural lines.</param>
    /// <param name="catalog">The ordinary runes.</param>
    /// <returns>The setup.</returns>
    public static SmithmagicSetup Default(int itemId, IReadOnlyList<NaturalRange> ranges, IReadOnlyList<RuneDefinition> catalog)
    {
        return new SmithmagicSetup { ItemId = itemId }.Reconcile(ranges, catalog);
    }

    /// <summary>Gets the target of a line the setup does not name: the middle of its range, not ignored.</summary>
    /// <param name="range">The line.</param>
    /// <returns>Its target.</returns>
    public static RuneLine DefaultOf(NaturalRange range)
    {
        var maximum = range.Maximum == 0 ? range.Minimum : range.Maximum;

        return new RuneLine { Characteristic = range.CharacteristicId, Floor = range.Minimum + ((maximum - range.Minimum) / 2) };
    }

    /// <summary>Reads the setup against the item's lines now: a line a rune raises and no malus, in the item's order, its saved target kept within its range, else its default.</summary>
    /// <param name="ranges">The item's natural lines.</param>
    /// <param name="catalog">The ordinary runes.</param>
    /// <returns>The setup, a line each.</returns>
    public SmithmagicSetup Reconcile(IReadOnlyList<NaturalRange> ranges, IReadOnlyList<RuneDefinition> catalog)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        ArgumentNullException.ThrowIfNull(catalog);

        var raised = catalog.Select(rune => rune.CharacteristicId).ToHashSet();
        var saved = Lines.GroupBy(line => line.Characteristic).ToDictionary(lines => lines.Key, lines => lines.First());
        var lines = ranges.Where(range => raised.Contains(range.CharacteristicId) && range.Minimum >= 0).Select(range =>
        {
            var maximum = range.Maximum == 0 ? range.Minimum : range.Maximum;

            return saved.TryGetValue(range.CharacteristicId, out var line)
                ? line with { Floor = Math.Clamp(line.Floor, 0, maximum) }
                : DefaultOf(range);
        });

        return this with { Lines = [.. lines] };
    }

    /// <summary>Gets the setup made for another item, such as another of the same type: what it says of each line the other has, its run, exo, stops, pace and restock, the other's lines read as <see cref="Reconcile"/> reads them.</summary>
    /// <param name="itemId">The other item.</param>
    /// <param name="ranges">Its natural lines.</param>
    /// <param name="catalog">The ordinary runes.</param>
    /// <returns>The setup, for the other item.</returns>
    public SmithmagicSetup CopyTo(int itemId, IReadOnlyList<NaturalRange> ranges, IReadOnlyList<RuneDefinition> catalog)
    {
        return (this with { ItemId = itemId }).Reconcile(ranges, catalog);
    }

    /// <summary>Gets the runes a run of the setup may pass: those DofusFM may pick for its lines and targets, line by line, then its exo's rune for an exo run (D623).</summary>
    /// <remarks>What a restock buys and the prices a run reads, and the runes the setup's restock lists: a tier that would always go past its line's maximum is none of them.</remarks>
    /// <param name="ranges">The item's natural lines, the setup read against them as <see cref="Reconcile"/> reads it.</param>
    /// <param name="catalog">The ordinary runes.</param>
    /// <returns>The runes, each once.</returns>
    public IReadOnlyList<int> RunesOf(IReadOnlyList<NaturalRange> ranges, IReadOnlyList<RuneDefinition> catalog)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        ArgumentNullException.ThrowIfNull(catalog);

        var plans = LinePlans.Build(ranges, Reconcile(ranges, catalog).Lines, catalog);

        return [.. DofusFm.UsableRunes(plans, catalog, Run is SmithmagicRun.Exo ? (int)Exo : null).Select(rune => rune.TemplateId)];
    }

    /// <summary>Gets the name a setup of no name of its player's is given: its run's, such as « Exo PM » or « Standard » (D629).</summary>
    /// <param name="culture">The language to name it in.</param>
    /// <returns>The name.</returns>
    public string DefaultName(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);

        if (Run is not SmithmagicRun.Exo)
            return SmithmagicTexts.Resources.GetString("SetupStandard", culture) ?? nameof(SmithmagicRun.Standard);

        var exo = SmithmagicTexts.Resources.GetString("SetupExo" + Exo, culture) ?? Exo.ToString();

        return string.Format(culture, SmithmagicTexts.Resources.GetString("SetupExo", culture) ?? "Exo {0}", exo);
    }
}
