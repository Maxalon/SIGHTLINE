using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// ============================================================================
//  BETWEEN-MISSION FIELD EVENTS ("?" nodes) — W4
//  Roguelike event beats on the branching campaign map. An Event node presents a
//  short situation + 2-3 choices; each choice's outcome mutates ALREADY-PERSISTED
//  Run/Unit state (Intel, Hp/Wound/Armor/BonusGrenades, WeaponMods, PendingPerks,
//  Squad, Traits, HeatLevel, ActiveBoons), so reload-after-event is correct with NO
//  new persisted field (the map regenerates from MapSeed; outcomes bake into Run state).
//
//  Pure data + a deterministic selector + an apply dispatcher — NO Raylib, NO mission
//  state, NO anims. Headlessly testable (EventCatalog.SelfTest).
// ============================================================================

public enum EventOutcomeKind
{
    Intel,            // delta Intel (Amount, may be negative)
    HealSoldier,      // heal most-wounded survivor by Amount (Amount<0 = full heal + wound cure)
    WoundSoldier,     // add a Wound (Amount missions) to a soldier
    GambleIntel,      // pay Cost intel; ChancePct to gain Amount, else lose Cost (seeded roll)
    GrantWeaponMod,   // install WeaponMod (Mod) on the soldier lacking it
    GrantBonusPerk,   // queue a pick-1-of-2 (Run.TryQueueBonusPerk)
    GrantGrenades,    // +Amount BonusGrenades on a soldier (cap +2)
    GrantArmor,       // +Amount Armor on a soldier (or squad-wide if SquadWide)
    Recruit,          // add a free recruit; if Veteran, pre-rank + a perk
    GrantTrait,       // add Trait (Tr) to a soldier
    AddHeat,          // +Amount HeatLevel (a curse/gamble cost), clamped
    GrantBoon,        // add a random un-owned Boon
    Nothing,          // decline / walk away (flavour only)
    // ---- FUL-10 FORKS (append at the END by house style; the kind is never persisted) ----
    GrantScar,        // add Scar Sc to the greenest soldier (ChancePct>0 = seeded risk); Vendetta brands the upcoming faction
    CureScar,         // remove the most-scarred soldier's NEWEST scar (BurnScarred's +MaxHp reverts)
    Salvage,          // +Amount META salvage, pended in Run.PendingSalvageReward and paid at run end
    GrantPrep,        // stage counter-prep vs the telegraphed upcoming faction (None -> report line only)
    RankKills,        // +Amount x Xp.PerOldKill XP on the greenest soldier
    ReleaseSoldier,   // remove the highest-rank soldier (a roster SLOT traded to the economy)
}

public struct EventOutcome
{
    public EventOutcomeKind Kind;
    public int Amount;        // delta / heal amount / chance payout
    public int Cost;          // intel paid up-front (GambleIntel) or cost for a costed reward
    public int ChancePct;     // 0..100 success chance (GambleIntel / FUL-10 seeded arms)
    public WeaponMod Mod;
    public Trait Tr;
    public bool SquadWide;
    public bool Veteran;
    public Scar Sc;           // FUL-10: scar granted by GrantScar (the Tr slot pattern)
    public bool OnFail;       // FUL-10: fire this outcome when the node's seeded roll FAILS (pairs
                              // with a ChancePct partner so exactly one of the two fires)
}

public struct EventChoice
{
    public string Label;       // button label, e.g. "Crack the cache"
    public string Preview;     // outcome preview sub-line
    public EventOutcome Outcome;
    public EventOutcome Outcome2;   // optional SECOND mutation applied with Outcome (trade-offs)
    public bool HasSecond;
    public EventOutcome Outcome3;   // FUL-10: optional THIRD mutation (triple-resource arms)
    public bool HasThird;
}

public class GameEvent
{
    public string Id;          // stable key, e.g. "cache"
    public string Title;       // "ABANDONED CACHE"
    public string Flavor;      // 1-2 sentences of situation
    public EventChoice[] Choices;   // 2-3
}

public static class EventCatalog
{
    // ── THE HEAT PIN (wave "THE HEAT PIN AND L5") ─────────────────────────────────────────
    // Three arms below (relic:0 "Claim it", informant:1 "Turn them in", reservecall:1 "Keep the
    // roster") carry an AddHeat outcome, so a measured "heat-N rung" was never a fixed rung: every
    // rung below 8 was contaminated UPWARD while heat 8 is clamped and cannot leak, which means the
    // instrument systematically compressed the top of the ladder it was used to diagnose (ROADMAP,
    // CONTOUR C1 review). Measured on the L4 archive: 12-17 heat-raising picks per 160-campaign
    // rung, 3.6-5.6% of missions played at a heat other than the pin. And it is the BOT'S
    // PREFERENCE, not exploration — Game.EventOutcomeValue prices AddHeat at -4 against 0.3/intel,
    // so "Turn them in" (+20 intel) is the VALUE-BEST arm of FACTION INFORMANT.
    // When HeatPinned is set (the balance batch sets it unless SIGHTLINE_HEATPIN=0) the AddHeat
    // outcome is a NO-OP that reports HeatPinnedLine. It draws nothing from Util.Rng either way, so a
    // campaign that never picks a heat-raising arm is byte-identical with the pin on or off
    // (docs/measurements/l5/). Harness-only: nothing in real play sets it, and EVENTTEST leaves it off.
    public static bool HeatPinned = false;
    public const string HeatPinnedLine = "Heat pinned (harness)";

    /// Every catalog arm that carries an AddHeat outcome, as the "id:arm" codes Stats.RecordEvent
    /// logs — the set Stats uses to count heat-raising picks per campaign, and the set HEATPINTEST
    /// pins at exactly three so a fourth leak cannot arrive unnoticed.
    public static List<string> HeatRaisingArms()
    {
        var arms = new List<string>();
        foreach (var ev in All)
            for (int i = 0; i < ev.Choices.Length; i++)
                if (RaisesHeat(ev.Choices[i])) arms.Add($"{ev.Id}:{i}");
        return arms;
    }
    public static bool RaisesHeat(EventChoice ch)
        => ch.Outcome.Kind == EventOutcomeKind.AddHeat
           || (ch.HasSecond && ch.Outcome2.Kind == EventOutcomeKind.AddHeat)
           || (ch.HasThird && ch.Outcome3.Kind == EventOutcomeKind.AddHeat);

    // ---- builders ----
    static EventOutcome O(EventOutcomeKind k, int amount = 0, int cost = 0, int chance = 0,
                          WeaponMod mod = WeaponMod.Scope, Trait tr = Trait.Killer,
                          bool squadWide = false, bool veteran = false,
                          Scar sc = Scar.ShellShocked, bool onFail = false)
        => new EventOutcome { Kind = k, Amount = amount, Cost = cost, ChancePct = chance, Mod = mod, Tr = tr, SquadWide = squadWide, Veteran = veteran, Sc = sc, OnFail = onFail };

    static EventChoice C(string label, string preview, EventOutcome outcome)
        => new EventChoice { Label = label, Preview = preview, Outcome = outcome, HasSecond = false };

    static EventChoice C2(string label, string preview, EventOutcome outcome, EventOutcome second)
        => new EventChoice { Label = label, Preview = preview, Outcome = outcome, Outcome2 = second, HasSecond = true };

    // FUL-10: a triple-mutation arm (e.g. release a soldier + a salvage claim + intel).
    static EventChoice C3(string label, string preview, EventOutcome outcome, EventOutcome second, EventOutcome third)
        => new EventChoice { Label = label, Preview = preview, Outcome = outcome, Outcome2 = second, HasSecond = true, Outcome3 = third, HasThird = true };

