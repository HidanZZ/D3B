namespace D3B.Bot.Smithmagic;

/// <summary>Why the walk to a smithmagic workshop, before a run started from a saved setup, ended the run (D621).</summary>
public enum WorkshopEnd
{
    /// <summary>The pack was written before it said which smithmagic skill works on each item type: it is to be updated.</summary>
    NoTable,

    /// <summary>No smithmagic skill works on the item's type.</summary>
    NoSkill,

    /// <summary>The item is no longer in the bags.</summary>
    NoItem,

    /// <summary>No smithmagic workshop is known, or none can be reached.</summary>
    NoWorkshop,

    /// <summary>The character did not leave the dialog it was in.</summary>
    NotLeft,

    /// <summary>A journey failed on the way.</summary>
    Travel,

    /// <summary>The workshop's map shows no element offering the item's skill.</summary>
    NoElement,

    /// <summary>The workshop did not open.</summary>
    NotOpened,

    /// <summary>The workshop did not take the item.</summary>
    NotPut,
}
