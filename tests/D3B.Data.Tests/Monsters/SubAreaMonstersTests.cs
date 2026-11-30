using D3B.Data.Monsters;
using D3B.Data.Tests.Packs;

namespace D3B.Data.Tests.Monsters;

public sealed class SubAreaMonstersTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    // As client 3.7.14.18 holds them: monster 31 in sub-areas 1, 27 and 173; monster 101 in 5 and 27.
    private static SubAreaMonsters Table()
    {
        return new SubAreaMonsters(new Dictionary<int, IReadOnlyList<int>> { [27] = [101, 31], [1] = [31], [173] = [31], [5] = [101], [440] = [] });
    }

    [Fact]
    public void ASubAreasMonstersComeInAscendingOrder()
    {
        Assert.Equal([31, 101], Table().MonstersOf(27));
        Assert.Empty(Table().MonstersOf(440));
        Assert.Empty(Table().MonstersOf(9_999));
    }

    [Fact]
    public void AMonstersSubAreasAreFoundTheOtherWay()
    {
        Assert.Equal([1, 27, 173], Table().SubAreasOf(31));
        Assert.Equal([5, 27], Table().SubAreasOf(101));
        Assert.Empty(Table().SubAreasOf(64));
    }

    [Fact]
    public void TheTableReadsBackFromAPack()
    {
        using var pack = TestPacks.Open(_directory, TestPacks.Write(writer => writer.Add(SubAreaMonsters.EntryName, Table())));

        Assert.Equal([5, 27], new GameTables(pack).SubAreaMonsters.SubAreasOf(101));
    }
}
