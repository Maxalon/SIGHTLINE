# The ladder (December 2026)

Program item 7 (c) and (d). Instrument: big-board campaign of 10 missions, `SIGHTLINE_BALANCE`, slots paired by number. Base `7829307a`.

## Targets, written before the first number of this round was read

The rules are the owner's: an inexperienced first run usually loses but can win; heat and mission number own difficulty; never bodies for
area; no slog. The players are bots: `greedy` stands for a player who knows the verbs and nothing else, `search` with random picks for one
who fights well and does not plan, `search` with focused picks for the planner.

| | target | why this number |
|---|---|---|
| T1 first run | greedy at heat 0: 25 to 40%. greedy at RECRUIT, where a new profile starts: above heat 0 and at most 50% | "usually loses" is under a half, "can win" is at least one in four |
| T2 planner at heat 0 | focus 70 to 85%, random 55 to 70% | often, not almost always |
| T3 every step | each heat from 1 to 8 costs the search player (both builds pooled, n = 640) 4 to 14 points | under 4 cannot be told from nothing at this n, over 14 is two steps in one |
| T4 the top | focus at heat 8: 10 to 25% | one in four to one in ten is a goal, less is a wall |
| T5 objectives | first-try wins in missions 3 to 9, search pooled: every objective within 10 points of the mean of its heat, at heats 0, 4 and 8 | an objective costs a run at most twice in ten missions; 10 points is about 5 points of campaign |
| T6 finale | 7 to 11 turns on average for the planner, first try 75 to 92% at heats 0 and 4 | an ordinary late mission takes 8 to 9; a finale should not be the shortest |
| T7 no slog | no mission number more than 15% longer than on the base tree, for any player at heats 0 and 4, the finale excepted | the brief |
| T8 plans | focus minus random at least +8 at heat 0 and +16 at heat 4 | the shipped +10 and +20, less one standard error |

## Result against the targets

