using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// WHAT A WATCH IS WORTH TO THE SEARCH PLAYER. It used to be a flat 1.6 points from every tile with a hostile in reach, a third
// of a snap shot, whatever the watcher could see and whatever he had learnt: so he only watched when he had nothing better.
//
// Now every known hostile gets the way it would walk to the nearest soldier, and a watch is worth the shot at the first tile
// of that way it covers, times the chance that the hostile comes. All of it is what a player can see: the list holds only
// hostiles the scan shows and ghosts where one was last seen (FogSmartStep). Wide or one lane, whichever is worth more.
//
// SIGHTLINE_BOTWATCH=0 restores the flat price; any other number scales the new one. SIGHTLINE_WATCHLOG=1 prints how many
// of the watches fired against how many should have.
public partial class Game
{
    public static float BotWatch = 1f;

    readonly Dictionary<Unit, List<(int x, int y, float p)>> _approach = new();      // the way each hostile would come, and how likely

    /// Once a step, before anything is priced: pricing moves pieces about.
    void PriceApproaches()
    {
        _approach.Clear();
        if (BotWatch <= 0) return;
        var squad = Players.Where(p => p.Alive && !p.Downed && p.CarriedBy == null).ToList(); if (squad.Count == 0) return;
        foreach (var e in Enemies)
        {
            if (!e.Alive || !e.Active || e.Mobility <= 0 || e.Routed > 0) continue;
            if (RopeHolds(e) && RopeShown(e.Rope.Value.x, e.Rope.Value.y) && BotRope != BotWay.Ignore) { _approach[e] = new() { (e.Rope.Value.x, e.Rope.Value.y, 0.95f) }; continue; }      // it is written on the window
            var cost = Grid.CostMap(e.X, e.Y, null, out var from, 99999, CanTraverse(e));
            var to = squad.Where(p => cost[p.X, p.Y] > 0).OrderBy(p => cost[p.X, p.Y]).ThenBy(p => Players.IndexOf(p)).FirstOrDefault(); if (to == null) continue;
            // one that already has a shot often stays for it, and a rifle stops when it has one
            bool contact = squad.Any(p => Util.TileDist(e.X, e.Y, p.X, p.Y) <= e.Weapon.MaxRange && Grid.CanSee(e.X, e.Y, p.X, p.Y));
            float come = (contact ? 0.45f : 0.85f) * (Ai.HoldsDistance(e) ? 0.5f : 1f) * (e.Pinned > 0 ? 0.5f : 1f);
            var way = new List<(int, int, float)>();
            foreach (var (x, y) in Grid.ReconstructPath(from, e.X, e.Y, to.X, to.Y))
            {
                if ((x, y) == (e.X, e.Y) || (x, y) == (to.X, to.Y)) continue;
                int c = cost[x, y]; if (c > e.MoveBudget * 2) break;
                way.Add((x, y, come * (c <= e.MoveBudget ? 1f : contact ? 0.3f : 0.6f)));
            }
            if (way.Count > 0) _approach[e] = way;
        }
    }

    readonly List<(float p, float s, float kill)> _lanes = new();

    /// A watch by `u` standing on (x,y): wide when (dx,dy) is nothing, else one lane. Up to `shots` reactions, `mod` aim on each.
    float WatchValue(Unit u, int x, int y, int dx, int dy, int shots, int mod, int again = 0)
    {
        int ox = u.X, oy = u.Y; bool react = u.ReactedThisTurn; bool wide = dx == 0 && dy == 0;
        bool brace = VerbMerge && u.HasUp(UpId.Brace), full = brace && Combat.BraceFullDamage(u), volley = HasBoon(UpIds.Volley) && _volleys < VolleyCap;
        _lanes.Clear(); u.X = x; u.Y = y; u.ReactedThisTurn = true;       // upgrades that only count on a reaction
        int aim = mod + Upgrades.Sum(u, Stat.ReactAim);
        foreach (var (e, way) in _approach)
        {
            if (!e.Alive || Warded(e) || Util.TileDist(x, y, e.X, e.Y) > u.Weapon.MaxRange + e.Mobility * 2) continue;
            foreach (var (tx, ty, p) in way)
            {
                if (Util.TileDist(x, y, tx, ty) > u.Weapon.MaxRange || !wide && !InConeDir(x, y, dx, dy, tx, ty) || !Grid.CanSee(x, y, tx, ty)) continue;
                int ex = e.X, ey = e.Y; e.X = tx; e.Y = ty;
                var o = SmartOdds(u, x, y, e); float hit = Util.Clamp(o.HitChance + aim, 1, 99) / 100f;
                float s = SearchShotValue(u, x, y, e, false, aim) * (brace && !full ? 0.5f : 1f);
                if (brace) s += hit * WExposure * StopWorth(e);
                if (volley) s += Players.Where(m => m != u && m.Alive && !m.Downed && !m.IsVip && m.Ammo > 0 && Util.TileDist(m.X, m.Y, tx, ty) <= m.Weapon.MaxRange && Grid.CanSee(m.X, m.Y, tx, ty))
                                         .Select(m => SearchShotValue(m, m.X, m.Y, e, false)).DefaultIfEmpty(0).Max();
                float kill = e.Hp <= o.DmgMinEff ? hit : e.Hp <= o.DmgMaxEff ? hit * 0.55f : 0f;
                e.X = ex; e.Y = ey;
                float q = p * 0.8f;                                      // it may come another way
                foreach (var m in Players) if (m != u && m.Alive && m.OnOverwatch && WatchCovers(m, tx, ty)) q *= 0.75f;      // somebody else may stop it first
                for (int k = 0; k <= again; k++) { _lanes.Add((q, s, kill)); q *= 0.6f; }
                break;
            }
        }
        u.X = ox; u.Y = oy; u.ReactedThisTurn = react;
        if (_lanes.Count == 0) return 0;
        shots = Math.Min(shots, u.Ammo);
        if (shots > 1) return BotWatch * _lanes.Select(l => l.p * l.s).OrderByDescending(v => v).Take(shots).Sum();
        // one shot, at whoever comes first
        float none = 1, sum = 0, all = 0, kills = 0;
        foreach (var (p, s, kill) in _lanes) { none *= 1 - p; sum += p * s; all += p; kills += p * kill; }
        float v1 = (1 - none) * sum / all;
        if (!wide && u.Ammo > 1 && _run != null && _run.Doctrines.Contains(UpId.Reclaimer)) v1 += kills / all * v1 * MathF.Max(0, 1 - 1 / MathF.Max(1, all));      // a kill in the lane arms it again
        return BotWatch * v1;
    }

