using D3B.Bot.Runtime;
using D3B.Bot.Smithmagic;
using D3B.Data.Tests;

namespace D3B.Bot.Tests.Smithmagic;

public sealed class SmithmagicSetupsTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    // The Moss Amulet's lines as client 3.7.14.18 gives them, and the vitality's and chance's runes.
    private static readonly NaturalRange[] _ranges = [new(11, 16, 20), new(13, 16, 20), new(18, 2, 0)];

    private static readonly RuneDefinition[] _catalog = [new(1_523, 11, RuneTier.Normal, 5, 100), new(1_525, 13, RuneTier.Normal, 1, 100)];

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public void ASetupSavedIsReadBackByAnotherStoreOfTheFolder()
    {
        var folder = _directory.Combine("smithmagic");
        var setup = new SmithmagicSetup { ItemId = 8_253, Lines = [new() { Characteristic = 11, Floor = 19 }, new() { Characteristic = 13, Ignored = true }], Run = SmithmagicRun.Exo, Exo = ExoTarget.SpellDamage, StopOnDrop = DropStop.Range };

        new SmithmagicSetups(folder).Save(setup);

        var read = new SmithmagicSetups(folder).Find(8_253);

        Assert.NotNull(read);
        Assert.Equal(setup.Lines, read.Lines);
        Assert.Equal((SmithmagicRun.Exo, ExoTarget.SpellDamage, DropStop.Range), (read.Run, read.Exo, read.StopOnDrop));
        Assert.True(File.Exists(Path.Combine(folder, "8253.json")));
    }

    [Fact]
    public void ASetupDeletedIsGoneFromTheStoreAndTheFolder()
    {
        var folder = _directory.Combine("smithmagic");
        var setups = new SmithmagicSetups(folder);
        var changed = new List<int>();

        setups.Changed += (_, item) => changed.Add(item);
        setups.Save(new SmithmagicSetup { ItemId = 8_253 });
        setups.Delete(8_253);

        Assert.Null(setups.Find(8_253));
        Assert.Empty(new SmithmagicSetups(folder).All);
        Assert.Equal([8_253, 8_253], changed);
    }

    [Fact]
    public void AnItemWithNoSetupTakesTheEarlierToolsDefaults()
    {
        var setup = SmithmagicSetup.Default(8_253, _ranges, _catalog);

        // The critical's line no rune of the catalog raises: left out. The others to the middle of their range.
        Assert.Equal([new RuneLine { Characteristic = 11, Floor = 18 }, new RuneLine { Characteristic = 13, Floor = 18 }], setup.Lines);
        Assert.Equal((SmithmagicRun.Standard, DropStop.Never), (setup.Run, setup.StopOnDrop));
    }

    [Fact]
    public void ASetupIsReadAgainstTheItemsLinesNowDroppingTheGoneAndDefaultingTheNew()
    {
        var saved = new SmithmagicSetup { ItemId = 8_253, Lines = [new() { Characteristic = 13, Floor = 150, Ignored = true }, new() { Characteristic = 99, Floor = 3 }] };

        var read = saved.Reconcile(_ranges, _catalog);

        // In the item's order: vitality new, at its default; chance kept, its floor brought within the 101 of weight the game
        // lets it reach past its maximum (D651); 99 gone.
        Assert.Equal([new RuneLine { Characteristic = 11, Floor = 18 }, new RuneLine { Characteristic = 13, Floor = 101, Ignored = true }], read.Lines);
    }

    [Fact]
    public void AFileThatDoesNotReadIsLeftOut()
    {
        var folder = _directory.Combine("smithmagic");

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "8253.json"), "{ not json");

        Assert.Empty(new SmithmagicSetups(folder).All);
    }

    [Fact]
    public void ASetupExportedIsImportedWholeWithItsBudgetsPaceAndExoReckoning()
    {
        var file = _directory.Combine("moss.json");
        var setup = new SmithmagicSetup { ItemId = 8_253, Lines = [new() { Characteristic = 11, Floor = 19 }, new() { Characteristic = 13, Ignored = true }], StopOnDrop = DropStop.MovementPoints, MaxRunes = 300, MaxKamas = 2_000_000, Pace = SmithmagicPace.Custom, CustomPause = 900, ExoChance = 1.5m, ExoMinimumRoll = 90 };

        SmithmagicSetups.Export(setup, file);

        var read = SmithmagicSetups.Import(file);

        Assert.Equal(setup.Lines, read.Lines);
        Assert.Equal((8_253, DropStop.MovementPoints, (int?)300, (long?)2_000_000, SmithmagicPace.Custom, 900), (read.ItemId, read.StopOnDrop, read.MaxRunes, read.MaxKamas, read.Pace, read.CustomPause));
        Assert.Equal((1.5m, (int?)90), (read.ExoChance, read.ExoMinimumRoll));
    }

    [Fact]
    public void AFileOfNoSetupIsRefusedOnImport()
    {
        var file = _directory.Combine("other.json");

        File.WriteAllText(file, "{ \"Name\": \"a profile\" }");

        Assert.Throws<InvalidDataException>(() => SmithmagicSetups.Import(file));
    }

    [Fact]
    public void ASetupSavedBeforeBudgetsAndPaceRunsWithoutLimitAtTheFastestPaceItsPricesRefreshedPastTwelveHours()
    {
        var folder = _directory.Combine("smithmagic");

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "8253.json"), "{ \"ItemId\": 8253, \"Lines\": [ { \"Characteristic\": 11, \"Floor\": 19 } ], \"Run\": \"Standard\" }");

        var read = new SmithmagicSetups(folder).Find(8_253);

        Assert.NotNull(read);
        Assert.Equal(((int?)null, (long?)null, SmithmagicPace.X3, SmithmagicSetup.DefaultCustomPause), (read.MaxRunes, read.MaxKamas, read.Pace, read.CustomPause));
        Assert.Equal((true, 12), (read.RefreshPrices, read.PricesMaxHours));
        Assert.Equal(((decimal?)null, (int?)null), (read.ExoChance, read.ExoMinimumRoll));
    }

    // A setup saved before overmages, its targets at their maxima, reads and runs as it did: no line of it is an overmage (D651).
    [Fact]
    public void ASetupSavedBeforeOvermagesIsReadAsItWas()
    {
        var folder = _directory.Combine("smithmagic");

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "8253.json"), "{ \"ItemId\": 8253, \"Lines\": [ { \"Characteristic\": 11, \"Floor\": 20 }, { \"Characteristic\": 13, \"Floor\": 20, \"Ignored\": true } ], \"Run\": \"Standard\", \"StopOnDrop\": \"ActionPoints\" }");

        var saved = new SmithmagicSetups(folder).Find(8_253)!;
        var read = saved.Reconcile(_ranges, _catalog);

        Assert.Equal<RuneLine>(saved.Lines, read.Lines);
        Assert.Equal(DropStop.ActionPoints, read.StopOnDrop);
        Assert.All(LinePlans.Build(_ranges, read.Lines, _catalog), plan => Assert.Null(plan.Overmage));
    }

    // A setup saved before the custom pause keeps its preset, and the bot's default pause should the player choose Custom (D636).
    [Fact]
    public void ASetupSavedBeforeTheCustomPauseKeepsItsPresetAndWaitsAsBefore()
    {
        var folder = _directory.Combine("smithmagic");

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "8253.json"), "{ \"ItemId\": 8253, \"Lines\": [ { \"Characteristic\": 11, \"Floor\": 19 } ], \"Run\": \"Standard\", \"Pace\": \"X1\" }");

        var read = new SmithmagicSetups(folder).Find(8_253);

        Assert.NotNull(read);
        Assert.Equal((SmithmagicPace.X1, 500), (read.Pace, read.CustomPause));
        Assert.Equal(TimeSpan.FromMilliseconds(1_500), SmithmagicActivity.PauseOf(read, BotDelays.Measured));
    }

    [Fact]
    public void ASetupCopiedToAnotherItemKeepsWhatItSaysOfTheLinesTheyShareAndDefaultsTheOthers()
    {
        // A ring of the same type, rolling vitality 30 to 60 and no chance.
        NaturalRange[] other = [new(11, 30, 60), new(18, 1, 3)];
        RuneDefinition[] catalog = [.. _catalog, new(7_433, 18, RuneTier.Normal, 1, 1_000)];
        var setup = new SmithmagicSetup { ItemId = 8_253, Lines = [new() { Characteristic = 11, Floor = 19, Ignored = false }, new() { Characteristic = 13, Floor = 20 }], Run = SmithmagicRun.Exo, Exo = ExoTarget.Range, MaxRunes = 50, Pace = SmithmagicPace.X2 };

        var copy = setup.CopyTo(9_000, other, catalog);

        Assert.Equal(9_000, copy.ItemId);
        Assert.Equal([new RuneLine { Characteristic = 11, Floor = 19 }, new RuneLine { Characteristic = 18, Floor = 2 }], copy.Lines);
        Assert.Equal((SmithmagicRun.Exo, ExoTarget.Range, (int?)50, SmithmagicPace.X2), (copy.Run, copy.Exo, copy.MaxRunes, copy.Pace));
    }

    // Before D641 an item's file held its one setup: it is read as the item's first, named from its run, then written in the new shape.
    [Fact]
    public void AnItemsSetupSavedBeforeSeveralIsReadAsItsFirstNamedFromItsRunAndKeepsItsIdOnceWrittenAgain()
    {
        var folder = _directory.Combine("smithmagic");

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "8253.json"), "{ \"ItemId\": 8253, \"Lines\": [ { \"Characteristic\": 11, \"Floor\": 19 } ], \"Run\": \"Exo\", \"Exo\": \"MovementPoints\" }");

        var read = Assert.Single(new SmithmagicSetups(folder).Of(8_253));
        var again = Assert.Single(new SmithmagicSetups(folder).Of(8_253));

        Assert.NotEqual(Guid.Empty, read.Id);
        Assert.Equal(read.DefaultName(System.Globalization.CultureInfo.CurrentUICulture), read.Name);
        Assert.Equal((SmithmagicRun.Exo, ExoTarget.MovementPoints, 19), (read.Run, read.Exo, read.Lines[0].Floor));
        Assert.Equal((read.Id, read.Name), (again.Id, again.Name));
        Assert.Contains("\"Setups\"", File.ReadAllText(Path.Combine(folder, "8253.json")), StringComparison.Ordinal);
    }

    [Fact]
    public void TwoSetupsOfOneItemAreKeptApartAndTheChosenIsTheOneARunReads()
    {
        var folder = _directory.Combine("smithmagic");
        var setups = new SmithmagicSetups(folder);
        var action = setups.Save(new SmithmagicSetup { Id = Guid.NewGuid(), Name = "Exo PA", ItemId = 8_253, Run = SmithmagicRun.Exo, Exo = ExoTarget.ActionPoints });
        var movement = setups.Save(new SmithmagicSetup { Id = Guid.NewGuid(), Name = "Exo PM", ItemId = 8_253, Run = SmithmagicRun.Exo, Exo = ExoTarget.MovementPoints });

        setups.Choose(action.Id);

        var read = new SmithmagicSetups(folder);

        Assert.Equal([("Exo PA", ExoTarget.ActionPoints), ("Exo PM", ExoTarget.MovementPoints)], read.Of(8_253).Select(setup => (setup.Name, setup.Exo)));
        Assert.Equal(action.Id, read.Find(8_253)!.Id);
        Assert.Equal(ExoTarget.MovementPoints, read.Find(movement.Id)!.Exo);

        read.Delete(action.Id);

        Assert.Equal(movement.Id, Assert.Single(new SmithmagicSetups(folder).Of(8_253)).Id);
    }

    [Fact]
    public void AnExportWrittenBeforeSeveralSetupsIsImportedAsANewSetupBesideTheItemsOthers()
    {
        var folder = _directory.Combine("smithmagic");
        var file = _directory.Combine("old.json");
        var setups = new SmithmagicSetups(folder);
        var kept = setups.Save(new SmithmagicSetup { Id = Guid.NewGuid(), Name = "Exo PA", ItemId = 8_253, Run = SmithmagicRun.Exo, Exo = ExoTarget.ActionPoints });

        File.WriteAllText(file, "{ \"ItemId\": 8253, \"Lines\": [ { \"Characteristic\": 11, \"Floor\": 19 } ], \"Run\": \"Standard\", \"MaxRunes\": 300 }");

        var imported = setups.Save(SmithmagicSetups.Import(file));

        Assert.NotEqual(kept.Id, imported.Id);
        Assert.Equal(imported.DefaultName(System.Globalization.CultureInfo.CurrentUICulture), imported.Name);
        Assert.Equal([kept.Id, imported.Id], new SmithmagicSetups(folder).Of(8_253).Select(setup => setup.Id));
        Assert.Equal((int?)300, imported.MaxRunes);
    }
}
