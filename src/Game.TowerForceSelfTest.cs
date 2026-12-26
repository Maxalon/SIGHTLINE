using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// The part of TOWERTEST about how the force plays the building (docs/TOWER.md §10): the PORTER with somebody in his sights
    /// shoots and leaves his wire alone, and who comes after a freed captive comes from below and at the pad in turn. Each
    /// against its own switch, and the number who come is the same.
    static string TowerForce(Action<string> fail)
    {
        var was = (Storeys.PorterShoots, Storeys.PadPursuit); bool act0 = Storeys.Act2; int rigs = 0, shots = 0, pads = 0, below = 0;
        try
        {
            Storeys.Act2 = false;
            for (int floors = 4; floors <= 6; floors++) for (int seed = 0; seed < 8; seed++)
            {
                Storeys.Tower = floors; int m = 3 + seed % 7; string at = $"force seed{seed} x{floors}";
                var g = StageBoard(seed * 100 + floors * 7000, m, Objective.Hack, seed % 3 * 4); var gr = g.Grid;
                if (g.Enemies.Find(e => e.Cls == "DOORMAN") is { } d)
                {
                    foreach (var e in g.Enemies) if (e != d) e.Alive = false;
                    d.Alert = AlertLevel.Alert; g.SquadConcealed = false; var u = g.Players.First(p => !p.IsVip); foreach (var p in g.Players) if (p != u) p.Alive = false;
                    int f = gr.FloorAt(d.X), tried = 0;
                    for (int x = 0; x < gr.AW && tried < 25; x++) for (int y = 0; y < gr.H; y++)
                    {
                        if (gr.FloorAt(x) != f || !gr.IsFloor(x, y) || Util.TileDist(x, y, d.X, d.Y) is < 2 or > 6 || !gr.CanSee(d.X, d.Y, x, y)) continue;
                        (u.X, u.Y) = (x, y); u.SyncPos(); g.EnemyObserve(); if (!g.Mind(d.PodId).InSight.Contains(u) || !g.CanTarget(d, u)) continue;
                        tried++;
                        Storeys.PorterShoots = false; if (g.PlanEnemy(d).Rig == null) continue;
                        rigs++; Storeys.PorterShoots = true; var plan = g.PlanEnemy(d);
                        if (plan.Rig != null) fail($"{at}: he sees somebody and goes to his wire"); if (plan.ShootTarget != null) shots++;
                    }
                    // nobody in his sights: the wire is his work, as before
                    g.Mind(d.PodId).InSight.Clear(); Storeys.PorterShoots = true; if (g.PorterFights(d)) fail($"{at}: he fights somebody he does not see");
                }

                g = StageBoard(seed * 100 + floors * 7000, m, Objective.Rescue, seed % 3 * 4); gr = g.Grid;
                if (g.Vip == null || g.EvacZone.Count == 0 || gr.FloorAt(g.Vip.X) != floors - 2) { fail($"{at}: no captive under the roof"); continue; }
                foreach (var p in g.Players.Where(p => !p.IsVip)) (p.X, p.Y) = (g.Vip.X, g.Vip.Y);      // the squad has come for the captive
                int cap = g.WithdrawalCap;
                for (int k = 0; k < cap; k++)
                {
                    g.WithdrawalSpawned = k; Storeys.PadPursuit = false; var old = g.WithdrawalTiles(); Storeys.PadPursuit = true; var now = g.WithdrawalTiles();
                    if (g.WithdrawalCap != cap) fail($"{at}: the switch changes how many come");
                    if (old.Any(t => gr.FloorAt(t.x) >= floors - 2)) fail($"{at}: the switch does not bring back who comes from below");
                    bool pad = now.Count > 0 && now.All(t => gr.FloorAt(t.x) == floors - 1);
                    if (k % 2 == 0) { below++; if (!now.SequenceEqual(old)) fail($"{at}: number {k + 1} does not come from below"); continue; }
                    if (!pad) { fail($"{at}: number {k + 1} does not come at the pad"); continue; }
                    pads++;
                    if (now.Any(t => !gr.IsFloor(t.x, t.y) || g.SquadSeesTile(t.x, t.y) || g.EvacZone.Any(z => Util.ChebyDist(z.x, z.y, t.x, t.y) < WithdrawalStandoff))) fail($"{at}: somebody lands in sight, in something or on the pad");
                }
                // for real: a pair at heat 4 comes from both sides at once
                Storeys.PadPursuit = true; g.WithdrawalSpawned = 0; g.CaptiveLocked = false; int n0 = g.Enemies.Count; for (int k = 0; k < 12 && g.WithdrawalSpawned < cap; k++) g.MaybeWithdrawalTrickle();
                var came = g.Enemies.Skip(n0).Select(e => gr.FloorAt(e.X)).ToList(); int room = Math.Max(0, 12 - n0);
                if (came.Count != g.WithdrawalSpawned || came.Count > cap || came.Count < Math.Min(cap, room)) fail($"{at}: {came.Count} came, {cap} should");
                for (int k = 0; k < came.Count; k++) if (came[k] == floors - 1 != (k % 2 == 1)) fail($"{at}: number {k + 1} came on floor {came[k]}");
            }
            // a floor may be dealt to two pods, and nobody is seated on somebody else
            Storeys.Tower = 0; Storeys.Act2 = true; int towers = 0, shared = 0;
            foreach (var obj in new[] { Objective.Decapitate, Objective.Eliminate, Objective.Rescue }) for (int m = 1; m < Run.MaxMissions; m++) for (int seed = 0; seed < 12; seed++)
            {
                var g = StageBoard(seed * 100 + m, m, obj, seed % 3 * 4, elite: seed % 2 == 0); if (!g.Grid.Levels || Atlas.Top < 2) continue; towers++;
                if (g.Enemies.Concat(g.Players).GroupBy(e => (e.X, e.Y)).FirstOrDefault(k => k.Count() > 1) is { } two) { shared++; fail($"act 2 m{m} {obj} seed{seed}: {string.Join(" and ", two.Select(e => e.Name))} stand on {two.Key}"); }
            }
            if (towers < 200) fail($"vacuous: {towers} towers looked at for two on one tile");
            if (rigs < 20 || shots * 10 < rigs * 8 || pads == 0 || below == 0) fail($"vacuous: {rigs} wires left for a shot ({shots} shots), {pads} at the pad, {below} from below");
        }
        finally { (Storeys.PorterShoots, Storeys.PadPursuit) = was; Storeys.Act2 = act0; }
        return $"{shots} shots in {rigs} turns he would have spent on the wire, pursuit {below} times from below and {pads} at the pad";
    }
}
