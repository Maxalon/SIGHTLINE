using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Sightline;

public partial class Game
{
    /// Harness hook (screenshot only). SIGHTLINE_SYNSHOT=<what>[:<frames>]: an offer screen (perk, spec, fork, medfork, grdfork = with GUARDIAN learned before, boon, shop) with a
    /// started synergy on it, or a payoff on the board, given <frames> before the picture: fire, pack, relay, box, volley, vanish; aim = PACK HUNT and KILL BOX on the aim card, line = the same shot by a specialist; perk:line and boon:line = a card that makes one.
    public void DebugSynergyOffer(string what, bool line = false, bool half = false, bool hold = false)
    {
        var squad = _run.Squad; Unit Of(string cls) { var u = squad.Find(p => p.Cls == cls) ?? squad[0]; u.Cls = cls; return u; }
        foreach (var p in squad) p.Rank = Math.Max(p.Rank, 4);
        _run.Doctrines.Clear();
        if (what == "shop") { DebugShop(); _run.Doctrines.AddRange(new[] { UpId.PackHunt, UpId.Wildfire }); var o = ShopOffer(); o[^1] = UtilBase + ShopUtils.Length; o[^2] = UtilBase + ShopUtils.Length + 1; return; }
        _run.Mission = 2; _run.DebriefSurvivors(); _run.PendingPerks.Clear(); _run.PendingSpecs.Clear(); _run.BoonOffer.Clear(); _shopDone = true;
        var a = Of(what == "perk" ? "SHARPSHOOTER" : what == "medfork" ? "CORPSMAN" : what == "grdfork" ? "SHARPSHOOTER" : "RANGER"); a.Ups.RemoveAll(i => Synergy.Knows(i));
        if (what == "perk") { _run.Doctrines.AddRange(new[] { UpId.PackHunt, UpId.Wildfire }); a.Ups.Add(UpId.Shadow); squad.First(p => p != a).Ups.Add(UpId.Tracer); _run.PendingPerks.Add(new PerkOffer { Unit = a, A = UpIds.Relay, B = UpIds.Vanish, C = Perk.Marksman, HasC = true }); }
        if (what == "spec") { _run.Doctrines.Add(UpId.Volley); _run.Doctrines.Add(UpId.Fervor); _run.PendingSpecs.Add(new SpecOffer { Unit = a, VA = UpId.Flush, VB = UpId.Shadow }); }
        if (what == "grdfork") a.Perks.Add(Perk.Guardian);
        if (what is "fork" or "medfork" or "grdfork") { a.Spec = Spec.None; var two = SpecDef.OptionsFor(a.Cls); _run.PendingSpecs.Add(new SpecOffer { Unit = a, A = two[0], B = two[1] }); }
        if (what == "boon") { a.Ups.Add(UpId.IncRounds); a.Ups.Add(UpId.LeadStorm); Of("GUNNER"); Of("SHARPSHOOTER"); _run.BoonOffer.AddRange(new[] { UpIds.PackHunt, UpIds.Wildfire, UpIds.KillBox }); }
        // ...:line = the soldier in question is one piece short of a specialist
        if (line && _run.PendingPerks.Count > 0) { _run.PendingPerks[0].Unit.Ups.Clear(); _run.PendingPerks[0].Unit.Ups.AddRange(new[] { UpId.HollowPoint, UpId.Adrenal, UpId.Executioner }); }
        if (line && _run.BoonOffer.Count > 0) { a.Ups.Clear(); a.Ups.AddRange(new[] { UpId.HollowPoint, UpId.Adrenal, UpId.Vanish }); _run.BoonOffer[1] = Boon.Executioners; }
        // ...:half = one KILL piece under three KILL doctrines, and the fourth on offer: doctrines are at most half of a line
        if (half) { _run.Doctrines.AddRange(new[] { UpId.Adrenaline, UpId.Grenadier, UpId.Reclaimer }); foreach (var p in squad) p.Ups.Clear(); a.Ups.Add(UpId.HollowPoint); if (_run.BoonOffer.Count > 0) _run.BoonOffer[1] = Boon.Executioners; else if (_run.PendingPerks.Count > 0) _run.PendingPerks[0].C = Perk.Executioner; }
        // ...:hold = the cards that count for WATCH and ARMOR (Upgrades.SetLines), each to a soldier who has something of that line
        if (hold)
        {
            foreach (var p in squad) p.Ups.Clear();
            var g = Of("GUNNER"); g.Ups.AddRange(new[] { UpId.Reflexes, UpId.Guardian, UpId.ExtendedMag }); squad.First(p => p != g).Ups.AddRange(new[] { UpId.Hardened, UpId.Tank, UpId.StimRig });
            if (_run.BoonOffer.Count > 0) { _run.BoonOffer.Clear(); _run.BoonOffer.AddRange(new[] { Boon.Venom, Boon.Scavenger, Boon.Pyromaniacs }); }
            else if (_run.PendingPerks.Count > 0) _run.PendingPerks[0] = new PerkOffer { Unit = g, A = UpIds.LeadStorm, B = Perk.Breaker, C = Perk.Executioner, HasC = true };
            else if (_run.PendingSpecs.Count > 0) { g.Spec = Spec.None; _run.PendingSpecs[0] = new SpecOffer { Unit = g, A = SpecDef.OptionsFor("GUNNER")[0], B = SpecDef.OptionsFor("GUNNER")[1] }; }
        }
        Phase = Phase.Barracks;
    }

