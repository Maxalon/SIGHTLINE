using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// The settings that are not the default.
public sealed partial class Game
{
    /// SIGHTLINE_ACCESSTEST: (A) the colours that must be told apart, as an eye without red, green or blue cones sees them (Machado 2009, full
    /// strength; distance in OKLab x100), in both palettes, and the hostile's words and BLD readable on a panel; (B) under fire the ground has
    /// stripes with COLORBLIND on, and none without; (C) a shield never lies on a health bar or a plate, and one that does not hold is split; (D) at every text
    /// size the title's line keeps off the difficulty card, and the longest briefing stands between the roster and the floors; (E) the window: drawn at
    /// its own size, no size on the ladder larger than the monitor, and an edge is an edge of the window.
    public static string AccessSelfTest()
    {
        var fails = new List<string>(); string tally = "";
        void Must(bool ok, string what) { if (!ok) fails.Add(what); }
        bool cb0 = Pal.Colorblind, vis0 = Vision.Enabled, curve0 = BoardCurve, act0 = Storeys.Act2; int tower0 = Storeys.Tower; float ui0 = Cfg.UiScale;
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool? save0 = SaveGame.ExistsPin; var pin0 = Hud.MousePin;
        try
        {
            // (A)
            float worst = 999f; string who = "-";
            foreach (bool cb in new[] { false, true })
            {
                Pal.SetColorblind(cb); string mode = cb ? "COLORBLIND" : "default";
                void Apart(string n, Color a, Color b, float least)
                {
                    for (int eye = 1; eye <= 3; eye++) { float d = Vector3.Distance(Lab(Seen(a, eye)), Lab(Seen(b, eye))) * 100f; if (d - least < worst) { worst = d - least; who = $"{n} {d:0.0}"; } Must(d >= least, $"A: {mode}: {n} are {d:0.0} apart to {Eyes[eye]} eyes, least {least:0}"); }
                }
                Apart("squad and hostile", Pal.Friend, Pal.Foe, 18f);
                Apart("squad and selection", Pal.Friend, Pal.Accent, 18f);
                Apart("hostile and selection", Pal.Foe, Pal.Accent, cb ? 14f : 9f);
                if (!cb) continue;
                Apart("hostile and boss", Pal.Foe, Pal.Elite, 14f);
                Apart("hostile and health", Pal.Foe, Pal.Good, 12f);
                Apart("squad and health", Pal.Friend, Pal.Life, 18f);
                Apart("hostile's and own health", Pal.Foe, Pal.Life, 18f);
                Apart("health full and low", Pal.Life, Pal.Suspect, 12f);
                Apart("hostile and quiet text", Pal.Foe, Pal.TxtDim, 12f);
                foreach (var (n, c) in new[] { ("a hostile's name", Pal.Foe), ("BLD", Renderer.StatusInk(StatusKind.Bleed)) })
                    for (int eye = 1; eye <= 3; eye++) { float r = Ratio(Seen(c, eye), Seen(Pal.RGBA(9, 13, 18), eye)); Must(r >= 4.5f, $"A: {n} on a panel is {r:0.0}:1 to {Eyes[eye]} eyes"); }
            }
            tally += $"tightest pair {who}; ";
            int bright0 = Display.BrightIdx;
            for (Display.BrightIdx = 0; Display.BrightIdx <= 2; Display.BrightIdx++)      // what a button that cannot be used loses to the dark it gets back in strength
            {
                float b = Display.Brightness; var p = Pal.Panel; float a = Hud.Faint(0.5f);
                byte On(byte t, byte g) => (byte)((g + (t - g) * a) * b); byte Under(byte g) => (byte)(g * b);
                float r = Ratio(Seen(Pal.RGBA(On(Pal.TxtDim.R, p.R), On(Pal.TxtDim.G, p.G), On(Pal.TxtDim.B, p.B)), 1), Seen(Pal.RGBA(Under(p.R), Under(p.G), Under(p.B)), 1));
                Must(r >= 1.9f, $"A: at {Display.BrightLabel} a disabled button's word stands {r:0.00}:1 on its panel");
            }
            Display.BrightIdx = bright0;

            // (B) (C)
            Vision.Enabled = false; Cfg.UiScale = 1f; Hud.MousePin = new Vector2(-4000, -4000); int shields = 0, moved = 0, split = 0;
            for (int seed = 0; seed < 6; seed++)
            {
                var g = StageBoard(seed * 11 + 3, 3, Objective.Eliminate); g.DebugStage("packed,clean"); for (int f = 0; f < 3; f++) g.Update(1f / 60f);
                foreach (bool cb in new[] { false, true })
                {
                    Pal.SetColorblind(cb); int was = Renderer.Hatched; Frame(g); int n = Renderer.Hatched - was;
                    Must(cb ? n > 0 : n == 0, $"B: seed {seed}: {n} striped tiles with COLORBLIND {(cb ? "on" : "off")}");
                }
                // as they stand, then everybody else drawn up close round the one in hand, at three zooms
                foreach (var (u, zoom) in g.Players.Where(p => p.Alive).ToList().SelectMany(p => new[] { (p, 0f), (p, 1f), (p, 1.7f), (p, 2.6f) }))
                {
                    if (zoom > 0f)
                    {
                        var by = new List<(int x, int y)>(); for (int x = 1; x < g.Grid.W - 1; x++) for (int y = 1; y < g.Grid.H - 1; y++) if (g.Grid.IsFloor(x, y) && (g.Grid.IsCover(x - 1, y) || g.Grid.IsCover(x, y - 1))) by.Add((x, y));
                        (u.X, u.Y) = by[(seed * 31 + u.X * 7 + u.Y) % by.Count]; u.Pos = Util.TileCenter(u.X, u.Y);
                        View3D.Zoom = zoom; View3D.Pan = new(u.X + 0.5f - g.Grid.W * 0.5f, u.Y + 0.5f - g.Grid.H * 0.5f); View3D.ClampPan(g.Grid); var free = new List<(int x, int y)>();
                        for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) if (g.Grid.IsFloor(x, y) && (x, y) != (u.X, u.Y)) free.Add((x, y));
                        free = free.OrderBy(t => Util.TileDist(t.x, t.y, u.X, u.Y)).ToList(); int k = 0;
                        foreach (var o in g.Enemies.Concat(g.Players)) if (o.Alive && !o.Downed && o != u) { (o.X, o.Y) = free[k++]; o.Pos = Util.TileCenter(o.X, o.Y); }
                    }
                    g.Selected = u; View3D.ShieldsAt = new(); Frame(g);
                    var bars = g.Players.Concat(g.Enemies).Where(o => o.Alive && !o.Downed).Select(o => View3D.MarkerAt(g.Grid, o, g.Cam3D).Hp).ToList();
                    static bool On(Rectangle b, Vector2 c, float r) => c.X + r > b.X && c.X - r < b.X + b.Width && c.Y + r * 1.35f > b.Y && c.Y - r * 1.35f < b.Y + b.Height;
                    foreach (var (raw, at, r, cut) in View3D.ShieldsAt)
                    {
                        shields++; if (cut) split++; if (bars.Any(b => On(b, raw, r))) moved++;
                        if (bars.FirstOrDefault(b => On(b, at, r)) is { Width: > 0 }) fails.Add($"C: seed {seed}: a shield lies on a health bar at {at.X:0},{at.Y:0}, {u.Name} selected");
                        if (g.Players.Concat(g.Enemies).Any(o => o.Alive && !o.Downed && View3D.MarkerAt(g.Grid, o, g.Cam3D) is var m && Vector2.Distance(m.Plate, at) < m.R * 0.7f)) fails.Add($"C: seed {seed}: a shield hides who somebody is at {at.X:0},{at.Y:0}, {u.Name} selected");
                    }
                }
            }
            View3D.ShieldsAt = null; Must(moved > 0 && split > 0, $"C: vacuous: {moved} shields moved, {split} split"); tally += $"{shields} shields, {moved} were on a bar, {split} split; ";

            // (D)
            int longest = 0;
            foreach (float ui in Display.UiScaleLevels)
            {
                Cfg.UiScale = ui; SaveGame.ExistsPin = true; Hud.AnimPin = 1f;
                List<(string t, Rectangle r)> Ink(Game g)
                {
                    var l = new List<(string, Rectangle)>(); Cfg.InkProbe = (t, pos, box, size, a) => { if (!string.IsNullOrEmpty(t)) l.Add((t, new Rectangle(pos.X, pos.Y, box.X, box.Y))); };
                    Raylib.BeginDrawing(); try { g.DrawHudLayer(); } finally { Cfg.InkProbe = null; Raylib.EndDrawing(); }
                    return l;
                }
                var line = Ink(new Game { NoPersist = true }).FirstOrDefault(i => i.t.StartsWith("One squad.")); float right = line.r.X + line.r.Width;
                Must(line.t != null && right + 24 < Hud.HeatCard.X, $"D: x{ui}: the title's line ends at {right:0}, the difficulty card begins at {Hud.HeatCard.X:0}");
                Storeys.Act2 = true; Storeys.Tower = 5; BoardCurve = true;
                var top = StageBoard(42, Run.MaxMissions, Objective.Decapitate); Storeys.Tower = tower0; Storeys.Act2 = act0; Must(top.BriefLines != null && top.RoofFight, "D: no roof finale to brief");
                Ink(top); var card = Hud.TipCard; int rows = (int)(card.Height - 50) / 20; longest = Math.Max(longest, rows);
                Must(rows <= 9 && card.X > 150 && card.X + card.Width < 1076 && card.Y > 60, $"D: x{ui}: the finale's briefing has {rows} rows, x {card.X:0}..{card.X + card.Width:0}, from y {card.Y:0}");
            }
            tally += $"longest briefing {longest} rows; ";

            // (E)
            foreach (var (s, want) in new[] { (0.8f, 1f), (1f, 1f), (1.35f, 1.35f), (1.8f, 1.8f), (9f, 3f) }) Must(Display.ResFor(s) == want, $"E: a window x{s} is drawn at x{Display.ResFor(s)}");
            Must(Display.TooSlow(2f, 40) && !Display.TooSlow(2f, 60) && Display.LowerRes(3f) < 2.1f && Display.LowerRes(1.2f) == 1f, "E: a slow card keeps every pixel, or a 30 Hz screen loses some");
            foreach (var (mw, mh) in new[] { (1024, 640), (1366, 768), (1600, 1000), (1920, 1080), (2560, 1080), (2560, 1440), (3840, 2160) })
                for (int i = 0, idx = 0; i < 12; i++)
                {
                    (idx, int w, int h) = Display.NextSize(idx, mw, mh); if (w == 0) (w, h) = Display.Sizes[idx];
                    Must(w <= mw && h <= mh, $"E: {w}x{h} is offered on a monitor of {mw}x{mh}");
                }
            Must(Display.EdgeOf(new(1919, 1079), 1920, 1080) == Vector2.One && Display.EdgeOf(new(1279, 799), 1920, 1080) == Vector2.Zero && Display.EdgeOf(Vector2.Zero, 1920, 1080) == -Vector2.One, "E: the edges of a 1920x1080 window");
        }
        catch (Exception e) { fails.Add(e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault()); }
        finally
        {
            Pal.SetColorblind(cb0); Vision.Enabled = vis0; Vision.Tile = null; BoardCurve = curve0; Storeys.Act2 = act0; Storeys.Tower = tower0; Cfg.UiScale = ui0; Cfg.SetBoard(w0, h0, t0);
            View3D.ResetCamera(); SaveGame.ExistsPin = save0; Hud.MousePin = pin0; Hud.AnimPin = -1f; View3D.ShieldsAt = null; Cfg.InkProbe = null; Util.Reseed(0);
        }
        return fails.Count == 0 ? $"ACCESSTEST: PASS ({tally}7 monitors)" : $"ACCESSTEST: FAIL ({fails.Count}) " + string.Join(" | ", fails.Distinct().Take(10));

