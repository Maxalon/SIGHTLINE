# THE TOWER: act 2's place

A mission inside a building of four to six floors (the ground and the roof count). `SIGHTLINE_ACT=2` gives a campaign
of them; `SIGHTLINE_TOWER=n` forces the number of floors (3 to 6). Without either nothing here runs.
Code: `src/Mission.Tower.cs` (the building), `src/Storeys.cs` (the grid of floors), `src/View3D.Tower.cs` (the picture),
`src/Game.TowerSelfTest.cs`. Numbers: commit b144de4b (the climb, 2026-12-25 round), unless a table says otherwise.

**Verdict.** Six floors read, and they play to the end without a stuck mission. With five floors a mission takes 11 to 12 turns
(before: 12.5; big boards: 8), and somebody has a target in 0.58 to 0.60 of the turns, as often as on a big board (before: 0.46).

## 1. The rules, as the player is told them

- What you came for is on the floor under the roof. The way out, where there is one, is on the roof.
- Every floor has at least two ways up. The **stair** runs inside, along the north wall, behind a door: nobody sees you on it.
  The **ladder** hangs on the south front, from balcony to balcony: quick to find and in plain view.
  On floor 1, and on floor 3 of six, the next ladder hangs beside the one you came up: a few steps in and out again. On the
  other floors it is further along the front.
  Under a hole in the floor above there is a third, short way: a ladder through the middle of the fight.
- The ground floor is not empty: a pod walks it. Another holds the floor under the roof.
- Down: the same ways, or over any open edge, **one floor at a time**.
- A floor stops sight and shots. Only through a hole, or past the outside of the building, do floors see each other,
  and then from the edge.
- A noise carries far along a floor and hardly through one.
- Reinforcements come up behind you, from the floor below your lowest soldier. The label names the floor, not the tile.
- The SECTION on the right shows all floors and who is on them. A click on a row, PageUp / PageDown or Shift + wheel looks there.

They are told by the briefing line `THE TOWER`, the field tip TOWER, the codex page THE TOWER and the pointer's line
(`STAIR TO FLOOR 3  [PAGE UP] TO LOOK`).

## 2. What height means with several floors

DESIGN 6.8 said the grid, the picture and the switch "take any number" of floors. **That was not true.** A floor could not lie
over a hole in the one below, sight ran through floors in between, ramps on an upper floor drew at street height, brightness
grew with the level until floor 3 was white, and the wall glass and the names knew one floor.

| question | rule | why |
|---|---|---|
| level | floor f is level 2f plus what stands on it (`Grid.LevelAt`) | the old rule, continued; aim from above, edge cover and falls need no new case |
| high ground | as before: being higher counts, five floors higher counts no more | |
| distance | the distance on the map, but at least 2 for every floor between | floor 1 is never "adjacent" to floor 3 |
| sight | floors that lie next to each other: the old rule. Two or more apart: nothing if any floor lies on the line | through two holes above each other you see two floors down |
| on foot | a step down is one floor at most (`Heights.Max`) | without this the outer edge was a lift from the roof to the street |
| shoved or thrown over | the old fall rule: 1 damage a level, never the last hit point | an outside fall from the roof is therefore still survivable (open point 6) |
| noise, contact reports | distance plus 7 tiles for every floor between (`Atlas.Muffle`), towers only | in a 16x11 house every pod was in earshot of every shot |
| the pressure clock | starts one turn later for every floor to climb, towers only | it taxes sitting still, and climbing is not that |
| gun battery | its spotter cannot direct shells through a floor, towers only | |

## 3. The building

Board 28x20, footprint 16x11 plus a row of balconies: about 175 tiles a floor. A house has 60. Each floor is one authored
**deck**; every second one is mirrored, so the stair up is always on the far side from where you arrive.

| deck | how it plays |
|---|---|
| LOBBY | always the ground: wide middle, doors and windows on three sides |
| OFFICES | five closed rooms and two corridors: doors, short sight |
| OPEN PLAN | low desks, glass on every side, one meeting room |
| ATRIUM | a ring round a hole with a rail: you shoot down into the floor below, and are shot at from there |
| BROKEN FLOOR | a hole without a rail: jump or shove somebody down; a narrow way round |
| PLANT | rows of high machines and barrels: lanes and blind corners |
| VAULT | always under the roof: a strongroom with two doors and a corridor round it |
| ROOF | always the top: open sky, little cover, the landing pad |

