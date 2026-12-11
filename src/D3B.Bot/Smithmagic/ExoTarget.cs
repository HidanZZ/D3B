namespace D3B.Bot.Smithmagic;

/// <summary>The characteristic an exo adds, each value its characteristic's id in the client's table (D617).</summary>
/// <remarks>
/// The list of exos, data alone: a stat is one line here, its name the text <c>Exo</c> and the value's name. Its rune is the
/// normal rune of its characteristic in the catalog, never named here. The client 3.7.14.18's tables give each: AP is
/// characteristic 1 (Rune Ga Pa), MP 23 (Rune Ga Pme), range 19 (Rune Po), summons 26 (Rune Invo), and the spells' damage
/// 123, <c>dealtDamageMultiplierSpells</c>, which effect 2812 « % Dommages aux sorts » raises (Rune Do Per So, 18722).
/// </remarks>
public enum ExoTarget
{
    /// <summary>Action points.</summary>
    ActionPoints = 1,

    /// <summary>Movement points.</summary>
    MovementPoints = 23,

    /// <summary>Range.</summary>
    Range = 19,

    /// <summary>Summons.</summary>
    Summons = 26,

    /// <summary>Spell damage, in percent.</summary>
    SpellDamage = 123,
}
