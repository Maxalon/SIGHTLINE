# THE TOWER: act 2's place

A mission inside a building of four to six floors (the ground and the roof count), three in the first two missions (section 12). Act 2 is a campaign
of them (how a player gets there: `docs/ACTS.md` §4); `SIGHTLINE_ACT=2` forces it for headless runs; `SIGHTLINE_TOWER=n` forces the number of floors (3 to 6). Without either nothing here runs.
Code: `src/Mission.Tower.cs` (the building), `src/Storeys.cs` (the grid of floors), `src/View3D.Tower.cs` (the picture),
`src/Game.LastLook.cs` (the last ones), `src/Game.TowerSelfTest.cs`, `src/Game.OpeningSelfTest.cs`. Numbers: commit b144de4b (the climb, 2026-12-25 round), unless a table says otherwise.

**Verdict.** Six floors read, and they play to the end: 0 stuck missions in 640 act 2 campaigns (section 13; until 2026-12-25 this line said so and
it was wrong, 50 of 640 ended stuck). With five floors a mission takes 11 to 12 turns
(before: 12.5; big boards: 8), and somebody has a target in 0.58 to 0.60 of the turns, as often as on a big board (before: 0.46).

## 1. The rules, as the player is told them

- What you came for is on the floor under the roof. The way out, where there is one, is on the roof.
- Every floor has at least two ways up. The **stair** runs inside, along the north wall, behind a door: nobody sees you on it.
  The **ladder** hangs on the south front, from balcony to balcony: quick to find and in plain view.
  On floor 1, and on floor 3 of six, the next ladder hangs beside the one you came up: a few steps in and out again. On the
  other floors it is further along the front.
  Under a hole in the floor above there is a third, short way: a ladder through the middle of the fight.
- The ground floor is not empty: a pod walks it. Another holds the floor under the roof.
- In a STEAL and a HACK, missions 4 to 9, somebody mostly waits at the pad on the roof as well; the briefing says when (section 22).
- Down: the same ways, or over any open edge, **one floor at a time**.
- A floor stops sight and shots. Only through a hole, or past the outside of the building, do floors see each other,
  and then from the edge.
- A noise carries far along a floor and hardly through one.
- **The last ones come looking**, where the task is to kill (ELIMINATE, DECAPITATE): with half of them dead and nobody in sight for 4 turns, those
  left walk the building floor by floor, and the section marks the floors where somebody is HEARD. Never the tile (section 13).
  **From four floors up they do not wait that long:** as soon as the squad is known and a turn begins with nobody in sight, everybody who is not
  fighting comes down, as far as floor 1. Whoever guards the target stays (section 16).
  **The very last one does not run or hide:** it comes, whatever its class (section 20).
- A fall of more than one floor kills, them and you. Such an edge is striped: the gaps in the finale's parapet (section 11), and in some towers
  the BROKEN FLOOR, where the wall is gone or its hole lies over another. A fall of one floor costs what it did.
- Reinforcements come up behind you, from the floor below your lowest soldier. After a freed captive every second one lands on the
  pad's floor instead, off the pad and out of sight. The label names the floors, not the tiles.
- The SECTION on the right shows all floors and who is on them. A click on a row, PageUp / PageDown or Shift + wheel looks there.

They are told by the briefing line `THE TOWER`, the field tip TOWER, the codex page THE TOWER and the pointer's line
(`STAIR TO FLOOR 3  [PAGE UP] TO LOOK`, with `LIVE WIRE -3` where one is known). In a tower that line also says `BOTH ACTIONS` over a tile that
takes the second action too, and `TOO FAR THIS TURN` or `TOO FAR FOR ONE ACTION` over one that is out of reach.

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
| thrown things | frag, smoke, flash and barricade, both sides: over anything on the same floor; to another floor only where one tile sees the other (`Grid.ThrowOpen`; `SIGHTLINE_THROWLINE=0`: through the floor, as before). A BOMBARD's shells are announced a turn ahead and come down anywhere | a frag went through a closed floor, and nothing on the board said so. Bots with it off play the old campaigns line for line; with it on they win as often (120 campaigns, act 2, heat 0: 18.3% and 19.2%) |
| on foot | a step down is one floor at most (`Heights.Max`) | without this the outer edge was a lift from the roof to the street |
| shoved or thrown over | the old fall rule: 1 damage a level, never the last hit point | one floor is a way down, two or more are not: more than one floor kills whoever it is, in every tower, both sides (`Game.Deadly`; `SIGHTLINE_TOWERFALL=0`: in the finale only). See below |
| noise, contact reports | distance plus 7 tiles for every floor between (`Atlas.Muffle`), towers only | in a 16x11 house every pod was in earshot of every shot |
| the pressure clock | starts one turn later for every floor to climb, towers only | it taxes sitting still, and climbing is not that |
| gun battery | its spotter cannot direct shells through a floor, towers only | |

**Where a fall kills outside the finale.** Only at the deck BROKEN FLOOR: its east wall is open to the street, 4 or 6 levels down, or its hole lies over an ATRIUM's.
45 of 180 towers looked at had one, none of them with four floors. Balconies, ladder heads and the parapet of an ordinary roof never drop more than one floor. A wall that is blown out or sapped can
make a new edge, and it is striped from then on. Nothing stands where somebody would land: cover there stopped the shove in 12 of 216 edges, so it is cleared.

- *Said beforehand:* the stripes on the board, `LEDGE: A SHOVE OVER IT KILLS` under the pointer, the LEDGE tag on whoever stands at one, `THE FALL KILLS` at the aim of the shove, a briefing line where the tower has one, the codex.
- *Hostiles* keep off such an edge and prefer to stand where they can shove a soldier over it.
- *A target (HVT)* falls like anybody, and that wins. *Captives and VIPs* are never shoved, by anybody. Whoever is carried goes over with the carrier. KEEP UP saves nobody from it.

**What it does to the numbers: nothing, because the bots never do it.** Missions 3 to 9 of an act 2 campaign, each saved mission played twice with and without the rule (bot `search`, saves from slot 5000 up): heat 0 95.2% without
and 95.2% with it (n = 1924 each, difference +0.05, 95% interval -0.1 to +0.3), heat 4 88.8% and 88.6% (n = 2186, -0.2, -0.5 to 0). In the campaigns those saves come from (about 2,050 such missions, some 1,000 uses of GRAPPLE) nobody on either side
went over a deadly edge. The rule is tested, its weight in a fight is not known.

## 3. The building

Board 28x20, footprint 16x11 plus a row of balconies: about 175 tiles a floor. A house has 60. Each floor is one authored
**deck**; every second one is mirrored, so the stair up is always on the far side from where you arrive.

| deck | how it plays |
|---|---|
| LOBBY | a ground floor, the finale's always: wide middle, doors and windows on three sides. Six others since section 20 |
| OFFICES | five closed rooms and two corridors: doors, short sight |
| OPEN PLAN | low desks, glass on every side, one meeting room |
| ATRIUM | a ring round a hole with a rail: you shoot down into the floor below, and are shot at from there |
| BROKEN FLOOR | a hole without a rail: jump or shove somebody down; a narrow way round |
| PLANT | rows of high machines and barrels: lanes and blind corners |
| VAULT | under the roof: a strongroom with two doors and a corridor round it. One of four since section 21 |
| ROOF | always the top: open sky, little cover, the landing pad |

In act 2: 4 or 5 floors in missions 3 to 5, 5 or 6 in missions 6 to 9.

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

**Objectives.** ELIMINATE, HACK, STEAL, RESCUE and DECAPITATE are towers. SABOTAGE (three floors, one charge each) was one: campaigns begun before 2026-12-30 still have it, new ones do not (section 16).
**DEFEND is not**: its ring and its waves need ground with several sides. Missions 1 and 2 have a building of three floors (section 12). The finale has its own building (section 11).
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
- **Units on another floor** than the one in view wear a double arrow and `FLOOR n`, also when seen through a hole, and are drawn a third smaller,
  except the selected soldier. A body on another floor has the floor in its DOWN pill.
- **Where the soldier can go is drawn on unscanned floors too** (`View3D.OnPlan`), towers only. The path always was; the outline was not, so a floor nobody
  had been on looked closed. It knows no more than the move range does, and that knows nothing of hidden hostiles.
- **Who is selected next** decides which floor is shown. After a soldier's last action it is somebody on the same floor if there is one, and a new turn starts
  with the soldier who had the last order (`Game.NextToOrder`), not with the first of the roster three floors away.
- **Last-seen marks** of other floors are only in the section. On the board they floated in the slabs.
- **The first frame** shows the whole building and the squad from the street. When the last soldier is inside, the camera glides once
  to the floor, unless the player has moved it. `C` frames the floor again. Both frames lie between the roster and the section.
- **The task on another floor** has a dashed mast with a small arrow up or down and no ring: the ring lay on the floor in view, where the task is not. A caged captive has one too. A click on it is an order to that place;
  only where the soldier in hand can go to the ground behind it does the ground take the click, and the flag is seen through (`SIGHTLINE_GHOSTCLICK=0`, ARRIVALTEST). A flag on the floor in view takes no click.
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
| Arrivals from the floor below, and after a captive half of them at the pad | from the street rim: five floors behind the squad they would not arrive; all of them at the pad: too much (section 10) |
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

- the finale on the roof, 30 boards and four whole fights: section 11
- the deadly edges of ordinary towers, 72 boards (`src/Game.FallSelfTest.cs`): every one is marked, said and priced; it kills a soldier, whoever is carried, a hostile and the target; a wall blown out makes one;
  one floor kills nobody; without the switch nothing of it
- no tower without the hook; the same number of hostiles as without a tower
- every tile reached and left three ways (above); every way up present; decks differ; task and exit where section 3 says
- distance, both-ways sight, no sight through a floor between, no step of more than one floor, muffled noise
- on every floor: the pointer finds the tile the picture shows; section rows; the building does not move on screen
- the climb, 72 towers with and without it: same number of hostiles, the ground floor and the floor of the task held, nobody within
  alert range of the landing, the ladders as in section 3, a shorter way to the task, each switch takes back its own thing
- the PORTER, 168 towers with and without him: the same bodies but one, none outside a tower, never the target; what the wire costs and whom, that it burns
  out, when it is dead; the move range round it and through it; an unseen one stops the walk and is not given away; never back to a way he gave up
- the opening (section 12) and the last ones (section 13), each with its switch
- the ground floors and the last one (section 20)
- six missions saved at every turn, 24 of the saves (nearly all with the squad upstairs) loaded into a game that had been playing something else,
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
   Two floors in a row can still be empty: two or three pods, five floors. In ELIMINATE and DECAPITATE the pods now come to meet the squad;
   the climb of a STEAL or SABOTAGE is as it was (section 16).
2. **DECAPITATE looked like the hard one and was not.** The simple bots ran at the target through everybody else. They now fight first (2026-12-26,
   `SIGHTLINE_BOTFIGHT=0` for the old way): at heat 4 greedy wins 85% instead of 67% and sloppy 81% instead of 62%; `search` always did, 93%.
   The figures for this task in section 10 are the old bot's.
