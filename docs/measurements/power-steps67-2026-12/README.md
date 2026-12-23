# Power curve, build steps 6 and 7 (December 2026)

Instrument: big-board campaign of 10 missions, `SIGHTLINE_BALANCE` with paired slots, search player unless said, slots
0-159 unless said, n=160 a cell. `A:B` counts the slots only the first arm won against the slots only the second won; p is
the exact two-sided sign test on those, not corrected for the number of cells. `m` = mean missions cleared.

Two trees. **FLAT** is `c87c6b09`, based on `8251373d`: no height rules. **HEIGHT** is `b48d3859`, the same verbs merged
with `dc088ac7` and following its levels. Never compare a FLAT cell with a HEIGHT cell. The forced rows of the ten
verbs come from FLAT builds up to `1f951ad6`; later edits there changed text and tests, except for a volume.

OFF = the same binary with `SIGHTLINE_UPOFF=BRE,RNG,FLU,SHD,PRC,KLN,SWP,DIG,SUR,SCN,FUR,SCY,CRT,FPF,TRI`; step 6 = only
the five capstones off. With the ten verbs off the FLAT build played the base's campaigns exactly (search h0 and greedy h4, n=16
each, measured before the capstones existed; not repeated for the capstones).

## The shipped set

| tree | player | heat | slots | off | step 6 | step 7 | step 7 - off | discordant | p | step 7 - step 6 |
|---|---|---|---|---|---|---|---|---|---|---|
| FLAT | search | 0 | 0-159 | 59.4% (7.31m) | 63.1% (7.50m) | 62.5% (7.48m) | +3.1 | 12:17 | .46 | -0.6 (2:1) |
| FLAT | search | 0 | 160-319 | 63.1% (7.70m) | | 68.1% (7.76m) | +5.0 | 6:14 | .12 | |
| FLAT | search | 4 | 0-159 | 31.2% (5.70m) | 39.4% (5.95m) | 40.0% (5.96m) | +8.8 | 10:24 | .024 | +0.6 (0:1) |
| FLAT | search | 4 | 160-319 | 27.5% (5.23m) | | 32.5% (5.44m) | +5.0 | 8:16 | .15 | |
| FLAT | greedy | 0 | 0-159 | 15.6% (4.94m) | 23.1% (5.01m) | 22.5% (4.99m) | +6.9 | 8:19 | .052 | -0.6 (2:1) |
| FLAT | greedy | 4 | 0-159 | 0.6% (3.23m) | 2.5% (3.27m) | 2.5% (3.28m) | +1.9 | 0:3 | .25 | 0 (0:0) |
| HEIGHT | search | 0 | 0-159 | 61.9% (7.54m) | 65.6% (7.63m) | 65.0% (7.61m) | +3.1 | 11:16 | .44 | -0.6 (1:0) |
| HEIGHT | search | 4 | 0-159 | 28.1% (5.43m) | 29.4% (5.45m) | 31.2% (5.49m) | +3.1 | 12:17 | .46 | +1.9 (0:3) |

Pooled over 320 slots on FLAT, step 7 against off: heat 4 +6.9 (18:40, p .005), heat 0 +4.1 (18:31, p .085). On HEIGHT
every cell points up and none is significant. **The verbs help a little; the capstones change no win rate that this
instrument can see.**

## Focus minus random

`SIGHTLINE_BOTBUILD=focus|random`.

| tree | heat | slots | arm | random | focus | delta | discordant | p |
|---|---|---|---|---|---|---|---|---|
| FLAT | 0 | 0-159 | step 6 | 63.8% | 63.1% | -0.6 | 26:25 | 1.0 |
| FLAT | 0 | 0-159 | step 7 | 65.0% | 62.5% | -2.5 | 27:23 | .67 |
| FLAT | 0 | 160-319 | step 7 | 58.1% | 68.1% | +10.0 | 22:38 | .052 |
| FLAT | 4 | 0-159 | step 6 | 28.1% | 39.4% | +11.2 | 16:34 | .015 |
| FLAT | 4 | 0-159 | step 7 | 28.8% | 40.0% | +11.2 | 17:35 | .018 |
| FLAT | 4 | 160-319 | step 7 | 31.2% | 32.5% | +1.2 | 24:26 | .89 |
| FLAT | 4 | 0-159 | off | 23.1% | 31.2% | +8.1 | 19:32 | .09 |
| FLAT | 4 | 160-319 | off | 25.6% | 27.5% | +1.9 | 22:25 | .77 |
| HEIGHT | 0 | 0-159 | step 7 | 62.5% | 65.0% | +2.5 | 23:27 | .67 |
| HEIGHT | 4 | 0-159 | step 7 | 21.9% | 31.2% | +9.4 | 14:29 | .032 |

Pooled on FLAT over 320 slots, step 7: heat 4 +6.2 (41:61, p .06), heat 0 +3.8 (49:61, p .29). Heat 4 with everything off:
+5.0 (41:57, p .13). The +11.2 of slots 0-159 did not repeat, and most of it was there before the verbs. **There is no
evidence that steps 6 and 7 made a planned build worth more.** The random builds did not get worse: +5.6 against
their own off arm at heat 4 on both slot ranges (11:20 twice; pooled 22:40, p .03).

## Each verb alone

FLAT, search heat 0, slots 0-159: `SIGHTLINE_BOTVERB=CODE` gives the class that verb, all other verbs and capstones off.
Off is 59.4%.

