namespace D3B.Data.Recipes;

/// <summary>How an item is crafted, from the client's <c>RecipesDataRoot</c> (D610).</summary>
/// <param name="ResultId">The item crafted, one a craft.</param>
/// <param name="JobId">The profession that crafts it.</param>
/// <param name="Level">The profession's level the recipe asks for.</param>
/// <param name="Ingredients">The items one craft takes, each once, in the client's order.</param>
public sealed record Recipe(int ResultId, int JobId, int Level, IReadOnlyList<Ingredient> Ingredients);
