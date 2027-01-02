using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// A perk choice presented in the barracks: pick A or B (or C — see Run.PerkOfferWidth).
///
/// P18 "THE SECOND AXIS" made two things about this offer variable that used to be fixed:
///  - its WIDTH (the COMBAT TRIALS war-room unlock turns every offer into a pick-1-of-3), and
///  - its RECIPIENT, for a BONUS offer. A rank-up offer belongs to the soldier who ranked up and
///    is never re-targetable; a BONUS perk (the ELITE / ONSLAUGHT card reward, the ADV. TRAINING
///    requisition, the field-event training arm) used to land on a RANDOM eligible survivor, which
///    is a non-decision in DESIGN.md §3.A's exact sense — the reward that most differentiates one
///    soldier from another, handed out by dice at the moment the player most wants a say.
/// The rolled recipient is kept (Rolled*) so that re-selecting them restores the pair the RNG
/// actually dealt; every OTHER candidate's pair is derived from `Seed` by a pure hash, so a
/// retarget costs ZERO Util.Rng draws and cannot be scummed by toggling between candidates.
public class PerkOffer
{
    public Unit Unit;
    public Perk A, B;
    public Perk C;            // third option; present only when HasC (COMBAT TRIALS)
    public bool HasC;
    public bool Bonus;        // true == a BONUS perk: the player may choose who receives it
    public int Seed;          // stable per-offer key for the pure-hash retarget derivation
    public Unit RolledUnit;   // the recipient the RNG dealt (restores the dealt pair on re-select)
    public Perk RolledA, RolledB, RolledC;
    public bool RolledHasC;
}

/// A one-time CLASS SPECIALIZATION FORK choice (W2), offered the first time a soldier reaches
/// Unit.SpecRank: pick A or B. Resolved in the barracks, on the PROMOTIONS screen, BEFORE the boon.
public class SpecOffer
{
    public Unit Unit;
    public Spec A, B;
    /// Set instead of A and B when the choice is the SERGEANT's second verb.
    public UpId VA, VB;
    public bool IsVerb => VA != UpId.None;
}

public enum RewardKind { None, Heal, BonusPerk }

/// Run-scoped BOONS (Hades boons / StS relics): a pick-1-of-3 modifier offered each barracks
/// that warps THIS run only (discarded at run end — the inverse of persistent perks). They are
/// combinatorial and lateral (not a power ladder), so every run plays differently. APPEND-ONLY
/// (the ordinal is the save key). Read in Combat.ComputeOdds (the aim/crit/armor ones, via a
/// static Combat.RunBoons set each mission) and in Game (the on-kill / concealment / deploy ones).
// APPEND-ONLY — new members at the END only; never reorder/remove (persisted by ordinal).
public enum Boon
{
    Marksmen,      // +aim at long range, squad-wide
    Fervor,        // overwatch reactions crit
    Executioners,  // +crit vs sub-half-HP targets, squad-wide
    Fortified,     // +1 effective armor, squad-wide
    Grenadier,     // a kill refreshes the killer's grenade
    Scavenger,     // a kill heals the killer +2 HP (run sustain)
    Adrenaline,    // a kill grants the killer +1 action this turn (cap 1/turn)
    Venom,         // a player hit applies Bleed to the target
    Ghost,         // moving near a foe does not break concealment
    RapidDeploy,   // +1 deploy slot this run
    // ---- W10 pool expansion: six VERB boons, one read each at a named chokepoint ----
    ShockDoctrine, // BRACE reactions deal FULL damage (Game.OnUnitEnteredTile brace halving skipped)
    Terror,        // broken enemies stay broken +2 turns (Game.RoutDurationFor at the pod-break site;
                   // redesigned per review — real pods spawn size 2, where the original 2/3 rout
                   // THRESHOLD was a functional no-op. Enum member name stays: persisted ordinal)
    FieldDrills,   // DRAG + VAULT twice per soldier per turn (Combat.FieldCraftLimit)
    Pyromaniacs,   // squad fire fields burn +2 turns; the squad never catches Burning (Unit.AddStatus)
    FieldStores,   // utility items but frags carry 2 charges/mission (Mission.Build). NOTE: designed as
                   // "QUARTERMASTER" but renamed — W9 shipped a MetaUnlock named Quartermaster
                   // (+1 shop slate slot) and two same-named rewards would be indistinguishable in
                   // the Codex/report vocabulary.
    Reclaimer,     // a kill inside a FOCUSED-overwatch cone re-arms the watcher's reaction (Game.KillUnit)
}

/// RUN CONTRACTS (W6): an opt-in, run-long RULESET trade-off chosen at the run-opening draft.
/// Boons are run BUFFS and Heat is run DIFFICULTY; a Contract changes the KIND of a run (two runs
/// play differently — DESIGN §3.F horizontal variety). DEFAULT = None, and the headless/autopilot
/// path never runs the draft, so Run.Contract stays None there → ZERO base-balance regression.
/// Each contract effect gates on `Run.Contract == X` and is INERT (a pure no-op) as None.
// APPEND-ONLY — new members at the END only; never reorder/remove (persisted by ordinal).
public enum Contract
{
    None,          // STANDARD — no ruleset change (the default; the only headless value)
    IronVeterans,  // no recruit backfill, but survivors gain rank faster (fewer bodies ↔ stronger vets)
    HighStakes,    // +50% mission Intel, but no between-mission field-heal (richer ↔ riskier)
    Spearhead,     // open unconcealed (no ambush), but the first three soldiers get +1 action on mission turn 1
    // ---- FUL-10: two contracts that engage the W9 veteran economy ----
    MercenaryClause, // veteran recalls half price (round up), but survivors are never enshrined
    LivingLegends,   // kills count double + Rank>=2 survivors pension out, but a KIA erases their reserve record
    // ---- the three WAR ROOM gifts, now a choice with a price (MetaProg.OrderOf; Game.TakeOrder) ----
    SupplyLine,      // Intel up front, less after every mission
    StandingOrders,  // a random doctrine up front, none after the first mission
    IssuedPlating,   // the founders are armored and slower
}

/// Names / codes / descriptions for the run contracts (mirrors BoonDef). `All` excludes None
/// (None is the implicit "STANDARD" opt-out shown in the draft).
public static class ContractDef
{
    public static readonly Contract[] All = { Contract.IronVeterans, Contract.HighStakes, Contract.Spearhead,
                                              Contract.MercenaryClause, Contract.LivingLegends,   // FUL-10
                                              Contract.SupplyLine, Contract.StandingOrders, Contract.IssuedPlating };
    /// SIGHTLINE_CONTRACTS=old restores both. IRON VETERANS: how many recruits still join after the four founders, dead or alive
    /// (it had none, so its squad stayed at four where every other grew to six). SPEARHEAD: how many soldiers get the action.
    public static int IronRecruits = 3, SpearMen = 3;
    public const int Founders = 4;
    public const int LoanIntel = 30, LoanBack = 4, OrdersSkip = 1, PlateArmor = 1, PlateSlow = 1;

    public static string Name(Contract c) => c switch
    {
        Contract.IronVeterans => "IRON VETERANS",
        Contract.HighStakes   => "HIGH STAKES",
        Contract.Spearhead    => "SPEARHEAD",
        Contract.MercenaryClause => "MERCENARY CLAUSE",
        Contract.LivingLegends   => "LIVING LEGENDS",
        Contract.SupplyLine      => "SUPPLY LINE",
        Contract.StandingOrders  => "STANDING ORDERS",
        Contract.IssuedPlating   => "ISSUED PLATING",
        _ => "STANDARD",
    };

    public static string Code(Contract c) => c switch
    {
        Contract.IronVeterans => "IRV",
        Contract.HighStakes   => "HST",
        Contract.Spearhead    => "SPR",
        Contract.MercenaryClause => "MRC",
        Contract.LivingLegends   => "LGD",
        Contract.SupplyLine      => "SUP",
        Contract.StandingOrders  => "ORD",
        Contract.IssuedPlating   => "IPL",
        _ => "STD",
    };

    public static string Desc(Contract c) => c switch
    {
        Contract.IronVeterans => IronRecruits == 0 ? "No replacement recruits, but survivors rank up faster" : $"{IronRecruits} recruits, then no more; survivors rank up faster",
        Contract.HighStakes   => "+50% mission Intel, but no field-heal between missions",
        Contract.Spearhead    => SpearMen >= 6 ? "Open unconcealed (no ambush), but +1 action on turn 1" : $"No ambush; first {SpearMen} soldiers get +1 action on turn 1",
        Contract.MercenaryClause => "Veteran recalls cost half, but survivors never join the reserve",
        Contract.LivingLegends   => "Kills count double and veterans pay pensions, but a KIA erases their reserve record",
        Contract.SupplyLine      => $"+{LoanIntel} Intel now, but {LoanBack} less after every mission",
        Contract.StandingOrders  => $"A second doctrine now, at random; none after mission {OrdersSkip}",
        Contract.IssuedPlating   => $"The founding squad has +{PlateArmor} armor, but moves {PlateSlow} tile less",
        _ => "No ruleset change",
    };

    public static string Flavor(Contract c) => c switch
    {
        Contract.IronVeterans => "The few. The proven.",
        Contract.HighStakes   => "Everything to gain. Everything to lose.",
        Contract.Spearhead    => "Hit first. Hit hard.",
        Contract.MercenaryClause => "Paid up front. Owed nothing after.",
        Contract.LivingLegends   => "Legends are written in ink. And blood.",
        Contract.SupplyLine      => "Spend it now. Owe it later.",
        Contract.StandingOrders  => "The orders came early. There will be no others.",
        Contract.IssuedPlating   => "Nobody outruns a bullet anyway.",
        _ => "Standard rules of engagement.",
    };

    /// Parse a SIGHTLINE_CONTRACT env value (case-insensitive: ironveterans|highstakes|spearhead|
    /// mercenaryclause|livinglegends) to a Contract; unknown/null => None. Lets the Program.cs
    /// harness hook be a one-liner.
    public static Contract Parse(string s) => (s ?? "").Trim().ToLowerInvariant() switch
    {
        "ironveterans" or "iron" or "irv" => Contract.IronVeterans,
        "highstakes"   or "stakes" or "hst" => Contract.HighStakes,
        "spearhead"    or "spr" => Contract.Spearhead,
        "mercenaryclause" or "mercenary" or "mrc" => Contract.MercenaryClause,   // FUL-10
        "livinglegends"   or "legends"   or "lgd" => Contract.LivingLegends,     // FUL-10
        "supplyline" or "sup" => Contract.SupplyLine,
        "standingorders" or "ord" => Contract.StandingOrders,
        "issuedplating" or "ipl" => Contract.IssuedPlating,
        _ => Contract.None,
    };
}

public static class BoonDef
{
    public static readonly Boon[] All =
    {
        Boon.Marksmen, Boon.Fervor, Boon.Executioners, Boon.Fortified, Boon.Grenadier,
        Boon.Scavenger, Boon.Adrenaline, Boon.Venom, Boon.Ghost, Boon.RapidDeploy,
        Boon.ShockDoctrine, Boon.Terror, Boon.FieldDrills, Boon.Pyromaniacs,
        Boon.FieldStores, Boon.Reclaimer,   // W10: the verb-boon expansion
        UpIds.Wildfire, UpIds.PackHunt, UpIds.KillBox, UpIds.Volley,
    };

    public static string Name(Boon b) => Upgrades.Of(UpIds.Of(b))?.Name ?? "BOON";

    public static string Desc(Boon b) => Upgrades.Of(UpIds.Of(b))?.Text ?? "";

    // short tag for the active-boons strip
    public static string Code(Boon b) => Upgrades.Of(UpIds.Of(b))?.Code ?? "?";
}

/// A pickable next-mission deployment: objective + a risk/reward modifier.
public class MissionCard
{
    public Objective Objective;
    public string ModName;       // RECON / STANDARD / ONSLAUGHT
    public int EnemyDelta;       // +/- to the hostile count
    public int StatDelta;        // +/- to the hostile stat bump
    public RewardKind Reward;
    public string RewardText;
}

/// A node on the branching campaign map (3.3). Each node is one mission: an
/// objective + difficulty + reward (carried in Card) plus a node "kind" that
/// flavours the encounter. Nodes are laid out in columns (one per mission) and
/// connected to 1-2 nodes in the next column, FTL/Slay-the-Spire style.
public enum NodeKind { Start, Combat, Elite, Supply, Boss, Event }   // Event appended (save-safe; W4 "?" beats)

/// A run-end MEMORIAL entry: a snapshot of a soldier at the moment they fell, captured for the
/// run-summary card's KIA roll. PRESENTATION ONLY — populated from Game.KillUnit, read by Hud.
public struct FallenRec
{
    public string Name;     // FullName (incl. earned nickname)
    public string Cls;      // class
    public string Rank;     // rank name at death
    public int Kills;       // confirmed kills earned over the run
    public int Mission;     // mission number on which they fell
    public bool Bled;       // bled out with nobody tending them
    public bool Open;       // went down to a shot they had no cover against
}

public class MissionNode
{
    public int Id;            // index into Run.Map
    public int Col;           // 0-based column; mission number = Col + 1
    public int Row;           // 0-based vertical slot within its column
    public int RowCount;      // nodes in this column (for layout)
    public NodeKind Kind;
    public Faction Faction = Faction.None;   // enemy faction for this fight (Wave 4); None = mixed force
    public MissionCard Card;  // objective + deltas + reward derived from Kind
    public List<int> Next = new();  // outgoing edges (node ids in the next column)
    public bool Visited;
    /// An EVENT of an older map (Run.MapRule below 6): the situation is all there is, no mission behind it.
    public bool NoFight;
    public AnswerKind[] Answers = Array.Empty<AnswerKind>();   // the pods with a rule of their own; a function of the seed, like the rest of the map
    public int Mission => Col + 1;
    // Intel paid for CLEARING this node -- the routing economy / opportunity cost. SUPPLY pays an
    // economy premium (rest stop that also banks intel), ELITE pays a risk-for-reward premium. Set
    // deterministically in GenerateMap (depth-scaled), so it round-trips on load (the map is
    // regenerated from MapSeed) -- NOT a persisted field.
    public int Intel;
    /// Of that, what its task adds or takes (Run.MapRule 5). Null on an older map, where PITCHED adds Run.PitchedPremium.
    public int? TaskPay;
}

/// One rung of the Heat / Ascension ladder (Hades' Pact of Punishment / StS Ascension).
/// Heat level H applies modifiers 1..H cumulatively, escalating difficulty for a bigger
/// requisition payout. The KNOBS reuse the existing difficulty plumbing wherever possible:
/// EnemyDelta/StatDelta thread into the SAME Mission.Build/SpawnEnemies params the
/// deployment cards already use; the Game-side flags (tighter first contact / no
/// concealment / harsher attrition) are read where those systems live. Definitions are
/// data, never persisted (only the chosen LEVEL is saved) — so re-tuning is safe.
public class HeatModifier
{
    public string Name;       // short ALL-CAPS callsign shown in the UI
    public string Desc;       // one-line "what it does"
    public int EnemyDelta;    // extra hostiles this rung adds (folds into Mission.Build enemyDelta)
    public int StatDelta;     // extra hostile stat bump this rung adds (folds into statDelta)
    public bool TighterContact;  // shrink sight/alert/reveal ranges by 1 (first contact comes sooner)
    public bool Exposed;         // squad deploys NOT concealed (no free ambush opener)
    public bool HarshAttrition;  // wounds last +1 mission and field-heal is halved
    public bool NoReinforcements; // the barracks stops backfilling fallen soldiers — losses shrink the squad
    public int AiTier;           // W6b: AI coordination tier this rung demands (0..2; MAX over active rungs -> Ai.Tier)
    public int Sight;            // tiles further a hostile notices the squad from
    public int Late;             // HP each hostile gains from mission 7 on, on top of Mission.LateHp
    public int Answer;           // a group shoots back at a kill more often, from mission 5 on (Heat.Answer)
    public int Cadre;            // specialists more in missions 5 to 8 (src/Mission.Cadre.cs)
    public int Pursuit;          // how many more arrive at a time on the way out of RESCUE and STEAL, and 2 more in all
    public bool FewRecruits;     // a recruit joins after every second mission only
    public bool LastSquad;       // no emergency squad: a wipe ends the run
    public int Frags;            // percent more of the rank and file carry a frag grenade
    public int DmgDelta;         // W6c: extra enemy weapon damage this rung adds (per-unit DmgMin/DmgMax bump in SpawnEnemies)
}

/// The Heat ladder: a static data table + cumulative-effect accessors. The MAX selectable
/// level grows as the player wins runs at their current cap (persisted as meta, separate
/// from the deletable run save).
public static partial class Heat
{
    // W5 ON-RAMP: the ladder now extends BELOW standard. Rung -1 is RECRUIT — a real, honest
    // difficulty setting for a first campaign (see Recruit below), not a hidden cheat. Only the
    // chosen LEVEL is persisted (an int on Run/save DTO), and Mods is untouched, so extending the
    // range is save-safe by construction: no enum was reordered, nothing was inserted into Mods.
    public const int Recruit = -1;            // the single sub-standard rung
    public const int Min = Recruit;
    public const int Max = 8;                 // ladder ceiling
    public const int IntelPerLevel = 3;       // extra requisition intel per cleared mission, per heat level

    // Rung i (1-based) is Mods[i-1]. Heat H applies rungs 1..H. Re-tuned against real
    // competent-AI batch data: the prior table leaned on +bodies, but enemy headcount
    // SATURATES at the spawn cap (12) on later missions, so the top rungs barely moved the
    // win-rate (heat 8 was ~57%, nearly flat vs heat 0's ~76%). The fix leans on the lever
    // that does NOT saturate -- StatDelta, a force-wide +1 HP & +1 Aim to EVERY hostile --
    // and folds the already-wired qualitative knobs (tighter contact, harsh attrition,
    // EXPOSED no-concealment opener, no reinforcements) in EARLIER so each rung adds real
    // texture, not just a number. Cumulative at the milestones the balance pass targets
    // (W6 SIGNAL re-tune — rung 4's stat moved out, its bite is now AI coordination tier 1):
    //   heat 4 -> +2 enemy, +1 stat, tighter contact, AI coordination tier 1
    //   heat 6 -> +3 enemy, +2 stat, +harsh attrition, +EXPOSED (no free ambush opener)
    //   heat 8 -> +4 enemy, +4 stat, +no reinforcements (every prior flag too) = a real wall.
    // A force-wide +4 HP/+4 Aim at the top is the bulk of the difficulty (it scales with the
    // whole enemy count); the mutator flags supply the qualitative "no mercy" feel. Heat 0
    // stays a true no-op. Re-tuning the deltas/flags is SAVE-SAFE -- only the chosen LEVEL is
    // persisted, and "apply rungs 1..level cumulatively" (the meaning of a saved level) is
    // unchanged; rung indices keep their escalating-difficulty concept (no reorder/removal).
    // ---- RECRUIT (rung -1): the on-ramp ------------------------------------------------
    // Heat 0 is the DESIGNED difficulty and stays exactly that. RECRUIT is the rung below it, for
    // a player learning the verbs — and it is deliberately built out of the SAME knobs the ladder
    // uses, just pointed the other way: one fewer hostile per mission and a force-wide -1 HP/-1
    // aim. On top of the data row, two Game-side valves open (see Game.DownedTimerTurnsNow and
    // Game.TryReinforcements): a downed soldier holds for 5 turns instead of 3, and the one-time
    // REINFORCEMENTS checkpoint is available from mission 1 instead of mission 3 — so an early
    // wipe costs the veterans, not the whole run.
    //
    // It is NOT a "baby mode" and the copy must never call it one: the objectives, the arenas, the
    // enemy roster, the bleed-out economy and the six-mission arc are identical. What changes is
    // the margin for a mistake. Winning at RECRUIT deliberately does NOT advance the Heat ceiling
    // (Game's unlock check is `>= UnlockedHeat`, and -1 never clears 0) and pays no intel bonus —
    // the ladder above still has to be earned on its own terms.
    public static readonly HeatModifier RecruitMod = new HeatModifier
    {
        Name = "RECRUIT",
        Desc = "One fewer hostile and enemies -1 HP & aim to mission 6; 5-turn bleed-out; checkpoint from mission 1",
        EnemyDelta = -1,
        StatDelta = -1,
    };