| forced on | win | delta | discordant | p | share of all actions |
|---|---|---|---|---|---|
| BREACH | 60.0% | +0.6 | 3:4 | 1.0 | .42% |
| RUN & GUN | 60.0% | +0.6 | 6:7 | 1.0 | 1.18% |
| FLUSH | 57.5% | -1.9 | 7:4 | .55 | .26% |
| SHADOW | 60.6% | +1.2 | 5:7 | .77 | .32% |
| PIERCE | 65.6% | +6.2 | 4:14 | .031 | 1.67% |
| KILL LANE | 56.9% | -2.5 | 8:4 | .39 | .70% |
| SWEEP | 59.4% | 0 | 6:6 | 1.0 | .70% |
| DIG IN | 59.4% | 0 | 8:8 | 1.0 | .55% |
| SURGE | 58.8% | -0.6 | 2:1 | 1.0 | .28% |
| SCAN PULSE | 58.8% | -0.6 | 2:1 | 1.0 | .26% |

PIERCE on slots 160-319: 63.1% to 66.9%, +3.8 (8:14, p .29). Pooled +5.0 (12:28, p .017), under the 8 point ceiling. The
others are noise. Each capstone alone, same slots: FURY 0 (0:0), SCYTHE 0 (1:1), CERTAIN SHOT 0 (1:1), FINAL FIRE 0 (1:1),
MASS TRIAGE 0 (0:0).

## Use

HEIGHT, step 7, slots 0-159. "Owned" is soldier-missions with the verb, "used" the share of them with at least one use.
Actions are shares of every action in the batch.

| | actions, focus h0 / h4 | actions, random h0 / h4 | used of owned, focus h0 / h4 | used of owned, random h0 / h4 |
|---|---|---|---|---|
| PIERCE | 1.47% / 1.16% | .84% / .55% | 90% / 93% | 88% / 93% |
| RUN & GUN | .43% / .31% | .55% / .39% | 80% / 86% | 81% / 84% |
| SWEEP | .52% / .48% | .32% / .24% | 45% / 59% | 43% / 62% |
| BREACH | .27% / .17% | .23% / .12% | 33% / 32% | 35% / 40% |
| SHADOW | .27% / .21% | .16% / .16% | 34% / 41% | 38% / 44% |
| SURGE | .19% / .21% | .15% / .10% | 40% / 56% | 59% / 64% |
| DIG IN | .07% / .08% | .20% / .14% | 24% / 36% | 34% / 32% |
| FLUSH | .05% / .04% | .15% / .09% | 36% / 35% | 28% / 37% |
| KILL LANE | 0 / - | .31% / .27% | 50% (n=4) / - | 41% / 46% |
| SCAN PULSE | - / - | .12% / .06% | - / - | 60% / 57% |
| CERTAIN SHOT | .35% / .19% | .33% / .18% | 91% / 92% | 91% / 91% |
| SCYTHE | .17% / .09% | .17% / .08% | 70% / 67% | 72% / 64% |
| FURY | .24% / .12% | .22% / .11% | 62% / 70% | 71% / 76% |
| FINAL FIRE | .29% / .18% | .27% / .16% | 64% / 80% | 73% / 85% |
| MASS TRIAGE | .03% / .02% | .03% / .01% | 36% / 61% | 34% / 50% |

Only PIERCE and RUN & GUN pass 1% of all actions (the bar in the plan), and RUN & GUN only when forced. All other verbs are below it. For
comparison on FLAT: GRAPPLE .77%, PIN .68%, MARK .59%, PATCH .40%. The share counts every action of all four soldiers in all ten
missions, and a verb exists from about mission 5 on one of them. Four capstones pass 60% of missions owned; MASS TRIAGE does not at heat 0: it waits
for wounds.

## Win rate per objective, off to step 7, search

FLAT is both slot ranges pooled, HEIGHT slots 0-159. Missions won of missions played (n of the off arm).

| | FLAT h0 | FLAT h4 | HEIGHT h0 | HEIGHT h4 |
|---|---|---|---|---|
| Decapitate | 94.7 (413) to 96.9 | 87.2 (274) to 91.0 | 94.2 (207) to 95.3 | 91.3 (126) to 90.7 |
| Defend | 87.9 (429) to 91.4 | 72.0 (371) to 77.3 | 84.1 (232) to 88.0 | 71.3 (188) to 72.7 |
| Eliminate | 94.5 (528) to 94.2 | 92.1 (478) to 93.1 | 95.1 (247) to 94.8 | 93.8 (226) to 93.7 |
| Hack | 90.9 (198) to 87.7 | 74.5 (165) to 78.7 | 84.6 (104) to 89.2 | 73.8 (84) to 76.2 |
| Rescue | 89.0 (336) to 89.7 | 74.9 (263) to 77.4 | 93.4 (182) to 91.3 | 70.0 (150) to 71.9 |
| Sabotage | 94.1 (205) to 94.6 | 89.0 (154) to 88.2 | 95.4 (108) to 95.2 | 88.7 (71) to 90.3 |
| Steal | 79.8 (173) to 81.5 | 47.7 (149) to 49.7 | 80.5 (77) to 84.8 | 58.9 (73) to 54.7 |

Escort and Evac have 8 to 20 missions a cell and did not move. No objective falls in all four columns; the largest drops (Steal
-4.2 with n=73, Hack -3.2 with n=198) go the other way in the other columns.
