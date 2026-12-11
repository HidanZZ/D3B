# Where a dungeon profile leaves (D650)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D650: A dungeon profile leaves never, before the boss, or after room N, the room the run won, by the game's leave-dungeon request

*2026-12-09, outside the roadmap's steps, asked by the owner. Replaces D635's « Ne pas combattre le boss » flag; builds on
D635 and D645.*

- **Asked.** One setting, « Quitter le donjon », in place of the flag: « Jamais » fights every room, the boss's included;
  « Avant le boss » is the flag on; « Après la salle N » leaves once room N's fight is won, from the next room, before its
  fight, by the leave-dungeon button (D645).
- **Measured** on the pack of client 3.8.2.5 (pack format 18) with a throwaway reader of the dungeon table: each dungeon
  lists its fight rooms, 1 to 15, as dungeons: 1 room 42, 2 rooms 50, 3 rooms 8, 4 rooms 3, 5 rooms 75, 6 rooms 9, 7 rooms
  6, 8 rooms 3, 9 to 15 rooms 11. The owner's dungeon 36 lists 66586112, 66587136, 66588160, 66589184 then 66585088, while its
  profile visits 66585088 first and the boss's room 66589184 last; dungeon 37 is in the same disorder. The table's order is
  not the visit's.
- **Made.** `DungeonSettings.Exit` (`DungeonExit`: `Never`, the default, `BeforeBoss`, `AfterRoom`) and
  `DungeonSettings.ExitAfterRoom`, 1 to 14, shown only for `AfterRoom`. A room's place is the run's: the rooms it has won,
  which the server moves the winner on from (D635). In a room whose group is shown, once `ExitAfterRoom` rooms are won, the
  character sends `DungeonExitRequest` before any attack; the run is counted as by the exit, noted « Sortie du donjon depuis
  la salle 3, la salle 2 gagnée, par le bouton « Quitter le donjon » », and the next starts at the door. An N at or past a
  dungeon's fight rooms leaves it fought whole, its boss included. « Avant le boss » keeps D635's boss's room and D645's note.
- **Shown.** The setting tells the dungeon's fight rooms from its table (« Ce donjon compte 5 salles de combat. »), one
  count per dungeon when the profile has several, and the room's says when N reaches a dungeon's last. It is a note under the
  control, which a module gives any setting (`SettingBuilder.Note`) and reckons from the settings and the game's values
  (`GameReferences.RoomCountOf`).
- **Stored before.** A profile stored with `SkipBoss` reads it once: `true` is `BeforeBoss`, `false` or none `Never`.
- **Followers.** `BotActivity.LeavesDungeonEarly(dungeonId)` replaces `SkipsDungeonBosses`: the master says per dungeon
  whether its profile leaves it early, and a follower standing in one of its rooms once its master is out sends the request
  itself, as before.
- **Limit.** The rooms won are the run's, kept in memory: a host started again in the middle of a run counts from none, and
  fights N more rooms before leaving.
- **Rejected.** The table's order for a room's place: measured unlike the visit's. A number bounded by the profile's
  dungeon: a profile may list several, of different sizes, so N is bounded by the largest dungeon, 15 rooms, and the note
  tells each one's.
