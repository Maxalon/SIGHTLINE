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
/// between the roster and the section, whole; (c) bleeding on one walk is one number and one line; (d) the word at the pointer lies on no sign
/// of a way and on no other thing the mission wants; (e) FLOOR n lies on nobody else's foot, and FOLLOWS not on its own; (f) a card about a
/// hostile leaves the floor switch free, and what the mission wants where it can; (g) the line to THEY WILL SEARCH HERE is no line across the board;
/// (h) a verb of the moment that cannot be used is still read; (i) at the edge of a roof nobody stands in stripes, and what the shove ends in is
/// said off everybody's plate; (j) a roster card with somebody behind it is glass, stays where it is, and is solid under the pointer; (k) no arrowhead shines through a banner.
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
            // (d)
            {
                var on_ = new Dictionary<bool, int>(); int words = 0; string first = null;
                foreach (bool on in new[] { true, false })
                {
                    SignsStay = on; on_[on] = 0;
                    foreach (int seed in new[] { 7, 11, 23 }) foreach (int ui in new[] { 1, 3 })
                    {
                        Cfg.UiScale = Display.UiScaleLevels[ui]; var g = Board(seed, 6, Objective.Hack, 5, "clean"); var gr = g.Grid; int f = Atlas.Floor(g.Terminal.x); var me = g.Players.First(p => p.Alive); foreach (var o in AllUnits(g)) if (o != me) o.Alive = false;
                        _focus = Floor = f; FrameOnSquad(gr, g.Players); _focus = Floor = f; var s = g.MainSite.Floors.ElementAt(f); var near = s.Ladders.Select(l => (l.x, l.y)).Append(s.Low).Append(g.Terminal).ToList();
                        foreach (var t in s.Tiles.Where(t => near.Exists(n => Util.ChebyDist(n.Item1, n.Item2, t.x, t.y) is > 0 and <= 2)))
                        {
                            (g.HoverX, g.HoverY, g.HoverValid) = (t.x, t.y, true); g.Selected = me; _focus = Floor = f; WordsDrawn(g); if (AtPointer is not { } r) continue; if (on) words++;
                            if (WaysSeen.Exists(w => On(w, r)) || On(TileBox(g, g.Terminal.x, g.Terminal.y), r)) { on_[on]++; if (on) first ??= $"board {seed}, text {ui}, {t}"; }
                        }
                    }
                }
                SignsStay = true; detail.Add($"{words} words at the pointer, {on_[true]} on a sign of a way or the terminal ({on_[false]} without the mend)");
                if (on_[true] * 50 > words) fails.Add($"(d) the word at the pointer lies on a sign of a way or on the terminal {on_[true]} of {words} times, the first {first}"); if (words < 60 || on_[false] <= on_[true]) fails.Add($"(d) vacuous: {words} words, {on_[false]} without the mend");
            }
            // (e)
            {
                var feet = new Dictionary<bool, int>(); int tags = 0, led = 0; string first = null;
                foreach (bool on in new[] { true, false })
                {
                    SignsStay = on; feet[on] = 0;
                    foreach (int seed in new[] { 7, 11, 23 }) foreach (int ui in new[] { 1, 3 }) foreach (int up in new[] { 1, 2 })
                    {
                        Cfg.UiScale = Display.UiScaleLevels[ui]; var g = Board(seed, 6, Objective.Rescue, 5, "clean,freed,follow"); var gr = g.Grid; var all = new[] { g.Vip }.Concat(AllUnits(g).Where(u => u != g.Vip && u.Alive)).Take(9).ToList(); foreach (var o in AllUnits(g)) if (!all.Contains(o)) o.Alive = false;
                        var lo = g.MainSite.Floors.ElementAt(up).Tiles.OrderBy(t => t.x * 3 + t.y).ToList(); var hi = g.MainSite.Floors.ElementAt(up + 1).Tiles;
                        for (int turn = 0; turn < 16; turn++)
                        {
                            var c = lo[(turn * 17 + 9) % lo.Count]; var by = lo.Where(t => t != c).OrderBy(t => Util.TileDist(t.x, t.y, c.x, c.y)).ThenBy(t => t.y * 31 + t.x).ToList(); (all[0].X, all[0].Y) = c;
                            for (int i = 1; i < all.Count; i++) { var t = by[i - 1]; if (i % 2 == turn % 2 && hi.Where(h => !all.Take(i).Any(o => (o.X, o.Y) == h)).OrderBy(h => Math.Abs(Atlas.X(h.x) - Atlas.X(t.x)) + Math.Abs(h.y - t.y)).FirstOrDefault() is { x: > 0 } h2) t = h2; (all[i].X, all[i].Y) = t; }
                            foreach (var o in all) o.SyncPos(); g.Selected = all.First(u => u.Team == Team.Player && !u.IsVip); _focus = Floor = up; FrameOnSquad(gr, g.Players); if (turn % 2 == 1) Zoom = 1f; _focus = Floor = up; WordsDrawn(g); var cam = g.Cam3D;
                            foreach (var (who, at, word, _) in Placed)
                            {
                                bool floor = word.StartsWith("FLOOR") || word is "ROOF" or "GROUND", follows = word == "FOLLOWS"; if (!floor && !follows) continue; if (on) { if (floor) tags++; else led++; }
                                if (floor ? all.Exists(o => o != who && o.Alive && Vision.Shows(o) && On(FootOf(MarkerAt(gr, o, cam)), at)) : On(FootOf(MarkerAt(gr, who, cam)), at)) { feet[on]++; if (on) first ??= $"board {seed}, text {ui}, floor {up}, '{word}' of {who.Name}"; }
                            }
                        }
                    }
                }
                SignsStay = true; detail.Add($"{tags} names of floors and {led} FOLLOWS in a crowd, {feet[true]} on a foot ({feet[false]} without the mend)");
                if (feet[true] > 0) fails.Add($"(e) {feet[true]} names of floors on a neighbour's foot or FOLLOWS on its own, the first {first}"); if (tags < 30 || led < 30 || feet[false] == 0) fails.Add($"(e) vacuous: {tags} tags, {led} FOLLOWS, {feet[false]} without the mend");
            }
            // (f)
            {
                int cards = 0; var chip = new Dictionary<bool, int>(); var thing = new Dictionary<bool, int>();
                foreach (bool on in new[] { true, false })
                {
                    Hud.CardsMind = on; chip[on] = thing[on] = 0;
                    foreach (int seed in new[] { 3, 7, 18 }) foreach (float zoom in new[] { 1.4f, 2.2f })
                    {
                        Cfg.UiScale = Display.UiScaleLevels[1]; var g = Board(seed, 6, Objective.Steal, 0, "place,clean"); var gr = g.Grid; var e = g.Enemies.First(v => v.Alive); foreach (var v in g.Enemies) if (v != e) v.Alive = false; g.Selected = g.Players.First(p => p.Alive); Zoom = zoom; Observe(g); CheckFloors(g); TopFloor = 1; _chipY = ChipTop;
                        for (int x = 1; x < gr.W; x += 2) for (int y = 1; y < gr.H; y += 2)
                        {
                            if (!gr.IsFloor(x, y)) continue; (e.X, e.Y) = (x, y); e.SyncPos(); var p = MarkerAt(gr, e, g.Cam3D).Plate; if (p.X < 200 || p.X > Cfg.ScreenW - 40 || p.Y < 100 || p.Y > 640) continue; if (on) cards++;
                            var at = Hud.CardClearOfShot(g, null, e, 300, 150); var card = new Rectangle(at.X, at.Y, 300, 150); if (On(card, FloorChip)) chip[on]++; if (Wanted(g).Any(w => gr.FloorAt(w.x) == Floor && On(card, PlaceBox(g, w.x, w.y)))) thing[on]++;
                        }
                    }
                }
                Hud.CardsMind = true; detail.Add($"{cards} cards on open boards, {chip[true]} on the floor switch ({chip[false]} without the mend), {thing[true]} on what the mission wants ({thing[false]})");
                if (chip[true] > 0 || thing[true] * 20 > cards) fails.Add($"(f) of {cards} cards about a hostile {chip[true]} lie on the floor switch and {thing[true]} on what the mission wants"); if (cards < 100 || chip[false] == 0 || thing[false] <= thing[true]) fails.Add($"(f) vacuous: {cards} cards, without the mend {chip[false]} and {thing[false]}");
            }
            // (g)
            {
                var run = new Dictionary<bool, float>(); int seen = 0;
                foreach (bool on in new[] { true, false }) foreach (int seed in new[] { 20, 23, 28, 31 })
                { SearchStubs = on; var g = Board(seed, 3 + seed % 5, Objective.Eliminate, 0, "place,foes,hunt,clean"); SearchRun = 0f; var ink = WordsDrawn(g); if (on && ink.Exists(k => k.T == "THEY WILL SEARCH HERE")) seen++; run[on] = MathF.Max(run.GetValueOrDefault(on), SearchRun); }
                SearchStubs = true; detail.Add($"{seen} places a pod will search, a line of {run[true]:0} px at most ({run[false]:0} without the mend)"); if (run[true] > 110f || seen < 2) fails.Add($"(g) {seen} places, a line of {run[true]:0} px"); if (run[false] < 150f) fails.Add($"(g) vacuous: {run[false]:0} px without the mend");
            }
            // (h)
            {
                int read = 0; foreach (int ui in new[] { 1, 3 })
                {
                    Cfg.UiScale = Display.UiScaleLevels[ui]; var g = Board(7, 7, Objective.Eliminate, 0, "clean"); var two = g.Players.Where(p => p.Alive).Take(2).ToList(); two[1].Downed = true; two[1].DownedTurns = 3; g.Selected = two[0]; var ink = new List<Ink>();
                    Cfg.InkProbe = (t, pos, box, size, a) => ink.Add(new Ink { T = t, A = a }); Raylib.BeginDrawing(); try { g.DrawHudLayer(); } finally { Cfg.InkProbe = null; Raylib.EndDrawing(); } if (ink.Exists(k => k.T == "TEND" && k.A > 0.8f)) read++; else fails.Add($"(h) text {ui}: TEND out of reach is {(ink.FindIndex(k => k.T == "TEND") is >= 0 and var i ? $"{ink[i].A:0.00} strong" : "not there")}");
                }
                detail.Add($"a verb out of reach read at {read} sizes");
            }
            // (i)
            {
                var feet = new Dictionary<bool, int>(); int said = 0, over = 0;
                foreach (bool on in new[] { true, false }) foreach (int seed in new[] { 7, 11, 23 }) foreach (string stage in new[] { "clean,ledge", "clean,ledgeboss" }) foreach (int ui in new[] { 1, 3 })
                {
                    EdgeTidy = on; Cfg.UiScale = Display.UiScaleLevels[ui]; var g = Board(seed, Run.MaxMissions, Objective.Decapitate, 5, stage); if (g.Arming == null) continue; var at = g.Enemies.Where(e => e.Alive && g.AtLedge(e.X, e.Y)).ToList(); if (at.Count == 0) continue;
                    var t = at.OrderBy(e => Util.ChebyDist(e.X, e.Y, g.Selected.X, g.Selected.Y)).First(); _focus = Floor = Atlas.Floor(t.X); (g.HoverX, g.HoverY, g.HoverValid) = (t.X, t.Y, true); (g.TgtX, g.TgtY, g.TgtUnit, g.TgtOk) = (t.X, t.Y, t, true);
                    StripedFeet = 0; var ink = WordsDrawn(g); feet[on] = feet.GetValueOrDefault(on) + StripedFeet; if (!on || g.Arming.Push(g, g.Selected, t) is var (dx, dy) && (!g.Grid.Push(t.X, t.Y, dx, dy, out int fall) || g.LedgeWord(t, fall) is not { } end || !ink.Exists(k => k.T == end))) continue;
                    said++; if (Placed.FindIndex(p => p.who == t && ink.Exists(k => k.T == p.word) && p.word == g.LedgeWord(t, fall)) is >= 0 and var i && AllUnits(g).Any(u => u.Alive && Vision.Shows(u) && !u.Downed && On(Face(MarkerAt(g.Grid, u, g.Cam3D)), Placed[i].at))) over++;
                }
                EdgeTidy = true; detail.Add($"at the edge of a roof {feet.GetValueOrDefault(true)} in stripes ({feet.GetValueOrDefault(false)} without the mend), the end of a shove said {said} times, {over} on a plate");
                if (feet.GetValueOrDefault(true) > 0 || over > 0) fails.Add($"(i) {feet.GetValueOrDefault(true)} stand in the stripes of an edge, {over} of {said} ends of a shove lie on a plate"); if (feet.GetValueOrDefault(false) == 0 || said == 0) fails.Add($"(i) vacuous: {feet.GetValueOrDefault(false)} without the mend, {said} shoves");
            }
            // (j)
            {
                var free = new Vector2(640f, 20f); int behind = 0, solid = 0, glass = 0, moved = 0, under = 0; string first = null;
                foreach (int ui in new[] { 1, 3 })
                {
                    Cfg.UiScale = Display.UiScaleLevels[ui]; var g = Board(7, 7, Objective.Eliminate, 0, "clean"); var gr = g.Grid; var squad = g.Players.Where(p => p.Alive).ToList(); var e = g.Enemies.First(v => v.Alive); foreach (var v in g.Enemies) if (v != e) v.Alive = false; e.Alert = AlertLevel.Alert; var place = new List<Rectangle>();
                    void Frame(Vector2 m) { Hud.MousePin = m; Raylib.BeginDrawing(); try { g.DrawHudLayer(); } finally { Raylib.EndDrawing(); } }
                    Frame(free); place.AddRange(Hud.RosterChips.Select(c => c.rect)); Zoom = 2f;
                    foreach (var who in new[] { squad[0], e }) for (int n = 0; n < 12; n++)
                    {
                        var spot = place[n % place.Count]; var cam = MakeCamera(gr, (float)Cfg.ScreenW / Cfg.ScreenH); (who.X, who.Y) = (2, 2 + n % 6); who.SyncPos(); DragPan(gr, new Vector2(20f + n * 9f, spot.Y + 24f) - ChipScreen(gr, who, cam), PixelsPerUnit(cam));
                        Frame(free); cam = g.Cam3D; for (int i = 0; i < place.Count; i++)
                        {
                            bool there = squad.Append(e).Any(u => On(place[i], Face(MarkerAt(gr, u, cam)))), see = Hud.GlassCards.Contains(Hud.RosterChips[i].unit); if (there) behind++; if (there && !see) { solid++; first ??= $"text {ui}, {who.Name}, {n}"; } if (see) glass++; if (!Hud.RosterChips[i].rect.Equals(place[i])) moved++;
                        }
                        Frame(new Vector2(60f, 90f)); under += Hud.GlassCards.Count;
                    }
                }
                Hud.MousePin = away; detail.Add($"{behind} roster cards with somebody behind them, {solid} solid, {moved} elsewhere, {under} glass under the pointer"); if (solid > 0 || moved > 0 || under > 0) fails.Add($"(j) of {behind} roster cards with somebody behind them {solid} are solid, the first {first}; {moved} moved, {under} are glass under the pointer"); if (behind < 20 || glass == 2 * 24 * 4) fails.Add($"(j) vacuous: {behind} behind, {glass} glass");
            }
            // (k)
            {
                var lit = new Dictionary<bool, int>(); int heads = 0;
                foreach (bool on in new[] { true, false }) foreach (int seed in new[] { 3, 7, 11 }) foreach (float x in new[] { 220f, 420f, 620f, 820f })
                {
                    Cfg.UiScale = Display.UiScaleLevels[1]; SignsStay = on; var g = Board(seed, 5, Objective.Steal, 0, "clean"); Zoom = 2.6f; WordsDrawn(g); if (on) heads += Heads.Count; var was = Heads.ToList();
                    foreach (var h in was) { Hud.Cards.Clear(); var banner = new Rectangle(h.X - 200f, h.Y - 30f, 400f, 60f); Hud.Cards.Add(banner); WordsDrawn(g); lit[on] = lit.GetValueOrDefault(on) + Heads.Count(k => Raylib.CheckCollisionPointRec(k, banner)); } Hud.Cards.Clear();
                }
                SignsStay = true; detail.Add($"{heads} arrows at the edge, {lit.GetValueOrDefault(true)} through a banner ({lit.GetValueOrDefault(false)} without the mend)"); if (lit.GetValueOrDefault(true) > 0) fails.Add($"(k) {lit[true]} arrowheads shine through a banner"); if (heads < 10 || lit.GetValueOrDefault(false) == 0) fails.Add($"(k) vacuous: {heads} arrows, {lit.GetValueOrDefault(false)} without the mend");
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
            SignsStay = EdgeTidy = PipsApart = Hud.BannerWraps = Game.OneDrip = Hud.CardsMind = SearchStubs = true; Hud.ForgetLog(); ResetCamera(); Storeys.Tower = tower0; Storeys.Act2 = act0; Cfg.UiScale = ui0; Game.BoardCurve = false; Hud.MousePin = away; Hud.Cards.Clear(); Hud.Panels.Clear(); Hud.Panels.AddRange(panels); ForgetFloors();
        }
    }
}
