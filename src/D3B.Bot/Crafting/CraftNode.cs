using System.Collections.Immutable;
using D3B.Data.Recipes;

namespace D3B.Bot.Crafting;

/// <summary>An item of a craft's tree: its quantity, what buying it and crafting it cost, and the way chosen (D625).</summary>
public sealed record CraftNode
{
    /// <summary>Gets the item.</summary>
    public required int ItemId { get; init; }

    /// <summary>Gets how many of it the craft needs.</summary>
    public required int Quantity { get; init; }

    /// <summary>Gets its recipe, or <see langword="null"/> when it has none.</summary>
    public Recipe? Recipe { get; init; }

    /// <summary>Gets the lots that buy exactly its quantity, or <see langword="null"/> when no lot price of it is known; it is bought only when they cover it all.</summary>
    public LotPlan? Purchase { get; init; }

    /// <summary>Gets its recipe's ingredients, each for the whole quantity, none without a recipe.</summary>
    public ImmutableArray<CraftNode> Ingredients { get; init; } = [];

    /// <summary>Gets whether the player asked for it to be bought, never crafted.</summary>
    public bool IsAlwaysBought { get; init; }

    /// <summary>Gets the way chosen.</summary>
    public CraftChoice Choice { get; init; }

    /// <summary>Gets what crafting it costs, its ingredients each had the way chosen, or <see langword="null"/> without a recipe or with an ingredient missing.</summary>
    public long? CraftCost => Recipe is not null && Ingredients.All(ingredient => ingredient.IsComplete) ? Ingredients.Sum(ingredient => ingredient.KnownCost) : null;

    /// <summary>Gets whether every price the way chosen needs is known.</summary>
    public bool IsComplete => Choice switch
    {
        CraftChoice.Buy => true,
        CraftChoice.Craft => Ingredients.All(ingredient => ingredient.IsComplete),
        _ => false,
    };

    /// <summary>Gets what the way chosen costs at the prices known, a part missing counted as nothing.</summary>
    public long KnownCost => Choice switch
    {
        CraftChoice.Buy => Purchase?.Cost ?? 0,
        CraftChoice.Craft => Ingredients.Sum(ingredient => ingredient.KnownCost),
        _ => 0,
    };

    /// <summary>Gets what the way chosen costs, or <see langword="null"/> while a price it needs is missing.</summary>
    public long? Cost => IsComplete ? KnownCost : null;

    /// <inheritdoc/>
    public bool Equals(CraftNode? other)
    {
        return other is not null && ItemId == other.ItemId && Quantity == other.Quantity && Choice == other.Choice && IsAlwaysBought == other.IsAlwaysBought
            && Equals(Purchase, other.Purchase) && Ingredients.SequenceEqual(other.Ingredients);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(ItemId, Quantity, Choice, Ingredients.Length);
    }
}
