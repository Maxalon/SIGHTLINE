using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_HEIGHTTEST — the rules of src/Levels.cs one by one on a drawn board, then real boards of every
    /// size: there is high ground, two ways up every piece of it, and everything the mission needs can be walked
    /// to and walked away from. Red with SIGHTLINE_HEIGHT=0.
    public static string HeightSelfTest(int seeds = 12)
    {
        var fails = new List<string>();
        void Fail(string s) { if (fails.Count < 14) fails.Add(s); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve; string note = "";
        try
        {
            if (!Heights.Enabled) Fail("the lever is off");
            HeightRules(Fail);
            BoardCurve = true;
            int boards = 0, roofs = 0, mainRoofs = 0, upObj = 0, taskBoards = 0, guards = 0, oneWay = 0, pieces = 0, flat0 = Mission.LevelsFlattened; var sizes = new HashSet<(int, int)>();
            var share = new int[4]; long tiles = 0; int ladders = 0, ramps = 0;
            bool show = Environment.GetEnvironmentVariable("SIGHTLINE_AILOG") == "1";
            for (int seed = 0; seed < seeds; seed++) foreach (var obj in RoomTestObjectives) for (int m = 3; m <= Run.MaxMissions; m++)
            {
                var g = StageBoard(seed * 100 + m + 5000, m, obj, seed % 3 * 4); var gr = g.Grid;
                string at = $"seed{seed} m{m} {g.Objective} {gr.W}x{gr.H}";
                boards++; sizes.Add((gr.W, gr.H));
                if (show && seed == 0 && (m == 3 || m == 6 || m == 9)) Console.WriteLine(at + " " + string.Join(",", g.Sites.Select(s => s.Name + (s.Roof ? "^" : ""))) + "\n" + g.BoardText());
                if (!gr.Levels) { Fail($"{at}: the board has no levels"); continue; }
                var p0 = g.Players.First(p => !p.IsVip);
                var to = gr.CostMap(p0.X, p0.Y, null, out _, 99999); var back = gr.CostMap(p0.X, p0.Y, null, out _, 99999, toward: true);
                foreach (var t in g.MustReach()) if (to[t.x, t.y] < 0 || back[t.x, t.y] < 0) Fail($"{at}: {t} cannot be reached and left on foot");
                int raised = 0;
                for (int x = 0; x < gr.W; x++) for (int y = 0; y < gr.H; y++)
                {
                    tiles++; share[Math.Clamp(gr.Height[x, y], 0, 3)]++; if (gr.Height[x, y] > 0) raised++;
                    if (gr.IsFloor(x, y) && (to[x, y] < 0 || back[x, y] < 0) && gr.Height[x, y] > 0) Fail($"{at}: ({x},{y}) is up there and nobody can get to it or away");
                    var w = gr.Ways[x, y]; if (w == WayUp.None) continue;
                    var (dx, dy) = Grid.WayDir(w); var top = gr.Slab != null && gr.InBounds(x + dx, y + dy) && gr.Up[x + dx, y + dy] > 0 ? (x: gr.Up[x + dx, y + dy], y: y + dy) : (x: x + dx, y: y + dy);   // a stair or a ladder may lead onto a floor
                    int rise = gr.LevelAt(top.x, top.y) - gr.Height[x, y];
                    if (w >= WayUp.LadderE) ladders++; else ramps++;
                    if (rise < 1 || w <= WayUp.RampN && rise != 1) Fail($"{at}: the way at ({x},{y}) goes nowhere");
                    if (!gr.IsFloor(x, y) || !gr.IsFloor(top.x, top.y)) Fail($"{at}: the way at ({x},{y}) is blocked");
                }
                if (raised == 0) Fail($"{at}: nothing is raised");
                // two ways up: with any one closed, the top of every piece can still be walked to
                foreach (var (piece, ways) in HighGround(gr))
                {
                    pieces++; if (ways.Count < 2) { oneWay++; Fail($"{at}: one way onto the {piece.Count} tiles at {piece[0]}"); }
                }
                foreach (var s in g.Sites) if (s.Roof && s.Tiles.Any(t => gr.HeightAt(t.x, t.y) != 2)) Fail($"{at}: the roof of {s.Name} was taken down");
                roofs += g.Sites.Count(s => s.Roof); if (g.MainSite.Roof) mainRoofs++;
                guards += g.Enemies.Count(e => g.SiteAt(e.X, e.Y) is { Roof: true });
                var goal = g.HasTerminal ? new[] { g.Terminal } : g.HasLoot ? new[] { g.LootTile } : g.SabotageSites.Count > 0 ? g.SabotageSites.ToArray() : g.Vip != null && g.CaptiveLocked ? new[] { (g.Vip.X, g.Vip.Y) } : Array.Empty<(int, int)>();
                if (goal.Length > 0) { taskBoards++; if (goal.Any(t => gr.HeightAt(t.Item1, t.Item2) > 0)) upObj++; }
            }
            foreach (int m in new[] { 1, 2 }) if (StageBoard(m, m, Objective.Eliminate).Grid.Levels) Fail($"mission {m} plays by the height rules");
            float raisedPct = 100f * (tiles - share[0]) / Math.Max(1, tiles);
            if (raisedPct is < 12 or > 40) Fail($"{raisedPct:0}% of the board is raised");
            if (share[3] == 0) Fail("nothing reaches level 3");
            if (roofs < boards / 2) Fail($"{roofs} roofs on {boards} boards");
            if (upObj * 100 < taskBoards * 15 || upObj * 100 > taskBoards * 70) Fail($"{upObj} of {taskBoards} objectives stand up high");
            if (guards == 0) Fail("nobody guards a roof");
            int flat = Mission.LevelsFlattened - flat0; if (flat * 100 > boards * 5) Fail($"{flat} hills had to be taken down");
            note = $"{boards} boards, {sizes.Count} sizes; levels 1/2/3 on {100f * share[1] / tiles:0}/{100f * share[2] / tiles:0}/{100f * share[3] / tiles:0.0}% of the ground, {ramps / (float)boards:0.0} ramps and {ladders / (float)boards:0.0} ladders a board, "
                 + $"{pieces / (float)boards:0.0} raised pieces, {roofs / (float)boards:0.0} roofs ({mainRoofs} main), {upObj}/{taskBoards} objectives up high, {guards / (float)boards:0.0} roof guards, {flat} hills taken down";
        }
        catch (Exception e) { Fail($"threw: {e}"); }
        finally { BoardCurve = curve0; Cfg.SetBoard(w0, h0, t0); Mission.PendingRooms = null; }
        return (fails.Count == 0 ? "HEIGHTTEST: PASS" : "HEIGHTTEST: FAIL") + $" ({note})" + (fails.Count > 0 ? "\n  " + string.Join("\n  ", fails) : "");
    }

    /// Every connected piece of ground at level 1 or higher with the separate ways onto it (a ramp two tiles wide is one).
    static List<(List<(int x, int y)> piece, List<(int x, int y)> ways)> HighGround(Grid g)
    {
        var all = new List<(List<(int, int)>, List<(int, int)>)>();
        for (int lv = 1; lv <= Heights.Max; lv++)
        {
            var done = new HashSet<(int x, int y)>();
            for (int sx = 0; sx < g.W; sx++) for (int sy = 0; sy < g.H; sy++)
            {
                if (g.Height[sx, sy] < lv || !done.Add((sx, sy))) continue;
                var piece = new List<(int x, int y)> { (sx, sy) }; var ways = new List<(int x, int y)>();
                for (int i = 0; i < piece.Count; i++) foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var n = (x: piece[i].x + dx, y: piece[i].y + dy);
                    if (g.HeightAt(n.x, n.y) >= lv) { if (done.Add(n)) piece.Add(n); }
                    else if (g.InBounds(n.x, n.y) && g.LevelStep(n.x, n.y, piece[i].x, piece[i].y) >= 0 && ways.All(w => Util.ChebyDist(w.x, w.y, n.x, n.y) > 1)) ways.Add(n);
                }
                // a stair is itself a raised tile with one way on
                if (piece.All(t => g.Ways[t.x, t.y] != WayUp.None)) continue;
                all.Add((piece, ways));
            }
        }
        return all;
    }

    static void HeightRules(Action<string> fail)
    {
        Cfg.SetBoard(18, 11, 64);
        void Is(bool ok, string what) { if (!ok) fail("rule: " + what); }
        Grid Board(params (int x0, int x1, int y0, int y1, int h)[] raised)
        {
            var g = new Grid { Levels = true };
            foreach (var r in raised) for (int x = r.x0; x <= r.x1; x++) for (int y = r.y0; y <= r.y1; y++) g.Height[x, y] = r.h;
            return g;
        }
        int Walk(Grid g, int x0, int y0, int x1, int y1) => g.CostMap(x0, y0, null, out _, 999)[x1, y1];

        // up by a way only, down over any edge
        var b = Board((8, 11, 0, 10, 1));
        Is(Walk(b, 5, 5, 9, 5) < 0, "a step up without a ramp was climbed");
        Is(Walk(b, 9, 5, 5, 5) == 8 + Heights.DropCost, "dropping one level is not the step and one more tile");
        b.Ways[7, 5] = WayUp.RampE;
        Is(Walk(b, 5, 5, 9, 5) == 8 + Heights.RampCost, "a ramp up is not the step and one more tile");
        Is(Walk(b, 9, 5, 5, 5) == 8, "walking down a ramp costs extra");
        Is(b.CostMap(9, 5, null, out _, 999, toward: true)[5, 5] == 8 + Heights.RampCost, "the distance TO a tile up high forgets the climb");
        b = Board((8, 11, 0, 10, 2)); b.Ways[7, 5] = WayUp.RampE;
        Is(Walk(b, 5, 5, 9, 5) < 0, "a ramp climbed two levels");
        b.Ways[7, 5] = WayUp.LadderE;
        Is(Walk(b, 5, 5, 9, 5) == 8 + Heights.LadderCost, "a ladder is not the step and two more tiles");
        Is(Walk(b, 5, 4, 8, 4) > Walk(b, 5, 5, 8, 5), "a ladder was climbed from the side");

        // sight: both ways, only the edge sees down two levels, two levels hide what is behind them
        b = Board((8, 11, 0, 10, 2));
        Is(b.CanSee(8, 5, 3, 5) && b.CanSee(3, 5, 8, 5), "the edge of a roof and the ground do not see each other");
        Is(!b.CanSee(10, 5, 3, 5) && !b.CanSee(3, 5, 10, 5), "somebody standing back from the edge is seen from below");
        Is(!b.CanSee(3, 5, 15, 5), "sight went through a block two levels high");
        b = Board((8, 11, 0, 10, 1));
        Is(b.CanSee(3, 5, 15, 5) && b.CanSee(10, 5, 3, 5), "one level hid something");
        b = Board((8, 11, 0, 10, 2)); b.Tiles[5, 5] = TileType.HighCover;
        Is(b.CanSee(8, 5, 3, 5) && b.CanSee(3, 5, 8, 5), "high cover two levels down still blocks, or only one of the two sees");
        b.Tiles[5, 5] = TileType.Floor; b.Tiles[9, 5] = TileType.HighCover;
        Is(!b.CanSee(10, 5, 14, 5) == !b.CanSee(14, 5, 10, 5), "sight is not the same both ways");
        var rnd = new Random(7);
        for (int n = 0; n < 40; n++)
        {
            var r = Board();
            for (int k = 0; k < 40; k++) { int x = rnd.Next(18), y = rnd.Next(11); r.Height[x, y] = rnd.Next(4); if (rnd.Next(3) == 0) r.Tiles[x, y] = (TileType)rnd.Next(3); }
            for (int k = 0; k < 300; k++) { int x0 = rnd.Next(18), y0 = rnd.Next(11), x1 = rnd.Next(18), y1 = rnd.Next(11); if (r.CanSee(x0, y0, x1, y1) != r.CanSee(x1, y1, x0, y0)) { Is(false, $"({x0},{y0}) and ({x1},{y1}) do not agree on whether they see each other"); n = 99; break; } }
        }

        // cover from the ground itself
        b = Board((8, 11, 0, 10, 1), (12, 17, 0, 10, 3));
        Is(b.GetCover(7, 5, 15, 5).Level == 0 && b.GetCover(8, 5, 3, 5).Level == 1, "the lip covers from above, or not from below");
        Is(b.GetCover(7, 5, 9, 5).Level == 0, "a step covers against somebody standing on it");
        b = Board((8, 9, 0, 10, 1)); Is(b.GetCover(7, 5, 14, 5).Level == 1, "a step up is not low cover");
        b = Board((8, 8, 5, 5, 2)); Is(b.GetCover(7, 5, 14, 5).Level == 2, "two steps up are not high cover");

        // the bonus: the same from one level as from three, and high cover holds against it
        Unit At(Team t, int x, int y) { return new Unit { Aim = 50, Weapon = Weapon.Make(WeaponKind.Rifle), Team = t, X = x, Y = y, Hp = 6, MaxHp = 6 }; }
        int Hit(int h, TileType cover)
        {
            var g = Board((3, 3, 5, 5, h)); g.Tiles[8, 5] = cover;
            return Combat.ComputeOdds(g, At(Team.Player, 3, 5), At(Team.Enemy, 9, 5)).HitChance;
        }
        Is(Hit(1, TileType.Floor) == Hit(3, TileType.Floor) && Hit(1, TileType.Floor) == Math.Min(95, Hit(0, TileType.Floor) + Combat.HighGroundAim), "the bonus grows with height or is not there");
        Is(Hit(1, TileType.LowCover) == Hit(1, TileType.Floor), "low cover holds against somebody above");
        Is(Hit(3, TileType.HighCover) == Hit(1, TileType.HighCover) && Hit(3, TileType.HighCover) < Hit(3, TileType.Floor), "high cover does not hold against height");

        // tracers, numbers and rings lie on the ground they belong to
        b = Board((8, 11, 0, 10, 3), (12, 17, 0, 10, 1)); b.Ways[7, 5] = WayUp.RampE;
        Is(View3D.LiftError(b) < 0.5f, $"the effects layer misses raised ground by {View3D.LiftError(b):0} px");

        // hands and blasts, pushes and falls
        b = Board((8, 11, 0, 10, 1), (12, 17, 0, 10, 3));
        Is(b.Near(7, 5, 8, 5, 1) && !b.Near(11, 5, 12, 5, 1), "a blast reaches two levels, or not one");
        Is(b.Push(12, 5, -1, 0, out int fall) && fall == 2, "a push over an edge does not fall");
        Is(!b.Push(11, 5, 1, 0, out _), "a push went up a wall");
        var gm = StageBoard(1, 1, Objective.Eliminate); gm.Grid.Levels = true;
        var foe = gm.Enemies[0]; var me = gm.Players[0];
        for (int x = 4; x < 12; x++) for (int y = 3; y < 8; y++) { gm.Grid.Tiles[x, y] = TileType.Floor; gm.Grid.Barrel[x, y] = false; gm.Grid.Height[x, y] = x < 8 ? 3 : 0; }
        foreach (var u in gm.Players.Concat(gm.Enemies)) if (u != foe && u != me && u.X >= 4 && u.X < 12) u.Alive = false;
        (me.X, me.Y) = (6, 5); (foe.X, foe.Y) = (7, 5); foe.Hp = 2; foe.Alert = AlertLevel.Alert; foe.OnOverwatch = foe.Hunkered = true; me.SyncPos(); foe.SyncPos();
        var shove = new ShoveAnim(me, foe, 1, 0); shove.OnStart(gm); for (int i = 0; i < 60 && !shove.Update(gm, 1 / 60f); i++) { }
        Is(foe.X == 8 && foe.Alive && foe.Hp == 1 && !foe.OnOverwatch && !foe.Hunkered, $"a fall from level 3 left ({foe.X},{foe.Y}) hp {foe.Hp}");

        // the verbs that came with the rookie bar: the hop, the grapple that shoves, lifting and laying down
        int Hop(int h0, int hc, int h1)
        {
            var g = Board((4, 7, 5, 5, h0), (8, 8, 5, 5, hc), (9, 12, 5, 5, h1)); g.Tiles[8, 5] = TileType.LowCover;
            // 7 is too little to walk round it (8)
            return g.CostMap(7, 5, null, out _, 7, traverse: true)[9, 5];
        }
        Is(Hop(1, 1, 1) == 6 && Hop(0, 0, 0) == 6, "a hop over low cover is not the step, the tile and one more");
        Is(Hop(0, 1, 0) < 0 && Hop(0, 0, 1) < 0 && Hop(2, 0, 0) < 0, "a hop changed level, or crossed cover standing on another one");
        foe.Alive = true; foe.Hp = 6; me.AbilityCd = 0; me.ActionsLeft = 2; me.ShovedThisTurn = false; me.Downed = false;
        gm.Phase = Phase.PlayerTurn; gm.Selected = me; gm._anims.Clear();
        void Put(Unit u, int x, int y, int h) { (u.X, u.Y) = (x, y); gm.Grid.Height[x, y] = h; u.SyncPos(); }
        Put(me, 6, 5, 1); Put(foe, 7, 5, 0);
        Is(gm.GrappleTargetOk(me, foe) == VerbMerge, "a shove at somebody a step below is refused");
        Put(foe, 8, 5, 0); Is(!gm.GrappleTargetOk(me, foe), "a grapple pulled somebody up");
        Put(me, 6, 5, 0); Put(foe, 8, 5, 1); Is(gm.GrappleTargetOk(me, foe), "a grapple does not pull down one level");
        Put(foe, 8, 5, 2); Is(!gm.GrappleTargetOk(me, foe), "a grapple reached two levels up");
        var hurt = gm.Players.First(p => p != me && !p.IsVip); hurt.Alive = hurt.Downed = true; hurt.DownedTurns = 3; foe.Alive = false;
        Put(hurt, 7, 5, 1); Is(gm.TendTarget(me) == hurt, "nobody lifts a body one step up");
        Put(hurt, 7, 5, 2); Is(gm.TendTarget(me) != hurt, "a body was lifted across two levels");
        for (int x = 5; x <= 7; x++) for (int y = 4; y <= 6; y++) gm.Grid.Height[x, y] = (x, y) == (6, 5) ? 2 : (x, y) == (5, 5) ? 1 : 0;
        Is(gm.LayTile(me, hurt) == (5, 5), $"a body was laid down over a two-level edge, at {gm.LayTile(me, hurt)}");
    }
}