    public static readonly GameEvent[] All =
    {
        new GameEvent
        {
            Id = "cache", Title = "ABANDONED CACHE",
            Flavor = "A sealed supply crate sits half-buried in the rubble. The lock is old and nobody is watching it. There is time to take one thing.",
            Choices = new[]
            {
                C("Crack it open", "Install a SCOPE on a soldier (free)", O(EventOutcomeKind.GrantWeaponMod, mod: WeaponMod.Scope)),
                C("Strip it for intel", "+25 intel", O(EventOutcomeKind.Intel, 25)),
                C("Leave it", "Walk away - nothing", O(EventOutcomeKind.Nothing)),
            },
        },
        new GameEvent
        {
            Id = "medic", Title = "WOUNDED MEDIC",
            Flavor = "A stranded field medic begs for evac. In exchange, they offer to patch up your worst-hurt soldier - or you could simply take their supplies.",
            Choices = new[]
            {
                C("Let them treat the squad", "Fully heal + cure your most-wounded soldier", O(EventOutcomeKind.HealSoldier, -1)),
                C("Take their supplies", "+20 intel (no heal)", O(EventOutcomeKind.Intel, 20)),
            },
        },
        new GameEvent
        {
            Id = "defector", Title = "DEFECTOR",
            Flavor = "An enemy operative wants out. They would fight for you, or pay to be let through.",
            Choices = new[]
            {
                C("Recruit them", "Free VETERAN soldier (Rank 2 + a perk)", O(EventOutcomeKind.Recruit, veteran: true)),
                C("Demand intel for passage", "+15 intel", O(EventOutcomeKind.Intel, 15)),
                C("Turn them away", "Walk away - nothing", O(EventOutcomeKind.Nothing)),
            },
        },
        new GameEvent
        {
            Id = "blackmarket", Title = "BLACK MARKET",
            Flavor = "A fixer offers gear off the books, cheap - if your wallet can stomach it.",
            Choices = new[]
            {
                C2("Buy the mod (12 intel)", "-12 intel, install HOLLOW POINT", O(EventOutcomeKind.Intel, -12), O(EventOutcomeKind.GrantWeaponMod, mod: WeaponMod.HollowPoint)),
                C2("Buy a frag cache (8 intel)", "-8 intel, +1 grenade capacity", O(EventOutcomeKind.Intel, -8), O(EventOutcomeKind.GrantGrenades, 1)),
                C("Walk away", "Walk away - nothing", O(EventOutcomeKind.Nothing)),
            },
        },
        new GameEvent
        {
            Id = "drill", Title = "TRAINING DRILL",
            Flavor = "A veteran offers to drill a soldier hard overnight. They will come back sharper - but fatigued for the next fight.",
            Choices = new[]
            {
                C2("Run the drill", "A bonus perk, but a soldier is WOUNDED", O(EventOutcomeKind.GrantBonusPerk), O(EventOutcomeKind.WoundSoldier, 1)),
                C("Light duty only", "+10 intel (sell the training time)", O(EventOutcomeKind.Intel, 10)),
            },
        },
        new GameEvent
        {
            Id = "distress", Title = "DISTRESS BEACON",
            Flavor = "Civilians are pinned down nearby. Diverting to help costs supplies, but the squad would carry the resolve forward.",
            Choices = new[]
            {
                C2("Mount a rescue", "-10 intel, a soldier earns VENGEFUL", O(EventOutcomeKind.Intel, -10), O(EventOutcomeKind.GrantTrait, tr: Trait.Vengeful)),
                C("Stay on mission", "+15 intel (report the coords for a bounty)", O(EventOutcomeKind.Intel, 15)),
            },
        },
        new GameEvent
        {
            Id = "profiteer", Title = "WAR PROFITEER",
            Flavor = "A broker will double your intel stake - if the dice favor you. The odds lean a little your way; the stake is half of what you have, never under 5.",
            Choices = new[]
            {
                C("Gamble half your intel", "55%: double your stake, else lose it", O(EventOutcomeKind.GambleIntel, chance: 55)),
                C("Decline", "Walk away - nothing", O(EventOutcomeKind.Nothing)),
            },
        },
        new GameEvent
        {
            Id = "relic", Title = "CURSED RELIC",
            Flavor = "An artifact hums with power. Claiming it would strengthen the squad - but it draws attention you may not want.",
            Choices = new[]
            {
                C2("Claim it", "Gain a BOON, but +1 Heat for the rest of the run", O(EventOutcomeKind.GrantBoon), O(EventOutcomeKind.AddHeat, 1)),
                C("Destroy it (safe)", "+12 intel", O(EventOutcomeKind.Intel, 12)),
            },
        },
        new GameEvent
        {
            Id = "depot", Title = "ARMS DEPOT",
            Flavor = "Crates of ablative plating and grenades, lightly guarded. Grab what you can carry.",
            Choices = new[]
            {
                C("Grab plating for the squad", "+1 armor, whole squad", O(EventOutcomeKind.GrantArmor, 1, squadWide: true)),
                C("Grab grenades", "+1 grenade capacity on two soldiers", O(EventOutcomeKind.GrantGrenades, 2)),
            },
        },
        new GameEvent
        {
            Id = "grave", Title = "OLD SOLDIER'S GRAVE",
            Flavor = "A fallen operative's effects lie scattered. Honoring them would steel the squad - or you could pawn the gear.",
            Choices = new[]
            {
                C("Take the dog tags", "A soldier earns IRON WILL (+2 max HP)", O(EventOutcomeKind.GrantTrait, tr: Trait.IronWill)),
                C("Pawn the gear", "+18 intel", O(EventOutcomeKind.Intel, 18)),
            },
        },
        // ---- FUL-10 FORKS: seven trade-off events wired into salvage/scar/veteran/faction ----
        // Ids and arm ORDER are FROZEN forever (Stats keys "id:arm"); append new arms at the end only.
        new GameEvent
        {
            Id = "warpension", Title = "OLD DEBTS",
            Flavor = "A discharged reserve veteran calls in a debt the outfit still owes. They will take payment - or a posting.",
            Choices = new[]
            {
                C2("Pay it", "-15 intel; +25 salvage at run end", O(EventOutcomeKind.Intel, -15), O(EventOutcomeKind.Salvage, 25)),
                C2("Press them back into service", "Greenest soldier +8 XP, but SHELL-SHOCKED",
                   O(EventOutcomeKind.RankKills, 2), O(EventOutcomeKind.GrantScar, sc: Scar.ShellShocked)),
                C("Refuse", "Walk away - nothing", O(EventOutcomeKind.Nothing)),
            },
        },
        new GameEvent
        {
            Id = "fieldhospital", Title = "FIELD HOSPITAL",
            Flavor = "A grey-market surgeon offers real work on old wounds - for intel, or for a body on the trial slab.",
            Choices = new[]
            {
                C2("Buy the surgery (20 intel)", "-20 intel, cure a soldier's newest scar", O(EventOutcomeKind.Intel, -20), O(EventOutcomeKind.CureScar)),
                C2("Volunteer for trials", "Fully heal your worst-hurt soldier; 40% a soldier is HARD-BITTEN",
                   O(EventOutcomeKind.HealSoldier, -1), O(EventOutcomeKind.GrantScar, chance: 40, sc: Scar.HardBitten)),
                C("Walk away", "Walk away - nothing", O(EventOutcomeKind.Nothing)),
            },
        },
        new GameEvent
        {
            Id = "informant", Title = "FACTION INFORMANT",
            Flavor = "A deserter sells the next force's doctrine. Buy it, sell THEM out, or let them vanish.",
            Choices = new[]
            {
                C2("Buy the dossier (12 intel)", "-12 intel, counter-prep the next known force", O(EventOutcomeKind.Intel, -12), O(EventOutcomeKind.GrantPrep)),
                C2("Turn them in", "+20 intel, but +1 Heat for the rest of the run", O(EventOutcomeKind.Intel, 20), O(EventOutcomeKind.AddHeat, 1)),
                C("Let them go", "Walk away - nothing", O(EventOutcomeKind.Nothing)),
            },
        },
        new GameEvent
        {
            Id = "quartermaster", Title = "CROOKED QUARTERMASTER",
            Flavor = "The requisition ledgers can be cooked, once. Somebody signs, and somebody carries the crates.",
            Choices = new[]
            {
                C2("Cook them", "+20 salvage at run end, but a soldier takes the fall (WOUNDED)",
                   O(EventOutcomeKind.Salvage, 20), O(EventOutcomeKind.WoundSoldier, 1)),
                C("Report the racket", "+14 intel", O(EventOutcomeKind.Intel, 14)),
                C("Skim the crates", "+1 grenade capacity on two soldiers", O(EventOutcomeKind.GrantGrenades, 2)),
            },
        },
        new GameEvent
        {
            Id = "bloodfeud", Title = "BLOOD FEUD",
            Flavor = "A soldier recognizes the outfit that nearly took them. The grudge wants a name on it.",
            Choices = new[]
            {
                C("Swear the feud", "A soldier takes a VENDETTA scar vs the force ahead", O(EventOutcomeKind.GrantScar, sc: Scar.Vendetta)),
                C("Counsel restraint", "Heal your worst-hurt soldier +3", O(EventOutcomeKind.HealSoldier, 3)),
                C2("Channel it", "A bonus perk, but a soldier is WOUNDED",
                   O(EventOutcomeKind.GrantBonusPerk), O(EventOutcomeKind.WoundSoldier, 1)),
            },
        },
        new GameEvent
        {
            Id = "reservecall", Title = "THE RESERVE CALLS",
            Flavor = "HQ asks you to release a proven soldier to another cell. Refusal is noted; compliance is paid.",
            Choices = new[]
            {
                C3("Release them", "Your highest-rank soldier leaves; +30 salvage at run end, +10 intel",
                   O(EventOutcomeKind.ReleaseSoldier), O(EventOutcomeKind.Salvage, 30), O(EventOutcomeKind.Intel, 10)),
                C("Keep the roster", "+1 Heat for the rest of the run: HQ notes the refusal", O(EventOutcomeKind.AddHeat, 1)),
            },
        },
        new GameEvent
        {
            Id = "warchest", Title = "SEALED WAR CHEST",
            Flavor = "A faction pay-chest, booby-trapped and singing. Force it, sell its location, or leave it humming.",
            Choices = new[]
            {
                C2("Force it", "55%: +35 salvage at run end; else a soldier is WOUNDED",
                   O(EventOutcomeKind.Salvage, 35, chance: 55), O(EventOutcomeKind.WoundSoldier, 1, chance: 55, onFail: true)),
                C("Sell the location", "+18 intel", O(EventOutcomeKind.Intel, 18)),
                C("Leave it", "Walk away - nothing", O(EventOutcomeKind.Nothing)),
            },
        },
    };

