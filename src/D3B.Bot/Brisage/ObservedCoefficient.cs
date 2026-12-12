namespace D3B.Bot.Brisage;

/// <summary>An item's coefficient as a source gave it: the server, the item, the value and when the source last saw it change.</summary>
/// <param name="Server">The game server, by its name, as the source spells it.</param>
/// <param name="ItemId">The item.</param>
/// <param name="Value">The coefficient, in percent.</param>
/// <param name="SourceDate">When the source dated the value.</param>
/// <param name="Revision">The source's revision of the value, if it gives one.</param>
public sealed record ObservedCoefficient(string Server, int ItemId, double Value, DateTimeOffset SourceDate, int? Revision);
