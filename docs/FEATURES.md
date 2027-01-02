# SIGHTLINE — Feature inventory (what's built)

> Extracted from `CLAUDE.md` to keep the continuity contract lean. This is the
> **reference of shipped features** — the game is feature-complete against the
> Phase 1–5 spec (see `docs/ROADMAP.md`). Process/history lives in
> `docs/DEVLOG.md`; rationale in `docs/DESIGN.md`.

## Current state — DONE ✅
Playable vertical slice, builds clean (0 warn/0 err), autoplay-verified across
seeds (mix of WIN/LOSE, no exceptions):
- **FOUR GAME MODES (PROGRAM HORIZON):** the intro now offers DEPLOY (the 6-mission campaign) / **LAST STAND**
  (endless horde survival, W2 — escalating full-roster waves on one arena, persistent BEST WAVE) / **SKIRMISH**
  (W4 — one fight with a chosen objective+heat) / **DAILY** (W4 — a deterministic date-seeded challenge with a
  local best). Modes share the tactical kernel; endless/skirmish/daily are single-session (no campaign wrapper).
  **W9 THE REPAIR:** a skirmish's/daily's heat dial is NUMERICALLY REAL — both enter through
  `SetupMission(1)`, so the mission-1 heat grace (a CAMPAIGN-opener protection) used to zero every extra body,
  stat and damage point the dial promises, leaving only the qualitative flags. The grace is now gated on
  `Mode != GameMode.Skirmish`; MODETEST pins that a skirmish's force answers the dial AND that the campaign's
  mission-1 grace is untouched.
  **THE MODES GET THE BESTIARY (PARALLAX P4):** both modes now draw from the WHOLE roster. `Mission.Build` /
  `SpawnEnemies` take a `rosterTier` decoupled from the stat bump (default −1 = the mission number, so the campaign
  is byte-identical; skirmish/daily pass 3 at heat 0-2, 4 at 3-5, 5 at 6-8 — the campaign's own m3/m4/m5 tiers),
  pods of 3, and the named mid-boss from heat 4 (`midBossSlot` — untouched by P19, which changed only the
  CAMPAIGN half of `Mission.MidBossFor`).
  And a FACTION: the skirmish card's OPPOSITION dial (ANY / SYNDICATE / LEGION / WARDENS — `< >`, TAB / SHIFT+TAB;
  ANY is dealt at deploy off the map seed among MIXED + the three, zero draws), the daily's derived from the date
  seed like its objective/arena/heat (always a named faction). `Game.ModeFaction` is published through
  `Combat.BeginMission` in place of the (always `None`) Start node. Named on the top bar for the whole fight, on the
  banner sub-line (on the three paint biomes; the ground rule keeps that line on the five mechanical ones), and on the
  intro's DAILY caption before the attempt. `SIGHTLINE_FACTION=syndicate|legion|wardens|mixed` pins a harness
  skirmish. MODETEST legs 8-9 (FAIL on the pre-fix tree: `{GRUNT, SCOUT}` over 50 h0 builds, 0/50 pods of 3,
  0/10 mid-bosses at h4/h8, daily faction `None`).
- **BIOME MECHANICS — THE GROUND HAS RULES (CONTOUR C4 + PARALLAX P16, `src/Terrain.cs`):** **five** of the
  eight biomes now change how the fight works, on **five different axes**; the other three (STEEL / ASH /
  NEON) are still paint and say so.
  **VERDANT — UNDERGROWTH:** the fern mats are LOW COVER FROM EVERY ANGLE, but only against fire from more than
  2 tiles away, so they cannot be flanked and the counter is to CLOSE (a cover *level* inside `Grid.GetCover`,
  so high ground / a DRONE / a SYNDICATE optic see over it exactly as they see over any low block, and the HUD
  badge reads `UNDERGROWTH -20 aim past 2`). **TUNDRA — SLICK ICE:** stepping onto a frost drift costs HALF a
  step (`Grid.CostMap`), so a drift is a fast lane visible as a bulge in the move overlay — for both sides.
  **MAGMA — THERMAL VENTS:** a steaming fissure BLOCKS LINE OF SIGHT like smoke (it joins `Grid.IsVapor`, not
  the terrain — it gives no cover at all), forcing a crossing costs extra movement, and touching one sears +
  ignites you; the gaps in the crack are the FORDS, and parking on a vent keeps you burning.
  Everything the mission is about can be reached without a step on a vent: where chance left no ford, vents on the shortest way go out (`Terrain.OpenFords`, `SIGHTLINE_FORDS=0`, counted by RIFTTEST). The layer is
  stamped once per mission through `Util.Hash3` with **zero `Util.Rng` draws** and is not persisted;
  `Terrain.Stamp` is pure, though the resulting BOARD also keys on the reserved set (unit and
  fixture positions), so it is not a function of `(MapSeed, mission)` alone. Never stamped on RAISED
  terrain — a plateau top is painted opaque over the ground layer, so ground there would be a rule
  with no pixels. Hard per-biome tile budget; real-board density is pinned by BIOMETEST and printed
  in every sweep (VERDANT ~34 tiles / TUNDRA ~18 / MAGMA ~13 / **VOID ~13** / **ARID ~32** of 198).
  **VOID — RIFT (P16):** a chasm is IMPASSABLE (it joins barrels in `Grid.IsFloor`, the one predicate every
  mover already asks) but **TRANSPARENT** and giving **NO COVER** — the only shape on the board that stops
  movement while hiding nothing, so it cuts open floor into lanes and chokepoints you can still shoot across.
  It cannot strand anyone: `Terrain.StampRift` re-floods the board through `Grid.CostMap` after every
  candidate tile and reverts any tile that costs more than itself, so a chasm can never seal — **the gaps are
  the BRIDGES**, and unlike MAGMA's fords they are the only gap source. No lone orphan holes (they are culled),
  and a shape floor of 8 tiles met by walking another crack. `SIGHTLINE_RIFTTEST` proves the reachability over
  576 real boards, every objective. **ARID — SOFT SAND (P16):** the exact inverse of ice — a step onto sand
  costs **3** half-tiles (diagonal **5**) instead of 2/3, so a full-mobility soldier crosses two sand tiles per
  action instead of four of open floor, and going around a basin is often faster. One line in `Grid.CostMap`,
  movement only: no cover, no sight change, no hazard. Legible on five surfaces: the board material (value-carried +
  rimmed, colorblind-safe), the mission banner tag, the briefing card's one-sentence rule, the shot tooltip /
  hover threat card, and the CODEX FIELD CRAFT tab. `SIGHTLINE_BIOMETEST`; `SIGHTLINE_BIOMEMECH=0` restores the
  pre-C4 board exactly. Priced CRN-paired at n=160/rung/arm — see DEVLOG §C4 for the declared heat-0 move.
- **CROSS-RUN META-PROGRESSION — WAR ROOM (HORIZON W3):** the game finally has LEGS beyond one sitting. A persistent
  profile (meta.json, append-only) banks SALVAGE currency, 7 ACHIEVEMENTS, a HALL OF FAME (fallen KIA + won-run
  legends), lifetime totals, and UNLOCKS bought with salvage. Three of them (StartIntel/StartBoon/StartArmor) open run contracts
  (see THE LADDER at the end of this file) — all
  strictly gated behind `!NoPersist` so the flywheel/harness stay byte-stable. `src/Meta.cs`, `src/Game.Meta.cs`.
- **ONBOARDING — TRAINING OP + STAGED VERBS + FIELD TIPS (PROGRAM RESONANCE T1):** three pieces, replacing a
  5-card strip that taught 3 of ~14 verbs. (A) **TRAINING OP** — a fixed, scripted, NON-PERSISTENT, restartable
  drill (`GameMode.Training`, intro button / key **N**, **[P]** restarts) on its own authored arena
  (`Maps.TrainingArena`, deliberately outside `Maps.Layouts` so the arena deck/daily are unmoved): two recruits,
  four dormant targets, and 8 well-ordered problems — MOVE, COVER, FLANK, FIRE, OVERWATCH, GRENADE, ABILITY,
  CLEAR — each solved by DOING it, each with a turn-budget fallback so no lesson can strand you. Writes nothing:
  no save.json, no meta.json, no veteran reserve, no salvage, no achievements (asserted, not assumed).
  (B) **STAGED VERBS** — during the drill and campaign mission 1 the action bar carries only what has been
  taught and grows as lessons land, with a permanent **SHOW ALL** escape (**[V]**, remembered per profile);
  staging is capped to those two places and never hides STABILIZE. (C) **JUST-IN-TIME FIELD TIPS** — one card
  per thing to learn (TEND, RELOAD, FRAG, HUNKER and so on, the `FieldTip` rows in `Game.cs`), each fired once per
  profile the first time its precondition is actually true in play, priority-ordered so a bleeding-out ally
  outranks a nicety. Seen-flags persist as a bitmask in display.json (FUL-12's `BraceTipSeen` migrates into
  bit 0). The intro's six-bullet rules wall is now one line. Hook: `SIGHTLINE_TUTTEST`; screenshots via
  `SIGHTLINE_TRAINING` / `SIGHTLINE_TRAINLESSON` / `SIGHTLINE_SHOWALL` / `SIGHTLINE_TIP`.
  **Since 2026-12-29** drill and first campaign share one rule (`src/Game.Lessons.cs`): a lesson comes when it is of use and is over once read; the bar
  opens whole with the first shot worth taking or when hiding ends. Where the lines above say otherwise, this one holds.
- **CODEX / FIELD MANUAL (HORIZON W6):** a browsable in-game reference (bestiary + classes + perks/boons/contracts/
  specs/traits/scars/weapon-mods/status/objectives) from the intro (key K) + pause menu — closes the onboarding gap.
