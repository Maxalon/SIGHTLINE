# Power curve, build steps 9 and 10: enemy answers and the power index (December 2026)

Instrument: big-board campaign of 10 missions, `SIGHTLINE_BALANCE`, search player unless noted, paired slots. p is the exact
two-sided sign test on the slots only one arm won, not corrected for the number of cells. Missions = mean missions cleared.
Build `0b2730a0` (base `b906d62a` plus the board words of `0578bad2`); later commits on the branch change tests and docs only.

- OFF = `SIGHTLINE_ANSWERS=0 SIGHTLINE_STATBUMP=1`. JSON identical to the base binary outside the `harness` and `levers` blocks
  (heat 4, focus, slots 0-79, on this rule set's merge build; heat 0 the same before the merge).
- CAP = `SIGHTLINE_ANSWERS=0`: only the cap of 2 on the HP and aim that hostiles gain with the mission number.
- ON = both.

## Verdict

**The answers do not make a build matter more, as far as these bots can tell.** Focus minus random moves by +0.9 ± 4.1 points at
heat 4 (p .82) and -1.9 ± 3.6 at heat 0 (p .61). Four different starting kits do no differently against different pods:
interaction p .20, and what looked like one in the first range was gone in the second. The pods differ from one another in
difficulty and in what they do; that is all that is shown. The step costs no difficulty at heat 4.

## Total effect

| heat | player, build | slots | off | on | delta | p | missions |
|---|---|---|---|---|---|---|---|
| 0 | search, focus | 0-159 | 70.6% | 71.9% | +1.2 | .85 | -0.05 |
| 0 | search, focus | 160-319 | 66.2% | 73.1% | +6.9 | .12 | +0.11 |
| 0 | search, focus | all 320 | 68.4% | 72.5% | +4.1 | .15 | +0.03 |
| 0 | search, random | 0-159 | 60.6% | 68.8% | +8.1 | .08 | +0.29 |
| 0 | search, random | 160-319 | 66.2% | 70.0% | +3.8 | .38 | +0.16 |
| 0 | search, random | all 320 | 63.4% | 69.4% | +5.9 | .04 | +0.23 |
| 0 | greedy | 0-159 | 20.0% | 25.6% | +5.6 | .23 | 0.00 |
| 4 | search, focus | 0-159 | 37.5% | 38.8% | +1.2 | .89 | -0.03 |
| 4 | search, focus | 160-319 | 29.4% | 35.6% | +6.2 | .17 | +0.36 |
| 4 | search, focus | all 320 | 33.4% | 37.2% | +3.8 | .26 | +0.17 |
| 4 | search, random | 0-159 | 27.5% | 31.9% | +4.4 | .38 | -0.02 |
| 4 | search, random | 160-319 | 27.5% | 28.8% | +1.2 | .87 | +0.17 |
| 4 | search, random | all 320 | 27.5% | 30.3% | +2.8 | .38 | +0.08 |
| 4 | greedy | 0-159 | 1.9% | 3.8% | +1.9 | .38 | -0.09 |

All ten cells point up. Heat 0 is a few points easier than it was, and it was already above 60%: something for the final ladder.

By lever (focus):

| heat | slots | cap - off | p | answers - cap | p |
|---|---|---|---|---|---|
| 0 | 0-159 | -1.9 | .58 | +3.1 | .47 |
| 0 | 160-319 | +5.0 | .12 | +1.9 | .74 |
| 0 | all 320 | +1.6 | .49 | +2.5 | .40 |
| 4 | 0-159 | +4.4 | .21 | -3.1 | .58 |
| 4 | 160-319 | +8.8 | .004 | -2.5 | .68 |
| 4 | all 320 | +6.6 | .003 | -2.8 | .44 |

The cap makes heat 4 easier; the pods probably take part of it back.

## Focus minus random

| heat | slots | off | p | on | p |
|---|---|---|---|---|---|
| 0 | 0-159 | +10.0 | .04 | +3.1 | .53 |
| 0 | 160-319 | 0.0 | 1.0 | +3.1 | .52 |
| 0 | all 320 | +5.0 | .13 | +3.1 | .31 |
| 4 | 0-159 | +10.0 | .04 | +6.9 | .15 |
| 4 | 160-319 | +1.9 | .78 | +6.9 | .17 |
| 4 | all 320 | +5.9 | .08 | +6.9 | .04 |

## Per pod, as met in play

Missions 3-9, focus and random together, 640 campaigns a heat. From mission 7 a mission holds two kinds and counts for both, so
a pod's win rate is not its own doing; "none" are the SUPPLY nodes, which are easier anyway. Uses: missions with that kind alone.

| heat | pod | missions | share | win | turns | lost | uses a mission | missions with a use |
|---|---|---|---|---|---|---|---|---|
| 0 | none | 770 | 24% | 97.5% | 7.3 | -0.19 | | |
| 0 | SHIELD WALL | 688 | 22% | 93.9% | 7.7 | 0.27 | 0.38 | 25% |
| 0 | GUN BATTERY | 637 | 20% | 95.6% | 7.7 | 0.14 | 0.71 | 50% |
| 0 | HOUND PACK | 677 | 21% | 91.0% | 7.8 | 0.26 | 0.39 | 29% |
| 0 | AID STATION | 639 | 20% | 93.6% | 7.8 | 0.29 | 0.19 | 16% |
| 0 | SNIPER NEST | 694 | 22% | 89.0% | 8.1 | 0.56 | 0.02 | 2% |
| 4 | none | 589 | 23% | 86.8% | 8.3 | 0.51 | | |
| 4 | SHIELD WALL | 511 | 20% | 73.2% | 9.1 | 1.26 | 0.30 | 19% |
| 4 | GUN BATTERY | 469 | 19% | 72.5% | 8.9 | 1.12 | 0.67 | 49% |
| 4 | HOUND PACK | 488 | 19% | 74.6% | 8.9 | 1.10 | 0.60 | 38% |
| 4 | AID STATION | 480 | 19% | 74.6% | 8.9 | 1.21 | 0.15 | 14% |
| 4 | SNIPER NEST | 528 | 21% | 70.1% | 9.3 | 1.50 | 0.03 | 3% |

Lost = soldiers at the start minus soldiers at the end; a freed captive who joins counts as a gain.

What a "use" is, and what happened otherwise (both heats):
- WALL: a shot at a body the shield covers. Of 2537 shots at the others, 19% were covered, 33% came round the shield, 12% from
  above, 16% after the shield was dead, 6% while it was held down, 14% at a body that had strayed.
- AID: a body kept up, 260 times. 932 died after their medic, 24 while it was held down, 153 out of its reach or sight:
  the search player already kills the medic first.
- NEST: a locked shot, 33 times out of 593 locks. 81 locks were broken by its target leaving the line, 36 by a wound, 42 by a
  pin; most of the rest ended with the sniper dead. The nest is hard because of where it sits. Its rule is a threat that is
  answered, and rarely a shot.
- BATTERY: a shell called (703). PACK: a soldier who lost an action (490).

## Every mission the same pod

`SIGHTLINE_ANSWER=<kind>`, heat 4, focus, slots 0-79, against CAP. One range, and missions 1-2 hold the pod too, which they never do
in play: read the order, not the size. Taken before the hound got one more HP.

| pod | runs won | p | missions cleared | p |
|---|---|---|---|---|
| none | 43.8% | | | |
| WALL | 30.0% | .09 | -1.19 | .02 |
| NEST | 32.5% | .18 | -1.00 | .06 |
| AID | 36.2% | .38 | -0.79 | .11 |
| BATTERY | 43.8% | 1.0 | -0.21 | .65 |
| PACK | 52.5% | .26 | +0.50 | .30 |

## Kits against pods: the real test

Four pieces given at the start (`SIGHTLINE_STARTKIT`), random build after that, every mission the same pod, heat 4, 160 campaigns
a cell. Fire `IRD,IRD,PYE,WLD`, mark `TRC,TRC,RLY,PKH`, pin `LDS,LDS,KBX`, watch `RFX,GRD,KLN,VLY`. Mean missions cleared:

| kit | WALL | BATTERY | PACK | AID | NEST |
|---|---|---|---|---|---|
| fire | 6.32 | 6.71 | 6.85 | 6.04 | 5.26 |
| mark | 6.25 | 6.58 | 7.24 | 5.67 | 5.55 |
| pin | 5.14 | 6.71 | 6.51 | 5.46 | 4.66 |
| watch | 5.53 | 6.57 | 6.56 | 5.09 | 4.95 |

Interaction (permutation of kit labels in a slot and pod, 2000 rounds): p .21 on slots 0-79, .52 on 80-159, .20 together. The
residuals of the two ranges correlate at r = .17.

On slots 0-79 the wall looked harder on pin and watch than on fire and mark (+1.15 ± 0.38 missions, p .002). That contrast was picked
after seeing the table, so it was tested on slots 80-159: -0.10 ± 0.33, p .77. It is not there. Kits and pods each matter by themselves.

Not covered: these bots do not choose a route by the pods on the node cards. Whether a person who does gains by it is not measured.

## The power index (`SIGHTLINE_POWERTEST=1` on a batch, `src/Game.Power.cs`)

The squad before every mission, healed, against the same eight hostiles (six of 7 HP, two of 10, all awake) on three 18x11 boards.
Index = HP removed per player turn, mission 1 = 100. Focus, 40 campaigns a heat, first try at a mission; later rows hold only the
squads that got there. Stops at 15 turns.

| mission | target | heat 0 (± SE) | turns | heat 4 (± SE) | turns |
|---|---|---|---|---|---|
| 1 | 100 | 100 | 10.7 | 100 | 10.7 |
| 2 | | 95 ± 5 | 10.2 | 103 ± 5 | 10.0 |
| 3 | 150 | 110 ± 5 | 10.1 | 126 ± 6 | 9.2 |
| 4 | | 155 ± 7 | 7.8 | 175 ± 7 | 7.0 |
| 5 | 220 | 178 ± 7 | 7.1 | 191 ± 7 | 6.5 |
| 6 | | 194 ± 5 | 6.2 | 188 ± 6 | 6.4 |
| 7 | | 201 ± 6 | 5.9 | 205 ± 7 | 5.9 |
| 8 | 320 | 209 ± 7 | 5.8 | 211 ± 12 | 5.9 |
| 9 | | 208 ± 8 | 5.8 | 209 ± 10 | 5.8 |
| 10 | 400 | 223 ± 7 | 5.5 | 225 ± 7 | 5.4 |

**Target missed.** Power about doubles, nearly all of it between missions 3 and 6, and is flat after that. The gate (mission-9 squads need under half
the turns of mission 2) fails: 10.2 to 5.6 turns at heat 0 (17 squads), 10.2 to 5.9 at heat 4 (12).
The fixed force has 62 HP; a strong squad spends turns walking to it, which presses the late rows down by an unknown amount.
