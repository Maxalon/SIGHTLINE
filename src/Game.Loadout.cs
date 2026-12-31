using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE LOADOUT: who carries what. A bought piece asks for its soldier here, and between missions anything can be
// moved for free. Nothing moves until it is put down: `Hand` only remembers where the piece in hand comes from.
public partial class Game
{
    /// The piece in hand: one shop row, one of the stores, or one slot of one soldier.
    public sealed class HandPiece { public int Shop = -1, Store = -1; public Unit From; public GearSlot Slot; public UpId Id; }
    public HandPiece Hand;

    // ---- shop rows that are gear ----
    public static readonly int UtilBase = PrepItem + 1;
    static readonly UpId[] ShopUtils = { UpId.Frag, UpId.Smoke, UpId.Flash, UpId.Incendiary, UpId.Barricade };
    static readonly UpId[] ShopMods = { UpId.IncRounds, UpId.Tracer };       // after the utilities: a row's number is part of a barracks save
    public static int ShopRows => Gear.Slots ? UtilBase + ShopUtils.Length + ShopMods.Length : UtilBase;
    /// The piece a shop row sells, None for treatment, training and counter-prep.
    public static UpId GearOf(int item)
    {
        if (!Gear.Slots) return UpId.None;
        if (IsModItem(item)) return UpIds.Of(ModForItem(item));
        if (item >= UtilBase && item < UtilBase + ShopUtils.Length) return ShopUtils[item - UtilBase];
        if (item >= UtilBase + ShopUtils.Length && item < ShopRows) return ShopMods[item - UtilBase - ShopUtils.Length];
        return item switch { 1 => UpId.StimRig, 3 => UpId.UtilityRig, 4 => UpId.Plating, _ => UpId.None };
    }
    /// Rows the player gives to somebody: all but the counter-prep.
    public static bool AsksWho(int item) => Gear.Slots && item is not (ScoutItem or LoadsItem) && item != PrepItem;

    IEnumerable<Unit> Crew => _run.Squad.Where(u => !u.IsVip && u.Alive);
    /// Can this shop row go to that soldier (gear: to any slot)?
    public bool ShopTakes(int item, Unit u)
    {
        if (GearOf(item) is var id && id != UpId.None) return Gear.All.Any(s => Gear.Takes(u, s, id));
        return item switch { 0 => u.Hp < u.MaxHp || u.Wound > 0, 2 => _run.BonusPerkCandidates().Contains(u), _ => false };
    }

    /// What treatment does to who goes, for the row they are chosen from: a place somebody treated a moment ago loses again is paid for twice. Null: nothing.
    public (string say, bool bad)? TreatSays(Unit u)
    {
        if (!WoundRules || !u.Benched || u.Wound == 0) return null;
        var (goes, gone, next) = _run.IfTreated(u); int cap = _run.NextDeployCap;
        if (!goes) return ($"Rests all the same: {cap} go, and {cap} others come first", true);
        bool twice = gone != null && _run.Report.Any(l => l.StartsWith(gone.Name + " field-treated"));
        return ((gone == null ? "Takes a place in the squad" : $"Takes the place of {gone.Name}{(twice ? ", whom you have just treated" : "")}") + (next == null ? "" : $", but {next.Name} comes first once treated"), twice || next != null);
    }

    /// Pay for a row and give it to `u`. Gear goes into `slot`, and what was there into the stores.
    public bool BuyFor(int item, Unit u, GearSlot slot = GearSlot.ModA)
    {
        var id = GearOf(item);
        if (u == null || !CanBuy(item) || _run.Intel < CostFor(item, u) || !(id == UpId.None ? ShopTakes(item, u) : Gear.Takes(u, slot, id)))
        { Audio.Cue(Audio.GameEvent.ShopNo); return false; }
        int cost = ShopCostAt(item);
        if (id != UpId.None)
        {
            Fit(u, slot, id);
            _run.Report.Add($"{u.Name} fitted {Upgrades.Of(id).Name}");
            _shopOfferCache?.Remove(item);            // one of each in a slate: the next one is another barracks away
        }
        else if (item == 0)
        {
            cost = CostFor(0, u);
            int amt = u.MaxHp - u.Hp; bool cured = u.Wound > 0;
            u.Hp = u.MaxHp; u.Wound = 0;
            _run.Report.Add($"{u.Name} field-treated  (+{amt} HP{(cured ? ", wound cured" : "")})");
            if (cured && WoundRules)
            {
                _run.Report.RemoveAll(l => l.StartsWith(u.Name + " rests next mission"));
                bool sat = u.Benched; var gone = _run.Seat(u);
                if (gone != null) _run.Report.RemoveAll(l => l.StartsWith(gone.Name + " takes the place of") || l.StartsWith(gone.Name + " takes a place"));       // treated a moment ago, and out again: the debrief said it was in
                if (sat && !u.Benched) _run.Report.Add(gone == null ? $"{u.Name} takes a place in the squad" : $"{u.Name} takes the place of {gone.Name}");
            }
        }
        else if (!_run.TryQueueBonusPerk("requisition", u)) { Audio.Cue(Audio.GameEvent.ShopNo); return false; }
        _run.Intel -= cost;
        Stats.RecordIntel(-cost);
        Stats.RecordPurchase(ShopNameAt(item));
        Audio.Cue(Audio.GameEvent.ShopOk);
        return true;
    }
    void Fit(Unit u, GearSlot s, UpId id) { var old = Gear.Put(u, s, id); if (old != UpId.None) _run.Stores.Add(old); }

