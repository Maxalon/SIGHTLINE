using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// SIGHTLINE_LOOKPROBE=<boards>: how often something on the picture hides something else, counted while a bot plays whole missions and the
/// camera does what it does for a player who touches nothing but the soldiers. A measurement, no test: it prints counts, and nothing fails.
/// Every time somebody can be given an order, one soldier is picked, the picture comes to rest, and the frame is looked at:
///   panel    a unit on the picture with a panel of the HUD over its plate or health bar, by panel
///   plate    a third of its plate lies under other markers       bar   a third of its health bar does, or lies on somebody else's plate
///   shield   shields moved off their edge, and those on a plate
///   flag     what the mission wants, written over a plate, a bar or a foot      lastseen   a mark of memory under a panel
///   foot     a third of its base, where it stands, does            arrow  one at the edge of the picture under a panel
///   cards    the card of a hostile, if each one in view were pointed at: over the section of the floors, over somebody
///   scale    pixels to a tile, added up (by moments: the mean), in the street and inside
/// SIGHTLINE_LOOKKIND=motion: how far the plates and the words of random crowds move from one frame to the next against their own feet, while somebody walks through and the camera turns or zooms.
/// SIGHTLINE_LOOKFROM=<seed>, SIGHTLINE_LOOKKIND=act1|small|tower|crowd|motion (crowd: 4 to 7 in random places
/// of 4x4 tiles, not played, at three zooms), SIGHTLINE_LOOKFAST=1 (the HUD and the camera only, no board and no words), SIGHTLINE_LOOKSHOT=<seed>:<sample>,...  a picture of these: the same boards and
/// moments on every build, because nothing drawn rolls a die. SIGHTLINE_LOOKHAND=<factor>: the player has zoomed in by that much at the start.
public partial class Game
{
    public static string LookProbe(int boards)
    {
        int from = int.TryParse(Environment.GetEnvironmentVariable("SIGHTLINE_LOOKFROM"), out int f0) ? f0 : 100;
        string only = Environment.GetEnvironmentVariable("SIGHTLINE_LOOKKIND"); bool fast = Environment.GetEnvironmentVariable("SIGHTLINE_LOOKFAST") == "1", few = Environment.GetEnvironmentVariable("SIGHTLINE_LOOKSHOTONLY") == "1";
        var shots = (Environment.GetEnvironmentVariable("SIGHTLINE_LOOKSHOT") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        float hand = float.TryParse(Environment.GetEnvironmentVariable("SIGHTLINE_LOOKHAND"), System.Globalization.CultureInfo.InvariantCulture, out float h0) ? h0 : 0f;
        bool curve0 = BoardCurve, act0 = Storeys.Act2, vis0 = Vision.Enabled, disc0 = HarnessDiscovery; int tower0 = Storeys.Tower;
        var sum = new SortedDictionary<string, int>(); void Add(string k, int n = 1) => sum[k] = sum.GetValueOrDefault(k) + n;
        var worst = new List<(float w, string s)>();
        HarnessDiscovery = Vision.Enabled = true; Hud.MousePin = new Vector2(-4000, -4000);
        if (only == "crowd") Crowds(boards, from, shots, Add, worst);
        else if (only == "motion") foreach (bool glide in new[] { false, true }) { View3D.Gliding = glide; View3D.Hops(boards, from, (k, n) => Add($"{(glide ? "glide" : "plain")} {k}", n)); }
        else for (int i = 0; i < boards; i++)
        {
            int seed = from + i; string kind = only ?? (i % 5) switch { 0 => "small", 1 or 2 => "act1", _ => "tower" };
            Storeys.Act2 = kind == "tower"; Storeys.Tower = kind == "tower" ? 4 + seed % 3 : 0; BoardCurve = true; Cfg.SetBoard(Cfg.HomeW, Cfg.HomeH, Cfg.HomeTile);
            Util.Reseed(seed); var g = new Game { NoPersist = true, AutoPlay = true, SmartPlay = true };
            g.StartMission(kind == "small" ? 1 : 3 + seed % 7); g.BriefLines = null; if (Mission.ForcedLayout >= 0) Mission.ForcedLayout = -1;
            Stats.ClearLog(); Hud.ForgetLog(); View3D.ForgetClear(); Hud.Panels.Clear(); View3D.FrameOnSquad(g.Grid, g.Players, View3D.Toward(g)); if (hand > 0f) { View3D.Zoom *= hand; View3D.ClampPan(g.Grid); }
            int m0 = g.RunState?.Mission ?? 0, sample = 0; (int, int, int) last = default; double clock = 10;
            bool moving = false; float way = 0f;
            // one 60th of a second of the camera: how often it sets off, and how far the picture goes
            void Step()
            {
                var (pan, zoom) = (View3D.Pan, View3D.Zoom); Inp.Feed = new() { Mouse = new(-4000, -4000), Dt = 1f / 60f }; try { View3D.CheckFloors(g); g.UpdateAutoCam(1f / 60f); } finally { Inp.Feed = null; }
                float px = Vector2.Distance(pan, View3D.Pan) * View3D.PixelsPerUnit(g.Cam3D) + MathF.Abs(View3D.Zoom / zoom - 1f) * 400f; way += px; if (px > 0.05f && !moving) { Add($"{kind} 0 moves"); Add("all 0 moves"); if (View3D.Zoom != zoom) { Add($"{kind} 0 moves with a zoom"); Add("all 0 moves with a zoom"); } } moving = px > 0.05f;
            }
            for (int f = 0; f < 30000 && g.Phase is Phase.PlayerTurn or Phase.EnemyTurn && (g.RunState?.Mission ?? 0) == m0; f++)
            {
                Renderer.TimePin = Hud.TimePin = clock += 1 / 60.0;
                g.Update(1f / 60f); View3D.Observe(g);
                if (g.Phase is not (Phase.PlayerTurn or Phase.EnemyTurn) || (g.RunState?.Mission ?? 0) != m0) break;
                g.AutoPlay = false;
                try
                {
                    if (!g.IsPlayerInteractive()) { Step(); continue; }
                    var now = (g._turnCount, g.Players.Sum(p => p.Alive ? p.ActionsLeft : 0), g.Players.Sum(p => p.X * 97 + p.Y)); if (now == last) continue; last = now;
                    var pick = g.Players.Find(p => p.Alive && !p.Downed && !p.IsVip && p.CanAct && p.CarriedBy == null); if (pick == null) continue;
                    sample++; if (few && !shots.Contains($"{seed}:{sample}") && !shots.Any(s => s.StartsWith(seed + ":"))) continue;
                    var (sel, banner) = (g.Selected, g.BannerTimer); g.Selected = pick; g._picks++; g.BannerTimer = 0f; g.RecomputeMoveCost(); g.HoverValid = false;
                    void Frame() { Raylib.BeginDrawing(); if (!fast) g.DrawBoardLayer(); g.DrawHudLayer(); Raylib.EndDrawing(); }
                    Step(); Frame(); for (int k = 0; k < 120; k++) Step();
                    for (int k = 0; k < 2; k++) { Renderer.TimePin = Hud.TimePin = clock += 0.4; View3D.ShieldsAt = new(); Frame(); }
                    var (score, what) = View3D.LookAtFrame(g, (k, n) => { Add($"{kind} {k}", n); Add($"all {k}", n); });
                    if (score > 0f) worst.Add((score, $"{seed}:{sample} {kind} m{m0} {what}"));
                    if (shots.Contains($"{seed}:{sample}"))
                    {
                        for (int k = 0; k < 2; k++) Display.RenderFrame(g.DrawBoardLayer, g.DrawHudLayer);
                        Raylib.TakeScreenshot($"look_{seed}_{sample}.png");
                    }
                    (g.Selected, g.BannerTimer) = (sel, banner); g.RecomputeMoveCost();
                }
                finally { g.AutoPlay = true; }
            }
            Add($"{kind} 0 moves, pixels", (int)way); Add("all 0 moves, pixels", (int)way); Add($"{kind} 0 boards"); Add("all 0 boards");
        }
        View3D.ShieldsAt = null; Hud.MousePin = new Vector2(float.NaN, float.NaN); Renderer.TimePin = Hud.TimePin = -1;
        BoardCurve = curve0; Storeys.Act2 = act0; Storeys.Tower = tower0; Vision.Enabled = vis0; HarnessDiscovery = disc0; Util.Reseed(0);
        return "LOOKPROBE\n" + string.Join("\n", sum.Select(kv => $"  {kv.Key,-34} {kv.Value}")) + "\nWORST\n" + string.Join("\n", worst.OrderByDescending(w => w.w).Take(40).Select(w => $"  {w.w:0.0} {w.s}"));
    }

    /// Restores what it sets.
    public static void Crowds(int boards, int from, HashSet<string> shots, Action<string, int> add, List<(float, string)> worst)
    {
        bool curve = BoardCurve, act = Storeys.Act2, vis = Vision.Enabled; int tower = Storeys.Tower, w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; var mouse = Hud.MousePin; Hud.MousePin = new Vector2(-4000, -4000);
        for (int seed = from; seed < from + boards; seed++)
        {
            Storeys.Act2 = false; Storeys.Tower = 0; BoardCurve = true; Vision.Enabled = false; var g = StageBoard(seed, 3 + seed % 7, Objective.Eliminate); g.BriefLines = null; g.Phase = Phase.PlayerTurn; g.SquadConcealed = false;
            var dice = new Random(seed); var c = g.Players[0]; var foes = g.Enemies.Where(e => e.Alive && !e.IsBoss).OrderBy(_ => dice.Next()).ToList();
            var at = (from x in Enumerable.Range(c.X, 4) from y in Enumerable.Range(c.Y - 1, 4) where g.Grid.InBounds(x, y) && g.Grid.IsFloor(x, y) select (x, y)).OrderBy(_ => dice.Next()).ToList();
            int n = 4 + dice.Next(4), k = 0; if (at.Count < n) continue;
            foreach (var u in g.Players.Take(n / 2).Concat(foes.Take(n - n / 2))) if (k < n) { (u.X, u.Y) = at[k++]; u.SyncPos(); if (u.Team == Team.Enemy) { u.Alert = dice.Next(3) == 0 ? AlertLevel.Unaware : AlertLevel.Alert; u.Hp = 1 + dice.Next(u.MaxHp); } else u.Hp = 1 + dice.Next(u.MaxHp); }
            foreach (var u in g.Players.Skip(n / 2).Concat(g.Enemies.Except(foes.Take(n - n / 2)))) u.Alive = false;
            g.Selected = c; g.RecomputeMoveCost(); View3D.FrameOnSquad(g.Grid, g.Players); float z = View3D.Zoom; int sample = 0;
            foreach (float by in new[] { 1f, 0.7f, 1.4f })
            {
                View3D.Zoom = Math.Max(View3D.ZoomMin, z * by); View3D.ClampPan(g.Grid); sample++;
                for (int f = 0; f < 2; f++) { View3D.ShieldsAt = new(); Raylib.BeginDrawing(); g.DrawBoardLayer(); g.DrawHudLayer(); Raylib.EndDrawing(); }
                var (score, what) = View3D.LookAtFrame(g, (s, m) => { add($"crowd x{by} {s}", m); add($"all {s}", m); }); if (score > 0f) worst.Add((score, $"{seed}:{sample} {what}"));
                if (shots.Contains($"{seed}:{sample}")) { for (int f = 0; f < 2; f++) Display.RenderFrame(g.DrawBoardLayer, g.DrawHudLayer); Raylib.TakeScreenshot($"look_{seed}_{sample}.png"); }
            }
        }
        // one of them is aimed at, in the thick of it, with all sorts on them
        for (int seed = from; seed < from + boards; seed++)
        {
            Storeys.Act2 = false; Storeys.Tower = 0; BoardCurve = true; Vision.Enabled = false; var g = StageBoard(seed, 3 + seed % 7, Objective.Eliminate); g.BriefLines = null; g.Phase = Phase.PlayerTurn; g.SquadConcealed = false; g.AutoPlay = false;
            var dice = new Random(seed); var c = g.Players[0]; var foes = g.Enemies.Where(e => e.Alive && !e.IsBoss).OrderBy(_ => dice.Next()).Take(5).ToList();
            var at = (from x in Enumerable.Range(c.X, 6) from y in Enumerable.Range(c.Y - 2, 5) where (x, y) != (c.X, c.Y) && g.Grid.InBounds(x, y) && g.Grid.IsFloor(x, y) select (x, y)).OrderBy(_ => dice.Next()).ToList(); int k = 0; if (at.Count < 9 || foes.Count < 4) continue;
            foreach (var u in g.Players.Skip(1).Concat(foes)) { (u.X, u.Y) = at[k++]; u.SyncPos(); u.Alert = AlertLevel.Alert; }
            foreach (var e in g.Enemies) if (!foes.Contains(e)) e.Alive = false;
            foreach (var e in foes) { e.Marked = dice.Next(3) == 0; e.Routed = dice.Next(4) == 0 ? 1 : 0; e.Hunkered = dice.Next(4) == 0; e.OnOverwatch = dice.Next(4) == 0; if (dice.Next(3) == 0) e.AddStatus(dice.Next(2) == 0 ? StatusKind.Burning : StatusKind.Bleed, 2); }
            var d = foes.Find(e => g.CanTarget(c, e)); if (d == null) continue; d.Marked = true; d.AddStatus(StatusKind.Burning, 2);
            g.Selected = c; g.RecomputeMoveCost(); View3D.FrameOnSquad(g.Grid, g.Players); (g.HoverX, g.HoverY, g.HoverValid) = (d.X, d.Y, true); g.HoverOdds = g.OddsWithReasons(c, d); g.ShowOdds = true;
            for (int f = 0; f < 2; f++) { View3D.ShieldsAt = new(); Raylib.BeginDrawing(); g.DrawBoardLayer(); g.DrawHudLayer(); Raylib.EndDrawing(); }
            var (words, threads) = View3D.WordsRound(g, d); add("C aimed", 1); add("C words round the target", words); add("C of them on a thread", threads);
            if (shots.Contains($"aim{seed}")) { for (int f = 0; f < 2; f++) Display.RenderFrame(g.DrawBoardLayer, g.DrawHudLayer); Raylib.TakeScreenshot($"look_aim{seed}.png"); }
        }
        BoardCurve = curve; Storeys.Act2 = act; Storeys.Tower = tower; Vision.Enabled = vis; Hud.MousePin = mouse; View3D.ShieldsAt = null; View3D.ResetCamera(); Cfg.SetBoard(w0, h0, t0); Util.Reseed(0);
    }
}

public static partial class View3D
{
    /// How much of `r` (a plate's shape, or a bar) lies under any of these.
    static float Under(MarkerBox b, bool diamond, bool bar, List<Func<Vector2, bool>> by)
    {
        int n = 0, hit = 0;
        for (int i = 0; i < 12; i++) for (int j = 0; j < (bar ? 3 : 12); j++)
        {
            Vector2 p;
            if (bar) p = new(b.Hp.X + b.Hp.Width * (i + 0.5f) / 12f, b.Hp.Y + b.Hp.Height * (j + 0.5f) / 3f);
            else
            {
                float x = (i + 0.5f) / 6f - 1f, y = (j + 0.5f) / 6f - 1f; if (diamond ? MathF.Abs(x) + MathF.Abs(y) > 1f : x * x + y * y > 1f) continue;
                p = b.Plate + new Vector2(x, y) * b.R;
            }
            n++; foreach (var o in by) if (o(p)) { hit++; break; }
        }
        return n == 0 ? 0f : hit / (float)n;
    }

