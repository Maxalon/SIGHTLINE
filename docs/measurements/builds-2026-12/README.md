# Planned builds: what makes a build matter more than luck (December 2026)

Program item 7 (a) and (b). Instrument: big-board campaign of 10 missions, `SIGHTLINE_BALANCE`, search player, slots paired by number.
± is one standard error of the paired difference; p is the exact two-sided sign test on the slots only one arm won, not corrected for the
number of cells. Base `6061ebab`. Exploration used slots 0-639, the confirmation slots 2000-2319, which nobody had looked at before.

Restore flags: `SIGHTLINE_SPECIALIST=0 SIGHTLINE_GIFTS=1 SIGHTLINE_ARMORCAP=99 SIGHTLINE_LATE=0`. With all four the JSON equals the base
binary's outside the `harness` and `levers` blocks (heat 0 and 4, focus and random, slots 0-39, 40 campaigns a cell).

## What ships

1. **SPECIALIST**: four upgrades of one line (tag) on a soldier are worth +2 damage a shot and 1 less damage a hit, six twice that.
2. **FORTIFIED and RAPID DEPLOY** are no longer offered.
3. **Armor stops at 3** a hit.
4. **The campaign's shape**: a quarter fewer hostiles in missions 3 to 6; +7, +9, +12, +15 HP per hostile in missions 7 to 10.
5. The `focus` bot follows a soldier's longest line, the number the cards print (`SIGHTLINE_BOTLINES=0` = the old bot). This is a change of the
   instrument, not of the game, and the table keeps the two apart.

## Confirmation (n = 320 per cell, slots 2000-2319)

| heat | tree | random | focus | focus - random | p | missions | turns a mission, focus / random |
|---|---|---|---|---|---|---|---|
| 4 | base | 29.1% | 36.9% | +7.8 ± 3.2 | .02 | +0.49 | 7.6 / 7.8 |
| 4 | new, old bot | 35.0% | 49.1% | +14.1 ± 3.1 | .00001 | +0.13 | 7.3 / 7.8 |
| 4 | **new** | 35.0% | 55.0% | **+20.0 ± 3.3** | < .00001 | +0.54 | 7.2 / 7.8 |
| 0 | base | 70.0% | 75.0% | +5.0 ± 2.9 | .11 | +0.31 | 7.0 / 7.0 |
| 0 | new, old bot | 68.8% | 76.2% | +7.5 ± 2.8 | .01 | +0.01 | 6.6 / 7.1 |
| 0 | **new** | 68.8% | 79.1% | **+10.3 ± 2.7** | .0003 | +0.22 | 6.5 / 7.1 |

Named plans on the new tree against random: heat 4 KILL 60.6% (+25.6 ± 3.3), ARMOR 59.7% (+24.7 ± 3.2), MARK 52.2% (+17.2 ± 3.5);
heat 0 KILL 79.7% (+10.9 ± 2.7). On the base tree a bot that takes the best single piece and ignores the rest had +9.1 ± 3.0 and +4.7 ± 3.0.

**How much of it is the game?** The rise of the gap, slot by slot: heat 4 +12.2 ± 4.6 with the new bot, +6.2 ± 4.4 with the old bot in both trees;
heat 0 +5.3 ± 4.0 and +2.5 ± 4.1. So the rise at heat 4 is beyond noise only together with a bot that reads the cards, and at heat 0 it is not
beyond noise at all; what is certain there is that a plan beats luck on the new tree.

**Level.** Random picks win about as often as before (heat 4 +5.9 ± 3.3, p .09; heat 0 -1.2 ± 3.2). A planner wins more: heat 4 +18.1 ± 3.5, heat 0
+4.1 ± 2.9. The greedy player, the stand-in for an inexperienced one, at heat 0 (slots 2000-2159, n = 160): 31.2% before, 36.2% after (+5.0 ± 4.7).

**First-try wins, turns** (heat 4):

| mission | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|
| base, random | 67% 9.0t | 71% 9.4t | 84% 9.2t | 77% 9.5t | 84% 9.3t | 84% 9.4t | 93% 8.2t | 99% 5.7t |
| new, random | 85% 8.4t | 84% 8.8t | 91% 8.3t | 89% 8.3t | 71% 9.6t | 74% 9.9t | 86% 9.3t | 94% 6.4t |
| base, focus | 71% 9.1t | 76% 9.1t | 82% 9.1t | 74% 9.6t | 92% 8.5t | 95% 8.5t | 92% 8.2t | 99% 5.5t |
| new, focus | 81% 8.5t | 86% 8.3t | 95% 7.7t | 96% 7.3t | 90% 8.6t | 93% 8.2t | 94% 7.9t | 98% 6.0t |

Averaged over a run no cell got longer by more than 2%, and planned runs got shorter by 6 to 7%. By mission the longest step at heat 4 is mission 9
for a random build (+13%). **At heat 0 a random build takes 18% longer in mission 7 (7.3 to 8.6 turns) and 17% longer in mission 8 (7.6 to 8.9)**; a planned
one is no slower there. That is the price of tougher late hostiles for a squad that cannot hit harder.

## Power

