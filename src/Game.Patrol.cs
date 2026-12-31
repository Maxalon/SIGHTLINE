using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Sightline;

// PATROLS — on a big board a dormant pod walks a beat instead of standing where it was dropped, and
// goes to look when it hears a fight. SIGHTLINE_PATROL=0 restores the standing pods.
//
// What it never does, because a dormant pod knows nothing about the squad:
//   * the beat is three points near the pod's own post, chosen by a hash of the board. The squad's
//     position is not an input, and points near its landing zone are left out;
//   * the only thing that turns a pod toward the squad is a NOISE it could hear, and it walks to where
//     the noise was;
//   * a patrol that comes into view stops there and is only SUSPICIOUS. The player has a whole turn
//     before it confirms, exactly as if a soldier had spotted it;
//   * a concealed squad is not noticed by a pod walking past, the same as before. A soldier standing
//     ON the route is: the pod does not steer around what it has not seen, it stops there, suspicious.
// The pod standing closest to the mission's objective stays put, and so do turrets.
public partial class Game
{
    public static bool Patrols = true;
    /// SIGHTLINE_PATROLAPART=0: patrols walk in the order of the list, through a mate who has just stopped.
    public static bool PatrolApart = true;
    bool PatrolsLive => Patrols && BigBoard && Mode == GameMode.Campaign;

    const int BeatMin = 5, BeatMax = 11, LandingClear = 11, LookTurns = 4;

    sealed class Beat
    {
        public readonly List<(int x, int y)> Points = new();
        public int Next, LookLeft, Round;
        public bool Holds;
        public (int x, int y)? Noise;
        public (int x, int y) Goal => Noise ?? Points[Next];
    }
    readonly Dictionary<int, Beat> _beats = new();
    readonly List<int> _patrolSpotted = new();
    bool _patrolled;

    void ResetPatrols() { _beats.Clear(); _patrolSpotted.Clear(); _patrolled = false; }

    IEnumerable<(int x, int y)> PostsToHold()
    {
        if (HasTerminal) yield return Terminal;
        foreach (var s in SabotageSites) yield return s;
        if (HasLoot) yield return LootTile;
        if (Vip != null && CaptiveLocked) yield return (Vip.X, Vip.Y);
        if (Hvt != null && Hvt.Alive) yield return (Hvt.X, Hvt.Y);
    }

