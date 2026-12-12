namespace D3B.Bot.Brisage;

/// <summary>An item's coefficient as D3B keeps it: what the source gave, when it was imported and from which source.</summary>
/// <param name="Server">The game server, by its name.</param>
/// <param name="ItemId">The item.</param>
/// <param name="Value">The coefficient, in percent.</param>
/// <param name="SourceDate">When the source dated the value.</param>
/// <param name="Revision">The source's revision of the value, if it gave one.</param>
/// <param name="ImportedAt">When D3B took it.</param>
/// <param name="Source">The source's name.</param>
public sealed record KeptCoefficient(string Server, int ItemId, double Value, DateTimeOffset SourceDate, int? Revision, DateTimeOffset ImportedAt, string Source);
