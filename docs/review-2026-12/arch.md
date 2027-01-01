# arch: can the codebase carry the owner's goals? (base 7200d9f)

**Verdict: yes.** The rules layer already runs at 96x60 without trouble. Three things block the goals: hand-made content cannot be placed on a big board, "distance / delta / can-see" is not one seam, and an upgrade is spread over about a dozen hand edits. None needs a rewrite. On the way I found one serious live bug (F1).

Probe source: `scratchpad/arch/probe-MapShape.cs` (replaces `Game.MapShape.cs` in a throwaway worktree, since removed). The box was loaded (load ~23), so timings are the MINIMUM of N runs. Treat them as rough.

> **Since then (checked 2027-01-01):** these are findings about 7200d9f. Raised tiles are picked in 3D, missions from 3 on have walls and rooms (`src/Mission.Rooms.cs`), `Grid.CanSee`
> and one modifier list for the tooltip exist, upgrades are rows in `src/Upgrades.cs`, a mission is saved in the middle (`src/MissionState.cs`), and 24 old flags of F9 are retired.

## Findings

### F1. In the default 3D view, clicking a raised tile always selects the wrong tile. CONFIRMED (ran)
`View3D.PickTile` (View3D.cs:1311) intersects the ray with the plane y=0 and ignores `Height`; terrain, chips and overlays are drawn at `TierH*Height`. At the default camera (pitch 40, yaw 30), projecting each tile's top centre and picking it back, 20 mission-6 36x22 boards:
- tier 0: 0 / 14,672 wrong
- tier 1: **848 / 848 wrong**
- tier 2: **320 / 320 wrong**

About 7% of the board. Impact: hover, move, target, grenade and item clicks on high ground land about 0.6 tile (tier 1) or 1.2 tiles (tier 2) behind what the player points at. PICKTEST is green because it projects `TileWorld(x,y)` at height 0 (View3D.cs:1049).
Fix (S): walk tiers from top to 0, intersect that plane, accept the first hit whose tile has that height. The same loop is the storey picker later. Add raised tiles to PICKTEST.

### F2. From mission 3 on, no authored arena and no wall or door ever appears. CONFIRMED (ran)
40 seeds per mission through `SetupMission` with the board curve on: missions 1-2 had an authored arena on 35/40 and 34/40 boards and edges on 1 of 80; **missions 3-10: 0 of 320 boards with an arena, 0 of 320 with any edge**. Reasons: `PlanBoard` / `TryApplyLayout` demand exact 18x11; `Mission.Buildings=false` (Mission.cs:341); only CITADEL has edges. Caveat: the probe left the card objective at its fallback, so boards were 30-36 wide; the size check rejects the other widths the same way.
Impact: 80% of a run is four procedural cover archetypes (`BuildProcedural`, Mission.cs:1018). The edge layer, doors, destructible walls, room garrisons and all 35 arenas are confined to missions 1-2 (edges practically unseen). The cheapest variety win in the project.
Fix (M): see plan step 2.

### F3. Simulation cost is NOT a blocker for bigger boards. CONFIRMED (ran); contradicts ROADMAP D's "planner cost per enemy act, Dijkstra per unit" worry
12 hostiles, heat 8 (ms, min of N):

| board | tiles | Ai.Plan max, engaged | full CostMap | Vision.Refresh (per frame) | mission build | DrawPlayable (software GL, 160x100 window) |
|---|---|---|---|---|---|---|
| 18x11 | 198 | 0.09 | 0.02 | 0.02 | 0.5 | 7.7 |
| 48x30 | 1440 | 0.57 | 0.29 | 0.05 | 3.0 | 26.6 |
| 64x40 | 2560 | 0.41 | 0.55 | 0.07 | 8.8 | 47 |
| 96x60 | 5760 | 0.57 | 1.33 | 0.11 | 18 | 97 |

`Vision.Refresh` closes ROADMAP H's open "unmeasured" item: negligible.

