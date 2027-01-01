# modes90: two missions that do not work as missions

Base 9b81a66e. Written 2027-01-01 before any comparison run; the "today" numbers are the diagnosis (base build + MODETELE, slots 1381000-1381299, n 300, heat 0, search; RECRUIT greedy beside it).
Slots: tuning 1381000-1399999, confirmation 1400000-1429999. Paired, one lever at a time, whole campaigns, at most three variants a lever.

Fixed bars (each lever, confirmation): run wins within 4 points at heat 0, heat 4, RECRUIT greedy (n 600 each; RECRUIT greedy >= 24%); act 2 at heat 4 within 7 (n 300); win rate of the changed mission type within 5;
soldiers lost a mission within 0.25; turns at most +1 (DECAPITATE), +0.3 (DEFEND).

## A. DEFEND, a second landing edge: own targets, heat 0, missions 2 to 9
- missions with two hostile shots or fewer: 35% today -> 28% or less; with none: 9% -> 6% or less
- hostiles of the turn-5 wave that die without having fired: 37% -> 30% or less
- turns in which nobody shoots at the squad: 61.5% -> no higher
- M2 on RECRUIT greedy: won 97% -> 94% or more, HP lost 15.8 -> at most +2
## B. DECAPITATE, the target stays: own targets, heat 0, missions 3 to 9, no towers
- over by turn 2: 47% -> 25% or less; by turn 3: 76% -> 55% or less
- target dies 6 or more tiles from its post: 37% -> 10% or less
- missions without a hostile shot: 30% -> no higher; turns without one: 51% -> at most +5

# Tuning, n 300, heat 0, slots 1381000-1381299
## A variant 1 (every second wave from the north or south edge, 6 tiles clear of the squad)
run 83.0 -> 83.0 (+-3.5). Two shots or fewer 35.4 -> 27.0, none 9.2 -> 3.1, turns without a shot 61.5 -> 58.6, won 95.2 -> 94.1, turns +0.09: met. Turn-5 wave dead unfired 37 -> 33 (30 wanted): **missed**.
## B variant 1 (the target and its group keep within 3 and 5 tiles of their posts)
run 83.0 -> 83.7 (+-2.4). Target 6+ tiles from its post 37 -> 8: met. Over by turn 2 47 -> 41 (25 wanted), by turn 3 76 -> 66 (55 wanted): **missed**. Turns 2.79 -> 3.36.
Why: the charge was a third of it at most. One board in three drops the squad in the middle (ENVELOP), the target's place then 11 tiles off instead of 20: of those 71% were over by turn 2, of the others 34%.
## Second variants, written before they run
A2: as A1, and along that edge they prefer where no soldier looks (SIGHTLINE_WAVEUNSEEN=1). Judged against A1 on the same slots: taken only if it meets the 30 and breaks nothing A1 meets.
B2: B1, and a DECAPITATE before the last mission lands the squad at the board's edge (SIGHTLINE_TARGETFAR). Expected from B1's own far boards: turn 2 about 29, turn 3 about 56, turns +0.9.
### Results of the second variants
A2: run 84.0 (+1.0 +-3.5); turn-5 wave dead unfired 36, two shots or fewer 29.5, none 5.2: **worse than A1 in all three**, dropped.
B2: run 84.3 (+1.3 +-2.4); over by turn 2 29 (25 wanted), by turn 3 53 (met), turns +1.09 (1 allowed), turns without a shot +6 (5 allowed), none 30 -> 21 (met): **missed by a little in three places**.
Of B2's missions those with the target 20 to 24 tiles off: 20% by turn 2, 50% by turn 3; 16 to 20: 49% and 71%.
## Third and last variants, written before they run
A3: as A1, and along that edge they prefer where a soldier looks (the opposite of A2, which went the wrong way). Same slots.
B3: as B2, but only the target keeps its post, its guards come as before (more shots, fewer quiet turns, a shorter end); and its group is seated 20 tiles or more from the landing where the place allows.
If either misses a bar here it does not ship.
### Results of the third variants
A3: run 82.7 (-0.3 +-3.4); two shots or fewer 35.4 -> 22.4, none 9.2 -> 4.1, turn-5 wave dead unfired 37 -> 29, turns without a shot 61.5 -> 56.6, won 95.2 -> 93.5, turns +0.13: **all met**. Goes to confirmation.
B3: run 82.7 (-0.3 +-2.5); over by turn 2 47 -> 9, by turn 3 76 -> 34, no shot 30 -> 18, 6+ tiles from its post 4: met by a wide margin. Turns 2.79 -> 4.65 (+1.86, 1 allowed), turns without a shot 51.0 -> 57.8 (+6.8, 5 allowed): **missed**.
Three variants, none within its bars: **B does not ship.**

# Confirmation of A3, fresh slots from 1400000, paired (off -> on)
| | bar | RECRUIT greedy, n 600 | heat 0, n 600 | heat 4, n 600 | act 2, heat 4, n 300 |
|---|---|---|---|---|---|
| run wins | 4 points (act 2: 7), RECRUIT >= 24 | 57.5 -> 60.2 (+2.7 +-4.5) | 83.5 -> 81.3 (-2.2 +-3.1) | 62.7 -> 56.5 (**-6.2** +-4.1) | 61.7 -> 58.7 (-3.0 +-6.0) |
| DEFEND won | 5 | 91.4 -> 89.2 | 94.5 -> 92.3 | 90.0 -> 86.7 | 84.5 -> 82.4 |
| soldiers lost a DEFEND (recruits counted against) | 0.25 | +0.08 | +0.11 | +0.12 | +0.07 |
| turns | +0.3 | +0.08 | +0.10 | +0.05 | -0.02 |
| two shots or fewer | 28 at heat 0 | 22.4 -> 13.1 | 33.4 -> 25.7 | 25.8 -> 19.0 | 25.4 -> 17.5 |
| no shot | 6 at heat 0 | 5.8 -> 2.3 | 8.3 -> 5.6 | 6.2 -> 3.5 | 6.6 -> 4.2 |
| turn-5 wave dead unfired | 30 at heat 0 | 26 -> 18 | 37 -> 29 | 30 -> 22 | |
| turns without a shot | no higher, heat 0 | 50.4 -> 46.0 | 59.8 -> 57.0 | 54.0 -> 50.9 | 53.3 -> 50.1 |
| M2 on RECRUIT | won >= 94, HP lost <= +2 | 99.1 -> 99.4, 16.4 -> 17.0 | | | |

It does what it is for everywhere, and misses one fixed bar: run wins at heat 4, 6.2 points where 4 were allowed. Three variants are used up: **A does not ship.**
No slots were added after that was seen. A run has about two DEFENDs, so 3.3 points a mission (5 allowed) come to some six a run: the two bars do not fit each other.

# Verdict
Neither rule ships. Both are here as patches on the tree of this commit, each with its self-test and its flags:
second-edge.patch (A3, SIGHTLINE_WAVEEDGE), target-stays.patch (B3; B2 = SIGHTLINE_TARGETALONE=0 SIGHTLINE_TARGETOFF=0, B1 = also SIGHTLINE_TARGETFAR=0). They touch the same lines in Program.cs, MissionState.cs and qa-sweep.sh.
Each was played by hand for one mission, in by-hand.md: both played better than the same mission of the fifth campaign. That is one player and one board each.
What stays is the MODETELE line (src/Game.ModeTelemetry.cs).
