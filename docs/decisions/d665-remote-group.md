# A group on two PCs (D665)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D665: A party whose members each run their own D3B, on two PCs, each knowing the other from the game alone: a leader waits « Attente du groupe » minutes, a follower joins by the game and enters dungeons with its own key

*2026-12-11, outside the roadmap's steps, asked by the owner. Builds on D435, D437, D471, D476, D477, D490, D594, D645 and
D650; leaves the group of one host (step 10) as it is.*

- **Asked.** The owner plays with a friend, each on his own PC with his own D3B. The two D3Bs share nothing: each learns
  the party, its leader's map, fights and dungeon room from the game. A profile of « Donjons » or « Combat automatique »
  says its part, « Mode groupe » (« Désactivé », « Chef », « Suiveur »), a follower names its leader's character
  (« Chef »), and a leader says how long it waits for a member (« Attente du groupe », minutes, 5 by default, 0 never
  waiting). A leader waits for a missing member, fighting, healing, banking, keyless or not in the dungeon yet, then goes on
  alone until it is back. In a dungeon left « Avant le boss » or « Après la salle N » (D650), each member leaves by the
  button itself, the follower walks to the keeper after its leader and enters with its own key.
- **Measured.** On 3.7 (D435, D437, D476, D477, D594): the invitation (its sender's id and name), its answer, the party's
  leave, the two automatic options, the follow request and its answer, the party's word of a member's fight on the map it
  starts on, the join request (`fight_id`, `fighter_id` the leader), the leave-dungeon request; a following member's client
  moved within a second, and the server joins and readies members whose options are on, then tells nothing. On the owner's
  capture of 2026-12-10 (3.8.3.7, mapping 35 of 3.8.4.8), the shapes only: two invitations, the options turned on, a new
  member, three stops of following, a member removed, the party deleted; no join, no word of a fight. The party's members
  carry their name (`PartyJoinEvent`, `PartyNewMemberEvent`). The map's actors give each character on the map with its
  name, a player's id positive.
- **Not measured.** The member's place and life elsewhere: the member's map sits in a part of the party's member the
  mapping does not name, sent at the join only, and the messages likely carrying a member's update (`imb`, 33 in the
  capture), its life (`ilv`, 1,454) and its place (`ioj`, `imo`) are unmapped; mapping them would change the mapping's
  format, which the owner publishes. Whether the server tells a party of a fight on another map; whether a player starting
  a fight leaves the map's actors; whether every positive actor is a player. The 3.7 captures with a party of the owner's
  host could not be read, their client's mapping (3.7.14.18) missing.
- **Made: what each D3B sees.** `CharacterState.Players`, the other players on the character's map by their name, from
  the map's information and the actors shown and removed; `CharacterParty.Names`, the party's members by their name.
  `GroupPlay` (`Mode`, `Leader`, `Wait`) is a profile's part, null while off or a follower names nobody, read by
  `BotActivity.GroupPlay`, which `DungeonActivity` and `FightActivity` give and a behavior's activity passes on. The leader
  is found by name, ignoring case, in the party then on the map.
- **Made: the leader** (`RemoteLead`, in the bot's `GroupGate`, which every bot has). Before an attack and at a dungeon's
  door (`BotContext.GatherAsync`), it waits for each member of its party missing from its map, its card saying whom for
  (`BotActor.WaitingFor`), as long as the profile's wait from the wait's start; then it goes on without it, says so in its
  journal (« Part sans Ami, absent depuis 5 min ; l'attend de nouveau à son retour ») and waits for it again once it is
  on its map or out of its party. It never waits for a member's life, which it cannot read. Its party: one another leads it
  leaves; an invitation, the follower's knock, it refuses and answers by inviting the sender by name. In its fight, its part
  is a leader's (`FightRole.Leads`): the fight left to the party the server locks it to (D471), and its readiness said once
  the members gathered on the attack's map are in the fight, 10 s at most (`RemoteLead.PlacedWait`). A bot with followers of
  its own host keeps the host's party (D471) and skips this upkeep.
- **Made: the follower** (`RemoteFollow`, in both activities, before each step's work). It accepts its leader's invitation,
  leaving another party first; leaves a party its leader does not lead; out of any party, it asks its leader for an
  invitation every minute (`GroupGate.Invite`, the leader's name); turns the two options on once a party and a connection.
  Its leader's fight told on its map, it waits 1 s for the server to join it (D476), then joins by request, saying it is ready
  itself (D477). Hunting, it attacks nothing while its leader is on its map, asks the game to follow every 30 s at most,
  stops following once its leader is gone 20 s, and goes to a fight its leader's party tells of elsewhere; its leader gone, it
  hunts alone and says so (« Joue seul jusqu'au retour de Chef »). In a dungeon, it does not follow by the game, whose walks would
  race its own: at the door, it enters once its leader left the door's map within the profile's wait (a minute at least),
  else waits there; in a room, it fights nothing while its leader is not gone, 20 s, or 10 minutes while its leader's party
  fight on that map goes on, then leaves by the leave-dungeon request (D645), noted « Sort du donjon derrière Chef »; its
  bank, regeneration and key are its own, as alone.
- **Shown.** A section « Groupe sur deux PC » at the end of both profiles; « Chef » only for « Suiveur », « Attente du
  groupe » only for « Chef »; a follower naming nobody breaks the profile's rule. A profile stored before reads « Désactivé ».
- **The game's setup.** Each player turns on the game's follow, join and ready options; the party's leader is the « Chef »
  profile's character; both run the same dungeons, each with its keys; the game's following needs level 10 and a
  subscription (D476).
- **Limits.** A follower reaching a door after its leader entered and stayed in waits there for the next run. A follower
  left in a room after a fight told but not joined waits up to 10 minutes before leaving. A stranger's invitation to a
  leader gets an invitation back, which the stranger may refuse. The leader cannot tell a member fighting from one banking:
  both are away.
- **Rejected.** A link between the two D3Bs: the owner's choice, the game alone. Mapping the member's place and life: a
  format change for the owner to publish. The game's following in dungeons: the follower's walks and the game's would
  race at the keeper. A wrapper activity around the profile's: the hooks are a few calls in the two activities.
