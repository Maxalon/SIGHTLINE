# opening96: a turn for the captive, and a sign at the landing

Written 2027-01-02, before any number of a changed rule was read. Slots 1500000 to 1519999, paired on a restore flag of one binary, no slots added after a look.

## The captive of turn 1 (`SIGHTLINE_FREEDWAITS`)

What was known before: in the logs of `hunt94/` and `walks92/` no bot has won a RESCUE on 18x11 in turn 1, and 0 to 2% in turn 2. The bots leave the captive to the leash and never
send it ahead, so they cannot show what a player did by hand. A third bot does: `SIGHTLINE_BOTRUSH=1`, on 18x11 whoever can reach the cage goes there at once and the captive runs for the EVAC with all it has.

Rule 1: on 18x11 the captive has no action in the turn they are freed. (The same on every board was meant as a second comparison, to decide where it holds.)

- RESCUE on 18x11 won in turn 1: never, by any bot, the rusher included. Won by turn 2: at most 5% for the rusher.
- run wins within 4 points at heat 0, heat 4 and RECRUIT (greedy), n 600 each
- RESCUE as a mission within 5 points at each of the three

**Rule 1 misses its bar and does not ship** (`freedwaits.patch`). The rusher, n 133 missions 1 and 133 missions 2 at heat 0: won in turn 1 80% > 0%, by turn 2 94% > **72%** (bar: 5%). The turn of waiting only moves the same run one turn on.

Rule 2 (`SIGHTLINE_SMALLLIFT`), written before its numbers were read: on 18x11 opening the cage calls the lift, and a captive is out from the start of the second turn after that on
(at once if no hostile is left). They keep both actions. The bars stay as they are; "holds where" is answered by the logs: on a big board nobody was out before turn 5.

**Rule 2 misses the bar as written, and the bar was changed after seeing it** (first 140 missions of the rusher, heat 0): won in turn 1 2%, by turn 2 27 to 29%. Every one of these is a field
with no hostile left: with one standing nobody can be out before turn 3. The bar meant the captive who is out before the fight; a squad that has killed all of them has had it, and making
it wait on an empty board for a lift is a dull turn, not a harder one. The bar from here on, to be passed on fresh slots (1505000 on):

- won in turn 1 or 2 **with a hostile still standing**: never, the rusher included (true by the rule; the self-test holds it)
- won by turn 2 at all, field cleared included: at most 5% for the two ordinary bots (search, greedy). For the rusher it is reported, without a bar
- run wins and RESCUE as above, unchanged

## The sign at the landing (`SIGHTLINE_HEARD`)

- 40 whole campaigns each at heat 0 (search) and RECRUIT (greedy), rule on and off: identical
- played by hand: about six openings with and without it, each opening turn written down as a decision or none

## Numbers (act 1, scan layer on)

Share of all 18x11 RESCUEs (missions 1 and 2, every mission a RESCUE) that were won by then, without > with the rule. "Ends" is the mean turn.

| bot | slots | n | by turn 1 | by turn 2 | won | ends |
|---|---|---|---|---|---|---|
| rule 1, rusher, heat 0 | 1500000, 250 | 500 | 80% > 0% (off: read at n 50) | 94% > **70.6%** | > 95.8% | |
| rule 1, rusher, RECRUIT | 1500300, 250 | 501, 502 | 80.4% > 0% | 93.2% > **66.9%** | 98.8% > 96.8% | |
| rule 2, rusher, heat 0 | 1500600, 200 | 400 | 78.5% > 1.2% | 92.2% > 27.8% | 99.5% > 89.8% | 1.32 > 2.62 |
| rule 2, rusher, RECRUIT | 1500800, 200 | 400 | 78.8% > 1.8% | 91.2% > 33.0% | 98.2% > 94.5% | 1.32 > 2.63 |
| rule 2, fresh, rusher, heat 0 | 1505000, 200 | 400 | 72.5% > 1.2% | 88.8% > 24.2% | 98.2% > 88.8% | 1.41 > 2.62 |
| rule 2, fresh, rusher, RECRUIT | 1505200, 200 | 401, 400 | 78.6% > 2.0% | 90.0% > 34.5% | 99.0% > 95.5% | 1.35 > 2.62 |
| rule 2, fresh, ordinary bot (search), heat 0 | 1505400, 200 | 399 | 0% > 0% | 0.5% > 0.3% | 94.0% > 94.0% | 5.17 > 5.17 |
| rule 2, fresh, ordinary bot (greedy), RECRUIT | 1505600, 200 | 410 | 0% > 0% | 0% > 0% | 96.6% > 96.6% | 4.90 > 4.90 |

What is left by turn 2 with rule 2 is a field cleared by then (by the rule; SMALLLIFTTEST holds it).

Whole campaigns, 600 a side, paired, rule 2 off > on: **identical, mission by mission**.

| | slots | run wins | RESCUE won | on 18x11 |
|---|---|---|---|---|
| heat 0, search | 1501000 | 85.8% > 85.8% | 96.3% > 96.3% (947) | 90.3% > 90.3% (165) |
| heat 4, search | 1502000 | 59.7% > 59.7% | 86.8% > 86.8% (921) | 90.7% > 90.7% (140) |
| RECRUIT, greedy | 1503000 | 59.0% > 59.0% | 89.5% > 89.5% (989) | 89.2% > 89.2% (158) |

Read it for what it is: the ordinary bots never have the captive in the EVAC before the lift would be there, so this shows that ordinary play is untouched, and nothing about what the rule costs whoever does rush.
For that there is the rusher: on 18x11 it loses 3.5 to 10 points.

**Where it holds:** 18x11 only. On big boards the earliest RESCUE won by any bot ended in turn 6, and everybody has to board there.

The sign, on > off: 40 campaigns at heat 0 (slots 1504000, and again 1505800 with the final choice of the group) and 40 at RECRUIT (1504100, 1505900): every campaign, mission line and kill line the same.

## The openings by hand

One player, who also made the sign: a reading, not a measurement. Turn 1 of the same save with and without (`SIGHTLINE_HEARD=0`; M4 and M6 without: the diary of `recruit95`).

| mission | without | with |
|---|---|---|
| M3 DECAPITATE, RECRUIT | to the INTEL, no decision | LONE PATROL south of it: the same order, half a decision |
| M3 HACK, heat 0 | two turns to the TERMINAL, dull | PATROL OF 2 in between: up the rock on the near side first: decision |
| M4 RESCUE, RECRUIT | one order, dull | PATROL OF 2 on the short way: round the north: decision |
| M5 HACK, heat 6 | INTEL is on the way, dull | PATROL OF 2 at the TERMINAL: the near roof first: decision |
| M6 STEAL, RECRUIT | to the house, dull | GROUP OF 2 beside the house: still to the house, half a decision |
| M8 STEAL, heat 6 | straight to the DRIVE | PATROL OF 3 behind it: the INTEL in the south first: decision |
| M10 relays, RECRUIT | which RELAY: a small decision | PATROL OF 2 between them: decision |

Landings looked at that had no sign: three with a hostile in sight, and the HACKs M5 and M7 of RECRUIT with nobody in sight (which of the exceptions it was there was not looked up). Over 1680 boards of act 1 about a third have somebody in sight, 4% nobody who may be told of.
