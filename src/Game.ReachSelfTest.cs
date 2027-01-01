using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_REACHTEST=1: PIERCE and CERTAIN SHOT go through one wall (Game.Reach.cs). Red with SIGHTLINE_WALLSTOP=0.
    /// (a) behind nothing, one wall and two: a wall of a house, a block, a run of blocks, along a row and aslant. (b) the second wall refuses the target, and says why. (c) smoke is no wall, and what stands in
    /// plain sight is always reached. (d) on boards by dice, scan layer on: who is marked is who is hit, those marked MISSED are not, and the line drawn is as long as it has to be.
    /// (e) a line over ground nobody sees says that it may hit somebody, in the same words whether anybody is there or not.
    public static string ReachSelfTest()
    {
        var fails = new List<string>(); void Must(bool ok, string what) { if (!ok && fails.Count < 20) fails.Add(what); }
        var (w0, h0, t0, scan0) = (Cfg.GridW, Cfg.GridH, Cfg.Tile, Vision.Enabled); int boards = 0, hits = 0, stopped = 0;
        try
        {
            (Game g, Unit u, List<Unit> foes) Stage(UpId up, bool scan, int ux, int uy, params (int x, int y)[] at)
            {
                Vision.Enabled = scan; Util.Reseed(4242);
                var g = FixStage(40, 22, Objective.Eliminate, 77, 4); var gr = g.Grid;
                for (int i = 0; i < gr.W; i++) for (int j = 0; j < gr.H; j++) { gr.Tiles[i, j] = TileType.Floor; gr.Barrel[i, j] = false; gr.Height[i, j] = 0; gr.Smoke[i, j] = 0; }
                gr.ClearEdges(); gr.ClearGround(); gr.ClearLevels(); g.SquadConcealed = false; g.Phase = Phase.PlayerTurn;
                var u = g.Players.First(p => !p.IsVip); g.Players.RemoveAll(p => p != u); g.Enemies.Clear(); (u.X, u.Y) = (ux, uy); u.SyncPos();
                u.Cls = "SHARPSHOOTER"; u.Weapon = Weapon.Make(WeaponKind.Sniper); u.Ups.Clear(); u.Ups.Add(up); u.Aim = 400; u.Ammo = 4; u.VerbCd = 0; u.CapUsed = false; u.BeginTurn(); g.Selected = u;
                foreach (var (x, y) in at)
                {
                    var e = Mission.Hostile("F" + g.Enemies.Count, "GRUNT", WeaponKind.Rifle, 90, 60, 6, x, y); e.PodId = 1; e.Hp = e.MaxHp = 90; e.Alert = AlertLevel.Alert; e.SyncPos(); g.Enemies.Add(e);
                }
                Combat.AllUnits = new Both(g); Look(g); g.RecomputeMoveCost(); return (g, u, g.Enemies);
            }
            void Look(Game g) { if (Vision.Enabled) Vision.Reset(g.Grid); View3D.Observe(g); }
            void Play(Game g) { for (int i = 0; i < 4000 && g._anims.Count > 0; i++) { var a = g._anims[0]; if (!a.Started) { a.Started = true; a.OnStart(g); } if (a.Update(g, 1f / 60f) && g._anims.Count > 0 && g._anims[0] == a) g._anims.RemoveAt(0); } g._anims.Clear(); }

            // ── (a), (b) ──
            foreach (string kind in new[] { "house wall", "block", "run of blocks" }) foreach (bool slant in new[] { false, true })
            {
                int Y(int x) => slant ? 4 + (x - 4) / 2 : 4;
                void Wall(Game g, int x)
                {
                    for (int y = 0; y < g.Grid.H; y++)
                        if (kind == "house wall") g.Grid.SetEdgeV(x, y, EdgeKind.High); else for (int k = 0; k < (kind == "block" ? 1 : 3); k++) g.Grid.Tiles[x + k, y] = TileType.HighCover;
                }
                string where = kind + (slant ? ", aslant" : "");
                var (g, u, f) = Stage(UpId.Pierce, false, 4, 4, (6, Y(6)), (12, Y(12)), (20, Y(20))); Wall(g, 8); Wall(g, 14);
                Must(g.WallsTo(u, f[0]) == 0 && g.WallsTo(u, f[1]) == 1 && g.WallsTo(u, f[2]) == 2, $"(a) {where}: counts {string.Join(",", f.Select(e => g.WallsTo(u, e)))} walls");
                Must(g.PierceOk(u, f[1]) && !g.PierceOk(u, f[2]), $"(a) {where}: takes the first wall {g.PierceOk(u, f[1])}, the second {g.PierceOk(u, f[2])}");
                Must(g.VerbRefusal(VerbRow("pierce"), u, f[2].X, f[2].Y)?.StartsWith("TWO WALLS") == true, $"(b) {where}: says '{g.VerbRefusal(VerbRow("pierce"), u, f[2].X, f[2].Y)}'");
                g.ArmAt("pierce", f[1].X, f[1].Y); var said = VerbRow("pierce").Marks(g, u, f[1].X, f[1].Y).ToList();
                Must(said.Count == 3 && said.Count(m => m.say.EndsWith("MISSED")) == 1 && said.Any(m => m.who == f[2] && m.say.EndsWith("MISSED")), $"(a) {where}: marks {string.Join(" / ", said.Select(m => m.who.Name + " " + m.say))}");
                Must(VerbRow("pierce").Stops(g, u) && g.LineEnd(u, f[1].X, f[1].Y) < 20 - 4, $"(a) {where}: the line is drawn through the second wall");
                g.IssuePierce(u, f[1]); Play(g); Must(f[0].Hp < 90 && f[1].Hp < 90 && f[2].Hp == 90, $"(a) {where}: left {string.Join(",", f.Select(e => e.Hp))} of 90");
                (g, u, f) = Stage(UpId.CertainShot, false, 4, 4, (12, Y(12)), (20, Y(20))); Wall(g, 8); Wall(g, 14);
                Must(g.CertainOk(u, f[0]) && !g.CertainOk(u, f[1]) && g.VerbRefusal(VerbRow("certain"), u, f[1].X, f[1].Y)?.StartsWith("TWO WALLS") == true, $"(b) {where}: CERTAIN SHOT takes {g.CertainOk(u, f[0])}, {g.CertainOk(u, f[1])}");
                g.IssueCertain(u, f[1]); Play(g); Must(f[1].Hp == 90 && !u.CapUsed, $"(b) {where}: CERTAIN SHOT through two walls");
            }
            // ── (c) ──
            {
                var (g, u, f) = Stage(UpId.Pierce, false, 4, 4, (14, 4)); foreach (int x in new[] { 6, 8, 10, 12 }) for (int y = 2; y < 7; y++) g.Grid.Smoke[x, y] = 3;
                Must(!g.Grid.CanSee(4, 4, 14, 4) && g.WallsTo(u, f[0]) == 0 && g.PierceOk(u, f[0]), "(c) smoke stops it");
                (g, u, f) = Stage(UpId.Pierce, false, 4, 4, (14, 4)); g.Grid.Levels = true; g.Grid.Height[4, 4] = 2; g.Grid.Tiles[7, 4] = g.Grid.Tiles[11, 4] = TileType.HighCover;
                Must(g.Grid.CanSee(4, 4, 14, 4) && g.PierceOk(u, f[0]), "(c) in plain sight over two blocks, and out of its reach");
            }
            // ── (d) ──
            var dice = new Random(92);
            for (; boards < 300; boards++)
            {
                var at = Enumerable.Range(0, 9).Select(_ => (x: 5 + dice.Next(20), y: 6 + dice.Next(7))).Where(t => t != (4, 9)).Distinct().ToArray();
                var (g, u, f) = Stage(UpId.Pierce, true, 4, 9, at);
                for (int k = 0; k < 40; k++) { int x = 5 + dice.Next(20), y = dice.Next(22); if (at.Contains((x, y))) continue; if (k % 3 == 0) g.Grid.Tiles[x, y] = TileType.HighCover; else if (k % 3 == 1) g.Grid.SetEdgeV(x, y, EdgeKind.High); else g.Grid.SetEdgeH(x, y, EdgeKind.High); }
                Look(g); if (boards % 2 == 0) foreach (var e in f) e.Scanned = 1; g.RefreshContacts();
                var to = f.Where(e => Vision.Shows(e) && g.PierceOk(u, e)).OrderByDescending(e => g.PastTheWall(u, e.X, e.Y).Count()).FirstOrDefault(); if (to == null) continue;
                g.ArmAt("pierce", to.X, to.Y); var said = VerbRow("pierce").Marks(g, u, to.X, to.Y).ToList(); var seen = f.Where(Vision.Shows).ToHashSet(); float end = g.LineEnd(u, to.X, to.Y);
                Must(said.All(m => seen.Contains(m.who)), $"(d) board {boards}: the preview names somebody nobody sees");
                Must(end >= Util.TileDist(u.X, u.Y, to.X, to.Y) - 0.6f, $"(d) board {boards}: the line ends {end:0.0} tiles off, the target stands {Util.TileDist(u.X, u.Y, to.X, to.Y):0.0} off");
                g.ClearModes(); g.IssuePierce(u, to); Play(g); var hit = f.Where(e => e.Hp < 90).ToHashSet(); hits += hit.Count; stopped += said.Count(m => m.say.EndsWith("MISSED"));
                Must(said.Where(m => !m.say.EndsWith("MISSED")).Select(m => m.who).ToHashSet().SetEquals(hit.Where(seen.Contains)), $"(d) board {boards}: marked {string.Join(",", said.Where(m => !m.say.EndsWith("MISSED")).Select(m => m.who.Name))}, hit {string.Join(",", hit.Where(seen.Contains).Select(e => e.Name))}");
                Must(hit.All(e => g.WallsTo(u, e) <= 1), $"(d) board {boards}: hit through {hit.Max(e => g.WallsTo(u, e))} walls");
            }
            Must(hits > 200 && stopped > 10, $"(d) {hits} hit and {stopped} behind the second wall: nothing was tested");
            // ── (e) ──
            {
                string Note(bool somebody, bool shut)
                {
                    var (g, u, _) = Stage(UpId.Pierce, true, 4, 4, somebody ? new[] { (8, 4), (17, 4) } : new[] { (8, 4) });
                    for (int y = 0; y < 22; y++) { g.Grid.SetEdgeV(12, y, EdgeKind.High); if (shut) g.Grid.SetEdgeV(13, y, EdgeKind.High); }
                    Look(g); if (somebody && Vision.Shows(g.Enemies[1])) return "in sight, nothing to test"; g.ArmAt("pierce", 8, 4); return g.LineNote();
                }
                Must(Note(true, false) is { } a && a.Contains("OUT OF SIGHT") && a == Note(false, false), $"(e) says '{Note(true, false)}' with somebody there and '{Note(false, false)}' without");
                var (h, v, _) = Stage(UpId.Pierce, true, 4, 4, (8, 4)); for (int y = 0; y < 22; y++) h.Grid.Tiles[10, y] = h.Grid.Tiles[12, y] = TileType.HighCover; Look(h); h.ArmAt("pierce", 8, 4);
                Must(h.LineEnd(v, 8, 4) < 9, $"(e) the line runs {h.LineEnd(v, 8, 4):0.0} tiles to a second wall 8 tiles off");
            }
        }
        catch (Exception e) { fails.Add(e.ToString()); }
        finally { View3D.ResetCamera(); Vision.Enabled = scan0; Vision.Contacts.Clear(); Stats.ClearLog(); Cfg.SetBoard(w0, h0, t0); }
        return fails.Count == 0 ? $"REACHTEST: PASS [{boards} boards, {hits} hit, {stopped} behind the second wall]" : "REACHTEST: FAIL\n  " + string.Join("\n  ", fails);
    }
}
