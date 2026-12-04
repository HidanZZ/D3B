using D3B.Bot.Smithmagic;
using D3B.Data.Tests;
using D3B.Storage.Smithmagic;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Smithmagic;

public sealed class SmithmagicItemRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public async Task AnObjectsTotalsAreKnownFromTheNextRunsStartAsTheirLastRuneLeftThemAndOneSetBackToZeroIsNot()
    {
        var path = _directory.Combine("d3b.db");
        var at = new DateTimeOffset(2026, 12, 4, 10, 20, 0, TimeSpan.Zero);
        var ring = new SmithmagicItemKey(4_380_699, 13_642);
        var other = new SmithmagicItemKey(6_679_192, 13_642);
        var run = Guid.NewGuid();

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var items = first.Services.GetRequiredService<SmithmagicItems>();

            items.Add(ring, new SmithmagicStep(1_557, 1, 0, 0, ForgeOutcome.EC, 30, 400_000, at), TimeSpan.Zero, (1, 400_000, run));
            items.Add(ring, new SmithmagicStep(1_519, 11, 18, 19, ForgeOutcome.SC, 30, null, at.AddSeconds(2)), TimeSpan.FromSeconds(2), null);
            items.Add(ring, new SmithmagicStep(1_557, 1, 0, 1, ForgeOutcome.SN, 0, 380_000, at.AddSeconds(5)), TimeSpan.FromSeconds(3), (1, 380_000, run));
            items.Add(other, new SmithmagicStep(1_519, 11, 10, 11, ForgeOutcome.SC, 0, 900, at), TimeSpan.Zero, null);
            await first.Services.GetRequiredService<SmithmagicItemRecorder>().WrittenAsync();
            items.Reset(other);
            await first.Services.GetRequiredService<SmithmagicItemRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var known = next.Services.GetRequiredService<SmithmagicItems>();
        var totals = known.Find(ring)!;

        Assert.Equal(1, known.Count);
        Assert.Null(known.Find(other));
        Assert.Equal((1, 1, 1, 780_000L, 1), (totals.Criticals, totals.Neutrals, totals.Failures, totals.KamasSpent, totals.Unpriced));
        Assert.Equal((2, 780_000L, (Guid?)run), (totals.ExoAttempts, totals.ExoKamas, totals.ExoRunId));
        Assert.Equal((TimeSpan.FromSeconds(5), at, at.AddSeconds(5)), (totals.Duration, totals.FirstAt, totals.LastAt));
        Assert.Equal([(1_519, new SmithmagicRuneTotal(1, 0)), (1_557, new SmithmagicRuneTotal(2, 780_000))], totals.Runes.OrderBy(rune => rune.Key).Select(rune => (rune.Key, rune.Value)));
        Assert.Contains(next.Log.GetSnapshot(), record => record.Message.Contains(", 1 smithmagic objects,", StringComparison.Ordinal));
    }
}
