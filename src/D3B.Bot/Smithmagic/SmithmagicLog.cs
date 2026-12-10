using D3B.Bot.Market;
using Microsoft.Extensions.Logging;

namespace D3B.Bot.Smithmagic;

/// <summary>The smithmagic's log messages, each naming its bot by its character's id.</summary>
internal static partial class SmithmagicLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: forges item {Item} with its saved setup")]
    public static partial void Forging(ILogger logger, long character, int item);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: applies rune {Rune} to characteristic {Characteristic}, {Current} toward {Projected}: {Reason}")]
    public static partial void Applying(ILogger logger, long character, int rune, int characteristic, int current, int projected, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: rune {Rune} on characteristic {Characteristic} gave {Outcome}, magic pool {Pool}")]
    public static partial void Applied(ILogger logger, long character, int rune, int characteristic, ForgeOutcome outcome, int pool);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: smithmagic over after {Runes} runes: {Reason}")]
    public static partial void Over(ILogger logger, long character, int runes, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: smithmagic over after {Runes} runes, the exo of characteristic {Characteristic} found")]
    public static partial void ExoFound(ILogger logger, long character, int runes, int characteristic);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: smithmagic over after {Runes} runes, the overmage of characteristic {Characteristic} reached")]
    public static partial void OvermageReached(ILogger logger, long character, int runes, int characteristic);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: smithmagic stopped after {Runes} runes, characteristic {Characteristic} having dropped")]
    public static partial void Dropped(ILogger logger, long character, int runes, int characteristic);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: smithmagic stopped after {Runes} runes and {Kamas} kamas, its budget reached: {Budget}")]
    public static partial void Budget(ILogger logger, long character, int runes, long kamas, SmithmagicEnd budget);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: smithmagic lacks rune {Rune}, buys one lot of it and of {Others} other runes of its setup none of which is left")]
    public static partial void Restocking(ILogger logger, long character, int rune, int others);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot {Character}: smithmagic's restock ended the run after {Runes} runes and {Kamas} kamas of purchases: {End}")]
    public static partial void RestockEnded(ILogger logger, long character, int runes, long kamas, RestockEnd end);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: smithmagic goes to read the prices of {Runes} runes at the runes' marketplace")]
    public static partial void PriceTrip(ILogger logger, long character, int runes);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: smithmagic is back with {Recorded} of {Asked} rune prices")]
    public static partial void PricesRead(ILogger logger, long character, int recorded, int asked);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot {Character}: smithmagic's price trip ended the run after {Runes} runes: {End}")]
    public static partial void PriceTripEnded(ILogger logger, long character, int runes, MarketTripEnd end);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: smithmagic takes item {Item}, uid {Uid}, to the nearest workshop for it")]
    public static partial void ToWorkshop(ILogger logger, long character, int item, int uid);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot {Character}: smithmagic's walk to a workshop ended the run: {End}")]
    public static partial void WorkshopEnded(ILogger logger, long character, WorkshopEnd end);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot {Character}: smithmagic paused after {Runes} runes: {Reason}")]
    public static partial void Paused(ILogger logger, long character, int runes, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot {Character}: smithmagic stopped after {Runes} runes: no rune {Rune} left for characteristic {Characteristic}, and the setup does not restock ({Reason})")]
    public static partial void RuneOut(ILogger logger, long character, int runes, int rune, int characteristic, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot {Character}: the workshop answered rune {Rune} as impossible: smithmagic opens it again and tries once more")]
    public static partial void Impossible(ILogger logger, long character, int rune);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot {Character}: {Runes} runes stayed in the workshop's slot after rune {Rune}: smithmagic opens it again")]
    public static partial void SlotLeft(ILogger logger, long character, int rune, int runes);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot {Character}: smithmagic's queue passes item {Item}, uid {Uid}: neither the bags nor the workshop hold it")]
    public static partial void QueueMissing(ILogger logger, long character, int item, int uid);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: smithmagic's queue is done with uid {Uid}")]
    public static partial void QueueItemDone(ILogger logger, long character, int uid);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: smithmagic's queue is over, {Done} objects done after {Runes} runes")]
    public static partial void QueueDone(ILogger logger, long character, int done, int runes);
}
