using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_STOREYTEST — the rules of src/Storeys.cs one by one on a drawn house, then real boards: the floor
    /// is there on the missions it should be, everything on it can be walked to by the stair and without it, and
    /// the fight outside can be seen from it. Red with SIGHTLINE_STOREYS=0.
    public static string StoreySelfTest(int seeds = 10)
    {
        var fails = new List<string>();
        void Fail(string s) { if (fails.Count < 14) fails.Add(s); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve; string note = "";
        try
        {
            if (!Storeys.Enabled) Fail("the lever is off");
            StoreyRules(Fail);
            BoardCurve = true;
            int boards = 0, eligible = 0, with = 0, goals = 0, up = 0, tiles = 0, guards = 0, posted = 0, ladders = 0, outlook = 0; int c0 = Mission.StoreysCleared, d0 = Mission.StoreysDropped;
            var shells = new HashSet<string>();
            bool show = Environment.GetEnvironmentVariable("SIGHTLINE_AILOG") == "1"; int shown = 0;
            for (int seed = 0; seed < seeds; seed++) foreach (var obj in RoomTestObjectives) for (int m = 1; m <= Run.MaxMissions; m++)
            {
                var g = StageBoard(seed * 100 + m + 7000, m, obj, seed % 3 * 4); var gr = g.Grid;
                string at = $"seed{seed} m{m} {g.Objective} {gr.W}x{gr.H}";
                var s = g.Sites.FirstOrDefault(q => q.Upper != null);
                if (s == null && gr.Slab != null) Fail($"{at}: a floor over nothing");
                bool may = m >= Mission.StoreyFrom && m < Run.MaxMissions && g.Objective != Objective.Defend;
                if (s != null && !may) Fail($"{at}: a floor where there should be none");
                if (may && gr.Levels) eligible++;
                boards++;
                if (s == null) continue;
                with++; shells.Add(s.Name); var u = s.Upper; ladders += s.Ladders.Count;
                if (show && shown++ < 4) Console.WriteLine(at + " " + s.Name + "\n" + g.BoardText());
                var p0 = g.Players.First(p => !p.IsVip);
                int[,] Map(bool toward, params (int, int)[] shut) => gr.CostMap(p0.X, p0.Y, (x, y) => shut.Contains((x, y)), out _, 99999, toward: toward);
                var to = Map(false); var back = Map(true); var noStair = Map(false, s.High); var noLadder = Map(false, s.Ladders.Select(l => (l.x, l.y)).ToArray());
                foreach (var t in g.MustReach()) if (to[t.x, t.y] < 0 || back[t.x, t.y] < 0) Fail($"{at}: {t} cannot be reached and left on foot");
                foreach (var t in u.Tiles)
                {
                    if (!gr.InBounds(t.x, t.y) || gr.FloorAt(t.x) != 1) { Fail($"{at}: {t} is not on the floor"); continue; }
                    if (!gr.IsFloor(t.x, t.y)) continue;
                    tiles++;
                    if (to[t.x, t.y] < 0 || back[t.x, t.y] < 0) Fail($"{at}: {t} upstairs cannot be reached and left");
                    if (noStair[t.x, t.y] < 0) Fail($"{at}: {t} upstairs is only reached by the stair");
                    if (noLadder[t.x, t.y] < 0) Fail($"{at}: {t} upstairs is only reached by a ladder");
                }
                // from the windows a fair part of the street around the house is in view
                int seen = 0, street = 0;
                for (int x = Math.Max(0, s.X - 5); x < Math.Min(gr.W, s.X + s.W + 5); x++) for (int y = Math.Max(0, s.Y - 5); y < Math.Min(gr.H, s.Y + s.H + 5); y++)
                {
                    if (s.Contains(x, y) || !gr.IsFloor(x, y)) continue;
                    street++; if (u.Tiles.Any(t => gr.IsFloor(t.x, t.y) && Util.TileDist(t.x, t.y, x, y) <= Vision.BaseSight && gr.CanSee(t.x, t.y, x, y))) seen++;
                }
                if (seen * 3 >= street) outlook++;
                int rim = 0, windows = 0;
                foreach (var t in u.Tiles) foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    if (!u.Contains(t.x + dx, t.y + dy) && !s.OnStair(t.x - u.X + s.X + dx, t.y + dy)) { rim++; if (gr.EdgeBetween(t.x, t.y, t.x + dx, t.y + dy) == EdgeKind.Low) windows++; }
                if (windows * 100 < rim * 35 || windows * 100 > rim * 85) Fail($"{at}: {windows} windows in {rim} tiles of outer wall upstairs");
                int gu = g.Enemies.Count(e => gr.FloorAt(e.X) > 0); guards += gu; if (gu > 0) posted++;
                Storeys.Enabled = false; var flat = StageBoard(seed * 100 + m + 7000, m, obj, seed % 3 * 4); Storeys.Enabled = true;
                if (flat.Enemies.Count != g.Enemies.Count) Fail($"{at}: the floor changed how many hostiles there are, {flat.Enemies.Count} to {g.Enemies.Count}");
                foreach (var e in g.Enemies) if (!gr.IsFloor(e.X, e.Y)) Fail($"{at}: {e.Cls} stands in something at ({e.X},{e.Y})");
                bool task = g.HasTerminal || g.HasLoot || g.SabotageSites.Count > 0 || g.Vip != null && g.CaptiveLocked;
                if (task) { goals++; if (s.GoalUp) up++; }
            }
            if (with * 100 < eligible * 25 || with * 100 > eligible * 65) Fail($"{with} floors on {eligible} boards that may have one");
            if (shells.Count < 5) Fail($"only {shells.Count} houses ever have a floor");
            if (up * 100 < goals * 25 || up * 100 > goals * 75) Fail($"{up} of {goals} objectives stand upstairs");
            if (outlook * 10 < with * 8) Fail($"only {outlook} of {with} upper floors look out on a third of the street");
            if (posted * 10 < with * 6) Fail($"only {posted} of {with} upper floors are held by anybody");
            int dropped = Mission.StoreysDropped - d0, cleared = Mission.StoreysCleared - c0;
            if (dropped > 0) Fail($"{dropped} floors had to be taken out");
            note = $"{boards} boards, {with}/{eligible} with a floor, {shells.Count} houses, {tiles / Math.Max(1f, with):0} tiles up there, {ladders / Math.Max(1f, with):0.0} ladders, {up}/{goals} objectives upstairs, "
                 + $"{guards / Math.Max(1f, with):0.0} hostiles upstairs, {outlook}/{with} look out, {cleared} cleared, {dropped} dropped";
        }
        catch (Exception e) { Fail($"threw: {e}"); }
        finally { Storeys.Enabled = true; BoardCurve = curve0; Cfg.SetBoard(w0, h0, t0); Mission.PendingRooms = null; Atlas.Clear(); }
        return (fails.Count == 0 ? "STOREYTEST: PASS" : "STOREYTEST: FAIL") + $" ({note})" + (fails.Count > 0 ? "\n  " + string.Join("\n  ", fails) : "");
    }

    /// The drawn house, 6 x 5 at (6,3): a door in the west wall, a stair going east in the middle, windows
    /// upstairs, one open tile in the east wall and a ladder under it. `R` is the first column upstairs.
    internal static Grid House(out int R)
    {
        var g = new Grid { Levels = true };
        for (int y = 3; y < 8; y++) { g.SetEdgeV(6, y, y == 5 ? EdgeKind.Door : EdgeKind.High); g.SetEdgeV(12, y, EdgeKind.High); }
        for (int x = 6; x < 12; x++) { g.SetEdgeH(x, 3, EdgeKind.High); g.SetEdgeH(x, 8, EdgeKind.High); }
        g.Height[9, 5] = 1; g.Ways[8, 5] = g.Ways[9, 5] = WayUp.RampE; g.SetEdgeV(10, 5, EdgeKind.High);
        int r = R = g.AddFloor(6, 6, (x, y) => y >= 3 && y < 8 && !(y == 5 && x is 8 or 9 && y == 5));
        for (int y = 3; y < 8; y++) { g.SetEdgeV(r, y, EdgeKind.Low); g.SetEdgeV(r + 6, y, y == 5 ? EdgeKind.None : y == 7 ? EdgeKind.High : EdgeKind.Low); }
        for (int x = r; x < r + 6; x++) { g.SetEdgeH(x, 3, EdgeKind.Low); g.SetEdgeH(x, 8, EdgeKind.High); }
        g.SetEdgeV(r + 2, 5, EdgeKind.Low); g.SetEdgeH(r + 2, 5, EdgeKind.Low); g.SetEdgeH(r + 3, 5, EdgeKind.Low); g.SetEdgeH(r + 2, 6, EdgeKind.Low); g.SetEdgeH(r + 3, 6, EdgeKind.Low);
        g.Ways[12, 5] = WayUp.LadderW;
        return g;
    }

    static void StoreyRules(Action<string> fail)
    {
        Cfg.SetBoard(18, 11, 64);
        void Is(bool ok, string what) { if (!ok) fail("rule: " + what); }
        int Walk(Grid g, int x0, int y0, int x1, int y1, bool toward = false) => g.CostMap(x0, y0, null, out _, 999, toward: toward)[x1, y1];
        var h = House(out int R);

        // the atlas
        Is(R == 19 && h.AW == 25 && h.W == 18, "a floor is not the next free columns");
        Is(!h.InBounds(18, 5) && h.InBounds(R, 3) && !h.InBounds(R, 2) && !h.InBounds(R + 2, 5) && !h.InBounds(R + 6, 5), "the gutter, the air beside a floor or the stairwell can be stood on");
        Is(Atlas.X(R) == 6 && Atlas.X(17) == 17 && h.FloorAt(R) == 1 && h.LevelAt(R, 3) == 2 && h.HeightAt(R, 3) == 0, "a floor does not lie where it stands");
        Is(Util.TileCenter(R + 4, 5) == Util.TileCenter(10, 5), "a tile upstairs is drawn somewhere else than over its place");

        // UP: the stair, the ladder, nothing else. DOWN: the same, or over an open edge
        Is(Walk(h, 5, 5, R + 4, 5) == 10 + 2 * Heights.RampCost, $"the stair costs {Walk(h, 5, 5, R + 4, 5)}, not five steps and two climbs");
        Is(Walk(h, R + 4, 5, 5, 5) == 10, "walking down the stair costs extra");
        Is(Walk(h, 13, 5, R + 5, 5) == 4 + Heights.LadderCost, "the ladder is not two steps and a climb");
        Is(Walk(h, 5, 5, R + 4, 5) == Walk(h, R + 4, 5, 5, 5, true), "the distance TO a tile upstairs forgets the climb");
        var shut = House(out _); shut.Ways[12, 5] = WayUp.None; shut.Ways[8, 5] = WayUp.None;
        Is(Walk(shut, 5, 5, R + 4, 5) < 0, "somebody got upstairs without a way up");
        Is(Walk(shut, R + 5, 5, 12, 5) == 2 + Heights.DropCost, "stepping off an open edge is not the step and one more tile");
        Is(Walk(h, 14, 3, 11, 3) > 8 && Walk(shut, R + 5, 4, 12, 4) == 6 + Heights.DropCost, "somebody climbed out of a window");
        h.CostMap(3, 5, null, out var from, 999); var path = h.ReconstructPath(from, 3, 5, R + 5, 3);
        var last = (x: 3, y: 5); foreach (var t in path) { if (System.Numerics.Vector2.Distance(Util.TileCenter(last.x, last.y), Util.TileCenter(t.x, t.y)) > Cfg.Tile * 1.5f) Is(false, "a step jumps across the board"); last = t; }

        // DISTANCE
        Is(Util.ChebyDist(7, 4, R + 1, 4) == 2 && Util.TileDist(7, 4, R + 1, 4) == 2 && Util.ChebyDist(2, 4, R + 1, 4) == 5 && Util.ChebyDist(R, 4, R + 3, 4) == 3, "the distance between floors is not the one on the map, at least 2");
        Is(InConeDir(2, 4, 1, 0, R + 1, 4) && !InConeDir(2, 4, -1, 0, R + 1, 4), "a watch looks the wrong way at somebody upstairs");

        // BLASTS AND HANDS
        Is(!h.Near(R + 1, 4, 7, 4, 1) && !h.Near(7, 4, R + 1, 4, 5) && h.Near(R, 3, R + 1, 4, 1) && !h.Near(12, 4, R + 5, 4, 1), "a blast went through the floor or out of the window");
        Is(h.Near(9, 5, R + 4, 5, 1), "nobody at the head of the stairs can be touched");

        // SIGHT
        Is(h.CanSee(R + 5, 4, 15, 4) && h.CanSee(15, 4, R + 5, 4), "a window and the street do not see each other");
        Is(!h.CanSee(R + 4, 4, 15, 4) && !h.CanSee(15, 4, R + 4, 4), "somebody back from the window is seen from the street");
        Is(!h.CanSee(R + 5, 7, 15, 7), "sight went through a wall upstairs");
        Is(!h.CanSee(R + 1, 4, 7, 4) && !h.CanSee(R + 1, 3, 7, 6) && !h.CanSee(R + 5, 5, 10, 5), "sight went through the floor");
        Is(h.CanSee(R + 4, 5, 9, 5) && h.CanSee(9, 5, R + 4, 5) && h.CanSee(R + 4, 5, 8, 5), "nobody sees down the stairs");
        Is(!h.CanSee(R + 4, 5, 7, 5), "the stairwell shows the room below");
        Is(h.CanSee(R, 3, R + 5, 7) && h.CanSee(R + 1, 5, R + 4, 5), "two people on the same floor do not see each other");
        // THROWS: between floors where one tile sees the other, on one floor anywhere
        Is(!h.ThrowOpen(R + 1, 4, 7, 4) && !h.ThrowOpen(7, 4, R + 1, 4), "a frag went through the floor");
        Is(h.ThrowOpen(R + 4, 5, 9, 5) && h.ThrowOpen(9, 5, R + 4, 5) && h.ThrowOpen(R + 5, 4, 15, 4), "no throw down the stairs or out of the window");
        Is(!h.CanSee(R + 5, 7, 15, 7) && !h.ThrowOpen(R + 5, 7, 15, 7) && h.ThrowOpen(1, 1, 16, 9) && h.ThrowOpen(R, 3, R + 5, 7), "a throw on one floor asks for a line, or one to another floor does not");
        Storeys.ThrowsNeedLine = false; Is(h.ThrowOpen(R + 1, 4, 7, 4), "SIGHTLINE_THROWLINE=0 does not bring the old rule back"); Storeys.ThrowsNeedLine = true;
        var hill = House(out _); for (int y = 0; y < 11; y++) for (int x = 15; x < 18; x++) hill.Height[x, y] = 3;
        for (int y = 3; y < 8; y++) hill.SetEdgeV(12, y, EdgeKind.Low);
        Is(!hill.CanSee(15, 4, 11, 4), "somebody on a hill sees under the floor");
        Is(hill.CanSee(15, 4, R + 2, 4) && hill.CanSee(R + 2, 4, 15, 4), "somebody on a hill does not see in at the window");
        var tower = House(out _); for (int y = 0; y < 11; y++) tower.Height[14, y] = 2;
        Is(tower.CanSee(R + 3, 4, 14, 4), "a floor and a hill of the same height do not see each other");
        var rnd = new Random(11);
        for (int n = 0; n < 30; n++)
        {
            var r = House(out _); int q = 0;
            for (int k = 0; k < 26; k++) { int x = rnd.Next(r.AW), y = rnd.Next(11); if (!r.InBounds(x, y) || x is >= 6 and < 12 && y is >= 3 and < 8) continue; r.Tiles[x, y] = (TileType)rnd.Next(3); if (x < r.W) r.Height[x, y] = rnd.Next(4); }
            for (int k = 0; k < 400; k++)
            {
                int x0 = rnd.Next(r.AW), y0 = rnd.Next(11), x1 = rnd.Next(r.AW), y1 = rnd.Next(11);
                if (!r.InBounds(x0, y0) || !r.InBounds(x1, y1)) continue;
                q++; if (r.CanSee(x0, y0, x1, y1) != r.CanSee(x1, y1, x0, y0)) { Is(false, $"({x0},{y0}) and ({x1},{y1}) do not see each other the same way"); n = 99; break; }
            }
        }
        // where there is no floor in the way the two sight rules are one
        for (int n = 0; n < 30; n++)
        {
            var r = new Grid { Levels = true }; for (int k = 0; k < 60; k++) { int x = rnd.Next(18), y = rnd.Next(11); r.Height[x, y] = rnd.Next(4); if (rnd.Next(3) == 0) r.Tiles[x, y] = (TileType)rnd.Next(3); if (rnd.Next(3) == 0) r.SetEdgeV(x, y, (EdgeKind)rnd.Next(4)); }
            for (int k = 0; k < 400; k++) { int x0 = rnd.Next(18), y0 = rnd.Next(11), x1 = rnd.Next(18), y1 = rnd.Next(11); if ((x0, y0) != (x1, y1) && r.LevelSight(x0, y0, x1, y1) != r.FloorSight(x0, y0, x1, y1)) { Is(false, $"without a floor ({x0},{y0}) to ({x1},{y1}) is judged differently"); n = 99; break; } }
        }

        // COVER AND AIM
        tower = House(out _); for (int y = 0; y < 11; y++) tower.Height[14, y] = 2;
        Is(tower.GetCover(R + 5, 5, 14, 5).Level == 0, "an open edge covers against somebody as high");
        h = House(out _);
        Is(h.GetCover(R + 5, 4, 15, 4).Level == 1 && h.GetCover(R + 5, 5, 15, 5).Level == 1, "the edge of a floor is not low cover against the street");
        Is(h.GetCover(R + 5, 7, 15, 7).Level == 2, "a wall upstairs is not high cover");
        Unit At(Team t, int x, int y) { return new Unit { Aim = 50, Weapon = Weapon.Make(WeaponKind.Rifle), Team = t, X = x, Y = y, Hp = 6, MaxHp = 6 }; }
        Is(Combat.ComputeOdds(h, At(Team.Player, R + 5, 4), At(Team.Enemy, 15, 4)).HighGround && !Combat.ComputeOdds(h, At(Team.Player, R + 5, 4), At(Team.Enemy, R + 3, 4)).HighGround, "upstairs is not high ground over the street, or is over itself");

        // PUSHES AND FALLS
        Is(h.Push(R + 5, 5, 1, 0, out int fall, out int fx, out int fy) && fall == 2 && (fx, fy) == (12, 5), $"a push off the open edge lands at ({fx},{fy}) after {fall}");
        Is(!h.Push(R + 5, 4, 1, 0, out _) && !h.Push(R + 5, 7, 1, 0, out _), "somebody was pushed out of a window");
        var gm = StageBoard(1, 1, Objective.Eliminate); var foe = gm.Enemies[0]; var me = gm.Players[0]; gm.Grid = House(out _);
        foreach (var o in gm.Players.Concat(gm.Enemies)) if (o != foe && o != me) o.Alive = false;
        (me.X, me.Y) = (R + 4, 5); (foe.X, foe.Y) = (R + 5, 5); foe.Hp = 2; foe.Alert = AlertLevel.Alert; foe.OnOverwatch = true; me.SyncPos(); foe.SyncPos();
        var shove = new ShoveAnim(me, foe, 1, 0); shove.OnStart(gm); for (int i = 0; i < 60 && !shove.Update(gm, 1 / 60f); i++) { }
        Is((foe.X, foe.Y) == (12, 5) && foe.Alive && foe.Hp == 1 && !foe.OnOverwatch, $"a fall from the balcony left ({foe.X},{foe.Y}) hp {foe.Hp}");

        // THE ENEMY: somebody who last saw a soldier upstairs comes up after them
        gm = StageBoard(2, 3, Objective.Eliminate); Cfg.SetBoard(18, 11, 64); gm.Grid = House(out _); gm.Sites.Clear();
        me = gm.Players.First(p => !p.IsVip); foe = gm.Enemies[0]; foreach (var o in gm.Players.Concat(gm.Enemies)) if (o != foe && o != me) o.Alive = false;
        foe.Cls = "GRUNT"; foe.Weapon = Weapon.Make(WeaponKind.Rifle); foe.Ammo = foe.Weapon.Clip; foe.Hp = foe.MaxHp; foe.Alert = AlertLevel.Alert; gm.SquadConcealed = false;
        (me.X, me.Y) = (R + 1, 6); (foe.X, foe.Y) = (1, 1); me.SyncPos(); foe.SyncPos(); bool shot = false;
        for (int t = 0; t < 6 && !shot; t++)
        {
            gm.Learn(foe.PodId, me, me.X, me.Y); Util.Reseed(5 + t); var plan = gm.PlanEnemy(foe);
            if (plan.Path.Count > 0) (foe.X, foe.Y) = plan.Path[^1]; foe.SyncPos(); shot = plan.ShootTarget == me;
        }
        Is(shot, $"a hostile never got to a soldier upstairs (it stands at {foe.X},{foe.Y})");

        // back to a bare board
        h.ClearFloors(); Is(h.AW == 18 && !h.InBounds(20, 5) && Atlas.X(20) == 20 && h.Tiles.GetLength(0) == 18, "a floor is left behind when the board is cleared");
    }

    /// PICKTEST's half about floors: the drawn house, both floors in view, pointed at, walked through and stepped
    /// over with the cursor. What a pixel shows is decided by a march along the ray, never by the picker.
    internal static int FloorViewLegs(List<string> fails)
    {
        var (w0, h0, t0) = (Cfg.GridW, Cfg.GridH, Cfg.Tile); int seen = 0; bool scan = Vision.Enabled; Vision.Enabled = false;
        Cfg.SetBoard(18, 11, 64);
        try
        {
            var g = StageBoard(1, 1, Objective.Eliminate); g.Grid = House(out int R); var gr = g.Grid;
            foreach (var o in g.Players.Concat(g.Enemies)) o.Alive = false;
            var me = g.Players[0]; me.Alive = true; (me.X, me.Y) = (4, 5); me.SyncPos(); g.Selected = me; g.Phase = Phase.PlayerTurn;
            View3D.FloorPin = 0; View3D.Observe(g); View3D.CheckFloors(g);
            if (View3D.TopFloor != 1) fails.Add($"(F) the picture knows of {View3D.TopFloor} floors over the house");
            foreach (int floor in new[] { 0, 1 }) foreach (var (pd, yd, z) in new[] { (40f, 15f, 1f), (52f, 0f, 2.2f), (22f, 135f, 1.4f), (40f, 210f, 1f), (30f, 303f, 1f), (33f, 77f, 1f), (82f, 90f, 1f) })
            {
                View3D.FloorPin = floor; View3D.CheckFloors(g);
                View3D.PitchDeg = pd; View3D.YawDeg = yd; View3D.Zoom = z; View3D.Pan = System.Numerics.Vector2.Zero; var cam = g.Cam3D; int bad = 0;
                (int x, int y) On(int x, int y) => floor == 1 && gr.InBounds(x, y) && gr.Up[x, y] > 0 ? (gr.Up[x, y], y) : (x, y);
                float Top(int x, int y, float wx) { var t = On(x, y); return View3D.TierHPublic * (gr.LevelAt(t.x, t.y) + (gr.IsRamp(t.x, t.y) ? Util.Clamp(wx - x, 0f, 1f) : 0f)); }
                var eye = System.Numerics.Vector3.Normalize(cam.Position - cam.Target);
                for (int x = 0; x < 18; x++) for (int y = 0; y < 11; y++)
                {
                    var from = new System.Numerics.Vector3(x + 0.5f, Top(x, y, x + 0.5f), y + 0.5f); var want = On(x, y);
                    for (float t = 0.002f; from.Y + eye.Y * t < 1.6f; t += 0.002f)
                    {
                        var q = from + eye * t; int qx = (int)MathF.Floor(q.X), qy = (int)MathF.Floor(q.Z);
                        if ((qx, qy) != (x, y) && qx < 18 && gr.InBounds(qx, qy) && q.Y < Top(qx, qy, q.X)) want = On(qx, qy);
                    }
                    seen++;
                    if ((!View3D.PickTile(gr, View3D.ToScreen(from, cam), cam, out int px, out int py) || (px, py) != want) && ++bad <= 2)
                        fails.Add($"(F) floor {floor}, p{pd:0}/y{yd:0}: over {x},{y} the picture shows {want} and the pointer finds {px},{py}");
                }
            }

            // a walk from the street up the stair, off the balcony and up the ladder: no jump on any frame
            foreach (var (to, name) in new[] { ((R + 5, 5), "up the stair"), ((14, 5), "over the edge"), ((R + 4, 3), "up the ladder"), ((7, 4), "down the stair") })
            {
                g.RecomputeMoveCost(); gr.CostMap(me.X, me.Y, null, out var from, 999);
                var path = gr.ReconstructPath(from, me.X, me.Y, to.Item1, to.Item2); g.EnqueuePath(me, path, Team.Player);
                var at = View3D.ChipWorld(gr, me); float slide = 0, jump = 0; int n = 0;
                for (; n < 900 && (g.ActiveAnim != null || n < 5); n++)
                {
                    if (g._anims.Count > 0) { var a = g._anims[0]; if (!a.Started) { a.Started = true; a.OnStart(g); } if (a.Update(g, 1 / 60f)) g._anims.Remove(a); } var now = View3D.ChipWorld(gr, me);
                    slide = MathF.Max(slide, System.Numerics.Vector2.Distance(new(at.X, at.Z), new(now.X, now.Z))); jump = MathF.Max(jump, MathF.Abs(now.Y - at.Y)); at = now;
                }
                if ((me.X, me.Y) != to) fails.Add($"(G) {name}: ended at ({me.X},{me.Y}), not {to}");
                if (slide > 0.35f) fails.Add($"(G) {name}: the figure slid {slide:0.00} tiles in one frame");
                if (jump > 0.42f) fails.Add($"(G) {name}: the figure jumped {jump:0.00} up or down in one frame");
                if (MathF.Abs(at.Y - View3D.TierHPublic * gr.LevelAt(me.X, me.Y)) > 0.001f) fails.Add($"(G) {name}: the figure stands at height {at.Y:0.00}");
            }

            // a frag aimed through the floor is refused by name and stays in hand; down the stairs it flies
            (me.X, me.Y) = (R + 1, 4); me.SyncPos(); me.ActionsLeft = 2; me.Grenades = 1; g.Selected = me; g.LastRefusal = null; g._anims.Clear();
            g.ArmAt("grenade", 7, 4); g.CommitVerb(7, 4);
            if (g.LastRefusal != "THE FLOOR STOPS IT" || me.Grenades != 1 || g.Arming == null) fails.Add($"(G) a frag through the floor: '{g.LastRefusal}', {me.Grenades} left, {(g.Arming == null ? "put away" : "in hand")}");
            (me.X, me.Y) = (R + 4, 5); me.SyncPos(); g.ArmAt("grenade", 9, 5); g.CommitVerb(9, 5);
            if (me.Grenades != 0 || g._anims.Count == 0) fails.Add("(G) no frag flies down the stairs");
            g._anims.Clear(); g.ClearModes();

            // the cursor: over the floor in view, off its rim, and onto the other floor when that is looked at
            View3D.FloorPin = -1; (me.X, me.Y) = (R + 4, 4); me.SyncPos(); View3D.CheckFloors(g); g.KbCursor = false;
            if (View3D.Floor != 1) fails.Add("(H) the picture did not follow the soldier upstairs");
            g.MoveCursor(1, 0); if ((g.CurX, g.CurY) != (R + 5, 4)) fails.Add($"(H) the cursor went to ({g.CurX},{g.CurY})");
            g.MoveCursor(1, 0); if ((g.CurX, g.CurY) != (12, 4)) fails.Add($"(H) off the rim the cursor is at ({g.CurX},{g.CurY})");
            g.MoveCursor(-1, 0); g.ChangeFloor(-1);
            if (View3D.Floor != 0 || (g.CurX, g.CurY) != (11, 4)) fails.Add($"(H) looking down left the cursor at ({g.CurX},{g.CurY})");
            View3D.CheckFloors(g); if (View3D.Floor != 0) fails.Add("(H) the picture took the floor back from the player");
            g.ChangeFloor(1); g.ChangeFloor(1); if (View3D.Floor != 1) fails.Add("(H) PageUp went past the top"); g.ChangeFloor(1, wrap: true); if (View3D.Floor != 0) fails.Add("(H) the switch does not come round to the ground");
            (me.X, me.Y) = (3, 3); me.SyncPos(); g.ChangeFloor(1); View3D.CheckFloors(g); if (View3D.Floor != 0) fails.Add("(H) the picture stays upstairs when the soldier is outside");
        }
        catch (Exception e) { fails.Add("(F) threw: " + e); }
        finally { View3D.FloorPin = -1; Cfg.SetBoard(w0, h0, t0); Atlas.Clear(); Vision.Enabled = scan; View3D.ForgetFloors(); }
        return seen;
    }
}