| | reached | |
|---|---|---|
| T1 | yes | greedy at heat 0 29.4%, at RECRUIT 41.6% (was 60; RECRUIT's lighter opposition now ends after mission 6) |
| T2 | yes | focus 79.4%, random 66.9% |
| T3 | seven of eight | heat 3 costs 3.3 +-2.2, just under the 4; the others 5.6 to 10.6 |
| T4 | yes | focus 18.1%, random 5.3%. Greedy: 0 of 320 |
| T5 | heats 0 and 4 yes, heat 8 no | at heat 8 STEAL is 13 under the mean (was 23), SABOTAGE 11 over |
| T6 | length yes, first try no | the planner takes 7.3 (heat 0) and 8.3 turns (heat 4), was 5.0 and 5.4. They still win it at the first try 100% and 96% of the time; random picks 95% and 75%, greedy 84% and 61% |
| T7 | yes | worst: focus, mission 8 at heat 4, +12% on paired slots; the whole run +0.1 to +0.3 turns a mission |
| T8 | yes | +12.5 +-2.8 at heat 0, +30.6 +-3.2 at heat 4 |

## The ladder before and after, wins in %

`+-` is one standard error. "Step" is paired by slot, both planners pooled. Before: slots 3000 to 3159. After: slots 4000 to 4319, never used to
tune, except RECRUIT (random and focus 4000 to 4159) and heats 4 and 5, below.

| heat | greedy before | after | random before | after | focus before | after | step before | after | focus - random after |
|---|---|---|---|---|---|---|---|---|---|
| RECRUIT | 60.0 +-3.9 | 41.6 +-2.8 | 88.1 | 81.2 +-3.1 | 96.2 | 90.0 +-2.4 | | | +8.8 |
| 0 | 33.8 +-3.7 | 29.4 +-2.5 | 65.0 +-3.8 | 66.9 +-2.6 | 80.0 +-3.2 | 79.4 +-2.3 | | | +12.5 +-2.8 |
| 1 | 25.6 | 20.3 | 66.2 | 60.6 | 71.9 | 74.4 | -3.4 +-2.9 | -5.6 +-1.8 | +13.8 |
| 2 | 15.6 | 14.1 | 50.6 | 51.2 | 73.1 | 72.5 | -7.2 | -5.6 +-1.9 | +21.2 |
| 3 | 8.8 | 10.6 | 31.2 | 48.8 | 57.5 | 68.4 | -17.5 | -3.3 +-2.2 | +19.7 |
| 4 | 3.8 | 6.9 | 33.8 | 36.6 | 50.6 | 67.2 | -2.2 | -10.5 +-2.2 | +30.6 +-3.2 |
| 5 | 3.8 | 5.3 | 26.9 | 28.7 | 48.8 | 60.0 | -4.4 | -7.5 +-2.4 | +31.2 |
| 6 | 0.6 | 1.6 | 11.2 | 18.8 | 33.1 | 45.9 | -15.6 | -6.2 +-2.3 | +27.2 |
| 7 | 0.0 | 0.3 | 2.5 | 11.9 | 6.2 | 31.6 | -17.8 | -10.6 +-2.0 | +19.7 |
| 8 | 0.0 | 0.0 | 0.0 | 5.3 +-1.3 | 2.5 +-1.2 | 18.1 +-2.2 | -3.1 | -10.0 +-1.6 | +12.8 |

**Heats 4 and 5.** The first confirmation (4000 to 4319) had steps of -5.6 at 4 and -14.4 at 5, so one HP of rung 5 moved to rung 4. That is a decision
taken on those slots, so heats 3, 4 and 5 were run again on 5000 to 5319: 62.3, 51.9 and 44.4 pooled. The rows for 4 and 5 are from there (greedy at 5 is
from before the move). Heats 5 to 8 add up to the same numbers as before the move, so 5 has two samples, 38.6 and 44.4. The level of
4000 to 4319 is 53.0 at heat 4 before the move. Step 6 is taken inside 4000 to 4319; from 44.4 it would read larger.

The base tree on the fresh slots, n = 320: heat 0 29.4 / 65.0 / 77.2, heat 4 6.6 / 31.9 / 53.4, heat 8 0.0 / 0.3 / 1.6 (greedy / random / focus).

## First-try wins by objective, missions 3 to 9, points against the mean of the heat

Both planners, slots 4000 to 4319 (heat 4 after: 5000 to 5319).

| heat | mean | Decapitate | Defend | Eliminate | Hack | Rescue | Sabotage | Steal |
|---|---|---|---|---|---|---|---|---|
| 0 before | 95.1 | +2 | -1 | +1 | 0 | +1 | +3 | -6 |
| 0 after | 94.5 | +1 | -1 | +2 | 0 | +1 | +2 | -5 |
| 4 before | 86.5 | +4 | -2 | +6 | +3 | -5 | +9 | -9 |
| 4 after | 85.8 | +4 | -5 | +3 | +1 | -3 | +8 | -1 |
| 6 after | 78.9 | +1 | -5 | +8 | -1 | +1 | +9 | -10 |
| 8 before | 44.3 | +7 | -7 | +6 | -1 | +6 | +12 | -23 |
| 8 after | 70.2 | +6 | -5 | +3 | -4 | +2 | +11 | -13 |

## Turns by mission number

| | m1 | m2 | m3 | m4 | m5 | m6 | m7 | m8 | m9 | m10 | all |
|---|---|---|---|---|---|---|---|---|---|---|---|
| heat 0 greedy before | 3.4 | 5.4 | 7.9 | 7.2 | 7.5 | 7.7 | 8.8 | 8.3 | 8.9 | 8.2 | 7.03 |
| after | 3.4 | 5.4 | 8.0 | 7.2 | 7.5 | 7.7 | 8.7 | 8.4 | 8.8 | 9.7 | 7.14 |
| heat 0 random before | 3.5 | 5.5 | 7.8 | 7.2 | 7.2 | 7.4 | 9.0 | 8.3 | 9.0 | 5.8 | 6.95 |
| after | 3.5 | 5.5 | 7.8 | 7.2 | 7.2 | 7.4 | 9.1 | 8.5 | 9.0 | 8.1 | 7.22 |
| heat 0 focus before | 3.5 | 5.5 | 7.5 | 7.0 | 7.3 | 6.8 | 7.5 | 7.2 | 7.5 | 5.0 | 6.38 |
| after | 3.5 | 5.5 | 7.5 | 7.0 | 7.3 | 6.9 | 7.4 | 7.3 | 7.5 | 7.3 | 6.63 |
| heat 4 greedy before | 3.3 | 5.5 | 8.3 | 7.7 | 8.0 | 8.2 | 8.8 | 7.8 | 8.7 | 8.0 | 6.87 |
| after | 3.3 | 5.7 | 7.8 | 7.9 | 8.1 | 8.2 | 8.7 | 8.5 | 8.7 | 10.3 | 7.12 |
| heat 4 random before | 3.6 | 6.0 | 9.1 | 8.4 | 8.2 | 8.3 | 10.0 | 9.5 | 9.6 | 7.0 | 7.68 |
| after | 3.6 | 6.0 | 8.1 | 8.1 | 8.0 | 8.2 | 9.7 | 10.3 | 9.9 | 10.1 | 7.96 |
| heat 4 focus before | 3.6 | 5.8 | 8.9 | 7.9 | 7.6 | 7.1 | 8.8 | 7.8 | 8.4 | 5.4 | 6.98 |
| after | 3.6 | 6.2 | 7.7 | 7.7 | 7.6 | 6.9 | 8.5 | 8.4 | 8.4 | 8.3 | 7.22 |

Heat 4 after is on other slots than before, so those two rows are not paired.

## What one lever costs

Both planners at heat 4, slots 3000 to 3159, n = 320 pairs, against +1 body, +1 stat, AI tier 1, pursuers in pairs (`SIGHTLINE_HEATROW=1,1,0,1,0,0,0,0,0,1,0,0,0`).

| change | points | | change | points |
|---|---|---|---|---|
| no recruits at all | -32.8 +-3.5 | | half the recruits | -3.8 +-3.2 |
| +1 damage | -16.2 +-2.9 | | wounds linger | -0.9 +-1.7 |
| +1 body | -12.2 +-3.3 | | AI tier 0 / 2 | -0.6 / -0.3 +-2 |
| +4 HP from mission 7 | -11.6 +-2.3 | | sight +2 / -1 | -1.6 / -1.9 +-3 |
| +1 stat | -5.9 +-3.2 | | no ambush opener | +3.4 +-3.4 |
| no emergency squad | -4.7 +-1.2 | | no pairs | +10.0 +-2.1 |

The bots do not value an ambush or a hidden approach much, so EXPOSED and SHORT FUSE may cost a person more than they cost them.

## A lost captive

Before: the run was over. Of its lost runs greedy lost 17% that way at heat 2 and 26% at heat 4, random picks 15% and 25%; GROUND LOST ended 3 to 18% more.
Now a run has 0.03 (focus) to 0.10 (random) such missions lost with somebody standing at heat 0 and 0.07 to 0.38 at heat 4, and it goes on without the pay.
What still reads CAPTIVE LOST or GROUND LOST at the end of a run is a squad with nobody on their feet and no emergency squad left.

## The contracts that were gifts

Heat 2, slots 3000 to 3159, both planners, n = 320 pairs against STANDARD (64.4%).

| contract | points | | contract, unchanged | points |
|---|---|---|---|---|
| SUPPLY LINE | +0.6 +-3.1 | | HIGH STAKES | +4.4 +-3.1 |
| STANDING ORDERS | -4.4 +-3.4 | | SPEARHEAD | +13.1 +-3.1 |
| ISSUED PLATING | +3.8 +-3.4 | | IRON VETERANS | -20.6 +-3.5 |

These slots tuned STANDING ORDERS (it first skipped two offers, -6.6), so there is no fresh confirmation. The two old contracts at the right are far apart; not touched here.

## Instrument

`SIGHTLINE_BALANCE` with `_HEAT`, `_BASE`, `_POLICY` greedy or search, `SIGHTLINE_BOTBUILD` random or focus, 80 slots a chunk. `SIGHTLINE_CONTRACT` now reaches the batch.
With `SIGHTLINE_LADDER=0 SIGHTLINE_FAILFORWARD=0 SIGHTLINE_METAGIFTS=1 SIGHTLINE_WARDBACK=0` the JSON equals the base tree's apart from `harness` and `levers`
(slots 9100 to 9139: greedy at RECRUIT, 0, 4, 8, focus at 0, 4, 8).
