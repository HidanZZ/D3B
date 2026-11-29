using D3B.Data.Items;

namespace D3B.Data.Tests.Items;

public sealed class ItemEffectCatalogTests
{
    // Rune Vi's bonus, then the Moss Amulet's lines, as client 3.7.14.18 gives them.
    private static ItemEffectCatalog Catalog()
    {
        return new ItemEffectCatalog(
            new ItemEffectList[] { new() { ItemId = 1_523, FirstEffect = 0, EffectCount = 1 }, new() { ItemId = 8_253, FirstEffect = 1, EffectCount = 3 } },
            new ItemEffect[]
            {
                new() { EffectId = 125, DiceNum = 5 },
                new() { EffectId = 125, DiceNum = 16, DiceSide = 20 },
                new() { EffectId = 123, DiceNum = 16, DiceSide = 20 },
                new() { EffectId = 115, DiceNum = 2 },
            });
    }

    [Fact]
    public void AnItemsEffectsAreItsSliceInTheClientsOrder()
    {
        var effects = Catalog().EffectsOf(8_253).ToArray();

        Assert.Equal([125, 123, 115], effects.Select(effect => effect.EffectId));
        Assert.Equal([(16, 20), (16, 20), (2, 2)], effects.Select(effect => (effect.Least, effect.Most)));
    }

    [Fact]
    public void AnItemTheCatalogLacksHasNoEffect()
    {
        Assert.True(Catalog().EffectsOf(303).IsEmpty);
    }

    [Fact]
    public void ListsOutOfOrderOrSlicesThatDoNotFollowAreRefused()
    {
        var effect = new ItemEffect[] { new() { EffectId = 125, DiceNum = 5 } };

        Assert.Throws<ArgumentException>(() => new ItemEffectCatalog(new ItemEffectList[] { new() { ItemId = 2 }, new() { ItemId = 1 } }, ReadOnlyMemory<ItemEffect>.Empty));
        Assert.Throws<ArgumentException>(() => new ItemEffectCatalog(new ItemEffectList[] { new() { ItemId = 1, FirstEffect = 0, EffectCount = 2 } }, effect));
    }
}