`SIGHTLINE_POWERTEST=1`, heat 4, slots 2000-2159, squads as they stood before the mission. Index 100 = hostile HP removed a turn by the squads at
mission 1, all batches pooled (one batch has three such fights, so its own index is noise; the report prints hp/turn now). Runs still alive at mission 10: 45, 60, 59, 92.

| the eight hostiles | tree, build | m3 | m5 | m6 | m8 | m10 | turns at m10 |
|---|---|---|---|---|---|---|---|
| as always (7 and 10 HP) | base, random | 142 | 251 | 261 | 325 | 348 | 4.8 |
| as always (7 and 10 HP) | base, focus | 151 | 234 | 242 | 286 | 282 | 5.3 |
| as always (7 and 10 HP) | new, random | 138 | 220 | 232 | 280 | 310 | 5.0 |
| as always (7 and 10 HP) | **new, focus** | 141 | 230 | 254 | 300 | 332 | 4.8 |
| +12 HP each (`SIGHTLINE_POWERHP=12`) | base, random | 142 | 294 | 339 | 499 | 555 | 7.0 |
| +12 HP each (`SIGHTLINE_POWERHP=12`) | base, focus | 158 | 330 | 373 | 500 | 543 | 7.4 |
| +12 HP each (`SIGHTLINE_POWERHP=12`) | new, random | 140 | 287 | 359 | 533 | 633 | 6.5 |
| +12 HP each (`SIGHTLINE_POWERHP=12`) | **new, focus** | 149 | 392 | 481 | 645 | 683 | 5.9 |

Against the old eight the curve did not move: from mission 7 on every squad clears them in about five turns, most of them walking, so extra damage is
wasted and the target of 400 cannot be reached there. Against hostiles as tough as the late campaign's, a planned squad grows from 481 (mission 6) to
645 (8) to 683 (10) and is ahead of the base tree's from mission 5 on; a random one ends less far ahead. The squads are survivors, not paired.

## Diagnosis: which lever moves the gap (heat 4, exploration slots, not confirmation)

Lead over random picks in points, n = 240 a cell (320 for base), one standard error 3 to 4. `best` = the best single piece, `armor`, `kill`, `watch`,
`mark` = a bot that wants a named list of pieces.

| lever | random wins | best | armor | kill | watch | mark |
|---|---|---|---|---|---|---|
| base | 30% | +15.3 | +20.3 | +5.9 | +1.2 | +2.8 |
| no FORTIFIED, RAPID DEPLOY | 28% | -0.4 | +14.6 | -2.9 | -10.0 | -2.5 |
| tougher foes (+3 HP), 2 fewer | 42% | +6.2 | +15.0 | +4.6 | -6.2 | +1.7 |
| tougher foes, softer hits | 37% | +5.0 | +12.9 | +0.4 | -5.4 | +5.0 |
| capstone at rank 3 | 33% | +15.0 | | +8.3 | | |
| doctrine every second mission | 20% | +1.7 | +15.4 | +3.3 | +0.4 | +1.2 |
| no F/RD, armor stops at 2 | 28% | | +8.3 | -2.9 | | |
| no F/RD, faster ranks | 34% | | +17.9 | +0.8 | -9.2 | |
| no F/RD, aim and crit talents also pay damage | 36% | -2.5 | +11.7 | -4.2 | -11.7 | -5.4 |
| no F/RD, specialist at 5 (+3, armor 2) | 33% | | +17.1 | +4.2 | -5.4 | +4.6 |
| no F/RD, flatter campaign | 32% | +5.4 | +20.4 | 0.0 | -8.8 | -3.3 |
| **no F/RD, specialist 4/6, flatter campaign** | 45% | | +22.5 | +17.5 | | +8.8 |
| **the same, armor stops at 3, more late HP (shipped)** | 35% | | +25.8 | +23.8 | | |

- **The old lead was two doctrines.** Take FORTIFIED and RAPID DEPLOY out and the bot that picks the best single piece has no lead at all.
- **Only doctrines were a decision.** Rolling dice for one kind of choice and planning the rest costs (n = 320): doctrines 10.0 ± 2.9 points, talents
  0.0 ± 2.0, forks -5.9 ± 2.7, second verbs +2.5 ± 1.9, shop -4.4 ± 3.1.
- **Runs were decided before a build existed.** 45% of heat-4 runs ended before mission 6, in every arm, and each mission after 7 was easier than
  the one before. A soldier had 2.7 pieces of one line at mission 6 by luck, 3.5 to 4 by plan; 4.4 and 6 to 7 at mission 10.
- **No lever does it alone.** The reward for a line and the later campaign only work together; tougher foes, early capstones, fast ranks and more
  damage on talents do not move the gap.
- **Upgrades as such matter a lot:** a squad that takes none wins 0% at heat 4 against 32% with random picks (n = 160).

## Weak spots

- **The watch line is still a poor plan** (+4.6 ± 4.0 on slots 0-239 with a slightly earlier version, not in the confirmation). The bots use overwatch
  badly, so this may be them.
- Four changes were measured together. The table above shows that the first two and the last need each other; the armor limit alone was only
  measured at 2.
- Hostiles in missions 9 and 10 have about twice the HP they had. The bots do not take longer; whether it feels like a sponge only a person can say.
- The late HP is the same at every heat, so it weighs more, relatively, on heat 0.
