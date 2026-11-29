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
        var saved = new SmithmagicSetup { ItemId = 8_253, Lines = [new() { Characteristic = 13, Floor = 50, Ignored = true }, new() { Characteristic = 99, Floor = 3 }] };

        var read = saved.Reconcile(_ranges, _catalog);

        // In the item's order: vitality new, at its default; chance kept, its floor brought within its range; 99 gone.
        Assert.Equal([new RuneLine { Characteristic = 11, Floor = 18 }, new RuneLine { Characteristic = 13, Floor = 20, Ignored = true }], read.Lines);
    }

    [Fact]
    public void AFileThatDoesNotReadIsLeftOut()
    {
        var folder = _directory.Combine("smithmagic");

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "8253.json"), "{ not json");

        Assert.Empty(new SmithmagicSetups(folder).All);
    }
}
