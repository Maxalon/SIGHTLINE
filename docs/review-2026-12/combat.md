# COMBAT / AI review (reviewer "combat"), base 7200d9f

Instrument: SIGHTLINE_BALANCE, big-board ten-mission game, heat pinned, same slots as archive c3/. My rerun of h0-b0 is identical to the archive 20/20, and my telemetry build is outcome-identical too.
Prototype + telemetry: `review/combat-prototype.patch` (applies to 7200d9f; env PROTO_SEARCH / PROTO_TELE / PROTO_E1 / PROTO_E2 / PROTO_CARRY / PROTO_WWAKE / PROTO_WEXP / PROTO_EX). Raw output: `scratchpad/cbt/out/`, scripts `cbt/{agg,obj,tele,pair,cmp}.py`.

## 1. "Skill is worth 0.2 points" is an artefact. CONFIRMED by measurement
**Greedy and sloppy are the same brain.** Sloppy = SmartStep with 10-15% independent slips (skip a shot, take the 2nd-best target, a mediocre tile that still scores within 40 of the best; Game.Autopilot.cs:1300, :1743; Game.cs:4656). That measures tolerance to noise around one policy, not skill. Greedy itself takes soldiers in list order (`Players.FirstOrDefault(CanAct)`), never weighs squad-level options, takes marginal shots, and on Hack/Steal/Decapitate walks at the goal.
Prototype: a ~150-line one-ply expected-value search: all soldiers x reachable tiles x (shoot / watch / hunker / reload / move), scored by damage + kill value - expected incoming damage + goal progress - pod-wake penalty, best single action, replan. First draft; one stalemate fix, no weight tuning.

| rung | "dumb" march-and-shoot | archive greedy+sloppy | one-ply search |
|---|---|---|---|
| RECRUIT | 60 (n40) | 65 (n320) | 97 (n60) |
| h0 | 27.5 (n80) | 46.2 (n160) | 70.0 (n160) |
| h4 | 11.2 (n80) | 18.1 (n160) | 61.9 (n160) |
| h8 | - | 3.1 (n160) | 15.6 (n160) |
Paired vs greedy/sloppy on the same slots: h0 +23.8 (gain 55, loss 17, z 4.5); h4 +43.8 (75/5, z 7.8); h8 +12.5 (24/4, z 3.8). Dumb -> search: +36 at h0, +54 at h4 (paired n80). Caveats: the two search legs per slot share a start seed, so n160 is fewer than 160 independent worlds; the search, like greedy, reads hostiles the player cannot see. Removing its dormant-pod term costs 12.5 at h4 (z 2.1, n80), so about that much comes from pod management, part of which uses positions a fogged player would not know. Removing its exposure term costs 6.2, NOT resolved (n80, z 0.8).
Consequence: the game rewards skill a lot; every ladder/band conclusion describes ONE mediocre policy. `meaningfulChoicesPerTurn` does not see it either (h4: 2.85 greedy, 2.84 search, with win rate 18 vs 62).
Fix (M): make the search the reference "good player", keep dumb as the floor, retire greedy-vs-sloppy as a skill claim.

## 2. Cover almost never works at the moment of the shot. CONFIRMED
Share of ENEMY shots at a target whose cover counts (low+high+partial): 4.0% even for the search player (h4), 3-4% for greedy. The rest: open ~44%, flanked ~39%, sees-over ~13%. For player shots ~18% meet cover. Average displayed odds: player 82-84, enemy 69-72. Total whiffs (neither hit nor graze): player 9-11%, enemy 15-18%.
Cover is strong when it applies (enemy hit vs high cover ~35-45%, vs open ~70%). It rarely applies because (a) movers reach an uncovered angle before firing, (b) both sides select shots, so this is partly selection. A human sees the result: hiding behind a block rarely changes the enemy's number.
What does move outcomes (player, h4, search): exposed-by-fire 44% kill/shot and crossfire 43% vs 36% average; high ground +0.6 damage; hunkering cuts enemy damage/shot 1.96 -> 1.05 (observational, not causal). Enemy overwatch is negligible: 157 reaction shots in ~30,000 enemy acts at h4.
TTK: player 2.7-3.1 shots per kill (11-12 HP bodies); enemy 5-7 shots per down (8.6 HP). Reasonable, keep.