- **EXPOSED BY FIRE + honest flywheel (HORIZON W1):** a unit that fires and doesn't move is easier to hit next turn
  (the real "duck vs double-tap" bet); the balance bot now actually repositions after firing (the metric was an
  artifact before). **Visual identity leap (HORIZON W5):** units DOMINATE the board (bigger figures + silhouettes),
  cover recedes, biomes gained structural signatures, kills flood the bloom. **Audio drop-in ready (HORIZON W7):**
  csproj ships `assets/sfx|music`; drop in CC0 files to override the synth (see assets/*/CREDITS.txt).
- **SCARS & VENDETTAS (PROGRAM VANTAGE II / W5):** the COST side of soldier identity — surviving trauma leaves
  lasting marks (append-only `Scar` enum, persisted): SHELL-SHOCKED (-1 mob, immune to Disorient/Stun),
  BURN-SCARRED (+3 HP, -aim while burning), HARD-BITTEN (+crit bloodied, -aim at full HP), VENDETTA (+aim/+crit
  vs the faction that nearly killed you). Earned in `Run.DebriefSurvivors` from trauma flags; `SIGHTLINE_SCARTEST`.
- **RUN CONTRACTS (PROGRAM VANTAGE II / W6; +2 FULCRUM FUL-10):** opt-in run-modifier rulesets chosen at the draft
  (default None = zero base-balance change) — IRON VETERANS (three recruits, then no backfill, faster veterancy), HIGH STAKES
  (+50% Intel, no field-heal), SPEARHEAD (open unconcealed, +1 action on turn 1 for three soldiers), MERCENARY CLAUSE (veteran
  recalls half price, survivors never enshrine), LIVING LEGENDS (double kill credit + Rank>=2 run-end pensions,
  but a KIA erases their reserve record). SUPPLY LINE, STANDING ORDERS and ISSUED PLATING join the row once bought in the
  WAR ROOM. `Run.Contract` persisted (append-only, dual tail pins); `SIGHTLINE_CONTRACT`.
- **TRAVERSE**: a Ranger's path hops low cover for one tile's cost on top; with the doctrine FIELD DRILLS everybody's does (`Game.Verbs.cs`).
  `SIGHTLINE_TRAVERSE=0` brings back the old VAULT (`SIGHTLINE_FIELDTEST` tests that one). Moving a fallen soldier is TEND (below).
- **CLASS SPECIALIZATION FORKS (PROGRAM VANTAGE W2):** horizontal progression — a one-time pick-1-of-2 `Spec`
  at a soldier's first Corporal promotion that swaps/augments its signature verb or a core rule (10 forks, 2/class:
  Breacher/Juggernaut, Phantom/Pathfinder, Sentinel/Headhunter, AreaDenial/Anchor, FieldSurgeon/CombatMedic).
  Append-only `Unit.Spec`, persisted + SAVETEST-guarded; offered in the barracks after perks; `specPicks` telemetry.
- **GUARDED HVT — Decapitate teeth (PROGRAM VANTAGE W4):** the HVT takes reduced (never zero) damage while a
  designated bodyguard lives within 2 tiles, so the kill is a peel-then-execute positioning puzzle (telegraphed
  shield-dome aura + "HVT GUARDED" readout). `Game.UpdateHvtGuard`, `Combat.HvtGuardReduce`.
- **HVT statline, pinnable (CROSSCUT W8):** the buff `Game.DesignateHvt` puts on a rank-and-file HVT
  (`+6 + mission` HP, `+6` aim; an ELITE keeps its own stats) now lives on `Combat.HvtHpBonusBase` /
  `HvtHpBonusPerMission` / `HvtAimBonus` so a measured round can pin it — `SIGHTLINE_HVTBUFF`,
  `SIGHTLINE_HVTDEPTH`, `SIGHTLINE_HVTAIM`, all default-identical to the pre-W8 arithmetic.
  `SIGHTLINE_HVTTEST` pins the selection rule, the ELITE exemption, the magnitudes and the defaults.
- **AUDIO + LIGHT polish (PROGRAM VANTAGE W3):** transient additive muzzle/impact lights (bloom haloes them),
  tracer/grenade arc trails, damage-number arc+punch, audio pan/pitch, + a sample-asset loader (assets/sfx,
  assets/music tried first; procedural synth fallback) so real CC0 audio can drop in with no call-site changes.
- **RENEWABLE ABILITY ECONOMY (PROGRAM VANGUARD W2):** class signature verbs (Mark/Grapple/Slipstream/Suppress/
  Heal) are no longer 1-charge-per-mission — they run on a per-unit COOLDOWN (`Unit.AbilityCd`, ticked at the
  unit's `BeginTurn`; Heal/Slipstream 3, Mark/Pin/Grapple 2), so using your verb is a recurring per-turn decision.
  Transient (not persisted); HUD shows `(N)` cooldown. `SIGHTLINE_CDTEST`.
- **SIEGE/BOMBARD artillery (VANGUARD W3):** a telegraphed disruptor enemy that demands a NON-SHOOT response —
  it charges a 3×3 strike, shows the danger zone for your whole next turn, then detonates cover-ignoring AoE unless
  you relocate / break LoS / kill it. m3+, 1/mission cap. (`Unit.ChargeTurns`, `Ai.BestSiege`, `Game.TickSiegeStrikes/
  DetonateSiege`, `Renderer.DrawSiegeZones`; `SIGHTLINE_SIEGETEST`/`SIGHTLINE_SIEGE`.)
- **FIELD EVENTS (VANGUARD W4; +7 FULCRUM FUL-10):** roguelike "?" nodes on the campaign map — a situation +
  2-3 trade-off choices that mutate persistent run state (17 events, every choice a trade-off/gamble), so runs
  branch and feel different. The FUL-10 seven cross salvage/scar/veteran/faction/heat via six new outcome kinds
  (GrantScar/CureScar/Salvage/GrantPrep/RankKills/ReleaseSoldier; seeded ChancePct arms ride GambleSucceeds —
  reload-stable); event salvage pends in `Run.PendingSalvageReward` and pays at run end (win or loss).
  `NodeKind.Event` (append-only), `src/Events.cs`, `Hud.DrawEventScreen`; deterministic+save-safe;
  `SIGHTLINE_EVENTTEST`; `SIGHTLINE_EVENTID=<id>` pins the staged screenshot event. The keys 1, 2, 3 answer the card.
  **An event is on the way to a mission** (`Run.MapRule` 6, campaigns begun since; `SIGHTLINE_EVENTFIGHT=0`: new ones as before): choosing the
  node opens the situation, then the barracks again (who goes may change), and the only way on is the battle of the same node, a plain one whose
  pay is 12 less. So every run is 10 missions. The node is an event with a battle at its shoulder, `EVENT > HACK`; its card says why it pays what
  it pays, the event card names the mission and its pay, and after the answer the node is that mission. What an answer costs may come out of that
  pay (`3 out of the pay`), else it is `TOO DEAR`; the word beside an answer is `GAMBLE` only where something is rolled, `LASTING COST` for heat, a wound, a scar or a soldier
  given away (`Hud.ChoiceRisk`); the informant's dossier names the force ahead and what the counter-prep does to it; the WAR PROFITEER bets the pay (`Run.EventPay`, saved; the debrief says `EVENT`). Closed with
  the card open, a run comes back to the arrival at the barracks and the same event. `Game.ChooseNode`, `Run.EventAt`, `EventCatalog.PreviewOf`,
  `SIGHTLINE_EVENTWAYTEST`. Bots: `SIGHTLINE_ROUTE=noevent` goes round events; `SIGHTLINE_SHOPTELE=1` prints each answer and how many priced ones were open.
- **32 authored arenas (VANGUARD W5):** +CRUCIBLE/STEPWELL/COLONNADE/ENTRENCHED (indices 28-31), biome-themed,
  connectivity-guarded. `SIGHTLINE_MAP=<idx>` forces one.
- **BALANCE root-fixes (VANGUARD W1):** Sharpshooter aim de-domination, boss de-inversion (BERSERKER/BRUISER HP),
  Reflexes overwatch +110→+75, and revived dead choices (COMBAT STIMS/FRAG CACHE/SCAVENGER boon now real picks).
- **PER-TURN TEMPO (PROGRAM TEMPO W1):** firing no longer ends the turn — a shot is 1 action, so a soldier
  **moves-then-shoots OR shoots-then-repositions** (ducks to cover / breaks LoS — the new "where do I end up after
  firing?" bet); a 2nd shot the same turn is a rushed follow-up (SnapAim penalty), RUN&GUN is a free bonus shot,
  and a kill-refund re-enables firing for aggressive chains. The enemy AI mirrors it (a shooter caught exposed ducks
  to cover after firing). MEASURED: per-turn meaningful-choices 1.76 → 6.15 at neutral run-completion (~68%). SNAP
  retired. (`Game.IssueShoot`/`Unit.FiredThisTurn`/`Game.TryEnemyReposition`; `SIGHTLINE_SNAPTEST`.)
- **CLASS NICHES (TEMPO W2):** Sharpshooter sharpened long / punished point-blank (Sniper crit 20→14, dmg 8→7,
  harsher close RangeMod); Ranger owns close range (+4 aim, pairs with the Shotgun's close bonus); MARK is now an
  aim-only designator (squad-wide crit amp removed). Each class has a clearer niche (close/long/tanky-area/flex).
  (`Unit.RangeMod`/`Weapon.Make`/`Combat.MarkCrit`.)
- **THE SMG IS THREE GUNS (PARALLAX P19):** twelve of the twenty-two hostile archetypes carried a
  byte-identical `Weapon.Make(Smg)`, so a swarmer at eight tiles and an artillery body at one
  presented the same hit% in the shot tooltip and the incoming-fire card. `Weapon.SmgProfile` gives
  the HOSTILE half three range bands at the same WeaponKind, damage band, clip and crit — **CQB**
  `clamp((5-d)*4,-20,16)` for the four bodies whose plan is to close (HOUND / STRIKER / SCOUT /
  DRONE; kiting them is now a real counter), **STANDOFF** `clamp((9-d)*1,-8,8)` for the two that
  hold a standoff by design (MORTAR / BOMBARD; charging them is), and **STANDARD** — the shipped
  curve, byte-for-byte — for the other six and for every player weapon. `Ai.cs`'s kite-to-ideal-range
  term reads the same `RangeMod`, so both sides price distance off one function.
  (`Mission.SmgProfileFor`; `SIGHTLINE_ROSTERTEST`; `SIGHTLINE_ROSTERID=0` restores the monoculture.)
- **MISSION-STATIC LIFECYCLE (TEMPO W4):** the 5 per-mission `Combat` statics (RunBoons/AllUnits/MissionFaction/
  PrepFaction/PressureAim) are owned by `Combat.BeginMission/EndMission/EndRun` (one set + one clear per lifecycle),
  replacing ~14 scattered defensive resets — stale-static bleed is now structurally impossible.
- **VISUAL IDENTITY LEAP (FRONTIER W1):** the board now reads by hierarchy — cover recedes (dark, low-emissive),
  live units carry a team-colored under-glow + larger figures, objectives (pulsing EVAC, amber charges/terminal)
  are 2nd-most-salient, dormant pods are clean dashed "?" rings, the floor is calmer + biome-distinct. Post-FX has
  real payoff (bright-pass bloom + board-framing vignette + per-biome grade). HUD polished (no empty LOG void,
  legible barracks roster, auto-fit action labels, one-accent top bar). (`Renderer`/`Display`/`Hud`.)
- **STRATEGIC ECONOMY (FRONTIER W2):** the requisition is a ROTATING ~5-item slate per barracks (always seats
  heal+armor; deterministic from MapSeed+Mission, not persisted) instead of a flat always-buy-armor list, and
  campaign ROUTING is now a resource decision — each node shows its **+N INTEL** reward (SUPPLY +10 economy stop /
  ELITE +14 risk-for-reward). MEASURED: fixed the dead economy + roughly doubled run-completion (15%→30%) and
  lifted the Evac/Sabotage/boss cliffs. (`Game.ShopOffer`/`Run.NodeIntel`.)
- **SUPPORT FOR ONE MISSION (`src/Support.cs`):** in the last two shops (after missions 8 and 9) a strip under the slate sells ONE of three for the next mission:
  SCOUT FLIGHT (20: every hostile on the board is marked where it stands at the landing, with its kind in words, BOSS, SIEGE, RAIDER; they walk on, and from the next turn the mark says how old it is, RAIDER -3T; needs the scan layer), SPARE LOADS (20: +1 use
  in every utility slot) and COUNTER-PREP (12, which leaves the slate there). Buying one closes the others. The last mission's cache is SUPPLIES
  (magazine, utility items and class action back for the first who steps on it short of something, no clock), for no shop comes after it. `Run.Support`, saved at the mission start.
  Over the strip: the ground it is bought for, THE FINALE: TOWER OF 5 FLOORS, or NEXT: OPEN GROUND 43x26 OR 36x22, and the biome. The card of a node on the campaign map says it too, in every act (`Game.GroundNote`).
  `SIGHTLINE_SUPPORT=0`, `SIGHTLINE_SUPPORTTEST`; `SIGHTLINE_SHOPTELE=1` prints what each shop had, cost and what of it was wanted.
- **AUDIO OVERHAUL (FRONTIER W2, blind):** richer layered procedural weapon voices (ADSR + filtered noise +
  transients), meatier hit/crit, musically-resolving stingers, fuller ambient/combat beds — still device-free-safe
  (`SIGHTLINE_AUDIOTEST`). Owner tunes audibly on a real device.
- **PERK BUILD-DEPTH (FRONTIER W3):** the deadest false-choice perks are now distinct verbs — **MOMENTUM** (kill on
  your turn refunds +1 action), **PLATING** (ablative -2 dmg/hit while ≥half HP), **OUTRUNNER** (+1 mob + move
  immune to overwatch). (`Combat.KillRefundsAction/IgnoresOverwatch`; enum stayed append-only.)
- **Anti-turtle PRESSURE CLOCK (AGENCY W1; second arm re-scoped by CONTOUR C3):** on camp-friendly objectives
  (Elim/Hack/Decapitate) a graced clock escalates after turn 4 — enemy aim creep (`Combat.PressureAim`) +
  reinforcement waves — so turtling is strictly worse than advancing. **C3: the reinforcement arm no longer
  fires on ELIMINATE**, the one objective whose win condition counts bodies, where an added body did not raise
  the price of the finish line but moved it (measured: 41% of mid-run Eliminates took a wave, ~4.1 bodies on a
  7.8-body force). The aim ramp, banner and meter are untouched, and Hack/Decapitate keep both arms.
  `Game.ClockMayReinforce`; `SIGHTLINE_KILLTREADMILL=1` restores the pre-C3 clock. `PRES` rung-pip meter in the
  top bar; `Game.PressureRungFor/UpdatePressure/SpawnReinforcements/PressureClockObjective`.
  `SIGHTLINE_PRESSURE`.
- **Visible randomness mitigation (AGENCY W1):** the shot tooltip surfaces the graze floor + streak-breaker
  (`DMG GRAZE n / min-max`, `+N STEADYING`) via `ShotOdds.GrazeFloor/StreakBonus` — missing a high-% shot reads
  as less of a betrayal. `SIGHTLINE_TOOLTIP`. **RESONANCE Q1 (D3):** the STEADYING bonus is now folded into
  `Combat.ComputeOdds` itself, so the headline HIT% *is* the roll's probability (it under-reported by up to 12
  points: displayed 66 / rolled 77.89% over 40k seeded rolls); the badge is now the explanation, not the
  disclosure of a hidden loader. Pinned by `SIGHTLINE_COMBATTEST` (`steadyNotInHit` / `steadyRollNotDisplayed`
  / `steadyLeakedToEnemy`). **Q1 (D4):** the `RUSHED 2ND SHOT` / `DOUBLE-TAP` badge is no longer gated on aim
  mode — both odds paths apply the −15 penalty, so both now explain it.
- **The end of a fight (2026-12-29):** the last blow plays out, a beat, the word (FIELD CLEARED, THE WARLORD IS DOWN, THE SQUAD IS GONE), then the sheet; 2.5 s for a
  field, 3.6 for a boss, 7.2 for a finale, 5.2 for a lost run, at ANIM SPEED 1; any key or click goes on, a bot never waits. A win sends a wave of light over the board, and in the finale the fog
  lifts and the other hostiles go out; when the last soldier falls the scan closes in on them. The closing picture holds the place of the last blow and the whole standing squad, above the word. `Game.EndMoment`, `View3D.End`, `Hud.End`, `SIGHTLINE_ENDMOMENT`, `SIGHTLINE_ENDTEST`.
  The campaign's last sheet (`Hud.DrawCampaignEnd`): who struck the boss down and where, the ten stops with the fallen under them, who came home.
- **Asked twice (2026-12-29):** a sector of the map, an unlock, DEPLOY over a saved campaign, Enter out of a shop with something left to buy (`Game.Sure`).
- **Run-end payoff (AGENCY W1):** (LAST STAND, SKIRMISH and DAILY; a campaign has its own sheet, above) rich VICTORY/RUN OVER summary card (`Hud.DrawEndScreen`) — stat slabs +
  SURVIVING SQUAD (MVP) + KIA MEMORIAL (`Run.Memorial`/`FallenRec`, not persisted) + `Fx.VictoryBurst`
  flourish on the final win. `SIGHTLINE_SUMMARY`.
- **THE ROOKIE BAR AND THE LOADOUT (power curve, steps 4 and 5):** a rookie has five verbs: FIRE, OVERWATCH (`[2]` again =
  all round, a click = one lane at +15), HUNKER, FRAG, RELOAD. SHOVE is GRAPPLE on somebody beside you, STABILIZE and DRAG are
  TEND (lift, carry, set down), VAULT and CLIMB are TRAVERSE, BRACE is a talent. Every aimed verb is a row in `Game.TargetVerbs`
  (`Game.Targeting.cs`). A soldier wears mods x1 (x2 from rank 4), utilities x1 (x2 from rank 2) and a rig; the LOADOUT board
  moves everything for free between missions and gear is lost with its owner (`Gear.cs`, `Game.Loadout.cs`). Restore flag:
  `SIGHTLINE_TRAVERSE=0`. Shots: `SIGHTLINE_LOADOUTSHOT`, `SIGHTLINE_ARMSHOT`.
- **ARMORY + meaningful ATTRITION (AGENCY W2):** spend Intel at the requisition ARMORY sub-screen to re-arm a
  soldier from their class's thematic weapon pool (`Weapon.ArmoryOptions`, `Game.DoRearm`); chosen weapon
  persists on the `Run.Squad` unit. Recruits TRICKLE (1/barracks above a floor of 3 — `Run.RecruitsPerBarracks/
  AttritionFloor`) so a wipe genuinely shrinks strength for a mission or two without death-spiralling.
  `SIGHTLINE_ARMORY`.
- **VERB abilities — every class has a TOY (AGENCY W2+W4):** **Sharpshooter MARK** (squad focus-fire designator;
  `Unit.Marked`, `Combat.MarkAim/MarkCrit`), **Assault GRAPPLE** (yank a foe out of cover; reuses `ShoveAnim` — an ADJACENT
  foe has nowhere to be pulled to, so the verb resolves as a SLAM: collision damage plus a broken stance, and
  W9 THE REPAIR stopped it damaging the GRAPPLER, which was 100% of a JUGGERNAUT's grapples;
  `SIGHTLINE_GRAPPLETEST` pins it),
  **Ranger SLIPSTREAM** (free, overwatch-immune long move; `Unit.Slipstreaming`), **Gunner SUPPRESSING FIRE**
  (AoE PIN — a foe + its neighbours can't aim/DASH next turn; `Unit.Pinned`/`ClearPins`), and **Corpsman PATCH**
  (heal adjacent ally). Append-only `AbilityKind`, save-safe; AI uses all via direct helpers (no TIMEOUT).
  `SIGHTLINE_MARK`/`SIGHTLINE_VERB2`.
- **FACTION-COUNTER PREP (AGENCY W3):** a barracks item (12 Intel) buys a one-mission counter to the upcoming
  faction (SYNDICATE→HARDENED OPTICS / LEGION→REACTIVE PLATING / WARDENS→FIELD SMOKE). `Run.PrepFaction`
  (persisted), `Combat.PrepFaction` static gated `==MissionFaction`. `SIGHTLINE_PREP`.
- **New enemies + arenas (AGENCY W3):** **LANCER** (phalanx — AI bunches into a wall, a grenade lure) +
  **HOUND** (swarmer — beelines the most-isolated soldier, spawns in pairs); pure `Ai.Plan` biases + distinct
  silhouettes. Arenas GARRISON/PINNACLE/REFINERY (Maps 27/28/29). `SIGHTLINE_CONTENT`.
- **2-column requisition grid (AGENCY W3):** the grown shop list (~10 items) now lays out as a clean 2-column
  grid in `Hud.DrawRequisition`.
- **Environmental hazards (RESONANCE W2):** explosive **barrels** on the battlefield —
  shoot one (aim over it), catch it in a grenade, or let fire reach it and it detonates
  for cover-ignoring AoE + cover demolition, chain-reacts neighbouring barrels, and leaves
  a **fire** field that denies ground + ignites anyone who steps in (`Grid.Barrel/Fire`,
  `Game.DetonateBarrel/TickHazards`, `BarrelShotAnim`, `Renderer` drum+flame, `Ai` avoidance,
  connectivity-guarded `Mission.PlaceBarrels` + `'B'` arena legend). `SIGHTLINE_HAZARDTEST`.
- **Weapon-distinct audio + stingers (RESONANCE W1):** each WeaponKind has its own firing
  voice (`Audio.PlayWeapon`); kill/lastkill/victory/lose/squadwipe `PlayStinger`s; heavier
  crit thud; device-free `Audio.SelfTest`/`SIGHTLINE_AUDIOTEST`.
- **Economy/balance (RESONANCE W1):** intel decoupled from survivor count (anti-death-spiral);
  cheaper front-loaded armor; crit-perk diminishing returns (`Combat.DampedCritStack`); heat
  aim-clamp 82->88; Sabotage relief. Measured run-completion 40% -> ~47-53%, monotonic heat ladder.
- **Full-bleed UI (Phase 4.1):** the board fills the frame (Tile 64, ~79% of the
  window, dead margins reclaimed) with the HUD floating over it — screen-anchored
  bottom bar, gradient scrims, and drop-shadowed roster/unit-card panels.
- **Encounter geometry (Phase 4.2):** sight range 9 (was 12), a staggered mid-field
  high-cover screen that breaks cross-board sightlines (procedural maps) with one open
  "risky" lane, and the pod reveal-scatter capped to a single move — so first contact
  is a deliberate approach, not a turn-1 ambush. Connectivity-guarded.
- **Alert / awareness tiers (Phase 4.3):** pods escalate Unaware ("?") -> Suspicious
  (amber "!" + pulsing ring, "CONTACT?") -> Alert (red, live foe) instead of waking
  instantly. Being spotted at range only makes a pod *suspicious* (it doesn't act/scatter);
  it confirms to Alert at the player's turn end if still in sight (no free scatter — it had
  a warning) or loses interest if the squad broke contact. Blundering in close (≤4) or any
  aggression snaps it straight to Alert with the capped reaction scatter. `Unit.AlertLevel`
  (`Active => Alert==Alert`), `Game.CheckPodActivation`/`SetPodSuspicious`/`ResolveSuspicion`.
- **Concealment + ambush (Phase 4.4):** the squad opens every mission **concealed**
  (`Game.SquadConcealed`); it scouts/repositions freely and pods can't wake by sight. The
  player picks when to break stealth (first shot/grenade/flash/pin, or stepping within
  `RevealRange` 3 of an active foe) -> `Game.BreakConcealment` springs an **ambush** (the
  breaking shot gets +20 aim/+25 crit via `Unit.FiredFromConcealment`/`Combat.AmbushAim/Crit`,
  one shot only) and wakes sighted pods; then 4.3 tiers resume. CONCEALED HUD pill + friendly
  ghost rings; "+ AMBUSH" tooltip. (`SIGHTLINE_CONCEAL`/`SIGHTLINE_CONCEALTEST`.)
- **Post-processing shader (Phase 5.2):** an embedded-GLSL post pass over the final frame
  (`Display`): soft vignette, event-reactive **bloom** (spikes on hits/kills via
  `Game.AddBloom`, decays), subtle per-biome color grade, impact chroma. Headless harness
  keeps Display OFF (byte-stable shots); `SIGHTLINE_POSTFX=1` forces it on to verify.
- **9 authored arenas** (`src/Maps.cs`): the original 6 + CROSSROADS / FOXHOLES / RIDGE
  (RIDGE is the first to use the tier-2 `=` legend). `SIGHTLINE_MAP=<index>` forces one.
- **Real font (Phase 5.3):** `assets/NotoMono-Regular.ttf` (OFL-1.1) baked via `LoadFontEx`
  (`Cfg.Font`, default-font fallback); all HUD/board text is `DrawTextEx` now. **ASCII-only is
  lifted** — non-ASCII glyphs (em-dash, curly quotes, etc.) are baked and usable.
- **Graze / partial-hit (S2-A):** a shot that misses by <=15 GRAZES (hit for min weapon
  damage, no crit) instead of a clean miss; every hit deals >=1 (`Combat.GrazeBand`,
  `ShotResult.Graze`, lighter "GRAZE" FX). Softens the output-randomness tail (DESIGN.md 3B).
- **Enemy overwatch LANES (P10 "THE HELD LANE"):** an ordinary enemy overwatch is no longer a
  360-degree watch held from wherever the unit stopped. `Ai.ChooseLane` picks one of eight compass
  axes by the APPROACH GROUND the cone would cover (the squad's move discs, filtered to tiles the
  watcher has range + line of sight to, weighted by soldier proximity), and the exec arms the
  player's own `OwFocused` + `OwDir` flag set — so the hostile takes the identical FOCUS trade:
  `+Combat.FocusOwAim` inside the lane, **blind outside it**, which is the counterplay a 360 watch
  never had. The board says so: the foe-red kill-zone wash rose to a perceptible tier and the
  cone-edge rays + chevron (PIKEMAN-only since FUL-8) draw for any focused enemy watcher.
  `Game.WatchCovers` is the single predicate behind every kill-zone surface, so a washed tile is a
  tile that genuinely draws a reaction. `SIGHTLINE_AILANE=0` restores the pre-P10 opponent;
  `SIGHTLINE_LANETEST` is the gate. **Measured balance-neutral** (n=320/rung/arm; the branch fires
  0.15-0.46% of enemy acts) — see `docs/DEVLOG.md` §THE HELD LANE.
- **Enemy AI utility items (S2-B):** SNIPER/SCOUT throw SMOKE to blind a player overwatch
  lane; BERSERKER throws FLASH to disorient a cluster; late GRUNTs get smoke. `EnemyPlan.UseItem`
  + `Ai.BestSmoke/BestFlash` + a `Game.UpdateEnemy` item branch + `Unit.EnemyItem`. Never
  splashes allies (incl. the thrower for flash), always spends the action (no TIMEOUT).
- **Streak-breaker (S4-C):** after consecutive clean misses a soldier's next shot gets a
  hidden +6/miss aim bonus (cap +12), reset on any connect (hit/graze). Composes with graze,
  hidden from the tooltip. (`Unit.ConsecutiveMisses`, in `Combat.Resolve`.)
- **Focal-point lighting (Phase 5.6):** selected unit full-bright + glow, others gently dimmed,
  signal kept full-alpha (`Renderer.DrawUnit` figure-alpha).
- **Bench / deploy short-handed (S3-A):** at the barracks a WOUNDED soldier can be benched to
  sit out the next mission (deploy 3-strong) for faster recovery (Wound -2 + full heal).
  `Unit.Benched` (persisted), `Game.ToggleBench` (wounded-only, never <1 deployable, never by
  autopilot), `SetupMission` excludes + auto-clears. Attrition now actually shrinks strength.
- **Staggered deployment (owner feedback):** spawns are no longer two parallel firing lines —
  soldiers deploy as a loose diagonal wedge (cols 0-3, `Mission.PlayerSpawns`), enemies scatter
  3-4 columns deep (per-pod `EnemyPodColOffset`, cols 14-17). Standoff preserved.
- **Auto-focus camera (owner feedback):** an opt-in pause-menu AUTO-CAM (`Display.AutoCam`,
  default OFF) smoothly zooms+pans to follow the selected/acting unit (clamped to board);
  manual pan/zoom hands control back; forced off in the harness. (Larger maps deliberately
  deferred — see DEVLOG; the formation fix targets the actual "one line" cause.)
- **Cover shape-cues (S4-B):** high cover draws a small △, low cover a — on its top face
  (subtle white, alpha ~0.19), so cover type reads by shape (colorblind-safe), not color/height.
- **Campaign-map intel hints (S4-A):** each reachable node shows a short enemy-composition
  hint (`Run.EnemyHint`: e.g. "SNIPER + DRONE", "BOSS: WARLORD", "LIGHT FORCE") + objective,
  so the branch pick is an informed choice. Deterministic per node; autopilot unaffected.
- **Procedural texturing (5.4):** biome-tinted Perlin-noise grain on floor/cover/plateaus
  (`Renderer.DrawNoiseRect` over a 128x128 `GenImagePerlinNoise` tile, lazy-init, board-origin
  anchored so there are no seams) + soft-glow particles (`Fx`). Subtle; squint test holds.
- **11 authored arenas + biome affinity:** + RUINS / THICKET; `Mission.PickLayout` softly
  prefers a biome-themed arena (50%) while keeping variety. `SIGHTLINE_MAP` still forces one.
- **AI exploits high ground (Sprint 6):** `Ai.Plan` scores `Combat.ComputeOdds` from candidate
  tiles vs the current standing spot (`OddsFrom`), so enemies seek elevation/commanding-view LoS
  when it meaningfully improves the shot — capped as a bias, archetype-tuned (SNIPER/ELITE love
  it, BERSERKER/SAPPER barely; DRONE ignores it).
- **HUD action-bar icons (Sprint 6):** each action button has a small primitive-drawn glyph
  (bullet/grenade/eye/shield/refresh/circuitry/star/canister) left of its label; icons inherit
  the button text color so disabled/selected/colorblind states all work (`Hud.DrawActionIcon`).
- **Objective + status glyphs (5.1/5.5 — shape redundancy):** a semantic icon left of the
  top-bar objective text (`Hud.DrawObjectiveIcon`: crosshair=ELIM, brackets=HACK, up-arrow=EVAC,
  diamond=ESCORT, spark=SABOTAGE, cage=RESCUE, shield=DEFEND) and a shape beside each on-unit
  status code (`Renderer.DrawStatusGlyph`: flame=burn, droplet=bleed, star=stun, swirl=dazed),
  so coded state reads by shape, not hue alone (verified in default + colorblind palettes). The
  §3.H style-guide doc locks the rule. Both inherit the role colour; primitive-drawn (no assets).
- Grid battlefield w/ high+low cover, LoS, 8-dir pathfinding (corner-cut safe).
- 2-action combat: move, dash (yellow), fire (ends turn), overwatch reaction
  fire (both sides), hunker, reload.
- Cover + flanking + %-to-hit with hover tooltip (hit/crit/dmg, FLANKED warning).
- 4 player classes (Assault/Ranger/Sharpshooter/Gunner) + 5 hostiles incl. a
  scout (SMG) and bruiser (LMG); distinct weapons.
- Enemy AI: seeks cover + line of fire, advances when blind, flanks, finishes.
- Juice: move/shot anims, muzzle+tracer, particles, floating text, shake,
  selection ring, cover shields, turn banner.
- **Procedural audio** (src/Audio.cs) for all actions; mute = M. Plus a **procedural
  music** layer — a looping ambient bed + a combat layer that crossfades by intensity
  (enemy turn / live hostiles). Blind-shipped (no audio device in the sandbox).
- **Game-feel pass:** hit-stop on impacts/kills, camera zoom-punch on kills,
  weapon recoil + target knockback.
- **THE STRIDE (2026-09-02):** a multi-tile walk is ONE motion — push-off, constant stride, brake
  (`MoveStepAnim.Seg` + a path polyline from `Game.EnqueuePath`, drawn on the predicted commit period
  so no tile boundary stalls); VAULT draws a 26 px arc over the cover with the shadow left on the
  deck; words on the board follow one rule (`View3D.Words`): the outcome of a shot is
  always said, everything else only where there is free room, neighbours' equal words once with a count.
  They also keep off every card, chip and button of the HUD (`Hud.Cards`, filled by whoever draws one) and above the line of keys; a flag with
  no free room near it is not drawn until there is.
  `SIGHTLINE_FEELTEST` gates the first two, `SIGHTLINE_WORDTEST` the words; the commit clock is untouched.
- **P25 "NOBODY HAS LOOKED" (2026-09-04) — the juice is MEASURED.** `SIGHTLINE_JUICETEST` records the
  FEEDBACK FOOTPRINT of an event on four channel classes (SEEN / HEARD / FELT / READ) plus latency,
  and gates: the six shot outcomes never step down on any weight channel and **a whiff never
  out-punches contact** (a MISS shook 2.5 against a GRAZE's 2.0 — fixed, graze is 3.0); all 23
  action-bar verb rows + MOVE are both seen and heard when committed; the 3 blast routes answer on
  the same four channels (the frag had no bloom while the barrel and the BOMBARD strike did, all
  three playing the same cue — fixed); all 9 damage routes carry the whole `KillUnit` signature; and
  the shot's beat holds (anticipation strictly before impact, the number + shake + cue ON the impact
  frame, a settle after). It cannot hear a cue, see a pixel or measure fun — `docs/DEVLOG.md` §P25.
- **Campaign meta-loop:** 6 escalating missions, one persistent squad, kills→
  promotions, between-mission barracks debrief + field-heal.
- **Branching campaign map:** the barracks shows a Slay-the-Spire-style node path
  (`Run.Map` of `MissionNode`, generated from `Run.MapSeed`); each node is a mission
  (Combat / Elite / Supply / Boss) with its own objective + risk/reward, and the player
  picks the next reachable node (`Hud.DrawCampaignMap`/`Game.ChooseNode`). Position
  persists (seed+index). Legacy RECON/STANDARD/ONSLAUGHT deploy cards remain a fallback.
- **Grenades:** AoE that ignores cover, hits both teams, destroys low cover
  (key 4, 1 charge/mission) with range/blast/arc preview. To another floor it needs an open line. The enemy AI also
  frags clustered/covered soldiers (from mission 2; never hits its own).
- **Activation pods:** enemies dormant (dimmed, "?") until a soldier sights them,
  then the pod wakes + scatters to cover ("CONTACT!"). Scouting carries risk.
  **FUL-6:** missions 3+ group the initial force into **pods of 3** (pure `Mission.PodPlan`
  greedy split — 9 -> {3,3,3}; m1-2 and the finale keep the classic pairs) that spawn as
  **visible clumps** (members anchor to the pod lead's row/column band), and **gunfire
  carries**: waking a pod puts the nearest dormant pod within 6 tiles on the telegraphed
  Suspicious track ("HEARD THE GUNS"), confirming to Alert one turn later even unseen —
  one link per wake, never chains, zero RNG. Codex LINKED ALERTS row; `SIGHTLINE_PODTEST`.
- **Acts:** winning a run opens ACT 2, a fresh run of 10 missions, mostly inside buildings: three floors in missions 1 and 2, then towers of 4 to 6. Chosen on the title (ACT row, click or Up/Down);
  heat, wins and best are kept per act, the act is saved with the run. SKIRMISH, DAILY and LAST STAND stay act 1. `src/Acts.cs`,
  `docs/ACTS.md` §4. Off: `SIGHTLINE_ACTDOOR=0`; bots: `SIGHTLINE_BOTACT=2`.
- **The march:** a click beyond this turn's reach, or on a tower's stair arrow, is an order that goes on over turns; WHOLE SQUAD (chip under the roster, or `I`) sends
  everybody. Nobody moves until END TURN, now MARCH ON, which walks this turn's part and ends the turn; Esc takes the order back for nothing; it stops by itself and says why as soon as something happens. Costs what walking costs, uses only what is
  scanned, not saved, never used by bots. A squad packed round a stair foot goes up one by one (`SIGHTLINE_MARCHPACKED=0`), a wire only seen stops nobody (`SIGHTLINE_MARCHWIRE=0`).
  Whoever has no safe way stays, is named with the reason before the click, and comes after once there is one (`SIGHTLINE_MARCHPART=0`); nobody climbs two floors ahead of half the squad (`SIGHTLINE_MARCHLANDING=0`); whoever has a task in reach keeps their way to it (`SIGHTLINE_MARCHLEAVES=0`), and if they block it for the others that is said in the same breath (`SIGHTLINE_MARCHATONCE=0`). `src/Game.March.cs`, `src/View3D.March.cs`, `docs/TOWER.md` §18; `SIGHTLINE_MARCHTEST`.
  Nobody spends the last action on the head of a stair or ladder that others have still to come up (`SIGHTLINE_MARCHHEAD=0`). On one floor a file in a narrow passage no longer waits for its own length (`SIGHTLINE_MARCHFILE=0`).
  It stops once for somebody who burns or bleeds and says what it costs and who can patch them, pauses once for somebody who burned when the order was given, and again when the next of it brings them down (`SIGHTLINE_MARCHAILS=0`).
  It says why it goes round a live wire and why a turn was slow, and the note of a new contact goes when that contact does (`SIGHTLINE_MARCHTELLS=0`). An action left over when it ends the turn reloads a gun that is half empty, and it says so (`SIGHTLINE_MARCHRELOAD=0`).
- **Objectives on another floor:** the thing itself, seen through an open hall or past the edge, takes a click like its flag (`SIGHTLINE_BODYCLICK=0`, `View3D.BodyAt`, ARRIVALTEST).
- **The freed captive follows behind:** at the start of the squad's turn it comes by itself, only where no known hostile sees it, behind the soldiers and into the zone
  after one; with nowhere safe it says STAYS BACK, two turns at most; far behind it runs two moves. Sent somewhere by hand, or told to HUNKER, it WAITS HERE until
  the squad is more than a move further off (`SIGHTLINE_LEASHHOLD=0`). A march frees the caged one only if it was sent to them (`SIGHTLINE_MARCHFREES=0`). `src/Game.Leash.cs`, `SIGHTLINE_LEASHTEST`, `SIGHTLINE_ORDERTEST`; off
  `SIGHTLINE_LEASHSAFE=0`. A march stops once for a hostile who knows nothing, and again only for news (`SIGHTLINE_MARCHCALM=0`). A walk of the march ends where the hostile comes into sight, in cover if there is some two steps on, and the foremost soldier ends their last action in cover if that costs two tiles at most (`SIGHTLINE_MARCHHALTS=0`: on to the end of the walk). A click off the board while the squad is picked says so (`SIGHTLINE_MARCHOFF=0`).
- **The blow comes first:** a pod startled out of hiding by a frag, a shot or a verb stands where it is until that has landed, and whoever is left then runs for cover.
  `src/Game.BlowFirst.cs`, `SIGHTLINE_BLOWTEST`; off `SIGHTLINE_BLOWFIRST=0`.
- **They come looking:** in a tower of four floors or more, ELIMINATE and DECAPITATE, the pods leave their posts once the squad is known and
  out of sight, and come down as far as floor 1; the section shows the floors where somebody is HEARD. `src/Game.LastLook.cs`,
  `docs/TOWER.md` §13 and §16. Off: `SIGHTLINE_EARLYLOOK=0`; from their second round on they look into every corner (`SIGHTLINE_LOOKAROUND=0`); bots that hold and wait: `SIGHTLINE_BOTHEARD=usual|random`.
- **They keep looking:** a hostile who has lost the squad walks all the way to the place it means to look at, goes elsewhere if the way is
  shut, and does not stand over a soldier who lies bleeding while the others are out of sight. The last one awake, if it is a MEDIC, shoots
  instead of mending itself for ever. `src/Game.Unstick.cs`, `SIGHTLINE_UNSTICKTEST`. Off: `SIGHTLINE_KEEPLOOKING=0`, `SIGHTLINE_LONEMEDIC=0`.
- **Run save/load:** the campaign is checkpointed to the OS user-data dir at each
  mission start (`src/SaveGame.cs`); the intro offers **CONTINUE** with the act (key C) to
  resume. The save is cleared when a run ends.
- **Mid-mission save:** in the campaign the fight is written as a turn begins, after every order, and as the turn is ended
  (`mission.sav`, `src/MissionState.cs`, `src/MissionCodec.cs`, `src/MissionSave.cs`,
  `src/Game.MissionSave.cs`). CONTINUE names the act and the place ("MISSION 5, TURN 7") and brings back the
  board, the units, what each side knows, the objective and the dice. No manual save. The other modes
  save nothing mid-fight. A new field is saved by itself or the test names it. (`SIGHTLINE_MISSIONSAVETEST`,
  `SIGHTLINE_TWINTEST`; rules and reasons in `docs/DESIGN.md` §5.1.)
- **Intel currency + requisition shop:** each cleared mission grants `Intel`
  (`Run.Intel`, persisted); the barracks opens with a REQUISITION screen to spend it
  on a medkit, +2 max HP, or a bonus perk before choosing the next deployment. The question KEEP n INTEL? stands until it is answered (`SIGHTLINE_SHOPWAITS=0`: four seconds).
- **Enemy variety:** Grunt / Scout / Bruiser / Medic plus **Sniper** (kites to range),
  **Turret** (immobile overwatch nest), **Berserker** (tanky shotgun rusher), **Drone**
  (WASP — hovers, ignores cover/elevation, beelines), **Shield** (AEGIS — full frontal
  cover that re-faces the nearest soldier each turn, must be flanked or hit from above),
  **Sapper** (BREACH — demolishes the squad's
  cover), a **named mid-boss** — which since **PARALLAX P19** belongs to the campaign map's **ELITE
  NODE** rather than to a mission number: route into an ELITE and you fight the named elite it
  advertises (BREAKER / BULWARK / WARDEN / MARSHAL, by the node's faction), and the **last fight
  before the finale** always fields one so every route still meets the content
  (`Mission.MidBossFor` + `Game.IsFinalApproach`; `SIGHTLINE_ELITEBOSS=0` restores the old
  `n == 3 || n == 5`) — and a capstone **Elite boss**
  (WARLORD) on the final mission with 2
  grenades + a one-time low-HP RAGE. Distinct AI temperaments in `Ai.Plan`; distinct glyphs.
- **Secondary objectives:** an optional per-mission bonus goal (NO LOSSES / SWIFT ≤7
  turns / CLEAN SWEEP) worth +12 intel, shown live in the HUD and reported at the
  barracks (`SecondaryKind`, `Game.RollSecondary`/`SecondaryAchieved`). (Phase 3 item 3.9.) SWIFT gives more
  than 7 turns on a long way or in a tower: `src/Game.Swift.cs`; off `SIGHTLINE_SWIFTFIT=0`.
- **Sabotage objective:** plant demolition charges on all 3 sites (`Game.SabotageSites`,
  PLANT action) to win; part of the objective rotation. (Phase 3 item 3.8.)
- **Rescue objective:** free a caged, invulnerable CAPTIVE mid-map (reach it with a
  soldier), then escort the freed asset to extraction; losing it after freeing fails the
  mission (`Game.CaptiveLocked`/`TryFreeCaptive`). (Phase 3 item 3.8.)
- **Defend objective:** hold out for 8 player turns while reinforcement waves spawn at
  the right edge each enemy turn (`Game.DefendTurns`/`SpawnDefendWave`). (Phase 3 item 3.8.)
- **Mission objectives:** Eliminate, Hack (reach the TERMINAL and hack it down,
  HACK action / key H), Evac (get the whole squad to the extraction zone), and
  **Escort** (walk a fragile gold VIP to the extraction zone alive — losing the
  VIP is a loss; the enemy AI prioritises it). Campaign objectives are dealt by a
  **hashed column plan** (FUL-9: every route gets >=1 Eliminate, >=1 Defend-or-
  Rescue, <=1 Escort; boss always Decapitate); the 8-objective rotation remains
  the SKIRMISH/offer fallback. Shown in the HUD.
- **Objective CLASS, named on the fork (CONTOUR C3):** the eight objectives split into two that end only
  when hostile bodies fall (**PITCHED** — Eliminate, Decapitate) and six that end on a task (**TASKED** —
  the rest), and on mid-run campaign nodes that split is worth 36.5 win-rate points. The campaign map now
  says which: a drawn class mark beside each reachable node's label (crossed blades / an empty tile-square —
  shapes chosen against the node-kind glyph vocabulary, colour redundant and colourblind-remapped), a
  two-entry key under the node-kind legend, a class line at the top of the node hover tooltip
  ("PITCHED - it ends when the field is clear" / "TASKED - it ends when the task is done"), and the tag on
  the legacy deploy card. Single source of truth `Run.IsKillObjective`; gate `SIGHTLINE_CLASSTEST`; shot
  hooks `SIGHTLINE_MAPHOVER` (see below) and `SIGHTLINE_MAPCOL=<n>`.
- **THE ROUTING ECONOMY — the fork is a trade (wave THE FORK PAYS):** every node's intel payout is
  `Run.NodeIntel` = a depth base (`Run.DepthBase` 12 + 4x mission) plus its price. **SUPPLY pays a
  DISCOUNT** (`SupplyDiscount` **−6**) because the full squad heal *is* its reward — it used to pay
  base+10, i.e. the lighter fight also paid more, which §3.A calls a non-decision. **ELITE keeps the
  top premium** (`ElitePremium` **+14**). **A PITCHED Combat/Elite node pays `PitchedPremium` +8** —
  C3 named the class and this prices it — and the payout row PRINTS the premium
  (`Standard force   +32 intel  (+8 PITCHED)`) on the node hover and the deploy card. START/BOSS keep
  the bare base (neither is a branch choice); EVENT pays 0 (since `Run.MapRule` 6: its task less 12). Ordering is an invariant at every depth
  and in both classes: **ELITE > COMBAT > SUPPLY**. The SUPPLY heal is now applied INSIDE
  `Run.DebriefSurvivors(fullHeal: true)`, after the fresh-wound gauge — before this wave the heal ran
  first and no soldier who finished a SUPPLY clear on their feet could ever be wounded by it.
  **New campaigns (`Run.MapRule` 5) pay by the task instead of PITCHED +8**, in SUPPLY, BATTLE and ELITE alike:
  DECAPITATE −6 · ELIMINATE and SABOTAGE −2 · HACK, STEAL and DEFEND +3 (DEFEND in act 2: −2) · RESCUE +7
  (`Run.TaskCost`, `Run.TaskPays`: what a task costs in dead and turns). Two ways on from one node that are of a kind are dealt
  tasks of different pay. The card says both: `Standard force   +31 intel  (+7 RESCUE: riskiest, longest)`. ELITE stays above every
  BATTLE; SUPPLY is below a BATTLE of the same task. Campaigns begun earlier keep their map and pay. `SIGHTLINE_TASKPAY=0`; MAPCHOICETEST.
  Gate `SIGHTLINE_FORKTEST`; rationale `docs/DESIGN.md` §5.3; measured round
  `docs/measurements/fork-pays/`.
- **Honest node hovers (`Hud.NodeHoverCard` / `NodeHoverLines`):** every string the campaign fork says
  about a node is composed by a PURE function — no draw, no mouse, no clock — so it can be asserted
  headlessly. That is what caught the EVENT node's hover printing its *sentinel* card
  (`EVENT - ELIMINATE / Standard force +0 intel` for a node with no fight at all); on maps before `Run.MapRule` 6 it reads
  `EVENT - UNKNOWN SIGNAL / No fight - so no clear intel (a battle here pays +24) / + Rewards come
  from the choice you make`. Shot staging: `SIGHTLINE_MAPHOVER=<k>` parks the cursor on the k-th
  reachable node, or name one — `supply|combat|elite|event|boss|start|pitched|tasked` — and it reports
  which node it resolved to (or that nothing matched).
- **Map variety:** procedural scatter OR a hand-authored arena (`src/Maps.cs`,
  ~80% of missions) dealt from a **per-run no-repeat deck** derived purely from
  the run's MapSeed (FUL-9: an arena never repeats within a run; the displayed
  biome's themed arena is pulled forward at reduced weight), with a connectivity
  guard so spawns/evac/terminal are always reachable. Plus **per-mission biomes**
  (`Biome`: STEEL/ARID/TUNDRA/VERDANT/ASH/VOID) that retint the floor/grid so
  each mission reads as a distinct place.
- **Elevation / high ground:** raised plateaus (`Grid.Height`) grant +15 aim /
  +10 crit firing down on lower targets AND **see over LOW cover** (negate the
  target's low cover; high cover still blocks); faux-3D platforms, height-aware
  overlays, AI seizes the high ground. Tooltip shows "+ HIGH GROUND" / "+ OVER LOW
  COVER".
- **Incoming-fire forecast** (RESONANCE T2; `Game.ComputeThreat` -> `ThreatCell[,]`,
  `Renderer.DrawThreat`, `Hud.DrawThreatCard`): for every reachable tile, how many live
  hostiles can shoot you there, the best enemy hit%, the expected post-armor damage,
  whether you would be **flanked**, and whether the tile is in a live **overwatch / BRACE**
  reaction lane. Derived from `Combat.ComputeOdds` with the mover placed on the candidate
  tile (so the read can never disagree with the shot that fires) and modelling the states
  moving clears (hunker drops, exposed-by-fire ends). Shown as a **danger meter** (1-3 bars
  = gun count, shape-redundant and colorblind-safe; intensity = best hit%; a foot-rule marks
  a flank), a **FIRE FROM WHERE THEY STAND hover card** with the detail (only hostiles in view, before they move), and a **move-path preview tinted
  by the worst danger the route crosses**. Signature-cached (rebuilds on change, ~0.3-1.1 ms,
  not per frame). Pause toggle is three-state: OFF / SIMPLE (the pre-T2 minimal tick) / FULL.
  Self-test: `SIGHTLINE_THREATTEST`; screenshots: `SIGHTLINE_THREATSHOT` (+ `SIGHTLINE_THREATPREF`).
- **UX:** squad roster strip, end-turn confirmation, mute indicator, the incoming-fire
  forecast above, **camera zoom/pan** (wheel + middle-drag, C to reset), a **keyboard tile
  cursor** (arrows/WASD + Space), and a **pause/settings menu** (Esc: display, audio, screen
  shake, threat-preview OFF/SIMPLE/FULL, abandon run).
- **Accessibility** (`src/Display.cs` + `Pal`): a **brightness** post-pass (70–130%,
  `Display.DrawBrightness`) + a **colorblind palette** toggle (`Pal.SetColorblind`, Foe→
  orange / Good→teal), both in the pause menu + persisted. (Phase 3 item 3.13.)
- **Display settings** (`src/Display.cs`): the game is laid out in 1280x800 units and drawn at
  the window's own pixels (up to x3, less when the graphics card cannot keep up), letterboxed. Pause menu offers **FULLSCREEN** (key **F11** — it was `F`, which the player
  turn also binds to FOCUS; see the keymap note in `Game.Update`) + a **WINDOW** size cycle
  (1280x800 → 3200x2000); the window is also free-resizable. Mouse is mapped back to
  virtual space via `SetMouseOffset/Scale`. At native 1280x800 windowed it draws
  directly (keeps MSAA). Settings persist to `display.json` in the user-data dir.
  Disabled in the headless harness (`Display.Init(!(shot||autoplay))`) so screenshots
  stay byte-identical.
- **Wounds & attrition:** survivors that end a mission badly hurt carry a temporary
  `Unit.Wound` (−12 aim, −1 mobility, half HP at most unless a SUPPLY node healed them; 1 at half HP, 2 at a quarter, 3 after going down). It does not heal in the
  field, and whoever went down brings a 3 home whoever stood them up (`SIGHTLINE_DOWNSTAYS=0`; a FIELD SURGEON's patch does what a mission of rest does, once a mission for each wound): a mission on the bench takes 2 off, a FIELD MEDKIT all of it for 6 intel plus a fifth of a plain mission's pay (half the heat bonus counted)
  per step (`src/Wounds.cs`). The shop says who is hurt and whether they go, the medkit lists everybody with the price
  and the rest they need. `SIGHTLINE_WOUNDSTAY=0`, `SIGHTLINE_WOUNDHP=0`, `SIGHTLINE_TREATSHARE=0` (percent), STAKESTEST; `SIGHTLINE_STAKESTELE=1` prints a line a barracks visit.
- **The slate is re-rolled for intel:** 6, then 4 more each time in one visit. `SIGHTLINE_REROLL=salvage` restores the 5 salvage.
  Where a SUPPLY heal gave nobody a point of HP, the first one is free (`SIGHTLINE_SUPPLYGIFT=0`).
- **Soldier identity (nicknames / traits / bonds):** veterans earn FEATS in combat —
  a multi-kill turn, a clutch kill while bloodied, avenging a fallen squadmate, or
  surviving near death — which resolve at the barracks into permanent **traits**
  (KILLER INSTINCT / COLD BLOOD / VENGEFUL / IRON WILL; `Unit.Traits`, read in
  `Combat.ComputeOdds`) plus a one-time **nickname** (`Unit.FullName` → `NAME "NICK"`).
  Two soldiers who survive 3 missions together forge a **bond** (`Unit.Bonds`,
  +10 aim while adjacent). Dossier + roster surface all of it; persisted in the save.
  (Phase 3 item 3.2.)
- **Destructible cover:** cover tiles have HP (`Grid.CoverHp`); grenades crack
  High→Low→gone in the blast and LMG/shotgun fire chews a hit target's frontal cover
  (`Game.TryChipCover`), with a cracked renderer state. (Phase 3 item 3.6a.)
- **2nd elevation tier:** `Grid.Height` goes to level 2; high ground is relative, and a
  **commanding 2-tier advantage** sees over the target's HIGH cover (negates it + targets
  through it via the `HasLineOfSight(...,overHighCover)` overload). Taller faux-3D render;
  `=` map legend; a procedural tier-2 redoubt on missions 4+. (Phase 3 item 3.6b.)
- **Utility items:** a second throwable slot beyond grenades (`Unit.Item`, 1 charge/
  mission, by class; key **6**): **SMOKE** (a 3x3 `Grid.Smoke` cloud that blocks LoS +
  overwatch for 3 turns, `SmokeAnim`/`Renderer.DrawSmoke`), **FLASH** (`FlashAnim` AoE
  that Disorients both teams + breaks overwatch), **BARRICADE** (drop a LowCover tile).
  Ranger/Sharpshooter carry smoke, Assault a flash, Gunner a barricade.
- **Status effects:** transient per-mission `Unit.Statuses` — **Burning** (DoT at turn
  start), **Bleed** (DoT per step), **Stun** (lose an action), **Disoriented** (−aim, no
  overwatch). Ticked in `Game.TickStatuses` (DoT via `Game.EnvDamage`), read in
  `Combat.ComputeOdds`/`DoOverwatch`; on-unit BRN/BLD/STN/DAZ codes. Grenade survivors
  catch fire (live source); the rest get their sources in 3.4/3.7. (Phase 3 item 3.5.)
- **Death feedback:** a fallen soldier gets a prominent `KIA  NAME "NICK"` stamp
  (`Fx.Stamp`) + a red screen death-flash (`Game.DeathFlash`) and is listed at the top
  of the barracks debrief; the mission-deciding blow (last hostile / wipe / lost VIP,
  `Game.IsMissionEndingKill`) lingers in a slow-mo kill-cam. **THE BEAT (2026-09-03) made
  that sentence true**: until then the "kill-cam" was a hard 0.4 s `HitStop` freeze during which
  `Game.Update` returned before `Fx.Update`, and the zoom-punch — decayed above that return —
  spent itself inside the freeze (1% left when the freeze lifted). Now the deciding death arms
  `Game.KillCamWindow` (0.45 s) during which the presentation clock (`Game.TimeScale`: Fx, the
  anim pump, unit flinch/recoil, scorch fade) runs at `KillCamScale` = 0.25 and the zoom is HELD.
  Under AutoPlay the old freeze is kept so frame counts do not move. `SIGHTLINE_FEELTEST` leg d.
  (Phase 3 item 3.11.)
- **THE BEAT — three beats that were claimed but not built (2026-09-03):** (1) the kill-cam above;
  (2) an overwatch REACTION has its own beat — `ShotAnim.Reaction` (set for two programs, read by
  nothing) now winds up 0.26 s instead of 0.10 with a 0.06 s snap-freeze, a larger team-tinted
  reticle on the MOVER, a flash and a flinch, and its own `react` cue (a descending snap; SETTING
  overwatch keeps the rising `over`); plain shots and the AutoPlay path are unchanged (FEELTEST
  leg e); (3) five cues for beats that borrowed one: `boom` (grenade / barrel / siege strike —
  was `crit`+`death`; incendiary plays it 6 dB down), `flash` (flashbang — was `crit`), `smoke`
  (smoke grenade — was `hunker`), `heal` (medic PATCH/REVIVE, STABILIZE, `HealAnim` — was
  `reload`), `react`. All file-first (`assets/sfx/<id>.ogg`), listed on AUDIO CHECK, measured by
  AUDIOGATE (a `boom+death+st_kill` stack row). `Audio.Play` gained a downward-only `gainDb`.
- **THE CUE MAP — one meaning, one cue (2026-09-03, part B of THE BEAT):** `src/Audio.CueMap.cs`
  adds `Audio.GameEvent` (14 beats) and `Audio.CueFor`, the single place that decides what a beat
  sounds like; `SIGHTLINE_CUETEST` asserts the table is **injective**, so two meanings physically
  cannot share a sound. Eight recipes for meanings that were sharing one: **`alert`** (a pod wakes
  / CONTACT — was `over`, the overwatch chime), **`alarm`** (reinforcements / the pressure clock /
  ARTILLERY INCOMING — was `turn`), **`ambush`** (squad concealment breaks — was `turn`),
  **`ability`** (a class verb / MOMENTUM — was
  `reload`), **`tick`** (HACK / CHARGE SET / INTEL — was `reload`), **`ui_ok`** /
  **`ui_no`** (a purchase confirmed / refused — were `hit` and `miss`, i.e. gunfire), and
  **`turn_enemy`** (the round passing to the opponent — was `turn`, identical to the player's).
  `Game.ShowBanner(text, enemy, cue)` gives each of ~30 banners its own beat and routes every
  `enemy:true` banner through the **SFX** fader (`Audio.PlayFoe` / `Audio.BusOf`), so pulling UI
  volume down no longer silences the opponent's tells. CONTACT? is CONTACT! at −5 dB. 36 cues,
  all file-first, AUDIOGATE spread 11.0 dB with a `w_rifle+hit+alert pod wake` stack row.
- **AUDIO CHECK scrolls (THE CUE MAP):** at 36 cues the derived row pitch hit its 16 px floor and
  the listing overran the BACK button, so the table scrolls (wheel / Up / Down, with a thumb in
  the gutter). New **THREAT** group (`alert` / `alarm` / `ambush` / `turn_enemy`); `ability` /
  `tick` / `ui_ok` / `ui_no` joined UI. `Hud.AudTableMetrics` is a pure function shared by the
  draw and by AUDITIONTEST's new **vertical**-fit leg — rows outside the band issue no draw call
  at all, because FITTEST audits draw calls and not pixels.
- **Recruits:** the barracks backfills empty squad slots with fresh rookies
  (`Mission.MakeRecruit`, `Run.DebriefSurvivors`) so casualties don't death-spiral.
- **THE RANK TRACK (December 2026, `docs/POWER-CURVE.md`):** ranks are earned with XP for the mission, not for kills
  (`Xp` in `Game.Xp.cs`), and each rank gives one thing (`Run.RankTrack.cs`):
  SQUADDIE the class's signature verb, CORPORAL the fork (chosen before any perk), LIEUTENANT, MAJOR and COLONEL a perk,
  one of three; at most four perks a soldier. SERGEANT gives a second verb, CAPTAIN the capstone. `SIGHTLINE_RANKTRACK=0` restores a
  perk on every rank. `SIGHTLINE_XPTEST`, `SIGHTLINE_RANKTEST`, screenshot hook `SIGHTLINE_DEBRIEFSHOT=<mission>[:shop|pick]`.
  The next entry describes the old track.
- **Perk-based promotions:** each rank-up is a pick-1-of-2 perk choice in the
  barracks (`Perk`/`Unit.Perks`/`PerkDef`, `Run.PendingPerks`, `Hud.DrawPerkChooser`).
  13 perks (LockOn/Hardened/Reflexes/Bandolier/CloseQuarters/Marksman/Deadeye/Tank/
  Sprinter/Adrenal + S7 **Executioner** +crit vs ½-HP / **Guardian** +overwatch aim /
  **CoolHeaded** divert incoming aim + TEMPO W5 **Skirmisher** (post-fire move ignores
  overwatch) / **Gunslinger** (full-aim double-tap)) make each soldier a build; autopilot
  auto-picks. New perks must be added to a `Run.ClassLine` to actually surface in offers.
- **Second verbs (SERGEANT, one of two, key 7, on a cooldown) and capstones (CAPTAIN, key 8, one use a mission):** rows of
  `Upgrades.All`, buttons and previews in `Game.ClassVerbs.cs`, bot prices in `Game.BotClassVerbs.cs`, `SIGHTLINE_UPOFF=CODE` each.
  ASSAULT: BREACH opens cover or a wall and dazes whoever is beside it, RUN & GUN is one more action for one shot; FURY makes three
  kills pay their action back. RANGER: FLUSH sends a foe running through the squad's overwatch, SHADOW is two turns unseen and an
  ambush; SCYTHE is a dash that shoots three foes it passes. SHARPSHOOTER: PIERCE goes through everything on the line but a hill, KILL LANE
  reacts twice; CERTAIN SHOT hits and crits any foe in view. GUNNER: SWEEP shoots four in a cone, DIG IN is a watch, armour and
  cover for the neighbours; FINAL FIRE reacts until the clip is empty. CORPSMAN: SURGE gives a mate an action and an attack, SCAN
  PULSE shows nine tiles through walls; MASS TRIAGE heals four tiles round and stands the downed up. Test: `SIGHTLINE_CLASSVERBTEST`.
  A PIERCE in hand whose line runs over ground out of sight says so over the bar, whether anybody stands there or not (`Game.LineNote`, `src/Game.Reach.cs`; picture: `SIGHTLINE_STAGE=lance`).
  Why a foe is refused is written clear of the lines over the bar. Test of both: `SIGHTLINE_REACHTEST`. What the two long verbs hit, how far off and through how many walls, and every hostile shot from
  out of sight: the `REACHTELE` line a mission under `SIGHTLINE_AITELE=1` (`src/Game.ReachTelemetry.cs`). A limit on the walls was measured and did not ship: `docs/measurements/reach92/`.
- **Answer pods (`Mission.Answers.cs`, rules in `Game.Answers.cs`):** from mission 3 one pod, from mission 7 two, on every BATTLE and
  ELITE node before the finale. SHIELD WALL covers its pod from the front within 2 tiles; GUN BATTERY shells what its spotter sees, those who stood
  still first; HOUND PACK takes an action from a soldier hit with no mate within 2 tiles; AID STATION keeps each body on 1 HP once (the shot card then says KEPT ON 1 HP, not DIES)
  while its medic sees it; SNIPER NEST locks on and then does not miss. Named on the node card, in the briefing, at first sight and
  on the hover card. Frags, scans and barrels say that they are loud. Off: `SIGHTLINE_ANSWERS=0`, `SIGHTLINE_STATBUMP=1`. One kind
  everywhere: `SIGHTLINE_ANSWER=<kind>`. Test `SIGHTLINE_ANSWERTEST`, pictures `SIGHTLINE_ANSWERSHOT`, squad power `SIGHTLINE_POWERTEST=1` on a batch.
- **Pieces that work together (`Synergy.All`, rules in `Game.Synergies.cs`):** WILDFIRE (INCENDIARY ROUNDS or the INCENDIARY utility
  burn; PYRE, WILDFIRE, PYROMANIACS pay), WOLF PACK (MARK, TRACER ROUNDS mark; PACK HUNT, RELAY, HEADHUNTER pay), KILL BOX (SUPPRESS,
  LEAD STORM pin; KILL BOX, BREAKER pay), HAMMER AND ANVIL (watches and FLUSH; VOLLEY, FERVOR, RECLAIMER pay; FERVOR, GUARDIAN, SENTINEL and REFLEXES count for the reaction itself and never for an aimed shot after it, `SIGHTLINE_REACTLASTS=1`), GHOST (SHADOW,
  PHANTOM, SUPPRESSOR and VANISH, FIRST STRIKE on one soldier). An offer card says WORKS WITH what the squad owns; talents, doctrines and the
  shop's gear seat lean towards a partner (`SIGHTLINE_LEAD=0` = off) and a doctrine of this set is only offered to a squad that has
  one. `SIGHTLINE_UPOFF=IRD,TRC,PYE,RLY,LDS,VNS,WLD,PKH,KBX,VLY` = all off. Test `SIGHTLINE_SYNERGYTEST`, pictures
  `SIGHTLINE_SYNSHOT=perk|spec|boon|shop|aim|fire|pack|relay|box|volley|vanish[:frames]`, a run that starts with pieces `SIGHTLINE_STARTKIT=PKH,TRC`.
- **Specialists (`Specialist.cs`):** every upgrade belongs to one or two lines (its tags: KILL, ARMOR, WATCH, MARK...). Four of one line make
  a soldier a SPECIALIST (+2 damage a shot, 1 less damage a hit), seven a MASTER (twice that). Perks, fork, abilities, mods and rig count, the
  two pockets do not; doctrines count for everyone who has something of their line, but make up at most half of it (one for each piece of the
  soldier's own; `SIGHTLINE_LINEHALF=0` = all of them). The offer cards count it (`KILL 3/4`, green on the card that
  makes one), so do the debrief row, the dossier, the loadout tip, the aim card and the manual. KILL has four doctrines, WATCH five and ARMOR two (it was six, four and none): what heals or protects counts for
  ARMOR, what bleeds a mover for WATCH, TERROR for PIN (`SIGHTLINE_DOCLINES=0` = the table before); BIPOD, AREA DENIAL and LEAD STORM count for
  WATCH too (`SIGHTLINE_HOLDLINES=0`). A MASTER at six pieces: `SIGHTLINE_SPECIALIST=4,6:2:1`. Off: `=0`; test
  `SIGHTLINE_SPECIALISTTEST`; who is what on a batch: `SIGHTLINE_LINETELE=1`; pictures `SIGHTLINE_SYNSHOT=perk:line|boon:line|perk:half|boon:half|perk:hold|boon:hold|fork:hold|line`.
- **Armor has a limit:** a soldier's armor takes at most 3 off a hit, all sources together (crit padding, DIG IN and counter-prep come on top).
  Off: `SIGHTLINE_ARMORCAP=99`.
- **What armor keeps off,** mission by mission: `SIGHTLINE_ARMORTELE=1` with `SIGHTLINE_LINETELE=1`. Pieces that count for their line and do nothing: `SIGHTLINE_UPIDLE=JUG,ANC,...`.
- **FORTIFIED and RAPID DEPLOY are no longer offered** (draft or barracks); a save that owns them keeps them.
- **The campaign's shape:** missions 3 to 6 field a quarter fewer hostiles, and from mission 7 every hostile has more HP (+5, +7, +9, +12;
  the briefing says so, "HARDENED"). Campaign only, same on every heat. Off: `SIGHTLINE_LATE=0`; other values `=percent:hp,hp,hp,hp`. Act 2 adds 1, 1, 2, 2 less (`SIGHTLINE_ACT2LATE=0`: as much as act 1).
  The HP before the next two rules: `SIGHTLINE_LATE=25:7,9,12,15`.
- **Return fire:** from mission 3 a pod that has not fired yet answers the first of its number to fall in the squad's turn: one mate who sees
  a soldier shoots at once, at whoever did it if they can be hit. Once a pod, in an ambush too; not pinned, dazed or broken ones, not a boss. The shot card
  says "IF IT FALLS: a mate may shoot one of you" when a mate in sight could; a frag, PIERCE, SWEEP, SCYTHE or CERTAIN SHOT in hand says it in red, if it can kill. A barrel shot at, fire and a fall are not answered. `src/Game.ReturnFire.cs`; off `SIGHTLINE_RETURNFIRE=0`, or the first mission it holds in.
  **From heat 2 and mission 5** a pod answers a loss once a turn, also after it has fired; **from heat 4** two mates answer every loss, each once a turn. The briefing says so
  (THEY SHOOT BACK), the shot card says "two mates may shoot back". What they do in their own turn stays free of it: a kill on your watch is not answered.
- **The rest are coming:** outside towers, missions 3 to 9: once the squad is known and five hostiles or fewer stand, those who still sleep are told where
  it was seen or heard, and come. A banner says so as the squad's turn begins, and they set out only when that turn ends (`SIGHTLINE_RALLYWARN=0`: told and acting in one turn, the banner after it). `src/Game.Rally.cs`; off `SIGHTLINE_RALLY=0`. Test of both: `SIGHTLINE_RETURNTEST`.
  Per mission on a batch: `SIGHTLINE_AITELE=1`, the FTELE lines (danger, last turn of it, awake, refunds).
- **Bots that plan:** `SIGHTLINE_BOTBUILD=focus` follows a soldier's longest line (`SIGHTLINE_BOTLINES=0` = the older bot, which weighs shared tags);
  `SIGHTLINE_BOTPLAN=CODE,CODE` wants named pieces first; `SIGHTLINE_BOTFEED=CLASS` lets the best soldier of a class act first and take gear first; `SIGHTLINE_BOTRANDOM=doctrine,perk,fork,verb,shop` rolls dice for those choices only;
  `SIGHTLINE_OUT=CODE,CODE` takes rows out of every offer. `SIGHTLINE_POWERHP=12` gives POWERTEST's eight hostiles more HP,
  which a late squad needs to show a difference.
- **Class signature abilities:** each class has one on key **5**: GRAPPLE, SLIPSTREAM, MARK, SUPPRESSING FIRE, PATCH (see VERB abilities above).
  `AbilityKind`/`Unit.Ability`/`Game.DoAbility`/`Game.CanAbility`.
- Full HUD + intro/barracks/win/lose; per-mission generator (scaled by mission #).
- Text is **currently** ASCII-only (default Raylib font renders other glyphs as `?`); a
  small committed/generated font (ROADMAP Phase 5.3) lifts this — not a permanent rule.

---


## PROGRAM COUNTERPLAY additions

- **Cross-run VETERAN reserve — RETIRED by P65 (owner, 2026-10-01: soldiers retire after one run).**
  Off by default; `SIGHTLINE_VETERANS=1` restores everything below. Promoted survivors (Rank≥1) of a finished run retire into a persistent
  reserve (`meta.json`, append-only `UnitDto` list, dedup-by-name, capped 12 most-storied). A new run's DRAFT
  recalls up to 2 as gold "VETERAN" cards carrying their full rank/perks/traits/spec/scars/nickname; the rest
  are fresh recruits. WAR ROOM shows `VETERANS n/12`. `SaveGame.LoadVeterans/EnshrineVeterans`,
  `Run.GenerateDraftPool(veterans)`, `Game.AwardMetaRunEnd`. Save-safe + NoPersist-gated. `SIGHTLINE_VETTEST`.
- **Focused (cone) overwatch.** A click while OVERWATCH is armed watches one 90° lane toward that tile: it reacts only inside the cone but at +15 aim, `[2]` again
  watches all round. The cone gates both the reaction (`Game.OnUnitEnteredTile`) and the AI's `PlayerOverwatchTiles` via `Game.InOwCone`, so the enemy AI
  reads and can exploit the blind zone. `SIGHTLINE_OWTEST` / `SIGHTLINE_FOCUSOW`.
- **Biome visual identity** pushed above the squint-test floor (per-biome floor/signature/ambient/grade), plus
  legible dormant pods (slate ring + ?/! glyph) and a punchier enemy-intent reticle/carets.
- **3 new authored arenas** — CAUSEWAY (tier-1 land-bridge chokepoint), REDANS (diagonal sawtooth gauntlet),
  DONJON (walled tier-2 keep with a gated ramp). Arena pool 32→35.
- **Game.cs sliced** into `Game.Autopilot.cs` (balance/smoke AI) + `Game.Harness.cs` (Debug/SelfTest hooks) —
  behaviour-neutral, 7648→4707 lines.

### COUNTERPLAY follow-up (content variety)
- **Perks (16→19):** VANTAGE (+crit on high ground), BREAKER (+crit vs suppressed/pinned), SIEGEBREAKER
  (+aim vs hunkered) — situational, orthogonal to the HP/cover crit axes.
- **Enemies (→19 archetypes):** STRIKER "WRAITH" (fast overwatch-discounting flanker; body-block or focus it)
  and SCREENER "HAZE" (back-line zoner smoking your firing lane; reposition or kill it first). Both in the Codex.

## PROGRAM UNDERTOW additions (interrupt economy + morale + de-drag + board depth)
- **BRACE (a talent):** whoever has it holds a DISRUPTING overwatch: a hit STAGGERS the mover, which loses its remaining actions this turn,
  for reduced, non-crit damage. (`Unit.OwBrace`, `ShotAnim.Stagger`; `SIGHTLINE_STAGGERTEST`.)
- **PIKEMAN "SARISSA" — the enemy-side BRACE (FUL-8):** a Wardens lane-holder (10% m2+ faction slot;
  ~3% default-cascade m3+ tail) that plants a braced focus cone over a movement lane and STAGGERS the
  first soldier through — halved, no-crit damage via the IDENTICAL team-symmetric reaction path, so it
  teaches the player's own BRACE by mirroring it. Foe-red cone wash + edge rays + chevron reuse the
  player's gold FOCUS vocabulary; the enemy threat wash is cone-truth-gated; the STAGGERED pop colors
  by victim team. Counters: kill it, stagger it back, FLASH/SHOVE it, rout its pod, smoke/LoS-break
  the lane, walk outside the 90° cone, or feed it ONE cheap step (one reaction/round). The autopilot
  prices live lanes at +18 TileExposure and routes around them. (`Ai.Plan` PIKEMAN branch,
  `Game.InEnemyBraceLane`; `SIGHTLINE_PIKETEST` / `SIGHTLINE_PIKESHOT`; codex row SARISSA.)
- **Enemy pod MORALE / ROUT:** pods carry shared morale; killed down to ≤ half their spawn strength, the survivors
  BREAK and ROUT for ~2 turns — flee toward their own edge, drop overwatch, and shoot wild (−18 aim) — then rally.
  Focus-firing a pod down is a genuine comeback: the second kill panics the pod. Green "ROUT" tag + "POD ROUTED"
  banner. (`Unit.Routed`, `Game.BreakPodMorale`; `SIGHTLINE_MORALETEST`.) **FUL-6:** pods of 3 (m3+) give the
  arc its full staging — kill 1 of 3 flags WAVERING, kill 2 breaks the survivor — and **LAST STAND waves join
  morale**: each wave's landed bodies split into sub-pods (ids 100+, `_podOrig`-sealed), so routs play mid-stand
  (the injected deep-wave ELITE stays morale-exempt); TERROR is live in endless boon offers again.
- **Sequenced enemy coordination:** setup verbs (SAPPER breach / STRIKER + adjacent shove) act BEFORE the finishers,
  and the squad's shared focus is recomputed live per unit — so a shove/breach that exposes a soldier redirects the
  pod onto that opening the same turn (setup-then-collapse). Advisory-only, TIMEOUT-safe. (`Game.IsSetupUnit` + a
  per-unit `PlanEnemySquad` recompute; AITEST-covered.)
- **BOARD / CALL EVAC (P62, big boards only):** in the campaign on a board larger than 18x11, an
  EVAC / ESCORT / RESCUE mission ends only by extraction. BOARD [J] takes a soldier in the zone off the
  field; the mission never ends on its own while anyone alive is on the ground; CALL EVAC [Z] (once one
  is aboard, or everybody is in the zone, and the asset is secured) wins with the boarded and the in-zone, and anyone else is left
  behind and dies. `SIGHTLINE_EXTRACTION=0` restores the old rule; `SIGHTLINE_EXTRACTIONTEST`.
- **HACK / SABOTAGE extract (P63, big boards only):** the evac stays hidden until the task is done,
  then opens on the far edge and the BOARD / CALL EVAC rules apply; killing every hostile also wins,
  and the pressure clock sends no reinforcements on these missions.
- **RESCUE = ESCORT, and an opposed withdrawal (P64, big boards only):** an ESCORT node plays as
  RESCUE (the asset is reached mid-board). Once it is freed, 1-2 alerted hostiles a turn arrive on
  the board edge of the extraction's half (never within 6 of the exit), up to 4; from heat 4 (ELITE CADRE) a freed captive draws
  pairs, up to 6. No clock
  waves and no forward beacon there. `SIGHTLINE_WITHDRAWAL=0` turns the trickle off.
- **A cleared field ends a STEAL or RESCUE (big boards):** drive in hand or captive free, nobody left and the drive's pursuer come: won at once, as HACK and SABOTAGE are.
  `src/Game.FieldClear.cs`; `SIGHTLINE_FIELDCLEAR=0`, 1 = STEAL alone. On the small board an EVAC plays as a RESCUE (`SIGHTLINE_SMALLEVAC=0`).
- **The lift for the captive (18x11 RESCUE, campaign and skirmish):** opening the cage calls it, it lands when the second turn after that begins; nobody is out before, at once with no hostile
  left. They keep both actions: run to the EVAC and wait, or stay behind the squad. Said on the order (FREES THE CAPTIVE: LOUD, LIFT 2 TURNS LATER), the banner, the top bar, the captive's card
  and the EVAC's sign. Not on big boards. `src/Game.Freed.cs`; `SIGHTLINE_SMALLLIFT=0`; `SIGHTLINE_SMALLLIFTTEST`; numbers in `docs/measurements/opening96/`. `SIGHTLINE_BOTRUSH=1`: the bot that opens it and runs.
- **COUNTER-PREP says which way on it is for:** the map comes after the shop, so its card names the tasks (`for HACK, wasted at RESCUE`); where both are of one task, or an event lies between, `wasted against anybody else` as before (`Game.PrepWhere`). Words only.
- **Heard on the way in (big boards of the campaign, not in towers):** with nobody in sight at the landing and no SCOUT FLIGHT the board shows one dashed circle (6 tiles to every side) in which
  one group stood, with its size and whether it walks; a line in the briefing says so, and that there may be others. Never an answer pod, a boss, the target, a reaction group or whoever holds the EVAC.
  Gone when one of them is seen, or after turn 3. Presentation only. `src/Game.Heard.cs`, `src/View3D.Heard.cs`; `SIGHTLINE_HEARD=0`; `SIGHTLINE_HEARDTEST`.
- **STEAL (P66):** a ninth objective. A drive sits mid-board; GRAB [H] lifts it, the same key PASSes
  it to an adjacent soldier, a carrier who goes down drops it, and it must leave through the
  extraction (the CALL is refused without it). On a big board EVAC nodes play as STEAL;
  `SIGHTLINE_OBJ=steal` forces it anywhere.
- **How a DEFEND and a DECAPITATE went (headless):** one `MODETELE` line a mission under `SIGHTLINE_AITELE=1`: hostile shots and hurt soldiers a turn, each wave's turn, edge, bodies and how many
  died without having fired, who woke the target and how far from its post it fell. `src/Game.ModeTelemetry.cs`; read it with `docs/measurements/modes90/an.py`.
- **The way out is held (STEAL and HACK, missions 4 to 9, big boards):** one of the groups waits round the EVAC, no noise and no call
  draws it off, and the squad lands nearer to the task. Nobody is added; the briefing says so. `src/Game.WayOut.cs`; `SIGHTLINE_WAYHELD=0`. On a big board up to three pieces of cover are left out where the squad lands if they would shut a soldier in or send them more than seven tiles round (`src/Game.Landing.cs`; `SIGHTLINE_LANDING=0`).
  Not in a SABOTAGE. Where one is fought (machines, groups, deaths, charges): the `KSAB` line of `SIGHTLINE_KILLTELE=1 SIGHTLINE_AITELE=1`, `src/Game.SabTelemetry.cs`.
  In a tower half of the group at the task waits at the pad on the roof, or the group that is up there anyway; a fight a floor below does not
  fetch them. `SIGHTLINE_WAYTOWER=0`; TOWER.md §22.
- **SABOTAGE, two of three and each shocks (big boards outside towers):** any two of the three machines open the way out. A charge shocks every hostile within 6 tiles, walls or not
  (one action less, worse aim, no overwatch on its next turn) and wakes the sleepers; the ring shows at a machine the squad has seen, its tiles light up for the soldier who can set it.
  Nobody is moved or added. `SIGHTLINE_SABSHOCK=0` is the old mission, `SIGHTLINE_SABNEED=3` asks for all; `SIGHTLINE_BOTSHOCK` is the bot's use of the ring; `SIGHTLINE_SABSHOCKTEST`, `src/Game.WayOut.cs`.
- **The hologram + the scan layer (P70):** the board is drawn as a LiDAR reconstruction:
  - a scan plate with returns;
  - emissive edges over translucent bodies;
  - a per-biome hologram colour set (KEY/SECOND/GROUND/GLOW) with a height ramp.

  The scan layer is on for the player: unscanned ground is not drawn, hostiles appear
  only on scanned ground or under a soldier's line of fire, and the scan resets per mission.
  `SIGHTLINE_HOLO=0` / `SIGHTLINE_DISCOVERY=0`; `SIGHTLINE_HOLOTEST`.
- **What the board draws (V1):**
  - *Structures* show their near edges only, over bodies that hide what is behind them. Each biome has
    its own high and low cover prop (`tools/props/kit.py`; STEEL's air handlers came from CAD through
    `tools/props/stl2glb.py`).
  - *Units* are a base on the tile and a plate standing over it (`View3D.Markers.cs`): squad round,
    hostile diamond, asset hexagon, class glyph inside, "?" dormant, "!" suspicious, filled when alert,
    double orange edge for a boss, gold brackets on a target. Recoil, flinch and lean move the plate. A
    click anywhere on a marker selects its unit. Contacts that left the picture leave a dashed last-seen
    mark. Markers that would lie on each other step apart sideways, the stem stays on the tile, and off the feet of whoever stands behind. A boss wears a crown. In a tower
    whoever is not on the floor in view, the street included, is a small outline without a filled foot, with an arrow up or down; what it wears is told when it is pointed at,
    and under a panel it is not drawn (the section and the arrow at the edge have it). Plates glide to a new place, they do not jump. Whoever steps out of sight before the squad's eyes leaves the mark on the tile behind which it went, not none. A last-seen mark under a panel gets a small arrow, two at most. `SIGHTLINE_MARKERTEST`.
  - *Reach* is one solid contour (one action) and one dashed (both). The tile pointed at shows cover
    shields, red where a visible hostile flanks, and lines to the visible hostiles it could shoot
    (`View3D.Reach.cs`). Ground under fire is a red plate. On scanned ground only, in a tower everywhere.
  - *Objectives* are masts with a name, on a dashed ring over unscanned ground and where higher ground hides the place (the ring takes the click), and an arrow with the
    distance past the edge of the view, in a tower of the screen (`View3D.Beacons.cs`). Signs keep 12 px between them, arrows keep off the panels.
    INTEL says STEP ON IT only under the pointer, a burning relay CUT IT and under the pointer what it costs not to; while a shove over an edge is aimed its end is the only word there; a caged captive on another floor is named by the flag alone. Type on the board is never under 12 px.
  - *A shot* draws its line, its brackets and its hit chance at the target; the card beside it stays
    clear of shooter, target and line, and shows the three largest modifiers (Shift: all).
- **Camera:** opens at 40/15 degrees, on the squad with the frame pulled toward the objective; zoomed in
  it can centre any tile. Middle-drag, Shift+arrows or (fullscreen) the screen edge pan; the tile cursor
  carries it; Tab, a roster card or C hands it back to AUTO-CAM.
- **A ten-mission run on a board curve (P67 + P68):** a campaign is 10 missions walking the tuned
  depth curve in finer steps (`Run.Pace`). Missions 1-2 are on 18x11; 3-10 are big boards sized per
  mission type (kill 30-36 wide, HACK/SABOTAGE 36-42, extraction/asset missions 40-48).
  `SIGHTLINE_RUNLENGTH=6` / `SIGHTLINE_BOARDCURVE=0` restore; `SIGHTLINE_PACETEST`.
- **ESCORT leash (de-drag):** the ESCORT VIP auto-follows the squad's forward element (`LeashVip`); it steps aside when it blocks a soldier's only way
  out, and only a watch over its way keeps it out of the zone (`src/Game.Unstick.cs`; `SIGHTLINE_BEACONTEST`).
- **Balance roots:** LockOn narrowed to a FLANK reward (was any-exposed, a superset that killed the situational
  perks); BALLISTIC PLATING de-throned from the autopilot's always-buy slot so requisition purchases spread (PLATING
  369→203 buys; dead perks Hardened/Tank 2/4 → 11/11). Plus a double-kill correctness fix that makes the
  class-lethality telemetry honest (`SIGHTLINE_DKTEST`).

## PROGRAM APEX — the top end becomes real
- (The rungs named here are the ladder before December 2026; the shipped one is THE LADDER at the end of this file.)
- **The ladder's top exists:** the heat 7-8 / IRON VETERANS zero-roster crash is fixed (a shattered command
  drafts emergency conscripts to the AttritionFloor — the rung still shrinks a surviving roster, never zeroes
  it), and heat 8 has its first measured completion (~25%, a wall not a flat). **The +1 enemy weapon damage**
  (m3+, initial force) shipped on NO QUARTER here, and **CONTOUR C1 moved it — together with coordination
  tier 2 — down to EXPOSED (rung 6)**, the rung that had been buying 2.3 points and whose own `AiTier`
  declaration could never fire. `SIGHTLINE_MIDTOOTH=0` restores both to the apex; `SIGHTLINE_MIDTOOTHTEST`
  pins the table, and the intro DIFFICULTY panel now wraps and grows so a rung's copy cannot paint off the
  card at any text scale. Heat rungs 4+ raise a data-driven **`Ai.Tier`** — from rung 6 the AI
  coordinates harder (tighter smoke discipline capped short of certainty, stronger focus/crossfire pull)
  instead of just aiming better; Tier 0 is byte-identical to the shipped constants. (`SIGHTLINE_HEATLADDERTEST`.)
- **Planner-resolver truthfulness:** the enemy planner now sees the commanding (2-tier) LoS the resolver
  already paid for — snipers/elites genuinely seek the authored `=` plateaus — and its crossfire prediction is
  pinned term-by-term to `Combat.InCrossfire`. Policy gap at h0 healed from an inverted −20 to +5. (AITEST
  legs proven to fail on reverted code.)
- **LAST STAND is a ladder:** waves 1-2 arrive at half count (opener grace); every 3rd cleared wave banks
  promotions mid-stand (perk pick-1-of-2 + spec forks via the barracks chooser, autoplay-resolvable), every
  5th offers a boon; past wave 20 the between-wave heal decays and a REAPER elite joins each wave, so deep
  stands statistically terminate. Depth median 3 → 5-6, p90 finite. (`SIGHTLINE_ENDLESSOFFER` shot hook.)
- **Escort de-dragged (12.9–15.8t → 5.8t at 96% win):** the VIP leash moves through real MoveStepAnims —
  enemy overwatch, fire and pod-wakes apply (two-pass fire avoidance; anchor = the most-forward soldier).
- **Rescue is honest:** the caged captive is truly caged (no self-rescue walking), and an abandoned cage
  (whole squad down) is a clean loss or checkpoint redeploy instead of a soft-lock — in campaign AND
  skirmish/daily. (`SIGHTLINE_RESCUETEST`.) **Overwatch resource leak fixed:** stacked watchers no longer
  spend ammo/reactions on a mover already predicted dead by earlier queued hits.
- **Content reachability:** STRIKER/LANCER/HOUND/SCREENER joined the faction rosters (stats verbatim,
  tier-gated) — they were previously unreachable in the majority of the campaign; Defend waves draw from the
  full endless roster (BOMBARD demoted, TURRET re-rolled; pressure-clock waves stay cheap); 40 callsigns with
  dedup across squad + fallen + the veteran reserve, so bond/memorial/legend records can't merge. Backfill
  recruits arrive depth-scaled ((mission-1)/2 kills, promoted at draft) so casualty runs stop compounding.
- **Persistence armor:** save/meta writes are atomic (.tmp + rename) and an unreadable file is stashed to
  .bak instead of silently wiped by the next write — the veteran reserve/salvage/hall of fame no longer sit
  one torn write from a reset. SAVETEST covers the corruption round-trip.
- **The flywheel has eyes:** the default batch spans heats {0,2,4,6,8}; `SIGHTLINE_BALANCE_ENDLESS=N`
  measures wave-depth (mean/median/p90, mode-tagged out of campaign gap math); `SIGHTLINE_VETSIM=n` prices
  the veteran-recall floor; the report adds win-rate-by-boon/spec/contract and an ENEMY COMPOSITION table;
  the greedy perk picker measures value (biased-random A/B), not slot position.
- **Presentation honesty (W9/W10, owner-feedback-driven):** the HIT number is banded by confidence (red <40 /
  amber 40-69 / green >=70) in a neutral frame; a TRUE in-shader brightness/gamma pass replaces the washing
  white quad (pause GAMMA row, persisted); the action bar sizes buttons to their labels and wraps into an
  upward tray (ellipsis structurally impossible); odds modifiers are 13px label/value rows with right-aligned
  colored numbers; the top bar reads as three aligned zones with labeled PRESSURE pips; campaign-map labels
  can't overprint; roster chips fade when they'd hide a unit.

## PROGRAM SIGNAL additions (seams, signal, stakes, economy)

- **Mode-seam integrity:** end card offers MAIN MENU beside NEW RUN (`(overwrites save)` warning
  when a checkpoint exists); draft BACK; abandon is mode-aware (campaign keeps its checkpoint —
  no LossStreak, no salvage; skirmish/daily/endless end true); LAST STAND mid-stand boon picks
  republish to combat; the daily's env seed can't leak into campaign drafts.
- **Boss identity:** capability flags (`HasShieldArc`/`HasSiege`/`HasBanner` — getters mirror Cls)
  let bosses carry signature mechanics while staying ELITE. Faction mid-bosses: Legion BREAKER
  (two-beat ENRAGED→FRENZY + rush), Syndicate BULWARK (re-facing shield arc), Wardens WARDEN
  (siege telegraph, demote-cap-exempt). Three finale kits — Legion SIEGELORD, Syndicate SPYMASTER,
  Wardens WARLORD — chosen per run by an avalanche hash of MapSeed and surfaced via EnemyHint;
  the finale's extra body is heat-gated to heat 4+. A boss or mid-boss never breaks with its pod (`src/Bosses.cs`), and
  its hits do at least 3 whatever the armor or the roll, a graze may do less (`SIGHTLINE_BOSSFLOOR=damage`, 0: down to 1; `SIGHTLINE_BOSSLEAST=0`: a low roll stays low).
  A SENTINEL is never dealt GUARDIAN, which it has built in (`SIGHTLINE_DEADPERK=1`).
  Until a mid-boss has fired, one hit cannot take it below
  half its HP: it stops there, rages and shoots back at once, unless pinned or dazed; the aim card says `9-14, holds at 15` (`Game.BossHold.cs`, `SIGHTLINE_BOSSHOLD=0`).
  Above RECRUIT a WARDEN also calls a strike on whoever hit it, which lands after the squad's next turn, and a BULWARK turns its shield (`SIGHTLINE_BOSSOPENS=0`).
  Missions 8 and 9 of act 1, above RECRUIT: at half HP it makes a stand, whether or not it has fired. A ward stops every hit until the squad's next turn (through it, if the stand was made in the hostiles' turn and a guard steps out), and two of its own
  group, one for every three soldiers standing, step out beside it; they are not on the board before, so the first half is lighter and the force the same. One nobody could
  see stepping out sits out its first turn. Briefing, card, banner and the count of hostiles left say it beforehand. `src/Game.MidStand.cs`, BOSSTEST;
  `SIGHTLINE_MIDGUARD=0`, `SIGHTLINE_MIDWARD=0` (1: the ward only for one that has not fired). `SIGHTLINE_MIDWARDLONG=0`, `SIGHTLINE_GUARDCLOSE=0` (where the guard steps out). `SIGHTLINE_MIDGUARD=0 SIGHTLINE_MIDWARD=0` is the old rule.
  Shells on the way have a framed patch, a flag that says when they land, a mark in the section picture and a word at END TURN; the cards say what a guard and the
  finale's ward let through. `src/Game.Strikes.cs`, `SIGHTLINE_STRIKETEST`.
  The first look at a mission's mid-boss has a banner with what it does and what answers it, and its card starts with the answer (`src/Game.Arrival.cs`).
  The flag of an objective takes the click for that place (outlined under the pointer), on another floor and on the soldier's own; where the soldier cannot go there this turn and can go to the ground
  behind it, or somebody stands behind it, it is seen through and the click is for that; beside the work it says PRESS [H] (`Game.FlagTakes`, `SIGHTLINE_GHOSTCLICK=0`); a floor the player chose stays when a banner is over; a step beside the caged captive says that it
  frees them. `SIGHTLINE_ARRIVALTEST`. A broken hostile that runs forbids no march (`SIGHTLINE_MARCHROUTED=0`).
  Where a banner says hostiles come from, that edge has chevrons for the turn, or that floor its mark in the section picture (`src/Game.Inbound.cs`).
  HUNKER by key or button asks for a second press.
  A click on a soldier with no actions left changes nobody's turn: their card says NO ACTIONS LEFT. END TURN asks about a freed captive only where it does not simply follow. A march onto
  ground nobody has scanned promises "4+ TURNS". In a fight one field tip a turn, none under a strike, but for RELOAD and TEND. A tip about one soldier names them.
  A tip card lies where it covers least: hostiles in view, the squad, the charges, the INTEL. A FIELD MEDKIT row says whose place the treated soldier takes, and when it buys no place.
- **What a newcomer tripped over:** a squad held back by one without actions pauses once and says whom it waits for; old burns and bleeding do not stop a march; the ring of unseen INTEL takes the click before the hill in front of it;
  a walk that ends beside the task says the work waits for the next turn; USED or IN 2 stands in the corner of a verb (`Game.WorkNextTurn`, `View3D.UnseenMarkAt`, FIRSTHOURTEST, MARCHTEST).
- **A SLIPSTREAM nobody used** comes back when that soldier watches, hunkers or the turn ends, as by Esc (`SIGHTLINE_STANCEBACK=0`). SURGE and RUN & GUN say GUN EMPTY.
- **PATCH asks whom**; BREAK COVER counts a tall piece knocked down to a low one; the shot card says BLOCKS THE STAIR, and so does the pointer before a last move ends on a stair or ladder head somebody below still needs; roster words explain themselves under the pointer.
- **Four rooms under a tall tower's roof** (VAULT, ARCHIVE, CONTROL ROOM, CELL BLOCK), never the same in two buildings running (`Run.MapRule` 4, `SIGHTLINE_VAULTS=0`, `docs/TOWER.md` 21).
- **A click on a stair in reach climbs now** (`SIGHTLINE_CLIMBNOW=0`); a turn with everybody down passes by itself.
- **The last ones hunt.** From the call on (five hostiles or fewer, the squad known, missions 3 to 9, outside towers, not in a DEFEND and not on RECRUIT) whoever is awake is told at the start of every hostile turn where the squad stands, and nobody awake stays behind; a soldier in SHADOW stays unknown, and who waits at the EVAC asleep or keeps a post stays. The briefing says it ("When 5 are left they come for you"), the banner, and the top bar as long as it holds: THE LAST ONES KNOW WHERE YOU ARE; no ring THEY WILL SEARCH HERE then. About a third fewer turns without a hostile. `Hunt()` in `src/Game.Rally.cs`; `SIGHTLINE_HUNTLAST=0`; CALLCOMESTEST; numbers in `docs/measurements/hunt94/bar.md`.
- **A called group comes** ("THE SLEEPERS ARE COMING"): it walks until it sees somebody (`SIGHTLINE_CALLCOMES=0`). Whoever was awake at the call may stay put, and who finds nobody stops: the banner says some may stay behind. The mid-boss never does: awake, wounded or with the squad lost from sight, it comes too and goes on looking (`SIGHTLINE_MIDCOMES=0`). All of this is the older rule, in force in a DEFEND, on RECRUIT and with `SIGHTLINE_HUNTLAST=0`. An option, off:
  `SIGHTLINE_CALLALL=1` makes those come too, the wounded as well, to where they last knew somebody, then to the ground the mission is about, then in a widening ring (`Game.CallKeeps`, CALLCOMESTEST).
  `SIGHTLINE_CALLTELE=1` prints who is where after the banner, `SIGHTLINE_CALLWAIT=n` lets the bots wait for them.
- **No SABOTAGE in act 2:** its towers were half empty, so new campaigns mostly have a HACK there instead; a saved one keeps its map (`Run.MapRule` 3, `SIGHTLINE_SABOTAGEOUT=0`, `docs/TOWER.md` 16).
- **A tower SABOTAGE with one pod** has its quickest hostile walking the lobby and floor 1 instead of standing at the last charge (`SIGHTLINE_LONEPOD=0`, `docs/TOWER.md` 16).
  A boss shot from out of its hearing and sight learns where from (`SIGHTLINE_SHOTTELLS=0`), and one on the way to another floor does not dig in behind
  the first full cover (`SIGHTLINE_FLOORMARCH=0`). `src/Bosses.cs`, BOSSTEST; `SIGHTLINE_BOSSTELE=1` counts what it does.
- **Morale, visible & contested:** amber WAVERS tag on pods one kill from routing (HELD BY
  BANNER when anchored); WARBRINGER banner (diamond ring, Chebyshev-4 aura: in-aura pods can't
  rout and rally twice as fast; 1/mission); CUSTODIAN walks to the terminal/blown charge and
  re-locks/re-arms one step per adjacent turn, telegraphed. Routed specialists all flee; named bosses never rout.
- **Salvage economy:** veteran recall costs 10+8×rank salvage, charged once and atomically at
  draft confirm; repeatable sinks (draft-pool re-roll 10, scar REHAB 30 with a true undo) settle via a pending ledger beside the mission-start checkpoint (quit-safe);
  MetaUnlocks: CROSS-TRAINING (sidegrade recruit weapons), QUARTERMASTER (+1 requisition slot),
  STANDING RESERVE (3rd recall slot); heat multiplies the win bounty; daily wins pay 10+heat
  once per calendar stamp with a streak counter and two achievements.
- **Pools:** boons SHOCK DOCTRINE (braced interrupts deal full damage), TERROR (routs last +2
  turns), FIELD DRILLS (every soldier gets the Ranger's TRAVERSE), PYROMANIACS (own fire +2 turns, squad
  burn-immune), FIELD STORES (utility items ×2 charges, frags not), RECLAIMER (focused-cone overwatch kills
  refund the reaction); weapon mods BIPOD (+10 aim if unmoved) and SUPPRESSOR (a suppressed shot
  wakes only the target's pod); secondaries GHOST / DEMOLITION / BOUNTY; the INTEL CACHE (an
  expiring gold diamond worth 8-10 intel, mid/far-field; supplies in the last mission, see SUPPORT).
- **Teaching layer:** FIELD CRAFT codex tab (12 code-verified rule entries + 6 status rows);
  enemy ID + behavior blurb in the aim tooltip; NEW CONTACT banners on first sightings; honest
  loss cards (CAUSE OF DEATH + counterplay tip; FIELD SUPPORT disclosure); objective/boon hover
  cards; wrapped action-bar help; roster chips collapse to an edge rail instead of garbling;
  the action bar fades when it hides a unit.
- **Strategic-layer look:** the campaign map sizes to its panel (labeled reachable nodes +
  legend), class silhouettes stamp the draft/barracks/roster/promotion screens, the intro has a
  real button hierarchy with mode captions, WAR ROOM shows per-achievement progress bars and a
  NEXT UNLOCK preview, promotion cards show soldier-specific before→after deltas, and a first
  run pre-selects a RECOMMENDED squad+boon.
- **Board reads:** high ground inherits its biome's hue; the focused-overwatch cone is clearly
  visible (wash + rays + chevron); status codes are 13px pills drawn above all bodies;
  TURRET/BRUISER/SCOUT read by ring shape; the EVAC label anchors to a real zone tile.
- **The compass (dev-facing):** CRN-paired greedy/sloppy legs over identical worlds, positional
  error injection, ACTION MIX + BY PERK/PURCHASE/ARENA tables, whole-run objective pins,
  SIGHTLINE_PAIRTEST.

## PROGRAM FULCRUM — death gets a window (FUL-7 LAST LIGHT)
- **DOWN / bleed-out:** lethal damage on a non-VIP soldier opens a **3-turn DOWN window** instead of an
  instant kill — the whole state machine enters as one guard at the top of `Game.KillUnit` (the single
  lethal seam every damage path funnels through). While down: Hp 0 but ALIVE, prone 0.6x body + pulsing
  red ground ring + a red `DOWN 3/2/1` pill (amber `STABLE` once stabilized), HP bar hidden, red roster-
  chip state, never selectable, and never targeted by enemy **direct** fire (one filter at the top of
  `Ai.Plan`, mirrored by the aim helpers + the dragged-body overwatch guard) — but **AoE stays blind**:
  a shell/frag/barrel/fire field that catches the body kills it outright (the telegraphed-weapons
  honesty valve), and **nobody goes down twice in one mission** (`WasDownedThisMission`).
- **The rescue kit:** **STABILIZE** (universal verb, key E; adjacent, 1 action, doesn't end the turn)
  freezes the timer — the soldier stays down but stops dying; the corpsman's **PATCH revives** (PatchHeal
  HP, up-but-actionless that turn; CombatMedic reach-2 and FieldSurgeon triage ride along; same Cd 3);
  **DRAG/EXTRACT carry the body** (pinned against regression); a **WON field recovers** every downed
  survivor at Hp 1 / Wound 3 + the near-death scar track ("recovered from the field - gravely wounded");
  LAST STAND's wave-clear breather revives the downed at the mend value. A bleed-out runs the FULL death
  flow — Fallen + Memorial + KIA stamp, and the honest loss card names the DOWNING archetype.
- **Honest bounds + vocabulary:** timers tick on the squad's clock (StartPlayerTurn) and UNFREEZE when no
  soldier is left standing, so an all-downed board always resolves in <= 3 turns; the soldier true-death
  pop is renamed **KIA** (DOWN now means the window) and the combat log logs `DOWN`, not `KILL`, for a
  lethal blow the soldier survives. Transient end to end — nothing persists (DTO whitelist; SAVETEST leg).
  (`Game.EnterDowned/ExpireDowned`; autopilot revive/stabilize arm + generalized
  `TryMoveToPatch` + the Evac no-corpsman freeze guard; `SIGHTLINE_DOWNTEST` (legs a-h) /
  `SIGHTLINE_DOWNSHOT` (=2 mid-rescue); codex row DOWN (BLEEDING OUT); down telemetry in the balance
  report: downs -> revived/recovered/bled-out/finished + honest save-rate + corpsman-fielded
  missions. Review round F1-F6: downed bodies exit EVERY enemy-attention seam — the squad focus
  pick, shield facing, reposition exposure — plus the honest ledger/banner/pill wording.)

## PROGRAM RESONANCE — WAVE C1 "VOICE" (the game's words)
- **Mission briefings:** a 3-line card at the start of every CAMPAIGN node, composed from data the
  game already had — the named **region** × the authored **arena's** terrain clause × the enemy
  **faction** and its real combat rule × the **objective** said in a commander's voice. Rides the
  shared FIELD TIP card chrome (Friend-blue accent) and yields the slot ABSOLUTELY to wave T1's
  lesson cards and field tips. Never hit-tested (cannot swallow a click); dismissed by any key or
  click, auto-fades after 11s, HOLDS its clock while a teaching card owns the slot (giving up after
  45s), and **clears itself the moment the combat log has an entry** — it is a pre-fight object and
  the ledger is load-bearing. Deterministic: a reloaded save briefs identically.
- **Faction dossiers + region names:** a **FACTIONS** codex tab (3rd, after ENEMIES) with a
  three-paragraph dossier per faction — who they are / **FIELD RULE** / **COUNTER** — each rule line
  interpolating the REAL `Combat` constant (`LegionCloseAim/Crit`, `WardenLongAim`, the Syndicate
  see-over-low rule) and each counter naming the real counter-prep item and capstone boss.
  `Faction.None` ("LOCAL FORCES", UNALIGNED) is documented too. The campaign map's six columns are
  now labelled with **named regions** — 64 curated, biome-true place names (8 per biome) derived
  from `MapSeed`; a run's six missions always land on six distinct biomes, so a region name can
  never repeat inside a run. Cleared/current columns read brighter than the ones ahead.
- **Soldier barks:** six beats only — first blood, a bonded squadmate going down, a pod routing, a
  clutch STABILIZE, a vendetta kill, last-soldier-standing — written into the combat log with the
  outcome tag `VOICE` (a cooler, quieter tint than every mechanical line). **Four hard rate limits:**
  never while a lesson/tip card is up, at most one per game turn, never the same speaker twice in a
  row, each beat kind at most once per mission. Ceiling six lines a mission. A beat needing a second
  name that is handed none never fires, so a bondless soldier can never draw a bond line.
- **Run epilogue:** five lines are written, two of them are on the CAMPAIGN sheet, generated
  from the numbers the card already computes — where the file closed and what fell there, the count
  of the dead, ONE death told properly (the costliest loss, named, with its region and kill count),
  what the run turned on (the archetype that did most of the killing, or the MVP), and where it
  leaves the survivors. Every slot has a non-empty fallback and every count is grammatical and true
  at every N. The dossier panels yield height to it, so a loss card with a cause line, a heat unlock
  and three achievements still lands its buttons on screen.
- **The determinism contract:** all of the above lives in `src/Voice.cs` and takes **ZERO draws from
  the shared `Util.Rng`** — regions/briefings/epilogue are pure `Util.Hash3` derivations of
  `MapSeed`; only bark variety uses a dedicated `Random` re-seeded per mission. `SIGHTLINE_VOICETEST`
  proves the separation (with a sensitivity probe so it cannot pass vacuously), asserts every
  template slot resolves, walks all four bark gates, and measures every generated string against the
  real pixel width of the chrome that draws it. `SIGHTLINE_BALANCE=10` is byte-identical to base.
  (`src/Voice.cs`; `SIGHTLINE_VOICETEST` / `SIGHTLINE_VOICEDUMP` (read the copy as prose) /
  `SIGHTLINE_SHOTONBARK` / `SIGHTLINE_CODEXTAB=2`;
  `docs/DESIGN.md` §1.1 records the pillar amendment that authorises any of it.)

## PROGRAM RESONANCE — WAVE W4 "THE SECOND AXIS" (the opening geometry becomes a variable)

- **Four deployment SHAPES**, dealt per mission from `(MapSeed, mission)` with zero extra RNG
  draws (`Mission.DeployFor`; `Mission.AppliedDeploy` is the telemetry stamp):
  - **FRONTAL** — the historical opening: squad cols 0-3, the whole force on the east edge.
  - **PINCER** — a front pair plus two flank pairs in the open rim lanes (cols 12-13,
    rows 0-1 / 9-10). Contact comes from three bearings; the fastest of the four openings.
  - **CROSSFIRE** — two dense masses on the NE and SE bearings with the middle rows empty.
  - **ENVELOP** — the **surrounded opening**: the squad deploys at board CENTRE (cols 7-10)
    and pods hold all four rims. Legal only on Eliminate, Decapitate and **Defend** (an
    objective-gate that keeps every extraction / hack / sabotage route untouched).
  Shipped mix 3/3/1/3; `SIGHTLINE_DEPLOYMIX=1,0,0,0` restores the pre-W4 all-FRONTAL board.
- **Pods field one kind of body** (`Mission.PodUniform`) — members past the pod lead reuse the
  lead's archetype roll. Three RAIDERS, not a trio of strangers; measured ladder-neutral.
- **Protective cover faces the nearest threat** on the dominant axis, whatever bearing the
  mission deployed on (reproduces the historical +1 / −1 column for a frontal opening), and
  **barrels never spawn within two tiles of a soldier's deployment tile**.
- **Decision-density instrumentation** — the `[choice-split]` report line and four JSON fields
  break `meaningful-choices` into `los-targets` / `target-choices` / `position-choices` per
  ARMED soldier-turn, and a `DEPLOYMENT GEOMETRY` block reports win / turns / density per
  opening shape. `SIGHTLINE_EXPOSURETEST` now enumerates shape x arena x objective.
- **Harness pins**: `SIGHTLINE_DEPLOY` (`frontal|pincer|crossfire|envelop`),
  `SIGHTLINE_DEPLOYMIX`, `SIGHTLINE_PODUNIFORM`, `SIGHTLINE_PODMASS`, `SIGHTLINE_RIMWAVES`,
  `SIGHTLINE_ESCORTFIX`.

## PROGRAM RESONANCE — WAVE X2 "TRUE NORTH II" (the cold opener stops ending runs)

- **THE COLD-OPENER GRACE** (`Mission.OpenerTrim`, shipped at **1**). `Game.SetupMission` has
  long ramped HEAT's escalation in over missions 1-2 ("the measured ~20% mission-1 loss, which
  hard-caps run completion"), but that grace is gated on `heat > 0`, so the BASE force met the
  coldest squad in the game with no ramp at all: **5 hostiles against 4 rookies** with no
  promotion, perk, mod or boon, each hostile carrying X1's +3 HP. The base force now gets the
  same ramp: **one body off mission 1, one off mission 2** (full trim on m1, half rounded up on
  m2, nothing from m3). `SIGHTLINE_OPENERTRIM=0` restores the pre-X2 opener exactly.
  Measured (n=40 campaigns, base `a61ef42`): mission 1 **75% → 100%** win, heat-0 run completion
  **35.0% → 57.5%**, shots-per-kill **3.22 → 3.30** (the two-hit trade is not clawed back).
- **Two more balance knobs, both default-OFF, for the next tuning wave**:
  `Mission.HostileAimTrim` (`SIGHTLINE_AIMTRIM`, flat points off every hostile's aim in the
  MakeHostile funnel — measured at **+7.5 completion per 5 points** at heat 0, with Eliminate's
  turn budget untouched) and `Mission.EnemyBaseCount` (`SIGHTLINE_ENEMYBASE`, the constant in
  `count = base + missionNum`). `Mission.HostileToughness` / `HostileDamageTrim` became static
  fields pinnable from `SIGHTLINE_TOUGH` / `SIGHTLINE_TRIM`, so one binary serves every round.

## PROGRAM RESONANCE — WAVE W4 "THE BOARD BECOMES A PLACE" (the board stops being a texture)

Rendering only; provably gameplay-inert (`PAIRTEST` byte-identical + a pinned-slot balance chunk
field-for-field identical to the branch point). Details + every number in `docs/DEVLOG.md`.

- **A wall keeps its look.** The prop on a cover tile and its turn come from the run it belongs to.
  The root is a **stable identity** (`Grid.CoverSeed`), assigned when a cover tile first exists and
  never re-derived from the live tile set, so shooting part of a wall away cannot re-roll the
  material or the footprint of what is still standing. New cover adopts the identity of a volume it
  is touching, so a deployed barricade joins the wall it is built against.
- **`SIGHTLINE_BOARDTEST`** — destroying one tile of a wall leaves a surviving tile byte-identical, on
  real frames with a pinned animation clock.
- **Shot hooks:** `SIGHTLINE_COVER=1 [+SIGHTLINE_COVERKILL=1]` (the cover-destruction A/B),
  `SIGHTLINE_MARKERS=1` (the occluded awareness-marker cases).

## PROGRAM RESONANCE — WAVE W5 "THE FIRST HOUR AND THE FRONT DOOR"

Six things a first-time player meets and the bot never can. **Balance-inert:** `PAIRTEST`
byte-identical, and a pinned-slot `SIGHTLINE_BALANCE=5` JSON field-for-field identical to the
branch point.

- **The mission-1 briefing is a PRE-FIGHT BEAT.** On a first-ever campaign run the briefing card
  could not draw at all — `BriefAllowed` requires `TutorialText == null`, the lesson strip armed
  on the same frame the card composed, and `UpdateBriefing` destroys the card the instant
  `Stats.CombatLog` fills. Measured at **0.00 s of 11 s**. The strip now arms PENDING
  (`Game.TutPending`) and opens the frame the card retires; verb staging counts the pending state
  so the action bar does not flicker whole-then-staged. `TutStepFire` gained the turn-count
  patience fallback (9) its three siblings already had.
  (`SIGHTLINE_BRIEFTEST` — the one self-test that drives the LIVE persisting path;
  `SIGHTLINE_BRIEFFIRST=0` restores the old order; `SIGHTLINE_FIRSTRUN=1` arms the strip under
  the screenshot harness so a first-ever mission 1 can be photographed.)
- **The HUD is out of the BLOOM.** `Display.RenderFrame(board, hud)` renders the board, the
  death-flash and the overlay screens' animated backdrop (`Hud.DrawBackdropLayer`, split out of
  the six screen builders) into `_target`, runs `BuildBloom` on **that**, and only then paints the
  chrome into the same target — so no plate can flood its own label, while brightness, gamma, the
  biome grade and the vignette stay uniform across the whole frame. `Hud.BackdropOwnsFrame` skips
  the in-mission chrome on the **eight** screens with an opaque backdrop — Intro, Win, Lose,
  Skirmish setup, War Room, Codex, Draft and **AUDIO CHECK**, which W5 missed and W5-FIX added
  (it drew its own backdrop from the chrome pass, so the composite added the live board's glow
  straight through it: 17,010 px brightened >20 luma against a `d350416` build, now 0).
  Main-menu TRAINING OP:
  **2.19:1 → 10.76:1** glyph-vs-plate with post-FX ON. (`SIGHTLINE_CONTRASTTEST` boots a real
  1280x800 window and reads the framebuffer back; `SIGHTLINE_HUDINFX=1` puts the chrome back in
  the bloom source and turns it red.)
- **Both end cards have a third door.** **WAR ROOM [W]** (`Hud.EndWarRoomBtn`, its own rect so a
  stale end-card rect can never alias the intro's LAST STAND), a "spend it in the WAR ROOM" line
  under the SALVAGE slab, and a **"N JOIN THE RESERVE - recallable at the next draft"** header on
  SURVIVING SQUAD with each survivor's `MetaProg.RecallCost`. `Game.EndReserve` is the DELTA of
  `SaveGame.VeteranCount()` across the award, so the card can never over-claim.
- **QUIT TO DESKTOP.** `[Q]` on the pause card (arm-then-confirm, with "you resume at the
  start of this turn", or "the current mission restarts from its start" when no turn is on disk) and on the main menu (no confirm). `Game.QuitRequested` breaks the
  frame loop; the path writes nothing, deletes nothing and leaves the save files untouched.
  (`SIGHTLINE_QUITTEST`.)
- **SETTINGS EVERYWHERE.** The pause card is also a SETTINGS card outside a fight: the main menu's
  SETTINGS door (`[O]` or Escape; `Hud.IntroSettingsBtn`) and Escape in the BARRACKS open it, titled
  SETTINGS with BACK in place of RESUME, no ABANDON row (in the barracks the checkpoint on disk is the
  start of the mission just cleared, so "CONTINUE resumes it" would be false there), QUIT TO DESKTOP kept
  with a phase- AND mode-true armed sentence (`Game.QuitWarning`, <= 46 chars so it fits the card at
  120% text size; LAST STAND / SKIRMISH / DAILY / TRAINING never write `save.json`, so theirs say what
  is actually lost). `[K]` opens the FIELD MANUAL from the barracks and from the pause card itself
  (`Game.PauseKeys`) and returns where it was opened; FIELD MANUAL / AUDIO CHECK opened from the card
  come back to the card on whichever screen opened it (`Game.SettingsCardPhase`). The intro's doors are
  one table (`Game.IntroKeys` / `IntroHit` / `ActIntro`), the card's one too (`PauseHit` / `ActPause`;
  a click on nothing disarms QUIT, as W5 had it). Leaving the requisition (`Game.ProceedFromShop`) closes
  the ARMORY, so Escape is never dead in the barracks. Every change persists through `Display`'s one
  writer, same as in-mission. Hook: `SIGHTLINE_SETTINGSTEST`; screenshots: `SIGHTLINE_SETTINGS=1`
  (alias of `SIGHTLINE_PAUSE=1`) with `SIGHTLINE_INTRO=1` / `SIGHTLINE_SHOP=1`, plus
  `SIGHTLINE_QUITARMED=1` for the armed sentence.
- **THE FRONT DOOR.** Every main-menu plate draws its label, key chip and hover caption from one
  table (`Hud.IntroDoors` + `Game.IntroKeys`), so DEPLOY SQUAD carries `[ENTER]` like every other
  door and the chip can never name a key the dispatch does not read; `Hud.LabelX` slides a label
  clear of its chip at 110/120% text size. On a cold profile (no drill seen, no save, no LAST STAND
  best) the resting caption is the TRAINING OP nudge (`Hud.ColdNudge`) instead of "ENDLESS HORDE
  SURVIVAL". The DIFFICULTY card names rung 0 **STANDARD** (26 px, like RECRUIT) and states the
  unlock rule (`Hud.HeatUnlockRule`: "WIN AT HEAT n TO UNLOCK HEAT n+1" at the earned ceiling and
  on a fresh profile's RECRUIT default; "MAX UNLOCKED: n" below it). `SIGHTLINE_KEYTABLE=1`
  prints README's controls tables from `Hud.VerbTable` + `Hud.KeyTable` + `IntroDoors` (hand-run,
  markdown only); the FIELD MANUAL's VERBS & KEYS non-verb rows are generated from the same
  `KeyTable`. Hooks: `SIGHTLINE_SETTINGSTEST` leg (E), `FITTEST` INTRO-COLD / INTRO-SAVE /
  INTRO-HEAT; screenshots: `SIGHTLINE_INTRO=1 SIGHTLINE_COLD=1 SIGHTLINE_FIRSTRUN=1
  SIGHTLINE_MOUSEPARK=100,100` (the pointer park keeps the resting caption visible), with
  `SIGHTLINE_UISCALE=<idx>` and `SIGHTLINE_HEAT=<n>`.
- **RECRUIT is the DEFAULT on a never-played profile.** `Game.FirstTimeProfile` (from
  `SaveGame.LoadRunTotals`) dials the intro to rung −1 and rewrites level 0's hint; "< RECRUIT"
  names the rung below zero on every profile. A default, not a rung — no measured heat number
  moves, and the harness sets heat explicitly under `NoPersist`.
- **A fixed-slot action bar with one backing plate.** FIRE, the class ability, OVERWATCH and HUNKER are
  four large cells; the rest is a 4x2 tray; every verb keeps its cell for the mission. What the situation
  offers (TEND, HACK/PLANT/GRAB, BOARD, CALL EVAC, SHOW ALL) stands in a row above,
  in reserved columns, only while it applies. `SIGHTLINE_CHROMETEST`.
- **The CONCEALED pill breathes 0.56–1.00** instead of 0.10–1.00 (`Hud.ConcealPulse`, read by both
  the renderer and the test).
- **Doctrine cards size to their content** (`Hud.DraftBoonCardHeight`) and the operator blurb's row
  clears the class-glyph disc. The whole draft screen is laid out by **one** clamped stack
  (`Hud.DraftLayout`), which reclaims a taller card's height from the gaps rather than pushing the
  DEPLOY row off the bottom, and the doctrine row spans the same width as the RUN CONTRACT row
  beneath it. `[R]` re-rolls the pool. (`SIGHTLINE_CHROMETEST` covers all three chrome items and
  asserts the DEPLOY row is on screen for all 16 boons × all 4 text sizes;
  `SIGHTLINE_OLDCHROME=1` restores the pre-W5 chrome and turns it red.)
- **The whole shipped TEXT SIZE range is a tested surface** (wave THE FIT). `SIGHTLINE_FITTEST`
  asserts one contract — *no string is painted outside the box that owns it, and no two independent
  strings are painted into the same pixels* — over five surfaces at **all four** scales
  {0.90, 1.00, 1.10, 1.20}: the mid-run FIELD DOCTRINE card (all 16 boons), the ARMORY weapon rows
  (5 weapons × 3 right-hand tags), the WAR ROOM HALL OF FAME legend rows (all 8 ranks × 5 classes,
  not the 5 short staged ones), the draft's BACK/DEPLOY/RE-ROLL plates (all 5 DEPLOY state labels),
  and the draft operator card's blurb + ABILITY columns. It prints its own tightest margin per leg.
  `SIGHTLINE_OLDFIT=1` restores all five pre-fix geometries and turns it red (40 violations).
  The corresponding chrome all sizes to its content now: `Hud.BoonOfferCardH`, `Hud.ArmoryTagY`
  (the price/EQUIPPED tag shares the weapon NAME's band, never the blurb's), `Hud.WarLegendScore`
  (kills + heat right-align into their own column), `Hud.DraftConfirmW`/`DraftRerollW` (sized from
  the widest label the button can ever show) and `Hud.DraftCardW` (== the RUN CONTRACT row / 3).
- **One registry owns the full-screen backdrops** (`Hud.BackdropPhase` + `Hud.DrawBackdropLayer`'s
  switch — every `DrawTacticalBackdrop` call in the project lives in that switch).
  `SIGHTLINE_BACKDROPTEST` drives every `Phase` through the chrome pass and fails if any screen
  builder paints a backdrop of its own, then checks the registry and the switch are the same set,
  then that the modal scrim doubles only where the composite runs. (`SIGHTLINE_AUDBACKDROP=1`
  restores the AUDIO CHECK defect and turns it red.)
- **Teaching layer:** the move prompts name the SOLID and the DASHED line and the shields; FIELD CRAFT opens with THE BOARD
  and THE LINES; **FIELD CRAFT** gains **SHOVE** and **UTILITY ITEMS** rows (the
  two verbs whose only explanation was a one-shot 9-second tip); and a new **VERBS & KEYS** codex
  tab lists 16 verbs with hotkeys plus selection/camera/global bindings — generated from
  `Hud.VerbTable` + `Hud.VerbHelp`, i.e. the same `ActionDesc` switch the action bar's hover
  tooltip reads, so help and manual cannot drift. CODEXTEST asserts every verb has a home.

## PROGRAM CONTOUR — WAVE C2 "THE OPPONENT DECLINES" (the enemy's shot competes on its merits)

- **A shot is no longer worth a constant.** `Ai.Plan`'s per-tile term was `100 + bestHit` against
  terrain terms bounded under ~64 (cover 36, height ~28, flank −25, fire −60, player-overwatch
  −26), so the opponent paid ANY positional price for a line of fire. It is now
  `Ai.ShotTileValue` = `ShotSeat` (18, deliberately one level of cover) plus the target's choice
  value weighted by the REAL probability of connecting. Target SELECTION is untouched. Measured
  over 960 CRN-paired campaigns: the opponent chooses a tile with a shot **920 fewer times**,
  shoots on 55.4% of contested acts instead of 57.4% and hunkers on 25.0% instead of 23.0%.
- **The opponent can DECLINE.** After the sap/grenade/item/shove blocks and before W2's no-shot
  fallback, a shot is dropped when it is worth less than a bar times **the same shot with the
  defender's cover taken away** (`Combat.AsIfExposed` — what an overwatch reaction actually
  catches; HUNKER is deliberately not stripped). The bar rises with the guns already trained on
  the tile, because firing and standing still hands each of them Combat's EXPOSED BY FIRE
  +12 aim / +12 crit. Under **two or more** guns with cover to hand the freed action digs in
  rather than offering a lane. Rushers (BERSERKER/HOUND/STRIKER/DRONE/the Legion BREAKER's second
  rage) never decline. Dropping the target hands the unit to W2's fallback, so a decline can never
  produce a dead turn.
- **The enemy OVERWATCH branch is no longer dead** — 20 of 26841 contested acts before, **111 of
  26172** after. Still small, and the reason is recorded in ROADMAP: an enemy overwatch is a
  360-degree watch held from wherever the unit stands, and only 24-27% of held lanes ever FIRE
  (measured where the lanes are genuinely overwatch rather than the PIKEMAN's braced cone; at the
  reaction's −10 aim a fired shot often misses, so true payoff is lower still).
- **The ENEMY DECISION MIX is instrumented** (`Stats.RecordEnemyDecision`): the branch that
  actually fired on every CONTESTED act, named at the branch rather than re-derived from state,
  plus the shot that was on the table split taken / DECLINED / preempted across five hit-chance
  bands with graze- and armour-aware expected damage per band; and `Stats.RecordEnemyReaction`
  counts lanes held against reaction shots fired. Prints in the `SIGHTLINE_BALANCE` report and the
  aggregate JSON. `SIGHTLINE_AIDECLINE=0` restores the pre-C2 opponent exactly (proven inert:
  1304 and 1216 leaf scalars diffed to empty against the base-commit binary on two slot sets).

## PROGRAM RESONANCE — WAVE W2 "THE OPPONENT ACTS" (the enemy stops freezing mid-fight)

- **No CONTESTED enemy act-opportunity ends with NO branch having fired.** `Ai.Plan`'s
  reachable-tile shot search is gated on the unit's own ammo; the no-shot fallback has a **terminal
  else** that re-targets the move at the best full-two-action-budget tile — same per-tile scorer, no
  extra RNG draw, and only when that tile wins a **move-cost-neutral** comparison (every score
  carries `-actionsToReach * 6`, a term pricing an action that in this branch has no alternative
  use), otherwise the unit digs in; and `Game.ActAfterMove` carries a structural terminal guarantee
  for the cases where the board moved out from under a plan. Scale: 14 reloads + 25 terminal-else
  over 1589 act-opportunities = **2.5% of all enemy acts, 3.5% of contested ones**. Measured pre-wave at **6.2%** of contested act-opportunities (n=16
  campaigns) / **3.8%** (n=32), **0.0%** after (`SIGHTLINE_AIIDLETEST`). Behind
  `SIGHTLINE_AIIDLEFIX` (default ON; `=0` restores the pre-W2 opponent AND its read exactly).
  **The bleed-out window is deliberately excluded and deliberately silent:** when every surviving
  soldier is downed, `Ai.Plan` returns an empty plan by design, every hostile idles, and nothing
  this wave added fires there — the test asserts it.
- **Hostiles RELOAD.** One action, full clip, mirroring the player's `DoReload`. Before this,
  hostiles were handed one clip at spawn and had no reload verb anywhere, so a hostile that emptied
  its magazine stopped being a combatant for the rest of the mission: 9.1% of contested acts (n=16)
  / 3.3% (n=32) were made on an empty weapon and ~61% of those produced nothing in both frames.
  Reload-verb-over-clip-refresh is recorded with its reasoning in `docs/DESIGN.md` §5.1.
- **Enemy ammo is readable** — enemy ammo appeared nowhere in `Hud.cs` or `Renderer.cs` before this
  wave. A pip row sits in the 4px band between the HP pips and the top of the body, and **DRY is a
  status CHIP** (empty-magazine glyph + the word, amber) in `DrawUnitStatusChips`' late opaque pass,
  so it can never be buried — the wave's first attempt drew its own pill into the p.Y+24..+42 band
  that pass owns and was silently overpainted on any hostile carrying a status effect. Drawn only
  for hostiles already in contact (`AlertLevel.Alert`), so a dormant "?" pod gives nothing away.
  `SIGHTLINE_AIIDLESHOT=1` stages a full/partial/DRY spread **with status effects on**, so the
  no-collision claim is checkable from one frame.
- **The enemy HUNKER is audible and visible** — it was the one branch of the eleven that fired in
  complete silence. It now pops "HUNKERED" and plays the player's own hunker cue, **except during
  the bleed-out window**, where it stays silent by design.

---

## PROGRAM CONTOUR — WAVE C6 "SHIPS LIKE A PRODUCT" (the artifact becomes a thing you can hand someone)

Everything here is about the **built artifact**, not the game model. No gameplay code changed
(`PAIRTEST` byte-identical). Rationale and measurements: `docs/DEVLOG.md` §C6; the shipping
contract itself is `docs/DISTRIBUTION.md`.

### A version stamp
- **`Ship.Version`** reads `<Version>` off the assembly at runtime — one source (`Sightline.csproj`),
  never a hard-coded second copy. Currently **1.0.0**.
- **`Ship.VersionLabel`** ("SIGHTLINE v1.0.0") is painted in the **main-menu footer** and in the
  **pause card's top-right corner**, so a player filing a bug can name the build without quitting.

### The shipped file set is now declared, and enforced
- **`Ship.RequiredFiles`** is the manifest of all **eight** files that must sit next to the
  executable: both font faces, both OFL licence texts, both `CREDITS.txt` audio-provenance ledgers,
  `THIRD-PARTY-NOTICES.txt`, and the project's own **`LICENSE`** (which had been decided, committed,
  and never copied into any build output).
- A published directory is **10 files**: `Sightline` + `libraylib.so` + `assets/` (2 fonts,
  2 licences, 2 `CREDITS.txt`) + `THIRD-PARTY-NOTICES.txt` + `LICENSE`.

### Atomic writes across the whole player-data directory
- **`SaveGame.WriteAtomic`** is now the ONE writer for `save.json`, `meta.json` **and
  `display.json`** — serialise to `<name>.tmp`, then `rename(2)` over the target. `display.json`
  previously truncated its own target in place, and it is the most frequently written of the three.
- The **failure path** sweeps the stale `.tmp`, which a measured full-disk run showed the old shape
  leaves behind permanently. **Scope, plainly:** the sweep runs only when the write itself fails, so
  a `kill -9` or power cut between the tmp write and the rename still leaves one — deliberately, as
  crash evidence, with no startup sweep. The rename makes the write safe against **process death and
  concurrent readers**; it is **not** proof of power-loss durability (no `fsync` of the tmp or the
  directory), and the probe that verifies it is **Unix-only** while the change itself applies to all
  platforms.

### A sweep that can be repeated
`scripts/qa-sweep.sh` builds and tests the Release binary. A self-test process takes the seeds of its live missions from `SIGHTLINE_TESTSEED`
(1 by default, `clock` = the old way), and `--full` plays the tests that ask for one under 1, 2 and 3; the five autoplays use fixed seeds too.
`SIGHTLINE_UNSTICKTEST`: the states a mission used to stand still in. `SIGHTLINE_BOTWATCHTEST`: what a watch is worth to the search
player (`src/Game.BotWatch.cs`: the way each known hostile would come; `SIGHTLINE_BOTWATCH=0` = the old flat price, `SIGHTLINE_WATCHLOG=1` counts
the watches that fired). With `SIGHTLINE_AITELE=1` that flag also prints, a mission, who hit and killed with aimed shots and who with watches, what
each hostile shot at by a watch knew of the squad, and what hostiles did while a watch was up (`src/Game.WatchTelemetry.cs`).
`SIGHTLINE_WATCHMATH=1` prints one soldier's watch against the same soldier's aimed shot, build by build. `SIGHTLINE_BOTCAMP=65` makes the search
player set watches and let them come; `65,3,1` only while the squad is hidden, `65,3,2` waits hidden and sets none, `65,3,3` waits and springs the
ambush by hand (`src/Game.BotCamp.cs`). `SIGHTLINE_STALLDUMP=n` prints the board of a batch mission that reaches turn n.

### `SIGHTLINE_SHIPTEST` — the distributable's self-test (in `qa-sweep.sh` and `publish.sh`)
Six legs: the bundled manifest resolved **strictly** against `AppContext.BaseDirectory` (refusing
`Cfg.AssetPath`'s cwd fallback, which is what hid RESONANCE F1's missing font from every test in
the suite); the notices file actually **naming** all 5 redistributed components and all 3 of their
licences, each keyed on a string unique to its own section; the player-data
directory rooted plus a profile round-trip through disk **and through a real second process of the
shipped binary** (which resolves the apphost, the published single-file exe *or* a `dotnet <dll>`
relaunch, and reports a skip rather than failing a good build if it can identify none); all three
writers proven atomic **by mechanism** (an open handle held across the write must still see the old
inode's bytes) plus a forced-failure probe for the `.tmp` sweep; every persisted DTO reachable from
a source-generated JSON context; and the version stamp present and painted.

`scripts/publish.sh` runs it **against the published directory**, which is the only place the
manifest leg tests the artifact a player receives.

### The `PublishTrimmed` hazard, enforced rather than described
- **`C6GuardTrimmedPersistence`** (an MSBuild target in `Sightline.csproj`) makes a trimmed publish
  **fail to build** if `JsonSerializerIsReflectionEnabledByDefault` is off or `TrimmerRootAssembly`
  is empty, naming the reason and pointing at `docs/DISTRIBUTION.md` §3.
- Trimmed is the **recommended default** and has been since F1 fixed the hazard; the old
  "never publish trimmed" line in CLAUDE.md was stale. What must not happen is a publish that skips
  `scripts/publish.sh` and therefore skips all three verifications.

### `SIGHTLINE_COLD=1` — photograph the first launch
A shot-only modifier that makes a profile-driven screenshot hook render its **zero state** instead
of a staged demo one. `SIGHTLINE_INTRO=1 SIGHTLINE_COLD=1` shows the main menu with no save (the
hook otherwise fabricates a mission-3 one to frame CONTINUE); `SIGHTLINE_WARROOM=1
SIGHTLINE_COLD=1` shows the WAR ROOM with an empty profile (the hook otherwise hard-codes a
twelve-run career). Before this, the two screens a new player meets first had never been
photographed.

---

## P18 "THE SECOND AXIS" — the meta's heat-gated column, a reward you assign, and an assist that holds

- **THE SECOND AXIS — HEAT-GATED WAR ROOM COMMISSIONS.** The six salvage unlocks cost 330 in total
  and a heat-0 clear banks 61, so the WAR ROOM emptied after ~5 wins while the heat cap kept
  climbing to `Heat.Max = 8`. Three unlocks now cost salvage **and** a heat rung CLEARED, so the
  reward curve's domain is the difficulty curve's: **COMBAT TRIALS** (clear heat 2, 60 — every perk
  offer is a pick-1-of-**three**), **DEEP RESERVE** (clear heat 5, 95 — the veteran reserve holds
  **20** records instead of 12), **DEEP STORES** (clear heat 8, 150 — one more requisition slate
  slot, stacking with QUARTERMASTER's). All three widen an existing CHOICE rather than adding
  power (DESIGN.md §3.F). The currency is `MetaDto.BestHeatWon` (append-only, raises-only,
  migrated for old profiles through `MaxHeat - 1`); `MetaUnlock` gained three members **appended at
  the END** with the SAVETEST fingerprint re-pasted. The WAR ROOM shows them as one **NEXT
  COMMISSION** ledger row (`BUY <cost>` once earned, `CLEAR HEAT n` before, `(+N more)` behind it)
  with the description on a hover card — a heat-gated unlock never takes card space, because the
  UNLOCKS column had 8px of slack and full cards made FITTEST ellipsize four descriptions.
  `SIGHTLINE_METATEST` / `SIGHTLINE_VETTEST`; `SIGHTLINE_SECONDAXIS=0` restores the pre-P18 WAR ROOM.
- **THE BONUS PERK HAS A RECIPIENT PICKER.** The ELITE / ONSLAUGHT card reward, the ADV. TRAINING
  requisition and the field-event training arm all queued a perk for a RANDOM eligible survivor.
  The roll is kept as the offer's DEFAULT (so the RNG stream is untouched) and the chooser now
  carries a chip per eligible soldier; picking one re-derives that soldier's pair from the offer's
  seed by a pure hash — **zero `Util.Rng` draws**, stable under toggling (no re-roll scumming), and
  re-selecting the rolled soldier restores the pair the RNG dealt. A **rank-up** offer is not
  re-targetable and the card is retitled **FIELD TRAINING** for a bonus offer (it used to say
  PROMOTION over a reward given to a soldier who had not been promoted).
  `SIGHTLINE_REWARDTEST`; `SIGHTLINE_PERKPICK=0` restores the random hand-out.
- **THE ADAPTIVE ASSIST IS LATCHED TO THE RUNG YOU DIALLED.** `Run.AssistLevel` tested the run's
  LIVE heat, so the three `AddHeat` field-event arms silently confiscated up to five tiers of
  force-wide enemy relief for the rest of a heat-0 run. It now tests `Run.StartHeat` — persisted
  (`RunDto.StartHeatEnc`), so it survives a quit-and-resume — and the arm's result line names the
  assist either way (`Heat rises to 1 - FIELD SUPPORT holds at tier 3`). The heat rise itself is
  unchanged. `SIGHTLINE_EVENTTEST`; `SIGHTLINE_ASSISTLATCH=0` restores the confiscation.
- **New harness hooks:** `SIGHTLINE_REWARDTEST` (the perk-offer surface: recipient, width,
  determinism), `SIGHTLINE_BONUSSHOT=1|wide` (the bonus-perk card, with and without COMBAT TRIALS'
  third option), and two FITTEST screens — `BONUSPERK` / `BONUSPERK-WIDE`.

## STOREYS — buildings with a floor upstairs

- **A second floor over the main place** on about one big board in three, missions 3 to 9 (never a DEFEND or the finale):
  a stair inside, one or two ladders outside, windows and an open balcony, sometimes the objective itself. An upper floor is level 2 and every
  rule of height holds for it; the floor stops sight and blasts except at the stairwell. `src/Storeys.cs`,
  `src/Mission.Storeys.cs`, DESIGN §6.8. `SIGHTLINE_STOREYS=0` restores the old board.
- **One floor in view.** The picture follows the acting unit; PageUp / PageDown, Shift + wheel or the switch at the top right choose it.
  What is above is cut away to an outline, units on another floor keep an outlined marker with the name of the floor on it. `src/View3D.Floors.cs`.
- **Hooks:** `SIGHTLINE_STOREYTEST`; legs in PICKTEST (pointing, walking and the cursor across floors) and HOLOTEST (nothing cut away or unscanned is drawn);
  screenshot stages `up`, `inside`, `stair`, `ladder`, `street`, `floor0`, `floor1`.

## THE LADDER — heat, a lost mission, the finale's lift, contracts from the WAR ROOM

- **Eight rungs, each a little harder** (`src/Heat.cs`): REINFORCED +1 enemy; HARDENED +1 HP and aim, groups shoot back at a kill each turn from mission 5; SHORT FUSE +1 HP and
  aim, spotted 2 tiles sooner; ELITE CADRE more focus fire, captives chased in pairs, two shoot back from mission 5,
  one specialist more in missions 5 to 8 (`src/Mission.Cadre.cs`: SPOTTER, HUNTER or SNIPER by faction, not on an ELITE card); LINGERING WOUNDS wounds linger, half the recruits,
  +1 HP from mission 7; EXPOSED +1 enemy, no ambush opener; RELENTLESS +1 enemy, no emergency squad; NO QUARTER +1 damage.
  RECRUIT's lighter opposition ends after mission 6. The cards are written from the same numbers. `SIGHTLINE_LADDER=0` restores the old table; `SIGHTLINE_HEATANSWER=0`
  gives HARDENED and ELITE CADRE their +2 and +3 HP from mission 7 back and takes the answers and the specialist away; `SIGHTLINE_HEATROW` prices one lever.
- **A mission can be lost without the run** (`src/Game.Failed.cs`): captive dead or abandoned, drive abandoned, or DEFEND's ground lost, with somebody
  still standing. No intel, experience, doctrine or card reward; the bleeding are left behind; the barracks says MISSION n FAILED.
  Once a run (the briefing says LAST CHANCE after that), and not the last mission. `SIGHTLINE_FAILFORWARD=0`.
- **The finale's lift** (`src/Game.Relight.cs`): with the ward down the boss calls a lift, 5 rounds away (RECRUIT 8); when it is here the target is gone (IT GOT AWAY).
  At two thirds and one third of its health the ward comes back and a relay you cut burns again, first the one you cut first. Cut it from your next turn on; until then
  nothing hurts the boss and each round counts two. The relay that is next carries its name and the HP mark on the board, the bar shows LIFT IN n, and from 3 rounds left the
  boss's place is marked. `SIGHTLINE_RELIGHT=0` gives back the ward that returned for one round; `=rounds,burn,keeper,marked` prices it. `SIGHTLINE_WARDBACK=0`: it never returns.
  Act 1 above RECRUIT: the boss answers each return with a frag or a shot, its guard of two steps out the first time, the second time it shells the burning relay; it has three HP more
  than the mid-boss of mission 9. `src/Game.WardGuard.cs`; `SIGHTLINE_WARDGUARD=0`, `SIGHTLINE_WARDANSWER=0`, `SIGHTLINE_FINALEHP=0`, `SIGHTLINE_WARDTIGHT=0`.
- **The emergency squad** (`src/Game.Relief.cs`), once a run from mission 3 on (RECRUIT: from mission 1), none at heat 7 and 8: a squad that is wiped out starts the mission again with
  recruits. They have two thirds of the best soldier's XP and what their ranks give (fork, second ability, perks), chosen for them by class and doctrine; no gear, scars or bonds.
  Who lay bleeding is lost and on the roll of the fallen; who sat the mission out leaves the squad, alive. The banner names both. `SIGHTLINE_RELIEF=0`; `SIGHTLINE_RELIEFTEST`;
  numbers in `docs/measurements/relief85/`.
  The player makes the recruits' choices first: the PROMOTIONS screen opens as THE EMERGENCY SQUAD with every pick a bot would take already made, all of it changeable, and SEND THEM IN starts
  the second try (`Game.ReliefAsks`, set by the player's launch only, so bots play as measured). Closing the window there counts as SEND THEM IN. No recruit bears the name of somebody who fell.
- **One more try**: the first escape restarts the finale with the soldiers who stand and the bench, after the usual debrief; the bleeding stay behind, recruits fill the
  seats. It spends the run's emergency squad (none at heat 7 and 8, or once spent: then the first escape ends the run, and the briefing says "This is the last try").
- **DAILY's heat** (0 to 3) is drawn anew each day; it used to stay the same for ten days on end.
- **STEAL** is chased by one hostile in the whole mission (was four). `SIGHTLINE_STEALPURSUIT=4`.
- **IRON VETERANS** takes three recruits a run, then nobody; **SPEARHEAD** gives the extra action to the first three soldiers. `SIGHTLINE_CONTRACTS=old`.
- **Heat cards per mode** (`Heat.Card`, `Heat.Together`): SKIRMISH, DAILY and LAST STAND list only what is real there, the SKIRMISH setup shows the sum under the dial.
- **Contracts from the WAR ROOM**, 60 salvage each: SUPPLY LINE (+30 intel, 4 less after every mission), STANDING ORDERS (a second doctrine at
  random, none after mission 1), ISSUED PLATING (founders +1 armor, 1 tile slower).
- **What a newcomer misread, said in words.** Once the task is done the bar, its card, the banner and the log say GET TO THE EVAC and where it is; the briefing says it before.
  A click that does nothing says why at the pointer (`Game.Refuse`: TOO FAR THIS TURN, NO DOOR OR CLIMB LEADS THERE, THE FLOOR STOPS IT). The log prints the chance that was rolled.
  The bonus is white while open, then BONUS EARNED or BONUS LOST, with a card on hover. After a mission a result card (losses, wounds, bonus, pay) stands before the shop until CONTINUE.
  A drill that was won offers START A CAMPAIGN and DRILL AGAIN. A route through a vent or fire says so. A BROKEN hostile's card says how long it still shoots wild. Tips no longer give away a hostile the scan has not shown.
- **Said before it happens.** The threat card of a tile warns when a hostile in sight could throw a frag at two or more there (`Game.ClumpWord`), and a carrier's card
  names its frags. A frag in hand says how much cover goes and marks it ("COVER: 1 gone, 2 down to LOW"), and the log says when it killed somebody out of sight, never where (`SIGHTLINE_FOGKILL=0`). It counts the barrels it sets off and says LOUD where somebody would hear it. DEFEND's bar says as which turn's end the next wave lands. Bosses show HP as a
  number. The shot that ends the mission says who goes home wounded while a medic could still patch. The boss node names the boss; act 2 briefings say what the ground floor is good for.
  The debrief (`Hud.Report.cs`, `Game.WhyOver.cs`) says why it is over, what it cost, what it paid and what there is to choose, then a row for each soldier; what a word means is under the pointer. `SIGHTLINE_REPORTTEST`. `SIGHTLINE_TOLDTEST`; screenshot stages `clump`, `cook`, `lastone`, `ghost`, `porter`, `turn3`.
- **Hooks:** `SIGHTLINE_LADDERTEST`; who was hurt, how much HP it had and how many hits it took, and the answers a mission: the `KFOE` line of `SIGHTLINE_KILLTELE=1 SIGHTLINE_AITELE=1`; screenshot stages `lost`, `stage2`, `wardback`, `burning`, `recut`, `called`, `lastround`, `gotaway`, `onemore`; `SIGHTLINE_SNAPDIR` saves runs before each mission and `SIGHTLINE_REPLAY=dir:m[-m2][:reps[:objective]]` plays single missions from them (`src/Game.Replay.cs`); `SIGHTLINE_ORDERS=1` puts the three contracts on a headless draft.
- **Words, log and camera keep everybody findable** (`View3D.Words.cs`, `View3D.Clear.cs`, `Hud.PlaceLog`): a word never stands nearer to another unit than to its own unless a thread leads
  back; the log folds or lifts off a unit; one slide shows the soldier in hand, the target, a march's contact, a shot at the squad; a shot from out of sight leaves red marks
  down its line beside the soldier, with the kind of gun, about how far and what stops it, never the shooter's name or tile (`src/View3D.Unseen.cs`, UNSEENTEST).
- **Asked twice, and said beforehand:** ABANDON RUN, a CALL EVAC that leaves somebody to die and an event that gives a soldier away want a second click; a verb in hand says what it costs the
  turn; the objective's sign says who can work it (`Game.Refusals.cs` `WorkNote`, `WhyNoHack`); briefings know the squad's COUNTER-PREP and doctrines.
- **PROMOTIONS** (`Run.Promotions.cs`, `Game.Promotions.cs`, `Hud.Promotions.cs`): every perk, fork, second ability and bonus perk of a break on one screen, changeable until TAKE ALL.
  Keys 1/2/3, Tab, left/right, Enter, K.
- **What a shot leaves, whom they pick, where they look.** The shot card's DMG row counts against what the hostile has left, in the words of a frag's label: `5-7 OF 14 HP`, `14-18: DIES`
  (`Game.Against`); a hostile's card without a shot has its HP as a number. Hostiles shoot at one soldier together at every heat (ELITE CADRE only weighs it more): in the squad's turn
  LIKELY TARGET stands at the one whom at least two of those in sight would pick from where they stand, in their turn FOCUS FIRE at a soldier whom a second one aims at
  (`src/Game.Focus.cs`; nobody out of sight counts, a hidden squad has no target). Of 91 such words in bot campaigns 84 were about somebody who was shot at that turn.
  THEY WILL SEARCH HERE goes after a turn in which nobody of that group came nearer, and is not said of the ground of a DEFEND. The HEAT card is a table, a row for each rung.
- **A click where a hostile stood** is also held back once where its marker was before it ran off in sight, and, however late in the turn, when the walk onto the tile it left takes both actions.
- **The road on the last screen** draws a lost mission red with LOST over it (`Run.LostAt`; a save from before knows of none).
- **Less on top of each other:** the word of a soldier who is down keeps off those who stand round them, a card keeps off the line under the top bar, a floor of a tower is named at one marker only.
- **Signs stay with their place:** the sign of an objective stands over it, a little aside or just under it, and where there is no room only its mast is left. The mast passes behind whatever is written. Words in a crowd keep their side for a moment before they change it.
  The sign of a stair or a ladder, and the LIVE -3 of its wire, step beside whoever stands there. On the section of a tower everybody has a place of their own. A banner breaks a long line and stays between the roster and the section (`src/View3D.SignsSelfTest.cs`, part of `SIGHTLINE_WORDTEST`).
- **Cards keep off what matters:** the card of a hostile and the forecast at the pointer leave the floor switch, the things the mission wants and the briefing free, where there is room elsewhere (`Hud.Minded`).
  The floor switch itself steps down from a place and its name. A roster card with somebody's plate behind it is glass, not only with their figure.
- **Words at the pointer and at the edge:** MARCH, RAMP, FLOOR n and the like lie on no sign of a way and on no ring of an objective (`_places`); the words of an edge arrow lie on no arrowhead and say the floor of a soldier who is on
  another one. A sign that would stand right over somebody's plate, like a name, goes higher or aside. FLOOR n lies on nobody else's foot.
- **THEY WILL SEARCH HERE:** a long way is drawn as two short ends, how they set out and how they arrive, not as a line across the board.
- **A floor chosen by the switch** in a tower: where the soldier in hand would lie under a panel the picture goes after them by a few pixels, and back with the next floor that does not need it (`View3D.AfterStep`, CAMERATEST (M)).
- **A verb of the moment that is out of reach** (TEND, HACK, PLANT) stands on a dark ground and can be read.
- **The next mission after an event**, with the fallen over it: a card with too little height for its lines takes the whole width and says them in two columns.
- **At the edge of a roof** the stripes and the arrow of a shove lie on the floor beside those who stand there, not over them.
- **Bleeding on one walk** is one number over the soldier and one line in the log.
- **CAUSE OF DEATH** is kept in the run's save (`Run.KilledBy`) and survives a CONTINUE. A CONTINUE does not fly the SCOUT FLIGHT again: its marks grow old.
- **An event that raises the heat** says what the next rung brings.
- **Between the missions** (barracks, `Hud.cs`): every way on has a card of its own over the map, with what it pays, the force, what the task costs, the pods with a rule of their own, what comes
  after the win and the ground (`Hud.OpRows`); two clicks on the card or on its node go there. The debrief is not repeated: DEBRIEF, top left, opens it again. An event leaves one line (who, what).
- **Who fell.** The barracks keep THE FALLEN of the run, glyph and name, the last one first, with rank, kills, bonds and place under the pointer. The debrief says beside a name what they had been.
  When the whole squad falls, THE SQUAD IS GONE names them one after another (`EndMoment.Fell`).
- **An event says WHO** its choice means, before the click (`EventCatalog.WhoSays`).
- **The first card of a mission** opens with the task and is nine lines at the most; place, arena and the general line of a mixed force are on the card that a click on the objective line brings back (`Game.AtTheStart`).
- **The pressure clock is heard and read:** its words stand under ENEMY TURN when it goes up, and under PLAYER TURN when that one was over at once. Until wave 87 ENEMY TURN wrote over them in the same frame.
  Tests: RELIEFTEST, REPORTTEST (debrief, clock, barracks at four text sizes), ARRIVALTEST, EVENTTEST, ENDTEST.

## Said where it matters (wave 90)
- **The lost boss:** when the lift clock of the finale runs and nobody sees the target, a flag TARGET, LAST SEEN HERE stands where the squad last had it in sight, and nothing if it never did (`Game.LostTarget`, LADDERTEST, stage `glimpsed`).
- **RUN & GUN is one press.** SLIPSTREAM in force reads ARMED, not its cooldown. SURGE in hand says over each mate what it gives them before the click.
- **March:** the order line says it KEEPS NEAR a soldier without an action (`SIGHTLINE_MARCHWAIT=0`); a march that was cut short of a hostile or a captive says so again when it ends (THE SQUAD IS THERE, SHORT OF THE HOSTILE).
- **A move that cannot be made says why at the pointer**, and names the mate who stands there (`Game.MoveRefusal`, `Game.InTheWay`); it is the first line of the card about fire from there as well.
- **OVERWATCH is grey** for a soldier who is dazed or has an empty gun, and says which (`Game.WatchFree`, VERBTEST).
- **PIERCE** writes on every foe on its line what it takes off them. The card of one an AID STATION keeps on 1 HP no longer says what happens IF IT FALLS.
- **A click on the caged captive's flag** shows their floor. **SUPPLIES** says so when the soldier in hand LACKS NOTHING.
- **Barracks map:** [1] to [3] choose a way, Enter goes there; the one chosen stays chosen while its card is read (SETTINGSTEST). Somebody new is JUST JOINED there, and the debrief says who JOINS THE SQUAD.
- **Promotions:** [4] SUGGEST ALL fills every open choice, each can still be changed, and the choices are listed over TAKE ALL. **Doctrine page:** one card is lit, and a card names who gains by it.

### The target stays (wave 91)
- DECAPITATE on a big board, outside towers and before the last mission: the target keeps within 3 tiles of its post, awake or asleep, and comes to no call; its guards may come. The squad lands at the board's edge and the target's group stands 20 tiles off where the place allows. Said in the briefing, the objective's card, its hover card and the codex. `src/Game.TargetPost.cs`, TARGETPOSTTEST. `SIGHTLINE_TARGETSTAYS=0 SIGHTLINE_TARGETFAR=0`: as before.

## A first evening on RECRUIT (wave 95)
Played by hand from the title to a won run; what a beginner did not understand. Tests: FIRSTHOURTEST (g) to (m), REPORTTEST, MARCHTEST.
- **EVAC says what is still to do there** (big boards): GET THERE, THEN BOARD [J]; BOARD [J]; who else CAN BOARD, or next turn; ALL IN: CALL EVAC [Z] (`Game.EvacNote`). A walk into the zone says before the
  click whether there is an action left to board with, on the small board AND THE CAPTIVE IS OUT (`Game.OutFrom`). The top bar of a RESCUE goes from CAPTIVE TO THE EVAC over CAPTIVE AT THE EVAC: BOARD to CAPTIVE ABOARD: GET OUT.
- **Title:** NEW HERE? START WITH THIS points at TRAINING OP on a profile without a played run. What a won drill has shown (MOVE, OVERWATCH, FIRE) the first campaign does not say again, and a card about [2] waits for somebody who can press it. A card written for a hidden squad is written again when the squad is seen.
- **A walk goes round fire and vents** that the squad knows of, where that costs as many actions; the preview draws the same way (`Game.GoesRound`, `SIGHTLINE_COOLWAY=0`). Who bleeds goes the shortest way; bots do too.
- **The wheel** zooms on what is under the pointer (`View3D.ZoomAt`, `SIGHTLINE_ZOOMAT=0`).
- **Log:** their kills and crits are red like the rest of theirs; why somebody can act again (FLANK KILL, ADRENALINE, MOMENTUM); INTEL picked up, which the debrief counts in; a hostile whom fire or bleeding kills out of sight, without a name.
- **What a mission left unsaid** in the enemy's turn (pressure, held fire) is not said in the next one. The drill counts only the kills made in it. A click just after the briefing went by itself orders nobody about.
- What an action button does is written over the lesson card, not under it. A relay says CUT IT AGAIN ONCE THE BOSS IS AT so many HP.

## What a loss says (wave 96)

Two runs at heat 0 were lost by hand, as a careless beginner loses them (`src/Game.Losing.cs`; SIGHTLINE_DOWNTEST, _TUTTEST, _CAMERATEST, _MARCHTEST, _ANSWERTEST).

- **Why somebody went down:** the log puts "flanked" or "no cover" behind the chance of a hostile's hit, SOLDIER DOWN says it too and that one who is tended lives if the field is won or they are carried out. A CRIT on a soldier is red, not the yellow of one's own. Pointing at somebody who is down, on the board or on their card, says what their count is and what stops it.
- **A death** stands in the log with its cause (bled out, nobody had tended them) and under the next PLAYER TURN. While somebody bleeds, and in the turn after a death, no field tip speaks but TEND and RELOAD, and the lesson cards wait.
- **The emergency squad** is announced as what it is: the mission starts again, one last try, no squad after it.
- **The last sheet** of a lost run says what the fallen had in common (no cover against the shot, bled out untended) and what FIELD SUPPORT the next run has, in numbers. Salvage is split into the run's and the achievements'; the WAR ROOM says where it comes from, and the chip on the title what it gives.
- **After an early loss** (`src/Game.Again.cs`, `MetaProg.LossPay`; numbers in `docs/measurements/early97/`): a lost run pays 4 for every mission won, 2 a heat and 1 for every kill of the mission it was lost in, 4 at most.
  Two firsts pay 20 each, once: UNDER FIRE (a run has ended) and PAST THE OPENERS (mission 3); THE LONG WAR comes at mission 6, as its text says. CROSS-TRAINING costs 20 and the three contracts 60 (the five 235 as before), so the first lost run buys something, and the draft marks the recruits it
  has armed; beside the recommended four, who keep their guns, it arms the other two cards. The sheet says what was paid for what, what the bank buys or how much is missing, and points at TRAINING OP or RECRUIT. `SIGHTLINE_DEEDS=0`.
  A run lost in mission 1 or 2 has SAME CLASSES AGAIN [Enter]: the same classes, guns, doctrine, contract and heat with four new people, straight at the briefing; they aim as the next draft would. NEW DRAFT is [D]; the WAR ROOM leads back to the sheet. `SIGHTLINE_AGAIN=0`.
  There is still no second try before mission 3 above RECRUIT. `SIGHTLINE_EARLYTEST`.
- **The drill's drones fire training rounds** (2 or 3 damage, no crit) at recruits of 13 HP: no hostile turn takes anybody from unhurt to DOWN. Whoever is at half or less brings up a card of their own, on cover and TEND. `SIGHTLINE_SOFTDRILL=0`.
- **Field tips** for RED FLOOR, WAVERS and FLEES, and PRESSURE. MOB is MOVE and SALV is SALVAGE. Pointing at the SUPPLIES says what they give.
- **Places the mission wants:** one in the picture keeps its flag down to the action bar, where an arrow used to cover it, and one within 12 tiles of the soldier in hand is brought out from under a panel when somebody is picked by card or a turn begins.
- **A march order to some of the squad** names them for as long as it stands: MARCH ON WALKS NOX AND BISHOP.
- **AID STATION:** the log says which medic kept whom up.
- **The drill:** OVERWATCH also comes up when somebody has fired and has an action left; after the first shot a card stands one turn, and the last one does not wait when one target is left.
- **PHANTOM** has its ambush from the first step of a SLIPSTREAM, as its card says, not from arming it. `SIGHTLINE_PHANTOMWALKS=0` is the old rule.

## Orders that count, guns that differ (wave 97)
- **An order given while something plays is kept** (`src/Game.OrderAhead.cs`): the last click or key pressed while one of ours walks or shoots, or during the
  freeze of a blow. What is playing runs at the fastest speed to its end, then the order is carried out. It is dropped when there is news first (somebody
  hurt, a hostile in view or awake, a card, the end of the turn), by a right click or Esc, and when its target is gone. It is for the soldier who was in hand.
  The second half of a double click is no order.
- **The hostiles' turn** takes no time for hostiles nobody sees, and holding SPACE (or the mouse on the FASTER plate, where END TURN stands) plays the rest
  at the fastest speed. Order of events and dice are the same.
- **Every gun has its own line**: rifle one bolt, shotgun a fan, sniper a needle that hangs in the air, LMG and SMG a burst of four and of two after the
  first round. A miss goes past whoever it was meant for, who leans out of its way, and ends behind them or at the wall there.
- **The number of a blow** grows to its size while the picture is frozen on it, and the shake starts with the blow.
- **Hands at work**: a reload clicks its rounds in round the marker, digging in closes a shell on it, a watch sends out a ring. None of it holds up an order.
- **A frag in the air** shows where it comes down: a ring of its true reach, and one that closes on the place as it falls.
- `SIGHTLINE_FEEL97=0`: orders meanwhile are lost, unseen hostiles take their time, SPACE hurries nothing and the number of a hit waits out the freeze. `SIGHTLINE_AHEADTEST` covers the first three;
  `SIGHTLINE_FEELPROBE` measures where the time of a hostiles' turn goes (an instrument, no verdict).

## A sixth campaign by hand, and what it found (wave 98)
- **Two orders given while something plays are both kept**, and choosing a soldier is one of them; an order that is dropped says why ("ORDER NOT CARRIED OUT: HOSTILE SEEN").
  [4] and then a square stays a throw at that square. `SIGHTLINE_AHEADCHAIN=0`: only the last one, and nothing is said. `SIGHTLINE_AHEADTEST`.
- **The draft deals once.** BACK and a new DEPLOY SQUAD show the same cards until a run has begun or the RE-ROLL is paid for; kept in the profile, `SIGHTLINE_DRAFTKEEP=0`. `SIGHTLINE_METATEST`.
- **A captive left alone** (the whole squad dead or down, the cage open) is told so each turn: "the mission can still be won: the lift is 2 turns away". Ending such a mission at once was
  built, measured and taken out: it cost real wins (`docs/measurements/sixth98/`). `SIGHTLINE_DOWNTEST`.
- **Promotions** say that the bonus perk comes after the choice and is not in the counts, and that taking it here frees that choice; a specialist whose count is full is told so.
- **Hovers and refusals:** HACK, PLANT and CUT say that they are loud; a tile with the terminal, site or relay on it says when the work goes this turn from the tile beside it;
  an empty gun names the wall or the range too; a march does not stop for the terminal once this turn's hack is done, and says whether it stops short of a hostile or of the mark of one.
- **Last ones and circle:** the briefing of a DECAPITATE says that the others come and not the target; the banner says that few are left; the circle's end stands in the log, and so does
  why hostiles move in the squad's turn (startled, they run for cover).

## Flashes, a shorter turn for the hostiles, and moments that were missing (wave 99)
- **Nothing flashes more than three times a second over a large area** at any ANIM SPEED (`src/Game.Flash.cs`): a glow, a red picture or a light on one place that
  comes too soon after the last holds what is there, and blow on blow does not pile up shake.
- **REDUCE FLASH** (settings card, off at first, kept in `display.json`): glow, muzzle and blast light, white markers, shake and zoom are taken down to a
  third or less, the colour fringe is gone and the grain stands still, the board's pulses run at half their pace, and a death reddens the rim of the picture and not all of it. Lines, numbers, rings and words stay as they are.
- **The hostiles' turn** (`src/Game.FoePace.cs`): a plan stays up while its owner walks, so the first three blows have their full time and later ones about
  two thirds; one that only walks gets a glance. Who shoots whom is marked for a third of a second at least before the round flies. Order and dice are the same. `SIGHTLINE_FEEL99=0` has the pauses of before.
- **A soldier who goes down** tips over, loses the team's colour and sinks to the ring; the DOWN plate comes when they lie there.
- **A hostile that arrives** comes down a beam with its shape closing on it, if it is in sight. **Cover that breaks** flies apart in its own outline and lies for a moment.
- **A mend** flows from the medic to the patient; a ring closes there and crosses rise. Only if both are in sight does a line join them.
- **A throw** has a wind-up within the time it always took; a hostile's frag and its ring are red. One thrown out of the dark comes down from above and does not show from where.
- **Whoever fires from a watch** is ringed before the round. **Digging in** is a six-sided shell, over the neighbours. A step up a slope and a landing have sounds of their own.
- `SIGHTLINE_FOEPACETEST`. For pictures: `SIGHTLINE_REDUCEFLASH=1`, `SIGHTLINE_SHAKE=0`, and stages `dobusy dofury dodead dosmoke doflash doselect doscan dofall dowave doturn dowatch dofoefrag dodarkfrag` after `place,foes`.
