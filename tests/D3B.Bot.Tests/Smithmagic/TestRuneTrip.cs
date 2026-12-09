using D3B.Bot.Characters;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;
using Google.Protobuf;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>
/// The server's side of a trip to the runes' marketplace (D619, D620): the amulet in the workshop, the tree of
/// <see cref="TestPlay.MapId"/>; the walks walked, the maps entered, the marketplace, the bush of <see cref="TestPlay.EastMapId"/>,
/// opened, its listings answered, and the workshop opened again.
/// </summary>
internal sealed class TestRuneTrip
{
    public const int AmuletUid = 900;
    public const int WorkshopSkill = 168;
    public const int WorkshopInstance = 523_832;
    public const int OfferUid = 5_269;
    public const int BoughtUid = 600;
    public const long Carried = 100_000;

    // The lots the marketplace sells by, in the order an offer lists their prices.
    private static readonly int[] _lotSizes = [1, 10, 100, 1000];

    private readonly TestPlay _play;
    private readonly TestConnection _connection;
    private int _read;

    /// <summary>
    /// Gets the runes DofusFM may pick for a setup of the amulet raising vitality and chance to 20 (D635): each line's Pa rune,
    /// and its normal one, which pays for the overmage a Pa rune may make. No Ra rune: each would always go past 20; nor the
    /// movement's, whose line the setup read against the amulet adds at a target of 0.
    /// </summary>
    public static int[] AmuletRunes => [TestPlay.VitalityRuneId, TestPlay.PaVitalityRuneId, TestPlay.ChanceRuneId, TestPlay.PaChanceRuneId];

    /// <summary>Initializes a new instance of the <see cref="TestRuneTrip"/> class.</summary>
    /// <param name="play">The play.</param>
    /// <param name="connection">The character's game connection.</param>
    public TestRuneTrip(TestPlay play, TestConnection connection)
    {
        _play = play;
        _connection = connection;
    }

    public static ObjectItem Amulet(int vitality, int chance)
    {
        var item = new ObjectItem { Uid = AmuletUid, ItemId = TestPlay.AmuletId, Quantity = 1 };

        item.Effects.Add(new ObjectEffect { ActionId = TestPlay.VitalityEffect, Integer = vitality });
        item.Effects.Add(new ObjectEffect { ActionId = TestPlay.ChanceEffect, Integer = chance });

        return item;
    }

    // What is on the workshop's map: the tree the tests list as the workshop, its skill offered.
    public static MapInformationEvent Workshop(int cell)
    {
        var information = TestPlay.Information(cell);

        information.InteractiveElements.Add(new InteractiveElement
        {
            ElementId = TestPlay.TreeElementId,
            InteractiveId = 120,
            OnCurrentMap = true,
            EnabledSkills = { new InteractiveSkill { SkillId = WorkshopSkill, InstanceId = WorkshopInstance } },
        });

        return information;
    }

    // What is on the marketplace's map: the bush the tests list as the runes' marketplace.
    public static MapInformationEvent Marketplace(int cell)
    {
        var information = TestPlay.Information(cell, TestPlay.EastMapId);

        information.InteractiveElements.Add(new InteractiveElement
        {
            ElementId = TestPlay.BushElementId,
            InteractiveId = 318,
            OnCurrentMap = true,
            EnabledSkills = { new InteractiveSkill { SkillId = 355, InstanceId = TestPlay.MarketplaceInstanceId } },
        });

        return information;
    }

    // The bags: every rune but the Pa Vi, which DofusFM chooses for vitality 16 of 20, unless some were bought, and the amulet when it is out.
    public static InventoryContentEvent Bags(bool withAmulet, int bought = 0)
    {
        var inventory = new InventoryContentEvent { Kamas = Carried };

        if (bought > 0)
            inventory.Objects.Add(new InventoryObject { Item = new ObjectItem { Uid = BoughtUid, ItemId = TestPlay.PaVitalityRuneId, Quantity = bought }, Position = InventoryItem.NotWorn });

        inventory.Objects.Add(new[] { (501, TestPlay.VitalityRuneId), (503, TestPlay.RaVitalityRuneId), (504, TestPlay.ChanceRuneId), (505, TestPlay.PaChanceRuneId) }
            .Select(rune => new InventoryObject { Item = new ObjectItem { Uid = rune.Item1, ItemId = rune.Item2, Quantity = 10 }, Position = InventoryItem.NotWorn }));

        if (withAmulet)
            inventory.Objects.Add(new InventoryObject { Item = Amulet(16, 20), Position = InventoryItem.NotWorn });

        return inventory;
    }

