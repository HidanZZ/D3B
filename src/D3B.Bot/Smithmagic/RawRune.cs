namespace D3B.Bot.Smithmagic;

/// <summary>A rune as the game's data describes it, before <see cref="RuneCatalog.BuildOrdinary"/> keeps it or not (D603).</summary>
/// <param name="Id">The rune's item.</param>
/// <param name="TypeId">The item's type: 78 for an ordinary rune.</param>
/// <param name="CharacteristicId">The characteristic its first effect raises, or 0.</param>
/// <param name="Value">Its bonus.</param>
/// <param name="Weight">Its weight: its bonus times its effect's power rate.</param>
/// <param name="EffectId">The effect it gives, if known.</param>
public sealed record RawRune(int Id, int TypeId, int CharacteristicId, double Value, double Weight, int? EffectId = null);