### F4. Drawing is what grows. SUSPECTED for real GPUs, CONFIRMED on software GL
`DrawTerrainHolo` (View3D.Holo.cs:249) re-submits every tile in immediate mode every frame, bodies three times (lines, fill, depth-only), 2-8 scan returns per tile, with no view culling. Cost at 48x30 is ~3.5x the 18x11 board, at 96x60 ~13x. A real GPU will differ; get a frame time from the owner's machine first.
Fix (S-M): skip tiles outside the camera rectangle; if still needed, bake static terrain and rebuild when terrain or vision changes.

### F5. "Can A see B" is re-typed 15 times and forgotten elsewhere. CONFIRMED (read)
`HeightAt(a) - HeightAt(b) >= 2` (commanding height sees over high cover) is written out 15 times: Ai 7, Game 4, Autopilot 3, Renderer 1. About 30 other LoS calls omit it. Some omissions are deliberate, some look like drift: a retreating enemy treats a tile as out of sight (Ai.cs:864) that a tier-2 soldier can shoot. `Vision` needed the `Contacts` patch for the same reason.
Fix (S): `Grid.CanSee(ax,ay,bx,by)` owning the rule; plain `HasLineOfSight` only where terrain-only sight is meant.

### F6. The shot tooltip re-implements the odds and has drifted. CONFIRMED (read)
`Hud.DrawTooltip` (Hud.cs:2332-2550) rebuilds the modifier list by re-testing the conditions in `Combat.ComputeOdds`. These change the odds but have no badge: VANTAGE, BREAKER, SIEGEBREAKER, BIPOD, VENDETTA, BURN-SCARRED, HARD-BITTEN, the MARKSMEN and EXECUTIONERS boons, faction aim, pressure aim, and the attacker being pinned. The player picks a perk and never sees it work. A comment in the code records an earlier drift (LOCK-ON). At 60 more upgrades this is unmanageable.
Fix: plan step 3.

### F7. Adding one upgrade costs about 10-12 hand edits in 6-7 files. CONFIRMED (read)
Today: 23 perks (19 offered), 16 boons, 6 mods, 4 traits, 4 scars, 10 specs. There is no effect data; each member is an enum value plus code that tests for it. A simple crit perk (Vantage) touches: enum, `All`, `Name`, `Code`, `Desc` (Unit.cs), a constant, `ClassLine` twice (Run.cs:2051/2059), the condition (Combat.cs:425), a concrete text (Hud.cs:6472), an autopilot weight (Game.Autopilot.cs:55), the save fingerprint, the tooltip badge (missing here), and a test. Boons also read `Combat.RunBoons` (static) in combat and `_run.HasBoon` in Game/Anim: two sources.
60 upgrades that way is roughly 600-700 scattered edits. Most existing perks are "when CONDITION, add N to aim / crit / armor / HP / move / charges".

### F8. The save format is not an obstacle to storeys. CONFIRMED (read); ROADMAP E is wrong here
ROADMAP E says a storey axis needs a persisted field. `SaveGame.cs` stores no board or tactical state, only the run and `MapSeed`; the board is rebuilt. The other side of that: there is no mid-mission save, so quitting on a long big-board mission restarts it. Worth an owner decision once missions run long.

### F9. The restore-flag policy has outlived its purpose. CONFIRMED counts, judgement on value
335 `SIGHTLINE_*` variables are read in `src/` (293 named in Program.cs): 115 tests/gates/probes, the rest levers, stagers and shots. Around 50 restore old behaviour. `RealMain` is one 2,324-line method and its read ORDER is semantic (the P48 bug). The flags exist to bridge measurement rounds, but P67 (ten missions) and P68 (big boards) already replaced the measured game, and `docs/measurements/c3` is a new baseline. Old arms no longer isolate anything anyone will measure.
Dormant paths still carried: buildings, veteran reserve, site glyphs, stale-ground / stale-hazard seams, rim waves, kill treadmill, pre-P44 decals, pre-P45 chips.
Fix (S-M): keep a flag until its wave is priced, then delete the losing arm at the next baseline.

