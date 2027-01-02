using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_BLOWTEST: from hiding, every order that strikes finds those it is aimed at where the preview showed them, and who survives runs afterwards.
    /// Each leg is played with the rule and without; without it at least one hostile has to be gone, or the stage shows nothing.
    public static string BlowSelfTest()
    {
        var fails = new List<string>(); void Is(bool ok, string what) { if (!ok && fails.Count < 14) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool blow0 = BlowFirst, vis0 = Vision.Enabled; string sum = "";
        static void Put(Unit u, int x, int y) { u.X = x; u.Y = y; u.SyncPos(); }
        try
        {
            Vision.Enabled = false;
            Game Open(string cls)
            {
                var g = FixStage(42, 26, Objective.Hack, 77, 4); g.Grid = new Grid(); g.CachePresent = false; g.SquadConcealed = true; g.Secondary = SecondaryKind.None;
                g.Players.RemoveRange(1, g.Players.Count - 1); g.Enemies.RemoveRange(3, g.Enemies.Count - 3);
                var u = g.Players[0]; Put(u, 10, 10); u.Cls = cls; u.IsVip = false; u.ActionsLeft = 2; u.Ammo = 4; u.Grenades = 1; u.Statuses.Clear(); u.Weapon = Weapon.Make(WeaponKind.Rifle); u.Aim = 95; g.Selected = u;
                int i = 0; foreach (var e in g.Enemies) { (e.Alive, e.Cls, e.Hp, e.MaxHp, e.Ammo, e.Alert, e.PodId, e.Mobility, e.Armor, e.Answer) = (true, "GRUNT", 30, 30, 4, AlertLevel.Unaware, 5, 6, 0, AnswerKind.None); e.Statuses.Clear(); Put(e, 15, 9 + i++); }
                g.Grid.Tiles[19, 9] = g.Grid.Tiles[19, 11] = g.Grid.Tiles[15, 14] = g.Grid.Tiles[14, 6] = TileType.HighCover;      // somewhere to run to
                return g;
            }
            // plays the order out; `still`: how many of those it is aimed at stood on their tile when it landed
            void Leg(string what, string cls, Action<Game> order, Func<Game, Unit, bool> struck, int want, bool run = true)
            {
                int[] got = new int[2];
                foreach (bool on in new[] { true, false })
                {
                    BlowFirst = on && blow0; Util.Reseed(5); Stats.CombatLog.Clear(); var g = Open(cls); var was = g.Enemies.Select(e => (e.X, e.Y)).ToList(); var hit = new HashSet<Unit>();
                    order(g); if (g.SquadConcealed) { Is(false, $"{what}: the squad is still hidden"); break; }
                    Is(g.Enemies.All(e => e.Active), $"{what}: somebody in sight sleeps on");
                    for (int i = 0; i < 4000 && g._anims.Count > 0; i++) { g.Update(0.02f); foreach (var e in g.Enemies) if (!hit.Contains(e) && struck(g, e)) { hit.Add(e); if ((e.X, e.Y) == was[g.Enemies.IndexOf(e)]) got[on ? 0 : 1]++; } }
                    if (on) { Is(got[0] == want, $"{what}: {got[0]} of {want} struck where they stood"); if (run) Is(g.Enemies.Where((e, i) => e.Alive && (e.X, e.Y) != was[i]).Any(), $"{what}: nobody runs afterwards"); if (run) Is(Stats.CombatLog.Count(l => l.Text == StartledSays) == 1, $"{what}: {Stats.CombatLog.Count(l => l.Text == StartledSays)} words on why they move in the squad's turn"); }
                    Is(g._startled.Count == 0 && g._blows == 0, $"{what}: something is left over");
                }
                sum += $"{what} {got[0]}/{got[1]}, "; Is(got[1] < want, $"{what}: also without the rule, so the stage is vacuous");
            }
            Leg("frag", "ASSAULT", g => g.IssueGrenade(15, 10), (_, e) => e.Hp < 30, 3);
            Leg("flash", "ASSAULT", g => { var u = g.Selected; u.UtilGear[1] = UpId.Flash; u.ItemSlot = 1; u.ItemCharge = 1; g.IssueItem(15, 10); }, (_, e) => e.HasStatus(StatusKind.Disoriented), 3);
            Leg("incendiary", "ASSAULT", g => { var u = g.Selected; u.UtilGear[1] = UpId.Incendiary; u.ItemSlot = 1; u.ItemCharge = 1; g.IssueItem(15, 10); }, (_, e) => e.HasStatus(StatusKind.Burning), 3);
            Leg("barrel", "ASSAULT", g => { g.Grid.Tiles[16, 10] = TileType.HighCover; g.Grid.Barrel[16, 10] = true; g.IssueShootBarrel(16, 10); }, (_, e) => e.Hp < 30, 3);
            Leg("shot", "ASSAULT", g => g.IssueShoot(g.Enemies[1]), (g, e) => g.ActiveAnim is ShotAnim s && s.D == e, 1);
            Leg("sweep", "GUNNER", g => { g.Selected.Ups.Add(UpId.Sweep); g.IssueSweep(g.Selected, 1, 0); }, (g, e) => g.ActiveAnim is ShotAnim s && s.D == e, 3);
            // a grapple: one tile toward the soldier from where it stood, and not from where it had run to
            foreach (bool on in new[] { true, false })
            {
                BlowFirst = on && blow0; var g = Open("ASSAULT"); var e = g.Enemies[1]; Put(e, 12, 10); g.IssueGrapple(g.Selected, e); (int, int) to = (-1, -1);
                for (int i = 0; i < 4000 && g._anims.Count > 0; i++) { var a = g._anims[0]; g.Update(0.02f); if (a is ShoveAnim && to == (-1, -1) && (g._anims.Count == 0 || g._anims[0] != a)) to = (e.X, e.Y); }
                if (on) Is(to == (11, 10), $"grapple: it ends up at {to}"); else Is(to != (11, 10), "grapple: also without the rule");
            }
            BlowFirst = blow0;
            // a blast that kills the last hostile: nobody is left to run and nothing waits in the queue
            {
                var g = Open("ASSAULT"); foreach (var e in g.Enemies) e.Hp = 1; g.IssueGrenade(15, 10); for (int i = 0; i < 4000 && g._anims.Count > 0; i++) g.Update(0.02f);
                Is(g.AliveEnemies().Count == 0 && g._anims.Count == 0 && g._startled.Count == 0, $"the last hostile: {g.AliveEnemies().Count} left, {g._anims.Count} in the queue");
            }
            // SUPPRESSOR: a pod that has not placed the shot neither wakes nor runs
            {
                var g = Open("ASSAULT"); g.Enemies[2].PodId = 6; g.Selected.InstallMod(WeaponMod.Suppressor); g.IssueShoot(g.Enemies[0]); Is(g.Enemies[0].Active && !g.Enemies[2].Active, "suppressor: the wrong pods are awake");
                foreach (var a in g._anims.ToList()) if (a is VerbAnim) a.OnStart(g); Is(!g.HasQueuedStep(g.Enemies[2], null), "suppressor: the other pod runs");
            }
        }
        finally { BlowFirst = blow0; Vision.Enabled = vis0; Cfg.SetBoard(w0, h0, t0); Combat.EndMission(null); Util.Reseed(0); }
        return fails.Count == 0 ? $"BLOWTEST: PASS (struck where they stood, with the rule/without: {sum.TrimEnd(',', ' ')})" : $"BLOWTEST: FAIL {string.Join(" | ", fails)} ({sum})";
    }

    /// SIGHTLINE_ORDERTEST: (a) the captive stays where the player puts it and follows once the squad has gone on, (b) a march does not free it in passing, (c) SWIFT
    /// is reckoned from the board, (d) somebody down on the stair between two floors can be lifted from either side.
    public static string OrderSelfTest()
    {
        var fails = new List<string>(); void Is(bool ok, string what) { if (!ok && fails.Count < 14) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile, tower0 = Storeys.Tower; bool hold0 = LeashHold, pass0 = MarchPasses, swift0 = SwiftFits, vis0 = Vision.Enabled, curve0 = BoardCurve; string sum = "";
        static void Put(Unit u, int x, int y) { u.X = x; u.Y = y; u.SyncPos(); }
        static void Look(Game g) { Vision.Stamp = g._turnCount; Vision.Refresh(g.Grid, g.Players); g.RefreshContacts(); }
        static void Drain(Game g) { for (int i = 0; i < 4000 && g._anims.Count > 0; i++) { var a = g._anims[0]; a.OnStart(g); for (int k = 0; k < 300 && !a.Update(g, 0.05f); k++) { } if (g._anims.Count > 0 && g._anims[0] == a) g._anims.RemoveAt(0); } }
        Game Open(bool caged)
        {
            var g = FixStage(42, 26, Objective.Rescue, 77, 4); g.Grid = new Grid(); g.Enemies.RemoveRange(1, g.Enemies.Count - 1); g.SquadConcealed = false; g.CaptiveLocked = caged; g.CachePresent = false; g.Vip.Mobility = 6; g.Vip.ActionsLeft = 2;
            g.EvacZone.Clear(); for (int y = 0; y < 4; y++) { g.EvacZone.Add((40, y)); g.EvacZone.Add((41, y)); }
            Vision.Reset(g.Grid); for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) Vision.Tile[x, y] = Vision.Remembered;
            var foe = g.Enemies[0]; (foe.Alive, foe.Alert, foe.PodId) = (true, AlertLevel.Unaware, 5); Put(foe, 1, 1); g.Grid.Tiles[2, 1] = g.Grid.Tiles[1, 2] = g.Grid.Tiles[2, 2] = g.Grid.Tiles[1, 0] = g.Grid.Tiles[2, 0] = g.Grid.Tiles[0, 0] = g.Grid.Tiles[0, 1] = g.Grid.Tiles[0, 2] = TileType.HighCover;
            int i = 0; foreach (var p in g.Players.Where(p => !p.IsVip)) { Put(p, 20, 10 + i++); p.ActionsLeft = 2; }
            Put(g.Vip, 17, 11); Look(g); return g;
        }
        (int x, int y) Turn(Game g) { Look(g); g.LeashVip(); Drain(g); g.Vip.ActionsLeft = 2; return (g.Vip.X, g.Vip.Y); }
        void Send(Game g, int x, int y) { g.Selected = g.Vip; g.SquadPicked = false; g.RecomputeMoveCost(); g.BoardAct(x, y); Drain(g); }
        try
        {
            Vision.Enabled = true; Storeys.Tower = 0;
            // ── (a) pulled back by hand, the soldiers ahead of it
            foreach (bool on in new[] { true, false })
            {
                LeashHold = on && hold0; var g = Open(false); Send(g, 14, 11); Is((g.Vip.X, g.Vip.Y) == (14, 11), "(a) the order was not carried out");
                int stood = 0; for (int t = 0; t < 5 && Turn(g) == (14, 11); t++) stood++;
                if (!on) { Is(stood == 0, "(a) also without the rule, so the stage is vacuous"); continue; }
                Is(stood == 5, $"(a) it stood where it was put for {stood} of 5 turns"); Is(g.VipWaits, "(a) it waits and does not say so");
                // the squad goes on, a stretch a turn: it comes, and is never more than a turn and a half behind
                int far = 0; for (int t = 1; t <= 6; t++) { int i = 0; foreach (var p in g.Players.Where(p => !p.IsVip)) Put(p, Math.Min(39, 20 + 4 * t), 5 + i++); Turn(g); far = Math.Max(far, g.NearestSoldier(g.Vip.X, g.Vip.Y)); }
                Is(!g.VipWaits && far <= 36 && g.NearestSoldier(g.Vip.X, g.Vip.Y) <= 24, $"(a) the squad went on: waiting {g.VipWaits}, {far} behind at most, {g.NearestSoldier(g.Vip.X, g.Vip.Y)} at the end");
                Is(Stats.CombatLog.Any(l => l.Text.Contains("waits until")) && Stats.CombatLog.Any(l => l.Text.Contains("follows the squad")), "(a) the log does not say what it does");
                // sent on ahead, alone and further than a move: it waits for the squad there too
                g = Open(false); Send(g, 24, 4); Send(g, 30, 4); var at = (g.Vip.X, g.Vip.Y); Is(Turn(g) == at && Turn(g) == at, "(a) sent ahead it comes back");
                // told to keep down it stays, and goes on staying
                g = Open(false); g.Selected = g.Vip; g.DoHunker(); g.Vip.Hunkered = false; Is(Turn(g) == (17, 11) && g.VipWaits, "(a) after a HUNKER it walks");
                // a refused order is none
                g = Open(false); g.Selected = g.Vip; g.RecomputeMoveCost(); g.BoardAct(1, 2); Is(!g.VipWaits, "(a) a refused order counts");
                // END TURN asks about nobody who comes by itself, but about one who waits, and where a hostile sees them
                g = Open(false); foreach (var p in g.Players) p.ActionsLeft = p.IsVip ? 2 : 0; Is(g.Idle == 0 && g.IdleNames == "", $"(a) all have acted, it follows, and END TURN asks about '{g.IdleNames}'"); g._vipStays = true; Is(g.Idle == 1 && g.IdleNames == g.Vip.Name, "(a) it waits, and END TURN does not ask"); g._vipStays = false;
                { var by = g.Enemies[0]; by.Alert = AlertLevel.Alert; Put(by, 17, 7); Look(g); Is(g.Spotted(by) && g.Grid.HasLineOfSight(17, 7, 17, 11) && g.Idle == 1, "(a) a hostile sees it, and END TURN does not ask"); }
                // a click on somebody spent hands the turn to nobody else
                g = Open(false); var (me, done) = (g.Players[0], g.Players[2]); foreach (var p in g.Players) p.ActionsLeft = p == done ? 0 : 2; g.Selected = me; (g.HoverX, g.HoverY) = (done.X, done.Y); g.BoardAct(done.X, done.Y);
                Is(g.Selected == me && g.LastRefusal == "NO ACTIONS LEFT" && Hud.SpentCard == done, $"(a) a click on somebody spent: {g.Selected?.Name} in hand, '{g.LastRefusal}'"); done.ActionsLeft = 1; g.BoardAct(done.X, done.Y); Is(g.Selected == done, "(a) a click on somebody who can act does not choose them");
                // the bots never order it
                g = Open(false); g.AutoPlay = true; g.Selected = g.Vip; g.DoHunker(); Is(!g.VipWaits && !g._vipSentOn, "(a) a bot's HUNKER is an order");
            }
            LeashHold = hold0;
            // ── (b) the captive beside the straight way, then in the only gap, then as the goal
            foreach (bool on in new[] { true, false })
            {
                MarchPasses = on && pass0; string Go(Game g, int x, int y, out bool freed)
                {
                    g.Selected = g.Players.First(p => !p.IsVip); g.SquadPicked = true; string line = null; g.HoverX = x; g.HoverY = y; g._plan = g.OrderFor(x, y, out _, out _); line = g.MarchLine(x, y);
                    g.MarchClick(x, y); for (int t = 0; t < 8 && g._orders.Count > 0 && g.CaptiveLocked; t++) { g._walkEnd = g._armedAt = -9; g._walkedTurn = -1; foreach (var p in g.Players) if (!p.IsVip) p.ActionsLeft = 2; foreach (var o in g._orders.Values) o.Acts = 2; g.RequestEndTurn(); for (int i = 0; i < 3000 && (i < 2 || g._anims.Count > 0 || g._walking || g.Phase == Phase.EnemyTurn); i++) { g.Update(0.05f); Look(g); } }
                    freed = !g.CaptiveLocked; return line ?? "";
                }
                var g = Open(true); Put(g.Vip, 26, 12); string by = Go(g, 34, 12, out bool free); Is(free != on, $"(b) past the captive, rule {on}: freed {free} ({by})");
                if (!on) continue; Is(g.Players.Where(p => !p.IsVip).All(p => p.X > 27), "(b) past the captive: they did not get there");
                g = Open(true); Put(g.Vip, 26, 12); for (int y = 0; y < g.Grid.H; y++) if (y != 12) g.Grid.Tiles[26, y] = TileType.HighCover; Put(g.Vip, 27, 13); string gap = Go(g, 34, 12, out free); Is(!free && gap.Contains("SHORT OF THE CAPTIVE") && g.Players.Any(p => !p.IsVip && p.X >= 23), $"(b) through the gap: freed {free}, '{gap}'");
                g = Open(true); Put(g.Vip, 30, 12); string to = Go(g, 29, 12, out free); Is(free && to.Contains("FREES THE CAPTIVE"), $"(b) to the captive: freed {free}, '{to}'");
            }
            MarchPasses = pass0;
            // ── (c) seven turns stay seven where that is enough; a tower and a long walk get more, and the draw is the same
            BoardCurve = true; var seen = new SortedDictionary<string, (int n, int sum)>();
            foreach (int floors in new[] { 0, 6 }) foreach (var obj in new[] { Objective.Eliminate, Objective.Hack, Objective.Sabotage, Objective.Steal, Objective.Rescue, Objective.Decapitate }) for (int seed = 0; seed < 6; seed++)
            {
                Storeys.Tower = floors; SwiftFits = swift0; var g = StageBoard(9500 + seed, 5, obj); var draw = (g.Secondary, Util.Rng.Next()); SwiftFits = false; var old = StageBoard(9500 + seed, 5, obj);
                Is(old.SwiftTurns == SwiftBase && draw == (old.Secondary, Util.Rng.Next()), $"(c) {obj} x{floors} seed {seed}: the bonus moves the draws"); Is(g.SwiftTurns is >= SwiftBase and < 30, $"(c) {obj} x{floors} seed {seed}: {g.SwiftTurns} turns");
                string key = $"{obj}{(floors > 0 ? " tower" : "")}"; var s = seen.GetValueOrDefault(key); seen[key] = (s.n + 1, s.sum + g.SwiftTurns);
            }
            SwiftFits = swift0; Is(seen["Steal tower"].sum > seen["Steal"].sum && seen["Steal tower"].sum >= 11 * seen["Steal tower"].n, "(c) a tower asks for the speed of a flat board");
            sum = string.Join(", ", seen.Select(s => $"{s.Key} {s.Value.sum / (float)s.Value.n:0.0}"));
            // ── (d) down on the stair, the one way every floor has. From the foot of a ladder nobody reaches its head: there the stair is the way round
            int ways = 0;
            for (int seed = 0; seed < 8; seed++)
            {
                Storeys.Tower = 6; var g = StageBoard(9700 + seed, 6, Objective.Steal); var u = g.Players[0]; var hurt = g.Players[1]; foreach (var e in g.Enemies) { e.Alive = false; e.Hp = 0; } foreach (var p in g.Players.Skip(2)) p.Alive = false;
                (hurt.Downed, hurt.Stabilized, hurt.Hp) = (true, true, 0); u.ActionsLeft = 2;
                foreach (var main in g.Sites) foreach (var s in main.Floors.Where(s => s.Upper != null))
                    foreach (var d in s.Upper.Doors.Where(d => (d.ox, d.oy) == s.High)) foreach (var t in new[] { (d.x, d.y), (d.ox, d.oy) })
                    {
                        Put(hurt, t.Item1, t.Item2); ways++;
                        foreach (var (from, side) in new[] { ((d.x, d.y), "above"), ((d.ox, d.oy), "below") })
                        {
                            // from the tiles round the way on that side, whoever is there can stand beside the body
                            int f = g.Grid.FloorAt(from.Item1); bool ok = false;
                            for (int x = 0; x < g.Grid.AW && !ok; x++) for (int y = Math.Max(0, t.Item2 - 1); y <= Math.Min(g.Grid.H - 1, t.Item2 + 1) && !ok; y++)
                                if (g.Grid.InBounds(x, y) && g.Grid.FloorAt(x) == f && (x, y) != t && g.Grid.IsFloor(x, y) && g.Grid.Near(x, y, t.Item1, t.Item2, 1)) { Put(u, x, y); ok = g.TendTarget(u) == hurt; }
                            Is(ok, $"(d) seed {9700 + seed}: down at {t}, nobody {side} can lift them");
                        }
                    }
            }
            Is(ways >= 60, $"(d) {ways} places looked at"); sum += $"; {ways} ends of stairs";
        }
        finally { LeashHold = hold0; MarchPasses = pass0; SwiftFits = swift0; Vision.Enabled = vis0; BoardCurve = curve0; Storeys.Tower = tower0; Cfg.SetBoard(w0, h0, t0); Combat.EndMission(null); Util.Reseed(0); }
        return fails.Count == 0 ? $"ORDERTEST: PASS ({sum})" : $"ORDERTEST: FAIL {string.Join(" | ", fails)} ({sum})";
    }
}
