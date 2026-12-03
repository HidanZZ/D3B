namespace D3B.Bot.Crafting;

/// <summary>An item a craft buys, all its nodes bought counted together (D611).</summary>
/// <param name="ItemId">The item.</param>
/// <param name="Quantity">How many the craft needs of it.</param>
/// <param name="IsPriced">Whether a price of it is known; one not priced is still needed.</param>
public readonly record struct ShoppingLine(int ItemId, int Quantity, bool IsPriced);