    // ---------------- deterministic, non-repeating selection (§3) ----------------
    // Stable across save/reload because it's a pure function of MapSeed + map structure
    // (both regenerated identically from MapSeed on load). NO persisted field.

    static int Hash(Run run, MissionNode node)
        => unchecked(run.MapSeed * 73856093 ^ (node.Id + 1) * 19349663);

    /// The catalog index for this event node, deduped across all Event nodes of the run so
    /// two events in one run never collide (linear probe from the seed-derived base index).
    public static int IndexForNode(Run run, MissionNode node)
    {
        int N = All.Length;
        if (N == 0) return 0;
        // Walk every Event node in Id order; assign each the next un-used base index. The
        // assignment is identical across regenerations because the map is deterministic.
        var used = new HashSet<int>();
        foreach (var n in run.Map)
        {
            if (n.Kind != NodeKind.Event) continue;
            int baseIdx = ((Hash(run, n) % N) + N) % N;
            int pick = baseIdx;
            for (int p = 0; p < N; p++) { int cand = (baseIdx + p) % N; if (!used.Contains(cand)) { pick = cand; break; } }
            used.Add(pick);
            if (n.Id == node.Id) return pick;
        }
        // node wasn't an Event node in the map (e.g. a synthesized debug node): fall back to base.
        return ((Hash(run, node) % N) + N) % N;
    }

    public static GameEvent ForNode(Run run, MissionNode node) => All[IndexForNode(run, node)];

    // ---------------- Run.MapRule 6: the mission behind the event pays for it ----------------
    /// This event has a mission behind it.
    public static bool Ahead(Run run, MissionNode node) => node != null && run != null && run.EventAt == node.Id;
    /// What the WAR PROFITEER bets on: the pay of the mission ahead, never under 10; on an older map half of what the squad has, never under 5 nor more than it has.
    public static int Stake(Run run, MissionNode node) => Ahead(run, node) ? Math.Max(10, node.Intel + run.EventPay) : Math.Min(run.Intel, Math.Max(5, run.Intel / 2));
    /// The situation and what an answer brings, in the words of the rule the run is played by.
    public static string FlavorOf(GameEvent ev, bool ahead) => !ahead || ev.Id != "profiteer" ? ev.Flavor
        : "A broker takes bets on your next mission. The odds lean a little your way; the stake is what it pays, never under 10.";
    public static string LabelOf(EventChoice c, bool ahead) => ahead && c.Outcome.Kind == EventOutcomeKind.GambleIntel ? "Bet the mission's pay" : c.Label;
    public static string PreviewOf(Run run, MissionNode node, EventChoice c)
    {
        if (!Ahead(run, node)) return c.Preview;
        if (c.Outcome.Kind == EventOutcomeKind.GambleIntel) return $"{c.Outcome.ChancePct}%: it pays {Stake(run, node)} more, else {Stake(run, node)} less";
        int cost = CostOf(c), owed = cost - run.Intel; string says = c.Preview;
        // the force is on the node already: name it, and what the counter-prep does to it
        if (c.HasSecond && c.Outcome2.Kind == EventOutcomeKind.GrantPrep && run.UpcomingFaction() is var f && f != Faction.None) says = $"-{cost} intel. {Run.FactionName(f)}: {Game.PrepDoes(f)}";
        return owed > 0 && owed <= node.Intel + run.EventPay ? says + $"  ({owed} out of the pay)" : says;
    }
    /// Who "a soldier" in a choice is, by name; null: nobody, or the player says so later. The same pickers as Apply.
    public static string WhoSays(Run run, EventChoice c)
    {
        string Of(EventOutcome o) => o.Kind switch
        {
            EventOutcomeKind.GrantWeaponMod => Gear.Taker(run, UpIds.Of(o.Mod))?.u.Name ?? "nobody has the slot free, it goes to the stores",
            EventOutcomeKind.HealSoldier => ToHeal(run, o.Amount)?.Name, EventOutcomeKind.WoundSoldier => LeastWounded(run)?.Name,
            EventOutcomeKind.GrantGrenades => SoldierLowestGrenades(run, new()) is not { } a ? null : o.Amount >= 2 && SoldierLowestGrenades(run, new() { a.Name }) is { } b ? $"{a.Name} and {b.Name}" : a.Name,
            EventOutcomeKind.GrantTrait => SoldierLackingTrait(run, o.Tr)?.Name, EventOutcomeKind.GrantScar or EventOutcomeKind.RankKills => Greenest(run)?.Name,
            EventOutcomeKind.CureScar => MostScarred(run) is { } s ? $"{s.Name}, {ScarDef.Name(s.Scars[^1])}" : null, EventOutcomeKind.ReleaseSoldier => HighestRank(run)?.Name, _ => null,
        };
        var who = new[] { Of(c.Outcome), c.HasSecond ? Of(c.Outcome2) : null, c.HasThird ? Of(c.Outcome3) : null }.Where(s => s != null).Distinct().ToList();
        return who.Count == 0 ? null : "WHO: " + string.Join(", and then ", who);
    }
    static Unit ToHeal(Run run, int amount) => amount >= 0 && Wounds.HpCap > 0 ? run.Squad.OrderByDescending(q => Wounds.Top(q) - q.Hp).FirstOrDefault() : MostWounded(run);      // some HP go to whoever they can do something for

    /// What the rung is that a choice adds to this run, null where it adds none.
    public static string HeatSays(Run run, EventChoice c, GameMode mode = GameMode.Campaign)
    {
        if (run == null || !RaisesHeat(c)) return null;
        int to = Heat.Clamp(run.HeatLevel + 1);
        return run.HeatLevel >= Heat.Max ? $"HEAT {Heat.Max} IS THE TOP: nothing more comes" : to <= 0 ? "HEAT 0: RECRUIT's help ends" : $"HEAT {to}: {Heat.Card(Heat.Mods[to - 1], mode)}";
    }
    /// The intel a choice asks for.
    public static int CostOf(EventChoice c)
    {
        int Of(EventOutcome o) => o.Kind == EventOutcomeKind.Intel && o.Amount < 0 ? -o.Amount : 0;
        return Of(c.Outcome) + (c.HasSecond ? Of(c.Outcome2) : 0) + (c.HasThird ? Of(c.Outcome3) : 0);
    }

    // ---------------- seeded gamble roll (stable across reload) ----------------
    // Derive from MapSeed + node id so the outcome is fixed the instant the node exists,
    // not a view-time Util.Roll. Returns true on "success".
    public static bool GambleSucceeds(Run run, MissionNode node, int chancePct)
    {
        if (node == null) return Util.RandInt(0, 99) < chancePct;   // synthetic/debug path
        int h = unchecked(run.MapSeed * 83492791 ^ (node.Id + 7) * 40503);
        int roll = ((h % 100) + 100) % 100;
        return roll < chancePct;
    }

