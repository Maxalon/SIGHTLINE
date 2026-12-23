using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// GARRISONS — the pods a big board already has get a job. SIGHTLINE_GARRISON=0 leaves them where the
// deployment shape dropped them.
//
// Not one body is added and no class is changed: SpawnEnemies has rolled the force, and this only decides
// who stands where. Three jobs, dealt in an order that depends on the mission:
//   GUARD     holds a place. Seated inside it, in cover against its doors, watching at least one of them.
//             It does not leave for a noise, and walks back to its post after losing a chase.
//   PATROL    walks from place to place, door to door (Game.Patrol.cs), so the ground between is not empty.
//   REACTION  waits behind the main place and comes to any fight it is told about, from much further off.
// The pod whose classes hold their distance guards; the fastest one patrols or reacts.
public static partial class Mission
{
    public static bool Garrisons = true;

    public enum PodRole { None, Guard, Patrol, Reaction }
    public readonly record struct PodJob(PodRole Role, int Site);

    /// What each pod of the last built board is for, and which mission it was for. Copied by Game.SetupMission.
    public static readonly Dictionary<int, PodJob> PodJobs = new();
    public static Objective PendingObjective;

    const int GuardStandoff = 9, OpenStandoff = 12;     // tiles between a post and the squad's landing

    /// Who the HVT will be (Game.DesignateHvt picks by the same rule).
    public static Unit HvtPick(IEnumerable<Unit> force)
    {
        static bool Special(Unit e) => e.Cls is "TURRET" or "MEDIC" or "SAPPER" or "SHIELD" or "DRONE" or "MORTAR";
        var pool = force.Where(e => e.Alive).ToList();
        return pool.Where(e => !Special(e)).OrderByDescending(e => e.MaxHp).ThenBy(e => e.PodId).FirstOrDefault()
            ?? pool.OrderByDescending(e => e.MaxHp).ThenBy(e => e.PodId).FirstOrDefault();
    }

    static List<PodJob> Jobs(Objective o, int sites, bool finale)
    {
        PodJob G(int s) => new(PodRole.Guard, s); PodJob P() => new(PodRole.Patrol, 0); PodJob R() => new(PodRole.Reaction, 0);
        int near = 1, far = sites > 2 ? 2 : 1;
        var l = o switch
        {
            Objective.Decapitate when finale => new List<PodJob> { G(0), G(near), G(far), P(), R() },
            Objective.Decapitate => new() { G(0), P(), G(near), R(), G(far) },
            Objective.Sabotage => new() { G(0), G(near), G(far), P(), R() },
            Objective.Defend => new() { P(), G(far), R(), P() },
            Objective.Eliminate => new() { G(0), P(), G(near), R(), G(far) },
            _ => new() { G(0), P(), G(far), R(), G(near) },
        };
        return l.Where(j => j.Role != PodRole.Guard || j.Site < sites).Distinct().ToList();
    }

    static void SeatGarrison(Grid g, List<Site> sites, List<Unit> enemies, List<Unit> players, HashSet<(int, int)> occupied,
                             HashSet<(int, int)> exit, int missionNum, int shape)
    {
        PodJobs.Clear();
        if (shape == DeployEnvelop && PendingObjective != Objective.Decapitate) return;    // they are the ring around the squad
        var pods = enemies.Where(e => e.PodId >= 0).GroupBy(e => e.PodId).ToDictionary(k => k.Key, k => k.ToList());
        bool finale = missionNum >= Run.MaxMissions && PendingObjective == Objective.Decapitate;
        var jobs = Jobs(PendingObjective, sites.Count, finale);
        bool FarFrom(int x, int y, int d) => players.All(p => p.IsVip || Util.TileDist(p.X, p.Y, x, y) >= d);
        float Hold(List<Unit> pod) => pod.Average(e => (Ai.HoldsDistance(e) ? 4f : 0f) + (e.Mobility <= 0 ? 6f : 0f) - e.Mobility * 0.5f);
        int hvtPod = PendingObjective == Objective.Decapitate ? HvtPick(enemies)?.PodId ?? -1 : -1;

        var left = pods.Keys.OrderBy(k => k).ToList();
        for (int j = 0; left.Count > 0; j++)
        {
            var job = j < jobs.Count ? jobs[j] : new PodJob(PodRole.Patrol, 0);
            int off = job.Site == 0 ? GuardStandoff - 2 : GuardStandoff;
            if (job.Role == PodRole.Guard && !FarFrom(sites[job.Site].Centre.x, sites[job.Site].Centre.y, off + 1)) job = new(PodRole.Patrol, job.Site);
            int pod = j == 0 && left.Contains(hvtPod) ? hvtPod
                : job.Role == PodRole.Guard ? left.OrderByDescending(k => Hold(pods[k])).ThenBy(k => k).First()
                : left.OrderBy(k => Hold(pods[k])).ThenBy(k => k).First();
            left.Remove(pod);
            var units = pods[pod].OrderByDescending(e => pod == hvtPod && e == HvtPick(enemies)).ToList();
            var seats = job.Role == PodRole.Guard ? Shared(g, sites[job.Site], ref units, pod == hvtPod, occupied, FarFrom, off)
                                                  : Camp(g, sites, job, j, units.Count, occupied, exit, FarFrom);
            if (seats.Count < units.Count) continue;                       // no room: it stays where it was dropped
            PodJobs[pod] = job;
            for (int i = 0; i < units.Count; i++)
            {
                (units[i].X, units[i].Y) = seats[i]; occupied.Add(seats[i]);
            }
        }
        // whoever was not given a seat keeps its old tile, unless somebody else now has it
        foreach (var e in enemies)
        {
            if (!PodJobs.ContainsKey(e.PodId) && (occupied.Contains((e.X, e.Y)) || !g.IsFloor(e.X, e.Y)))
            {
                var to = Enumerable.Range(0, g.W * g.H).Select(k => (x: k % g.W, y: k / g.W))
                    .Where(t => g.IsFloor(t.x, t.y) && !occupied.Contains(t) && FarFrom(t.x, t.y, 6)).OrderBy(t => Util.TileDist(t.x, t.y, e.X, e.Y)).ThenBy(t => t.x * 100 + t.y).First();
                (e.X, e.Y) = to;
            }
            occupied.Add((e.X, e.Y));
        }
    }

