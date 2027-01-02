# SIGHTLINE — Turn-Based Squad Tactics

A compact, XCOM-style tactics game built in **C# + [Raylib](https://www.raylib.com/)**.
Command a four-soldier squad on a grid battlefield: spend action points, use cover,
flank the enemy, set overwatch, and wipe the hostiles before they wipe you.

Almost everything is generated: the board is geometry, particles, procedural
textures and shaders, and every sound effect and music bed is **synthesised at
runtime** — no recorded audio ships. The only committed binaries are two text
fonts (Noto Mono and Chakra Petch, both SIL Open Font License 1.1, full licence
text in `assets/`) and the screenshot below. A whole distributable build is
**30.9 MB across 11 files** (MB = 10^6 bytes), self-contained: no .NET install
needed on the target machine. It runs natively on Linux, macOS and Windows.

![SIGHTLINE gameplay](docs/screenshot.png)

## The game loop

- **Two actions per soldier.** Firing costs one action and does *not* end the
  turn, so **where you stand after shooting is the real bet** — shoot then
  reposition, or spend the second action on a rushed follow-up shot. A
  double-move ("dash") spends both actions.
- **Cover is everything.** Stand beside a wall and incoming aim drops sharply
  (low cover −20, high cover −40). Get **flanked** — hit from a side your cover
  doesn't block — and you're exposed *and* far more likely to be crit.
- **Percentage-to-hit** based on aim, weapon, range profile, and the target's cover.
  Hover any hostile to see hit %, crit % and damage before you commit.
- **Overwatch** holds a reaction shot: any enemy that moves through your sights
  gets fired on automatically (and vice-versa).
- **Hunker** trades your turn for extra defence and crit immunity.
- **Grenades** lob over cover for guaranteed AoE damage and blow apart low cover —
  but they hit your own soldiers too, so mind the blast.
- **Hostiles stand in groups**: one stays dormant (shown dimmed, marked `?`)
  until a soldier spots it, then it wakes and scrambles to cover. Scouting ahead
  is a real risk — push too far and you can wake two groups at once.
- Clear all hostiles to win the mission; lose a mission if the whole squad falls.

### The campaign (run-to-run loop)

A run is **six escalating missions** played with a single, persistent squad:

- Survivors carry their **wounds and ranks** into the next mission (a partial
  field-heal happens between missions — damage matters).
- **Kills earn promotions.** Rookie → Squaddie → Corporal → … → Colonel, each
  rank granting a stat bump (+Aim / +HP / +Mobility).
- A **barracks debrief** between missions shows survivors, promotions, heals and
  the fallen — and **fresh rookies backfill** any empty slots so a bad mission
  doesn't doom the run — then deploys you to a tougher fight.
- Missions vary by **objective** — eliminate, extract, hack, escort, sabotage,
  rescue, hold, decapitate — dealt so every route mixes them, and the **opening
  geometry varies too**: a frontal push, a pincer, a crossfire, or an envelop
  that starts you surrounded.
- Lose the whole squad and the run ends; clear all six and the campaign is won.

### Soldiers & weapons

| Class | Default weapon | Identity | Signature ability |
|-------|----------------|----------|-------------------|
| Assault | Rifle | Balanced front-liner — pushes up and cracks open cover | GRAPPLE — yank a foe out of cover |
| Ranger | Shotgun | Fast flanker — brutal up close, useless at range | SLIPSTREAM — a free, overwatch-safe reposition |
| Sharpshooter | Marksman rifle | Rewards distance, high crit; weak point-blank | MARK — a focus-fire designator |
| Gunner | LMG | Tanky, big magazine — suppresses and denies zones | SUPPR. FIRE — area-denial pin |
| Corpsman | SMG | Field medic — the squad's only in-combat sustain | PATCH — heal an adjacent squadmate |

The LOADOUT screen shows who carries what: weapon mods, two utilities and a rig a soldier. You choose who gets
each piece, moving it is free, and it is lost with whoever wears it. Its weapon column offers each class a small thematic weapon pool (the default leads it), and every
class is issued a one-charge **utility** at rank 2 — smoke, flashbang, barricade or incendiary, by class.
Each weapon has its own range curve, crit rate, and clip size, so positioning
and reloads matter.

## Controls

