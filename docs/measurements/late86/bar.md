Fri Jan  1 08:39:45 UTC 2027 late86, base ed1bd479 + telemetry (KFOE lines). Diagnosis slots 1270000-1270299, search/focus, scan layer on, n 300 a row. Heat 0 and 4 read, 2 and 6 still running. No run of the lever yet.
M7-9, heat 0 -> heat 4: mean HP of a hostile 18.0 -> 24.6; hits a kill 2.09 -> 2.65; dead in two hits or less 77 -> 47%; shots a mission 15.9 -> 20.7; turns 6.6 -> 7.8;
 CERTAIN SHOT kills a fresh hostile 65 -> 2%; a frag takes 17.8 -> 13.6% of a body's HP. M4-6, where heat adds no late HP: 1.81 -> 1.95 hits a kill, 11.1 -> 12.7 HP. So it is HP and it bites at mission 7.
LEVER: heats 2 and 4 give up their HP from mission 7 (+2, +3); instead from mission 7 a group shoots back at a kill once a TURN (heat 2), and every kill is answered, each mate once a turn (heat 4).
 The rule exists from mission 3 (once a fight, and only if the group has not fired); shot card, verbs in hand and Codex tell it already. No bodies, no board size. Heat 5's +1 HP stays.
BARS
 1 heat 0 and RECRUIT greedy: not one campaign differs (neither reaches the rule) - that is stricter than +-2 and the floor of 24%.
 2 heat 2, 4, 6: run wins within +-4 of today, paired, n 600 each on fresh slots from 1280000; 0 > 2 > 4 > 6 kept.
 3 heat 4, M7-9: hits a kill 2.65 -> 2.35 or less; dead in two hits or less 47 -> 60% or more.
 4 heat 4, M7-9: CERTAIN SHOT kills a fresh hostile 2 -> 25% or more; a frag's share of HP over all it hits 19.4 -> 22.5% or more.
 5 heat 4, M7-9: turns a mission not longer (+0.2 at most); answers 1 to 4 a mission (felt, not a storm); soldiers lost a mission within +-0.25.
 6 no TIMEOUT, no exception.
ONE ADJUSTMENT at most (how often a group answers, or how much of the HP goes), chosen on 1270000-299, then the confirmation. A miss: patch under docs/measurements/late86/.
Fri Jan  1 08:57:20 UTC 2027 heat 2 and 6 read: HP 20.8 / 25.6, hits a kill 2.38 / 2.74, two hits or less 62 / 42%, CERTAIN SHOT kills fresh 35 / 0.3%. First runs of the lever started 08:57, after the bars above were written.
Fri Jan  1 09:28:20 UTC 2027 FIRST DOSE measured (1270000-299, n 300): heat 2 +4.0 +-3.2, heat 4 +5.0 +-4.4, heat 6 +8.0 +-4.9 run wins: too easy, bar 2 missed. The HP alone is worth 9.0 +-4.0 at heat 4, the answers took back 4.0 +-3.2. Bars 3, 4, 5 met
 (heat 4 M7-9: 2.22 hits, 70% in two or less, CERTAIN SHOT kills fresh 53%, frag 24.2% a throw, turns 7.80 -> 7.35, 2.2 answers a mission). Heat 4 answers hardly more often than heat 2 (2.2 against 2.1): a group seldom loses two in a turn with a mate free.
THE ONE ADJUSTMENT, written before its run: the rule starts at mission 5 (missions 5 and 6 are the easiest stretch: 98-99% at heat 4, a hole between 93 and 91), and at heat 4 TWO mates answer a kill. HP stays as in the first dose.
 If it holds bars 2-6 on 1270000-299 it goes to the confirmation (1280000, n 600 at heats 2, 4, 6); if it misses there, a patch.
Fri Jan  1 09:48:15 UTC 2027 ADJUSTED LEVER on 1270000-299 (n 300): heat 2 +1.0 +-4.1, heat 4 +2.3 +-4.9, heat 6 +6.7 +-5.8. Heats 2 and 4 hold; heat 6 misses by its point value, its interval reaches from 1 to 12.
 By the sentence above that would end here. I deviate in one thing and say so: the lever goes UNCHANGED to the confirmation, because these slots cannot tell 4 from 7 at heat 6 and the fresh ones are an unbiased test.
 The fresh slots alone decide: heat 2, 4 AND 6 within +-4 by point value, n 600 each. No second adjustment. If heat 6 (or any) is outside: patch.
Fri Jan  1 10:16:04 UTC 2027 CONFIRMATION running. c0=d0, r0=r1 (RECRUIT greedy 65/100 both), f4=d4 : not one campaign differs. Third worker takes the b halves from the end.
Fri Jan  1 11:18:20 UTC 2027 CONFIRMATION, slots 1280000-599, n 600 a row: heat 2 74.8 -> 76.5 (+1.7 +-3.1), heat 4 64.0 -> 68.7 (+4.7 +-3.6), heat 6 43.8 -> 47.2 (+3.3 +-3.7).
 Heat 4 is outside +-4, and its interval excludes 0: today's heat 4 is harder. BAR 2 MISSED. No second adjustment: patch, not shipped.
