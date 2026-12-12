using System.Collections.Immutable;

namespace D3B.Bot.Brisage;

/// <summary>What a coefficient source read: the coefficients, and how many of its answers it read and left aside.</summary>
/// <param name="Coefficients">The coefficients.</param>
/// <param name="Answers">The answers read.</param>
/// <param name="Skipped">The answers left aside: another address, a failure, or a body that is not coefficients.</param>
public sealed record CoefficientReading(ImmutableArray<ObservedCoefficient> Coefficients, int Answers, int Skipped);