Every verb is also a button on the action bar, labelled with its key — you never have to
memorise this. The game teaches the verbs as they become relevant (there is a **TRAINING OP**
on the main menu, and a **FIELD MANUAL** you can open with `K` from the main menu, the barracks
and the pause card; its VERBS & KEYS tab is this list).

**The tables below are generated, not typed.** `SIGHTLINE_KEYTABLE=1 bin/Release/net8.0/Sightline`
prints them from the same tables the action bar, the main menu's plates and the FIELD MANUAL draw
from (`Hud.VerbTable`, `Hud.KeyTable`, `Hud.IntroDoors` + `Game.IntroKeys`), so a rebinding reaches
this file by regenerating, never by hand-editing. To refresh: run the hook and paste its output
between the two `KEYTABLE` markers. The set of bound keys it must cover is derived with
`grep -ohE 'KeyboardKey\.[A-Z][a-z0-9]*' src/*.cs | sort -u`.

<!-- KEYTABLE:BEGIN — generated by SIGHTLINE_KEYTABLE=1; regenerate, do not hand-edit -->
**In a mission - the verbs** (every one is also a button on the action bar, labelled with its key)

| Key / verb | What it does |
|------------|--------------|
| **1** / FIRE | Aimed shot at a target in range + line of sight. Costs 1 action and does NOT end the turn: move behind cover with the other one, for a second shot the same turn is RUSHED: -15 aim. |
| **2** / OVERWATCH | Fire at the first foe that moves in this soldier's own sight and range, on their turn, unless the chance is under 10%. Works while concealed; the shot gives the squad away. Press again to watch all round, or click a tile to watch only that way at +15 aim. Ends the turn. |
| **3** / HUNKER | Hunker down for extra cover defense; you can't be crit. Ends their turn, so press it twice. |
| **4** / FRAG | Throw a frag: always hits, a 3x3 blast on both teams; it breaks low cover and sets off barrels. As loud as a shot: patrols near it come to look, and a hidden squad is seen. One a mission. 1 action; it is this turn's attack, so shoot OR throw - then move. |
| **R** / RELOAD | Reload your weapon to full. |
| **5** / SIGNATURE | Your class's signature ability, on a cooldown. PATCH / GRAPPLE / MARK / SLIPSTREAM / SUPPR. FIRE - see the CLASSES tab for which soldier carries which. |
| **6** / UTILITY | The second utility, from rank 2: your class's own unless you fit another. ONE charge per mission. SMOKE blocks line of sight and overwatch through it; FLASH disorients everyone in the blast; BARRICADE drops low cover on an empty tile; INCENDIARY sets a 3x3 fire field. |
| **7** / SECOND ABILITY | Learned at SERGEANT: one of the class's two second abilities, on a cooldown. Press it to see what it would do; press it again, click or hit Space to do it. |
| **8** / CAPSTONE | Learned at CAPTAIN: the class's capstone, one use a mission. |
| **H** / USE: HACK / PLANT / GRAB | Work the objective site: HACK a terminal, or PLANT a demolition charge on a sabotage target. Costs 1 action. |
| **E** / TEND | Pick up a DOWNED squadmate beside you. The bleeding stops and nothing can hurt them while you carry them - but you move at half speed and cannot attack. 1 action. [E] again sets them down. |
| **J** / BOARD | Board the extraction from inside the zone. The soldier leaves the field and is safe. Ends their turn. |
| **Z** / CALL EVAC | Call the extraction in. Everyone aboard or in the zone gets out - anyone else is LEFT BEHIND and dies. |

**Selecting & Moving**

| Input | Action |
|-------|--------|
| **Left-click a soldier** | select it |
| **Left-click a tile** | move there - inside the solid line is one action, out to the dashed line is a dash (both actions) |
| **Left-click a tile out of reach, or a tower's stair arrow** | order a march there; END TURN, now MARCH ON, walks each turn's part until something happens |
| **I** | WHOLE SQUAD: the next click sends everybody (or click the chip under the roster) |
| **Left-click a hostile** | fire on it |
| **Tab** | cycle to the next soldier |
| **Hold Shift** | list every modifier on the hit card |
| **Arrows / WASD** | drive the keyboard cursor |
| **Space** | act on the cursor tile (move, fire, or the armed verb) |
| **Enter** | end the turn |
| **Esc / Right-click** | cancel an aim, a targeting mode or a march; Esc again opens the pause card |