    // ── C1 THE FLAT MIDDLE (PROGRAM CONTOUR) ────────────────────────────────────────────────
    // WHICH of the apex's two QUALITATIVE teeth ride EXPOSED (rung 6) instead of NO QUARTER
    // (rung 8), and whether rung 6 PAYS for it. A BITFIELD, so one binary measures every
    // candidate against one control:
    //   bit 1 (=1) : the +1 per-hit enemy DAMAGE moves 8 -> 6
    //   bit 2 (=2) : AI coordination tier 2 moves 8 -> 6
    //   bit 4 (=4) : rung 6's anonymous +1 StatDelta moves 6 -> 7 (so heats 7-8 keep their
    //                cumulative stat exactly; only heat 6 pays)
    //   3          : SHIPPED. EXPOSED gains BOTH — the damage tooth and coordination tier 2 —
    //                and rung 6 becomes unambiguously the coordination rung (see WHY MODE 3).
    //   0          : the pre-C1 table, transcribed literally (see Rung6/Rung8 below)
    //
    // WHY. The `h4 -> h6` step is the smallest on FOUR measured ladders (L1 -3.8, L2 -2.5,
    // L3 -3.8, and C1's own control -2.3 +-2.7 at n=320/n=640 — indistinguishable from zero), while the
    // ends of the ladder buy 10-24 points apiece. `Heat.Mods` explained it and one row explained
    // it exactly: **rung 6 declared `AiTier = 1`, which could never fire.** ELITE CADRE (rung 4)
    // already published tier 1 and AiTier aggregates with `Math.Max`, so EXPOSED's advertised
    // coordination tooth was a DEAD DECLARATION — rung 6 shipped +1 body, +1 stat and a
    // concealment flag, and the player climbed two rungs for a stat point.
    //
    // NOT PURELY NUMERIC, and C1 owes this on the record (review A7): the +1 DmgMax also WIDENS
    // the AI's finish band — `Ai.Plan` scores a kill on `p.Hp <= e.Weapon.DmgMax` — so moving it
    // down moves a COORDINATION sharpening down two rungs as well (Mission.cs:890-902 says so in
    // its own comment). The CRN round prices that effect along with the raw damage; what it means
    // is that rung 6 partly re-earns, through the finish band, the coordination identity its dead
    // `AiTier = 1` promised and never delivered. Watch item inherited from the same comment: the
    // wider finish band leans AGAINST the BRACE comeback lever.
    //
    // WHAT MOVING (rather than ADDING) BUYS. Both teeth aggregate in a way that makes the move
    // provably APEX-NEUTRAL: DmgDelta SUMS (1 declared once is 1 wherever it is declared, as
    // long as it is declared once) and AiTier is a Math.Max (2 at rung 6 is still 2 at rung 8).
    // So the cumulative vector at heat 8 is IDENTICAL in every mode and the apex CANNOT be
    // pushed under its >=5 hard floor by this dial. Verified, not asserted: the h8 and h4 CRN
    // chunks are byte-identical between control and lever (docs/measurements/c1/).
    // MEASURED, base 17934ee, CRN-paired, four-to-sixteen disjoint slot sets per cell
    // (docs/measurements/c1/, DEVLOG §C1). Heat 6, paired delta vs the pre-C1 control:
    //   mode 1 (dmg 8->6)              n=640  18.6 -> 12.0   -6.6 +-1.6  z=-4.16   <- SHIPPED
    //   mode 3 (dmg + tier2 8->6)      n=640  18.6 -> 13.9   -4.7 +-1.7  z=-2.69
    //   mode 2 (tier2 8->6 alone)      n=320  18.4 -> 20.0   +1.6 +-1.9  z=+0.80  (WRONG SIGN)
    //   mode 4 (stat 6->7 alone)       n=320  18.4 -> 23.1   +4.7 +-2.7  (prices rung 6's stat)
    //   mode 5 (dmg 8->6 + stat 6->7)  n=320  18.4 -> 10.6   -7.8 +-2.5  z=-3.10
    // WHY MODE 3 AND NOT MODE 1. C1 first shipped mode 1 and was sent back; the review recomputed
    // the SHAPE from the same archive and mode 1 lost on every dispersion metric. Rung 1-8 steps:
    //   control    25.62  6.88  5.00  5.00  6.56  0.00  2.34  6.41  4.06
    //   mode 1     25.62  6.88  5.00  5.00  6.56  0.31  8.59  2.66  1.25
    //   mode 3     25.62  6.88  5.00  5.00  6.56  0.31  6.72  4.22  1.56
    //   SD of the 8 steps        2.36 / 2.89 / 2.44      (control / mode 1 / mode 3)
    //   L1 from even spacing    14.38 / 18.75 / 15.00
    //   L1 from the band shape  14.69 / 19.06 / 15.31
    //   L1 from even, rungs 5-8  8.12 / 10.78 /  9.06
    // The ranking control > mode 3 > mode 1 is IDENTICAL on all four, and the rung sums are equal
    // to the decimal (36.25) — so the allocation is a CHOICE, not arithmetic. Mode 1 also lands
    // heat 6 at 12.03 +-1.3 against a band floor of 12: P(below floor) ~= 0.49, a coin flip
    // reached by optional stopping (n=320 read 11.2 = out of band; extending to n=640 read 12.0
    // and shipped). Mode 3 reads 13.9 +-1.4, in band at BOTH n=320 and n=640.
    // THE TENSION, RESOLVED (the review was right that it could not stay implicit): mode 1's only
    // advantage was keeping a qualitative tooth on the apex — and that tooth is `AiTier 2`, the
    // one component C1 itself measured as doing nothing (pooled over four contrasts isolating it,
    // 1600 CRN pairs: +1.09 +-0.63, wrong-signed in all four cells). C1 cannot call tier 2 "not a
    // difficulty lever" and simultaneously pay four shape metrics and a band verdict to keep it
    // at the apex. Mode 3 is also weakly DOMINANT under that component's full CI [-0.15, +2.33]:
    // at the bottom mode 3 ~= mode 1, at the top it is clearly better on band and shape, and it is
    // never worse. What mode 3 costs is recorded, not hidden: NO QUARTER becomes a quantitative
    // row (+1 enemy, +1 stat, and the ceiling) — the apex is a wall because of the STACK below it,
    // which the panel lists in full, not because of its own row.
    public const int ShippedMidTooth = 3;
    public static int MidTooth { get; private set; } = ShippedMidTooth;

    /// `SIGHTLINE_MIDTOOTH=<n>` — repoint the mid-ladder tooth. 0 restores the pre-C1 table.
    /// Rebuilds the table in place; call BEFORE a run starts (Program.cs does, at startup).
    public static void SetMidTooth(int m)
    {
        MidTooth = Math.Clamp(m, 0, 7);
        Mods = BuildMods(MidTooth);
    }

    /// A COPY-QUALITY budget: how long a rung's Desc may be and still occupy ONE line of the
    /// intro DIFFICULTY panel AT 100% TEXT SIZE. Measured off a heat-8 screenshot — ~7.07 px/char
    /// (NotoMono is monospace, so a character count is an exact proxy) against the panel's 270px
    /// body column => 38.2 characters. `Hud.DrawHeatSelector` sets that column width to match this
    /// number rather than the other way round, and the pairing is screenshot-verified: at a 262px
    /// column the two 38-character rows wrapped at 100% and orphaned a word each.
    ///
    /// IT IS NOT A CORRECTNESS GUARD AND MUST NOT BE READ AS ONE. C1's first pass treated it as
    /// one and the review found the hole: `Cfg.Scaled` multiplies any size <= `Cfg.UiFontMax` by
    /// `Cfg.UiScale` (settings offer 0.90/1.00/1.10/1.20) while the panel geometry does not
    /// scale, so at 120% the real limit is ~32 characters and a CHARACTER COUNT CANNOT EXPRESS A
    /// SCALE. `Hud.DrawHeatSelector` now WRAPS each Desc to the measured column and grows the
    /// card by the line count, which is what actually keeps ink inside the border at every text
    /// size. This budget only says "should not need to wrap at 100%".
    /// `SIGHTLINE_MIDTOOTHTEST` asserts it for rungs 1-8 of modes 1-7; mode 0 is exempt because
    /// it is a faithful transcription of the pre-C1 table and its rung 8 (58 chars) IS the defect.
    public const int DescBudget = 38;

    /// Prefer the fuller phrasing; fall back to the terse one when the composed clauses push it
    /// past what the panel can actually show.
    static string Fit(string full, string terse) => full.Length <= DescBudget ? full : terse;

    /// Rung 6 (EXPOSED). `mt == 0` is a LITERAL transcription of the pre-C1 row, dead
    /// `AiTier = 1` included — the TRUE BAND precedent: an off-switch is only a control if it
    /// reproduces the old rule exactly, so it is written out rather than derived.
    static HeatModifier Rung6(int mt) => mt == 0
        ? new HeatModifier { Name = "EXPOSED", Desc = "No concealment opener; +1 stat",
                             Exposed = true, StatDelta = 1, AiTier = 1 }
        : new HeatModifier
        {
            Name = "EXPOSED",
            Desc = Fit("No ambush opener" + Rung6Clauses(mt), "No ambush" + Rung6Clauses(mt)),
            Exposed = true,
            // bit 4: the anonymous stat point is what rung 6 PAYS for its tooth. It does not
            // vanish — Rung7 picks it up — so heats 7 and 8 keep their cumulative stat exactly.
            StatDelta = ((mt & 4) != 0) ? 0 : 1,
            // The dead AiTier = 1 is GONE in every non-zero mode: rung 4 already provides it.
            AiTier  = ((mt & 2) != 0) ? 2 : 0,
            DmgDelta = ((mt & 1) != 0) ? 1 : 0,
        };

    /// What rung 6 actually carries in this mode, as panel copy. FUL-3's "from mission 3" rider
    /// is deliberately NOT carried down with the damage: it was added because the SKIRMISH picker
    /// deployed on its own mission 1, and W9 THE REPAIR removed that grace from SKIRMISH/DAILY
    /// outright — so the caveat now describes only the campaign's m1-2 ramp, which EVERY numeric
    /// rung shares and none of the others mentions. Singling damage out was the odd one, and it
    /// cost 14 of the 38 characters the panel can show.
    static string Rung6Clauses(int mt)
        => (((mt & 4) != 0) ? "" : "; +1 stat")
         + (((mt & 1) != 0) ? "; +1 dmg" : "")
         + (((mt & 2) != 0) ? "; peak coord" : "");

    /// Rung 7 (RELENTLESS). Identical in every mode EXCEPT that bit 4 parks rung 6's stat point
    /// here, which is what keeps the heat-7 and heat-8 cumulative stat rows unchanged.
    static HeatModifier Rung7(int mt) => new HeatModifier
    {
        Name = "RELENTLESS",
        Desc = ((mt & 4) != 0) ? "No replacement recruits; +2 stat" : "No replacement recruits; +1 stat",
        NoReinforcements = true,
        StatDelta = ((mt & 4) != 0) ? 2 : 1,
    };

    /// Rung 8 (NO QUARTER, the ceiling). `mt == 0` is the literal pre-C1 row. Whatever the dial
    /// did NOT move down stays here and is NAMED in the Desc (the pre-C1 copy never mentioned
    /// the coordination peak at all, so the shipped mode reads MORE honestly, not less).
    static HeatModifier Rung8(int mt) => mt == 0
        ? new HeatModifier { Name = "NO QUARTER", Desc = "+1 enemy; deadliest force (+1 stat; +1 dmg from mission 3)",
                             EnemyDelta = 1, StatDelta = 1, AiTier = 2, DmgDelta = 1 }
        : new HeatModifier
        {
            Name = "NO QUARTER",
            // The pre-C1 copy was 58 characters of unwrapped 12px text into a 262px column AND
            // never named the coordination peak at all — the apex's own marquee tooth. Under the
            // SHIPPED mode 3 both teeth are handed down, so this row names what is actually left.
            Desc = "+1 enemy; +1 stat" + Rung8Clauses(mt),
            EnemyDelta = 1, StatDelta = 1,
            AiTier  = ((mt & 2) != 0) ? 0 : 2,
            DmgDelta = ((mt & 1) != 0) ? 0 : 1,
        };

    /// Whatever the dial did NOT hand down to rung 6 is still the apex's, and is named here.
    /// When the dial hands down BOTH (the shipped mode 3) nothing qualitative is left, so the row
    /// says what it honestly is: the top of the ladder. Longest form is 36 chars, inside
    /// DescBudget, which is why this one needs no `Fit` fallback.
    static string Rung8Clauses(int mt)
    {
        string c = (((mt & 1) != 0) ? "" : "; +1 dmg") + (((mt & 2) != 0) ? "" : "; peak coord");
        return c.Length == 0 ? "; the ceiling" : c;
    }

    static HeatModifier[] _before = BuildMods(ShippedMidTooth);
    public static HeatModifier[] Mods { get => On ? Ladder : _before; private set => _before = value; }

    static HeatModifier[] BuildMods(int mt) => new[]
    {
        new HeatModifier { Name = "REINFORCED",   Desc = "+1 enemy per mission",                 EnemyDelta = 1 },
        new HeatModifier { Name = "HARDENED",      Desc = "Enemies hit harder & tougher (+1 stat)", StatDelta = 1 },
        // SHORT FUSE now also brings a body -- the qualitative "spotted sooner" twist plus volume.
        new HeatModifier { Name = "SHORT FUSE",    Desc = "+1 enemy; enemies spot you sooner",    EnemyDelta = 1, TighterContact = true },
        // W6 (SIGNAL): ELITE CADRE is the mid-ladder QUALITATIVE tooth — from heat 4 the enemy
        // starts PLAYING better (coordination tier 1: focus-fire convergence, steadier smoke/
        // flash reads) two rungs before EXPOSED, instead of the mid-ladder leaning on stat rows
        // alone. Aggregation is Math.Max, so rungs 6-7 stay tier 1 and NO QUARTER stays tier 2.
        // MEASURED (paired flywheel, slots 0-19): tier-1-at-4 alone was completion-neutral at h4
        // (35% -> 37.5%), so the rung's old +1 stat moved OUT — the fresh 06b65c2 baseline ran
        // 62.5/55/35/22.5/7.5 (h8 under the >=10% floor), i.e. the whole top half sat too deep;
        // shedding this one cumulative stat point lifts h4/h6/h8 together (stat 2/3/5 -> 1/2/4)
        // while the rung KEEPS a real identity as the coordination tooth.
        new HeatModifier { Name = "ELITE CADRE",   Desc = "Enemies coordinate their fire",        AiTier = 1 },
        // LINGERING WOUNDS arrives earlier (rung 5) and carries a body -- run-loop attrition
        // pressure starts compounding in the mid-ladder instead of only near the top.
        // C1: "less field healing" -> "less healing". The old line was 43 characters against a
        // one-line budget of 38 and clipped on screen (see Heat.DescBudget). No mechanic moved.
        // At 37 it still wrapped at the 120% text setting, which is why Hud.DrawHeatSelector now
        // wraps and grows the card rather than relying on any character count at all.
        new HeatModifier { Name = "LINGERING WOUNDS", Desc = "+1 enemy; wounds linger, less healing", EnemyDelta = 1, HarshAttrition = true },
        // EXPOSED is the marquee mid-ladder MUTATOR: from heat 6 the squad loses its free
        // concealment ambush opener AND every hostile gets another stat point.
        // W6b: EXPOSED is also where the enemy starts PLAYING better (coordination tier 1) —
        // the depth-preserving apex lever, instead of leaning only on the saturating StatDelta.
        // C1 THE FLAT MIDDLE: ...except it WASN'T. Rung 4 (ELITE CADRE) already published tier 1
        // and AiTier aggregates with Math.Max, so W6b's tooth here was a dead declaration for two
        // whole programs. The row is now built by Rung6(MidTooth) — see the block above.
        Rung6(mt),
        // RELENTLESS: the run-loop screw -- fallen soldiers are NOT replaced (the squad shrinks
        // for the rest of the run) and the survivors face yet tougher enemies.
        // C1: the row is Rung7(MidTooth) — the shipped TRADE parks EXPOSED's stat point here so
        // heats 7-8 keep their cumulative stat exactly and only heat 6 pays for its new tooth.
        Rung7(mt),
        // NO QUARTER (rung 8, the ceiling): the final escalation -- one more body and the force
        // hits its peak durability/accuracy (+5 stat cumulative). With every flag above also
        // active, the top of the ladder is a genuine wall, beatable only by excellent play.
        // W6b: NO QUARTER is peak coordination (tier 2) — focus/crossfire convergence and
        // item reliability at their ceiling; see Ai.Tier for exactly which reads scale.
        // W6c: ...and the apex is the ONE rung where heat scales enemy DAMAGE (+1 per hit) —
        // the counterweight to late-run plated squads, since StatDelta (HP/aim) saturates
        // against Armor while the damage floor never did. Desc surfaces it to the player.
        // FUL-3: the desc admits the m1-2 opener grace (it zeroed the +1 dmg on the skirmish
        // picker's own mission). C1: the row is now Rung8(MidTooth) — the shipped mode hands
        // that +1 damage DOWN to EXPOSED and leaves the apex its coordination peak, which the
        // cumulative vector at heat 8 does not notice (DmgDelta sums, AiTier is a Math.Max).
        Rung8(mt),
    };

    public static int Clamp(int level) => Math.Clamp(level, Min, Max);

    /// The modifiers ACTIVE at this heat level (rungs 1..level), in ladder order.
    public static IEnumerable<HeatModifier> Active(int level)
    {
        int n = Clamp(level);
        // W5: the sub-standard rung is a SINGLE modifier, not a cumulative stack (there is only
        // one). Every accessor below iterates Active, so they all pick up its negative deltas
        // without a second code path.
        if (n < 0) { yield return RecruitMod; yield break; }
        if (Row != null) { yield return Row; yield break; }
        for (int i = 0; i < n && i < Mods.Length; i++) yield return Mods[i];
    }

    /// True at the sub-standard RECRUIT rung (level -1). The Game-side comfort valves (longer
    /// bleed-out clock, checkpoint from mission 1) read this; the stat/body relief rides the
    /// normal EnemyDelta/StatDelta accessors.
    public static bool IsRecruit(int level) => Clamp(level) < 0;

    /// The player-facing name of a rung: "RECRUIT" below standard, "HEAT n" at or above it.
    public static string Label(int level) => IsRecruit(level) ? "RECRUIT" : "HEAT " + Clamp(level);

    // ---- cumulative effect accessors (sum/any over the active rungs) ----
    public static int EnemyDelta(int level) { int s = 0; foreach (var m in Active(level)) s += m.EnemyDelta; return s; }
    public static int StatDelta(int level)  { int s = 0; foreach (var m in Active(level)) s += m.StatDelta;  return s; }
    public static bool TighterContact(int level) { foreach (var m in Active(level)) if (m.TighterContact) return true; return false; }
    public static bool Exposed(int level)        { foreach (var m in Active(level)) if (m.Exposed) return true; return false; }
    public static bool HarshAttrition(int level) { foreach (var m in Active(level)) if (m.HarshAttrition) return true; return false; }
    public static bool NoReinforcements(int level) { foreach (var m in Active(level)) if (m.NoReinforcements) return true; return false; }
    /// W6b: the AI coordination tier this heat level demands — the MAX over active rungs (a
    /// tier is a quality level, not a stackable quantity). 0 below ELITE CADRE (rung 4).
    public static int AiTier(int level) { int t = 0; foreach (var m in Active(level)) t = Math.Max(t, m.AiTier); return t; }
    /// W6c: extra per-hit enemy weapon damage at this heat level (summed like StatDelta).
    /// C1 THE FLAT MIDDLE moved the single point that feeds this from NO QUARTER (rung 8) down to
    /// EXPOSED (rung 6), so it is 1 from heat 6 up and 0 below — NOT "0 below the apex", which is
    /// what this line used to say. `SIGHTLINE_MIDTOOTH=0` restores the pre-C1 placement.
    public static int DmgDelta(int level) { int s = 0; foreach (var m in Active(level)) s += m.DmgDelta; return s; }