    public static ExchangeObjectsAddedEvent ItemIn()
    {
        var added = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        added.Objects.Add(new InventoryObject { Item = Amulet(16, 20), Position = InventoryItem.NotWorn });

        return added;
    }

    /// <summary>The player opened the workshop, the tree of <see cref="TestPlay.MapId"/>, standing beside it, and put the amulet in.</summary>
    public static async Task<(TestConnection Connection, BotActor Bot)> InTheWorkshopAsync(TestPlay play, int bought = 0)
    {
        var (connection, bot) = await play.EnterAsync(TestPlay.TreeCell + 14);

        connection.Server(Workshop(TestPlay.TreeCell + 14));
        connection.Server(Bags(withAmulet: false, bought));
        connection.Server(new WorkshopStartedEvent { SkillId = WorkshopSkill });
        connection.Server(ItemIn());
        await bot.ProcessedAsync();

        return (connection, bot);
    }

    public static MarketItemPricesEvent Listed(int itemId, params long[] prices)
    {
        return new MarketItemPricesEvent { Number1 = TestPlay.RuneType, Number3 = itemId, Offers = { new MarketOffer { ItemId = itemId, Prices = { prices }, Uid = OfferUid } } };
    }

    /// <summary>The next request past the walks, each walked and confirmed.</summary>
    public async Task<IMessage> NextAsync()
    {
        while (true)
        {
            var request = await TestWalks.SentAsync(_play, _connection, ++_read);

            if (request is not MapMovementRequest)
                return request;

            await TestWalks.WalkedAsync(_play, _connection, _read);
        }
    }

    /// <summary>Out of the workshop: the amulet back in the bags.</summary>
    public async Task LeaveTheWorkshopAsync(int bought = 0)
    {
        Assert.Equal(new DialogLeaveRequest(), await NextAsync());
        _connection.Server(new ExchangeLeaveEvent());
        _connection.Server(Bags(withAmulet: true, bought));
    }

