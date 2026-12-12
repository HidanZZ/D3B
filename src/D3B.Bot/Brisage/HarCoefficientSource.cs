using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace D3B.Bot.Brisage;

/// <summary>The coefficients of a HAR file the player exported from their browser on DoFocus's pages (D686).</summary>
/// <remarks>
/// A HAR holds the browser's cookies and headers in each request. Only each entry's address, its answer's status and body,
/// and the DoFocus access cookie of a request to DoFocus's API are read: that cookie is the player's own session, which the
/// live reading sends back, at the player's request, as DoFocus allows him. The other cookies and the headers are passed
/// over and never kept; nothing of the file is logged, stored or sent; the coefficients and that one value alone leave this class.
/// </remarks>
public sealed class HarCoefficientSource : ICoefficientSource
{
    /// <summary>The source's name.</summary>
    public const string SourceName = "har";

    private static readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    private readonly string _content;

    /// <summary>Initializes a new instance of the <see cref="HarCoefficientSource"/> class.</summary>
    /// <param name="content">The HAR, as JSON.</param>
    public HarCoefficientSource(string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        _content = content;
    }

    /// <inheritdoc/>
    public string Name => SourceName;

    /// <summary>Gets the DoFocus access cookie's value the latest request to DoFocus's API sent, once read, or <see langword="null"/>.</summary>
    public string? AccessToken { get; private set; }

    /// <summary>Reads the coefficients of every DoFocus answer the file holds.</summary>
    /// <returns>What was read.</returns>
    /// <exception cref="FormatException">The text is not a HAR file.</exception>
    public CoefficientReading Read()
    {
        Har? har;

        try
        {
            har = JsonSerializer.Deserialize<Har>(_content, _json);
        }
        catch (JsonException)
        {
            // The exception's message quotes the file around the fault, and the file holds a cookie: it is not passed on.
            throw new FormatException("The text is not a HAR file.");
        }

        if (har?.Log?.Entries is not { } entries)
            throw new FormatException("The text is not a HAR file.");

        var coefficients = ImmutableArray.CreateBuilder<ObservedCoefficient>();
        var answers = 0;
        var skipped = 0;

        foreach (var entry in entries)
        {
            var url = entry?.Request?.Url;

            // The entries are in the order the browser sent them: the latest session is the one kept.
            if (DofocusApi.IsApi(url) && AccessOf(entry!.Request!) is { } access)
                AccessToken = access;

            if (DofocusApi.ServerOf(url) is not { } server)
                continue;

            answers++;

            if (entry!.Response is not { Status: 200, Content.Text: { } text } response || BodyOf(text, response.Content.Encoding) is not { } json
                || DofocusApi.Parse(server, json) is not { } read)
            {
                skipped++;

                continue;
            }

            coefficients.AddRange(read);
        }

        return new CoefficientReading(coefficients.ToImmutable(), answers, skipped);
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<CoefficientReading> ReadAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        yield return Read();
    }

    // The browser lists a request's cookies on their own; some exports leave them out and keep the Cookie header alone.
    private static string? AccessOf(Request request)
    {
        if (request.Cookies?.FirstOrDefault(cookie => cookie?.Name == DofocusApi.AccessCookie && cookie.Value is { Length: > 0 }) is { } cookie)
            return cookie.Value;

        return DofocusApi.AccessOf(request.Headers?.FirstOrDefault(header => string.Equals(header?.Name, "Cookie", StringComparison.OrdinalIgnoreCase))?.Value);
    }

    private static string? BodyOf(string text, string? encoding)
    {
        if (!string.Equals(encoding, "base64", StringComparison.OrdinalIgnoreCase))
            return text;

        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(text));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private sealed record Har(HarLog? Log);

    private sealed record HarLog(Entry?[]? Entries);

    private sealed record Entry(Request? Request, Response? Response);

    private sealed record Request(string? Url, Pair?[]? Cookies, Pair?[]? Headers);

    private sealed record Pair(string? Name, string? Value);

    private sealed record Response(int Status, Content? Content);

    private sealed record Content(string? Text, string? Encoding);
}
