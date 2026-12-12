using System.Collections.Immutable;

namespace D3B.Bot.Brisage;

/// <summary>What an import kept: the values new to D3B, those it already had, the servers they are of, and the answers read.</summary>
/// <param name="Added">The values kept, each a new entry of its item's history.</param>
/// <param name="Known">The values D3B already had, of the same server, item and source date.</param>
/// <param name="Servers">The servers of the values read, by name, in the order met.</param>
/// <param name="Answers">The answers read.</param>
/// <param name="Skipped">The answers left aside: a failure, or a body that is not coefficients.</param>
public sealed record CoefficientImport(int Added, int Known, ImmutableArray<string> Servers, int Answers, int Skipped)
{
    /// <summary>Gets this import and another one summed.</summary>
    /// <param name="other">The other.</param>
    /// <returns>The sum.</returns>
    public CoefficientImport With(CoefficientImport other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return new CoefficientImport(Added + other.Added, Known + other.Known, [.. Servers.Union(other.Servers, StringComparer.OrdinalIgnoreCase)], Answers + other.Answers, Skipped + other.Skipped);
    }
}
