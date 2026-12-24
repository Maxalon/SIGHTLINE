using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// The game's side of ROOMS (src/Mission.Rooms.cs): when a mission has sites, which one the objective
// stands in, and the check of the finished board.
public partial class Game
{
    /// This mission's sites, main first. Empty on 18x11, outside the campaign, and with the lever off.
    public List<Mission.Site> Sites = new();
    public Mission.Site MainSite => Sites.Count > 0 ? Sites[0] : null;
    public Mission.Site SiteAt(int x, int y) => Sites.FirstOrDefault(s => s.Contains(x, y) || s.Upper != null && s.Upper.Contains(x, y));

    bool RoomsLive => Mission.Rooms && Edges.Enabled && BigBoard && Mode == GameMode.Campaign;
    bool FinaleHunt => Mode == GameMode.Campaign && _run.Mission >= Run.MaxMissions && Objective == Objective.Decapitate;

    /// Lay out this mission's sites and seat the objective in them. The plan that comes back says which
    /// categories the rooms own, so Build keeps their furniture instead of clearing a 3x3 around the site.
    Mission.SitePlan PlanSites(int n, Mission.SitePlan plan)
    {
        Sites = new(); Mission.PendingRooms = null; Mission.PodJobs.Clear();
        _relays = false; _wardFell = 0; _failing = false; _shell = false; _wardBacks = 0; ClearRelight();
        if (!RoomsLive) return plan;
        bool envelop = Objective is Objective.Eliminate or Objective.Decapitate or Objective.Defend;
        Sites = Mission.PlanRooms(_run.MapSeed, n, Objective, Grid.W, Grid.H, BiomeIndex,
                                  Mission.DeployFor(Mission.DeckSeed, n, envelop), FinaleHunt, _run.CheckpointUsed);
        if (Sites.Count == 0) return plan;
        Mission.PendingRooms = Sites; Mission.PendingObjective = Objective;
        if (!Mission.RoomObjectives || plan.Valid) return plan;
        plan.Valid = true;
        plan.Terminal = null; plan.Captive = null; plan.Sabotage = new();
        plan.Evac = new(); plan.Spawns = Array.Empty<(int, int)>(); plan.Anchors = Array.Empty<(int, int)>();
        var main = Sites[0];
        switch (Objective)
        {
            case Objective.Hack: plan.Terminal = main.Goal; plan.ArenaTerminal = true; break;
            case Objective.Rescue: case Objective.Steal: plan.Captive = main.Goal; plan.ArenaCaptive = true; break;
            case Objective.Sabotage when Sites.Count >= 3:
                foreach (var s in Sites) plan.Sabotage.Add(s.Goal);      // one charge in each place
                plan.ArenaSabotage = true; break;
            case Objective.Decapitate when FinaleHunt && FinaleStages && Sites.Count >= 3:
                _relays = true; plan.Sabotage.Add(Sites[1].Seat); plan.Sabotage.Add(Sites[2].Seat);
                plan.ArenaSabotage = true; break;
            default: plan.Valid = false; break;
        }
        return plan;
    }

    // ── garrisons (src/Mission.Garrison.cs) ──
    /// SIGHTLINE_ASSETALARM=0: freeing the captive or lifting the drive makes no noise.
    public static bool AssetAlarm = true;
    readonly Dictionary<int, Mission.PodJob> _jobs = new();
    readonly Dictionary<Unit, (int x, int y)> _posts = new();
    const int ReactHear = 26;
    (int x, int y) _dropped;            // where the squad was put down: no patrol is routed past it

    void TakeJobs()
    {
        _jobs.Clear(); _posts.Clear();
        if (Players.FirstOrDefault(p => !p.IsVip) is { } lead) _dropped = (lead.X, lead.Y);
        if (Sites.Count == 0) return;
        foreach (var (k, v) in Mission.PodJobs) _jobs[k] = v;
        foreach (var e in Enemies) if (Job(e.PodId) == Mission.PodRole.Guard) _posts[e] = (e.X, e.Y);
        if (Vip != null) Vip.NoScan = CaptiveLocked && GarrisonLive;
    }
    Mission.PodRole Job(int pod) => _jobs.TryGetValue(pod, out var j) ? j.Role : Mission.PodRole.None;
    bool GarrisonLive => _jobs.Count > 0;

    /// The beat of a pod with a job. False for one without: it walks the old three points.
    bool JobBeat(int pod, Beat b, (int x, int y) home)
    {
        var role = Job(pod);
        if (role == Mission.PodRole.None) return false;
        if (role == Mission.PodRole.Patrol)
        {
            // door to door: one entrance of every place, the ones facing the next leg
            var walk = Grid.CostMap(home.x, home.y, null, out _, 99999);
            var from = home;
            foreach (var s in Sites.OrderBy(s => Util.TileDist(s.Centre.x, s.Centre.y, home.x, home.y)))
            {
                var d = s.Doors.Where(q => Grid.IsFloor(q.ox, q.oy) && walk[q.ox, q.oy] >= 0
                                           && Util.TileDist(q.ox, q.oy, _dropped.x, _dropped.y) >= LandingClear - 2)
                    .OrderBy(q => Util.TileDist(q.ox, q.oy, from.x, from.y)).ThenBy(q => q.ox * 100 + q.oy).Select(q => ((int x, int y, int ox, int oy)?)q).FirstOrDefault();
                if (d is { } at) { b.Points.Add((at.ox, at.oy)); from = (at.ox, at.oy); }
            }
        }
        if (b.Points.Count < 2) { b.Points.Clear(); b.Points.Add(home); }
        b.Holds = role == Mission.PodRole.Guard;
        return true;
    }

