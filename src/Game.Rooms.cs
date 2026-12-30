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
    public Mission.Site SiteAt(int x, int y) => Sites.FirstOrDefault(s => s.Floors.Any(f => f.Contains(x, y)));

    bool RoomsLive => Mission.Rooms && Edges.Enabled && BigBoard && Mode == GameMode.Campaign;
    bool FinaleHunt => Mode == GameMode.Campaign && _run.Mission >= Run.MaxMissions && Objective == Objective.Decapitate;

    /// Lay out this mission's sites and seat the objective in them. The plan that comes back says which
    /// categories the rooms own, so Build keeps their furniture instead of clearing a 3x3 around the site.
    Mission.SitePlan PlanSites(int n, Mission.SitePlan plan)
    {
        Sites = new(); Mission.PendingRooms = null; Mission.PodJobs.Clear();
        _relays = false; _wardFell = 0; _failing = false; _shell = false; _midWard = null; _unmet.Clear(); _stepped.Clear(); _steppedTurn = 0; _standTold = false; _wardBacks = 0; ClearRelight();
        if (!RoomsLive) return plan;
        if (Mission.TowerFloors(n, Objective, _run.MapSeed, Act) is var floors && floors > 0 && (Grid.W, Grid.H) == (Mission.TowerBoardW, Mission.TowerBoardH))
            return PlanTower(n, floors);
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

    /// The one place of this mission is a tower: the task high up, the way out on the roof.
    Mission.SitePlan PlanTower(int n, int floors)
    {
        Sites = Mission.PlanTower(_run.MapSeed, n, Objective, floors, _run.CheckpointUsed, _run.MapRule);
        Mission.PendingRooms = Sites; Mission.PendingObjective = Objective;
        var all = MainSite.Floors.ToList(); var goal = MainSite.Goal;
        var plan = new Mission.SitePlan { Layout = -1, GateSpent = true, Valid = true, Sabotage = new(), Evac = new(), Spawns = Array.Empty<(int, int)>(), Anchors = Array.Empty<(int, int)>() };
        switch (Objective)
        {
            case Objective.Hack: plan.Terminal = goal; plan.ArenaTerminal = true; break;
            case Objective.Rescue: case Objective.Steal: plan.Captive = goal; plan.ArenaCaptive = true; break;
            case Objective.Sabotage: foreach (int f in Mission.ChargeFloors(all.Count)) plan.Sabotage.Add(all[f].Seat); plan.ArenaSabotage = true; break;
            case Objective.Decapitate when FinaleHunt:
                _relays = true; foreach (int f in Mission.RelayFloors(all.Count)) plan.Sabotage.Add(all[f].Seat);
                plan.ArenaSabotage = true; break;
        }
        plan.Evac.AddRange(all[^1].Pad()); plan.ArenaEvac = true;
        return plan;
    }

    /// What the briefing says about a tower: which floor, and where the way out is. Null without one.
    string TowerBrief()
    {
        if (!Atlas.Tall || MainSite is not { Tower: true }) return null;
        if (RoofFight) return RoofBrief();
        static string Name(int f) => f == 0 ? "the ground floor" : f == Atlas.Top ? "the roof" : $"floor {f}";
        string On(int x) => Name(Grid.FloorAt(x));
        string task = HasTerminal ? $"The terminal is on {On(Terminal.x)}" : HasLoot ? $"What you came for is on {On(LootTile.x)}" : HasHvt && Hvt != null ? $"The target is on {On(Hvt.X)}"
            : Vip != null && Grid.FloorAt(Vip.X) > 0 ? $"The captive is on {On(Vip.X)}"
            : HasSabotage ? "The charges go on " + string.Join(", ", SabotageSites.Select(s => Grid.FloorAt(s.x)).OrderBy(f => f).Select(Name)) : "They are spread over the floors";
        return (Atlas.Top + 1 == Mission.OpeningFloors ? _run.Mission == 1 ? "THIS ACT GOES UP — " : "THREE FLOORS — " : "THE TOWER — ") + task + (EvacZone.Concat(PendingEvac).Any(t => Grid.FloorAt(t.x) == Atlas.Top) ? ", the way out is on the roof" : "") + ". The stair hides you, a ladder shows you" + (Mission.RunsOn(1, Atlas.Top + 1) ? "; on floor 1 two hang side by side." : ".");
    }

    /// The ground floor is built one of seven ways and the fog hides which: what it is, and how to use it (docs/TOWER.md section 20). The finale's brief is long enough.
    string GroundBrief() => !Atlas.Tall || RoofFight || MainSite is not { Tower: true } s ? null : GroundAdvice(s.Name) is { } how ? $"{s.Name} — {how}" : null;
    internal static string GroundAdvice(string plan) => plan switch
    {
        "PILLAR HALL"  => "open on three sides, no rooms. You are seen from everywhere in there: go from pillar to pillar",
        "LOADING DOCK" => "blind walls and one wide gate with crates behind it. The small doors are the long way round, and the quiet one",
        "SHOPFRONTS"   => "four shops, each with a door and windows on the street, and one arcade behind them all. Go in by one, come out by another",
        "BACK ROOMS"   => "a corridor with shut rooms on both sides. Nobody sees far: open doors with a second soldier ready",
        "SPLIT LOBBY"  => "two halves with glass and one door between them. The stair is in one, the ladder outside the other",
        "COLONNADE"    => "the house stands on columns and the rooms begin seven tiles in. Fight your way in under it, from column to column",
        "LOBBY"        => "one large hall with a small room on either side. Cross it along the rooms, not through the middle",
        _ => null,
    };

    /// Where hostiles who arrive later come into a tower: up behind the squad, a floor below its lowest soldier, on
    /// ground nobody sees and a walk away. While somebody is still in the street or the lobby: up the street.
    List<(int x, int y)> TowerArrivals(int most = 99)
    {
        var squad = Players.Where(p => p.Alive && !p.Downed && !p.IsVip).ToList(); if (squad.Count == 0) squad = Players.Where(p => p.Alive).ToList();
        if (squad.Count == 0) return new();
        int f = Math.Min(most, Math.Max(0, squad.Min(p => Grid.FloorAt(p.X)) - 1));
        var walk = squad.Select(p => Grid.CostMap(p.X, p.Y, null, out _, 99999, toward: true)).ToList();
        List<(int x, int y)> From(int floor) => Enumerable.Range(0, Grid.AW * Grid.H).Select(k => (x: k % Grid.AW, y: k / Grid.AW)).Where(t => Grid.FloorAt(t.x) == floor
            && Grid.IsFloor(t.x, t.y) && (floor > 0 || t.x == 0 || t.y == 0 || t.x == Grid.W - 1 || t.y == Grid.H - 1)
            && !IsOccupiedByOther(t.x, t.y, null) && walk.All(w => w[t.x, t.y] >= 16) && !SquadSeesTile(t.x, t.y)).ToList();
        var at = From(f);
        return at.Count > 0 || f == 0 ? at : From(0);
    }

    /// Who comes to stop a freed captive comes from both sides: the first from below, the second lands where the way out is, as
    /// on a big board, and so on in turn. Here: the pad's own floor, off the pad and out of sight. Empty while the squad sees all of it, or with the way out on the ground.
    List<(int x, int y)> PadArrivals()
    {
        int f = Grid.FloorAt(EvacZone.First().x); var at = new List<(int x, int y)>();
        if (f > 0) for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++)
            if (Grid.FloorAt(x) == f && Grid.IsFloor(x, y) && !IsOccupiedByOther(x, y, null) && !SquadSeesTile(x, y)
                && EvacZone.All(t => Util.ChebyDist(t.x, t.y, x, y) >= WithdrawalStandoff) && Players.All(p => !p.Alive || Util.TileDist(p.X, p.Y, x, y) >= WithdrawalStandoff || Grid.FloorAt(p.X) != f)) at.Add((x, y));
        return at;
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
        _jobs.Clear(); _posts.Clear(); TakeReserve();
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
            if (MainSite.Tower)
            {
                // up through the floors and down again, by what each of them is about; from the lobby it
                // is the lower floors only, so that the squad meets it there
                var seats = Storeys.Held ? MainSite.Floors.SkipLast(3).Select(s => s.Seat).ToList() : MainSite.Floors.SkipLast(1).Skip(1).Select(s => s.Seat).ToList();
                if (seats.Count < 2) seats = MainSite.Floors.Take(2).Select(s => s.Seat).ToList();
                b.Points.AddRange(seats); for (int i = seats.Count - 2; i > 0; i--) b.Points.Add(seats[i]);
                b.Holds = false; return true;
            }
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
        // a tower floor by floor, any other board in one piece
        foreach (var (x0, x1) in Atlas.Tall ? Grid.Pages().Select(p => (p.x0, p.x1)) : new[] { (0, Grid.AW) })
        for (int y = 0; y <= Grid.H; y++)
        {
            if (x0 > 0 && (y < Mission.TowerY - (MainSite?.Floors.Last().Out ?? 0) || y > Mission.TowerY + Mission.TowerD + 1)) continue;
            for (int x = x0; x < x1; x++) sb.Append(' ').Append(EH(Grid.EdgeHAt(x, y)));
            sb.Append('\n'); if (y == Grid.H) break;
            for (int x = x0; x < x1; x++) sb.Append(EV(Grid.EdgeVAt(x, y))).Append(Tile(x, y) is ' ' ? (SiteAt(x, y) != null ? ',' : ' ') : Tile(x, y));
            sb.Append($"  {y}\n");
        }
        return sb.ToString();
    }
}
