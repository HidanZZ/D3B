using D3B.Bot.Market;

namespace D3B.Bot.Tests.Market;

/// <summary>The kind of marketplace an item type goes to: only as a marketplace opened listed it (D624, D626).</summary>
public sealed class MarketplacesTests
{
    [Theory]
    [InlineData(78, MarketplaceKind.Runes)]
    [InlineData(38, MarketplaceKind.Resources)]
    [InlineData(1, MarketplaceKind.Equipment)]
    [InlineData(33, MarketplaceKind.Consumables)]
    [InlineData(100, MarketplaceKind.Consumables)]
    public void ATypeAMarketplaceListedAsItOpenedGoesToIt(int typeId, MarketplaceKind kind)
    {
        Assert.Equal(kind, Marketplaces.KindOf(typeId));
    }

    [Theory]
    [InlineData(248)]
    [InlineData(199)]
    [InlineData(18)]
    [InlineData(85)]
    [InlineData(83)]
    public void ATypeNoMarketplaceListedAsItOpenedGoesNowhere(int typeId)
    {
        // A cosmetic shield, a costume, a pet, a full soul stone and a soul stone: the kinds never opened are not guessed.
        Assert.Null(Marketplaces.KindOf(typeId));
    }
}