    /// Bonus requisition intel per cleared mission at this heat level. ACCELERATING (not
    /// linear): a flat per-level base PLUS a quadratic kicker, so the now-genuinely-hard top
    /// rungs pay disproportionately more -- the carrot keeps pace with the steeper difficulty.
    /// heat 4 -> +20, heat 6 -> +36, heat 8 -> +56 (vs the old flat 3/level: 12/18/24).
    /// Strictly increasing; heat 0 stays a true no-op (0).
    public static int IntelBonus(int level)
    {
        int n = Clamp(level);
        if (n <= 0) return 0;   // W5: RECRUIT pays the standard rate, never a NEGATIVE payout
        return n * IntelPerLevel + n * n / 2;
    }
}

/// Holds the persistent squad across a campaign run, plus XP/rank progression.
public partial class Run
{
    /// C1 (owner, 2026-10-01): a run is TEN missions — nine upgrade stops instead of five.
    /// `SIGHTLINE_RUNLENGTH=6` restores the six-mission run (and with it `Pace` == identity).
    /// It is the map generator's column count, so it is SAVE FORMAT: SaveGame stamps it and a run
    /// saved at another length is refused rather than loaded into the wrong map.
    public static int MaxMissions = 10;

    // ══ C2 — THE BOARD CURVE (owner, 2026-10-01: docs/DESIGN.md §6.6) ═══════════════════════════
    /// The opening missions are the short ones, on the 18x11 board the game was built on.
    public const int SmallMissions = 2;

    /// The board for mission `mission` of a campaign: 18x11 for the opener, then a size drawn inside
    /// a RANGE PER MISSION TYPE — kill missions mid-sized, task missions larger, extraction/asset
    /// missions largest (they need the walk out). Never a difficulty lever (§6.5): the force is
    /// board-neutral (BOARDNEUTRALTEST) and the paced depth owns the curve. Keyed on the CARD's
    /// objective, so EVAC/STEAL and ESCORT/RESCUE share a range; drawn from Hash3, zero RNG draws.
    public static (int w, int h) BoardFor(int mission, Objective cardObjective, int mapSeed)
    {
        if (mission <= SmallMissions) return (18, 11);
        var (lo, hi) = BoardRange(cardObjective);
        int w = lo + (int)(Util.Hash3(mapSeed, 41, mission) % (uint)(hi - lo + 1));
        int h = (int)Math.Round(w * 11.0 / 18.0);
        return (w, h);
    }

    public static (int lo, int hi) BoardRange(Objective o) => o switch
    {
        Objective.Eliminate or Objective.Decapitate or Objective.Defend => (30, 36),
        Objective.Hack or Objective.Sabotage => (36, 42),
        _ => (40, 48),   // Evac / Steal / Escort / Rescue: the extraction needs room to be a walk
    };

    /// The scale every difficulty number in this game was TUNED on: depth 1..6, the old run.
    public const int DepthScale = 6;

    /// Run `test` with the run length set to the tuned scale (six missions, so mission == depth),
    /// then restore it. For the self-tests that pin the DEPTH MODEL by mission number — the force
    /// table, the VIP's durability, the opener trim, the HVT, the pods, the economy — which remain
    /// exactly as valid as they were; SIGHTLINE_PACETEST is the gate that bridges a ten-mission
    /// run onto this scale. Named at each call site in Program.cs, so nothing is hidden.
    public static string OnTunedScale(Func<string> test)
    {
        int mm0 = MaxMissions;
        MaxMissions = DepthScale;
        try { return test(); }
        finally { MaxMissions = mm0; }
    }

    /// Where mission `mission` sits on that tuned scale. A 10-mission run walks the same 1..6 curve
    /// in finer steps (1,2,2,3,3,4,4,5,5,6), so mission 10 is the tuned finale, never a depth-10
    /// force nobody balanced; a 6-mission run maps to itself exactly.
    public static int Pace(int mission)
    {
        if (MaxMissions <= 1) return Math.Clamp(mission, 1, DepthScale);
        int m = Math.Clamp(mission, 1, MaxMissions);
        return 1 + (int)Math.Round((m - 1) * (DepthScale - 1) / (double)(MaxMissions - 1), MidpointRounding.AwayFromZero);
    }

    public static readonly string[] Ranks =
        { "ROOKIE", "SQUADDIE", "CORPORAL", "SERGEANT", "LIEUTENANT", "CAPTAIN", "MAJOR", "COLONEL" };

    public static readonly string[] RankShort = { "ROOKIE", "SQD", "CPL", "SGT", "LT", "CPT", "MAJ", "COL" };

    // cumulative kills required to REACH each rank index
    public static readonly int[] KillReq = { 0, 1, 3, 6, 10, 15, 21, 28 };

    public const int BondThreshold = 3;       // missions two soldiers must survive together to bond

    // ---- WAVE 1: deep roster + deliberate deployment + adaptive assist ----
    // The persistent squad is now a ROSTER of up to RosterMax soldiers; each mission DEPLOYS a
    // subset of up to DeployCap (the rest sit on the bench and recover faster). This is the
    // XCOM/Long-War recovery valve: a wounded veteran benches and a fresh one deploys, so the
    // squad fields its best healthy DeployCap every mission instead of limping in chipped — the
    // single biggest counter to the campaign's geometric attrition collapse. DeployCap stays 4 so
    // the battlefield (spawns/autopilot/render) is unchanged; only the META roster grows.
    public const int RosterMax = 6;           // soldiers carried in the roster (deploy + bench; UI fits 6)

    // ---- ATTRITION: recruits TRICKLE, they don't instantly backfill ----
    // Losing soldiers must COST you. The barracks used to refill the roster to RosterMax every
    // mission, so a wipe-to-1 was erased by the next debrief and casualties had no teeth. Now at
    // most RecruitsPerBarracks fresh rookies join per barracks, so a bad mission leaves you
    // genuinely short-handed (fielding 3-4 instead of 5-6) for a mission or two while the roster
    // rebuilds. A HARD FLOOR (AttritionFloor) still guarantees a deployable squad — you can never
    // death-spiral below it (the run is only lost on a true wipe), so attrition bites without
    // becoming unfair. Rookies carry no rank/perks/mods — that's the price of the loss.
    public const int RecruitsPerBarracks = 1;  // max fresh rookies the barracks supplies per mission
    public const int AttritionFloor = 3;       // the roster is always topped up to at least this many

    // Deployed squad size GROWS as the campaign deepens. Balance data: with a flat 4-soldier
    // deploy, the run is a geometric product that collapses (4 soldiers x 2 actions vs 9-12
    // enemies by m5) — per-mission tweaks barely moved the 2% run-completion. Reinforcing the
    // collapse zone with extra BODIES (the only lever that scales with the enemy headcount) is
    // the master fix from the balance audit. Early missions stay at 4 (they're already ~85%+);
    // the squad grows to 5 mid-run and 6 for the brutal back half.
    public const int DeployCapMax = 6;        // m5-6
    public static int DeployCapFor(int mission) { int d = Pace(mission); return d >= 5 ? 6 : (d >= 3 ? 5 : 4); }   // C1: paced

    // Adaptive assist (Hades God-Mode): consecutive LOST runs grant a small, capped, fully
    // reversible difficulty relief — but ONLY at base Heat (Heat is the opt-in hard mode, so the
    // assist never touches it). Persisted in meta.json (survives run-end, unlike the run save).
    public int LossStreak;                    // consecutive lost runs (meta; seeded at run start)
    public const int AssistMax = 5;           // ceiling on assist tiers
    // P18 "THE SECOND AXIS" — the heat the run STARTED at (the rung the player DIALLED), latched so
    // that a mid-run heat change cannot silently revoke the assist. Seeded beside HeatLevel at run
    // start (Game.StartMission / BeginEndless / BeginSkirmish / BeginDaily / BeginTraining) and
    // PERSISTED (RunDto.StartHeatEnc), so it survives a quit-and-resume. Pre-P18 saves carry no
    // value and fall back to HeatLevel on load. See AssistLevel below.
    public int StartHeat;

    public List<Unit> Squad = new();
    public List<UpId> Stores = new();         // gear nobody wears (Gear.cs)
    public int Act = 1;                       // which act this run is (Acts.cs)
    public int Mission;                       // current mission number (1-based)
    public int Intel;                         // requisition currency spent in the barracks shop
    // ---- one-time mid-run checkpoint ("REINFORCEMENTS") ----
    // The 6-mission single-life ironman is a geometric-collapse container: one bad mission ends the
    // whole run with zero recovery surface. This flag grants ONE emergency redeploy of fresh rookies
    // to retry the current mission after a squad wipe (at/after a threshold mission) — a bad mission
    // becomes survivable-but-costly (you lose your veterans) instead of run-ending. Set true the
    // moment the checkpoint fires, so a SECOND wipe is a real loss. Persisted (append-only DTO field;
    // old saves default false). Reset in Start().
    public bool CheckpointUsed;
    public int FinaleGuard;                   // the second try of the finale on the roof: 1 + how many of its guard are left with the boss. 0: no second try
    public int HeatLevel;                     // chosen difficulty (Heat.Min..Heat.Max; -1 = RECRUIT); persisted in the run save
    public List<string> Fallen = new();       // names of KIA soldiers
    // Run-end MEMORIAL (presentation only): a richer KIA record (full identity + rank/class/
    // kills + the mission they fell on) accumulated across the WHOLE run, so the run-summary
    // card can honour the fallen with more than a bare name. Read by Hud's end screen; NOT
    // persisted (a CONTINUE resumes mid-run, rebuilding it as soldiers fall). Appended one
    // entry per soldier death from the existing Game.KillUnit hook (see the one-line addition).
    public readonly List<FallenRec> Memorial = new();
    /// Who killed the squad's dead, by class: Game.DeathsByClass as it stood when the run was saved last.
    public Dictionary<string, int> KilledBy = new();
    // co-survival tally per soldier pair ("A|B"); a bond forms at BondThreshold
    public Dictionary<string, int> BondTally = new();
    public List<string> Report = new();       // promotion/heal lines for the barracks
    public List<PerkOffer> PendingPerks = new(); // rank-up perk choices awaiting the player
    public List<SpecOffer> PendingSpecs = new(); // W2: one-time class-specialization forks awaiting the player
    public List<MissionCard> Offers = new();  // next-mission deployment choices (fallback)
    public MissionCard CurrentCard;           // the card the active mission was launched from
    /// `Mission` is CLEARED and debriefed; the squad stands in the barracks after it. Set by
    /// Game.EnterBarracks, dropped by the next SetupMission. A save carrying it resumes in the
    /// barracks with the rewards already in this run, so nothing can be paid twice.
    public bool AtBarracks;
    /// The mission just played was lost and the run went on (Game.Failed.cs). Saved with the barracks.
    public bool LastFailed;
    /// How many missions this run has lost and survived; Game.FailLimit is the most.
    public int MissionsLost;
    /// Which ones, for the road on the last screen. Shorter than MissionsLost in a run from before it was noted.
    public List<int> LostAt = new();

    // ---- faction COUNTER-PREP (one-mission, bought at the barracks requisition) ----
    // The player can spend Intel to buy a one-mission counter to the faction they're about to
    // face (telegraphed on the campaign map). Stored here, PERSISTED in the save, APPLIED + CLEARED
    // at the next Game.SetupMission (which copies it into Combat.PrepFaction). None = no prep bought.
    public Faction PrepFaction = Faction.None;
    /// Support bought for the next mission (Game.NoSupport and on, src/Support.cs). Spent like PrepFaction.
    public int Support;

    // FUL-10: META salvage EARNED by field events, committed at run END by Game.AwardMetaRunEnd
    // (win OR loss — it was earned). Events must never touch meta/disk directly (EventCatalog.Apply
    // stays pure + headless), so the income pends HERE. Persisted (append-only DTO field) and
    // quit-safe by construction: abandoning the run forfeits the claim with the run.
    public int PendingSalvageReward;

    // The faction of the mission just played, captured by Game.EnterBarracks BEFORE Combat.EndMission
    // clears Combat.MissionFaction. DebriefSurvivors reads it to stamp a soldier's VENDETTA grudge on
    // a survived near-death (no per-hit faction tracking — the mission's faction is who nearly killed
    // them). TRANSIENT (set fresh each barracks; never persisted). None on harness/debug debrief paths.
    public Faction LastMissionFaction = Faction.None;

    /// The faction the squad is about to face, as best known at the BARRACKS shop step (the node
    /// hasn't been chosen yet). We surface the first non-None faction among the reachable next nodes
    /// so the prep is offered for a real upcoming threat. If every reachable node is mixed-force
    /// (None), prep is unavailable. The prep is keyed to THIS faction and only takes effect next
    /// mission if Combat.MissionFaction actually matches (an honest, telegraphed bet).
    public Faction UpcomingFaction()
    {
        foreach (var n in NextNodes())
            if (n.Faction != Faction.None) return n.Faction;
        return Faction.None;
    }

    // ---- run-scoped boons (Wave 3 variance) ----
    public List<UpId> Doctrines = new();      // the table keys of the same, persisted
    public UpView<Boon> ActiveBoons => new(Doctrines);    // boons chosen this run (persisted within the run)
    public List<Boon> BoonOffer = new();      // the current pick-1-of-3 awaiting the player
    public bool HasBoon(Boon b) => Doctrines.Contains(UpIds.Of(b)) && Upgrades.Works(UpIds.Of(b));

    // ---- run CONTRACT (W6): an opt-in run-long ruleset trade-off chosen at the draft ----
    // Default None == STANDARD (no ruleset change). Persisted in the run save (RunDto.Contract,
    // append-only; old saves default 0 == None). The headless/autopilot path never runs the draft,
    // so Contract stays None there -> ZERO base-balance regression. Each effect gates on
    // `Contract == X` and is INERT (a no-op) as None.
    public Contract Contract = Contract.None;

    // ---- branching campaign map (3.3) ----
    public List<MissionNode> Map = new();     // the generated DAG of mission nodes
    public int MapSeed;                       // seed the map is regenerated from on load
    public int MapPos = -1;                   // id of the current (last-cleared / start) node

    public MissionNode CurrentNode =>
        (MapPos >= 0 && MapPos < Map.Count) ? Map[MapPos] : null;

    /// The reachable next-column nodes from the current position (the player's choices).
    public List<MissionNode> NextNodes()
    {
        var list = new List<MissionNode>();
        var n = CurrentNode;
        if (n != null) foreach (var id in EventAt >= 0 ? new List<int> { EventAt } : n.Next) if (id >= 0 && id < Map.Count) list.Add(Map[id]);
        return list;
    }

    /// Build the campaign DAG deterministically from a seed: MaxMissions columns
    /// (mission 1 = single START, last = single BOSS, middles 2-3 nodes), each
    /// node wired to 1-2 nodes in the next column with a connectivity fix-up so
    /// every node is reachable and every non-boss node leads onward. Then MapRule (src/Run.MapRule.cs)
    /// adds ways and deals the tasks again.
    public void GenerateMap(int seed)
    {
        Map.Clear();
        var rng = new Random(seed);
        int cols = MaxMissions;
        var byCol = new List<List<MissionNode>>();
        int id = 0;
        for (int c = 0; c < cols; c++)
        {
            int count = (c == 0 || c == cols - 1) ? 1 : rng.Next(2, 4);  // 2 or 3 in the middle
            var colNodes = new List<MissionNode>();
            for (int r = 0; r < count; r++)
            {
                var node = new MissionNode { Id = id++, Col = c, Row = r, RowCount = count };
                colNodes.Add(node);
                Map.Add(node);
            }
            byCol.Add(colNodes);
        }

        // node kinds: START / BOSS fixed; sprinkle a few ELITE/SUPPLY through the middle
        foreach (var node in Map) node.Kind = NodeKind.Combat;
        Map[0].Kind = NodeKind.Start;
        Map[Map.Count - 1].Kind = NodeKind.Boss;
        var mids = Map.FindAll(n => n.Col > 0 && n.Col < cols - 1);
        for (int i = mids.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (mids[i], mids[j]) = (mids[j], mids[i]); }
        int elites = Math.Max(1, mids.Count / 5);
        int supplies = Math.Max(1, mids.Count / 4);
        int k = 0;
        for (int e = 0; e < elites && k < mids.Count; e++, k++) mids[k].Kind = NodeKind.Elite;
        for (int s = 0; s < supplies && k < mids.Count; s++, k++) mids[k].Kind = NodeKind.Supply;

        // W4 — between-mission FIELD EVENTS ("?" beats): stamp 1-2 of the still-Combat mids as
        // Event nodes. Uses the same seeded rng (deterministic -> round-trips on load), sits only
        // in mid columns (never Start/Boss), and leaves the edge-wiring + fix-up below untouched so
        // connectivity holds (events never make a whole column, so a fight path to BOSS always
        // remains). Events are NOT fights: ChooseNode intercepts them before SetupMission.
        int events = Math.Clamp(mids.Count / 4, 1, 2);
        int placed = 0;
        for (; k < mids.Count && placed < events; k++)
        {
            var cand = mids[k];
            // never make a whole column events (a fight path must remain in every mid column)
            int colCombat = Map.FindAll(n => n.Col == cand.Col && n.Kind == NodeKind.Combat).Count;
            if (colCombat <= 1) continue;   // this is the column's last fight node — leave it a fight
            cand.Kind = NodeKind.Event;
            placed++;
        }

        // FUL-9 THE DECK — column-constrained objective plan, hashed off (seed, column, row).
        // Zero rng draws (the generator stream above/below stays byte-identical, so map shape/
        // kinds/edges/factions round-trip against pre-FUL-9 saves), and the guarantees are
        // COLUMN-scoped so they hold on EVERY route regardless of edge wiring (a route visits
        // exactly one node per column):
        //   * ANCHOR column — a hashed EVENT-FREE mid column; every node there deals Defend
        //     (leaned 80%) or Rescue, so every route fights >=1 hold/extract op (Defend was
        //     absent from whole 20-run batches under the old n+row rotation).
        //   * ESCORT node — Escort exists on EXACTLY one hashed node per map (zero-Escort maps
        //     no longer occur), never in the anchor column, so a route sees <=1 VIP drag.
        //   * START stays Eliminate (>=1 Eliminate on every route + the honest FIRST OP label)
        //     and BOSS stays Decapitate; everything else deals from an Escort-free pool with a
        //     hashed per-column offset + row, keeping a column's branch choices distinct ops.
        int anchorCol, escortCol, escortRow;
        {
            var evFree = new List<int>();   // event-free mid columns (anchor candidates)
            var allMid = new List<int>();   // every mid column (escort candidates)
            for (int c = 1; c < cols - 1; c++)
            {
                allMid.Add(c);
                if (!Map.Exists(x => x.Col == c && x.Kind == NodeKind.Event)) evFree.Add(c);
            }
            // evFree can't be empty (<=2 event nodes touch <=2 of the >=4 mid columns); the
            // fallback is defensive only — it would weaken the anchor guarantee, never crash.
            if (evFree.Count == 0) evFree.AddRange(allMid);
            anchorCol = evFree[(int)(Util.Hash3(seed, 3, 1) % (uint)evFree.Count)];
            allMid.Remove(anchorCol);
            escortCol = allMid[(int)(Util.Hash3(seed, 3, 2) % (uint)allMid.Count)];
            var frows = Map.FindAll(x => x.Col == escortCol && x.Kind != NodeKind.Event);
            escortRow = frows[(int)(Util.Hash3(seed, 3, 3) % (uint)frows.Count)].Row;
        }
        foreach (var node in Map) node.NoFight = node.Kind == NodeKind.Event && MapRule < 6;
        foreach (var node in Map) node.Card = CardForNode(node, seed, anchorCol, escortCol, escortRow);

        // ROUTING ECONOMY: per-node Intel reward. Base scales with depth (the rising difficulty),
        // then SUPPLY and ELITE pay premiums so the route is a real trade-off -- a SUPPLY node is the
        // "economy stop" (rest + bank intel for the shop), an ELITE is "risk for reward" (heavier
        // force, but the biggest payout + a bonus perk). Deterministic from the node alone, so it
        // round-trips on load (the map is regenerated from MapSeed). NOT persisted.
        foreach (var node in Map) node.Intel = NodeIntel(node);

        // Enemy FACTIONS (Wave 4): give the main fights (Combat/Elite nodes) a faction identity so each
        // reads as a distinct opponent the player pre-plans against (the EnemyHint + banner show it; the
        // faction-gated roster + combat rule warp the encounter). START / SUPPLY / BOSS stay a mixed force
        // (None) so the opener, rest stops, and the WARLORD finale aren't themed. Deterministic from the
        // seeded rng, so it round-trips on load (the map is regenerated from MapSeed).
        var facPool = new[] { Faction.Syndicate, Faction.Legion, Faction.Wardens };
        foreach (var node in Map)
            if (node.Kind == NodeKind.Combat || node.Kind == NodeKind.Elite)
                node.Faction = facPool[rng.Next(facPool.Length)];
            else if (node.Kind == NodeKind.Event && !node.NoFight) node.Faction = facPool[(int)(Util.Hash3(seed, 0x3A6, node.Id) % (uint)facPool.Length)];      // no draw: the rows after it stay as they were

        // edges: wire each column to the next, then guarantee every next node has an entry
        for (int c = 0; c < cols - 1; c++)
        {
            var cur = byCol[c]; var nxt = byCol[c + 1];
            foreach (var a in cur)
            {
                int tgt = nxt.Count == 1 ? 0
                    : (int)Math.Round((double)a.Row / Math.Max(1, cur.Count - 1) * (nxt.Count - 1));
                tgt = Math.Clamp(tgt, 0, nxt.Count - 1);
                AddEdge(a, nxt[tgt]);
                if (nxt.Count > 1 && rng.NextDouble() < 0.45)           // sometimes branch
                {
                    int alt = tgt + (rng.Next(2) == 0 ? -1 : 1);
                    if (alt >= 0 && alt < nxt.Count) AddEdge(a, nxt[alt]);
                }
            }
            foreach (var b in nxt)
                if (!cur.Exists(a => a.Next.Contains(b.Id)))            // fix-up: ensure reachable
                {
                    MissionNode best = cur[0]; int bestd = int.MaxValue;
                    foreach (var a in cur) { int d = Math.Abs(a.Row - b.Row); if (d < bestd) { bestd = d; best = a; } }
                    AddEdge(best, b);
                }
        }

        if (MapRule > 0) { AddWays(seed, byCol); DealTasks(seed, anchorCol); }      // draw-free (src/Run.MapRule.cs)

        // SIGNAL W5 — FINALE KIT: stamp the Boss node's faction (overriding the deliberate None
        // above) so the capstone is one of three DISTINCT kits — the stamp activates the faction's
        // combat warp AND routes the m6 rank-and-file through FactionRoster, and Mission.SpawnEnemies
        // keys the named boss + explicit retinue off it. Chosen from an AVALANCHE HASH of the seed,
        // NOT an rng.Next draw: .NET Random streams with nearby seeds stay correlated for many
        // draws, and the balance flywheel's paired slots (Util.Reseed(50000+i) -> MapSeed -> this
        // rng) measurably collapsed the kit onto one faction (16/4/0 over 20 seeds). The mix is a
        // pure function of MapSeed (round-trips on load) and takes ZERO draws from `rng`, so the
        // whole generator stream stays byte-identical to the pre-W5 version.
        uint kh = (uint)seed;
        kh ^= kh >> 16; kh *= 0x45d9f3bu; kh ^= kh >> 16; kh *= 0x45d9f3bu; kh ^= kh >> 16;
        StampFinaleKit(facPool[kh % (uint)facPool.Length]);
        foreach (var n in Map) n.Answers = Answers.For(seed, n, MapRule > 0 ? 3 : 2);      // draw-free
    }

