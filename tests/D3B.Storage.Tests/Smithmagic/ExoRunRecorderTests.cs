using D3B.Bot.Smithmagic;
using D3B.Data.Tests;
using D3B.Storage.Smithmagic;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Smithmagic;

public sealed class ExoRunRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public async Task TheExoRunsAreKnownFromTheNextRunsStartEachTheLastOfItsRecordsAndGiveTheirRate()
    {
        var path = _directory.Combine("d3b.db");
        var started = new DateTimeOffset(2026, 12, 2, 18, 0, 0, TimeSpan.Zero);
        var run = new ExoRun { Id = Guid.NewGuid(), ItemId = 8_253, Characteristic = 1, Attempts = 1, Kamas = 40_000, Success = false, StartedAt = started, EndedAt = started };
        var done = run with { Attempts = 120, Kamas = 4_800_000, Success = true, EndedAt = started.AddMinutes(9) };
        var failed = new ExoRun { Id = Guid.NewGuid(), ItemId = 8_253, Characteristic = 1, Attempts = 80, Kamas = 3_200_000, Success = false, StartedAt = started.AddHours(1), EndedAt = started.AddHours(1).AddMinutes(6) };

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var runs = first.Services.GetRequiredService<ExoRuns>();

            runs.Record(run);
            runs.Record(done);
            runs.Record(failed);
            await first.Services.GetRequiredService<ExoRunRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var known = next.Services.GetRequiredService<ExoRuns>();

        Assert.Equal(2, known.Count);
        Assert.Equal(done, known.Find(run.Id));
        Assert.Equal(new ExoRate(2, 200, 1), known.RateOf(8_253, 1));
        Assert.Contains(next.Log.GetSnapshot(), record => record.Message.Contains(", 2 exo runs", StringComparison.Ordinal));
    }
}
