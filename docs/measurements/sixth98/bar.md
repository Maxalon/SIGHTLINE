# sixth98: a freed captive whose squad is gone plays on only while a lift is within two turns' walk

Rule: `Game.CaptiveStranded` (`SIGHTLINE_LONECAPTIVE=1` restores). Written before any number of this round was read. Fresh slots from 1540000, paired, whole campaigns, search bot, the same binary in both arms, one lever. No slots added after a result.

- run wins within 3 points at heat 4 (n 300) and at heat 6 (n 300)
- RESCUE (missions 3 to 9, no towers) wins within 3 at both heats

## Verdict: missed, the rule is out

Heat 6, n 300, slots 1541000 to 1541299, without the rule and with it (`cmp.py`):

| bar | asked | measured |
|---|---|---|
| run wins | within 3 | 45.7 > 45.3, -0.3 +-1.1 (3 campaigns end otherwise) |
| RESCUE, missions 3 to 9, won | within 3 | 82.6 (n 356) > 75.2 (n 367), **-7.4: missed** |

Heat 4 was started twice and has no number: the first start was killed by a clean-up script of this round, the second was stopped once heat 6 had decided it.

Why: the same 300 campaigns again without the rule, with a line for every turn a captive was alone. 122 were left alone and **71 got out** (58%). By the way to the nearest lift tile, in turns of two actions:

| way | alone | won |
|---|---|---|
| to 1 turn | 22 | 20 |
| to 2 turns | 35 | 25 |
| to 3 turns | 57 | 24 |
| more | 8 | 2 |

Those who do not make it are dead after one to three turns (one of them took eight, on 18x11). So there is no long hopeless walk to cut, by the bots' hands. The turn now says that the mission can still be won and how far the lift is. Words only, no rule, no new measurement.