    /// SIGNAL W5 — stamp the campaign FINALE KIT: the single Boss node (always the map's last node,
    /// see GenerateMap) gets a faction, and its card's RewardText is re-keyed so the campaign map /
    /// barracks surface the ACTUAL named boss. Public so the SIGHTLINE_FINALE harness pin
    /// (Game.StartMission, NoPersist-only) can re-stamp it for reproducible per-kit shots/batches.
    public void StampFinaleKit(Faction f)
    {
        if (Map.Count == 0) return;
        var boss = Map[Map.Count - 1];
        boss.Faction = f;
        if (boss.Card != null) boss.Card.RewardText = FinaleBossName(f);
    }

    /// Display name of the finale kit's named boss (the campaign-map hint + boss card read it).
    public static string FinaleBossName(Faction f) => f switch
    {
        Faction.Legion    => "Siegelord",
        Faction.Syndicate => "Spymaster",
        _                 => "Warlord",
    };

    /// FUL-11 CEREMONY — the finale kit's one-line verb clause. ONE source of truth for the m6
    /// intro card's sub-line AND the HVT SIGHTED banner, so the ceremony text can never drift
    /// from the kit mechanics (each clause names the signature + its counter-verb, mirroring
    /// Mission.MakeFinaleBoss/MakeFinaleRetinue). None = the unstamped plain-WARLORD fallback.
    public static string FinaleKitClause(Faction f) => f switch
    {
        // (No boss name here — both call sites already headline it.)
        Faction.Legion    => "it shells marked tiles — keep moving, and kill it fast",
        Faction.Syndicate => "a shield covers its front — go round it or get above it",
        Faction.Wardens   => "a banner and a medic keep it going — kill those two first",
        _                 => "it rages at low HP — kill it quickly from there",
    };

    static void AddEdge(MissionNode a, MissionNode b) { if (!a.Next.Contains(b.Id)) a.Next.Add(b.Id); }

    /// Derive a deployment card from a node's kind: STANDARD combat, a tougher ELITE
    /// (+force, bonus perk), a lighter SUPPLY (-force, full heal), or the capstone
    /// BOSS (always Decapitate so the WARLORD must actually fall). FUL-9: fight objectives
    /// come from the hashed column-constrained plan (see GenerateMap) instead of the old
    /// ObjectiveFor(n+row) rotation — that rotation stays the SKIRMISH/offer fallback path.
    MissionCard CardForNode(MissionNode node, int seed, int anchorCol, int escortCol, int escortRow)
    {
        int n = node.Mission;
        Objective obj = DeckObjective(seed, node.Col, node.Row, anchorCol, escortCol, escortRow);
        switch (node.Kind)
        {
            case NodeKind.Start:
                return new MissionCard { Objective = ObjectiveFor(n), ModName = "STANDARD", Reward = RewardKind.None, RewardText = "-" };
            case NodeKind.Boss:
                // DECAPITATE, not Eliminate: balance data showed the boss mission as a forced
                // full-clear against a buffed brick reached by an already-attrited squad (~0% of
                // runs cleared it). "Kill the WARLORD, the rest don't matter" is a punch-through
                // the squad can actually pull off — the WARLORD is the natural HVT (DesignateHvt
                // picks the toughest non-special body, and skips its extra buff for an ELITE).
                return new MissionCard { Objective = Objective.Decapitate, ModName = "BOSS", Reward = RewardKind.None, RewardText = "Warlord" };
            case NodeKind.Elite:
                return new MissionCard { Objective = obj, ModName = "ELITE", EnemyDelta = 2, StatDelta = 1, Reward = RewardKind.BonusPerk, RewardText = "Bonus perk" };
            case NodeKind.Supply:
                return new MissionCard { Objective = obj, ModName = "SUPPLY", EnemyDelta = -1, StatDelta = -1, Reward = RewardKind.Heal, RewardText = "Full squad heal (a wound stays)" };
            case NodeKind.Event:
                if (!node.NoFight) return new MissionCard { Objective = obj, ModName = "EVENT", EnemyDelta = 0, StatDelta = 0, Reward = RewardKind.None, RewardText = "-" };
                // sentinel: an event is never built into a mission (ChooseNode intercepts it), but
                // a non-null Card keeps any generic node.Card read null-safe.
                return new MissionCard { Objective = Objective.Eliminate, ModName = "EVENT", Reward = RewardKind.None, RewardText = "-" };
            default:
                return new MissionCard { Objective = obj, ModName = "STANDARD", Reward = RewardKind.None, RewardText = "-" };
        }
    }

    /// FUL-9: the hashed column-constrained objective for a fight node (plan in GenerateMap).
    /// Pure in (seed, col, row) + the plan columns — no draws, so it round-trips on load.
    static Objective DeckObjective(int seed, int col, int row, int anchorCol, int escortCol, int escortRow)
    {
        // anchor column: Defend leaned 80/20 over Rescue — the lean (not 50/50) is what lifts
        // Defend onto >=80% of PLAYED routes: early deaths truncate routes before the anchor,
        // so the paired batch read 75% at a 75 lean; 80 + the free pool's 1-in-7 shots clears it.
        if (col == anchorCol)
            return Util.Hash3(seed, 7, col * 8 + row) % 100 < 80 ? Objective.Defend : Objective.Rescue;
        if (col == escortCol && row == escortRow) return Objective.Escort;
        int off = (int)(Util.Hash3(seed, 11, col) % (uint)FreePool.Length);
        return FreePool[(off + row) % FreePool.Length];   // rows<=3 < pool length -> siblings distinct
    }

    // Deliberately Escort-free (the <=1-per-route cap lives in the single escort node) and
    // Defend/Rescue-inclusive (the anchor guarantees one per route; the pool keeps both in
    // general rotation). Eliminate + Decapitate join the mid-run mix for the first time —
    // the old n+row rotation could only ever deal indices 1..6 to a mid node.
    static readonly Objective[] FreePool =
    {
        Objective.Eliminate, Objective.Hack, Objective.Evac, Objective.Sabotage,
        Objective.Rescue, Objective.Defend, Objective.Decapitate,
    };

    // ── THE FORK PAYS (wave fork-pays) — the routing economy's PRICES ────────────────────
    // The fork used to pay the LIGHTER fight MORE. SUPPLY was EnemyDelta -1 / StatDelta -1 /
    // full heal AND base+10 intel, against COMBAT's 0/0/none/base: a strictly dominating option,
    // which DESIGN.md 3.A calls a non-decision. (Measured: Supply 94.4% clear vs Combat 89.2%,
    // W1; Supply 89.2 / Combat 78.2 / Elite 72.3, C4 addendum.) The heal IS the reward, so SUPPLY
    // now pays a DISCOUNT: you buy safety with intel.
    //
    // And C3's declared-open half: NodeIntel switched on Kind alone and never asked
    // Run.IsKillObjective, so a PITCHED node (ELIMINATE / DECAPITATE, measured 45.3% clear) paid
    // exactly what a TASKED sibling (81.8%) paid. The map NAMED the class and gave no reason to
    // pick the hard one. PitchedPremium is that reason.
    //
    // The three constants are ordered so that AT EQUAL DEPTH, for EVERY seed and BOTH classes,
    //     ELITE (+14 .. +22)  >  COMBAT (+0 .. +8)  >  SUPPLY (-6)
    // holds strictly — which is why the class premium is paid ONLY by the two FIGHT kinds. A
    // PITCHED SUPPLY node would otherwise read base+2 and jump COMBAT's TASKED base, putting the
    // economy stop back above the fight it is supposed to be cheaper than. (The cost of that
    // choice is stated in the DEVLOG: a PITCHED SUPPLY is harder than a TASKED SUPPLY and pays
    // the same. It is a known un-priced cell, not an oversight.)
    //
    // P21 — THESE FOUR ARE NOW DIALS, NOT `const`s, AND THE REASON IS A MEASUREMENT FAILURE.
    // THE FORK PAYS shipped all four as bare `const int` with NO restore flag, against this
    // project's own rule that every gameplay lever gets one "because a wave that cannot be
    // switched off cannot be attributed". L6's bridge to the ladder of record then reproduced
    // 0 of 96 chunks; bisected by milestone with L5's own base commit as a passing control, the
    // CRN chain was intact through milestone 4 and broke at milestone 5 — this wave — and NO
    // BRIDGE COULD BE BUILT ACROSS IT, by construction. `SIGHTLINE_FORKPRICES=0` (see
    // Run.SetForkPrices) restores the pre-wave routing prices as a set. It does NOT repair L6's
    // bridge — L5's worlds were measured on a tree that no longer exists and no flag brings them
    // back. What it buys is that a FUTURE round can isolate this wave's contribution, which was
    // impossible before. See the DEVLOG for what the flag does and does not cover.
    public static int SupplyDiscount = ForkSupplyDiscount;   // the heal is the reward; safety costs intel
    public static int ElitePremium   = ForkElitePremium;     // risk-for-reward: heavier force, the biggest payout
    public static int PitchedPremium = ForkPitchedPremium;   // C3's class price, paid on Combat/Elite only

    // THE PRICES ARE A REDISTRIBUTION, NOT A CUT — and this constant is what makes that true.
    // The depth term was `10 + 4*mission` for as long as the routing economy has existed. Taking
    // 6 off SUPPLY while adding 8 to a PITCHED fight is not a wash: over the mix of nodes actually
    // PLAYED it removes 1.88 intel per mission at heat 0 and 2.06 at heat 4 (measured on this
    // wave's own base arm, `docs/measurements/fork-pays/`, 603 and 536 missions — the old table
    // paid 3.20 / 3.35 per mission in kind premiums and the new one pays 1.32 / 1.29). Left alone
    // that is a ~7% campaign-wide intel DEFLATION wearing a routing change's clothes, and round 1
    // of this wave measured exactly that: heat 0 fell 53.1 -> 46.9 with intel/run 129.0 -> 118.5.
    // Raising the depth term by 2 hands the mean back — 1.32 + 2 = 3.32 against 3.20, i.e. within
    // 0.12 intel/mission of the pre-wave LEVEL — so the fork redistributes the same pot: a route
    // through the economy stops banks less than it used to, a route through the hard fights banks
    // more, and the campaign as a whole banks what it always did. Anyone re-tuning the two prices
    // above owes this constant the same arithmetic.
    public static int DepthBase = ForkDepthBase;   // was 10 before THE FORK PAYS; see the note above

    // ── THE TWO PRICE TABLES, NAMED, so the restore is a SET and not four edits ────────────
    // THE FORK PAYS' own prices (the shipped defaults) and the ones it replaced. Both are
    // `const`, so neither table can drift: a future re-tune edits the Fork* row and the Pre* row
    // keeps meaning "milestone 4".
    public const int ForkSupplyDiscount = -6, ForkElitePremium = 14, ForkPitchedPremium = 8, ForkDepthBase = 12;
    // Pre-milestone-5: NodeIntel was `10 + 4*mission`, Supply paid base+10 (the strictly
    // dominating option this wave existed to remove), Elite paid base+14 (unchanged by the wave),
    // and there was no class price at all — a PITCHED node paid its TASKED sibling exactly.
    public const int PreForkSupplyDiscount = 10, PreForkElitePremium = 14, PreForkPitchedPremium = 0, PreForkDepthBase = 10;

    /// TRUE when the routing economy is running THE FORK PAYS' prices (the shipped default).
    public static bool ForkPricesOn = true;

    /// Set the routing economy's four prices AS A SET. `on:false` is `SIGHTLINE_FORKPRICES=0`.
    /// It must be all four or it is not a restore: the depth term moved 10 -> 12 as the
    /// REDISTRIBUTION that hands back the ~1.9-2.1 intel/mission the discount and the premium
    /// take out (see the note above), so undoing the premiums while keeping the base — or the
    /// reverse — produces an economy that never shipped and prices nothing.
    /// NOT a shipping configuration: with it off, SIGHTLINE_FORKTEST leg (A) fails by design
    /// (SUPPLY pays above a plain fight again) and SAVETEST's map fingerprints move, because
    /// SaveGame.MapFingerprint feeds each node's regenerated Intel.
    public static void SetForkPrices(bool on)
    {
        ForkPricesOn    = on;
        SupplyDiscount  = on ? ForkSupplyDiscount  : PreForkSupplyDiscount;
        ElitePremium    = on ? ForkElitePremium    : PreForkElitePremium;
        PitchedPremium  = on ? ForkPitchedPremium  : PreForkPitchedPremium;
        DepthBase       = on ? ForkDepthBase       : PreForkDepthBase;
    }

    /// The depth term every non-Event node's payout is built on.
    public static int BaseIntel(int mission) => DepthBase + 4 * Pace(mission);   // C1: paced — a longer run pays more STOPS, not a steeper rate

    /// The PITCHED premium a node's card earns: the class price, paid only by the two kinds
    /// chosen FOR their fight. Pure; Start / Boss / Supply / Event never pay it (see NodeIntel).
    public static int ClassPremium(NodeKind kind, Objective obj) =>
        (kind == NodeKind.Combat || kind == NodeKind.Elite) && IsKillObjective(obj) ? PitchedPremium : 0;

    /// Intel paid for clearing a node (the routing economy). Base is the depth term (DepthBase +
    /// 4*mission, see the redistribution note above);
    /// SUPPLY discounts, ELITE pays the top premium, and a PITCHED fight adds the class price: on a map of MapRule 5 the price of its task instead (TaskPays).
    /// START and BOSS keep the bare base: neither is a branch choice, so neither is an economy
    /// decision (there is nothing to trade against them).
    public static int NodeIntel(MissionNode node)
    {
        int baseIntel = BaseIntel(node.Mission);
        if (node.NoFight) return 0;   // an event's rewards come from the choice
        int kindMod = node.Kind switch
        {
            NodeKind.Supply => SupplyDiscount,
            NodeKind.Elite  => ElitePremium,
            NodeKind.Event  => EventDiscount,
            _               => 0,
        };
        int cls = node.TaskPay ?? (node.Card != null ? ClassPremium(node.Kind, node.Card.Objective) : 0);
        return baseIntel + kindMod + cls;
    }

    /// The legacy deploy-card fork's node kind (RECON/STANDARD/ONSLAUGHT mirror SUPPLY/COMBAT/
    /// ELITE). One mapping, so the card the player reads and the intel Game.EnterBarracks pays
    /// can never disagree about whether an offer is PITCHED.
    public static NodeKind OfferKind(MissionCard c) =>
        c == null ? NodeKind.Combat
        : c.ModName == "RECON" || c.ModName == "SUPPLY" ? NodeKind.Supply
        : c.ModName == "ONSLAUGHT" || c.ModName == "ELITE" ? NodeKind.Elite
        : NodeKind.Combat;

    /// Intel for the legacy (map-unavailable) deploy-card path: the old flat depth term plus the
    /// SAME class price the map nodes pay, so DrawDeployCard's "(+8 PITCHED)" note is true there
    /// too. The kind premiums deliberately do NOT apply here -- ONSLAUGHT already carries its own
    /// +6 risk bonus in Game.EnterBarracks and RECON's reward is the heal.
    public static int OfferIntel(MissionCard c, int mission) =>
        BaseIntel(mission) + ClassPremium(OfferKind(c), c != null ? c.Objective : Objective.Eliminate);

