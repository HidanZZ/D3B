namespace D3B.Bot.Smithmagic;

/// <summary>The characteristic an effect changes, and which way: what a listed object's line adds to the characteristic (D605).</summary>
/// <param name="Characteristic">The characteristic, by its id in the client's table.</param>
/// <param name="Sign">1 when the effect adds its value, -1 when it takes it away, as a malus does.</param>
public readonly record struct SignedCharacteristic(int Characteristic, int Sign);
