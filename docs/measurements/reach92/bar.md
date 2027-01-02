# reach92: what goes through walls, and crits out of the dark

Base e9cf646c. Written 2027-01-01 before any comparison run. What was known then: the diagnosis (base + REACHTELE, no rule changed, slots 1450000-1450199, search, scan layer on), heat 0 and 4 half done, heat 6 and RECRUIT not seen.
Slots: tuning 1450000-1459999, confirmation 1460000-1469999. Paired whole campaigns, one lever at a time, at most three variants each. Tables of the diagnosis and the results: results.txt.

## Fixed bars (confirmation)
run wins within 4 points at heat 0, heat 4 and RECRUIT greedy (n 600 each, RECRUIT greedy never under 24%), within 5 at heat 6 (n 600), act 2 at heat 4 within 7 (n 300). By point value; the intervals are given.

## Is B real? Decided before heat 6 and 8 were seen
It is, if at heat 6 or 8 shots from out of sight make 10% of the downs or more, or if crits of 6 HP or more out of the dark come in half of the runs or more (0.5 a run). Otherwise the rule stays as it is.

## A. PIERCE and CERTAIN SHOT
In the half-done diagnosis: 41% of PIERCE's HP and 45% of CERTAIN SHOT's go through two walls or more at heat 4; a hostile nobody sees is 4% of those on a line.
So walls are the lever. Unseen ones on the line stay hit, and the preview says so in words.
Variant 1: **the second wall stops them** (both verbs, a wall of a house or a run of high blocks; what stands in plain sight is always reached).
Variant 2, only if 1 is too weak for its own targets: also no further than 15 tiles, a rifle's reach. Variant 3, only if 1 costs too much: the third wall stops them.
Own targets, heat 4 and heat 6:
- HP through two walls or more: 0
- the sharpshooters' share of the squad's damage at least 2 points lower
- PIERCEs that take 30 HP or more: a third fewer
- the verbs are still worth having: PIERCE 0.6 uses a mission or more and 12 HP a use or more, CERTAIN SHOT 13 HP a use or more
Tuning on the diagnosis' own slots (n 200, heat 4 and 6): it goes on to confirmation if the own targets hold and run wins are within 6.

Added 00:14, before any win rate of a changed rule was read: the machine is shared and does ~0.35 campaigns a second over both processes, half of what was planned. So the tuning
pairs are cut at the first 100 slots (v4, v6), and the confirmation runs off and on side by side in the order RECRUIT greedy, heat 6, heat 4, act 2, heat 0. What the time limit
cuts off is named as not measured.

Added 00:18, after the tuning of variant 1 (100 pairs at heat 4 and at 6; table in results.txt) and before variant 2 ran: variant 1 misses two of its own targets (the share falls by 1.1 and 0.8 points, not 2;
30+ HP PIERCEs a fourth and a third fewer) while run wins fall by 5.0 and 4.0. So it is variant 2's turn, on the same 100 pairs. Variant 3, the third wall, would take less still and is not run.
If variant 2 reaches its targets and costs more than 6 points at either heat, or does not reach them, no form of the rule goes on to confirmation.

Added 00:58, after the verdict: the 41% and 45% above counted walls to hostiles in plain sight too; the right figures at heat 4 are 38% and 40% (results.txt).