    /// Harness jump: walk the map greedily to a node in the target mission's column,
    /// marking the path visited and adopting that node's card (so the post-mission
    /// barracks shows the correct downstream choices).
    public void JumpTo(int mission)
    {
        if (Map.Count == 0) return;
        int targetCol = Math.Clamp(mission - 1, 0, MaxMissions - 1);
        MapPos = 0; Map[0].Visited = true;
        var node = Map[0];
        while (node.Col < targetCol && node.Next.Count > 0)
        {
            node = Map[NonEventNext(node)];
            node.Visited = true;
            MapPos = node.Id;
        }
        // harness fidelity: if we landed on an Event node (no fight), hop one more edge to a real
        // node so SIGHTLINE_MISSION builds an actual mission rather than the EVENT sentinel card.
        if (node.NoFight && node.Next.Count > 0)
        {
            node = Map[NonEventNext(node)];
            node.Visited = true;
            MapPos = node.Id;
        }
        CurrentCard = node.Card;
    }

    /// The first non-Event outgoing node id (falls back to Next[0] if all are events).
    int NonEventNext(MissionNode node)
    {
        foreach (int id in node.Next) if (!Map[id].NoFight) return id;
        return node.Next[0];
    }

    /// C3 THE TWO GAMES — the single source of truth for the objective CLASS split.
    ///
    /// Two of the eight objectives end only when hostile bodies fall: ELIMINATE (all of them) and
    /// DECAPITATE (one named one). The other six end when the squad reaches a tile, holds a timer
    /// or sets a charge — outcomes the squad can reach without beating the force. The measured
    /// consequence on mid-run campaign nodes is a 43-point win-rate gap between the two classes,
    /// which is larger than the gap between any two adjacent heat rungs.
    ///
    /// The campaign map, the briefing and the objective card all named the objective and none of
    /// them named the class, so the single biggest predictor of how hard a node is was the one
    /// property the player could not read. Everything that surfaces the class — the map node
    /// tooltip, the mission-card tag, the balance report's ENCOUNTER COMPLETION block — asks THIS
    /// predicate, so the game can never tell the player one thing and score another.
    public static bool IsKillObjective(Objective o) => o == Objective.Eliminate || o == Objective.Decapitate;

    /// String overload for the telemetry side (Stats stores the objective by name). An unparseable
    /// name is NOT a kill objective — the balance report must never silently reclassify a row.
    public static bool IsKillObjective(string name) =>
        Enum.TryParse(name, out Objective o) && IsKillObjective(o);

    /// Objective rotation baseline: an 8-objective cycle (Eliminate / Hack / Evac / Escort /
    /// Sabotage / Rescue / Defend / Decapitate), repeating.
    public static Objective ObjectiveFor(int n) => ((n - 1) % 8) switch
    {
        1 => Objective.Hack,
        2 => Objective.Evac,
        3 => Objective.Escort,
        4 => Objective.Sabotage,
        5 => Objective.Rescue,
        6 => Objective.Defend,
        7 => Objective.Decapitate,
        _ => Objective.Eliminate,
    };

    public static MissionCard StandardCard(int n) => new MissionCard
    {
        Objective = ObjectiveFor(n), ModName = "STANDARD",
        EnemyDelta = 0, StatDelta = 0, Reward = RewardKind.None, RewardText = "-",
    };

    /// Build three distinct next-mission deployments: a safer RECON, a STANDARD,
    /// and a high-risk ONSLAUGHT, each with its own objective + reward.
    public void GenerateOffers(int n)
    {
        Offers.Clear();
        Objective def = ObjectiveFor(n);
        var pool = new List<Objective> { Objective.Eliminate, Objective.Hack, Objective.Evac, Objective.Escort, Objective.Sabotage, Objective.Rescue, Objective.Defend, Objective.Decapitate };
        Objective Other(params Objective[] avoid)
        {
            var picks = pool.FindAll(o => System.Array.IndexOf(avoid, o) < 0);
            return picks[Util.RandInt(0, picks.Count - 1)];
        }
        var recon = Other(def);
        var onslaught = Other(def, recon);
        Offers.Add(new MissionCard { Objective = recon, ModName = "RECON", EnemyDelta = -1, StatDelta = -1, Reward = RewardKind.Heal, RewardText = "Full squad heal (a wound stays)" });
        Offers.Add(StandardCard(n));
        Offers.Add(new MissionCard { Objective = onslaught, ModName = "ONSLAUGHT", EnemyDelta = 2, StatDelta = 1, Reward = RewardKind.BonusPerk, RewardText = "Bonus perk" });
    }

    /// Reward: grant a bonus perk choice to a survivor who has perks left.
    public void AddBonusPerk() => TryQueueBonusPerk("ONSLAUGHT");

    // ── P18 "THE SECOND AXIS": the width and the recipient of a perk offer ──────────────────
    /// How many perks an offer puts on the table. 2 is the shipped default; the COMBAT TRIALS
    /// war-room unlock raises it to 3. Set by Game.RefreshMetaWidths from the persisted profile —
    /// NEVER read from Run itself, which owns no disk. Left at 2 under NoPersist, so the flywheel,
    /// autoplay and PAIRTEST draw exactly the RNG they drew before P18.
    public static int PerkOfferWidth = 2;
    public const int PerkOfferWidthMax = 3;
    /// Whether a BONUS perk offer lets the player choose its recipient (SIGHTLINE_PERKPICK=0 off).
    public static bool BonusPerkPick = true;

    /// The soldiers a BONUS perk may be given to — the SAME predicate the random roll below uses,
    /// so the picker can never offer a recipient the roll would not have chosen (or hide one it would).
    /// `held` is an offer already queued and now being moved: it does not count against its own recipient.
    public List<Unit> BonusPerkCandidates(PerkOffer held = null) => Squad.FindAll(u => CountAvail(u) >= 2 && !TalentsFull(u, held));

    /// Queue a bonus perk for an eligible survivor (>=2 perks left).
    /// Returns false (and queues nothing) if no soldier is eligible.
    ///
    /// The RECIPIENT is still ROLLED here and the roll is unchanged — it is the offer's DEFAULT, and
    /// keeping it is what makes this change free of RNG-stream drift (the headless paths never open
    /// the picker, so they see exactly the pre-P18 draw sequence). The player then re-targets it in
    /// the chooser through RetargetBonusPerk, which spends no draws at all.
    public const string BonusSays = ": you choose who learns it";
    public bool TryQueueBonusPerk(string reason, Unit to = null)
    {
        var eligible = BonusPerkCandidates();
        if (eligible.Count == 0) return false;
        if (to != null && !eligible.Contains(to)) return false;
        var u = to ?? eligible[Util.RandInt(0, eligible.Count - 1)];
        var avail = new List<Perk>();
        foreach (var p in PerkDef.All) if (!u.Perks.Contains(p) && Upgrades.Offered(UpIds.Of(p))) avail.Add(p);
        PickPerkPair(avail, out Perk a, out Perk b);
        var off = new PerkOffer { Unit = u, A = a, B = b, Bonus = true };
        AddThirdOption(off, u); Alive(off);
        off.Seed = Mix(Mission * 7919 + Report.Count * 131 + Squad.Count, (int)a * 31 + (int)b * 17 + reason.Length);
        off.RolledUnit = u; off.RolledA = off.A; off.RolledB = off.B; off.RolledC = off.C; off.RolledHasC = off.HasC;
        PendingPerks.Add(off);
        Report.Add(!BonusPerkPick ? $"{u.Name} earns a bonus perk ({reason})"
            : (reason switch { "requisition" => "Bonus perk bought", "FIELD EVENT" => "Bonus perk from the event", _ => "Bonus perk won" }) + BonusSays);
        return true;
    }

    /// COMBAT TRIALS: widen an offer to a third distinct unowned perk. One extra Util.Rng draw, and
    /// ONLY when PerkOfferWidth has been raised off its default by a real profile — so a batch,
    /// autoplay run or screenshot never takes it. No-op when the soldier has fewer than 3 perks left.
    static void AddThirdOption(PerkOffer off, Unit u)
    {
        if (PerkOfferWidth < 3 || off == null || u == null) return;
        var rest = new List<Perk>();
        foreach (var p in PerkDef.All) if (!u.Perks.Contains(p) && p != off.A && p != off.B && Upgrades.Offered(UpIds.Of(p))) rest.Add(p);
        if (rest.Count == 0) return;
        off.C = rest[Util.RandInt(0, rest.Count - 1)];
        off.HasC = true;
    }

    /// A stable hash of a string. Deliberately NOT the framework's own string hash, which .NET
    /// randomises per PROCESS — a per-process key would give the same soldier a different offer on
    /// every launch, and the whole point of the retarget derivation is that it is stable.
    internal static int StrHash(string s)
    {
        unchecked
        {
            uint h = 2166136261u;
            if (s != null) foreach (char c in s) h = (h ^ c) * 16777619u;
            return (int)(h & 0x7fffffff);
        }
    }

    /// A pure integer hash (FNV-1a + a finalising mix). Deterministic, allocation-free and — the
    /// point — it draws NOTHING from Util.Rng, so a recipient retarget cannot move the world.
    static int Mix(int a, int b)
    {
        unchecked
        {
            uint h = 2166136261u;
            h = (h ^ (uint)a) * 16777619u;
            h = (h ^ (uint)b) * 16777619u;
            h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
            return (int)(h & 0x7fffffff);
        }
    }

    /// Re-target a BONUS perk offer at `to`. Returns false when the offer is not a bonus offer, the
    /// picker is switched off, or `to` is not an eligible recipient. Re-selecting the ROLLED
    /// recipient restores the pair the RNG dealt; anyone else gets a pair derived from `Seed` by
    /// Mix() alone — same class-line bias as MakePerkOffer, zero Util.Rng draws, and stable, so
    /// toggling between candidates can never re-roll a better offer out of the same reward.
    public bool RetargetBonusPerk(PerkOffer off, Unit to)
    {
        if (off == null || to == null || !off.Bonus || !BonusPerkPick) return false;
        if (CountAvail(to) < 2 || TalentsFull(to, off)) return false;
        return GiveBonusPerk(off, to);
    }

    /// The same without asking whether there is room (two bonus perks can change places).
    static bool GiveBonusPerk(PerkOffer off, Unit to)
    {
        if (ReferenceEquals(to, off.Unit)) return true;   // already there
        if (ReferenceEquals(to, off.RolledUnit))
        {
            off.Unit = to; off.A = off.RolledA; off.B = off.RolledB; off.C = off.RolledC; off.HasC = off.RolledHasC;
            Alive(off); return true;
        }
        return DealByHash(off, to);
    }

    static bool DealByHash(PerkOffer off, Unit to)
    {
        var avail = new List<Perk>();
        foreach (var p in PerkDef.All) if (!to.Perks.Contains(p) && Upgrades.Offered(UpIds.Of(p))) avail.Add(p);
        if (avail.Count < 2) return false;
        var line = new List<Perk>();
        foreach (var p in ClassLine(to.Cls)) if (!to.Perks.Contains(p) && Upgrades.Offered(UpIds.Of(p))) line.Add(p);
        var aPool = line.Count > 0 ? line : avail;
        Perk na = aPool[Mix(off.Seed, StrHash(to.Name) ^ 0x51) % aPool.Count];
        var other = avail.FindAll(p => p != na);
        var spicy = other.FindAll(p => !(IsStatBump(na) && IsStatBump(p)));
        var bPool = spicy.Count > 0 ? spicy : other;
        Perk nb = bPool[Mix(off.Seed, StrHash(to.Name) ^ 0x9E) % bPool.Count];
        off.Unit = to; off.A = na; off.B = nb; off.C = default; off.HasC = false;
        if (PerkOfferWidth >= 3)
        {
            var rest = avail.FindAll(p => p != na && p != nb);
            if (rest.Count > 0) { off.C = rest[Mix(off.Seed, StrHash(to.Name) ^ 0xC3) % rest.Count]; off.HasC = true; }
        }
        Alive(off); return true;
    }

    /// A perk that would change nothing for its soldier: a SENTINEL has GUARDIAN built in, and the same effect counts once (Combat).
    public static bool NoDeadPerk = true;
    static bool Dead(Unit u, Perk p) => NoDeadPerk && u != null && p == Perk.Guardian && u.HasSpec(Spec.Sentinel);

    /// Puts another perk in the place of a dead one. After the deal and without a draw, so the dice stand where they always stood.
    static PerkOffer Alive(PerkOffer off)
    {
        if (off?.Unit is not { } u) return off;
        Perk Swap(Perk p)
        {
            if (!Dead(u, p)) return p;
            bool Free(Perk q) => !Dead(u, q) && !u.Perks.Contains(q) && Upgrades.Offered(UpIds.Of(q)) && q != off.A && q != off.B && !(off.HasC && q == off.C) && !IsStatBump(q);
            var pool = Array.FindAll(ClassLine(u.Cls), Free); if (pool.Length == 0) pool = Array.FindAll(PerkDef.All, Free);
            return pool.Length == 0 ? p : pool[Mix(StrHash(u.Name), u.Perks.Count * 131 + (int)off.A * 17 + (int)off.B) % pool.Length];
        }
        off.A = Swap(off.A); off.B = Swap(off.B); if (off.HasC) off.C = Swap(off.C);
        return off;
    }
    /// SENTINEL counts for nothing beside a GUARDIAN learned earlier (Mod.Unless), so the fork takes that perk's place.
    public static bool ForkFrees(Unit u, Spec s) => NoDeadPerk && s == Spec.Sentinel && u != null && u.Perks.Contains(Perk.Guardian);

    /// The fork was picked after the cards were dealt. A perk that it has built in is given back as a pick of another, dealt without a draw.
    public void OffersAfterFork(Unit u)
    {
        foreach (var o in PendingPerks) if (o.Unit == u) Alive(o);
        if (!ForkFrees(u, u.Spec)) return;
        u.Perks.Remove(Perk.Guardian);
        var off = new PerkOffer { Seed = Mix(StrHash(u.Name), Mission * 7919 + u.Perks.Count) };
        if (!DealByHash(off, u)) return;
        off.RolledUnit = u; off.RolledA = off.A; off.RolledB = off.B; off.RolledC = off.C; off.RolledHasC = off.HasC;
        PendingPerks.Add(off); Report.Add($"{u.Name} has GUARDIAN built in now  (choose a perk)");
    }

    // A pure stat-bump perk applies once on grant and is otherwise a passive non-decision
    // (Tank +HP / Sprinter +mob). Offering TWO of these together is the dullest possible pick,
    // so PickPerkPair nudges away from it (below) when a more interesting alternative exists.
    static bool IsStatBump(Perk p) => p == Perk.Tank || p == Perk.Sprinter;

    /// Choose two distinct perks from `avail` for a pick-1-of-2 offer (caller guarantees
    /// avail.Count >= 2). Light curation for variety: if the rolled pair is BOTH pure stat
    /// bumps and a non-stat-bump perk is available, re-roll the second pick among the
    /// interesting perks so every offer presents at least one real tactical decision. The
    /// happy path consumes the same two RNG draws as before, so behaviour only changes for
    /// the rare all-stat-bump pair (keeps things deterministic-friendly).
    static void PickPerkPair(List<Perk> avail, out Perk a, out Perk b)
    {
        int i = Util.RandInt(0, avail.Count - 1);
        int j = Util.RandInt(0, avail.Count - 2); if (j >= i) j++;
        a = avail[i]; b = avail[j];
        if (IsStatBump(a) && IsStatBump(b))
        {
            Perk first = a;   // local copy (an out-param can't be captured by the lambda below)
            var interesting = avail.FindAll(p => !IsStatBump(p) && p != first);
            if (interesting.Count > 0) b = interesting[Util.RandInt(0, interesting.Count - 1)];
        }
    }

    /// Harness seam: REWARDTEST asserts that BonusPerkCandidates() IS the roll's eligibility set,
    /// which it can only do by asking the predicate itself rather than restating it.
    public static int CountAvailForTest(Unit u) => CountAvail(u);

    static int CountAvail(Unit u)
    {
        int c = 0;
        foreach (var p in PerkDef.All) if (!u.Perks.Contains(p) && Upgrades.Offered(UpIds.Of(p))) c++;
        return c;
    }

    /// Begin a fresh campaign. `drafted` (when non-null) seats a player-chosen founding squad
    /// from the run-opening DRAFT; otherwise the fixed default core is used. Every existing
    /// caller (the harness path StartMission -> Start()) compiles unchanged via the default.
    public void Start(List<Unit> drafted = null)
    {
        Squad = drafted ?? Sightline.Mission.NewRunSquad();
        if (CrossGuns && drafted == null) CrossTrain(Squad);
        Mission = 0;
        Intel = 0;
        LastFailed = false; MissionsLost = 0; LostAt.Clear();
        CheckpointUsed = false; FinaleGuard = 0;   // the one-time REINFORCEMENTS redeploy is fresh each run
        Fallen.Clear();
        Report.Clear();
        PendingPerks.Clear();
        PendingSpecs.Clear();     // W2: specialization forks reset with the run
        ActiveBoons.Clear();      // boons are run-scoped: a fresh run starts with none
        BoonOffer.Clear();
        Contract = Contract.None; // contract is set from the draft in StartMission (default STANDARD)
        // generate the branching campaign map and seat the squad at its START node
        MapRule = NewMapRule; EventAt = -1; EventPay = 0;
        MapSeed = Util.RandInt(1, int.MaxValue - 1);
        GenerateMap(MapSeed);
        MapPos = 0;
        Map[0].Visited = true;
        CurrentCard = Map[0].Card;
    }

    // ---- adaptive assist (meta) ----
    /// The active assist tier (0..AssistMax). Disabled above Heat 0 — Heat is the hard mode, so a
    /// struggling player on base difficulty gets help, while anyone climbing the ladder never does.
    ///
    /// R2 reviewed and KEPT the RECRUIT case, which the `> 0` test makes stack the assist ON TOP of
    /// RECRUIT's own relief. That is deliberate, not an oversight of W5's new rung:
    ///   - The assist responds to a LOSS STREAK, not to a difficulty rung. The player most likely
    ///     to have one is the player on the on-ramp; switching the safety net off precisely there
    ///     inverts the reason it exists.
    ///   - The stack is worth ONE point. RECRUIT is -1 force-wide HP/Aim and the assist is already
    ///     up to -AssistMax on its own at heat 0, so the RECRUIT+assist floor is -6 against heat
    ///     0's -5. It does not open a new order of magnitude of relief.
    ///   - The gate that actually matters is intact: any rung ABOVE standard gets nothing. Winning
    ///     at RECRUIT still does not advance the Heat ceiling, so no assisted win buys progression.
    /// If it is ever changed, the test to change is `HeatLevel > 0` -> `HeatLevel != 0`, and
    /// Game.AssistPreview (`PendingHeat > 0`) must move in the same commit or the intro chip lies.
    /// P18 "THE SECOND AXIS" — THE LATCH. The test is the heat the run STARTED at, not the heat it
    /// is CURRENTLY at. Three field-event arms (relic:0 / informant:1 / reservecall:1) raise
    /// `HeatLevel` mid-run, and the old `HeatLevel > 0` test therefore switched the assist OFF for
    /// the rest of a heat-0 run the moment one of them fired — SILENTLY, and for a player who had
    /// dialled a rung where the assist is meant to exist. The assist responds to a LOSS STREAK
    /// (see the note above); a gamble the player took inside a run is not an opt-out of the safety
    /// net they had before they took it, and nothing on screen ever said it was one. Note that the
    /// heat rise itself is UNCHANGED — the enemy still gets the rung it was promised; only the
    /// relief the player already had stops being confiscated as a hidden second cost.
    /// `Game.AssistPreview`'s `PendingHeat > 0` is now EXACTLY this predicate at run start, so the
    /// intro's FIELD SUPPORT chip is truthful for the whole run instead of only its first event.
    /// SIGHTLINE_ASSISTLATCH=0 (AssistLatch = false) restores the pre-P18 live-heat test exactly.
    public static bool AssistLatch = true;
    public int AssistLevel => (AssistLatch ? StartHeat : HeatLevel) > 0 ? 0 : Math.Min(AssistMax, LossStreak);

