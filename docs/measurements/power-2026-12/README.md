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
