# THE POWER CURVE: design for program wave 5

Design only, against the tree at `a8cb4e5a`. Facts are cited `file:line`; where a doc and the code disagree
the code is quoted. Numbers marked (target) are design intent to be measured, not results.


> **As built (steps 6 and 7):** PIERCE (a round through everyone on a line) replaced STEADY; STIM is called SURGE and
> CLEAN SWEEP is called SCYTHE; SWEEP is 12 tiles, -10 aim, 1 action, 2 rounds; FINAL FIRE ends the turn; MASS TRIAGE
> costs 1 action. The rows in `src/Upgrades.cs` are the truth, the text below is the plan.
>
> **As built (step 8):** ten rows, not the list of section 4: two rounds (INCENDIARY, TRACER), four talents (PYRE, RELAY,
> LEAD STORM, VANISH), four doctrines (WILDFIRE, PACK HUNT, KILL BOX, VOLLEY), and five named synergies (`src/Synergy.cs`).
> Rules and effects: `Game.Synergies.cs`. They do not make a planned build worth more; numbers and reasons in
> `docs/measurements/power-step8-2026-12/README.md`.
>
> **As built (steps 9 and 10):** five pods, not the seven of section 8: SHIELD WALL, GUN BATTERY, HOUND PACK, AID STATION, SNIPER
> NEST (`src/Mission.Answers.cs`, `src/Game.Answers.cs`). Each takes the place of a pod already rolled, one from mission 3, two from
> mission 7, dealt by the map and named on the node card; not introduced on a schedule. PATROL PAIR and SAPPERS are left out. The bump is
> capped at 2. They do not make a build matter more, and the power index reaches about 225 at mission 10, not 400:
> `docs/measurements/power-step9-2026-12/README.md`.
>
> **As built (planned builds, program item 7 a and b):** what made a build matter was not another piece but a reward for the fourth and sixth piece of one
> line (SPECIALIST, `src/Specialist.cs`), together with a campaign that is lost later: a quarter fewer hostiles in missions 3 to 6, more HP per
> hostile from mission 7. FORTIFIED and RAPID DEPLOY left the offers and armor stops at 3. Section 0's "enemies answer in kind, not in HP" is
> therefore no longer the whole truth. Doctrines come after every mission, not five a run (section 1). Numbers and the levers that did
> nothing: `docs/measurements/builds-2026-12/README.md`.
> **As built (clean-up, 2027-01-01):** the restore switches of steps 2, 4 and 5 in section 9 (`XP`, `THROWCOST`, `CARRY`, `GEARSLOTS`) are gone with the old
> rules; `TRAVERSE=0` stays. The handlers of RunGun, Blitz, Steady and Suppress (section 0) are deleted.

## 0. Core idea, and what the code says today

**A rank is a verb, gear is a decision with a name on it, and doctrine is the rule the squad plays by.**
Power grows as things to DO per turn (verbs, extra attacks, reactions, area), not as +aim. Three sources
(rank, gear, doctrine) share one tag vocabulary so they combine. Enemies answer in kind, not in HP.

Review claims, checked:
- **2-3 passive perks per soldier: true.** Rank is kill count only: `KillReq = 0,1,3,6,10,15,21,28`
  (`Run.cs:660`), advanced in `PromoteEligible` (`Run.cs:1717`); kills are credited to the killer alone
  (`Game.cs:3968`). All 19 offered perks are passive reads (`Unit.cs:825-834`, text `Unit.cs:907-931`).
- **Content: 19 offered perks (23 enum members), 16 boons (`Run.cs:47-69`), 6 mods (`Unit.cs:32`), 10 specs
  (`Unit.cs:69-77`), 5 shop items (`Game.cs:416`).** One live active per class, derived from the class string
  (`Unit.cs:455-463`); four more kinds (RunGun, Blitz, Steady, Suppress) still have handlers and no owner
  (`Game.cs:6974-7020`).
- **10-12 hand edits per upgrade: true.** No effect data; `HasPerk/HasBoon/HasSpec/HasMod` are tested at ~135
  sites in 12 non-test files (Combat 32, Game 33, Run 19, Hud 16, Events 14, Unit 11).
- **18 verbs: true** (`Hud.cs:1450-1467`): 12 always-on cells (`Hud.cs:1626-1640`) plus 6 contextual offers
  (`Hud.cs:1691-1697`). The gate that hides a verb already exists: `Game.VerbRevealed` (`Game.cs:956`).
- **The shop places gear for the player:** mods go to "fewest mods first" (`Game.cs:8487`), stims to the lowest
  max HP (`Game.cs:8570`). A purchase is not a build decision today.
