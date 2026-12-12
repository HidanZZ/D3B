using System.Text;
using System.Text.Json;
using D3B.Bot.Brisage;

namespace D3B.Bot.Tests.Brisage;

public sealed class HarCoefficientSourceTests
{
    private const string Cookie = "__Host-dofocus-access=s3cret-session-value";

    private const string Coefficients = """
        [{"itemId":44,"coefficient":201,"dateUpdated":"2026-12-09T23:20:12.840Z","revision":3},
         {"itemId":58,"coefficient":29,"dateUpdated":"2026-11-21T11:34:35.492Z","revision":9},
         {"itemId":61,"coefficient":null,"dateUpdated":null,"revision":null}]
        """;

    [Fact]
    public void TheCoefficientsAnswersAreReadAndEverythingElseIsLeft()
    {
        var har = HarOf(
            Entry("https://dofocus.fr/api/coefficients/by-server/Dakal?ids=44,58,61", 200, Coefficients, null),
            Entry("https://dofocus.fr/api/usage-policy", 200, "{}", null),
            Entry("https://dofocus.fr/Dakal?search=e", 200, "<html></html>", null));

        var reading = new HarCoefficientSource(har).Read();

        Assert.Equal(1, reading.Answers);
        Assert.Equal(0, reading.Skipped);
        Assert.Equal(
            [
                new ObservedCoefficient("Dakal", 44, 201, new DateTimeOffset(2026, 12, 9, 23, 20, 12, 840, TimeSpan.Zero), 3),
                new ObservedCoefficient("Dakal", 58, 29, new DateTimeOffset(2026, 11, 21, 11, 34, 35, 492, TimeSpan.Zero), 9),
            ],
            reading.Coefficients);
    }

    [Fact]
    public void ABodyTheBrowserKeptInBase64IsRead()
    {
        var har = HarOf(Entry("https://dofocus.fr/api/coefficients/by-server/Ombre?ids=44", 200, Convert.ToBase64String(Encoding.UTF8.GetBytes(Coefficients)), "base64"));

        var reading = new HarCoefficientSource(har).Read();

        Assert.Equal(["Ombre", "Ombre"], reading.Coefficients.Select(coefficient => coefficient.Server));
    }

    [Fact]
    public void AnAnswerThatFailedIsCountedAsSkipped()
    {
        var har = HarOf(
            Entry("https://dofocus.fr/api/coefficients/by-server/Dakal?ids=44", 403, """{"error":"ACCESS_REQUIRED"}""", null),
            Entry("https://dofocus.fr/api/coefficients/by-server/Dakal?ids=58", 200, "not json", null));

        var reading = new HarCoefficientSource(har).Read();

        Assert.Equal(2, reading.Answers);
        Assert.Equal(2, reading.Skipped);
        Assert.Empty(reading.Coefficients);
    }

    [Fact]
    public void TheAccessCookieOfTheLatestApiRequestIsTakenAndNoOtherCookie()
    {
        var har = HarOf(
            Entry("https://dofocus.fr/api/coefficients/by-server/Dakal?ids=44", 200, Coefficients, null),
            Entry("https://dofocus.fr/Dakal?search=e", 200, "<html></html>", null, "page-session"),
            Entry("https://dofocus.fr/api/usage-policy", 200, "{}", null, "fresh-session"));

        var source = new HarCoefficientSource(har);

        source.Read();

        Assert.Equal("fresh-session", source.AccessToken);
    }

    [Fact]
    public void AnExportWithoutItsCookiesListTakesTheAccessCookieFromTheCookieHeader()
    {
        var har = HarOf(new
        {
            request = new { url = "https://dofocus.fr/api/coefficients/by-server/Dakal?ids=44", headers = new[] { new { name = "cookie", value = "g_state=x; __Host-dofocus-access=from-header; i18next=fr" } } },
            response = new { status = 200, content = new { text = Coefficients } },
        });

        var source = new HarCoefficientSource(har);

        source.Read();

        Assert.Equal("from-header", source.AccessToken);
    }

    [Fact]
    public void AHarWithoutAnApiRequestGivesNoToken()
    {
        var source = new HarCoefficientSource(HarOf(Entry("https://dofocus.fr/Dakal?search=e", 200, "<html></html>", null)));

        source.Read();

        Assert.Null(source.AccessToken);
    }

    [Theory]
    [InlineData("{\"cookie\": \"" + Cookie + "\", ")]
    [InlineData("{\"log\": {}}")]
    public void AnotherTextIsRefusedWithoutQuotingIt(string text)
    {
        var exception = Assert.Throws<FormatException>(() => new HarCoefficientSource(text).Read());

        Assert.DoesNotContain("s3cret", exception.Message, StringComparison.Ordinal);
    }

    private static string HarOf(params object[] entries)
    {
        return JsonSerializer.Serialize(new { log = new { version = "1.2", entries } });
    }

    // An entry as the browser writes it: the request's cookies and headers are there, and only the access cookie is taken.
    private static object Entry(string url, int status, string body, string? encoding, string access = "s3cret-session-value")
    {
        return new
        {
            request = new
            {
                method = "GET",
                url,
                headers = new[] { new { name = "Cookie", value = $"g_state=gs; i18next=fr; o2s-chl=chl; __Host-dofocus-access={access}" } },
                cookies = new[] { new { name = "g_state", value = "gs" }, new { name = "o2s-chl", value = "chl" }, new { name = "__Host-dofocus-access", value = access } },
            },
            response = new { status, content = new { mimeType = "application/json", text = body, encoding } },
        };
    }
}
