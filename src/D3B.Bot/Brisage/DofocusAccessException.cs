namespace D3B.Bot.Brisage;

/// <summary>DoFocus did not give the coefficients asked (D686).</summary>
/// <remarks>Its message never holds the player's session: DoFocus's own text is passed with the session blanked out of it.</remarks>
public sealed class DofocusAccessException : Exception
{
    /// <summary>Gets why.</summary>
    public DofocusFailure Failure { get; } = DofocusFailure.Failed;

    /// <summary>Gets the answer's status, 0 for none.</summary>
    public int Status { get; }

    /// <summary>Initializes a new instance of the <see cref="DofocusAccessException"/> class.</summary>
    public DofocusAccessException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="DofocusAccessException"/> class.</summary>
    /// <param name="message">The message.</param>
    public DofocusAccessException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="DofocusAccessException"/> class.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The failure under it.</param>
    public DofocusAccessException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="DofocusAccessException"/> class.</summary>
    /// <param name="failure">Why.</param>
    /// <param name="status">The answer's status, 0 for none.</param>
    /// <param name="message">DoFocus's message, the session blanked out of it.</param>
    public DofocusAccessException(DofocusFailure failure, int status, string message)
        : base(message)
    {
        Failure = failure;
        Status = status;
    }
}
