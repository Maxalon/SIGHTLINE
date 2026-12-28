using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_LEASHTEST: the captive that follows by itself (src/Game.Leash.cs). Staged: beside a SIEGE, across a RAIDER's lane, first onto the pad; each
    /// goes wrong without the rule. It uses only what the squad knows, a HUNKER holds it, and it never waits for ever. Then seeded boards, on and off.
    public static string LeashSelfTest()
    {
        var fails = new List<string>(); void Is(bool ok, string what) { if (!ok && fails.Count < 14) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile, tower0 = Storeys.Tower; bool safe0 = LeashSafe, vis0 = Vision.Enabled, curve0 = BoardCurve; string sum = "";
        static void Put(Unit u, int x, int y) { u.X = x; u.Y = y; u.SyncPos(); }
        static void Look(Game g) { Vision.Stamp = g._turnCount; Vision.Refresh(g.Grid, g.Players); g.RefreshContacts(); }
        static void Drain(Game g) { for (int i = 0; i < 4000 && g._anims.Count > 0; i++) { var a = g._anims[0]; a.OnStart(g); for (int k = 0; k < 300 && !a.Update(g, 0.05f); k++) { } if (g._anims.Count > 0 && g._anims[0] == a) g._anims.RemoveAt(0); } }
        Game Open()
        {
            var g = FixStage(42, 26, Objective.Rescue, 77, 4); g.Grid = new Grid(); g.Enemies.RemoveRange(1, g.Enemies.Count - 1); g.SquadConcealed = false; g.CaptiveLocked = false; g.CachePresent = false; g.Vip.Mobility = 6;
            g.EvacZone.Clear(); for (int y = 0; y < 4; y++) { g.EvacZone.Add((40, y)); g.EvacZone.Add((41, y)); }
            Vision.Reset(g.Grid); for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) Vision.Tile[x, y] = Vision.Remembered;
            var foe = g.Enemies[0]; (foe.Alive, foe.Hp, foe.MaxHp, foe.Ammo, foe.Alert) = (true, 9, 9, 4, AlertLevel.Alert); foe.Statuses.Clear(); Put(foe, 1, 25);
            int i = 0; foreach (var p in g.Players) { Put(p, 2 + 2 * i++, 24); p.ActionsLeft = 2; }
            return g;
        }
        static void Wall(Game g, int x, int y0, int y1) { for (int y = y0; y <= y1; y++) g.Grid.Tiles[x, y] = TileType.HighCover; }
        (int x, int y) Walk(Game g) { Look(g); g.LeashVip(); Drain(g); Look(g); return (g.Vip.X, g.Vip.Y); }
        bool InSight(Game g) => g.Enemies.Any(e => e.Active && g.Spotted(e) && g.Grid.CanSee(e.X, e.Y, g.Vip.X, g.Vip.Y));
        void Both(string what, Func<bool> right)
        {
            LeashSafe = safe0; Is(right(), what); LeashSafe = false; Is(!right(), $"{what}: also without the rule, so the stage is vacuous"); LeashSafe = safe0;
        }
        try
        {
            Vision.Enabled = true; Storeys.Tower = 0;
            // the room with an east door: a hostile stands outside beside it, the foremost soldier beyond. It used to stop between them
            Game Door(string cls)
            {
                var g = Open(); Wall(g, 24, 0, 11); Wall(g, 24, 13, 25); var e = g.Enemies[0]; e.Cls = cls; Put(e, 26, 14); Put(g.Players.First(p => !p.IsVip), 27, 11); Put(g.Vip, 20, 12); return g;
            }
            foreach (string cls in new[] { "SIEGE", "RAIDER" })
                Both($"beside a {cls}", () => { var g = Door(cls); Walk(g); return !InSight(g) && g.Vip.X < 25; });
            // from behind the only wall into the open, with one of them looking on
            Both("across a lane", () =>
            {
                var g = Open(); Wall(g, 11, 11, 13); var e = g.Enemies[0]; Put(e, 28, 12); Put(g.Players.First(p => !p.IsVip), 18, 12); Put(g.Vip, 10, 12); Walk(g);
                return !InSight(g);
            });
            // first onto the pad, then after a soldier
            Both("first onto the pad", () => { var g = Open(); Put(g.Players.First(p => !p.IsVip), 36, 4); Put(g.Vip, 37, 3); Walk(g); return !g.EvacZone.Contains((g.Vip.X, g.Vip.Y)); });
            { var g = Open(); Put(g.Players.First(p => !p.IsVip), 41, 0); Put(g.Vip, 37, 3); Walk(g); Is(g.EvacZone.Contains((g.Vip.X, g.Vip.Y)), "a soldier stands in the zone and it does not come in"); }
            // a hostile nobody sees changes nothing, wherever it stands, and neither does a watch it keeps
            {
                var ends = new HashSet<(int, int)>();
                foreach (var (hx, hy) in new[] { (1, 1), (35, 24), (20, 24), (30, 1) })
                {
                    var g = Open(); foreach (var p in g.Players) p.Weapon = Weapon.Make(WeaponKind.Smg); for (int x = 0; x < 42; x++) g.Grid.Tiles[x, 5] = g.Grid.Tiles[x, 19] = TileType.HighCover;
                    int i = 0; foreach (var p in g.Players.Where(p => !p.IsVip)) Put(p, 24, 10 + i++); Put(g.Vip, 12, 12); var e = g.Enemies[0]; Put(e, hx, hy); e.OnOverwatch = true; Look(g); if (g.Spotted(e)) { Is(false, $"the hidden hostile at {hx},{hy} is seen"); continue; }
                    ends.Add(Walk(g));
                }
                Is(ends.Count == 1 && ends.First() != (12, 12), $"where a hostile nobody sees stands moves the captive to {string.Join(" ", ends)}");
            }
            // it saw one go round the corner a moment ago
            { var g = Door("RAIDER"); Look(g); Is(g.Spotted(g.Enemies[0]), "the raider at the door is not seen"); g.LeashNote(); for (int x = 25; x < 42; x++) g.Grid.Tiles[x, 9] = TileType.HighCover; g.Grid.Tiles[25, 9] = TileType.Floor; Put(g.Players.First(p => !p.IsVip), 34, 3); Put(g.Enemies[0], 41, 25); Look(g); Is(!g.Spotted(g.Enemies[0]) && Vision.At(26, 14) != Vision.Visible, "the raider that left is still seen"); Walk(g); Is(g.Vip.X < 25, $"a raider went out of sight beside the door, and it walks through to {g.Vip.X},{g.Vip.Y}"); }
            // told to keep down it stays, for a player; the bots tuck it in every turn
            foreach (bool bot in new[] { false, true })
            {
                var g = Open(); Put(g.Players.First(p => !p.IsVip), 24, 12); Put(g.Vip, 12, 12); g.Enemies[0].Alert = AlertLevel.Unaware; g.Vip.Hunkered = true; g.AutoPlay = bot; Is((Walk(g) == (12, 12)) == !bot, $"hunkered, bot {bot}: it is at {g.Vip.X},{g.Vip.Y}");
            }
            // already seen: it steps back out of sight
            // more than a move behind it runs, close by it walks
            Both("left behind", () => { var g = Open(); g.Enemies[0].Alert = AlertLevel.Unaware; Put(g.Players.First(p => !p.IsVip), 24, 12); Put(g.Vip, 8, 12); Walk(g); return g.Vip.X is > 14 and < 24; });
            Both("caught in the open", () => { var g = Open(); Wall(g, 12, 11, 13); Put(g.Vip, 14, 12); Put(g.Enemies[0], 30, 12); Put(g.Players.First(p => !p.IsVip), 20, 20); Walk(g); return !InSight(g); });
            // nowhere is safe: it waits, not for ever, and it says so
            {
                var g = Open(); Put(g.Vip, 4, 12); Put(g.Players.First(p => !p.IsVip), 32, 12); Put(g.Enemies[0], 38, 20); Stats.CombatLog.Clear(); int stood = 0;
                for (int t = 0; t < 12 && Walk(g) == (4, 12); t++) stood++;
                Is(stood == 0, $"in the open under one pair of eyes, the squad far off, it stood still {stood} turns");
                g = Open(); Put(g.Vip, 4, 12); foreach (var p in g.Players.Where(p => !p.IsVip)) if (p.Y == 24) { Put(p, 9, 12); break; }
                Put(g.Enemies[0], 24, 20); stood = 0; for (int t = 0; t < 12 && Walk(g) == (4, 12); t++) stood++; Is(stood == LeashWaits, $"the squad a few steps off, it stood still {stood} turns"); Is(Stats.CombatLog.Any(l => l.Text.Contains("stays behind")), "it stays and nothing says so");
            }
            // seeded boards: a squad somewhere on the way out, the captive a move or two behind, and awake hostiles in front
            BoardCurve = true; int first1 = 0, open1 = 0;
            foreach (bool on in new[] { true, false })
            {
                LeashSafe = on && safe0; int walks = 0, seen = 0, first = 0, open = 0, stays = 0, n = 0;
                for (int seed = 0; seed < 60; seed++)
                {
                    var g = StageBoard(9000 + seed, 3 + seed % 6, Objective.Rescue); if (g.Vip == null || !g.CaptiveLocked) continue; g._anims.Clear(); g.Phase = Phase.PlayerTurn; g.CaptiveLocked = false; g.SquadConcealed = false; g.Vip.Mobility = 6; g.Vip.BeginTurn();
                    var z = g.EvacZone.First(); var from = g.Grid.CostMap(g.Vip.X, g.Vip.Y, (x, y) => g.Enemies.Any(e => (e.X, e.Y) == (x, y)), out var cf, 99999); var way = g.Grid.ReconstructPath(cf, g.Vip.X, g.Vip.Y, z.x, z.y); if (way.Count < 24) continue;
                    var free = way.Skip(6).Take(6).Where(t => !g.IsOccupiedByOther(t.x, t.y, null)).ToList(); int i = 0; foreach (var p in g.Players.Where(p => !p.IsVip)) if (i < free.Count) Put(p, free[free.Count - 1 - i].x, free[free.Count - 1 - i++].y);
                    foreach (var (e, k) in g.Enemies.Take(2).Select((e, k) => (e, k))) { var t = way[Math.Min(way.Count - 1, 14 + 2 * k)]; if (g.IsOccupiedByOther(t.x, t.y, e)) continue; Put(e, t.x, t.y); e.Alert = AlertLevel.Alert; }
                    n++; for (int x = 0; x < g.Grid.AW; x++) for (int y = 0; y < g.Grid.H; y++) Vision.Tile[x, y] = Vision.Remembered; Look(g);
                    int ox = g.Vip.X, oy = g.Vip.Y; var known = g.Enemies.Where(g.Spotted).ToList(); var awake = known.Where(e => e.Active).ToList(); Walk(g);
                    if ((g.Vip.X, g.Vip.Y) == (ox, oy)) { stays++; continue; }
                    if (Environment.GetEnvironmentVariable("SIGHTLINE_AILOG") == "1") Console.WriteLine($"LEASHLOG {on} seed {seed} {ox},{oy} > {g.Vip.X},{g.Vip.Y} men {string.Join(" ", g.Players.Where(p => !p.IsVip).Select(p => (p.X, p.Y)))} known {string.Join(" ", known.Select(e => (e.X, e.Y, e.Active, g.Grid.CanSee(e.X, e.Y, ox, oy), g.Grid.CanSee(e.X, e.Y, g.Vip.X, g.Vip.Y))))} waits {g._vipWaits}");
                    walks++; if (awake.Any(e => g.Grid.CanSee(e.X, e.Y, g.Vip.X, g.Vip.Y))) seen++; var men = g.Players.Where(p => p.Alive && !p.IsVip).ToList(); if (known.Any(e => Util.TileDist(g.Vip.X, g.Vip.Y, e.X, e.Y) < Util.TileDist(ox, oy, e.X, e.Y) && !men.Any(s => Util.TileDist(s.X, s.Y, e.X, e.Y) <= Util.TileDist(g.Vip.X, g.Vip.Y, e.X, e.Y)))) first++; if (g.SideCovers(g.Grid, g.Vip.X, g.Vip.Y) == 0) open++;
                }
                sum += $"{(on ? "with" : "; without")} the rule, {n} boards: {stays} stay, {walks} walk, {seen} into sight, {first} nearest to a hostile, {open} without cover"; if (on) (first1, open1) = (first, open);
                if (on) { Is(n >= 30 && walks >= n / 4, $"seeded: {walks} walks on {n} boards"); Is(seen == 0, $"seeded: {seen} of {walks} walk into sight"); } else Is(seen >= 5 && first1 <= first && open1 * 2 < open, $"seeded, without the rule {seen} into sight, {first} nearest to a hostile (with it {first1}), {open} without cover (with it {open1})");
            }
        }
        finally { LeashSafe = safe0; Vision.Enabled = vis0; BoardCurve = curve0; Storeys.Tower = tower0; Cfg.SetBoard(w0, h0, t0); Combat.EndMission(null); Util.Reseed(0); }
        return fails.Count == 0 ? $"LEASHTEST: PASS ({sum})" : $"LEASHTEST: FAIL {string.Join(" | ", fails)} ({sum})";
    }
}
