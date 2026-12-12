using System.Collections.Immutable;
using System.Net;
using System.Runtime.CompilerServices;

namespace D3B.Bot.Brisage;

/// <summary>The coefficients DoFocus gives the player's own session, asked for the items the player chose (D686).</summary>
/// <remarks>
/// <para>
/// DoFocus let the player read its coefficients this way; its notice forbids automated collection without its leave. The
/// reading is kept polite: only the items asked, <see cref="DofocusApi.BatchSize"/> a request, one request at a time, a
/// pause of at least <see cref="Pause"/> between two, a bounded wait and retry on a 429 or a server's failure, and a stop
/// on a 403 with DoFocus's message as it is.
/// </para>
/// <para>
/// The session goes into each request's <c>Cookie</c> header and nowhere else: the client given must neither keep cookies
/// nor follow redirects, so that a login page is seen as one. No message, log or exception holds it.
/// </para>
/// </remarks>
public sealed class DofocusCoefficientSource : ICoefficientSource
{
    /// <summary>The source's name.</summary>
    public const string SourceName = "live";

    /// <summary>The most times a request is tried, the first one included.</summary>
    public const int MaxTries = 4;

    /// <summary>What the requests say they are: a browser, and D3B.</summary>
    public const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:140.0) Gecko/20100101 Firefox/140.0 D3B";

    private const int MessageLength = 600;

    private static readonly TimeSpan _maxWait = TimeSpan.FromSeconds(60);

    private readonly HttpMessageInvoker _http;
    private readonly string _server;
    private readonly ImmutableArray<int> _itemIds;
    private readonly string _token;
    private readonly string _cookie;
    private readonly TimeProvider _time;
    private readonly TimeSpan _pause;
    private readonly TimeSpan _backoff;

    /// <summary>Gets the least pause between two requests.</summary>
    public static TimeSpan Pause { get; } = TimeSpan.FromSeconds(1.5);

    /// <summary>Gets the first wait before a request is tried again, doubled at each try.</summary>
    public static TimeSpan Backoff { get; } = TimeSpan.FromSeconds(2);

    /// <inheritdoc/>
    public string Name => SourceName;

    /// <summary>Gets how many requests the reading makes.</summary>
    public int Batches => (_itemIds.Length + DofocusApi.BatchSize - 1) / DofocusApi.BatchSize;

    /// <summary>Initializes a new instance of the <see cref="DofocusCoefficientSource"/> class.</summary>
    /// <param name="http">The client, which keeps no cookie and follows no redirect.</param>
    /// <param name="server">The game server, by its name.</param>
    /// <param name="itemIds">The items asked, each once.</param>
    /// <param name="token">The player's session, as pasted.</param>
    /// <param name="time">The clock the pauses wait on.</param>
    public DofocusCoefficientSource(HttpMessageInvoker http, string server, IEnumerable<int> itemIds, string token, TimeProvider time)
        : this(http, server, itemIds, token, time, Pause, Backoff)
    {
    }

    internal DofocusCoefficientSource(HttpMessageInvoker http, string server, IEnumerable<int> itemIds, string token, TimeProvider time, TimeSpan pause, TimeSpan backoff)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentException.ThrowIfNullOrWhiteSpace(server);
        ArgumentNullException.ThrowIfNull(itemIds);
        ArgumentNullException.ThrowIfNull(time);

        _http = http;
        _server = server;
        _itemIds = [.. itemIds.Where(id => id > 0).Distinct()];
        _token = token;
        _cookie = DofocusToken.CookieOf(token) ?? throw new ArgumentException("No DoFocus session was given.", nameof(token));
        _time = time;
        _pause = pause;
        _backoff = backoff;
    }

    private static bool LooksLikeLogin(string body)
    {
        return body.TrimStart().StartsWith('<');
    }

    private static TimeSpan Min(TimeSpan first, TimeSpan second)
    {
        return first < second ? first : second;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<CoefficientReading> ReadAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        for (var batch = 0; batch < Batches; batch++)
        {
            if (batch > 0)
                await Task.Delay(_pause, _time, cancellationToken).ConfigureAwait(false);

            var ids = _itemIds.Skip(batch * DofocusApi.BatchSize).Take(DofocusApi.BatchSize);

            yield return new CoefficientReading(await AskAsync(DofocusApi.AddressOf(_server, ids), cancellationToken).ConfigureAwait(false), 1, 0);
        }
    }

    private async Task<ImmutableArray<ObservedCoefficient>> AskAsync(Uri address, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            TimeSpan? wait = null;

            try
            {
                using var request = RequestOf(address);
                using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
                var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                var status = (int)response.StatusCode;

                if (body.Contains("ACCESS_REQUIRED", StringComparison.Ordinal) || status is >= 300 and < 400 || response.StatusCode is HttpStatusCode.Unauthorized)
                    throw Failure(DofocusFailure.Expired, status, body);

                if (response.StatusCode is HttpStatusCode.Forbidden)
                    throw Failure(DofocusFailure.Policy, status, body);

                if (response.IsSuccessStatusCode)
                    return DofocusApi.Parse(_server, body) ?? throw Failure(LooksLikeLogin(body) ? DofocusFailure.Expired : DofocusFailure.Failed, status, body);

                if (response.StatusCode is not HttpStatusCode.TooManyRequests && status < 500)
                    throw Failure(DofocusFailure.Failed, status, body);

                if (attempt >= MaxTries)
                    throw Failure(DofocusFailure.Failed, status, body);

                wait = response.Headers.RetryAfter?.Delta;
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested && attempt < MaxTries)
            {
                // The network failed before any answer: tried again like a server's failure.
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                // The exception's message names the address only, but it is not passed on: what failed is said plainly.
                throw new DofocusAccessException(DofocusFailure.Failed, 0, "DoFocus did not answer.");
            }

            var backoff = _backoff * Math.Pow(2, attempt - 1);

            await Task.Delay(Min(wait is { } asked && asked > backoff ? asked : backoff, _maxWait), _time, cancellationToken).ConfigureAwait(false);
        }
    }

    private HttpRequestMessage RequestOf(Uri address)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, address);

        request.Headers.TryAddWithoutValidation("Accept", "application/json, text/plain, */*");
        request.Headers.TryAddWithoutValidation("Origin", DofocusApi.Origin);
        request.Headers.TryAddWithoutValidation("Referer", $"{DofocusApi.Origin}/{Uri.EscapeDataString(_server)}");
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        request.Headers.TryAddWithoutValidation("Cookie", _cookie);

        return request;
    }

    private DofocusAccessException Failure(DofocusFailure failure, int status, string body)
    {
        var message = DofocusToken.Redact(body.Trim(), _token);

        if (message.Length > MessageLength)
            message = string.Concat(message.AsSpan(0, MessageLength), "…");

        return new DofocusAccessException(failure, status, message.Length > 0 ? message : $"HTTP {status}");
    }
}