    /// <summary>To the east map, by the map action, then the marketplace opened.</summary>
    public async Task ToTheMarketplaceAsync()
    {
        Assert.Equal(TestPlay.ActionCell, await TestWalks.WalkedAsync(_play, _connection, ++_read, new MapCurrentEvent { MapId = TestPlay.EastMapId }));
        _connection.Server(Marketplace(253));

        var use = Assert.IsType<InteractiveUseRequest>(await NextAsync());

        Assert.Equal((TestPlay.BushElementId, TestPlay.MarketplaceInstanceId), (use.ElementId, use.SkillInstanceId));
        _connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.BushElementId, ActorId = TestPlay.CharacterId, SkillId = 355 });
        _connection.Server(new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { TestPlay.RuneType } } });
    }

    /// <summary>A lot listed again, then bought: the server's answers in the capture's order, the request naming the lot's size and its price.</summary>
    public async Task BuyAsync(MarketItemPricesEvent listed, IMessage stack, long kamas, int lot = 10)
    {
        Assert.Equal(new MarketItemPricesRequest { ItemId = listed.Number3, Follow = true }, await NextAsync());
        _connection.Server(listed);

        var buy = Assert.IsType<MarketBuyRequest>(await NextAsync());

        Assert.Equal((lot, OfferUid, listed.Offers[0].Prices[Array.IndexOf(_lotSizes, lot)]), (buy.Quantity, buy.Uid, buy.Price));
        _connection.Server(new KamasUpdateEvent { Kamas = kamas });
        _connection.Server(stack);
        _connection.Server(new MarketBuyResultEvent { Number1 = OfferUid, Success = true });
        Assert.Equal(new MarketItemPricesRequest { ItemId = listed.Number3 }, await NextAsync());
    }

    /// <summary>A new stack in the bags, as a purchase brings it.</summary>
    public static ObjectAddedEvent Added(int uid, int itemId, int quantity)
    {
        return new ObjectAddedEvent { Object = new InventoryObject { Item = new ObjectItem { Uid = uid, ItemId = itemId, Quantity = quantity }, Position = InventoryItem.NotWorn } };
    }

    /// <summary>What is on the east map as a smithmagic workshop: its bush offering the amulets' skill.</summary>
    public static MapInformationEvent EastWorkshop(int cell)
    {
        var information = TestPlay.Information(cell, TestPlay.EastMapId);

        information.InteractiveElements.Add(new InteractiveElement
        {
            ElementId = TestPlay.BushElementId,
            InteractiveId = 120,
            OnCurrentMap = true,
            EnabledSkills = { new InteractiveSkill { SkillId = WorkshopSkill, InstanceId = WorkshopInstance } },
        });

        return information;
    }

    /// <summary>To the east map, by the map action, its workshop opened and the amulet put in.</summary>
    public async Task ToTheEastWorkshopAsync(int bought)
    {
        Assert.Equal(TestPlay.ActionCell, await TestWalks.WalkedAsync(_play, _connection, ++_read, new MapCurrentEvent { MapId = TestPlay.EastMapId }));
        _connection.Server(EastWorkshop(253));

        var use = Assert.IsType<InteractiveUseRequest>(await NextAsync());

        Assert.Equal((TestPlay.BushElementId, WorkshopInstance), (use.ElementId, use.SkillInstanceId));
        _connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.BushElementId, ActorId = TestPlay.CharacterId, SkillId = WorkshopSkill });
        _connection.Server(Bags(withAmulet: true, bought));
        _connection.Server(new WorkshopStartedEvent { SkillId = WorkshopSkill });

        Assert.Equal(new ExchangeObjectMoveRequest { Uid = AmuletUid, Quantity = 1 }, await NextAsync());
        _connection.Server(ItemIn());
    }

    /// <summary>Each rune's price asked in turn, as the client moves from one to the next, those priced answered at a price of one, the others left unanswered.</summary>
    public Task ReadAsync(IReadOnlyDictionary<int, long> priced, params int[] runes)
    {
        return ReadAsync(priced, runes, null);
    }

    /// <summary>Each rune's price asked in turn, as <see cref="ReadAsync(IReadOnlyDictionary{int, long}, int[])"/> asks them, told the index of each as it is asked, before its answer.</summary>
    public async Task ReadAsync(IReadOnlyDictionary<int, long> priced, int[] runes, Func<int, Task>? asked)
    {
        for (var index = 0; index < runes.Length; index++)
        {
            if (index > 0)
                Assert.Equal(new MarketItemPricesRequest { ItemId = runes[index - 1] }, await NextAsync());

            Assert.Equal(new MarketItemPricesRequest { ItemId = runes[index], Follow = true }, await NextAsync());

            if (asked is not null)
                await asked(index);

            if (priced.TryGetValue(runes[index], out var price))
                _connection.Server(Listed(runes[index], price, price * 10, 0, 0));
        }

        Assert.Equal(new MarketItemPricesRequest { ItemId = runes[^1] }, await NextAsync());
    }

    /// <summary>The marketplace left, then back west to <see cref="TestPlay.MapId"/>.</summary>
    public async Task BackToTheMapAsync(MapInformationEvent information)
    {
        Assert.Equal(new DialogLeaveRequest(), await NextAsync());
        _connection.Server(new ExchangeLeaveEvent());

        Assert.Equal(new MapChangeRequest { MapId = (int)TestPlay.MapId }, await NextAsync());
        _connection.Server(new MapCurrentEvent { MapId = TestPlay.MapId });
        _connection.Client(new MapInformationRequest { MapId = (int)TestPlay.MapId });
        _connection.Server(information);
    }

    /// <summary>The marketplace left, back west to the workshop's map, the workshop opened and the amulet put in.</summary>
    public async Task BackAsync(int bought = 0)
    {
        await BackToTheMapAsync(Workshop(279));
        await OpenTheWorkshopAsync(bought);
    }

    /// <summary>The workshop left and opened again where the character stands, the amulet put in again (D635).</summary>
    public async Task ReopenAsync(int bought = 0)
    {
        await LeaveTheWorkshopAsync(bought);
        await OpenTheWorkshopAsync(bought);
    }

    // The tree used, the workshop opened, the amulet put in.
    private async Task OpenTheWorkshopAsync(int bought)
    {
        var use = Assert.IsType<InteractiveUseRequest>(await NextAsync());

        Assert.Equal((TestPlay.TreeElementId, WorkshopInstance), (use.ElementId, use.SkillInstanceId));
        _connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.TreeElementId, ActorId = TestPlay.CharacterId, SkillId = WorkshopSkill });
        _connection.Server(Bags(withAmulet: true, bought));
        _connection.Server(new WorkshopStartedEvent { SkillId = WorkshopSkill });

        Assert.Equal(new ExchangeObjectMoveRequest { Uid = AmuletUid, Quantity = 1 }, await NextAsync());
        _connection.Server(ItemIn());
    }
}
