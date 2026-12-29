using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE CAPTIVE FOLLOWS LIKE SOMEBODY WHO IS AFRAID. At the start of the squad's turn a freed captive (or a VIP) comes after the squad by
// itself (`LeashVip`). It used to weigh cover against distance and always went, and nothing on screen says that it will: it stopped beside
// a SIEGE, in front of the squad in a RAIDER's lane, and alone on the pad. Now it only goes where, as far as the squad knows,
//   * no hostile sees it, and the way there leads through no fire, vent, watched lane, strike zone or past a sleeper;
//   * it is no nearer to a hostile than the nearest soldier, and no nearer to the zone than the foremost;
//   * and into the zone after a soldier, not before.
// Else it stays, and says so in the log. A captive in a hostile's sight also steps back to get out of it. More than a move behind the last
// soldier it runs, two moves at once; and there, or after waiting for two turns, it comes although nowhere is safe, where they see it least,
// so that it never strands: alone at the back is no safe place either. A captive told to HUNKER stays where it is.
// SIGHTLINE_LEASHSAFE=0 restores the old walk.
//
// AN ORDER TO IT HOLDS. Moved by hand, or told to HUNKER, it waits there, also when soldiers are nearer to the zone: put behind a crate, it used to walk out on its own a
// turn later. It follows again once the nearest soldier is more than a move further off than they were at their nearest: the squad has gone on. The badge says which
// of the two it does. Two things are stronger: a soldier it shuts in (`LeashMakesRoom`), and WHOLE SQUAD, which takes it along. Bots never order it. SIGHTLINE_LEASHHOLD=0.
public partial class Game
{
    public static bool LeashSafe = true;
    const int LeashWaits = 2;

    public static bool LeashHold = true;
    bool _vipStays; int _vipNear;                               // told to wait where it is, and how near the nearest soldier has been since
    public bool VipWaits => _vipStays && Vip is { Alive: true } && !CaptiveLocked;

    int NearestSoldier(int x, int y)
    {
        var way = Grid.CostMap(x, y, null, out _, 99999);
        return Players.Where(p => p.Alive && !p.IsVip && !p.Downed && way[p.X, p.Y] >= 0).Select(p => way[p.X, p.Y]).DefaultIfEmpty(99999).Min();
    }
    /// The player has sent it to (x,y), or told it to keep down there.
    void VipOrdered(int x, int y)
    {
        _vipSentOn = true; if (!LeashHold || AutoPlay || Objective is not (Objective.Rescue or Objective.Escort)) return;
        if (!_vipStays) Stats.Log(_turnCount, (int)Team.Player, $"{Vip.Name} waits here until the squad has moved on");
        _vipStays = true; _vipNear = NearestSoldier(x, y);
        Fx.PopText(Util.TileCenter(x, y) + new System.Numerics.Vector2(0, -46), "WAITS HERE", Pal.VipGold, 16f);
    }
    /// The start of the squad's turn: does it still wait where it was told to?
    bool VipKeepsWaiting()
    {
        if (!_vipStays) return false;
        if (_orders.TryGetValue(Vip, out var o) && !o.Squad) return true;       // it is on its way on an order of its own
        int d = NearestSoldier(Vip.X, Vip.Y); if (d <= _vipNear + Vip.MoveBudget) { _vipNear = Math.Min(_vipNear, d); return true; }
        _vipStays = _vipSentOn = false;
        Stats.Log(_turnCount, (int)Team.Player, $"{Vip.Name} follows again: the squad has moved on");
        Fx.PopText(Vip.Pos + new System.Numerics.Vector2(0, -46), "FOLLOWS AGAIN", Pal.VipGold, 16f);
        return false;
    }

    int _vipWaits;                                              // turns it has wanted to follow and stayed
    readonly List<(int x, int y)> _vipSaw = new();              // where hostiles stood in sight when the squad's turn ended

    void LeashNote() { _vipSaw.Clear(); if (LeashSafe && Vip != null) foreach (var e in Enemies) if (Spotted(e)) _vipSaw.Add((e.X, e.Y)); }

