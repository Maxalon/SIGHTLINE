using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// NOBODY STANDS IN A DOORWAY FOR EVER. What 13 missions that ran into the autopilot's 51-turn cap had in common
// (docs/measurements/leftovers-2026-12): two rules of the game and three habits of the bots.
//
//   LEASHROOM   a freed captive steps out of the way of a soldier it has shut in, and slips past the squad into the
//               zone unless a watcher really covers it (one hostile on watch anywhere on the board used to stop it).
//   HOLDSEARCH  hostiles standing on the ground of a DEFEND look for the soldier who still contests it. They used to
//               watch the middle of the zone for ever while a soldier two tiles away sat behind a crate.
//   BOTUNSTICK  bots only: whoever stands in the zone makes room for those outside, a march that has come no closer
//               for three turns stops looking for cover, and a soldier shut in by friends waits instead of wandering.
//
// One restore flag each: SIGHTLINE_LEASHROOM=0, SIGHTLINE_HOLDSEARCH=0, SIGHTLINE_BOTUNSTICK=0.
public partial class Game
{
    public static bool LeashRoom = true, HoldSearch = true, BotUnstick = true;

    /// Can this unit walk to a free tile of the zone, with everybody else in the way as they stand? `ghost` is let through.
    bool WayOut(Unit u, Func<Unit, bool> ghost = null) => WayOutMap(u, ghost, out _) != null;

    (int x, int y)? WayOutMap(Unit u, Func<Unit, bool> ghost, out (int, int)[,] from, bool foes = true)
    {
        var wall = new HashSet<(int, int)>();
        foreach (var o in Players) if (o.Alive && o != u && o.CarriedBy == null && !(ghost != null && ghost(o))) wall.Add((o.X, o.Y));
        if (foes) foreach (var o in Enemies) if (o.Alive) wall.Add((o.X, o.Y));
        var cost = Grid.CostMap(u.X, u.Y, (x, y) => wall.Contains((x, y)), out from, 99999, CanTraverse(u));
        (int x, int y)? best = null; int bc = int.MaxValue;
        foreach (var t in EvacZone.OrderBy(t => t.x * 1000 + t.y))
            if (cost[t.x, t.y] is >= 0 and var c && c < bc && !IsOccupiedByOther(t.x, t.y, u)) { bc = c; best = t; }
        return best;
    }

    /// Does a hostile on watch really cover the zone? A shot there could stop the captive on somebody else's tile.
    bool ZoneWatched() => Enemies.Any(e => e.Alive && e.OnOverwatch && (!LeashRoom || e.Ammo > 0
        && EvacZone.Any(t => Util.TileDist(e.X, e.Y, t.x, t.y) <= e.Weapon.MaxRange && Grid.CanSee(e.X, e.Y, t.x, t.y))));

