# Leftovers: missions that stood still, the watch plan, a sweep that repeats (December 2026)

Instrument: big-board campaign of 10 missions, `SIGHTLINE_BALANCE`, slots paired by number, base `d5459bc7`. ± is one standard error of the paired
difference. `greedy` / `random` / `focus` are the greedy player and the search player with random and with planned picks.

## 1. Missions that ran into the 51-turn cap

Restore flags: `SIGHTLINE_LEASHROOM=0`, `SIGHTLINE_HOLDSEARCH=0`, `SIGHTLINE_BOTUNSTICK=0`. `SIGHTLINE_STALLDUMP=n` prints the board of a mission that reaches
turn n; a batch of one campaign at the slot plays the stall again exactly. All arms here with `SIGHTLINE_BOTWATCH=0`, so section 2 is not in the numbers.

| slots | cells | campaigns | base | after | wins, after - before | missions of 25 turns and more |
|---|---|---|---|---|---|---|
| 8000-8319, where the thirteen were found | greedy RECRUIT, 0, 4, 8; random 0, 4; focus 0, 4, 8 | 2880 | **13** | **0** | +1.3 ± 0.5 | 27 -> 10 |
| 10000-10159, two causes found here | greedy, random, focus at 0 and 4 | 960 | **7** | **0** | +0.2 ± 0.9 | 21 -> 10 |
| 12000-12159, never played before | the same | 960 | not run | **0** | | |

Zero of 960 on the last row still allows a rate of up to 0.3% (95%). The old tree had 0.5 to 0.7%. The bots got a few wins back that a cap had taken, so
later measurements need a fresh baseline.

What was wrong, with every slot that hit the cap before or during this work:

| cause | whose | slots | could it happen to a player? |
|---|---|---|---|
| hostiles on the ground of a DEFEND never looked for a hidden defender who contested it | game | 8073 | yes: a free stall, the count stands still |
| the captive is the cork of a dead end | game | 8010, 8306, 8166, 8140 | yes; it moves when the soldier does |
| the same with a hostile on the only road further on | game | 10109 | **yes, and without a way out**: the soldier is shut in |
| the captive stays out of the zone while any hostile anywhere is on watch | game | 8194, 8124 | yes, until the watcher is dead |
| the captive has nobody to walk to when the front soldier stands walled in by the squad | game | 10139 | yes; moving a soldier ends it |
| the squad stands in the entrance of its own zone | bot | 8189 (greedy, focus), 8209, 8090 | no |
| pacing between cover, or back up a hill after every look | bot | 8128, 8284, 8285, 167 (armor plan) | no |

8090, 167, 10109 and 10139 were not among the thirteen: they came up while the first fixes were measured, the last two on fresh slots. That is why the
last row of the table uses slots nobody had played before.

Seen by reading, not changed: with every hostile dead and no clock (EVAC, RESCUE, STEAL) a squad with a corpsman can wait and patch itself, 4 HP
every third round. HP carry over to the next mission.

## 2. Is the WATCH plan weak, or do the bots use overwatch badly?

**The plan is weak.** The search player gave every watch the same price (1.6 points). Now it takes the way each hostile it knows of would walk to the squad and
prices the shot at the first tile of that way the watcher covers, wide or one lane (`src/Game.BotWatch.cs`, fog view only; `SIGHTLINE_BOTWATCH=0` = before).

Quality of the watches with the watch plan, heat 4, slots 0-319 (`SIGHTLINE_WATCHLOG=1`):

| | watches | fired | hit, of those fired |
|---|---|---|---|
| old price | 11172 | 52% | 85% |
| new price | 10913 | 73% | 87% |

The price predicts what happens: watches it gave a chance of 20-40 / 40-60 / 60-80 / 80-100% fired in 58 / 65 / 70 / 79% of cases, so it is too
modest at the low end and right in the order.

Wins at heat 4 (n = 320 a cell; plans and method of `builds-2026-12`):

| plan | slots 0-319, old price | new price | new - old | lead over random picks, new |
|---|---|---|---|---|
| random picks | 35.6% | 34.1% | -1.6 ± 3.3 | |
| focus | 62.2% | 66.2% | +4.1 ± 3.1 | +32.2 ± 3.2 |
| KILL | 62.8% | 66.9% | +4.1 ± 3.1 | +32.8 ± 3.2 |
| ARMOR | 70.6% | 72.2% | +1.6 ± 3.0 | +38.1 ± 3.3 |
| MARK | 60.0% | 58.1% | -1.9 ± 3.3 | +24.1 ± 3.3 |
| **WATCH** | 43.1% | 45.6% | +2.5 ± 3.4 | **+11.6 ± 3.2** |

Fresh slots 11000-11319: random 38.4%, KILL 67.5%, WATCH 47.2% with the new price and 51.2% with the old (-4.1 ± 3.2). WATCH leads random by +8.8 ± 3.3 and trails KILL by
20.3 ± 2.9. So far better watches (52% to 73% fired) bought no wins: over both sets the change is -0.8 ± 2.3. The new price stays on because it is the
right description of a watch, not because it wins more; nobody should expect a stronger bot from it.

**Why it is weak.** REFLEXES, GUARDIAN and SENTINEL buy aim on a reaction, and a reaction already hits 85 times in 100 without the plan (87 with it). A squad
that shoots on its own turn chooses the target and the moment; the watcher gets one shot at whoever comes first.

**Proposal, not shipped.** Two prototypes of one change each, WATCH plan, slots 0-319, same bot, paired:

| REFLEXES ... | WATCH wins | against WATCH as it is | against KILL |
|---|---|---|---|
| as it is (+75 aim on a reaction) | 45.6% | | -21.2 |
| **also gives a second reaction shot each round** | 48.8% | +3.1 ± 1.8 | -18.1 ± 3.1 |
| and GUARDIAN: also +3 damage on a reaction | 48.4% | +2.8 ± 2.4 | -18.4 ± 3.1 |

If one is wanted, take the second shot: it is a rule a player can see and it replaces aim that is wasted. It is worth about three points, not confirmed on fresh slots, and it does not
make WATCH a match for KILL. No small number will; the line needs something to do on the squad's own turn.

## 3. Self-tests

- 34 self-tests ask the clock for seeds. With `SIGHTLINE_TESTSEED=1` twice, every one of the 34 printed the same output to the letter; under 1, 2 and 3 all pass.
- **AIGUNSTEST** (limit 0.75 of the control): eight blocks of 120 boards gave 0.63 to 0.76, two of eight over the limit. It reads 960 boards now: 0.70.
- **GARRISONTEST**: of six blocks of 30 seeds three failed (cover 0.898 and 0.899 against 0.90; depth 0.357 and 0.359 against 0.36). It reads 90 seeds now, 2880 boards: cover 0.912, depth
  0.363. **The margin is still thin and more samples do not widen it**: the true depth sits on the limit. It is the late campaign, not the
  garrison: with `SIGHTLINE_LATE=0` the same boards read 0.413 to 0.419, all of the difference in missions 3 and 5 (0.28 against 0.41 and 0.37), which now start with fewer
  hostiles. A later change to those missions will trip this test without having broken a garrison.
