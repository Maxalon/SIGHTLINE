# Power curve, build steps 0 to 3 (December 2026)

Instrument: big-board campaign of 10 missions, `SIGHTLINE_BALANCE` with paired slots (`Reseed(50000+slot)`),
base commit `a8cb4e5a`. `A:B` counts the slots only the first arm won against the slots only the second won;
p is the exact two-sided sign test on those. `m` = mean missions cleared.

## Step 0: the search prices the signature verbs, and has a build policy

Identity, n=40 a policy, heat 0: greedy and sloppy with the step are the base binary's results exactly;
`SIGHTLINE_BOTVERBS=0` gives the base binary's JSON for greedy, sloppy and search.

| `search`, old player to new | heat | slots | old | new | delta | discordant | p |
|---|---|---|---|---|---|---|---|
| hold values set while looking at part of these slots | 0 | 0-159 | 65.0% (7.72m) | 76.9% (8.26m) | +11.9 | 14:33 | .008 |
| | 4 | 0-159 | 42.5% (5.97m) | 52.5% (6.63m) | +10.0 | 22:38 | .052 |
| **fresh slots, nothing changed** | 0 | 160-319 | 65.0% (7.56m) | 79.4% (8.49m) | **+14.4** | 11:34 | .001 |
| | 4 | 160-319 | 40.6% (5.90m) | 48.8% (6.41m) | **+8.1** | 27:40 | .14 |

Verb use, % of all squad acts (fresh slots, old / new):

| heat | MARK | GRAPPLE | PIN | SLIPSTREAM | PATCH |
|---|---|---|---|---|---|
| 0 | 1.27 / 0.53 | 0.08 / 0.58 | 0.53 / 0.65 | 0.22 / 1.40 | 0.24 / 0.35 |
| 4 | 1.30 / 0.47 | 0.07 / 0.71 | 0.71 / 0.76 | 0.35 / 1.44 | 0.35 / 0.44 |

The spec's gate, "above 1% each", is met by SLIPSTREAM only. Each verb belongs to one class of five, so the
denominator is mostly soldiers who do not have it. MARK went down: the old player marked by rule before a
shot, the new one marks when the squad's follow-ups gain more than its own shot. In 20 campaigns at heat 0 that
was so on 12% of the turns where the sharpshooter had both actions, and never on the last one. The holds were
not lowered to reach the gate.

Build policy of the new search (slots 0-159):

| arm against `focus` | heat | arm | focus | focus minus arm | discordant | p |
|---|---|---|---|---|---|---|
| random | 0 | 73.8% | 76.9% | **+3.1** | 15:20 | .50 |
| random | 4 | 51.2% | 52.5% | **+1.2** | 29:31 | .90 |
| legacy (the old dice) | 0 | 70.6% | 76.9% | +6.2 | 19:29 | .19 |
| legacy (the old dice) | 4 | 51.9% | 52.5% | +0.6 | 26:27 | 1.0 |
| none (no pick, no purchase) | 0 | 28.1% | 76.9% | +48.8 | 8:86 | <.001 |
| none (no pick, no purchase) | 4 | 6.9% | 52.5% | +45.6 | 4:77 | <.001 |

Upgrades carry half the win rate; which ones carries almost none of it. Focus minus random is under the
spec's 5-point line at both heats: on today's content, builds are decoration.

## Step 1: the `Up` table (identity)

Base: the step 0 commit `2f6560ad`. The old and the new path lived side by side for this proof; the old one is gone.

| check | size | result |
|---|---|---|
| old against new `ComputeOdds`, `HardenedReduce` and reaction arithmetic on random boards, builds, doctrines, scars and statuses | 222,862 pairs, 160,077 of them not clamped | 0 differences; one `<=` changed to `<` gave 323 |
| tooltip lines against the odds | the same pairs | every list sums to the shot |
| balance JSON, greedy + search, heat 0 | n=40 | identical but for `harness` and the new lever `upOff` |
| balance JSON, greedy + search, heat 4 | n=40 | identical but for `harness` and the new lever `upOff` |
| a schema 1 save written by `a8cb4e5a` | 4 soldiers, 3 shots each way | same odds after loading and after saving again (SAVETEST) |

## Step 2: XP for the mission, not the killing blow

