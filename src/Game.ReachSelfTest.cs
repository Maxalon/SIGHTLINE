using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_REACHTEST=1: what the preview of a PIERCE says about its line (Game.Reach.cs).
    /// (a) on boards by dice, scan layer on: it marks those the squad sees and nobody else, those it marks are those it hits, and whenever it hits somebody nobody saw, it had said that it may.
    /// (b) it says so in the same words whether anybody stands there or not, and says nothing while the whole line is in sight. (c) why a foe is refused is not written under the lines over the bar.
    public static string ReachSelfTest()
    {
        var fails = new List<string>(); void Must(bool ok, string what) { if (!ok && fails.Count < 20) fails.Add(what); }
        var (w0, h0, t0, scan0) = (Cfg.GridW, Cfg.GridH, Cfg.Tile, Vision.Enabled); int boards = 0, hits = 0, unseen = 0;
        try
        {
            (Game g, Unit u, List<Unit> foes) Stage((int x, int y)[] at, int ux = 4, int uy = 9)
            {
                Vision.Enabled = true; Util.Reseed(4242);
                var g = FixStage(40, 22, Objective.Eliminate, 77, 4); var gr = g.Grid;
                for (int i = 0; i < gr.W; i++) for (int j = 0; j < gr.H; j++) { gr.Tiles[i, j] = TileType.Floor; gr.Barrel[i, j] = false; gr.Height[i, j] = 0; gr.Smoke[i, j] = 0; }
                gr.ClearEdges(); gr.ClearGround(); gr.ClearLevels(); g.SquadConcealed = false; g.Phase = Phase.PlayerTurn;
                var u = g.Players.First(p => !p.IsVip); g.Players.RemoveAll(p => p != u); g.Enemies.Clear(); (u.X, u.Y) = (ux, uy); u.SyncPos();
                u.Cls = "SHARPSHOOTER"; u.Weapon = Weapon.Make(WeaponKind.Sniper); u.Ups.Clear(); u.Ups.Add(UpId.Pierce); u.Aim = 400; u.Ammo = 4; u.VerbCd = 0; u.CapUsed = false; u.BeginTurn(); g.Selected = u;
                foreach (var (x, y) in at)
                {
                    var e = Mission.Hostile("F" + g.Enemies.Count, "GRUNT", WeaponKind.Rifle, 90, 60, 6, x, y); e.PodId = 1; e.Hp = e.MaxHp = 90; e.Alert = AlertLevel.Alert; e.SyncPos(); g.Enemies.Add(e);
                }
                Combat.AllUnits = new Both(g); Look(g); g.RecomputeMoveCost(); return (g, u, g.Enemies);
            }
            void Look(Game g) { if (Vision.Enabled) Vision.Reset(g.Grid); View3D.Observe(g); }
            void Play(Game g) { for (int i = 0; i < 4000 && g._anims.Count > 0; i++) { var a = g._anims[0]; if (!a.Started) { a.Started = true; a.OnStart(g); } if (a.Update(g, 1f / 60f) && g._anims.Count > 0 && g._anims[0] == a) g._anims.RemoveAt(0); } g._anims.Clear(); }

            // ── (a) ──
            var dice = new Random(92);
            for (; boards < 300; boards++)
            {
                var at = Enumerable.Range(0, 9).Select(_ => (x: 5 + dice.Next(20), y: 6 + dice.Next(7))).Where(t => t != (4, 9)).Distinct().ToArray();
                var (g, u, f) = Stage(at);
                for (int k = 0; k < 40; k++)
                {
                    int x = 5 + dice.Next(20), y = dice.Next(22); if (at.Contains((x, y))) continue;
                    if (k % 3 == 0) g.Grid.Tiles[x, y] = TileType.HighCover; else if (k % 3 == 1) g.Grid.SetEdgeV(x, y, EdgeKind.High); else g.Grid.SetEdgeH(x, y, EdgeKind.High);
                }
                Look(g); if (boards % 2 == 0) foreach (var e in f.Where((_, i) => i % 2 == 0)) e.Scanned = 1; g.RefreshContacts();
                var to = f.Where(e => Vision.Shows(e) && g.PierceOk(u, e)).OrderByDescending(e => g.OnLine(u, e.X, e.Y).Count(o => !Vision.Shows(o))).FirstOrDefault(); if (to == null) continue;
                g.ArmAt("pierce", to.X, to.Y); var said = VerbRow("pierce").Marks(g, u, to.X, to.Y).Select(m => m.who).ToHashSet(); var seen = f.Where(Vision.Shows).ToHashSet(); string note = g.LineNote();
                Must(said.All(seen.Contains), $"(a) board {boards}: the preview names somebody nobody sees");
                g.ClearModes(); g.IssuePierce(u, to); Play(g); var hit = f.Where(e => e.Hp < 90).ToHashSet(); hits += hit.Count; int dark = hit.Count(e => !seen.Contains(e)); unseen += dark;
                Must(said.SetEquals(hit.Where(seen.Contains)), $"(a) board {boards}: marked {string.Join(",", said.Select(m => m.Name))}, hit {string.Join(",", hit.Where(seen.Contains).Select(e => e.Name))}");
                Must(dark == 0 || note != null, $"(a) board {boards}: hit {dark} nobody saw and had not said that it may");
            }
            Must(hits > 200 && unseen > 20, $"(a) {hits} hit, {unseen} of them unseen: nothing was tested");
            // ── (b) ──
            {
                string Note(bool somebody)
                {
                    var (g, u, _) = Stage(somebody ? new[] { (8, 4), (17, 4) } : new[] { (8, 4) }, 4, 4); for (int y = 0; y < 22; y++) g.Grid.SetEdgeV(12, y, EdgeKind.High);
                    Look(g); if (somebody && Vision.Shows(g.Enemies[1])) return "in sight, nothing to test"; g.ArmAt("pierce", 8, 4); return g.LineNote();
                }
                string with = Note(true), without = Note(false); Must(with?.Contains("OUT OF SIGHT") == true && with == without, $"(b) says '{with}' with somebody there and '{without}' without");
                var (o, v, _) = Stage(new[] { (36, 4) }, 32, 4); Look(o); o.ArmAt("pierce", 36, 4); Must(o.TgtOk && o.LineNote() == null, $"(b) the whole line is in sight, and it says '{o.LineNote()}'");
            }
            // ── (c) ──
            {
                var (g, u, _) = Stage(new[] { (8, 4) }, 4, 4); g.ArmAt("pierce", 8, 4); Hud.Cards.Clear(); Hud.Panels.Clear(); Raylib_cs.Raylib.BeginDrawing(); g.DrawHudLayer(); Raylib_cs.Raylib.EndDrawing();
                Must(Hud.Cards.Count(c => c.Height == 24f && c.Y > 500f) >= 2, "(c) the words on the board do not know where the lines over the bar lie"); Hud.Cards.Clear(); Hud.Panels.Clear();
            }
        }
        catch (Exception e) { fails.Add(e.ToString()); }
        finally { View3D.ResetCamera(); Vision.Enabled = scan0; Vision.Contacts.Clear(); Stats.ClearLog(); Cfg.SetBoard(w0, h0, t0); }
        return fails.Count == 0 ? $"REACHTEST: PASS [{boards} boards, {hits} hit, {unseen} of them unseen]" : "REACHTEST: FAIL\n  " + string.Join("\n  ", fails);
    }
}
