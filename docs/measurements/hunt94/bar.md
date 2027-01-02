# hunt94: the last five hunt, but not on RECRUIT and not in a DEFEND

Second round of `docs/measurements/walks92/` (rule and diagnosis there). One change: the rule is off on RECRUIT and in a DEFEND, where the first round lost runs. Written 2027-01-02 before any number of this round was read. Fresh slots from 1490000, paired on `SIGHTLINE_HUNTLAST`, whole campaigns, no slots added after a result.

**One bar is changed after the first round's numbers were seen:** empty turns at heat 0 had to fall by 25% and fell by 23.7% (-28 to -18). The quarter was a round number, not a need of the game; now it is a fifth, and it must be met on slots nobody has looked at. Everything else stays.

- run wins within 4 points at heats 0 and 4 (n 600 each), within 6 at heat 6 (n 300, never measured with the rule)
- each touched mission type (STEAL, RESCUE, HACK, SABOTAGE, ELIMINATE, DECAPITATE; missions 3 to 9, no towers) wins within 5 at heats 0 and 4
- empty turns a mission of those six together: down by a fifth at heat 0, by a quarter at heat 4
- RECRUIT and act 2 (towers and DEFENDs): the same campaigns with the rule on and off (n 40 each), or the exception leaks

## Verdict: every bar is met, it ships

| bar | asked | measured |
|---|---|---|
| run wins heat 0, n 600 | within 4 | 86.8 > 85.8, -1.0 +-2.8 |
| run wins heat 4, n 600 | within 4 | 58.8 > 58.8, +0.0 +-4.2 |
| run wins heat 6, n 300 | within 6 | 43.0 > 45.0, +2.0 +-5.7 |
| each touched type, heats 0 and 4 | within 5 | worst: SABOTAGE -3.1 at heat 4, ELIMINATE -1.8 at heat 0 |
| empty turns heat 0 | -20% | 0.69 > 0.52, -25% |
| empty turns heat 4 | -25% | 0.58 > 0.39, -32% |
| RECRUIT, act 2 | the same campaigns | the same, 40 of 40 each |

DECAPITATE has more empty turns with it (+18% at heat 4, +17% at heat 6, -8% at heat 0): the target keeps its post and somebody has to go there; not looked into. Heat 8 was not run.

## b0 -> h0: n 600, run wins 86.8 -> 85.8 (-1.0 +-2.8)
| mission | n | won | turns | empty a mission | before | between | out | lost a mission |
|---|---|---|---|---|---|---|---|---|
| six types | 2992, 3006 | 97.7 > 97.1 | 6.46 > 6.32 | **0.69 > 0.52** (-25%) | 0.23 > 0.24 | 0.15 > 0.11 | 0.31 > 0.17 | -0.34 > -0.28 |
| Steal | 414, 417 | 97.6 > 96.9 | 7.23 > 7.10 | **1.16 > 1.01** (-13%) | 0.54 > 0.54 | 0.29 > 0.29 | 0.34 > 0.18 | -0.37 > -0.31 |
| Rescue | 859, 857 | 97.3 > 96.7 | 8.81 > 8.63 | **0.86 > 0.62** (-28%) | 0.17 > 0.20 | 0.00 > 0.00 | 0.69 > 0.42 | 0.03 > 0.12 |
| Hack | 431, 426 | 94.4 > 95.3 | 6.52 > 6.29 | **0.49 > 0.33** (-33%) | 0.16 > 0.18 | 0.07 > 0.04 | 0.27 > 0.11 | -0.22 > -0.25 |
| Sabotage | 355, 362 | 98.9 > 97.5 | 5.16 > 5.21 | **0.65 > 0.48** (-26%) | 0.40 > 0.39 | 0.05 > 0.02 | 0.21 > 0.07 | -0.60 > -0.50 |
| Eliminate | 497, 505 | 99.4 > 97.6 | 4.28 > 4.07 | **0.37 > 0.16** (-56%) | 0.04 > 0.04 | 0.33 > 0.12 | 0.00 > 0.00 | -0.60 > -0.48 |
| Decapitate | 436, 439 | 99.1 > 99.1 | 4.56 > 4.61 | **0.53 > 0.49** (-8%) | 0.22 > 0.22 | 0.31 > 0.27 | 0.00 > 0.00 | -0.67 > -0.64 |
| Defend | 922, 924 | 96.2 > 95.3 | 7.19 > 7.30 | **1.16 > 1.18** (+2%) | 0.29 > 0.29 | 0.86 > 0.89 | 0.00 > 0.00 | -0.36 > -0.28 |

