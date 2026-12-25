using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// HOW A TOWER IS HELD, in play (docs/TOWER.md §10). A pod woken on another floor used to run down the stairs to where the squad was
// last heard and met it there alone. It holds its floor instead, with its guns on the ways up.
public partial class Game
{
    /// The doorman's pod has somebody in sight: he is a gun like the others, and the wire can wait.
    public bool PorterFights(Unit e) => Storeys.PorterShoots && AiFog && Mind(e.PodId).InSight.Any(p => p.Alive && !p.Downed);

    /// The floor under the roof: what the squad came for is on it.
    int TaskFloor => Atlas.Top - 1;

    /// The pod on the roof has heard a fight on the lower floors: it does not run down to it, it joins the guard under the roof and
    /// stays there. Null: it goes to the noise.
    (int x, int y)? GatherAt(int pod, Beat b, int noiseX)
    {
        if (!Storeys.Gather || MainSite is not { Tower: true } house || Job(pod) != Mission.PodRole.Reaction || Grid.FloorAt(noiseX) >= TaskFloor) return null;
        var seat = house.Floors.ElementAt(TaskFloor).Seat; b.Points.Clear(); b.Points.Add(seat); b.Next = 0;
        return seat;
    }

    /// A pod that belongs to the task and sees nobody, with the squad below as far as it knows: to a place on its floor from
    /// which it sees where they come up, and the watch there. Null: it does what any pod does.
    EnemyPlan HoldPlan(Unit e)
    {
        if (!Storeys.Hold || !AiFog || MainSite is not { Tower: true } house || e.Routed > 0 || !Able(e) || e.Ammo <= 0 || e.Mobility <= 0 || e.HasSiege || e.Cls is "MEDIC" or "DOORMAN" or "CUSTODIAN") return null;
        if (Job(e.PodId) is not (Mission.PodRole.Guard or Mission.PodRole.Reaction)) return null;
        var m = Mind(e.PodId); if (m.InSight.Any(p => !p.Downed)) return null;
        int floor = Job(e.PodId) == Mission.PodRole.Reaction ? TaskFloor : Grid.FloorAt(_posts.TryGetValue(e, out var post) ? post.x : e.X);
        var known = m.Seen.Values.Select(s => Grid.FloorAt(s.ghost.X)).DefaultIfEmpty(m.LastKnown is { } at0 ? Grid.FloorAt(at0.x) : 0).Max();
        if (known >= floor) return null;
        var s = house.Floors.ElementAt(floor); var ways = s.Doors;
        var cost = Grid.CostMap(e.X, e.Y, (x, y) => IsOccupiedByOther(x, y, e), out var from, e.MoveBudget * 2);
        int[,] home = Grid.FloorAt(e.X) == floor ? null : Grid.CostMap(s.Seat.x, s.Seat.y, null, out _, 99999, toward: true);
        int first = ways.Count == 0 ? 0 : Enemies.IndexOf(e) % ways.Count;
        (int x, int y) best = (e.X, e.Y); float bs = float.NegativeInfinity;
        for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++)
        {
            if (cost[x, y] < 0 || Grid.IsFire(x, y) || Grid.IsVent(x, y) || ways.Any(w => (w.x, w.y) == (x, y))) continue;
            float v;
            if (home != null) { if (home[x, y] < 0) continue; v = -home[x, y]; }
            else
            {
                if (Grid.FloorAt(x) != floor || cost[x, y] > e.MoveBudget) continue;
                v = -cost[x, y] * 0.1f;
                for (int i = 0; i < ways.Count; i++)
                {
                    var w = ways[i]; float d = Util.TileDist(x, y, w.x, w.y);
                    if (d < 2 || d > e.Weapon.MaxRange || !Grid.CanSee(x, y, w.x, w.y)) continue;
                    v += (i == first ? 16 : 10) + Grid.GetCover(x, y, w.x, w.y).Level * 4 - d * 0.3f;
                }
                foreach (var o in Enemies) if (o != e && o.Alive && Util.ChebyDist(o.X, o.Y, x, y) <= 1) v -= 4;
            }
            if (v > bs) { bs = v; best = (x, y); }
        }
        bool stay = best == (e.X, e.Y); int c = stay ? 0 : cost[best.x, best.y];
        AiTele.Add("tower.hold");
        return new EnemyPlan { Path = stay ? new() : Grid.ReconstructPath(from, e.X, e.Y, best.x, best.y), MoveActions = stay ? 0 : c <= e.MoveBudget ? 1 : 2, Overwatch = c <= e.MoveBudget, Searching = m.Seen.Count == 0 };
    }
}
