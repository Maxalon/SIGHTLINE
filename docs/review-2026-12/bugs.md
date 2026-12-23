# Defect hunt — what is broken for a player at 7200d9f

Method: read the player-only and P57-P70 paths, then drove the real `Game` in a throwaway worktree with an
env-gated probe (`bugs-probe.cs.txt` beside this file: drop into src/ as .cs and call `Game.BugProbe("A")` from
Program). "Probe X" = that letter. Probe positions units directly on evac tiles; it then uses the real
DoBoard/KillUnit/CheckEnd. No fix was written or tested.

## Findings, by impact

### 1. RESCUE: boarding before the captive is free destroys a living squad — CONFIRMED (probe A)
`CheckEnd` (src/Game.cs:4517) treats "no soldier on the ground + captive caged" as a wipe and never reads
`Aboard`. It runs before `CheckExtractionEnd`. `CanBoard` (Game.Extraction.cs) allows boarding while caged.
- Mission 4, all four board unhurt: `ckpt=True squad=[IBIS,GARNET,PIKE,ZEPHYR,JINX] fallen=0`, banner
  "REINFORCEMENTS DEPLOYED". VEGA/KRESS/NOX/BISHOP vanish: not dead, not in the memorial, all perks gone,
  one-time checkpoint spent.
- Three aboard, the fourth killed: same result, the three safe soldiers are deleted.
- With no checkpoint available (probe at mission 2): run lost, text "Every soldier fell with the captive still caged" (false).
Impact: loses the whole roster. Reachable on every big-board RESCUE and ESCORT (ESCORT is remapped).
Fix (S): refuse BOARD for the last able soldier until the asset is secured, AND make 4517 and TryReinforcements
account for `Aboard` (keep those soldiers).

### 2. STEAL: leaving without the drive is an unconfirmed run loss, harsher than a total wipe — CONFIRMED (probe B)
Four alive and aboard, no loot, mission 4: `phase=Lose ckpt=False` — the campaign ends with the checkpoint unspent.
Control, same board, all four dead: redeployed with the checkpoint. So saving three soldiers and losing the fourth
costs the run, where losing all four does not. `CheckExtractionEnd` calls LoseRun directly
(Game.Extraction.cs:229-238). One key ([J]) does it, no confirmation.
Fix (S): same last-soldier guard as 1; decide what an abandoned objective costs (owner call: failed mission vs run).

### 3. The default view has no camera follow, and the AUTO-CAM setting does nothing in it — CONFIRMED (probe H)
`UpdateAutoCam` (Game.cs:5649) writes only the flat CamZoom/CamPan. With AutoCam ON in the projected view, 60
frames after selecting a soldier the 3D pan did not move ((9.92,0) -> (9.92,0)) while the hidden flat camera did
(CamPan -> (-84,-56)). AutoCam also defaults OFF, and no other code pans the 3D camera after mission start, so TAB
can select an off-screen soldier and enemy turns play off-screen on 30-48-wide boards.
[C] and [I] reset to the whole-board framing, not the opening squad framing (`FrameOnSquad`).
Fix (M): drive View3D.Pan from the same focus (keep the `Vision.Shows` guard); recentre on TAB when off screen.

### 4. Fog leaks hidden hostiles' positions — CONFIRMED for floating text; other effects by reading
Fx.cs and Anim.cs contain no `Vision` check; both renderers draw the Fx layer after the fog.
- Probe H: 34x21 board, all 6 hostiles hidden, suspicion raised through the real `SetPodSuspicious` -> a "!" over
  every member, drawn in the black. `bugs-fog-suspicion.png`, before/after crop `bugs-fog-suspicion-zoom.png`.
- Probe F: 6 autoplayed mission-5 fights, 58 enemy turns: 42 floating texts within 60 px of a hidden hostile and
  not near a soldier ("!" 8, HUNKERED 7, BROKEN 5, FALLING BACK 4, RELOADING 1...). Some of the rest (damage numbers,
  MARKED, PINNED) are results of the player's own shots and may be legitimate.
- By reading: footstep dust and positional footfalls (Anim.cs MoveStepAnim), spawn bursts, the gold BOUNTY marker
  (Renderer.cs:1402) and the dashed line from a charging SIEGE gun (DrawSiegeZones) have no visibility check. The siege
  target tiles should stay visible; the line back to the gun is the leak.
