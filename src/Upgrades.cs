using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Sightline;

// UPGRADES AS DATA. Every perk, class fork, weapon mod and field doctrine is one row of Upgrades.All:
// its name, text, tags and price, the numbers it adds (Mods) and what it does when something happens (On).
// The shot tooltip prints the list ComputeOdds sums, so the two cannot disagree.
//
// A number is a row. A triggered effect is a row and its handler (Game.UpHooks.cs). A rule that changes how
// a verb works is read by name where the verb lives, and its row says where (Rule).

/// The one persisted upgrade key. APPEND-ONLY (SAVETEST pins it). The old enums keep their ordinals inside
/// blocks, so a save from before the table maps by arithmetic. New rows start at 400.
public enum UpId : ushort
{
    None = 0,
    LockOn = 1, Hardened = 2, Reflexes = 3, Bandolier = 4, CloseQuarters = 5,
    Marksman = 6, Deadeye = 7, Tank = 8, Sprinter = 9, Adrenal = 10,
    Executioner = 11, Guardian = 12, CoolHeaded = 13, Opportunist = 14, PointBlank = 15,
    GiantSlayer = 16, Bulwark = 17, Vanguard = 18, Skirmisher = 19, Gunslinger = 20,
    Vantage = 21, Breaker = 22, Siegebreaker = 23,
    Marksmen = 100, Fervor = 101, Executioners = 102, Fortified = 103, Grenadier = 104,
    Scavenger = 105, Adrenaline = 106, Venom = 107, Ghost = 108, RapidDeploy = 109,
    ShockDoctrine = 110, Terror = 111, FieldDrills = 112, Pyromaniacs = 113, FieldStores = 114,
    Reclaimer = 115,
    Scope = 200, ExtendedMag = 201, HollowPoint = 202, Stabilizer = 203, Bipod = 204,
    Suppressor = 205,
    Breacher = 301, Juggernaut = 302, Phantom = 303, Pathfinder = 304, Sentinel = 305,
    Headhunter = 306, AreaDenial = 307, Anchor = 308, FieldSurgeon = 309, CombatMedic = 310,
    // from here on a row belongs to no old enum: a talent reads as (Perk)(id - 1) and is listed by kind
    Brace = 400,
    // gear (Gear.cs)
    Frag = 420, Smoke = 421, Flash = 422, Incendiary = 423, Barricade = 424,
    Plating = 430, StimRig = 431, UtilityRig = 432,
    // second verbs 440-459, capstones 460-479 (Game.ClassVerbs.cs)
    Breach = 440, RunAndGun = 441, Flush = 442, Shadow = 443, Pierce = 444, KillLane = 445, Sweep = 446, DigIn = 447, Surge = 448, ScanPulse = 449, Fury = 460, Scythe = 461, CertainShot = 462, FinalFire = 463, MassTriage = 464,
    // pieces that work together (Synergy.cs)
    IncRounds = 480, Tracer = 481, Pyre = 482, Relay = 483, LeadStorm = 484, Vanish = 485, Wildfire = 486, PackHunt = 487, KillBox = 488, Volley = 489,
}

public enum UpKind { Talent, Spec, Mod, Doctrine, Utility, Rig, Verb, Capstone }

/// What a Mod adds to. Each is read in exactly one rule.
public enum Stat
{
    Aim, Crit, EnemyAim, ReactAim,                    // a shot: ComputeOdds, Resolve
    Armor, CritArmor,                                 // HardenedReduce
    MaxHp, Mobility,                                  // once, when the upgrade is taken
    WeaponAim, WeaponCrit, Damage, Clip, Range,       // Weapon.ApplyMods
    Grenades, ItemCharges, Charges, DeploySlots,      // the kit at deploy (Charges: each utility slot)
    GrappleReach, PinRadius, PatchReach, PatchHeal, SlipCost, SlipCooldown,   // the signature verbs
    RoutTurns, FieldCraft, FireTurns,
    ShotDamage,                                       // a shot, after its odds: both ends of the damage band
}

/// When a Mod counts. Evaluated in one place (Upgrades.Met).
public enum Cond
{
    Always, Close, Long, HighGround, Flanking, Reaction, Unmoved, SelfSturdy,
    TargetHurt, TargetFull, TargetPinned, TargetHunkered, TargetBurning,
}

public enum Scope { Self, Squad }
public enum Hook { None, Kill, Hit, Reaction }

/// `Unless`: skipped when the owner also has that upgrade (two sources of one effect never add up).
public readonly record struct Mod(Stat Stat, int Amount, Cond When = Cond.Always, Scope Scope = Scope.Self, UpId Unless = UpId.None);

/// What a triggered upgrade is told.
public readonly record struct UpCtx(Game G, Unit Actor, Unit Target);

public sealed record Up(UpId Id, UpKind Kind, string Code, string Name, string Text, Tag Tags,
    string Classes = null, string Flavour = "", int Cost = 0, bool Retired = false, Mod[] Mods = null,
    Hook Hook = Hook.None, Action<UpCtx> On = null, string Rule = null, int Cd = 0);

/// The shot a condition is asked about.
public struct ShotCtx { public Unit A, D; public float Dist; public bool HighGround, Flanked; }

/// One line of the shot: what it is called and what it adds. Base lines are the gun and the soldier.
public readonly record struct ShotLine(string Label, int Aim, int Crit, string Note, bool Base);

/// Adds up a shot. The lines are optional: the AI prices thousands of shots a turn and needs only the sums.
public struct ShotSum
{
    public int Aim, Crit, Damage;
    public bool NoCrit;                 // a hunkered target: crit reads 0, so no line may promise any
    public List<ShotLine> Lines;
    public void Add(string label, int aim, int crit = 0, string note = null, bool isBase = false)
    {
        if (NoCrit) crit = 0;
        Aim += aim; Crit += crit;
        if (Lines != null && (aim != 0 || crit != 0 || note != null)) Lines.Add(new ShotLine(label, aim, crit, note, isBase));
    }
    public void AddDamage(string label, int n) { if (n == 0) return; Damage += n; Lines?.Add(new ShotLine(label, 0, 0, $"+{n} damage", false)); }
}

