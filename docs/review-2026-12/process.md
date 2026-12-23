# Process audit (reviewer "process"), SIGHTLINE @ 7200d9f

**Verdict.** The verification core helps: a fast, broad, green self-test suite, a deterministic pairing gate, one enemy funnel and a measurement contract that has caught real errors. The record-keeping around it now hurts: every session loads ~30k tokens of history (partly false), the roadmap cannot be trusted as a queue, and no gate runs the game the player gets.

## Ranked findings

### 1. No gate covers the player's configuration or input. CONFIRMED (mutation). Size S/M
Harness defaults: flat view, no scan layer, no post-FX (`src/Program.cs:1894-1915`); autopilot calls methods, never input; self-tests keep 18x11 unless they stage a board (`Game.BoardCurve` false).
Mutation run A, all at once, full `--full` suite: (a) deleted both lines that give the player the 3D view and scan layer (`Program.cs:1910,1914`), (b) RELOAD costs no action, (c) shop purchases cost no intel (3 sites), (d) clicking any action-bar button does nothing (`Game.cs` `DoAction(b.Id)` removed). Result: 110 of 111 PASS, autoplay LOSE/LOSE/WIN. The only red was AICOVTEST's `sap 5/9752 < 0.10%`, a drift threshold that (b) alone also trips (`10/11243 = 0.09%`; baseline `15 = 0.14%`). So none of the four was actually detected.
`VIEWDEFAULTTEST` tests the pure function `LaunchEnabled`, not that the launch calls it.
Impact: the game can ship opening flat, with a free shop, or unplayable by mouse, on a green sweep.
Fix: (S) one test that runs the real launch configuration function (move lines 1890-1920 into it and assert the resulting flags); (S) autoplay/screenshot smoke with VIEW3D+DISCOVERY+POSTFX on; (M) an input test that feeds a synthetic pointer/key into `HandleInput` for every button and hotkey; (S) assert intel falls on purchase and an action is spent on reload.

### 2. CLAUDE.md is 116 KB (~30-35k tokens, estimate) of mostly history, and contradicts itself and the code. CONFIRMED. Size S
Section sizes: waves table 53 KB, Build/test 18.5 KB, Current state 14 KB, file map 11.5 KB, gotchas 6 KB. About 80% is provenance. It says "keep it short" three times. A fresh session needs roughly 5 KB (proposed file: 5.3 KB).

Claims checked against code/running:

