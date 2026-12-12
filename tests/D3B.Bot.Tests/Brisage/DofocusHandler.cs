using System.Net;
using System.Text;
using System.Web;

namespace D3B.Bot.Tests.Brisage;

/// <summary>DoFocus as the tests have it: each request kept, each answered as the test says, by the request's rank.</summary>
internal sealed class DofocusHandler : HttpMessageHandler
{
    private readonly Func<int, HttpRequestMessage, HttpResponseMessage> _answer;

    public DofocusHandler(Func<int, HttpRequestMessage, HttpResponseMessage> answer)
    {
        _answer = answer;
    }

    public List<HttpRequestMessage> Requests { get; } = [];

    // DoFocus's answer for the items a request asks: each item's coefficient is its id.
    public static HttpResponseMessage Coefficients(HttpRequestMessage request)
    {
        var ids = HttpUtility.ParseQueryString(request.RequestUri!.Query)["ids"]!.Split(',');
        var items = ids.Select(id => $$"""{"itemId":{{id}},"coefficient":{{id}},"dateUpdated":"2026-12-09T23:20:12.840Z","revision":1}""");

        return Answer(HttpStatusCode.OK, $"[{string.Join(',', items)}]");
    }

    public static HttpResponseMessage Answer(HttpStatusCode status, string body)
    {
        return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);

        return Task.FromResult(_answer(Requests.Count, request));
    }
}
