using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// SIGHTLINE_WORDTEST: what the board SAYS, measured on the ink. A crowded melee (Game.DebugWords) is drawn for
/// a second at four boards and zooms, every string is caught at Cfg.Text with the box it covers, and
/// (A) no two words share a pixel; (B) every outcome (crit, damage, miss, down) is on the board, on the glass
/// and whole, from its first frames; (C) the same word on three neighbours is said once; (D) a hostile nobody
/// sees moves no word; (E) drawing rolls no gameplay dice;
/// (F) three, two and two equal outcomes on one unit all stand, whole, on the board's top row too;
/// (H) no word is printed under a card or a line of the HUD, wherever on the board the crowd stands and at every text size;
/// (I) a frag held over a packed melee says what it does to each of them, and none of it lies on a marker or a health bar;
/// (G) the card's NO SHOT names what really is in the way.
public static partial class View3D
{
    struct Ink { public string T; public Rectangle R; public float A; }

    /// Everything DrawPlayable prints, in screen pixels.
    static List<Ink> WordsDrawn(Game g)
    {
        var l = new List<Ink>();
        Cfg.InkProbe = (t, pos, box, size, a) =>
        {
            if (Cfg.TextSink != null || t.Length < 2 && !char.IsDigit(t[0]) || a < 0.12f) return;   // the ? and ! of a plate are its glyph
            if (Cfg.TextProject is { } to)                    // inside the bridge: where it lands, and its size there
            {
                var un = Cfg.TextUnmap; Cfg.TextUnmap = v => v;
                box = Cfg.Measure(t, size, 1f); Cfg.TextUnmap = un; pos = to(pos);
            }
            l.Add(new Ink { T = t, R = new Rectangle(pos.X, pos.Y, box.X, box.Y), A = a });
        };
        Raylib.BeginDrawing();
        try { DrawPlayable(g); } finally { Cfg.InkProbe = null; Raylib.EndDrawing(); }
        // a word and its shadow are one word
        for (int i = l.Count - 1; i > 0; i--)
            if (l.FindIndex(k => k.T == l[i].T && MathF.Abs(k.R.X - l[i].R.X) <= 3f && MathF.Abs(k.R.Y - l[i].R.Y) <= 3f) is var j && j < i)
            { l[j] = l[i]; l.RemoveAt(i); }
        return l;
    }

