using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// SIGHTLINE_FOEPACETEST=1: the hostiles' turn and the flashes, as a player has them: no autopilot, the scan on, real frames.
///   A  the same hostiles do the same things in the same order with the same dice, with the short pauses and with the long ones
///   B  ...and it is over sooner
///   C  before a round flies at us its marks were up for a third of a second, whoever fires it and however late in the turn
///   D  what nobody sees takes no time: the turn is as long with nine of them out of sight as with one (a tenth of a second for the thinking)
///   E  the picture never brightens more than three times a second, nor does one place, and a storm of blows shakes less than one
///   F  REDUCE FLASH: off in a settings file that does not know it, kept in one that does, its row on the card does it, and it takes light and shake down
public partial class Game
{
    public static string FoePaceSelfTest()
    {
        var bad = new List<string>(); void Must(bool ok, string why) { if (!ok && bad.Count < 12) bad.Add(why); }
        var feed0 = Inp.Feed; var pin0 = Hud.MousePin; double clock = 100; string path = Display.SettingsPathPublic; var stash = SaveGame.StashForSelfTest(path);
        var (w0, h0, t0, cam0, en0, curve0, brisk0, calm0) = (Cfg.GridW, Cfg.GridH, Cfg.Tile, Display.AutoCam, Vision.Enabled, BoardCurve, Brisk, Display.ReduceFlash); Game g = null;
        void Frame() { Inp.Feed = new Inp.Frame { Dt = 1f / 60f, Time = clock += 1.0 / 60, Mouse = new Vector2(640, 400) }; Hud.MousePin = new Vector2(640, 400); g.Update(1f / 60f); View3D.Observe(g); }
        Game Board(int seed, int n, bool dark)
        {
            g = StageBoard(4400 + seed, 5, Objective.Eliminate, 4); g.BriefLines = null; g.CalloutText = null; g.SquadConcealed = false;
            foreach (var p in g.Players) { p.Hp = p.MaxHp = 60; p.OnOverwatch = !dark; }
            while (g.Enemies.Count < n) { var c = g.Enemies[g.Enemies.Count % 5].Ghost(); g.Enemies.Add(c); }
            for (int i = n; i < g.Enemies.Count; i++) g.Enemies[i].Alive = false;
            var s = g.Players[0]; var map = g.Grid.CostMap(s.X, s.Y, null, out _, 99999); View3D.Observe(g);
            var at = dark ? g.StageNear((s.X, s.Y), 12, 900, map).Where(t => Vision.At(t.x, t.y) != Vision.Visible).Reverse().ToList() : g.StageNear((s.X, s.Y), 5, 900, map);
            for (int i = 0; i < n; i++) { var t = at[Math.Min(at.Count - 1, i * (dark ? 3 : 40))]; g.StagePut(g.Enemies[i], t.x, t.y); g.Enemies[i].Alert = AlertLevel.Alert; g.Enemies[i].Mobility = dark ? 0 : 4; if (dark) g.Enemies[i].Ammo = g.Enemies[i].Weapon.Clip; }
            g.BannerTimer = 0f; View3D.Observe(g); for (int i = 0; i < 90; i++) Frame();
            return g;
        }
        try
        {
            BoardCurve = true; Vision.Enabled = true; Display.ReduceFlash = false;
            int[] took = new int[2]; int rounds = 0, least = 999;
            for (int seed = 0; seed < 5; seed++)
            {
                var told = new string[2];
                foreach (int k in new[] { 0, 1 })
                {
                    Brisk = k == 1; Board(seed, 12, false); Util.Reseed(900 + seed); var log = new System.Text.StringBuilder();
                    MoveStepAnim.StackProbe = (_, m) => log.Append($"w{g.Enemies.IndexOf(m.Unit)}:{m.Tx},{m.Ty} ");
                    ActProbe = (e, p, a, b, c) => log.Append($"a{g.Enemies.IndexOf(e)}:{e.X},{e.Y}:{a},{b},{c} ");
                    for (int turn = 0; turn < 2; turn++)
                    {
                        for (int i = 0; i < 600 && (g.Phase != Phase.PlayerTurn || g._anims.Count > 0); i++) Frame();
                        foreach (var p in g.Players) p.OnOverwatch = p.Alive && p.Ammo > 0;
                        g.EndPlayerTurn(); Anim last = null; int up = 0; Unit of = null;
                        for (int i = 0; i < 7200 && g.Phase == Phase.EnemyTurn; i++)
                        {
                            if (g.IntentUnit != of) { of = g.IntentUnit; up = 0; }
                            if (of != null && Vision.Shows(of) && g.IntentUp) up++;
                            Frame(); took[k]++; var a = g.ActiveAnim; if (a == null || a == last || !a.Started) continue; last = a;
                            if (a is ShotAnim s) { log.Append($"s{g.Enemies.IndexOf(s.A)}>{g.Players.IndexOf(s.D)}:{s.Res.Hit},{s.Res.Damage} "); if (k == 1 && !s.Reaction && !s.Quick && s.A == of && Vision.Shows(s.A) && !s.Retort) { rounds++; least = Math.Min(least, up + 6); } }
                            else if (a is GrenadeAnim q) log.Append($"g{g.Enemies.IndexOf(q.Thrower)}:{q.Tx},{q.Ty} ");
                        }
                        log.Append("| " + string.Join(" ", g.Players.Concat(g.Enemies).Select(u => $"{u.X},{u.Y},{u.Hp},{u.Ammo},{u.ActionsLeft},{u.OnOverwatch}"))).Append($" dice {Util.Rng.Next()} ");
                    }
                    told[k] = log.ToString();
                }
                int at = 0; while (at < Math.Min(told[0].Length, told[1].Length) && told[0][at] == told[1][at]) at++;
                Must(told[0] == told[1], $"A{seed}: another turn from '{told[0].Substring(Math.Max(0, at - 20), Math.Min(60, told[0].Length - Math.Max(0, at - 20)))}'"); Must(told[0].Contains('s') && told[0].Contains('w'), $"A{seed}: vacuous");
            }
            MoveStepAnim.StackProbe = null; Brisk = true;
            Must(took[1] < took[0] * 0.87f, $"B: {took[1]} frames for {took[0]}"); Must(rounds >= 8 && least >= 19, $"C: {rounds} rounds, one after {least} frames");

            var dark = new int[2]; foreach (int k in new[] { 0, 1 }) { Board(1, k == 0 ? 1 : 9, true); Must(g.Enemies.All(e => !e.Alive || !Vision.Shows(e)), "D: one is in sight"); g.EndPlayerTurn(); for (; dark[k] < 3000 && g.Phase == Phase.EnemyTurn; dark[k]++) Frame(); Must(g.Enemies.All(e => !e.Alive || !Vision.Shows(e)), "D: one came into sight"); }
            Must(Math.Abs(dark[0] - dark[1]) <= 6, $"D: {dark[0]} frames with one out of sight, {dark[1]} with nine");

            g._postFxBloom = 0f; g._bloomAge = 9f; g._bloomDue = 0f; g._deathAge = 9f; g.DeathFlash = 0f; var rise = new List<int>(); var red = new List<int>(); var lit = new List<int>();
            g.Fx.Lights.Clear();
            for (int i = 0; i < 240; i++)
            {
                float b = g._postFxBloom, d = g.DeathFlash; if (i % 7 == 0) { g.AddBloom(0.1f); int n = g.Fx.Lights.Count; g.Fx.PlaceFx++; g.Fx.Flash(new Vector2(500, 300), Pal.Foe, 40f); g.Fx.PlaceFx--; if (g.Fx.Lights.Count > n) lit.Add(i); } if (i % 11 == 0) g.FlashDeath();
                g.TickFlashes(1f / 60f); g.Fx.Update(1f / 60f); if (g._postFxBloom > b + 0.02f) rise.Add(i); if (g.DeathFlash > d + 0.02f) red.Add(i);
            }
            foreach (var (what, l) in new[] { ("the glow", rise), ("the red", red), ("one place", lit) }) { Must(l.Count >= 3, $"E: vacuous, {what}"); Must(l.All(i => l.Count(j => j >= i && j < i + 60) <= 3), $"E: {what} flares {l.Max(i => l.Count(j => j >= i && j < i + 60))} times in a second"); }
            g.Fx.Shake = 0f; for (int i = 0; i < 60; i++) g.Fx.Update(1f / 60f); float most = 0f; for (int i = 0; i < 90; i++) { if (i % 6 == 0) g.Fx.AddShake(9f); g.Fx.Update(1f / 60f); if (i > 20) most = MathF.Max(most, g.Fx.Shake); }
            Must(most < 9.5f, $"E: blow on blow shakes {most:0.0}");

            Directory.CreateDirectory(Path.GetDirectoryName(path)); Display.ReduceFlash = true; File.WriteAllText(path, "{\"AutoCam\":true,\"SizeIdx\":1}"); Display.LoadForTest(); Must(!Display.ReduceFlash, "F: on in an old file");
            Display.ReduceFlash = true; Display.SaveForTest(); Display.ReduceFlash = false; Display.LoadForTest(); Must(Display.ReduceFlash, "F: not kept");
            Must(Display.Calm(0.3f) == 0.3f, "F: does nothing"); g.Paused = true; Raylib.BeginDrawing(); Hud.Draw(g); Raylib.EndDrawing();
            var mid = new Vector2(Hud.PauseFlash.X + Hud.PauseFlash.Width / 2f, Hud.PauseFlash.Y + Hud.PauseFlash.Height / 2f); string id = g.PauseHit(mid); Must(id == "flash", $"F: the row hits '{id}'"); if (id != null) g.ActPause(id); Must(!Display.ReduceFlash && Display.Calm(0.3f) == 1f, "F: the row does not turn it off");
        }
        finally
        {
            MoveStepAnim.StackProbe = null; Inp.Feed = feed0; Hud.MousePin = pin0; try { File.Delete(path); } catch { } SaveGame.RestoreForSelfTest(stash); ActProbe = null; (Display.AutoCam, Vision.Enabled, BoardCurve, Brisk, Display.ReduceFlash) = (cam0, en0, curve0, brisk0, calm0); Cfg.SetBoard(w0, h0, t0);
        }
        return bad.Count == 0 ? "FOEPACETEST: PASS" : "FOEPACETEST: FAIL " + string.Join(" | ", bad);
    }
}
