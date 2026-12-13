using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Journal;
using D3B.Bot.Runtime;
using D3B.Bot.Selling;
using D3B.Bot.Settings;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Selling;

/// <summary>
/// The seller in a marketplace's sell tab, as the owner's capture of 13 December 2026 measured it (D687), at the owner's
/// prices: lots of 100 near 270,000 kamas, a floor of 2,000 kamas each.
/// </summary>
public sealed class SellerActivityTests
{
    private const int Rune = TestPlay.PaVitalityRuneId;
    private const int StackUid = 600;
    private const int LeadUid = 7_001;
    private const int NextUid = 7_002;
    private const int Lot = 100;
    private const long Floor = 2_000;
    private const long Carried = 10_000_000;

    private static SellerLot OnSale(int uid, long price)
    {
        return new SellerLot(uid, Rune, Lot, price);
    }

    private static SellerSettings Settings(long floor = Floor, bool listsStock = false, int mostLots = 5, int mostChanges = 6)
    {
        return new SellerSettings { Items = [new ItemSale(Rune, floor, ItemSaleLots.Hundred, listsStock, mostLots)], MostChangesPerHour = mostChanges };
    }

    /// <summary>The runes' marketplace open on its sell tab, the character carrying 250 runes and having some lots of 100 on sale.</summary>
    private static async Task<(TestConnection Connection, BotActor Bot)> InTheSellTabAsync(TestPlay play, params SellerLot[] lots)
    {
        var (connection, bot) = await play.EnterAsync(300, TestPlay.MapId);
        var inventory = new InventoryContentEvent { Kamas = Carried };
        var started = new MarketSellerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1_000 }, ItemTypes = { TestPlay.RuneType }, TaxPercent = 2, ChangeTaxPercent = 2, MostLots = 432 } };

        inventory.Objects.Add(new InventoryObject { Item = new ObjectItem { Uid = StackUid, ItemId = Rune, Quantity = 250 }, Position = InventoryItem.NotWorn });
        started.Lots.Add(lots.Select(lot => new MarketOwnLot { Price = lot.Price, SecondsLeft = 2_000_000, Object = new MarketLotObject { Uid = lot.Uid, ItemId = lot.ItemId, Quantity = lot.Quantity } }));
        connection.Server(inventory);
        connection.Server(started);
        await bot.ProcessedAsync();

        return (connection, bot);
    }

    private static MarketSellerPricesEvent Cheapest(long lotOfHundred)
    {
        return new MarketSellerPricesEvent { ItemId = Rune, AveragePrice = 2_715, Lots = new MarketLotPrices { Prices = { 0, 0, lotOfHundred, 0 } } };
    }

    /// <summary>What the server answers a price change, in the capture's order: the kamas the tax left, then the lot as it now is.</summary>
    private static void Repriced(TestConnection connection, int uid, long price, long kamas)
    {
        connection.Server(new KamasUpdateEvent { Kamas = kamas });
        connection.Server(new MarketPricesChangedEvent { Lots = { new MarketLotChanged { Uid = uid, Price = price, Quantity = Lot, SecondsLeft = 2_419_200 } } });
    }

    /// <summary>What the server answers a lot put on sale, in the capture's order, in one millisecond.</summary>
    private static void Listed(TestConnection connection, int uid, long price, long kamas, int left)
    {
        connection.Server(new KamasUpdateEvent { Kamas = kamas });
        connection.Server(new MarketLotAddedEvent { SecondsLeft = 2_419_200, Price = price, Object = new MarketLotObject { Uid = uid, ItemId = Rune, Quantity = Lot } });
        connection.Server(new ObjectQuantityEvent { Object = new ObjectQuantity { Uid = StackUid, Quantity = left } });
        connection.Server(new MarketSellResultEvent { Success = true });
    }

    private static List<string> Notes(BotActor bot)
    {
        return [.. bot.Journal.All().OfType<NoteEntry>().Select(note => note.Text)];
    }

    private static async Task StopAsync(TestPlay play, ActivityRun run)
    {
        run.Stop();
        await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion);
    }

    [Fact]
    public async Task ACompetitorUnderTheLeadIsUndercutByOneKamaAndTheTaxIsSaid()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheSellTabAsync(play, OnSale(LeadUid, 270_000), OnSale(NextUid, 271_500));
        var run = bot.StartActivity(new SellerActivity(Settings(), play.Tables, random: new Random(1)));

        Assert.Equal(new MarketItemPricesRequest { ItemId = Rune, Follow = true }, await TestWalks.SentAsync(play, connection, 1));
        Assert.Equal(new MarketSellerPricesRequest { ItemId = Rune }, await TestWalks.SentAsync(play, connection, 2));
        connection.Server(Cheapest(265_472));

        Assert.Equal(new MarketPriceChangeRequest { Lots = { new MarketPriceChange { Uid = LeadUid, Quantity = Lot, Price = 265_471 } } }, await TestWalks.SentAsync(play, connection, 3));
        Repriced(connection, LeadUid, 265_471, Carried - 5_309);
        await bot.ProcessedAsync();

        // The next check asks again, the item still followed: the other lot was never touched.
        Assert.Equal(new MarketSellerPricesRequest { ItemId = Rune }, await TestWalks.SentAsync(play, connection, 4));
        Assert.Contains("1548, lot of 100: repriced from 270,000 K to 265,471 K, tax 5,309 K", Notes(bot));
        Assert.Equal([265_471, 271_500], bot.State.Marketplace!.Lots.Select(lot => lot.Price));
        Assert.DoesNotContain(connection.Sent, request => request is MarketPriceChangeRequest { Lots: [{ Uid: NextUid }] });

        await StopAsync(play, run);
    }

    [Fact]
    public async Task ACompetitorUnderTheFloorLeavesTheLotWaitingSaidOnce()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheSellTabAsync(play, OnSale(LeadUid, 270_000));
        var run = bot.StartActivity(new SellerActivity(Settings(), play.Tables, random: new Random(1)));

        await TestWalks.SentAsync(play, connection, 2);
        connection.Server(Cheapest(199_900));
        await TestWalks.SentAsync(play, connection, 3);
        connection.Server(Cheapest(199_900));
        await TestWalks.SentAsync(play, connection, 4);

        Assert.DoesNotContain(connection.Sent, request => request is MarketPriceChangeRequest);
        Assert.Single(Notes(bot), note => note == "1548, lot of 100: a competitor sells at 199,900 K, at or under the floor of 200,000 K: waiting at 270,000 K");
        Assert.Single(run.Activity.Report!.Warnings);

        await StopAsync(play, run);
    }

    [Fact]
    public async Task TheNextLotLeadsOnceTheLeadIsSoldAndTheSaleIsRecorded()
    {
        await using var play = new TestPlay();
        var sales = new SalesBook();
        var (connection, bot) = await InTheSellTabAsync(play, OnSale(LeadUid, 265_471), OnSale(NextUid, 271_500));
        var run = bot.StartActivity(new SellerActivity(Settings(), play.Tables, sales, random: new Random(1)));

        await TestWalks.SentAsync(play, connection, 2);
        connection.Server(Cheapest(265_471));
        await bot.ProcessedAsync();

        // The lead sold: the tab no longer lists it, which wakes the seller before its next check.
        connection.Server(new MarketLotRemovedEvent { Uid = LeadUid });
        Assert.Equal(new MarketSellerPricesRequest { ItemId = Rune }, await TestWalks.SentAsync(play, connection, 3));
        connection.Server(Cheapest(268_000));

        Assert.Equal(new MarketPriceChangeRequest { Lots = { new MarketPriceChange { Uid = NextUid, Quantity = Lot, Price = 267_999 } } }, await TestWalks.SentAsync(play, connection, 4));

        var sale = Assert.Single(sales.Of(bot.Key));

        Assert.Equal((Rune, Lot, 265_471L), (sale.ItemId, sale.Quantity, sale.Price));
        Assert.Contains("1548, lot of 100: sold at 265,471 K", Notes(bot));

        await StopAsync(play, run);
    }

    [Fact]
    public async Task ALeadPricedUnderTheMarketplacesCheapestIsTakenAsSold()
    {
        await using var play = new TestPlay();
        var sales = new SalesBook();
        var (connection, bot) = await InTheSellTabAsync(play, OnSale(LeadUid, 265_471), OnSale(NextUid, 271_500));
        var run = bot.StartActivity(new SellerActivity(Settings(), play.Tables, sales, random: new Random(1)));

        // The cheapest lot listed is now another's, dearer than the lead: the lead is gone, though the tab still lists it.
        await TestWalks.SentAsync(play, connection, 2);
        connection.Server(Cheapest(268_000));

        Assert.Equal(new MarketPriceChangeRequest { Lots = { new MarketPriceChange { Uid = NextUid, Quantity = Lot, Price = 267_999 } } }, await TestWalks.SentAsync(play, connection, 3));
        Assert.Equal(265_471, Assert.Single(sales.Of(bot.Key)).Price);

        await StopAsync(play, run);
    }

    [Fact]
    public async Task TheWarGuardStopsRepricingOnceTheHoursChangesAreMade()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheSellTabAsync(play, OnSale(LeadUid, 270_000));
        var run = bot.StartActivity(new SellerActivity(Settings(mostChanges: 2), play.Tables, random: new Random(1)));

        await TestWalks.SentAsync(play, connection, 2);
        connection.Server(Cheapest(269_000));
        await TestWalks.SentAsync(play, connection, 3);
        Repriced(connection, LeadUid, 268_999, Carried - 5_380);

        await TestWalks.SentAsync(play, connection, 4);
        connection.Server(Cheapest(268_000));
        await TestWalks.SentAsync(play, connection, 5);
        Repriced(connection, LeadUid, 267_999, Carried - 10_740);

        // A third undercut within the hour: the lot keeps its price, said once.
        Assert.IsType<MarketSellerPricesRequest>(await TestWalks.SentAsync(play, connection, 6));
        connection.Server(Cheapest(267_000));
        Assert.IsType<MarketSellerPricesRequest>(await TestWalks.SentAsync(play, connection, 7));

        Assert.Equal(2, connection.Sent.Count(request => request is MarketPriceChangeRequest));
        Assert.Single(Notes(bot), note => note.StartsWith("1548: 2 price changes this hour, the most: waiting", StringComparison.Ordinal));

        await StopAsync(play, run);
    }

    [Fact]
    public async Task AChangeWhoseTaxCostsMoreThanItBringsAboveTheFloorIsSkipped()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheSellTabAsync(play, OnSale(LeadUid, 270_000));
        var run = bot.StartActivity(new SellerActivity(Settings(floor: 2_650), play.Tables, random: new Random(1)));

        // 265,099 would keep 99 kamas above the floor of 265,000, and cost 5,302 of tax.
        await TestWalks.SentAsync(play, connection, 2);
        connection.Server(Cheapest(265_100));
        await TestWalks.SentAsync(play, connection, 3);

        Assert.DoesNotContain(connection.Sent, request => request is MarketPriceChangeRequest);
        Assert.Contains("1548, lot of 100: repricing at 265,099 K would cost 5,302 K of tax, more than it brings above the floor: left at 270,000 K", Notes(bot));

        await StopAsync(play, run);
    }

    [Fact]
    public async Task NewStockIsPutOnSaleUnderTheCompetitorUpToTheProfilesLots()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheSellTabAsync(play);
        var run = bot.StartActivity(new SellerActivity(Settings(listsStock: true, mostLots: 2), play.Tables, random: new Random(1)));

        await TestWalks.SentAsync(play, connection, 2);
        connection.Server(Cheapest(265_472));

        Assert.Equal(new MarketSellRequest { Uid = StackUid, Quantity = Lot, Price = 265_471 }, await TestWalks.SentAsync(play, connection, 3));
        Listed(connection, 9_001, 265_471, Carried - 5_309, 150);

        // The second lot joins the first at its price: the seller never undercuts itself.
        Assert.Equal(new MarketSellRequest { Uid = StackUid, Quantity = Lot, Price = 265_471 }, await TestWalks.SentAsync(play, connection, 4));
        Listed(connection, 9_002, 265_471, Carried - 10_618, 50);

        Assert.IsType<MarketSellerPricesRequest>(await TestWalks.SentAsync(play, connection, 5));
        Assert.Equal(2, connection.Sent.Count(request => request is MarketSellRequest));
        Assert.Contains("1548, lot of 100: put on sale at 265,471 K, tax 5,309 K", Notes(bot));

        await StopAsync(play, run);
    }

    [Fact]
    public async Task ARefusedListingStopsTheItemAndSaysWhy()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheSellTabAsync(play);
        var run = bot.StartActivity(new SellerActivity(Settings(listsStock: true, mostLots: 2), play.Tables, random: new Random(1)));

        await TestWalks.SentAsync(play, connection, 2);
        connection.Server(Cheapest(265_472));
        await TestWalks.SentAsync(play, connection, 3);
        connection.Server(new MarketSellResultEvent { Success = false });

        Assert.Equal(ActivityOutcome.Failed, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Contains("1548: stopped, the server refused a lot put on sale", Notes(bot));
        Assert.Single(connection.Sent, request => request is MarketSellRequest);
    }
}
