using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_UNSEENTEST=1: somebody nobody sees shoots at the squad (View3D.Unseen.cs).
    /// (a) the mark says who was shot at, from which side, the gun and about how far; the log says the gun and not the name. (b) two shooters on one line, tiles
    /// apart, leave the same mark. (c) nothing is drawn within three tiles of the shooter. (d) one in sight has a name, a muzzle and no mark. (e) the mark lasts
    /// through the squad's next turn, goes when the shooter is seen or its place is looked at, stays when who it hit has fallen, and does not tell of a death nobody saw. (f) smoke is advised by those who have some.
    /// (g) as drawn: two shooters at one soldier are two signs and the advice once; when the soldier has left, the sign names the place and nobody. (h) a soldier under a lock wears the word for as
    /// long as it holds, also when nobody sees who holds it. (i) no line of the log loses a word at any text size. (k) the log says that the squad, or a soldier in the shadows, is hidden no longer, and names nobody unseen.
    public static string UnseenSelfTest()
    {
        var fails = new List<string>(); void Must(bool ok, string what) { if (!ok) fails.Add(what); }
        var (w0, h0, t0, scan0) = (Cfg.GridW, Cfg.GridH, Cfg.Tile, Vision.Enabled); int shots = 0; float ui0 = Cfg.UiScale; double clock = 20;
        try
        {
            Vision.Enabled = true;
            (Game g, Unit at, Unit by) Stage(int x, int y, WeaponKind gun)
            {
                var g = FixStage(48, 28, Objective.Eliminate, 77, 4); var gr = g.Grid; for (int i = 0; i < gr.W; i++) for (int j = 0; j < gr.H; j++) gr.Tiles[i, j] = TileType.Floor;
                gr.ClearEdges(); g.SquadConcealed = false; var at = g.Players.First(p => !p.IsVip); var by = g.Enemies[0];
                g.Players.RemoveAll(p => p != at); g.Enemies.RemoveAll(e => e != by); (at.X, at.Y) = (6, 14); at.SyncPos(); at.Weapon = Weapon.Make(WeaponKind.Smg);
                (by.X, by.Y) = (x, y); by.SyncPos(); by.Weapon = Weapon.Make(gun); Vision.Reset(gr); View3D.Observe(g); g.Fx.Particles.Clear(); g.Fx.Lights.Clear(); Stats.ClearLog(); return (g, at, by);
            }
            void Fire(Game g, Unit by, Unit at)
            {
                var a = new ShotAnim(by, at, new ShotResult { Hit = true, Damage = 1, Odds = Combat.ComputeOdds(g.Grid, by, at) }); a.OnStart(g); a.Update(g, 0.2f); shots++;
            }

            // ── (a), (c) ──
            foreach (var (x, y, gun, word) in new[] { (22, 14, WeaponKind.Sniper, "UNSEEN SNIPER, 15+ TILES"), (18, 14, WeaponKind.Rifle, "UNSEEN RIFLE, 10+ TILES"), (16, 24, WeaponKind.Lmg, "UNSEEN LMG, 10+ TILES"), (17, 5, WeaponKind.Shotgun, "UNSEEN SHOTGUN, 10+ TILES"), (6, 25, WeaponKind.Smg, "UNSEEN SMG, 10+ TILES") })
            {
                var (g, at, by) = Stage(x, y, gun); string where = $"(a) {gun} at {x},{y}"; Must(!Vision.Shows(by), $"{where}: in sight, nothing to test"); Fire(g, by, at);
                var l = View3D.ShotMarks(g); if (l.Count != 1) { fails.Add($"{where}: {l.Count} marks"); continue; }
                var m = l[0]; Must(m.At == at && (m.X, m.Y) == (at.X, at.Y) && Vector2.Distance(m.To, Vector2.Normalize(new Vector2(x - at.X, y - at.Y))) < 0.02f, $"{where}: points {m.To} from {m.X},{m.Y}");
                Must(View3D.ShotWord(m) == word.Replace(",", $" ON {at.Name},"), $"{where}: '{View3D.ShotWord(m)}', not '{word}'");
                string log = Stats.CombatLog.Count > 0 ? Stats.CombatLog[^1].Text : ""; Must(log.StartsWith($"UNSEEN {View3D.GunHeard(by)} > {at.Name}") && !log.Contains(by.Name) && !log.Contains(by.Cls), $"{where}: the log says '{log}'");
                float Off(Vector2 p) => Vector2.Distance(p, by.Pos) / Cfg.Tile; var drawn = g.Fx.Particles.Select(p => p.Pos).Concat(g.Fx.Lights.Select(p => p.Pos)).ToList();
                Must(drawn.Count > 0 && drawn.All(p => Off(p) > 3f), $"(c) {gun} at {x},{y}: {drawn.Count(p => Off(p) <= 3f)} of {drawn.Count} effects within three tiles of a shooter nobody sees");
            }

            // ── (b) ──
            {
                var seen = new HashSet<string>(); foreach (int x in new[] { 22, 24, 26 }) { var (g, at, by) = Stage(x, 14, WeaponKind.Sniper); Fire(g, by, at); var m = View3D.ShotMarks(g).Single(); seen.Add($"{View3D.ShotWord(m)}|{m.To}|{m.X},{m.Y}"); }
                Must(seen.Count == 1, $"(b) the mark tells tiles on one line apart: {string.Join("  ", seen)}");
            }

            // ── (d) ──
            {
                var (g, at, by) = Stage(12, 14, WeaponKind.Rifle); Must(Vision.Shows(by), "(d) not in sight"); Fire(g, by, at);
                Must(View3D.ShotMarks(g).Count == 0 && Stats.CombatLog[^1].Text.StartsWith(by.Name) && g.Fx.Particles.Any(p => Vector2.Distance(p.Pos, by.Pos) < Cfg.Tile), $"(d) one in sight: {View3D.ShotMarks(g).Count} marks, '{Stats.CombatLog[^1].Text}'");
            }

            // ── (e) ──
            foreach (string how in new[] { "waits", "seen", "looked", "dead", "victim" })
            {
                var (g, at, by) = Stage(22, 14, WeaponKind.Sniper); Fire(g, by, at); g._turnCount++; Must(View3D.ShotMarks(g).Count == 1, $"(e) {how}: gone before the squad's turn");
                if (how == "waits") g._turnCount++; else if (how == "dead") by.Alive = false; else if (how == "victim") at.Alive = false;
                else { if (how == "looked") { (by.X, by.Y) = (40, 14); by.SyncPos(); } (at.X, at.Y) = (16, 14); at.SyncPos(); }
                View3D.Observe(g); int n = View3D.ShotMarks(g).Count; Must(n == (how is "dead" or "victim" ? 1 : 0), $"(e) {how}: {n} marks");
            }

            // ── (f) ──
            {
                var (g, at, _) = Stage(22, 14, WeaponKind.Sniper); at.UtilGear[1] = UpId.None; at.Cls = "RANGER"; at.Rank = Gear.UtilRank; at.RefillItems();
                Must(at.UtilityIn(1) == ItemKind.Smoke && View3D.ShotAnswer(g).Contains("SMOKE"), $"(f) with smoke: '{View3D.ShotAnswer(g)}'"); at.ItemCharge = 0; Must(!View3D.ShotAnswer(g).Contains("SMOKE"), "(f) smoke is advised to a squad that has none");
            }

            // ── (g), (h) ──
            List<string> Words(Game g) { Hud.Cards.Clear(); Renderer.TimePin = Hud.TimePin = clock += 1; g.Fx.Texts.Clear(); View3D.FrameOnSquad(g.Grid, g.Players); return View3D.WordsDrawn(g).Select(k => k.T).ToList(); }
            {
                var (g, at, by) = Stage(18, 14, WeaponKind.Sniper); var two = Mission.Hostile("TWO", "GRUNT", WeaponKind.Rifle, 9, 60, 6, 6, 26); two.SyncPos(); g.Enemies.Add(two); g.Phase = Phase.PlayerTurn; g.BriefLines = null; View3D.Observe(g);
                Must(!Vision.Shows(by) && !Vision.Shows(two), "(g) in sight, nothing to test"); Fire(g, by, at); Fire(g, two, at); var w = Words(g); int Said(string s) => w.Count(t => t.Contains(s));
                Must(Said($"UNSEEN SNIPER ON {at.Name}") == 1 && Said($"UNSEEN RIFLE ON {at.Name}") == 1 && Said("STOPS IT") == 1, $"(g) two shooters, one soldier: {string.Join(" / ", w)}");
                (at.X, at.Y) = (4, 12); at.SyncPos(); w = Words(g); Must(View3D.ShotMarks(g).Count == 2, "(g) a step to the side ends the marks"); Must(Said("AIMED HERE") == 2 && Said($" ON {at.Name}") == 0, $"(g) the soldier has left: {string.Join(" / ", w)}");
            }
            {
                var (g, at, by) = Stage(18, 14, WeaponKind.Sniper); g.Phase = Phase.PlayerTurn; g.BriefLines = null; by.Cls = "SNIPER"; by.Answer = AnswerKind.Nest; by.Alert = AlertLevel.Alert; (by.LockOn, by.LockHp) = (at, by.Hp);
                Must(g.LockHolds(by, at) && !Vision.Shows(by), "(h) no lock from out of sight, nothing to test"); var w = Words(g); Must(w.Count(t => t == "LOCKED ON") == 1, $"(h) under a lock: {string.Join(" / ", w)}");
                by.Hp--; w = Words(g); Must(!w.Contains("LOCKED ON"), "(h) the lock is broken, and the word stays");
            }

            // ── (i) ──
            foreach (float ui in Display.UiScaleLevels) foreach (string line in new[] { "Whoever is still here sets out when this turn ends", "March stopped: new contact, and they are awake and coming", "KRESS is spotted: SHADOW is over" })
            {
                var (g, _, _) = Stage(22, 14, WeaponKind.Rifle); g.Phase = Phase.PlayerTurn; g.BriefLines = null; Stats.Log(1, 1, line); Cfg.UiScale = ui; Hud.ForgetLog(); var ink = new List<(string t, float x)>();
                Raylib_cs.Raylib.BeginDrawing(); Cfg.InkProbe = (t, p, box, _, _) => { if (p.X >= Hud.LogPanelX && p.Y > 210) ink.Add((t, p.X + box.X)); };
                try { g.DrawHudLayer(); } finally { Cfg.InkProbe = null; Raylib_cs.Raylib.EndDrawing(); Cfg.UiScale = ui0; }
                Must(string.Join(" ", ink.Select(k => k.t)).Contains(line), $"(i) at {ui * 100:0}% the log says '{string.Join(" ", ink.Select(k => k.t))}', not '{line}'"); Must(ink.All(k => k.x <= Hud.LogPanelX + MathF.Round(Hud.LogPanelWBase * MathF.Max(1f, ui))), $"(i) at {ui * 100:0}% a line runs out of the log");
            }

            // ── (k) ──
            {
                var (g, at, by) = Stage(22, 14, WeaponKind.Rifle); string Last() => Stats.CombatLog.Count > 0 ? Stats.CombatLog[^1].Text : "";
                g.SquadConcealed = true; g.BreakConcealment(target: at, seenBy: by); Must(Last().StartsWith(at.Name) && Last().Contains("no longer hidden") && !Last().Contains(by.Name) && !Last().Contains(Codex.Called(by)), $"(k) seen: '{Last()}'");
                Stats.ClearLog(); g.SquadConcealed = true; g.BreakConcealment(); Must(Last().Contains("no longer hidden"), $"(k) heard: '{Last()}'"); Stats.ClearLog(); at.Shadowed = 2; g.Unshadow(at, "SPOTTED"); Must(Last().StartsWith(at.Name) && Last().Contains("SHADOW"), $"(k) spotted: '{Last()}'");
                Stats.ClearLog(); at.Shadowed = 2; g.Unshadow(at); Must(Last() == "", $"(k) a shot of its own out of the shadows: '{Last()}'");
            }
        }
        catch (Exception e) { fails.Add(e.ToString()); }
        finally { Cfg.UiScale = ui0; Renderer.TimePin = Hud.TimePin = -1.0; Hud.ForgetLog(); View3D.ResetCamera(); Vision.Enabled = scan0; Vision.Contacts.Clear(); Stats.ClearLog(); Cfg.SetBoard(w0, h0, t0); }
        return fails.Count == 0 ? $"UNSEENTEST: PASS [{shots} shots]" : "UNSEENTEST: FAIL\n  " + string.Join("\n  ", fails);
    }
}