    public void DebugSynergyBoard(string what)
    {
        DebugArm("flush:4"); ClearModes();
        // line = aim, with a KILL specialist on the trigger
        if (what == "line") { Selected.Ups.AddRange(new[] { UpIds.Of(Perk.Executioner), UpId.Vanish, UpId.Adrenal }); Gear.Put(Selected, GearSlot.ModA, UpId.HollowPoint); what = "aim"; }
        var u = Selected; var mates = Players.Where(p => p.Alive && !p.IsVip && p != u).ToList(); var foes = Enemies.Where(e => e.Alive).ToList(); var f = foes[0]; var next = foes[1];
        _run.Doctrines.Clear(); _run.Doctrines.AddRange(new[] { UpId.Wildfire, UpId.PackHunt, UpId.KillBox, UpId.Volley }); Combat.RefreshRunBoons(_run.ActiveBoons);
        (f.X, f.Y) = (u.X + 4, u.Y); (next.X, next.Y) = (u.X + 5, u.Y + 1); foreach (var e in new[] { f, next }) { e.MaxHp = e.Hp = 9; e.SyncPos(); }
        if (what is "pack" or "relay") { f.Marked = true; foreach (var m in mates) XpTouch(m, f); }
        if (what == "pack") { f.Hp = 1; foreach (var m in mates) m.ActionsLeft = 0; }
        if (what is "box" or "aim") { f.Pinned = 1; Grid.Tiles[f.X - 1, f.Y] = TileType.LowCover; Grid.ResetCoverHp(); }
        if (what == "fire") { f.Hp = 1; f.AddStatus(StatusKind.Burning, 1); }
        if (what == "relay") { f.Hp = 1; mates[0].Ups.Add(UpId.Relay); }
        if (what == "vanish") { f.Hp = 1; u.Ups.Add(UpId.Vanish); u.FiredFromConcealment = true; }
        foreach (var e in foes.Skip(2)) { e.X = Math.Min(Grid.W - 1, u.X + 8); e.SyncPos(); }
        Vision.Refresh(Grid, Players); RefreshContacts(); RecomputeMoveCost();
        if (what == "aim") { KbCursor = true; CurX = HoverX = f.X; CurY = HoverY = f.Y; HoverValid = true; return; }
        ShotResult r; int n = 0; do r = Combat.Resolve(Grid, u, f, 60); while (!r.Hit && n++ < 200);
        if (what == "vanish") r.Odds.Ambush = true;
        if (what == "volley") { r.Damage = 2; foreach (var m in mates) m.Aim = 300; }
        Enqueue(new ShotAnim(u, f, r, what == "volley"), Team.Player);
    }
}