    // ---------------- FUL-13: arm-valuation helpers (pure; EVENTTEST-pinned) ----------------
    /// The probability weight at which an outcome should be PRICED: a ChancePct outcome fires
    /// only on its seeded roll — the success partner at p, an OnFail partner at (1−p) — so a
    /// gamble pair values as an EV instead of "both fire" (the FUL-10 review's warchest-arm0
    /// asymmetry: priced 2.25 while the true EV is ~1.5). Kinds that already price their own
    /// chance are exempt: GambleIntel's value IS an EV formula, and GrantScar self-scales by
    /// ChancePct in EventOutcomeValue. Consumed by Game.EventChoiceValue.
    public static float FireWeight(EventOutcome o)
    {
        if (o.ChancePct <= 0) return 1f;
        if (o.Kind == EventOutcomeKind.GambleIntel || o.Kind == EventOutcomeKind.GrantScar) return 1f;
        return (o.OnFail ? 100 - o.ChancePct : o.ChancePct) / 100f;
    }

    /// FUL-13 (the FUL-10 review's informant lead): an arm whose GrantPrep has nothing to
    /// counter — no faction telegraphed on any next node — is a dead 12-intel buy. One rule,
    /// shared by Game.ChoiceLegal (the HUD greys the arm + the bot never picks it) and the
    /// EVENTTEST leg, so the gate can't drift from its test.
    public static bool PrepDead(Run run, EventChoice ch)
        => run != null && run.UpcomingFaction() == Faction.None
           && (ch.Outcome.Kind == EventOutcomeKind.GrantPrep
               || (ch.HasSecond && ch.Outcome2.Kind == EventOutcomeKind.GrantPrep)
               || (ch.HasThird && ch.Outcome3.Kind == EventOutcomeKind.GrantPrep));

    // ---------------- apply an outcome to persisted Run/Unit state (§4) ----------------
    // Pure mutation, no UI/anim/mission. `node` supplies the seeded gamble roll; may be null
    // (synthetic test path falls back to Util.RandInt). Returns a Report line.
    public static string Apply(Run run, EventOutcome o, MissionNode node = null)
    {
        switch (o.Kind)
        {
            case EventOutcomeKind.Intel:
            {
                int before = run.Intel, owed = Math.Max(0, -o.Amount - run.Intel);
                run.Intel = Math.Max(0, run.Intel + o.Amount);
                Stats.RecordIntel(run.Intel - before);   // FUL-13 cash-flow (clamped delta)
                if (owed > 0 && Ahead(run, node)) { run.EventPay -= owed; return $"spent {-o.Amount} intel, {owed} of it out of the next mission's pay"; }
                return o.Amount >= 0 ? $"gained {o.Amount} intel" : $"spent {-o.Amount} intel";
            }
            case EventOutcomeKind.HealSoldier:
            {
                var u = ToHeal(run, o.Amount);
                if (u == null) return "no one to treat";
                if (o.Amount < 0) { u.Hp = u.MaxHp; u.Wound = 0; return $"{u.Name} fully healed"; }
                int had = u.Hp;
                u.Hp = Math.Max(u.Hp, Math.Min(Wounds.Top(u), u.Hp + o.Amount));
                return Wounds.HpCap > 0 ? $"{u.Name} healed +{u.Hp - had}" : $"{u.Name} healed +{o.Amount}";
            }
            case EventOutcomeKind.WoundSoldier:
            {
                // FUL-10: a ChancePct arm only wounds on the node's seeded roll (OnFail inverts, so
                // it can be the miss-half of a paired gamble). Existing arms pass 0 -> unchanged.
                if (!SeededFires(run, o, node)) return "everyone walks away unhurt";
                var u = LeastWounded(run);
                if (u == null) return "no one to wound";
                u.Wound = Math.Max(u.Wound, Math.Max(1, o.Amount));
                u.Hp = Math.Min(u.Hp, Wounds.Top(u));
                return $"{u.Name} is WOUNDED ({Wounds.InWords(u.Wound)})";
            }
            case EventOutcomeKind.GambleIntel:
            {
                int stake = Stake(run, node);
                if (stake <= 0) return "no intel to gamble";
                bool win = GambleSucceeds(run, node, o.ChancePct);
                if (Ahead(run, node)) { run.EventPay += win ? stake : -stake; return win ? $"WON the bet: the next mission pays {stake} more" : $"LOST the bet: the next mission pays {stake} less"; }
                if (win) { run.Intel += stake; Stats.RecordIntel(stake); return $"WON the gamble: +{stake} intel"; }
                run.Intel = Math.Max(0, run.Intel - stake);
                Stats.RecordIntel(-stake);   // FUL-13 cash-flow (stake already capped at the bank)
                return $"LOST the gamble: -{stake} intel";
            }
            case EventOutcomeKind.GrantWeaponMod:
            {
                return Gear.Issue(run, UpIds.Of(o.Mod)) is { } taker ? $"{taker.Name} installed {ModName(o.Mod)}" : $"{ModName(o.Mod)} went to the stores";
            }
            case EventOutcomeKind.GrantBonusPerk:
            {
                return run.TryQueueBonusPerk("FIELD EVENT") ? "a soldier earns a bonus perk" : "no soldier could train";
            }
            case EventOutcomeKind.GrantGrenades:
            {
                int targets = Math.Max(1, o.Amount);   // Amount==2 means "two soldiers, +1 each"
                int per = o.Amount >= 2 ? 1 : Math.Max(1, o.Amount);
                int n = o.Amount >= 2 ? 2 : 1;
                var done = new List<string>();
                for (int i = 0; i < n; i++)
                {
                    var u = SoldierLowestGrenades(run, done);
                    if (u == null) break;
                    u.BonusGrenades = Math.Min(2, u.BonusGrenades + per);
                    done.Add(u.Name);
                }
                return done.Count > 0 ? $"+grenades: {string.Join(", ", done)}" : "no soldier could take grenades";
            }
            case EventOutcomeKind.GrantArmor:
            {
                int amt = Math.Max(1, o.Amount);
                if (o.SquadWide)
                {
                    int cnt = 0;
                    foreach (var u in run.Squad) { u.Armor += amt; cnt++; }
                    return cnt > 0 ? $"squad +{amt} armor" : "no squad to armor";
                }
                var t = run.Squad.Count > 0 ? run.Squad[0] : null;
                if (t == null) return "no soldier to armor";
                t.Armor += amt;
                return $"{t.Name} +{amt} armor";
            }
            case EventOutcomeKind.Recruit:
            {
                if (run.Squad.Count >= Run.RosterMax) return "roster full - recruit turned away";
                // APEX W5: distinct callsign vs the current squad (dup names merge bond/memorial records)
                var rec = Sightline.Mission.MakeRecruit(run.TakenCallsigns());
                if (o.Veteran)
                {
                    rec.Rank = 2;
                    // a free perk: install the first perk the recruit doesn't have
                    foreach (var p in PerkDef.All) if (!rec.Perks.Contains(p)) { rec.Perks.Add(p); break; }
                }
                Run.CatchUp(rec, run.BestXp(run.Mission));
                rec.Xp = Math.Max(rec.Xp, Xp.Need[rec.Rank]);
                run.Squad.Add(rec);
                run.PromoteEligible(rec);
                return $"{rec.Name} ({rec.Cls}) joins the squad" + (o.Veteran ? " as a veteran" : "");
            }
            case EventOutcomeKind.GrantTrait:
            {
                var u = SoldierLackingTrait(run, o.Tr);
                if (u == null) return "no soldier could take the trait";
                if (u.HasTrait(o.Tr)) return $"{u.Name} already steeled";
                u.Traits.Add(o.Tr);
                if (o.Tr == Trait.IronWill) { u.MaxHp += Unit.IronWillHp; u.Hp += Unit.IronWillHp; }
                return $"{u.Name} earned {TraitDef.Name(o.Tr)}";
            }
            case EventOutcomeKind.AddHeat:
            {
                if (HeatPinned) return HeatPinnedLine;   // THE HEAT PIN: a rung means the rung (no draw, no mutation)
                int before = run.HeatLevel;
                int assistBefore = run.AssistLevel;
                run.HeatLevel = Heat.Clamp(run.HeatLevel + Math.Max(1, o.Amount));
                if (run.HeatLevel <= before) return "Heat already at ceiling";
                // P18 "THE SECOND AXIS" — SAY IT. Pre-P18 this line reported the heat rise and
                // nothing else, while Run.AssistLevel's `HeatLevel > 0` test silently confiscated
                // every tier of FIELD SUPPORT the player was running on, for the rest of the run.
                // The latch (Run.AssistLevel) means it now HOLDS — and the arm says so, because a
                // safety net that quietly survives is only marginally better information than one
                // that quietly dies. With SIGHTLINE_ASSISTLATCH=0 the old confiscation is restored
                // and this line reports THAT instead, so the message can never disagree with the rule.
                string heatLine = $"Heat rises to {run.HeatLevel}";
                if (assistBefore > 0)
                    heatLine += run.AssistLevel > 0
                        ? $" - FIELD SUPPORT holds at tier {run.AssistLevel}"
                        : " - FIELD SUPPORT is WITHDRAWN";
                return heatLine;
            }
            case EventOutcomeKind.GrantBoon:
            {
                var avail = new List<Boon>();
                foreach (var b in BoonDef.All) if (!run.ActiveBoons.Contains(b) && run.BoonWorks(b)) avail.Add(b);
                if (avail.Count == 0) return "no new boon to claim";
                var pick = avail[Util.RandInt(0, avail.Count - 1)];
                run.ActiveBoons.Add(pick);
                return $"claimed the {BoonDef.Name(pick)} boon";
            }
            // ---- FUL-10 FORKS ----
            case EventOutcomeKind.GrantScar:
            {
                if (!SeededFires(run, o, node)) return "no lasting mark taken";
                var u = Greenest(run);
                if (u == null) return "no soldier to mark";
                // idempotent like Run.GrantScar: re-applies never double-add or double the HP grant
                if (u.HasScar(o.Sc)) return $"{u.Name} already bears {ScarDef.Name(o.Sc)}";
                u.Scars.Add(o.Sc);
                if (o.Sc == Scar.BurnScarred) { u.MaxHp += Unit.BurnScarHp; u.Hp += Unit.BurnScarHp; }
                if (o.Sc == Scar.Vendetta && u.VendettaFaction == Faction.None)
                {
                    var f = run.UpcomingFaction();
                    u.VendettaFaction = f != Faction.None ? f : Faction.Legion;   // fallback: the default force
                }
                return $"{u.Name} bears a scar: {ScarDef.Name(o.Sc)}";
            }
            case EventOutcomeKind.CureScar:
            {
                var u = MostScarred(run);
                if (u == null) return "no scars to treat";
                var s = u.Scars[u.Scars.Count - 1];   // NEWEST scar (the barracks REHAB takes the oldest)
                u.Scars.RemoveAt(u.Scars.Count - 1);
                // mirror the REHAB revert: BurnScarred's +MaxHp grant comes back off, Vendetta unbrands
                if (s == Scar.BurnScarred) { u.MaxHp = Math.Max(1, u.MaxHp - Unit.BurnScarHp); u.Hp = Math.Min(u.Hp, u.MaxHp); }
                if (s == Scar.Vendetta) u.VendettaFaction = Faction.None;
                return $"{u.Name} cured of {ScarDef.Name(s)}";
            }
            case EventOutcomeKind.Salvage:
            {
                // meta income NEVER writes meta/disk here (Apply stays pure) — it pends on the run
                // and Game.AwardMetaRunEnd commits it at run end, win or loss.
                if (!SeededFires(run, o, node)) return "the cache was a decoy - nothing gained";
                run.PendingSalvageReward += Math.Max(0, o.Amount);
                return $"+{Math.Max(0, o.Amount)} salvage claimed (paid at run end)";
            }
            case EventOutcomeKind.GrantPrep:
            {
                var f = run.UpcomingFaction();
                if (f == Faction.None) return "no faction telegraphed - the dossier is useless";
                run.PrepFaction = f;
                return $"counter-prep staged vs {Run.FactionName(f)}";
            }
            case EventOutcomeKind.RankKills:
            {
                var u = Greenest(run);
                if (u == null) return "no soldier to press";
                int amt = Math.Max(1, o.Amount);
                u.Xp += amt * Xp.PerOldKill;
                run.PromoteEligible(u);
                return $"{u.Name} earns +{amt * Xp.PerOldKill} XP";
            }
            case EventOutcomeKind.ReleaseSoldier:
            {
                if (run.Squad.Count <= 1) return "no one can be spared";   // ChoiceLegal gates too
                var u = HighestRank(run);
                Gear.HandIn(run, u);
                run.Squad.Remove(u);
                return $"{u.Name} transferred to another cell ({u.RankName})";
            }
            default:
                return "walked away";
        }
    }