    /// The captive has followed a soldier into a dead end and is the cork in it. It takes the nearest quiet tile that opens
    /// the way. A hostile further on does not count as a wall: the soldier has to get out to deal with it. True when it moved.
    bool LeashMakesRoom()
    {
        if (!LeashRoom) return false;
        var shut = Players.FirstOrDefault(p => p.Alive && !p.Downed && !p.IsVip && !EvacZone.Contains((p.X, p.Y)) && Grid.Near(p.X, p.Y, Vip.X, Vip.Y, 1)
            && WayOutMap(p, null, out _, foes: false) == null && WayOutMap(p, o => o == Vip, out _, foes: false) != null);
        if (shut == null) return false;
        var cost = Grid.CostMap(Vip.X, Vip.Y, (x, y) => IsOccupiedByOther(x, y, Vip) || Grid.IsFire(x, y), out var from, Vip.MoveBudget);
        var foes = Enemies.Where(e => e.Alive && e.Active && e.Ammo > 0).ToList();
        var spots = new List<(float s, int x, int y)>();
        for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++)
        {
            if (cost[x, y] <= 0 || Grid.IsVent(x, y)) continue;
            float s = cost[x, y];
            if (foes.Any(e => Grid.HasLineOfSight(e.X, e.Y, x, y))) s += 8;
            if (Enemies.Any(e => e.Alive && !e.Active && Util.TileDist(x, y, e.X, e.Y) <= AlertRange + 1 && Grid.HasLineOfSight(x, y, e.X, e.Y))) s += 20;
            spots.Add((s, x, y));
        }
        int ox = Vip.X, oy = Vip.Y;
        foreach (var (_, x, y) in spots.OrderBy(t => t.s).ThenBy(t => t.x * 1000 + t.y).Take(40))
        {
            Vip.X = x; Vip.Y = y;
            bool open = WayOutMap(shut, null, out _, foes: false) != null;
            Vip.X = ox; Vip.Y = oy;
            if (open) { EnqueueLeashMove(from, x, y); return true; }
        }
        return false;
    }

    /// The tile of the zone a pod on the ground of a DEFEND has not looked at yet, the nearest first. Null when it sees all of it.
    (int x, int y)? UnseenGround(int pod, Unit e)
    {
        if (!HoldSearch || !PodSeesTile(pod, MainSite.Seat.x, MainSite.Seat.y)) return null;
        var reach = Grid.CostMap(e.X, e.Y, (x, y) => IsOccupiedByOther(x, y, e), out _, 99999);
        (int x, int y)? best = null; int bc = int.MaxValue;
        foreach (var t in HoldZone.OrderBy(t => t.x * 1000 + t.y))
        {
            if (PodSeesTile(pod, t.x, t.y)) continue;
            int c = reach[t.x, t.y];
            if (c < 0)                      // somebody stands there, or it is shut off: from beside it, then
                for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
                    if (Grid.InBounds(t.x + dx, t.y + dy) && reach[t.x + dx, t.y + dy] is >= 0 and var d && (c < 0 || d < c)) c = d;
            if (c >= 0 && c < bc) { bc = c; best = t; }
        }
        return best;
    }

    // ── the bots ───────────────────────────────────────────────────────────────────────────────

    readonly Dictionary<Unit, (int d, int turn)> _closest = new();      // the nearest a soldier has come to the zone, and when

    /// Late, and nobody known to be left: a scout who steps back to higher ground after every look looks at the same ground for ever.
    bool Pacing => BotUnstick && BotFog && _turnCount > 16;

    /// Three turns on the march without coming closer to the zone.
    bool Dawdling(Unit u, int gx, int gy)
    {
        if (!BotUnstick || !EvacZone.Contains((gx, gy))) return false;
        int d = GoalMap(EvacZone.First().x, EvacZone.First().y)[u.X, u.Y];
        if (d < 0) return false;
        if (!_closest.TryGetValue(u, out var c) || d < c.d) { _closest[u] = (d, _turnCount); return false; }
        return _turnCount - c.turn >= 3;
    }

    /// Someone outside has no way in because the squad stands in the entrance: step further inside.
    bool MakeRoom(Unit u)
    {
        if (!BotUnstick || u.ActionsLeft <= 0 || MoveCost == null || !EvacZone.Contains((u.X, u.Y))) return false;
        bool Inside(Unit p) => p.Team == Team.Player && EvacZone.Contains((p.X, p.Y));
        foreach (var o in Players)
        {
            if (!o.Alive || o.Downed || o.CarriedBy != null || Inside(o) || o == Vip && CaptiveLocked) continue;
            if (WayOut(o) || WayOutMap(o, Inside, out _) == null) continue;
            var far = Grid.CostMap(o.X, o.Y, (x, y) => Enemies.Any(e => e.Alive && e.X == x && e.Y == y), out _, 99999);
            var to = EvacZone.Where(t => MoveCost[t.x, t.y] > 0 && MoveCost[t.x, t.y] <= u.MoveBudget && far[t.x, t.y] > far[u.X, u.Y])
                             .OrderByDescending(t => far[t.x, t.y]).ThenBy(t => t.x * 1000 + t.y).ToList();
            if (to.Count == 0) continue;
            IssueMove(to[0].x, to[0].y);
            return true;
        }
        return false;
    }

    /// Friends are the only thing in the way: get as near as their backs allow, or stay. Null when that is not the case.
    bool? CloseUpBehind(Unit u, int gx, int gy, List<(int x, int y)> reachable)
    {
        if (!BotUnstick || !EvacZone.Contains((gx, gy))) return null;
        // the tile it was sent to is taken, but another one of the zone is free and has a way to it
        var free = WayOutMap(u, null, out _); if (free is { } f) (gx, gy) = f;
        var gd = Grid.CostMap(gx, gy, (x, y) => free != null ? IsOccupiedByOther(x, y, u) : Enemies.Any(e => e.Alive && e.X == x && e.Y == y), out _, 9999, CanTraverse(u), toward: true, toll: RouteToll);
        int here = gd[u.X, u.Y]; if (here < 0) return null;
        var near = reachable.Where(t => gd[t.x, t.y] >= 0 && gd[t.x, t.y] < here).OrderBy(t => gd[t.x, t.y]).ThenBy(t => t.x * 1000 + t.y).ToList();
        if (near.Count == 0) return false;
        IssueMove(near[0].x, near[0].y); return true;
    }
}