public static class Upgrades
{
    static Mod M(Stat s, int n, Cond c = Cond.Always, UpId unless = UpId.None) => new(s, n, c, Scope.Self, unless);
    static Mod Q(Stat s, int n, Cond c = Cond.Always) => new(s, n, c, Scope.Squad);

    public static readonly Up[] All =
    {
        // promotion perks
        new(UpId.LockOn, UpKind.Talent, "LCK", "LOCK-ON", "+15 aim vs flanked targets", Tag.Flank,
            Mods: new[] { M(Stat.Aim, Unit.PerkAim, Cond.Flanking) }),
        new(UpId.Hardened, UpKind.Talent, "HRD", "HARDENED", "-1 damage taken, and -3 more from crits (tank)", Tag.Armor,
            Mods: new[] { M(Stat.Armor, Unit.HardenedFlat), M(Stat.CritArmor, Unit.HardenedCrit) }),
        new(UpId.Reflexes, UpKind.Talent, "RFX", "REFLEXES", "overwatch shots rarely miss", Tag.Watch,
            Mods: new[] { M(Stat.ReactAim, Unit.ReflexesReactAim, Cond.Reaction) }),
        new(UpId.Bandolier, UpKind.Talent, "BND", "BANDOLIER", "+1 frag each mission", Tag.Blast,
            Mods: new[] { M(Stat.Grenades, 1) }),
        new(UpId.CloseQuarters, UpKind.Talent, "CQB", "CLOSE QUARTERS", "+15 aim within 4 tiles", Tag.Close,
            Mods: new[] { M(Stat.Aim, Unit.PerkAim, Cond.Close) }),
        new(UpId.Marksman, UpKind.Talent, "MRK", "MARKSMAN", "+15 aim beyond 7 tiles", Tag.Long,
            Mods: new[] { M(Stat.Aim, Unit.PerkAim, Cond.Long) }),
        new(UpId.Deadeye, UpKind.Talent, "DDE", "DEADEYE", "+15 crit chance", Tag.None,
            Retired: true),
        new(UpId.Tank, UpKind.Talent, "TNK", "TANK", "+3 max HP", Tag.Armor,
            Mods: new[] { M(Stat.MaxHp, Unit.TankHp) }),
        new(UpId.Sprinter, UpKind.Talent, "OUT", "OUTRUNNER", "+1 mobility, and moving never draws overwatch fire", Tag.Move | Tag.Flank,
            Mods: new[] { M(Stat.Mobility, Unit.SprinterMob) }, Rule: "moving draws no reaction (Combat.IgnoresOverwatch)"),
        new(UpId.Adrenal, UpKind.Talent, "MOM", "MOMENTUM", "a kill on your turn refunds +1 action (once per turn)", Tag.Kill,
            Hook: Hook.Kill, On: Game.UpMomentum),
        new(UpId.Executioner, UpKind.Talent, "EXC", "EXECUTIONER", "+25 crit vs targets below half HP (finisher)", Tag.Kill,
            Mods: new[] { M(Stat.Crit, Unit.ExecutionerCrit, Cond.TargetHurt) }),
        new(UpId.Guardian, UpKind.Talent, "GRD", "GUARDIAN", "overwatch reactions ignore the aim penalty + crit hard", Tag.Watch,
            Mods: new[] { M(Stat.ReactAim, Unit.GuardianReactAim, Cond.Reaction), M(Stat.Crit, Unit.GuardianReactCrit, Cond.Reaction) }),
        new(UpId.CoolHeaded, UpKind.Talent, "CLH", "COOL-HEADED", "enemies shooting you take -8 aim; immune to Disoriented", Tag.Armor,
            Mods: new[] { M(Stat.EnemyAim, -Unit.CoolHeadedEvade) }, Rule: "never Disoriented (Unit.AddStatus)"),
        new(UpId.Opportunist, UpKind.Talent, "OPP", "OPPORTUNIST", "+18 crit vs flanked targets (out-positioned their cover)", Tag.None,
            Retired: true),
        new(UpId.PointBlank, UpKind.Talent, "PBK", "POINT BLANK", "+20 crit within 2 tiles", Tag.None,
            Retired: true),
        new(UpId.GiantSlayer, UpKind.Talent, "FST", "FIRST STRIKE", "+15 crit vs full-HP targets (alpha strike on a fresh foe)", Tag.Stealth | Tag.Mark,
            Mods: new[] { M(Stat.Crit, Unit.FirstStrikeCrit, Cond.TargetFull) }),
        new(UpId.Bulwark, UpKind.Talent, "PLT", "PLATING", "-2 damage from every hit while at/above half HP (ablative plating)", Tag.Armor,
            Mods: new[] { M(Stat.Armor, Unit.BulwarkFlat, Cond.SelfSturdy) }),
        new(UpId.Vanguard, UpKind.Talent, "VAN", "VANGUARD", "+28 crit vs adjacent flanked targets (breach and finish)", Tag.None,
            Retired: true),
        new(UpId.Skirmisher, UpKind.Talent, "SKR", "SKIRMISHER", "after you fire, your move this turn draws no overwatch (shoot, then slip away)", Tag.Move,
            Rule: "the same, after firing"),
        new(UpId.Gunslinger, UpKind.Talent, "GUN", "GUNSLINGER", "your rushed second shot each turn fires at full aim (double-tap)", Tag.Kill | Tag.Mark,
            Rule: "no snap penalty on the second shot"),
        new(UpId.Vantage, UpKind.Talent, "VNT", "VANTAGE", "+15 crit while firing from high ground (hold the vantage)", Tag.High | Tag.Long,
            Mods: new[] { M(Stat.Crit, Unit.VantageCrit, Cond.HighGround) }),
        new(UpId.Breaker, UpKind.Talent, "BRK", "BREAKER", "+20 crit vs a suppressed or pinned target (punish the pinned)", Tag.Pin,
            Mods: new[] { M(Stat.Crit, Unit.BreakerCrit, Cond.TargetPinned) }),
        new(UpId.Siegebreaker, UpKind.Talent, "SGE", "SIEGEBREAKER", "+15 aim vs a hunkered target (dig them out)", Tag.Blast,
            Mods: new[] { M(Stat.Aim, Unit.SiegebreakerAim, Cond.TargetHunkered) }),

        // class forks
        new(UpId.Breacher, UpKind.Spec, "BRC", "BREACHER", "GRAPPLE also staggers: the foe loses overwatch + hunker and takes chip damage", Tag.Close | Tag.Blast,
            Classes: "ASSAULT", Flavour: "Hit first, hit hard — leave them reeling.", Rule: "stagger (Game.IssueGrapple)"),
        new(UpId.Juggernaut, UpKind.Spec, "JUG", "JUGGERNAUT", "+2 innate armor, but GRAPPLE reaches only a foe beside you (it shoves, never pulls)", Tag.Armor | Tag.Close,
            Classes: "ASSAULT", Flavour: "An armored wall that knocks the front line down.", Mods: new[] { M(Stat.Armor, Combat.SpecArmor), M(Stat.GrappleReach, -1) }),
        new(UpId.Phantom, UpKind.Spec, "PHN", "PHANTOM", "after a SLIPSTREAM, your next shot strikes from ambush (+aim/+crit)", Tag.Stealth | Tag.Flank,
            Classes: "RANGER", Flavour: "Slip the lines, then strike from nowhere.", Rule: "ambush shot (Game.DoAbility)"),
        new(UpId.Pathfinder, UpKind.Spec, "PTH", "PATHFINDER", "SLIPSTREAM is truly free (0 actions) and cools down faster (3 -> 2)", Tag.Move,
            Classes: "RANGER", Flavour: "Always moving. Never caught.", Mods: new[] { M(Stat.SlipCost, -1), M(Stat.SlipCooldown, -1) }),
        new(UpId.Sentinel, UpKind.Spec, "SNT", "SENTINEL", "your overwatch shots have no aim penalty and crit hard, as with GUARDIAN", Tag.Watch,
            Classes: "SHARPSHOOTER", Flavour: "Nothing crosses your lane and lives.", Mods: new[] { M(Stat.ReactAim, Unit.GuardianReactAim, Cond.Reaction, UpId.Guardian), M(Stat.Crit, Unit.GuardianReactCrit, Cond.Reaction, UpId.Guardian) }),
        new(UpId.Headhunter, UpKind.Spec, "HHT", "HEADHUNTER", "your MARK also paints the foe for squad-wide +crit (not just +aim)", Tag.Mark | Tag.Kill,
            Classes: "SHARPSHOOTER", Flavour: "Paint the target. The squad does the rest.", Rule: "the mark paints for crit"),
        new(UpId.AreaDenial, UpKind.Spec, "ADN", "AREA DENIAL", "SUPPRESSING FIRE pins a wider 5x5 footprint (denies a whole zone)", Tag.Pin | Tag.Watch,
            Classes: "GUNNER", Flavour: "Own the ground. Make them flinch.", Mods: new[] { M(Stat.PinRadius, 1) }),
        new(UpId.Anchor, UpKind.Spec, "ANC", "ANCHOR", "+2 innate armor, but SUPPRESSING FIRE pins only the single target (no splash)", Tag.Armor | Tag.Still,
            Classes: "GUNNER", Flavour: "The anchor that doesn't break.", Mods: new[] { M(Stat.Armor, Combat.SpecArmor), M(Stat.PinRadius, -1) }),
        new(UpId.FieldSurgeon, UpKind.Spec, "SRG", "FIELD SURGEON", "PATCH also clears all status effects and counts as a mission of rest for a wound, once a mission for each soldier", Tag.Heal,
            Classes: "CORPSMAN", Flavour: "Back in the fight, and off the bench sooner.", Rule: "triage (Game.DoAbility)"),
        new(UpId.CombatMedic, UpKind.Spec, "MED", "COMBAT MEDIC", "PATCH reaches farther (2 tiles), can target yourself, but heals 1 less", Tag.Heal | Tag.Move,
            Classes: "CORPSMAN", Flavour: "A medic who keeps shooting — and keeps everyone up.", Mods: new[] { M(Stat.PatchReach, 1), M(Stat.PatchHeal, -1) }, Rule: "may patch itself"),

        // talents that never had a Perk member
        new(UpId.Brace, UpKind.Talent, "BRC", "BRACE", "your overwatch hits STAGGER the mover (it loses its actions this turn), at half damage", Tag.Watch,
            Rule: "the watch interrupts (Game.SetWatch)"),

        // weapon mods
        new(UpId.Scope, UpKind.Mod, "SCP", "SCOPE", $"+{WeaponModDef.ScopeAim} aim; holds accuracy at long range", Tag.Long,
            Cost: WeaponModDef.ScopeCost, Mods: new[] { M(Stat.WeaponAim, WeaponModDef.ScopeAim) }, Rule: "softens range falloff (Weapon.Scoped)"),
        new(UpId.ExtendedMag, UpKind.Mod, "MAG", "EXTENDED MAG", $"+{WeaponModDef.MagClip} clip (fewer reloads)", Tag.Watch | Tag.Kill,
            Cost: WeaponModDef.MagCost, Mods: new[] { M(Stat.Clip, WeaponModDef.MagClip) }),
        new(UpId.HollowPoint, UpKind.Mod, "HP", "HOLLOW POINT", $"+{WeaponModDef.HollowCrit} crit, +{WeaponModDef.HollowDmg} damage", Tag.Kill,
            Cost: WeaponModDef.HollowCost, Mods: new[] { M(Stat.WeaponCrit, WeaponModDef.HollowCrit), M(Stat.Damage, WeaponModDef.HollowDmg) }),
        new(UpId.Stabilizer, UpKind.Mod, "STB", "STABILIZER", $"+{WeaponModDef.StabilizerAim} aim, +{WeaponModDef.StabilizerRange} range", Tag.Long,
            Cost: WeaponModDef.StabilizerCost, Mods: new[] { M(Stat.WeaponAim, WeaponModDef.StabilizerAim), M(Stat.Range, WeaponModDef.StabilizerRange) }),
        new(UpId.Bipod, UpKind.Mod, "BPD", "BIPOD", $"+{WeaponModDef.BipodAim} aim while this soldier hasn't moved this turn", Tag.Still | Tag.Watch,
            Cost: WeaponModDef.BipodCost, Mods: new[] { M(Stat.Aim, WeaponModDef.BipodAim, Cond.Unmoved) }),
        new(UpId.Suppressor, UpKind.Mod, "SUP", "SUPPRESSOR", "Ambush shots wake only the group you hit, not all in sight", Tag.Stealth,
            Cost: WeaponModDef.SuppressorCost, Rule: "ambush wakes one pod (Game.BreakConcealment)"),

        // field doctrines (squad-wide)
        new(UpId.Marksmen, UpKind.Doctrine, "MRK", "MARKSMEN", "Squad +12 aim at long range", Tag.Long,
            Mods: new[] { Q(Stat.Aim, Combat.BoonMarksAim, Cond.Long) }),
        new(UpId.Fervor, UpKind.Doctrine, "FVR", "FERVOR", $"Overwatch shots in their turn: +{Combat.BoonFervorCrit} crit", Tag.Watch,
            Mods: new[] { Q(Stat.Crit, Combat.BoonFervorCrit, Cond.Reaction) }),
        new(UpId.Executioners, UpKind.Doctrine, "EXE", "EXECUTIONERS", "Squad +20 crit vs targets below half HP", Tag.Kill,
            Mods: new[] { Q(Stat.Crit, Combat.BoonExecCrit, Cond.TargetHurt) }),
        new(UpId.Fortified, UpKind.Doctrine, "FRT", "FORTIFIED", "Whole squad gains +1 armor (-1 damage/hit)", Tag.Armor,
            Mods: new[] { Q(Stat.Armor, 1) }),
        new(UpId.Grenadier, UpKind.Doctrine, "GRN", "GRENADIER", "A kill gives the killer their frag back (once a turn)", Tag.Blast | Tag.Kill,
            Hook: Hook.Kill, On: Game.UpGrenadier),
        new(UpId.Scavenger, UpKind.Doctrine, "SCV", "SCAVENGER", "A kill heals the killer +2 HP", Tag.Heal | Tag.Armor,
            Hook: Hook.Kill, On: Game.UpScavenger),
        new(UpId.Adrenaline, UpKind.Doctrine, "ADR", "ADRENALINE", "A kill grants the killer +1 action (once/turn)", Tag.Kill | Tag.Move,
            Hook: Hook.Kill, On: Game.UpAdrenaline),
        new(UpId.Venom, UpKind.Doctrine, "VNM", "VENOM", "Your hits make the target bleed: 1 HP for every tile it moves", Tag.Bleed | Tag.Watch,
            Hook: Hook.Hit, On: Game.UpVenom),
        new(UpId.Ghost, UpKind.Doctrine, "GHO", "GHOST", "Moving near foes never breaks concealment", Tag.Stealth | Tag.Move,
            Rule: "proximity never breaks concealment"),
        new(UpId.RapidDeploy, UpKind.Doctrine, "RPD", "RAPID DEPLOY", "Deploy one extra soldier all run", Tag.None,
            Mods: new[] { Q(Stat.DeploySlots, 1) }),
        new(UpId.ShockDoctrine, UpKind.Doctrine, "SHK", "SHOCK DOCTRINE", "BRACE: the staggering overwatch hits at full damage", Tag.Watch,
            Rule: "Combat.BraceFullDamage"),
        new(UpId.Terror, UpKind.Doctrine, "TRR", "TERROR", "Fleeing enemies flee 2 turns longer", Tag.Pin,
            Mods: new[] { Q(Stat.RoutTurns, Game.TerrorRoutBonus) }),
        new(UpId.FieldDrills, UpKind.Doctrine, "FDR", "FIELD DRILLS", "The whole squad hops low cover as a RANGER does, and carries the wounded at full speed", Tag.Move,
            Mods: new[] { Q(Stat.FieldCraft, 1) }, Rule: "Game.CanTraverse, Unit.MoveBudget"),
        new(UpId.Pyromaniacs, UpKind.Doctrine, "PYR", "PYROMANIACS", "Your fire burns 2 turns longer; the squad never catches fire", Tag.Burn | Tag.Armor,
            Mods: new[] { Q(Stat.FireTurns, 2) }, Rule: "the squad never burns (Unit.AddStatus)"),
        new(UpId.FieldStores, UpKind.Doctrine, "FST", "FIELD STORES", "Utility items carry 2 charges per mission, FRAGS not", Tag.Blast,
            Mods: new[] { Q(Stat.ItemCharges, 1) }),
        new(UpId.Reclaimer, UpKind.Doctrine, "RCL", "RECLAIMER", "A kill inside a focused-overwatch cone re-arms the watch", Tag.Watch | Tag.Kill,
            Hook: Hook.Reaction, On: Game.UpReclaimer),

        // ---- utilities: one charge a mission. What each does lives where it lands (Game.IssueItem, IssueGrenade).
        new(UpId.Frag, UpKind.Utility, "FRG", "FRAG", "Always hits: a 3x3 blast on both teams. Breaks low cover", Tag.Blast, Cost: 8, Rule: "GrenadeAnim"),
        new(UpId.Smoke, UpKind.Utility, "SMK", "SMOKE", "A cloud nobody can see or fire through", Tag.Move | Tag.Stealth, Cost: 8, Rule: "SmokeAnim"),
        new(UpId.Flash, UpKind.Utility, "FLH", "FLASH", "Everyone in the blast loses aim and overwatch", Tag.Close | Tag.Blast, Cost: 8, Rule: "FlashAnim"),
        new(UpId.Incendiary, UpKind.Utility, "INC", "INCENDIARY", "Sets a 3x3 on fire: denies ground, burns foes", Tag.Burn | Tag.Blast, Cost: 8, Rule: "IncendiaryAnim"),
        new(UpId.Barricade, UpKind.Utility, "BAR", "BARRICADE", "Puts low cover on an empty tile", Tag.Still | Tag.Armor, Cost: 8, Rule: "Game.IssueItem"),
        // ---- rigs
        new(UpId.Plating, UpKind.Rig, "PLT", "BALLISTIC PLATING", "+1 armor: every hit does 1 less", Tag.Armor, Cost: 8, Mods: new[] { M(Stat.Armor, 1) }),
        new(UpId.StimRig, UpKind.Rig, "STM", "STIM RIG", "+3 max HP", Tag.Armor | Tag.Heal, Cost: 8, Mods: new[] { M(Stat.MaxHp, 3) }),
        new(UpId.UtilityRig, UpKind.Rig, "UTL", "UTILITY RIG", "+1 charge in both utility slots", Tag.Blast, Cost: 10, Mods: new[] { M(Stat.Charges, 1) }),

        // second verbs: SERGEANT picks one of the class's two
        new(UpId.Breach, UpKind.Verb, "BRE", "BREACH", "blow open cover or a walled tile within 4; foes beside it are dazed. 1 action", Tag.Blast | Tag.Close,
            Classes: "ASSAULT", Flavour: "Doors are for guests.", Cd: 2, Rule: "Game.IssueBreach"),
        new(UpId.RunAndGun, UpKind.Verb, "RNG", "RUN & GUN", "one more action this turn, for one shot at most. Free", Tag.Move | Tag.Kill,
            Classes: "ASSAULT", Flavour: "Across the street, through the window.", Cd: 3, Rule: "Game.IssueRunAndGun"),
        new(UpId.Flush, UpKind.Verb, "FLU", "FLUSH", "a burst that does no harm: a foe within 6 runs 2 tiles away from you, through your squad's overwatch. 1 action, 1 round", Tag.Watch | Tag.Flank,
            Classes: "RANGER", Flavour: "Make them pick a worse place.", Cd: 2, Rule: "Game.IssueFlush"),
        new(UpId.Shadow, UpKind.Verb, "SHD", "SHADOW", "unseen for 2 turns by anyone over 3 tiles away; your next shot is an ambush and ends it. 1 action", Tag.Stealth | Tag.Move,
            Classes: "RANGER", Flavour: "They will swear nobody was there.", Cd: 4, Rule: "Game.HiddenFrom"),
        new(UpId.Pierce, UpKind.Verb, "PRC", "PIERCE", "one round rolls against everyone on a line, through cover, bodies and one wall. The second wall stops it, and so does a hill. 1 action, 1 round", Tag.Long | Tag.Kill,
            Classes: "SHARPSHOOTER", Flavour: "The first wall is only ever a suggestion.", Cd: 3, Rule: "Game.IssuePierce"),
        new(UpId.KillLane, UpKind.Verb, "KLN", "KILL LANE", "watch one way and fire at the first two moves in it, at full aim. Ends the turn", Tag.Watch | Tag.Still,
            Classes: "SHARPSHOOTER", Flavour: "Pick a street. Own it.", Cd: 2, Rule: "Game.IssueKillLane"),
        new(UpId.Sweep, UpKind.Verb, "SWP", "SWEEP", "one shot at each of the nearest 4 foes in a cone 12 long, at -10 aim. 1 action, 2 rounds", Tag.Pin | Tag.Kill,
            Classes: "GUNNER", Flavour: "Everybody gets one.", Cd: 3, Rule: "Game.IssueSweep"),
        new(UpId.DigIn, UpKind.Verb, "DIG", "DIG IN", "dig in and watch. Until you move: 2 less damage a hit, and low cover on every side for you and squadmates beside you. Ends the turn", Tag.Still | Tag.Watch,
            Classes: "GUNNER", Flavour: "This is the wall now.", Cd: 3, Rule: "Combat.DugCover"),
        new(UpId.Surge, UpKind.Verb, "SUR", "SURGE", "a squadmate beside you gets one more action this turn, and may attack again. 1 action", Tag.Heal | Tag.Kill,
            Classes: "CORPSMAN", Flavour: "You can sleep when it is quiet.", Cd: 3, Rule: "Game.IssueSurge"),
        new(UpId.ScanPulse, UpKind.Verb, "SCN", "SCAN PULSE", "for 2 turns the squad sees every hostile within 9 through walls, at +15 aim; their overwatch breaks. Loud: patrols come to it, but the squad stays hidden. 1 action", Tag.Mark | Tag.Stealth,
            Classes: "CORPSMAN", Flavour: "Nobody hides from a heartbeat.", Cd: 4, Rule: "Combat.ScanAim"),

        // capstones: CAPTAIN's gift, one use a mission
        new(UpId.Fury, UpKind.Capstone, "FUR", "FURY", "this turn, each of your next 3 kills gives the action back and lets you attack again. Free", Tag.Kill | Tag.Close,
            Classes: "ASSAULT", Flavour: "Do not stand between them and the next one.", Rule: "Game.CreditKill"),
        new(UpId.Scythe, UpKind.Capstone, "SCY", "SCYTHE", "dash, and fire once at each of the first 3 foes you pass within 2 tiles, at full aim from the nearest point. 2 actions, 1 round each", Tag.Move | Tag.Flank,
            Classes: "RANGER", Flavour: "One street, one breath.", Rule: "Game.RunShots"),
        new(UpId.CertainShot, UpKind.Capstone, "CRT", "CERTAIN SHOT", "one round at any foe the squad can see, at any range, through one wall at most: it hits, and it crits. 2 actions, 1 round", Tag.Long | Tag.Kill,
            Classes: "SHARPSHOOTER", Flavour: "It was over before the trigger.", Rule: "Game.CertainDamage"),
        new(UpId.FinalFire, UpKind.Capstone, "FPF", "FINAL FIRE", "reload, then fire at every move you see on the enemy's turn until the clip is empty. Ends the turn", Tag.Watch | Tag.Still,
            Classes: "GUNNER", Flavour: "Nobody crosses.", Rule: "Game.IssueFinalFire"),
        new(UpId.MassTriage, UpKind.Capstone, "TRI", "MASS TRIAGE", "everyone within 4 heals 3, you too, and the downed stand up at 3 HP and act next turn. 1 action", Tag.Heal,
            Classes: "CORPSMAN", Flavour: "Up. All of you. Up.", Rule: "Game.IssueTriage"),

        // pieces that make or use a state on the target. Which works with which: Synergy.All. The rules: Game.Synergies.cs
        new(UpId.IncRounds, UpKind.Mod, "IRD", "INCENDIARY ROUNDS", "Your hits set the foe on fire: 2 damage at the start of its turn", Tag.Burn,
            Cost: 14, Hook: Hook.Hit, On: Game.UpIncRounds),
        new(UpId.Tracer, UpKind.Mod, "TRC", "TRACER ROUNDS", "Your hits mark the foe for the whole squad until your next turn", Tag.Mark,
            Cost: 12, Hook: Hook.Hit, On: Game.UpTracer),
        new(UpId.Pyre, UpKind.Talent, "PYE", "PYRE", "+2 damage to a burning foe", Tag.Burn | Tag.Kill,
            Mods: new[] { M(Stat.ShotDamage, 2, Cond.TargetBurning) }),
        new(UpId.Relay, UpKind.Talent, "RLY", "RELAY", "when a marked foe dies, the mark jumps to the nearest foe this soldier sees", Tag.Mark,
            Rule: "Game.RelayMark"),
        new(UpId.LeadStorm, UpKind.Talent, "LDS", "LEAD STORM", "your hits pin the foe and every foe within 2 tiles of it: -30 aim, no dash", Tag.Pin | Tag.Watch,
            Hook: Hook.Hit, On: Game.UpLeadStorm),
        new(UpId.Vanish, UpKind.Talent, "VNS", "VANISH", "a kill from ambush or from a flank hides you, and your next shot is an ambush", Tag.Stealth | Tag.Kill,
            Hook: Hook.Kill, On: Game.UpVanish),
        new(UpId.Wildfire, UpKind.Doctrine, "WLD", "WILDFIRE", "Burning foes have -20 aim. When one dies, every foe within 3 tiles takes 3 damage and burns too", Tag.Burn,
            Rule: "Game.SpreadFire"),
        new(UpId.PackHunt, UpKind.Doctrine, "PKH", "PACK HUNT", "The first foe you wound each turn is marked. When a marked foe dies, each soldier who helped gets an action back and may attack again (once a turn each)", Tag.Mark,
            Rule: "Game.PackKill"),
        new(UpId.KillBox, UpKind.Doctrine, "KBX", "KILL BOX", "When a foe dies, every foe within 3 tiles is pinned: -30 aim, no dash. Cover does not help a pinned foe", Tag.Pin,
            Rule: "Combat.ComputeOdds"),
        new(UpId.Volley, UpKind.Doctrine, "VLY", "VOLLEY", "Twice a round, when a soldier on overwatch fires, the squadmate with the best shot fires too, at full aim and for no ammo", Tag.Watch,
            Rule: "Game.Volley"),
    };

