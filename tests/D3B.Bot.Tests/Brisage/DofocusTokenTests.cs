using D3B.Bot.Brisage;

namespace D3B.Bot.Tests.Brisage;

public sealed class DofocusTokenTests
{
    [Theory]
    [InlineData("abc123", "__Host-dofocus-access=abc123")]
    [InlineData("  __Host-dofocus-access=abc123; i18next=fr ", "__Host-dofocus-access=abc123; i18next=fr")]
    [InlineData("Cookie: __Host-dofocus-access=abc123", "__Host-dofocus-access=abc123")]
    [InlineData("", null)]
    [InlineData("abc\n123", null)]
    public void ThePastedSessionBecomesTheCookieHeader(string pasted, string? cookie)
    {
        Assert.Equal(cookie, DofocusToken.CookieOf(pasted));
    }

    [Fact]
    public void TheSessionAndEachOfItsCookiesAreBlankedOutOfAText()
    {
        const string Pasted = "Cookie: __Host-dofocus-access=abcdef123456; o2s-chl=zzzz9999";

        var text = DofocusToken.Redact("sent abcdef123456 and zzzz9999 with Cookie: __Host-dofocus-access=abcdef123456; o2s-chl=zzzz9999", Pasted);

        Assert.DoesNotContain("abcdef123456", text, StringComparison.Ordinal);
        Assert.DoesNotContain("zzzz9999", text, StringComparison.Ordinal);
        Assert.StartsWith("sent " + DofocusToken.Mask, text, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutASessionTheTextIsLeft()
    {
        Assert.Equal("nothing secret", DofocusToken.Redact("nothing secret", null));
    }
}
