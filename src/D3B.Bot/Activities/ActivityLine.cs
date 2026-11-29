using D3B.Bot.Localization;

namespace D3B.Bot.Activities;

/// <summary>A value an activity works on, against its goal and within its range, such as an item's line the smithmagic raises (D590).</summary>
/// <param name="Name">What the value is, such as a characteristic.</param>
/// <param name="Value">Its value now.</param>
/// <param name="Goal">The value the activity raises it to, if it raises it.</param>
/// <param name="Minimum">The least it naturally is.</param>
/// <param name="Maximum">The most it naturally is.</param>
public sealed record ActivityLine(GameText Name, int Value, int? Goal, int Minimum, int Maximum);
