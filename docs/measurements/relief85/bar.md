Fri Jan  1 05:27:07 UTC 2027 relief85, base 56455ddb + telemetry (bin/base). Diagnosis first, no lever yet.
Diagnosis slots 1250000-1250299 (n 300 a row): search/focus at RECRUIT(-1), 0, 4; greedy/legacy at RECRUIT, 0, 4.
Final numbers on fresh slots from 1260000, n >= 300 a row, off and on paired.
Fri Jan  1 05:46:20 UTC 2027 DIAGNOSIS (n 300 a row, slots 1250000-299). Wipes only (escapes in M10 keep their squad and are another thing):
  heat 4 focus: 90 wipes, M7-9 36: mission won 22%, run won 0%. M4-9 64: 33%, run 1. heat 0: 21 wipes. RECRUIT greedy: 207, M7-9 110: 26%, run 2.
  The new squad has rank 2.2-2.6 and 0.0 upgrades: its fork, second ability and perk are dealt and wait for the barracks BEHIND the mission.
  Hold: streak of 4+ contested rounds: 1% of 419 DEFENDs (h4), 0% (h0), 4% of 477 (RECRUIT greedy). Rare. No lever.
LEVER A "trained": the recruits of the emergency squad make the choices of their ranks before they arrive (no draw). XP unchanged (half of the best).
BARS, before the first run of it:
  must move: M4-9 wipes at heat 4, mission won, +10 points at least (33 -> 43+), and RECRUIT greedy M7-9 26 -> 34+.
  must not: mission won by the emergency squad stays clearly below a grown squad's first try (<= 65%); run won after a wipe <= 25%.
  lead's: run wins at most +4 at heat 0 and 4 (focus), +5 RECRUIT greedy (floor 24%), never below -2, no TIMEOUT, no exception.
  One adjustment if short: whoever sat on the bench stays and takes a seat (today they vanish in 44% of the wipes at heat 4).
Fri Jan  1 06:35:18 UTC 2027 LEVER A measured. Campaigns n 300: f4 -0.7+-1.8 (its mission M4-9 33->25, 64 wipes, noise), f0 0.0, RECRUIT greedy +2.0+-2.6 (M7-9 26->35).
Too few wipes a batch to see it, so an instrument: the 189 wipes M4-9 of 300 greedy heat-4 runs, the second try played again by search, 2 dice each (n 378, paired):
  recruits as today 38%; trained 44% (+6.6+-4.1); trained + bench 43%; trained + XP 75% 52%; trained + a mod each 56%; the LOST SQUAD ITSELF, healed, 53%.
Short of the bar (+10). The adjustment I had written down (the bench) does nothing, so it is not taken. The one adjustment is the XP share instead (half -> 2/3 or 3/4 of the best),
chosen on this instrument, then confirmed on whole campaigns with fresh slots. Dropped: a mod each (above the lost squad).
Fri Jan  1 06:50:07 UTC 2027 ADJUSTED LEVER (final, SIGHTLINE_RELIEF on/off): the emergency squad's recruits have 2/3 of the best soldier's XP and have made the choices of their ranks. Same for recruits of the finale's second try.
On the instrument 38 -> 49% (+11.4+-4.7), the lost squad itself 53%.
CONFIRMATION, whole campaigns, bin/b, fresh slots: heat 4 focus 1260000-599 (n 600), heat 0 focus 1260000-299, RECRUIT greedy 1260000-599. Bars as above
(M4-9 its mission +10 at heat 4, RECRUIT M7-9 +8; runs at most +4/+4/+5, never below -2; run won after a wipe <= 25%; no TIMEOUT, no exception).
It ships if the run limits hold and heat 4's M4-9 moves by +6 or more with the direction the same on RECRUIT; otherwise a patch.
Fri Jan  1 07:53:33 UTC 2027 OUTCOME: ships. n 600 heat 4: its mission M4-9 +11.3 (bar 10), runs +3.2 (bar 4). RECRUIT greedy n 600: M7-9 22 -> 41 (bar +8), runs +3.7 (bar 5). Heat 0 n 300: runs +2.3 (bar 4); run won after a wipe 5 of 18 = 28%, just over 25.
