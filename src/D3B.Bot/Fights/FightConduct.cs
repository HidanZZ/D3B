using Microsoft.Extensions.Configuration;

namespace D3B.Bot.Fights;

/// <summary>
/// How the fight's AI sets up a fight it plays: whether it closes it, lets spectators in, leaves it to its in-game party, and
/// says it is ready without its pace (D590, D634, D636).
/// </summary>
/// <remarks>
/// Kept as the host's configuration names them, <c>Fights:Close</c> and <c>Fights:OpenToParty</c>, on by default, and
/// <c>Fights:Spectators</c> and <c>Fights:ReadyAtOnce</c>, off by default, which is the AI's way since D203 and D216: closed,
/// spectators refused, and the readiness paced as the AI's other actions (D202). Read as the host starts, then changed at once
/// from the app's settings through <see cref="Runtime.Bots.Conduct"/>: each bot reads it as its next fight's placement starts
/// (D596). A follower in its master's fight sets no option, its team's being its master's, and a master its followers join
/// never closes its fight (D471), whatever these say.
/// </remarks>
public sealed record FightConduct
{
    /// <summary>The setting naming whether the AI closes a fight of its own to other players.</summary>
    public const string ClosesKey = "Fights:Close";

    /// <summary>The setting naming whether the AI leaves its fight open to the members of its in-game party, locked to it.</summary>
    public const string OpensToPartyKey = "Fights:OpenToParty";

    /// <summary>The setting naming whether the AI lets spectators watch the fights it sets up.</summary>
    public const string SpectatorsKey = "Fights:Spectators";

    /// <summary>The setting naming whether the AI says it is ready as soon as it is placed, without the fight's pace.</summary>
    public const string ReadyAtOnceKey = "Fights:ReadyAtOnce";

    /// <summary>Gets the AI's way when nothing says otherwise: closed, or left to its party; spectators refused, the readiness paced.</summary>
    public static FightConduct Default { get; } = new();

    /// <summary>Gets a value indicating whether the AI closes a fight of its own to other players; off, it never does.</summary>
    public bool Closes { get; init; } = true;

    /// <summary>
    /// Gets a value indicating whether a character in an in-game party with another member, any player's, leaves its fight open
    /// to that party, locked to it, rather than closed (D634).
    /// </summary>
    public bool OpensToParty { get; init; } = true;

    /// <summary>Gets a value indicating whether the AI lets spectators watch a fight it sets up, rather than refusing them.</summary>
    /// <remarks>A fight the server kept refusing spectators from the last one, as it keeps a leader's options (D471), is opened to them again.</remarks>
    public bool AllowsSpectators { get; init; }

    /// <summary>Gets a value indicating whether the AI says it is ready as soon as the server placed it, rather than after the fight's pace.</summary>
    /// <remarks>
    /// The pace lets the player see each action (D202); the readiness changes nothing the client draws, and the server already
    /// answered the placement before it, so that a player who does not watch the placement may leave it out.
    /// </remarks>
    public bool ReadiesAtOnce { get; init; }

    /// <summary>Gets a value indicating whether the AI places a character playing first where its first turn, searched from each cell out of a kill's reach, is best, rather than where the judge's reckoned blows are (D657).</summary>
    /// <remarks>
    /// No setting, off: measured on the owner's capture of 2026-12-11, the search's damage left out the character's
    /// characteristics, and the fights whose cell it would have chosen took more rounds in three rooms of four. To be turned on
    /// here once a bench with the characteristics counted shows fewer rounds.
    /// </remarks>
    internal bool PlacesByFirstTurn { get; init; }

    /// <summary>Reads the conduct from a configuration, the default for what it does not set.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The conduct.</returns>
    /// <exception cref="InvalidOperationException">A value is not true or false.</exception>
    public static FightConduct Read(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return new FightConduct
        {
            Closes = ReadFlag(configuration, ClosesKey, true),
            OpensToParty = ReadFlag(configuration, OpensToPartyKey, true),
            AllowsSpectators = ReadFlag(configuration, SpectatorsKey, false),
            ReadiesAtOnce = ReadFlag(configuration, ReadyAtOnceKey, false),
        };
    }

    /// <summary>Gets the configuration this conduct reads back from: a value left as the default is not set.</summary>
    /// <returns>Each setting, with no value for one left as the default.</returns>
    public IReadOnlyDictionary<string, string?> ToConfiguration()
    {
        return new Dictionary<string, string?>
        {
            [ClosesKey] = Closes ? null : bool.FalseString,
            [OpensToPartyKey] = OpensToParty ? null : bool.FalseString,
            [SpectatorsKey] = AllowsSpectators ? bool.TrueString : null,
            [ReadyAtOnceKey] = ReadiesAtOnce ? bool.TrueString : null,
        };
    }

    private static bool ReadFlag(IConfiguration configuration, string key, bool byDefault)
    {
        if (configuration[key] is not { Length: > 0 } text)
            return byDefault;

        // A value that does not read stops the host before it starts, as a delay out of its bounds does (D151).
        return bool.TryParse(text, out var value) ? value : throw new InvalidOperationException($"{key} is '{text}', which is not true or false.");
    }
}
