using D3B.Bot.Market;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>Marketplace prices set by a test, each seen at the same time.</summary>
internal sealed class TestItemPrices : IItemPrices
{
    private readonly Dictionary<int, ItemPrice> _prices = [];

    public event EventHandler<int>? Changed;

    public IReadOnlyDictionary<int, ItemPrice> All => _prices;

    public ItemPrice? Find(int itemId)
    {
        return _prices.GetValueOrDefault(itemId);
    }

    public void Set(int itemId, long unitPrice, DateTimeOffset? seenAt = null)
    {
        _prices[itemId] = new ItemPrice(itemId, unitPrice, 1, seenAt ?? DateTimeOffset.UnixEpoch);
        Changed?.Invoke(this, itemId);
    }
}