    /// What it saves the squad when `e` loses the rest of its turn: its best shot at a soldier from where it is stopped.
    float StopWorth(Unit e)
    {
        float best = 0;
        foreach (var p in Players)
            if (p.Alive && !p.Downed && Util.TileDist(e.X, e.Y, p.X, p.Y) <= e.Weapon.MaxRange + e.Mobility)
                best = MathF.Max(best, Combat.ExpectedDamage(p, Combat.ComputeOdds(Grid, e, p)));
        return best * 0.7f;
    }

    /// The better of a wide watch and one lane from (x,y), and which way the lane looks.
    float BestWatch(Unit u, int x, int y, out int dx, out int dy)
    {
        dx = dy = 0; float best = WatchValue(u, x, y, 0, 0, 1, -10);
        if (best <= 0) return 0;
        var seen = new HashSet<(int, int)>();
        foreach (var way in _approach.Values)
        {
            var (tx, ty, p) = way.FirstOrDefault(t => Util.TileDist(x, y, t.x, t.y) <= u.Weapon.MaxRange && Grid.CanSee(x, y, t.x, t.y));
            if (p <= 0) continue;
            int lx = Math.Sign(Atlas.Dx(x, tx)) * (Math.Abs(Atlas.Dx(x, tx)) * 2 >= Math.Abs(ty - y) ? 1 : 0), ly = Math.Sign(ty - y) * (Math.Abs(ty - y) * 2 >= Math.Abs(Atlas.Dx(x, tx)) ? 1 : 0);
            if ((lx, ly) == (0, 0) || !seen.Add((lx, ly))) continue;         // eight ways to look
            float v = WatchValue(u, x, y, lx, ly, 1, -10 + Combat.FocusOwAim);
            if (v > best) { best = v; dx = lx; dy = ly; }
        }
        return best;
    }

    /// Up goes the watch the price was for. False when there is nothing to watch, and the old routine decides.
    bool SearchWatch(Unit u)
    {
        if (BotWatch <= 0 || BestWatch(u, u.X, u.Y, out int dx, out int dy) <= 0) return false;
        Selected = u; _logNext = true;
        if (dx == 0 && dy == 0) DoOverwatch(); else IssueFocusWatch(u, dx, dy);
        _logNext = false; return true;
    }

    // ---- SIGHTLINE_WATCHLOG ----
    public static bool WatchLog; static int _watchSet, _watchFired, _watchHit;
    bool _logNext; readonly Dictionary<Unit, (float hoped, bool near)> _logged = new();
    void LogWatch(Unit u)
    {
        if (!WatchLog || u.Team != Team.Player) return;
        _watchSet++; if (!_logNext) return;
        float none = 1; bool contact = false;
        foreach (var (e, way) in _approach)
            foreach (var (tx, ty, p) in way) if (WatchCovers(u, tx, ty)) { none *= 1 - 0.8f * p; contact |= p < 0.6f; break; }
        int b = Math.Min(4, (int)((1 - none) * 5)); _watchBins[b, 0]++; _logged[u] = (b, contact);
    }
    static readonly int[,] _watchBins = new int[5, 2];
    void LogReaction(Unit w, bool hit)
    {
        if (!WatchLog || w.Team != Team.Player) return;
        _watchFired++; if (hit) _watchHit++;
        if (_logged.Remove(w, out var l)) _watchBins[(int)l.hoped, 1]++;
    }
    public static string WatchReport() => $"WATCHLOG: {_watchSet} watches, {_watchFired} fired ({100.0 * _watchFired / Math.Max(1, _watchSet):0}%), {_watchHit} hit; hoped/fired: "
        + string.Join("  ", Enumerable.Range(0, 5).Select(b => $"{b * 20}-{b * 20 + 20}%: {_watchBins[b, 1]}/{_watchBins[b, 0]}"));
}