### F10. Size and shape (measured, context only)
- 80,343 lines. Non-harness files: 33.5k code, 17.0k comment (1 comment per 2 code lines, much of it wave history), and those still contain ~5.5k lines of self-test methods. Harness/test files: 17.8k code.
- Roughly 350 mutable statics by regex. Most (Hud, Display, View3D) are harmless in a one-window game. The ones that hurt are rule state: `Combat.RunBoons / MissionFaction / PrepFaction / PressureAim / AllUnits`, `Cfg.GridW/H` beside `Grid.W/H`, the `Mission.*` levers.
- Largest non-harness methods: `Ai.Plan` 1,096 lines, `Renderer.DrawUnit` 618, `Game.SetupMission` 529, `Game.UpdateEnemy` 368, `Renderer.DrawCover` 358.
- Enemy behaviour is keyed on class-name strings: 53 `Cls ==/!=` tests in Ai.cs, about 108 overall.
- Rules vs Raylib is cleaner than expected: `Grid`, `Ai`, `Combat`, `Mission`, `Run` make no direct Raylib calls. `Game.cs` has 172, almost all input. `Ai.cs:1070` pops floating text from inside the planner; harmless.
- Harness in the player binary: the whole DLL is 2.1 MB. Not worth splitting.

## Storeys

**Options**
- **A. True z axis** (`Tiles[x,y,z]`): about 330 `(int x, int y)` signatures, ~1,450 `.X/.Y` reads (not all are tiles), ~190 direct layer index sites, every `[W,H]` side array (MoveCost, cameFrom, Threat, Vision), plus 180 direct grid calls in the harness. Every site must be right at once.
- **B. Atlas (recommended)**: floors are extra rectangular REGIONS of the same 2D grid, separated by out-of-bounds gutters, linked by stair edges. Each tile has a region id; a region has a world offset and a floor number. `World(x,y) -> (wx, wy, floor)`; identity when there is one region.
- **C. More height tiers**: cannot put a walkable room under another. Rejected.

**Why B:** movement range, occupancy, cover, fire, smoke, vision arrays, objectives, path reconstruction, threat forecast and decal textures keep using plain (x,y). A forgotten site sees another floor as far away, so it usually fails as "out of range" rather than as a wrong hit. A six-floor 20x24 tower is 2,880 tiles, half of what F3 measured as fine. A housing block is one big ground region plus small upper regions.

