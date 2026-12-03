namespace D3B.Bot.Smithmagic;

/// <summary>An ordinary rune: the item it is, the characteristic it raises, its tier, its bonus and its weight (D603).</summary>
/// <param name="TemplateId">The rune's item, by its identifier in the client's table.</param>
/// <param name="CharacteristicId">The characteristic it raises.</param>
/// <param name="Tier">Its tier in its family.</param>
/// <param name="Bonus">What it adds to the line.</param>
/// <param name="WeightUnits">Its weight, in hundredths, as the magic pool counts it: its bonus times its effect's power rate.</param>
/// <param name="EffectId">The effect it gives, if known.</param>
public sealed record RuneDefinition(int TemplateId, int CharacteristicId, RuneTier Tier, int Bonus, int WeightUnits, int? EffectId = null);
