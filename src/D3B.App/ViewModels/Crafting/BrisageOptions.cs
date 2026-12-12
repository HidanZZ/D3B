using D3B.App.Hosting;

namespace D3B.App.ViewModels.Crafting;

/// <summary>What the craft page's brisage takes from the app: its filters remembered and how to remember them, the clipboard, and where the DoFocus session is kept (D686).</summary>
internal sealed record BrisageOptions
{
    /// <summary>Gets the filters remembered, or <see langword="null"/> for the defaults.</summary>
    public BrisageFilter? Filter { get; init; }

    /// <summary>Gets what remembers the filters each time they change.</summary>
    public Action<BrisageFilter>? Changed { get; init; }

    /// <summary>Gets what copies a text to the clipboard.</summary>
    public Action<string>? Copy { get; init; }

    /// <summary>Gets where the DoFocus session is kept.</summary>
    public DofocusTokenStore? Tokens { get; init; }

    /// <summary>Gets the client DoFocus is asked with, or <see langword="null"/> for the page's own.</summary>
    public HttpMessageInvoker? Http { get; init; }
}
