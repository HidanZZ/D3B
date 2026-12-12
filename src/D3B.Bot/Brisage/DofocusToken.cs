namespace D3B.Bot.Brisage;

/// <summary>The DoFocus session the player pastes, and the blanking of it out of any text (D686).</summary>
public static class DofocusToken
{
    /// <summary>What stands where the session was.</summary>
    public const string Mask = "••••";

    /// <summary>Gets the <c>Cookie</c> header a pasted session sends: the header's value as the browser shows it, or the access cookie's value alone.</summary>
    /// <param name="pasted">What the player pasted.</param>
    /// <returns>The header's value, or <see langword="null"/> when nothing was pasted.</returns>
    public static string? CookieOf(string? pasted)
    {
        var token = pasted?.Trim();

        if (token is not null && token.StartsWith("Cookie:", StringComparison.OrdinalIgnoreCase))
            token = token["Cookie:".Length..].Trim();

        if (string.IsNullOrEmpty(token) || token.Any(char.IsControl))
            return null;

        return token.Contains('=', StringComparison.Ordinal) ? token : $"{DofocusApi.AccessCookie}={token}";
    }

    /// <summary>Blanks a session out of a text: the whole of it, and each of its cookies' values.</summary>
    /// <param name="text">The text.</param>
    /// <param name="pasted">The session, as pasted.</param>
    /// <returns>The text, the session blanked.</returns>
    public static string Redact(string text, string? pasted)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (CookieOf(pasted) is not { } cookie)
            return text;

        var secrets = cookie.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part[(part.IndexOf('=', StringComparison.Ordinal) + 1)..])
            .Prepend(cookie)
            .Prepend(pasted!.Trim())
            .Where(secret => secret.Length >= 4)
            .OrderByDescending(secret => secret.Length);

        foreach (var secret in secrets)
            text = text.Replace(secret, Mask, StringComparison.Ordinal);

        return text;
    }
}
