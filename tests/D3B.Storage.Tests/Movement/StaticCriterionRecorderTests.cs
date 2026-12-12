using D3B.Bot.Movement;
using D3B.Data.Tests;
using D3B.Storage.Movement;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Movement;

public sealed class StaticCriterionRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public async Task TheStaticCriteriaSeenMetAreKnownFromTheNextRunsStartAndThoseForgottenAreNot()
    {
        var path = _directory.Combine("d3b.db");
        var at = new DateTimeOffset(2026, 12, 11, 20, 24, 0, TimeSpan.Zero);

        await using (var started = await new TestStorage(path).StartedAsync())
        {
            var criteria = started.Services.GetRequiredService<StaticCriteria>();

            criteria.Pass([996, 3511], at);
            criteria.Pass([996], at.AddHours(2));
            criteria.Forget([3511]);
            await started.Services.GetRequiredService<StaticCriterionRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var known = next.Services.GetRequiredService<StaticCriteria>();

        Assert.Equal([996], known.MetAt(at.AddHours(2) + StaticCriteria.Remembered - TimeSpan.FromMinutes(1)));
        Assert.Empty(known.MetAt(at.AddHours(2) + StaticCriteria.Remembered));
        Assert.Contains(next.Log.GetSnapshot(), record => record.Message.Contains(", 1 static criteria met,", StringComparison.Ordinal));
    }
}