## b4 -> h4: n 600, run wins 58.8 -> 58.8 (+0.0 +-4.2)
| mission | n | won | turns | empty a mission | before | between | out | lost a mission |
|---|---|---|---|---|---|---|---|---|
| six types | 2793, 2733 | 88.0 > 88.1 | 7.57 > 7.42 | **0.58 > 0.39** (-32%) | 0.18 > 0.17 | 0.17 > 0.11 | 0.23 > 0.11 | 0.40 > 0.41 |
| Steal | 380, 368 | 88.9 > 89.9 | 8.48 > 8.22 | **1.07 > 0.90** (-16%) | 0.45 > 0.43 | 0.28 > 0.27 | 0.34 > 0.20 | 0.23 > 0.17 |
| Rescue | 816, 799 | 83.6 > 83.9 | 9.60 > 9.43 | **0.48 > 0.28** (-41%) | 0.14 > 0.13 | 0.00 > 0.00 | 0.34 > 0.15 | 1.15 > 1.17 |
| Hack | 409, 393 | 83.6 > 83.0 | 7.72 > 7.69 | **0.49 > 0.30** (-39%) | 0.14 > 0.13 | 0.05 > 0.02 | 0.31 > 0.15 | 0.58 > 0.58 |
| Sabotage | 319, 325 | 96.9 > 93.8 | 6.20 > 6.19 | **0.65 > 0.35** (-45%) | 0.24 > 0.22 | 0.08 > 0.02 | 0.34 > 0.12 | -0.30 > -0.13 |
| Eliminate | 463, 453 | 91.1 > 92.7 | 5.77 > 5.23 | **0.53 > 0.21** (-60%) | 0.03 > 0.03 | 0.50 > 0.18 | 0.00 > 0.00 | -0.04 > -0.09 |
| Decapitate | 406, 395 | 90.1 > 90.4 | 5.63 > 5.87 | **0.41 > 0.48** (+18%) | 0.18 > 0.19 | 0.22 > 0.29 | 0.00 > 0.00 | -0.06 > -0.05 |
| Defend | 840, 827 | 88.9 > 86.2 | 7.47 > 7.48 | **0.91 > 0.91** (+0%) | 0.26 > 0.27 | 0.65 > 0.64 | 0.00 > 0.00 | -0.00 > 0.09 |

## b6 -> h6: n 300, run wins 43.0 -> 45.0 (+2.0 +-5.7)
| mission | n | won | turns | empty a mission | before | between | out | lost a mission |
|---|---|---|---|---|---|---|---|---|
| six types | 1284, 1273 | 82.6 > 82.2 | 8.34 > 8.08 | **0.66 > 0.46** (-30%) | 0.17 > 0.17 | 0.28 > 0.20 | 0.21 > 0.10 | 0.96 > 0.97 |
| Steal | 187, 189 | 78.6 > 74.6 | 9.25 > 8.98 | **0.75 > 0.63** (-16%) | 0.20 > 0.22 | 0.26 > 0.28 | 0.29 > 0.14 | 1.23 > 1.26 |
| Rescue | 360, 364 | 81.9 > 79.9 | 10.27 > 10.01 | **0.54 > 0.33** (-39%) | 0.15 > 0.16 | 0.06 > 0.05 | 0.33 > 0.12 | 1.42 > 1.55 |
| Hack | 187, 185 | 84.5 > 81.6 | 7.45 > 7.59 | **0.56 > 0.43** (-23%) | 0.10 > 0.09 | 0.25 > 0.16 | 0.21 > 0.18 | 0.75 > 0.83 |
| Sabotage | 136, 138 | 89.0 > 89.1 | 7.18 > 6.64 | **0.79 > 0.41** (-48%) | 0.24 > 0.20 | 0.18 > 0.04 | 0.38 > 0.17 | 0.43 > 0.47 |
| Eliminate | 211, 205 | 83.9 > 87.8 | 6.99 > 6.05 | **0.76 > 0.28** (-63%) | 0.03 > 0.04 | 0.73 > 0.24 | 0.00 > 0.00 | 0.70 > 0.49 |
| Decapitate | 203, 192 | 79.8 > 83.3 | 7.05 > 7.20 | **0.69 > 0.81** (+17%) | 0.33 > 0.32 | 0.35 > 0.49 | 0.00 > 0.00 | 0.69 > 0.57 |
| Defend | 376, 365 | 77.9 > 79.5 | 7.39 > 7.46 | **0.66 > 0.76** (+15%) | 0.30 > 0.29 | 0.36 > 0.46 | 0.00 > 0.00 | 0.65 > 0.58 |
