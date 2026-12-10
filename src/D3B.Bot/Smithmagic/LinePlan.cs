namespace D3B.Bot.Smithmagic;

/// <summary>A line smithmagic works on: its natural range and what the player asks of it (D615).</summary>
/// <param name="CharacteristicId">The characteristic.</param>
/// <param name="Order">Its place among the item's lines, from 0.</param>
/// <param name="NaturalMin">The least it rolls.</param>
/// <param name="NaturalMax">The most it rolls.</param>
/// <param name="Floor">The value it is raised to, at most its natural maximum.</param>
/// <param name="Ignored">Whether no rune is chosen to raise it.</param>
/// <param name="Overmage">The value past its natural maximum it is taken to once its lines are done, an overmage, if its target asks one (D651).</param>
/// <remarks>
/// The earlier tool's Pa and Ra permissions and its priorities A to C are left out: only its strict chooser read them, which D3B
/// does not port; DofusFM read priority D alone, the line ignored.
/// </remarks>
public sealed record LinePlan(int CharacteristicId, int Order, int NaturalMin, int NaturalMax, int Floor, bool Ignored = false, int? Overmage = null);
