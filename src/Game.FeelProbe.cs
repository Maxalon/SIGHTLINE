using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// SIGHTLINE_FEELPROBE=1: an instrument, no verdict. Real frames through `Update` at 60 a second, as a player has them (no autopilot, the scan on),
/// and where the time of the hostiles' turn goes, with 6 and with 12 of them awake, and with SPACE held.
public partial class Game
{
    static string TurnFrame(Game g)
    {
        if (g.Phase != Phase.EnemyTurn) return "ours";
        if (g.HitStop > 0f) return "freeze";
        var a = g.ActiveAnim;
        bool seen(Unit u) => u != null && u.Alive && Vision.Shows(u);
        if (a is WaitAnim) return g.IntentUnit == null ? g.BannerTimer > 0.55f ? "banner" : "pause" : seen(g.IntentUnit) ? "plan, seen" : "plan, UNSEEN";
        if (a is MoveStepAnim m) return seen(m.Unit) ? "walk, seen" : "walk, UNSEEN";
        if (a is ShotAnim) return "shot";
        if (a != null) return a.GetType().Name;
        return g.BannerTimer > 0.55f ? "banner" : "between";
    }

    public static string FeelProbe()
    {
        var say = new System.Text.StringBuilder(); var feed0 = Inp.Feed; var pin0 = Hud.MousePin; double clock = 100;
        var (w0, h0, t0, cam0, en0, curve0) = (Cfg.GridW, Cfg.GridH, Cfg.Tile, Display.AutoCam, Vision.Enabled, BoardCurve); Game g = null;
        void Frame(KeyboardKey? key = null, KeyboardKey? held = null)
        {
            var f = new Inp.Frame { Dt = 1f / 60f, Time = clock += 1.0 / 60, Mouse = new Vector2(640, 400) };
            if (key is { } k) { f.Pressed.Add(k); f.Keys.Enqueue((int)k); }
            if (held is { } h) f.Down.Add(h);
            Inp.Feed = f; Hud.MousePin = f.Mouse; g.Update(f.Dt); View3D.Observe(g);
        }
        try
        {
            BoardCurve = true; Vision.Enabled = true;
            foreach (int n in new[] { 6, 12 })
                foreach (var hurry in new[] { false, true })
                {
                    var sum = new Dictionary<string, int>(); int all = 0, turns = 0, longest = 0;
                    for (int seed = 0; seed < 8; seed++)
                    {
                        g = StageBoard(4400 + seed, 5, Objective.Eliminate, 4); g.BriefLines = null; g.CalloutText = null; g.SquadConcealed = false;
                        foreach (var p in g.Players) p.Hp = p.MaxHp = 60;
                        while (g.Enemies.Count < n) { var c = g.Enemies[g.Enemies.Count % 5].Ghost(); g.Enemies.Add(c); }
                        for (int i = n; i < g.Enemies.Count; i++) g.Enemies[i].Alive = false;
                        var s = g.Players[0]; var map = g.Grid.CostMap(s.X, s.Y, null, out _, 99999); var at = g.StageNear((s.X, s.Y), 5, 900, map);
                        for (int i = 0; i < n; i++) { var t = at[Math.Min(at.Count - 1, i * 40)]; g.StagePut(g.Enemies[i], t.x, t.y); g.Enemies[i].Alert = AlertLevel.Alert; g.Enemies[i].Mobility = 4; }
                        g.BannerTimer = 0f; View3D.Observe(g); for (int i = 0; i < 90; i++) Frame();
                        for (int turn = 0; turn < 2; turn++)
                        {
                            for (int i = 0; i < 600 && (g.Phase != Phase.PlayerTurn || g._anims.Count > 0); i++) Frame();
                            g.EndPlayerTurn(); int k = 0;
                            for (; k < 7200 && g.Phase == Phase.EnemyTurn; k++) { var w = TurnFrame(g); sum[w] = sum.GetValueOrDefault(w) + 1; Frame(held: hurry ? KeyboardKey.Space : null); }
                            all += k; turns++; longest = Math.Max(longest, k);
                        }
                    }
                    say.Append($"\n  {n,2} hostiles{(hurry ? ", SPACE held" : "")}: {all / 60f / turns:0.0} s a turn, the longest {longest / 60f:0.0} s;  " + string.Join("  ", sum.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value / 60f / turns:0.00}")));
                }
        }
        finally { Inp.Feed = feed0; Hud.MousePin = pin0; (Display.AutoCam, Vision.Enabled, BoardCurve) = (cam0, en0, curve0); Cfg.SetBoard(w0, h0, t0); }
        return "FEELPROBE: DONE" + say;
    }
}
