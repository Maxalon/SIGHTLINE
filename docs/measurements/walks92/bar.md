# walks92: the long walks over a board already emptied

Base e9cf646c with the seven small mends of this wave (the landing and the mid-boss rule change boards and behaviour, so they are in both arms). Written 2027-01-01 before any comparison was read.
Slots: tuning 1470000-1479999, confirmation 1480000-1489999. Paired, whole campaigns. No slots are added after a result has been seen.

An EMPTY turn: nobody in sight as the squad's turn begins or ends, nobody died, no hostile shot or threw, no HP lost (`WALKTELE`, src/Game.WalkTelemetry.cs). It is *before* (first contact), *between* (task still to do) or *out* (only the EVAC is left).

## Diagnosis, no rule change (missions 3 to 9, slots 1470000+, search bot; RECRUIT the greedy bot)

| | n | empty turns a mission | share of turns | before | between | out | hostiles standing: between, out |
|---|---|---|---|---|---|---|---|
| heat 0 | 150 | 0.78 | 12% | 0.29 | 0.28 | 0.21 | 1.4, 1.2 |
| heat 4 | 150 | 0.76 | 10% | 0.21 | 0.37 | 0.18 | 1.9, 1.5 |
| heat 6 | 150 | 0.65 | 8% | 0.20 | 0.31 | 0.14 | 2.3, 1.5 |
| RECRUIT greedy | 200 | 1.10 | 14% | 0.70 | 0.28 | 0.12 | 2.0, 1.4 |

Most a mission: STEAL 1.43 at heat 0 and 4 (0.91 at heat 6), DEFEND 1.1 (waiting for waves), RESCUE 0.5 to 0.8, HACK 0.5 to 0.7.

**After the first contact lie 63 to 72% of the empty turns at heat 0, 4 and 6, and in most of them somebody is awake and does not come:** on the way out an awake hostile stands in 71 to 100% of the empty turns, 10 to 17 tiles off; in an ELIMINATE in 70 to 96%, 10 to 12 tiles off.
They had met the squad and lost it: they look for it within seven tiles, or hide because they are wounded, and the call of the last sleepers does not reach them. The squad's own way is short then (0 to 2 moves). Nobody left at all: 0 to 15% on the way out.
On RECRUIT the larger block is before the first contact (0.70 of 1.10): everybody stands on guard or on patrol where the board put them, 15 to 25 tiles off.

## The lever: THE LAST ONES HUNT (`SIGHTLINE_HUNTLAST`)
From the call of the last sleepers on (five hostiles or fewer, the squad known; missions 3 to 9, not in towers) whoever is awake is told every turn where the squad is, and nobody awake stays behind. Who waits at the EVAC asleep and who keeps a post stay. In one sentence: **"The last five know where you are and come."**
It reaches the two blocks after contact, not the one before it. At most three variants: V1 as above; V2, V3 only if V1 fails its tuning.

## Bars
- run wins, paired: within 4 points at heat 0, heat 4 and RECRUIT greedy (n 600), RECRUIT greedy never under 24%; act 2 at heat 4 within 7 (n 300)
- win rate of each touched mission type (STEAL, RESCUE, HACK, SABOTAGE, ELIMINATE, DECAPITATE; missions 3 to 9, no towers) within 5, at heat 0, heat 4 and RECRUIT
- own target: empty turns a mission, those six types together, down by at least a quarter at heat 0 and at heat 4. RECRUIT is reported, not held to it: two thirds of its empty turns lie before the first contact.
Tuning: heat 4, n 150. A variant goes to confirmation if its empty turns are down by a quarter there and run wins are not worse by more than 8 points (the noise of 150 pairs).

## Results (V1, the only variant; V2 and V3 were not needed)

