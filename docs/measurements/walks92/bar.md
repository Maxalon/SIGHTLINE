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
