namespace D3B.Bot.Smithmagic;

/// <summary>Where an object of a smithmagic queue stands (D643).</summary>
/// <remarks>The object the run works on is one of <see cref="Waiting"/>, which the queue's <see cref="SmithmagicQueueState.Current"/> names.</remarks>
public enum SmithmagicQueueStatus
{
    /// <summary>Its setup is not met yet: the cycle comes back to it.</summary>
    Waiting,

    /// <summary>Its setup is met, its exo on it for an exo setup: the cycle passes it.</summary>
    Done,

    /// <summary>Neither the bags nor the workshop held it when the cycle came to it: passed, until the queue is started again.</summary>
    Missing,
}
