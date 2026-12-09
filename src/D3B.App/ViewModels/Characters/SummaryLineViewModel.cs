using Avalonia.Media;

namespace D3B.App.ViewModels.Characters;

/// <summary>A line of the item as a run left it, against its target, as the run's summary lists them (D618).</summary>
/// <param name="Icon">The characteristic's picture, if the pack holds it.</param>
/// <param name="Name">The line's name.</param>
/// <param name="Value">Its value, against its target: « 95 / 90 ».</param>
/// <param name="IsReached">Whether it reached its target, or has none.</param>
internal sealed record SummaryLineViewModel(IImage? Icon, string Name, string Value, bool IsReached);
