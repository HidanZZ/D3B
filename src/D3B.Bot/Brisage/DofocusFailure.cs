namespace D3B.Bot.Brisage;

/// <summary>Why DoFocus did not give the coefficients asked.</summary>
public enum DofocusFailure
{
    /// <summary>The player's session is refused, expired or missing: a login page, a redirect, or <c>ACCESS_REQUIRED</c>.</summary>
    Expired,

    /// <summary>DoFocus refused by its policy; its message is shown as it is, and the reading is not tried again.</summary>
    Policy,

    /// <summary>DoFocus answered otherwise, or not at all, again after each try.</summary>
    Failed,
}
