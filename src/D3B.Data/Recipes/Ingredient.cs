namespace D3B.Data.Recipes;

/// <summary>An item a recipe takes, and how many of it (D624).</summary>
/// <param name="ItemId">The item.</param>
/// <param name="Quantity">How many of it one craft takes, at least 1.</param>
public readonly record struct Ingredient(int ItemId, int Quantity);
