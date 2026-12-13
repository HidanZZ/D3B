using D3B.Bot.Characters;

namespace D3B.Bot.Selling;

/// <summary>Every lot the host's sellers saw sold, character by character, which D3B's database keeps for a later report (D687).</summary>
/// <remarks>One per host. Safe across threads.</remarks>
public sealed class SalesBook
{
    private readonly Lock _lock = new();
    private readonly Dictionary<CharacterKey, List<SoldLot>> _sales = [];

    /// <summary>Raised with a sale when one is recorded, not when one is remembered (<see cref="Remember"/>).</summary>
    /// <remarks>Raised on the thread that recorded it, a bot's loop: a handler must not wait.</remarks>
    public event Action<CharacterKey, SoldLot>? Kept;

    /// <summary>Takes back a sale recorded before, such as what the database kept, without raising <see cref="Kept"/>.</summary>
    /// <param name="character">The character that sold.</param>
    /// <param name="sale">The sale.</param>
    public void Remember(CharacterKey character, SoldLot sale)
    {
        ArgumentNullException.ThrowIfNull(sale);

        lock (_lock)
        {
            if (!_sales.TryGetValue(character, out var sales))
                _sales[character] = sales = [];

            sales.Add(sale);
        }
    }

    /// <summary>Records a sale.</summary>
    /// <param name="character">The character that sold.</param>
    /// <param name="sale">The sale.</param>
    public void Record(CharacterKey character, SoldLot sale)
    {
        Remember(character, sale);
        Kept?.Invoke(character, sale);
    }

    /// <summary>Gets a character's sales, in the order they were seen.</summary>
    /// <param name="character">The character.</param>
    /// <returns>Its sales.</returns>
    public IReadOnlyList<SoldLot> Of(CharacterKey character)
    {
        lock (_lock)
        {
            return _sales.TryGetValue(character, out var sales) ? [.. sales] : [];
        }
    }

    /// <summary>Gets how many of an item a character sold since a time.</summary>
    /// <param name="character">The character.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="since">The time.</param>
    /// <returns>The quantity, every lot's.</returns>
    public int SoldSince(CharacterKey character, int itemId, DateTimeOffset since)
    {
        lock (_lock)
        {
            return _sales.TryGetValue(character, out var sales) ? sales.Where(sale => sale.ItemId == itemId && sale.At >= since).Sum(sale => sale.Quantity) : 0;
        }
    }
}
