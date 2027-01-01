using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Sightline;

/// SUPPORT. Late in a run the requisition was a shopping list: a strong squad bought all it wanted and had intel over. The last two shops
/// also offer support for the next mission, and only ONE of it: a scout flight, spare loads, or the counter-prep, which is dealt here instead of into the
/// slate. It is gone after that mission, so it is bought instead of something that stays. Not earlier: there what stays has five missions to
/// serve, and poor squads that bought support instead lost more runs. The last mission has no shop behind it: its cache is supplies.
/// SIGHTLINE_SUPPORT=0: the shop and the cache of before.
public partial class Game
{
    public static bool SupportOn = true;
    /// The first shop that has it: the one after this mission.
    public const int SupportFrom = 8;
    /// Shop rows. Not saved: a barracks save is written before anything is bought.
    public const int ScoutItem = 900, LoadsItem = 901;
    public const int SupportCost = 20;
    /// Run.Support, saved: append only.
    public const int NoSupport = 0, Scouted = 1, SpareLoads = 2;

    public bool SupportHere => SupportOn && _run != null && _run.Mission >= SupportFrom;
    public bool IsSupport(int item) => item is ScoutItem or LoadsItem || SupportHere && IsPrepItem(item);
    /// One is bought: the others are closed until after the next mission.
    public bool SupportTaken => _run.Support != NoSupport || _run.PrepFaction != Faction.None;

    public bool SupportBought(int item) => item switch { ScoutItem => _run.Support == Scouted, LoadsItem => _run.Support == SpareLoads, _ => _run.PrepFaction != Faction.None };

    void DealSupport(List<int> offer)
    {
        if (!SupportHere) return;
        if (Vision.Enabled) offer.Add(ScoutItem);       // without the scan layer every hostile is seen anyway
        offer.Add(LoadsItem);
    }
    static string SupportName(int item) => item == ScoutItem ? "SCOUT FLIGHT" : "SPARE LOADS";
    static string SupportDesc(int item) => item == ScoutItem ? "Marks where every hostile on the board stands as you land, and its kind." : "+1 use of every utility item the squad carries, grenades too.";

    void BuySupport(int item)
    {
        _run.Support = item == ScoutItem ? Scouted : SpareLoads;
        _run.Report.Add(item == ScoutItem ? "SCOUT FLIGHT booked for the next mission" : "SPARE LOADS packed for the next mission");
        _run.Intel -= SupportCost; Stats.RecordIntel(-SupportCost); Stats.RecordPurchase(SupportName(item)); Audio.Cue(Audio.GameEvent.ShopOk);
    }

    // ---- the cache of the last mission ----
    /// Nothing can be bought any more: what lies there is supplies for whoever opens it, and it stays until somebody does.
    public bool CacheIsSupplies => SupportOn && Mode == GameMode.Campaign && _run != null && _run.Mission >= Run.MaxMissions;
    /// A march or a dash over the tile does not open it for somebody who has everything.
    static bool ShortOf(Unit u) => u.Weapon != null && u.Ammo < u.Weapon.Clip || u.Grenades < Upgrades.Grenades(u) || u.AbilityCd > 0 || Enumerable.Range(0, 2).Any(s => u.UsesIn(s) < Upgrades.ItemUses(u, s));
    /// What its flag says of the soldier in hand: a walk there that gives nothing is not asked for.
    public string SuppliesSay => Selected is { IsVip: false, Downed: false } u && !ShortOf(u) ? $"{u.Name} LACKS NOTHING" : "STEP ON IT";
    void Resupply(Unit u)
    {
        if (u.Weapon != null) u.Ammo = u.Weapon.Clip;
        u.Grenades = Math.Max(u.Grenades, Upgrades.Grenades(u)); int slot = u.ItemSlot; u.RefillItems(); u.ItemSlot = slot; u.AbilityCd = 0;
    }
}
