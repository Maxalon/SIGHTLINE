using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// The signs of places, the ways of a tower and the section of its floors (part of SIGHTLINE_WORDTEST). Every leg is drawn twice, the
/// second time with the switch of its mend off, and has to find the fault then: otherwise it has proved nothing.
/// (X) the mast of a sign runs through no word, a hit chance above all, and a sign stands near its place; (Y) a sign under the pointer
/// keeps its name in full ink beside its own explanation; (Z) the price of a live wire, and the sign of a way, lie on nobody's plate or
/// health bar; (a) on the section nobody lies on a hostile, and HEARD and INBOUND on nobody; (b) a long line under a banner stays
/// between the roster and the section, whole; (c) bleeding on one walk is one number and one line.
public static partial class View3D
{
    static void SignLegs(List<string> fails, List<string> detail)
    {
        int tower0 = Storeys.Tower; bool act0 = Storeys.Act2; float ui0 = Cfg.UiScale; var panels = Hud.Panels.ToList(); var away = new Vector2(-9999, -9999);
        Game Board(int seed, int mission, Objective o, int tower, string stage)
        {
            Storeys.Act2 = tower > 0; Storeys.Tower = tower; Game.BoardCurve = true; Vision.Enabled = false; Hud.Cards.Clear(); Hud.Panels.Clear();
            var g = Game.StageBoard(seed, mission, o); g.DebugStage(stage); g.BriefLines = null; g.Phase = Phase.PlayerTurn; g.Fx.Texts.Clear(); g.HoverValid = false; Hud.MousePin = away; if (tower > 0) { Observe(g); CheckFloors(g); } return g;
        }
        static bool On(Rectangle a, Rectangle b) => Raylib.GetCollisionRec(a, b) is { Width: > 1f, Height: > 1f };
        try
        {
            // (X)
            {
                var hit = new Dictionary<bool, int>(); int shots = 0, signs = 0, strayed = 0; string first = null;
                foreach (bool on in new[] { true, false })
                {
                    SignsStay = on; hit[on] = 0;
                    foreach (int seed in new[] { 3, 7, 11, 19 }) foreach (int ui in new[] { 1, 3 })
                    {
                        Cfg.UiScale = Display.UiScaleLevels[ui]; var g = Board(seed, 7, Objective.Defend, 0, "place,contested"); FrameOnSquad(g.Grid, g.Players);
                        foreach (var e in g.Enemies.Where(e => e.Alive).ToList())
                        {
                            (g.HoverX, g.HoverY, g.HoverValid) = (e.X, e.Y, true); g.Selected = g.Players.Where(u => u.Alive && !u.IsVip).OrderBy(u => Util.ChebyDist(u.X, u.Y, e.X, e.Y)).First(); g.HoverOdds = g.OddsWithReasons(g.Selected, e); g.ShowOdds = true; var ink = WordsDrawn(g);
                            foreach (var k in ink.Where(k => k.T.EndsWith("%"))) { if (on) shots++; if (Masts.Exists(m => m.x + 1f > k.R.X && m.x - 1f < k.R.X + k.R.Width && m.a < k.R.Y + k.R.Height - 2f && m.z > k.R.Y + 2f)) { hit[on]++; if (on) first ??= $"board {seed}, text {ui}, '{k.T}'"; } }
                            if (on) foreach (var b in Beacons(g).Where(b => !b.Minor)) if (ink.Exists(k => k.T == b.Label)) { var p = ToScreen(TileWorld(b.X, b.Y, 0f), g.Cam3D); foreach (var k in ink.Where(k => k.T == b.Label)) { signs++; if (p.X > 0 && p.X < Cfg.ScreenW && MathF.Abs(k.R.X + k.R.Width * 0.5f - p.X) > 170f) strayed++; } }
                        }
                    }
                }
                SignsStay = true; detail.Add($"{shots} hit chances, a mast through {hit[true]} ({hit[false]} where it may), {signs} signs, {strayed} away from their place");
                if (hit[true] > 0) fails.Add($"(X) the mast of a sign runs through {hit[true]} of {shots} hit chances, the first {first}"); if (hit[false] == 0 || shots < 20 || signs < 20) fails.Add($"(X) vacuous: {hit[false]} without the mend, {shots} shots, {signs} signs"); if (strayed > 0) fails.Add($"(X) {strayed} of {signs} signs are not over their place");
            }
            // (Z)
            {
                var lies = new Dictionary<bool, int>(); int seen = 0; string first = null;
                foreach (bool on in new[] { true, false })
                {
                    EdgeTidy = on; lies[on] = 0;
                    foreach (int seed in new[] { 7, 11, 23 }) foreach (int ui in new[] { 1, 3 })
                    {
                        Cfg.UiScale = Display.UiScaleLevels[ui]; var g = Board(seed, Run.MaxMissions, Objective.Decapitate, 5, "clean"); var gr = g.Grid; var all = AllUnits(g).Where(u => u.Alive).Take(5).ToList(); all[4] = g.Enemies.First(e => e.Alive && !e.IsBoss); var w = g.DebugWire(all[4]);
                        foreach (var o in AllUnits(g)) if (!all.Contains(o)) o.Alive = false;
                        foreach (var (x, y) in new[] { (w.x, w.y), (w.ox, w.oy) })
                        {
                            var near = (from dx in Enumerable.Range(-2, 5) from dy in Enumerable.Range(-2, 5) let t = (x: x + dx, y: y + dy) where t.x >= 0 && t.y >= 0 && t.x < gr.AW && t.y < gr.H && gr.FloorAt(t.x) == gr.FloorAt(x) && gr.IsFloor(t.x, t.y) orderby Math.Abs(dx) + Math.Abs(dy), dx, dy select t).ToList();
                            for (int turn = 0; turn < 8; turn++)
                            {
                                for (int i = 0; i < all.Count; i++) { var t = near[(i * (1 + turn % 3) + turn / 3) % near.Count()]; if (all.Take(i).Any(o => (o.X, o.Y) == t)) t = near.First(q => !all.Take(i).Any(o => (o.X, o.Y) == q)); (all[i].X, all[i].Y) = t; all[i].SyncPos(); }
                                g.Selected = all.First(u => u.Team == Team.Player); _focus = Floor = gr.FloorAt(x); FrameOnSquad(gr, g.Players); _focus = Floor = gr.FloorAt(x); LiveBox = default; WordsDrawn(g); var cam = g.Cam3D; if (LiveBox.Width == 0f) continue; if (on) seen++;
                                foreach (var u in all) if (On(LiveBox, Face(MarkerAt(gr, u, cam)))) { lies[on]++; if (on) first ??= $"board {seed}, text {ui}, {u.Name}"; }
                            }
                        }
                    }
                }
                EdgeTidy = true; detail.Add($"{seen} live wires among people, {lies[true]} on a plate ({lies[false]} without the mend)");
                if (lies[true] > 0) fails.Add($"(Z) LIVE lies on {lies[true]} plates or health bars, the first {first}"); if (seen < 40 || lies[false] == 0) fails.Add($"(Z) vacuous: {seen} signs, {lies[false]} without the mend");
            }
            // (a)
            {
                var near = new Dictionary<bool, int>(); int foes = 0, words = 0, hid = 0;
                foreach (bool on in new[] { true, false })
                {
                    PipsApart = on; near[on] = 0;
                    foreach (int seed in new[] { 7, 11, 23 })
                    {
                        Cfg.UiScale = Display.UiScaleLevels[1]; var g = Board(seed, Run.MaxMissions, Objective.Decapitate, 5, "clean,ledgerest"); var all = AllUnits(g).Where(u => u.Alive).Take(6).ToList(); foreach (var o in AllUnits(g)) if (!all.Contains(o)) o.Alive = false;
                        var s = g.MainSite.Floors.ElementAt(1); var t = s.Tiles.OrderBy(q => q.x).ThenBy(q => q.y).Skip(s.Tiles.Count / 2).Take(all.Count).ToList(); for (int i = 0; i < all.Count; i++) { (all[i].X, all[i].Y) = t[i]; all[i].SyncPos(); }
                        _focus = Floor = 1; Raylib.BeginDrawing(); try { DrawSection(g); } finally { Raylib.EndDrawing(); }
                        for (int i = 0; i < Pips.Count; i++) for (int k = i + 1; k < Pips.Count; k++) if (Pips[i].u.Team != Pips[k].u.Team) { if (on) foes++; if (Vector2.Distance(Pips[i].at, Pips[k].at) < 9f) near[on]++; }
                        if (on) foreach (var r in FloorWords) { words++; if (Pips.Exists(p => Raylib.CheckCollisionCircleRec(p.at, 4f, r))) hid++; }
                    }
                }
                PipsApart = true; detail.Add($"{foes} pairs of foes on the section, {near[true]} on each other ({near[false]} without the mend)");
                if (near[true] > 0 || hid > 0) fails.Add($"(a) on the section {near[true]} of {foes} hostiles lie on a soldier, {hid} of {words} words on somebody"); if (near[false] == 0 || foes < 10) fails.Add($"(a) vacuous: {near[false]} of {foes} without the mend");
            }
            // (b)
            {
                var wide = new Dictionary<bool, float>(); Storeys.Act2 = false; Storeys.Tower = 0; var g = Board(7, 7, Objective.Eliminate, 0, "clean"); string say = null;
                foreach (bool on in new[] { true, false }) foreach (int ui in new[] { 0, 1, 3 }) foreach (var c in Codex.Blurbs())
                {
                    Hud.BannerWraps = on; Cfg.UiScale = Display.UiScaleLevels[ui]; (g.BannerText, g.BannerSub, g.BannerEnemy, g.BannerMax, g.BannerTimer) = ("NEW CONTACT: X", c, true, 3f, 1.5f); var ink = new List<Ink>();
                    Cfg.InkProbe = (t, pos, box, size, a) => ink.Add(new Ink { T = t, R = new Rectangle(pos.X, pos.Y, box.X, box.Y) }); Raylib.BeginDrawing(); try { Hud.DebugDrawBanner(g); } finally { Cfg.InkProbe = null; Raylib.EndDrawing(); }
                    wide[on] = MathF.Max(wide.GetValueOrDefault(on), Hud.BannerBox.Width); if (on && string.Join(" ", ink.Skip(1).Select(k => k.T)) != c) say ??= c; if (on && ink.Exists(k => k.R.Y + k.R.Height > Hud.BannerBox.Y + Hud.BannerBox.Height)) say ??= "below its card: " + c;
                }
                Hud.BannerWraps = true; g.BannerTimer = 0f; Hud.Cards.Clear(); detail.Add($"a banner is at most {wide[true]:0} px wide ({wide[false]:0} without the mend)");
                if (wide[true] > Cfg.ScreenW - 400f || say != null) fails.Add($"(b) a banner is {wide[true]:0} px wide, and not whole: {say}"); if (wide[false] <= Cfg.ScreenW - 400f) fails.Add($"(b) vacuous: {wide[false]:0} px without the mend");
            }
            // (c)
            {
                foreach (bool on in new[] { true, false })
                {
                    var g = Board(7, 7, Objective.Eliminate, 0, "clean"); Game.OneDrip = on; var u = g.Players.First(p => p.Alive); u.MaxHp = u.Hp = 20; Stats.ClearLog(); g.Fx.Texts.Clear();
                    for (int i = 0; i < 4; i++) g.EnvDamage(u, 1, "BLEED", Pal.Foe); var said = g.Fx.Texts.Where(t => t.Text.EndsWith("BLEED")).Select(t => t.Text).ToList(); int lines = Stats.CombatLog.Count(l => l.Text.StartsWith("BLEEDING")); Game.OneDrip = true; Stats.ClearLog();
                    if (u.Hp != 16) fails.Add($"(c) four steps of bleeding cost {20 - u.Hp}"); bool one = said.Count == 1 && said[0] == "-4 BLEED" && lines == 1; if (one != on) fails.Add($"(c) {(on ? "with" : "without")} the mend: {string.Join(", ", said)} and {lines} lines");
                }
            }
            // (Y)
            {
                int pointed = 0, faint = 0; float ui = Cfg.UiScale = Display.UiScaleLevels[1];
                foreach (int seed in new[] { 7, 11, 23 })
                {
                    var g = Board(seed, Run.MaxMissions, Objective.Decapitate, 5, "clean,burning"); var relay = g.SabotageSites[g.LitRelay]; _focus = Floor = Atlas.Floor(relay.Item1); FrameOnSquad(g.Grid, g.Players); _focus = Floor = Atlas.Floor(relay.Item1);
                    (g.HoverX, g.HoverY, g.HoverValid) = (relay.Item1, relay.Item2, true); g.AimMode = true; var k = WordsDrawn(g).Find(i => i.T == "RELAY"); if (k.T == null) continue;
                    Hud.MousePin = new Vector2(k.R.X + k.R.Width * 0.5f, k.R.Y + k.R.Height * 0.5f); var ink = WordsDrawn(g); var name = ink.Find(i => i.T == "RELAY"); if (!ink.Exists(i => i.T.Contains("LIFT COMES")) || name.T == null) continue; pointed++; if (name.A < 0.8f) faint++;
                }
                Hud.MousePin = away; detail.Add($"{pointed} signs pointed at"); if (faint > 0 || pointed == 0) fails.Add($"(Y) of {pointed} signs under the pointer {faint} are faint beside their own explanation");
            }
        }
        finally
        {
            SignsStay = EdgeTidy = PipsApart = Hud.BannerWraps = Game.OneDrip = true; Storeys.Tower = tower0; Storeys.Act2 = act0; Cfg.UiScale = ui0; Game.BoardCurve = false; Hud.MousePin = away; Hud.Cards.Clear(); Hud.Panels.Clear(); Hud.Panels.AddRange(panels); ForgetFloors();
        }
    }
}
