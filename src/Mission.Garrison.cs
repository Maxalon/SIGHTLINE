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
        static bool Special(Unit e) => e.Cls is "TURRET" or "MEDIC" or "SAPPER" or "SHIELD" or "DRONE" or "MORTAR" or "DOORMAN" || e.Answer != AnswerKind.None;
        var pool = force.Where(e => e.Alive).ToList();
        return pool.Where(e => !Special(e)).OrderByDescending(e => e.MaxHp).ThenBy(e => e.PodId).FirstOrDefault()
            ?? pool.OrderBy(e => e.Answer == AnswerKind.None ? 0 : 1).ThenByDescending(e => e.MaxHp).ThenBy(e => e.PodId).FirstOrDefault();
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

    /// The finale's retinue, the two spawned behind the boss, is not on the board yet (Game.WardGuard.cs). Everybody has been rolled: the same force, the same dice.
    static void WaitInTheWard(List<Unit> enemies, HashSet<(int, int)> occupied, int missionNum, int sites)
    {
        PendingReserve.Clear();
        if (Game.WardGuard <= 0 || !FinaleTough || !Game.Relight || Game.WardBack <= 0 || !Game.FinaleStages || missionNum < Run.MaxMissions || PendingObjective != Objective.Decapitate || sites < 3) return;
        PendingReserve.AddRange(enemies.OrderBy(e => e.PodId).Skip(1).Take(Math.Min(Game.WardGuard, enemies.Count - 3)));
        foreach (var e in PendingReserve) { enemies.Remove(e); occupied.Remove((e.X, e.Y)); }
    }

    /// Two of the mid-boss' own group wait for its stand (Game.MidStand.cs). Not those of an answer group: the briefing has named what they do.
    static void WaitForTheStand(List<Unit> enemies, HashSet<(int, int)> occupied, int missionNum)
    {
        if (!FinaleTough || missionNum < Run.MaxMissions - 2 || missionNum >= Run.MaxMissions || enemies.FirstOrDefault(e => Bosses.Is(e) && !e.IsBoss) is not { } boss) return;
        PendingReserve.Clear(); boss.Stands = Game.MidGuard > 0 || Game.MidWard > 0;
        PendingReserve.AddRange(enemies.Where(e => e != boss && e.PodId == boss.PodId && e.Answer == AnswerKind.None).Take(Game.MidGuard));
        foreach (var e in PendingReserve) { enemies.Remove(e); occupied.Remove((e.X, e.Y)); }
    }

    /// A tower SABOTAGE held by one pod had all of it at the last charge, and a squad that marches together met nobody for two turns in three. The quickest
    /// of the pod is one of its own instead: the same number, no dice. Who walks the lobby and the floor over it is dealt as ever (Hold), mostly the one, sometimes the two. SIGHTLINE_LONEPOD=0: they stay together.
    public static bool LonePod = true;

    /// THE WAY OUT IS HELD. A mission with something to fetch or to do had its four to seven hostiles between the squad and the task: the noise of the first
    /// fight brought the rest, they died there, and the task and the walk out were done on an empty board. So the second pod waits at the EVAC instead:
    /// nobody is added, it does not come to a noise nor to a call, and it stands where the squad has to go last. The first mission in which it does; 0: never.
    /// Not in a RESCUE: the captive was always reached there, and a held way out only killed them on it (28 lost captives became 52 in 400 campaigns).
    /// Nor in a SABOTAGE: three charges to set still ended with the field cleared first (96% to 85%), for a slower walk in. Tried again with two charges of three,
    /// a lone group that divides, and a charge that shocks whoever is within 6 tiles: undone or over at once 69% to 20%, but +0.36 quiet turns a mission (0.3 allowed),
    /// and fewer charges with a hostile near (41% to 19%), because whoever waits at the EVAC is missing at the machines. The machines need the bodies, so the shock came without the guard (Game.SabShock).
    public static int WayHeld = 4;
    /// ... and with only two pods the quickest of the bigger one walks the ground before the task alone, so that the way there is not empty instead.
    public static bool WayWalker = true;
    /// The squad lands this many columns nearer to the task where the way out is held: the group that waits there is the one it used to meet on the way in. SIGHTLINE_WAYNEAR=0: at the board's edge, as ever.
    public static int WayNear = 7;
    internal static int LandingShift(Objective o, int missionNum) => HoldsWayOut(o, missionNum) ? WayNear : 0;
    public const int AtTheExit = -1;             // the Site of its job: no place, the way out
    internal static bool HoldsWayOut(Objective o, int missionNum) => WayHeld > 0 && missionNum >= WayHeld && missionNum < Run.MaxMissions && Game.ExtractionModel && Game.BigBoard
        && o is Objective.Steal or Objective.Hack;

    static void SeatGarrison(Grid g, List<Site> sites, List<Unit> enemies, List<Unit> players, HashSet<(int, int)> occupied,
                             HashSet<(int, int)> exit, int missionNum, int shape)
    {
        PodJobs.Clear(); if (sites[0] is { Tower: false }) WaitInTheWard(enemies, occupied, missionNum, sites.Count);
        WaitForTheStand(enemies, occupied, missionNum);
        if (shape == DeployEnvelop && PendingObjective != Objective.Decapitate) return;    // they are the ring around the squad
        var pods = enemies.Where(e => e.PodId >= 0).GroupBy(e => e.PodId).ToDictionary(k => k.Key, k => k.ToList());
        if (LonePod && sites[0].Tower && PendingObjective == Objective.Sabotage && pods.Count == 1 && pods.First() is var (id, all) && all.Count > 2 && all.Where(e => !e.IsBoss).MaxBy(e => e.Mobility) is { } walker)
        { all.Remove(walker); walker.PodId = id + 1; pods[id + 1] = new() { walker }; }
        bool finale = missionNum >= Run.MaxMissions && PendingObjective == Objective.Decapitate;
        var tower = sites[0].Tower ? sites[0].Floors.ToList() : null;
        var jobs = tower != null ? TowerJobs(PendingObjective, tower.Count) : Jobs(PendingObjective, sites.Count, finale);
        int alone = -1;
        if (tower == null && HoldsWayOut(PendingObjective, missionNum) && exit.Count > 0 && pods.Count > 1)
        {
            if (WayWalker && pods.Count == 2 && pods.OrderByDescending(k => k.Value.Count).ThenBy(k => k.Key).First().Value is { Count: > 2 } most
                && most.Where(e => !Bosses.Is(e) && e.Answer == AnswerKind.None && e.Mobility > 0 && !Ai.HoldsDistance(e) && e.Cls is not ("SHIELD" or "MEDIC" or "CUSTODIAN")).MaxBy(e => e.Mobility) is { } quick)
            { int own = alone = pods.Keys.Max() + 1; most.Remove(quick); quick.PodId = own; pods[own] = new() { quick }; }
            if (WayWalker) { jobs.RemoveAll(j => j.Role == PodRole.Patrol); jobs.Insert(1, new(PodRole.Patrol, 0)); jobs.Insert(1, new(PodRole.Guard, AtTheExit)); } else jobs[1] = new(PodRole.Guard, AtTheExit);
        }
        bool FarFrom(int x, int y, int d) => players.All(p => p.IsVip || Util.TileDist(p.X, p.Y, x, y) >= d);
        float Hold(List<Unit> pod) => pod.Average(e => (Ai.HoldsDistance(e) ? 4f : 0f) + (e.Mobility <= 0 ? 6f : 0f) - e.Mobility * 0.5f);
        int hvtPod = PendingObjective == Objective.Decapitate ? HvtPick(enemies)?.PodId ?? -1 : -1;

        var given = new HashSet<(int, int)>();      // posts handed out: a floor may be dealt to more than one pod
        var left = pods.Keys.OrderBy(k => k).ToList();
        for (int j = 0; left.Count > 0; j++)
        {
            var job = j < jobs.Count ? jobs[j] : new PodJob(PodRole.Patrol, 0);
            int off = job.Site == 0 && LandingShift(PendingObjective, missionNum) == 0 ? GuardStandoff - 2 : GuardStandoff;
            if (tower == null && job.Role == PodRole.Guard && job.Site >= 0 && !FarFrom(sites[job.Site].Centre.x, sites[job.Site].Centre.y, off + 1)) job = new(PodRole.Patrol, job.Site);
            var free = alone < 0 || left.Count == 1 ? left : left.Where(k => k != alone).ToList();      // the one who walks alone is dealt last
            int pod = j == 0 && left.Contains(hvtPod) ? hvtPod
                : job.Role == PodRole.Guard ? free.OrderByDescending(k => Hold(pods[k])).ThenBy(k => k).First()
                : free.OrderBy(k => Hold(pods[k])).ThenBy(k => k).First();
            left.Remove(pod);
            var units = pods[pod].OrderByDescending(e => pod == hvtPod && e == HvtPick(enemies)).ToList();
            if (Answers.Reach(units[0].Answer) < 99) units = units.OrderByDescending(e => e.Cls is "SHIELD" or "MEDIC").ToList();
            var seats = job.Site == AtTheExit ? ExitPosts(g, sites, exit, units.Count, occupied, FarFrom)
                : tower != null && j < jobs.Count ? Posts(g, tower[job.Site], units.Count, given, FarFrom, job.Site == 0 ? GuardStandoff : 0, Answers.Reach(units[0].Answer))
                : job.Role == PodRole.Guard ? Shared(g, sites[job.Site], ref units, pod == hvtPod, occupied, given, FarFrom, off)
                                                  : Camp(g, sites, job, j, units.Count, occupied, exit, FarFrom, Math.Min(4, Answers.Reach(units[0].Answer)));
            if (tower == null && !finale && TargetFar && TargetOff > off && pod == hvtPod && job.Role == PodRole.Guard)
            {
                var back = pods[pod].OrderByDescending(e => e == HvtPick(enemies)).ToList(); var far = Shared(g, sites[job.Site], ref back, true, occupied, given, FarFrom, TargetOff);
                if (far.Count >= back.Count) { seats = far; units = back; }
            }
            if (seats.Count < units.Count) continue;                       // no room: it stays where it was dropped
            PodJobs[pod] = job;
            for (int i = 0; i < units.Count; i++)
            {
                (units[i].X, units[i].Y) = seats[i]; occupied.Add(seats[i]); given.Add(seats[i]);
            }
        }
        if (tower != null && WayTower && HoldsWayOut(PendingObjective, missionNum) && exit.Count > 0) HoldTheRoof(g, tower, pods, occupied, given, exit, FarFrom);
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

    /// The same in a tower, where the way out is on the roof, over the task. The lobby's patrol died at the door and the group at the task a floor under the pad, so
    /// half of the STEALs left through an empty building and many a HACK ended with its terminal untouched. So the group at the task divides and half of it, rounded down, waits at the pad.
    /// Where a group waits on the roof already it holds the pad, and no longer comes down to a noise. The landing stays where it is. SIGHTLINE_WAYTOWER=0: as before.
    public static bool WayTower = true;
    static void HoldTheRoof(Grid g, List<Site> tower, Dictionary<int, List<Unit>> pods, HashSet<(int, int)> occupied, HashSet<(int, int)> given, HashSet<(int, int)> exit, Func<int, int, int, bool> farFrom)
    {
        var hold = new PodJob(PodRole.Guard, AtTheExit); int roof = tower.Count - 1;
        int At(int floor) => PodJobs.Where(k => k.Value.Site == floor && k.Value.Role != PodRole.Patrol).Select(k => k.Key).DefaultIfEmpty(-1).First();
        if (At(roof) is >= 0 and var there) { PodJobs[there] = hold; return; }
        if (At(roof - 1) is not (>= 0 and var task)) return;
        var up = pods[task].Where(e => !Bosses.Is(e) && e.Answer == AnswerKind.None && e.Mobility > 0).Take(pods[task].Count / 2).ToList();
        var seats = Posts(g, tower[roof], up.Count, given.Concat(exit).ToHashSet(), farFrom, 0); if (up.Count == 0 || seats.Count < up.Count) return;
        int own = pods.Keys.Max() + 1; pods[own] = up; PodJobs[own] = hold;
        for (int i = 0; i < up.Count; i++) { pods[task].Remove(up[i]); up[i].PodId = own; occupied.Remove((up[i].X, up[i].Y)); (up[i].X, up[i].Y) = seats[i]; occupied.Add(seats[i]); given.Add(seats[i]); }
    }

    /// A place with a floor upstairs is held on both: half of its guards at the windows up there, the bigger half
    /// where the objective is. Shooters go up first. Reorders `units` to match the seats.
    static List<(int, int)> Shared(Grid g, Site s, ref List<Unit> units, bool hvt, HashSet<(int, int)> occupied, HashSet<(int, int)> given, Func<int, int, int, bool> farFrom, int off)
    {
        int n = units.Count, near = Answers.Reach(units[0].Answer);
        if (units.Find(e => e.Answer == AnswerKind.Nest && e.Cls == "SNIPER") is { } gun && !hvt && Overlook(g, s, occupied, farFrom, off) is { } eyrie)
        {
            var guard = Posts(g, s, n - 1, given, farFrom, off);
            if (guard.Count == n - 1) { units = units.OrderByDescending(e => e == gun).ToList(); guard.Remove(eyrie); guard.Insert(0, eyrie); if (guard.Count == n) return guard; }
        }
        if (near < 99) return Posts(g, s, n, given, farFrom, off, near);
        if (s.Upper != null)
        {
            var up = UpperPosts(g, s, s.GoalUp ? (n + 1) / 2 : n / 2, given);
            var down = Posts(g, s, n - up.Count, given, farFrom, off);
            if (up.Count > 0 && up.Count + down.Count == n && up.All(t => farFrom(t.Item1, t.Item2, off)))
            {
                var first = hvt ? units[0] : null;
                var order = units.OrderByDescending(e => e == first ? s.GoalUp ? 9 : -9 : (Ai.HoldsDistance(e) ? 2 : 0) + (e.Weapon.MaxRange >= 8 ? 1 : 0)).ToList();
                units = order; up.AddRange(down);
                return up;
            }
        }
        return Posts(g, s, n, given, farFrom, off);
    }

    /// Posts upstairs, best first: at a window or behind something, with a lot of street under it, and a line on
    /// one of the ways up.
    static List<(int, int)> UpperPosts(Grid g, Site s, int n, HashSet<(int, int)> given)
    {
        var u = s.Upper;
        var step = new HashSet<(int, int)>(u.Doors.Select(d => (d.x, d.y))) { u.Seat };
        var ranked = u.Tiles.Where(t => g.IsFloor(t.x, t.y) && !step.Contains(t) && !given.Contains(t)).Select(t =>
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

    /// SNIPER NEST: the tile in or round a site with the most ground under it at a sniper's distance. Behind something,
    /// and up high if there is a way. Null when nothing there sees far.
    static (int, int)? Overlook(Grid g, Site s, HashSet<(int, int)> occupied, Func<int, int, int, bool> farFrom, int off)
    {
        const int round = 5;
        var step = new HashSet<(int, int)>(s.Doors.Select(d => (d.x, d.y))) { s.Seat };
        var spots = new List<(int x, int y)>();
        for (int x = s.X - round; x < s.X + s.W + round; x++) for (int y = s.Y - round; y < s.Y + s.H + round; y++) spots.Add((x, y));
        if (s.Upper != null) spots.AddRange(s.Upper.Tiles.Select(t => (t.x, t.y)));
        (int, int)? best = null; float bv = 9;
        foreach (var (x, y) in spots)
        {
            if (!g.InBounds(x, y) || !g.IsFloor(x, y) || step.Contains((x, y)) || occupied.Contains((x, y)) || !farFrom(x, y, off)) continue;
            bool cover = Four.Any(f => g.InBounds(x + f.dx, y + f.dy) && (g.Tiles[x + f.dx, y + f.dy] is TileType.LowCover or TileType.HighCover || g.EdgeBetween(x, y, x + f.dx, y + f.dy) != EdgeKind.None));
            if (!cover) continue;
            int sees = 0, wx = Atlas.X(x);
            for (int dx = -14; dx <= 14; dx += 2) for (int dy = -14; dy <= 14; dy += 2)
            {
                float d = MathF.Sqrt(dx * dx + dy * dy); if (d < 5 || d > 14) continue;
                if (wx + dx >= 0 && wx + dx < g.W && g.InBounds(wx + dx, y + dy) && g.IsFloor(wx + dx, y + dy) && g.CanSee(x, y, wx + dx, y + dy)) sees++;
            }
            float v = sees + g.LevelAt(x, y) * 4f + (Util.Hash3(x, y, 77) & 255) / 512f;
            if (v > bv) { bv = v; best = (x, y); }
        }
        return best;
    }

    /// Guard posts inside a site, best first: cover against the ways in, a line on at least one of them,
    /// near the seat, not shoulder to shoulder, and never a post in `given`.
    static List<(int, int)> Posts(Grid g, Site s, int n, HashSet<(int, int)> given, Func<int, int, int, bool> farFrom, int off, int near = 99)
    {
        var step = new HashSet<(int, int)>(s.Doors.Select(d => (d.x, d.y))) { s.Seat };
        if (s.Upper != null) { step.Add(s.Foot); step.Add(s.Low); step.Add(s.High); }
        var ranked = s.Tiles.Where(t => g.IsFloor(t.x, t.y) && !step.Contains(t) && !given.Contains(t) && farFrom(t.x, t.y, off))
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
        // a pod whose rule is one body looking after the others is seated round that body: the shield at the best
        // post, the medic where the fewest ways in look at it
        if (near == Answers.Reach(AnswerKind.Aid) && ranked.Count > 0)
            pick.Add(ranked.OrderBy(t => s.Doors.Count(d => g.HasLineOfSight(t.x, t.y, d.x, d.y) || g.HasLineOfSight(t.x, t.y, d.ox, d.oy))).ThenBy(t => ranked.IndexOf(t)).First());
        bool Spaced((int x, int y) t, int gap) => !pick.Contains(t) && pick.All(q => Util.ChebyDist(q.x, q.y, t.x, t.y) >= gap);
        if (near < 99)
        {
            foreach (var a in pick.Concat(ranked).ToList())
            {
                pick = new() { a };
                for (int gap = 2; gap >= 1 && pick.Count < n; gap--)
                    foreach (var t in ranked)
                        if (pick.Count < n && Spaced(t, gap) && Util.ChebyDist(a.x, a.y, t.x, t.y) <= near && g.CanSee(a.x, a.y, t.x, t.y)) pick.Add(t);
                if (pick.Count == n) return pick.Select(t => (t.x, t.y)).ToList();
            }
            pick = new();
        }
        for (int gap = 3; gap >= 1 && pick.Count < n; gap--)
            foreach (var t in ranked)
                if (pick.Count < n && Spaced(t, gap)) pick.Add(t);
        return pick.Select(t => (t.x, t.y)).ToList();
    }

    /// Posts round the way out: behind something against whoever comes from the task, not on the zone itself, never shoulder to shoulder.
    internal static List<(int, int)> ExitPosts(Grid g, List<Site> sites, HashSet<(int, int)> exit, int n, HashSet<(int, int)> occupied, Func<int, int, int, bool> farFrom)
    {
        float ex = (float)exit.Average(t => t.Item1), ey = (float)exit.Average(t => t.Item2); var (tx, ty) = sites[0].Centre;
        var ranked = Enumerable.Range(0, g.W * g.H).Select(k => (x: k % g.W, y: k / g.W))
            .Where(t => g.IsFloor(t.x, t.y) && !occupied.Contains(t) && !exit.Contains(t) && farFrom(t.x, t.y, OpenStandoff) && Util.TileDist(t.x, t.y, (int)ex, (int)ey) <= 8)
            .OrderBy(t => MathF.Abs(Util.TileDist(t.x, t.y, (int)ex, (int)ey) - 3) - g.GetCover(t.x, t.y, tx, ty).Level * 1.5f + (Util.Hash3(t.x, t.y, 61) & 255) / 255f).ThenBy(t => t.x * 100 + t.y).ToList();
        var pick = new List<(int x, int y)>();
        for (int gap = 3; gap >= 2 && pick.Count < n; gap--) foreach (var t in ranked) if (pick.Count < n && pick.All(q => Util.ChebyDist(q.x, q.y, t.x, t.y) >= gap)) pick.Add(t);
        return pick.Select(t => (t.x, t.y)).ToList();
    }

    /// Open ground for a pod that is not in a room: a patrol starts between two places, a reaction pod
    /// behind the main one.
    static List<(int, int)> Camp(Grid g, List<Site> sites, PodJob job, int salt, int n, HashSet<(int, int)> occupied,
                                 HashSet<(int, int)> exit, Func<int, int, int, bool> farFrom, int most = 4)
    {
        var (mx, my) = sites[0].Centre; var (ox, oy) = sites[salt % 2 == 0 && sites.Count > 2 ? 2 : Math.Min(1, sites.Count - 1)].Centre;
        var (tx, ty) = job.Role == PodRole.Reaction ? (Math.Min(g.W - 4, sites[0].X + sites[0].W + 4), (my + oy) / 2) : ((mx + ox) / 2, (my + oy) / 2);
        bool Open(int x, int y) => g.InBounds(x, y) && g.IsFloor(x, y) && !occupied.Contains((x, y)) && !exit.Contains((x, y)) && farFrom(x, y, OpenStandoff)
                                   && !sites.Any(s => s.Contains(x, y));
        var spots = Enumerable.Range(0, g.W * g.H).Select(k => (x: k % g.W, y: k / g.W)).Where(t => Open(t.x, t.y))
            .OrderBy(t => Util.TileDist(t.x, t.y, tx, ty) + (Util.Hash3(t.x, t.y, salt) & 255) / 255f * 2f).ThenBy(t => t.x * 100 + t.y).ToList();
        for (int gap = 2; gap >= (most < 4 ? 1 : 2); gap--) foreach (var a in spots.Take(60))
        {
            var pick = new List<(int x, int y)> { a };
            foreach (var t in spots)
            {
                if (pick.Count >= n) break;
                // two tiles apart, so the cover each one gets does not box in the next
                if (Util.ChebyDist(t.x, t.y, a.x, a.y) <= most && pick.All(q => Util.ChebyDist(q.x, q.y, t.x, t.y) >= gap) && (most == 4 || g.CanSee(a.x, a.y, t.x, t.y))) pick.Add(t);
            }
            if (pick.Count == n) return pick.Select(t => (t.x, t.y)).ToList();
        }
        return new();
    }
}