    /// Can a player come across it at all? A piece of Synergy.cs that is switched off is not offered (older rows still are).
    public static bool Offered(UpId id) => !Out.Contains(id) && (id < UpId.IncRounds || Works(id));
    /// Rows no offer and no shop deals; whoever owns one keeps it, and it works. FORTIFIED and RAPID DEPLOY help every squad
    /// the same, and as a first pick were worth more than any plan. SIGHTLINE_OUT=CODE,CODE adds rows.
    public static readonly HashSet<UpId> Out = new() { UpId.Fortified, UpId.RapidDeploy };
    /// Rows by code, as SetOff reads them. Null `bad` = all found.
    public static List<UpId> Read(string list, out string bad)
    {
        var l = new List<UpId>(); bad = null;
        foreach (var raw in (list ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int k = raw.IndexOf(':'); string code = raw[(k + 1)..], kind = k < 0 ? null : raw[..k];
            var hit = All.Where(u => string.Equals(u.Code, code, StringComparison.OrdinalIgnoreCase)
                                  && (kind == null || string.Equals(u.Kind.ToString(), kind, StringComparison.OrdinalIgnoreCase))).ToList();
            if (hit.Count != 1) { bad = $"'{raw}' names {hit.Count} upgrades"; return l; }
            l.Add(hit[0].Id);
        }
        return l;
    }

    /// The rows of one kind a class can be offered, in table order.
    public static UpId[] ForClass(UpKind kind, string cls) => All.Where(u => u.Kind == kind && u.Classes == cls && !u.Retired).Select(u => u.Id).ToArray();

    static readonly Up[] _byId = Index();
    static Up[] Index() { var t = new Up[512]; foreach (var u in All) t[(int)u.Id] = u; return t; }
    public static Up Of(UpId id) => (int)id < _byId.Length ? _byId[(int)id] : null;

    // ---- which line a row belongs to ----
    // KILL had six doctrines and was the one line worth building. Two levers, one restore flag each (Program.cs):
    //   DOCLINES   a doctrine belongs to the line it helps: what heals or protects is ARMOR, what breaks a foe is PIN, what bleeds a mover is WATCH, what gives a step is MOVE
    //   HOLDLINES  a gun that pins or that fires better from where it stands is WATCH too, so that line has something to do on the squad's own turn
    public static bool DocLines = true;       // set with SetLines, never alone
    public static bool HoldLines = true;
    static readonly (UpId Id, Tag Was)[] _docWas = { (UpId.Scavenger, Tag.Kill | Tag.Heal), (UpId.Terror, Tag.Kill), (UpId.Venom, Tag.Bleed), (UpId.Pyromaniacs, Tag.Burn), (UpId.Adrenaline, Tag.Kill), (UpId.Ghost, Tag.Stealth) };
    static readonly (UpId Id, Tag Was)[] _holdWas = { (UpId.Bipod, Tag.Still), (UpId.AreaDenial, Tag.Pin), (UpId.LeadStorm, Tag.Pin) };
    static readonly Up[] _shipped = Index();
    public static void SetLines(bool doc, bool hold)
    {
        foreach (var (id, was) in _docWas) SetTags(id, doc ? _shipped[(int)id].Tags : was);
        foreach (var (id, was) in _holdWas) SetTags(id, hold ? _shipped[(int)id].Tags : was);
        (DocLines, HoldLines) = (doc, hold);
    }
    /// Give a row other tags. The table, the count on the soldier and the cards all read the same row.
    public static void SetTags(UpId id, Tag t)
    {
        int at = Array.FindIndex(All, u => u.Id == id);
        _byId[(int)id] = All[at] = All[at] with { Tags = t }; Specialist.Recount(id);
    }
    /// "CODE=KILL+HEAL,CODE=..." to price another table (SIGHTLINE_LINETAGS). Null, or what was wrong.
    public static string ReadTags(string list)
    {
        foreach (var raw in list.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var f = raw.Split('='); var id = Read(f[0], out string bad); if (bad != null || f.Length != 2) return bad ?? $"'{raw}' is not CODE=LINE+LINE";
            Tag t = Tag.None; foreach (var n in f[1].Split('+')) { if (!Enum.TryParse(n, true, out Tag one)) return $"'{n}' is no line"; t |= one; }
            SetTags(id[0], t);
        }
        return null;
    }

    // ---- SIGHTLINE_UPOFF: rows that are taken, shown and saved as usual but do nothing ----
    static readonly bool[] _off = new bool[512];
    public static readonly List<string> Off = new();
    public static bool Works(UpId id) => !_off[(int)id];

    /// Switch rows off by code. A code two rows share needs its kind ("DOCTRINE:MRK"). Null, or what was wrong.
    public static string SetOff(string list)
    {
        foreach (var raw in (list ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int k = raw.IndexOf(':'); string code = raw[(k + 1)..], kind = k < 0 ? null : raw[..k];
            var hit = All.Where(u => string.Equals(u.Code, code, StringComparison.OrdinalIgnoreCase)
                                  && (kind == null || string.Equals(u.Kind.ToString(), kind, StringComparison.OrdinalIgnoreCase))).ToList();
            if (hit.Count == 0) return $"'{raw}' is no upgrade code";
            if (hit.Count > 1) return $"'{raw}' is {string.Join(" and ", hit.Select(h => $"{h.Kind.ToString().ToUpperInvariant()}:{h.Code}"))}; name one";
            if (_off[(int)hit[0].Id]) continue;
            _off[(int)hit[0].Id] = true; Off.Add($"{hit[0].Kind.ToString().ToUpperInvariant()}:{hit[0].Code}");
        }
        return null;
    }
    public static void ClearOff() { Array.Clear(_off); Array.Clear(_idle); Off.Clear(); }
    /// SIGHTLINE_UPIDLE: they do nothing and still count for their line, so that a measurement can tell the piece from the specialist.
    static readonly bool[] _idle = new bool[512];
    public static bool Acts(UpId id) => !_off[(int)id] && !_idle[(int)id];
    public static string SetIdle(string list) { var ids = Read(list, out string bad); if (bad == null) foreach (var id in ids) _idle[(int)id] = true; return bad; }
    /// One soldier's own piece, one stat, as it stands now (telemetry).
    public static int One(UpId id, Stat s, Unit u) => Amount(id, s, Scope.Self, u, default);

    // ---- numbers ----
    /// SIGHTLINE_REACTLASTS=1: whoever has fired a reaction in the squad's own turn and gets an action back shoots their aimed shots as reactions too, FERVOR's crit included.
    public static bool ReactLasts;
    static bool Met(Cond c, Unit self, in ShotCtx x) => c switch
    {
        Cond.Always => true,
        Cond.Close => x.Dist <= Unit.CloseRange,
        Cond.Long => x.Dist >= Unit.LongRange,
        Cond.HighGround => x.HighGround,
        Cond.Flanking => x.Flanked,
        Cond.Reaction => self.Reacting || ReactLasts && self.ReactedThisTurn,       // up while Game works out the reaction
        Cond.Unmoved => !self.MovedThisTurn,
        Cond.SelfSturdy => self.MaxHp > 0 && self.Hp * 2 >= self.MaxHp,
        Cond.TargetHurt => x.D is { MaxHp: > 0 } t && t.Hp * 2 < t.MaxHp,
        Cond.TargetFull => x.D is { MaxHp: > 0 } t && t.Hp >= t.MaxHp,
        Cond.TargetPinned => x.D is { } t && (t.Suppress > 0 || t.Pinned > 0),
        Cond.TargetHunkered => x.D is { Hunkered: true },
        Cond.TargetBurning => x.D is { } t && t.HasStatus(StatusKind.Burning),
        _ => false,
    };

    /// Everything upgrades add to `a` shooting at `d`: the shooter's own, the squad doctrine, the target's evasion.
    public static void Collect(in ShotCtx x, ref ShotSum sum)
    {
        foreach (var id in x.A.Ups) Lines(id, x.A, x, Scope.Self, ref sum);
        if (x.A.Team == Team.Player) foreach (var b in Combat.RunBoons) Lines(UpIds.Of(b), x.A, x, Scope.Squad, ref sum);
        if (Specialist.Level(x.A) is > 0 and var lv) sum.AddDamage(sum.Lines == null ? null : Specialist.Label(x.A), Specialist.Adds(lv));
        foreach (var id in x.D.Ups)
        {
            if (!Acts(id) || Of(id)?.Mods is not { } mods) continue;
            foreach (var m in mods) if (m.Stat == Stat.EnemyAim && Met(m.When, x.D, x)) sum.Add(Of(id).Name, m.Amount);
        }
    }
    static void Lines(UpId id, Unit self, in ShotCtx x, Scope scope, ref ShotSum sum)
    {
        if (!Acts(id) || Of(id)?.Mods is not { } mods) return;
        int aim = 0, crit = 0, dmg = 0;
        foreach (var m in mods)
        {
            if (m.Scope != scope || (m.Stat != Stat.Aim && m.Stat != Stat.Crit && m.Stat != Stat.ShotDamage)) continue;
            if (!Met(m.When, self, x) || (m.Unless != UpId.None && self.HasUp(m.Unless))) continue;
            if (m.Stat == Stat.Aim) aim += m.Amount; else if (m.Stat == Stat.Crit) crit += m.Amount; else dmg += m.Amount;
        }
        sum.Add(Of(id).Name, aim, crit); sum.AddDamage(Of(id).Name, dmg);
    }

    /// One stat of one soldier: its own upgrades and, for the squad, the doctrine.
    public static int Sum(Unit u, Stat s, in ShotCtx x = default)
    {
        if (u == null) return 0;
        int n = 0;
        foreach (var id in u.Ups) n += Amount(id, s, Scope.Self, u, x);
        if (u.Team == Team.Player) foreach (var b in Combat.RunBoons) n += Amount(UpIds.Of(b), s, Scope.Squad, u, x);
        return n;
    }
    static int Amount(UpId id, Stat s, Scope scope, Unit u, in ShotCtx x)
    {
        if (!Acts(id) || Of(id)?.Mods is not { } mods) return 0;
        int n = 0;
        foreach (var m in mods)
            if (m.Stat == s && m.Scope == scope && Met(m.When, u, x) && (m.Unless == UpId.None || !u.HasUp(m.Unless))) n += m.Amount;
        return n;
    }

    /// The doctrine's own numbers, for rules that belong to the run and not to a soldier.
    public static int SumSquad(Run run, Stat s)
    {
        if (run == null) return 0;
        int n = 0;
        foreach (var id in run.Doctrines) if (Acts(id) && Of(id)?.Mods is { } mods) foreach (var m in mods) if (m.Stat == s) n += m.Amount;
        return n;
    }
    /// One upgrade's unconditional amount (weapon mods, stats granted when it is taken).
    public static int Flat(UpId id, Stat s)
    {
        if (!Acts(id) || Of(id)?.Mods is not { } mods) return 0;
        int n = 0; foreach (var m in mods) if (m.Stat == s) n += m.Amount; return n;
    }

    /// SPARE LOADS, bought for this mission: one more in every utility slot (src/Support.cs).
    public static int Spare;
    /// Grenades a soldier deploys with, and the most a resupply gives back.
    public static int Grenades(Unit u)
    {
        int slots = (u.UtilityIn(0) == ItemKind.Frag ? 1 : 0) + (u.UtilityIn(1) == ItemKind.Frag ? 1 : 0);
        return slots == 0 ? 0 : slots * (1 + Spare + Sum(u, Stat.Charges)) + u.BonusGrenades + Sum(u, Stat.Grenades);
    }
    /// Uses of whatever else is in a utility slot.
    public static int ItemUses(Unit u, int slot)
        => u.UtilityIn(slot) is ItemKind.None or ItemKind.Frag ? 0 : 1 + Spare + Sum(u, Stat.Charges) + Sum(u, Stat.ItemCharges);

    // ---- events ----
    /// Something happened: run the doctrine's handlers, then the soldier's own.
    public static void Fire(Hook h, in UpCtx c)
    {
        if (c.G?.RunState != null) foreach (var id in c.G.RunState.Doctrines) if (Acts(id) && Of(id) is { } r && r.Hook == h) r.On(c);
        foreach (var id in c.Actor.Ups) if (Acts(id) && Of(id) is { } r && r.Hook == h) r.On(c);
    }
}

/// The old enums as names for table rows.
public static class UpIds
{
    public const int PerkBase = 1, BoonBase = 100, ModBase = 200, SpecBase = 300;
    public const Perk Brace = (Perk)(UpId.Brace - PerkBase), Pyre = (Perk)(UpId.Pyre - PerkBase), Relay = (Perk)(UpId.Relay - PerkBase),
        LeadStorm = (Perk)(UpId.LeadStorm - PerkBase), Vanish = (Perk)(UpId.Vanish - PerkBase);
    public const Boon Wildfire = (Boon)(UpId.Wildfire - BoonBase), PackHunt = (Boon)(UpId.PackHunt - BoonBase), KillBox = (Boon)(UpId.KillBox - BoonBase), Volley = (Boon)(UpId.Volley - BoonBase);
    /// Is `v` a talent this build has? The Perk enum is frozen, so it cannot answer.
    public static bool IsPerk(int v) => v >= 0 && Upgrades.Of((UpId)(PerkBase + v))?.Kind == UpKind.Talent;
    public static UpId Of(Perk p) => (UpId)(PerkBase + (int)p);
    public static UpId Of(Boon b) => (UpId)(BoonBase + (int)b);
    public static UpId Of(WeaponMod m) => (UpId)(ModBase + (int)m);
    public static UpId Of(Spec s) => s == Spec.None ? UpId.None : (UpId)(SpecBase + (int)s);

    public static int BaseOf<T>() where T : struct, Enum =>
        typeof(T) == typeof(Perk) ? PerkBase : typeof(T) == typeof(Boon) ? BoonBase : typeof(T) == typeof(WeaponMod) ? ModBase : SpecBase;
    public static UpKind KindOf<T>() where T : struct, Enum =>
        typeof(T) == typeof(Perk) ? UpKind.Talent : typeof(T) == typeof(Boon) ? UpKind.Doctrine : typeof(T) == typeof(WeaponMod) ? UpKind.Mod : UpKind.Spec;
}

/// A list of UpIds seen as the list of one of the old enums, in the order they were taken. Writes go through.
public readonly struct UpView<T> : ICollection<T>, IReadOnlyList<T> where T : struct, Enum
{
    readonly List<UpId> _ups;
    public UpView(List<UpId> ups) => _ups = ups;
    static readonly int _base = UpIds.BaseOf<T>();
    static readonly UpKind _kind = UpIds.KindOf<T>();
    static readonly bool[] _mine = Enumerable.Range(0, 512).Select(i => Upgrades.Of((UpId)i)?.Kind == _kind).ToArray();
    static UpId Id(T v) => (UpId)(_base + Unsafe.As<T, int>(ref v));
    static T Val(UpId id) { int i = (int)id - _base; return Unsafe.As<int, T>(ref i); }

    public int Count { get { int n = 0; foreach (var id in _ups) if (_mine[(int)id]) n++; return n; } }
    public bool IsReadOnly => false;
    public T this[int i] { get { foreach (var id in _ups) if (_mine[(int)id] && i-- == 0) return Val(id); throw new ArgumentOutOfRangeException(nameof(i)); } }
    public void Add(T v) => _ups.Add(Id(v));
    public bool Remove(T v) => _ups.Remove(Id(v));
    public void RemoveAt(int i) => Remove(this[i]);
    public bool Contains(T v) => _ups.Contains(Id(v));
    public void Clear() => _ups.RemoveAll(id => _mine[(int)id]);
    public void CopyTo(T[] to, int at) { foreach (var v in this) to[at++] = v; }
    public List<R> ConvertAll<R>(Func<T, R> f) { var l = new List<R>(); foreach (var v in this) l.Add(f(v)); return l; }
    public IEnumerator<T> GetEnumerator() { foreach (var id in _ups) if (_mine[(int)id]) yield return Val(id); }
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
