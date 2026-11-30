using System.Collections.Frozen;
using MemoryPack;

namespace D3B.Data.Recipes;

/// <summary>The items' recipes, one at most an item, by the item they craft (D597).</summary>
/// <remarks>
/// An entry of its own, so that a pack written before it still reads: it then has none, and only what needs it says so.
/// Kept as flat arrays sorted by the item crafted, an item's ingredients a slice of one array; the recipes are made once,
/// when the entry is read, and shared: nothing in them changes.
/// </remarks>
[MemoryPackable]
public sealed partial class RecipeCatalog
{
    /// <summary>The name of the pack entry holding the catalog.</summary>
    public const string EntryName = "recipes/catalog";

    private readonly FrozenDictionary<int, Recipe> _byResult;

    /// <summary>Gets every recipe, by ascending item crafted.</summary>
    [MemoryPackIgnore]
    public IReadOnlyList<Recipe> All { get; }

    [MemoryPackInclude]
    private int[] Results { get; }

    [MemoryPackInclude]
    private int[] Jobs { get; }

    [MemoryPackInclude]
    private int[] Levels { get; }

    // One more than the recipes: recipe i's ingredients run from Starts[i] to Starts[i + 1].
    [MemoryPackInclude]
    private int[] Starts { get; }

    [MemoryPackInclude]
    private int[] Items { get; }

    [MemoryPackInclude]
    private int[] Quantities { get; }

    /// <summary>Initializes a new instance of the <see cref="RecipeCatalog"/> class.</summary>
    /// <param name="recipes">The recipes, at most one an item crafted.</param>
    /// <exception cref="ArgumentException">Two recipes craft the same item, or an ingredient's quantity is not positive.</exception>
    public RecipeCatalog(IEnumerable<Recipe> recipes)
        : this(Flatten(recipes))
    {
    }

    private RecipeCatalog((int[] Results, int[] Jobs, int[] Levels, int[] Starts, int[] Items, int[] Quantities) flat)
        : this(flat.Results, flat.Jobs, flat.Levels, flat.Starts, flat.Items, flat.Quantities)
    {
    }

    [MemoryPackConstructor]
    private RecipeCatalog(int[] results, int[] jobs, int[] levels, int[] starts, int[] items, int[] quantities)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(starts);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(quantities);

        if (jobs.Length != results.Length || levels.Length != results.Length || starts.Length != results.Length + 1 || quantities.Length != items.Length)
            throw new ArgumentException("The recipes' arrays differ in length.", nameof(results));

        Tables.CheckAscending<int>(results, static id => id, "recipes");

        var all = new Recipe[results.Length];

        for (var i = 0; i < results.Length; i++)
        {
            if (starts[i] > starts[i + 1] || starts[i + 1] > items.Length)
                throw new ArgumentException($"The ingredients of recipe {results[i]} are out of the array.", nameof(starts));

            var ingredients = new Ingredient[starts[i + 1] - starts[i]];

            for (var j = 0; j < ingredients.Length; j++)
                ingredients[j] = new Ingredient(items[starts[i] + j], quantities[starts[i] + j]);

            all[i] = new Recipe(results[i], jobs[i], levels[i], ingredients);
        }

        Results = results;
        Jobs = jobs;
        Levels = levels;
        Starts = starts;
        Items = items;
        Quantities = quantities;
        All = all;
        _byResult = all.ToFrozenDictionary(recipe => recipe.ResultId);
    }

    /// <summary>Finds the recipe that crafts an item.</summary>
    /// <param name="resultItemId">The item.</param>
    /// <returns>Its recipe, or <see langword="null"/> when it is not crafted.</returns>
    public Recipe? Find(int resultItemId)
    {
        return _byResult.GetValueOrDefault(resultItemId);
    }

    private static (int[] Results, int[] Jobs, int[] Levels, int[] Starts, int[] Items, int[] Quantities) Flatten(IEnumerable<Recipe> recipes)
    {
        ArgumentNullException.ThrowIfNull(recipes);

        var sorted = recipes.OrderBy(recipe => recipe.ResultId).ToArray();
        var starts = new int[sorted.Length + 1];
        var items = new List<int>();
        var quantities = new List<int>();

        for (var i = 0; i < sorted.Length; i++)
        {
            starts[i] = items.Count;

            foreach (var ingredient in sorted[i].Ingredients)
            {
                if (ingredient.Quantity <= 0)
                    throw new ArgumentException($"Recipe {sorted[i].ResultId} takes {ingredient.Quantity} of item {ingredient.ItemId}.", nameof(recipes));

                items.Add(ingredient.ItemId);
                quantities.Add(ingredient.Quantity);
            }
        }

        starts[sorted.Length] = items.Count;

        return ([.. sorted.Select(recipe => recipe.ResultId)], [.. sorted.Select(recipe => recipe.JobId)], [.. sorted.Select(recipe => recipe.Level)], starts, [.. items], [.. quantities]);
    }
}