| # | Claim | Verdict |
|---|---|---|
|1|"genuinely free letters are I J Z"|FALSE: all 26 letters appear as `KeyboardKey.*` (I toggles view, J BOARD, Z CALL EVAC)|
|2|"Ladder of record is P24's" (18x11, 6 missions)|FALSE/stale: the shipped game is 10 missions on the board curve; DEVLOG §P69 is its ladder|
|3|"BIGMAP not shipping; nothing has measured a big board; arenas out of play"|Half FALSE: P68 ships big boards from mission 3; P59/P69 measured them|
|4|"8 objectives"|FALSE: 9 (`Objective.Steal`, `Game.cs:13`)|
|5|"35 arenas"|FALSE: TEMPLATEGATE prints 36 (FEATURES says 32)|
|6|`Game.cs` is "the biggest file"|FALSE: `Game.Harness.cs` 15,028 lines vs 9,263|
|7|Full sweep "~2 min 40 s"|FALSE here: 579 s (load 5-11 on 4 cores); 111-127 s with Release binary|
|8|Clock reads "46 / 12"|stale: 49 / 12 (the file says re-run, then states numbers)|
|9|12px is the small-text floor|FALSE: FITTEST reports 9px authored and rendered|
|10|"236 names in Program.cs vs 269 across src"|stale: 302 vs 338|
|11|"81 hooks enumerated" (player-data writers)|stale: 111 run; the 14-writer list not re-derived|
|12|File map|incomplete: omits View3D.cs, Vision.cs, Edges.cs, Mesh3D.cs, Wire.cs, Game.Extraction/Steal/MapShape, View3D.Holo|
|13|"display-less BALANCE exits 2"|TRUE (ran)|
|14|"unparseable request exits 3"|TRUE (ran)|
|15|one self-test on Release binary 0.1-0.4 s|TRUE (0.22 s DKTEST)|
|16|HostileToughness +3, DamageTrim -1, AimTrim 5|TRUE (`Mission.cs:2297-2356`)|
|17|MaxMissions 10|TRUE (`Run.cs:603`)|
|18|Heat.Max 8|TRUE|
|19|ObjectiveFor (n-1)%8 rotation|TRUE (`Run.cs:1205`)|
|20|Thirteen persisted enums|TRUE|
|21|AutoMaxRunTurns 150, AutoFrameCap 120000|TRUE|
|22|UiFontMax 18|TRUE|
|23|Nullable disabled, Raylib-cs 8.0.0, WinExe only for win-*|TRUE (csproj)|
|24|No CI config|TRUE (no `.github`)|
|25|sweep exits non-zero on FAIL|TRUE (rc=1 observed)|
|26|Coverage counts derived; all hooks run|TRUE (111/111), but TUTTEST and THREATTEST run twice (`qa-sweep.sh:255-257,276`)|
|27|PAIRTEST only under --full|TRUE|
|28|Zero raw GetTime outside the two Now()|TRUE|
|29|Crash exit 70, 64 KB cap|TRUE (read)|
|30|assets/sfx file-first|TRUE (`Audio.cs:127`)|
|31|SHIPCHILD branch first in RealMain|TRUE|
|32|SIGHTLINE_BALANCE_DRAW restores old path|present in code (not A/B'd)|
Missing: `scripts/qa-isolated.sh` (does the isolation exports for you) is never mentioned.
Related: `docs/DESIGN.md` §7 still says "perfect-information squad tactics ... don't drift toward hidden information", against P70's scan layer as default. CONFIRMED.

### 3. ROADMAP (412 KB; 282 open, 328 done) is not usable as a queue. CONFIRMED for the examples; overall stale rate not measured. Size M
- Top open box, "B. a mission that does not end at the task", is unchecked while B1-B5 are all `[x]` (`ROADMAP.md:27-68`). A session told to take the top item starts on finished work.
- Stale, verified: L1364 "exposure plumbing NOT SHIPPED" (EXPOSURETEST exists and passes); L2997 "DrawThreatCard ignores TEXT SIZE" (now uses `Cfg.Text`); L3178 "W3 never started" (decline gate shipped) and "W6 biomes are paint"; L3262 "W7 never started" (contradicts "W7 is now DONE" ~80 lines above); L3286 C3 and C4 open (both shipped); L566 "unit state invisible in 3D" (P46 shipped it).
- Still genuinely open, verified: L1749 dead caption chain in `Hud.DrawIntro` (`Hud.cs:3008+`), drone hover in 3D.
- Owner block (top 135 lines) holds 12 open boxes; the other 270 are a graveyard of review residue, negative results and "do not re-derive" notes written as checkboxes (≥30 match "do not / recorded / unmeasured / residual" wording).
Fix: new ROADMAP with only the owner block plus ≤20 live items; move the rest verbatim to `docs/ROADMAP-ARCHIVE.md`. A checkbox means an action.

### 4. Effort went as much to instruments and prose as to the game. CONFIRMED (full history, 953 commits, 725 non-merge)
257 of 725 non-merge commits (35%) touch no `src/` or assets. Added lines, excluding 12.3M lines of measurement data: game source 65k (about 30% of today's src lines are comments), harness/test/Program.cs 27k, docs 40k, scripts 1.6k. So ~1.05 lines of harness+docs per line of game. Today 26k+ of 80k src lines are harness/self-test. Balance waves repeatedly priced an autopilot that, by the project's own notes, cannot see input, fog or skill; the owner's redirect (big boards, extraction, 10 missions) then made the 18x11 ladders historical.
Impact: each wave pays for reading and writing the record.
Fix: the rules below.

### 5. The gate is 4-5x slower than it needs to be. CONFIRMED. Size S
`qa-sweep.sh run()` uses `dotnet run -c Debug` for each of ~115 launches: 2.4 s vs 0.22 s for the built binary (measured, loaded box). Full suite: 579 s as shipped; 111-127 s with `run()` pointed at `bin/Release/net8.0/Sightline` (my patched copy, same results on a clean tree not re-run; the mutant runs ran 111/111 hooks). It also builds Release then tests Debug.
Fix: run the Release binary; drop the two duplicate lines. Debug-only checks, if any, keep their own line.

### 6. Repo weight: measurements are 96% of the checkout. CONFIRMED. Size S
Tracked files 281 MB; `docs/measurements` 270 MB in 9,609 of 9,730 files. Packed history is small (measurements ~38 MB of ~63 MB blobs), so no history rewrite is needed.
Fix: `git rm` raw `*.json`/`*.txt` for all rounds except the current baseline (`c3/`) and the runner (`p15/`); keep each README, scripts and summary tables; record "raw data at commit 7200d9f". Also delete `docs/p12-*.png` (1.7 MB), no longer needed. Caveats: two comments and a few docs point into `measurements/` (`Game.Harness.cs:15023`); no script or code reads it at runtime.

### 7. Test strength is uneven: strong on combat, verbs, sound, saves; weak on economy, costs, input, launch. CONFIRMED (sample of 24: 15 by mutation, 9 by reading)
Mutations that WERE caught: cover ignored (COMBATTEST), hunker gives no defence (COMBATTEST, THREATTEST), verb no longer sets Hunkered (JUICETEST), all cues silenced (CUETEST, JUICETEST), mid-mission autosave removed (QUITTEST, SAVEEDGETEST), left-behind soldiers survive (EXTRACTIONTEST), unseen hostiles drawn (HOLOTEST; VISIONTEST missed it), enemy/any overwatch never fires (LANETEST only; **OWTEST passed**: it checks cone geometry, not that overwatch fires).
Read: change-detectors that restate constants: CDTEST (cooldown == literal), CONTRACTTEST (count, names, ordinals), HEATLADDER/MIDTOOTH golden vectors (intentional, cheap, fine to keep but not evidence of behaviour). Behavioural and good: FORKTEST, PACETEST, BOARDNEUTRALTEST, DKTEST, SNAPTEST, MORALETEST.
AICOVTEST's hard 0.10% floor sits at ~1.4x the observed rate, so any balance change can redden it for no defect. Make rare-branch floors "reached at least once".

### 8. Restore-flag rule accumulates permanent forks. SUSPECTED (cost), CONFIRMED (count)
Dozens of `SIGHTLINE_*=0` dials keep old behaviour compiled and, per CLAUDE.md, some gates exist to keep them honest. Once a round has been priced, or the baseline moved (P67-P69 did), the flag is dead weight. Fix: flag lives until the next baseline, then is deleted with the old branch. Size M.

## Proposed CLAUDE.md
`scratchpad/review/CLAUDE.proposed.md` (5.3 KB). Keeps NO CI, self-merge autonomy, assets policy, screenshots, owner decisions, the biting gotchas.

## Where the dropped content lives / should go
| Dropped | Home |
|---|---|
|Waves table (53 KB)|already in DEVLOG § per wave; move the table verbatim to `docs/DEVLOG.md` as an index|
|Ladders L5-P24, numbers warnings|DEVLOG §P24/§L6/§L7/§P69, `docs/measurements/*/README`|
|Restore-flag catalogue|new `docs/FLAGS.md`, or derive: `grep -ohE 'SIGHTLINE_[A-Z0-9_]+' src/*.cs`|
|BALANCE contract long form|`docs/measurements/README.md` (create)|
|Harness isolation essay, self-test data hazards, stash file names|header of `qa-sweep.sh` / `docs/DISTRIBUTION.md` §6|
|Raylib gotchas long form, headless determinism essay|comments at the code sites already hold most; rest into `docs/ENGINE-NOTES.md`|
|File map detail, turn flow, combat model|file header comments; `docs/FEATURES.md`|
|Program PARALLAX narrative, P16 paragraph|already in DEVLOG|

## Process rules: keep, change, drop
**Keep:** NO CI/no framework; compiling `main`; self-merge; screenshots to owner; owner-direction block at top of ROADMAP; base commit + n for any number; CRN pairing and PAIRTEST; append-only enums with fingerprints; FORCETEST-style "measure the built artifact"; coverage guard and real exit code.
**Change:** sweep runs the Release binary; add player-config and input coverage; balance rounds only when a decision depends on the answer, sized small first; one DEVLOG entry per wave ≤30 lines (conclusion, numbers, commit), raw data not committed beyond summary; ROADMAP = actions only, done items deleted (git keeps them); restore flags expire at the next baseline; CLAUDE.md has a hard 8 KB cap and no history; comments explain the code, not the wave's story (30% of source lines are comments).
**Drop:** "every wave adds a row/paragraph to CLAUDE.md"; hand-written counts and timings anywhere; archiving every chunk JSON/log; adversarially numbered "do not re-derive" roadmap entries; a new self-test per feature that only restates a constant.

## Genuinely good, do not touch
The env-gated harness (no framework, sub-second per hook); PAIRTEST/RNGFRAMETEST determinism; JUICETEST, CUETEST, COMBATTEST, EXTRACTIONTEST, FITTEST (with its 200% control pass), QUITTEST/SAVEEDGETEST; isolation exports and `qa-isolated.sh`; `publish.sh` testing the artifact; DESIGN §6.5/6.6 as a clear record of owner intent; the habit of stating what was not measured.

## Not looked at
No publish run; no Windows/macOS; the ~14 player-data writers not re-derived; balance numbers not re-measured; DEVLOG/DEVLOG-ARCHIVE/FEATURES/DISTRIBUTION content not audited beyond greps; 87 of 111 self-tests not assessed individually; ROADMAP items mostly not checked one by one; README; git history before counting by file path only (renames not followed). Sweep timings were on a shared, loaded 4-core box.
