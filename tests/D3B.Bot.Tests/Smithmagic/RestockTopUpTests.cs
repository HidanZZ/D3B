using System.Collections.Immutable;
using D3B.Bot.Characters;
using D3B.Bot.Smithmagic;
using D3B.Bot.Tests.Runtime;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>What a restock's trip buys besides the rune the run lacks: each usable rune under its restock's share of its lot, the queue's other objects' too (D644).</summary>
public sealed class RestockTopUpTests
{
    private static CharacterState Holding(params (int Rune, int Quantity)[] runes)
    {
        return CharacterState.Chosen(TestPlay.Key, TestPlay.Chosen().Success.Character) with
        {
            Inventory = runes.Select((rune, index) => new InventoryItem(500 + index, rune.Rune, rune.Quantity, InventoryItem.NotWorn)).ToImmutableSortedDictionary(stack => stack.Uid, stack => stack),
        };
    }

    private static ImmutableSortedDictionary<int, int> ByAHundred(params int[] runes)
    {
        return runes.ToImmutableSortedDictionary(rune => rune, _ => 100);
    }

    [Fact]
    public void ATripBuysTheRuneOutAndEachRuneUnderAQuarterOfItsLotButNotThoseAtItOrAbove()
    {
        // By a hundred: 24 of the Vi is under 25, 25 of the Pa Cha is at it, 60 of the Cha above; the Ra Vi is out.
        var restock = new RestockSetup { Enabled = true, Lots = ByAHundred(TestPlay.VitalityRuneId, TestPlay.ChanceRuneId, TestPlay.PaChanceRuneId, TestPlay.RaVitalityRuneId) };
        var state = Holding((TestPlay.VitalityRuneId, 24), (TestPlay.ChanceRuneId, 60), (TestPlay.PaChanceRuneId, 25));
        int[] usable = [TestPlay.VitalityRuneId, TestPlay.PaVitalityRuneId, TestPlay.ChanceRuneId, TestPlay.PaChanceRuneId, TestPlay.RaVitalityRuneId];

        Assert.Equal(
            [TestPlay.PaVitalityRuneId, TestPlay.VitalityRuneId, TestPlay.RaVitalityRuneId],
            RestockTrip.Buying(state, TestPlay.PaVitalityRuneId, [.. usable.Select(rune => (rune, restock))]));
    }

    [Theory]
    [InlineData(25, 3, false)]
    [InlineData(25, 2, true)]
    [InlineData(20, 2, false)]
    [InlineData(50, 4, true)]
    [InlineData(0, 1, false)]
    [InlineData(0, 0, true)]
    public void TheShareARuneIsToppedUpUnderIsTheSetupsOwn(int share, int held, bool bought)
    {
        // A lot of 10: 25 % tops up under 2.5 runes, 20 % under 2, 50 % under 5; 0 buys only a rune out.
        var restock = new RestockSetup { Enabled = true, TopUpBelow = share };

        Assert.Equal(bought, RestockTrip.Buying(Holding((TestPlay.VitalityRuneId, held)), TestPlay.PaVitalityRuneId, [(TestPlay.VitalityRuneId, restock)]).Contains(TestPlay.VitalityRuneId));
    }

    [Fact]
    public async Task AQueueTopsUpTheRunesOfEachOfItsSetupsWhoseRestockIsOnEachByItsOwnLot()
    {
        await using var play = new TestPlay();
        var catalog = new SmithmagicTables(play.Tables).Catalog;
        var ranges = SmithmagicTables.RangesOf(play.Tables, TestPlay.AmuletId);

        // The amulet in the workshop forges its vitality; another one of the queue its chance, its Cha by a hundred; a third, whose
        // restock is off, an exo PA: its rune is not the trip's.
        var vitality = new SmithmagicSetup
        {
            ItemId = TestPlay.AmuletId,
            Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Ignored = true }, new() { Characteristic = 23, Ignored = true }],
            Restock = new RestockSetup { Enabled = true },
        };
        var chance = new SmithmagicSetup
        {
            ItemId = TestPlay.AmuletId,
            Lines = [new() { Characteristic = 11, Ignored = true }, new() { Characteristic = 13, Floor = 20 }, new() { Characteristic = 23, Ignored = true }],
            Restock = new RestockSetup { Enabled = true, Lots = ByAHundred(TestPlay.ChanceRuneId) },
        };
        var exo = chance with { Run = SmithmagicRun.Exo, Exo = ExoTarget.ActionPoints, Restock = new RestockSetup() };

        var runes = RestockTrip.RunesOf(vitality, ranges, [chance, exo], play.Tables, catalog);
        var own = vitality.RunesOf(ranges, catalog);
        var queued = chance.RunesOf(ranges, catalog).Except(own).ToArray();

        Assert.Contains(TestPlay.ChanceRuneId, queued);
        Assert.Equal([.. own, .. queued], runes.Select(rune => rune.Rune));
        Assert.All(runes.Take(own.Count), rune => Assert.Same(vitality.Restock, rune.Restock));
        Assert.All(runes.Skip(own.Count), rune => Assert.Same(chance.Restock, rune.Restock));
        Assert.DoesNotContain(TestPlay.ActionRuneId, runes.Select(rune => rune.Rune));

        // 10 Cha held, under a quarter of its hundred, is topped up for the other amulet; 10 Vi, its lot 10, is not.
        var bought = RestockTrip.Buying(Holding((TestPlay.VitalityRuneId, 10), (TestPlay.ChanceRuneId, 10), (TestPlay.PaChanceRuneId, 10)), TestPlay.PaVitalityRuneId, runes);

        Assert.Equal([TestPlay.PaVitalityRuneId, TestPlay.ChanceRuneId], bought);
    }
}