**Camera**

| Input | Action |
|-------|--------|
| **Wheel** | zoom |
| **PageUp / PageDown, Shift + wheel** | look at the next floor of a building up / down (or click the floor switch or the section, right) |
| **Middle-drag, Shift + arrows** | pan (in fullscreen, so does pushing the pointer against an edge) |
| **C** | reset the camera (AUTO-CAM on the pause card follows the action on its own) |
| **[ / ]** | orbit the board 15 degrees |
| **, / .** | tilt the camera down / up |

**In a Mission**

| Input | Action |
|-------|--------|
| **Hold Space** | hurry the hostiles' turn (or hold the mouse button on FASTER) |
| **T** | write a custom tag on the selected soldier (Enter confirms, Backspace edits, Esc cancels) |
| **V** | show every verb while the onboarding is still staging the action bar |
| **P** | restart the drill (TRAINING OP only) |

**Everywhere**

| Input | Action |
|-------|--------|
| **Esc** | the pause card in a fight; the same card opens as SETTINGS on the main menu and in the barracks |
| **K** | FIELD MANUAL - from the main menu, the barracks and the pause card (Esc or K closes it) |
| **Q** | QUIT TO DESKTOP - from the pause card (arm, then confirm) or the main menu |
| **M** | mute / unmute |
| **F11** | fullscreen |
| **F2** | cycle animation speed |

**Main Menu**

| Input | Action |
|-------|--------|
| **ENTER** / DEPLOY SQUAD | NEW CAMPAIGN - draft a squad, pick a doctrine, survive 10 operations |
| **C** / CONTINUE RUN | CONTINUE - resume your saved campaign run (only while a save exists) |
| **N** / TRAINING OP | TRAINING OP - a short live-fire drill; nothing is saved, restart it any time |
| **L** / LAST STAND | LAST STAND - endless horde survival; how many waves can you hold? |
| **W** / WAR ROOM | WAR ROOM - spend salvage on unlocks; achievements + hall of fame |
| **K** / FIELD MANUAL | FIELD MANUAL - every enemy, class and rule in one reference |
| **S** / SKIRMISH | SKIRMISH - one custom fight; pick the objective, the opposition and the heat |
| **Y** / DAILY | DAILY - today's seeded run, one attempt, ranked by turns |
| **U** / AUDIO CHECK | AUDIO CHECK - hear every cue, sweep the music, move the mix; measured numbers beside each |
| **O** / SETTINGS | SETTINGS - text size, colourblind palette, brightness, gamma, animation speed, the mix |
| **Q** / QUIT | QUIT - close the game; a campaign in progress resumes from its last save |
| **Left / Right, A / D, Kp- / Kp+** | dial the DIFFICULTY card (RECRUIT, STANDARD, HEAT 1-8 as earned) |
| **Up / Down** | choose the ACT of the next run (once a second act is open) |

**Other Screens**

| Input | Action |
|-------|--------|
| **DRAFT: Enter / R / Esc** | deploy the founding squad / re-roll the pool / back |
| **BARRACKS: Enter / A / Esc / K** | proceed to deployment / open or close the LOADOUT / SETTINGS (or back out of the LOADOUT) / FIELD MANUAL |
| **END CARD: Enter / W / Esc** | new run (after TRAINING OP: run the drill again) / WAR ROOM / main menu |
| **FIELD MANUAL: Up / Down (W / S), hold Left / Right (A / D), Esc / K** | change tab / scroll / back |
| **SKIRMISH SETUP: Left / Right (A / D), Tab (Shift-Tab reverses), Up / Down (W / S, + / -), Enter, Esc** | objective / opposition / heat / deploy / back |
| **AUDIO CHECK: Up / Down or Wheel, M, Esc or U** | scroll the cue table / mute / back |
| **WAR ROOM: Esc** | back |
<!-- KEYTABLE:END -->

The pause card (`Esc`) carries the rest: window size, brightness, gamma, colourblind palette,
screen shake, threat preview, animation speed, **text size**, and the four-channel audio mix.
The same card opens as **SETTINGS** from the main menu (`O` or `Esc`) and from the barracks
(`Esc`), so text size and the colourblind palette can be set before the first fight.
It also shows the build version, which is what to quote in a bug report.