    /// Enemy stat-bump relief from the assist (subtracted from statDelta in SetupMission): one
    /// point of force-wide -HP/-Aim per tier. Small + capped so it eases, never trivialises.
    public int AssistStatRelief => AssistLevel;

    /// Record a finished run for the assist meta: a win wipes the streak, a loss grows it (capped).
    public void RecordRunResult(bool win) { LossStreak = win ? 0 : Math.Min(99, LossStreak + 1); }

    // ---- deployment selection ----
    /// The deploy cap for the NEXT mission (the one the barracks is preparing for). The RapidDeploy
    /// boon adds a body, capped at DeployCapMax (= the battlefield spawn capacity), so it boosts the
    /// early/mid game without ever overflowing PlayerSpawns.
    public int NextDeployCap => DeployCapAt(Mission + 1);
    public int DeployCapAt(int mission) => Math.Min(DeployCapMax, DeployCapFor(mission) + Upgrades.SumSquad(this, Stat.DeploySlots));

    /// Choose the DEFAULT deployment for the next mission: field the best NextDeployCap soldiers
    /// (healthy + senior first; the wounded sink to the bench when there are healthy alternatives),
    /// benching the rest. Sets Unit.Benched across the whole roster. The player may override this
    /// in the barracks; the autopilot just takes the default. Deterministic (stable ordering).
    public void AutoDeploy()
    {
        int cap = NextDeployCap;
        var ordered = new List<Unit>(Squad);
        ordered.Sort(DeployPreference);   // W9: shared with ReconcileDeployment so the two can't diverge
        for (int i = 0; i < ordered.Count; i++) ordered[i].Benched = i >= cap;
    }

    /// Soldiers that will deploy next mission (Benched == false), for UI/queries.
    public List<Unit> Deployed => Squad.FindAll(u => !u.Benched);

    /// C5 THE HARD EDGES — THE FIELDING INVARIANT: a run with soldiers must put at least one of
    /// them on the board.
    ///
    /// `Game.ToggleBench` enforces ">= 1 deployed" at the UI, so no CLICK can empty the field —
    /// but `Benched` is a persisted per-soldier flag with no such guard on the way IN, and
    /// `SetupMission` builds `Players` straight from `Squad.Where(!Benched)`. A save.json with
    /// every soldier benched (an edit, a truncated write, an older build's roster) resumed into a
    /// mission with an EMPTY BOARD: nobody to select, nobody to lose, no way to play the run out.
    /// Found by SIGHTLINE_SAVEEDGETEST.
    ///
    /// The repair is the deployment rule that already exists — best `NextDeployCap` soldiers,
    /// healthy and senior first — applied only when the field would otherwise be empty, so a
    /// player's own bench choices are never touched. Returns true when it had to intervene.
    public bool EnsureFieldable()
    {
        if (Squad.Count == 0 || Deployed.Count > 0) return false;
        // C5 REVIEW FIX: AutoDeploy sizes the field for the NEXT mission (DeployCapFor(Mission+1)),
        // which is right in the barracks and wrong here — SetupMission has already advanced
        // Run.Mission, so recovering an all-benched save at mission 2 fielded FIVE where the cap
        // for the mission about to be played is four. Field to THIS mission's cap, by the same
        // preference order AutoDeploy uses (healthy + senior first), so the recovery lands on the
        // squad the game would have fielded anyway.
        int cap = Math.Min(DeployCapMax, DeployCapFor(Math.Max(1, Mission)) + Upgrades.SumSquad(this, Stat.DeploySlots));
        var ordered = new List<Unit>(Squad);
        ordered.Sort(DeployPreference);
        for (int i = 0; i < ordered.Count; i++) ordered[i].Benched = i >= cap;
        if (Deployed.Count == 0) Squad[0].Benched = false;   // a cap of 0 is not a reason to field nobody
        return true;
    }

    /// W9 REVIEW FIX — reconcile the deployment after a ROSTER CHANGE while PRESERVING the player's
    /// own bench choices.
    ///
    /// AutoDeploy above re-derives Benched for the WHOLE roster from a fixed rule, which is right at
    /// a DEBRIEF (nobody has expressed a preference yet) and wrong afterwards: calling it from
    /// Game.ResolveEvent silently discarded a manual swap the player had just made in the barracks,
    /// on EVERY event — including outcomes with no roster change at all. Measured on an Intel-only
    /// outcome: MANUAL `VEGA[B],KRESS[D],NOX[D],BISHOP[D],LYNX[D]` came back
    /// `VEGA[D],KRESS[D],NOX[B],BISHOP[D],LYNX[D]`. ResolveEvent is the checkpoint site, so the
    /// clobbered deployment is what gets persisted.
    ///
    /// This touches only as many soldiers as the change forces:
    ///   1. anyone the event ADDED (absent from `known`) starts BENCHED — the player never picked them;
    ///   2. fill free slots from the bench, best first — this is the freed-slot case (a release took a
    ///      DEPLOYED body and left a hole the player did not choose);
    ///   3. trim over the cap, worst first — a cap is a cap.
    /// Everyone the player deliberately seated or benched keeps that state. No RNG draw.
    public void ReconcileDeployment(HashSet<Unit> known)
    {
        int cap = NextDeployCap;
        foreach (var u in Squad) if (known != null && !known.Contains(u)) u.Benched = true;   // (1)
        var order = new List<Unit>(Squad);
        order.Sort(DeployPreference);
        foreach (var u in order)                                                              // (2)
            if (u.Benched && Deployed.Count < cap) u.Benched = false;
        for (int i = order.Count - 1; i >= 0 && Deployed.Count > cap; i--)                    // (3)
            if (!order[i].Benched) order[i].Benched = true;
    }

    /// `u` was benched for a wound that is now cured: back in, in the place of the last of the squad if it is full and `u` ranks before them.
    public Unit Seat(Unit u)
    {
        if (!u.Benched) return null;
        var (goes, last) = SeatFor(u, Deployed); if (!goes) return null;
        if (last != null) last.Benched = true;
        u.Benched = false;
        return last;
    }
    /// Does somebody from the bench get a place among `field`, and whose? Null: a free one.
    (bool goes, Unit last) SeatFor(Unit u, List<Unit> field)
    {
        if (field.Count < NextDeployCap) return (true, null);
        var last = field.OrderBy(q => q, Comparer<Unit>.Create(DeployPreference)).LastOrDefault();
        return last == null || DeployPreference(u, last) >= 0 ? (false, null) : (true, last);
    }
    /// What treating this soldier will do to the squad, told before it is paid (BuyFor does it): `gone` rests instead, and `next`, once treated as well, comes before `u`.
    public (bool goes, Unit gone, Unit next) IfTreated(Unit u)
    {
        static Unit Well(Unit v) { var w = v.Ghost(); w.Wound = 0; w.Hp = w.MaxHp; return w; }
        var me = Well(u); var (goes, gone) = SeatFor(me, Deployed); if (!goes) return default;
        var field = Deployed.Where(q => q != gone).Append(me).ToList();
        return (true, gone, Squad.Find(v => v != u && v.Benched && v.Wound > 0 && SeatFor(Well(v), field).last == me));
    }

    /// The deploy ORDER used by both AutoDeploy and ReconcileDeployment: healthy before wounded,
    /// senior before junior, healthier before hurt, bloodier before green, stable name tiebreak.
    static int DeployPreference(Unit a, Unit b)
    {
        int aw = a.Wound > 0 ? 1 : 0, bw = b.Wound > 0 ? 1 : 0;
        if (aw != bw) return aw - bw;
        if (a.Rank != b.Rank) return b.Rank - a.Rank;
        if (a.Hp != b.Hp) return b.Hp - a.Hp;
        if (a.Kills != b.Kills) return b.Kills - a.Kills;
        return string.CompareOrdinal(a.Name, b.Name);
    }

    // ---- boon offers ----
    public static int BoonEvery = 1;      // SIGHTLINE_BOONEVERY=2: a doctrine after every second mission only

    /// Build a fresh pick-1-of-3 boon offer from the boons not yet taken this run (fewer if the
    /// pool is nearly exhausted; empty if all are owned). Deterministic-friendly (Util.RandInt).
    /// `endless` (W1 mode-seam) drops GHOST and RAPID DEPLOY from the pool — both are structurally
    /// inert in LAST STAND (the stand is never concealed; NextDeployCap is never read mid-stand),
    /// so a mid-stand offer must never present a dead pick.
    public void GenerateBoonOffer(bool endless = false)
    {
        BoonOffer.Clear();
        var led = new List<Boon>();
        if (!endless && BoonEvery > 1 && Mission % BoonEvery != 0) return;
        var pool = new List<Boon>();
        foreach (var b in BoonDef.All)
        {
            if (ActiveBoons.Contains(b) || !BoonLive(b, Squad)) continue;
            if (UpIds.Of(b) >= UpId.IncRounds) { if (BoonWorks(b)) led.Add(b); continue; }
            // W10: FIELD STORES stays excluded mid-stand (utility items are granted once by
            // Mission.Build at stand setup; a mid-stand pick would refill nothing). FUL-6: TERROR
            // LEAVES the exclusion list — wave hostiles now land in real morale sub-pods
            // (SpawnEndlessBodies splits each wave via Mission.PodPlan, ids 100+), so rout
            // durations exist mid-stand and the boon is live again (W1's no-inert-picks invariant
            // cuts the other way now). Endless-only boon-pool composition change, accepted —
            // campaign CRN pairing is untouched (this branch only runs with endless: true).
            if (endless && (b == Boon.Ghost || b == Boon.RapidDeploy
                            || b == Boon.FieldStores)) continue;
            pool.Add(b);
        }
        // a doctrine that needs a partner is dealt to a squad that has one, in place of the third card: in the common
        // pool it would push out the plain strong ones (docs/measurements/power-step8-2026-12)
        if (!Synergy.Lead) pool.AddRange(led);
        for (int i = pool.Count - 1; i > 0; i--) { int j = Util.RandInt(0, i); (pool[i], pool[j]) = (pool[j], pool[i]); }
        for (int i = 0; i < pool.Count && i < 3; i++) BoonOffer.Add(pool[i]);
        pool.AddRange(led);
        if (Synergy.Live)
        {
            var owned = Synergy.Owned(this);
            Synergy.LeadPick(BoonOffer, pool, b => Synergy.Partners(owned, UpIds.Of(b), null).Count > 0, n => Util.RandInt(0, n - 1));
        }
    }

    /// May a doctrine of Synergy.cs be given: does it work with anything the squad has? The older ones always may.
    public bool BoonWorks(Boon b) => Upgrades.Offered(UpIds.Of(b)) && (UpIds.Of(b) < UpId.IncRounds || Synergy.Partners(Synergy.Owned(this), UpIds.Of(b), null).Count > 0);

    /// SHOCK DOCTRINE lifts BRACE's damage cut, so it is offered once somebody braces.
    static bool BoonLive(Boon b, List<Unit> squad) =>
        Upgrades.Offered(UpIds.Of(b)) && (b != Boon.ShockDoctrine || (squad != null && squad.Any(u => u.HasUp(UpId.Brace))));

    /// Adopt a boon from the current offer (no-op if not on offer or already owned).
    public void ChooseBoon(Boon b)
    {
        if (!BoonOffer.Contains(b) || ActiveBoons.Contains(b)) return;
        var before = Specialist.Levels(this);
        ActiveBoons.Add(b);
        var news = Specialist.News(this, before).ToList(); Report.AddRange(news); LineTele.Pick(this, "doctrine", news.Count);
        BoonOffer.Clear();
        Sightline.Stats.RecordBoon(BoonDef.Code(b));
        Report.Insert(0, $"DOCTRINE: {BoonDef.Name(b)}  ({BoonDef.Desc(b)})");
    }

    // ---- run-opening squad draft (Wave 3) ----
    /// The number of recruits offered in the run-opening draft (pick DraftCap of these).
    public const int DraftPoolSize = 6;
    // COUNTERPLAY: at most this many of the draft's DraftPoolSize candidates are recalled VETERANS
    // (the rest are fresh recruits), so a returning legacy is a bonus option, never the whole squad —
    // this bounds the power creep while giving the run continuity.
    public const int MaxDraftVeterans = 2;

    /// Build the run-opening DRAFT candidate pool: up to MaxDraftVeterans recalled VETERANS (most-storied
    /// first, from the cross-run reserve) followed by fresh recruits with class VARIETY (no more than 2 of
    /// any single class) so the pick is a real "what squad thesis" decision, not a random dump.
    /// Deterministic-friendly (Mission.MakeRecruit -> Util.RandInt). Pure construction — does NOT touch
    /// run state, so it's safe to call from the self-test. `veterans` null/empty == the all-fresh pool
    /// (the harness/self-test path, byte-stable).
    /// Names of EVERY veteran in the persistent reserve (not just the <=2 recalled into the draft),
    /// captured by GenerateDraftPool. Mid-run backfill re-rolls away from these too: a rookie who
    /// shares a reserve legend's name would OVERWRITE that legend at EnshrineVeterans ("newest
    /// record wins" dedup keys on Unit.Name). Static like the pool generator itself; repopulated
    /// each draft (NoPersist drafts pass null -> empty set, so the harness never reads disk here).
    public static HashSet<string> ReserveNames = new();

    /// CROSS-TRAINING's other guns; SIGHTLINE_CROSSGUNS=1 (headless) gives them to the founders of a simulated campaign too.
    public static bool CrossGuns;
    public static void CrossTrain(List<Unit> pool, float chance = 35f)
    {
        foreach (var u in pool)
        {
            if (u.FromReserve || !Util.Roll(chance)) continue;
            var opts = Weapon.ArmoryOptions(u.Cls);
            var others = new List<WeaponKind>();
            foreach (var k in opts) if (u.Weapon == null || k != u.Weapon.Kind) others.Add(k);
            if (others.Count == 0) continue;
            u.Weapon = Weapon.Make(others[Util.RandInt(0, others.Count - 1)]);
            u.Ammo = u.Weapon.Clip;
        }
    }

    // W9 (SIGNAL): `maxVeterans` widens the recall window (the STANDING RESERVE unlock recalls a
    // third veteran); `crossTrain` (the CROSS-TRAINING unlock) lets a fresh recruit roll an alternate
    // class-legal weapon. Both DEFAULT to today's behavior — the harness/self-test call sites pass
    // nothing, so the veterans=null path stays byte-identical (no extra RNG draws when crossTrain=false).
    public static List<Unit> GenerateDraftPool(List<Unit> veterans = null,
                                               int maxVeterans = MaxDraftVeterans, bool crossTrain = false)
    {
        var pool = new List<Unit>();
        var classCount = new Dictionary<string, int>();
        int vetCap = Math.Clamp(maxVeterans, 0, DraftPoolSize);
        // APEX W5: callsigns already seated (veterans included) — every MakeRecruit below re-rolls
        // away from them, so a draft can never offer two soldiers sharing a name (duplicate names
        // silently merged bond/memorial/veteran records, which all key on Unit.Name).
        var takenNames = new HashSet<string>();
        ReserveNames = new HashSet<string>();
        // W9 THE REPAIR: skip a structurally broken recall. SaveGame.LoadMetaDto now drops these at
        // the source, but this loop is PUBLIC and reachable with a hand-built list, and a null Cls
        // walked straight into a raw Dictionary key lookup below (ArgumentNullException, unhandled, on
        // NEW CAMPAIGN) while a null Name went silently into ReserveNames. Same class of defect the
        // EnumOr/AddDefined ordinal clamps closed for enums, left open for strings.
        static bool VeteranUsable(Unit v) => v != null && !string.IsNullOrEmpty(v.Name) && !string.IsNullOrEmpty(v.Cls);
        if (veterans != null) foreach (var v in veterans) if (VeteranUsable(v)) ReserveNames.Add(v.Name);
        // Phase 0 — seat up to vetCap recalled veterans (already most-storied-first from the
        // reserve). They bypass the class-variety cap (a returning legend is a deliberate exception) but
        // still count toward the pool size, so the fresh phases fill the remainder.
        if (veterans != null)
            foreach (var v in veterans)
            {
                if (pool.Count >= vetCap) break;
                if (!VeteranUsable(v)) continue;
                pool.Add(v);
                takenNames.Add(v.Name);
                classCount.TryGetValue(v.Cls, out int vc);
                classCount[v.Cls] = vc + 1;
            }
        // Phase 1 — seed DISTINCT classes first (cap 1 each), so the draft always offers a broad spread
        // (with 5 classes and a 6-card pool, every class appears at least once: the choice is which to
        // DOUBLE up + who to leave behind, not "which 3 classes did the dice give me"). Bounded re-roll.
        int guard = 0;
        while (pool.Count < DraftPoolSize && guard++ < 400)
        {
            var u = Sightline.Mission.MakeRecruit(takenNames);
            classCount.TryGetValue(u.Cls, out int c);
            if (c >= 1) continue;                 // phase 1: at most one of each class
            classCount[u.Cls] = c + 1;
            pool.Add(u);
            takenNames.Add(u.Name);
            if (classCount.Count >= 5) break;     // covered every class -> move to the fill phase
        }
        // Phase 2 — fill the remaining slots allowing a SECOND of any class (cap 2) for some duplication.
        guard = 0;
        while (pool.Count < DraftPoolSize && guard++ < 400)
        {
            var u = Sightline.Mission.MakeRecruit(takenNames);
            classCount.TryGetValue(u.Cls, out int c);
            if (c >= 2) continue;
            classCount[u.Cls] = c + 1;
            pool.Add(u);
            takenNames.Add(u.Name);
        }
        // Safety: if the (bounded) re-rolls somehow under-filled, top up so the pool is always exactly
        // DraftPoolSize (never blocks the draft).
        while (pool.Count < DraftPoolSize)
        {
            var u = Sightline.Mission.MakeRecruit(takenNames);
            pool.Add(u);
            takenNames.Add(u.Name);
        }
        // W9 CROSS-TRAINING (unlock-gated by the caller): a fresh recruit may arrive carrying an
        // alternate class-legal weapon — a SIDEGRADE from Weapon.ArmoryOptions (the role's curated
        // option set, never a strict upgrade), so the draft offers builds you'd otherwise pay ARMORY
        // intel for. One pass over the finished pool; ZERO extra RNG draws when off (byte-stable).
        if (crossTrain) CrossTrain(pool);
        return pool;
    }

    /// Build a fresh pick-1-of-3 STARTING boon offer for the draft (distinct boons from the
    /// full pool — a fresh run owns none yet). Returned as a list; the draft single-selects one.
    public static List<Boon> GenerateDraftBoonOffer()
    {
        var pool = BoonDef.All.Where(b => UpIds.Of(b) < UpId.IncRounds && BoonLive(b, null)).ToList();      // nobody owns a partner yet
        for (int i = pool.Count - 1; i > 0; i--) { int j = Util.RandInt(0, i); (pool[i], pool[j]) = (pool[j], pool[i]); }
        var offer = new List<Boon>();
        for (int i = 0; i < pool.Count && i < 3; i++) offer.Add(pool[i]);
        return offer;
    }

