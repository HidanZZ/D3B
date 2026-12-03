# The fight's options in a party, and their settings (D607)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). The fight's lock
kept from one fight to the next is [D471](d471-groups-party-kept-and-lock.md), the options' numbers
[D216](d209-d252-step-9.md#d216-9e2-measured-on-the-fights-the-ai-played-and-what-the-owner-saw).

## D607: A bot in an in-game party with another member, any player's, locks its fight to the party rather than closing it, and the settings choose whether the bots close their fights, refuse spectators and leave them to their party

*2026-12-03, outside the roadmap's steps, asked by the owner: he plays with a friend whose character D3B does not run, in
one in-game party; the friend's client joins the leader's fights by itself, and the bot's fight, closed, refused it.
Refines D216, D440 and D471; builds on D203, D405, D431, D435, D475.*

- **Found**: the AI closed every fight of its own (D216), a master leading (`FightRole.Leads`) only when D3B knew its
  followers or the server had listed the party's lock (option 1, `PartyOnly`) on (D435, D471). A party member D3B does not
  run counted for neither: the bot, alone to D3B, closed the fight. D435 and D471 measured the server turning option 1 on by
  itself as a party member attacks; the owner's report says the fight was closed anyway, so that, where the server did not
  lock it or listed its lock late, nothing kept the bot from closing it. Not measured on a capture of the report.
- **Made**: `FightPlay.OptionsOf` gives the options the AI wants, in the order it toggles them, each toggled only when the
  fight shows it otherwise (D471). A character alone to D3B whose `CharacterState.Party` holds another member, whoever runs
  it, closes nothing, opens a fight the server kept closed (D471), turns option 1 on, so that strangers stay out, and refuses
  spectators. Option 1 is toggled by `FightOptionToggleRequest` and answered by `FightOptionUpdateEvent`, as options 0 and 2
  are; a toggle of it sent by a client was never measured, and it is sent only when the server did not turn it on itself.
  Solo, the fight is closed then refused to spectators, as before; a master with D3B followers and a follower in its master's
  fight are unchanged.
- **The settings**: Settings, Bots, « Combats », three boxes, all on by default, the machine's and every bot's, applied from the
  next placement (`FightPreferences`, `Fights:Close`, `Fights:RefuseSpectators` and `Fights:OpenToParty` in `app.json` and the
  host's configuration, a value not a boolean stopping the host as it starts): « Fermer le combat aux autres joueurs », off
  never closing a fight, even alone; « Bloquer les spectateurs », off never toggling option 0; « Laisser rejoindre les membres
  du groupe », off closing a fight in a party as one alone. A fight the server locked to the party, and a master's with
  followers, are still left open (D471), whatever the third says: closing it would keep D3B's followers or the server's party
  out. A follower's options stay its master's.
- **Not measured**: in game, the friend joining, the server's answer to a client's toggle of option 1, and whether the server
  locks a party member's fight in the owner's case. The fake game's server answers each toggle as D216 measured them.
- **Rejected.**
  - Leaving the fight open to all in a party, without option 1: the friend joins, strangers too, which D216's lock was for.
  - Counting a party member as a follower (`FightRole.Leads`): the master would wait for its placement before being ready
    (D434), for a player who may never join.
  - Settings per profile: the owner asked for one setting for every bot, as the banking's (D405).
