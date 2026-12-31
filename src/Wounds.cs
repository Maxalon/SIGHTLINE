using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// WHAT A WOUND COSTS. `Unit.Wound` counts how bad it is: 1 ended the mission at half HP or less, 2 at a quarter or
/// less, 3 went down (one more for the first two under LINGERING WOUNDS).
///   Stay   a wound does not heal in the field. Rest takes two off it a mission, treatment takes it all.
///   HpCap  field medicine closes a wound to half HP and no further, so who goes hurt goes down sooner.
///   Share  treatment is priced by the wound: this many percent of a mission's pay for each step of it.
/// So whoever is hurt goes hurt, sits out, or is paid for, and the player says which.
public static class Wounds
{
    public static bool Stay = true;                 // SIGHTLINE_WOUNDSTAY=0: a wound also heals by fighting, and a down counts as 2
    public static int Share = 20;                   // SIGHTLINE_TREATSHARE=percent; 0: the medkit costs 6, whatever it cures
    public static int HeatShare = 50;               // SIGHTLINE_TREATHEAT=percent of the heat bonus that counts as pay for that price
    public static int HpCap = 50;                   // SIGHTLINE_WOUNDHP=percent of their HP a wounded soldier can bring to a mission; 0: all of it
    public static bool DownStays = true;            // SIGHTLINE_DOWNSTAYS=0: whoever is stood up in the field and comes home above half HP has no wound, and a FIELD SURGEON takes any wound away
    public const int Rest = 2, Down = 3;

    /// FIELD SURGEON: a patch does for a wound what a mission of rest does, once a mission for each wound. For somebody who went down today
    /// the wound is only counted at the debrief, and there it is so much lighter.
    public static void Ease(Unit u)
    {
        if (!DownStays) { u.Wound = 0; return; }
        if (!u.Eased) u.Wound = Math.Max(0, u.Wound - Rest);
        u.Eased = true;
    }

    /// What one step of a wound costs to treat now. The pay is the plain node's: depth and heat, no premium.
    public static int Step(Run run) => run == null ? 0 : (int)MathF.Round((Run.BaseIntel(Math.Max(1, run.Mission)) + Heat.IntelBonus(run.HeatLevel) * HeatShare / 100f) * Share / 100f);
    /// How far field medicine and rest bring this soldier. A SUPPLY heal and treatment fill them up all the same.
    public static int Top(Unit u) => u.Wound > 0 && HpCap > 0 ? Math.Clamp(u.MaxHp * HpCap / 100, 1, u.MaxHp) : u.MaxHp;
    /// What a wound does, for every screen that says it.
    public static string Effect(Unit u) => $"-{Unit.WoundAim} aim, -{Unit.WoundMob} move{(u.Hp > Top(u) || HpCap == 0 ? "" : HpCap == 50 ? ", half HP" : $", {HpCap}% HP")}";
    /// How many missions on the bench it takes.
    public static int RestsNeeded(int wound) => (wound + Rest - 1) / Rest;
    public static string Badge(Unit u) => Stay ? $"WOUNDED, REST {RestsNeeded(u.Wound)}" : $"WOUNDED ({u.Wound})";
    public static string InWords(int wound) => !Stay ? $"{wound} mission{(wound == 1 ? "" : "s")}" : $"needs {RestsNeeded(wound)} mission{(RestsNeeded(wound) == 1 ? "" : "s")} of rest";
}

public partial class Game
{
    /// SIGHTLINE_REROLL=salvage: the slate is re-rolled for salvage, as before; intel is what it costs now.
    public static bool RerollForIntel = true;
    public const int RerollFirst = 6, RerollMore = 4;
    /// The price of the next re-roll. It climbs within a visit and starts over in the next barracks.
    /// A free one does not make the next one dearer.
    public int RerollCost => RerollIsFree ? 0 : RerollForIntel ? RerollFirst + RerollMore * (_shopReroll - (_run?.FreeReroll == true ? 1 : 0)) : MetaProg.ShopRerollCost;
    /// What a SUPPLY mission gives a squad with nothing to heal (Run.SupplyGift), until it is used.
    public bool RerollIsFree => _run?.FreeReroll == true && _shopReroll == 0;
    public bool CanReroll => RerollIsFree || RerollForIntel ? _run != null && _run.Intel >= RerollCost : AvailableSalvage >= MetaProg.ShopRerollCost;

    /// What this shop row costs for this soldier: only treatment asks who it is for.
    public int CostFor(int item, Unit u) => item == 0 && Wounds.Share > 0 && u != null ? ShopCost[0] + u.Wound * Wounds.Step(_run) : ShopCostAt(item);
    public bool AnyPatient => Crew.Any(u => ShopTakes(0, u));
    int CheapestPatient => Crew.Where(u => ShopTakes(0, u)).Select(u => CostFor(0, u)).DefaultIfEmpty(ShopCost[0]).Min();
    /// The price tag of a shop row: treatment shows what the cheapest and the dearest patient cost.
    public string CostTag(int item)
    {
        if (item != 0 || Wounds.Share == 0) return $"{ShopCostAt(item)} INTEL";
        int lo = CheapestPatient, hi = Crew.Where(u => ShopTakes(0, u)).Select(u => CostFor(0, u)).DefaultIfEmpty(lo).Max();
        return lo == hi ? $"{lo} INTEL" : $"{lo}-{hi} INTEL";
    }

    // ---- the bots ----
    /// SIGHTLINE_BOTTREAT=always|rest|go: treat everybody who can be paid for; never pay for a wound and let the hurt sit; never pay and send them.
    /// The default pays for those the squad cannot do without, and sends whom it cannot pay for only when a place would stay empty.
    public static string BotTreat = "";
    bool WoundRules => Wounds.Stay || Wounds.Share > 0;

    Unit BotNeedsTreated(List<Unit> can)
    {
        var hurt = can.Where(u => u.Wound > 0 && _run.Intel >= CostFor(0, u)).ToList();
        var chipped = can.Where(u => u.Wound == 0 && !u.Benched).OrderBy(u => u.Hp).FirstOrDefault();
        if (BotTreat is "rest" or "go") return chipped;
        int fit = Crew.Count(u => u.Wound == 0);
        if (BotTreat != "always" && fit >= _run.NextDeployCap) return chipped;
        return hurt.OrderByDescending(u => u.Rank).ThenBy(u => u.Wound).ThenByDescending(u => u.Xp).FirstOrDefault() ?? chipped;
    }

    /// Nothing on the slate is wanted and there is money for a new one and something on it.
    bool BotRerolls()
    {
        if (BuildPolicy == "none" || !RerollIsFree && (!RerollForIntel || _run.Intel < RerollCost + 12) || _run.Intel < ShopCost[1]) return false;
        TryRerollShopSlate();
        return true;
    }

    /// The bots seat the squad again when the shopping is done: whoever was treated goes.
    void BotSeats()
    {
        if (!WoundRules) return;
        _run.AutoDeploy();
        if (BotTreat == "rest" && _run.Squad.Any(u => u.Wound == 0)) foreach (var u in _run.Squad) if (u.Wound > 0) u.Benched = true;
    }
}