Fix (S-M): one gate for hostile-sourced Fx (`Vision.Shows(source)`), a sound-only or edge cue when unseen.

### 5. The move overlay reveals hidden hostiles — CONFIRMED (probe G)
`RecomputeMoveCost` (Game.cs:5038) blocks tiles held by unseen hostiles. In 262 soldier activations over 8 fights,
48 (18%) had a hidden hostile's tile refused inside move range; in 16 (6%) that tile was remembered ground, where
the 3D overlay draws a visible one-tile hole. Hovering finds the others.
Fix (M): block only on `Vision.Shows` units, and stop the walk (contact!) when a step would enter a hidden unit.
The second half is required or units will stack.

### 6. The top bar gives away the exact hostile count and HVT state — CONFIRMED by reading; count visible in the shot
Hud.cs:930 prints `AliveEnemies().Count`, so unseen reinforcements and pods are counted for the player. Hud.cs:989
prints HVT GUARDED/EXPOSED for an unseen HVT. May be a deliberate information choice: owner call.
Fix (S): count contacts, e.g. "2 CONTACTS".

### 7. A save from the 6-mission build disappears without a word — CONFIRMED (probe L/D)
SaveGame.cs:313 stashes a RunLength mismatch as save.json.bak. `Exists` triggers it on the first intro frame, so
CONTINUE is simply absent. The stash is right; the silence is not. Once per upgrading player.
Fix (S): one intro line saying the old run could not be continued.

### 8. Barrels and the intel cache ignore board width — CONFIRMED for barrels (probe W), cache by reading
Mission.cs:2714 and 2768 use `RandInt(6,15)`. On 36-46-wide boards, 1,108 barrels over 320 missions: every one in columns 6-15.
The right two thirds of every big board has no explosive terrain. Fix (S): scale the range by Grid.W; keep the
18x11 draw identical.

### 9. CONTINUE re-rolls the mission — CONFIRMED (probe L)
Same save loaded twice: same objective, size, position and hostile count, but three different board signatures and
the bonus goal went Swift -> Bounty -> Swift. Quit/continue is a free re-roll of a bad board. Fix (S): seed
SetupMission from (MapSeed, node); this moves the CRN stream, so gate it to live play.

### 10. Quitting at the barracks loses a won mission — by reading, partly disclosed
Only SetupMission writes the campaign checkpoint. The pause-menu quit warns; the window's X and a crash do not.
With ten big-board missions the lost time is larger than when this was chosen. Fix (M): checkpoint on barracks entry.

### Minor, by reading only
- Late reinforcement cap uses raw mission: `11 + _run.Mission` (Game.cs:7173), not `Run.Pace`; 21 at mission 10.
- Audio pan divides by ScreenW and ignores the camera, so it is wrong on big boards.

## Suspected, then refuted
- Unreachable loot/captive/terminal/charge/evac: 3,200 big boards (40x24, 48x30), 0 unreachable. The loot tile itself was not floor on 2 of 800; still grabbable from beside it.
- NEW CONTACT / HVT SIGHTED naming unseen hostiles: 0 of 21 banners.
- Daily differs between players: 3 different prior RNG states, identical board and squad.
- State leaking from a big campaign mission into skirmish/endless/daily/training: board returned to 18x11, identical signatures, no gameplay static differed (primitive, enum, struct and collection-count statics compared).
- SWIFT impossible on big boards: unopposed route is ~3.5 turns against the limit of 7. Difficulty under fire not measured.
- 3 full campaign autoplays with the scan layer on (flat view): no exception, no TIMEOUT (LOSE m10, LOSE m1, WIN).

## Good; leave alone
Atomic writes and corrupt-save stashing; mode teardown; the single SetupMission entry; `Vision.Shows` as the one
predicate (hover, aim, forecast and flat auto-cam all honour it; the gaps above are callers that never adopted it);
reserved-site connectivity.

## Not looked at
Real mouse/keyboard input, window scaling and fullscreen, audio output, Windows/macOS, field events, shop purchases,
perk/spec screens, the WAR ROOM. No full-suite run. Fights were autopiloted, so rates in 4 and 5 are the autopilot's,
not a person's. The leak screenshot was taken without the game fonts loaded; ignore its typography.
