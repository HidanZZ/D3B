using D3B.Bot.Localization;

namespace D3B.Bot.Activities;

/// <summary>Something an activity did lately, as its report lists them, newest first, such as a rune smithmagic applied (D590).</summary>
/// <param name="Text">What it did, such as the rune, its line and how the line changed.</param>
/// <param name="Outcome">How it went, such as a rune's success, said apart.</param>
/// <param name="Landed">Whether it went as wanted, which the app tints.</param>
public sealed record ActivityRecent(GameText Text, GameText Outcome, bool Landed);