    // ---- moving pieces ----
    public bool HandTakes(Unit u, GearSlot s)
    {
        if (Hand == null || (Hand.From == u && Hand.Slot == s)) return false;
        if (Hand.From == u && Gear.KindOf(Hand.Slot) == Gear.KindOf(s)) return Gear.KindOf(s) == UpKind.Utility && u.Rank >= Gear.RankFor(s);   // swap the two pockets
        return Gear.Takes(u, s, Hand.Id);
    }

    /// Put the piece in hand down in a slot. Straight from another soldier it trades places where it can.
    public bool PutDown(Unit u, GearSlot s)
    {
        if (!HandTakes(u, s)) return false;
        var h = Hand; Hand = null;
        if (h.Shop >= 0) { bool ok = BuyFor(h.Shop, u, s); ArmoryMode = false; return ok; }
        if (h.Store >= 0) { _run.Stores.RemoveAt(h.Store); Fit(u, s, h.Id); }
        else if (h.From == u) (u.UtilGear[0], u.UtilGear[1]) = (u.UtilGear[1], u.UtilGear[0]);
        else
        {
            Gear.Put(h.From, h.Slot, UpId.None);
            var old = Gear.Put(u, s, h.Id);
            if (old != UpId.None && Gear.Takes(h.From, h.Slot, old)) Gear.Put(h.From, h.Slot, old);
            else if (old != UpId.None) _run.Stores.Add(old);
        }
        Audio.Cue(Audio.GameEvent.ShopOk);
        return true;
    }
    public void PutInStores()
    {
        if (Hand?.From == null) return;
        _run.Stores.Add(Gear.Put(Hand.From, Hand.Slot, UpId.None));
        Hand = null; Audio.Play("select");
    }
    public void TakeFromStores(int i)
    {
        if (i < 0 || i >= _run.Stores.Count) return;
        Hand = Hand?.Store == i ? null : new HandPiece { Store = i, Id = _run.Stores[i] };
        Audio.Play("select");
    }
    public void PickUp(Unit u, GearSlot s)
    {
        if (Gear.At(u, s) == UpId.None) return;
        if (!Gear.CanTakeOff(u, s)) { LoadoutNote = $"{u.Name} is too badly hurt to give up the {Upgrades.Of(Gear.At(u, s)).Name}"; Audio.Cue(Audio.GameEvent.ShopNo); return; }
        Hand = new HandPiece { From = u, Slot = s, Id = Gear.At(u, s) };
        Audio.Play("select");
    }
    public string LoadoutNote;

    /// Buying a row: gear, treatment and training ask who it is for.
    void StartPurchase(int item)
    {
        if (!AsksWho(item)) { DoPurchase(item); return; }
        if (!CanBuy(item)) { Audio.Cue(Audio.GameEvent.ShopNo); return; }
        // the training screen has everybody on it with the perks they would get, so the shop does not ask first
        if (item == 2 && Run.BonusPerkPick && Crew.Where(u => ShopTakes(item, u)).OrderBy(u => u.Benched).FirstOrDefault() is { } any && _run.Intel >= CostFor(item, any)) { BuyFor(item, any); return; }
        ArmoryMode = true; ArmorySoldier = null; LoadoutNote = null;
        Hand = new HandPiece { Shop = item, Id = GearOf(item) };
        Audio.Play("select");
    }

    /// Escape in the loadout: put the piece back, then leave. True = it did something.
    bool LoadoutBack()
    {
        if (Hand != null) { bool shop = Hand.Shop >= 0; Hand = null; if (shop) ArmoryMode = false; Audio.Play("select"); return true; }
        return false;
    }

