# ACTS: act 2, the record of a rejected core rule

**THE BAIT IS REJECTED. Do not build it.** Act 2 has no core rule. Two were found and measured (THE CHOIR, THE BAIT) and both failed. Act 2 was built from content on
act 1's rules instead: the towers (`docs/TOWER.md`), reached as §4 says. (§5 is gone; the other sections keep the numbers of the first spec.)

What still holds and can be used: §4 (the door, as built), §6 (how to test a rule), §7 (what act 1's skills are worth), §8 (every arm).

Settled before this document (DESIGN §6.6): an act is a run of 10 missions, winning act 1 opens act 2 as a starting option, act 2 is a fresh run, soldiers retire, no bodies added.
All numbers: throwaway prototypes on `d5459bc7`, never committed. ± is one standard error. **[probe]** = measured, **(guess)** = not, **[argument]** = an opinion about fun, which no bot can measure.

## 0. The result, plainly

1. **The first version failed a control.** It passed its bar: a bot that planned for the rule beat an honest one that did not by +20.6 ±3.3. But a bot that picks the last attacker **at random**
   wins as often as the planner (planner minus random -0.9 ±3.5). Who attacks last is worth nothing.
2. **One rework round was allowed and it failed too.** The best variant, a bait that cannot move until somebody else attacks, beat the unaware bot by +30.3 ±3.0, but the simple habit "the soldier
   furthest away attacks last" by only +4.7 ±2.4 on fresh slots (n = 640). The bar was 8. At heat 0 random does as well as the plan.
3. The search stopped there, as agreed beforehand.

## 1. What THE BAIT was

Every awake hostile fights only the soldier who made the squad's last attack, wherever they stand, until another soldier attacks. A hit on that soldier, the bait, does 6 more damage (2 in mission 1, 4 in mission 2).
Overwatch already set and blasts still hit anybody.

## 2. Why it looked good and was not

The first spec said that the question every turn is who attacks last, and where they stand. **The control disproves that.** The rule asks for one habit: hold one attacker back, any one, and everybody else is
free. That habit is worth about 20 points, is learned once and is never a decision again. The first round had seen the sign, "healthiest last" within 4.5 ±2.4 points of the planner, and explained it as a
weak point instead of running the random control.

ROOTED makes the tile of the last shot matter, and there the pick is worth something at heat 4. It also makes the unaware bot lose much more (16.2% wins, down from 25.9 on other slots): the rule grew harsher faster than it grew deeper.

## 3. What this means for act 2

- Build it from content: bodies that ask new questions, places, a boss, with act 1's rules and curve.
- Nothing in this file shows that content will feel different. It has to be judged by playing.
- **Decided (2026-12-25): act 2 goes UP.** Its identity is the place: a smaller footprint with a tall building, towards the six floors
  the owner asked for (DESIGN §6.6, point 2). Act 1 is fought across a landscape, act 2 through a building, floor by floor. New bodies
  are chosen because they ask a question about floors, and the boss lives at the top or comes down from it. No rule of the game is replaced.
- **How it is judged:** by the picture and by play first (can a person see who is on which floor, and reach it without fighting the
  camera), then by what the bots can show: no soft lock, no stalemate, a win rate inside act 1's curve, and fights that really happen
  above the ground floor. Not by a gap between two bots.
- ROOTED could serve as the trick of a single body or a boss phase, where one lesson is enough. (guess)
- The first spec's faction, new bodies, finale, doctrines and texts hung on the rule and are gone from this file. They are in git at `691b64b8`.

## 4. The door: unlocking, screens, saves (built)

Act 2 is act 1's factions, bosses and bodies plus the PORTER, in towers (`docs/TOWER.md`). It has no faction of its own, so no map is restamped.
Code: `src/Acts.cs` (the table), `src/Game.Acts.cs` (the choice), `src/SaveGame.cs`, `Hud.DrawActRow`. `SIGHTLINE_ACTDOOR=0` takes the door away.

### 4.1 Unlocking

`SaveGame.ActsOpen()`: act 2 is open when `TotalWins > 0` or the heat ceiling is above 0 (only a win raises it; it covers profiles older than `TotalWins`).
**Not** by `LoadBestHeatWon() >= 0`: that is 0 for a profile that has never won. Any rung counts, RECRUIT included. Nothing is stored for it, so old profiles need
no migration. Each later act opens with a win in the act before it.

| screen | what it shows |
|---|---|
| title | an ACT row above the DIFFICULTY card, by click or Up/Down. A locked act has a padlock and `ACT 2: win a run to open it`. Default: the last act played |
| win card, first time | `ACT 2 IS OPEN`, one line about the act, and START ACT 2, which goes to its draft |
| draft, barracks map, CONTINUE, end cards | the act is named |
| map, pointing at a mission | `BUILDING OF 3 FLOORS`, `TOWER OF n FLOORS` or `NO TOWER HERE` (act 2) |
| briefing | mission 1 of act 2 opens with `THIS ACT GOES UP`, mission 2 with `THREE FLOORS`, then where the task and the way out are; from mission 3 on `THE TOWER` |
| war room | wins, runs and best per act once a second act is open |
| manual | THE TOWER and the PORTER are listed only when act 2 is open or being played |

SKIRMISH, DAILY, LAST STAND and the training are always act 1. Missions 1 and 2 of act 2 are in a building of three floors
(`docs/TOWER.md` §12; `SIGHTLINE_ACT2OPENING=0` puts them back on 18x11). DEFEND has no tower: at mission 2 it is act 1's 18x11 board, later a big one.

### 4.2 The saves

The act belongs to the run: `Run.Act`. `SIGHTLINE_ACT=2` is the developer override: headless it makes every fight act 2, in the
player's game it only makes a new run act 2, locked or not. `Run.GenerateMap` is untouched.

| what | how | old files and old builds |
|---|---|---|
| `RunDto` | appended `Act`, written only for act 2 and later | missing = act 1 |
| schema of `save.json` | act 1 is still written as 2, with the same bytes; act 2 as 3 | a build from before the door moves an act 2 run to `save.json.bak` instead of playing it as act 1 |
| a run from the future (schema above 3, or an unknown act) | moved to `save.json.bak`, and the title says so | |
| `MetaDto` | appended `LastAct` and `Acts`, a row `{Act, Runs, Wins, Best, MaxHeat, HeatWonEnc}` for each later act played; not written before that. `TotalRuns` and `TotalWins` count all acts; `BestMissions`, `MaxHeat` and `BestHeatWon` are act 1's | an older build still reads the profile, after copying it to `meta.json.bak`, and drops the two new fields when it writes |
| mission snapshot | `Run.Act` changed the data layout once | a mission saved by an older build starts over; the campaign is kept |

### 4.3 Heat

The same table (`src/Heat.cs`), a rung of its own per act, starting at 0; RECRUIT is always there. The loss streak is one number for all acts and helps as in act 1.
War room unlocks that ask for a heat take the best of all acts.

### 4.4 Acts 3 and 4

One row in `Acts.All`: number, title line, win card line, towers or not, `Hidden`. A hidden act is not named before it is open. No screen may show how many acts there are.

### 4.5 Tests and bots

SAVETEST and METATEST hold the rules above (also two runs of different acts in one process); FITTEST stages the four new screens. `SIGHTLINE_BOTACT=2` gives a bot a profile
with act 2 open and act 2 chosen on the title, so a balance round goes through the door and not through `SIGHTLINE_ACT`.
The eight biomes of act 1 keep their places: a ninth in `Biome.All` would move the `% All.Length` in `Biome.For` and with it act 1's boards. New places need a list of their own.

## 6. How to test a rule: the lessons

1. **Always run a random-choice control.** Same code, same habit, only the choice drawn at random. If it wins as often as the planner, the rule holds a lesson and no decision.
2. **Then run every simple habit a player would fall into**, played competently, and compare the planner with the best of them.
3. **Price every action truthfully for the comparison bot.** Three gaps here came from a bot kept from a true price: +31.9 (THE CHOIR), +20.0 (THE BAIT at +3), +41.9 (THE RISEN).
4. **A large gap over an unaware bot measures how much the rule punishes**, not how much there is to think about.
5. **Confirm on fresh slots.** A pick among several variants flatters the winner. ROOTED's lead over random was +13.1 on the first 160 slots, +8.1 on 320 and +4.8 ±2.5 on 640 fresh ones.

## 7. The yardstick: what act 1's own skills are worth

Act 1, heat 4, search bot, focused build, slots 20000 to 20159, n = 160 pairs. One skill at a time is taken out of what the bot plans with; the game is unchanged.

| blind to | wins | difference |
|---|---|---|
| nothing (2 stalemates; 7.2 turns a mission) | 61.9 | |
| shooting, then ducking | 47.5 | **-14.4 ±4.8** |
| the value of finishing a kill | 58.1 | -3.8 ±5.1 |
| its own cover | 59.4 | -2.5 ±4.9 |
| the target's cover from another tile (flanking) | 60.6 | -1.2 ±3.9 |
| progress to the objective | 60.6 | -1.2 ±5.0 |
| the worth of overwatch | 60.6 | -1.2 ±4.3 |
| the enemy's return fire, all of it | 63.1 | +1.2 ±5.2 |
| waking pods | 63.8 | +1.9 ±2.7 |
| moving at all when it already has a shot | 63.8 | +1.9 ±4.7 |
| the seven of these that are weights: return fire, cover, flanking, waking, kills, objective, overwatch | 47.5 | -14.4 ±5.0 |
| everything: the greedy bot | 10.0 | -51.9 ±4.5 |
| everything: march and shoot | 0.0 | -61.9 ±3.9 |

Read: **20 points is more than any single act 1 skill tested is worth**, so the bar is high, and a gap of that size is not proof of depth (§8.0). Skills cover for one another, so single differences understate them. Limits: only the search is blinded, the greedy routines
it falls back on are not; and the bot blind to ducking still fears the return fire, so part of its loss is timidity.

## 8. The concepts and every arm

Six concepts were written down. The shares marked [probe] are measured, the others are (guess).

| concept | act 1 habit it breaks | why it cannot be sidestepped | bites on | fate |
|---|---|---|---|---|
| **THE BAIT**: they fight only the last attacker | best shot first, then all duck | every attack names one | 73% of turns [probe] | prototyped twice, **rejected**: §8.0 |
| THE RISEN: the fallen get up unless a soldier reaches the body | kill from cover and stay there | every kill leaves a body | 18 to 31% of turns for the aware bot, 39 to 58% for one that ignores it [probe] | prototyped, rejected: a chore |
| THE HEIR: a dying hostile passes its strength to the nearest one that sees it | focus fire, one at a time | somebody always dies first | most kills | not prototyped: ends as more health |
| THE ECHO: every tile a soldier ends a turn on is shelled a round later | one good piece of cover | everybody ends somewhere | every turn | not prototyped: a bot with true prices steps off by itself, so little planning |
| THE TIDE: dead signal eats the board from the landing side | bait a pod and wait | it does not stop | every turn | not prototyped: a clock on board size, which is not a lever |
| THE RETURN SHOT: each attack is answered at once by one hostile that sees it | a free turn for the whole squad | every attack | most turns | not prototyped: the whole cost sits in the price of the shot |

**Three bots.** *Aware* plans with the rule. *Strict unaware* sees the true price of each action as if the turn ended there, including what an
attack takes off the others, and does not plan the order. *Loose unaware* (THE RISEN only) reaches bodies by accident and gives that no value. The 20-point bar is judged on the strict one.

### 8.0 The control and the rework: every arm

**Control on the first spec** (+2/+4/+6, no trade; fresh slots 70000 to 70319, heat 4, n = 320). Each habit uses the same code for tiles, shots and ducking as the planner. Only the pick of the
last attacker differs.

| who attacks last | wins | planner minus this |
|---|---|---|
| the planner's pick | 46.6 | |
| **anybody, at random** | 47.5 | **-0.9 ±3.5** |
| the healthiest | 47.5 | -0.9 ±3.6 |
| the frailest | 41.2 | +5.3 ±3.5 |
| nobody is held back: strict unaware | 25.9 | +20.6 ±3.3 |

Random minus strict unaware: +21.6 ±3.3. The whole gap is the habit of holding one attacker back.

**The rework.** Bar, fixed before testing, heat 4, fresh slots, both needed: (A) planner minus strict unaware at least 20, n >= 320; (B) planner minus the **best simple habit** at least 8, n >= 640.
The core stayed: they fight only the last attacker. A second planner was written for it. For every soldier it compares the full value of their best shot and end tile as the bait
with the same as a free soldier, and picks the one who loses least.

Exploration, slots 20000 on, wins in percent:

| variant | planner | unaware | random | healthiest | other habits | n |
|---|---|---|---|---|---|---|
| unchanged rule, second planner | 46.9 | | 46.2 | 43.8 | | 160 |
| ROOTED for the turn: the bait cannot move for the rest of its turn | 43.1 | 9.4 | 40.0 | 38.1 | | 160 |
| **ROOTED until somebody else attacks** (freed after 3 rounds without an attack, or when nobody is awake) | 46.2 | 12.8 | 38.1 | 35.3 | furthest 39.7, least exposed 35.9 | 320 |
| the same, first half of those slots | 48.8 | 12.5 | 35.6 | 36.2 | weakest gun 44.4, not last turn's bait: healthiest 39.4, random 36.2; always the same 38.1, frailest 34.4, nearest 31.2 | 160 |
| the same, planner fears exposure 1.6 times as much | 40.6 | | | | | 320 |
| STARE: +3 damage for each round in a row on one soldier | 46.6 | 28.8 | 41.6 | 42.2 | not last turn's bait 42.8; first half only (planner 50.6): least exposed 46.2, furthest 43.8 | 320 |
| the same, planner fears exposure 1.6 times as much | 47.5 | | | | | 320 |
| STARE with +6 | 46.9 | | 40.0 | | not last turn's bait 41.2 | 160 |
| ROOTED until somebody else attacks, and STARE +3 | 38.8 | 15.6 | 35.0 | 32.5 | | 160 |
| LATCH: after a hit on the bait the next attack does not move it | 48.1 | 25.0 | 43.8 | 48.8 | | 160 |

One standard error of a difference is 4 to 5 points at n = 160 and 3 to 3.6 at n = 320. No variant reached +8 over its best habit even here: ROOTED +6.6 over the furthest
(n = 320) and +4.4 over the weakest gun (n = 160), STARE +3.8 over the rotation.

**ROOTED until somebody else attacks was the one finalist**, frozen and run once on slots never used before:

| fresh slots | planner | against | difference | n |
|---|---|---|---|---|
| heat 4 (90000) | 46.6 | strict unaware 16.2 | **A: +30.3 ±3.0, passed** | 320 |
| heat 4 (90000) | 44.5 | furthest away 39.8 | **B: +4.7 ±2.4, failed** | 640 |
| heat 4 (90000) | 44.5 | weakest gun 38.0 | +6.6 ±2.4 | 640 |
| heat 4 (90000) | 44.5 | random 39.7 | +4.8 ±2.5 | 640 |
| heat 0 (92000), target 70 to 90 | 77.5 | strict unaware 46.2 | +31.2 ±4.7 | 160 |
| heat 0 (92000) | 77.5 | random 78.8 | -1.2 ±4.1 | 160 |
| heat 0 (92000) | 77.5 | weakest gun 76.2 | +1.2 ±4.2 | 160 |

Stalemates at heat 4: planner 1 of 640, furthest 4, weakest gun 4, unaware 3 of 320. Turns per mission: planner 7.2. The other habits were not run on the fresh slots: one habit within 8 points is enough to fail.
There is a small real choice in ROOTED at heat 4. At heat 0, where everybody would start the act, there is none.

### 8.1 THE BAIT, first round, all arms, heat 4 unless named

"Aware" here is the first planner: it leaves the attack to the soldier with the least exposed place to end the turn. "As specified" means the first spec: +2/+4/+6, no trade.

"Trade" = late HP and answers off. Pairs by slot. Exploration = slots 20000 on; fresh = slots used by no earlier arm.

| arm | aware | unaware | gap | n |
|---|---|---|---|---|
| +0 damage | 86.2 | 82.5 | +3.8 ±4.0 | 160 |
| +3, **wrong prices**: the unaware bot did not see the +3 on its own next attack | 62.5 | 42.5 | ~~+20.0 ±6.0~~ void | 80 |
| +3, damage priced right | 52.5 | 51.2 | +1.2 ±5.8 | 80 |
| +5, the same | 51.2 | 31.9 | +19.4 ±4.8 | 160 |
| +8, the same | 36.2 | 8.8 | +27.5 ±6.2 | 80 |
| *all arms below: two more mispricings of the unaware bot removed* | | | | |
| double damage | 66.2 | 51.2 | +15.0 ±4.9 | 160 |
| triple damage | 53.8 | 34.4 | +19.4 ±4.6 | 160 |
| +6 | 50.6 | 29.4 | +21.2 ±4.5 | 160 |
| +8 | 46.2 | 23.1 | +23.1 ±4.5 | 160 |
| triple, trade | 74.4 | 51.2 | +23.1 ±4.8 | 160 |
| +8, trade | 73.1 | 46.2 | +26.9 ±5.1 | 160 |
| +6, trade | 74.4 | 48.1 | +26.2 ±4.9 | 160 |
| **fresh 40000**: +6, trade | 76.2 | 50.6 | **+25.6 ±3.4** | 320 |
| the same, heat 0 | 88.1 | 74.4 | +13.8 ±3.9 | 160 |
| **fresh 50000**: +2/+4/+6, trade | 71.9 | 49.7 | **+22.2 ±3.5** | 320 |
| the same, heat 0 | 87.5 | 86.2 | +1.2 ±3.4 | 160 |
| fresh 60000: +6, no trade, heat 0 | 83.8 | 66.2 | +17.5 ±4.5 | 160 |
| fresh 60000: **as specified (+2/+4/+6, no trade)**, heat 0 | 85.6 | 70.6 | +15.0 ±4.2 | 160 |
| **fresh 70000: as specified** | 46.6 | 25.9 | **+20.6 ±3.3** | 320 |

Three versions were confirmed on fresh slots because the spec changed twice, after the heat 0 results; all three passed that bar. None had been tested against a random pick.

"Healthiest last" against strict unaware, fresh: +15.9 ±3.5 (40000, n = 320), +27.5 ±4.9 (50000, n = 160), +21.6 (70000, n = 320). Exploration: +3 +3.8 (n = 80,
before the last price fixes), double +10.0 ±4.7, +6 +15.6 ±4.3, +6 with trade +25.0 ±5.2 (n = 160 each). Aware against healthiest last: +9.7 ±3.3, -3.8 ±4.3 and, with all 320 slots, -0.9 ±3.6 for the spec's own numbers.

- **The rule changes the chosen action** in 32% of decisions and on 53% of turns (40 campaigns, +6 with trade).
- **Turns per mission**: aware 7.1, unaware 7.7, act 1 7.4.
- **Stalemates**: as specified 1 of 320 in each arm at heat 4, 2 of 160 in each at heat 0. Worst fresh arm: 4 of 320 (50000, aware).
- Trade without the rule: 68.8, act 1 on the same slots 58.8 (n = 160). The greedy bot in act 2: 8.8 (n = 80).

### 8.2 THE RISEN, all arms, heat 4, exploration slots only

A fallen hostile stands up unless a soldier gets there. Reach 0 = onto the tile, 1 = next to it. Fuse 1 = by the end of the next turn, 0 = by the end of
this one. *Stepper* = strict unaware: the true value of stepping on a body, no plan. *Reflex* = always send the nearest soldier.

| variant | aware | stepper | reflex | loose unaware | n |
|---|---|---|---|---|---|
| reach 1, fuse 1, full HP | 48.1 | | 48.8 | 6.2 | 160 |
| reach 0, fuse 1, full HP | 38.8 | | 33.8 | 1.9 | 160 |
| reach 0, fuse 1, half HP | 40.0 | 35.0 | 45.0 | 5.0 | 80 |
| reach 0, fuse 0, full HP | 12.5 | 10.0 | 11.2 | 0.0 | 80 |
| reach 0, fuse 0, half HP | 25.0 | 8.8 | 15.0 | 0.0 | 80 |
| the same, four other planners | 20.0, 23.8, 25.0, 21.2 | 8.8 | | | 80 |
| reach 0, fuse 0, half HP, trade | 30.0 | 22.5 | 26.2 | 0.0 (2.5 with a true kill price) | 80 |
| reach 1, fuse 0, half HP, trade | 36.2 | 42.5 | 37.5 | 5.0 | 80 |

Against the loose bot this passes the bar twice over (+41.9 ±4.1 in the first row). It was still rejected: a reflex does as well as a plan, so the 42 points are the price
of not doing a chore. Best gap against the strict bot: +16.2 ±5.2, and +7.5 ±6.1 once the act was made winnable.

### 8.3 Tried and rejected

| concept | true number | why it fell |
|---|---|---|
| **THE CHOIR**: hostiles joined by beams take 1 damage, a runner snaps the beam | heat 0 +7.8 ±2.5 (n = 320), heat 4 +10.0 ±4.2 (n = 160). Reach 9 and 14 at heat 4: +8.1 and +12.5 ±4.4 to 4.9. +2/+3 damage on snapped hostiles: no gain. The first claim, +31.9, compared with a bot that believed it did full damage | beams on 15% (heat 0) to 35% of turns, and the squad shoots the unjoined ones |
| THE RISEN | §8.2 | upkeep, not a decision |
| **THE BAIT** and its rework | §8.0 | choosing who is worth nothing in the first version, 4.7 points in the best rework |
| THE BAIT at +0 and +3 | +3.8 ±4.0, +1.2 ±5.8 | the stakes must hurt |
| THE BAIT with the trade | passed at heat 4, +1.2 ±3.4 at heat 0 | too easy where players start |

THE CHOIR's row was measured by an earlier session and is quoted, not repeated. The lessons are in §6.

### 8.4 Not checked

Fun. Heat 2, 6 and 8, RECRUIT, random builds, single classes. Anything on the tree after `d5459bc7`. The probe kept the bait by name, so two soldiers with one name would both have counted. The planners look one
step ahead: a person may find more in ROOTED than they do, and nothing here shows it.