    // FUL-10 seeded-arm gate: ChancePct>0 outcomes fire only on the node's seeded roll (reload-
    // stable — the same GambleSucceeds hash GambleIntel uses, NO Util.Rng draw). OnFail inverts,
    // so a ChancePct pair on one arm fires exactly one of its two outcomes off the SAME roll.
    static bool SeededFires(Run run, EventOutcome o, MissionNode node)
        => o.ChancePct <= 0 || GambleSucceeds(run, node, o.ChancePct) != o.OnFail;

    // ---------------- target pickers ----------------
    static Unit MostWounded(Run run)
    {
        Unit best = null; int bestScore = int.MinValue;
        foreach (var u in run.Squad)
        {
            int score = (u.Wound > 0 ? 1000 + u.Wound * 100 : 0) + (u.MaxHp - u.Hp);
            if (score > bestScore) { bestScore = score; best = u; }
        }
        return best;
    }
    static Unit LeastWounded(Run run)
    {
        Unit best = null; int bestScore = int.MaxValue;
        foreach (var u in run.Squad)
        {
            int score = (u.Wound > 0 ? 1000 + u.Wound * 100 : 0) + (u.MaxHp - u.Hp);
            if (score < bestScore) { bestScore = score; best = u; }
        }
        return best;
    }
    static Unit SoldierLackingMod(Run run, WeaponMod m)
    {
        foreach (var u in run.Squad) if (!u.WeaponMods.Contains(m)) return u;
        return null;
    }
    static Unit SoldierLackingTrait(Run run, Trait t)
    {
        foreach (var u in run.Squad) if (!u.HasTrait(t)) return u;
        return run.Squad.Count > 0 ? run.Squad[0] : null;
    }
    // FUL-10: the greenest soldier — lowest Rank, squad-order tie-break. Rank never moves inside
    // an event resolution, so paired arms (RankKills + GrantScar) deterministically hit the SAME
    // soldier ("pressed back into service, marked by it").
    static Unit Greenest(Run run)
    {
        Unit best = null;
        foreach (var u in run.Squad) if (best == null || u.Rank < best.Rank) best = u;
        return best;
    }
    // FUL-10: the soldier carrying the most scars (squad-order tie-break); null when nobody is scarred.
    static Unit MostScarred(Run run)
    {
        Unit best = null;
        foreach (var u in run.Squad)
            if (u.Scars.Count > 0 && (best == null || u.Scars.Count > best.Scars.Count)) best = u;
        return best;
    }
    // FUL-10: the most-proven soldier — highest Rank, then kills, then squad order (deterministic).
    static Unit HighestRank(Run run)
    {
        Unit best = null;
        foreach (var u in run.Squad)
            if (best == null || u.Rank > best.Rank || (u.Rank == best.Rank && u.Kills > best.Kills)) best = u;
        return best;
    }

    static Unit SoldierLowestGrenades(Run run, List<string> exclude)
    {
        Unit best = null; int bestG = int.MaxValue;
        foreach (var u in run.Squad)
        {
            if (exclude.Contains(u.Name)) continue;
            if (u.BonusGrenades >= 2) continue;          // already capped
            if (u.BonusGrenades < bestG) { bestG = u.BonusGrenades; best = u; }
        }
        return best;
    }

    static string ModName(WeaponMod m) => m switch
    {
        WeaponMod.Scope => "SCOPE", WeaponMod.ExtendedMag => "EXT. MAG",
        WeaponMod.HollowPoint => "HOLLOW POINT", WeaponMod.Stabilizer => "STABILIZER", _ => "MOD",
    };