    /// A place with a floor upstairs is held on both: half of its guards at the windows up there, the bigger half
    /// where the objective is. Shooters go up first. Reorders `units` to match the seats.
    static List<(int, int)> Shared(Grid g, Site s, ref List<Unit> units, bool hvt, HashSet<(int, int)> occupied, Func<int, int, int, bool> farFrom, int off)
    {
        int n = units.Count;
        if (s.Upper != null)
        {
            var up = UpperPosts(g, s, s.GoalUp ? (n + 1) / 2 : n / 2);
            var down = Posts(g, s, n - up.Count, occupied, farFrom, off);
            if (up.Count > 0 && up.Count + down.Count == n && up.All(t => farFrom(t.Item1, t.Item2, off)))
            {
                var first = hvt ? units[0] : null;
                var order = units.OrderByDescending(e => e == first ? s.GoalUp ? 9 : -9 : (Ai.HoldsDistance(e) ? 2 : 0) + (e.Weapon.MaxRange >= 8 ? 1 : 0)).ToList();
                units = order; up.AddRange(down);
                return up;
            }
        }
        return Posts(g, s, n, occupied, farFrom, off);
    }

    /// Posts upstairs, best first: at a window or behind something, with a lot of street under it, and a line on
    /// one of the ways up.
    static List<(int, int)> UpperPosts(Grid g, Site s, int n)
    {
        var u = s.Upper;
        var step = new HashSet<(int, int)>(u.Doors.Select(d => (d.x, d.y))) { u.Seat };
        var ranked = u.Tiles.Where(t => g.IsFloor(t.x, t.y) && !step.Contains(t)).Select(t =>
        {
            int street = 0, cover = 0, sees = 0;
            for (int dx = -12; dx <= 12; dx += 2) for (int dy = -12; dy <= 12; dy += 2)
            {
                int wx = Atlas.X(t.x) + dx, wy = t.y + dy;
                if (wx >= 0 && wx < g.W && g.InBounds(wx, wy) && !s.Contains(wx, wy) && g.CanSee(t.x, t.y, wx, wy)) street++;
            }
            foreach (var d in u.Doors)
            {
                cover += g.GetCover(t.x, t.y, d.x, d.y).Level;
                if (g.CanSee(t.x, t.y, d.x, d.y)) sees++;
            }
            bool rail = Four.Any(f => !g.InBounds(t.x + f.dx, t.y + f.dy) && g.EdgeBetween(t.x, t.y, t.x + f.dx, t.y + f.dy) == EdgeKind.Low);
            float v = street * 0.08f + (rail ? 2.5f : 0f) + (cover > 0 ? 4f : 0f) + Math.Min(1, sees) * 1.2f + (Util.Hash3(t.x, t.y, s.X * 40 + s.Y) & 255) / 255f;
            return (t, v);
        }).OrderByDescending(p => p.v).ThenBy(p => p.t.x * 100 + p.t.y).Select(p => p.t).ToList();
        var pick = new List<(int x, int y)>();
        for (int gap = 4; gap >= 1 && pick.Count < n; gap--)
            foreach (var t in ranked)
                if (pick.Count < n && !pick.Contains(t) && pick.All(q => Util.ChebyDist(q.x, q.y, t.x, t.y) >= gap)) pick.Add(t);
        return pick.Select(t => (t.x, t.y)).ToList();
    }

