using D3B.Bot.Market;
using D3B.Protocol.Game;
using Google.Protobuf;

namespace D3B.Bot.Tests.Market;

public sealed class MarketPricesTests
{
    private static readonly DateTimeOffset _seen = new(2026, 11, 29, 14, 0, 0, TimeSpan.Zero);

    private static MarketItemPricesEvent Listed(int itemId, params long[][] offers)
    {
        var listed = new MarketItemPricesEvent { Number3 = itemId };

        foreach (var prices in offers)
            listed.Offers.Add(new MarketOffer { ItemId = itemId, Prices = { prices } });

        return listed;
    }

    [Fact]
    public void TheCheapestLotByThePriceOfOneGivesTheItemsPrice()
    {
        var price = MarketPrices.Cheapest(Listed(1_523, [150, 1_400, 13_000, 0]), MarketPrices.DefaultLotSizes, _seen);

        Assert.Equal(new ItemPrice(1_523, 130, 100, _seen), price);
    }

    [Fact]
    public void APriceOfOneIsRoundedUpAndTheSmallerLotWinsATie()
    {
        Assert.Equal(new ItemPrice(1_557, 34, 100, _seen), MarketPrices.Cheapest(Listed(1_557, [0, 0, 3_301]), MarketPrices.DefaultLotSizes, _seen));
        Assert.Equal(new ItemPrice(1_557, 10, 1, _seen), MarketPrices.Cheapest(Listed(1_557, [10, 100]), MarketPrices.DefaultLotSizes, _seen));
    }

    [Fact]
    public void EveryOfferCountsAndTheMarketplacesOwnLotsAreRead()
    {
        var price = MarketPrices.Cheapest(Listed(8_253, [5_000], [4_200], [0]), [1], _seen);

        Assert.Equal(new ItemPrice(8_253, 4_200, 1, _seen), price);
        Assert.Equal(new ItemPrice(8_253, 2_000, 5, _seen), MarketPrices.Cheapest(Listed(8_253, [5_000, 10_000]), [2, 5], _seen));
    }

    [Fact]
    public void AnItemNobodySellsHasNoPrice()
    {
        Assert.Null(MarketPrices.Cheapest(Listed(1_523), MarketPrices.DefaultLotSizes, _seen));
        Assert.Null(MarketPrices.Cheapest(Listed(1_523, [0, 0, 0, 0]), MarketPrices.DefaultLotSizes, _seen));
    }

    [Fact]
    public void EachLotSizeSoldGivesItsCheapestOffersPriceTheWholeLots()
    {
        var lots = MarketPrices.Lots(Listed(1_523, [150, 1_400, 0, 0], [140, 1_500, 13_000, 0]), MarketPrices.DefaultLotSizes);

        Assert.Equal([new LotPrice(1, 140), new LotPrice(10, 1_400), new LotPrice(100, 13_000)], lots);
        Assert.Empty(MarketPrices.Lots(Listed(1_557), MarketPrices.DefaultLotSizes));
    }

    [Fact]
    public void AnEquipmentsListingKeepsEachObjectAtItsCheapestPriceOfOneWithItsNumberEffects()
    {
        // As the server sends it: each object its uid and its effects, a date or a weapon's damage set as other fields than a number.
        var offers = new[]
        {
            Offer(7, [9_000_000], Effect(125, 340), Effect(111, 1), Effect(808, null)),
            Offer(8, [0], Effect(125, 300)),
            Offer(9, [1_200_000]),
        };
        var listed = MarketItemPricesEvent.Parser.ParseFrom(Event(8_253, 1, offers));
        var listing = MarketPrices.Listing(listed, [1], _seen);

        Assert.NotNull(listing);
        Assert.Equal((8_253, _seen), (listing.ItemId, listing.SeenAt));
        Assert.Equal([new ListedObject(7, 9_000_000, [new ListedEffect(125, 340), new ListedEffect(111, 1)])], listing.Objects);
    }

    [Fact]
    public void ARunesListingOfNoEffectIsNoEquipmentsListing()
    {
        Assert.Null(MarketPrices.Listing(Listed(1_557, [150, 1_400, 13_000, 0]), MarketPrices.DefaultLotSizes, _seen));
    }

    private static byte[] Effect(int actionId, int? integer)
    {
        return Message(output =>
        {
            output.WriteTag(8, WireFormat.WireType.Varint);
            output.WriteInt32(actionId);

            if (integer is { } value)
            {
                output.WriteTag(2, WireFormat.WireType.Varint);
                output.WriteInt32(value);
            }
            else
            {
                output.WriteTag(1, WireFormat.WireType.LengthDelimited);
                output.WriteBytes(ByteString.CopyFrom(8, 3));
            }
        });
    }

    private static byte[] Offer(int uid, long[] prices, params byte[][] effects)
    {
        return Message(output =>
        {
            output.WriteTag(5, WireFormat.WireType.Varint);
            output.WriteInt32(8_253);

            foreach (var price in prices)
            {
                output.WriteTag(2, WireFormat.WireType.Varint);
                output.WriteInt64(price);
            }

            output.WriteTag(1, WireFormat.WireType.Varint);
            output.WriteInt32(uid);
            output.WriteTag(3, WireFormat.WireType.Varint);
            output.WriteInt32(1);

            foreach (var effect in effects)
            {
                output.WriteTag(4, WireFormat.WireType.LengthDelimited);
                output.WriteBytes(ByteString.CopyFrom(effect));
            }
        });
    }

    private static byte[] Event(int itemId, int itemType, byte[][] offers)
    {
        return Message(output =>
        {
            foreach (var offer in offers)
            {
                output.WriteTag(2, WireFormat.WireType.LengthDelimited);
                output.WriteBytes(ByteString.CopyFrom(offer));
            }

            output.WriteTag(1, WireFormat.WireType.Varint);
            output.WriteInt32(itemType);
            output.WriteTag(3, WireFormat.WireType.Varint);
            output.WriteInt32(itemId);
        });
    }

    private static byte[] Message(Action<CodedOutputStream> write)
    {
        using var stream = new MemoryStream();
        using (var output = new CodedOutputStream(stream, true))
        {
            write(output);
        }

        return stream.ToArray();
    }
}
