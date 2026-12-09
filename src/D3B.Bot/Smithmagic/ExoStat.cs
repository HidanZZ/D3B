namespace D3B.Bot.Smithmagic;

/// <summary>A line an object has beyond its item's own, which a smith adds: an exo, a characteristic the item lacks, or an overmage, one of its lines past its maximum (D630).</summary>
/// <param name="Characteristic">The characteristic, by its id in the client's table.</param>
/// <param name="IsExo">Whether it is an exo; an overmage otherwise.</param>
public readonly record struct ExoStat(int Characteristic, bool IsExo);
