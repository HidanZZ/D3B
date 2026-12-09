using D3B.Bot.Characters;
using D3B.Bot.Market;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Market;

/// <summary>A lot bought on the open marketplace only at the price it lists just before, within its caps (D619).</summary>
public sealed class MarketBuyingTests
{
    private const int OfferUid = 31_667;
    private const int StackUid = 600;
    private const long Carried = 50_000;

    private static MarketItemPricesEvent Listed(int itemId, params long[] prices)
    {
        return new MarketItemPricesEvent { Number1 = TestPlay.RuneType, Number3 = itemId, Offers = { new MarketOffer { ItemId = itemId, Prices = { prices }, Uid = OfferUid } } };
    }

    /// <summary>The runes' marketplace open to buy, the character carrying kamas and ten Pa Vi.</summary>
    private static async Task<(TestConnection Connection, BotActor Bot)> AtTheMarketplaceAsync(TestPlay play)
    {
        var (connection, bot) = await play.EnterAsync(300, TestPlay.MapId);
        var inventory = new InventoryContentEvent { Kamas = Carried };

        inventory.Objects.Add(new InventoryObject { Item = new ObjectItem { Uid = StackUid, ItemId = TestPlay.PaVitalityRuneId, Quantity = 10 }, Position = InventoryItem.NotWorn });
        connection.Server(inventory);
        connection.Server(new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { TestPlay.RuneType } } });
        await bot.ProcessedAsync();

        return (connection, bot);
    }

    /// <summary>What the server answers a purchase, in the capture's order, in one millisecond.</summary>
    private static void Sold(TestConnection connection, long kamas, int quantity)
    {
        connection.Server(new MarketOfferUpdatedEvent { ItemId = TestPlay.PaVitalityRuneId, ItemType = TestPlay.RuneType, Uid = OfferUid, Prices = { 1_000, 9_000, 0, 0 } });
        connection.Server(new KamasUpdateEvent { Kamas = kamas });
        connection.Server(new ObjectQuantityEvent { Object = new ObjectQuantity { Uid = StackUid, Quantity = quantity } });
        connection.Server(new MarketBuyResultEvent { Number1 = OfferUid, Success = true });
    }

    [Fact]
    public async Task ALotIsBoughtAtThePriceTheMarketplaceListsJustBeforeThenTheItemIsNoLongerFollowed()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await AtTheMarketplaceAsync(play);
        var buying = bot.BuyAsync(TestPlay.PaVitalityRuneId, 10, 1_000, TestContext.Current.CancellationToken);

        // Listed again first: the price bought at is the one listed now, never one seen earlier.
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.PaVitalityRuneId, Follow = true }, await TestWalks.SentAsync(play, connection, 1));
        connection.Server(Listed(TestPlay.PaVitalityRuneId, 1_000, 9_000, 0, 0));

        Assert.Equal(new MarketBuyRequest { Quantity = 10, Uid = OfferUid, Price = 9_000 }, await TestWalks.SentAsync(play, connection, 2));
        Sold(connection, Carried - 9_000, 20);

        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.PaVitalityRuneId }, await TestWalks.SentAsync(play, connection, 3));

        var purchase = await TestWalks.AdvanceUntilDoneAsync(play.Time, buying);

        Assert.Equal(new MarketPurchase(PurchaseOutcome.Bought, TestPlay.PaVitalityRuneId, 10, 9_000, 9_000, 10), purchase);
        Assert.Equal(3, connection.Sent.Count);
        Assert.False(bot.IsPaused);
    }

    [Fact]
    public async Task APurchaseIsAnsweredWhicheverOfItsTwoFieldsNamesTheOffer()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await AtTheMarketplaceAsync(play);
        var buying = bot.BuyAsync(TestPlay.PaVitalityRuneId, 10, 1_000, TestContext.Current.CancellationToken);

        await TestWalks.SentAsync(play, connection, 1);
        connection.Server(Listed(TestPlay.PaVitalityRuneId, 1_000, 9_000, 0, 0));
        await TestWalks.SentAsync(play, connection, 2);

        // Which of the two names the offer is not measured on client 3.8.2.5 (D646).
        connection.Server(new KamasUpdateEvent { Kamas = Carried - 9_000 });
        connection.Server(new ObjectQuantityEvent { Object = new ObjectQuantity { Uid = StackUid, Quantity = 20 } });
        connection.Server(new MarketBuyResultEvent { Number3 = OfferUid, Success = true });

        Assert.Equal(PurchaseOutcome.Bought, (await TestWalks.AdvanceUntilDoneAsync(play.Time, buying)).Outcome);
    }

    [Fact]
    public async Task ALotListedAboveItsCapIsNotBought()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await AtTheMarketplaceAsync(play);

        // A lot of ten listed at 9,500 now: 950 a rune, above the cap of 900.
        var buying = bot.BuyAsync(TestPlay.PaVitalityRuneId, 10, 900, TestContext.Current.CancellationToken);

        await TestWalks.SentAsync(play, connection, 1);
        connection.Server(Listed(TestPlay.PaVitalityRuneId, 1_000, 9_500, 0, 0));

        Assert.Equal(PurchaseOutcome.TooExpensive, (await TestWalks.AdvanceUntilDoneAsync(play.Time, buying)).Outcome);
        Assert.DoesNotContain(connection.Sent, request => request is MarketBuyRequest);
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.PaVitalityRuneId }, connection.Sent[^1]);
    }

    [Fact]
    public async Task ALotTheKamasLeftToSpendCannotPayIsNotBought()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await AtTheMarketplaceAsync(play);
        var buying = bot.RunAsync((context, token) => context.BuyAsync(TestPlay.PaVitalityRuneId, 10, 1_000, 8_000, 0, token), TestContext.Current.CancellationToken);

        await TestWalks.SentAsync(play, connection, 1);
        connection.Server(Listed(TestPlay.PaVitalityRuneId, 1_000, 9_000, 0, 0));

        Assert.Equal(PurchaseOutcome.OverBudget, (await TestWalks.AdvanceUntilDoneAsync(play.Time, buying)).Outcome);
        Assert.DoesNotContain(connection.Sent, request => request is MarketBuyRequest);
    }

    [Fact]
    public async Task ALotDearerThanThePurseIsNotBought()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await AtTheMarketplaceAsync(play);
        var buying = bot.BuyAsync(TestPlay.PaVitalityRuneId, 100, 1_000, TestContext.Current.CancellationToken);

        await TestWalks.SentAsync(play, connection, 1);
        connection.Server(Listed(TestPlay.PaVitalityRuneId, 1_000, 9_000, 90_000, 0));

        Assert.Equal(PurchaseOutcome.NotEnoughKamas, (await TestWalks.AdvanceUntilDoneAsync(play.Time, buying)).Outcome);
        Assert.DoesNotContain(connection.Sent, request => request is MarketBuyRequest);
    }

    [Fact]
    public async Task ALotNobodySellsIsNotBought()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await AtTheMarketplaceAsync(play);
        var buying = bot.BuyAsync(TestPlay.PaVitalityRuneId, 1_000, 1_000, TestContext.Current.CancellationToken);

        await TestWalks.SentAsync(play, connection, 1);
        connection.Server(Listed(TestPlay.PaVitalityRuneId, 1_000, 9_000, 0, 0));

        Assert.Equal(PurchaseOutcome.NoOffer, (await TestWalks.AdvanceUntilDoneAsync(play.Time, buying)).Outcome);
    }

    [Fact]
    public async Task TheMarketplaceClosingBeforeThePurchaseIsAnsweredEndsIt()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await AtTheMarketplaceAsync(play);
        var buying = bot.BuyAsync(TestPlay.PaVitalityRuneId, 10, 1_000, TestContext.Current.CancellationToken);

        await TestWalks.SentAsync(play, connection, 1);
        connection.Server(Listed(TestPlay.PaVitalityRuneId, 1_000, 9_000, 0, 0));
        await TestWalks.SentAsync(play, connection, 2);
        connection.Server(new ExchangeLeaveEvent());

        var purchase = await TestWalks.AdvanceUntilDoneAsync(play.Time, buying);

        Assert.Equal((PurchaseOutcome.Closed, 0L, 0), (purchase.Outcome, purchase.Paid, purchase.Quantity));
        Assert.Equal(2, connection.Sent.Count);
        Assert.Null(bot.State.Marketplace);
    }

    [Fact]
    public async Task APurchaseTheServerRefusesIsSaid()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await AtTheMarketplaceAsync(play);
        var buying = bot.BuyAsync(TestPlay.PaVitalityRuneId, 10, 1_000, TestContext.Current.CancellationToken);

        await TestWalks.SentAsync(play, connection, 1);
        connection.Server(Listed(TestPlay.PaVitalityRuneId, 1_000, 9_000, 0, 0));
        await TestWalks.SentAsync(play, connection, 2);
        connection.Server(new MarketBuyResultEvent { Number1 = OfferUid });

        Assert.Equal(PurchaseOutcome.Refused, (await TestWalks.AdvanceUntilDoneAsync(play.Time, buying)).Outcome);
        Assert.Equal(Carried, bot.State.Kamas);
    }

    [Fact]
    public async Task NothingIsBoughtWithoutAMarketplaceOpenToBuyFrom()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await play.EnterAsync(300, TestPlay.MapId);
        var purchase = await bot.BuyAsync(TestPlay.PaVitalityRuneId, 10, 1_000, TestContext.Current.CancellationToken);

        Assert.Equal(PurchaseOutcome.NotOpen, purchase.Outcome);
        Assert.Empty(connection.Sent);
    }
}