    /// A floor that could not be made to work is gone, and what stood on it stands under it (never seen in
    /// STOREYTEST's boards; the check is there so that nothing can be stranded).
    void SettleStorey()
    {
        if (!Mission.SettleStorey(Grid, Sites, Players)) return;
        var s = Sites.First(q => q.Upper != null);
        var used = new HashSet<(int, int)>();
        (int x, int y) Down((int x, int y) t)
        {
            if (t.x < Grid.W) return t;
            var to = s.Tiles.Where(q => Grid.IsFloor(q.x, q.y) && !s.OnStair(q.x, q.y) && !IsOccupiedByOther(q.x, q.y, null) && !used.Contains(q))
                .OrderBy(q => Util.TileDist(q.x, q.y, Atlas.X(t.x), t.y)).ThenBy(q => q.x * 100 + q.y).First();
            used.Add(to); return to;
        }
        foreach (var e in Players.Concat(Enemies)) { (e.X, e.Y) = Down((e.X, e.Y)); e.SyncPos(); }
        if (HasTerminal) Terminal = Down(Terminal);
        for (int i = 0; i < SabotageSites.Count; i++) SabotageSites[i] = Down(SabotageSites[i]);
        if (HasLoot) LootTile = Down(LootTile);
        foreach (var e in _posts.Keys.ToList()) _posts[e] = (e.X, e.Y);
        Grid.ClearFloors(); Grid.Height[s.High.x, s.High.y] = 0;
        foreach (var (x, y) in s.Ladders.Select(l => (l.x, l.y)).Append(s.Low).Append(s.High)) Grid.Ways[x, y] = WayUp.None;
        s.Upper = null; s.GoalUp = false;
    }

    /// Everything this mission needs the squad to be able to walk to.
    IEnumerable<(int x, int y)> MustReach()
    {
        foreach (var p in Players) yield return (p.X, p.Y);
        foreach (var e in Enemies) yield return (e.X, e.Y);
        foreach (var t in EvacZone) yield return t;
        foreach (var t in PendingEvac) yield return t;
        if (HasTerminal) yield return Terminal;
        foreach (var s in SabotageSites) yield return s;
        if (HasLoot) yield return LootTile;
        if (CachePresent) yield return (CacheX, CacheY);
    }
}

public partial class Game
{
    /// The board as text, double resolution, for a fight log (SIGHTLINE_AILOG) or a failing board test.
    /// P soldier, V captive/VIP, a-z pod, O objective, E exit, # o cover, B barrel, ~ rift, 1-3 height, > < v ^ a ramp up that way, = a ladder; | - wall, : . window, + door.
    public string BoardText()
    {
        var sb = new System.Text.StringBuilder();
        char EH(EdgeKind k) => k switch { EdgeKind.High => '-', EdgeKind.Low => '.', EdgeKind.Door => '+', _ => ' ' };
        char EV(EdgeKind k) => k switch { EdgeKind.High => '|', EdgeKind.Low => ':', EdgeKind.Door => '+', _ => ' ' };
        char Tile(int x, int y)
        {
            if (Vip != null && Vip.Alive && (Vip.X, Vip.Y) == (x, y)) return 'V';
            if (Players.Any(p => p.Alive && (p.X, p.Y) == (x, y))) return 'P';
            if (Hvt != null && Hvt.Alive && (Hvt.X, Hvt.Y) == (x, y)) return 'H';
            if (Enemies.FirstOrDefault(e => e.Alive && (e.X, e.Y) == (x, y)) is { } f) return (char)('a' + Math.Clamp(f.PodId, 0, 25));
            if (HasTerminal && Terminal == (x, y) || SabotageSites.Contains((x, y)) || HasLoot && LootTile == (x, y)) return 'O';
            if (EvacZone.Contains((x, y)) || PendingEvac.Contains((x, y))) return 'E';
            if (Grid.Barrel[x, y]) return 'B';
            if (Grid.Tiles[x, y] == TileType.HighCover) return '#';
            if (Grid.Tiles[x, y] == TileType.LowCover) return 'o';
            if (Grid.IsRift(x, y)) return '~';
            if (Grid.WayAt(x, y) is var w && w != WayUp.None) return w >= WayUp.LadderE ? '=' : "><v^"[(int)w - 1];
            return Grid.Height[x, y] > 0 ? (char)('0' + Grid.Height[x, y]) : ' ';
        }
        for (int y = 0; y <= Grid.H; y++)
        {
            for (int x = 0; x < Grid.AW; x++) sb.Append(' ').Append(EH(Grid.EdgeHAt(x, y)));
            sb.Append('\n'); if (y == Grid.H) break;
            for (int x = 0; x < Grid.AW; x++) sb.Append(EV(Grid.EdgeVAt(x, y))).Append(Tile(x, y) is ' ' ? (SiteAt(x, y) != null ? ',' : ' ') : Tile(x, y));
            sb.Append($"  {y}\n");
        }
        return sb.ToString();
    }
}