With `SIGHTLINE_ACT=2`: 4 or 5 floors in missions 3 to 5, 5 or 6 in missions 6 to 9.

**Hostiles.** The same number as the mission has without a tower. Their jobs are floors, the same for every objective: the first pod
guards the floor under the roof, the second starts in the lobby and walks the lower floors, the third waits on the roof and comes
down on a noise (six floors: it holds a middle floor, the fourth has the roof). They hunt, search and report as before and come up and
down by stairs and ladders. Two or three pods cannot man five floors: floors 1 and 2 are often both empty until the patrol gets there.

**The climb** (tiles on foot, 16 seeds a height, `Grid.CostMap`):

| what | switch that takes it back | effect |
|---|---|---|
| a pod in the lobby, one on the roof | `SIGHTLINE_TOWERPODS=0` | alone: somebody has a target in 0.54 of the turns instead of 0.44 (121 and 127 missions) |
| on every second floor the next ladder hangs beside the last | `SIGHTLINE_TOWERLADDER=0` | 4 tiles there instead of 12, 5 to 8 on the others; to the task, five floors: 59 to 50 |
| the squad lands six rows further south, beside the house | `SIGHTLINE_TOWERSTART=0` | 5 tiles less |
| the pad nearer the middle of the roof | `SIGHTLINE_TOWEREXIT=0` | with the new ladder 18 tiles from the task, not 23. **With the old ladder it is the longer way** (22, not 18) |

The last switch also makes a freed captive measure the way to the pad on foot when it is on another floor. All four at 0: the missions
of the build before, line for line.

**Objectives.** ELIMINATE, HACK, STEAL, RESCUE, SABOTAGE (three floors, one charge each) and DECAPITATE are towers.
**DEFEND is not**: its ring and its waves need ground with several sides. The finale is not (section 7), nor are missions 1 and 2 (18x11).
A forward evac beacon can only be planted on the roof.

## 4. The picture

Three ways were built and shot at the same moments:

1. **Cutaway only.** The floor in view is drawn full, what is under it as walls and slabs, what is over it as thin frames.
   The fight reads. Who is on which other floor, and where the stairs lead, does not.
2. **Floors spread apart**, at 5 and at 8 units. The upper floors cover the one you fight on, or the building leaves the screen. Rejected.
3. **Cutaway plus a section** (built). A drawn cut through the building at the right: every floor's slab with its holes,
   stairs, ladders, the task and the exit as diamonds, soldiers as dots, shown hostiles as filled red diamonds, last-seen ones hollow.
   It turns with the camera, so left in the section is left on the board.

What came out of looking at the shots:

- **Signs on the ways.** A stair behind a wall is a small dark wedge. Every way on or off the floor in view now carries an arrow and
  a number (`up 3`, `down 1`).
- **The building stays where it is** when the floor changes: the camera rises with the floor (TOWERTEST checks it to 1.5 px).
- **Units on another floor** than the one in view wear a double arrow and `FLOOR n`, also when seen through a hole.
- **Last-seen marks** of other floors are only in the section. On the board they floated in the slabs.
- **The first frame** shows the whole building and the squad from the street. When the last soldier is inside, the camera glides once
  to the floor, unless the player has moved it. `C` frames the floor again. Both frames lie between the roster and the section.
- **The task on another floor** has a dashed mast with a small arrow up or down and no ring: the ring lay on the floor in view, where the task is not.
- During the enemy turn the view goes to the floor of the hostile that acts, if it is shown.

Everything in the section that is a hostile asks `Vision.Shows` first.

**A calm floor.** A scanned middle floor was nearly white. Parts were switched off one at a time (OFFICES, floor 1, TUNDRA; mean brightness of a
room, 0 to 1): as it was 0.51; without the move range 0.49; without bloom 0.50; without the walls' fill 0.51; without the ground's paint for height
0.39; without the translucent top that hills get 0.34; without both 0.19. So the floor was painted "high" twice, in the near-white ink of levels.
On a hill that says "higher"; here it only took the contrast from what stands on it. In a tower both are gone, and walls, door frames and
door mats are weaker, because in small rooms they stand behind one another. Exposure, bloom and act 1 are as they were.