    /// What the captive is afraid of, as far as the squad knows.
    sealed class Fear
    {
        public byte[,] Danger; public List<Unit> Known; public List<(int x, int y)> Gone;
        public int Front, Here; public bool InZone, Seen, Behind;        // `InZone`: a soldier is there, or a step from it; `Behind`: more than a move to the nearest
    }
    Fear Afraid(List<Unit> soldiers)
    {
        if (Vision.Enabled) { Vision.Stamp = _turnCount; Vision.Refresh(Grid, Players); RefreshContacts(); }
        var f = new Fear { Known = Enemies.Where(Spotted).ToList(), Here = DistToEvac(Vip.X, Vip.Y), Front = soldiers.Min(s => DistToEvac(s.X, s.Y)) };
        f.InZone = f.Front <= 1;
        var way = Grid.CostMap(Vip.X, Vip.Y, null, out _, 99999); f.Behind = !soldiers.Any(s => way[s.X, s.Y] >= 0 && way[s.X, s.Y] <= Vip.MoveBudget);
        // somebody who was there a moment ago and has gone where nobody looks is still about
        f.Gone = _vipSaw.Where(t => Vision.At(t.x, t.y) != Vision.Visible && !f.Known.Any(e => (e.X, e.Y) == t)).ToList();
        f.Danger = Dangers(Grid, f.Gone); f.Seen = Watched(f, Vip.X, Vip.Y);
        return f;
    }
    /// Does a known hostile see this tile? One who sleeps only as far as it would notice somebody, and nobody hidden.
    bool Watched(Fear f, int x, int y) => f.Gone.Any(t => Grid.CanSee(t.x, t.y, x, y))
        || f.Known.Any(e => Grid.CanSee(e.X, e.Y, x, y) && (e.Active || !SquadConcealed && Util.TileDist(e.X, e.Y, x, y) <= SightRange));
    /// Nearer to a hostile than every soldier, and than it is now.
    bool Foremost(Fear f, List<Unit> soldiers, int x, int y)
    {
        bool To(int ex, int ey) { float d = Util.TileDist(ex, ey, x, y); return d < Util.TileDist(ex, ey, Vip.X, Vip.Y) && !soldiers.Any(s => Util.TileDist(ex, ey, s.X, s.Y) <= d); }
        return f.Known.Any(e => To(e.X, e.Y)) || f.Gone.Any(t => To(t.x, t.y));
    }
    bool Dares(Fear f, List<Unit> soldiers, int x, int y) =>
        Vision.At(x, y) != Vision.Unseen && !Watched(f, x, y) && !Foremost(f, soldiers, x, y) && DistToEvac(x, y) >= Math.Min(f.Front, f.Here);

    int SideCovers(Grid k, int x, int y)
    {
        int best = 0;
        for (int i = 0; i < 4; i++)
        {
            int nx = x + (i == 0 ? 1 : i == 1 ? -1 : 0), ny = y + (i == 2 ? 1 : i == 3 ? -1 : 0), c = Edges.CoverLevel(k.EdgeBetween(x, y, nx, ny));
            if (k.InBounds(nx, ny)) c = k.SideCover(x, y, nx, ny, c);
            best = Math.Max(best, c);
        }
        return best;
    }

    /// It wanted to follow and there is nowhere safe. True: it stays this turn.
    bool WaitsBehind(Fear f)
    {
        if (f.Behind || ++_vipWaits > LeashWaits) return false;
        Stats.Log(_turnCount, (int)Team.Player, $"{Vip.Name} stays behind: no safe way to follow");
        Fx.PopText(Vip.Pos + new System.Numerics.Vector2(0, -30), "STAYS BACK", Pal.VipGold, 16f);
        LeashCount(null); return true;
    }

    /// Telemetry: how a walk nobody ordered ends, and what the squad knew then. `path` null: it stayed.
    void LeashCount(List<(int x, int y)> path)
    {
        if (!FightOn) return;
        var l = _ft.Leash; if (path == null || path.Count == 0) { l[0]++; return; }
        var (x, y) = path[^1]; var men = Players.Where(p => p.Alive && !p.IsVip && !p.Downed).ToList(); var known = Enemies.Where(Spotted).ToList();
        l[1]++;
        bool zone = EvacZone.Contains((x, y));
        if (known.Any(e => e.Active && Grid.CanSee(e.X, e.Y, x, y))) l[zone ? 5 : 2]++;
        var first = known.Where(e => Util.TileDist(e.X, e.Y, x, y) is var d && d <= 20 && !men.Any(s => Util.TileDist(e.X, e.Y, s.X, s.Y) <= d)).ToList();
        if (!zone && first.Count > 0) l[3]++;
        if (!zone && first.Any(e => Util.TileDist(e.X, e.Y, x, y) < Util.TileDist(e.X, e.Y, Vip.X, Vip.Y))) l[6]++;
        var near = Grid.CostMap(x, y, (i, j) => IsOccupiedByOther(i, j, Vip), out _, 3);
        if (!zone && SideCovers(Grid, x, y) == 0)
            for (int i = Math.Max(0, x - 1); i <= Math.Min(Grid.AW - 1, x + 1); i++) for (int j = Math.Max(0, y - 1); j <= Math.Min(Grid.H - 1, y + 1); j++) if (near[i, j] > 0 && SideCovers(Grid, i, j) > 0) { l[4]++; return; }
    }
}