## 3. The enemy freezes in high cover on big boards. CONFIRMED
Of alerted hostiles with no shot and >8 tiles away (24-34% of all acts), 42-49% do not move at all, 52-59% make no progress along the real path, and the group uses ~20% of its movement budget to close. 96% of the freezers sit in high cover.
Cause: Ai.cs scores high cover +36 (`cover.Level*18`) but pays a GRUNT 1.4 per tile closed, minus 6 per action; six tiles nets +2.4. And distance is Chebyshev, not path. Example (cbt/out/ex.log, slot run h4): on a m7 Rescue (47x29) one full-HP GRUNT sits on (33,20) from turn 11 to 24, alternating hunker and overwatch, 12-19 tiles from the nearest soldier. (Same log: the bot's SHARPSHOOTER paces (33,5)<->(43,5) each turn, a likely source of the Rescue stalemates; SUSPECTED.) A few of the counted classes, e.g. SNIPER, keep distance by design.
Prototype E1 (path distance, march weight 3, cover discounted while out of range): freezes 42 -> 19%, budget used 23 -> 44%. Win rate vs greedy unchanged (-2.5 h0, -1.2 h4, neither resolved). So it is a feel fix, not a difficulty lever on its own.

## 4. The enemy ignores every gun but the nearest. CONFIRMED
Tile scoring reads cover against `nearest` only; there is no exposure term in Ai.Plan (TryEnemyReposition has one, but only runs if it shot without moving). 40% of acts end in the open to at least one soldier, 17% to two or more. In 11-12% of shooting acts a reachable tile gave the same or better hit chance with strictly fewer open guns.
E1+E2 (subtract 9 per extra uncovered gun, rushers exempt) vs the search player at h4: 67.5 -> 52.5 (n80, z -2.3). Vs greedy at h0: 46.2 -> 35.0 (n160, z -2.4); h4 -2.5, not resolved. **Smarter positioning raises difficulty with no stat added.**

## 5. The enemy cheats on fog. CONFIRMED by reading + telemetry
Ai.Plan and PlanEnemySquad read `AlivePlayers()` with no visibility test. 22-28% of enemy acts (greedy) and ~41% (search) happen while no alert hostile has line of sight to any soldier within 12 tiles; 42-47% of those still close on the squad's true position. There is no last-known position, no search, no way to lose an alerted pod. Since P70 the PLAYER has fog, so the asymmetry is now visible: breaking contact never works.

## 6. Objective health (big boards)
Mid-run node win% / turns, archive policy h0 -> h4 -> h8 (c3 curve arm, 320 campaigns/rung) and the search at h4:
| objective | h0 | h4 | h8 | search h4 | read |
|---|---|---|---|---|---|
| DEFEND | 98.5 | 91.9 | 94.6 | 99 | **Broken: free at every heat.** Win = turn count > 8 (Game.cs, CheckEnd); no ground to hold. Waves share a 12-body cap, so heat 8 gets FEWER arrivals (4.2 vs 7.4 at RECRUIT) |
| DECAPITATE | 59 | 41 | 26 | 80 | Hard only because greedy walks at the HVT past an intact force. Won in ~4 turns with 36% of the force killed (h4) |
| finale (DECAPITATE) | 75 | 54 | 40 | **99 of 99, 4.4 turns** | The climax is a focus-fire check on one body |
| STEAL | 72 | 34 | 23 | 77 | Same bot flaw: greedy walks to the loot without fighting |
| RESCUE | 93 | 85 | 50 | 89 | Fine until h8, then a captive-death cliff |
| HACK / SABOTAGE | 91 / 94 | 76 / 85 | 40 / 53 | 89 / 90 | Healthiest gradient |
| ELIMINATE | 80 | 47 | 25 | 76 | Healthy; long at h8 (11-16 turns) |
| EVAC | 92 | 92 | 75 | 100 (n8) | Too rare to judge (n~13/rung) and a walk: 0 kills at h4 |
STEAL and DECAPITATE looked suspicious mainly because of the bot; DEFEND and the finale are the real problems.

## 7. A downed soldier is effectively dead on extraction missions. CONFIRMED
LEFT BEHIND is the largest single cause of soldier death in the baseline: 695 at RECRUIT, 572 at h0, 443 at h4 (next is GRUNT: 187 / 321 / 447). The bot calls evac as soon as everyone standing is in the zone (AutoExtractStep), and DoCallEvac kills the downed. But a human has little better: DRAG moves a body one tile, once per turn per soldier (CanDrag, FieldCraftLimit = 1), on 40-48 wide boards; only a corpsman revive helps.
Prototype: downed soldiers get out on evac: +3.1 at h0 and +3.1 at h4, neither resolved. It is an attachment/feel issue, not a balance one.

## 8. Archetypes: many names, one verb. CONFIRMED (verb counts), partly SUSPECTED (which matter)
Of ~30,000 contested enemy acts at h4: shoot 56%, hunker 19%, move 16%. Every signature verb: grenade 1.4, heal 1.2, siege 0.9, brace 0.8, item 0.7, sap 0.2, shove 0.1, relock 0.0. A CUSTODIAN essentially never re-locks.
Soldier deaths per 100 spawned at h4 (kills only, misses support value; BOMBARD's are booked as STRIKE, 81): ELITE 27, SNIPER 25, WARBRINGER 21, BRUISER 21, SHIELD 20, BERSERKER 20 ... SCREENER 7, DRONE 6, MEDIC 5. Identity is mostly HP, speed and gun. TURRET (mobility 0) can simply be walked around on a big board (SUSPECTED).

## 9. Ladder shape
Mission 1 is won 92-98% at every heat; mission 2 is 71-86%; mission 3 (first big board) is the wall at h8 (35%), then it EASES (54, 50, 56, 47, 61, 61). So difficulty is a gate at m2-3, not a climb; survivorship inflates later cells. RECRUIT: even march-and-shoot wins 60%, the search 97%. Against the owner's "first run usually loses", RECRUIT is far too soft.

## Dominant line
Shoot from where the shot is good, twice if it kills, otherwise duck; bait one pod at a time; on DECAPITATE ignore everything but the HVT; on DEFEND sit still. Hunker, grenade, items and class verbs are ~10% of bot actions, which is the bot's habit as much as the game's economy.

## The 8 changes, each with a prediction (search policy, h4, >=16 slot bases unless noted)
1. **Search policy as the reference player** (M). Prediction: dumb-to-search gap stays >=30 points at h0 and h4 on 16 new bases.
2. **Exposure to ALL guns in Ai.Plan** (S). Dominated shooting tiles 12% -> <5%; search win rate falls >=8 points with no stat change.
3. **March when out of contact**: path distance, cover discounted (S). Freezes 42-49% -> <20%; |win delta| vs greedy <4.
4. **Honest fog for the enemy**: last-known position, then search, then give up (M). Blind acts that close on the true position 42-47% -> <10%; win rate RISES a few points, so ship it together with 2.
5. **DEFEND gets ground**: a zone the enemy can take, waves not capped by the living force (M). h8 win 95% -> 50-70%, monotone in heat.
6. **Finale needs more than one kill**: phases or a guard that must be broken (M). Search finale 99% -> 70-85%, turns 4.4 -> 7+.
7. **Make cover hold**: e.g. a unit that moved this turn shoots at -10, or cover protects a wider arc (M, needs a round per side). Enemy shots meeting working cover 4% -> >=15%; hunker share does not rise above 25%. The number is a guess; the direction is the claim.
8. **Carry the wounded, and let signature verbs fire**: CARRY (walk with a body at half move) (M), and give SAPPER/CUSTODIAN/shove a real score instead of a leftover branch (M). LEFT BEHIND falls from first to below GRUNT; signature verbs 5% -> 12% of acts.
Order: 1 first (it re-prices everything), then 2+3+4 as one AI wave with separate flags, then 5 and 6.

## Good, do not touch
Truthful odds from one shared ComputeOdds; the symmetric cover/ground/LoS rules; shoot-then-duck and exposed-by-fire (the best verb in the game, used by both sides); focus fire and setup-before-finisher ordering; suspicion telegraph and linked pods; the CRN batch harness, which reproduced exactly and made all of this possible in an afternoon.

## Not looked at
Real play by hand or on screen; meta/perk/shop balance; other modes; per-biome effects; whether the search is a good model of a human. E2 was tested only together with E1. No change here was tuned, and several predictions are estimates. I ran no --full sweep on the prototype.