**Tall.** Compared at the same moments:

1. *Higher storeys out of the fight* (built). The floor in view and its two neighbours are as high as the rules say. Every storey beyond them is
   drawn 2 times as high, up to 2.6 times in a house of four floors. 1, 1.6 and 2.2 were compared. `View3D.Alt` is the one place that knows; picking, walls, ladders
   and the camera ask it. Cost, CPU time a frame against the picture before: none on the ground floor, about 8% on floor 3 of six.
2. *A lit facade under the floor in view* (built): the two sides the camera sees, fading toward the street, with the corners drawn all the way down.
3. *A lower opening camera*, 32 and 26 degrees instead of 40. A little taller, but the roof goes under the top bar, and the player is left with a
   flat camera for the fight. Rejected.

## 5. Decisions and what was rejected

| decision | rejected |
|---|---|
| Authored decks, mirrored and shuffled | generated floors (not tried): each floor should have one idea, and holes, stairs and ladders of two floors have to fit each other |
| Task under the roof, exit on it | exit in the street: the way back down would double a walk that is already the weak point |
| Enter from the street | from the roof: then nothing is worth climbing for; good for a later variant |
| Arrivals from the floor below | from the street rim: five floors behind the squad they would not arrive |
| At most one floor down on foot | several: the outer edge beats every stair |
| A short ladder on every second floor | on every floor: then nothing on the way is ever crossed |
| The lobby held by a pod that was there anyway | men of the guard one floor below it: not shown to be worth it (heat 0: win 77%, 11.0 turns with them; 85%, 11.2 without), so left out |
| No alarm when the task is taken | "whoever is left heads for the roof": built, changed no number (11.2 and 11.3 turns), so taken out |
| Muffle stays 7 | 4 tiles a floor: no more fights, no fewer turns |
| The pressure clock still waits a turn a floor | a turn for every second floor: no fewer turns |
| Same number of hostiles | more for more floors: board size is not a difficulty lever |

`SettleTower` has the last word: from the start tile every tile must be reached and left with everything open, with all stairs shut
and with all ladders shut. What is in the way is cleared. On the 294 towers of the test it had nothing to clear.

## 6. Tests and numbers

`SIGHTLINE_TOWERTEST=1`, also in the sweep: 294 towers (4, 5 and 6 floors, 14 seeds, seven objectives):

- no tower without the hook; the same number of hostiles as without a tower
- every tile reached and left three ways (above); every way up present; decks differ; task and exit where section 3 says
- distance, both-ways sight, no sight through a floor between, no step of more than one floor, muffled noise
- on every floor: the pointer finds the tile the picture shows; section rows; the building does not move on screen
- the climb, 72 towers with and without it: same number of hostiles, the ground floor and the floor of the task held, nobody within
  alert range of the landing, the ladders as in section 3, a shorter way to the task, each switch takes back its own thing
- six missions saved at every turn, 24 of the saves (all with the squad upstairs) loaded into a game that had been playing something else,
  about 190 turns compared by rules hash; one save of each mission is loaded without the switch and plays on the same

It does not click or press keys. The handlers were read; the section's click is one line in `Game.cs` before the action bar's.

**Played by the bots**, missions 3 to 9 without DEFEND, fresh slots from 9000 (34 at heat 0, 38 at heat 4; the last three rows 20 and 24),
all from one build. "Before" is the same build with the four switches at 0. "Target": share of player turns in which somebody has one.
0 TIMEOUT, 0 exceptions.

| | heat 0: n | win | turns | target | heat 4: n | win | turns | target |
|---|---|---|---|---|---|---|---|---|
| big boards | 263 | 78% | 7.8 | 0.60 | 246 | 68% | 8.2 | 0.58 |
| 5 floors before | 242 | 70% | 12.6 | 0.46 | 249 | 65% | 12.5 | 0.47 |
| **5 floors** | 262 | 87% | 10.7 | 0.60 | 252 | 69% | 11.6 | 0.58 |
| 4 floors | 163 | 75% | 9.8 | 0.61 | 172 | 65% | 10.2 | 0.61 |
| 6 floors | 165 | 82% | 11.7 | 0.56 | 176 | 72% | 12.2 | 0.57 |
| `SIGHTLINE_ACT=2` | 168 | 86% | 10.7 | 0.60 | 178 | 72% | 11.1 | 0.59 |

