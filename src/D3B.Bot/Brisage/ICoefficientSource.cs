namespace D3B.Bot.Brisage;

/// <summary>Where items' coefficients come from (D686).</summary>
/// <remarks>
/// Two sources exist: <see cref="HarCoefficientSource"/>, a browser's export the player makes by hand, and
/// <see cref="DofocusCoefficientSource"/>, which asks DoFocus with the player's own session, under the leave DoFocus gave him.
/// The seam is left for a coefficient the bots read in the game, which is not built.
/// </remarks>
public interface ICoefficientSource
{
    /// <summary>Gets the source's name, kept beside each value it gave.</summary>
    string Name { get; }

    /// <summary>Reads the coefficients the source holds, a part at a time, so that what came is kept when the reading stops.</summary>
    /// <param name="cancellationToken">Stops the reading.</param>
    /// <returns>Each part read.</returns>
    /// <exception cref="FormatException">The source's content cannot be read.</exception>
    /// <exception cref="DofocusAccessException">DoFocus refused or failed.</exception>
    IAsyncEnumerable<CoefficientReading> ReadAsync(CancellationToken cancellationToken);
}