- **Enemies inflate:** every hostile gets `+bump` HP and aim, `bump = pace-1` = 0..5 (`Mission.cs:1540`,
  added per archetype in `SelectArchetype`), on bodies of 3-12 HP. Headcount is `4 + pace` (`Mission.cs:1525`).
- **Grenade and item end the turn, one charge each** (`Game.cs:5992`, `6027`; refill `Mission.cs:529`).
- Keep: one shared per-turn refund guard for ADRENALINE, MOMENTUM and the flank-kill refund
  (`Game.cs:4007-4059`); noise-driven patrols on every big-board pod but the objective's (`Game.Patrol.cs:23-36`).

## 1. What the player feels, and the power budget

Power index = kill tempo (enemy HP removed per player turn) of the squad a build-focused bot has at that
mission, against one fixed 8-body force on 18x11, mission 1 = 100 (`SIGHTLINE_POWERTEST`, step 10). All (target).

| mission | index | squad | feel | new since the last row, and its source |
|---|---|---|---|---|
| 1 (18x11) | 100 | 4 rookies | "I have five buttons and a plan." Gun, cover, flank, one frag. | class = gun + stats; draft doctrine |
| 3 (first big) | 150 | 4, rank 2 | "Each soldier does one thing nobody else can." | signature verb (R1), spec fork (R2), ~3 gear |
| 5 | 220 | 5, rank 3-4 | "My two best soldiers set each other up." First combo lands. | 2nd verb (R3), 1st talent (R4), 2 doctrines, ~8 gear |
| 8 | 320 | 6, rank 4-5 | "This squad is a machine, and losing a part would hurt." | capstones (R5), 4 doctrines, ~16 gear, a prototype |
| 10 (finale) | 400 | 6, rank 5-6 | "Spend everything." Capstones and charges are the finale's currency. | last talent (R6), 5 doctrines, ~20 gear |

Budget of the +300: bodies +50 (the existing 4/5/6 deploy, `Run.cs:692`), rank verbs and talents +130, gear +70,
doctrine +50. The enemy grows by headcount only (5 to 10) and by kind (section 8), so at mission 10 the squad
is about 2x ahead on raw tempo and the answer pods take that back by denying the verbs. Stakes: every index
point sits on a soldier; a death removes a rank track and the gear on the body.

## 2. Verbs: a rookie bar of 5

Rookie bar: **FIRE [1], OVERWATCH [2], HUNKER [3], FRAG [4], RELOAD [R]**. Contextual, shown only when legal:
**USE [H], TEND [E], BOARD [J], CALL EVAC [Z]**. A full kit adds **SIGNATURE [5], UTILITY B [6], VERB 2 [7],
CAPSTONE [8]**: 9 buttons at most. Keys 7/8/9 are freed by the cuts. Seam: `VerbRevealed` + the cell array.

Two rule changes carry the bar: (a) **one attack per turn is a shot OR a throw**; a throw costs 1 action and
no longer ends the turn (sets `FiredThisTurn`); (b) one generic targeting mode replaces the eight mode bools
(the reset list at `Game.cs:5982`).

| # | verb today | fate |
|---|---|---|
| 1 | FIRE | keep |
| 2 | GRENADE | **gear**: FRAG in utility slot A, issued to every rookie; 1 action, counts as the attack |
| 3 | ABILITY | keep as SIGNATURE, **unlocked at rank 1** |
| 4 | UTILITY ITEM | **gear**: utility slot B (opens at rank 2, class default issued free); class no longer fixes it |
| 5 | SHOVE | **merged into GRAPPLE** (Assault): adjacent foe is shoved away, a foe at 2 is pulled; same budget already |
| 6 | DRAG | **merged into TEND**; dragging a healthy ally is cut |
| 7 | VAULT | **passive**: Ranger innate TRAVERSE, paths cross one low-cover tile at +1 cost; cut for others |
| 8 | OVERWATCH | keep; press again or click a tile for the cone |
| 9 | FOCUS | **merged into OVERWATCH** (click a tile = 90-degree cone at +15, `Combat.cs:90`) |
| 10 | BRACE | **passive talent** BRACE (reaction hits stagger at half damage); SHOCK DOCTRINE still lifts the halving |
| 11 | HUNKER | keep |
| 12 | HACK/PLANT/GRAB | contextual USE |
| 13 | BEACON | **cut** (already off on big-board extraction, ROADMAP B3) |
| 14 | EXTRACT | **cut**: carry the body or lead the asset into the zone and BOARD takes both |
| 15 | BOARD | contextual, keep |
| 16 | CALL EVAC | contextual, keep |
| 17 | STABILIZE | **merged into TEND**: stops the bleed-out and lifts the soldier; carrier moves at half, cannot attack; E sets down |
| 18 | RELOAD | keep |

