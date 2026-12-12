using System.Collections.Frozen;
using System.Collections.Immutable;

namespace D3B.Engine.Brisage;

/// <summary>The rune each characteristic's line gives when an item is broken (D686).</summary>
/// <remarks>
/// Ported from the owner's earlier tool, its <c>runes.json</c> as <c>DofusDataClient.get_runes</c> read it: the first ordinary
/// rune (type 78) of each characteristic, and the hunting rune its override gives the characteristic 696969. The weight is
/// the rune's bonus times its effect's power rate, as the tool read them, so that the same lines give the same runes.
/// </remarks>
public static class BrisageRunes
{
    /// <summary>The characteristic the earlier tool gave a hunting weapon's line, which no characteristic of the game is: no focus takes it.</summary>
    public const int HuntingCharacteristicId = 696969;

    /// <summary>The effect a hunting weapon's line is.</summary>
    public const int HuntingEffectId = 795;

    private static readonly FrozenDictionary<int, BrisageRune> _byCharacteristic;

    /// <summary>Gets every rune, by characteristic.</summary>
    public static ImmutableArray<BrisageRune> All { get; }

    static BrisageRunes()
    {
        All =
        [
            new(1, 1557, 100, 1, "Rune Ga Pa", "Ap Ga Rune", "Runa Ga PA"),
            new(10, 1519, 1, 1, "Rune Fo", "Str Rune", "Runa Fu"),
            new(11, 1523, 1, 5, "Rune Vi", "Vit Rune", "Runa Vi"),
            new(12, 1521, 3, 1, "Rune Sa", "Wis Rune", "Runa Sa"),
            new(13, 1525, 1, 1, "Rune Cha", "Cha Rune", "Runa Sue"),
            new(14, 1524, 1, 1, "Rune Age", "Agi Rune", "Runa Agi"),
            new(15, 1522, 1, 1, "Rune Ine", "Int Rune", "Runa Inte"),
            new(16, 7435, 20, 1, "Rune Do", "Dam Rune", "Runa Da"),
            new(18, 7433, 10, 1, "Rune Cri", "Cri Rune", "Runa Cri"),
            new(19, 7438, 51, 1, "Rune Po", "Range Rune", "Runa Al"),
            new(23, 1558, 90, 1, "Rune Ga Pme", "Mp Ga Rune", "Runa Ga PM"),
            new(25, 7436, 2, 1, "Rune Pui", "Pow Rune", "Runa Pot"),
            new(26, 7442, 30, 1, "Rune Invo", "Sum Rune", "Runa Invo"),
            new(27, 11641, 7, 1, "Rune Ré Pa", "Ap Res Rune", "Runa Re PA"),
            new(28, 11643, 7, 1, "Rune Ré Pme", "Mp Res Rune", "Runa Re PM"),
            new(33, 7459, 6, 1, "Rune Ré Per Terre", "Earth Res Per Rune", "Runa Re Tierra Por"),
            new(34, 7457, 6, 1, "Rune Ré Per Feu", "Fire Res Per Rune", "Runa Re Fuego Por"),
            new(35, 7560, 6, 1, "Rune Ré Per Eau", "Water Res Per Rune", "Runa Re Agua Por"),
            new(36, 7458, 6, 1, "Rune Ré Per Air", "Air Res Per Rune", "Runa Re Aire Por"),
            new(37, 7460, 6, 1, "Rune Ré Per Neutre", "Neutral Res Per Rune", "Runa Re Neutral Por"),
            new(40, 7443, 2.5, 10, "Rune Pod", "Pod Rune", "Runa Pod"),
            new(44, 7448, 1, 10, "Rune Ini", "Ini Rune", "Runa Ini"),
            new(48, 7451, 3, 1, "Rune Prospe", "Pp Rune", "Runa Prospe"),
            new(49, 7434, 10, 1, "Rune So", "Hea Rune", "Runa Cu"),
            new(50, 7437, 5, 1, "Rune Do Ren", "Dam Ref Rune", "Runa Da Reen"),
            new(54, 7455, 2, 1, "Rune Ré Terre", "Earth Res Rune", "Runa Re Tierra"),
            new(55, 7452, 2, 1, "Rune Ré Feu", "Fire Res Rune", "Runa Re Fuego"),
            new(56, 7454, 2, 1, "Rune Ré Eau", "Water Res Rune", "Runa Re Agua"),
            new(57, 7453, 2, 1, "Rune Ré Air", "Air Res Rune", "Runa Re Aire"),
            new(58, 7456, 2, 1, "Rune Ré Neutre", "Neutral Res Rune", "Runa Re Neutral"),
            new(69, 7447, 2, 1, "Rune Per Pi", "Trp Per Rune", "Runa Por Tram"),
            new(70, 7446, 5, 1, "Rune Do Pi", "Trp Dam Rune", "Runa Da Tram"),
            new(78, 11637, 4, 1, "Rune Fui", "Dod Rune", "Runa Hui"),
            new(79, 11639, 4, 1, "Rune Tac", "Loc Rune", "Runa Pla"),
            new(82, 11645, 7, 1, "Rune Ret Pa", "Ap Red Rune", "Runa Ret PA"),
            new(83, 11647, 7, 1, "Rune Ret Pme", "Mp Red Rune", "Runa Ret PM"),
            new(84, 11649, 5, 1, "Rune Do Pou", "Psh Dam Rune", "Runa Da Emp"),
            new(85, 11651, 2, 1, "Rune Ré Pou", "Psh Res Rune", "Runa Re Emp"),
            new(86, 11653, 5, 1, "Rune Do Cri", "Cri Dam Rune", "Runa Da Cri"),
            new(87, 11655, 2, 1, "Rune Ré Cri", "Cri Res Rune", "Runa Re Cri"),
            new(88, 11657, 5, 1, "Rune Do Terre", "Earth Dam Rune", "Runa Da Tierra"),
            new(89, 11659, 5, 1, "Rune Do Feu", "Fire Dam Rune", "Runa Da Fuego"),
            new(90, 11661, 5, 1, "Rune Do Eau", "Water Dam Rune", "Runa Da Agua"),
            new(91, 11663, 5, 1, "Rune Do Air", "Air Dam Rune", "Runa Da Aire"),
            new(92, 11665, 5, 1, "Rune Do Neutre", "Neutral Dam Rune", "Runa Da Neutral"),
            new(120, 18720, 15, 1, "Rune Do Per Di", "Dis Dam Per Rune", "Runa Da Por Di"),
            new(121, 18724, 10, 1, "Rune Ré Per Di", "Dis Res Per Rune", "Runa Re Por Di"),
            new(122, 18721, 15, 1, "Rune Do Per Ar", "Wep Dam Per Rune", "Runa Da Por Ar"),
            new(123, 18722, 15, 1, "Rune Do Per So", "Spe Dam Per Rune", "Runa Da Por He"),
            new(124, 18723, 10, 1, "Rune Ré Per Mé", "Mel Res Per Rune", "Runa Re Por CC"),
            new(125, 18719, 15, 1, "Rune Do Per Mé", "Mel Dam Per Rune", "Runa Da Por CC"),
            new(HuntingCharacteristicId, 10057, 5, 1, "Rune de chasse", "Hunting Rune", "Runa de caza"),
        ];
        _byCharacteristic = All.ToFrozenDictionary(rune => rune.CharacteristicId);
    }

    /// <summary>Gets the rune a characteristic's line gives.</summary>
    /// <param name="characteristicId">The characteristic.</param>
    /// <returns>The rune, or <see langword="null"/> for a characteristic no rune comes from.</returns>
    public static BrisageRune? Of(int characteristicId)
    {
        return _byCharacteristic.GetValueOrDefault(characteristicId);
    }
}