Tuning, heat 4, slots 1471000, passed its gate:
## b4 -> h4: n 150, run wins 68.7 -> 68.7 (+0.0 +-8.7)
| mission | n | won | turns | empty a mission | before | between | out | lost a mission |
|---|---|---|---|---|---|---|---|---|
| six types | 726, 726 | 91.3 > 91.0 | 7.30 > 7.31 | **0.58 > 0.43** (-26%) | 0.20 > 0.20 | 0.12 > 0.10 | 0.26 > 0.13 | 0.16 > 0.27 |
| Steal | 95, 90 | 94.7 > 95.6 | 7.53 > 7.88 | **0.96 > 1.01** (+6%) | 0.48 > 0.57 | 0.23 > 0.27 | 0.24 > 0.18 | -0.22 > -0.12 |
| Rescue | 207, 207 | 89.4 > 87.9 | 9.82 > 9.48 | **0.74 > 0.44** (-40%) | 0.22 > 0.18 | 0.00 > 0.00 | 0.52 > 0.27 | 0.87 > 1.05 |
| Hack | 109, 106 | 84.4 > 86.8 | 7.29 > 7.54 | **0.46 > 0.29** (-36%) | 0.13 > 0.09 | 0.04 > 0.07 | 0.29 > 0.13 | 0.36 > 0.31 |
| Sabotage | 90, 93 | 93.3 > 93.5 | 6.18 > 6.32 | **0.54 > 0.32** (-41%) | 0.19 > 0.18 | 0.04 > 0.02 | 0.31 > 0.12 | -0.27 > -0.09 |
| Eliminate | 118, 120 | 94.9 > 91.7 | 5.56 > 5.12 | **0.33 > 0.14** (-57%) | 0.04 > 0.04 | 0.29 > 0.10 | 0.00 > 0.00 | -0.24 > -0.11 |
| Decapitate | 107, 110 | 93.5 > 94.5 | 5.07 > 5.75 | **0.39 > 0.48** (+23%) | 0.19 > 0.24 | 0.21 > 0.25 | 0.00 > 0.00 | -0.28 > -0.24 |
| Defend | 208, 217 | 90.4 > 86.2 | 7.40 > 7.41 | **0.84 > 0.90** (+7%) | 0.20 > 0.30 | 0.63 > 0.60 | 0.00 > 0.00 | -0.15 > 0.04 |

Confirmation, slots 1480000 on (`q2`), binary of 242453a7 with the flag off and on; what was changed after it is words, marks and tests only. "lost a mission": soldiers at the start less soldiers alive at the end, so somebody who joins counts against it.

## C4b -> C4h: n 600, run wins 60.8 -> 61.0 (+0.2 +-4.2)
| mission | n | won | turns | empty a mission | before | between | out | lost a mission |
|---|---|---|---|---|---|---|---|---|
| six types | 2837, 2802 | 89.1 > 89.1 | 7.51 > 7.25 | **0.62 > 0.39** (-37%) | 0.19 > 0.18 | 0.18 > 0.10 | 0.25 > 0.11 | 0.36 > 0.35 |
| Steal | 381, 383 | 88.5 > 88.8 | 8.55 > 8.23 | **1.26 > 0.96** (-24%) | 0.45 > 0.44 | 0.39 > 0.29 | 0.42 > 0.23 | 0.27 > 0.25 |
| Rescue | 810, 778 | 83.8 > 84.3 | 9.75 > 9.48 | **0.56 > 0.33** (-41%) | 0.17 > 0.16 | 0.00 > 0.00 | 0.38 > 0.16 | 1.19 > 1.15 |
| Hack | 405, 402 | 84.4 > 86.8 | 7.42 > 7.27 | **0.46 > 0.26** (-45%) | 0.12 > 0.11 | 0.02 > 0.02 | 0.32 > 0.13 | 0.36 > 0.34 |
| Sabotage | 344, 351 | 96.2 > 94.9 | 6.15 > 6.05 | **0.65 > 0.39** (-39%) | 0.24 > 0.21 | 0.07 > 0.03 | 0.33 > 0.15 | -0.29 > -0.29 |
| Eliminate | 487, 486 | 95.5 > 91.6 | 5.46 > 5.23 | **0.47 > 0.17** (-63%) | 0.03 > 0.02 | 0.44 > 0.15 | 0.00 > 0.00 | -0.15 > 0.02 |
| Decapitate | 410, 402 | 91.0 > 92.8 | 5.74 > 5.50 | **0.48 > 0.38** (-20%) | 0.17 > 0.18 | 0.31 > 0.21 | 0.00 > 0.00 | -0.06 > -0.15 |
| Defend | 847, 831 | 85.7 > 88.7 | 7.57 > 7.48 | **0.86 > 0.81** (-5%) | 0.28 > 0.27 | 0.58 > 0.54 | 0.00 > 0.00 | 0.10 > 0.01 |
