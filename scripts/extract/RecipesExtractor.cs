using D3B.Data.Items;
using D3B.Data.Jobs;
using D3B.Data.Recipes;
using D3B.Scripts.Unity;

namespace D3B.Scripts.Extract;

/// <summary>Reads the items' recipes: the item crafted, the profession, its level and the ingredients with their quantities (D610).</summary>
/// <remarks>
/// A craft's cost is read off its ingredients, so a recipe of an ingredient listed twice, of quantities and ingredients that
/// do not pair, of a quantity under 1, or of a profession the client lacks fails the extraction. Recipes crafting an item,
/// or taking one, that the items' table lacks are counted, and kept: the pages name such an item by its id.
/// </remarks>
internal static class RecipesExtractor
{
    public static IReadOnlyList<string> Inputs(ClientInstall client)
    {
        return [UnityDataTable.PathOf(client, "recipes")];
    }

    public static RecipeCatalog Read(ClientInstall client, ItemCatalog items, JobCatalog jobs)
    {
        try
        {
            var recipes = new List<Recipe>();

            foreach (var (key, record) in UnityDataTable.Read(client, "recipes"))
            {
                var result = record.Int32("resultId");
                var job = record.Int32("jobId");
                var ingredients = record.Int32Array("ingredientIds");
                var quantities = record.Int32Array("quantities");

                if (result != key)
                    throw new InvalidDataException($"The recipe of key {key} crafts item {result}.");

                if (ingredients.Length != quantities.Length || ingredients.Length is 0)
                    throw new InvalidDataException($"The recipe of item {result} lists {ingredients.Length} ingredients and {quantities.Length} quantities.");

                if (ingredients.Distinct().Count() != ingredients.Length || quantities.Any(quantity => quantity < 1))
                    throw new InvalidDataException($"The recipe of item {result} lists an ingredient twice, or a quantity under 1.");

                if (!jobs.TryGetJob(job, out _))
                    throw new InvalidDataException($"The recipe of item {result} belongs to job {job}, which the client does not hold.");

                recipes.Add(new Recipe(result, job, record.Int32("resultLevel"), [.. ingredients.Zip(quantities, (item, quantity) => new Ingredient(item, quantity))]));
            }

            var catalog = new RecipeCatalog(recipes);
            var unknownResults = recipes.Count(recipe => !items.TryGetItem(recipe.ResultId, out _));
            var unknownIngredients = recipes.SelectMany(recipe => recipe.Ingredients).Select(ingredient => ingredient.ItemId).Distinct().Count(item => !items.TryGetItem(item, out _));

            Console.WriteLine($"Recipes: {recipes.Count:N0}, of {recipes.Select(recipe => recipe.JobId).Distinct().Count():N0} jobs, {recipes.Sum(recipe => recipe.Ingredients.Count):N0} ingredients; crafting an item the items lack: {unknownResults:N0}; ingredients the items lack: {unknownIngredients:N0}");

            return catalog;
        }
        catch (Exception exception) when (exception is ArgumentException or OverflowException)
        {
            throw new InvalidDataException($"The recipes' table does not fit what the extractor measured: {exception.Message}", exception);
        }
    }
}
