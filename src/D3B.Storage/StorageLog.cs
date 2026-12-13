using D3B.Studio.Behaviors;
using Microsoft.Extensions.Logging;

namespace D3B.Storage;

/// <summary>The storage's log messages.</summary>
internal static partial class StorageLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Opened the database {Path}: {Accounts} accounts, {Characters} characters, {Graphics} graphics learned, {Regrowths} resources' growing back, {Sightings} maps' resources, {Placements} fights' placements, {Npcs} NPCs, {Questions} NPC questions, {Outcomes} NPC outcomes, {Prices} marketplace prices, {Histories} sales histories, {Listings} equipment listings, {ExoRuns} exo runs, {SmithmagicItems} smithmagic objects, {Loots} fights' loot, {StaticCriteria} static criteria met, {Coefficients} coefficients imported, {Sales} marketplace sales, {Runs} runs, {Variables} variables")]
    public static partial void Opened(ILogger logger, string path, int accounts, int characters, int graphics, int regrowths, int sightings, int placements, int npcs, int questions, int outcomes, int prices, int histories, int listings, int exoRuns, int smithmagicItems, int loots, int staticCriteria, int coefficients, int sales, int runs, int variables);

    [LoggerMessage(Level = LogLevel.Information, Message = "Copied the database {Path} to {Copy} before it drops its profiles, presets and runs (D304)")]
    public static partial void CopiedBeforeStudio(ILogger logger, string path, string copy);

    [LoggerMessage(Level = LogLevel.Error, Message = "What the relay saw of an account could not be recorded")]
    public static partial void RecordFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "What the bots learned of the maps' graphics could not be recorded")]
    public static partial void GraphicsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "How long the resources take to grow back could not be recorded")]
    public static partial void RegrowthsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "What the bots saw each map hold could not be recorded")]
    public static partial void SightingsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The fights' maps and placement cells could not be recorded")]
    public static partial void PlacementsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The NPCs the bots saw and what they learned of their dialogs could not be recorded")]
    public static partial void NpcsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The activities' runs could not be recorded for the statistics")]
    public static partial void RunsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The variables the characters keep could not be recorded")]
    public static partial void VariablesFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The marketplaces' prices the bots saw could not be recorded")]
    public static partial void PricesFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The items' sales histories the bots read could not be recorded")]
    public static partial void HistoriesFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The equipment items' objects the bots saw listed could not be recorded")]
    public static partial void ListingsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The smithmagic activity's exo runs could not be recorded")]
    public static partial void ExoRunsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The smithmagic activity's objects' totals could not be recorded")]
    public static partial void SmithmagicItemsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The fights' loot the bots saw could not be recorded")]
    public static partial void LootFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The static criteria the bots were seen past could not be recorded")]
    public static partial void StaticCriteriaFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The coefficients imported could not be recorded")]
    public static partial void CoefficientsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The marketplace sales the sellers saw could not be recorded")]
    public static partial void SalesFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: started profile {Profile} on its connection")]
    public static partial void StartedOnConnection(ILogger logger, long character, string profile);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot {Character}: profile {Profile} did not start on its connection, {Failure} {Error}")]
    public static partial void NotStartedOnConnection(ILogger logger, long character, string profile, ProfileStartFailure? failure, string? error);
}
