using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_UNSEENTEST=1: somebody nobody sees shoots at the squad (View3D.Unseen.cs).
    /// (a) the mark says who was shot at, from which side, the gun and about how far; the log says the gun and not the name. (b) two shooters on one line, tiles
    /// apart, leave the same mark. (c) nothing is drawn within three tiles of the shooter. (d) one in sight has a name, a muzzle and no mark. (e) the mark lasts
    /// through the squad's next turn, goes when the shooter is seen or its place is looked at, stays when who it hit has fallen, and does not tell of a death nobody saw. (f) smoke is advised by those who have some.
    public static string UnseenSelfTest()
    {
        var fails = new List<string>(); void Must(bool ok, string what) { if (!ok) fails.Add(what); }
        var (w0, h0, t0, scan0) = (Cfg.GridW, Cfg.GridH, Cfg.Tile, Vision.Enabled); int shots = 0;
        try
        {
            Vision.Enabled = true;
            (Game g, Unit at, Unit by) Stage(int x, int y, WeaponKind gun)
            {
                var g = FixStage(48, 28, Objective.Eliminate, 77, 4); var gr = g.Grid; for (int i = 0; i < gr.W; i++) for (int j = 0; j < gr.H; j++) gr.Tiles[i, j] = TileType.Floor;
                gr.ClearEdges(); g.SquadConcealed = false; var at = g.Players.First(p => !p.IsVip); var by = g.Enemies[0];
                g.Players.RemoveAll(p => p != at); g.Enemies.RemoveAll(e => e != by); (at.X, at.Y) = (6, 14); at.SyncPos(); at.Weapon = Weapon.Make(WeaponKind.Smg);
                (by.X, by.Y) = (x, y); by.SyncPos(); by.Weapon = Weapon.Make(gun); Vision.Reset(gr); View3D.Observe(g); g.Fx.Particles.Clear(); g.Fx.Lights.Clear(); Stats.ClearLog(); return (g, at, by);
            }
            void Fire(Game g, Unit by, Unit at)
            {
                var a = new ShotAnim(by, at, new ShotResult { Hit = true, Damage = 1, Odds = Combat.ComputeOdds(g.Grid, by, at) }); a.OnStart(g); a.Update(g, 0.2f); shots++;
            }

            // ── (a), (c) ──
            foreach (var (x, y, gun, word) in new[] { (22, 14, WeaponKind.Sniper, "UNSEEN SNIPER, 15+ TILES"), (18, 14, WeaponKind.Rifle, "UNSEEN RIFLE, 10+ TILES"), (16, 24, WeaponKind.Lmg, "UNSEEN LMG, 10+ TILES"), (17, 5, WeaponKind.Shotgun, "UNSEEN SHOTGUN, 10+ TILES"), (6, 25, WeaponKind.Smg, "UNSEEN SMG, 10+ TILES") })
            {
                var (g, at, by) = Stage(x, y, gun); string where = $"(a) {gun} at {x},{y}"; Must(!Vision.Shows(by), $"{where}: in sight, nothing to test"); Fire(g, by, at);
                var l = View3D.ShotMarks(g); if (l.Count != 1) { fails.Add($"{where}: {l.Count} marks"); continue; }
                var m = l[0]; Must(m.At == at && (m.X, m.Y) == (at.X, at.Y) && Vector2.Distance(m.To, Vector2.Normalize(new Vector2(x - at.X, y - at.Y))) < 0.02f, $"{where}: points {m.To} from {m.X},{m.Y}");
                Must(View3D.ShotWord(m) == word.Replace(",", $" ON {at.Name},"), $"{where}: '{View3D.ShotWord(m)}', not '{word}'");
                string log = Stats.CombatLog.Count > 0 ? Stats.CombatLog[^1].Text : ""; Must(log.StartsWith($"UNSEEN {View3D.GunHeard(by)} > {at.Name}") && !log.Contains(by.Name) && !log.Contains(by.Cls), $"{where}: the log says '{log}'");
                float Off(Vector2 p) => Vector2.Distance(p, by.Pos) / Cfg.Tile; var drawn = g.Fx.Particles.Select(p => p.Pos).Concat(g.Fx.Lights.Select(p => p.Pos)).ToList();
                Must(drawn.Count > 0 && drawn.All(p => Off(p) > 3f), $"(c) {gun} at {x},{y}: {drawn.Count(p => Off(p) <= 3f)} of {drawn.Count} effects within three tiles of a shooter nobody sees");
            }

            // ── (b) ──
            {
                var seen = new HashSet<string>(); foreach (int x in new[] { 22, 24, 26 }) { var (g, at, by) = Stage(x, 14, WeaponKind.Sniper); Fire(g, by, at); var m = View3D.ShotMarks(g).Single(); seen.Add($"{View3D.ShotWord(m)}|{m.To}|{m.X},{m.Y}"); }
                Must(seen.Count == 1, $"(b) the mark tells tiles on one line apart: {string.Join("  ", seen)}");
            }

            // ── (d) ──
            {
                var (g, at, by) = Stage(12, 14, WeaponKind.Rifle); Must(Vision.Shows(by), "(d) not in sight"); Fire(g, by, at);
                Must(View3D.ShotMarks(g).Count == 0 && Stats.CombatLog[^1].Text.StartsWith(by.Name) && g.Fx.Particles.Any(p => Vector2.Distance(p.Pos, by.Pos) < Cfg.Tile), $"(d) one in sight: {View3D.ShotMarks(g).Count} marks, '{Stats.CombatLog[^1].Text}'");
            }

            // ── (e) ──
            foreach (string how in new[] { "waits", "seen", "looked", "dead", "victim" })
            {
                var (g, at, by) = Stage(22, 14, WeaponKind.Sniper); Fire(g, by, at); g._turnCount++; Must(View3D.ShotMarks(g).Count == 1, $"(e) {how}: gone before the squad's turn");
                if (how == "waits") g._turnCount++; else if (how == "dead") by.Alive = false; else if (how == "victim") at.Alive = false;
                else { if (how == "looked") { (by.X, by.Y) = (40, 14); by.SyncPos(); } (at.X, at.Y) = (16, 14); at.SyncPos(); }
                View3D.Observe(g); int n = View3D.ShotMarks(g).Count; Must(n == (how is "dead" or "victim" ? 1 : 0), $"(e) {how}: {n} marks");
            }

            // ── (f) ──
            {
                var (g, at, _) = Stage(22, 14, WeaponKind.Sniper); at.UtilGear[1] = UpId.None; at.Cls = "RANGER"; at.Rank = Gear.UtilRank; at.RefillItems();
                Must(at.UtilityIn(1) == ItemKind.Smoke && View3D.ShotAnswer(g).Contains("SMOKE"), $"(f) with smoke: '{View3D.ShotAnswer(g)}'"); at.ItemCharge = 0; Must(!View3D.ShotAnswer(g).Contains("SMOKE"), "(f) smoke is advised to a squad that has none");
            }
        }
        catch (Exception e) { fails.Add(e.ToString()); }
        finally { Vision.Enabled = scan0; Vision.Contacts.Clear(); Stats.ClearLog(); Cfg.SetBoard(w0, h0, t0); }
        return fails.Count == 0 ? $"UNSEENTEST: PASS [{shots} shots]" : "UNSEENTEST: FAIL\n  " + string.Join("\n  ", fails);
    }
}
