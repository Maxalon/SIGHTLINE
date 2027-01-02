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
    /// (g) the EVAC says what is still to do there, and a walk into it what comes after. (h) what a mission left unsaid is not said in the next one. (i) a walk goes round fire where that costs
    /// no action more. (j) the wheel keeps what is under the pointer there. (k) the drill counts the kills made in it, and the first campaign does not repeat its cards. (l) a hostile who dies out of
    /// sight, and why somebody can act again, stand in the log. (m) a click in the moment the briefing goes by itself is for the briefing.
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
            // ── (g) ──
            {
                Vision.Enabled = false; Cfg.SetBoard(36, 22, 32); Util.Reseed(4242); var g = new Game { NoPersist = true, ForcedObjective = Objective.Rescue }; g._run = new Run(); g._run.Start(); g._run.Mission = 2; g.SetupMission(2); g.BriefLines = null; g.CachePresent = false; g._anims.Clear(); g.Phase = Phase.PlayerTurn; g.Grid.ClearLevels(); g.Grid.ClearEdges(); g.Grid.ClearHazards(); for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) g.Grid.Tiles[x, y] = TileType.Floor;
                g.Enemies.ForEach(e => { (e.X, e.Y) = (1, 17); e.SyncPos(); }); int i = 0; foreach (var p in g.Players) { (p.X, p.Y) = (4, 2 + i++); p.ActionsLeft = 2; p.SyncPos(); } var v = g.Vip; g.EvacZone.Clear(); for (int x = 24; x < 27; x++) for (int y = 8; y < 12; y++) g.EvacZone.Add((x, y));
                Must(g.ExtractionLive && v != null, "(g) stage: no extraction"); g.CaptiveLocked = true; Must(g.EvacNote == null, $"(g) caged: '{g.EvacNote}'"); g.CaptiveLocked = false; Must(g.EvacNote?.Contains("THEN BOARD") == true, $"(g) nobody there: '{g.EvacNote}'");
                (v.X, v.Y) = (23, 9); v.SyncPos(); g.Selected = v; g.RecomputeMoveCost();
                string At() { g.PathPreview = g.WayTo(24, 9); (g.HoverX, g.HoverY) = (24, 9); return View3D.LevelLine(g, 24, 9); }
                Must(At()?.Contains("THEN BOARD [J]") == true, $"(g) one action of two into the zone: '{At()}'"); v.ActionsLeft = 1; g.RecomputeMoveCost(); Must(At()?.Contains("BOARD [J] NEXT TURN") == true, $"(g) the last action into the zone: '{At()}'");
                (v.X, v.Y) = (24, 9); v.SyncPos(); v.ActionsLeft = 0; g.Selected = v; Must(g.EvacNote == "BOARD [J] NEXT TURN" && g.CaptiveHud.Contains("BOARD"), $"(g) there, and spent: '{g.EvacNote}', '{g.CaptiveHud}'"); v.ActionsLeft = 1; Must(g.EvacNote == "BOARD [J]", $"(g) there: '{g.EvacNote}'");
                g.Selected = g.Players.First(p => !p.IsVip); Must(g.EvacNote?.Contains($"{v.Name} CAN BOARD") == true, $"(g) another one in hand: '{g.EvacNote}'"); i = 0; foreach (var p in g.Players) { (p.X, p.Y) = g.EvacZone.ElementAt(i++); p.SyncPos(); } Must(g.EvacNote?.Contains("[Z]") == true, $"(g) all there: '{g.EvacNote}'");
                Cfg.SetBoard(w0, h0, t0);
            }
            // ── (h), (i), (j), (l), (m) ──
            {
                var g = New(3, Objective.Eliminate); var u = g.Players[0]; var foe = g.Enemies[0]; g._pressureSays = "x"; g._heldFire[u] = (foe.Name, 1, "no line"); g._cacheGain = 9; g.SetupMission(4); Must(g._pressureSays == null && g._heldFire.Count == 0 && g._cacheGain == 0, "(h) the last mission's words in the next one");
                g = New(3, Objective.Eliminate); u = g.Players[0]; foreach (var q in g.Players.Concat(g.Enemies)) { (q.X, q.Y) = (16, 10); q.SyncPos(); } (u.X, u.Y) = (2, 5); u.SyncPos(); u.ActionsLeft = 2; g.Selected = u; g._coolTest = true; g.Grid.ClearGround();
                g.Grid.Fire[4, 5] = 3; g.RecomputeMoveCost(); var way = g.WayTo(6, 5); Must(way.Count > 0 && way[^1] == (6, 5) && !way.Contains((4, 5)), $"(i) through the fire: {string.Join(" ", way)}"); CoolWay = false; Must(g.WayTo(6, 5).Contains((4, 5)), "(i) vacuous: the shortest way is not through it"); CoolWay = true;
                for (int y = 0; y < g.Grid.H; y++) g.Grid.Fire[4, y] = 3; g.RecomputeMoveCost(); Must(g.WayTo(6, 5).Count > 0, "(i) no way but through it, and none is given");
                View3D.ResetCamera(); View3D.Zoom = 2f; var at = new Vector2(500, 380); Vector2 Under() { var r = View3D.ToRay(at, g.Cam3D); var p = r.Position - r.Direction * (r.Position.Y / r.Direction.Y); return new(p.X, p.Z); }
                var was = Under(); View3D.ZoomAt(g.Grid, () => g.Cam3D, at, 0.18f); float off = Vector2.Distance(was, Under()); Must(off < 0.05f, $"(j) the wheel moves what is under the pointer by {off:0.00} tiles"); View3D.ResetCamera();
                Vision.Enabled = true; Vision.Reset(g.Grid); for (int i = 0; i < g.Grid.W; i++) for (int j = 0; j < g.Grid.H; j++) Vision.Tile[i, j] = Vision.Unseen; while (g.Enemies.Count > 1) g.Enemies.RemoveAt(1); foe = g.Enemies[0]; Stats.CombatLog.Clear(); foe.Hp = 1; g.EnvDamage(foe, 2, "BLEED", Pal.Foe);
                Must(!foe.Alive && Stats.CombatLog.Any(l => l.Text.Contains("OUT OF SIGHT") && !l.Text.Contains(foe.Name)), "(l) the last one bleeds to death unseen, and the log is silent"); Vision.Enabled = false; g.Phase = Phase.PlayerTurn; g._refundedThisTurn.Clear();
                Must(RefundKill(g, u), "(l) stage"); g.LogRefund(u, "MOMENTUM"); Must(Stats.CombatLog[^1].Text.Contains("action back"), "(l) an action back without a word");
                Stats.CombatLog.Clear(); g.BriefLines = new[] { "x" }; g.BriefTimer = 0.01f; Inp.Feed = new Inp.Frame(); g.UpdateBriefing(0.02f); Must(g.BriefLines == null && !g._cardPress, "(m) stage"); Inp.Feed.Clicked.Add(MouseButton.Left); g.UpdateBriefing(0.02f); Must(g._cardPress, "(m) a click as the card goes is an order"); g.UpdateBriefing(1f); g.UpdateBriefing(0.02f); Must(!g._cardPress, "(m) the board is deaf"); Inp.Feed = feed0;
            }
            // ── (k) ──
            {
                var g = new Game { NoPersist = true }; g.BeginTraining(); Must(g.Players.Sum(p => p.Kills) == 0, "(k) the drill begins with kills"); g.OpenLessons(0); g.BriefLines = null; g.CalloutText = null; g.Phase = Phase.PlayerTurn; g.SquadConcealed = true; g.Open(TrainLessons, 3); g.TrainStep = 3; Must(g.TrainingText?.Contains("still sleep") == true, $"(k) stage: '{g.TrainingText}'");
                g.SquadConcealed = false; g.Teach(TrainLessons, 3, 0.01f); Must(g.TrainingText?.Contains("still sleep") == false, "(k) they still sleep, says the card, and they shoot"); g.OpenLessons(1 << 0 | 1 << 3); Must(g.TaughtMask == (1 << TutStepMove | 1 << TutStepFire), $"(k) taught {g.TaughtMask}");
            }
        }
        catch (Exception e) { fails.Add(e.ToString()); }
        finally { Vision.Enabled = scan0; Cfg.UiScale = ui0; Hud.MousePin = pin0; Inp.Feed = feed0; Cfg.SetBoard(w0, h0, t0); }
        return fails.Count == 0 ? $"FIRSTHOURTEST: PASS ({marks} points on a ring, {behind} of them over a neighbour; {labels} names on the bar)" : "FIRSTHOURTEST: FAIL\n   " + string.Join("\n   ", fails.Distinct().Take(14));
    }
}
