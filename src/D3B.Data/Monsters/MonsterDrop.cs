namespace D3B.Data.Monsters;

/// <summary>An item a monster may drop at a fight's end, from its <c>drops</c> in the client's <c>MonstersDataRoot</c> (D624).</summary>
/// <param name="MonsterId">The monster.</param>
/// <param name="ItemId">The item it drops.</param>
/// <param name="PercentByGrade">The chance, in percent, that a monster of each grade drops it, before prospection: index 0 is grade 1.</param>
/// <param name="ProspectionThreshold">The team's prospection the drop asks for, 0 for none.</param>
/// <param name="MaxPerFight">The most of it a fight drops, 0 for no cap.</param>
/// <param name="HasCriteria">Whether the client sets the drop a criterion, such as a quest or an event, which may hold it back.</param>
public sealed record MonsterDrop(int MonsterId, int ItemId, IReadOnlyList<double> PercentByGrade, int ProspectionThreshold, int MaxPerFight, bool HasCriteria);