    // ============================================================================
    //  SELF-TEST (SIGHTLINE_EVENTTEST) — headless, no window.
    // ============================================================================
    public static string SelfTest()
    {
        var fails = new List<string>();

        // ---- 1. deterministic selection + non-repeat ----
        var r1 = new Run(); r1.GenerateMap(919191); r1.MapSeed = 919191;
        var r2 = new Run(); r2.GenerateMap(919191); r2.MapSeed = 919191;
        StampEventsForTest(r1); StampEventsForTest(r2);   // ensure at least one event present
        var ev1 = r1.Map.FindAll(n => n.Kind == NodeKind.Event);
        var ev2 = r2.Map.FindAll(n => n.Kind == NodeKind.Event);
        if (ev1.Count == 0) fails.Add("noEventNodes");
        if (ev1.Count != ev2.Count) fails.Add("eventCountUnstable");
        var seen = new HashSet<int>();
        for (int i = 0; i < ev1.Count && i < ev2.Count; i++)
        {
            if (ev1[i].Id != ev2[i].Id) fails.Add("eventIdUnstable");
            int idx1 = IndexForNode(r1, ev1[i]);
            int idx2 = IndexForNode(r2, ev2[i]);
            if (idx1 != idx2) fails.Add("selectionUnstable");
            if (!seen.Add(idx1)) fails.Add("eventRepeatedInRun");
        }

        // ---- 2. placement validity (real GenerateMap, no test stamping) ----
        var r3 = new Run(); r3.GenerateMap(424242); r3.MapSeed = 424242;
        var ev3 = r3.Map.FindAll(n => n.Kind == NodeKind.Event);
        if (ev3.Count > 2) fails.Add("tooManyEvents");
        foreach (var n in ev3)
            if (n.Col <= 0 || n.Col >= Run.MaxMissions - 1) fails.Add("eventOutOfMidColumn");
        // no column entirely events
        for (int c = 1; c < Run.MaxMissions - 1; c++)
        {
            var col = r3.Map.FindAll(n => n.Col == c);
            if (col.Count > 0 && col.TrueForAll(n => n.Kind == NodeKind.Event)) fails.Add("wholeColumnEvents");
        }
        // connectivity: every non-boss node leads onward (reachability fix-up invariant)
        foreach (var n in r3.Map)
            if (n.Kind != NodeKind.Boss && n.Next.Count == 0) fails.Add("deadEndNode");

        // ---- 3. outcome mutations ----
        var run = MakeTestRun();
        int intel0 = run.Intel;
        Apply(run, new EventOutcome { Kind = EventOutcomeKind.Intel, Amount = 25 });
        if (run.Intel != intel0 + 25) fails.Add("intelDelta");

        var hurt = run.Squad[0]; hurt.Hp = 1; hurt.Wound = 2;
        Apply(run, new EventOutcome { Kind = EventOutcomeKind.HealSoldier, Amount = -1 });
        if (hurt.Hp != hurt.MaxHp || hurt.Wound != 0) fails.Add("healFull");

        var modU = SoldierLackingMod(run, WeaponMod.Scope);
        Apply(run, new EventOutcome { Kind = EventOutcomeKind.GrantWeaponMod, Mod = WeaponMod.Scope });
        if (modU == null || !modU.HasMod(WeaponMod.Scope)) fails.Add("weaponMod");

        var grU = run.Squad[0]; grU.BonusGrenades = 0;
        Apply(run, new EventOutcome { Kind = EventOutcomeKind.GrantGrenades, Amount = 1 });
        if (run.Squad.TrueForAll(u => u.BonusGrenades == 0)) fails.Add("grenades");
        // grenade cap
        var capU = run.Squad[0]; capU.BonusGrenades = 2;
        Apply(run, new EventOutcome { Kind = EventOutcomeKind.GrantGrenades, Amount = 1 });
        foreach (var u in run.Squad) if (u.BonusGrenades > 2) fails.Add("grenadeCap");

        int sq0 = run.Squad.Count;
        Apply(run, new EventOutcome { Kind = EventOutcomeKind.Recruit, Veteran = true });
        if (run.Squad.Count != Math.Min(Run.RosterMax, sq0 + 1)) fails.Add("recruit");

        // WHO a choice means is who Apply takes
        foreach (var ev in All) foreach (var c in ev.Choices)
        {
            var r = MakeTestRun(); r.Squad[2].Hp = 1; r.Squad[1].Scars.Add(Scar.Vendetta); r.Squad[3].Rank = 3; r.Squad[0].BonusGrenades = 1; string who = WhoSays(r, c) ?? "";
            string was(Unit u) => $"{u.Hp} {u.MaxHp} {u.Wound} {u.BonusGrenades} {u.Xp} {u.Scars.Count} {u.Traits.Count} {u.WeaponMods.Count}"; var kin = r.Squad.ToList(); var before = kin.ConvertAll(was);
            foreach (var o in new[] { c.Outcome, c.HasSecond ? c.Outcome2 : default, c.HasThird ? c.Outcome3 : default }) if (o.Kind is not (EventOutcomeKind.Recruit or EventOutcomeKind.GrantBoon or EventOutcomeKind.GrantBonusPerk) && o.ChancePct == 0 && !o.SquadWide) Apply(r, o);
            for (int i = 0; i < kin.Count; i++) if ((was(kin[i]) != before[i] || !r.Squad.Contains(kin[i])) && !who.Contains(kin[i].Name)) fails.Add($"who:{ev.Id} {kin[i].Name} and it says '{who}'");
        }

        var trU = SoldierLackingTrait(run, Trait.Killer);
        Apply(run, new EventOutcome { Kind = EventOutcomeKind.GrantTrait, Tr = Trait.Killer });
        bool anyKiller = false; foreach (var u in run.Squad) if (u.HasTrait(Trait.Killer)) anyKiller = true;
        if (!anyKiller) fails.Add("trait");

        int heat0 = run.HeatLevel;
        Apply(run, new EventOutcome { Kind = EventOutcomeKind.AddHeat, Amount = 1 });
        if (run.HeatLevel != Heat.Clamp(heat0 + 1)) fails.Add("heat");

        // ── P18 "THE SECOND AXIS", item 3: A MID-RUN HEAT EVENT MAY NOT CONFISCATE THE ASSIST ──
        // Pre-P18 Run.AssistLevel tested the run's LIVE HeatLevel, so the three AddHeat arms
        // (relic:0 / informant:1 / reservecall:1) switched the adaptive assist off for the rest of a
        // heat-0 run — silently, and as a SECOND cost the arm's preview never mentioned. The rise
        // itself is unchanged; only the confiscation is gone, and the result line now names the
        // assist's fate either way. Asserted UNCONDITIONALLY, so `SIGHTLINE_ASSISTLATCH=0
        // SIGHTLINE_EVENTTEST=1` FAILS — that is the proof this leg can see the defect.
        {
            var ar = MakeTestRun();
            ar.HeatLevel = 0; ar.StartHeat = 0; ar.LossStreak = 3;
            if (ar.AssistLevel != 3) fails.Add($"assistPre={ar.AssistLevel}");
            string line = Apply(ar, new EventOutcome { Kind = EventOutcomeKind.AddHeat, Amount = 1 });
            if (ar.HeatLevel != 1) fails.Add($"assistHeatDidNotRise={ar.HeatLevel}");
            if (ar.AssistLevel != 3) fails.Add($"assistRevokedByEvent={ar.AssistLevel}");
            if (ar.AssistStatRelief != 3) fails.Add($"assistReliefRevoked={ar.AssistStatRelief}");
            if (line == null || line.IndexOf("FIELD SUPPORT", StringComparison.Ordinal) < 0)
                fails.Add("assistNotNamedOnScreen:" + (line ?? "<null>"));
            // and a run the player DIALLED above 0 still gets nothing — the latch widens no gate.
            var hr = MakeTestRun();
            hr.HeatLevel = 2; hr.StartHeat = 2; hr.LossStreak = 5;
            if (hr.AssistLevel != 0) fails.Add($"assistLeakedToHeatRun={hr.AssistLevel}");
        }

        run.HeatLevel = Heat.Max;
        Apply(run, new EventOutcome { Kind = EventOutcomeKind.AddHeat, Amount = 1 });
        if (run.HeatLevel != Heat.Max) fails.Add("heatClamp");

        int armorBefore = 0; foreach (var u in run.Squad) armorBefore += u.Armor;
        Apply(run, new EventOutcome { Kind = EventOutcomeKind.GrantArmor, Amount = 1, SquadWide = true });
        int armorAfter = 0; foreach (var u in run.Squad) armorAfter += u.Armor;
        if (armorAfter != armorBefore + run.Squad.Count) fails.Add("armorSquad");

        int boons0 = run.ActiveBoons.Count;
        Apply(run, new EventOutcome { Kind = EventOutcomeKind.GrantBoon });
        if (run.ActiveBoons.Count != boons0 + 1) fails.Add("boon");

        // GambleIntel deterministic branch (seeded from node)
        var gr = MakeTestRun(); gr.Intel = 40; gr.GenerateMap(7); gr.MapSeed = 7;
        StampEventsForTest(gr);
        var gnode = gr.Map.Find(n => n.Kind == NodeKind.Event);
        bool succ = GambleSucceeds(gr, gnode, 55);
        bool succ2 = GambleSucceeds(gr, gnode, 55);
        if (succ != succ2) fails.Add("gambleNotStable");
        Apply(gr, new EventOutcome { Kind = EventOutcomeKind.GambleIntel, ChancePct = 55 }, gnode);
        // 40 -> win +20 (60) or lose -20 (20)
        if (gr.Intel != 60 && gr.Intel != 20) fails.Add("gambleOutcome");

        // ---- 3b. FUL-10 outcome mutations (one leg per new kind) ----
        var fr = MakeTestRun();
        fr.Squad[0].Rank = 0; fr.Squad[1].Rank = 1; fr.Squad[2].Rank = 2; fr.Squad[3].Rank = 3;

        // RankKills + GrantScar land on the SAME greenest soldier (the warpension coupling)
        var green = fr.Squad[0];
        Apply(fr, new EventOutcome { Kind = EventOutcomeKind.RankKills, Amount = 2 });
        if (green.Xp != 2 * Xp.PerOldKill) fails.Add("rankKills");
        Apply(fr, new EventOutcome { Kind = EventOutcomeKind.GrantScar, Sc = Scar.ShellShocked });
        if (!green.HasScar(Scar.ShellShocked)) fails.Add("grantScar");
        Apply(fr, new EventOutcome { Kind = EventOutcomeKind.GrantScar, Sc = Scar.ShellShocked });
        if (green.Scars.Count != 1) fails.Add("grantScarDoubled");   // idempotent re-apply

        // GrantScar BurnScarred applies the +MaxHp grant exactly once; CureScar reverts it (newest-first)
        int hp0 = green.MaxHp;
        Apply(fr, new EventOutcome { Kind = EventOutcomeKind.GrantScar, Sc = Scar.BurnScarred });
        if (green.MaxHp != hp0 + Unit.BurnScarHp) fails.Add("scarBurnHp");
        Apply(fr, new EventOutcome { Kind = EventOutcomeKind.GrantScar, Sc = Scar.BurnScarred });
        if (green.MaxHp != hp0 + Unit.BurnScarHp) fails.Add("scarBurnHpDoubled");
        Apply(fr, new EventOutcome { Kind = EventOutcomeKind.CureScar });
        if (green.HasScar(Scar.BurnScarred)) fails.Add("cureScarNewest");   // BurnScarred was newest
        if (!green.HasScar(Scar.ShellShocked)) fails.Add("cureScarTookOldest");
        if (green.MaxHp != hp0) fails.Add("cureScarHpRevert");
        if (MostScarred(fr) != green) fails.Add("mostScarredPick");

        // GrantScar Vendetta brands the upcoming faction (no map here -> the Legion fallback)
        Apply(fr, new EventOutcome { Kind = EventOutcomeKind.GrantScar, Sc = Scar.Vendetta });
        if (!green.HasScar(Scar.Vendetta) || green.VendettaFaction != Faction.Legion) fails.Add("scarVendetta");

        // Salvage pends on the run (meta is NEVER touched here); GrantPrep degrades gracefully mapless
        int psr0 = fr.PendingSalvageReward;
        Apply(fr, new EventOutcome { Kind = EventOutcomeKind.Salvage, Amount = 25 });
        if (fr.PendingSalvageReward != psr0 + 25) fails.Add("salvagePend");
        Apply(fr, new EventOutcome { Kind = EventOutcomeKind.GrantPrep });
        if (fr.PrepFaction != Faction.None) fails.Add("prepMapless");

        // GrantPrep sets PrepFaction when a next node telegraphs a faction
        var pr = MakeTestRun(); pr.GenerateMap(31337); pr.MapSeed = 31337; pr.MapPos = 0;
        foreach (var nn in pr.NextNodes()) nn.Faction = Faction.Wardens;
        Apply(pr, new EventOutcome { Kind = EventOutcomeKind.GrantPrep });
        if (pr.PrepFaction != Faction.Wardens) fails.Add("prepSet");

        // ReleaseSoldier removes exactly the highest-rank soldier; a lone soldier is never released
        int sqN = fr.Squad.Count;
        var top = fr.Squad[3];   // Rank 3
        Apply(fr, new EventOutcome { Kind = EventOutcomeKind.ReleaseSoldier });
        if (fr.Squad.Count != sqN - 1 || fr.Squad.Contains(top)) fails.Add("release");
        var lone = new Run { Intel = 0 };
        lone.Squad.Add(Sightline.Mission.MakeRecruit());
        Apply(lone, new EventOutcome { Kind = EventOutcomeKind.ReleaseSoldier });
        if (lone.Squad.Count != 1) fails.Add("releaseLone");

        // seeded arms are reload-stable: double-apply of a ChancePct GrantScar mutates identically,
        // and a Salvage/WoundSoldier OnFail pair fires EXACTLY one of its outcomes off the one roll
        var sg = MakeTestRun(); sg.GenerateMap(77); sg.MapSeed = 77;
        StampEventsForTest(sg);
        var snode = sg.Map.Find(n => n.Kind == NodeKind.Event);
        string s1 = Apply(sg, new EventOutcome { Kind = EventOutcomeKind.GrantScar, Sc = Scar.HardBitten, ChancePct = 40 }, snode);
        string s2 = Apply(sg, new EventOutcome { Kind = EventOutcomeKind.GrantScar, Sc = Scar.HardBitten, ChancePct = 40 }, snode);
        bool landed = false; foreach (var u in sg.Squad) if (u.HasScar(Scar.HardBitten)) landed = true;
        if (landed != GambleSucceeds(sg, snode, 40)) fails.Add("seededScarRoll");
        if (landed && !s1.Contains("bears a scar")) fails.Add("seededScarFirstApply");
        if (landed && !s2.Contains("already bears")) fails.Add("seededScarDoubleApply");   // 2nd apply must be the idempotent path
        int wound0 = 0; foreach (var u in sg.Squad) wound0 += u.Wound;
        int pend0 = sg.PendingSalvageReward;
        Apply(sg, new EventOutcome { Kind = EventOutcomeKind.Salvage, Amount = 35, ChancePct = 55 }, snode);
        Apply(sg, new EventOutcome { Kind = EventOutcomeKind.WoundSoldier, Amount = 1, ChancePct = 55, OnFail = true }, snode);
        int wound1 = 0; foreach (var u in sg.Squad) wound1 += u.Wound;
        bool pairPaid = sg.PendingSalvageReward == pend0 + 35, pairHurt = wound1 > wound0;
        if (pairPaid == pairHurt) fails.Add("gamblePairExclusive");   // exactly one side of the pair fires

        // ---- 3c. FUL-13 valuation/legality seams ----
        // FireWeight: a ChancePct outcome prices at the probability it FIRES (OnFail at 1−p);
        // self-priced kinds (GambleIntel's EV formula, GrantScar's self-scale) stay weight 1.
        if (Math.Abs(FireWeight(O(EventOutcomeKind.Salvage, 35, chance: 55)) - 0.55f) > 0.001f) fails.Add("fwSuccess");
        if (Math.Abs(FireWeight(O(EventOutcomeKind.WoundSoldier, 1, chance: 55, onFail: true)) - 0.45f) > 0.001f) fails.Add("fwOnFail");
        if (Math.Abs(FireWeight(O(EventOutcomeKind.GambleIntel, chance: 55)) - 1f) > 0.001f) fails.Add("fwGambleExempt");
        if (Math.Abs(FireWeight(O(EventOutcomeKind.GrantScar, chance: 40, sc: Scar.HardBitten)) - 1f) > 0.001f) fails.Add("fwScarExempt");
        if (Math.Abs(FireWeight(O(EventOutcomeKind.Intel, 20)) - 1f) > 0.001f) fails.Add("fwPlain");
        // PrepDead: informant arm 0 (the 12-intel dossier) is a dead buy with no telegraphed
        // faction and live with one; its non-prep arms never gate. `pr` above already carries
        // Wardens-stamped next nodes (telegraphed); a fresh unstamped map is the dead case.
        var informant = Array.Find(All, ev => ev.Id == "informant");
        if (informant == null) fails.Add("informantMissing");
        else
        {
            var dead = MakeTestRun(); dead.GenerateMap(9001); dead.MapSeed = 9001; dead.MapPos = 0;
            foreach (var nn in dead.Map) nn.Faction = Faction.None;
            if (!PrepDead(dead, informant.Choices[0])) fails.Add("prepDeadUntelegraphed");
            if (PrepDead(dead, informant.Choices[1])) fails.Add("prepDeadWrongArm");
            if (PrepDead(pr, informant.Choices[0])) fails.Add("prepDeadTelegraphed");
        }

        // ---- 4. save round-trip after an event ----
        var sr = MakeTestRun();
        sr.GenerateMap(555); sr.MapSeed = 555;
        StampEventsForTest(sr);
        var evNode = sr.Map.Find(n => n.Kind == NodeKind.Event);
        sr.MapPos = evNode.Id; evNode.Visited = true;     // advance position == resolved-once
        // P13: and the MISSION COUNTER moves with it, exactly as Game.ChooseNode does for an Event
        // node (`_run.Mission = node.Mission`, "keep the mission counter in lockstep with the
        // column"). This fixture set MapPos alone, so it was a save whose two halves disagreed —
        // the shape SaveGame.FromDto now repairs on load. A real event save can never look like
        // this; only the fixture could.
        sr.Mission = evNode.Mission;
        Apply(sr, new EventOutcome { Kind = EventOutcomeKind.Intel, Amount = 30 });
        Apply(sr, new EventOutcome { Kind = EventOutcomeKind.GrantWeaponMod, Mod = WeaponMod.HollowPoint });
        Apply(sr, new EventOutcome { Kind = EventOutcomeKind.Recruit, Veteran = true });
        Apply(sr, new EventOutcome { Kind = EventOutcomeKind.Salvage, Amount = 25 });   // FUL-10: the pending claim must survive the trip
        int postIntel = sr.Intel, postSquad = sr.Squad.Count;
        bool hadMod = false; foreach (var u in sr.Squad) if (u.HasMod(WeaponMod.HollowPoint)) hadMod = true;

        var preserved = SaveGame.Exists ? SaveGame.Load() : null;   // snapshot any real save
        try
        {
            SaveGame.Save(sr);
            var got = SaveGame.Load();
            if (got == null) fails.Add("loadNull");
            else
            {
                if (got.Intel != postIntel) fails.Add("postIntel");
                if (got.Squad.Count != postSquad) fails.Add("postSquad");
                if (got.PendingSalvageReward != 25) fails.Add("postSalvagePend");   // FUL-10 round-trip
                bool gotMod = false; foreach (var u in got.Squad) if (u.HasMod(WeaponMod.HollowPoint)) gotMod = true;
                if (hadMod && !gotMod) fails.Add("postMod");
                // MapPos must point AT the event node (visited) so reload never re-offers it
                if (got.MapPos != evNode.Id) fails.Add("postMapPos");
                if (got.CurrentNode == null || got.CurrentNode.Kind != NodeKind.Event) fails.Add("postNodeKind");
                // and the event node is CURRENT, never a NextNode (cannot re-trigger)
                foreach (var nn in got.NextNodes()) if (nn.Id == evNode.Id) fails.Add("eventReoffered");
            }
        }
        finally
        {
            if (preserved != null) SaveGame.Save(preserved);   // restore the player's real save
            else SaveGame.Delete();
        }

        return fails.Count == 0
            ? "EVENTTEST: PASS (catalogue + outcome mutations; P18: a mid-run AddHeat raises the rung "
              + "but cannot confiscate the adaptive assist, and the result line names FIELD SUPPORT either way)"
            : "EVENTTEST: FAIL (" + string.Join(", ", fails) + ")";
    }

