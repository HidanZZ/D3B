namespace D3B.App.ViewModels.Characters;

/// <summary>A rune the run applied lately, as the smithmagic workspace lists them: what it did and how it went (D590).</summary>
/// <param name="Text">The rune, its line and how the line changed.</param>
/// <param name="Outcome">How it went.</param>
/// <param name="Landed">Whether its effect landed.</param>
internal sealed record RecentRuneViewModel(string Text, string Outcome, bool Landed);