    public static string WordSelfTest()
    {
        var fails = new List<string>(); var detail = new List<string>();
        double rt = Renderer.TimePin, ht = Hud.TimePin; var mp = Hud.MousePin; bool vis = Vision.Enabled, curve = Game.BoardCurve;
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile;
        try
        {
            Hud.MousePin = new Vector2(-9999, -9999); Game.BoardCurve = false; Hud.Cards.Clear();
            Game Stage(int w, int h, float zoom, out Unit[] who)
            {
                Cfg.SetBoard(w, h, w == 18 ? Cfg.HomeTile : 0); Vision.Enabled = false; Util.Reseed(11);
                var g = new Game { NoPersist = true, ForcedObjective = Objective.Eliminate }; g.StartMission(3); g.BriefLines = null; g.Phase = Phase.PlayerTurn;
                who = g.DebugWords();
                FrameOnSquad(g.Grid, g.Players); if (zoom > 0f) Zoom = zoom; ClampPan(g.Grid);
                return g;
            }
            foreach (var (w, h, zoom, name) in new[] { (18, 11, 0f, "18x11"), (18, 11, 2.2f, "18x11 close"), (40, 24, 0f, "40x24"), (40, 24, 1f, "40x24 whole") })
            {
                var g = Stage(w, h, zoom, out var who);
                int pairs = 0, frames = 0, pack = 0, most = 0; string worst = ""; float worstPx = 0f;
                var shown = new Dictionary<string, int>();
                for (int fr = 0; fr < 66; fr++)
                {
                    if (fr == 20) g.DebugWordsMore(who);
                    Renderer.TimePin = Hud.TimePin = 12.0 + fr / 60.0;
                    g.Fx.Update(1f / 60f);
                    if (fr % 3 != 0) continue;
                    var ink = WordsDrawn(g); frames++; most = Math.Max(most, ink.Count);
                    for (int i = 0; i < ink.Count; i++) for (int j = i + 1; j < ink.Count; j++)
                    {
                        var o = Raylib.GetCollisionRec(ink[i].R, ink[j].R);
                        if (o.Width <= 1f || o.Height <= 1f) continue;
                        pairs++; if (o.Width * o.Height > worstPx) { worstPx = o.Width * o.Height; worst = $"'{ink[i].T}' on '{ink[j].T}'"; }
                    }
                    pack = Math.Max(pack, ink.Count(k => k.T.StartsWith("PACK HUNT")));
                    foreach (var k in ink)
                    {
                        if (k.R.Y < Cfg.HudTopInset || k.R.X < 0 || k.R.X + k.R.Width > Cfg.ScreenW || k.R.Y + k.R.Height > Cfg.ScreenH) continue;
                        shown[k.T] = shown.GetValueOrDefault(k.T) + 1;
                    }
                }
                detail.Add($"{name}: {pairs} overprints in {frames} frames, at most {most} strings");
                if (pairs > 0) fails.Add($"(A) {name}: {pairs} pairs of words overprint in {frames} frames, worst {worst} by {worstPx:0} px");
                foreach (var t in Game.WordsSaid.Where(x => x.outcome).Select(x => x.text).Distinct())
                    if (shown.GetValueOrDefault(t) < 10) fails.Add($"(B) {name}: '{t}' is readable in {shown.GetValueOrDefault(t)} of {frames} frames");
                // no room is a reason to say nothing, never to say it three times
                if (pack == 1 && !shown.Keys.Any(t => t.StartsWith("PACK HUNT") && t.EndsWith("x3"))) fails.Add($"(C) {name}: PACK HUNT is not counted for all three");
                if (pack > 1 || pack == 0 && zoom == 0f) fails.Add($"(C) {name}: PACK HUNT is said {pack} times to three neighbours");
            }
            // (H) the same crowd behind the roster, the soldier's card, the action bar, the log and the banner, with a card at the
            // pointer. What the HUD prints is caught on its own, so a card that forgot to say where it lies is found too.
            int hidden = 0, said = 0, chips = 0, bare = 0; string first = null; float ui0 = Cfg.UiScale;
            try
            {
                foreach (int ui in new[] { 0, 1, 3 })
                    foreach (var (px, py, what) in new[] { (70f, 200f, "roster"), (140f, 730f, "soldier's card"), (620f, 720f, "action bar"), (1130f, 600f, "log"), (640f, 100f, "banner"), (1200f, 110f, "camera chip"), (1180f, 150f, "camera chip"), (1180f, 190f, "camera chip"), (380f, 660f, "TEND button") })
                    {
                        var g = Stage(40, 24, 0f, out var who); Zoom += 0.1f; Cfg.UiScale = Display.UiScaleLevels[ui];
                        for (int i = 0; i < 12; i++) Stats.Log(1, 0, "VEGA fires at a GRUNT", "HIT 4");
                        (g.BannerText, g.BannerSub, g.BannerEnemy, g.BannerMax, g.BannerTimer) = ("ENEMY TURN", null, true, 2f, 1f);
                        for (int i = 0; i < 3; i++) { var c = MakeCamera(g.Grid, (float)Cfg.ScreenW / Cfg.ScreenH); DragPan(g.Grid, new Vector2(px, py) - ChipScreen(g.Grid, who[1], c), PixelsPerUnit(c)); }
                        var cam = MakeCamera(g.Grid, (float)Cfg.ScreenW / Cfg.ScreenH);
                        Hud.MousePin = ChipScreen(g.Grid, who[^2], cam); (g.HoverX, g.HoverY, g.HoverValid) = (who[^2].X, who[^2].Y, true);
                        var hud = new List<Ink>();
                        for (int fr = 0; fr < 4; fr++)
                        {
                            var ink = WordsDrawn(g).FindAll(k => k.A > 0.3f); hud.Clear();
                            Cfg.InkProbe = (t, pos, box, size, a) => { if (a > 0.1f && t.Trim().Length > 0) hud.Add(new Ink { T = t, R = new Rectangle(pos.X, pos.Y, box.X, box.Y) }); };
                            TopFloor = 1; Raylib.BeginDrawing(); try { g.DrawHudLayer(); } finally { Cfg.InkProbe = null; Raylib.EndDrawing(); }
                            foreach (var o in hud) if (o.T.Contains("[C] RESET") || o.T == "GROUND FLOOR") { chips++; if (!Hud.Cards.Exists(c => Raylib.GetCollisionRec(c, o.R).Height >= o.R.Height - 1f && c.Width >= o.R.Width)) bare++; }
                            if (fr == 0) continue;                         // the cards of this frame are what the next one keeps off
                            foreach (var k in ink)
                            {
                                said++; bool Under(Rectangle r) => Raylib.GetCollisionRec(k.R, r) is { Width: > 1f, Height: > 1f };
                                if (k.R.Y > Cfg.ScreenH) continue;
                                if (k.R.Y + k.R.Height <= Cfg.ScreenH - 26f && !Hud.Cards.Exists(Under) && !hud.Exists(o => Under(o.R))) continue;
                                hidden++; first ??= $"'{k.T}' at {k.R.X:0},{k.R.Y:0} by the {what}, text size {ui}, under {(hud.Exists(o => Under(o.R)) ? "'" + hud.Find(o => Under(o.R)).T + "'" : Hud.Cards.Exists(Under) ? "a card" : "the bar")}";
                            }
                        }
                    }
            }
            finally { ForgetFloors(); Cfg.UiScale = ui0; Hud.MousePin = new Vector2(-9999, -9999); Hud.Cards.Clear(); Stats.ClearLog(); }
            detail.Add($"behind the HUD: {said} words printed, {hidden} of them hidden");
            if (hidden > 0) fails.Add($"(H) {hidden} of {said} words lie under the HUD, the first {first}");
            if (chips == 0 || bare > 0) fails.Add($"(H) the camera and floor chips say where they lie in {chips - bare} of {chips} frames");      // it ends 6 px into the words' room
            if (said < 300) fails.Add($"(H) vacuous: {said} words");
            // (D) and (E): a hostile out of sight, with everything a crowd carries, in the middle of it
            {
                var g = Stage(18, 11, 0f, out var who);
                var e = who[^1]; e.X = who[0].X; e.Y = who[0].Y - 2; e.SyncPos(); e.OnOverwatch = true; e.PodId = 99;      // behind a wall, right where the words stand
                for (int x = 0; x < g.Grid.W; x++) g.Grid.SetEdgeH(x, e.Y + 1, EdgeKind.High);
                Vision.Enabled = true; Vision.Reset(g.Grid); _seen.Clear();
                List<Ink> Look(bool there) { foreach (var t in g.Fx.Texts) t.Forget(); e.Alive = there; return WordsDrawn(g); }
                var with = Look(true); var without = Look(false);
                string Say(List<Ink> l) => string.Join(";", l.Select(k => $"{k.T}@{k.R.X:0},{k.R.Y:0}"));
                if (with.Count < 5) fails.Add($"(D) stage: only {with.Count} words"); 
                e.Alive = true; if (Vision.Shows(e)) fails.Add("(D) stage: the wall hides nobody");
                if (Say(with) != Say(without)) fails.Add($"(D) a hostile nobody sees moved the words: {Say(with)} / {Say(without)}");
                Util.Reseed(77); int a = Util.RandInt(0, 1 << 28); Util.Reseed(77);
                for (int i = 0; i < 5; i++) { g.Fx.Update(1f / 60f); WordsDrawn(g); }
                if (Util.RandInt(0, 1 << 28) != a) fails.Add("(E) drawing words rolled the gameplay dice");
            }
            // (F) a kill's three strings, a braced hit's two, two equal reaction hits: at one unit, and on the row under the top bar
            foreach (int row in new[] { 5, 0 })
            {
                var g = Stage(18, 11, 0f, out var who); var num = Pal.RGBA(255, 252, 245);
                foreach (var e in g.Enemies) e.Alive = false;
                void Case(string name, params (float up, string s, float size, bool stamp, bool outcome)[] say)
                {
                    var u = who[1]; foreach (var o in who) if (o != u) o.Alive = false;
                    u.X = 4; u.Y = row; u.SyncPos(); g.Fx.Texts.Clear();
                    foreach (var (up, s, size, stamp, outcome) in say)
                        if (stamp) g.Fx.Stamp(u.Pos + new Vector2(0, -up), s, Pal.Foe, size, 2.4f); else g.Fx.PopText(u.Pos + new Vector2(0, -up), s, num, size, outcome);
                    for (int i = 0; i < 12; i++) g.Fx.Update(1f / 60f);
                    var ink = WordsDrawn(g).FindAll(k => say.Any(w => w.s == k.T));
                    if (ink.Count != say.Length) fails.Add($"(F) row {row}: {name} prints {ink.Count} of its {say.Length} strings");
                    for (int i = 0; i < ink.Count; i++)
                    {
                        if (ink[i].R.Y < Cfg.HudTopInset) fails.Add($"(F) row {row}: {name}: '{ink[i].T}' is under the top bar ({ink[i].R.Y:0})");
                        for (int j = i + 1; j < ink.Count; j++) if (Raylib.CheckCollisionRecs(ink[i].R, ink[j].R)) fails.Add($"(F) row {row}: {name}: '{ink[i].T}' on '{ink[j].T}'");
                    }
                }
                Case("a kill", (26, "7", 32f, false, true), (10, "DOWN", 22f, false, true), (34, "KIA  DOE", 30f, true, true));
                Case("a braced hit", (26, "3", 26f, false, true), (30, "STAGGERED", 20f, false, false));
                Case("two equal hits", (26, "4", 32f, false, true), (26, "4", 32f, false, true));
            }
            // (I)
            int told = 0; float ui1 = Cfg.UiScale;
            try
            {
                foreach (int ui in new[] { 0, 1, 3 }) foreach (var (w, h, zoom) in new[] { (18, 11, 0f), (18, 11, 2.2f), (40, 24, 0f), (40, 24, 3f) })
                {
                    var g = Stage(w, h, zoom, out var who); Cfg.UiScale = Display.UiScaleLevels[ui]; g.Fx.Texts.Clear();
                    foreach (var u in who) { u.Alive = true; u.Downed = false; u.Statuses.Clear(); u.Hp = Math.Max(u.Hp, 4); }
                    g.Selected = who[2]; g.Arming = Game.TargetVerbs.First(v => v.Id == "grenade"); (g.TgtX, g.TgtY, g.TgtOk) = (who[4].X, who[4].Y, true); g.TgtUnit = who[4];
                    var hit = g.Arming.Marks(g, g.Selected, g.TgtX, g.TgtY).Where(m => m.who.Alive && m.say != null).ToList();
                    var ink = WordsDrawn(g).FindAll(k => hit.Exists(m => m.say == k.T));
                    if (hit.Count < 4 || ink.Count != hit.Count) fails.Add($"(I) {w}x{h} zoom {zoom}, text {ui}: {ink.Count} of {hit.Count} are told");
                    foreach (var k in ink) foreach (var (u, b) in _bodies)
                    { told++; if (Raylib.GetCollisionRec(k.R, b) is { Width: > 1f, Height: > 1f }) fails.Add($"(I) {w}x{h} zoom {zoom}, text {ui}: '{k.T}' lies on {u.Name}"); }
                }
            }
            finally { Cfg.UiScale = ui1; }
            detail.Add($"a frag over a melee: {told} pairs of word and marker");
            // (G)
            {
                Cfg.SetBoard(18, 11, Cfg.HomeTile); var gr = new Grid();
                for (int x = 0; x < gr.W; x++) for (int y = 0; y < gr.H; y++) gr.Tiles[x, y] = TileType.Floor;
                void Why(string stage, int x0, int x1, string want)
                { var got = gr.WhyNoSight(x0, 5, x1, 5); if ((got ?? "") != want) fails.Add($"(G) {stage}: the card says '{got}', want '{want}'"); }
                Why("open ground", 2, 9, "");
                gr.SetEdgeV(6, 5, EdgeKind.High); Why("a wall", 2, 9, "a wall is in the way");
                gr.Smoke[4, 5] = 2; Why("a wall and smoke", 2, 9, "a wall and smoke are in the way");
                gr.ClearEdges(); Why("smoke", 2, 9, "smoke is in the way"); gr.ClearSmoke();
                gr.Tiles[5, 5] = TileType.HighCover; Why("a block", 2, 9, "high cover is in the way"); gr.Tiles[5, 5] = TileType.Floor;
                for (int x = 0; x < 6; x++) for (int y = 0; y < gr.H; y++) gr.Height[x, y] = 2;
                gr.Levels = true;
                Why("at the edge of a roof", 5, 9, "");
                gr.Height[7, 5] = 4; Why("a rise beyond the edge", 5, 9, "higher ground is in the way"); gr.Height[7, 5] = 0;
                Why("back from the edge", 2, 9, "step up to the edge to see down"); Why("under a roof's edge", 9, 2, "it stands back from the edge");
                gr.SetEdgeV(8, 5, EdgeKind.High); Why("a wall below the edge", 5, 9, "a wall is in the way");
                if (!gr.AnyEdges) fails.Add("(G) asking why took the walls away");
            }
        }
        catch (Exception ex) { fails.Add("threw " + ex); }
        finally
        {
            Renderer.TimePin = rt; Hud.TimePin = ht; Hud.MousePin = mp; Vision.Enabled = vis; Vision.Stamp = 0; Game.BoardCurve = curve;
            Cfg.SetBoard(w0, h0, t0); _live = null; ResetCamera(); Util.Reseed(0);
        }
        return (fails.Count == 0 ? "WORDTEST: PASS" : "WORDTEST: FAIL\n  " + string.Join("\n  ", fails) + "\n ") + " [" + string.Join("; ", detail) + "]";
    }
}