**Sites that change under B**
1. `Util.ChebyDist` / `TileDist`: two functions covering ~195 callers; unfold through `World`, add a floor penalty to Cheby so blasts do not cross floors.
2. `Grid.InBounds` (gutter = out), `CostMap` (stair links after the 8 neighbours), `HasLineOfSight` (same floor: today's code untouched; different floor: step the world line and block on a slab unless that tile is open: stairwell, atrium, outside the footprint), `GetCover` / `CoverTile` / `CoverEdge` (direction from the unfolded delta).
3. Raw coordinate subtraction, ~23 rule sites: Ai.cs 230, 551, 1225, 1561, 1569; Combat.cs 541, 555, 575; Game.cs 6040, 6112, 6133, 6159, 6211, 6214, 6271, 6424, 7196, 7933; `InConeDir`; 3 in the autopilot.
4. `HeightAt`: 57+ readers. Do NOT fold the floor into it: the planner scores height x14 per level, so a sixth floor would swamp every other term. Add a separate `Elev()` for shot rules.
5. `MoveStepAnim`: a stair step must not slide across the atlas. Tracers and `Fx` positions are atlas pixels, so the FX bridge needs one matrix per floor.
6. View3D: `TileWorld` (26 mentions), `ChipWorld`, `PickTile` (F1's loop), `MakeCamera`, cut-away above the active floor. The flat view shows one floor at a time.
7. Placement code that reads `grid.W/H` as "the board" (Mission 62 mentions, Extraction 13): switch to the GROUND region's size.
8. Planner: enemies need a reason to take stairs; the full path cost map already crosses links, but "nearest" is straight-line distance.

Size: L, three waves (rules + picker with one 2-storey building; render cut-away; generator + AI). Riskiest: cross-floor LoS readability and item 5.

## Upgrades
One `UpgradeDef` row per upgrade: id, name, code, text, tags, class weights, stat deltas, optional condition, optional event hook. Conditions are a small shared set (close, long, high ground, target hurt / full / pinned / hunkered, reaction, unmoved...). `ComputeOdds` collects modifiers into a list of (label, aim, crit); the tooltip prints that list, which fixes F6 for good. About eight events (kill, hit, reaction, turn start, tile entered, item used, damaged, mission start) replace scattered `HasBoon` tests.
Build the frame and port the existing perks and boons first with identical numbers (M), then add upgrades: roughly two thirds as one row, the rest a row plus a small handler (my estimate). The real cost is design and balance. The autopilot can only weigh rows by tag, so the balance batch will under-read synergies.

## Ranked plan (each step pays alone)
1. **Fix 3D picking** (F1). S. Player bug today; storey picker tomorrow.
2. **Arenas as rooms** (F2). M. Give `TryApplyLayout` an origin; let `CellGrid` cells take an arena instead of an archetype; keep the per-cell reachability check and revert; ignore the arena's spawns and use its site glyphs only in the objective's cell. Brings back walls, doors and 35 layouts on 80% of the run. Moves balance: re-baseline.
3. **Upgrade table + modifier list** (F6, F7). M. Fixes the tooltip at once.
4. **One geometry seam**: `CanSee`, `Delta`, `World` (F5). S-M, no behaviour change except the F5 fixes. Prerequisite for storeys.
5. **Cull / cache 3D terrain** (F4). S-M. Before boards pass 48x30, after one real-machine reading.
6. **Retire old flags at the next baseline** (F9). S-M.
7. **Atlas storeys**. L. After 1, 2 and 4.
8. **Acts**: no refactor needed. An act field in the run save and meta profile plus a per-act table (roster, biomes, boss). S for structure; the cost is content.

## Tempting, do NOT do
- True z axis or a `Tile`/`Coord` struct conversion across the code: weeks, no player gain over the atlas.
- Splitting `Game.cs` or `Hud.cs` by size. Extract only what a step touches.
- ECS, dependency injection, or a campaign against statics.
- Optimising pathfinding or the planner (F3).
- Rewriting `Ai.Plan` before storeys. Move class constants into a table when adding enemies, not before.
- Merging the enemy planner and the autopilot. They play different games on purpose, and it would invalidate every measurement.
- Moving the harness out of the binary, or adding a test framework (forbidden, and the harness works).
- Raising `Height` to fake floors.

## Rewrite in another engine or language?
No. Godot would bring a scene editor, a UI system, lighting and animation, and it supports C#, so the ~9k lines of rules could largely be ported. But HUD, renderer, 3D view, FX, audio, input and the 17.8k-line harness would be rebuilt, months of parity work before one new feature, and the project is built headlessly by agents, where an editor is worth least. None of the owner's goals is blocked by Raylib. Revisit only if the direction becomes animated characters and hand-lit scenes that a person builds in an editor. Unity/Unreal: the same answer, plus licensing. Another language: no benefit found.

## Leave alone
`Grid` as the single truth for cover, movement and LoS; `ComputeOdds` shared by shot, forecast and AI; `Mission.MakeHostile`; `EnqueuePath`; append-only enums with fingerprints; `Vision.Shows` as one predicate; `CellGrid` tiling (the right base for step 2); the decal layer (it works per tile and suits the atlas); the headless harness and paired batch.

## Not looked at
Audio, Events, Meta balance, Endless/Skirmish internals, save robustness, frame rate on a real GPU, whether the odds or AI are well tuned, actual play. Line counts and static counts come from regexes and are approximate.
