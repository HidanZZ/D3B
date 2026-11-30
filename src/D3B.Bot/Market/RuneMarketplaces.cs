using D3B.Data;

namespace D3B.Bot.Market;

/// <summary>The runes' marketplaces: where the pack places them, and the element that opens one to buy from (D594).</summary>
/// <remarks>
/// <para>
/// Measured on client 3.7.14.18: the client's hints draw each marketplace on the map that holds it, in their category 2
/// (« Hôtels de vente »), the runes' with their own picture, 220, on five maps; the owner's capture of 2026-11-29 opened the
/// one of map 212601859, which a hint of picture 220 names. There the server lists the marketplace as interactive 318
/// (« Hôtel de vente des runes »), offering skill 355 (« Consulter »), whose use opens it to buy, selling rune type 78.
/// </para>
/// <para>
/// The client's maps do not say which element is which: the map's information does, once the character stands there.
/// <see cref="Marketplaces"/> holds every kind of marketplace, the runes' among them (D597).
/// </para>
/// </remarks>
public static class RuneMarketplaces
{
    /// <summary>The hints' picture of the runes' marketplaces.</summary>
    public const int HintGfx = 220;

    /// <summary>The interactive the server names a runes' marketplace by.</summary>
    public const int InteractiveId = 318;

    /// <summary>The item type of the runes, which a runes' marketplace sells.</summary>
    public const int RuneType = 78;

    /// <summary>Gets the maps the pack's hints place a runes' marketplace on.</summary>
    /// <param name="tables">The pack's tables.</param>
    /// <returns>The maps, none when the pack holds no hints.</returns>
    public static IReadOnlySet<long> Maps(GameTables tables)
    {
        return Marketplaces.Maps(tables, MarketplaceKind.Runes);
    }
}