## Get it and run it

**You do not need .NET installed.** A release is a single archive containing a self-contained
build: unpack it and run the executable.

```bash
# verify the download first — the checksum ships beside the archive
sha256sum -c SIGHTLINE-v1.0.0-linux-x64.tar.gz.sha256
#   -> SIGHTLINE-v1.0.0-linux-x64.tar.gz: OK

tar -xzf SIGHTLINE-v1.0.0-linux-x64.tar.gz
cd SIGHTLINE-v1.0.0-linux-x64
./Sightline
```

On Windows the archive is a `.zip`; unpack it and run `Sightline.exe` (`Get-FileHash -Algorithm
SHA256` in PowerShell prints the same digest, uppercase). **Keep the whole unpacked folder
together** — `libraylib.so` / `raylib.dll` is loaded at runtime and cannot be linked into the
executable, and `assets/`, `THIRD-PARTY-NOTICES.txt` and `LICENSE` are licence obligations, not
extras. `CHANGELOG.md` in the same folder says what changed. The build's version is printed on the
main menu and on the pause card, so a bug report can name it.

The game keeps its save, profile and settings in your user config directory
(`~/.config/Sightline` on Linux, `%AppData%\Sightline` on Windows,
`~/Library/Application Support/Sightline` on macOS) — deleting the folder and that directory
uninstalls it completely. If it ever crashes it writes a `crash-*.txt` report there and tells you
the path; that is the file to attach to a bug report.

> **Unsigned.** The Windows binary is not code-signed (signing costs money and is permanently out
> of scope for this project), so SmartScreen will warn on first run. The **Windows and macOS builds
> have never been executed by their author** — only cross-published and checked file-by-file. Linux
> is the tested platform.

## Build & run from source

