Thu Dec 31 23:55:19 UTC 2026 WRITTEN BEFORE THE FIRST RUN OF THE CHANGE (base ea5a3814; so far only saves were made with the old build, s0/s4).
RULE: RESCUE, missions 5-9, tower. A RELAY two floors under the cage (floor 1 at least). Cut once: hostiles on the cage's floor and the roof shocked for a turn, sleepers there wake.
PLANS: KEEP one soldier stays there and cuts as the others stand at the door. SKIP everybody goes up, nobody touches it (= the old mission, exactly). NOW (control): the first one there cuts it and goes on.
Instrument: saved missions 5-9 of act 2 campaigns, all played as RESCUE (SIGHTLINE_REPLAY=sav:5-9:1:Rescue), bot focus+BOTCLEAR; saves slots 1220000-239 heat 0, 1220300-539 heat 4. SIGHTLINE_BOTCAGE.
BARS
 A quiet turns (CLIMB letters q+w) a RESCUE, KEEP against SKIP: -25% or more. I expect the bots NOT to show this (they have about 0.4 there, TOWER 16). Then A2 decides:
 A2 by hand: act 2's mission 9 RESCUE (26 turns, about 9 without a decision, T8-16) and one more, one with each plan: in the KEEP one turns without a decision at most 6, and the SKIP one says itself whether the relay was a real question.
 B KEEP against SKIP: wins within 5 points at heat 0 and at heat 4 (point estimate), pooled within 5 too.
 C NOW not better than the better of KEEP and SKIP by more than 2 points pooled: else it is one more stop on the road.
 D each plan has a price a player can see: KEEP and SKIP differ in at least one of turns, soldiers fallen, HP lost in opposite directions, interval clear of 0. If KEEP is as good or better in everything: dominated, not a choice.
 E campaigns, bot told random, relay on against off, paired, fresh slots 1221000 (heat 0) and 1222000 (heat 4), n 300: act 2 wins within 4 points each.
 F no TIMEOUT, no exception.
One adjustment allowed, then stop. Missed: ships OFF or not at all.
00:55 k0 k4 n0 (bin f1) VOID: the bot cut on its fogged view, unseen hostiles were not shocked. Bug of the bot's path (no Truth scope), not the one adjustment. Same bars, same saves, bin f2.
01:00 VERSION ONE (shock 1 turn), bin f2: k0 whole (n 515), k4 stopped at 418 missions. KEEP against SKIP pooled n 933: wins -0.4 [-2.3,1.4], turns +0.80 [0.59,1.01], fallen -0.04 [-0.14,0.06]; heat 4 alone wins -1.4, fallen +0.08. Bar D MISSED: a price without pay.
THE ONE ADJUSTMENT: the shock holds 2 turns instead of 1 (by hand the guards spent the first one hunkering before anybody was at them). Nothing else. Same bars, same saves.
01:25 VERSION TWO (shock 2 turns), bin f3, all four runs whole (k0 k4 n0 n4), paired on n 1529 missions / 312 slots against i0+i4.
KEEP - SKIP: wins +1.1 [-0.5,2.6] (h0 +1.0, h4 +1.2): B PASSED. turns +0.59 [0.39,0.77], fallen -0.20 [-0.29,-0.10]: D PASSED. quiet +0.29: A MISSED, as with every bot arm; A2 decides.
NOW - SKIP: wins +1.9, fallen -0.37, turns +0.57. NOW - KEEP: wins +0.8 [-0.3,2.0] (C PASSED by its letter, 2 points), but fallen -0.18 [-0.24,-0.11] at the same turns: for a bot, cutting it in passing is the better way to use it. SAY SO.
02:00 E heat 0 (1221000, n 300): off 87.3 on 84.3, -3.0 +-1.9 (9 campaigns lost with the relay that were won without, none the other way; the missions AFTER a KEEP lost 24 of 337 against 5 of 334). Inside the 4 points by the letter, but one-sided. Looked for something that leaks into later missions: nothing found (all state is set anew by SeatFeed).
  Decided BEFORE more data: a second set heat 0, slots 1221300, n 300, both arms. It ships ON only if E pooled over both sets is within 4 points AND its interval is not clear of 0 on the losing side; otherwise OFF.
02:24 second set (1221300, n 300): 87.0 -> 85.7, -1.3 +-1.8. Pooled heat 0 n 600: 87.2 -> 85.0, -2.17 +-1.34, 15 campaigns lost by it, 2 won. Heat 4 (1222000, n 300): 67.7 -> 67.7, 0.0 +-3.1. By the rule written before the second set: OFF.