    /// A click on the loadout board.
    void ClickLoadout(System.Numerics.Vector2 m)
    {
        LoadoutNote = null;
        bool On(Raylib_cs.Rectangle r) => Raylib_cs.Raylib.CheckCollisionPointRec(m, r);
        foreach (var (r, u) in Hud.LoadoutRows)
            if (Hand is { Shop: >= 0, Id: UpId.None } && On(r))
            {
                int item = Hand.Shop;
                if (ShopTakes(item, u) && _run.Intel >= CostFor(item, u)) { Hand = null; ArmoryMode = false; BuyFor(item, u); } else Audio.Cue(Audio.GameEvent.ShopNo);
                return;
            }
        foreach (var (r, u, s) in Hud.LoadoutCells)
            if (On(r))
            {
                if (Hand == null) { PickUp(u, s); return; }
                if (Hand.From == u && Hand.Slot == s) { Hand = null; Audio.Play("select"); return; }
                if (!PutDown(u, s)) Audio.Cue(Audio.GameEvent.ShopNo);
                return;
            }
        if (Hand == null) foreach (var (r, u) in Hud.LoadoutGuns) if (On(r)) { ArmorySoldier = u; Audio.Play("select"); return; }
        for (int i = 0; i < Hud.LoadoutStores.Count; i++) if (On(Hud.LoadoutStores[i]) && Hand?.From == null && !(Hand?.Shop >= 0)) { TakeFromStores(i); return; }
        if (On(Hud.LoadoutStoreBox)) PutInStores();
    }

    // ---- what the bots give to whom ----
    bool ShopByDice => BuildPolicy == "random" || ByDice.Contains("shop");
    static float GearValue(UpId id) => id switch
    {
        UpId.IncRounds => 5f, UpId.Tracer => 4f,
        UpId.HollowPoint or UpId.Scope => 7f, UpId.Stabilizer => 6f, UpId.ExtendedMag or UpId.Bipod => 5f, UpId.Suppressor => 3f,
        UpId.Plating => 6f, UpId.StimRig => 5f, UpId.UtilityRig => 4f,
        UpId.Frag => 6f, UpId.Incendiary => 4f, UpId.Flash => 3.5f, UpId.Smoke => 3f, UpId.Barricade => 2f,
        _ => 0f,
    };
    float GearFit(Unit u, UpId id) => id == UpId.None ? 0f
        : GearValue(id) + (BuildPolicy == "focus" ? TagW * SharedTags(TagWeights(u), Upgrades.Of(id).Tags) + SynGain(id, u) + LineGain(id, u) + Planned(id) : 0f);

    /// Who gets `id` and where. `gain` is how much better the slot becomes, by this policy's own lights.
    (Unit u, GearSlot s, float gain) BotRecipient(UpId id)
    {
        var all = new List<(Unit u, GearSlot s)>();
        foreach (var u in Crew) foreach (var s in Gear.All) if (Gear.Takes(u, s, id)) all.Add((u, s));
        if (ShopByDice)
        {
            all.RemoveAll(c => Gear.At(c.u, c.s) != UpId.None);
            if (all.Count == 0) return default;
            var (u, s) = all[BuildRoll(all.Count)];
            return (u, s, GearValue(id));
        }
        (Unit u, GearSlot s, float gain) best = default;
        foreach (var (u, s) in all)
        {
            float g = GearFit(u, id) - GearFit(u, Gear.Worn(u, s));
            float v = g + (u.Benched ? 0f : 1.5f) + u.Rank * 0.2f + (Fed(u) ? 100f : 0f);       // the ones who go, and who will last
            if (best.u == null || v > best.gain + (best.u.Benched ? 0f : 1.5f) + best.u.Rank * 0.2f + (Fed(best.u) ? 100f : 0f)) best = (u, s, g);
        }
        return best;
    }

    bool BotWants(int item) => item == ScoutItem ? false : GearOf(item) is var id && id == UpId.None ? BotPatient(item) != null : BotRecipient(id) is { u: not null, gain: > 1f };
    Unit BotPatient(int item)
    {
        if (!AsksWho(item)) return Crew.FirstOrDefault();
        var can = Crew.Where(u => ShopTakes(item, u)).ToList();
        if (can.Count == 0) return null;
        if (item == 0) return WoundRules ? BotNeedsTreated(can) : can.OrderByDescending(u => u.Wound).ThenBy(u => u.Hp).First();
        return ShopByDice ? can[BuildRoll(can.Count)] : can.OrderByDescending(u => u.Rank).ThenByDescending(u => u.Kills).First();
    }
    void BotBuy(int item)
    {
        if (!AsksWho(item)) { DoPurchase(item); return; }
        if (GearOf(item) is var id && id != UpId.None) { var (u, s, _) = BotRecipient(id); BuyFor(item, u, s); }
        else BuyFor(item, BotPatient(item));
    }

    /// The stores do no good lying there.
    void BotDressSquad()
    {
        if (!Gear.Slots || BuildPolicy == "none") return;
        for (int guard = 0; guard < 24; guard++)
        {
            int at = -1; (Unit u, GearSlot s, float gain) to = default;
            for (int i = 0; i < _run.Stores.Count; i++)
                if (BotRecipient(_run.Stores[i]) is { u: not null, gain: > 0.5f } r && r.gain > to.gain) { at = i; to = r; }
            if (at < 0) return;
            var id = _run.Stores[at]; _run.Stores.RemoveAt(at); Fit(to.u, to.s, id);
        }
    }
}