    /// APEX W7 — the promotion beat, shared by the barracks debrief and LAST STAND's mid-stand
    /// FIELD PROMOTION heartbeat. Advances rank while banked kills clear the next threshold,
    /// queueing a PendingPerks pick-1-of-2 (stat-bump fallback when a soldier already owns every
    /// perk), then queues the one-time CLASS SPECIALIZATION fork the first time SpecRank
    /// (Corporal) is reached — offered once (not yet specialized, no offer already queued, and
    /// the class actually has a 2-fork table). Report lines land in Run.Report (the barracks
    /// screen shows them; the endless heartbeat clears Report per beat).
    public void PromoteEligible(Unit u)
    {
        // promotions: advance rank while the soldier's XP clears the next threshold
        while (Xp.RankDue(u))
        {
            u.Rank++;
            if (RankTrack) { TakeRank(u); continue; }
            var offer = MakePerkOffer(u);
            if (offer != null)
            {
                PendingPerks.Add(offer);
                Report.Add($"{u.Name} promoted to {Ranks[u.Rank]}  (choose a perk)");
            }
            else
            {
                string buff = ApplyStatBoost(u, u.Rank);
                Report.Add($"{u.Name} promoted to {Ranks[u.Rank]}  ({buff})");
            }
        }

        // W2 CLASS SPECIALIZATION: the first time a soldier reaches SpecRank (Corporal) it picks a
        // one-time fork that changes HOW its class plays.
        if (u.Rank >= Unit.SpecRank && u.Spec == Spec.None
            && !PendingSpecs.Any(o => o.Unit == u && !o.IsVerb)
            && SpecDef.OptionsFor(u.Cls).Length == 2)
        {
            var opts = SpecDef.OptionsFor(u.Cls);
            PendingSpecs.Add(new SpecOffer { Unit = u, A = opts[0], B = opts[1] });
            Report.Add($"{u.Name} can SPECIALIZE  (choose a fork)");
        }
        OweVerbs(u);
    }

    /// Squad-wide promotion sweep — LAST STAND's heartbeat entry (every 3rd cleared wave).
    /// Every living soldier's banked kills cash in mid-stand; VIPs never rank, the dead keep
    /// their record. The campaign debrief calls the per-unit overload inside its own loop.
    public void PromoteEligible()
    {
        foreach (var u in Squad)
            if (u.Alive && !u.IsVip) PromoteEligible(u);
    }

    /// P22 "NOTHING WITHOUT A SWITCH" — THE FORK PAYS' SECOND UNFLAGGED CHANGE, GIVEN ITS SWITCH.
    /// `SIGHTLINE_HEALFIRST=1` puts the SUPPLY/RECON full heal back BEFORE the fresh-wound gauge,
    /// which is the pre-milestone-5 ordering EXACTLY (Game.EnterBarracks used to run
    /// `foreach (var u in _run.Squad) u.Hp = u.MaxHp;` immediately before calling this method with
    /// no argument at all). Healing at the TOP of this loop is equivalent to healing the whole
    /// squad before it: the loop body mutates only `u`, `AdvanceBonds` and the backfill both run
    /// after it, and the list is `Squad.ToList()` taken before any recruit arrives.
    ///
    /// It is a SEPARATE dial from `SIGHTLINE_FORKPRICES`, deliberately. That wave shipped two
    /// gameplay changes and they are two levers: the prices move the ROUTING ECONOMY (and with it
    /// every node payout and the map fingerprints), while this one moves SQUAD ATTRITION on the
    /// 15.3% of played nodes that are SUPPLY. A future round may want to price either without the
    /// other. **To restore milestone 4 whole, set BOTH: `SIGHTLINE_FORKPRICES=0
    /// SIGHTLINE_HEALFIRST=1`.** Neither is a shipping configuration.
    ///
    /// NEITHER FLAG REPAIRS L6's BROKEN BRIDGE — L5's worlds were measured on a tree that no longer
    /// exists. What the pair buys is that a future round can isolate the WHOLE of that wave.
    public static bool SupplyHealFirst = false;

    /// A SUPPLY heal that gave nobody a point of HP pays another way: the first re-roll of the shop's slate behind it is free. The heal lands
    /// after the mission, and only a wound holds HP back by then, so on two of five won SUPPLY missions there was nothing to heal.
    /// SIGHTLINE_SUPPLYGIFT=0: a heal that is not needed is worth nothing.
    public static bool SupplyGift = true;
    /// This barracks' first re-roll is free. Set by the debrief, saved with the barracks, gone with the next mission.
    public bool FreeReroll;
    public const string GiftHead = "SUPPLY: ", GiftSays = GiftHead + "nobody needed the heal. The first re-roll is free";

    /// Apply promotions (from accumulated kills) and field-heal to the survivors,
    /// then backfill empty squad slots with fresh rookie recruits.
    /// Each rank-up queues a perk choice (PendingPerks) the player resolves in the
    /// barracks; if a soldier already owns every perk it falls back to a stat bump.
    /// Builds the barracks Report; mutates Squad in place.
    /// THE FORK PAYS: `fullHeal` is the SUPPLY/RECON card's "full squad heal" reward, and it is
    /// applied HERE rather than before the call. Game.EnterBarracks used to set `u.Hp = u.MaxHp`
    /// on every survivor BEFORE calling this, and the fresh-wound gauge below reads `u.Hp` -- so
    /// `sev` was 0 for every soldier on a cleared SUPPLY node and **no soldier who finished a
    /// SUPPLY mission on their feet could ever be wounded by it.** That was an undocumented second
    /// subsidy stacked on a node that already paid more intel for a lighter force. The wound is now
    /// gauged from the HP the mission actually left, and the heal lands after it (and after the
    /// trait grants, so IronWill's +max HP is in the patch-up -- the same ordering the field-heal
    /// below has always used). See Run.SupplyHealFirst above for the restore flag.
    /// `atOnce`: they fight again before anybody can be rested or treated, so a wound does not cap their HP this once.
    public void DebriefSurvivors(bool fullHeal = false, bool atOnce = false)
    {
        Report.Clear();
        // APEX W8: PRUNE stale offers rather than nuking the lists. An emergency-cadre draftee
        // (Game.TryReinforcements) can arrive with its promote-at-draft perk/spec offer queued
        // MID-MISSION; a blanket Clear() here would silently eat that earned pick. Offers whose
        // unit died or left the squad still drop (the old Clear()'s actual job — every offer
        // queued in a barracks is resolved in that same barracks, so this is normally a no-op).
        ForkTele.Debrief(); int given = 0; FreeReroll = false;
        PendingPerks.RemoveAll(o => o.Unit == null || !o.Unit.Alive || !Squad.Contains(o.Unit));
        PendingSpecs.RemoveAll(o => o.Unit == null || !o.Unit.Alive || !Squad.Contains(o.Unit));
        // Heat "LINGERING WOUNDS": wounds bite a mission longer and field medicine is halved.
        bool harsh = Heat.HarshAttrition(HeatLevel);
        foreach (var u in Squad.ToList())
        {
            // attrition: a wound from a previous mission recovers one step, then fresh
            // damage from THIS mission (gauged before the field-heal below) can add a new
            // one. Ending near-death wounds worse. -Aim/-Mobility apply while Wound > 0.
            // EXCEPTION: a benched soldier sat out the mission — they recover 2 steps and
            // get a full heal (no fresh-wound gauge, since they weren't in the field).
            // P22 — the PRE-MILESTONE-5 ORDERING, restored under SIGHTLINE_HEALFIRST=1: the card's
            // heal lands BEFORE the wound gauge, so a soldier who walked off a cleared SUPPLY node
            // on one point of HP is gauged at full and cannot be wounded by it. The shipped path
            // heals at the BOTTOM of this loop instead (see the block after the field medicine).
            if (fullHeal && SupplyHealFirst) u.Hp = u.MaxHp;
            int w0 = u.Wound;
            if (u.Benched)
            {
                // accelerated recovery: bench trades a mission's firepower for faster healing
                if (u.Wound > 0) u.Wound = Math.Max(0, u.Wound - Wounds.Rest);
                u.Hp = u.MaxHp;
                Report.Add(u.Wound > 0 && Wounds.HpCap > 0 ? $"{u.Name} benched -- recovering ({Wounds.InWords(u.Wound)})" : $"{u.Name} benched -- recovering (full heal)");
                u.Hp = Wounds.Top(u);
                if (w0 > 0 && u.Wound == 0) Report.Add($"{u.Name} fully recovered from wounds");
            }
            else
            {
                if (u.Wound > 0 && !Wounds.Stay) u.Wound--;
                int sev = u.Hp <= u.MaxHp / 4 ? 2 : (u.Hp <= u.MaxHp / 2 ? 1 : 0);
                if (sev > 0 && harsh) sev++;          // Heat: wounds linger an extra mission
                if (Wounds.DownStays && u.WasDownedThisMission) sev = Math.Max(sev, Wounds.Down - (u.Eased ? Wounds.Rest : 0));      // whoever stood them up
                if (sev > u.Wound) u.Wound = sev;
                if (u.Wound > w0) Report.Add($"{u.Name} {(Wounds.DownStays && u.WasDownedThisMission ? "went down and " : "")}is WOUNDED ({Wounds.InWords(u.Wound)})"); if (u.Wound > w0) StakesTele.Fresh();
                else if (w0 > 0 && u.Wound == 0) Report.Add($"{u.Name} recovered from wounds");
            }

            // FEATS -> earned traits (only survivors reach the barracks). Grant before
            // the field-heal so IronWill's +max HP is included in the patch-up.
            if (u.FeatMultiKill) GrantTrait(u, Trait.Killer);
            if (u.FeatClutch)    GrantTrait(u, Trait.ColdBlood);
            if (u.FeatVengeful)  GrantTrait(u, Trait.Vengeful);
            if (u.WasNearDeath)  GrantTrait(u, Trait.IronWill);

            // SCARS (W5): the COST side of survival — lasting trauma marks (mirror the trait grants).
            // A survived near-death deepens the soldier: it counts toward ShellShocked@2 / HardBitten@3
            // and (if the mission's faction is known + not yet held) brands a VENDETTA grudge. Walking
            // out of fire leaves a BURN-SCARRED mark. GrantScar is idempotent (no double-add / double-HP).
            if (u.WasNearDeath)
            {
                u.NearDeathCount++;
                if (LastMissionFaction != Faction.None && u.VendettaFaction == Faction.None)
                {
                    u.VendettaFaction = LastMissionFaction;
                    GrantScar(u, Scar.Vendetta);
                }
                if (u.NearDeathCount >= 2) GrantScar(u, Scar.ShellShocked);
                if (u.NearDeathCount >= 3) GrantScar(u, Scar.HardBitten);
            }
            if (u.FeatBurned) GrantScar(u, Scar.BurnScarred);

            u.FeatMultiKill = u.FeatClutch = u.FeatVengeful = u.WasNearDeath = u.FeatBurned = u.AllyDown = false;

            // promotions + the one-time SPECIALIZE fork (extracted to PromoteEligible so
            // LAST STAND's mid-stand FIELD PROMOTION heartbeat shares the exact same beat).
            PromoteEligible(u);

            // field medicine: partial heal between missions (halved under Heat harsh attrition).
            // Raised 0.4 -> 0.55: balance data showed the squad limping into the mid-campaign
            // already chipped, turning each mission into a degrading roll instead of a fresh one.
            // CONTRACT "HIGH STAKES": no free field-heal — survivors carry their damage forward (the
            // risk side of +50% Intel). The bench full-heal above still applies (a benched soldier
            // wasn't in the field). Inert as None. (A SUPPLY/RECON card full heal in EnterBarracks is
            // a separate, explicit reward and still fires.)
            if (Contract != Contract.HighStakes)
            {
                int before = u.Hp;
                int heal = (int)MathF.Ceiling(u.MaxHp * (harsh ? 0.25f : 0.55f));
                u.Hp = Math.Max(u.Hp, Math.Min(atOnce ? u.MaxHp : Wounds.Top(u), u.Hp + heal));
                if (u.Hp > before) Report.Add($"{u.Name} patched up  (+{u.Hp - before} HP)");
            }

            // THE FORK PAYS: the SUPPLY/RECON reward. Deliberately AFTER the wound gauge (so the
            // mission's damage still costs a wound) and after the trait grants (so IronWill's
            // raised MaxHp is filled). It fires under HIGH STAKES too -- that contract removes the
            // FREE field-heal, not a reward the player routed for. A benched soldier is already
            // full above; this is a no-op for them.
            ForkTele.Man(u, Math.Min(u.Hp, Wounds.Top(u)));
            if (fullHeal && !SupplyHealFirst && u.Hp < u.MaxHp)
            {
                int before = u.Hp;
                u.Hp = u.MaxHp;                 // the one heal the cap of a wound does not hold back
                given += u.Hp - before;
                Report.Add($"{u.Name} fully resupplied  (+{u.Hp - before} HP)");
            }
            if (!atOnce && (!fullHeal || SupplyHealFirst)) u.Hp = Math.Min(u.Hp, Wounds.Top(u));
        }

        ForkTele.HealIs(this, fullHeal);
        if (SupplyGift && fullHeal && !SupplyHealFirst && given == 0) { FreeReroll = true; Report.Add(GiftSays); }
        // bonds: every pair of survivors that shared this mission grows closer
        AdvanceBonds(); var had = new HashSet<Unit>(Squad);

        // ATTRITION backfill (see RecruitsPerBarracks / AttritionFloor). Recruits TRICKLE in
        // rather than instantly refilling to RosterMax, so a wipe genuinely shrinks your strength
        // for a mission or two. A hard floor still guarantees a deployable squad (no death-spiral).
        // Heat "RELENTLESS" (rung 7) turns OFF all reinforcements — casualties permanently shrink
        // the roster for the run. CONTRACT "IRON VETERANS" does the same (no backfill at all): a wipe
        // genuinely shrinks the squad, the survivors are stronger (faster ranks above). Inert as None.
        int bestXp = BestXp(Mission);
        if (Contract == Contract.IronVeterans && ContractDef.IronRecruits > 0 && !Heat.NoReinforcements(HeatLevel) && Squad.Count < RosterMax && Squad.Count > 0
            && Squad.Count + Fallen.Count < ContractDef.Founders + ContractDef.IronRecruits)
        {
            var rec = Sightline.Mission.MakeRecruit(TakenCallsigns(), Mission);
            CatchUp(rec, bestXp); Squad.Add(rec);
            Report.Add($"{rec.Name} joins the roster  ({Joined(rec)})");
            PromoteEligible(rec);
        }
        bool noBackfill = Heat.NoReinforcements(HeatLevel) || Contract == Contract.IronVeterans;
        if (noBackfill)
        {
            string why = Contract == Contract.IronVeterans ? "CONTRACT" : "HEAT";
            // SHATTERED COMMAND: no-reinforcements SHRINKS the roster, it must never ZERO it. A
            // lone-VIP Escort/Rescue win can clear a mission with every soldier dead, and an empty
            // squad has nothing to deploy next mission (Mission.Build flood-fills from players[0]).
            // The anti-death-spiral floor is unconditional at Count == 0 ONLY — a surviving
            // under-floor roster stays permanently short (CONTRACTTEST pins that it is NOT topped up).
            if (Squad.Count == 0)
            {
                Report.Add($"SHATTERED COMMAND -- emergency conscripts fill the ranks ({why} still bars reinforcements)");
                while (Squad.Count < AttritionFloor)
                {
                    // APEX W8: depth-scaled ((Mission-1)/2 seeded kills) + promoted AT THE DRAFT, so
                    // the conscript ranks (and its perk offer lands) in THIS barracks visit — the
                    // deepest failure path must not hand a late squad a 0-kill ROOKIE wall.
                    var rec = Sightline.Mission.MakeRecruit(TakenCallsigns(), Mission);
                    CatchUp(rec, bestXp); Squad.Add(rec);
                    Report.Add($"{rec.Name} conscripted  ({Joined(rec)})");
                    PromoteEligible(rec);
                }
            }
            else if (Squad.Count < NextDeployCap)
                Report.Add($"No reinforcements ({why}) -- deploying {Squad.Count} strong");
        }
        else
        {
            // 1) emergency floor: if a bad mission dropped the roster below AttritionFloor, top it
            //    straight back up to the floor (anti-death-spiral — you always have a squad to field).
            //    APEX W8 — DEPTH-SCALED (both backfill sites): the recruit arrives with (Mission-1)/2
            //    seeded kills and is promoted AT THE DRAFT, so it ranks — with its perk offer — in
            //    THIS barracks visit (~m3-4 a SQUADDIE, m7+ a CORPORAL with the spec fork; that
            //    ceiling is intended). This fixes the flagged failure path only: a casualty-free run
            //    never drafts, so the policy gap narrows from the sloppy side.
            while (Squad.Count < AttritionFloor)
            {
                var rec = Sightline.Mission.MakeRecruit(TakenCallsigns(), Mission);
                CatchUp(rec, bestXp); Squad.Add(rec);
                Report.Add($"{rec.Name} drafted to fill the ranks  ({Joined(rec)})");
                PromoteEligible(rec);
            }
            // 2) normal trickle: above the floor, at most RecruitsPerBarracks rookie joins per
            //    barracks, so the roster rebuilds gradually toward RosterMax (losses still bite).
            int added = 0;
            while (Squad.Count < RosterMax && added < RecruitsPerBarracks && !(Heat.FewRecruits(HeatLevel) && Mission % 2 == 1))
            {
                var rec = Sightline.Mission.MakeRecruit(TakenCallsigns(), Mission);
                CatchUp(rec, bestXp); Squad.Add(rec);
                Report.Add($"{rec.Name} joins the roster  ({Joined(rec)})");
                PromoteEligible(rec);
                added++;
            }
            if (Squad.Count < RosterMax)
                Report.Add($"Roster understrength: {Squad.Count}/{RosterMax} (recruits trickle in)");
        }

        // pick the default deployment for next mission (best healthy DeployCap; bench the rest), and say whom it moved
        var went = Squad.Where(u => !u.Benched).ToList();
        AutoDeploy();
        foreach (var u in Squad)
            if (u.Benched && went.Contains(u) && had.Contains(u)) Report.Add($"{u.Name} rests next mission{(u.Wound > 0 ? " (wounded)" : "")} -- swap in the barracks");
            else if (!u.Benched && !went.Contains(u)) Report.Add($"{u.Name} takes a place in the squad");

        if (Report.Count == 0) Report.Add("No changes this mission.");
    }

    /// APEX W5: the callsigns a fresh recruit must re-roll away from — the live roster, the run's
    /// FALLEN (a recruit named like a dead bonded soldier would inherit the survivor's BOND aura
    /// and double up the memorial record), and the persistent veteran reserve (a rookie sharing a
    /// legend's name overwrites that legend at EnshrineVeterans). Rebuilt per recruit (all tiny).
    /// Public: the Events recruit outcome joins the same squad and needs the same guard.
    public HashSet<string> TakenCallsigns()
    {
        var names = new HashSet<string>();
        foreach (var u in Squad) names.Add(u.Name);
        foreach (var n in Fallen) names.Add(n);
        foreach (var n in ReserveNames) names.Add(n);
        return names;
    }

    /// Grant an earned trait, assign a nickname on the soldier's first feat, apply
    /// any immediate stat effect (IronWill), and log it to the barracks report.
    void GrantTrait(Unit u, Trait t)
    {
        if (u.HasTrait(t)) return;
        u.Traits.Add(t);
        if (t == Trait.IronWill) { u.MaxHp += Unit.IronWillHp; u.Hp += Unit.IronWillHp; }
        AssignNickname(u);   // no-op if already nicknamed
        Report.Add($"{u.Name} earned {TraitDef.Name(t)}  ({TraitDef.Feat(t)})");
    }

    /// Grant a SCAR (the cost mirror of GrantTrait): add it if absent, apply any one-time on-grant
    /// stat (BurnScarred toughens with scar tissue, +max HP, like IronWill), and log it to the
    /// barracks report. IDEMPOTENT — a soldier that already bears the scar is untouched (no double
    /// add, no double HP), so re-grants across missions are safe.
    void GrantScar(Unit u, Scar s)
    {
        if (u.HasScar(s)) return;
        u.Scars.Add(s);
        if (s == Scar.BurnScarred) { u.MaxHp += Unit.BurnScarHp; u.Hp += Unit.BurnScarHp; }
        AssignNickname(u);   // a scar can also earn a callsign (no-op if already nicknamed)
        Report.Add($"{u.Name} bears a scar: {ScarDef.Name(s)}  ({ScarDef.Desc(s)})");
    }

