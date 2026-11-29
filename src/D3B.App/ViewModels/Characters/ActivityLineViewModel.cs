namespace D3B.App.ViewModels.Characters;

/// <summary>A value the activity works on, as the character's tab shows it: its name, its value against its goal, and a gauge of its natural range with the goal marked (D590).</summary>
/// <param name="Name">What the value is, such as a characteristic.</param>
/// <param name="Value">Its value now, and its goal if it has one, as « 18 / 20 ».</param>
/// <param name="Range">Its natural range, said.</param>
/// <param name="Fill">How full the gauge is, from 0 to 100 of the natural maximum.</param>
/// <param name="Mark">Where the goal is on the gauge, from 0 to 100, if it has one.</param>
/// <param name="IsReached">Whether the value reached its goal, or has none.</param>
internal sealed record ActivityLineViewModel(string Name, string Value, string Range, double Fill, double? Mark, bool IsReached);
