using D3B.Bot.Brisage;
using D3B.Data.Tests;
using D3B.Storage.Brisage;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Brisage;

public sealed class CoefficientRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public async Task TheImportedCoefficientsAndTheirHistoryAreKnownFromTheNextRunsStart()
    {
        var path = _directory.Combine("d3b.db");
        var older = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        var newer = new DateTimeOffset(2026, 12, 9, 23, 20, 12, 840, TimeSpan.Zero);
        var imported = new DateTimeOffset(2026, 12, 12, 10, 51, 0, TimeSpan.FromHours(1));

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var coefficients = first.Services.GetRequiredService<Coefficients>();

            coefficients.Import(new CoefficientReading([new ObservedCoefficient("Dakal", 44, 150, older, 2), new ObservedCoefficient("Ombre", 44, 90, older, null)], 1, 0), HarCoefficientSource.SourceName, imported);
            coefficients.Import(new CoefficientReading([new ObservedCoefficient("Dakal", 44, 201, newer, 3)], 1, 0), DofocusCoefficientSource.SourceName, imported.AddMinutes(1));
            await first.Services.GetRequiredService<CoefficientRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var known = next.Services.GetRequiredService<Coefficients>();

        Assert.Equal(3, known.Count);
        Assert.Equal(new KeptCoefficient("Dakal", 44, 201, newer, 3, imported.AddMinutes(1), DofocusCoefficientSource.SourceName), known.Find("Dakal", 44));
        Assert.Equal([150, 201], known.HistoryOf("Dakal", 44).Select(value => value.Value));
        Assert.Equal(90, known.Find("Ombre", 44)!.Value);
        Assert.Contains(next.Log.GetSnapshot(), record => record.Message.Contains("3 coefficients", StringComparison.Ordinal));
    }
}