    /// Guard posts inside a site, best first: cover against the ways in, a line on at least one of them,
    /// near the seat, and not shoulder to shoulder.
    static List<(int, int)> Posts(Grid g, Site s, int n, HashSet<(int, int)> occupied, Func<int, int, int, bool> farFrom, int off)
    {
        var step = new HashSet<(int, int)>(s.Doors.Select(d => (d.x, d.y))) { s.Seat };
        if (s.Upper != null) { step.Add(s.Foot); step.Add(s.Low); step.Add(s.High); }
        var ranked = s.Tiles.Where(t => g.IsFloor(t.x, t.y) && !step.Contains(t) && farFrom(t.x, t.y, off))
            .Select(t =>
            {
                float cover = 0; int sees = 0;
                foreach (var d in s.Doors)
                {
                    cover += g.GetCover(t.x, t.y, d.x, d.y).Level;
                    if (g.HasLineOfSight(t.x, t.y, d.x, d.y)) sees++;
                }
                float v = cover / Math.Max(1, s.Doors.Count) * 3f + (cover > 0 ? 2.5f : 0f) + Math.Min(2, sees) * 1.6f - Util.TileDist(t.x, t.y, s.Seat.x, s.Seat.y) * 0.45f
                          + g.HeightAt(t.x, t.y) * 0.6f + (s.Roof && cover > 0 && Four.Any(f => g.InBounds(t.x + f.dx, t.y + f.dy) && g.HeightAt(t.x + f.dx, t.y + f.dy) < g.HeightAt(t.x, t.y)) ? 2.5f : 0f) + (Util.Hash3(t.x, t.y, s.X * 40 + s.Y) & 255) / 255f * 0.8f;
                return (t, v);
            }).OrderByDescending(p => p.v).ThenBy(p => p.t.x * 100 + p.t.y).Select(p => p.t).ToList();
        var pick = new List<(int x, int y)>();
        for (int gap = 3; gap >= 1 && pick.Count < n; gap--)
            foreach (var t in ranked)
                if (pick.Count < n && !pick.Contains(t) && pick.All(q => Util.ChebyDist(q.x, q.y, t.x, t.y) >= gap)) pick.Add(t);
        return pick.Select(t => (t.x, t.y)).ToList();
    }

    /// Open ground for a pod that is not in a room: a patrol starts between two places, a reaction pod
    /// behind the main one.
    static List<(int, int)> Camp(Grid g, List<Site> sites, PodJob job, int salt, int n, HashSet<(int, int)> occupied,
                                 HashSet<(int, int)> exit, Func<int, int, int, bool> farFrom)
    {
        var (mx, my) = sites[0].Centre; var (ox, oy) = sites[salt % 2 == 0 && sites.Count > 2 ? 2 : Math.Min(1, sites.Count - 1)].Centre;
        var (tx, ty) = job.Role == PodRole.Reaction ? (Math.Min(g.W - 4, sites[0].X + sites[0].W + 4), (my + oy) / 2) : ((mx + ox) / 2, (my + oy) / 2);
        bool Open(int x, int y) => g.InBounds(x, y) && g.IsFloor(x, y) && !occupied.Contains((x, y)) && !exit.Contains((x, y)) && farFrom(x, y, OpenStandoff)
                                   && !sites.Any(s => s.Contains(x, y));
        var spots = Enumerable.Range(0, g.W * g.H).Select(k => (x: k % g.W, y: k / g.W)).Where(t => Open(t.x, t.y))
            .OrderBy(t => Util.TileDist(t.x, t.y, tx, ty) + (Util.Hash3(t.x, t.y, salt) & 255) / 255f * 2f).ThenBy(t => t.x * 100 + t.y).ToList();
        foreach (var a in spots.Take(60))
        {
            var pick = new List<(int x, int y)> { a };
            foreach (var t in spots)
            {
                if (pick.Count >= n) break;
                // two tiles apart, so the cover each one gets does not box in the next
                if (Util.ChebyDist(t.x, t.y, a.x, a.y) <= 4 && pick.All(q => Util.ChebyDist(q.x, q.y, t.x, t.y) >= 2)) pick.Add(t);
            }
            if (pick.Count == n) return pick.Select(t => (t.x, t.y)).ToList();
        }
        return new();
    }
}
