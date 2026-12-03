using Avalonia.Media;

namespace D3B.App.ViewModels.Characters;

/// <summary>A rune a run used, as its summary lists them: its picture and name, how many and what they cost (D606).</summary>
/// <param name="Icon">The rune's picture, if the pack holds it.</param>
/// <param name="Name">The rune's name.</param>
/// <param name="Count">How many, said: « ×12 ».</param>
/// <param name="Cost">What they cost at its price now, said, or nothing when it has none.</param>
internal sealed record UsedRuneViewModel(IImage? Icon, string Name, string Count, string Cost);