3. **Tall from the street, less so in the fight.** On floor 1 only one storey lies below, and the floors above are thin lines so that they hide nothing.
4. **The lowest corner of the building can lie under the action bar** on the upper floors. No tile of the floor in view does, as the camera frames it.
5. **Crowded badges, mostly solved** (section 15): markers side by side step apart. Four on four tiles can still touch, and the cover shields lie over the selected one.
6. **The deadly edges are hardly used by the bots** (section 14), in the finale never. Whether they matter to a player is not known.
7. **The choice the PORTER asks for is small** (section 9). That he made a tower easier is settled (section 10).
8. **Few have played it.** Three missions to their end and one more in part (section 15) and one finale (section 14), with real clicks, by somebody who knew the rules. No newcomer yet.
9. In act 2 a DEFEND node is still an ordinary big board, and at mission 2 act 1's 18x11 one.

## 8. Next steps

1. Let somebody play it who has not read this: `SIGHTLINE_TOWER=6 SIGHTLINE_MISSION=5 SIGHTLINE_OBJ=steal` starts it at once and leaves the saved run alone. Without
   `SIGHTLINE_OBJ` mission 5 may be a DEFEND, which is no tower. Nothing waits for it.
2. Reasons to stop on an empty floor, for STEAL and SABOTAGE above all: a switch that locks the stair behind you, a lift that skips floors and is heard, a cache off the way.
   A thing that calls the guards was tried and dropped (section 17). The switch, the lift and a second way up past the guard are not tried.
   Section 16 tried where the pods stand and walk, and how many floors there are.
3. Bodies the floors ask for: one is in, one was dropped (section 9).
4. The finale on the roof is built and tuned (sections 11 and 12). Next there: a player who has not read it.
5. DEFEND as "hold the stairs": one floor, two ways up, waves from below.

## 9. A body for floors

Towers only. He takes the place of a body the force already has on the floor under the roof; the number of hostiles stays the same.
Code: `src/Game.TowerBodies.cs`, `src/Ai.TowerBodies.cs`, `src/Mission.TowerBodies.cs`, `src/View3D.TowerBodies.cs`, the bots in `src/Game.BotTower.cs`.
About three towers in four have one: where that floor holds nobody plain enough to replace, it stays as it was.

**PORTER, a DOORMAN** (`SIGHTLINE_DOORMAN=0` leaves him out)

- *Question:* which way do you take to the next floor, and who goes first?
- *Does:* he keeps a live wire on ONE way between two floors. The first soldier who passes, up or down, takes 3 damage (never the last hit
  point), it is loud, and the wire is burnt out: whoever follows walks free. With nobody in his sights he watches the other way. He moves the
  wire to where his pod last saw or heard you, never back to a way he gave up. It is dead while he is dead, pinned, dazed or more than 5 tiles off.
- *Seen before:* barbs across the way and a sign, `LIVE -3`, from below and from above; in the section the way is red with a cross; a walk through
  it is drawn red and says so. He only changes it in his own turn. The move range goes round a wire you know of wherever it can. One you have not
  seen stops the walk in front of it, and nothing on the picture gives it away before.
- *Replies:* the other way (longer, and he may be watching it); one pays and the rest walk free; pin, daze or kill him.
- *Why act 1 does not ask it:* there a held lane can be walked round in a few steps. Only between floors are there two or three ways and no more.

**Numbers** (five floors, missions 3 to 9 without DEFEND, 110 slots a cell from 62000, 95% intervals). The bots all pay the true price.

| | n | wins | turns | DECAPITATE |
|---|---|---|---|---|
| heat 0, without him | 880 | 82.4% ±2.5 | 11.18 | 95 of 150 |
| heat 0, with him | 906 | 87.0% ±2.2 | 11.25 | 103 of 146 |
| heat 4, without him | 836 | 72.0% ±3.0 | 11.56 | 66 of 150 |
| heat 4, with him | 879 | 77.1% ±2.8 | 11.34 | 85 of 158 |

| reply, with him | heat 0 | heat 4 |
|---|---|---|
| ignores the wire | 86.4% (912) | 74.9% (865) |
| always round it | 87.4% (912) | 78.0% (898) |
| round or through, by a hash of the mission | 89.3% (908) | 77.3% (887) |
| weighs it (the default) | 87.0% (906) | 77.1% (879) |

In a tower that has him the wire hits 0.6 times (in half of them at least once), moves 0.7 to 0.8 times, and he watches the other way in one of five.

**He made a tower easier, not harder:** +4.6 ±3.3 points at heat 0, +5.1 ±4.1 at heat 4. He spent on the wire the turns the others spend shooting.
Since section 10 he shoots first; the table above is from before that.

*Is there a choice?* The reply dealt by a hash, laid side by side. First form (every soldier pays, no watch on the other way): going round won
5.0 ±2.9 points more often (1705 and 1701 missions), so it was always right. Reworked once, to the rules above, on fresh slots (2535 and 2594):
wins +0.2 ±2.3, going round keeps 1.3 ±0.8 hit points more, walking through saves 0.31 ±0.24 turns. A real choice, and a small one.

**Dropped: HOOK, a ROPER.** He hung a rope outside a window near a soldier, came in there the turn after, and took somebody within 2 tiles down to the
next floor. After one rework (a hit shakes him off; the one he takes lands dazed under his gun) the reply was dealt by a hash, 2565 times: hit points
dealt less lost over two turns, against ignoring the rope: stepping back -0.7 ±1.9, watching the window -0.05 ±1.9. Nothing the player did about him mattered.
The code is in the history before "ROPER dropped".

**Considered and left out:** a gun over an atrium (only 7 of 10 towers with five floors have a hole, and it is a sniper with a different view);
a watcher who carries noise through floors (you would have to be told about a hostile nobody has seen, and the only reply is "kill it first");
one who cuts through the ceiling (the SIEGE's marked ground again).

## 10. As hard as a big board

**Result.** Five floors are now won as often as the big boards. DECAPITATE is not within 10 points of the average, and that bar cannot be met honestly
in the tower: the big boards miss it too, and the bot is the reason. Two changes, no more bodies, no bonuses, the clock untouched.

All numbers: missions 3 to 9 without DEFEND, 300 slots a cell (greedy and sloppy bot), both boards on the same tree and slots, wins weighted to
the same mix of mission and objective, 95% intervals over whole slots. Confirmed once, on slots 90000 to 90299 that nothing was chosen on:

| | n | wins | against the big boards | turns | turns with a target | DECAPITATE |
|---|---|---|---|---|---|---|
| heat 0, big boards | 2215 | 79.5% | | 8.2 | 0.576 | 65% of 373 |
| heat 0, tower before | 2276 | 83.3% | | 11.3 | 0.562 | 65% of 386 |
| heat 0, **tower now** | 2204 | 79.1% | **-0.7 ±2.5** | 11.5 | 0.558 | 61% of 375 |
| heat 4, big boards | 1925 | 64.3% | | 8.4 | 0.562 | 48% of 305 |
| heat 4, tower before | 2056 | 72.5% | | 11.5 | 0.581 | 51% of 350 |
| heat 4, **tower now** | 1925 | 65.5% | **+1.2 ±2.9** | 11.7 | 0.568 | 42% of 328 |

| bar | heat 0 | heat 4 |
|---|---|---|
| wins within 3 points of the big boards | met | met by the estimate; the interval reaches 4.1 |
| turns up by 0.5 at most | met, +0.22 ±0.14 | met, +0.23 ±0.18 |
| turns with a target not down | -0.002 ±0.008 | **missed by a little**, -0.012 ±0.009 |
| DECAPITATE at most 10 points under the average | **missed, 18** | **missed, 23** |

Four floors: 76.1% of 735 and 65.6% of 582, 10.1 turns. Six: 78.1% of 741 and 66.3% of 600, 12 turns (100 slots from 95000, no big boards alongside).

**Why a tower was easier** (before the changes, slots 70000 to 70299)

| a mission | big, heat 0 | tower | big, heat 4 | tower |
|---|---|---|---|---|
| hostile shots | 11.6 | 11.6 | 15.4 | 14.3 |
| hostile shots a turn | 1.61 | 1.13 | 2.11 | 1.37 |
| hit points lost to hostiles in their turn | 23.7 | 22.6 | 28.7 | 26.8 |
| hostiles who ever fight, of the force | 73% | 71% | 78% | 74% |
| turns under fire from one pod only | 55% | 69% | 48% | 65% |
| what awake hostiles do: shoot | 58% | 36% | 60% | 36% |
| ... while their pod sees nobody | 17% | 36% | 13% | 33% |
| soldiers who go down alone on their floor | 16% | 49% | 18% | 53% |

As many hostiles fight as on a big board and they shoot about as often, but over three more turns and one pod at a time. That thinning is spread over all
objectives. Two things are not:

- **RESCUE** was more than half of the gap at heat 4 (90% won against 67%). As many come after the captive (5.7), but on a big board they land on the side of
  the way out and in a tower they came up from below, behind a squad that walks away from them to the roof.
- **The PORTER** shot in 26% of his acts, the others in 38%: he saw to his wire first even with somebody in his sights.

**What was changed**

| | restore | effect |
|---|---|---|
| The PORTER's gun comes before his wire while his pod sees somebody; if he cannot shoot from beside it he leaves it. He now shoots in 40% of his acts, like the others | `SIGHTLINE_PORTERSHOT=0` | wins -3.2 ±1.4 at heat 0, -5.1 ±1.6 at heat 4 (n 4100 to 4600 a cell, two sets of slots) |
| Who comes after a freed captive comes from both sides in turn: one from below, the next on the pad's floor. The number stays | `SIGHTLINE_TOWERPURSUIT=0` | with the PORTER's change: RESCUE 87% at heat 0 and 71% at heat 4, big boards 89% and 66% |

With both at 0 the missions are the old ones line for line (4143 missions).

**Tried and dropped** (heat 0 / heat 4; every line against the same baseline cell, so a lucky baseline would flatter them all. The code is in cd3faa2d)

| | wins | why not |
|---|---|---|
| a pod that sees nobody holds its floor and watches the ways up | -3.8 ±1.9 / -4.0 ±2.0 | almost all of it in DECAPITATE (-11, -14), where a tower is too hard already; half a turn longer; fewer turns with a target |
| ... and the pod on the roof joins the guard | the same | it hardly ever applies |
| a waking pod wakes the next by ear, not through floors | -2.7 ±1.8 / -1.5 ±2.1 | again only in DECAPITATE (-9, -10) |
| no waves of the pressure clock in a tower | DECAPITATE +2.5 ±3.2 / +1.3 ±3.4 | the waves do not cause its losses |
| all pursuers at the pad | -4.0 ±1.7 / -10.5 ±1.7 | the average would have fitted, but RESCUE fell to 80% and 56%, under the big boards |
| every second wave at the pad | -0.1 ±1.5 / -5.1 ±1.8 | at heat 4 they come in pairs and only a third landed there; now it goes by the head |

**DECAPITATE.** What the squad dies of is the ground floor: 53% of those who go down go down there (23% in the other objectives), from the third turn on, to
the patrol and to guards who were woken with it. The wake-up through floors is real (0.81 of 0.82 links a mission), but muffling it does not help, and neither
does taking the waves away. The bot does it: `SmartDecapitate` walks every soldier at the target and lets everybody else shoot. With the old instrument dial
`SIGHTLINE_HVTPOLICY=0`, under which it fights whoever shoots at it first, on the final setting:

| DECAPITATE | heat 0 | under the average | heat 4 | under the average |
|---|---|---|---|---|
| tower, the bot as it is | 61% of 375 | 18 | 42% of 328 | 23 |
| tower, fights first | 77% of 356 | **5** | 63% of 311 | **6** |
| big boards, as it is (slots 70000) | 62% of 398 | 16 | 50% of 382 | 15 |
| big boards, fights first (slots 70000) | 72% of 363 | 8 | 58% of 349 | 7 |

So a squad that clears its way is inside the bar and one that runs at the target is not, a fair thing for the mission to ask. The default of the bot was
left alone: it is the instrument every other number was made with. Weakening the tower to suit it would probably make the mission too easy for a player.

**Not known.** Whether a person finds it as hard as a bot does: the bots see through the scan layer and use neither camera nor section. STEAL has one pursuer, who
still comes from below. The telemetry is the `FTELE` line of `SIGHTLINE_AITELE=1` (`src/Game.FightTelemetry.cs`).

## 11. The finale on the roof

Mission 10 of a tower campaign. `SIGHTLINE_ROOFFINALE=0` takes it back: the finale then plays on act 1's board, as before.
The boss, the ward, its two returns, the burning relay and the lift are act 1's rules (`src/Game.Finale.cs`, `src/Game.Relight.cs`).
What is new is where things are. Code: `src/Mission.Roof.cs`, `src/Game.Roof.cs`, `src/View3D.Roof.cs`.

**The place.** Five floors. The squad starts on floor 1: the street and the lobby are behind it. A relay stands on floor 2 and one on floor 3,
the boss on the roof over them. The roof is larger than the house (20x13 and not 16x11, so it hangs over the street on three sides), with plant
blocks, a raised pad and a skylight over floor 3. Three ways lead up to it: the stair, the ladder, and the ladder under the skylight.

**What it asks, turn by turn**

The lower relay stands inside the balcony door of the ladder that leads up from its floor.

| turns | the squad | what the player sees |
|---|---|---|
| 1 to 4 | cuts both relays on the way up, together or in two groups. Which one is cut FIRST is the first one to burn again | both relays in the section, floor by floor; the briefing says what the order means |
| the next | one round between the last cut and the ward falling: choose who goes up and who stays | WARD FAILING, and `BURNS NEXT` on the relay of the first cut |
| stage 2 | fights the boss on the roof under the lift's count. What was held back of the force comes up behind, by the stair AND by the ladder | the count, the pad where the lift comes down, a banner for the ones from below |
| at 2/3 and 1/3 of its health | the ward is back, a relay one or two floors down burns. The round after it can first be cut is free, then rounds count double | the relay's name with its floor, a burning mark in the section |
| the end | the last third has no ward left: kill it, or put it over the edge | |

**Two plans that can win.** *Split*: one soldier stays at each relay that will burn. A return of the ward then costs next to nothing, but the
roof is taken with two guns fewer, and whoever waits below meets the ones who come up. *Together*: everybody goes up, and when a relay burns the
nearest goes down for it, through the skylight or over the balcony, and climbs again. More guns, more rounds lost. Which is better depends on who is hurt, who
is fast, and on which relay was cut first.

**Why it is not act 1's finale with stairs.** There the relays lie beside the boss's place and somebody at one still has a shot. Here a floor lies between:
whoever is at a relay is out of the fight. The ground of the fight has edges, and the way back is contested.

**Falling off the roof.** The parapet has gaps, marked with stripes. A shove through one is a fall of four floors and kills, whoever it is: a soldier is dead,
not down. The boss is no exception, but no blow passes a mark: while the ward can still come back it catches the boss at the edge, and that is one mark. In the
last third nothing catches it. Nobody can walk over by mistake. The hover text and the aim of the shove say it before.
The boss stays on the roof, keeps off the gaps, and may use them against the squad. A fall of one floor costs what it did.

**How it ends.** The boss dead: won. The lift there first: act 1's rule, one more try, then the run is over. Stage 1 has no clock.

**The second try** (`Run.FinaleGuard`; `SIGHTLINE_ROOFSECOND=0`: the whole force again). What is left of the boss's guard has fallen back to the roof, two of them at most, fewer if the first try left fewer alive.
Nobody holds the relays, nobody comes from below, the boss is whole. The banner says it when the try begins, the briefing also after a reload. Why: section 14.

**The ward does not stop the boss's gun** (act 1's warded boss sits still). Who goes up before both relays are cut is shot at by somebody who cannot be hurt. The briefing, the banner and the objective say so.