The goals were a target in 0.52 of the turns (met), at most 11 turns at both heats (**missed at heat 4: 11.6**) and wins within 8 points of
the big boards (heat 4 met, **heat 0 is 9 over**; at this n the difference is uncertain by about 7).

Where the turns of a five-floor mission go:

| turns a mission | heat 0 before | after | heat 4 before | after |
|---|---|---|---|---|
| before anybody has the first target | 2.46 | 0.33 | 2.31 | 0.22 |
| on the task, somebody has a target | 4.32 | 4.85 | 4.47 | 5.13 |
| on the task, between two targets | 1.57 | 1.53 | 1.42 | 1.88 |
| on the task, after the last target | 0.83 | 0.55 | 1.02 | 1.10 |
| after the task (to the pad, boarding) | 3.11 | 3.26 | 2.91 | 2.87 |
| tiles to the task at the start | 53.8 | 36.9 | 52.1 | 37.1 |

What is left is the way after the task, untouched, and fights. `SIGHTLINE_AITELE=1 SIGHTLINE_AITURNS=1` prints a line for every player turn.

**The build before**, 20 slots from 2000, commit 2f88cdad:

| | heat 0: n | win | turns | heat 4: n | win | turns |
|---|---|---|---|---|---|---|
| big boards | 159 | 81% | 8.7 | 156 | 63% | 8.7 |
| 4 floors | 163 | 74% | 11.3 | 158 | 67% | 11.0 |
| 5 floors | 164 | 73% | 13.1 | 146 | 60% | 12.3 |
| 6 floors | 158 | 79% | 14.1 | 143 | 68% | 14.0 |
| `SIGHTLINE_ACT=2` | 169 | 78% | 13.0 | 164 | 65% | 12.0 |

About 20 shots a mission are fired above the ground floor, 3 to 4 of them between two floors (big boards: 1 and 1). 62 to 75% of soldier turns and
83 to 90% of hostile turns are spent upstairs. The share of player turns in which somebody has a target falls from 0.57 to 0.42-0.47.
The longest mission took 36 turns.

| wins, 4 to 6 floors pooled | heat 0 | big boards | heat 4 | big boards |
|---|---|---|---|---|
| ELIMINATE | 40/57 | 15/21 | 23/39 | 8/14 |
| HACK | 69/82 | 22/22 | 55/71 | 18/24 |
| STEAL | 68/106 | 21/32 | 41/111 | 16/37 |
| RESCUE | 120/135 | 45/50 | 114/122 | 37/50 |
| SABOTAGE | 39/51 | 13/15 | 37/52 | 12/17 |
| DECAPITATE | 29/54 | 12/19 | 21/52 | 8/14 |

The big-board columns are small samples. Campaign slots, not missions, were drawn, so missions of one run are not independent.

**Speed**, software rendering, so only the ratio counts: a frame costs 38 ms on the ground floor and 45 ms on floor 3 of six, against 37 ms on a
40x24 board. Rules and AI: 13 to 15 ms of CPU a player turn against 17. Building the board: 11 ms against 10.

## 7. Open problems, worst first

1. **Still long at heat 4**, and three turns are walked after the task, one of them boarding soldiers who come one by one. Part of that is the
   bot: it climbs strung out over several floors and creeps while anybody is awake anywhere. A freed captive moves one move a turn.
   Two floors in a row can still be empty: two or three pods, five floors.
2. **DECAPITATE stays the hard one**: 47 of 59 at heat 0, 26 of 55 at heat 4 (before, two sets of slots: 46 of 89, 45 of 98; big boards 62 of 102,
   48 of 78). No clear cause was found. It is not only the tower: from mission 6 on, heat 4 was won 10 of 48 times in towers and 4 of 18 on
   big boards. Squads who get to the target one at a time lose more often, which is how the bot climbs.
   One suspect: a pod that wakes also wakes the next pod within 6 tiles **on the map**, so through floors (78 of 78 times in one batch), against the
   rule of section 2. With the muffling there, heat 4 went from 65 of 105 to 54 of 96, and with the old climb from 39 of 87 to 44 of 92: no gain,
   longer missions, so it was left as it is. `ActivatePod` and the hack's noise in `Game.cs` are the places.
