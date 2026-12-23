# design — is this the right game, built in the right order?

Repo at 7200d9f, read-only. No game process was run; every number below is either read from `src/`
or re-aggregated by me from the archived P69 round (`docs/measurements/c3/*.json`, the 96 chunks whose
`levers.board` starts `curve`, n=320 campaigns per rung). Scripts: `scratchpad/design_agg.py`,
`scratchpad/design_agg2.py`. "CONFIRMED" = I read the code path or recomputed the number;
"SUSPECTED" = inference.

## Verdict in one paragraph

The second-to-second core (2 actions, cover/flank, one shot per turn then reposition, readable odds,
strong juice) is sound and should be kept. The game around it has three structural problems that no
amount of board size fixes, and the roadmap's order builds the most expensive things (bigger boards,
storeys, acts) before them: (1) on six of nine objectives the fight is optional and the enemy stands
still until found, so the big board is mostly an unopposed walk; (2) the upgrade content is ~40 small
passive stat reads handed out by a kill-count XP rule that yields 2-3 perks per soldier per run, so the
"roguelike power curve" the owner wants cannot exist with today's content; (3) the only instrument is an
autopilot that plays one strategy, without fog, so nothing in the project can tell whether a change made
the game better for a human. Fix those three, in that order, before D/E/G.

---

## Findings, ranked

### 1. The fight is optional, and the big board made that worse, not better — CONFIRMED
- Evidence (P69, heat 0, mid-run missions, mine): share of the deployed+reinforced force killed **in
  WINS**: Evac 0%, Escort 17%, Hack 21%, Steal 22%, Sabotage 31%, Rescue 38%, Defend 38%; only
  Eliminate (100%) and Decapitate (39%) require killing. Task-class mission win rate 91.7% vs kill-class
  67.6%. At heat 4: 78.9% vs 43.8%.
- Where campaigns end at h0: of 158 losses, ~110 are on Decapitate/Eliminate (31 on the m10 Decapitate
  finale, 17+9 on m1/m2 Eliminate, 14+9 on m2/m3 Decapitate). Task missions are close to free; the run is
  decided by 2-3 kill missions plus the finale.
- Mechanism in code: pods are `Unaware` and do not act until they see the squad (`Game.cs:4795`,
  `AlertLevel`), there is no patrol code at all (`grep -i patrol src/` → nothing; it is an unranked item at
  `docs/ROADMAP.md:4756`), the force is constant across board sizes by rule (`BOARDNEUTRALTEST`), sight is
  a fixed 9, and killing pays nothing except promotion XP (node Intel is paid on clear, `Game.cs:2905-2918`).
  So on a 40x24 board 6-11 stationary hostiles guard ~1,000 tiles and the correct play is to walk around them.
- Action mix (heat 0): MOVE 52%, SHOOT 19.5%; only 1.24 of 3.55 acting soldiers per turn have any target;
  44% of turns contain no shot. Median winning 10-mission run = 62 player turns (min 41).
- Impact: the player's dominant experience on 80% of missions is moving pieces across empty ground. This is
  the "empty traversal" the owner's own §6.5 says must be CONTESTED; only RESCUE got opposition (P64's trickle).
