using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;

namespace D3B.Bot.Brisage;

/// <summary>DoFocus's coefficients address and answer, which the HAR import and the live reading share (D686).</summary>
public static class DofocusApi
{
    /// <summary>The most items one request asks: DoFocus answers no more.</summary>
    public const int BatchSize = 50;

    /// <summary>DoFocus's site.</summary>
    public const string Origin = "https://dofocus.fr";

    /// <summary>The session cookie DoFocus's site sets once its visitor is let in.</summary>
    public const string AccessCookie = "__Host-dofocus-access";

    private const string Host = "dofocus.fr";

    private const string Path = "/api/coefficients/by-server/";

    private static readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Gets the server an address asks the coefficients of, or <see langword="null"/> for another address.</summary>
    /// <param name="url">The address.</param>
    /// <returns>The server's name.</returns>
    public static string? ServerOf(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !uri.Host.Equals(Host, StringComparison.OrdinalIgnoreCase)
            || !uri.AbsolutePath.StartsWith(Path, StringComparison.Ordinal))
            return null;

        var server = Uri.UnescapeDataString(uri.AbsolutePath[Path.Length..].TrimEnd('/'));

        return server.Length > 0 && !server.Contains('/', StringComparison.Ordinal) ? server : null;
    }

    /// <summary>Tells whether an address is one of DoFocus's API, which the browser sends the access cookie to.</summary>
    /// <param name="url">The address.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsApi(string? url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Equals(Host, StringComparison.OrdinalIgnoreCase)
            && uri.AbsolutePath.StartsWith("/api/", StringComparison.Ordinal);
    }

    /// <summary>Gets the access cookie's value out of a <c>Cookie</c> header's value.</summary>
    /// <param name="header">The header's value.</param>
    /// <returns>The value, or <see langword="null"/> when the header has none.</returns>
    public static string? AccessOf(string? header)
    {
        foreach (var part in (header ?? "").Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.StartsWith(AccessCookie + "=", StringComparison.Ordinal) && part[(AccessCookie.Length + 1)..] is { Length: > 0 } value)
                return value;
        }

        return null;
    }

    /// <summary>Gets the address that asks a server's coefficients of some items.</summary>
    /// <param name="server">The server.</param>
    /// <param name="itemIds">The items, at most <see cref="BatchSize"/>.</param>
    /// <returns>The address.</returns>
    public static Uri AddressOf(string server, IEnumerable<int> itemIds)
    {
        return new Uri($"{Origin}{Path}{Uri.EscapeDataString(server)}?ids={string.Join(',', itemIds.Select(id => id.ToString(CultureInfo.InvariantCulture)))}");
    }

    /// <summary>Reads an answer's body: the coefficients of the server asked.</summary>
    /// <param name="server">The server asked.</param>
    /// <param name="json">The body.</param>
    /// <returns>The coefficients, or <see langword="null"/> when the body is not a list of them.</returns>
    public static ImmutableArray<ObservedCoefficient>? Parse(string server, string json)
    {
        Body?[]? body;

        try
        {
            body = JsonSerializer.Deserialize<Body?[]>(json, _json);
        }
        catch (JsonException)
        {
            return null;
        }

        if (body is null)
            return null;

        var coefficients = ImmutableArray.CreateBuilder<ObservedCoefficient>(body.Length);

        // An item DoFocus has no value or date for has no coefficient: it is left out, never guessed.
        foreach (var coefficient in body)
        {
            if (coefficient is { ItemId: > 0, Coefficient: >= 0 and { } value, DateUpdated: { } date })
                coefficients.Add(new ObservedCoefficient(server, coefficient.ItemId, value, date, coefficient.Revision));
        }

        return coefficients.ToImmutable();
    }

    private sealed record Body(int ItemId, double? Coefficient, DateTimeOffset? DateUpdated, int? Revision);
}
