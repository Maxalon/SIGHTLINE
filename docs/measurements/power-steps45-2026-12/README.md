# Power curve, build steps 4 and 5 (December 2026)

Instrument: big-board campaign of 10 missions, `SIGHTLINE_BALANCE` with paired slots, search and greedy player,
slots 0-159 unless said, n=160 a cell. `A:B` counts the slots only the first arm won against the slots only the second
won; p is the exact two-sided sign test on those, not corrected for the number of cells. `m` = mean missions cleared.
Not comparable with `power-2026-12/`: the base has the rooms.

## Step 4: the rookie bar of five and the merged verbs

Base `13d8dbab`. Step 4 is the binary of `59397404` with `SIGHTLINE_GEARSLOTS=0`. With `THROWCOST=0 CARRY=0 TRAVERSE=0
VERBMERGE=0` the step 4 commit `75a7573b` plays the base's campaigns exactly (greedy and sloppy heat 0, search heat 4, n=6 each).

| player | heat | slots | base | step 4 | delta | discordant | p |
|---|---|---|---|---|---|---|---|
| greedy | 0 | 0-159 | 16.2% (4.95m) | 21.2% (5.08m) | +5.0 | 18:26 | .29 |
| greedy | 4 | 0-159 | 0.6% (2.95m) | 3.1% (3.30m) | +2.5 | 1:5 | .22 |
| search | 0 | 0-159 | 55.6% (7.06m) | 60.6% (7.49m) | +5.0 | 23:31 | .34 |
| search | 4 | 0-159 | 22.5% (4.78m) | 29.4% (5.54m) | +6.9 | 23:34 | .19 |
| search | 0 | 160-319, fresh | 48.1% (6.92m) | 57.5% (7.39m) | +9.4 | 27:42 | .09 |

Every cell points up and none is significant alone.

| | FRAG a mission (share of acts), base / step 4 | LEFT BEHIND deaths a mission, base / step 4 |
|---|---|---|
| greedy h0 | 0.06 (0.15%) / 0.08 (0.21%) | 0.149 / 0.153 |
| greedy h4 | 0.08 (0.25%) / 0.07 (0.21%) | 0.121 / 0.117 |
| search h0 | 0.08 (0.17%) / 1.25 (2.55%) | 0.072 / 0.043 |
| search h4 | 0.13 (0.25%) / 1.52 (3.08%) | 0.077 / 0.046 |

The search player now prices the frag, which is part of the step 4 column: its gain is the rule and a better player together.

### A deadlock the first measurement found

The first step 4 binary (`75a7573b`) lost to the base with search at heat 0: 48.8% against 55.6% (36:25). Each flag on its
own, search heat 0, slots 0-159, on that binary:

| restored | restored | step 4 (first) | step 4 minus restored | discordant | p |
|---|---|---|---|---|---|
| `THROWCOST=0` | 47.5% | 48.8% | +1.2 | 30:32 | .90 |
| `CARRY=0` | 51.9% | 48.8% | -3.1 | 25:20 | .55 |
| `TRAVERSE=0` | 43.8% | 48.8% | +5.0 | 27:35 | .37 |
| `VERBMERGE=0` | 58.1% | 48.8% | **-9.4** | 41:26 | .09 |
| `VERBMERGE=0`, slots 160-319 | 56.2% | 46.9% | **-9.4** | 43:28 | .10 |

Pooled 84:54, p .013. The cause was RESCUE: 75% won instead of 86%, 40 of 329 missions run into the bot's turn cap (3 of 329
with the old verbs). The squad lines up along the front of the zone, the freed captive is held beside it, and EXTRACT was
what pulled it in. Since `59397404` the asset slips past squadmates standing in the zone. The same comparison after that:

| | `VERBMERGE=0` (first binary) | step 4 | delta | discordant | p |
|---|---|---|---|---|---|
| slots 0-159 | 58.1% | 60.6% | +2.5 | 28:32 | .70 |
| slots 160-319 | 56.2% | 57.5% | +1.2 | 31:33 | .90 |

RESCUE missions run into the cap, search, slots 0-159: heat 0 none, heat 4 one. The three other single-flag rows were not run again.

## Step 5: gear slots

One binary (`59397404`), baseline `SIGHTLINE_GEARSLOTS=0`, which plays the step 4 commit's campaigns exactly (greedy heat 0,
search heat 4, n=10 each, checked on `bff23e54`).

| player | heat | step 4 | step 5 | delta | discordant | p |
|---|---|---|---|---|---|---|
| greedy | 0 | 21.2% (5.08m) | 15.6% (4.94m) | -5.6 | 25:16 | .21 |
| greedy | 4 | 3.1% (3.30m) | 0.6% (3.23m) | -2.5 | 5:1 | .22 |
| search | 0 | 60.6% (7.49m) | 59.4% (7.31m) | -1.2 | 29:27 | .89 |
| search | 4 | 29.4% (5.54m) | 31.2% (5.70m) | +1.9 | 23:26 | .77 |

Focus minus random build policy, search (the spec's line for "decoration" is 5):

| step | heat | random | focus | focus minus random | discordant | p |
|---|---|---|---|---|---|---|
| 4 | 0 | 59.4% | 60.6% | +1.2 | 28:30 | .90 |
| 4 | 4 | 25.0% | 29.4% | +4.4 | 20:27 | .38 |
| 5 | 0 | 59.4% | 59.4% | **+0.0** | 28:28 | 1.0 |
| 5 | 4 | 23.1% | 31.2% | **+8.1** | 19:32 | .09 |

Heat 0 is under the line, heat 4 over it, and neither differs from zero at this n.

Purchases a run (gear = mods, rigs and utilities, with the frag cache before step 5):

| player | heat | all, step 4 / 5 | gear, step 4 / 5 | utilities, step 5 |
|---|---|---|---|---|
| greedy | 0 | 15.8 / 15.8 | 10.6 / 9.9 | 0.84 |
| greedy | 4 | 14.4 / 13.4 | 10.3 / 8.8 | 0.69 |
| search | 0 | 22.9 / 22.8 | 18.4 / 15.2 | 0.88 |
| search | 4 | 24.4 / 23.5 | 19.9 / 13.7 | 0.84 |

The slots cap what one soldier can wear, so the intel moves to ADV. TRAINING and COUNTER-PREP. Utilities sell less than
once a run; the bots buy FRAG and little else.
