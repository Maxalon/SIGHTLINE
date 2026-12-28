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
//   KEEPLOOKING hostiles who know of nobody on his feet walk up to the place they mean to look at. Within six tiles of it a wall
//               used to be worth more than the last steps, so the pod dug in and looked at a corner for the rest of the mission.
//               A place nobody comes nearer to in GiveUpAfter turns is given up for the next one, and a soldier who lies
//               bleeding is no contact: his pod looks for the others, reports nobody and stands down like any that lost the squad.
//   LONEMEDIC   the last hostile awake, a MEDIC, shoots at a soldier in his sights before he mends himself.
//   BOTCROSS    bots only: a scout who will not end a move on a vent runs over it, or waits for ever on this side of a crack.
//   BOTFLEE     bots only: whoever flees from a BOMBARD turn after turn on the way to the zone flees towards it, not to and fro.
//   BOTLIFT     bots only: a soldier who lies in the only way through is lifted. The last man used to wander about in front of him.
//   LADDERTOP   (src/Levels.cs) where the holes of two floors lie over each other, the map of the way to a place believed in a
//               ladder two floors high. Whoever walks by that map stopped at its foot: hostiles, a freed captive, the bots.
//   BOTTRAIL    bots only: late in a mission the scout looks where a hostile just slipped away, then at the ground it has not seen for
//               longest. It used to be drawn to the far side of the board for ever, away from the one it had just seen.
//
//   BOTSTAY     bots only: the nearer of two charge sites is asked for anew every turn, as the crow flies. Where the way to each leads past
//               the other, a soldier walked to and fro between them until the turn cap. Who has turned back twice stays with one.
//
// One restore flag each: SIGHTLINE_LEASHROOM=0, SIGHTLINE_HOLDSEARCH=0, SIGHTLINE_BOTUNSTICK=0, SIGHTLINE_KEEPLOOKING=0,
// SIGHTLINE_LONEMEDIC=0, SIGHTLINE_BOTCROSS=0, SIGHTLINE_BOTFLEE=0, SIGHTLINE_BOTLIFT=0,
// SIGHTLINE_LADDERTOP=0, SIGHTLINE_BOTTRAIL=0, SIGHTLINE_BOTCORK=0, SIGHTLINE_BOTSTAY=0.
public partial class Game
{
    public static bool LeashRoom = true, HoldSearch = true, BotUnstick = true, KeepLooking = true, LoneMedic = true;