ALL BARS
 1 met: not one campaign differs. 2 MISSED at heat 4 (+4.7), met at 2 and 6. Order of the rungs kept (76.5 > 68.7 > 47.2).
 3 met: 2.68 -> 2.25 hits a kill, 46 -> 69% dead in two or less. 4 met: CERTAIN SHOT kills fresh 2 -> 43%, frag 20.3 -> 23.4% a throw (close to its bar of 22.5).
 5 met: turns 7.76 -> 7.20, 2.8 answers a mission, 0.59 -> 0.40 soldiers lost. 6 met.
 (Heat 4 today on these fresh slots: 64.0; on the first 300: 67.0. All 900 slots together, the first 300 chosen on: +1.4, +3.9, +4.4.)
answers.patch: `git apply` on main 323313d4. Release 0 warnings, RETURNTEST (red with SIGHTLINE_HEATANSWER=0), LADDERTEST, CODEXTEST, SAVETEST, MISSIONSAVETEST, PAIRTEST pass on it. No full sweep and no monkey run.
Not measured: act 2, RECRUIT's own bot above greedy, heats 7 and 8.

SECOND EXPERIMENT, written Fri Jan  1 11:20:16 UTC 2027 before any run of it.
 It was suggested by the result of the first, so only slots never used count (1300000-1329999). No tuning slots, no adjustment, no stopping early, no second chance.
LEVER: answers.patch unchanged, but ELITE CADRE keeps +1 HP from mission 7 (today +3, first version 0); HARDENED 0 (today +2). Today's rules = the same build with SIGHTLINE_HEATANSWER=0. Tree: main 323313d4.
BARS, by point value, paired, n 600 a heat on 1300000-599
 1 heat 2, 4 and 6 within +-4 of today; order of heats kept.
 2 heat 0 and RECRUIT greedy bit-identical, 50 runs each (1304000-049), against the build without the patch.
 3 heat 4, missions 7-9 (first tries): hits a kill <= 2.45; dead in two hits or less >= 57%; CERTAIN SHOT kills a fresh hostile >= 20%; turns not more than +0.2; answers 1-4 a mission; soldiers lost within +-0.25.
 4 no TIMEOUT, no exception.
REPORTED, gating only outside +-7 (n 300 a side): heat 8 (1301000-299), act 2 at heat 4 (1302000-299), a WATCH squad at heat 4 (SIGHTLINE_BOTPLAN=LINE:WATCH, 1303000-299).
 WATCH against the rest: its gain minus the gain of the focus bot at heat 4, with the error of the difference.
Any bar missed: source reverted, patch and tables kept.
Fri Jan  1 12:38:56 UTC 2027 SECOND EXPERIMENT, gating runs in (1300000-599, n 600 a heat): heat 2 73.5 -> 73.8 (+0.3 +-3.1), heat 4 62.2 -> 68.8 (+6.7 +-3.6), heat 6 44.5 -> 47.8 (+3.3 +-3.8).
 BAR 1 MISSED at heat 4. Heat 4 M7-9: 2.68 -> 2.33 hits a kill, 46 -> 65% in two or less, CERTAIN SHOT kills fresh 2 -> 34%, turns 7.99 -> 7.45, answers 2.75: met. Soldiers lost 0.72 -> 0.43 (-0.29): MISSED by 0.04.
 Bar 2 met: not one of 50 + 50 campaigns differs (44 and 31 won). Patch. The reported runs still finish.
 A slip of mine: a trailing blank in the queue file joined two lines, so Q8 and PA did not start and were queued again with the same arguments.
Fri Jan  1 13:18:24 UTC 2027 REPORTED RUNS (n 300 a side): heat 8 14.0 -> 14.7 (+0.7 +-4.4), act 2 at heat 4 67.3 -> 66.0 (-1.3 +-5.1), WATCH squad at heat 4 58.0 -> 64.0 (+6.0 +-5.7). All inside +-7.
 WATCH gains no more than the focus bot (-0.7 +-6.7): the suspicion above, that watch builds get easier, is not borne out. No TIMEOUT, no exception in 18 logs.
RESULT: bars 1 (heat 4) and the soldiers-lost bar missed, patch kept (answers-plus1.patch), source as on main. Not played by hand, no sweep.
 LADDERTEST is RED on this patch: ELITE CADRE's card is 102 characters long, 76 fit. It would need shorter words.
 One reading of both trials: heat 4 with the answers wins 68.7 and 68.8, with and without the 1 HP, against 64.0 and 62.2 today. HP is what costs at heat 4; the answers take back only part of it.
