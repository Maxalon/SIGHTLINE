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
/// (G) the card's NO SHOT names what really is in the way;
/// (K) the log gives way to whoever stands under it, keeps its newest lines, and goes home afterwards;
/// (L) an arrow to somebody out of the picture, and its words, keep off whoever stands or lies there;
/// (M) a soldier who stands on a way up does not hide where it leads;
/// (N) nothing a unit wears is written when the unit is out of the picture;
/// (O) the mast of a sign passes behind markers; (P) while a shot is weighed the target wears nothing the card says, and the card says all of it;
/// (Q) in a tower no card about a hostile lies on the section of the floors, and an objective on another floor has a short sign; (R) LAST SEEN is written in full ink;
/// (S) an arrow keeps off the panels, and two signs about two places do not touch;
/// (T) a shove over the roof's edge: the boss wears what it ends in, and nothing else is written on or near it; a burning relay says what to do, and what it costs under the pointer;
/// (U) one on another floor wears no state unless pointed at, and nothing of them is drawn under a panel; (V) a fresh mark of memory under a panel has an arrow, the log goes round it;
/// (W) the word of somebody who is down lies on nobody who stands, and a soldier's card not on the line under the top bar;
/// (X) to (Z), (a) to (c): signs, ways, the section, banners and bleeding, in src/View3D.SignsSelfTest.cs;
/// (J) no word reads as another unit's: on random packed boards each lies clearly nearer to its owner than to anybody else, or a thread leads back.
public static partial class View3D
{
    internal struct Ink { public string T; public Rectangle R; public float A; }