TEND is combat.md's CARRY (LEFT BEHIND is the top cause of death, combat.md §7) and STABILIZE in one button.

## 3. The rank track and the active abilities

Seven steps, same shape for every class; the names stay (`Run.cs:656`).

| rank | reached (full attendance) | gives | choice |
|---|---|---|---|
| R1 SQUADDIE | after m1 | signature verb | none |
| R2 CORPORAL | after m2 | spec fork (the 10 existing, `Unit.cs:952`) + utility slot B | 1 of 2 |
| R3 SERGEANT | after m3-4 | second verb | 1 of 2 |
| R4 LIEUTENANT | after m5 | talent + second mod slot | 1 of 3 |
| R5 CAPTAIN | after m6-7 | capstone, once per mission | none |
| R6 MAJOR | after m9 | talent | 1 of 3 |
| R7 COLONEL | bonus XP only | talent | 1 of 3 |

Every verb below shows its range, cone or path on the board before the click, and one line in the tooltip.
"Attack" = uses the turn's one attack. Cooldowns count the owner's turns. Capstones are 1 charge per mission.

**ASSAULT** (rifle 3-5, 8 HP) takes positions apart. Signature GRAPPLE (exists): 1 action, cd 2, reach 2;
pull a foe 1 tile out of its cover or shove an adjacent one (2 collision damage, `Combat.cs:110`).
- BREACH (verb 2 A): 1 action, cd 2. Destroy one adjacent cover tile or door; foes within 1 of it are
  Disoriented 1 turn. *Question:* open the room for the squad, or keep the wall I am hiding behind?
  *Counter:* rushers and shotguns; the hole works both ways.
- RUN & GUN (verb 2 B, handler exists): free, cd 3. This turn you may attack twice; the second shot is -15
  (`Game.cs:114`). *Question:* two bullets, or one and a step out of sight? *Counter:* you did not move, so
  EXPOSED BY FIRE applies (+12 aim, +12 crit against you, `Combat.cs:85-86`); clip 4.
- FURY (capstone): free. Until end of turn each kill you make lets you attack again, 3 extra at most.
  *Question:* will the squad soften three bodies first? *Counter:* a miss ends it; SHIELD, spacing, ammo.

**RANGER** (shotgun 4-7, 7 HP, innate TRAVERSE) arrives where nobody is looking. Signature SLIPSTREAM
(exists): cd 3, a move that draws no overwatch.
- FLUSH (verb 2 A): attack, 1 action, cd 2, range 5, 1 ammo. No damage; the target must leave its tile and
  moves 2 tiles away from you, provoking overwatch. *Question:* who is watching before I flush?
  *Counter:* hunkered, pinned and mobility-0 bodies do not flush.
- SHADOW (verb 2 B): 1 action, cd 4. Concealed until you attack; foes see you only within 3; the strike is
  an ambush (+20 aim, +25 crit, `Combat.cs:81-82`). *Question:* an action now for a certain hit next turn?
  *Counter:* a patrol walking onto you; HOUND and DRONE detect at 5.
- CLEAN SWEEP (capstone): 2 actions. Draw a path up to your mobility; fire at up to 3 foes it passes next
  to, at normal odds; empties the clip. *Question:* is the lane free? *Counter:* enemy overwatch; you end deep.

**SHARPSHOOTER** (marksman rifle 5-7, 6 HP) decides who dies. Signature MARK (exists): 1 action, cd 2, squad
+10 aim on the target (`Combat.cs:95`).
- STEADY (verb 2 A, handler exists): 1 action, cd 2. Your next shot +25 aim, +20 crit (`Combat.cs:76-77`).
  *Question:* both actions for one near-certain crit, standing still? *Counter:* break line of sight; exposed.
- KILL LANE (verb 2 B): 1 action, cd 2. A cone overwatch with no range limit that may react to 2 movers
  this round (1 ammo each). *Question:* which approach do I close? *Counter:* smoke, the blind 270 degrees.
- CERTAIN SHOT (capstone): 2 actions. One shot at any visible foe that hits and crits. *Question:* which
  one body must not get its turn? *Counter:* it is weapon damage, not a kill: SHIELD and bosses survive it.

**GUNNER** (LMG 3-6, 10 HP) owns ground. Signature SUPPRESSING FIRE (exists): cd 2, ends turn, pins radius 1:
-30 aim, no dash (`Game.cs:6936`).
- SWEEP (verb 2 A): attack, ends turn, cd 3, 3 ammo. Fire at every foe in a 90-degree cone within 8, at
  most 4, each at -20. *Question:* wait a turn for the pod to bunch? *Counter:* cover counts; spacing; reload.
