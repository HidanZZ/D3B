# The server's static criteria on doors (D677)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). The criteria are
[D71](d064-d090-step-4.md); the codes the bot does not answer [D76](d064-d090-step-4.md); the journeys [D74](d064-d090-step-4.md);
the open question is Q12 in [the open questions](open-questions.md).

## D677: A door whose criterion is the server's static criterion opens once a character was seen in an area only that criterion lets into, within a week

*2026-12-11, after LostFight's report: the owner's character lost a fight on Île de Nowel, came back to life at Bonta's zaap
212600323, and found no way back. The island's only door, on Port de Madrestam's map 68420097, cell 163, skill 184, to
66062340, requires `Sc=996`, a code D3B did not answer (D71, D76), so the journey found no path and the activity restarted
again and again (D519). Builds on D71, D74, D76 and D519.*

- **Found in the client** (3.8.4.8's code, read as `read-client` says; the notes are in `artifacts/studies/sc`, not
  committed):
  - The criteria's factory (`mv.ovu`) switches on the hash of the two-letter code. `Sc` is `StaticCriterionCriterion`,
    `ST` is `SeasonCriterion`, `SC` is `ServerTypeCriterion`.
  - `StaticCriterionCriterion` answers met, always, as `AlwaysTrueCriterion` does: the client never closes a door on it and
    leaves the server to refuse.
  - `SeasonCriterion` compares the current season of the data's `ServerSeasonsDataRoot` (8 seasons, ids 1 to 8, each with
    its dates), expedition and arena seasons. It is not `Sc`, and no season holds the ids 996 or 979.
  - So the server alone knows whether `Sc=996` holds. Nothing the client reads says which static criteria are on: the
    server sends no list of them.
- **Found in the graph** (3.8.4.8): `Sc` appears 141 times on its transitions, with 30 ids. Most stand inside one area (quests,
  dungeons' states). Six areas are entered only through doors that require one: Île de Nowel (42) `Sc=996`, Vulkania (50)
  `Sc=979`, and Enutrosor, Srambad, Ecaflipus and Osavora (53, 54, 59, 96) `Sc=3511`.
- **Chosen**, in the order the owner asked for:
  - (a) The active seasons read from the server: impossible, as found above.
  - (b) The door opens when a character was seen past it within a week: **chosen**.
  - (c) A profile's or the host's setting: not needed while (b) holds.
- **Made.**
  - `Criterion.Required(code)` gives the values a criterion requires, for a code: its conditions `code=value` alone or
    joined by `&`, none of those among `|`.
  - `WorldPathfinder.StaticCriteriaPast(map)` gives the static criteria that every way into the map's area, from another
    area, requires: an NPC's way, or a way that requires none, leaves the area out. A character on such a map got past
    them, so they held when it came. The graph holds no teleport: a zaap inside such an area is not counted.
  - `StaticCriteria` (D3B.Bot), one per host: each criterion seen met and when last. Every bot teaches it as the server
    gives it a map's information, once a journey built the world's paths. A criterion seen again within the hour keeps
    its time, so that each map of an island does not write it again.
  - `CriterionFacts.StaticCriteria`, filled by `WorldTravel.RulesOf` with those seen within `StaticCriteria.Remembered`, a
    week. `Sc=id` is met when it holds id, `Sc!id` fails then; both stay unknown otherwise, so a door stays closed, as
    before, until a character was seen past it.
  - When the server refuses a door (`MapChangeOutcome.Refused`), the static criteria it requires are forgotten at once, so
    that a season that closed sooner than a week stops sending the bots there.
  - The database keeps them from one run to the next (`StaticCriterionRecorder`, table `StaticCriteria`, migration
    `StaticCriteria`).
- **Tested.** The Nowel way as 3.8.4.8's graph draws it: the island's door is followed once `Sc=996` is known met, and
  there is no path while it is not; the island's area says `Sc=996`, and none once a way enters it without one. On the real
  3.8.4.8 graph, from Bonta's zaap 212600323 walking, the path to 66060548 crosses 68420097 to 66062340 by the door of cell
  163, skill 184, with `Sc=996` known met (98 map changes, no zaap); none without.
- **The zone fight after a loss.** `FightActivity` goes back to its zone by `WorldTravel`, whose rules hold the static
  criteria met: once its character was seen on the island, the activity finds the way back from Bonta's zaap.
- **Rejected:**
  - Answering every `Sc` as met, as the client does: 30 ids hold doors of quests, dungeons and seasons, and a bot would walk
    to each closed one and be refused before it learns.
  - Taking a criterion as met from a character seen on the door's map, or in the door's own area: only an area every way
    into which requires it proves that the server let the character through.
  - A setting first: the owner would have to know each season's id and turn it off again.
- **Not measured:** what the server answers at a door whose static criterion fails (a refusal, as for other doors, is
  assumed), and whether it lets a character stay on the island once its season ends.
