using D3B.Data.Items;
using D3B.Data.Recipes;
using D3B.Data.Tests.Packs;

namespace D3B.Data.Tests.Recipes;

public sealed class RecipeCatalogTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    // As client 3.7.14.18 holds them: a sword (44) of 3 feathers (16512) and 3 ash (303), by job 11 at level 7, and item 49.
    private static RecipeCatalog Catalog()
    {
        return new RecipeCatalog([new Recipe(49, 11, 15, [new(1_673, 1), new(377, 3)]), new Recipe(44, 11, 7, [new(16_512, 3), new(303, 3)])]);
    }

    [Fact]
    public void AnItemsRecipeGivesItsJobLevelAndIngredientsInOrder()
    {
        var hat = Catalog().Find(44);

        Assert.NotNull(hat);
        Assert.Equal((44, 11, 7), (hat.ResultId, hat.JobId, hat.Level));
        Assert.Equal([new Ingredient(16_512, 3), new Ingredient(303, 3)], hat.Ingredients);
        Assert.Null(Catalog().Find(303));
    }

    [Fact]
    public void EveryRecipeIsListedByTheItemItCrafts()
    {
        Assert.Equal([44, 49], Catalog().All.Select(recipe => recipe.ResultId));
    }

    [Fact]
    public void TwoRecipesOfOneItemOrAQuantityUnderOneAreRefused()
    {
        Assert.Throws<ArgumentException>(() => new RecipeCatalog([new Recipe(44, 11, 7, [new(303, 3)]), new Recipe(44, 11, 7, [new(303, 1)])]));
        Assert.Throws<ArgumentException>(() => new RecipeCatalog([new Recipe(44, 11, 7, [new(303, 0)])]));
    }

    [Fact]
    public void TheCatalogReadsBackFromAPack()
    {
        using var pack = TestPacks.Open(_directory, TestPacks.Write(writer => writer.Add(RecipeCatalog.EntryName, Catalog())));

        var read = new GameTables(pack).Recipes;

        Assert.Equal([new Ingredient(1_673, 1), new Ingredient(377, 3)], read.Find(49)?.Ingredients);
        Assert.Equal(2, read.All.Count);
    }

    [Fact]
    public void APackWrittenBeforeRecipesHasNone()
    {
        using var pack = TestPacks.Open(_directory, TestPacks.Write(writer => writer.Add(ItemCatalog.EntryName, TestTables.Items())));

        Assert.Throws<KeyNotFoundException>(() => new GameTables(pack).Recipes);
    }
}
