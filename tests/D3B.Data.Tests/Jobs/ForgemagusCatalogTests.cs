using D3B.Data.Jobs;

namespace D3B.Data.Tests.Jobs;

public sealed class ForgemagusCatalogTests
{
    [Fact]
    public void AnItemTypeNamesTheSmithmagicSkillThatWorksOnIt()
    {
        // As client 3.7.14.18 has them: amulets and rings by skill 168, hats and cloaks by 166.
        var catalog = new ForgemagusCatalog(new ForgemagusType[] { new(1, 168), new(9, 168), new(16, 166), new(17, 166) });

        Assert.True(catalog.TryGetSkill(9, out var ring));
        Assert.Equal(168, ring);
        Assert.True(catalog.TryGetSkill(16, out var hat));
        Assert.Equal(166, hat);
        Assert.False(catalog.TryGetSkill(78, out _));
    }

    [Fact]
    public void TypesOutOfOrderAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new ForgemagusCatalog(new ForgemagusType[] { new(9, 168), new(1, 168) }));
    }
}
