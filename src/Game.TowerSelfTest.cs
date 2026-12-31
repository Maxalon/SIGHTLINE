using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_TOWERTEST — the towers of act 2 (src/Mission.Tower.cs, docs/TOWER.md) on real boards: with 4, 5
    /// and 6 floors, every objective a tower takes. Every tile can be reached and left, by the stairs alone and by
    /// the ladders alone; sight, distance, sound, drops and falls between floors hold; the picture and the pointer
    /// agree on every floor; and a mission saved inside a tower plays on as if it had never been left.
    public static string TowerSelfTest(int seeds = 14)
    {
        var fails = new List<string>();
        void Fail(string s) { if (fails.Count < 14) fails.Add(s); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, act0 = Storeys.Act2, scan0 = Vision.Enabled; int tower0 = Storeys.Tower; bool top0 = Heights.OneFloor; string note = "";
        try
        {
            Storeys.Act2 = false; Storeys.Tower = 0;
            for (int m = 1; m <= Run.MaxMissions; m++) if (Mission.TowerFloors(m, Objective.Hack, m * 7) != 0) Fail("a tower without SIGHTLINE_ACT=2 or SIGHTLINE_TOWER");
            Storeys.Act2 = true; var counts = new HashSet<int>();
            for (int s = 0; s < 60; s++) for (int m = 1; m <= Run.MaxMissions; m++) foreach (Objective o in Enum.GetValues<Objective>())
            {
                int n = Mission.TowerFloors(m, o, s); bool may = m < Run.MaxMissions ? o != Objective.Defend : o == Objective.Decapitate;
                if (may != n > 0 || n > 0 && (m < Mission.TowerFrom ? n != Mission.OpeningFloors : n is < 4 or > 6)) Fail($"mission {m} {o} has {n} floors"); if (n > 3) counts.Add(n);
            }
            if (counts.Count != 3) Fail("not every height is dealt");
            foreach (var why in Mission.DeckTrouble()) Fail(why);

            BoardCurve = true; int cleared = Mission.TowersCleared, shut = Mission.TowersShut, boards = 0, sees = 0, falls = 0, guards = 0, above = 0, feet = 0, lined = 0; double ms = 0, worst = 0, flatMs = 0;
            var decks = new HashSet<string>(); var held = new HashSet<int>();
            for (int floors = 4; floors <= 6; floors++) for (int seed = 0; seed < seeds; seed++) foreach (var obj in RoomTestObjectives)
            {
                int m = 3 + (seed * 5 + (int)obj * 3 + floors) % 7;
                Storeys.Tower = floors; long tick = System.Diagnostics.Stopwatch.GetTimestamp();
                var g = StageBoard(seed * 100 + m + floors * 5000, m, obj, seed % 3 * 4); var gr = g.Grid;
                double took = System.Diagnostics.Stopwatch.GetElapsedTime(tick).TotalMilliseconds; string at = $"seed{seed} m{m} {g.Objective} x{floors}";
                if (g.Objective == Objective.Defend) { if (g.MainSite is { Tower: true }) Fail($"{at}: a tower to hold"); continue; }
                boards++; ms += took; if (boards > 1) worst = Math.Max(worst, took);
                if (g.MainSite is not { Tower: true } t || t.Floors.Count() != floors || Atlas.Top != floors - 1) { Fail($"{at}: no tower of {floors} floors"); continue; }
                var all = t.Floors.ToList(); foreach (var f in all) decks.Add(f.Name);
                if (all.Select(f => f.Name).Distinct().Count() != floors) Fail($"{at}: the same floor twice");
                var p0 = g.Players.First(p => !p.IsVip);
                if (Mission.TowerTrouble(gr, t, p0.X, p0.Y, out _) is { } bad) Fail($"{at}: somebody is shut in, or out, on the {bad.Name}");
                var to = gr.CostMap(p0.X, p0.Y, null, out _, 99999); var back = gr.CostMap(p0.X, p0.Y, null, out _, 99999, toward: true);
                foreach (var q in g.MustReach()) if (to[q.x, q.y] < 0 || back[q.x, q.y] < 0) Fail($"{at}: {q} cannot be reached and left on foot");
                feet += LadderFeet(gr, all, at, Fail); Heights.OneFloor = false; if (LadderFeet(gr, all, at, null) < 0) lined++; Heights.OneFloor = top0;
                for (int f = 0; f < floors; f++)
                {
                    var s = all[f]; int cover = s.Tiles.Count(q => gr.Tiles[q.x, q.y] != TileType.Floor);
                    if (cover * 100 < s.Tiles.Count * 4 || cover * 100 > s.Tiles.Count * 30) Fail($"{at}: {cover} pieces of cover on the {s.Name}, {s.Tiles.Count} tiles");
                    if (f > 0 && s.Doors.Count < 2) Fail($"{at}: {s.Doors.Count} ways up to the {s.Name}");
                    foreach (var q in s.Tiles) if (gr.LevelAt(q.x, q.y) - gr.HeightAt(q.x, q.y) != 2 * f || gr.FloorAt(q.x) != f) { Fail($"{at}: ({q.x},{q.y}) of floor {f} is at level {gr.LevelAt(q.x, q.y)}"); break; }
                }
                // the task under the roof, the way out on it
                var exit = g.EvacZone.Concat(g.PendingEvac).Distinct().ToList();
                if (g.Objective is not (Objective.Eliminate or Objective.Decapitate) && (exit.Count != 8 || exit.Any(q => gr.FloorAt(q.x) != floors - 1))) Fail($"{at}: the exit is not a pad on the roof");
                if (g.HasTerminal && gr.FloorAt(g.Terminal.x) != floors - 2 || g.HasLoot && gr.FloorAt(g.LootTile.x) != floors - 2 || g.Vip != null && gr.FloorAt(g.Vip.X) != floors - 2) Fail($"{at}: the task is not under the roof");
                if (g.HasHvt && gr.FloorAt(g.Hvt.X) != floors - 2) Fail($"{at}: the target is not under the roof");
                if (g.HasSabotage && g.SabotageSites.Select(q => gr.FloorAt(q.x)).Distinct().Count() != 3) Fail($"{at}: two charges on one floor");
                foreach (var e in g.Enemies) { if (!gr.IsFloor(e.X, e.Y)) Fail($"{at}: {e.Cls} stands in something"); guards++; if (gr.FloorAt(e.X) > 0) above++; held.Add(gr.FloorAt(e.X)); }
                Storeys.Tower = 0; Storeys.Act2 = false; tick = System.Diagnostics.Stopwatch.GetTimestamp(); var flat = StageBoard(seed * 100 + m + floors * 5000, m, obj, seed % 3 * 4); flatMs += System.Diagnostics.Stopwatch.GetElapsedTime(tick).TotalMilliseconds; Storeys.Act2 = true;
                if (flat.Enemies.Count + flat.HeldBack != g.Enemies.Count + g.HeldBack) Fail($"{at}: {g.Enemies.Count + g.HeldBack} hostiles in the tower, {flat.Enemies.Count + flat.HeldBack} without one");
                Storeys.Tower = floors; g = StageBoard(seed * 100 + m + floors * 5000, m, obj, seed % 3 * 4);      // the flat board took the atlas with it
                foreach (var q in all.SelectMany(f => f.Tiles)) if (g.Grid.WayAt(q.x, q.y) == WayUp.None && MathF.Abs(View3D.TopOf(g.Grid, q.x, q.y) - View3D.StandAt(g.Grid, q.x, q.y)) > 0.01f) { Fail($"{at}: the props on ({q.x},{q.y}) are drawn {View3D.TopOf(g.Grid, q.x, q.y):0.0} high, whoever stands there at {View3D.StandAt(g.Grid, q.x, q.y):0.0}"); break; }
                if (seed < 5) TowerRules(g, at, Fail, ref sees, ref falls);
                if (seed == 0) TowerPicture(g, at, Fail);
            }
            string climb = TowerClimb(Fail);
            if (decks.Count != 8 + (Run.NewMapRule > 1 ? Mission.GroundNames.Length - 1 : 0) + (Run.NewMapRule > 3 ? Mission.VaultPlans - 1 : 0)) Fail($"only {decks.Count} different floors are ever built");
            if (sees == 0) Fail("vacuous: nobody ever sees somebody on another floor"); if (falls == 0) Fail("vacuous: no edge to fall two floors from");
            if (feet == 0 || lined == 0) Fail($"vacuous: {feet} ladder feet, {lined} towers where two holes line up");
            if (held.Count < 5) Fail($"hostiles are only ever on {held.Count} floors");
            if (Mission.TowersShut > shut) Fail($"{Mission.TowersShut - shut} towers could not be opened up");
            if ((Mission.TowersCleared - cleared) * 20 > boards) Fail($"{Mission.TowersCleared - cleared} floors had to be cleared on {boards} boards");
            string force = TowerForce(Fail), wire = TowerWire(Fail), twins = OnOldMaps(() => TowerTwins(Fail)) + ", " + DealtTwins(5000, 24, true, Fail), roof = RoofTests(Fail), open = OpeningTests(Fail), look = OnOldMaps(() => LastLookTests(Fail)) + ", " + LookAroundTests(Fail), edgeTests = FallTests(Fail), ground = GroundTests(Fail) + "; " + LastOneTests(Fail);
            note = $"{boards} towers, {decks.Count} decks, {above * 100 / Math.Max(1, guards)}% of the force upstairs on {held.Count} floors, {Mission.TowersCleared - cleared} cleared, {sees} lines between floors, {lined} towers with two holes in line, {falls} deep edges, {ground}; {ms / Math.Max(1, boards):0} ms a tower (worst {worst:0}), {flatMs / Math.Max(1, boards):0} ms the same mission without one; {wire}, {force}, {twins}, {roof}, {edgeTests}"; note += ", " + climb + "; " + open + "; " + look;
        }
        catch (Exception e) { Fail($"threw: {e}"); }
        finally { Heights.OneFloor = top0; Storeys.Act2 = act0; Storeys.Tower = tower0; Vision.Enabled = scan0; BoardCurve = curve0; Cfg.SetBoard(w0, h0, t0); Mission.PendingRooms = null; Atlas.Clear(); View3D.FloorPin = -1; View3D.ForgetFloors(); }
        return (fails.Count == 0 ? "TOWERTEST: PASS" : "TOWERTEST: FAIL") + $" ({note})" + (fails.Count > 0 ? "\n  " + string.Join("\n  ", fails) : "");
    }

    /// Whoever walks by the map of the way to a place never stops at the foot of a ladder: from there one turn's walk comes nearer. The
    /// number of feet looked at, or -1 with `fail` null and somebody stopping.
    static int LadderFeet(Grid gr, List<Mission.Site> all, string at, Action<string> fail)
    {
        int n = 0;
        foreach (var goal in all.Skip(1).Select(s => s.Seat))
        {
            var way = gr.CostMap(goal.x, goal.y, null, out _, 99999, toward: true);
            for (int x = 0; x < gr.AW; x++) for (int y = 0; y < gr.H; y++)
            {
                if (gr.WayAt(x, y) < WayUp.LadderE || way[x, y] <= 0 || (x, y) == goal) continue;
                var step = gr.CostMap(x, y, null, out _, 12); bool nearer = false; n++;
                for (int a = 0; a < gr.AW && !nearer; a++) for (int b = 0; b < gr.H && !nearer; b++) nearer = step[a, b] > 0 && way[a, b] >= 0 && way[a, b] < way[x, y];
                if (nearer) continue;
                if (fail == null) return -1;
                fail($"{at}: at the ladder ({x},{y}) the way to floor {gr.FloorAt(goal.x)} goes no further");
            }
        }
        return n;
    }

    /// What makes the climb worth playing (docs/TOWER.md §3): the ground floor and the floor of the task are held, the ladder
    /// passes every second floor, the squad lands by the house, and the way out is no longer for it. Each against its own switch.
    static string TowerClimb(Action<string> fail)
    {
        var was = (Storeys.LongLadder, Storeys.Held, Storeys.NearPad, Storeys.AtTheCorner); bool pod = Mission.LonePod; int boards = 0; var sum = new double[2, 2];
        static double Out(Game g, (int x, int y) seat) { var d = g.Grid.CostMap(seat.x, seat.y, null, out _, 99999); return g.EvacZone.Concat(g.PendingEvac).Min(q => d[q.x, q.y]) / 2.0; }
        void All(bool on) => Storeys.LongLadder = Storeys.Held = Storeys.NearPad = Storeys.AtTheCorner = on;
        try
        {
            for (int floors = 4; floors <= 6; floors++) for (int seed = 0; seed < 8; seed++) foreach (var obj in new[] { Objective.Hack, Objective.Steal, Objective.Eliminate })
            {
                Storeys.Tower = floors; string at = $"climb seed{seed} {obj} x{floors}"; int m = 3 + seed % 7, bodies = -1; boards++;
                Game Stage() => StageBoard(seed * 100 + floors, m, obj, seed % 3 * 4);
                for (int k = 0; k < 2; k++)
                {
                    All(k == 1); var g = Stage(); var gr = g.Grid; var all = g.MainSite.Floors.ToList(); var p0 = g.Players.First(p => !p.IsVip);
                    var from = gr.CostMap(p0.X, p0.Y, null, out _, 99999); var seat = all[floors - 2].Seat; sum[k, 0] += from[seat.x, seat.y] / 2.0;
                    if (obj != Objective.Eliminate) { sum[k, 1] += Out(g, seat); }
                    if (bodies >= 0 && bodies != g.Enemies.Count) fail($"{at}: {bodies} hostiles became {g.Enemies.Count}"); bodies = g.Enemies.Count;
                    if (k == 0) continue;
                    var held = g.Enemies.Select(e => gr.FloorAt(e.X)).ToHashSet();
                    if (g.Enemies.Select(e => e.PodId).Distinct().Count() >= 2 && (!held.Contains(0) || !held.Contains(floors - 2))) fail($"{at}: nobody on the ground floor or on the floor of the task");
                    foreach (var p in g.Players.Where(p => gr.FloorAt(p.X) == 0)) foreach (var e in g.Enemies.Where(e => gr.FloorAt(e.X) == 0))
                        if (Util.TileDist(p.X, p.Y, e.X, e.Y) <= g.AlertRange) fail($"{at}: {e.Cls} stands {Util.TileDist(p.X, p.Y, e.X, e.Y):0} tiles from where the squad lands");
                    for (int f = 1; f < floors - 1; f++)
                    {
                        var up = all[f].Ladders[0]; int land = all[f - 1].Ladders[0].x - all[f - 1].X + all[f].X;
                        double walk = gr.CostMap(land, all[f].Y + Mission.TowerD - 1, null, out _, 99999)[up.x, up.y] / 2.0;
                        if (Mission.RunsOn(f, floors) ? walk > 4 : walk <= 4) fail($"{at}: on floor {f} the next ladder is {walk} tiles on");
                    }
                }
                // one switch at a time takes back its own thing
                All(true); var with = Stage(); int row = with.Players[0].Y;
                Storeys.AtTheCorner = false; if (Stage().Players[0].Y >= row) fail($"{at}: SIGHTLINE_TOWERSTART=0 does nothing"); All(true);
                Storeys.Held = false; if (Stage().Enemies.Any(e => Atlas.Tall && e.X < Cfg.GridW && e.PodId >= 0) && floors > 4) fail($"{at}: SIGHTLINE_TOWERPODS=0 leaves a pod on the ground floor"); All(true);
                if (obj != Objective.Eliminate && floors < 6)
                {
                    double near = Out(with, with.MainSite.Floors.ElementAt(floors - 2).Seat); Storeys.NearPad = false; var far = Stage();
                    if (Out(far, far.MainSite.Floors.ElementAt(floors - 2).Seat) < near + 3) fail($"{at}: SIGHTLINE_TOWEREXIT=0 does nothing"); All(true);
                }
                Storeys.LongLadder = false; if (Mission.RunsOn(1, floors)) fail($"{at}: SIGHTLINE_TOWERLADDER=0 does nothing"); All(true);
            }
            // a SABOTAGE with one pod: one of them walks the way in, the others keep the last charge, and nobody is added or exchanged
            int lone = 0; All(true);
            for (int floors = 4; floors <= 6; floors++) for (int seed = 0; seed < 8; seed++)
            {
                Storeys.Tower = floors; string at = $"lone pod seed{seed} x{floors}"; Game Stage(bool on) { Mission.LonePod = on; return StageBoard(seed * 100 + floors, 3 + seed % 3, Objective.Sabotage); }
                var (off, on) = (Stage(false), Stage(true)); int Pods(Game g) => g.Enemies.Select(e => e.PodId).Distinct().Count(); int On(Game g, bool low) => g.Enemies.Count(e => low ? g.Grid.FloorAt(e.X) <= 1 : g.Grid.FloorAt(e.X) == floors - 2);
                string Who(Game g) => string.Join(" ", g.Enemies.Select(e => $"{e.Cls}{e.MaxHp}").Order()); if (Who(off) != Who(on)) fail($"{at}: {Who(off)} became {Who(on)}");
                if (Pods(off) > 1) { if (string.Join(" ", off.Enemies.Select(e => (e.X, e.Y))) != string.Join(" ", on.Enemies.Select(e => (e.X, e.Y)))) fail($"{at}: {Pods(off)} pods, and somebody moved"); continue; }
                lone++; if (Pods(on) != 2 || On(on, true) != 1 || On(on, false) != on.Enemies.Count - 1) fail($"{at}: {Pods(on)} pods, {On(on, true)} on the way in, {On(on, false)} at the last charge");
            }
            if (lone < 5) fail($"lone pod: {lone} boards of 24 to look at");
            // no other task in a tower has a single pod, so none needs that rule (docs/TOWER.md 16)
            foreach (var o in new[] { Objective.Hack, Objective.Steal, Objective.Rescue }) for (int m = 3; m <= 9; m++) for (int seed = 0; seed < 2; seed++)
            { Storeys.Tower = 4 + (m + seed) % 3; var g = StageBoard(seed * 100 + m, m, o); if (g.Enemies.Select(e => e.PodId).Distinct().Count() < 2) fail($"{o} seed{seed} m{m}: one pod holds the whole tower"); }
        }
        finally { (Storeys.LongLadder, Storeys.Held, Storeys.NearPad, Storeys.AtTheCorner) = was; Mission.LonePod = pod; }
        int exits = boards * 2 / 3; string note = $"climb: {boards} towers, {sum[0, 0] / boards:0}->{sum[1, 0] / boards:0} tiles to the task, {sum[0, 1] / exits:0}->{sum[1, 1] / exits:0} from there to the pad";
        if (sum[1, 0] >= sum[0, 0] * 0.85 || sum[1, 1] > sum[0, 1] + exits) fail(note + ": the walk did not get shorter, or the way out longer");
        return note;
    }

    static void TowerRules(Game g, string at, Action<string> fail, ref int sees, ref int falls)
    {
        var gr = g.Grid; var all = g.MainSite.Floors.ToList();
        bool Between(int wx, int y, int lo, int hi) => all.Skip(lo + 1).Take(hi - lo - 1).Any(s => s.Contains(wx - all[0].X + s.X, y));
        var tiles = all.SelectMany(s => s.Tiles).Where(t => gr.IsFloor(t.x, t.y)).ToList();
        for (int i = 0; i < tiles.Count; i += 3) for (int j = i + 1; j < tiles.Count; j += 7)
        {
            var (a, b) = (tiles[i], tiles[j]); int fa = gr.FloorAt(a.x), fb = gr.FloorAt(b.x), gap = Math.Abs(fa - fb); if (gap == 0) continue;
            if (Util.ChebyDist(a.x, a.y, b.x, b.y) < 2 * gap || Util.TileDist(a.x, a.y, b.x, b.y) < 2 * gap) fail($"{at}: {a} and {b} are {gap} floors and {Util.ChebyDist(a.x, a.y, b.x, b.y)} tiles apart");
            bool ab = gr.CanSee(a.x, a.y, b.x, b.y);
            if (ab != gr.CanSee(b.x, b.y, a.x, a.y)) fail($"{at}: {a} and {b} do not see each other both ways");
            if (!ab) continue;
            sees++; var low = fa < fb ? a : b;
            if (gap >= 2 && Between(Atlas.X(low.x), low.y, Math.Min(fa, fb), Math.Max(fa, fb))) fail($"{at}: {a} sees {b} through a floor");
        }
        foreach (var t in tiles) foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
        {
            var o = gr.Across(t.x, t.y, dx, dy); if (o.x < 0) continue;
            int d = gr.LevelAt(o.x, o.y) - gr.LevelAt(t.x, t.y), c = gr.LevelStep(t.x, t.y, o.x, o.y);
            if (d > 0 && gr.FloorAt(o.x) - gr.FloorAt(t.x) > 1) fail($"{at}: from {t} one step up leads to {o}");
            if (d < -Heights.Max) { falls++; if (c >= 0) fail($"{at}: {t} to {o} is a walk of {-d} levels down"); }
        }
        float quiet = Atlas.Ear(all[0].Seat.x, all[0].Seat.y, all[2].Seat.x, all[2].Seat.y);
        if (quiet < 2 * Atlas.Muffle) fail($"{at}: two floors swallow nothing, {quiet:0}");
    }

    /// Every floor in view: what the picture shows on a tile is what the pointer finds there, the section's rows are
    /// where they are drawn, and the camera has risen with the floor.
    static void TowerPicture(Game g, string at, Action<string> fail)
    {
        Vision.Enabled = false; g.Phase = Phase.PlayerTurn; var gr = g.Grid; View3D.FloorPin = 0; View3D.CheckFloors(g);
        if (View3D.TopFloor != Atlas.Top) fail($"{at}: the picture knows of {View3D.TopFloor} floors");
        System.Numerics.Vector2? spot = null;
        for (int f = 0; f <= Atlas.Top; f++)
        {
            View3D.FloorPin = f; View3D.CheckFloors(g); var cam = g.Cam3D; int bad = 0; var s = g.MainSite.Floors.ElementAt(f);
            foreach (var t in s.Tiles)
            {
                if (s.OnStair(t.x, t.y)) continue;
                var p = View3D.ToScreen(View3D.TileWorld(t.x, t.y, View3D.AltPublic(gr.LevelAt(t.x, t.y))), cam);
                if (!View3D.PickTile(gr, p, cam, out int px, out int py) || (px, py) != t && gr.FloorAt(px) != f) bad++;
            }
            if (bad > 0) fail($"{at}: on floor {f} the pointer misses {bad} of {s.Tiles.Count} tiles");
            var mid = View3D.ToScreen(View3D.TileWorld(s.X + 8, s.Y + 5, View3D.AltPublic(2 * f)), cam);
            if (spot is { } was && System.Numerics.Vector2.Distance(was, mid) > 1.5f) fail($"{at}: looking at floor {f} moves the building {System.Numerics.Vector2.Distance(was, mid):0} px"); spot ??= mid;
            var row = View3D.SectionRowPublic(f); var c = new System.Numerics.Vector2(row.X + row.Width / 2, row.Y + row.Height / 2);
            if (View3D.SectionAt(c) != f) fail($"{at}: the row of floor {f} is not where it is drawn");
        }
        View3D.FloorPin = -1; Vision.Enabled = true;
    }

    /// Fights staged on seeds that were picked for their building: they stay in the building they were picked for.
    static string OnOldMaps(Func<string> test)
    {
        int rule = Run.NewMapRule; Run.NewMapRule = 0;
        try { return test(); } finally { Run.NewMapRule = rule; }
    }

    /// Whole missions in towers, saved at every turn; some of the saves loaded into a game that was playing something
    /// else, and played on: the same rules state at every turn, to the end.
    static string TowerTwins(Action<string> fail)
    {
        int missions = 0, loads = 0, wires = 0, inside = 0, turns = 0;
        foreach (var (floors, obj, seed) in new[] { (4, Objective.Hack, 1), (6, Objective.Steal, 2), (5, Objective.Rescue, 3), (6, Objective.Sabotage, 4), (4, Objective.Eliminate, 5), (5, Objective.Decapitate, 6) })
        {
            Storeys.Tower = floors; BoardCurve = false; string at = $"twin {obj} x{floors}";
            var c = new TwinCase { Name = at, Obj = obj, Mission = 5, W = Mission.TowerBoardW, H = Mission.TowerBoardH, Seed = 900 + seed, Tough = 6 };
            var g = new Game().TwinStart(c); missions++;
            if (g.MainSite is not { Tower: true }) { fail($"{at}: not in a tower"); continue; }
            var snaps = new List<byte[]>(); var hashes = new List<ulong>(); var up = new List<bool>(); int fr = 0;
            while (snaps.Count < 80 && g.RunToCheckpoint(ref fr)) { g.MarkWritten(); snaps.Add(g.CaptureMission()); hashes.Add(g.RulesHash()); up.Add(g.Players.Any(p => p.Alive && g.Grid.FloorAt(p.X) > 0)); }
            if (snaps.Count < 3) { fail($"{at}: only {snaps.Count} turns"); continue; }
            foreach (int i in new[] { snaps.Count / 4, snaps.Count / 2, snaps.Count * 3 / 4, snaps.Count - 1 }.Distinct())
            {
                Cfg.SetBoard(26, 16); Util.Reseed(77 + i); int f2 = 0;
                var h = new Game { NoPersist = true, AutoPlay = true }; h.SetPolicy(c.Policy); h.StartMission(2); h.RunToCheckpoint(ref f2); h.ForcedObjective = obj;
                if (DecodeMission(DecOf(snaps[i])) is not { } snap) { fail($"{at}: the save of turn {i} does not read back"); break; }
                bool off = i == snaps.Count / 2; if (off) Storeys.Tower = 0;          // a save from a tower, opened without the switch
                try { h.RestoreMission(snap, 2); } finally { Storeys.Tower = floors; }
                loads++; if (up[i]) inside++; if (h.Enemies.Any(h.WireLive)) wires++;
                if (h.MainSite?.Floors.Count() != floors || Atlas.Top != floors - 1) { fail($"{at}: loaded without its floors"); break; }
                bool used = h._run.CheckpointUsed; if (off) Storeys.Tower = 0;
                for (int k = i; k < snaps.Count; k++)
                {
                    if (k > i && !h.RunToCheckpoint(ref f2)) { fail($"{at}: loaded at {i} it ended early, at {k}"); break; }
                    // sent in again after a wipe: this building was asked for by a switch, not by the run's act, so without the switch it is not built again
                    if (off && h._run.CheckpointUsed != used) break;
                    h.MarkWritten(); turns++; if (k > i) h.CaptureMission();
                    if (h.RulesHash() != hashes[k]) { fail($"{at}: loaded at {i} it differs at {k}"); break; }
                }
                Storeys.Tower = floors;
            }
        }
        if (inside < 8) fail($"vacuous: {inside} saves were loaded with somebody upstairs");
        if (wires == 0) fail("vacuous: no save was loaded with a live wire");
        return $"{missions} missions saved, {loads} loads ({inside} with the squad upstairs, {wires} with a live wire), {turns} turns compared";
    }
}