- DIG IN (verb 2 B): 1 action, no cooldown, lasts until you move. +2 armour and you cannot be flanked.
  *Question:* can the squad afford a gun that will not move? *Counter:* MORTAR, SAPPER, grenades.
- FINAL PROTECTIVE FIRE (capstone): 2 actions. Reload, then this enemy turn react to every mover in sight
  at -10 until the clip is empty. *Question:* is the push this turn or next? *Counter:* enemies that hold
  still (SNIPER), smoke, a 5-round clip.

**CORPSMAN** (SMG 2-4, 7 HP) keeps the machine running. Signature PATCH (exists): 1 action, cd 3, +4 HP
adjacent, stands a downed soldier up (`Game.cs:7028`).
- STIM (verb 2 A): 1 action, cd 3, adjacent ally. +1 action now and they may attack once more this turn.
  *Question:* whose second turn is worth the medic's? *Counter:* the medic stands next to the fighter.
- SCAN PULSE (verb 2 B): 1 action, cd 4. Reveal every hostile within 9 for 2 turns, through walls;
  revealed foes cannot ambush. *Question:* an action for knowledge before committing to a room?
  *Counter:* range 9 on a 40-wide board; it is loud (patrols hear it).
- MASS TRIAGE (capstone): 2 actions. Allies within 4 heal 3; downed allies in range stand at 3 HP.
  *Question:* hold it for the disaster or spend it for tempo? *Counter:* a clustered squad is a mortar target.

Signatures keep today's questions (whom to expose, where to slip, whom to focus, what to pin, whom to save)
and counters. Twenty actives, a soldier carries three: 5 exist, 2 reuse dormant handlers, 13 are new.

## 4. Branches, gear, doctrine, synergies

**Tags** (one flags enum): FLANK CLOSE LONG HIGH WATCH KILL PIN MARK BURN BLEED BLAST ARMOR MOVE STILL
STEALTH HEAL. Every row carries tags; offers and the codex group by them.

**Talents** (26): the 19 offered perks ported with today's numbers, BRACE (ex-verb), and six new: HIT AND RUN
(a kill grants a free 3-tile move), DEMOLITIONIST (frags radius 2, break high cover), PYRE (+2 damage vs
Burning), BLOODHOUND (+15 crit vs Bleeding), COVERING FIRE (overwatch also reacts to an enemy attack),
SPOTTER (foes you hit are Marked for the next allied shot). Offer = 1 of 3: two from the class line
(`Run.cs:2050`), one sharing a tag with something the soldier already owns. Cap 4 talents per soldier.

**Gear**: the player picks the soldier, always; re-slotting in the barracks is free; **gear on a dead or
left-behind soldier is lost.** Slots: mod x1 (x2 from R4), utility A, utility B (from R2), rig x1.
- Mods (8): SCOPE 14, EXTENDED MAG 10, HOLLOW POINT 14, STABILIZER 12, BIPOD 10, SUPPRESSOR 12 (existing,
  `Unit.cs:1046-1051`), INCENDIARY ROUNDS 14 (hits apply Burning 2), TRACER ROUNDS 12 (your hit Marks the target).
- Utilities (8, 1 charge per mission, 8 each): FRAG, SMOKE, FLASH, INCENDIARY, BARRICADE (existing), MEDKIT
  (+3 HP self or adjacent), STICKY (one tile, 5-6 damage, breaks its cover), DECOY (a noise at range 7;
  patrols walk to it, `Game.Patrol.cs:87`).
- Rigs (6): PLATING 8 (+1 armour), STIM RIG 8 (+3 max HP), BANDOLIER 10 (+1 charge on both utilities), SERVO
  HARNESS 12 (+1 mobility, carry at full speed), GHILLIE 10 (detected 2 tiles later), REACTIVE PLATE 12 (the
  first hit each mission deals 3 less).