    void PlanBeats()
    {
        var pods = Enemies.Where(e => e.Alive && !e.Active && e.PodId >= 0).GroupBy(e => e.PodId).Where(g => !_beats.ContainsKey(g.Key)).ToList();
        if (pods.Count == 0) return;
        bool first = _beats.Count == 0;
        foreach (var g in pods)
        {
            var b = _beats[g.Key] = new Beat();
            var home = (x: g.First().X, y: g.First().Y);
            if (JobBeat(g.Key, b, home)) continue;
            var walk = Grid.CostMap(home.x, home.y, null, out _, BeatMax * 2);
            b.Points.Add(home);
            for (int k = 0; k < 2; k++)
            {
                (int x, int y) pick = (-1, -1); uint best = 0;
                for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++)
                {
                    if (walk[x, y] < BeatMin * 2 || Grid.IsFire(x, y) || Grid.IsVent(x, y)) continue;
                    if (_landing is { } l && Util.TileDist(x, y, l.x, l.y) < LandingClear) continue;
                    if (b.Points.Any(p => Util.TileDist(p.x, p.y, x, y) < BeatMin)) continue;
                    uint h = Util.Hash3(x * 131 + y, g.Key * 7 + k, _run.Mission * 977 + home.x * 53 + home.y);
                    if (h > best) { best = h; pick = (x, y); }
                }
                if (pick.x >= 0) b.Points.Add(pick);
            }
            b.Next = b.Points.Count > 1 ? 1 : 0;
            b.Holds = b.Points.Count < 2;
        }
        if (_looking) foreach (var g in pods) LookBeat(g.Key, _beats[g.Key]);
        if (first && !GarrisonLive)
            foreach (var post in PostsToHold())
            {
                var near = pods.Select(g => (g.Key, d: g.Min(e => Util.TileDist(e.X, e.Y, post.x, post.y)))).OrderBy(t => t.d).First();
                if (near.d <= 8) _beats[near.Key].Holds = true;
            }
    }

    /// A loud event: dormant pods in earshot go and look. The pod standing guard stays on its post.
    void PatrolHear(int x, int y)
    {
        if (!PatrolsLive) return;
        PlanBeats();
        foreach (var (pod, b) in _beats)
        {
            int ear = Job(pod) == Mission.PodRole.Reaction ? ReactHear : HearShot;
            if (b.Holds || !Enemies.Any(e => e.Alive && !e.Active && e.PodId == pod && Atlas.Ear(e.X, e.Y, x, y) <= ear)) continue;
            if (b.Noise == null)
            {
                AiTele.Add("patrol.heard");
                var e = Enemies.First(q => q.Alive && q.PodId == pod);
                if (Vision.Shows(e)) Fx.PopText(e.Pos + new Vector2(0, -30), "HEARD SOMETHING", Pal.Suspect, 15f);
            }
            b.Noise = (x, y); b.LookLeft = ear > HearShot ? LookTurns * 2 : LookTurns;
        }
    }

    bool SquadSeesTile(int x, int y)
    {
        foreach (var p in Players)
        {
            if (!p.Alive || p.NoScan) continue;       // what only the caged captive could see is not on the picture (Vision.Refresh)
            int drop = Grid.LevelAt(p.X, p.Y) - Grid.LevelAt(x, y); float d = Util.TileDist(p.X, p.Y, x, y);
            if (d <= Math.Max(Vision.BaseSight + Math.Max(0, drop), p.Weapon.MaxRange) && Grid.CanSee(p.X, p.Y, x, y)) return true;
        }
        return false;
    }
    bool HostileOn(int x, int y, Unit except) => Enemies.Any(o => o.Alive && o != except && o.X == x && o.Y == y);
    bool Sighted(int x, int y) => !SquadConcealed && Players.Any(p => p.Alive && Util.TileDist(p.X, p.Y, x, y) <= SightRange && Grid.HasLineOfSight(p.X, p.Y, x, y));

    /// The end of the enemy turn. True while there is something to watch.
    bool PatrolStep()
    {
        if (!PatrolsLive) return false;
        if (_patrolled)
        {
            foreach (int pod in _patrolSpotted) SetPodSuspicious(pod);
            _patrolSpotted.Clear(); return false;
        }
        _patrolled = true;
        long t0 = AiTele.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        PlanBeats();
        var claimed = new HashSet<(int x, int y)>();
        // everybody plans against where the others stood when the step began: a pod that is watched moves
        // when its animation runs and one that is not moves at once, and the route must not tell which
        var stood = GarrisonLive || PatrolApart ? Enemies.Where(o => o.Alive).Select(o => (o.X, o.Y)).ToHashSet() : null;
        bool Taken(int x, int y, Unit e) => stood == null ? HostileOn(x, y, e) : (x, y) != (e.X, e.Y) && stood.Contains((x, y));
        var walks = new List<(Unit e, List<(int x, int y)> path)>();
        foreach (var (pod, b) in _beats)
        {
            var units = Enemies.Where(e => e.Alive && e.PodId == pod).ToList();
            bool guard = b.Holds && Job(pod) == Mission.PodRole.Guard;      // back to its post after a chase, nothing else
            if (b.Holds && !guard || units.Count == 0 || units.Any(e => e.Alert != AlertLevel.Unaware)) { b.Noise = null; continue; }
            var lead = LookAround && _looking && !b.Holds && units.Find(e => e.Mobility > 0) is { } first ? first : units[0];
            if (PassesThrough(lead, b) || LookedAt(units, b) || Util.TileDist(lead.X, lead.Y, b.Goal.x, b.Goal.y) <= (b.Round > 0 ? 1 : 2) && (!_looking || Grid.FloorAt(lead.X) == Grid.FloorAt(b.Goal.x))) { if (b.Noise == null) NextPlace(lead, b); }
            if (b.Noise != null && --b.LookLeft < 0) b.Noise = null;
            if (guard && units.All(e => !_posts.TryGetValue(e, out var q) || Util.ChebyDist(e.X, e.Y, q.x, q.y) <= 1)) continue;
            var goal = b.Goal; var map = PastTurrets(lead, goal) ?? Grid.CostMap(goal.x, goal.y, null, out _, 99999, toward: true);
            var plans = new List<(Unit e, List<(int x, int y)> path)>(); bool spotted = false;
            foreach (var e in units)
            {
                if (e.Mobility <= 0 || e.Cls == "TURRET" || e.Pinned > 0) continue;
                if (guard)
                {
                    if (!_posts.TryGetValue(e, out var post) || Util.ChebyDist(e.X, e.Y, post.x, post.y) <= 1) { claimed.Add((e.X, e.Y)); continue; }
                    map = Grid.CostMap(post.x, post.y, null, out _, 99999, toward: true); lead = e;
                }
                int budget = _looking && ComeEarly ? e.MoveBudget * 2 : b.Noise != null || _looking || HoldsTheExit(e) ? e.MoveBudget : Math.Max(4, e.MoveBudget / 2);
                bool home = OnItsRoof(e); var cost = Grid.CostMap(e.X, e.Y, (x, y) => Taken(x, y, e) || home && OffRoof(x) || Grid.IsFire(x, y) || Grid.IsVent(x, y), out var from, budget);
                (int x, int y) best = (e.X, e.Y); float bs = map[e.X, e.Y] < 0 ? float.MaxValue : map[e.X, e.Y] + 1;
                for (int x = Grid.Slab != null ? 0 : Math.Max(0, e.X - budget); x <= (Grid.Slab != null ? Grid.AW - 1 : Math.Min(Grid.W - 1, e.X + budget)); x++) for (int y = Math.Max(0, e.Y - budget); y <= Math.Min(Grid.H - 1, e.Y + budget); y++)
                {
                    if (cost[x, y] <= 0 || map[x, y] < 0 || claimed.Contains((x, y))) continue;
                    // the lead walks the beat, the rest keep loose company and off each other's heels
                    float s = map[x, y] + (e == lead ? 0 : Math.Max(0, Util.TileDist(x, y, lead.X, lead.Y) - 4) * 2)
                              + claimed.Count(c => Util.ChebyDist(c.x, c.y, x, y) <= 1);
                    if (s < bs) { bs = s; best = (x, y); }
                }
                claimed.Add(best);
                if (best == (e.X, e.Y)) { if (e == lead && b.Round > 0 && b.Noise == null) b.Next = (b.Next + 1) % b.Points.Count; continue; }      // no way there: the next corner
                var path = Grid.ReconstructPath(from, e.X, e.Y, best.x, best.y);
                int stop = path.FindIndex(t => Sighted(t.x, t.y));
                // the route ignores a soldier in the way (stepping around one would be knowing it);
                // the walk ends in front of them, and that is a contact even for a concealed squad
                int bump = path.FindIndex(t => Players.Any(p => p.Alive && p.X == t.x && p.Y == t.y));
                if (bump == 0) { spotted = true; claimed.Add((e.X, e.Y)); continue; }
                if (bump > 0 && (stop < 0 || stop >= bump)) stop = bump - 1;
                if (stop >= 0)
                {
                    spotted = true;
                    while (stop >= 0 && claimed.Contains(path[stop]) && path[stop] != best) stop--;
                    path = path.GetRange(0, stop + 1); if (path.Count > 0) claimed.Add(path[^1]);
                }
                if (path.Count > 0) plans.Add((e, path));
            }
            if (spotted) { _patrolSpotted.Add(pod); b.Noise = null; AiTele.Add("patrol.contact"); }
            if (PatrolApart) walks.AddRange(plans); else foreach (var (e, path) in plans) Walk(e, path);
        }
        foreach (var (e, path) in InTurn(walks)) Walk(e, path);
        void Walk(Unit e, List<(int x, int y)> path)
        {
            AiTele.Add("patrol.moves");
            // a patrol nobody can see is moved without spending the player's time on it
            if (path.Any(t => SquadSeesTile(t.x, t.y)) || SquadSeesTile(e.X, e.Y)) EnqueuePath(e, path, Team.Enemy);
            else if (PatrolApart && _anims.Count > 0) Enqueue(new UnseenWalkAnim(e, path[^1].x, path[^1].y), Team.Enemy);
            else { (e.X, e.Y) = path[^1]; e.SyncPos(); }
        }
        if (AiTele.On) AiTele.Max("cost.patrolstep.max", System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds);
        return _anims.Count > 0 || _patrolSpotted.Count > 0;
    }

    /// The order of the walks: whoever crosses the tile where a mate will stop goes before that mate. No route changes for it, but where each waits for
    /// another: then the first stops short, on a tile nobody has still to cross, or stays. (Where somebody stands as the step begins no route leads, so staying is safe.)
    static IEnumerable<(Unit e, List<(int x, int y)> path)> InTurn(List<(Unit e, List<(int x, int y)> path)> left)
    {
        while (left.Count > 0)
        {
            bool Crossed((int x, int y) t, Unit by) => left.Any(o => o.e != by && o.path.Contains(t));
            int i = Math.Max(0, left.FindIndex(w => !Crossed(w.path[^1], w.e))); var (e, path) = left[i];
            int n = path.Count; while (n > 0 && Crossed(path[n - 1], e)) n--;
            left.RemoveAt(i);
            if (n > 0) yield return (e, path.GetRange(0, n));
        }
    }

    /// For the hover card.
    public string DormantDoing(Unit e) => HoldsTheExit(e) ? "HOLDS THE WAY OUT — waits at the EVAC" : !PatrolsLive || !_beats.TryGetValue(e.PodId, out var b) || b.Holds ? null
        : _looking ? "LOOKING FOR YOU — floor by floor" : b.Noise != null ? "INVESTIGATING — heard a noise" : "ON PATROL — hasn't noticed the squad";
}
