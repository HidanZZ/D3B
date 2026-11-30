using D3B.Data.Monsters;
using D3B.Data.Tests.Packs;

namespace D3B.Data.Tests.Monsters;

public sealed class MonsterDropCatalogTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    // As client 3.7.14.18 holds them: a Bouftou (101) drops item 384 at 53 % and 2455 at 8.84 % at each of its five grades, the
    // latter also dropped by monster 31; and item 2428 at 1.06 % under a criterion.
    private static MonsterDropCatalog Catalog()
    {
        return new MonsterDropCatalog(
        [
            new MonsterDrop(101, 384, [53, 53, 53, 53, 53], 0, 63, false),
            new MonsterDrop(31, 2_455, [5, 6, 7], 0, 1, false),
            new MonsterDrop(101, 2_455, [8.84, 8.84, 8.84, 8.84, 8.84], 0, 63, false),
            new MonsterDrop(101, 2_428, [1.06, 1.06, 1.06, 1.06, 1.06], 0, 63, true),
        ]);
    }

    [Fact]
    public void AMonstersDropsKeepTheirOrderAndChanceByGrade()
    {
        var drops = Catalog().OfMonster(101);

        Assert.Equal([384, 2_455, 2_428], drops.Select(drop => drop.ItemId));
        Assert.Equal([8.84, 8.84, 8.84, 8.84, 8.84], drops[1].PercentByGrade);
        Assert.True(drops[2].HasCriteria);
        Assert.Empty(Catalog().OfMonster(64));
    }

    [Fact]
    public void AnItemsDropsNameEveryMonsterThatDropsIt()
    {
        var drops = Catalog().OfItem(2_455);

        Assert.Equal([31, 101], drops.Select(drop => drop.MonsterId));
        Assert.Equal([5.0, 6, 7], drops[0].PercentByGrade);
        Assert.Equal((0, 1), (drops[0].ProspectionThreshold, drops[0].MaxPerFight));
        Assert.Empty(Catalog().OfItem(303));
    }

    [Fact]
    public void TheCatalogReadsBackFromAPack()
    {
        using var pack = TestPacks.Open(_directory, TestPacks.Write(writer => writer.Add(MonsterDropCatalog.EntryName, Catalog())));

        var read = new GameTables(pack).MonsterDrops;

        Assert.Equal([1.06, 1.06, 1.06, 1.06, 1.06], read.OfItem(2_428).Single().PercentByGrade);
        Assert.Equal(4, read.All.Count);
    }

    [Fact]
    public void APackWrittenBeforeDropsHasNone()
    {
        using var pack = TestPacks.Open(_directory, TestPacks.Write(writer => writer.Add(MonsterCatalog.EntryName, TestTables.Monsters())));

        Assert.Throws<KeyNotFoundException>(() => new GameTables(pack).MonsterDrops);
        Assert.Throws<KeyNotFoundException>(() => new GameTables(pack).SubAreaMonsters);
    }
}
