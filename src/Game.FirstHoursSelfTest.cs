using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_FIRSTHOURTEST=1: what a newcomer stumbled over in the first hours.
    /// (a) a pointer on the ring of the unseen INTEL means that tile, also beside known higher ground. (b) the end of the drill lists who lives, and nothing that only a run has.
    /// (c) a walk to a task that leaves no action for it says so. (d) no card about the fight under the sheets of the barracks. (e) no name on the bar is wider than its button,
    /// used up or not, at any text size. (f) who was patched up and resupplied is named once.
    public static string FirstHourSelfTest()
    {
        var fails = new List<string>(); void Must(bool ok, string what) { if (!ok) fails.Add(what); }
        var (w0, h0, t0, scan0, ui0, pin0, feed0) = (Cfg.GridW, Cfg.GridH, Cfg.Tile, Vision.Enabled, Cfg.UiScale, Hud.MousePin, Inp.Feed); int marks = 0, behind = 0, labels = 0;
        List<string> Says(Game g)
        {
            var says = new List<(string, float)>(); Hud.AnimPin = 1f; Hud.TimePin = Renderer.TimePin = 1000.0;
            try { for (int i = 0; i < 2; i++) { says.Clear(); Raylib.BeginDrawing(); Cfg.CaptureText = says; Hud.Draw(g); Cfg.CaptureText = null; Raylib.EndDrawing(); } }
            finally { Cfg.CaptureText = null; Hud.AnimPin = -1f; Hud.TimePin = Renderer.TimePin = -1.0; }
            return says.Select(t => t.Item1).ToList();
        }
        Game New(int mission, Objective o)
        {
            Vision.Enabled = false; var g = new Game { NoPersist = true }; g.StartMission(mission); g.Objective = o; g.Secondary = SecondaryKind.None; g.BriefLines = null; g.TutStep = -1; g._tutPending = false; g.CachePresent = false; g._anims.Clear();
            g.Grid.ClearLevels(); g.Grid.ClearEdges(); g.Grid.ClearHazards(); for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) { g.Grid.Tiles[x, y] = TileType.Floor; g.Grid.Height[x, y] = 0; }
            g.Phase = Phase.PlayerTurn; return g;
        }
        try
        {
            Hud.MousePin = new Vector2(-4000, -4000);
            // ── (a) ──
            {
                var g = New(3, Objective.Eliminate); int x = 9, y = 5; foreach (var u in g.Players.Concat(g.Enemies)) { (u.X, u.Y) = (0, 0); u.SyncPos(); }
                for (int i = x - 1; i <= x + 1; i++) for (int j = y - 1; j <= y + 1; j++) g.Grid.Height[i, j] = 2;
                (g.CachePresent, g.CacheX, g.CacheY, g.CacheTurnsLeft) = (true, x, y, 5);
                Vision.Enabled = true; Vision.Reset(g.Grid); for (int i = 0; i < g.Grid.W; i++) for (int j = 0; j < g.Grid.H; j++) Vision.Tile[i, j] = (i, j) == (x, y) ? Vision.Unseen : Vision.Visible;
                var c = View3D.ToScreen(new Vector3(x + 0.5f, 0.05f, y + 0.5f), g.Cam3D); float r = View3D.PixelsPerUnit(g.Cam3D) * 0.3f;
                foreach (var at in new[] { c, c + new Vector2(r, 0), c - new Vector2(r, 0) })
                {
                    marks++; if (!g.PickTile(at, out int tx, out int ty) || (tx, ty) != (x, y)) Must(false, $"(a) the ring of the INTEL at {x},{y} means {tx},{ty}");
                    if (!View3D.PickTile(g.Grid, at, g.Cam3D, out tx, out ty) || (tx, ty) != (x, y)) behind++;
                }
                Must(behind > 0, "(a) vacuous: the ground alone picks it as well");
                // scanned, and the high ground still stands before it: the same; in the open the ground answers for itself
                Vision.Tile[x, y] = Vision.Visible; g.Grid.Height[x, y] = 0; foreach (var at in new[] { c, c + new Vector2(r, 0), c - new Vector2(r, 0) }) Must(g.PickTile(at, out int tx, out int ty) && (tx, ty) == (x, y), $"(a) scanned, behind higher ground: the INTEL at {x},{y} means {tx},{ty}");
                for (int i = x - 1; i <= x + 1; i++) for (int j = y - 1; j <= y + 1; j++) g.Grid.Height[i, j] = 0;
                Must(View3D.UnseenMarkAt(g, View3D.ToScreen(new Vector3(x + 0.5f, 0.05f, y + 0.5f), g.Cam3D)) == null, "(a) seen in the open, and the ring still takes the pointer");
            }
            // ── (b) ──
            foreach (bool win in new[] { true, false })
            {
                Vision.Enabled = false; var g = new Game { NoPersist = true }; g.BeginTraining(); g._anims.Clear(); var dead = g.Players[0]; dead.Kills = 9;
                foreach (var u in g.Players) if (u == dead || !win) { u.Hp = 0; u.WasDownedThisMission = true; g.KillUnit(u); }
                Must(!dead.Alive && g._run.Squad.Contains(dead), "(b) stage: nobody died"); g.EndTraining(win); var says = Says(g);
                int named = says.Count(s => s.Contains(dead.Name)); Must(named == 1, $"(b) {(win ? "won" : "lost")}: {dead.Name}, who fell, is named {named} times");
                if (!win) Must(says.Any(s => s.Contains("no survivors")), "(b) lost, and somebody survived");
                foreach (string not in new[] { "INTEL UNSPENT", "DIFFICULTY", "on mission" }) Must(!says.Any(s => s.Contains(not)), $"(b) the drill's sheet says {not}");
            }
            // ── (c) ──
            {
                var g = New(3, Objective.Steal); g.Enemies.ForEach(e => { (e.X, e.Y) = (17, 10); e.SyncPos(); }); var u = g.Players[0]; for (int i = 1; i < g.Players.Count; i++) { (g.Players[i].X, g.Players[i].Y) = (0, i); g.Players[i].SyncPos(); }
                (u.X, u.Y) = (2, 5); u.SyncPos(); u.ActionsLeft = 2; g.Selected = u; g.RecomputeMoveCost(); g.LootTile = (2 + u.MoveBudget / 2 + 3, 5);
                string At(int x) { g.HoverX = x; g.HoverY = 5; g.PathPreview = g.Grid.ReconstructPath(g._cameFrom, u.X, u.Y, x, 5); return View3D.LevelLine(g, x, 5); }
                int far = g.LootTile.x - 1; Must(g.MoveActions(far, 5) == 2, $"(c) stage: {g.MoveActions(far, 5)} actions to the drive");
                Must(At(far)?.Contains("GRAB NEXT TURN") == true, $"(c) both actions to the drive, and it says '{At(far)}'"); Must(At(far - 1)?.Contains("GRAB") != true, $"(c) away from it: '{At(far - 1)}'");
                u.ActionsLeft = 1; g.LootTile = (5, 5); g.RecomputeMoveCost(); Must(At(4)?.Contains("GRAB NEXT TURN") == true, $"(c) the last action to the drive: '{At(4)}'"); u.ActionsLeft = 2; g.RecomputeMoveCost(); Must(At(4)?.Contains("GRAB") != true, $"(c) one action of two: '{At(4)}'");
            }
            // ── (d), (e) ──
            {
                var g = New(3, Objective.Eliminate); var u = g.Selected = g.Players[0]; u.ActionsLeft = 2; u.Cls = "SHARPSHOOTER"; Says(g); var b = Hud.ActionButtons.First(q => q.Id == "hunker"); Hud.MousePin = b.Rect.Position + b.Rect.Size / 2;
                Must(Says(g).Any(s => s.Contains("Hunker down")), "(d) vacuous: no card in the fight either"); g.Phase = Phase.Barracks; Must(!Says(g).Any(s => s.Contains("Hunker down")), "(d) the card of a button under the sheet of the barracks"); g.Phase = Phase.PlayerTurn; Hud.MousePin = new Vector2(-4000, -4000);
                var verbs = Upgrades.All.Where(r => r.Kind is UpKind.Verb or UpKind.Capstone && VerbOf(r.Id) != null).ToList(); Must(verbs.Count > 5, "(e) vacuous");
                foreach (float ui in Display.UiScaleLevels) foreach (var r in verbs) foreach (bool off in new[] { false, true })
                {
                    Cfg.UiScale = ui; u.Ups.RemoveAll(q => Upgrades.Of(q).Kind is UpKind.Verb or UpKind.Capstone); u.Ups.Add(r.Id); u.CapUsed = off; u.VerbCd = off ? 2 : 0; if (u.Verb2 != r.Id && u.Capstone != r.Id) continue;
                    bool drawn = false; Hud.PlateProbe = (s, plate, ink) => { if (!s.StartsWith(r.Name)) return; drawn = true; labels++; if (ink.X < plate.X || ink.X + ink.Width > plate.X + plate.Width) Must(false, $"(e) '{s}' at {ui * 100:0}% is {ink.Width:0} wide, its button {plate.Width:0}"); };
                    List<string> says; try { says = Says(g); } finally { Hud.PlateProbe = null; } Must(drawn, $"(e) {r.Name} is not on the bar"); if (off) Must(says.Contains(r.Kind == UpKind.Capstone ? "USED" : "IN 2"), $"(e) {r.Name} does not say why it is grey");
                }
                Cfg.UiScale = ui0; Must(labels > 20, $"(e) only {labels} labels");
            }
            // ── (f) ──
            {
                var run = new Run(); run.Start(); string n = run.Squad[0].Name; run.Report.Clear(); run.Report.Add($"{n} patched up  (+1 HP)"); run.Report.Add($"{n} fully resupplied  (+5 HP)");
                var row = Hud.ReportRows(run).FirstOrDefault(s => s.StartsWith("PATCHED UP")); Must(row != null && row.EndsWith($"{n} +6"), $"(f) '{row}'");
            }
        }
        catch (Exception e) { fails.Add(e.ToString()); }
        finally { Vision.Enabled = scan0; Cfg.UiScale = ui0; Hud.MousePin = pin0; Inp.Feed = feed0; Cfg.SetBoard(w0, h0, t0); }
        return fails.Count == 0 ? $"FIRSTHOURTEST: PASS ({marks} points on a ring, {behind} of them over a neighbour; {labels} names on the bar)" : "FIRSTHOURTEST: FAIL\n   " + string.Join("\n   ", fails.Distinct().Take(14));
    }
}
