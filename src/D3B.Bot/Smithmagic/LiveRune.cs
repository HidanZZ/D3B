namespace D3B.Bot.Smithmagic;

/// <summary>A stack of runes the workshop may use now.</summary>
/// <param name="TemplateId">The rune's item.</param>
/// <param name="Uid">The stack's own id, which the request applying it names.</param>
/// <param name="Quantity">How many it holds.</param>
public readonly record struct LiveRune(int TemplateId, int Uid, int Quantity);