**Same number of hostiles as act 1's finale.** The boss and two of its retinue are on the roof. Of the rest both relays get a guard before anybody is held back: a force of six (heat 0) has one in
reserve, a larger one two. No more than two ever stand at the relays, whatever the heat; the others are held back; they come two at a time, three rounds apart (section 19). The reserve is called the round the ward falls and is in the building a round later: from floor 1, or from under the
lowest soldier if that is lower, one half by the stair and one by the ladder. The pressure clock sends nobody.

**The levers against act 1:** the lift takes two rounds longer (`SIGHTLINE_ROOFLIFT`), a burning relay counts double a round later (`SIGHTLINE_ROOFGRACE`). Both
pay for the way between a relay and the roof. And a relay that is cut shocks the hostiles on its floor and on the roof (`SIGHTLINE_ROOFSHOCK`, section 19).

**The numbers** and what was tried: section 14.

Before section 14: with four floors *plan* won 67 of 71 at heat 0 and *random* 44 of 54 at heat 4, with six 64 of 71 and 38 of 54; a tower of three is built with four. No timeout and no exception in 2,196 fights.
A frame on the roof costs no more than on floor 3 of an ordinary tower (85.7 and 83.9 s of CPU for 800 frames, against 102.2 and 89.4; two runs each, before the last fix of the boss's movement).

**What is tested** (`SIGHTLINE_TOWERTEST`): who gets a roof; both relays, their guards, the start and the boss where they belong; the shorter way from the lower relay; the warded boss does not sit out; each switch takes back its own thing; nobody shut in; the second try after an escape and after a wipe with none, all but one and all of the guard killed, again after a reload, and from a save without the field; six gaps that go all the way down; the force plus the reserve equals act 1's; a shove
over the edge kills a soldier and a hostile, the ward holds or catches the boss, and without it the boss dies; the skylight kills nobody; the reserve comes unseen, once, from below; the boss stays up;
and four fights saved at every turn and loaded at the first six and the last, some with a relay burning or the reserve on its way, each once without the switches, and played on to the same state at every turn.

## 12. The opening: three floors

Missions 1 and 2 of act 2 were act 1's 18x11 boards, so the act that goes up began on flat ground. Now both are in a building of three
floors: lobby, one floor, roof (`Storeys.Opening`, `Mission.Tower.cs`). The street, the footprint and the ways up are those of the big towers.

- The middle floor is a vault round the task, or, where the task is to kill, an open floor with a hole: the first climb can be through the fight.
- Bodies are act 1's for missions 1 and 2. No bonus, no extra hostile. The PORTER may replace one.
- After a freed captive nobody comes from below in these two missions, as in act 1. With the waves a RESCUE at mission 2 fell to 75 / 68% (heat 0 / 4); without them 96 / 96.
- DEFEND has no tower and stays act 1's board.
- `SIGHTLINE_ACT2OPENING=0` brings the 18x11 boards back.

Mission 1 takes the bot 5 turns (act 1: 3.4). Win rates of missions 1, 2 and 3, bot *search*, 320 campaigns a cell (slots 110000 and 120000):

| | heat 0 | heat 4 |
|---|---|---|
| act 1 | 97 / 90 / 95 | 98 / 90 / 86 |
| act 2, opening on 18x11 | 98 / 90 / 94 | 98 / 90 / 86 |
| act 2, opening in the building | 100 / 89 / 93 | 100 / 88 / 86 |

Mission 3 is level with act 1, but not because of the opening: the stuck missions were what pulled it down (87 / 79 before section 13).
A bot learns nothing from mission 1, so these numbers cannot show whether a person does.

## 13. The last ones come looking

**What was wrong.** In 50 of 640 act 2 campaigns the bot hit the cap of 51 turns a mission or 150 a run. Those of the first 320 that were
replayed show nearly always the same: a pod that never saw anybody, or lost them and went home, stands at its post on floor 3 or 4,
and the bot circles street, ground floor and floor 1, because it went for the nearest place it had not seen lately. In act 1 the autopilot wakes such a pod
after ten idle turns (`AutoStallCheck`), in a tower that did not reach. **A person never had even that**: no rule for the last hostiles existed in the player's game, in either act.

A person would not have been stuck, since the stairs are there and the floors can be counted, but bored: in 19% of the kill missions there were 8 or more turns in a row
with half of them dead and nobody in sight, 15 at most.

**The rule** (`Game.LastLook.cs`), in towers, ELIMINATE and DECAPITATE, not in the finale:

- Half of the force dead and nobody in sight for 4 turns: those left walk the building, their own floor, down to the ground, up to the roof, and again.
  They walk as a patrol does. They do not know where the squad is, and they fight, search and lose you by the ordinary rules.
- The target of a DECAPITATE and its pod hold their floor. A turret cannot walk. Those are only heard.
- While they only come down to floor 1 the banner says THEY SEARCH THE UPPER FLOORS (it said THEY COME LOOKING FOR YOU, and a squad on the ground floor waited for nobody).
- Then it says THE LAST ONES COME LOOKING, or YOU HEAR THE LAST ONES when nobody can walk, and names the floors; also that they do not know where you are, or that not all of them come: do not only wait. The section marks them HEARD. No tile is given away.
- Nothing ends the mission and nobody is removed. `SIGHTLINE_LASTLOOK=0` switches it off. `SIGHTLINE_LASTPOD=1` starts a mission with only one pod left, to try it by hand.

It speaks up in just over half of those missions. Waits of 8 turns fell from 19% to 2 to 4%, and a kill mission at heat 0 from 11.1 to 9.9 turns, at heat 4 from 12.7 to 11.2.

**The bot** (`BotClimb`, `SIGHTLINE_BOTCLIMB=0`) now looks at floors in order and goes to a heard one first. Carrying a body it waits at the foot of a ladder when
its last action is not enough to climb; before, it wandered off, for 36 turns in one RESCUE.

**Whole campaigns**, bot *search*, slots 110000 and 120000, 160 each, n = 320 a cell:

| | heat 0: won | reach mission 10 | finale held | stuck | heat 4: won | reach mission 10 | finale held | stuck |
|---|---|---|---|---|---|---|---|---|
| act 1 | 81.9 ±2.2 | 86 | 95 | 1 | 64.7 ±2.7 | 71 | 92 | 1 |
| act 2 before | 74.4 ±2.4 | 76 | 98 | 23 | 44.7 ±2.8 | 61 | 74 | 27 |
| + this section | 82.5 ±2.1 | 85 | 97 | 1 | 56.2 ±2.8 | 72 | 78 | 1 |
| + section 12 | 78.1 ±2.3 | 84 | 93 | 0 | 53.1 ±2.8 | 70 | 76 | 0 |

At heat 4 this section is worth +11.6 ±2.6 points (same slots), the opening -3.1 ±3.4, which is noise. What is left, -11.6 ±3.5, is the finale: as many campaigns
reach mission 10 as in act 1, and fewer hold it. The one stuck mission in rows 1 and 3 is the same one on both heats: act 1's mission 2, DECAPITATE on the 18x11 board, slot 120118.

**Nobody is walked past for ever** (`Game.LookAround`, `SIGHTLINE_LOOKAROUND=0`, 2026-12-26). A place was looked at from its middle only, always the same middle, so a squad that stood still in the street or in the corner of a room could be
missed for ever: 15 of 1448 squads that stay where they landed (40 turns), 35 of 1267 that stand anywhere else (100 turns). Now, at the street door, they also go to where the squad came in, and from their second round on to as many places as it
takes to see every tile of every floor. That is worked out from the board; where the squad is does not enter. One of a pod in a place is enough, and they go round a turret that stands in the way to a stair.

*Since section 16 the rule above is that of the three-floor buildings of missions 1 and 2, and from four floors up of the way into the lobby.*

## 14. Why the finale was won, and what was changed

`SIGHTLINE_AITELE=1` with `SIGHTLINE_REPLAY` prints a line `RTELE` for every finale (`src/Game.FinaleTelemetry.cs`): shots, damage and hostiles awake by stage and by who, ward, relays, edge, reserve.
One mission 10 replayed from the same saves in both places, five floors, bot `search`, two replays a save. ± is a 95% interval over saves. The saves have to come from an act 2 campaign of the tree that is measured.

**The diagnosis** (commit 3133c6fe, slots 100 and up; act 1 / *split* / *together*)

| | heat 0 | heat 4 |
|---|---|---|
| won | 85.9 / 91.6 / 86.3 | 75.8 / 79.2 / 67.8 |
| lost to the lift | 14 / 8 / 13 | 22 / 17 / 28 |
| lost, squad dead | 0.4 / 0.8 / 0.4 | 1.9 / 3.4 / 4.2 |
| hostile shots a turn, stage 2 | 0.64 / 1.32 / 1.41 | 0.92 / 1.65 / 1.76 |
| hit points lost in stage 2 | 2.7 / 9.7 / 10.8 | 4.2 / 12.6 / 13.9 |
| turns warded beyond the first of each return | - / 0.55 / 1.11 | - / 0.63 / 1.20 |

- **It is a race, not a fight.** At least five times as many finales are lost to the lift as to the guns, though the roof shoots twice as much as act 1.
- *Together* lost because of the way: the lower relay lay 26 tiles from the roof, two turns, the upper one 10.
- A squad that comes to stage 2 with four soldiers wins a fifth to a half, one with six nine times in ten.
- The warded boss did nothing: no shot in 2,630 finales. *Charge* cost 2.5 turns and some hit points in a stage without a clock.
- At heat 0 one guard held two relays.
- *Random* deals the other ways anew for each relay. Mixing them costs nothing, so it wins what they win on average.
- Nobody, on either side, went over the edge.

**One lever at a time**, against the row before it, same saves, n = 262 (heat 0) and 264 (heat 4) a cell

| lever | heat 0 | heat 4 | kept |
|---|---|---|---|
| A: the warded boss shoots (`SIGHTLINE_ROOFWARD=0`) | *charge* -11.5 ±5.2, *split* +2.3, *together* -1.1 | *charge* -14.0 ±6.8, *split* -4.5 ±3.8, *together* -3.8 | yes |
| B: the lower relay by the ladder (`SIGHTLINE_ROOFRELAY=0`) | *together* +4.2 ±4.9, *split* +1.5 | *together* +8.0 ±6.6, *split* +0.4 | yes |
| A and B | *split* 93.9, *together* 91.2, *plan* 93.5, *charge* 91.2 | 76.1, 70.1, 76.9, 72.7 | |
| C: a guard at both relays before anybody is held back (`SIGHTLINE_ROOFGUARD=0`) | *split* -5.0 ±5.0, *plan* -2.3, *together* -1.1 | nothing changes: there were enough | yes |
| D: the boss calls the reserve when it sees somebody on the roof | *charge* 92.7 | *charge* 73.9 (72.3 without) | no |
| E: no free round for a burning relay (`SIGHTLINE_ROOFGRACE=0`) | | *together* -7.6, *random* -6.0 | no |
| F: one of the reserve comes onto the roof | | *charge* +5.7, *together* +1.9 | no |

A alone made *charge* 15 points worse than *split* at heat 4, but left *together* 12 under act 1. B repairs that and takes most of the punishment back: the short way helps whoever has nobody waiting, and that is *charge* too.
D and F only spread the hostiles over more turns, which the squad likes.

**Confirmed once** on saves nothing was chosen on (slots from 5000, made with these rules; n = 282 and 270)

| | heat 0: won | against act 1 | median turns | heat 4: won | against act 1 | median turns |
|---|---|---|---|---|---|---|
| act 1's finale | 83.3 ±4.4 | | 7 | 79.6 ±5.3 | | 8 |
| split | 86.9 ±4.7 | +3.5 ±5.4 | 9 | 76.3 ±6.1 | -3.3 ±6.6 | 10 |
| together | 89.4 ±4.2 | +6.0 ±5.3 | 9 | 73.3 ±6.4 | -6.3 ±6.4 | 10 |
| one keeper (*plan*) | 89.0 ±4.6 | +5.7 ±5.5 | 9 | 73.7 ±6.3 | -5.9 ±6.1 | 10 |
| charge | 87.6 ±4.6 | +4.3 ±5.7 | 12 | 75.6 ±6.0 | -4.1 ±5.7 | 13 |
| random | 87.9 ±4.7 | +4.6 ±5.7 | 9 | 74.4 ±5.6 | -5.2 ±6.2 | 10 |

- **Met:** as hard as act 1 within 6 points, but for *together* at heat 4, which misses by 0.3; the plans within 3 points of each other; length 1.29 and 1.25 times act 1's.
- **Not met: the plan does not matter to the bots.** *Charge* and *random* were to win at least 5 points less than the best plan at heat 4. They win 0.7 and 1.9 less, which is nothing. For *random* that bar contradicts the other one:
  with three plans within a few points of each other, their mixture cannot be 5 under the best. For *charge* it would take a price that does not fall on *together* as well.
- *Charge* pays in blood, not in wins: 20 hit points against 11 to 12 in stage 1 at heat 4, 14% dead squads against 5 to 7%, three turns more.

**By hand** (heat 0, a squad from a saved campaign, every order a click or a key): won in 12 turns, nobody lost, three rounds before the lift, with soldiers left behind at the relays. The boss's ward came back both times it can.
What was unclear or in the way:

- *Fixed:* a click on a field tip or on the briefing went through it and sent a soldier onto the balcony. It only closes the card now. *Fixed:* a tile out of reach said `TAKE THE STAIR OR A LADDER` to somebody at the foot of the ladder; it says `TOO FAR THIS TURN`.
- *Fixed:* a soldier on a ladder blocks it for everybody, and nothing said so. A tile that only a squadmate keeps out of reach now says who: `FROST BLOCKS THE LADDER`, or `IS IN THE WAY` (`Game.InTheWay`), on every board with heights.
- *Fixed in section 15:* on a floor nobody has seen the move range was not drawn, only the path under the pointer.
- The badge of a soldier on the floor below takes the pointer from the tile above it.
- *Fixed:* FIRE pressed with nobody to shoot at did nothing, and the next click was a move. It says `NO TARGET FROM HERE` or `RELOAD FIRST`, and a click that would be a move in the second and a half after it is not one.

**In whole campaigns** (everything merged, slots 110000 and 120000, n = 320 a cell) the act is won 78.4 ±2.3% at heat 0 and 50.6 ±2.8% at heat 4. The replays above count first tries only.
There a second try was won 3 times in 49 at heat 4, in act 1 14 times in 19.

**The second try, diagnosed.** `SIGHTLINE_SNAP2=dir` writes the run as every second try of a finale starts, and `SIGHTLINE_REPLAY=dir:10` plays those: the same second tries under every lever, three times each.
Heat 4, 122 second tries of act 2 (slots 6000 to 6239) and 69 of act 1 (slots 6000 to 6159):

| heat 4 | act 2, after an escape | act 2, after a wipe | act 1, after an escape | act 1, after a wipe |
|---|---|---|---|---|
| share of the second tries | 57% | 43% | 86% | 14% |
| soldiers of the first try in it | 2.2 | 0 | 4.3 | 0 |
| hostiles killed on the first try, the boss not counted | 3.5 of 7 | 1.3 of 7 | 5.9 of 7 | 1.3 of 7 |
| hit points as it starts | 54 | 46 | 61 | 45 |
| second tries won | 22% | 1% | 64% | 10% |
| soldiers and hit points as the ward falls | 3.8 and 29 | 2.8 and 16 | 5.5 and 52 | 2.9 and 18 |
| damage done to the boss, of about 43 | 22 | 2 | 43 | 10 |

- **It is who is left.** With one soldier of the first try the second is won 5%, with two 17%, three 30%, four 43%. A wipe is nearly the end in act 1 too (10%). What differs most is that the roof takes more soldiers on the first try.
- The recruits are not wounded, they are few hit points against a whole force: half of them are gone before the ward falls, and 0.3 of a soldier is on the roof in an average round after it.
- It is not the bot's plan: *together* wins 23% where *plan* wins 25% and *charge* 28% (all with the dead gone, lever A).

| lever, heat 4, the same 122 second tries, n = 366 | won | after an escape | after a wipe |
|---|---|---|---|
| the whole force again | 13% (8 to 19) | 22% | 1% |
| A: the dead stay dead, the reserve first | 25% (17 to 34) | 43% | 1% |
| A, and one relay stays cut | 20% | 34% | 1% |
| A, and both stay cut | 19% | 33% | 0% |
| A, and the lift 3 rounds later | 29% | 50% | 1% |
| A, and the reserve does not come again | 38% (29 to 49) | 64% | 3% |
| A, and at least 4 are gone | 28% | 46% | 3% |
| **A, and at most 2 are left** | **38%** (30 to 48) | 60% | 10% |

A alone helps whoever killed many, and those needed it least. Relays that stay cut make it worse: stage 1 has no clock, and it is where the guards are met one at a time.
The last two winners are equal on average; the kept one gives a squad of recruits what act 1 gives it (10%) and is one sentence: two of its guard are left, on the roof.

**Confirmed once** on second tries nothing was chosen on (slots from 8000, 140 at heat 4 and 67 at heat 0, three times each, intervals over campaigns):

| | heat 0 | heat 4 |
|---|---|---|
| the whole force again | 37% (26 to 48) | 12% (8 to 18) |
| two of the guard at most | 66% (54 to 79) | 37% (30 to 46), paired +25 (19 to 31) |
| ... after an escape / after a wipe | 75% / 21% | 63% / 9% |
| ... with 0, 1, 2, 3, 4 or more soldiers of the first try | 21, 41, 67, 92, 96% | 9, 40, 67, 87, 97% |

So it is a chance for whoever brought one or two soldiers back, still long odds after a wipe, and near certain for a squad that is nearly whole, as in act 1.

**In whole campaigns** the slots 110000 and 120000 (n = 320 a heat) with the rule: 80.6% ±4.3 at heat 0 (78.4 without, paired +2.2 ±1.6) and 53.8% ±5.5 at heat 4 (50.6, +3.1 ±1.9), 95% intervals. Act 1 has 82 and 65.
Second tries there: 20 of 26 at heat 0 (13 before) and 13 of 49 at heat 4 (3 before). With 440 campaigns more on slots 8000 it is 25 of 36 and 33 of 91 (36%, 27 to 46). The two runs differ only in campaigns that came to a second finale; every first try is the same.

## 15. Played by hand

Through the real window, scan layer on, 2026-12-25: act 2 missions 1 and 2 from the title, a STEAL on five floors, all won (about turns 7, 11 and 14), and an
ELIMINATE on five floors as far as turn 16, unfinished, two soldiers down.

**What was good:** the ambush in the lobby, fights through the hole of the ATRIUM, the preview of a move, the reasons for NO SHOT, the wait for the last ones
(HEARD on floor 3, then 2, then a PORTER at the edge of the hole over the squad). **What was dull:** six turns of climbing past two empty floors, and carrying a body
to the roof at half pace when nobody is left near.

**Repaired:** the outline on unscanned floors; the words `BOTH ACTIONS`, `TOO FAR THIS TURN` (it said TAKE THE STAIR to a soldier on the ladder); the jump to another
floor after each soldier; badges on top of each other; a live wire in the log and in the line at its foot; an arrow with a distance to things in plain view.

**The walk out was left as it is.** By hand it was tense for one or two turns and then empty. The bots say otherwise (200 slots from 62000, two policies,
`SIGHTLINE_BOTACT=2`, towers; quiet = nobody has a target and no hostile awake within 8 tiles):

| after the task | heat 0: missions | turns after it | quiet turns | wins ending in 3 quiet turns or more | heat 4: missions | turns after it | quiet turns | such wins |
|---|---|---|---|---|---|---|---|---|
| HACK | 215 | 4.0 | 16% | 4% | 172 | 4.2 | 14% | 2% |
| SABOTAGE | 201 | 4.0 | 24% | 7% | 190 | 4.1 | 25% | 8% |
| STEAL | 214 | 3.9 | 22% | 4% | 186 | 3.6 | 17% | 2% |
| RESCUE | 345 | 9.2 | 19% | 22% | 361 | 8.5 | 13% | 15% |

An empty field, which a rule "nobody left, everybody aboard" would cut short, comes up in RESCUE only: 20% of those missions at heat 0, 8% at heat 4. If anything is done
here, it is there. The bots leave more hostiles alive and lose more soldiers on the way than a careful player does, so the truth lies between the two.

## 16. The empty climb

**The complaint** (section 15): about six turns of climbing past floors with nobody on them, no choice and no threat. Two or three pods cannot fill five floors, and more bodies are not allowed.

**What was counted.** `SIGHTLINE_AITELE=1` prints a line `CLIMB` for every tower mission (`src/Game.ClimbTelemetry.cs`): one letter a player turn, `s` street, `q` quiet, `w` quiet with an unaware
hostile within 8 tiles, `c` contact, and the floors walked, held and fought on. Quiet: nobody in sight on either side, nobody awake within 8 tiles. Missions 3 to 9 of act 2 campaigns, bot *search*, slots 200000 to
200299, 1322 missions at heat 0 and 1245 at heat 4:

| quiet turns a mission | heat 0 | heat 4 |
|---|---|---|
| before the first contact | 0.14 | 0.05 |
| between two contacts | 1.94 | 1.88 |
| after the last | 0.80 | 0.73 |
| missions with 4 or more in a row | 26% | 25% |
| 4 / 5 / 6 floors (first two rows together, as below) | 1.6 / 2.1 / 2.6 | 1.5 / 2.0 / 2.3 |
| 1 / 2 / 3 / 4 pods | 3.2 / 1.7 / 2.5 / 2.3 | 3.6 / 1.6 / 2.3 / 2.3 |
| ELIMINATE | 5.2 | 5.3 |
| DECAPITATE | 3.8 | 3.9 |
| STEAL / SABOTAGE | 1.7 / 1.7 | 1.5 / 1.1 |
| HACK / RESCUE | 0.5 / 0.4 | 0.5 / 0.2 |
| floors nobody of the squad enters / nobody hostile was ever on | 0.5 / 2.7 | 0.6 / 2.3 |

The two tasks to kill have about 60% of all quiet turns. The other tasks have a pod at the end of the climb and a reason to be there; in an ELIMINATE somebody walks up to a pod that stands still and knows nothing.
**Where bots mislead:** they climb strung out and see through windows on several floors at once, so they have next to nothing quiet before the first contact and little in a STEAL. A person keeps the squad together, and by hand
a STEAL's climb was dull.

**The rule** (`Game.EarlyLook`, `SIGHTLINE_EARLYLOOK=0`). ELIMINATE and DECAPITATE, four floors and more, not in the finale:

- The squad is known and a turn begins with nobody in sight: every pod leaves its post and comes down, at full stride, about a floor a turn, and up again. Who was woken by a noise and has nobody on its floor goes with them.
- They come **as far as floor 1**. Into the lobby they come only when half the force is dead and four turns were quiet. Otherwise the best plan was to wait at the door; the first mission played by hand was won without climbing a step.
- The target of a DECAPITATE and its pod stay. The squad hears the floors, never the tile. Nobody is added.

**Before and after**, saved missions 3 to 9 of all tasks replayed with the rule and without, difference with its 95% interval over slots. The fresh slots were not looked at before the choice was made:

| | n | quiet, first and between | wins | turns | 4 or more in a row |
|---|---|---|---|---|---|
| heat 0, slots 200000 to 200149 | 652 | 2.14 to 1.38, -35% ±6 | 96.0%, 0.0 ±0.4 | 10.6, -0.85 ±0.16 | 26%, -18 ±3 |
| heat 4, the same | 608 | 1.86 to 1.19, -36% ±8 | 90.8%, +0.3 ±1.0 | 11.7, -0.93 ±0.24 | 25%, -16 ±3 |
| heat 0, fresh, 210000 to 210299 | 1260 | 2.07 to 1.29, -38% ±5 | 96.3%, +0.2 ±0.5 | 10.9, -0.99 ±0.14 | 27%, -18 ±2 |
| heat 4, fresh | 1251 | 1.91 to 1.08, -43% ±6 | 89.1%, +0.2 ±0.8 | 12.0, -0.95 ±0.16 | 23%, -16 ±2 |

No mission got stuck. All of it is between contacts; the few quiet turns before the first one did not change. An ELIMINATE is 4 turns shorter, a DECAPITATE 2; the other tasks play exactly as before.
**The price:** in an ELIMINATE the squad leaves 1.8 floors unentered instead of 1.0. The fight comes to the lower floors, and the top is scenery more often.

**Go up or wait for them?** Bots that never wait, against bots that hold a watch whenever somebody is HEARD on their floor or the next (`SIGHTLINE_BOTHEARD=usual`; `random` lies between), the same missions made ELIMINATE or DECAPITATE, slots 200000 to 200099:

| | n | going up: wins | waiting: wins | waiting costs |
|---|---|---|---|---|
| ELIMINATE, heat 0 / 4 | 554 / 520 | 98.4 / 94.6 | 98.5 / 95.0 | 2.6 / 2.9 turns |
| DECAPITATE, heat 0 / 4 | 554 / 520 | 97.9 / 95.2 | 93.9 / 89.4 | 3.2 / 3.4 turns, and the target never comes |

So in an ELIMINATE it is time against nothing the bots can measure, and in a DECAPITATE waiting is wrong. As a choice it is small in the numbers; by hand it was felt every turn. Asked as a whole set, those missions became 2.5 ±2.1 and 3.3 ±2.1
points easier at heat 4; in the mix a campaign has it does not show.

**Tried and dropped** (slots 200000 to 200149, change of the quiet turns at heat 0 / heat 4):

| | |
|---|---|
| the pod on the roof walks a beat | -1 / -10%, both within the noise |
| the guards walk | -2 / -4% |
| the lobby's patrol walks further up | +1 / +4% |
| the reaction pod hears further | -3 / -9% |
| the last ones come after 2 quiet turns, not 4 | -11 / -6% |
| everybody comes looking, in every task | -44 / -42%, but in a STEAL the empty turns only moved behind the fight (+0.4 / +0.3 turns, counting those after it) |
| no more floors than pods + 2, tasks to kill only | -12 / -5% alone. With the rule -40 / -44% instead of -35 / -36%. Not worth a second rule, towers half a floor lower and a second copy of the sums that size the force |
| the same for every task | -48 / -46% with the rule, but six floors all but disappear (28% to 3% of the towers), and a STEAL gains nothing |

Not tried: something to stop for on an empty floor, and a lift. **The climb of a STEAL and of a SABOTAGE was therefore not solved.** SABOTAGE has left the towers since (end of this section).

**By hand** (five floors, ELIMINATE, two missions, real window). Without the stop at floor 1: a fight in the lobby, HEARD on 3, 2 and 1, then the pod on the squad's own floor and out of sight; tense, but nobody climbed. With it, won in nine turns:
the pod was on floor 1 over the squad three turns after the first shots. One soldier went up the stair alone, saw it, and was shot to the last hit points; the next turn another came up the front ladder behind both. Floors 2, 3 and the roof were not entered.

**Small repairs on the way:** the map and the deploy card say RESCUE where that is what will be played (they said ESCORT VIP); TEND, HACK, PASS, BOARD and SET DOWN pulse when they can be used.

**A SABOTAGE with one pod** (2026-12-30, `Mission.LonePod`, `SIGHTLINE_LONEPOD=0`). A bot that marches as a squad does finds a tower SABOTAGE far emptier than the usual bot. The reason is the towers with a single pod of three, half of them
in missions 3 to 5 at heat 0: all of it stood at the last charge, 67% of the turns were quiet. Now the quickest of the three walks the lobby and the floor over it, a pod of its own. The same number, no dice.

| missions 3 to 5 made SABOTAGE, heat 0, marching bot, fresh slots 1025080 to 1025199, n 307 | together | one apart |
|---|---|---|
| quiet turns | 4.9 | 3.3 (-1.7 ±0.3) |
| more than half of the turns quiet | 61% | 26% (-35 ±5) |
| 4 or more in a row | 64% | 20% (-45 ±5) |
| won by FIELD CLEARED with charges unset | 19% | 22% (+3 ±5) |

Whole act 2 runs, paired, 300 each, usual bot: heat 0 80.7 to 81.7% (+1.0 ±2.4), heat 4 49.0 to 49.3% (+0.3 ±0.7). **Tried and weaker** (slots 1025000 to 1025079, n 202; walking the lobby 3.3 quiet turns there, from 5.2): one at the middle charge 4.3, one at each charge 3.4.
Not done: let the charges decide. A field is clear when nobody is left to meet, so every turn it adds is a walk.

**The other tasks do not need it** (2026-12-30). None of them ever has a single pod: 0 of 425 HACK, 410 STEAL and 861 RESCUE in 640 act 2 campaigns at heat 0 and 4, and 0 of 2430 staged boards at RECRUIT, heat 0 and 4. There is no EVAC in a tower.
The marching bot on saved missions 3 to 9, heat 0, slots 1035400 to 1035519, quiet share of the turns in towers with two pods: HACK 13% ±4, RESCUE 12% ±3, SABOTAGE with the rule 36% ±4, STEAL 42% ±6 (3.9 quiet turns of 9.1, n 45).
STEAL is the quietest, and there a patrol walks the lobby already.

**A charge that is heard in the building, dropped** (2026-12-30). A charge going in is a noise like any other: pods within earshot that hold no post walk to it, guards stay where they are, and nothing tells the player whether anybody heard.
Tried: every charge but the last calls somebody from above who is not in the fight, another pod if there is one, else half of the pod at the highest charge still to set. Nobody is added. Missions 3 to 9 made SABOTAGE, heat 0, marching bot,
towers with one or two pods, slots 1055000 to 1055079, n 408, change against the game as it is (4.0 quiet turns, 38% of the turns, longest run 2.9):

| who is called | quiet turns | turns with contact | turns | FIELD CLEARED with charges unset, from 20% | HP lost | wins |
|---|---|---|---|---|---|---|
| comes to the charge, awake | -0.1 ±0.2 | +0.3 ±0.2 | +0.2 ±0.3 | +9 ±4 | +0.1 ±0.7 | +0 ±1 |
| takes a post on the next floor, unaware | -0.7 ±0.2 | -0.2 ±0.2 | -0.8 ±0.2 | +11 ±5 | -0.6 ±0.7 | +1 ±2 |
| the same, awake and on watch at the way up | -0.6 ±0.2 | -0.2 ±0.2 | -0.8 ±0.2 | +11 ±4 | -0.8 ±0.6 | +1 ±2 |

The bar, written down before, allowed +2 points for the cleared field, so no fresh slots and no campaigns were spent on it. The quiet turns do not turn into fights: the mission is shorter by as many. Most likely whoever is called dies earlier,
the pod at the top is weaker for it, and the field is clear before the charges are set. In the missions that did not end that way there was no more contact either (0.0 ±0.2) with a post. The force is too small to be met on every floor:
what is left to try is a field that does not end the mission while charges are unset, or something other than hostiles to meet. No restore flag, no code left.
**On the big boards of act 1** the same rule makes less sense: there is no next floor that everybody has to pass, a post between two charges can be walked round, and a pod that leaves the last charge opens it. Not measured.

**No SABOTAGE in a tower any more** (2026-12-30, `Run.MapRule` 3, `SIGHTLINE_SABOTAGEOUT=0`). The last thing left was less empty way. In five and six floors the middle charge lies on a floor nobody holds, in 163 of 163 staged boards.
Missions 3 to 9 of saved campaigns made SABOTAGE, heat 0, marching bot, slots 1065000 to 1065079; the bar, written before: at most 20% quiet, at most 20% cleared with charges unset.

| | n | quiet share of the turns | turns | FIELD CLEARED with charges unset | HP lost | wins |
|---|---|---|---|---|---|---|
| as it was | 428 | 35% ±2 | 10.2 | 24% ±4 | 8.2 | 98% |
| A: lobby, and both ends of the strongroom's floor | 164 | 31% ±3 | 9.2 | +19 ±9 | -0.1 ±1.4 | 0 |
| A: lobby, strongroom, roof | 161 | 33% ±3 | 9.5 | +29 ±9 | -0.4 ±1.2 | -1 ±2 |
| B: always four floors | 448 | 28% ±2 | 8.8 | +1 ±4 | -0.2 ±0.8 | 0 ±1 |
| B: three floors, a charge on each | 448 | 16% ±2 | 6.6 | +30 ±7 | -0.3 ±0.9 | 0 ±1 |
| the same missions made HACK | 448 | 21% ±2 | 9.5 | 4% ±2 | 11.7 | 96% |

A was stopped after 20 slots; its changes are paired on 158 to 161 missions. **Why it cannot work:** where a charge is a fight, the fight comes first, and with three to five hostiles the field is clear before the charges are set. Where it is no fight, the way to it is empty.
A SABOTAGE also has two hostiles fewer than a HACK, STEAL or RESCUE (`Mission.SpawnEnemies`, written for act 1's old arenas, where the squad had to split): 4.4 against 5.8 in the same missions. Giving them back was not tried, for bodies are not added against an empty climb.
They are only part of it: with as many hostiles a HACK is less empty too, 24% ±3 against 37% ±5 at four and 17% ±2 against 22% ±4 at seven and more.

So its places on the act 2 map go to others, HACK first. Nodes, 600 maps: SABOTAGE 11 to 0%, HACK 12 to 19, STEAL 11 to 14, the two tasks to kill 22 to 23, RESCUE with ESCORT 21 and DEFEND 23 as they were. **The price is variety:** 5.7 different tasks on a road instead of 6.2,
one task three times in the first six fights on 9% of the roads instead of 6, the same task twice running on 2.8% instead of 1.2. Pitched fights (1.7 to 1.8 a road) and pay are about the same. Act 1 keeps SABOTAGE. A saved campaign keeps its own rule and offers what it offered.

**It makes act 2 harder at heat 4**, more than the 2 points the bar allowed. A SABOTAGE was the easy one: in missions 6 to 9 at heat 4 it was won 88 to 92% and cost 17 to 18 hit points, a HACK 75 to 79% and 24 to 25. Whole runs, usual bot, rule 2 against rule 3 on the same slots:

| | n | with SABOTAGE | without | change |
|---|---|---|---|---|
| heat 0, slots 1070000 to 1070799 | 800 | 76.4 | 75.1 | -1.2 ±2.9 |
| heat 4, 1067000 to 1067599 | 600 | 48.7 | 43.7 | -5.0 ±4.3 |
| heat 4, 1071000 to 1071799 | 800 | 51.2 | 44.6 | -6.6 ±3.8 |
| heat 4 together | 1400 | | | **-5.9 ±2.8** |

Two other deals of its places were worse at heat 0: more HACK in every mission -7.7 ±4.2 (n 600), half of it at mission 2, where the bot went from 8 to 48% HACK; more RESCUE from mission 3 on -5.1 ±3.1 (n 800), the squad came to the finale weaker.
Not done: something that takes the points at heat 4 back.

**A STEAL** cannot end on a cleared field without the drive, so what spoiled B does not apply to it: a lower building may shorten its climb at no such price. Not measured, and by hand it is not dull.

## 17. A bell on the empty floor, dropped

Built and measured on 2026-12-26, base `8cf5aa78`, not in the game. In a STEAL or a SABOTAGE an ALARM BOX stood on the floor nobody holds, about 12 tiles off the short way. Ringing it
cost an action and the squad's concealment, and called every pod to the box, the guard of the goal too. It should have been a question: fight them here, on ground of your choice, or up there?

Bots that always ring against bots that never do, the same missions, heat 4, only those where it was rung (hit points = % of the squad's, left at the end; slots 200000 to 200199):

| who comes | hit points | wins |
|---|---|---|
| the guards, armed, and 2 from outside | +16.6 ±1.7 | +4.3 ±1.9 |
| the guards, and 1 more every second turn without end | +13.5 ±1.7 | +3.2 ±1.9 |
| the guards, and 2 more every second turn without end | +5.2 ±1.9 | -2.2 ±2.3 |
| the last one on fresh slots, 220000 to 220299 (n 1279) | +4.6 ±1.8 | -1.7 ±1.9 |

**The bar, written down before the fresh slots:** clearly bad for a hurt squad (under 85% hit points), clearly good for a healthy one, wins within 2 points. It failed: hurt squads got +2.2 ±3.6 (n 167),
healthy ones +5.0 ±2.0, and over all SABOTAGE missions wins fell by 3.1 ±1.3.

**Why it does not work.** Hostiles who walk into a squad on watch are a gift in almost every state of the squad. A price that takes the gift away takes it away everywhere, so nothing is left to decide.
And it is no cure for the empty climb: 2.7 ±0.2 quiet turns MORE where it was rung, about 2.2 of them the bot gathering its squad.

**For the next idea:** its value has to change with the situation, not its price. Compare with a bot that gathers at the same place and gets nothing, or the gathering is counted as the find's work.
One version looked right until a self-test showed that the guards came in only 10 of 24 cases.

**Not checked:** heat 0, a person's hand; a random ringer was run for the first version only.

## 18. The march: the same turns, fewer clicks

Built on 2026-12-26, base `3056f067`. Ten rules against the empty climb failed (§16, §17), so the turns stay and the work in them goes.

**The order.** Click a tile out of this turn's reach: that soldier is under orders, and nobody moves yet. WHOLE SQUAD, or `I`, and a click: everybody goes and ends near that tile, in cover, not in a doorway.
The arrow of a stair or ladder means "climb it", so no floor has to be looked at first. The board shows the route, a ring where each turn ends, and the number of turns; `>>` and MARCH mark who is under orders.
END TURN reads MARCH ON: one press walks this turn's part and ends the turn. A click just past the outline that was meant as a move costs nothing: Esc or a right click takes it back before anybody has moved, and HALT stops it on the way; telling a soldier to do anything else ends their order.

**It is clicks and nothing else.** Every part is one ordinary move of one action. The same moves given by hand end on the same board, down to the next random number (60 of 60 marches in `SIGHTLINE_MARCHTEST`).

**It knows what the player knows.** Routes are planned on `Grid.AsKnown`: unscanned ground is open floor of any height, unseen walls are none. A tower shows its ways up from the first turn, so a march may use them.
Moving every unseen hostile and rebuilding all unscanned ground changes no route and no message.

**It stops for:** a hostile awake, a new one, one who notices something, a patrol that moves; a shot, a hit, a soldier down or lost; bleeding or burning; concealment lost; a new HEARD; every message of the game except turn,
pressure and intel lines; the squad's task reached; no way on. Fire, vents, shells, watched lanes, known live wires and the ground
near an unaware hostile are walked round. While an awake hostile is in sight there is no march at all.
A hostile who dies in the player's sight, or by the squad's hand, leaves no LAST SEEN mark; one who dies unseen keeps it, for the player does not know.

**Whoever can go, goes** (`SIGHTLINE_MARCHPART=0`; MARCHTEST leg p). One soldier without a safe way used to refuse the march of all six. Now the line at the pointer says who stays and why before the click ("SQUAD: MARCH, 3 TURNS, KRESS STAYS: FIRE ON THE WAY"),
their card says STAYS and the button how many go (MARCH 5/6). Once there is a way they come after by themselves, asked before every walk; END TURN still asks about them, so such a turn is two presses. Whoever loses the way on the march is left out with one pause, and the others go on.
Whoever stands under a strike may walk out over the marked tiles and never stops on one; if they cannot, it pauses before the turn ends. It still refuses when nobody with a gun can go, when somebody lies there uncarried, and when the goal itself is dangerous; near a sleeper or the cage all go short of it together, as before.

**It pauses, and keeps its orders, for** a task or pickup in one soldier's reach and for a way much longer than it looked. Whoever stands at the task is taken out and selected; the others still close up as far as this turn
allows; MARCH ON takes the others, and none of them ends up where the one at the task could no longer reach it (`SIGHTLINE_MARCHLEAVES=0`, leg r). A relay that is cut, or burns only later, is no task. Behind a squadmate at a ladder nobody stops: they wait for their turn at it. A stop that remains says what to do: "KRESS IS IN THE WAY OF VEGA. MOVE KRESS FIRST", "NO WAY ON FOR VEGA. SEND THEM ANOTHER WAY".
Whoever was taken out at a task is out of the plan, so for a while the others only queued up behind them and the word about the way came turns later or never: of 16 towers 6 had it, 3 were told 2 to 5 turns late and 3 not at all. Now the same pause says both, in the turn it happens:
"RELAY IN REACH OF KRESS, WHO IS IN THE WAY OF VEGA. MOVE KRESS FIRST" (`SIGHTLINE_MARCHATONCE=0`, leg s).

**Words without a stop.** A live wire found on the way: the note says on which way to which floor, by what the squad goes instead and how many tiles that is. A turn of fewer than four tiles a head with everybody fresh: in a passage, at the foot, in the queue, or a last action kept beside
unscanned ground. Such a note is there again when the next turn begins (`SIGHTLINE_MARCHTELLS=0`; leg v). Fire on a soldier is told once, with what it costs, and not again as a hit each turn; once more when the next of it brings them down (`SIGHTLINE_MARCHAILS=0`).
An action left over when the march ends the turn is lost, so it reloads a gun that is half empty or worse; nobody stands anywhere else for it (`SIGHTLINE_MARCHRELOAD=0`).

**The key after a stop.** Enter means END TURN again once a march is over. The first press then says how many can still act and asks; a second one within 0.8 seconds of the stop does nothing. After a pause the button still reads MARCH ON.

**The squad keeps together.** In the open nobody goes more than three tiles nearer than the last one can be with one more action. Before that rule a stop found one soldier ten tiles in front of the others.
While somebody's way this turn takes a stair, ladder or ramp, the foremost goes first with all actions, and the three tiles count from where the last one can be when the turn ends. Holding back after every action left the first ones standing on the landing, and the rest queued below (`SIGHTLINE_MARCHFLOW=0` is that). The price: a stop on a climb can find the foremost one action ahead of the second, who still has both of theirs. On the roof finale that was 8 steps or more in 18 of 27 stops, 3 with the old rule.
Over several floors nobody takes a stair or ladder that puts them two landings ahead of half the squad (`SIGHTLINE_MARCHLANDING=0`, leg q). Two ahead of the very last was measured as well: a turn in four more, for a whole squad does not fit round one stair and everybody waits for the sixth in the queue.
Onto a floor nobody has scanned the first one waits below until somebody with a gun and an action left is one action from the landing, so a contact up there does not find them alone (`SIGHTLINE_MARCHFOOT=0`; MARCHTEST leg m: 9 of 12 stairs before, 0 after).
Meanwhile those who can still get up this turn queue before those who cannot. Price: 83 turns for the 12 towers of the test instead of 82, 2 turns more on 12 stairs where the squad comes from far.
Nobody spends their last action on the head of a stair or ladder while one of the squad is still below it (`SIGHTLINE_MARCHHEAD=0`; legs e and t). They climb with an action left to step aside, or as far as a tile beside the head, or wait below.
Before, a contact at that moment left them alone upstairs and nobody else could come up. Six soldiers in 60 towers: 80 such moments before, none after; 370 turns before, 382 after (3.2 in a hundred). Four soldiers in the twelve towers of leg e: 83 turns both ways.
What remains: the first one up can still stand there without an action, beside the head, and the others can follow.
On one floor the three tiles are counted from the end of the file when they go one behind another through a narrow place (`SIGHTLINE_MARCHFILE=0`; leg u): 101 squads of six over the ground, 499 turns before, 415 after. On the way to a stair it stays as it was: there it pulled them 21 tiles apart.
The picture goes to a hostile that stops the march or is named by a banner, floor and all, until the player asks for somebody.
A captive, and whoever carries somebody, never passes the foremost gun. While a soldier is down and nobody carries them the squad does not march: it would leave them behind.

**Clicks and keys by hand.** Counted on one tower (seed 5, five floors, STEAL), three quiet turns of four soldiers without the march: 8, 20 and 18 inputs, 46 together, of which 10 were clicks that missed and what they cost. A turn that climbs takes 14 when nothing misses (portrait, PageUp and a click for each, then END TURN, twice when somebody has an action left). That left three on floor 1 and one on floor 2. With the march the same tower took 3 inputs a turn, 6 for two turns (WHOLE SQUAD, a click, MARCH ON; a new contact stopped it in between; one stray key press not counted), and all four stood on floor 2. When nothing stops it, a turn is 1: a six-floor DECAPITATE reached the target
in 9 turns and 22 inputs.

**Turns do not run on by themselves.** One press is little, the pressure clock runs, and a game that plays on without being asked is no longer the player's.

**The climb, twelve towers with nobody about, up to 40 rounds each** (`SIGHTLINE_MARCHTEST`, leg e). As first built 3 of the 12 squads stood together at the drive, with 106 stops for a task in reach and 82 for a way blocked by
their own squadmates. With the queue and the pause all 12 did, with no blocked way; since the foremost go first at a stair, in 77 turns together (85 without it).

**Weak spots.** Big boards of act 1 show new contacts often, so a march there is given again every turn or two. A march sees no better than the squad: it can walk into a hostile nobody has scanned, as a hand can.

## 19. The roof at heat 4 and above

Built on 2026-12-26, base `2b6b3cd5`. Whole campaigns by the planning bot won fewer finale attempts in act 2 than in act 1: 65 against 78% at heat 4, 52 against 70 at 6, 42 against 62 at 8
(480 campaigns a cell, slots 500000, 510000 and 520000). First tries: 71 / 79, 57 / 73, 42 / 62. Second tries: 44 / 72, 36 / 56; there are none at heat 8.

**The diagnosis.** 111 saved runs of heat 8 and 137 of heat 4 (slots 600000 and up, act 2 campaigns), the finale played three times each, on the roof and on act 1's board:

| | heat 4: act 1's board | roof | heat 8: act 1's board | roof |
|---|---|---|---|---|
| won | 75.9 | 71.8 | 57.4 | 40.5 |
| lost to the lift / squad dead | 21 / 3 | 22 / 6 | 36 / 7 | 32 / 27 |
| soldiers and hit points as the ward falls | 5.3 and 50 | 4.8 and 43 | 4.2 and 44 | 3.5 and 32 |
| hostiles left then, the boss not counted | 0.7 | 4.1 | 1.8 | 4.4 |

- The squad and its gear are the same, it is the same save. What differs is how many of them reach the roof: three soldiers win 15% there, five about 80.
- **The bodies heat adds all stood at the two relays:** three guards at heat 4, five at heat 8. In act 1 the force comes to the squad over open ground; here it waits on two floors, in rooms.

One part of heat 8 taken away, the same saves, n = 333:

| without | roof | act 1's board |
|---|---|---|
| the three bodies more | +23.4 (18 to 29) | +12.0 |
| the point of damage | +16.8 (12 to 23) | not run |
| the points of toughness and aim, and the late hit points | +12.0 (7 to 17) | not run |
| focus fire (a body less with it) | +9.0 (4 to 15) | not run |
| the ambush being closed (n 230) | +3.5 (-4 to 10) | not run |
| the PORTER | +3.6 (-3 to 10) | none there |
| two rounds more for the lift | +6.9 (3 to 11) | not run |

With the bodies gone the guards of the relays do 5.6 damage in stage 1 instead of 16.8.

**The change.** Two rules, in the finale on the roof only:

1. **Each cut shocks** (`Game.Backlash`, `SIGHTLINE_ROOFSHOCK=0`). Whoever is on the relay's floor and whoever is on the roof, the boss too, loses an action, is dazed and drops their overwatch, for one turn. Every cut does it, a burning relay's too.
   So a relay can be cut in the middle of a fight to win it, and the second cut and each later one give the turn in which the roof is climbed. The briefing, the button, the banner and the manual say it; STN and DAZ stand on those who are hit.
2. **Three at the relays at most** (`SIGHTLINE_ROOFPOSTS=0`). Whoever is over that is held back with the other two and comes up from below two at a time, three rounds apart. Nobody is taken out of the force. It changes nothing up to heat 4.

| the same saves | heat 4 | heat 8 |
|---|---|---|
| both rules off | 71.8 | 40.5 |
| the shock | 78.1, +6.3 (2 to 10) | 54.4, +13.8 (9 to 18) |
| the shock, but not for the boss | 74.2, +2.4 (-2 to 7) | 50.8, +10.2 (5 to 15) |
| three at the relays | the same as off | 53.2, +12.6 (7 to 18) |
| **both** | the same as the shock | 63.7, +23.1 (17 to 29) |
| act 1's board | 75.9 | 57.4 |

**Whole campaigns.** The shock alone was confirmed first, on slots 700000: enough at heat 4, not at 6 and 8 (65 and 54% of the attempts, act 1 79 and 69). So the second rule was put in and heat 6 and 8 were asked again on slots
nobody had looked at, 800000 and up. In % with 95% intervals; the change is paired by slot.

| heat | slots | n | | before | after | change | act 1 |
|---|---|---|---|---|---|---|---|
| RECRUIT | 700000 | 160 | attempts won | 92.6 (88 to 97) | 96.9 (93 to 99) | +4.2 (0 to 9) | 98.0 (96 to 100) |
| | | | first / second try | 94.2 / 57 (n 7) | 97.4 / 67 (n 3) | +3.2 / too few | 98.0 / 100 (n 2) |
| | | | runs won | 94.4 | 96.2 | +1.9 (-1 to 4) | 93.8 |
| 0 | 700000 | 160 | attempts won | 90.4 (85 to 95) | 90.3 (85 to 96) | -0.1 (-6 to 6) | 83.1 (76 to 90) |
| | | | first / second try | 91.8 / 70 (n 10) | 92.5 / 50 (n 8) | +0.7 (-4 to 5) / too few | 86.3 / 59 (n 17) |
| | | | runs won | 88.1 | 86.9 | -1.2 (-4 to 2) | 76.9 |
| 4 | 700000 | 320 | attempts won | 63.1 (57 to 69) | 75.2 (70 to 81) | +12.1 (7 to 17) | 81.3 (76 to 87) |
| | | | first / second try | 69.0 / 39.7 | 77.6 / 61.9 | +8.6 (3 to 14) / +22 (5 to 39) | 84.2 / 58.6 |
| | | | runs won | 57.2 | 64.4 | +7.2 (4 to 10) | 63.8 |
| 6 | 800000 | 320 | attempts won | 68.6 (61 to 76) | 80.3 (74 to 86) | +11.7 (5 to 18) | 69.1 (62 to 76) |
| | | | first / second try | 74.8 / 36.7 | 81.3 / 73.9 | +6.5 (1 to 12) / +37 (16 to 58) | 73.7 / 47.4 |
| | | | runs won | 39.7 | 44.7 | +5.0 (2 to 8) | 46.9 |
| 8 | 800000 | 480 | attempts won, all first tries | 43.2 (34 to 53) | 69.5 (61 to 78) | +26.3 (17 to 35) | 68.1 (59 to 77) |
| | | | runs won | 10.6 | 17.1 | +6.5 (4 to 9) | 16.0 |

One set of slots says little about the distance between two acts, whose campaigns are not the same: it carries 8 to 12 points of chance either way. With every slot that was played, the tuning's and the reference table's too:
heat 4 (n 640) 76.7 (73 to 81) against act 1's 80.9 (77 to 84), heat 6 (n 960) 71.8 (68 to 76) against 71.1 (67 to 75).
Second tries over all of them: heat 4 38 to 61% (act 1 67), heat 6 36 to 57% (55).

First tries take 9 to 10 turns; act 1's take 8.

**Two, not three (2026-12-27).** Everything above was measured while a stunned hostile planned as if it had two actions: it sprinted all the same, and lost the shot it planned after a move. Mended (`SIGHTLINE_AISTUN=0`), a shocked one shoots or goes one move,
and the shock was worth less: attempts won at heat 8 64.4 to 53.4%, heat 4 74.2 to 69.2. Two guards at the relays instead of three gave it back (67.1 and 73.0); four rounds between two arrivals instead of three did nothing more.
Confirmed on slots 900000 and up, nobody had looked at them, attempts won, act 2 / act 1: heat 0 86.6 / 81.2 (n 160), heat 4 74.4 / 76.9 (320), heat 6 65.3 / 68.9 (320), heat 8 62.7 / 66.9 (480).

**Not solved, not checked.** Nobody played it by hand. The bots do not plan with the shock: they cut when they can, so its use as a weapon is not measured. Heat 5 and 7, a random build and *greedy* were not run. At heat 0 the roof stays about 7 points easier than act 1's finale, as it was.

## 20. Seven ground floors, and the last one comes

Three complaints from act 2 played by hand. Counted in act 2 campaigns, missions 1 to 9, bot *search*, build focus, slots 710000 and 720000, 160 each a heat.

**"The same ground floor": true, in every tower.** There was one deck, LOBBY, mirrored or not. Now there are seven (`Mission.Grounds`), each with another way in, two sides at least, and the stair reachable with any one door shut:

| ground | how it plays | belongs under |
|---|---|---|
| PILLAR HALL | open on three sides, two rows of pillars, no rooms: seen from everywhere | ATRIUM, VAULT |
| LOADING DOCK | blind walls, a gate four tiles wide with crates behind it, small doors for the long way round | PLANT |
| SHOPFRONTS | four shops, a door and windows each, an arcade behind them | OPEN PLAN, ATRIUM |
| BACK ROOMS | a corridor through the middle, shut rooms on both sides | PLANT, BROKEN FLOOR, VAULT |
| SPLIT LOBBY | two halves, one door and glass between them: the stair in one, the ladder outside the other | OFFICES, OPEN PLAN |
| COLONNADE | the house stands on columns, the rooms begin seven tiles in (`=`: street under the house) | OFFICES, BROKEN FLOOR |
| LOBBY | as it was | OFFICES, VAULT |

A campaign shuffles the seven, each mission takes one of two by the floor above it (`GroundOf`): 12 to 16% each, never the same within three missions, a second try gets the other one. The finale keeps the LOBBY, on which its numbers were made.
This came with `Run.MapRule` 2: older campaigns keep their buildings. `SIGHTLINE_GROUNDS=0` starts new ones by rule 1; `SIGHTLINE_GROUND=0` to `6` puts one plan under every tower, to look at it.
The first floor up needed nothing: five decks, 17 to 21% each, never the one of the mission before (rule 1).

**"Hunting one PORTER for four turns": true, and not the PORTER's alone.** In 8% of the won kill missions of the first hundred slots at heat 0, 10% at heat 4, four turns or more began with one hostile left. Section 13 did not help because it moves those
who know nothing, and this one knew: broken, it ran for two turns; then a PORTER kept his wire, and a SNIPER, MEDIC, SPOTTER or PIKEMAN the distance of its class. **Now** (`Game.LastOne`, `SIGHTLINE_LASTCOMES=0`) the only hostile left, where killing is the task,
does not run (its aim stays wild while it is broken), and with nobody in sight it walks to where it last saw or heard somebody. It is told nothing. The banner says THE LAST ONE COMES FOR YOU. The target of a DECAPITATE that is awake and alone does it too; unaware it stays, as before.

| both heats, 640 campaigns | before | after |
|---|---|---|
| turns that begin with one hostile left, a mission that has any: PORTER / others | 2.1 / 2.4 | 1.4 / 1.5 |
| of those missions, four such turns or more | 136 of 833 | 26 of 859 |

**"FIELD CLEARED, upper floors never seen": true, and left.** The floor under the roof is never seen in 28% of the ELIMINATE missions and 47% of the DECAPITATE, where the target is shot from below; HACK and SABOTAGE never leave one out but the roof. It is the price of section 16, where they come down
to the squad, and the last one adds to it: 34 and 46%. Tried: the guards under the roof stay until few are left. Not seen 15% instead of 38, but a turn more in an ELIMINATE and 0.8 more quiet ones (heat 0, 100 campaigns): the empty climb again.

**What it does to the campaign.** Runs won, paired by slot, both switches off against on, 95% intervals. With both off, 40 of 40 campaigns are those of the commit before.

| | n | off | on | change |
|---|---|---|---|---|
| heat 0 | 320 | 73.1 | 78.8 | +5.6 (-1 to 12) |
| heat 4 | 320 | 47.2 | 40.3 | -6.9 (-14 to 0) |
| together | 640 | 60.2 | 59.5 | -0.6 (-5 to 4) |
| heat 4, only the last one | 320 | 47.2 | 46.6 | -0.6 (-7 to 5) |
| heat 4, only the ground floors | 320 | 47.2 | 42.8 | -4.4 (-11 to 2) |

No single plan stands out (missions won 85 to 89% each at heat 4, the LOBBY before 89; PILLAR HALL is the lowest). The drop at heat 4 was measured again on fresh slots
(730000 and 740000, 640 pairs, after the mid-boss and MASTER changes): 43.0 to 41.6%, -1.4 +-4.8. Not confirmed, so nothing was given back.

## 21. Four rooms under the roof, and act 2 played by hand (2026-12-30)

Missions 1 to 7 of one natural campaign at heat 2, through the window, scan layer and post-FX on, by hand. All won.

**"Every tower ends on the same floor": true.** Whatever the task, a building of four floors and more had the VAULT under its roof: missions 4, 5, 6 and 7 in a row, and there the last fight is. Now there are four rooms, and a campaign goes through them in an order of its own (`Mission.VaultOf`): never the same in two buildings running, a second try gets the next one.

| under the roof | what it asks |
|---|---|
| VAULT | a strongroom in the middle, two doors, a corridor round it |
| ARCHIVE | the room on one side behind stacks, and a guard room at its back |
| CONTROL ROOM | glass all round: seen from every side, and seeing it |
| CELL BLOCK | three rooms in a row across the house, into the middle one through the others |

`Run.MapRule` 4: older campaigns keep their buildings, `SIGHTLINE_VAULTS=0` starts new ones by rule 3. The map, the tasks, the hostiles and the finale are as they were.
MAPCHOICETEST counts neighbours with the same room (0), TOWERTEST builds all four.

**Price** (whole act 2 campaigns, focus, paired, slots 1090000 to 1090299): the four rooms against the VAULT alone win 78.3 to 72.0% at heat 0 (+6.3 +-5.5) and 45.3 to 45.0% at heat 4 (+0.3 +-6.1).
Act 1 stands at 77.5 and 47.5 in the table, so nothing was taken back.

## 22. The way out over the roof is held (2026-12-31)

**The complaint:** a STEAL or a HACK in a tower ended as FIELD CLEARED with the task untouched, or the walk over the roof was empty. **Counted** (240 act 2 campaigns, heat 0, missions 3 to 9, bot *newcomer*): the group in the lobby
dies in turn 1.7, the one at the task in turn 6.5. In 39% of the HACKs nobody was left when the terminal was done, half of those before anyone touched it. A STEAL cannot end before the drive is lifted and one pursuer always
comes after it, but in 52% nobody else was left by then. Every second of these buildings has two groups only, so nobody was on the roof, and where somebody was, the fight in the vault woke them through the floor.

**The rule** (`Mission.HoldTheRoof`): the group at the task divides, and half of it, rounded down, waits at the pad. A group that is on the roof anyway holds it. Nobody is added. Neither the terminal's noise nor a fight on the
floor below wakes them: `LinkRange` and `HackNoiseRange` measure tiles and know no floors. An answer group at the task (SHIELD WALL and the like) stays together, so not every roof is held: in the bots' campaigns about six in ten of missions 4 to 6 (mostly by one body) and three in four of missions 7 to 9.

**Tried and measured** (pilot, 240 campaigns each): the lobby's group divides, act 1's rule (a whole group goes up), the task's group divides. The third did most and left the lobby as it is. On fresh slots, paired:

| missions 4 to 9 | before | after | |
|---|---|---|---|
| HACK: undone, or over with the terminal | 41.0% | 19.4% | -21.6 [-27.4, -14.5] |
| HACK: terminal never done | 19.8% | 6.0% | -13.8 [-19.3, -8.1] |
| STEAL: nobody of the force left as the drive is lifted | 64.2% | 37.7% | -26.4 [-35.8, -17.7] |
| both: turns in contact after the task | 1.15 | 2.16 | +1.01 [0.81, 1.22] |
| both: quiet turns a mission | 0.82 | 0.93 | +0.11 [-0.02, 0.24] |

**Price: a beginner's act 2 gets easier**, because the group at the task is met in two halves: bot *greedy* at RECRUIT wins 27.4 to 32.6% (+5.2 [2.2, 8.3], n 800).
The able bot (*focus*, n 240 each) went 72.5 to 70.8% at heat 0, 66.7 to 64.2% at heat 2 and 55.8 to 53.3% at heat 4: -1.7, -2.5, -2.5, each within noise (about +-6). Measured before the merge of the wave 70 shop change.
By hand a STEAL (mission 6) and a HACK (mission 7), both to the end: the HACK's way out took six turns with a choice in most of them; the STEAL's pikeman stood alone and was no danger.
The climb between the lobby and the task is as empty as it was. `SIGHTLINE_WAYTOWER=0` is the old rule, WAYTOWERTEST holds the new one.

## 23. A relay under the cage: built, measured, not in the game (2027-01-01)

**The idea:** the climb between lobby and task is empty (§22), so give one late task a second place on another floor. The task is RESCUE: the most frequent of those that could take one (about 21% of act 2's late towers), the longest (about 11 turns) and the dullest
by hand (mission 9: 26 turns, 9 of them without a decision). For the bots STEAL is the quieter one (2.9 quiet turns against 1.0).

**The rule** (kept as `docs/measurements/floors81/cage-relay.patch`, it applies to 48689779 and is off there without `SIGHTLINE_CAGERELAY=1`): a relay two floors under the cage, not on the ground. Cut once, 1 action: every hostile on the cage's floor and the roof is shocked for two of their turns and awake.
*Keep:* one soldier waits there and cuts it as the others stand at the door, a gun short. *Skip:* everybody goes up, the mission as it was.

**Single missions** (1529 RESCUEs from 312 saved campaigns, slots 1220000 to 1220129 heat 0 and 1220300 to 1220539 heat 4, paired, against *skip*; *now* = the first one there cuts it and goes on):

| | skip | keep | now |
|---|---|---|---|
| won | 94.0% | +1.1 [-0.5, 2.6] | +1.9 [0.6, 3.4] |
| turns | 13.3 | +0.59 [0.39, 0.77] | +0.57 [0.39, 0.76] |
| soldiers fallen | 1.59 | -0.20 [-0.29, -0.10] | -0.37 [-0.45, -0.29] |
| quiet turns | 0.93 | +0.29 [0.20, 0.37] | +0.50 [0.40, 0.59] |

**Whole campaigns** (the bot takes *keep* or *skip* by a hash, relay on against off, n 300 a row, paired):

| heat, slots | off | on | |
|---|---|---|---|
| 0, 1221000 | 87.3% | 84.3% | -3.0 +-1.9 |
| 0, 1221300 | 87.0% | 85.7% | -1.3 +-1.8 |
| 0, both | 87.2% | 85.0% | -2.2 +-1.3 (15 campaigns lost by it, 2 won) |
| 4, 1222000 | 67.7% | 67.7% | 0.0 +-3.1 |

**Why it is not in:** the rule written before the second set was: out if heat 0 is clearly worse, and it is, by two points nobody can explain (the RESCUE itself goes better; the losses come in the missions after it). And two more that count:
the bots' quiet turns went up, not down, and for them the best use is to cut it in passing, which is one more stop on the road and not the choice it was built for.

**What was good:** by hand it did change decisions. Who stays was a real question, and the mission 9 that had nine empty turns had five; told to skip it in another tower, the squad missed it at the door.
One turn of shock was too short (the guards spend it on HUNKER before anybody is there; *keep* then cost 0.8 turns and gave nothing), two is right.
Whoever takes it up again: make cutting early worse than cutting late, for example by letting the shock reach only who is awake.
The first runs were void: a bot acts on the board its squad knows, and a verb that does not open `Truth()` first strikes only the hostiles it has seen.
