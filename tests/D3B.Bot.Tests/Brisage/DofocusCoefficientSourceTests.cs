using System.Net;
using D3B.Bot.Brisage;
using Microsoft.Extensions.Time.Testing;

namespace D3B.Bot.Tests.Brisage;

public sealed class DofocusCoefficientSourceTests
{
    private const string Token = "s3cret-session-value";

    [Fact]
    public async Task ItemsAreAskedFiftyAtATimeWithTheBrowsersHeadersAndThePlayersCookie()
    {
        var handler = new DofocusHandler((_, request) => DofocusHandler.Coefficients(request));

        var readings = await ReadAsync(handler, Enumerable.Range(1, 120));

        Assert.Equal([50, 50, 20], readings.Select(reading => reading.Coefficients.Length));
        Assert.Equal(3, handler.Requests.Count);

        var request = handler.Requests[0];

        Assert.Equal("https://dofocus.fr/api/coefficients/by-server/Dakal?ids=" + string.Join(',', Enumerable.Range(1, 50)), request.RequestUri!.AbsoluteUri);
        Assert.Equal($"{DofocusApi.AccessCookie}={Token}", Assert.Single(request.Headers.GetValues("Cookie")));
        Assert.Equal("https://dofocus.fr", Assert.Single(request.Headers.GetValues("Origin")));
        Assert.Equal("https://dofocus.fr/Dakal", Assert.Single(request.Headers.GetValues("Referer")));
        Assert.Equal(["application/json", "text/plain", "*/*"], request.Headers.GetValues("Accept"));
        Assert.EndsWith(" D3B", request.Headers.UserAgent.ToString(), StringComparison.Ordinal);
        Assert.False(request.Headers.Contains("X-Dofocus-Client"));
    }

    [Fact]
    public async Task TheNextBatchIsAskedOnlyOnceThePauseHasPassed()
    {
        var handler = new DofocusHandler((_, request) => DofocusHandler.Coefficients(request));
        var time = new FakeTimeProvider();
        var source = new DofocusCoefficientSource(new HttpMessageInvoker(handler), "Dakal", Enumerable.Range(1, 60), Token, time);
        await using var readings = source.ReadAsync(TestContext.Current.CancellationToken).GetAsyncEnumerator(TestContext.Current.CancellationToken);

        Assert.True(await readings.MoveNextAsync());

        var next = readings.MoveNextAsync().AsTask();

        time.Advance(TimeSpan.FromSeconds(1));
        Assert.False(next.IsCompleted);
        Assert.Single(handler.Requests);

        time.Advance(DofocusCoefficientSource.Pause - TimeSpan.FromSeconds(1));
        Assert.True(await next);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "")]
    [InlineData(HttpStatusCode.Found, "")]
    [InlineData(HttpStatusCode.OK, """{"error":"ACCESS_REQUIRED"}""")]
    [InlineData(HttpStatusCode.OK, "<!doctype html><title>Connexion</title>")]
    public async Task AnAnswerAskingToLogInSaysTheSessionExpiredWithoutTryingAgain(HttpStatusCode status, string body)
    {
        var handler = new DofocusHandler((_, _) => DofocusHandler.Answer(status, body));

        var exception = await Assert.ThrowsAsync<DofocusAccessException>(() => ReadAsync(handler, [44]));

        Assert.Equal(DofocusFailure.Expired, exception.Failure);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task ARefusalStopsAtOnceAndSaysDoFocusMessageWithoutTheSession()
    {
        var handler = new DofocusHandler((_, _) => DofocusHandler.Answer(HttpStatusCode.Forbidden, $"Automated collection requires permission. Session {Token} refused."));

        var exception = await Assert.ThrowsAsync<DofocusAccessException>(() => ReadAsync(handler, Enumerable.Range(1, 120)));

        Assert.Equal(DofocusFailure.Policy, exception.Failure);
        Assert.Equal(403, exception.Status);
        Assert.Single(handler.Requests);
        Assert.StartsWith("Automated collection requires permission.", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Token, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TooManyRequestsIsTriedAgainABoundedNumberOfTimes()
    {
        var handler = new DofocusHandler((_, _) => DofocusHandler.Answer(HttpStatusCode.TooManyRequests, ""));

        var exception = await Assert.ThrowsAsync<DofocusAccessException>(() => ReadAsync(handler, [44]));

        Assert.Equal(DofocusFailure.Failed, exception.Failure);
        Assert.Equal(429, exception.Status);
        Assert.Equal(DofocusCoefficientSource.MaxTries, handler.Requests.Count);
    }

    [Fact]
    public async Task AServersFailureIsTriedAgainUntilItAnswers()
    {
        var handler = new DofocusHandler((rank, request) => rank == 1 ? DofocusHandler.Answer(HttpStatusCode.BadGateway, "") : DofocusHandler.Coefficients(request));

        var readings = await ReadAsync(handler, [44]);

        Assert.Equal(44, Assert.Single(Assert.Single(readings).Coefficients).Value);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task StoppingEndsTheReadingAndAsksNothingMore()
    {
        using var stop = new CancellationTokenSource();
        var handler = new DofocusHandler((_, request) => DofocusHandler.Coefficients(request));
        var source = new DofocusCoefficientSource(new HttpMessageInvoker(handler), "Dakal", Enumerable.Range(1, 120), Token, TimeProvider.System, TimeSpan.Zero, TimeSpan.Zero);
        var kept = new List<CoefficientReading>();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var reading in source.ReadAsync(stop.Token))
            {
                kept.Add(reading);
                await stop.CancelAsync();
            }
        });

        Assert.Single(kept);
        Assert.Single(handler.Requests);
    }

    private static async Task<List<CoefficientReading>> ReadAsync(DofocusHandler handler, IEnumerable<int> itemIds)
    {
        var source = new DofocusCoefficientSource(new HttpMessageInvoker(handler), "Dakal", itemIds, Token, TimeProvider.System, TimeSpan.Zero, TimeSpan.Zero);
        var readings = new List<CoefficientReading>();

        await foreach (var reading in source.ReadAsync(TestContext.Current.CancellationToken))
            readings.Add(reading);

        return readings;
    }
}