    /// LOOKKIND=motion. A hop: a plate that moves more than 5 px in a 60th of a second against its own foot; a word, more than 12 against its plate.
    public static void Hops(int boards, int from, Action<string, int> add, bool talk = false)
    {
        string film = Environment.GetEnvironmentVariable("SIGHTLINE_LOOKSHOT");       // a seed: that crowd as the player sees it, every third frame of the walk and the turn
        bool curve = Game.BoardCurve, act = Storeys.Act2, vis = Vision.Enabled; int tower = Storeys.Tower, w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; double clock = 50; Raylib.SetTargetFPS(0);
        for (int seed = from; seed < from + boards; seed++)
        {
            bool tall = seed % 2 == 1; Storeys.Act2 = tall; Storeys.Tower = tall ? 4 + seed % 3 : 0; Game.BoardCurve = true; Vision.Enabled = false; var g = Game.StageBoard(seed, 3 + seed % 7, Objective.Eliminate); g.BriefLines = null; g.Phase = Phase.PlayerTurn; g.SquadConcealed = false;
            var dice = new Random(seed); var c = g.Players[0]; string kind = tall ? "tower" : "ground"; int n = 5 + dice.Next(4), k = 0;
            var at = (from x in Enumerable.Range(c.X - 2, 5) from y in Enumerable.Range(c.Y - 2, 5) where g.Grid.InBounds(x, y) && g.Grid.IsFloor(x, y) select (x, y)).OrderBy(_ => dice.Next()).ToList(); if (at.Count < n) continue;
            var crowd = g.Players.Take(4).Concat(g.Enemies.Where(e => !e.IsBoss).Take(n - 4)).ToList(); foreach (var u in g.Players.Concat(g.Enemies)) u.Alive = crowd.Contains(u);
            foreach (var u in crowd) { (u.X, u.Y) = at[k++]; u.SyncPos(); u.Alert = AlertLevel.Alert; if (talk) (u.OnOverwatch, u.Marked) = (k % 2 == 0, k % 3 == 0 && u.Team == Team.Enemy); }
            g.Selected = c; g.RecomputeMoveCost(); FrameOnSquad(g.Grid, g.Players); float zoom = Zoom, yaw = YawDeg;
            for (int part = 0; part < 4; part++)
            {
                string name = $"{kind} {(part == 0 ? "walk" : part == 1 ? "turn" : part == 2 ? "zoom" : "point")}"; var last = new Dictionary<Unit, float>(); var words = new Dictionary<(Unit, string), Vector2>(); var left = new Dictionary<(Unit, string), (Vector2 p, int f)>(); var walker = crowd[1]; Vector2 home = walker.Pos;
                Vector2 a = Util.TileCenter(c.X - 3, c.Y + 1), b = Util.TileCenter(c.X + 3, c.Y - 1); clock += 5;
                for (int f = 0; f < 180; f++)
                {
                    float t = f / 180f; Renderer.TimePin = Hud.TimePin = clock += 1 / 60.0;
                    if (part == 0) walker.Pos = Vector2.Lerp(a, b, t); else if (part == 1) YawDeg = yaw + 90f * t; else if (part == 3) { var on = crowd[f / 12 % crowd.Count]; (g.HoverX, g.HoverY, g.HoverValid) = (on.X, on.Y, f % 12 < 9); } else Zoom = zoom * (0.7f + 1.1f * t);
                    ClampPan(g.Grid); var cam = g.Cam3D; _live = g; add($"{name} frames", 1);
                    bool shoot = film == seed.ToString() && part < 2; Raylib.BeginDrawing(); Raylib.ClearBackground(Pal.Bg);
                    if (shoot) DrawPlayable(g); else { StepAside(g.Grid, AllUnits(g), cam); DrawMarkers(g.Grid, AllUnits(g), cam); DrawUnitState(g, AllUnits(g), cam); }       // else the units and their words, no board
                    Raylib.EndDrawing(); if (shoot && f % 3 == 0) Raylib.TakeScreenshot($"film_{(Gliding ? "g" : "p")}{part}_{f:000}.png");
                    var next = new Dictionary<(Unit, string), Vector2>();
                    foreach (var u in crowd)
                    {
                        var m = MarkerAt(g.Grid, u, cam); float off = m.Plate.X - m.Ground.X;
                        if (last.TryGetValue(u, out float o)) { float by = MathF.Abs(off - o); if (by > 5f) add($"{name} plate hops", 1); if (by > 15f) add($"{name} plate hops over 15 px", 1); }
                        last[u] = off; foreach (var w in Placed) if (w.who == u) next[(u, w.word)] = new Vector2(w.at.X, w.at.Y) - m.Plate;
                    }
                    foreach (var (key, p) in next) { if (words.TryGetValue(key, out var old) && Vector2.Distance(p, old) > 12f) { if (left.TryGetValue(key, out var l) && f - l.f < 36 && Vector2.Distance(l.p, p) < 12f) add($"{name} words to and fro", 1); left[key] = (old, f); } if (words.TryGetValue(key, out var q) && Vector2.Distance(p, q) > 12f) add($"{name} word hops", 1); if (f > 0 && !words.ContainsKey(key)) add($"{name} words that come", 1); }
                    words = next;
                }
                walker.Pos = home; YawDeg = yaw; Zoom = zoom; g.HoverValid = false;
            }
        }
        Game.BoardCurve = curve; Storeys.Act2 = act; Storeys.Tower = tower; Vision.Enabled = vis; Gliding = true; ResetCamera(); Cfg.SetBoard(w0, h0, t0); Util.Reseed(0);
    }

