# The finale, STEAL and two contracts (December 2026)

Program item 7 (c2). Big-board campaign of 10 missions, `SIGHTLINE_BALANCE`, slots paired by number, base `0acac842`. `+-` is one standard error.
"Before" is the same binary with `SIGHTLINE_RELIGHT=0 SIGHTLINE_STEALPURSUIT=4 SIGHTLINE_CONTRACTS=old SIGHTLINE_HEATCARDS=0`; on slots 6000 to 6079 (greedy at
RECRUIT, random at 0, focus at 8) that JSON equals the base tree's apart from `harness` and the three new lever fields.

## The whole run, wins in %, slots 8000 to 8319 (n = 320 a cell, used for nothing else)

| heat | greedy before | after | random before | after | focus before | after |
|---|---|---|---|---|---|---|
| RECRUIT | 43.1 +-2.8 | 37.8 +-2.7 | | | | |
| 0 | 39.4 +-2.7 | 13.4 +-1.9 | 72.8 +-2.5 | 67.2 +-2.6 | 84.1 +-2.0 | 80.0 +-2.2 |
| 2 | | 7.8 +-1.5 | | 46.9 +-2.8 | | 70.3 +-2.6 |
| 4 | 10.0 +-1.7 | 4.1 +-1.1 | 34.7 +-2.7 | 28.4 +-2.5 | 61.9 +-2.7 | 53.1 +-2.8 |
| 6 | | 0.9 +-0.5 | | 14.7 +-2.0 | | 34.4 +-2.7 |
| 8 | | 0.0 | 8.1 +-1.5 | 5.9 +-1.3 | 25.6 +-2.4 | 17.5 +-2.1 |

Paired change: greedy -5.3 +-2.4 at RECRUIT, -25.9 +-2.8 at 0, -5.9 +-1.6 at 4; random -5.6, -6.2, -2.2; focus -4.1 +-1.8, -8.8 +-2.2, -8.1 +-1.9 (0, 4, 8).
All levers together: STEAL gives some back.

## The finale at the first try, same runs

| heat | greedy before | after | random before | after | focus before | after | focus turns |
|---|---|---|---|---|---|---|---|
| RECRUIT | 83.0 +-2.9 | 70.2 +-3.5 | | | | | |
| 0 | 84.9 +-3.0 | 29.7 +-3.9 | 96.7 +-1.2 | 80.7 +-2.5 | 99.6 +-0.4 | 86.8 +-2.0 (n 281) | 7.1, was 7.1 |
| 2 | | 31.6 +-5.2 | | 75.4 +-3.1 | | 85.5 +-2.2 (n 255) | 7.5 |
| 4 | 64.0 +-6.8 | 22.0 +-5.4 | 80.6 +-3.4 | 65.2 +-4.1 | 95.2 +-1.5 | 80.4 +-2.7 (n 209) | 7.9, was 8.1 |
| 6 | | 15.0 +-8.0 | | 52.2 +-5.3 | | 73.0 +-3.7 (n 148) | 8.3 |
| 8 | | | 74.3 +-7.4 | 57.6 +-8.6 | 96.5 +-2.0 | 65.1 +-5.1 (n 86) | 8.9, was 8.9 |

No finale after the change reached the 51-turn cap of the batch (before: 2 of greedy's). In other missions 13 of 3200 runs did after, 15 of 2880 before.

## What moved the finale and what did not

Planner, single finales replayed from saved runs of slots 6000 to 6319 (`SIGHTLINE_REPLAY`), first try. Before: 100 / 95 / 87 at heats 0 / 4 / 8.

| rule | heat 0 | 4 | 8 |
|---|---|---|---|
| more danger: 3x3 strikes, double turns for the boss, guards seated in the ward (several settings, tuning runs) | 92 to 100 over all heats tried | | |
| lift 5 rounds, burning counts x2, marked from 3 left (**shipped**) | 89.6 +-1.9 | 83.4 +-2.5 | 68.8 +-5.2 |
| the same, the bot posts nobody at the relay | 23.0 | 17.1 | |
| the same, boss always marked | 95 | 87 | 69 |
| the same, never marked | 84 | 77 | 69 |
| lift 4 rounds | 68 | 65 | 45 |
| burning counts x3 | 79 | 63 | 58 |

Greedy, same slots: heat 0 82.0 +-4.9 to 29.5 +-4.0. RECRUIT 79.1 before; with 5 rounds 30.8, 6: 37.8, 7: 59.9, 8 (**shipped**): 72.1 +-3.4.

## STEAL

First-try wins, missions 3 to 9, both planners, slots 8000 to 8319, against the average mission of the heat.

| heat | before | after |
|---|---|---|
| 0 | -2.1 | +0.3 |
| 4 | -3.3 | -0.8 |
| 6 | | -2.2 |
| 8 | -12.8 (60.5 +-3.3) | -5.2 (68.3 +-3.1) |

Cause, forced on the same 480 squads at heat 8 (slots 6000 to 6319), all other objectives averaging 78:

| lever | STEAL | | lever | STEAL |
|---|---|---|---|---|
| as it was | 65.4 +-2.2 | | pursuers 3 in all | 67.1 |
| no alarm on the grab | 64.4 | | 2 | 69.2 |
| no garrison | 77.1 | | 1 (**shipped**) | 72.9 +-2.0 |
| no pursuit | 76.5 | | | |

## Contracts against STANDARD, heat 2, both planners

| contract | before | after, slots that tuned it (6000 to 6159, n 320) | after, fresh (7000 to 7319, n 640) |
|---|---|---|---|
| SPEARHEAD, three soldiers | +4.1 +-3.7 on 6000, +9.5 +-2.5 on 7000 | +0.9 +-3.7 | +5.5 +-2.5 |
| IRON VETERANS, three recruits | -26.6 +-3.4 | -5.0 +-3.2 (two recruits: -9.1) | -7.8 +-2.4 |

The others, unchanged, slots 7000 to 7159, n = 320: SUPPLY LINE +2.2 +-3.3, STANDING ORDERS -5.0 +-3.5, ISSUED PLATING +4.4 +-3.4, HIGH STAKES +5.9 +-3.2.
SPEARHEAD with no extra action at all also reads +4.1 +-3.6 on 6000, so for the bots the action is not clearly what makes it better; a person may price it differently.
STANDARD and SPEARHEAD on 6000 and 7000 ran on a build one step before the final contracts; neither rule differs in it.
