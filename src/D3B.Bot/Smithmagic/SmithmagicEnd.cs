namespace D3B.Bot.Smithmagic;

/// <summary>Why a smithmagic run ended, as its summary says it (D618).</summary>
/// <remarks>A run the player stopped, or that the connection or a fight ended, has none: the run's own outcome says it.</remarks>
public enum SmithmagicEnd
{
    /// <summary>No rune was left to pass: every line reached its target.</summary>
    Done,

    /// <summary>The exo's line is on the item.</summary>
    ExoFound,

    /// <summary>A line the run watches went down.</summary>
    Dropped,

    /// <summary>The run passed as many runes as its setup allows.</summary>
    RunesBudget,

    /// <summary>The next rune would have spent more kamas than its setup allows.</summary>
    KamasBudget,

    /// <summary>The workshop was not as the run expected, and it stopped, fail-closed.</summary>
    Paused,

    /// <summary>A rune lacked, and its restock ended the run: <see cref="SmithmagicSession.RestockEnd"/> says why (D619).</summary>
    Restock,

    /// <summary>The run went to read its runes' prices, and the trip ended it: <see cref="SmithmagicSession.PricesEnd"/> says why (D620).</summary>
    Prices,

    /// <summary>The run, started from a saved setup, went to a workshop for its item, and the walk ended it: <see cref="SmithmagicSession.WorkshopEnd"/> says why (D621).</summary>
    Workshop,

    /// <summary>A rune the run chose was out, and its setup does not restock: <see cref="SmithmagicSession.EndCharacteristic"/> is its line (D637).</summary>
    RuneOut,

    /// <summary>Every object of the character's queue is done, or was not found (D641).</summary>
    QueueDone,

    /// <summary>Every line the setup takes past its maximum reached its target, an overmage: <see cref="SmithmagicSession.EndCharacteristic"/> is the last (D651).</summary>
    OvermageReached,
}
