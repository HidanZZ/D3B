using D3B.Bot.Market;
using D3B.Data.Recipes;

namespace D3B.Bot.Crafting;

/// <summary>Costs a craft: for each ingredient, the cheaper of buying it in whole lots and crafting it from its own recipe, down the tree (D598).</summary>
/// <remarks>
/// An ingredient is crafted when its recipe's ingredients, each had their own cheaper way, cost less than its lots; bought
/// when its lots cost less, or when the player asked for it to be bought; missing when neither is priced. The item asked for
/// is always crafted: its cost is what the page weighs against its own price.
/// </remarks>
public static class CraftPlanner
{
    // Recipes nest a few levels deep in the client; the bound only stops a damaged table's loop.
    private const int DeepestLevel = 12;

    /// <summary>Costs a craft.</summary>
    /// <param name="recipes">The recipes.</param>
    /// <param name="itemId">The item to craft.</param>
    /// <param name="quantity">How many of it.</param>
    /// <param name="lotsOf">The lots on sale of an item and their prices, or <see langword="null"/> when none is known.</param>
    /// <param name="alwaysBought">The items the player buys, never crafts.</param>
    /// <returns>The tree, the item at its root.</returns>
    public static CraftNode Plan(RecipeCatalog recipes, int itemId, int quantity, Func<int, IReadOnlyList<LotPrice>?> lotsOf, IReadOnlySet<int> alwaysBought)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(lotsOf);
        ArgumentNullException.ThrowIfNull(alwaysBought);
        ArgumentOutOfRangeException.ThrowIfNegative(quantity);

        return NodeOf(recipes, itemId, quantity, lotsOf, alwaysBought, [], isRoot: true);
    }

    /// <summary>Lists what a craft buys, each item once with every quantity of it the tree buys.</summary>
    /// <param name="root">The craft's tree.</param>
    /// <returns>The items bought or missing a price, in the order the tree first names them.</returns>
    public static IReadOnlyList<ShoppingLine> ShoppingList(CraftNode root)
    {
        ArgumentNullException.ThrowIfNull(root);

        var lines = new List<ShoppingLine>();

        void Walk(CraftNode node)
        {
            if (node.Choice is CraftChoice.Craft)
            {
                foreach (var ingredient in node.Ingredients)
                    Walk(ingredient);

                return;
            }

            var index = lines.FindIndex(line => line.ItemId == node.ItemId);
            var priced = node.Choice is CraftChoice.Buy;

            if (index < 0)
                lines.Add(new ShoppingLine(node.ItemId, node.Quantity, priced));
            else
                lines[index] = lines[index] with { Quantity = lines[index].Quantity + node.Quantity, IsPriced = lines[index].IsPriced && priced };
        }

        Walk(root);

        return lines;
    }

    /// <summary>Lists every item of a craft's tree once, the root first: those whose prices tell buying from crafting.</summary>
    /// <param name="root">The craft's tree.</param>
    /// <returns>The items.</returns>
    public static IReadOnlyList<int> ItemsOf(CraftNode root)
    {
        ArgumentNullException.ThrowIfNull(root);

        var items = new List<int>();
        var seen = new HashSet<int>();

        void Walk(CraftNode node)
        {
            if (seen.Add(node.ItemId))
                items.Add(node.ItemId);

            foreach (var ingredient in node.Ingredients)
                Walk(ingredient);
        }

        Walk(root);

        return items;
    }

    private static CraftNode NodeOf(RecipeCatalog recipes, int itemId, int quantity, Func<int, IReadOnlyList<LotPrice>?> lotsOf, IReadOnlySet<int> alwaysBought, HashSet<int> path, bool isRoot)
    {
        // An item in its own ingredients, or a tree too deep, is bought: a damaged table must not loop.
        var recipe = path.Contains(itemId) || path.Count >= DeepestLevel ? null : recipes.Find(itemId);

        path.Add(itemId);

        var ingredients = recipe is null
            ? []
            : recipe.Ingredients.Select(ingredient => NodeOf(recipes, ingredient.ItemId, checked(ingredient.Quantity * quantity), lotsOf, alwaysBought, path, isRoot: false)).ToList();

        path.Remove(itemId);

        var purchase = isRoot ? null : lotsOf(itemId) is { } lots ? ExactLots.Split(quantity, lots) : null;
        var node = new CraftNode
        {
            ItemId = itemId,
            Quantity = quantity,
            Recipe = recipe,
            Purchase = purchase,
            Ingredients = [.. ingredients],
            IsAlwaysBought = !isRoot && alwaysBought.Contains(itemId),
        };

        return node with { Choice = ChoiceOf(node, isRoot) };
    }

    private static CraftChoice ChoiceOf(CraftNode node, bool isRoot)
    {
        if (isRoot)
            return node.Recipe is null ? CraftChoice.Missing : CraftChoice.Craft;

        if (node.IsAlwaysBought)
            return node.Purchase is { IsComplete: true } ? CraftChoice.Buy : CraftChoice.Missing;

        return (node.Purchase is { IsComplete: true } ? node.Purchase : null, node.CraftCost) switch
        {
            ({ } purchase, { } craft) => craft < purchase.Cost ? CraftChoice.Craft : CraftChoice.Buy,
            (not null, null) => CraftChoice.Buy,
            (null, not null) => CraftChoice.Craft,

            // Neither priced: an item with a recipe is crafted, so that what its ingredients lack is listed.
            _ => node.Recipe is null ? CraftChoice.Missing : CraftChoice.Craft,
        };
    }
}