    /// HEATPINTEST, the catalog leg (the Stats / STALEMATE legs live in Game.Harness.cs, which
    /// composes the verdict). Returns a comma-joined list of failures, "" on success.
    ///   (1) the catalog carries EXACTLY the three heat-raising arms the instrument's README names,
    ///       at the arm indices Stats logs them under (relic:0, informant:1, reservecall:1);
    ///   (2) with the pin OFF each arm raises HeatLevel by one — this is the "proven FAIL pre-fix"
    ///       half read in reverse: the arms DO leak on the shipped tree, so the pin has work to do;
    ///   (3) with the pin ON each arm leaves HeatLevel unchanged, the AddHeat outcome reports
    ///       HeatPinnedLine, and the arm's OTHER outcomes still fire (the pin is a no-op on HEAT
    ///       only — INFORMANT's +20 intel must still land or the pinned batch plays a different
    ///       economy from the leaky one).
    /// Restores HeatPinned to its entry value on every path.
    public static string HeatPinProbe()
    {
        var fails = new List<string>();
        bool saved = HeatPinned;
        try
        {
            var arms = HeatRaisingArms();
            var want = new[] { "relic:0", "informant:1", "reservecall:1" };
            if (arms.Count != want.Length || !Array.TrueForAll(want, w => arms.Contains(w)))
                fails.Add("heatArms=[" + string.Join(" ", arms) + "]");
            foreach (var code in want)
            {
                var ev = Array.Find(All, e => e.Id == code.Split(':')[0]);
                if (ev == null) { fails.Add("noEvent:" + code); continue; }
                var ch = ev.Choices[int.Parse(code.Split(':')[1])];
                // pin OFF: heat rises by exactly one
                HeatPinned = false;
                var r = MakeTestRun(); r.HeatLevel = 2; r.Intel = 50;
                ApplyArm(r, ch);
                if (r.HeatLevel != 3) fails.Add($"{code}:unpinnedHeat={r.HeatLevel}");
                // pin ON: heat is untouched, the AddHeat line names the pin, the rest of the arm fires
                HeatPinned = true;
                r = MakeTestRun(); r.HeatLevel = 2; r.Intel = 50;
                int intel0 = r.Intel, squad0 = r.Squad.Count, boons0 = r.ActiveBoons.Count;
                string lines = ApplyArm(r, ch);
                if (r.HeatLevel != 2) fails.Add($"{code}:pinnedHeat={r.HeatLevel}");
                if (!lines.Contains(HeatPinnedLine)) fails.Add($"{code}:noPinLine[{lines}]");
                switch (code)
                {
                    case "informant:1": if (r.Intel != intel0 + 20) fails.Add($"{code}:intel={r.Intel}"); break;
                    case "relic:0": if (r.ActiveBoons.Count != boons0 + 1) fails.Add($"{code}:boons={r.ActiveBoons.Count}"); break;
                    case "reservecall:1": if (r.Squad.Count != squad0) fails.Add($"{code}:squad={r.Squad.Count}"); break;
                }
            }
            // the ceiling is still the ceiling: pin OFF at Heat.Max stays clamped (EVENTTEST's leg,
            // re-asserted here because the pin branch sits ABOVE the clamp and must not replace it)
            HeatPinned = false;
            var top = MakeTestRun(); top.HeatLevel = Heat.Max;
            Apply(top, new EventOutcome { Kind = EventOutcomeKind.AddHeat, Amount = 1 });
            if (top.HeatLevel != Heat.Max) fails.Add("clampLost");
        }
        catch (Exception e) { fails.Add("exception:" + e.GetType().Name + ":" + e.Message); }
        finally { HeatPinned = saved; }
        return string.Join(",", fails);
    }

    static string ApplyArm(Run run, EventChoice ch)
    {
        string line = Apply(run, ch.Outcome);
        if (ch.HasSecond) line += "; " + Apply(run, ch.Outcome2);
        if (ch.HasThird) line += "; " + Apply(run, ch.Outcome3);
        return line;
    }

    static Run MakeTestRun()
    {
        var run = new Run { Intel = 20 };
        for (int i = 0; i < 4; i++)
        {
            var u = Sightline.Mission.MakeRecruit();
            u.Name = "S" + i;   // distinct names so the grenade/recruit pickers don't collide
            run.Squad.Add(u);
        }
        return run;
    }

    // For the determinism/save tests: force at least one Event node onto a fresh map without
    // depending on GenerateMap's probabilistic stamping (which may emit 0 on some seeds).
    static void StampEventsForTest(Run run)
    {
        if (run.Map.Exists(n => n.Kind == NodeKind.Event)) return;
        var n = run.Map.Find(x => x.Kind == NodeKind.Combat && x.Col > 0 && x.Col < Run.MaxMissions - 1);
        if (n != null) n.Kind = NodeKind.Event;
    }
}
