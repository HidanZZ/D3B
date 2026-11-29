using D3B.Bot.Settings;

namespace D3B.Bot.Smithmagic;

/// <summary>A line smithmagic works on: its natural range and what the player asks of it (D590).</summary>
/// <param name="CharacteristicId">The characteristic.</param>
/// <param name="Order">Its place among the item's lines, from 0.</param>
/// <param name="NaturalMin">The least it rolls.</param>
/// <param name="NaturalMax">The most it rolls.</param>
/// <param name="Floor">The value it is raised to.</param>
/// <param name="AllowPa">Whether its Pa rune may be used.</param>
/// <param name="AllowRa">Whether its Ra rune may be used.</param>
/// <param name="Priority">How much it matters.</param>
public sealed record LinePlan(int CharacteristicId, int Order, int NaturalMin, int NaturalMax, int Floor, bool AllowPa = false, bool AllowRa = false, LinePriority Priority = LinePriority.A);