- Fix (M-L): make the enemy an agent before contact. Patrols on sectors, a hunting response to noise/last-seen,
  an alarm escalation that every task mission triggers (not just RESCUE), and a reason to kill (loot/XP on
  the body, or objectives that sit behind held positions — P50's garrison result: choices/turn 1.18 → 6.77).

### 2. "Skill is worth 0.2 points" is real as measured, but it measures the instrument — CONFIRMED (with correction)
- What the two policies are: `greedy` and `sloppy` are the same planner; sloppy adds ~10-15% slips
  (forget to duck, 2nd-best target, 2nd-best tile, forget overwatch) — `Game.Autopilot.cs:1094,1110,1153,1305,1733`.
  It never changes route, build, objective approach or verb set. So the number is "robustness of one strategy
  to 15% micro-noise", not "skill".
- On the current game (P69, mine): greedy−sloppy = RECRUIT −2.4, h0 **+8.8**, h2 +2.5, h4 +5.0, h6 +3.7,
  h8 0.0. Pooled 960 pairs: 136 greedy-only wins vs 108 sloppy-only, ≈ +2.9 points, z ≈ 1.8. So the 0.2 figure
  is an 18x11 number; today it is small-positive and unresolved. The docs still quote 0.2 as current.
- What it really means: (a) micro-execution barely matters because targets are rarely a choice —
  `targetChoicesPerArmedSoldierTurn` 0.32, and 50% of armed soldier-turns have one dominant shot (shotGap
  top decile); bot hit rate is 85-93% by class. (b) Outcomes are set by which objective class the route deals
  and by the 2-3 forced fights. (c) Nothing measures strategic skill at all.
- What would fix it — in the GAME: forced, layered fights (finding 1); enemy combinations that demand an
  answer (finding 5); builds that change what a good turn is (finding 3). In the INSTRUMENT: add policies that
  differ in strategy (rush-objective vs clear-the-board vs turtle; random-perk vs build-focused; kill-node vs
  task-node router) and report the spread between them. A healthy tactics game shows a wide spread and no single
  dominant policy. That is a better health metric than win rate against a band.

### 3. The power curve (item F) cannot exist with today's content — CONFIRMED
- Inventory from code: 19 offered perks (`Unit.cs` PerkDef.All), all passive conditional stat reads
  (+15 crit if X, +3 HP, −1 dmg); 16 boons, mostly the same shape; 6 weapon mods (stats); 5 shop items whose
  recipient is auto-chosen ("your frailest soldier", `Game.cs:416-433`); ONE active ability per class for the
  whole run (`AbilityKind`, 5 live) plus one spec fork at rank 2.
- Rate: promotion is kill-count only (`Run.KillReq = 0,1,3,6,10,15,21,28`, `Run.cs:660,1713`). Measured at h0:
  ~22 squad kills and 13.6 perk picks per run across 5-6 soldiers → 2-3 perks each; ranks 4-7 (10-28 kills)
  are effectively unreachable. Kill-gated XP also contradicts finding 1 (the best play kills ~30%).
- Meanwhile enemies gain +1 HP/+1 aim per depth step and +1 body per mission (`Mission.cs:1532`), so the
  squad's growth is roughly cancelled. Base numbers are tiny (soldier HP 6-10, weapon 3-7), leaving little
  headroom for "a lot stronger" without changing scale.
- Missing, concretely: (1) new ACTIVE verbs gained during the run (a 3-4 tier tree per class; today a
  COLONEL presses the same buttons as a ROOKIE); (2) action-economy and area effects (extra action on
  condition, multi-target, chain kills — only ADRENALINE/MOMENTUM touch this); (3) gear slots with
  choices (armour/utility/weapon swap, chosen per soldier by the player); (4) synergy tags so picks
  combine (burn/bleed/mark/suppress payoffs exist in embryo: BREAKER, VENOM, PYROMANIACS); (5) rarity tiers
  so a run can high-roll; (6) XP from mission/objective completion, not kills; (7) enemies that scale in
  KIND (new abilities), not +1 stats.
- Size L, but it is content work on existing seams (`Combat.ComputeOdds`, ability dispatch), far cheaper than E.

### 4. E (storeys) is not worth its cost now — CONFIRMED on cost, SUSPECTED on value
- Cost: `Grid.` is referenced 778 times, `HasLineOfSight` 99, `CostMap` 97, `GetCover` 69, and ~1,290 lines
  carry an x/y pair; the 15,000-line harness, the autopilot, the planner, both renderers and the HUD all
  assume one occupant per (x,y). The roadmap itself calls it "the largest single change".
- Value: stacked floors add camera/occlusion problems and hide more of a board that is already mostly empty.
  XCOM gets most of its vertical play from roofs and ladders, not from interiors stacked six deep.
- Recommendation (arguing against owner direction §6.6 item 2, openly): do terraced height first —
  `Grid.Height` is already an int (0/1); extend to 0..3 with ramps/ladders, roof tiles, fall damage, and the
  roadmap's own "vision by elevation" (`ROADMAP.md:4763`). That gives high ground, rooftops and multi-level
  buildings with no stacked occupancy. Decide on true storeys only after that has been played.

### 5. Enemy content is wide and flat — CONFIRMED (code), SUSPECTED (feel)
- 74 `MakeHostile` sites, ~21 archetypes, mid-tier roster drawn at a uniform ~7% each (`Mission.cs:1960-1990`).
  No authored encounter groups, so no enemy combination poses a specific question. Into the Breach and Slay
  the Spire get their depth from fixed, learnable enemy sets; this roster is statistically a blur.
- Fix (M): 12-15 authored pod templates (e.g. SHIELD+MORTAR, SPOTTER+SNIPER, HOUND pack) per faction,
  introduced on a schedule across the 10 missions; cut or merge archetypes that never get a template.

### 6. Verb surface: 18 action-bar verbs before a rookie's first move — CONFIRMED
- `Hud.VerbTable` has 18 rows; the m1 rookie bar shows 12 buttons (`scratchpad/shots/m1_flat.png`).
- Autopilot use at h0 (indicative only): MOVE 52, SHOOT 19.5, HUNKER 4.2, BRACE 3.5, OVERWATCH 3.2, FOCUS 3.0,
  RELOAD 2.2; GRENADE 0.2, GRAPPLE 0.2, DRAG 0.3, PIN 0.4; SHOVE and VAULT do not appear.
- Carry the fun: move/cover/flank, FIRE with the shoot-then-reposition rule, OVERWATCH, class abilities, grenades
  and destructible cover. Ballast: three reaction stances (OVERWATCH/FOCUS/BRACE → one verb with a cone
  option); four terrain-reposition verbs (SHOVE/DRAG/VAULT/GRAPPLE → make VAULT part of movement, keep one push);
  three exit verbs (EXTRACT/BOARD/CALL EVAC → contextual); BEACON; REARM. Grenade ending the turn at one per
  mission (`Game.cs:6001`) makes the genre's best toy nearly unused — make it one action and a build axis.
- Also ballast at run level: scars, traits, bonds, contracts (2 of 5 dead after P65), secondary goals, 17
  events — many small systems each worth a few aim points. Fold into the perk/gear rework rather than keep all.
- Size M. Unlock verbs by rank so the bar grows with the soldier (also serves finding 3).

### 7. What the player sees is not what was balanced — CONFIRMED
- P70 turned the scan layer (fog) on for the player and left it off for every harness path; the autopilot
  has never played with it. P61 did the same with the projected view. Every ladder number is for a
  no-fog game. A fresh profile also starts on RECRUIT, where the bot wins 65%.
- Fix (S-M): give the autopilot a fog-honest mode (act only on `Vision.Contacts`) and report both.

### 8. No mid-mission save on 40x24+ boards — CONFIRMED
- `SaveGame.Save(_run)` has one live gameplay call site, `Game.cs:2570` in `SetupMission`; DESIGN §5.1
  deferred a mid-mission checkpoint when missions were 5 turns on 18x11. Missions are now 7-10 turns on boards
  five times the area, ten per run. Quitting loses the mission. Fix (M): save at each player-turn start.

### 9. The roadmap has no human in the loop — CONFIRMED absent
- Nothing records how the owner actually plays. An opt-in local play log (per mission: wall-clock time, turns,
  verbs used, kills, perks taken, where the run ended), written next to the save, would be the first human
  data this project has. It is a file the game writes, not CI or a test framework. Size S.

## Roadmap order — my judgement
- C4/C5 (first-run rung, spikes): tuning a ladder that findings 1, 3 and 7 will move. Do the cheap half of
  C4 (start a fresh profile on h0) and stop.
- H (hologram polish): H3-H6 are presentation; fine as filler, not as the next program.
- D (bigger), E (storeys), G (acts): all multiply content and surface before the core loop is proven.
  Postpone D and G; replace E with terraced height.
- F (power curve) is listed last and should be near the front; it is also what makes acts worth having.
- Absent altogether: enemy pre-contact behaviour as a top item, authored encounters, strategy-diverse
  measurement, a human play log, mid-mission save, verb consolidation.

## Proposed program (8 waves)
1. **THE INSTRUMENT SEES STRATEGY.** Fog-honest autopilot; 3-4 strategy policies (rush / clear / turtle;
   kill-router / task-router); human play log. Why now: everything after needs a way to tell better from
   different. Worked if: policy spread and "dominant policy" are reported per rung, and the first human log exists.
2. **THE ENEMY MOVES FIRST.** Sector patrols, investigate-noise, last-seen hunting, alarm escalation on every
   task mission. Worked if: turns-with-a-shot rises from ~56% toward 75%, share of force engaged in task-mission
   wins rises from ~30% above 50%, the rush policy stops dominating, median run length in turns goes up.
3. **AUTHORED ENCOUNTERS.** Pod templates and a 10-mission introduction schedule; merge unused archetypes.
   Worked if: each template has a measurably different best response (policy spread per template); a
   screenshot of any pod is identifiable by composition.
4. **VERBS BY RANK.** Consolidate the bar (18 → ~9 base), grenade costs one action, new active verbs unlocked at
   ranks; XP from objectives. Worked if: rookie bar ≤7 buttons; every verb's use share in the human log and in
   at least one policy is >1%; a rank-4 soldier has ≥2 verbs a rookie lacks.
5. **THE POWER CURVE (F).** Gear slots with player-chosen recipients, synergy tags, rarity, action-economy
   perks; enemies scale in kind. Worked if: a mission-9 squad clears a mission-2 force in under half the turns;
   build-focused policy beats random-pick policy by a wide margin; perks per soldier ≥5 by mission 10.
6. **SAVE MID-MISSION + TERRACED HEIGHT.** Turn-start save; Height 0..3, ramps, roofs, vision by elevation.
   Worked if: quit/reload mid-mission round-trips; share of shots taken across a height difference becomes
   material; owner judges whether stacked storeys are still wanted.
7. **ROOMS IN THE BIG BOARD (D, reduced).** Authored arenas as cells with garrisons and required sites inside
   (P50/P53 already priced this). Worked if: choices/turn on big boards reaches the P50 level (>5) without
   win rate collapsing; no size increase past 48x30 until this holds.
8. **RE-BASELINE, THEN ACTS (G).** New ladder with fog, patrols and the grown squad; set the first-run rung;
   only then act 2 as new enemy kinds/templates. Worked if: human first-run log loses mid-run, not on m1-2.

## Good — do not touch
- The turn rule (2 actions, one shot, shoot-then-move with EXPOSED BY FIRE), the cover/flank model in
  `Grid.GetCover`, honest displayed odds, destructible cover.
- `Mission.MakeHostile` as the single enemy funnel, and the restore-flag discipline.
- CRN-paired measurement, `levers{}`/`batch{}` in the JSON, publishing n and discordant counts.
- The extraction model (BOARD / CALL EVAC, leave-behind) and P64's opposed withdrawal: the best new design
  in the repo, and the pattern to generalise in wave 2.
- P50/P53's garrison + required-site result, and the fork that names the objective class.
- Routing economy with priced kill nodes; the file-first audio loader; the juice layer.

## Not looked at
- I did not run the game or watch a human-speed mission; pacing in wall-clock time is inferred from turn counts.
- Audio, post-FX, rendering quality, HUD layout, code quality, save robustness, distribution.
- LAST STAND / skirmish / daily modes, the event texts, the WAR ROOM economy in detail.
- Enemy AI quality beyond the wake rule; P70's fog implementation beyond its gating.
- All numbers are autopilot numbers on a no-fog board; none says how a person experiences it.

## Housekeeping noticed
- `docs/measurements/c3/` holds two unrelated rounds (CONTOUR C3, 2026-08, and P69's baseline); 598 files,
  told apart only by `levers.board`. Move P69 to its own directory (S).
- CLAUDE.md still headlines "skill is worth 0.2 points" and the 18x11 ladder as "of record"; both are
  superseded for the game the player now gets.