    /// Everything DrawPlayable prints, in screen pixels.
    internal static List<Ink> WordsDrawn(Game g)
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
            // (S) a scout flight on a big board seen whole: every mark has its word, and in a later turn its age
            foreach (int turn in new[] { 1, 4 })
            {
                var g = Stage(40, 24, 1f, out _); foreach (var e in g.Enemies) e.Alive = false;
                Vision.Enabled = true; Vision.Reset(g.Grid); int stamp0 = Vision.Stamp; Vision.Stamp = g.Turn - (turn - 1); int n = 0;
                foreach (var (x, y) in new[] { (30, 6), (31, 6), (30, 7), (32, 7), (34, 18), (35, 18), (35, 19) })
                { var e = new Unit { Name = "S", Cls = n % 2 == 0 ? "BRUISER" : "SPOTTER", Team = Team.Enemy, X = x, Y = y, Hp = 5, MaxHp = 5, PodId = 50 + n / 4 }; e.SyncPos(); g.Enemies.Add(e); n++; }
                Scout = true; TrackSightings(g.Enemies); Vision.Stamp = g.Turn; var want = ScoutLabels(); var got = WordsDrawn(g).FindAll(k => want.Contains(k.T)); Vision.Stamp = stamp0;
                if (want.Count != n || got.Count != n || turn > 1 != want.All(l => l.EndsWith($" -{turn - 1}T"))) fails.Add($"(S) turn {turn}: {got.Count} words for {n} scout marks: {string.Join(", ", want)}");
                Vision.Enabled = false; _seen.Clear();
            }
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
            // (J) measured on the markers themselves, whatever the placing thinks of them
            {
                int words = 0, wrong = 0, led = 0, crossed = 0, boards = 0; string first1 = null; var rnd = new Random(44);
                try
                {
                    foreach (int ui in new[] { 0, 1, 3 }) foreach (var (w, h, zoom) in new[] { (18, 11, 0f), (18, 11, 2.2f), (40, 24, 0f), (40, 24, 3f) })
                    {
                        var g = Stage(w, h, zoom, out var who); Cfg.UiScale = Display.UiScaleLevels[ui]; g.Fx.Texts.Clear();
                        while (g.Enemies.Count < 8) g.Enemies.Add(g.Enemies[0].Ghost());
                        var all = g.Players.Where(p => !p.IsVip).Concat(g.Enemies.Take(8)).ToList(); int cx = w / 2, cy = h / 2;
                        foreach (var e in g.Enemies.Skip(8)) e.Alive = false;
                        for (int n = 0; n < 40; n++)
                        {
                            boards++; g.Fx.Texts.Clear(); int side = 4 + n % 3;
                            var free = Enumerable.Range(0, side * side).OrderBy(_ => rnd.Next()).ToList();
                            for (int i = 0; i < all.Count; i++)
                            {
                                var u = all[i]; bool foe = u.Team == Team.Enemy; u.Alive = true; u.Downed = false; u.Hp = 5; u.MaxHp = 9; u.Statuses.Clear();
                                u.X = cx - side / 2 + free[i] % side; u.Y = cy - side / 2 + free[i] / side; u.SyncPos();
                                bool Some(double p) => rnd.NextDouble() < p;
                                u.Alert = AlertLevel.Alert; u.OnOverwatch = Some(0.3); u.Hunkered = Some(0.3); u.DugIn = false; u.Shadowed = foe ? 0 : Some(0.2) ? 2 : 0; u.Fury = foe ? 0 : Some(0.2) ? 2 : 0;
                                u.Marked = foe && Some(0.3); u.Routed = foe && Some(0.3) ? 1 : 0; u.Suppress = foe && Some(0.2) ? 1 : 0; u.Scanned = foe && Some(0.2) ? 2 : 0; u.Pinned = foe && Some(0.1) ? 1 : 0;
                                if (Some(0.25)) u.AddStatus(StatusKind.Burning, 2); if (Some(0.15)) u.AddStatus(StatusKind.Bleed, 2);
                                if (Some(0.15)) g.Fx.PopText(u.Pos + new Vector2(0, -26), "HIT 4", Pal.Txt, 26f, true); if (Some(0.15)) g.Fx.PopText(u.Pos + new Vector2(0, -44), "PINNED", Pal.Good, 16f);
                            }
                            g.Selected = all[0]; var at = all[rnd.Next(all.Count)]; (g.HoverX, g.HoverY, g.HoverValid) = (at.X, at.Y, n % 2 == 0);
                            for (int i = 0; i < 6; i++) g.Fx.Update(1f / 60f);
                            WordsDrawn(g);
                            var cam = MakeCamera(g.Grid, (float)Cfg.ScreenW / Cfg.ScreenH);
                            float Off(Rectangle r, Unit u, bool plate = false)
                            {
                                var b = MarkerAt(g.Grid, u, cam); float best = 1e9f, p = b.R * (u.Team == Team.Enemy ? 0.72f : 0.9f);      // a diamond's corners are empty
                                foreach (var o in new[] { new Rectangle(b.Plate.X - p, b.Plate.Y - p, 2f * p, 2f * p), b.Hp, new Rectangle(b.Ground.X - b.Px * 0.36f, b.Ground.Y - b.Px * 0.2f, b.Px * 0.72f, b.Px * 0.4f) })
                                { if (plate && o.Y > b.Hp.Y + 1f) continue; float dx = MathF.Max(0, MathF.Max(o.X - r.X - r.Width, r.X - o.X - o.Width)), dy = MathF.Max(0, MathF.Max(o.Y - r.Y - r.Height, r.Y - o.Y - o.Height)); best = MathF.Min(best, MathF.Sqrt(dx * dx + dy * dy)); }
                                return best;
                            }
                            foreach (var (u, r, word, thread) in Placed)
                            {
                                words++; if (thread) { led++; if (ThreadCrosses(u, r)) crossed++; continue; }
                                float own = Off(r, u, word != "Status");      // what it suffers stands under its foot, the rest at its plate
                                var near = all.Where(o => o != u).OrderBy(o => Off(r, o)).First();
                                if (Off(r, near) > own + 2f) continue;
                                wrong++; first1 ??= $"{w}x{h} zoom {zoom}, text {ui}, board {n}: '{word}' of {u.Name} is {own:0} px from it and {Off(r, near):0} from {near.Name}";
                            }
                        }
                    }
                }
                finally { Cfg.UiScale = ui1; }
                detail.Add($"whose word: {words} on {boards} packed boards, {wrong} beside somebody else, {led} on a thread, {crossed} of those across another marker");
                if (wrong > 0) fails.Add($"(J) {wrong} of {words} words lie as near to somebody else as to their own unit, the first {first1}");
                if (crossed * 20 > led) fails.Add($"(J) {crossed} of {led} threads run across somebody else's marker");
                if (words < 4000) fails.Add($"(J) vacuous: {words} words");
            }
            // (W) the word of somebody who lies there keeps off those who stand round them; and no card about a soldier is laid over the line under the top bar
            {
                int chips2 = 0, over = 0; string first2 = null; var rnd = new Random(85);
                try
                {
                    foreach (int ui in new[] { 1, 3 }) foreach (var (w, h, zoom) in new[] { (18, 11, 0f), (40, 24, 1.7f) })
                    {
                        var g = Stage(w, h, zoom, out _); Cfg.UiScale = Display.UiScaleLevels[ui]; g.Fx.Texts.Clear(); while (g.Enemies.Count < 6) g.Enemies.Add(g.Enemies[0].Ghost());
                        var all = g.Players.Where(p => !p.IsVip).Concat(g.Enemies.Take(6)).ToList(); foreach (var e in g.Enemies.Skip(6)) e.Alive = false; g.Selected = all[2]; g.HoverValid = false;
                        for (int n = 0; n < 60; n++)
                        {
                            var free = Enumerable.Range(0, 16).OrderBy(_ => rnd.Next()).ToList(); g.Fx.Texts.Clear();
                            for (int i = 0; i < all.Count; i++) { var u = all[i]; u.Alive = true; u.Downed = i < 2; u.DownedTurns = 2; u.Hp = 5; u.MaxHp = 9; u.Statuses.Clear(); u.Alert = AlertLevel.Alert; u.X = w / 2 - 2 + free[i] % 4; u.Y = h / 2 - 2 + free[i] / 4; u.SyncPos(); }
                            WordsDrawn(g); var cam = MakeCamera(g.Grid, (float)Cfg.ScreenW / Cfg.ScreenH);
                            foreach (var (u, r, word, _) in Placed) if (u.Downed)
                            {
                                chips2++; var on = all.Find(o => !o.Downed && MarkerAt(g.Grid, o, cam) is var b && (Raylib.CheckCollisionRecs(r, b.Hp) || Raylib.CheckCollisionRecs(r, new Rectangle(b.Plate.X - b.R * 0.6f, b.Plate.Y - b.R * 0.6f, b.R * 1.2f, b.R * 1.2f))));
                                if (on != null) { over++; first2 ??= $"{w}x{h}, text {ui}, board {n}: '{word}' of {u.Name} on {on.Name}"; }
                            }
                        }
                        foreach (var p in all) p.Downed = false;
                        g.EndTurnArmed = true; g.Players[0].OnOverwatch = true; int cards = 0;
                        foreach (int who in new[] { 0, 1 }) for (int f = 0; f < 2; f++)
                        {
                            Hud.MousePin = Hud.RosterChips.Count > who && f > 0 ? Hud.RosterChips[who].rect.Position + new Vector2(6, 6) : new Vector2(-9999, -9999); Hud.Cards.Clear(); Hud.Panels.Clear();
                            Raylib.BeginDrawing(); g.DrawHudLayer(); Raylib.EndDrawing(); if (f == 0) continue;
                            int line = Hud.Cards.FindIndex(c => c.Equals(Hud.MarchNoteBox)); if (line < 0 || Hud.HoverBox.Width <= 0f) continue; cards++;
                            if (Raylib.CheckCollisionRecs(Hud.HoverBox, Hud.MarchNoteBox)) fails.Add($"(W) {w}x{h}, text {ui}: a soldier's card at {Hud.HoverBox.X:0},{Hud.HoverBox.Y:0} lies on the line '{g.MarchNote}'");
                        }
                        if (cards == 0) fails.Add($"(W) stage: no card beside the line, note '{g.MarchNote}'"); g.EndTurnArmed = false; Hud.MousePin = new Vector2(-9999, -9999);
                    }
                }
                finally { Cfg.UiScale = ui1; Hud.Cards.Clear(); Hud.Panels.Clear(); }
                detail.Add($"{chips2} words about somebody who is down, {over} on somebody else"); if (chips2 < 200 || over > 0) fails.Add($"(W) {over} of {chips2} words about somebody who is down lie on somebody else, the first {first2}");
            }
            // (K)
            {
                int spots = 0, gone = 0, held = 0; float ui2 = Cfg.UiScale;
                try
                {
                    foreach (int ui in new[] { 0, 1, 3 }) foreach (float zoom in new[] { 0f, 3f }) foreach (var at in new Vector2[] { new(1000, 560), new(1120, 580), new(1240, 610), new(1060, 640), new(1180, 660), new(960, 600) })
                    {
                        var g = Stage(40, 24, zoom, out var who); Cfg.UiScale = Display.UiScaleLevels[ui]; g.Fx.Texts.Clear(); for (int i = 0; i < 12; i++) Stats.Log(1, 0, "VEGA fires at LINE " + (char)('A' + i), "HIT");
                        foreach (var u in g.Players.Concat(g.Enemies)) if (u != who[4 + 1]) u.Alive = false;
                        var foe = who[5]; foe.Alert = AlertLevel.Alert; g.Selected = null; double clock = 50; var lines = new List<string>();
                        void Frames(int n)
                        {
                            for (int i = 0; i < n; i++)
                            {
                                Renderer.TimePin = Hud.TimePin = clock += 1 / 30.0; Hud.Cards.Clear(); Hud.Panels.Clear(); lines.Clear();
                                Cfg.InkProbe = (t, pos, box, size, a) => { if (t.StartsWith("VEGA fires")) lines.Add(t); };
                                Raylib.BeginDrawing(); try { g.DrawHudLayer(); } finally { Cfg.InkProbe = null; Raylib.EndDrawing(); }
                            }
                        }
                        void Slide(Vector2 to) { for (int i = 0; i < 3; i++) { var c = MakeCamera(g.Grid, (float)Cfg.ScreenW / Cfg.ScreenH); DragPan(g.Grid, to - MarkerAt(g.Grid, foe, c).Plate, PixelsPerUnit(c)); } }
                        Slide(new(600, 400)); Frames(40); var home = Hud.LogBox;
                        Slide(at); Frames(60); var b = MarkerAt(g.Grid, foe, MakeCamera(g.Grid, (float)Cfg.ScreenW / Cfg.ScreenH)); if (!Raylib.CheckCollisionRecs(home, Face(b))) continue;
                        spots++; if (Raylib.CheckCollisionRecs(Hud.LogBox, Face(b))) fails.Add($"(K) {at}, zoom {zoom}, text {ui}: the log lies on a hostile");
                        if (lines.Count == 0) gone++; else if (!lines[^1].EndsWith("LINE L")) fails.Add($"(K) {at}, zoom {zoom}, text {ui}: the newest line is not there");
                        var rest = Hud.LogBox; Frames(30); if (!Hud.LogBox.Equals(rest)) fails.Add($"(K) {at}, zoom {zoom}, text {ui}: the log does not rest");
                        Slide(new(600, 400)); Frames(90); if (!Hud.LogBox.Equals(home)) fails.Add($"(K) {at}, zoom {zoom}, text {ui}: the log does not go home");
                    }
                }
                finally { Cfg.UiScale = ui2; Hud.Cards.Clear(); Hud.Panels.Clear(); Hud.ForgetLog(); Stats.ClearLog(); }
                // the ground of a DEFEND under it: it gives way as far as it can, and is never put away for it
                try
                {
                    foreach (var at in new Vector2[] { new(1180, 600), new(1160, 640), new(1120, 610) })
                    {
                        var g = Stage(40, 24, 0f, out var who); Cfg.UiScale = 1f; g.Fx.Texts.Clear(); Hud.ForgetLog(); for (int i = 0; i < 12; i++) Stats.Log(1, 0, "VEGA fires at LINE " + (char)('A' + i), "HIT");
                        foreach (var u in g.Players.Concat(g.Enemies)) if (u != who[4]) u.Alive = false; g.Selected = null; double clock = 50;
                        void Frames(int n) { for (int i = 0; i < n; i++) { Renderer.TimePin = Hud.TimePin = clock += 1 / 30.0; Hud.Cards.Clear(); Hud.Panels.Clear(); Raylib.BeginDrawing(); try { g.DrawHudLayer(); } finally { Raylib.EndDrawing(); } } }
                        var c = MakeCamera(g.Grid, (float)Cfg.ScreenW / Cfg.ScreenH); DragPan(g.Grid, at - ToScreen(TileWorld(20, 12, 0f), c), PixelsPerUnit(c)); for (int x = 18; x < 23; x++) for (int y = 11; y < 14; y++) g.HoldZone.Add((x, y));
                        int Over() => g.HoldZone.Count(t => Raylib.CheckCollisionRecs(TileBox(g, t.x, t.y), Hud.LogBox)); var zone = g.HoldZone.ToList(); g.HoldZone.Clear(); Frames(60); foreach (var t in zone) g.HoldZone.Add(t); int was = Over(); if (was < 4) continue;
                        Hud.ForgetLog(); Frames(60); held++; if (Over() * 2 > was) fails.Add($"(K) {at}: the log lies on {Over()} tiles of the ground to be held, {was} before"); if (Hud.LogBox.Height < 20) fails.Add($"(K) {at}: the log is put away for the ground");
                    }
                }
                finally { Cfg.UiScale = ui2; Hud.Cards.Clear(); Hud.Panels.Clear(); Hud.ForgetLog(); Stats.ClearLog(); }
                if (held == 0) fails.Add("(K) vacuous: the log never lies on the ground to be held");
                // the INTEL under it: a pointer on the log is not on the tile, so the log gives way
                int hid = 0, clear = 0;
                try
                {
                    foreach (int ui in new[] { 0, 3 }) foreach (var at in new Vector2[] { new(1180, 600), new(1160, 640), new(1120, 610), new(1060, 620) })
                    {
                        var g = Stage(40, 24, 0f, out var who); Cfg.UiScale = Display.UiScaleLevels[ui]; g.Fx.Texts.Clear(); for (int i = 0; i < 12; i++) Stats.Log(1, 0, "VEGA fires at LINE " + (char)('A' + i), "HIT");
                        foreach (var u in g.Players.Concat(g.Enemies)) if (u != who[4]) u.Alive = false; g.Selected = null; double clock = 50;
                        void Frames(int n) { for (int i = 0; i < n; i++) { Renderer.TimePin = Hud.TimePin = clock += 1 / 30.0; Hud.Cards.Clear(); Hud.Panels.Clear(); Raylib.BeginDrawing(); try { g.DrawHudLayer(); } finally { Raylib.EndDrawing(); } } }
                        var c = MakeCamera(g.Grid, (float)Cfg.ScreenW / Cfg.ScreenH); DragPan(g.Grid, at - ToScreen(TileWorld(20, 12, 0f), c), PixelsPerUnit(c)); (g.CachePresent, g.CacheX, g.CacheY, g.CacheTurnsLeft) = (true, 20, 12, 5);
                        bool Over() => Raylib.CheckCollisionRecs(TileBox(g, 20, 12), Hud.LogBox); Hud.LogOffPlaces = false; Hud.ForgetLog(); Frames(60); if (!Over()) continue;
                        hid++; Hud.LogOffPlaces = true; Hud.ForgetLog(); Frames(60); if (!Over()) clear++; else fails.Add($"(K) {at}, text {ui}: the log lies on the INTEL"); if (Hud.LogBox.Height < 20) fails.Add($"(K) {at}, text {ui}: the log is put away for the INTEL");
                    }
                }
                finally { Hud.LogOffPlaces = true; Cfg.UiScale = ui2; Hud.Cards.Clear(); Hud.Panels.Clear(); Hud.ForgetLog(); Stats.ClearLog(); }
                if (hid == 0) fails.Add("(K) vacuous: the log never lies on the INTEL"); detail.Add($"the log off the INTEL at {clear} of {hid} places");
                detail.Add($"the log over a hostile at {spots} places, away altogether at {gone}"); if (spots < 20 || gone > 0) fails.Add($"(K) {spots} places tried, no log at {gone}");
            }
            // (L)
            {
                int arrows = 0, on = 0; string first2 = null; float ui3 = Cfg.UiScale; var rnd = new Random(51);
                try
                {
                    foreach (int ui in new[] { 0, 3 }) foreach (float zoom in new[] { 2f, 3f }) for (int n = 0; n < 40; n++)
                    {
                        var g = Stage(40, 24, zoom, out var who); Cfg.UiScale = Display.UiScaleLevels[ui]; g.Fx.Texts.Clear();
                        foreach (var u in g.Players.Concat(g.Enemies)) { u.Alive = who.Contains(u); u.X = 6 + rnd.Next(28); u.Y = 3 + rnd.Next(18); u.Alert = AlertLevel.Alert; u.Downed = u.Team == Team.Player && rnd.Next(4) == 0; u.SyncPos(); }
                        g.Selected = g.Players.Find(u => u.Alive); if (g.Selected == null) continue; g.Selected.Downed = false;
                        // on the edge where the arrow of the one in hand would be: one of them, up or down
                        for (int i = 0; i < 3; i++) { var c = MakeCamera(g.Grid, (float)Cfg.ScreenW / Cfg.ScreenH); DragPan(g.Grid, new Vector2(rnd.Next(2) == 0 ? -120 : 1500, 200 + rnd.Next(400)) - ChipScreen(g.Grid, g.Selected, c), PixelsPerUnit(c)); }
                        WordsDrawn(g); var arrow = _pointers.ToList(); if (arrow.Count == 0) continue;
                        var near = who.Last(); var cam = MakeCamera(g.Grid, (float)Cfg.ScreenW / Cfg.ScreenH); var spot = arrow[^1].R; var world = Enumerable.Range(0, 40 * 24).Select(i => (x: i % 40, y: i / 40)).OrderBy(t => Vector2.Distance(ToScreen(TileWorld(t.x, t.y, 0f), cam), new(spot.X + spot.Width / 2, spot.Y + spot.Height / 2))).First();
                        (near.X, near.Y) = world; near.Downed = near.Team == Team.Player && n % 2 == 0; near.SyncPos(); WordsDrawn(g); cam = MakeCamera(g.Grid, (float)Cfg.ScreenW / Cfg.ScreenH);
                        foreach (var a in _pointers) foreach (var u in who)
                        {
                            if (!u.Alive || !Vision.Shows(u)) continue; var b = MarkerAt(g.Grid, u, cam); arrows++;
                            var core = new Rectangle(b.Ground.X - b.Px * 0.3f, b.Ground.Y - b.Px * 0.15f, b.Px * 0.6f, b.Px * 0.3f);
                            if (!Raylib.CheckCollisionRecs(a.R, core) && (u.Downed || !Raylib.CheckCollisionRecs(a.R, Face(b)))) continue;
                            on++; first2 ??= $"zoom {zoom}, text {ui}, board {n}: on {u.Name}{(u.Downed ? " (down)" : "")}";
                        }
                    }
                }
                finally { Cfg.UiScale = ui3; }
                detail.Add($"arrows out of the picture: {arrows} pairs with a unit, {on} lie on one");
                if (on * 200 > arrows || arrows < 400) fails.Add($"(L) {on} of {arrows} pairs of an arrow and a unit lie on each other, the first {first2}");
            }
            // (S) an arrow keeps off the panels, and two signs about two places do not touch
            {
                var keep = Hud.Panels.ToList(); int arrows = 0, under = 0, signs = 0, touch = 0; string pair1 = null;
                try
                {
                    foreach (float zoom in new[] { 1.2f, 2f, 2.8f }) for (int n = 0; n < 24; n++)
                    {
                        var g = Stage(40, 24, zoom, out var who); g.Fx.Texts.Clear(); g.Selected = null; int x = 8 + n % 6 * 4, y = 6 + n / 6 * 3; Hud.Panels.Clear();
                        g.EvacZone.Clear(); g.EvacZone.Add((x, y)); g.CachePresent = true; (g.CacheX, g.CacheY) = (x + 1 + n % 3, y + n % 2);
                        WordsDrawn(g); for (int i = 0; i < Flagged.Count; i++) for (int k = i + 1; k < Flagged.Count; k++) { signs++; if (Gap(Flagged[i], Flagged[k]) < 8f) { touch++; pair1 ??= $"zoom {zoom}, evac at {x},{y}"; } }
                        foreach (var spot in _pointers.Select(p => p.R).ToList())
                        {
                            Hud.Panels.Clear(); Hud.Cards.Clear(); Hud.Panel(Grown(spot, 14f)); WordsDrawn(g);
                            foreach (var (r, _, _) in _pointers) { arrows++; if (Raylib.CheckCollisionRecs(Hud.Panels[0], Grown(r, -6f))) under++; }
                        }
                    }
                }
                finally { Hud.Cards.Clear(); Hud.Panels.Clear(); Hud.Panels.AddRange(keep); }
                detail.Add($"signs: {arrows} arrows beside a panel, {under} under it; {signs} pairs of signs, {touch} touch");
                if (under > 0 || arrows < 60) fails.Add($"(S) {under} of {arrows} arrows lie under a panel"); if (touch > 0 || signs < 20) fails.Add($"(S) {touch} of {signs} pairs of signs touch, the first {pair1}");
            }
            // (M)
            {
                int tower0 = Storeys.Tower; int covered = 0, turned = 0;
                try
                {
                    Storeys.Tower = 4; Game.BoardCurve = true; Vision.Enabled = false; Util.Reseed(12); var g = new Game { NoPersist = true, ForcedObjective = Objective.Hack }; g.StartMission(5); g.BriefLines = null; g.Phase = Phase.PlayerTurn;
                    if (g.MainSite is not { Tower: true } house) fails.Add("(M) stage: no tower");
                    else foreach (int f in new[] { 0, 1 })
                    {
                        FrameOnSquad(g.Grid, g.Players); var s = house.Floors.ElementAt(f); var u = g.Players.First(p => p.Alive); var ways = s.Ladders.Select(l => (l.x, l.y)).Append(s.Low).ToList();
                        foreach (var e in g.Enemies) e.Alive = false; foreach (var p in g.Players) if (p != u) p.Alive = false;
                        foreach (var (x, y) in ways) foreach (bool here in new[] { false, true })
                        {
                            (u.X, u.Y) = here ? (x, y) : s.Tiles.OrderByDescending(t => Math.Abs(t.x - x) + Math.Abs(t.y - y)).First(t => !ways.Contains((t.x, t.y))); u.SyncPos(); g.RecomputeMoveCost(); Floor = f; WordsDrawn(g); Floor = f;
                            (g.HoverX, g.HoverY, g.HoverValid) = (x, y, true); var ink = WordsDrawn(g); var cam = MakeCamera(g.Grid, (float)Cfg.ScreenW / Cfg.ScreenH);
                            int signs = ink.Count(k => k.T == $"{f + 1}"); if (signs < ways.Count) fails.Add($"(M) floor {f}, somebody {(here ? "on" : "off")} the way up at {x},{y}: {signs} of {ways.Count} signs");
                            if (!here) { turned++; continue; } covered++; var b = MarkerAt(g.Grid, u, cam);
                            foreach (var k in ink) if (k.T == $"{f + 1}" && (Raylib.CheckCollisionRecs(k.R, Face(b)) || Raylib.CheckCollisionRecs(k.R, FootOf(b)))) fails.Add($"(M) floor {f}: the sign at {x},{y} lies on the soldier");
                            if (!ink.Any(k => k.T.Contains($"TO {FloorName(f + 1)}"))) fails.Add($"(M) floor {f}: the pointer on the soldier on {x},{y} does not say that a way leads up: {string.Join(", ", ink.Select(k => k.T))}");
                        }
                    }
                }
                finally { Storeys.Tower = tower0; Game.BoardCurve = false; ForgetFloors(); }
                if (covered < 4 || turned < 4) fails.Add($"(M) vacuous: {covered} ways covered, {turned} not");
            }
            // (O)
            {
                int crossed = 0; var g = Stage(18, 11, 2f, out _); foreach (var e in g.Enemies) e.Alive = false; foreach (var p in g.Players.Skip(1)) p.Alive = false; var u = g.Players[0]; g.Fx.Texts.Clear(); (g.CachePresent, g.CacheX, g.CacheY, g.CacheTurnsLeft) = (true, 9, 6, 6);
                for (int dx = -1; dx <= 1; dx++) for (int dy = -3; dy <= 0; dy++)
                {
                    (u.X, u.Y) = (9 + dx, 6 + dy); u.SyncPos(); var ink = WordsDrawn(g); var f = Face(MarkerAt(g.Grid, u, g.Cam3D)); if (!ink.Exists(k => k.T == "INTEL")) { fails.Add("(O) stage: no sign"); break; }
                    var p = ToScreen(TileWorld(9, 6, GroundY(g.Grid, 9, 6) + 0.05f), g.Cam3D); if (p.X > f.X && p.X < f.X + f.Width && p.Y > f.Y + f.Height) crossed++;
                    if (Masts.Count == 0 && dy < 0 || Masts.Exists(m => m.x > f.X && m.x < f.X + f.Width && m.a < f.Y + f.Height && m.z > f.Y)) fails.Add($"(O) the mast of the sign runs over the soldier {dx},{dy} from it");
                }
                if (crossed == 0) fails.Add("(O) vacuous: nobody stands before the mast");
            }
            // (P)
            {
                var g = Stage(18, 11, 1.4f, out var who); g.Fx.Texts.Clear(); foreach (var e in g.Enemies) if (!who.Contains(e)) e.Alive = false; var me = g.Players[0]; var d = who[^1]; foreach (var e in who) { e.Statuses.Clear(); e.Hunkered = e.OnOverwatch = e.DugIn = false; e.Routed = 0; e.Marked = false; e.Suppress = 0; }
                d.Alive = true; d.Alert = AlertLevel.Alert; (d.Marked, d.Hunkered, d.Pinned) = (true, true, 1); d.AddStatus(StatusKind.Burning, 2); (g.HoverX, g.HoverY, g.HoverValid) = (d.X, d.Y, true); g.Selected = me; me.Alive = true;
                string[] worn = { "MARKED", "HUNKER", "PINNED", "BRN" }; g.ShowOdds = false; var ink = WordsDrawn(g); foreach (var t in worn) if (!ink.Exists(k => k.T == t)) fails.Add($"(P) stage: pointed at without a shot, and {t} is not said");
                g.HoverOdds = g.OddsWithReasons(me, d); g.ShowOdds = true; ink = WordsDrawn(g); foreach (var t in worn) if (ink.Exists(k => k.T == t)) fails.Add($"(P) a shot is weighed and the target still wears {t}");
                var card = new List<string>(); Cfg.InkProbe = (t, _, _, _, _) => card.Add(t); Raylib.BeginDrawing(); try { Hud.DebugDrawTooltip(g); } finally { Cfg.InkProbe = null; Raylib.EndDrawing(); }
                foreach (var t in new[] { "MARKED", "HUNKERED", "PINNED", "BURNING" }) if (!card.Exists(k => k.Contains(t))) fails.Add($"(P) the card does not say {t}: {string.Join(" / ", card)}");
                g.ShowOdds = false;
            }
            // (Q)
            {
                int tower0 = Storeys.Tower, cards = 0, over = 0, own = 0;
                try
                {
                    Storeys.Tower = 6; Game.BoardCurve = true; Vision.Enabled = false; Util.Reseed(12); var g = new Game { NoPersist = true, ForcedObjective = Objective.Hack }; g.StartMission(5); g.BriefLines = null; g.Phase = Phase.PlayerTurn; Observe(g); CheckFloors(g);
                    var e = g.Enemies.First(v => v.Alive); foreach (var v in g.Enemies) if (v != e) v.Alive = false; var u = g.Players[0]; g.Selected = u;
                    foreach (int f in new[] { Atlas.Floor(g.Terminal.x), 0 })
                    {
                        Floor = f; _focus = f; bool here = f == Atlas.Floor(g.Terminal.x); var ink = WordsDrawn(g); Floor = f;
                        if (!ink.Exists(k => k.T == "TERMINAL") || ink.Exists(k => k.T.Contains("FROM BESIDE IT")) != here) fails.Add($"(Q) floor {f}: the terminal {(here ? "on this floor does not say how" : "on another floor says how")}: {string.Join(", ", ink.Select(k => k.T))}");
                    }
                    if (g.MainSite is not { Tower: true } house) fails.Add("(Q) stage: no tower");
                    else foreach (int f in new[] { 0, 1, 4 })
                    {
                        var s = house.Floors.ElementAt(f); Floor = f; _focus = f;
                        foreach (var t in s.Tiles.Where((_, i) => i % 7 == 0)) foreach (bool shot in new[] { false, true })
                        {
                            (u.X, u.Y) = s.Tiles.First(); u.SyncPos(); (e.X, e.Y) = t; e.SyncPos(); if ((e.X, e.Y) == (u.X, u.Y)) continue;
                            var at = Hud.CardClearOfShot(g, shot ? u : null, e, 300, 230); var card = new Rectangle(at.X, at.Y, 300, 230); cards++;
                            if (Raylib.CheckCollisionRecs(card, FloorChip)) over++; if (Raylib.CheckCollisionRecs(card, MarkerAt(g.Grid, e, g.Cam3D).Bounds)) own++;
                        }
                    }
                }
                finally { Storeys.Tower = tower0; Game.BoardCurve = false; ForgetFloors(); }
                detail.Add($"{cards} cards in a tower"); if (cards < 60 || over > 0 || own > 0) fails.Add($"(Q) of {cards} cards about a hostile {over} lie on the section of the floors and {own} on the hostile");
            }
            // (R)
            {
                var g = Stage(18, 11, 0f, out var who); g.Fx.Texts.Clear(); foreach (var o in g.Players.Concat(g.Enemies)) o.Alive = false; var u = g.Players[0]; u.Alive = true; (u.X, u.Y) = (2, 2); u.SyncPos();
                _seen.Clear(); _seen[g.Enemies[0]] = new Sighting { X = 12, Y = 6, Turn = Vision.Stamp, Cls = "GRUNT", Alert = AlertLevel.Alert }; _seenFor = Vision.Tile; bool on = Vision.Enabled; var ink = new List<Ink>();
                _asked.Clear(); _wordsHeld = true; _live = g; Cfg.InkProbe = (t, pos, box, size, a) => ink.Add(new Ink { T = t, A = a }); Raylib.BeginDrawing(); try { DrawLastSeen(g.Grid, g.Cam3D); _wordsHeld = false; DrawWords(g, g.Cam3D); } finally { Cfg.InkProbe = null; Raylib.EndDrawing(); _seen.Clear(); }
                if (!ink.Exists(k => k.T == "LAST SEEN" && k.A > 0.95f)) fails.Add($"(R) LAST SEEN is missing or faint: {string.Join(", ", ink.Select(k => $"{k.T} {k.A:0.00}"))}");
            }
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
                gr.Ground[4, 5] = GroundKind.Vent; gr.AnyVent = true; Why("a vent", 2, 9, "steam is in the way"); gr.SetEdgeV(6, 5, EdgeKind.High); Why("a wall and a vent", 2, 9, "a wall and steam are in the way"); gr.ClearEdges();
                gr.Smoke[7, 5] = 2; Why("smoke and a vent", 2, 9, "smoke and steam are in the way"); gr.ClearSmoke(); gr.Ground[4, 5] = default; gr.AnyVent = false;
                gr.Tiles[5, 5] = TileType.HighCover; Why("a block", 2, 9, "high cover is in the way"); gr.Tiles[5, 5] = TileType.Floor;
                for (int x = 0; x < 6; x++) for (int y = 0; y < gr.H; y++) gr.Height[x, y] = 2;
                gr.Levels = true;
                Why("at the edge of a roof", 5, 9, "");
                gr.Height[7, 5] = 4; Why("a rise beyond the edge", 5, 9, "higher ground is in the way"); gr.Height[7, 5] = 0;
                Why("back from the edge", 2, 9, "too far from the edge to look down"); Why("under a roof's edge", 9, 2, "it stands too far back from the edge");
                gr.SetEdgeV(8, 5, EdgeKind.High); Why("a wall below the edge", 5, 9, "a wall is in the way");
                if (!gr.AnyEdges) fails.Add("(G) asking why took the walls away");
            }
            // (N) what a unit wears is not written at the edge of the glass when the unit is out of the picture
            {
                var g = Stage(40, 24, 2.2f, out _); foreach (var e in g.Enemies) e.Alive = false; var u = g.Players.First(p => p.Alive && !p.IsVip); foreach (var p in g.Players) if (p != u) p.Alive = false;
                (u.X, u.Y) = (20, 12); u.SyncPos(); u.OnOverwatch = true; g.Fx.Texts.Clear();
                foreach (var (at, on) in new[] { (new Vector2(600, 400), true), (new(-120, 400), false), (new(1400, 400), false), (new(600, -90), false) })
                {
                    for (int i = 0; i < 3; i++) DragPan(g.Grid, at - MarkerAt(g.Grid, u, g.Cam3D).Plate, PixelsPerUnit(g.Cam3D));
                    if (WordsDrawn(g).Exists(k => k.T.StartsWith("OVERWATCH")) != on) fails.Add($"(N) {at.X:0},{at.Y:0}: the tag of a soldier {(on ? "on the picture is missing" : "out of the picture is written at its edge")}");
                }
            }
            // (T) and (U): the finale on the roof
            {
                int tower0 = Storeys.Tower; bool act0 = Storeys.Act2; float uiWas = Cfg.UiScale; int far = 0, buried = 0, floorWords = 0; var panels = Hud.Panels.ToList(); Vision.Enabled = true; Hud.Panels.Clear(); Hud.Cards.Clear();
                try
                {
                    foreach (int seed in new[] { 7, 11, 23 }) foreach (int ui in new[] { 0, 3 })
                    {
                        Game Top(string stage, int f)
                        {
                            Storeys.Act2 = true; Storeys.Tower = 5; Game.BoardCurve = true; Cfg.UiScale = Display.UiScaleLevels[ui]; var g = Game.StageBoard(seed, Run.MaxMissions, Objective.Decapitate); g.DebugStage("clean," + stage); g.BriefLines = null; g.Phase = Phase.PlayerTurn; g.Fx.Texts.Clear();
                            g.HoverValid = false; Observe(g); CheckFloors(g); int at = f < 0 ? Atlas.Top : f; _focus = Floor = at; FrameOnSquad(g.Grid, g.Players); return g;
                        }
                        string at = $"board {seed}, text {ui}"; var g = Top("ledgeboss", -1); var boss = g.Hvt; g.ArmAt("grapple", boss.X, boss.Y); (g.HoverX, g.HoverY, g.HoverValid) = (boss.X, boss.Y, true);
                        if (!g.RoofFight || g.TgtUnit != boss || !Vision.Shows(boss)) { fails.Add($"(T) {at}: stage"); continue; }
                        WordsDrawn(g); var on = Placed.FindAll(p => p.who == boss); if (on.Count != 1 || !on[0].word.Contains(" AT ")) fails.Add($"(T) {at}: a shove is aimed and the boss wears {string.Join(", ", on.Select(p => p.word))}");
                        if (Placed.Exists(p => p.word is "GUARD" or "LEDGE")) fails.Add($"(T) {at}: a shove is aimed, and other words stand round it: {string.Join(", ", Placed.Select(p => p.word))}");
                        g.ClearModes(); g.HoverValid = false; WordsDrawn(g); if (!Placed.Exists(p => p.word == "GUARD") || !Placed.Exists(p => p.who.Team == Team.Player && p.word == "LEDGE")) fails.Add($"(T) {at}: nothing is aimed, and GUARD or LEDGE is not said: {string.Join(", ", Placed.Select(p => p.word))}");

                        g = Top("burning", 1); var relay = g.SabotageSites[g.LitRelay]; _focus = Floor = Atlas.Floor(relay.Item1);
                        var ink = WordsDrawn(g); if (!ink.Exists(k => k.T.EndsWith("CUT IT")) || ink.Exists(k => k.T.Contains("LIFT COMES"))) fails.Add($"(T) {at}: the relay says {string.Join(", ", ink.Select(k => k.T).Where(t => t.Contains("CUT") || t.Contains("LIFT")))}");
                        (g.HoverX, g.HoverY, g.HoverValid) = (relay.Item1, relay.Item2, true); if (!WordsDrawn(g).Exists(k => k.T.Contains("LIFT COMES TWICE AS FAST"))) fails.Add($"(T) {at}: pointed at, the relay does not say what it costs");
                        g.HoverValid = false; WordsDrawn(g); var cam = g.Cam3D; var floors = Placed.FindAll(p => p.word == "ROOF" || p.word.StartsWith("FLOOR ")); floorWords += floors.Count; if (floors.Select(p => p.word).Distinct().Count() < floors.Count) fails.Add($"(U) {at}: a floor is named more than once: {string.Join(", ", floors.Select(p => p.word))}");
                        foreach (var u in AllUnits(g).Where(u => u.Alive && Vision.Shows(u) && Elsewhere(g.Grid, u)))
                        {
                            far++; if (Placed.Find(p => p.who == u && p.word is "GUARD" or "WAVERS" or "ITS GUARD") is { who: { } } w) fails.Add($"(U) {at}: {u.Name} is on another floor and wears {w.word}");
                            Hud.Panels.Clear(); Hud.Cards.Clear(); Hud.Panel(Grown(Face(MarkerAt(g.Grid, u, cam)), 30f)); WordsDrawn(g); if (Buried(MarkerAt(g.Grid, u, cam))) buried++; if (Placed.Exists(p => p.who == u)) fails.Add($"(U) {at}: {u.Name} on another floor lies under a panel and still wears {Placed.Find(p => p.who == u).word}");
                            Hud.Panels.Clear(); Hud.Cards.Clear(); WordsDrawn(g);
                        }
                    }
                    if (far < 12 || buried < far) fails.Add($"(U) of {far} on another floor {buried} are put away under a panel");
                }
                finally { Storeys.Tower = tower0; Storeys.Act2 = act0; Game.BoardCurve = false; Cfg.UiScale = uiWas; Hud.Cards.Clear(); Hud.Panels.Clear(); Hud.Panels.AddRange(panels); ForgetFloors(); }
                detail.Add($"{far} units on other floors, {floorWords} floors named");
            }
            // (V)
            {
                var panels = Hud.Panels.ToList(); int marks = 0; Vision.Enabled = true;
                try
                {
                    foreach (float zoom in new[] { 1.2f, 2f }) for (int n = 0; n < 12; n++)
                    {
                        var g = Stage(40, 24, zoom, out _); g.Fx.Texts.Clear(); foreach (var o in g.Enemies) o.Alive = false; g.Selected = null; Vision.Enabled = true; Vision.Reset(g.Grid); Vision.Stamp = 3; Hud.Panels.Clear(); Hud.Cards.Clear();
                        var (x, y) = (12 + n % 4 * 4, 7 + n / 4 * 4); void Mark(int turn) { _seen.Clear(); _seenFor = Vision.Tile; _seen[g.Enemies[0]] = new Sighting { X = x, Y = y, Turn = turn, Cls = "GRUNT", Alert = AlertLevel.Alert }; }
                        bool Led() { Mark(2); Raylib.BeginDrawing(); try { _asked.Clear(); _wordsHeld = true; _live = g; DrawBeacons(g, g.Cam3D); _wordsHeld = false; DrawWords(g, g.Cam3D); } finally { Raylib.EndDrawing(); } return _pointers.Exists(p => (p.X, p.Y) == (x, y)); }
                        var c = ToScreen(TileWorld(x, y, GroundY(g.Grid, x, y) + 0.05f), g.Cam3D); if (!BoardView.Equals(default) && !Raylib.CheckCollisionPointRec(c, Grown(BoardView, -60f))) continue; marks++;
                        if (Led()) fails.Add($"(V) zoom {zoom}, {x},{y}: a mark in plain view has an arrow"); Hud.Panel(new Rectangle(c.X - 40f, c.Y - 30f, 80f, 60f)); if (!Led()) fails.Add($"(V) zoom {zoom}, {x},{y}: a fresh mark under a panel has no arrow");
                        Mark(2); if (!PlaceBoxes(g).Exists(b => Raylib.CheckCollisionPointRec(c, b))) fails.Add("(V) the log does not know of the mark"); Vision.Stamp = 9; if (Led()) fails.Add("(V) an old mark has an arrow");
                        // one that never woke is not worth an arrow, unless the march has just stopped for it and says so
                        Vision.Stamp = 3; var calm = g.Enemies[0]; bool Sleeps() { Led(); _seen[calm] = _seen[calm] with { Alert = AlertLevel.Unaware }; return SeenUnderPanels(g.Grid, g.Cam3D).Count > 0; }
                        if (Sleeps()) fails.Add($"(V) {x},{y}: one that was asleep has an arrow"); g.DebugGlimpse(calm); if (!Sleeps()) fails.Add($"(V) {x},{y}: the note says '{g.MarchNote}', and nothing leads to the mark");
                    }
                }
                finally { _seen.Clear(); Hud.Cards.Clear(); Hud.Panels.Clear(); Hud.Panels.AddRange(panels); Vision.Enabled = false; Vision.Stamp = 0; }
                // a strike on the soldier chosen, its tile past the edge of the view: the arrow says whose place it is
                {
                    var g = Stage(40, 24, 2.4f, out _); g.Fx.Texts.Clear(); Vision.Enabled = false; g.Phase = Phase.PlayerTurn; var u = g.Players[0]; var gun = g.Enemies[0]; (gun.Alive, gun.HasSiege) = (true, true); (u.X, u.Y) = (20, 11); u.SyncPos(); g.Selected = u;
                    g.CallStrike(gun, u.X, u.Y); Hud.Panels.Clear(); Hud.Cards.Clear();
                    for (int pan = 0; pan < 160; pan++) { Pan = ((pan % 4) switch { 0 => new Vector2(0f, 1f), 1 => new Vector2(0f, -1f), 2 => new Vector2(1f, 0f), _ => new Vector2(-1f, 0f) }) * (pan / 4 * 0.5f); ClampPan(g.Grid); if (!Raylib.CheckCollisionPointRec(ToScreen(TileWorld(u.X, u.Y, GroundY(g.Grid, u.X, u.Y) + 0.05f), g.Cam3D), BoardView)) break; }
                    var ink = new List<string>(); Cfg.InkProbe = (t, pos, box, size, a) => ink.Add(t); Raylib.BeginDrawing(); try { _asked.Clear(); _wordsHeld = true; _live = g; DrawBeacons(g, g.Cam3D); _wordsHeld = false; DrawWords(g, g.Cam3D); } finally { Cfg.InkProbe = null; Raylib.EndDrawing(); }
                    if (!ink.Contains("STRIKE") || ink.Contains("OFF VIEW") || !ink.Contains($"AT {u.Name}")) fails.Add($"(V) a strike on {u.Name}, past the edge of the view: {string.Join(", ", ink)}");
                    Hud.Cards.Clear(); Hud.Panels.Clear(); Hud.Panels.AddRange(panels);
                }
                // beside a tall log the arrows to several places keep apart
                {
                    int pairs = 0, same = 0; float top = Hud.LogTop; var log = Hud.LogBox; Vision.Enabled = false;
                    for (int n = 0; n < 6; n++)
                    {
                        var g = Stage(40, 24, 2.4f, out _); g.Fx.Texts.Clear(); g.Selected = null; foreach (var o in g.Enemies) o.Alive = false; g.EvacZone.Clear(); g.EvacZone.Add((38, 10 + n)); g.CachePresent = true; (g.CacheX, g.CacheY) = (38, 13 + n); Pan = new Vector2(-14f, 0f); ClampPan(g.Grid);
                        Hud.Panels.Clear(); Hud.Cards.Clear(); Hud.LogBox = new Rectangle(Hud.LogPanelX, 260f, 290f, 380f); Hud.LogTop = 260f; Hud.Panel(Hud.LogBox); WordsDrawn(g);
                        var heads = _pointers.FindAll(p => p.R.Width == p.R.Height).ConvertAll(p => p.R); for (int i = 0; i < heads.Count; i++) for (int k = i + 1; k < heads.Count; k++) { pairs++; if (Raylib.CheckCollisionRecs(Grown(heads[i], -6f), Grown(heads[k], -6f))) same++; }
                    }
                    (Hud.LogTop, Hud.LogBox) = (top, log); Hud.Cards.Clear(); Hud.Panels.Clear(); Hud.Panels.AddRange(panels); if (pairs < 4 || same > 0) fails.Add($"(V) beside the log {same} of {pairs} pairs of arrowheads lie on each other");
                }
                detail.Add($"{marks} marks of memory under a panel"); if (marks < 8) fails.Add($"(V) vacuous: {marks} marks");
            }
            // (P) why a key does nothing is said whatever flag of the mission stands over the soldier: the player asked
            {
                int asked = 0, mute = 0; string mute1 = null; float text0 = Cfg.UiScale;
                foreach (int ui in new[] { 0, 3 }) foreach (float zoom in new[] { 0.6f, 1f, 1.6f })
                    for (int dy = -1; dy <= 2; dy++) for (int dx = -1; dx <= 1; dx++)
                    {
                        var g = Stage(18, 11, zoom, out _); Cfg.UiScale = Display.UiScaleLevels[ui]; foreach (var o in g.Players.Concat(g.Enemies)) o.Alive = false; var u = g.Players[0]; (u.Alive, u.X, u.Y) = (true, 9, 6); u.SyncPos(); var spots = new[] { (8, 5), (10, 5), (9, 5), (8, 4), (10, 4) }; int k0 = 0; foreach (var o in g.Players.Skip(1).Take(5)) { (o.Alive, o.X, o.Y) = (true, spots[k0].Item1, spots[k0].Item2); o.SyncPos(); k0++; }      // the squad beside them, as on a hold
                        g.Selected = u; g.Phase = Phase.PlayerTurn; g.Fx.Texts.Clear();
                        (g.CachePresent, g.CacheX, g.CacheY, g.CacheTurnsLeft) = (true, 9 + dx, 6 + dy, 3); WordsDrawn(g); g.SayNo("READY IN 1 TURN"); g.Fx.Update(1f / 60f); asked++;
                        if (!WordsDrawn(g).Exists(k => k.T == "READY IN 1 TURN" && k.A > 0.5f)) { mute++; mute1 ??= $"flag {dx},{dy} from the soldier, zoom {zoom}, text {ui}"; }
                    }
                Cfg.UiScale = text0; if (mute > 0) fails.Add($"(P) {mute} of {asked} answers to a key are not on the picture, the first: {mute1}");
            }
            SignLegs(fails, detail);        // (X) to (Z) and (a) to (c): src/View3D.SignsSelfTest.cs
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