    /// While a plan is made (Game.WithKnown): this hostile looks for somebody and goes all the way there.
    internal bool WalksUp;
    /// ... and its pod came no nearer for PressAfter turns: neither cover nor a vent on the way holds it now.
    internal bool Presses;
    const int PressAfter = 2, GiveUpAfter = 4;
    /// Has the pod stopped coming nearer to the place it means to look at? Other bodies in the way, its own among them, are on no map.
    bool NoNearer(PodMind m, Unit e, (int x, int y) goal)
    {
        if (!KeepLooking) return false;
        int d = Ai.WayTo(this, goal.x, goal.y)[e.X, e.Y];
        if (d >= 0 && d < m.GoalNear) { m.GoalNear = d; m.GoalTurn = _turnCount; }
        return _turnCount - m.GoalTurn >= GiveUpAfter;
    }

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
        var foes = Enemies.Where(e => e.Alive && e.Active && e.Ammo > 0 && (!LeashSafe || Spotted(e))).ToList();
        var spots = new List<(float s, int x, int y)>();
        for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++)
        {
            if (cost[x, y] <= 0 || Grid.IsVent(x, y)) continue;
            float s = cost[x, y];
            if (foes.Any(e => Grid.HasLineOfSight(e.X, e.Y, x, y))) s += 8;
            if (Enemies.Any(e => e.Alive && !e.Active && (!LeashSafe || Spotted(e)) && Util.TileDist(x, y, e.X, e.Y) <= AlertRange + 1 && Grid.HasLineOfSight(x, y, e.X, e.Y))) s += 20;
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
    public static bool BotCross = true, BotFlee = true, BotLift = true, BotTrail = true, BotCork = true, BotStay = true;

    readonly Dictionary<Unit, (int d, int turn)> _closest = new();      // the nearest a soldier has come to the zone, and when

    /// Late, and nobody known to be left: a scout who steps back to higher ground after every look looks at the same ground for ever.
    bool Pacing => BotUnstick && BotFog && _turnCount > 16;

    (int x, int y, int turn)? _trail;       // where a hostile was last seen that is not there any more
    const int TrailTurns = 6, TrailRadius = 9;
    void LoseTrack(Unit ghost, int turn)
    {
        if (!BotTrail || !Pacing || _trail is { } t && t.turn > turn) return;
        _trail = (ghost.X, ghost.Y, turn); _scoutGoal = null;
    }
    /// Where a late scout looks on an open board: round the place where one slipped away, else where the longest unseen ground is
    /// soonest reached. Null: early, or a tower (ClimbGoal).
    (int x, int y)? TrailGoal(Unit lead)
    {
        if (!BotTrail || !Pacing) return null;
        var d = Grid.CostMap(lead.X, lead.Y, null, out _, 99999);
        for (int pass = _trail is { } was && _turnCount - was.turn <= TrailTurns ? 0 : 1; pass < 2; pass++)
        {
            (int x, int y)? best = null; float bs = float.NegativeInfinity;
            for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++)
            {
                if (d[x, y] <= 0 || Vision.At(x, y) == Vision.Visible) continue;
                int seen = Vision.At(x, y) == Vision.Unseen ? 0 : Vision.SeenAt[x, y]; float s;
                if (pass == 0)
                {
                    var t = _trail.Value; float r = Util.TileDist(x, y, t.x, t.y);
                    if (r > TrailRadius || seen > t.turn) continue;
                    s = -2 * r - d[x, y] / 2f;
                }
                else s = (_turnCount - seen) / (2f + d[x, y] / (float)lead.MoveBudget);
                if (s > bs) { bs = s; best = (x, y); }
            }
            if (best != null) return best;
        }
        return null;
    }

    /// Three turns on the march without coming closer to the zone.
    bool Dawdling(Unit u, int gx, int gy)
    {
        if (!BotUnstick || !EvacZone.Contains((gx, gy))) return false;
        int d = GoalMap(EvacZone.First().x, EvacZone.First().y)[u.X, u.Y];
        if (d < 0) return false;
        if (!_closest.TryGetValue(u, out var c) || d < c.d) { _closest[u] = (d, _turnCount); return false; }
        return _turnCount - c.turn >= 3;
    }

    /// Out of a strike zone, but forward: a soldier whose way out has come no closer flees along it. Null: the best tile will do.
    int[,] FleeHome(Unit u)
    {
        if (!BotFlee || EvacZone.Count == 0 || !(EvacOpen || Objective is Objective.Evac or Objective.Escort || Objective == Objective.Rescue && !CaptiveLocked)) return null;
        var (x, y) = EvacZone.First(); if (!Dawdling(u, x, y)) return null;
        var way = GoalMap(x, y); return way[u.X, u.Y] < 0 ? null : way;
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

    /// A soldier who lies in the only way through is what shuts it: go there and lift him.
    bool LiftCork(Unit u, int gx, int gy, List<(int x, int y)> reachable)
    {
        if (!BotLift || !Carry || u.IsVip || u.Carrying != null || SquadConcealed) return false;
        foreach (var body in Players.Where(p => p != u && p.Alive && p.Downed && p.CarriedBy == null))
        {
            if (Grid.CostMap(gx, gy, (x, y) => (x, y) != (body.X, body.Y) && IsOccupiedByOther(x, y, u), out _, 9999, toward: true)[u.X, u.Y] < 0) continue;
            if (TendTarget(u) == body) { Selected = u; DoTend(); _cork = (u, gx, gy); return true; }
            if (BotCork && Grid.Near(u.X, u.Y, body.X, body.Y, 1))      // between two of them [E] takes the other one: stand where only this one is in reach
            {
                var by = reachable.Where(t => Grid.Near(t.x, t.y, body.X, body.Y, 1) && !Grid.IsFire(t.x, t.y)
                    && !Players.Any(p => p != body && p.Alive && p.Downed && p.CarriedBy == null && Grid.Near(t.x, t.y, p.X, p.Y, 1))).OrderBy(t => MoveCost[t.x, t.y]).ThenBy(t => t.x * 1000 + t.y).ToList();
                if (by.Count > 0) { IssueMove(by[0].x, by[0].y); return true; }
            }
            var way = Grid.CostMap(body.X, body.Y, (x, y) => IsOccupiedByOther(x, y, u), out _, 9999, toward: true);
            int here = way[u.X, u.Y]; if (here < 0) continue;
            var near = reachable.Where(t => way[t.x, t.y] >= 0 && way[t.x, t.y] < here && !Grid.IsFire(t.x, t.y)).OrderBy(t => way[t.x, t.y]).ThenBy(t => t.x * 1000 + t.y).ToList();
            if (near.Count > 0) { IssueMove(near[0].x, near[0].y); return true; }
        }
        return false;
    }

    (Unit u, int gx, int gy)? _cork;        // who carries a body out of the way, and where he was going

    /// He took the body up because it shut the way. Laid down here it would shut it again, for him or for somebody else on his
    /// feet: on with it towards where he was going. False: this is a place to lay it.
    bool CarryClear(Unit u, Unit body)
    {
        if (!BotCork || _cork is not { } c || c.u != u || LayTile(u, body) is not { } lay) return false;
        int[,] Way(bool laid) => Grid.CostMap(c.gx, c.gy, (x, y) => laid && (x, y) == lay
            || Players.Any(p => p != body && p.Alive && p.Downed && p.CarriedBy == null && (p.X, p.Y) == (x, y)), out _, 99999, toward: true);
        var open = Way(false); if (open[u.X, u.Y] <= 0) return false;       // there, or another body lies ahead
        var shut = Way(true);
        return Players.Any(p => p.Alive && !p.Downed && !p.IsVip && open[p.X, p.Y] >= 0 && shut[p.X, p.Y] < 0) && TryMoveTowardTile(u, c.gx, c.gy);
    }

    readonly Dictionary<Unit, ((int x, int y) to, int turned)> _cutGoal = new();     // the site he walks to, and how often he changed his mind

    /// The site he is sent to, or the one he was walking to if he has turned back twice and it still stands.
    (int x, int y) StayWith(Unit u, (int x, int y) site)
    {
        if (!BotStay || site == default) return site;
        if (!_cutGoal.TryGetValue(u, out var was)) { _cutGoal[u] = (site, 0); return site; }
        if (was.to == site) return site;
        bool stands = SabotageSites.Where((s, i) => !SabotageBlown.Contains(i)).Contains(was.to);
        if (stands && was.turned >= 2) return was.to;
        _cutGoal[u] = (site, stands ? was.turned + 1 : 0);
        return site;
    }

    /// The scout's way to his goal when somebody lies across it: round the body, else null and the body has to be lifted.
    int[,] RoundTheFallen(Unit u, int gx, int gy)
    {
        var way = Grid.CostMap(gx, gy, (x, y) => Players.Any(p => p.Alive && p.Downed && p.CarriedBy == null && (p.X, p.Y) == (x, y)), out _, 99999, toward: true, toll: RouteToll);
        return way[u.X, u.Y] < 0 ? null : way;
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
