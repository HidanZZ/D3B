using Microsoft.Extensions.Configuration;

namespace D3B.Bot.Fights;

/// <summary>Which of its team's options the AI sets in a fight it plays: the machine's settings, every bot's (D607).</summary>
/// <remarks>
/// Kept as the host's configuration names them, <c>Fights:Close</c>, <c>Fights:RefuseSpectators</c> and <c>Fights:OpenToParty</c>,
/// and changed at once from the app's settings: the AI reads them at each placement. A follower in its master's fight sets
/// none, its team's options being its master's, and a master its followers join never closes its fight (D471), whatever
/// these say.
/// </remarks>
public sealed class FightPreferences
{
    /// <summary>The setting naming whether the AI closes its fight to other players.</summary>
    public const string ClosesKey = "Fights:Close";

    /// <summary>The setting naming whether the AI refuses spectators.</summary>
    public const string RefusesSpectatorsKey = "Fights:RefuseSpectators";

    /// <summary>The setting naming whether the AI leaves its fight open to the members of its in-game party.</summary>
    public const string OpensToPartyKey = "Fights:OpenToParty";

    private volatile bool _closes = true;
    private volatile bool _refusesSpectators = true;
    private volatile bool _opensToParty = true;

    /// <summary>Gets or sets whether the AI closes a fight of its own to other players; off, it never does.</summary>
    public bool Closes
    {
        get => _closes;
        set => _closes = value;
    }

    /// <summary>Gets or sets whether the AI refuses spectators in a fight of its own; off, it leaves that option alone.</summary>
    public bool RefusesSpectators
    {
        get => _refusesSpectators;
        set => _refusesSpectators = value;
    }

    /// <summary>Gets or sets whether a character in an in-game party with another member leaves its fight open to that party, locked to it, rather than closed.</summary>
    public bool OpensToParty
    {
        get => _opensToParty;
        set => _opensToParty = value;
    }

    /// <summary>Reads the preferences from a configuration, the defaults for what it does not set.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The preferences.</returns>
    /// <exception cref="InvalidOperationException">A value is not a boolean.</exception>
    public static FightPreferences Read(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return new FightPreferences
        {
            Closes = Flag(configuration, ClosesKey),
            RefusesSpectators = Flag(configuration, RefusesSpectatorsKey),
            OpensToParty = Flag(configuration, OpensToPartyKey),
        };
    }

    private static bool Flag(IConfiguration configuration, string key)
    {
        if (configuration[key] is not { Length: > 0 } text)
            return true;

        return bool.TryParse(text, out var on) ? on : throw new InvalidOperationException($"{key} is '{text}', which is not true or false.");
    }

    /// <summary>Gets the configuration these preferences read back from: a value left as the default is not set.</summary>
    /// <returns>Each setting, with no value for one left as the default.</returns>
    public IReadOnlyDictionary<string, string?> ToConfiguration()
    {
        return new Dictionary<string, string?>
        {
            [ClosesKey] = Closes ? null : bool.FalseString,
            [RefusesSpectatorsKey] = RefusesSpectators ? null : bool.FalseString,
            [OpensToPartyKey] = OpensToParty ? null : bool.FalseString,
        };
    }
}
