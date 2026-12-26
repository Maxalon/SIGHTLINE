# CLAUDE.md — SIGHTLINE

Turn-based XCOM-style squad tactics. C# / .NET 8 + Raylib-cs 8.0.0, native, primary target Linux.
The owner plays it on their own machine; a session has no display.

**Fresh session started with `.`:** run setup, take the first open wave under "THE PROGRAM" at the
top of `docs/ROADMAP.md`, build it, verify, commit, merge to `main`. Read only the ranges you need: the
docs are megabytes. Docs and code comments are claims; check them against the code.

## Owner decisions (rationale: `docs/DESIGN.md` §6.5, §6.6, §3.H.1)
- Pillars: looks good, feels good, a good loop (move/aim, cover/flank, run), reads clearly, stakes bite.
- Big boards are the game (~90% of missions); 18x11 is the tutorial and opener. Later: bigger and vertical.
- Board size is NOT a difficulty lever. Heat and mission number own difficulty; never add bodies for area.
- A run is 10 missions, later acts. Soldiers retire after one run; meta gives options, not stronger carry-overs.
- Rescue and Escort are one mission (reach, extract). Extraction: board one by one; CALL leaves the rest to die.
- 3D is the ONLY board view; the flat 2D view was deleted on 2026-12-23. Never build for two views.
  The board reads as a hologram, seen through the squad's scan layer (fog).
- Order of work is yours to choose. Quality matters, speed to a playable build does not, and the owner
  does not want to be needed: decide and move on.
- Target: an inexperienced first run usually loses but can win.

## Hard rules
- **NO CI. NO test framework or runner.** Never add `.github/workflows`. Verify by running the game.
- Full autonomy: build, commit and merge to `main` yourself; never wait for review; don't ask "continue?".
- `main` always builds clean in Release and passes `scripts/qa-sweep.sh --full`.
- No RESULT: TIMEOUT and no exception from autoplay. A win or a loss are both fine.
- Assets: free AND redistributable only (CC0/OFL/MIT-class), small, listed in `assets/*/CREDITS.txt`
  and `THIRD-PARTY-NOTICES.txt`. Geometry and synth are the default style. (Proxy blocks freesound/opengameart.)
- Send screenshots to the owner for any visible change.
- Keep this file under 8 KB. Never add history here; add it to `docs/DEVLOG.md`.

## Build, run, verify
```bash
bash scripts/dev-setup.sh && export PATH="$PATH:/usr/lib/dotnet"
dotnet build -c Release
export XDG_CONFIG_HOME="$PWD/.xdg" SIGHTLINE_BALANCE_JSON="$PWD/balance.json"; mkdir -p .xdg   # ALWAYS, first
export LIBGL_ALWAYS_SOFTWARE=1 GALLIUM_DRIVER=llvmpipe
run() { timeout 300 xvfb-run -a -s "-screen 0 1280x800x24" bin/Release/net8.0/Sightline; }
SIGHTLINE_COMBATTEST=1 run      # one self-test (prints PASS/FAIL)
SIGHTLINE_AUTOPLAY=1 run        # one full campaign
bash scripts/qa-sweep.sh --full # the pre-merge gate; check the exit code (several minutes)
```
**The harness is not the player's game.** Harness default is no scan layer, no post-FX;
self-tests also stay on 18x11. To see what the player sees (writes `sightline_shot.png`; frames
under ~700 show the briefing card):
`SIGHTLINE_SHOT=760 SIGHTLINE_DISCOVERY=1 SIGHTLINE_POSTFX=1 SIGHTLINE_MISSION=3 SIGHTLINE_BIGMAP=40x24 run`
The autopilot calls methods directly: it never clicks, presses a key or obeys the scan layer.
A change to input or UI needs a screenshot and a reading of the handler.

## Balance measurement
Only when a task needs numbers. Read `docs/DEVLOG.md` §P69 and use `docs/measurements/p15/run_chunk.sh`.
Needs xvfb (exit 2 = no display, 3 = bad request); `rm` the target JSON first. Always a fresh
same-tree baseline, same slots, one lever; state base commit and n. Never compare across big-board
and 18x11 instruments (`SIGHTLINE_BOARDCURVE=0 SIGHTLINE_RUNLENGTH=6` is the old one).

## Map
`src/`: `Program.cs` entry + env hooks · `Game*.cs` state, input, turns, modes (`Game.Harness.cs`,
`Game.Autopilot.cs` are headless only) · `Mission.cs` the one enemy funnel and board build · `Grid`,
`Edges`, `Levels`, `Storeys`, `Terrain`, `Vision` rules · `Combat`, `Ai`, `Unit`, `Run`, `Meta`, `Events`, `SaveGame` ·
`View3D*.cs` the board · `Renderer` ground decals, unit badges, glyphs · `Hud*` · `Display` post-FX/settings · `Maps` arenas.

## Gotchas that bite
- **Saves:** persisted enums are append-only (SAVETEST prints the new hash). `Run.GenerateMap`'s draw
  order is the save format.
- **RNG:** presentation never draws from `Util.Rng`. New random/persistent/post-FX work stays behind
  `NoPersist`/Display gates. PAIRTEST is the determinism gate; screenshots are not byte-stable.
- A gameplay dial must be read in `Program.cs` ABOVE the `SIGHTLINE_BALANCE` entry point.
- Gameplay changes that a future measurement must isolate get a restore flag in the same commit.
- An upper floor is extra columns right of the board (DESIGN §6.8): loop to `Grid.AW`, never subtract two raw
  columns (`Util.ChebyDist`/`TileDist`, `Atlas.Dx`), ask `Grid.LevelAt` for height.
- `Cfg.SetBoard` is global: a test that resizes must restore it.
- Start animations in `OnStart` only (not in `Enqueue`); queue walks only through `Game.EnqueuePath`.
- Text goes through `Cfg.Text`/`Cfg.Measure`; assets through `Cfg.AssetPath`, and also into the
  `.csproj` copy list and `Ship.RequiredFiles`.
- Publish with `scripts/publish.sh`, never bare `dotnet publish`.
- Raylib: keep `SetExitKey(Null)`; `DrawMesh` amid batched draws corrupts the batch; `Rlgl.End` does
  not flush (`DrawRenderBatchActive`); avoid `DrawRectangleRoundedLines`.
- Mouse, keys and clock are read through `Inp` (`src/Input.cs`), never `Raylib`; after input or screen work run `scripts/monkey.sh`.
- Before binding a key, grep `KeyboardKey\.`; no letter is free (`I` is the squad march).
- Everything on the board that draws or hovers a hostile asks `Vision.Shows` first.
- Board pixels to screen go through `View3D.ToScreen`/`ToRay`, never the live window size.

## Docs
ROADMAP = what next · DESIGN = why · DEVLOG = what happened (append; grep by `§`) · FEATURES = what
exists · review-2026-12/ = the full re-evaluation, read it before planning · CLAUDE-ARCHIVE = this file's
old 116 KB, history only · DISTRIBUTION = shipping, saves, licences · `docs/measurements/` = raw rounds.
