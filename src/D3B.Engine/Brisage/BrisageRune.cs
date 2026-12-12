namespace D3B.Engine.Brisage;

/// <summary>The rune an item's line gives when the item is broken: the characteristic, the rune's item, its weight and its bonus, and its names.</summary>
/// <param name="CharacteristicId">The characteristic the line raises, <see cref="BrisageRunes.HuntingCharacteristicId"/> for a hunting weapon's.</param>
/// <param name="RuneId">The rune's item.</param>
/// <param name="Weight">The rune's weight.</param>
/// <param name="Value">What the rune adds to its line.</param>
/// <param name="French">Its French name.</param>
/// <param name="English">Its English name.</param>
/// <param name="Spanish">Its Spanish name.</param>
public sealed record BrisageRune(int CharacteristicId, int RuneId, double Weight, double Value, string French, string English, string Spanish)
{
    /// <summary>Gets the rune's name in a language, French when the language has none.</summary>
    /// <param name="language">The language's two letters.</param>
    /// <returns>The name.</returns>
    public string NameIn(string language)
    {
        return language switch
        {
            "en" => English,
            "es" => Spanish,
            _ => French,
        };
    }
}