        static void Frame(Game g) { Raylib.BeginDrawing(); Raylib.ClearBackground(Pal.Bg); g.DrawBoardLayer(); Raylib.EndDrawing(); }
    }

    static readonly string[] Eyes = { "all", "red-blind", "green-blind", "blue-blind" };

    /// Linear light as an eye without one kind of cone has it: 1 red, 2 green, 3 blue.
    static Vector3 Seen(Color c, int eye)
    {
        static float Lin(byte b) { float v = b / 255f; return v <= 0.04045f ? v / 12.92f : MathF.Pow((v + 0.055f) / 1.055f, 2.4f); }
        var p = new Vector3(Lin(c.R), Lin(c.G), Lin(c.B));
        var (r, g, b) = eye switch
        {
            1 => (new Vector3(0.152286f, 1.052583f, -0.204868f), new Vector3(0.114503f, 0.786281f, 0.099216f), new Vector3(-0.003882f, -0.048116f, 1.051998f)),
            2 => (new Vector3(0.367322f, 0.860646f, -0.227968f), new Vector3(0.280085f, 0.672501f, 0.047413f), new Vector3(-0.011820f, 0.042940f, 0.968881f)),
            _ => (new Vector3(1.255528f, -0.076749f, -0.178779f), new Vector3(-0.078411f, 0.930809f, 0.147602f), new Vector3(0.004733f, 0.691367f, 0.303900f)),
        };
        return Vector3.Clamp(new Vector3(Vector3.Dot(r, p), Vector3.Dot(g, p), Vector3.Dot(b, p)), Vector3.Zero, Vector3.One);
    }

    static Vector3 Lab(Vector3 c)
    {
        float l = MathF.Cbrt(0.4122215f * c.X + 0.5363325f * c.Y + 0.0514460f * c.Z), m = MathF.Cbrt(0.2119035f * c.X + 0.6806995f * c.Y + 0.1073970f * c.Z), s = MathF.Cbrt(0.0883025f * c.X + 0.2817188f * c.Y + 0.6299787f * c.Z);
        return new(0.2104543f * l + 0.7936178f * m - 0.0040720f * s, 1.9779985f * l - 2.4285922f * m + 0.4505937f * s, 0.0259040f * l + 0.7827718f * m - 0.8086758f * s);
    }

    static float Ratio(Vector3 a, Vector3 b)
    {
        float A = Vector3.Dot(a, new(0.2126f, 0.7152f, 0.0722f)) + 0.05f, B = Vector3.Dot(b, new(0.2126f, 0.7152f, 0.0722f)) + 0.05f;
        return MathF.Max(A, B) / MathF.Min(A, B);
    }
}
