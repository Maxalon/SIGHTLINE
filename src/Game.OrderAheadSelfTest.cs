using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_AHEADTEST: an order given while something plays is carried out, once, and not when there was news; hostiles nobody sees cost no time,
    /// SPACE hurries the rest, and neither changes what they do. Real frames through `Update`, the input fed as the monkey feeds it.
    public static string OrderAheadSelfTest()
    {
        var fails = new List<string>(); void Must(bool ok, string what) { if (!ok) fails.Add(what); }
        var feed0 = Inp.Feed; var pin0 = Hud.MousePin; double clock = 100; Game g = null; var (w0, h0, t0, cam0, en0) = (Cfg.GridW, Cfg.GridH, Cfg.Tile, Display.AutoCam, Vision.Enabled);
        void Frame(KeyboardKey? key = null, Vector2? at = null, MouseButton? click = null, KeyboardKey? held = null)
        {
            var f = new Inp.Frame { Dt = 1f / 60f, Time = clock += 1.0 / 60, Mouse = at ?? new Vector2(3, 400) };
            if (key is { } k) { f.Pressed.Add(k); f.Keys.Enqueue((int)k); }
            if (click is { } b) { f.Clicked.Add(b); f.Held.Add(b); }
            if (held is { } h) f.Down.Add(h);
            Inp.Feed = f; Hud.MousePin = f.Mouse; g.Update(f.Dt); View3D.Observe(g);
        }
        void Go(Unit u, (int x, int y) t) { g.Selected = u; g.IssueMove(t.x, t.y); }
        int Quiet() { int i = 0; for (; i < 900 && (g._anims.Count > 0 || g.HitStop > 0f); i++) Frame(); Frame(); return i; }
        void Wait(int n) { for (int i = 0; i < n; i++) Frame(); }
        Vector2? Spot((int x, int y) t)
        {
            for (int y = 120; y < 620; y += 6) for (int x = 200; x < 1080; x += 6)
            {
                var p = new Vector2(x, y); if (g.PointsAtBoard(p) && g.PickTile(p, out int a, out int b) && (a, b) == t && !Hud.Panels.Concat(Hud.Cards).Any(r => Raylib.CheckCollisionPointRec(p, r))) return p;
            }
            return null;
        }
        // one soldier in the open, a walk of five tiles or so, and a second place to go from there
        (Unit u, (int x, int y) first, (int x, int y) then, Vector2 click) Stage()
        {
            g = StageBoard(77, 2, Objective.Eliminate); g.BriefLines = null; g.CalloutText = null; g.SquadConcealed = false; g.BannerTimer = 0; Display.AutoCam = false;
            foreach (var e in g.Enemies.Skip(1)) e.Alive = false; var far = g.Enemies[0]; far.Alert = AlertLevel.Unaware; g.StagePut(far, g.Grid.W - 1, g.Grid.H - 1); View3D.Observe(g); Wait(3);
            var u = g.Players[0]; g.SelectUnit(u); u.ActionsLeft = 2; g.RecomputeMoveCost();
            var near = new List<(int x, int y)>(); for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) if (g.MoveCost[x, y] is > 0 && g.MoveCost[x, y] <= u.MoveBudget && g.UnitAt(x, y) == null) near.Add((x, y));
            foreach (var first in near.OrderByDescending(t => g.MoveCost[t.x, t.y])) foreach (var then in near)
                if (Util.ChebyDist(first.x, first.y, then.x, then.y) is >= 2 and <= 3 && g.Grid.CostMap(first.x, first.y, null, out _, 99)[then.x, then.y] <= 4 && Spot(then) is { } p) return (u, first, then, p);
            return default;
        }
        try
        {
            Vision.Enabled = false; Cfg.SetBoard(18, 11, 64);
            // ── a click while walking ──
            var (u, first, then, click) = Stage(); Must(u != null, "no stage"); if (u == null) return "AHEADTEST: FAIL - no stage";
            Go(u, first); Wait(24); Must(g._anims.Count > 0, "the walk is over too soon to test"); Frame(at: click, click: MouseButton.Left); Quiet(); Quiet();
            Must((u.X, u.Y) == then, $"a click while walking is lost: at {u.X},{u.Y}, not {then}");
            // ── a double click is one order; a right click takes back what was kept ──
            (u, first, then, click) = Stage(); Frame(at: click, click: MouseButton.Left); Wait(0); bool went = g._anims.Count > 0; Frame(at: click); Frame(at: click, click: MouseButton.Left);
            Must(went && !g.OrderKept, "the second half of a double click is kept as an order"); Quiet();
            (u, first, then, click) = Stage(); Go(u, first); Wait(24); Frame(at: click, click: MouseButton.Left); bool kept = g.OrderKept; Frame(click: MouseButton.Right); Quiet(); Quiet();
            Must(kept && (u.X, u.Y) == first, "a right click does not take back what was kept");
            // ── news: somebody hurt, a hostile awake ──
            (u, first, then, click) = Stage(); Go(u, first); Wait(24); Frame(at: click, click: MouseButton.Left); kept = g.OrderKept; g.Players[1].Hp--; Quiet(); Quiet();
            Must(kept && (u.X, u.Y) == first, "the order is carried out though somebody was hurt first");
            (u, first, then, click) = Stage(); Go(u, first); Wait(24); Frame(at: click, click: MouseButton.Left); kept = g.OrderKept; g.Enemies[1].Alive = true; Quiet(); Quiet();
            Must(kept && (u.X, u.Y) == first, "the order is carried out though a hostile turned up first");
            // ── a key; and for somebody else than the one in hand it is no order ──
            (u, first, then, click) = Stage(); Go(u, first); Wait(24); Frame(KeyboardKey.Two); Quiet(); Quiet(); Must(g.Armed("watch"), "[2] while walking is lost");
            (u, first, then, click) = Stage(); Go(u, first); Wait(24); Frame(KeyboardKey.Two); var other = g.Players.First(p => p != u && !p.IsVip); g.SelectUnit(other); Quiet(); Quiet();
            Must(!g.Targeting, "[2] goes to somebody it was not meant for");
            // ── two that belong together ──
            Vector2 Chip(Unit p) { Wait(2); Hud.RosterChips.Clear(); var r = new Rectangle(8, 300, 130, 50); Hud.RosterChips.Add((r, p)); return new(60, 320); }
            (u, first, then, click) = Stage(); other = g.Players.First(p => p != u && !p.IsVip && p.CanAct); var chip = Chip(other); Go(u, first); Wait(24); Frame(at: chip, click: MouseButton.Left); Wait(2); Frame(KeyboardKey.Two); Quiet(); Quiet(); Quiet();
            Must(g.Selected == other && g.Armed("watch"), "the next soldier's card and [2] while walking: one of the two is lost");
            (u, first, then, click) = Stage(); other = g.Players.First(p => p != u && !p.IsVip && p.CanAct); chip = Chip(other); Go(u, first); Wait(24); Frame(at: chip, click: MouseButton.Left); Frame(KeyboardKey.Two); g.Enemies[1].Alive = true; g.LastRefusal = null; Quiet(); Quiet(); Quiet();
            Must(g.Selected == other, "choosing a soldier is dropped because a hostile turned up"); Must(!g.Targeting && g.LastRefusal?.Contains("HOSTILE SEEN") == true, $"what was to come after it is not dropped with a word: '{g.LastRefusal}'");
            (u, first, then, click) = Stage(); Go(u, first); Wait(24); Frame(KeyboardKey.Two); Wait(2); Frame(KeyboardKey.Two); Quiet(); Quiet(); Quiet(); Must(u.OnOverwatch, "[2] [2] while walking is half carried out");
            (u, first, then, click) = Stage(); u.Grenades = 1; Go(u, first); Wait(24); Frame(KeyboardKey.Four); Wait(2); Frame(at: click, click: MouseButton.Left); Quiet(); Quiet(); Quiet(); Quiet();
            Must((u.X, u.Y) == first && u.Grenades == 0, $"[4] and the square while walking: at {u.X},{u.Y}, {u.Grenades} frags");
            (u, first, then, click) = Stage(); u.Grenades = 0; Go(u, first); Wait(24); Frame(KeyboardKey.Four); Wait(2); Frame(at: click, click: MouseButton.Left); Quiet(); Quiet(); Quiet();
            Must((u.X, u.Y) == first, "[4] is refused, and the click on the square becomes a walk");
            (u, first, then, click) = Stage(); Go(u, first); Wait(24); Frame(KeyboardKey.Two); Wait(2); Frame(KeyboardKey.Three); Quiet(); Quiet(); Quiet(); Must(!g.Targeting && Asks(HunkerAsk(u)), "another order does not take the place of the first");
            // ── it hurries what plays ──
            (u, first, then, click) = Stage(); Go(u, first); int slow = Quiet(); (u, first, then, click) = Stage(); Go(u, first); Wait(22); Frame(KeyboardKey.Tab); int fast = 23; while (fast < 900 && g._anims.Count > 0) { Frame(); fast++; }
            Must(fast < slow - 6, $"what plays is not hurried for the order after it: {fast} frames, {slow} without one");
            // ── Escape during the freeze of a blow ──
            g.HitStop = 0.2f; Frame(KeyboardKey.Escape); Must(g.Paused, "Escape is lost in the freeze of a blow"); g.Paused = false; g.HitStop = 0f;

            // ── the hostiles' turn: the same deeds and dice, in less time ──
            (int frames, string did) Turn(bool swift, bool hurry, bool bot)
            {
                var s0 = Swift; Swift = swift; Vision.Enabled = true; Util.Reseed(4242);
                try
                {
                    g = StageBoard(91, 4, Objective.Eliminate, 4); g.BriefLines = null; g.CalloutText = null; g.SquadConcealed = false; g.AutoPlay = bot; foreach (var p in g.Players) p.Hp = p.MaxHp = 60;
                    foreach (var e in g.Enemies) { e.Alert = AlertLevel.Alert; e.Mobility = 4; } g.BannerTimer = 0; View3D.Observe(g); Wait(5); Util.Reseed(777); g.EndPlayerTurn();
                    int n = 0; for (; n < 7200 && g.Phase == Phase.EnemyTurn; n++) Frame(held: hurry ? KeyboardKey.Space : null);
                    return (n, string.Join(" ", g.Players.Concat(g.Enemies).Select(q => $"{q.X},{q.Y},{q.Hp},{q.Ammo},{q.Alive},{q.OnOverwatch},{q.Hunkered}")) + " " + Util.Rng.Next(1 << 30));
                }
                finally { Swift = s0; g.AutoPlay = false; Vision.Enabled = false; }
            }
            var plain = Turn(false, false, false); var now = Turn(Swift, false, false); var pressed = Turn(Swift, true, false);
            Must(plain.did == now.did && plain.did == pressed.did, $"the hostiles do something else when hurried:\n{plain.did}\n{now.did}\n{pressed.did}");
            Must(now.frames < plain.frames - 60, $"hostiles nobody sees take their time: {now.frames} frames, {plain.frames} before"); Must(pressed.frames < now.frames * 0.55f, $"SPACE does not hurry the hostiles: {pressed.frames} frames, {now.frames} without");
            var (b0, b1) = (Turn(false, false, true), Turn(true, true, true)); Must(b0 == b1, $"the autopilot's turn has changed: {b0.frames} frames, {b1.frames}");
            string told = $"turn of the hostiles {plain.frames} frames before, {now.frames} now, {pressed.frames} with SPACE held; a walk of {slow} frames ends after {fast}";
            return fails.Count == 0 ? "AHEADTEST: PASS - " + told : "AHEADTEST: FAIL - " + string.Join("\n  ", fails) + "\n  " + told;
        }
        finally { Inp.Feed = feed0; Inp.Late = null; Hud.MousePin = pin0; (Display.AutoCam, Vision.Enabled) = (cam0, en0); Cfg.SetBoard(w0, h0, t0); }
    }
}
