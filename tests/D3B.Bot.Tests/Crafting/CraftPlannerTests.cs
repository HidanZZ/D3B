using D3B.Bot.Crafting;
using D3B.Bot.Market;
using D3B.Data.Recipes;

namespace D3B.Bot.Tests.Crafting;

public sealed class CraftPlannerTests
{
    // A hat of 2 threads and 3 wools; a thread is crafted of 5 wools; a lone wool sells 10, a thread 100.
    private const int Hat = 1;
    private const int Thread = 2;
    private const int Wool = 3;
    private const int Leather = 4;

    private static readonly RecipeCatalog _recipes = new([
        new Recipe(Hat, 27, 10, [new Ingredient(Thread, 2), new Ingredient(Wool, 3)]),
        new Recipe(Thread, 27, 1, [new Ingredient(Wool, 5)]),
    ]);

    private static Func<int, IReadOnlyList<LotPrice>?> Prices(Dictionary<int, LotPrice[]> prices)
    {
        return item => prices.TryGetValue(item, out var lots) ? lots : null;
    }

    [Fact]
    public void AnIngredientIsCraftedWhenItsOwnIngredientsCostLessThanBuyingIt()
    {
        var plan = CraftPlanner.Plan(_recipes, Hat, 1, Prices(new() { [Thread] = [new(1, 100)], [Wool] = [new(1, 10)] }), new HashSet<int>());

        var thread = plan.Ingredients[0];

        Assert.Equal(CraftChoice.Craft, plan.Choice);
        Assert.Equal(CraftChoice.Craft, thread.Choice);
        Assert.Equal(10, thread.Ingredients[0].Quantity);
        Assert.Equal(100, thread.CraftCost);
        Assert.Equal(200, thread.Purchase!.Cost);

        // 2 threads of 5 wools each, and 3 wools: 13 wools at 10.
        Assert.Equal(130, plan.Cost);
    }

    [Fact]
    public void AnIngredientIsBoughtWhenItsLotsCostLessThanCraftingIt()
    {
        var plan = CraftPlanner.Plan(_recipes, Hat, 1, Prices(new() { [Thread] = [new(1, 40)], [Wool] = [new(1, 10)] }), new HashSet<int>());

        Assert.Equal(CraftChoice.Buy, plan.Ingredients[0].Choice);
        Assert.Equal(80 + 30, plan.Cost);
    }

    [Fact]
    public void AnIngredientTheTreeBuysAlwaysIsBoughtEvenWhenCraftingCostsLess()
    {
        var plan = CraftPlanner.Plan(_recipes, Hat, 1, Prices(new() { [Thread] = [new(1, 100)], [Wool] = [new(1, 10)] }), new HashSet<int> { Thread });

        Assert.True(plan.Ingredients[0].IsAlwaysBought);
        Assert.Equal(CraftChoice.Buy, plan.Ingredients[0].Choice);
        Assert.Equal(200 + 30, plan.Cost);
    }

    [Fact]
    public void AnIngredientWithoutAPriceButWithARecipeIsCraftedAndOneWithNeitherIsMissing()
    {
        var recipes = new RecipeCatalog([new Recipe(Hat, 27, 10, [new Ingredient(Thread, 2), new Ingredient(Leather, 1)]), new Recipe(Thread, 27, 1, [new Ingredient(Wool, 5)])]);
        var plan = CraftPlanner.Plan(recipes, Hat, 1, Prices(new() { [Wool] = [new(1, 10)] }), new HashSet<int>());

        Assert.Equal(CraftChoice.Craft, plan.Ingredients[0].Choice);
        Assert.Equal(CraftChoice.Missing, plan.Ingredients[1].Choice);
        Assert.False(plan.IsComplete);
        Assert.Null(plan.Cost);
        Assert.Equal(100, plan.KnownCost);
        Assert.Equal([new ShoppingLine(Wool, 10, true), new ShoppingLine(Leather, 1, false)], CraftPlanner.ShoppingList(plan));
    }

    [Fact]
    public void IngredientsAreBoughtInExactLotsOfTheirWholeQuantity()
    {
        // 23 hats: 46 threads bought, 69 wools: 6 lots of 10 and 9 of 1.
        var plan = CraftPlanner.Plan(_recipes, Hat, 23, Prices(new() { [Thread] = [new(1, 40)], [Wool] = [new(1, 10), new(10, 80)] }), new HashSet<int>());
        var wool = plan.Ingredients[1];

        Assert.Equal(69, wool.Quantity);
        Assert.Equal([new LotPurchase(10, 6, 80), new LotPurchase(1, 9, 10)], wool.Purchase!.Lots);
        Assert.Equal((46 * 40) + 480 + 90, plan.Cost);
    }

    [Fact]
    public void AnIngredientWhoseLotsCannotCoverItIsNotBought()
    {
        // Only lots of 10 of the thread: 2 cannot be bought exactly, so it is crafted.
        var plan = CraftPlanner.Plan(_recipes, Hat, 1, Prices(new() { [Thread] = [new(10, 50)], [Wool] = [new(1, 10)] }), new HashSet<int>());

        Assert.Equal(CraftChoice.Craft, plan.Ingredients[0].Choice);
        Assert.Equal(2, plan.Ingredients[0].Purchase!.Uncovered);
    }

    [Fact]
    public void TheShoppingListCountsAnItemTheTreeBuysInSeveralPlacesOnce()
    {
        var plan = CraftPlanner.Plan(_recipes, Hat, 1, Prices(new() { [Thread] = [new(1, 100)], [Wool] = [new(1, 10)] }), new HashSet<int>());

        Assert.Equal([new ShoppingLine(Wool, 13, true)], CraftPlanner.ShoppingList(plan));
        Assert.Equal([Hat, Thread, Wool], CraftPlanner.ItemsOf(plan));
    }

    [Fact]
    public void AnItemInItsOwnIngredientsIsBoughtRatherThanLooped()
    {
        var recipes = new RecipeCatalog([new Recipe(Hat, 27, 10, [new Ingredient(Thread, 1)]), new Recipe(Thread, 27, 1, [new Ingredient(Hat, 1)])]);
        var plan = CraftPlanner.Plan(recipes, Hat, 1, Prices(new() { [Hat] = [new(1, 7)] }), new HashSet<int>());

        Assert.Equal(CraftChoice.Craft, plan.Ingredients[0].Choice);
        Assert.Equal(CraftChoice.Buy, plan.Ingredients[0].Ingredients[0].Choice);
        Assert.Equal(7, plan.Cost);
    }
}