    /// LOOKPROBE: words within two markers of this one, the chance itself left out.
    public static (int words, int threads) WordsRound(Game g, Unit d)
    {
        var p = MarkerAt(g.Grid, d, g.Cam3D).Plate; var near = Placed.FindAll(w => w.word != "Odds" && Gap(w.at, new Rectangle(p.X, p.Y, 0f, 0f)) < 110f); return (near.Count, near.Count(w => w.thread));
    }

    /// LOOKPROBE: the frame as it was drawn last.
    public static (float score, string what) LookAtFrame(Game g, Action<string, int> add)
    {
        var cam = g.Cam3D; float score = 0f; var what = new List<string>(); add("0 moments", 1); bool hidden = false, muddled = false;
        var on = FarToNear(g.Grid, AllUnits(g), cam).FindAll(u => !u.Downed && !(Atlas.Tall && FloorTag(g.Grid, u) != null)); var box = on.ConvertAll(u => MarkerAt(g.Grid, u, cam));
        Func<Vector2, bool> Plate(int i) => p => { var d = p - box[i].Plate; return on[i].Team == Team.Enemy ? MathF.Abs(d.X) + MathF.Abs(d.Y) <= box[i].R + 2.5f : d.Length() <= box[i].R + 2.5f; };
        Func<Vector2, bool> Bar(int i) => p => Raylib.CheckCollisionPointRec(p, Grown(box[i].Hp, 1.5f));
        for (int i = 0; i < on.Count; i++)
        {
            var u = on[i]; var f = Face(box[i]); string side = u.Team == Team.Player ? "ours" : u.Active ? "awake" : "asleep";
            if (!Raylib.CheckCollisionPointRec(box[i].Plate, new Rectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH))) { add($"1 off the picture {side}", 1); continue; }
            add($"1 on the picture {side}", 1);
            foreach (var p in Hud.Panels) if (Raylib.CheckCollisionRecs(p, f))
            {
                string n = p.Equals(Hud.LogBox) ? "log" : p.X < 20f && p.Width < 160f ? "roster" : p.X < 40f && p.Y > 500f ? "card" : p.Y > 500f ? "bar" : "top"; var c = Raylib.GetCollisionRec(p, f); if (c.Width * c.Height < 0.1f * f.Width * f.Height) continue;
                add($"2 panel {n} {side}", 1); if (n != "top") { hidden = true; score += 3f; what.Add($"{u.Name}/{u.Cls} under {n}"); } break;
            }
            var over = new List<Func<Vector2, bool>>(); var bars = new List<Func<Vector2, bool>>(); var faces = new List<Func<Vector2, bool>>();
            for (int j = 0; j < on.Count; j++) if (j != i) { if (j > i) { over.Add(Plate(j)); bars.Add(Bar(j)); } over.Add(Bar(j)); faces.Add(Plate(j)); }
            float a = Under(box[i], u.Team == Team.Enemy, false, over), b = Under(box[i], false, true, bars), c2 = Under(box[i], false, true, faces);
            if (a > 0.33f) add("3 plate hidden by a third", 1); if (a > 0.15f) add("3 plate hidden by a seventh", 1);
            if (b > 0.33f) add("4 bar hidden by a third", 1); if (c2 > 0.33f) add("4 bar on another's plate", 1);
            if (on.Where((_, j) => j != i && MathF.Abs(box[j].Ground.Y - box[i].Ground.Y) < box[i].R).Any(o => MathF.Abs(MarkerAt(g.Grid, o, cam).Ground.X - box[i].Plate.X) < MathF.Abs(box[i].Ground.X - box[i].Plate.X))) add("3 plate over another's foot", 1);
            var foot = FootOf(box[i]); int hid = 0, all = 0;
            for (int j = 0; j < 144; j++) { var p = new Vector2((j % 12 + 0.5f) / 6f - 1f, (j / 12 + 0.5f) / 6f - 1f); if (p.LengthSquared() > 1f) continue; all++; p = new(foot.X + foot.Width * (p.X + 1f) * 0.5f, foot.Y + foot.Height * (p.Y + 1f) * 0.5f); if (faces.Exists(o => o(p))) hid++; }
            if (hid > all * 0.33f) { add("3 foot hidden by a third", 1); what.Add($"{u.Name}/{u.Cls} foot hidden"); score += 0.6f; if (!u.Active && u.Team == Team.Enemy || faces.Count > 0 && Enumerable.Range(0, on.Count).Any(j => j != i && !on[j].Active && on[j].Team == Team.Enemy && Plate(j)(new(foot.X + foot.Width * 0.5f, foot.Y + foot.Height * 0.5f)))) add("3 foot hidden, of or by a ?", 1); }
            if (faces.Count > 0 && Under(box[i] with { Hp = Grown(box[i].Hp, 2f) }, false, true, faces) > 0.1f) add("4 bar touches another's plate", 1);
            if (a > 0.33f || b > 0.33f || c2 > 0.33f) { muddled = true; add($"5 muddled {side}", 1); if (!u.Active && u.Team == Team.Enemy) add("5 muddled ?", 1); score += a + b + c2; what.Add($"{u.Name}/{u.Cls} {a:0.0} {b:0.0} {c2:0.0}"); }
        }
        if (hidden) add("6 moments with somebody under a panel", 1); if (muddled) add("6 moments with a muddle", 1);
        foreach (var p in Placed) if (!Raylib.CheckCollisionRecs(MarkerAt(g.Grid, p.who, cam).Bounds, new Rectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH))) add("8 words of one off the picture", 1);
        bool street = Atlas.Tall && _opening && AllUnits(g).Exists(u => u.Team == Team.Player && Outside(g.Grid, u)); if (Atlas.Tall) { add(street ? "0 scale street" : "0 scale inside", (int)PixelsPerUnit(cam)); add(street ? "0 moments street" : "0 moments inside", 1); if (hidden) add(street ? "6 panel, street" : "6 panel, inside", 1); }
        foreach (var f in Flagged)
        {
            add("9 flags", 1);
            for (int i = 0; i < on.Count; i++) if (Raylib.GetCollisionRec(f, Face(box[i])) is var c && c.Width * c.Height > 0.1f * Face(box[i]).Width * Face(box[i]).Height) { add("9 flags over somebody", 1); what.Add($"FLAG over {on[i].Name}/{on[i].Cls}"); score += 2f; break; }
        }
        foreach (var (r, _, _) in _pointers) { add("9 arrows", 1); if (Hud.Cards.Exists(c => Raylib.CheckCollisionRecs(c, Grown(r, -6f)))) { add("9 arrows under a panel", 1); what.Add("ARROW under " + (Raylib.CheckCollisionRecs(Hud.LogBox, r) ? "the log" : "a panel")); score += 2f; } }
        for (int i = 0; i < Flagged.Count; i++) for (int j = i + 1; j < Flagged.Count; j++) if (Gap(Flagged[i], Flagged[j]) < 12f) { add("9 flags packed", 1); what.Add("FLAGS packed"); score += 0.5f; }
        if (Placed.Count > 0) { add("8 words of units", Placed.Count); foreach (var w in Placed) if (Flagged.Exists(f => Gap(f, w.at) < 12f)) { add("8 words beside a flag", 1); what.Add("WORD at a flag " + w.word); score += 0.4f; } }
        foreach (var (x, y0, y1) in Masts)
        {
            add("9 masts", 1);
            for (int i = 0; i < on.Count; i++) if (MathF.Abs(x - box[i].Plate.X) < box[i].R * 0.7f && y0 < box[i].Hp.Y + box[i].Hp.Height && y1 > box[i].Plate.Y - box[i].R * 0.5f) { add("9 masts across somebody", 1); what.Add($"MAST across {on[i].Name}/{on[i].Cls}"); score += 1f; break; }
        }
        foreach (var (u, s) in _seen) if (!(u.Alive && Vision.Shows(u)) && !(Atlas.Tall && g.Grid.FloorAt(s.X) != Floor))
        {
            var c = ToScreen(TileWorld(s.X, s.Y, GroundY(g.Grid, s.X, s.Y) + 0.05f), cam); add("A last seen", 1);
            foreach (var p in Hud.Panels) if (Raylib.CheckCollisionPointRec(c, p)) { add("A last seen under a panel", 1); break; }
        }
        if (g.Selected != null) foreach (var e in g.Enemies) if (e.Alive && Vision.Shows(e) && Raylib.CheckCollisionPointRec(MarkerAt(g.Grid, e, cam).Plate, new Rectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH)))
        {
            var at = Hud.CardClearOfShot(g, g.Selected, e, 280, 250); var card = new Rectangle(at.X, at.Y, 280, 250); add("B cards", 1);
            if (Atlas.Tall && Raylib.CheckCollisionRecs(card, FloorChip)) add("B cards over the section", 1);
            if (Raylib.CheckCollisionRecs(card, MarkerAt(g.Grid, e, cam).Bounds)) add("B cards over their own", 1);
            if (on.Exists(u => u != e && Raylib.CheckCollisionRecs(card, Face(MarkerAt(g.Grid, u, cam))))) add("B cards over somebody", 1);
        }
        foreach (var (raw, at, r, _) in ShieldsAt ?? new())
        {
            add("7 shields", 1); float d = Vector2.Distance(raw, at); if (d > 0.5f) add("7 shields moved", 1); if (d > 14f) add("7 shields moved over 14 px", 1);
            if (box.Exists(b => Raylib.CheckCollisionRecs(b.Hp, new Rectangle(at.X - r, at.Y - r * 1.35f, 2 * r, r * 2.7f)))) add("7 shields on a bar", 1);
            if (Enumerable.Range(0, on.Count).Any(i => Plate(i)(at))) add("7 shields on a plate", 1);
            if (box.Exists(b => Raylib.CheckCollisionRecs(FootOf(b), new Rectangle(at.X - r, at.Y - r * 1.35f, 2 * r, r * 2.7f)))) add("7 shields on a foot", 1);
            if (box.Exists(b => Raylib.CheckCollisionRecs(b.Hp, new Rectangle(at.X - r, at.Y - r * 1.35f, 2 * r, r * 2.7f)))) { what.Add("SHIELD on a bar"); score += 1f; }
        }
        return (score, string.Join("; ", what));
    }
}