3. **Tall from the street, less so in the fight.** On floor 1 only one storey lies below, and the floors above are thin lines so that they hide nothing.
4. **The lowest corner of the building can lie under the action bar** on the upper floors. No tile of the floor in view does, as the camera frames it.
5. **Crowded badges.** Soldiers side by side behind a wall overlap each other's badges, and the flag of the task can lie over them.
6. **A fall from the roof into the street does not kill.** The rule says so; it will look wrong the first time.
7. **Nobody has played it.** Every judgement here is from screenshots and bots, which obey neither the scan layer nor the camera.
8. In act 2 a DEFEND node is still an ordinary big board.

## 8. Next steps

1. Play one by hand: `SIGHTLINE_TOWER=6 SIGHTLINE_MISSION=5 SIGHTLINE_OBJ=steal` starts it at once and leaves the saved run alone. Without
   `SIGHTLINE_OBJ` mission 5 may be a DEFEND, which is no tower. Nothing waits for it.
2. Reasons to stop on an empty floor: a switch that locks the stair behind you, a lift that skips floors and is heard, a cache off the way. Not tried in the round of 2026-12-25.
3. Bodies the floors ask for: one that **drops through holes** and climbs outside; one that **holds a stair** (a shield on the landing); one that
   **shoots up and down an atrium**; a **watcher** that ends the muffling between floors while it lives.
4. A finale on top: the boss on the roof and its ward's relays on two floors below, so that the squad splits or climbs twice.
   It needs a larger roof with real cover, waves up both ways, and a rule for falling off the roof. The finale is locked out of towers today.
5. DEFEND as "hold the stairs": one floor, two ways up, waves from below.

## 9. Two bodies for floors

Towers only. Each takes the place of a body the force already has; the number of hostiles stays the same.
Code: `src/Game.TowerBodies.cs`, `src/Ai.TowerBodies.cs`, `src/Mission.TowerBodies.cs`, `src/View3D.TowerBodies.cs`.

**PORTER, a DOORMAN** (`SIGHTLINE_DOORMAN=0` leaves him out)

- *Question:* which way do you take to the next floor?
- *Does:* he puts a live wire on ONE way between two floors, a stair or a ladder, and stands by it. Whoever of the squad passes it, up or down,
  takes 3 damage (never the last hit point), and it is loud. He wires the way nearest to where his pod last saw or heard you.
  A way he has given up he never wires again. The wire is dead while he is dead, pinned, dazed or further than 5 tiles away.
- *Seen before:* the wire hangs on the way itself, from below and from above, with its price on the sign; in the section the way is red.
  He can only change it in his own turn, so a wire you see holds for your whole turn.
- *Replies:* the other way (longer); one soldier pays, and shoots him from behind, and the rest walk free; pin or daze him; let him hear you
  at one way and send the others up the other.
- *Why act 1 does not ask it:* there a held lane can be walked round in a few steps. Only between floors are there two or three ways and no more.

**TALON, a ROPER** (`SIGHTLINE_ROPER=0` leaves him out)

- *Question:* where in the room do you end your turn, and who is alone up there?
- *Does:* he climbs outside. One turn he hangs a rope outside a window or an open edge of your floor; the next he comes in there, and
  takes hold of a soldier who stands within 1 tile of it: both go down the rope to the floor below, 2 damage (never the last hit point).
  Nobody there: he is in the room, with his gun.
- *Seen before:* the rope hangs outside the window for a whole turn of yours, the tiles in his reach are marked, the section has the rope.
- *Replies:* step out of his reach; or stay and watch the window: he comes in over that tile, and overwatch fires first; or shoot him on his perch.
- *Why act 1 does not ask it:* nobody there comes in where there is no door, and nobody takes a soldier away from the squad.

**Considered and left out:** a gun over an atrium (only 7 of 10 towers with five floors have a hole, and it is a sniper with a different view);
a watcher who carries noise through floors (you would have to be told about a hostile nobody has seen, and the only reply is "kill it first");
one who cuts through the ceiling (the SIEGE's marked ground again).