    /// Give an un-nicknamed soldier a callsign not already used in the squad.
    void AssignNickname(Unit u)
    {
        if (!string.IsNullOrEmpty(u.Nickname)) return;
        var used = new HashSet<string>();
        foreach (var s in Squad) if (!string.IsNullOrEmpty(s.Nickname)) used.Add(s.Nickname);
        var avail = new List<string>();
        foreach (var n in Nicknames.Pool) if (!used.Contains(n)) avail.Add(n);
        if (avail.Count == 0) return;
        u.Nickname = avail[Util.RandInt(0, avail.Count - 1)];
        Report.Add($"{u.Name} is now known as \"{u.Nickname}\"");
    }

    /// Increment co-survival for each pair of surviving soldiers; forge a bond when a
    /// pair has fought through BondThreshold missions together. (Called pre-backfill,
    /// so only true mission survivors tally.)
    public static bool BenchBonds;      // SIGHTLINE_BENCHBONDS=1: whoever sat the mission out grows closer too
    void AdvanceBonds()
    {
        var alive = Squad.FindAll(u => u.Alive && !u.IsVip && (BenchBonds || !u.Benched));
        for (int i = 0; i < alive.Count; i++)
            for (int j = i + 1; j < alive.Count; j++)
            {
                var a = alive[i]; var b = alive[j];
                string key = BondKey(a.Name, b.Name);
                int c = (BondTally.TryGetValue(key, out var v) ? v : 0) + 1;
                BondTally[key] = c;
                if (c >= BondThreshold && !a.Bonds.Contains(b.Name))
                {
                    a.Bonds.Add(b.Name); b.Bonds.Add(a.Name);
                    Report.Add($"{a.Name} & {b.Name} forged a BOND  (+{Unit.BondAim} aim when adjacent)");
                }
            }
    }

    public static string BondKey(string a, string b) =>
        string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;

    // Class-flavoured perk build-trees: each class has a thematic perk LINE so a soldier grows
    // into its archetype over a run (sharpshooter -> precision/crit, gunner -> tanky/overwatch,
    // ranger -> mobile/flanker, assault -> close-range bruiser, corpsman -> durable support).
    // Every perk appears in >=1 line; many appear in several (build flavour overlaps, not silos).
    // Used only to BIAS the offer (see MakePerkOffer) -- it never restricts what can be granted.
    // FUL-10: the HORIZON-W6 trio (Vantage/Breaker/Siegebreaker) was in NO line for three programs —
    // rollable only from the random slot B, never the class-biased slot A. Homes per identity:
    // Vantage -> SHARPSHOOTER (the perch class) + GUNNER (BIPOD/planted overlap); Breaker -> ASSAULT
    // (closes to punish the pin — the gunner's own turn ends on the pin, the follow-up owns the
    // payoff) + SHARPSHOOTER; Siegebreaker -> RANGER (the flanker digs campers out) + ASSAULT.
    internal static Perk[] ClassLine(string cls) => (cls ?? "").ToUpperInvariant() switch
    {
        // Precision marksmen: long-range aim + crit + a defensive overwatch lean + double-tap.
        "SHARPSHOOTER" => new[] { Perk.Marksman, Perk.LockOn, Perk.Executioner,
                                  Perk.Guardian, Perk.Reflexes, Perk.Gunslinger,
                                  Perk.Vantage, Perk.Breaker, UpIds.Relay, UpIds.Vanish },
        // Close-range bruisers: alpha-strike finisher + mobility to close + shoot-then-slip.
        "ASSAULT"      => new[] { Perk.CloseQuarters, Perk.GiantSlayer, Perk.Sprinter,
                                  Perk.Bandolier, Perk.Adrenal, Perk.Skirmisher,
                                  Perk.Breaker, Perk.Siegebreaker, UpIds.Pyre },
        // Heavy weapons: durability + reaction-fire control to anchor the line + double-tap.
        "GUNNER"       => new[] { Perk.Tank, Perk.Bulwark, Perk.Hardened, Perk.Reflexes,
                                  Perk.Guardian, Perk.LockOn, Perk.CoolHeaded, Perk.Gunslinger,
                                  Perk.Vantage, UpIds.LeadStorm, UpIds.Brace },
        // Skirmishers: speed + first-contact alpha + closing aim + shoot-then-slip.
        "RANGER"       => new[] { Perk.Sprinter, Perk.GiantSlayer, Perk.CloseQuarters,
                                  Perk.LockOn, Perk.Adrenal, Perk.Skirmisher,
                                  Perk.Siegebreaker, UpIds.Vanish, UpIds.Pyre },
        // Field medics: stay alive + keep the kit topped up to support the squad.
        "CORPSMAN"     => new[] { Perk.Hardened, Perk.Tank, Perk.CoolHeaded, Perk.Bandolier,
                                  Perk.Adrenal, UpIds.Relay },
        _              => System.Array.Empty<Perk>(),
    };

    /// FUL-10 guard for the table's own doc rule ("every perk appears in >=1 line") — the perks in
    /// NO class line, i.e. unreachable from the class-biased slot A. CONTRACTTEST asserts empty.
    public static List<Perk> PerksInNoClassLine()
    {
        var covered = new HashSet<Perk>();
        foreach (var cls in new[] { "SHARPSHOOTER", "ASSAULT", "GUNNER", "RANGER", "CORPSMAN" })
            foreach (var p in ClassLine(cls)) covered.Add(p);
        var missing = new List<Perk>();
        foreach (var p in PerkDef.All) if (!covered.Contains(p)) missing.Add(p);
        return missing;
    }

    /// Offer two distinct perks the soldier doesn't already own (null if <2 left). The pick-1-of-2
    /// is BIASED toward the soldier's class line so it develops a coherent archetype over a run:
    /// option A is a random unowned perk from the class line (if any remain), option B is a random
    /// unowned perk from the WHOLE pool (so there's always an off-archetype option -- a real choice).
    /// Falls back to the flat any-2 PickPerkPair when the class line is exhausted (or class unknown).
    internal static PerkOffer MakePerkOffer(Unit u)
    {
        var avail = new List<Perk>();
        foreach (var p in PerkDef.All) if (!u.Perks.Contains(p) && Upgrades.Offered(UpIds.Of(p))) avail.Add(p);
        if (avail.Count < 2) return null;

        // A = a still-available perk from this soldier's class line (the on-archetype option).
        var line = new List<Perk>();
        foreach (var p in ClassLine(u.Cls)) if (!u.Perks.Contains(p) && Upgrades.Offered(UpIds.Of(p))) line.Add(p);
        if (line.Count == 0)
        {
            // class line exhausted / unknown -> keep the original flat, lightly-curated behaviour.
            PickPerkPair(avail, out Perk fa, out Perk fb);
            var flat = new PerkOffer { Unit = u, A = fa, B = fb };
            AddThirdOption(flat, u);   // P18 COMBAT TRIALS (no-op at the default width)
            return Alive(flat);
        }
        Perk a = line[Util.RandInt(0, line.Count - 1)];

        // B = a random unowned perk from the whole pool, distinct from A (the off-archetype option,
        // so the choice stays real). Nudge away from a dull two-pure-stat-bump pair when we can.
        var other = avail.FindAll(p => p != a);
        var spicy = other.FindAll(p => !(IsStatBump(a) && IsStatBump(p)));
        var bPool = spicy.Count > 0 ? spicy : other;   // other is non-empty (avail.Count >= 2)
        Perk b = bPool[Util.RandInt(0, bPool.Count - 1)];

        var off = new PerkOffer { Unit = u, A = a, B = b };
        AddThirdOption(off, u);   // P18 COMBAT TRIALS (no-op at the default width)
        return Alive(off);
    }

    // ---- APEX W4 (c): synthetic-veteran flywheel probe (SIGHTLINE_VETSIM) ----
    /// Promote the first `n` founding soldiers to deterministic SYNTHETIC veterans: Rank 3
    /// (SERGEANT, with the matching minimum kill count so the promotion ladder stays coherent),
    /// the first TWO still-unowned perks of their class line, and +1 armor. Lives inside Run
    /// because ClassLine is private. In-memory only — the caller (Game.StartMission) gates it
    /// behind NoPersist + the env hook, so it can never touch a real save/meta, and the
    /// screenshot harness (which never sets SIGHTLINE_VETSIM) stays byte-identical.
    ///
    /// NOTE: this prices a NOMINAL Rank-3 veteran, not the exact recall payload — a real recall
    /// (SaveGame.LoadVeterans) restores the soldier's full DTO (perks/kills/rank/armor/weapon
    /// mod) and can be stronger or weaker than this stand-in. Calibrate against the enshrine
    /// sort key before treating a VETSIM delta as the recall floor to the point.
    public int ApplyVetSim(int n)
    {
        int made = 0;
        foreach (var u in Squad)
        {
            if (made >= n) break;
            if (u.IsVip) continue;
            u.Rank = Math.Max(u.Rank, 3);
            Xp.Bank(u, 3);
            int granted = 0;
            foreach (var p in ClassLine(u.Cls))   // deterministic: the line's first two perks
            {
                if (granted >= 2) break;
                if (!u.Perks.Contains(p)) { ApplyPerk(u, p); granted++; }
            }
            u.Armor += 1;
            made++;
        }
        return made;
    }

    /// Grant a chosen perk, applying any immediate stat effect.
    public static void ApplyPerk(Unit u, Perk p)
    {
        if (u.Perks.Contains(p)) return;
        u.Perks.Add(p);
        int hp = Upgrades.Flat(UpIds.Of(p), Stat.MaxHp);
        u.MaxHp += hp; u.Hp += hp;
        u.Mobility += Upgrades.Flat(UpIds.Of(p), Stat.Mobility);
    }

    /// A soldier who ranks up twice in one visit holds two offers dealt from the same hand. Once `taken`
    /// is learned it is worth nothing in the second one, so that card is dealt again: by Mix(), never by
    /// Util.Rng, and the same card on every visit.
    public void RefreshOffers(Unit u, Perk taken)
    {
        foreach (var o in PendingPerks)
        {
            if (o.Unit != u) continue;
            bool a = o.A == taken, b = o.B == taken, c = o.HasC && o.C == taken;
            if (!a && !b && !c) continue;
            bool Free(Perk p) => !Dead(u, p) && !u.Perks.Contains(p) && Upgrades.Offered(UpIds.Of(p)) && p != o.A && p != o.B && !(o.HasC && p == o.C);
            var pool = ClassLine(u.Cls).Where(Free).ToList();
            if (pool.Count == 0) pool = PerkDef.All.Where(Free).ToList();
            if (pool.Count == 0) continue;
            var fresh = pool[Mix(StrHash(u.Name), (int)taken * 131 + u.Perks.Count) % pool.Count];
            if (a) o.A = fresh; else if (b) o.B = fresh; else o.C = fresh;
        }
    }

    // fallback when a maxed-out soldier ranks up with no perks left to offer
    static string ApplyStatBoost(Unit u, int rank)
    {
        switch (rank % 3)
        {
            case 0: u.Aim += 5; return "+5 Aim";
            case 1: u.MaxHp += 1; u.Hp += 1; return "+1 HP";
            default: u.Mobility += 1; return "+1 Mobility";
        }
    }

    static string Joined(Unit rec) => $"{rec.Cls}, {rec.Xp} XP";

    /// The best XP on the roster; with nobody left to measure by, what the cleared missions alone paid.
    public int BestXp(int cleared)
    {
        int best = 0;
        foreach (var u in Squad) if (!u.IsVip && u.Xp > best) best = u.Xp;
        return best > 0 ? best : Xp.Mission * Math.Max(0, cleared);
    }

    /// RECRUIT CATCH-UP: a replacement joins with half the XP of the squad's best soldier and picks its
    /// backlog in this same barracks. Late losses hurt for a mission, not for the rest of the run.
    /// `best` is read BEFORE the first of several recruits joins.
    public static void CatchUp(Unit rec, int best)
    {
        rec.Xp = Math.Max(rec.Xp, best / 2);
    }

    /// A short ASCII intel hint for a mission node — shown on the campaign map so the
    /// player can make an informed pick. Derived purely from Kind + Mission column (i.e.
    /// the real spawn gating in Mission.SpawnEnemies), so it's always deterministic and
    /// roughly accurate. Kept <= ~22 chars so it fits beneath a node label.
    /// Display name of an enemy faction (Wave 4), used by the campaign-map hint + the mission banner.
    public static string FactionName(Faction f) => f switch
    {
        Faction.Syndicate => "SYNDICATE",
        Faction.Legion    => "LEGION",
        Faction.Wardens   => "WARDENS",
        _ => "",
    };

    /// The one-line roster clause for a faction — the campaign fork's hover hint, and (THE MODES GET
    /// THE BESTIARY) the skirmish/daily banner sub-line and the skirmish card's dial caption, so the
    /// same sentence names the force wherever it is named. None is the mixed cascade, which is a
    /// real thing to field (every archetype in the book) and is named as one, not left blank.
    public static string FactionRosterLine(Faction f) => f switch
    {
        // APEX W5: name the setup-verb signatures now that the faction rosters field them
        // (Legion += striker/lancer/hound, Syndicate/Wardens += screener).
        Faction.Syndicate => "SYNDICATE: drones, shields + screeners",
        Faction.Legion    => "LEGION: rushers, lancers + hounds",
        Faction.Wardens   => "WARDENS: snipers, screeners + artillery",
        _                 => "MIXED FORCE: no colours, every archetype",
    };

    static string Side(Faction f) => f == Faction.None ? "" : $"  -  {FactionName(f)}";
    public static string EnemyHint(MissionNode node)
    {
        // SIGNAL W5: the Boss node is faction-stamped now (the FINALE KIT), and the KIT is the hint —
        // checked BEFORE the generic faction branch so the finale telegraphs its named boss, not a
        // generic roster line. (GenerateMap only ever places ONE Boss node, at the final column.)
        if (node.Kind == NodeKind.Boss)
            return node.Faction switch
            {
                Faction.Legion    => "BOSS: SIEGELORD" + Side(node.Faction),   // siege-lord: strikes force relocation
                Faction.Syndicate => "BOSS: SPYMASTER" + Side(node.Faction),   // shield-arc: flank it behind its screen
                _                 => "BOSS: WARLORD" + Side(node.Faction),     // the enrage brick (+ the None fallback)
            };
        // Faction nodes read by their faction + signature units (the roster is faction-gated), so the
        // branch pick telegraphs the encounter's personality (counter-build before you commit).
        if (node.Faction != Faction.None)
            return FactionRosterLine(node.Faction);
        int m = Pace(node.Mission);   // C1: the forecast reads the paced depth the force is built from
        switch (node.Kind)
        {
            case NodeKind.Event:
                return "UNKNOWN SIGNAL";   // a "?" beat: a situation + choices, not a fight
            // (NodeKind.Boss is handled by the kit branch above — a Boss node never reaches here.
            //  The m3/m5 mid-bosses appear on Combat/Elite nodes, not Boss-kind — see Mission.midBoss.)
            case NodeKind.Supply:
                // Supply only thins the force (fewer enemies / lower stats); the archetype
                // pool is unchanged, so don't overclaim composition (review Sprint 5 F1).
                return "LIGHT FORCE";
            case NodeKind.Elite:
                // Same tier as Combat but heavier (+2 enemy delta)
                if (m <= 2) return "BRUISER + HUNTER";
                if (m <= 4) return "MORTAR + SHIELD";
                return "BERSERKER + MEDIC";
            default: // Combat / Start — normal force for this mission tier
                if (m == 1)    return "GRUNTS + SCOUTS";
                if (m == 2)    return "HOUND PACK + HUNTER";
                if (m == 3)    return "LANCER LINE + MORTAR";
                if (m == 4)    return "BERSERKER + ARTILLERY";
                if (m == 5)    return "SHIELD + MEDIC";
                return                 "ELITE FORCE";
        }
    }

    static Unit TestSoldier(string name) => new Unit
    {
        Name = name, Cls = "ASSAULT", Team = Team.Player,
        Hp = 8, MaxHp = 8, Aim = 65, Mobility = 7, Weapon = Weapon.Make(WeaponKind.Rifle),
    };

    /// Headless self-test (SIGHTLINE_TRAITTEST): feats resolve into traits + a
    /// nickname at the barracks, the traits read correctly in combat, and bonds form
    /// after enough shared missions. Returns a one-line report. No window required.
    public static string TraitSelfTest()
    {
        var fails = new List<string>();

        // (1) FEATS -> traits + nickname at debrief (survivors only reach the barracks)
        var r = new Run();
        var v = TestSoldier("ALPHA");
        int hp0 = v.MaxHp;
        v.FeatMultiKill = true; v.FeatClutch = true; v.WasNearDeath = true;
        r.Squad = new List<Unit> { v };
        r.DebriefSurvivors();
        if (!v.HasTrait(Trait.Killer)) fails.Add("killerTrait");
        if (!v.HasTrait(Trait.ColdBlood)) fails.Add("coldTrait");
        if (!v.HasTrait(Trait.IronWill)) fails.Add("ironTrait");
        if (v.MaxHp != hp0 + Unit.IronWillHp) fails.Add("ironHp");
        if (string.IsNullOrEmpty(v.Nickname)) fails.Add("nickname");
        if (v.FeatMultiKill || v.FeatClutch || v.WasNearDeath) fails.Add("featsNotCleared");

        // (2) trait effects in ComputeOdds (open ground, no cover)
        var grid = new Grid();
        Unit Atk() => new Unit { Aim = 65, Weapon = Weapon.Make(WeaponKind.Rifle), Team = Team.Player, X = 5, Y = 5, Hp = 8, MaxHp = 8 };
        Unit Def() => new Unit { Aim = 60, Weapon = Weapon.Make(WeaponKind.Rifle), Team = Team.Enemy, X = 9, Y = 5, Hp = 8, MaxHp = 8 };

        var a1 = Atk(); var d1 = Def(); d1.Hp = 3;                 // wounded target
        int baseHit = Combat.ComputeOdds(grid, a1, d1).HitChance;
        a1.Traits.Add(Trait.Killer);
        if (Combat.ComputeOdds(grid, a1, d1).HitChance - baseHit != Unit.KillerAim) fails.Add("killerAim");

        var a2 = Atk(); a2.Hp = 3; var d2 = Def();                // self bloodied
        int baseCrit = Combat.ComputeOdds(grid, a2, d2).CritChance;
        a2.Traits.Add(Trait.ColdBlood);
        if (Combat.ComputeOdds(grid, a2, d2).CritChance - baseCrit != Unit.ColdBloodCrit) fails.Add("coldCrit");

        var a3 = Atk(); a3.Traits.Add(Trait.Vengeful); var d3 = Def();
        int noVeng = Combat.ComputeOdds(grid, a3, d3).HitChance;
        a3.AllyDown = true;
        if (Combat.ComputeOdds(grid, a3, d3).HitChance - noVeng != Unit.VengefulAim) fails.Add("vengefulAim");

        var a4 = Atk(); var d4 = Def();
        int noBond = Combat.ComputeOdds(grid, a4, d4).HitChance;
        a4.BondAura = true;
        if (Combat.ComputeOdds(grid, a4, d4).HitChance - noBond != Unit.BondAim) fails.Add("bondAim");

        // (3) bonds form after BondThreshold shared missions
        var r2 = new Run();
        var pa = TestSoldier("PAXTON"); var pb = TestSoldier("QUINN");
        for (int m = 0; m < BondThreshold; m++)
        {
            r2.Squad = new List<Unit> { pa, pb };                 // only the two truly survive
            pa.Hp = pa.MaxHp; pb.Hp = pb.MaxHp;
            r2.DebriefSurvivors();
            if (m < BondThreshold - 1 && (pa.Bonds.Count > 0 || pb.Bonds.Count > 0)) fails.Add("bondEarly");
        }
        if (!pa.Bonds.Contains("QUINN") || !pb.Bonds.Contains("PAXTON")) fails.Add("bondForm");

        return fails.Count == 0
            ? "TRAITTEST: PASS (feats->traits+nickname, combat reads, bonds form)"
            : "TRAITTEST: FAIL (" + string.Join(",", fails) + ")";
    }
}
