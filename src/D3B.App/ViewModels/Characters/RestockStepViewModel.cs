namespace D3B.App.ViewModels.Characters;

/// <summary>A step of a trip to the runes' marketplace, as the run's panel lines them up: to the marketplace, buying for a restock, the prices, back (D607, D608).</summary>
/// <param name="Name">The step's name.</param>
/// <param name="IsCurrent">Whether the trip is at it.</param>
/// <param name="IsDone">Whether the trip is past it.</param>
internal sealed record RestockStepViewModel(string Name, bool IsCurrent, bool IsDone);
