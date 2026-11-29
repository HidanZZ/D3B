using Microsoft.Extensions.Logging;

namespace D3B.Bot.Market;

/// <summary>The marketplaces' log messages, each naming its bot by its character's id.</summary>
internal static partial class MarketLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: a lot of {Lot} of item {Item}, listed at {Price} kamas: {Outcome}")]
    public static partial void Purchase(ILogger logger, long character, int item, int lot, long price, PurchaseOutcome outcome);
}