Base: the step 1 commit `108fc972`; baseline the same binary with `SIGHTLINE_XP=kills` (its JSON equals the step 1
binary's, greedy and search, heat 0, n=40). n=160 a cell, slots 0-159.

| player | heat | kills | xp | delta | discordant | p |
|---|---|---|---|---|---|---|
| greedy | 0 | 41.9% (6.44m) | 49.4% (6.88m) | +7.5 | 23:35 | .15 |
| search, focus | 0 | 76.9% (8.26m) | 80.6% (8.46m) | +3.8 | 14:20 | .39 |
| greedy | 4 | 14.4% (4.84m) | 25.6% (5.50m) | **+11.2** | 10:28 | .005 |
| search, focus | 4 | 52.5% (6.63m) | 66.2% (7.54m) | **+13.8** | 14:36 | .003 |

Focus minus random (search): heat 0 80.6 - 75.6 = **+5.0** (13:21, p .23); heat 4 66.2 - 62.5 = **+3.8** (21:27, p .47).

Mean rank of a soldier alive at mission 10, by missions fought (search; soldiers in brackets):

| arm | heat | 0-2 | 3-5 | 6-8 | 9-10 | top soldier's share of the squad's kills |
|---|---|---|---|---|---|---|
| kills | 0 | 1.7 (116) | 2.3 (183) | 3.1 (319) | 3.8 (110) | 32% |
| xp | 0 | 3.5 (113) | 4.7 (176) | 5.3 (313) | 6.0 (166) | 35% |
| kills | 4 | 1.7 (125) | 2.8 (141) | 3.6 (155) | 4.5 (69) | 33% |
| xp | 4 | 3.5 (146) | 4.7 (177) | 5.3 (198) | 6.0 (102) | 36% |

XP a mission for the whole squad's average fighter, missions won with at most half the enemy dead against at least
90% dead: search 18.1 against 19.3 (heat 0), 18.4 against 19.4 (heat 4); greedy 18.1 against 18.0, 18.3 against
18.1. A rush pays within 6% of a clear (gate: 20%).

The win rate rises because this step hands out more ranks, and here every rank is still a perk: 5.7 picks a soldier
at mission 10 for search at heat 0, against 3.5.

## Step 3: the rank track on existing content

Base: the step 2 commit; baseline the same tree with `SIGHTLINE_RANKTRACK=0` (campaigns equal to step 2's xp arm,
160 of 160 in every cell; the committed binary 40 of 40 for greedy and search at heat 0). n=160 a cell, slots 0-159.

| player | heat | track off | track on | delta | discordant | p | against step 1 (kills) |
|---|---|---|---|---|---|---|---|
| greedy | 0 | 49.4% (6.88m) | 37.5% (6.29m) | **-11.9** | 42:23 | .025 | -4.4 (34:27, p .44) |
| search, focus | 0 | 80.6% (8.46m) | 72.5% (8.04m) | -8.1 | 26:13 | .053 | -4.4 (24:17, p .35) |
| greedy | 4 | 25.6% (5.50m) | 12.5% (4.63m) | **-13.1** | 34:13 | .003 | -1.9 (17:14, p .72) |
| search, focus | 4 | 66.2% (7.54m) | 45.0% (6.07m) | **-21.2** | 51:17 | <.001 | -7.5 (36:24, p .16) |

Focus minus random (search): heat 0 72.5 - 73.8 = **-1.2** (19:17, p .87); heat 4 45.0 - 47.5 = **-2.5** (30:26, p .69).

Picks (perks + fork) and win rate by mission, track off / on:

| player | heat | picks, all at m10 | picks, 6+ missions fought | m1 | m2 | m3 | m5 | m8 |
|---|---|---|---|---|---|---|---|---|
| greedy | 0 | 4.7 / 1.5 | 6.3 / 2.5 | 94 / 94 | 83 / 86 | 84 / 77 | 88 / 87 | 85 / 89 |
| search | 0 | 5.7 / 2.0 | 6.5 / 2.5 | 96 / 95 | 90 / 89 | 93 / 89 | 95 / 94 | 97 / 94 |
| greedy | 4 | 4.7 / 1.2 | 6.5 / 2.5 | 95 / 95 | 80 / 78 | 70 / 61 | 78 / 70 | 73 / 73 |
| search | 4 | 5.5 / 2.1 | 6.7 / 2.7 | 94 / 94 | 89 / 83 | 85 / 68 | 93 / 82 | 96 / 86 |

The spec's gate, "4+ picks a soldier", is **not met**: 2.5 for a soldier with six missions, because the track holds a
fork and three perks until second verbs, capstones and utility slots ship. The loss begins at mission 3, where the
old track had already dealt two perks. A rookie without the signature verb costs nothing measurable on mission 1.
Builds are still decoration: focus is not ahead of random at either heat.