Requires the **[.NET 8 SDK](https://dotnet.microsoft.com/download)** (cross-platform).

```bash
# from the project root
dotnet run -c Release
```

To produce a standalone distributable, use the publish script — **not** a bare `dotnet publish`:

```bash
bash scripts/publish.sh                 # -> dist/linux-x64-release/ (11 files) + a versioned
                                        #    archive and .sha256 in dist/
bash scripts/publish.sh --rid win-x64   # or osx-x64 / osx-arm64
bash scripts/publish.sh --tag           # ...and create the LOCAL release tag (never pushes)
```

Besides the payload directory it derives `CHANGELOG.md` from git history
(`scripts/changelog.sh`, `git log --first-parent` — never hand-written), packs
`dist/SIGHTLINE-v<version>-<rid>.tar.gz`, writes the checksum beside it, and re-verifies both
against the binary it just built. Cutting a release, and what a recipient checks:
[`docs/DISTRIBUTION.md`](docs/DISTRIBUTION.md) §8.

The script exists because the recommended configuration is trimmed, and a trimmed build once
compiled with 0 errors, booted, played a whole campaign and **saved nothing at all**. So it
re-runs the persistence and shipping self-tests against the binary it just built and refuses to
report success if any of them fail. Details, the measured size/startup matrix and where player
data lives: [`docs/DISTRIBUTION.md`](docs/DISTRIBUTION.md).

Everything here is **hand-run by design: there is no CI and there never will be.**

## Licence

The game's own source is **all rights reserved** — see [`LICENSE`](LICENSE), which explicitly does
*not* restrict distributing compiled builds. Bundled third-party components (raylib and Raylib-cs
under Zlib, the .NET runtime under MIT, Noto Mono and Chakra Petch under the SIL Open Font License)
keep their own terms; the notices are in `THIRD-PARTY-NOTICES.txt` and both fonts ship their full
OFL text beside them in `assets/`.

### In Rider (recommended IDE)

Use **Rider** — this is a C#/.NET project. (Don't use CLion: that's for C/C++ via
CMake and there's no `CMakeLists.txt` here.)

1. **Open** the project folder (or `Sightline.csproj`) — not "New CMake project".
2. A shared **Sightline** run configuration is committed under `.run/`, so the
   green ▶ Run button is ready immediately on a fresh clone — just hit Run
   (Shift+F10). It builds then launches the game.

The Raylib native libraries are pulled in automatically via the `Raylib-cs`
NuGet package (needs internet on first restore). Requires the .NET 8 SDK, which
Rider can install/detect for you.

## Project layout

Every file in `src/` (the authoritative map, with the gotchas, is `CLAUDE.md`):

```
src/
  Program.cs           entry point + window loop + the env-gated harness (every SIGHTLINE_* hook)
  Game.cs              state machine, input, turn flow, overwatch, AI staging (a partial class)
  Game.Autopilot.cs    the headless smoke-test / balance AI
  Game.Harness.cs      every Debug* screenshot stager and *SelfTest hook (headless-only)
  Game.Endless.cs      LAST STAND (endless horde) mode
  Game.Modes.cs        SKIRMISH + seeded DAILY
  Game.Meta.cs         WAR ROOM screen state + input
  Game.Codex.cs        FIELD MANUAL screen state + input
  Game.Audition.cs     AUDIO CHECK screen state + input
  Grid.cs              battlefield, line-of-sight (Bresenham), cover queries, 8-dir pathfinding
  Terrain.cs           the per-tile biome GROUND layer (undergrowth / slick ice / thermal vents)
  Unit.cs              soldiers, weapons, classes, stats; per-weapon range curves
  Combat.cs            hit / crit / damage math (ComputeOdds + Resolve)
  Ai.cs                enemy decision-making (seek cover + line of fire, flank, finish, decline)
  Anim.cs              sequential move / shot / grenade animations
  Fx.cs                particles, floating combat text, screen shake, ambient atmosphere
  Renderer.cs          battlefield, cover, units, overlays, the aim reticle
  Hud.cs               bars, action buttons, tooltips, overlays and every screen's chrome
  Hud.Audition.cs      the AUDIO CHECK screen's drawing
  Display.cs           render target, post-FX shader, brightness / colourblind, the settings file
  Audio.cs             procedural SFX + music (file-first: drop <cue>.ogg into assets/sfx/)
  Audio.Analysis.cs    the measured numbers the AUDIO CHECK screen prints beside each cue
  Util.cs              layout constants, palette, math / rng / easing, the text routing
  Maps.cs              hand-authored ASCII arena templates
  Mission.cs           builds battlefields and squads; every hostile passes through MakeHostile
  Run.cs               the persistent campaign run (squad, map, intel, boons, the heat ladder)
  Meta.cs              the cross-run profile (salvage, achievements, unlocks)
  Events.cs            between-mission field events
  Codex.cs             FIELD MANUAL content
  Voice.cs             the game's words: faction dossiers, briefings, barks
  SaveGame.cs          run save / load and the one atomic writer for every player-data file
  Stats.cs             the SIGHTLINE_BALANCE analytics harness
  Ship.cs              version stamp, bundled-file manifest, window icon, SIGHTLINE_SHIPTEST
  Crash.cs             the top-level crash handler and the report a player attaches to a bug
scripts/
  dev-setup.sh         sandbox setup (dotnet 8 SDK + Xvfb + software GL)
  qa-sweep.sh          every self-test in src/ + autoplay x3 (--full adds PAIRTEST); counts derived
  publish.sh           the distributable build + the release artefact, self-tests re-run on both
  changelog.sh         CHANGELOG.md, derived from git history (never hand-written)
```

## Where it stands

The tactical layer, the campaign, the meta profile and the presentation are all
built. Recent work (PROGRAM RESONANCE) added a **TRAINING OP** and staged verb
teaching, a **RECRUIT** difficulty below standard, an **incoming-fire forecast**
that shows how many guns bear on a tile before you move there, generated
**briefings and a run epilogue**, per-biome cover materials and terrain, and a
real audio mix — plus a shippable self-contained build.

Verification is by hand, by design: there is **no CI and there never will be**.
`bash scripts/qa-sweep.sh --full` runs every self-test in the tree (it derives
the list from `src/`, so a test that exists but is never run gets reported), and
`SIGHTLINE_BALANCE=<N>` runs headless campaigns for balance telemetry.

Open work — including a post-merge difficulty re-baseline, which is currently
the biggest known gap — lives in [`docs/ROADMAP.md`](docs/ROADMAP.md); the
per-wave history and every measured number is in
[`docs/DEVLOG.md`](docs/DEVLOG.md).