- Prototypes (6, 26 each, at most one per slate, never two on one soldier): LINKED SIGHTS (when your overwatch
  fires, one adjacent ally on overwatch fires too), OVERCHARGE CELL (signature cooldown -1), SMART FRAGS
  (your blasts spare allies), ECHO MARK (MARK jumps to the nearest foe when its target dies), RECOIL HARNESS
  (attacking does not expose you), SALVAGE TAG (this soldier's gear returns to stores on death).

**Doctrine** (boons, 20): the 16 existing plus COMBINED ARMS (+1 damage per distinct state on the target among
Pinned, Marked, Burning, Bleeding; max +2), FIRE DISCIPLINE (a soldier's first reaction each round costs no
ammo), CHAIN OF COMMAND (using a capstone readies every signature), LOUD AND CLEAR (your noise draws patrols
from 4 tiles farther; ambush bonus +10). Offered after missions 2, 4, 6, 8 plus the draft: **5 per run, not
10** (today every barracks offers one, `Game.cs:2961`).

**Named synergies**
1. HAMMER AND ANVIL: FLUSH + KILL LANE or SENTINEL + FERVOR + RECLAIMER. Flush them into crit reactions.
2. PINCUSHION: SUPPRESSING FIRE + BREAKER (+20 crit vs pinned) + COMBINED ARMS.
3. FIRESTARTER: INCENDIARY + INCENDIARY ROUNDS + PYROMANIACS + PYRE, and GRAPPLE pulls bodies into the fire.
4. BLOOD TRAIL: VENOM + SWEEP (bleeds four at once) + BLOODHOUND + EXECUTIONER.
5. PAINTED TARGET: MARK + HEADHUNTER + TRACER ROUNDS + RUN & GUN + GUNSLINGER (second shot at full aim).
6. IMMOVABLE: DIG IN + BIPOD + ANCHOR + PLATING + VANTAGE on a roof.
7. REAPER: FURY + SCAVENGER (kill heals 2) + GRENADIER + EXTENDED MAG + STIM.
8. GHOST TEAM: SHADOW + GHOST + SUPPRESSOR + DECOY + GHILLIE. The task without the fight.
9. DEMOLITION: BREACH + STICKY + DEMOLITIONIST + BANDOLIER + SIEGEBREAKER. No cover survives.
10. WATCHTOWER: FINAL PROTECTIVE FIRE + FIRE DISCIPLINE + REFLEXES + BRACE + SHOCK DOCTRINE.
11. FIELD HOSPITAL: MASS TRIAGE + FIELD SURGEON + SERVO HARNESS + SALVAGE TAG. Nobody stays down.

**Archetypes**
- ASSAULT: *Breacher* (BREACHER, BREACH, shotgun, CLOSE QUARTERS); *Duelist* (RUN & GUN, GUNSLINGER, HOLLOW
  POINT); *Juggernaut* (JUGGERNAUT, PLATING, MOMENTUM, FURY as the finisher).
- RANGER: *Beater* (PATHFINDER, FLUSH, SMOKE); *Phantom* (PHANTOM, SHADOW, SUPPRESSOR, FIRST STRIKE);
  *Skirmisher* (SKIRMISHER, OUTRUNNER, HIT AND RUN, CLEAN SWEEP).
- SHARPSHOOTER: *Sentinel* (SENTINEL, KILL LANE, REFLEXES); *Headhunter* (HEADHUNTER, STEADY, EXECUTIONER,
  SCOPE); *Spotter* (rifle, TRACER ROUNDS, SPOTTER, MARKSMAN: makes the squad hit).
- GUNNER: *Anchor* (ANCHOR, DIG IN, BIPOD); *Area denial* (AREA DENIAL, SWEEP, BREAKER); *Watchtower*
  (GUARDIAN, COVERING FIRE, FINAL PROTECTIVE FIRE).
- CORPSMAN: *Surgeon* (FIELD SURGEON, MEDKIT, TANK); *Commander* (COMBAT MEDIC, STIM, SERVO HARNESS);
  *Scout-tech* (SCAN PULSE, DECOY, SMOKE, GHILLIE).

**Degenerate combos and the rule that stops each**
| combo | rule (one line in the codex, one check in code) |
|---|---|
| refunds: MOMENTUM + ADRENALINE + flank kill + STIM + HIT AND RUN | one bonus action per soldier per turn, from any source: widen the existing guard (`Game.cs:4007`) |
| extra attacks: RUN & GUN + STIM + FURY | grants do not add; attacks per turn = 1 + the best single grant |
| reaction loops: RECLAIMER + KILL LANE + FPF + FIRE DISCIPLINE | every reaction but the first costs ammo; RECLAIMER re-arms once per round |
| stun lock: BRACE + FLASH + BREACH every turn | a unit that lost an action is immune to losing one next turn (shown as STEELED) |
| armour: PLATING + FORTIFIED + ANCHOR + DIG IN + HARDENED | flat reduction caps at 3 and a hit always deals 1 |
| grenade rain: GRENADIER + BANDOLIER + 1-action throws | a throw is the turn's attack; GRENADIER refreshes once per turn |
| capstone refresh | nothing ever restores a capstone charge; CHAIN OF COMMAND names signatures only |
| squad-wide stealth | SHADOW hides one soldier; USE is loud (`EnemyHear`), so the task ends the silence |
| two prototypes on one carry | one prototype per soldier |

## 5. XP

`Unit.Xp` replaces kills as the rank key. Thresholds: **10, 25, 55, 90, 115, 160, 215** for R1..R7.

| source | XP | to whom |
|---|---|---|
| mission completed | 15 | every deployed soldier alive at the end, aboard or not; a soldier on the bench gets 8 |
| objective act (hack step, plant, grab, free the captive, PATCH or TEND a downed soldier) | 2, cap 4 per mission | the actor |
| kill | 1 to the killer and 1 to every soldier who damaged, marked, pinned, flushed or moved it this round; elites 2; cap 4 per mission | each |
| secondary goal | 3 | every deployed soldier |
| ELITE node cleared | +5 | every deployed soldier |

A full-attendance soldier earns 15 to 26 per mission: 135 guaranteed over nine missions (R5), about 162
typical (R6), 215 needs elite nodes or a near-perfect record. Skipping the fight on a task mission costs at most 4 of ~20. The killer
gets the same point as the assist, and the cap makes a fifth kill worth nothing, so feeding one soldier is
never right. A recruit joins with half the XP of the squad's best soldier and picks its backlog at once: a
death costs ranks, a talent and the gear, not a dead slot. IRON VETERANS and the event at `Events.cs:568` pay
XP instead of kills (+4 per old kill).

## 6. Economy

Income stays: `12 + 4*pace` per node (`Run.cs:1112`), + survivors (`Game.cs:2942`), +8 pitched, +14 elite,
-6 supply, +12 secondary. That is about 270-330 intel over nine shops at heat 0, 20-25 purchases at today's
prices, which is enough; what is wrong is that nothing asks the player anything.

- Slate, 6 cards: MEDKIT heal (6, fixed), 2 mods, 2 from utilities and rigs, 1 wild (35% prototype, 35%
  ADV. TRAINING at 16 = one talent pick, 30% a third gear card). One of the gear cards is drawn among rows
  that share a tag with something the squad owns; the rest are uniform.
- Prices: utilities 8, mods and rigs 8-14, prototype 26, re-arm 7 (`Game.cs:282`), salvage re-roll as today.
- 30 gear slots on a six-soldier squad against ~20 purchases: never full, so placement stays a question.
- **Choices in a run (target):** draft 3; rank picks 4 per full-track soldier, about 18; doctrines 5 (one in
  the draft); purchases about 20, each with a recipient; forks 9. **About 55, against about 23 real ones
  today** (13.6 perk picks measured in P69, 9 boon picks; purchases place themselves).
- Meta: WAR ROOM unlocks widen pools and never add power. A fresh profile has every verb, 20 talents, 16
  gear rows and 14 doctrines; unlocks add the rest and the prototypes. `StandingReserve` and `DeepReserve`
  (inert since P65) become PROTOTYPE LAB and DOCTRINE ARCHIVE.

## 7. Upgrades as data

```csharp
public enum UpId : ushort { None = 0 /* append-only; the ONE persisted upgrade key from now on */ }
public enum UpKind { Verb, Spec, Talent, Mod, Utility, Rig, Doctrine }   [Flags] public enum Tag { Flank = 1, /* ... */ }
public enum Stat { Aim, Crit, Damage, Armor, MaxHp, Mobility, Clip, Range, Charges, Cooldown, EnemyAim, DeploySlots }
public enum Cond { Always, Close, Long, HighGround, Flanking, Reaction, Unmoved, FromAmbush, TargetHurt,
                   TargetFull, TargetPinned, TargetMarked, TargetBurning, TargetBleeding, TargetHunkered }
public enum Scope { Self, Squad }   public enum TargetKind { Self, Foe, Ally, Tile, Cone, Path }
public enum Hook { None, Kill, Hit, Reaction, TurnStart, TileEntered, UtilityUsed, Damaged, MissionStart }
public readonly record struct Mod(Stat Stat, int Amount, Cond When = Cond.Always, Scope Scope = Scope.Self);
public sealed record Up(UpId Id, UpKind Kind, string Code, string Name, string Text, Tag Tags,
    string Classes = null, int Rank = 0, int Cost = 0, bool Prototype = false, Mod[] Mods = null,
    Hook Hook = Hook.None, Action<UpCtx> On = null, VerbDef Verb = null, float BotValue = 5f);
public sealed record VerbDef(int Actions, bool EndsTurn, bool IsAttack, int Cooldown, int Charges, int Ammo,
    TargetKind Target, int Range, Func<Game, Unit, TargetRef, bool> Can,
    Action<Game, Unit, TargetRef> Do, Func<Game, Unit, TargetRef, float> BotScore);
```
`Upgrades.All` is the one table. `Unit.Ups` (talents, spec, verbs, gear) and `Run.Doctrines` are lists of
`UpId`. Name, code, text, cost, class weight, offer pool, codex entry, shop card and bot value all read the row.

Hooks, each written once:
- **Stat mods:** `Upgrades.Collect(a, d, ctx, List<(string label, int aim, int crit)>)` inside `ComputeOdds`
  (`Combat.cs:265`); the tooltip prints that list instead of re-deriving it (`Hud.cs:2344`, arch F6). The same
  `Sum(unit, Stat)` feeds damage and armour in `Resolve`/`HardenedReduce`, `MoveBudget`, `Weapon.ApplyMods`
  (`Unit.cs:197`) and the per-mission refill (`Mission.cs:529`).
- **Events:** `Upgrades.Fire(Hook, ctx)` at `CreditKill` (`Game.cs:3966`), the hit (`Anim.cs:432`), the reaction
  and tile entry (`OnUnitEnteredTile`), `StartPlayerTurn`, the two throw sites, `EnvDamage`, `SetupMission`.
- **Verbs:** the bar, the hotkeys, the targeting preview, the codex and the bot enumerate `VerbsFor(unit)`.
- Conditions are a closed enum evaluated in one function; a new condition is the only reason to touch Combat.

So a new stat talent, mod or rig is **one row**; a triggered effect is a row and its `On`; a verb is a row
and its `Can/Do/BotScore`. No enum, switch, tooltip or shop edit.

**Saves.** `Perk`, `Boon`, `WeaponMod`, `Spec` are frozen: no member added or removed, fingerprints stay
(`SaveGame.cs:1307`). `UpId` is numbered in blocks so the migration is arithmetic: perks `1 + ordinal`, boons
`100 +`, mods `200 +`, specs `300 +`, new rows from 400, and `UpId` gets its own fingerprint. `UnitDto` gains
`List<int> Ups`, `int Xp` and `List<int> Gear` (slot order); `RunDto` gains `List<int> Doctrines`. On load, a
DTO without `Ups` is rebuilt from `Perks/WeaponMods/Spec` and `Xp = threshold[Rank]`; the old lists are still
written, empty, and never reused. Class default utilities are derived, as `ItemKindFor` is today. One
`CurrentSchema` bump; SAVETEST gets a pre-wave golden that must load into the same odds.

## 8. How the enemy answers

No stat inflation: **`bump` is capped at 2** (`Mission.cs:1540`; `SIGHTLINE_STATBUMP=1` restores), so a late
GRUNT has 7 HP, not 10, and the squad's damage stays legible. Headcount stays `4 + pace`; never bodies for area.
Difficulty then comes from which pods are on the board and what they do, on the systems that exist:

- **Answer pods.** Wave 4's authored templates carry one answer each, introduced on a fixed schedule so they
  are learnable; the node card shows the template icons, so the route is the player's counter-pick.

| from | pod | answers | how |
|---|---|---|---|
| m3 | PATROL PAIR (SCOUT + HUNTER) | stealth, slow squads | a beat; hears throws and capstones |
| m4 | SHIELD WALL (SHIELD + 2 GRUNT) | overwatch, SWEEP, FURY | followers advance in the shield's cover arc; no soft body |
| m5 | BATTERY (MORTAR + SPOTTER) | DIG IN, IMMOVABLE, clustering | indirect fire prefers soldiers who did not move |
| m6 | PACK (3 HOUND, patrols) | SHADOW, GHOST TEAM | detects concealed soldiers at 5; cheap bodies soak a capstone |
| m7 | AID STATION (MEDIC + BRUISER + GRUNT) | chip damage, BLOOD TRAIL | heals between your turns: kill order matters |
| m8 | COUNTER-SNIPER (SNIPER + SCREENER) | STEADY, KILL LANE, anyone EXPOSED | holds still (FPF and FLUSH bait), smokes its own approach |
| m9 | SAPPERS (2 SAPPER + CUSTODIAN) | cover and room control | break your cover, re-lock doors behind the squad |

- **Spacing.** From mission 6 a pod at rest keeps 2 tiles between bodies: SWEEP, frags and FURY need
  GRAPPLE, FLUSH or a pin to set them up. That is the synergy system doing the work.
- **Patrols.** No added bodies. Loud actions (throws, capstones, SCAN PULSE, BREACH) call `PatrolHear` at
  radius 12, so spending power pulls the next fight forward: a tempo price, readable on the board.
- **Rooms.** The objective's garrison takes the mission's answer pod; from mission 7 a second room holds
  another. A squad that out-scales the corridor still has to solve the room.
- **Signature verbs fire.** Answer pods get real planner scores for their one verb (they are 5% of enemy acts
  today, combat.md §8); an answer that never acts is a stat block.

## 9. Build order

Each step ships alone, merges to `main` through `qa-sweep.sh --full`, and sends a screenshot when anything
visible changes. Measurement is always: `search` policy, heat 0 and 4, slots 0-159, n=160 per cell, a fresh
same-tree baseline, one lever. `SIGHTLINE_UPOFF=CODE,CODE` (step 1) disables any rows, so every later row is
isolable without its own flag.

**What the bot must learn first, or every number below is noise.** The search is one-ply over
shoot/watch/hunker/reload/move (`Game.Reference.cs:316-330`); an active it cannot price reads as inert, as the
STEAL grab did. (a) Verbs enter the search as actions through `BotScore`, in the search's own units. (b)
Setup verbs (MARK, GRAPPLE, FLUSH, pin, STIM, BREACH) score the best follow-up of each soldier still to act,
a two-ply restricted to setups. (c) Cooldowns and charges carry a hold value: use only when the score beats
`cd x` the verb's average, and a capstone only above its 80th percentile or in the last third of a mission.
(d) A build policy for picks, purchases and slotting: `focus` (maximise shared tags), `random`, `none`.
**Health metric: focus minus random.** If it is under 5 points the synergies are decoration.

| # | step | restore | measure / gate |
|---|---|---|---|
| 0 | bot: verb scoring for the 5 live signatures, hold value, build policy | `BOTVERBS=0` | signature use rises above 1% each; win delta reported, not judged |
| 1 | `Up` table, modifier list, port perks/boons/mods/specs with identical numbers; `UPOFF` | identity | balance JSON byte-identical at h0 and h4, n=40; SAVETEST golden; tooltip lists every modifier |
| 2 | XP by objective and participation; recruit catch-up | `XP=kills` | rank at m10 by attendance; top soldier's kill share; rush vs clear XP within 20% |
| 3 | rank track on existing content: signature R1, spec R2, talents R4/R6 | `RANKTRACK=0` | picks per soldier 4+; mission 1-2 win rate (rookies lose a verb) |
| 4 | the bar: generic targeting mode, 5 rookie verbs, FOCUS/SHOVE/TEND/TRAVERSE/BRACE merges, BEACON and EXTRACT cut | `THROWCOST=0`, `CARRY=0`, `TRAVERSE=0` | screenshots m1 and m8; read each handler; LEFT BEHIND deaths; frag use share |
| 5 | gear slots, player-chosen recipient, utilities as gear, gear lost on death | `GEARSLOTS=0` | purchases per run; focus minus random |
| 6 | second verbs, one class per commit (5 commits) | `UPOFF` | each verb above 1% use in one policy; win delta per verb, forced on vs off |
| 7 | capstones (5 commits) | `UPOFF` | used in 60%+ of missions owned; no verb moves win rate more than 8 points alone |
| 8 | new talents, mods, rigs, prototypes, doctrines at 5 per run, slate | `BOONCADENCE=10`, `UPOFF` | no row picked above 60% or below 5% by `focus` |
| 9 | enemy answers: bump cap, spacing, loud actions, answer pods (needs wave 4) | `STATBUMP=1`, `ANSWERS=0` | each pod has a different best response; win rate returns to the pre-wave band |
| 10 | `POWERTEST`: index per mission against section 1; hand the ladder to wave 7 | none | mission-9 squad clears the mission-2 force in under half the turns |

Steps 0-5 change no content and already deliver the smaller bar, real choices and objective XP. Step 9 waits
for wave 4's templates; steps 6-8 will push win rates up until it lands, which is expected and stated.

## 9b. Lead's review (2026-12-23): approved, with two changes

1. **Capstones at 115 XP, not 130.** At 130 they arrive with two or three missions left, too late to be learned and
   enjoyed. At 115 a full-attendance soldier has one for missions 7-10.
2. **A verb may be cut only after every objective is shown to be winnable without it.** EXTRACT and BEACON are the
   ones at risk: check all objectives on 18x11 and on big boards, by hook, before the cell disappears.

Also binding: identity in step 1 is proven on `search` as well as `greedy`, because the search reads more of the
rules; and no step may leave a rookie on mission 1 with a dead button.

## 10. Left out, on purpose

- No change of scale: HP 6-10 and damage 3-7 stay. Power is verbs and tempo.
- No new class, weapon kind or status; no enemy using player verbs or counter-picking the build; no respec.
- Traits, scars, bonds and the three live contracts are untouched (ported into the table, not redesigned).
- `StartIntel`, `StartBoon`, `StartArmor` are carried-over power and contradict the owner's rule; they belong
  to wave 7's re-baseline, because removing them moves the ladder.
- LAST STAND, skirmish and daily get the table and the bar, no tuning. Wave 6's mid-mission save must
  persist cooldowns, charges and STEELED.
- Heat 4's steepness and the first-run rung: wave 7, after step 10 gives it a squad to measure.
