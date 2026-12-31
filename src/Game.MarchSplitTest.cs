using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// Part of MARCHTEST. (o) Two of a squad are up already, the others by the foot of a stair, somebody sleeps on their floor, and everybody is sent up another one: nobody goes back
    /// down to walk round the sleeper, which left the other one alone up there; SIGHTLINE_MARCHHIGH=0 fails.
    /// Many seeds instead of these: SIGHTLINE_MARCHSEEDS=<n>, legs (f), (k), (n) and (o) only, and SIGHTLINE_MARCHLEG=<f|k|n|o> for one of them.
    static (List<string> bad, string sum) MarchSplitTest(int seeds, Action<Game> Alone, Func<Game, (int x, int y), bool> Send, Action<Game, Action<Game>> Settle, Action<Game> Look)
    {
        var bad = new List<string>(); int tried = 0, met = 0, back = 0, turns = 0, refused = 0; string log = "";
        foreach (int seed in seeds > 0 ? Enumerable.Range(0, seeds) : new[] { 7, 9, 3 })
        {
            Storeys.Tower = 6; var g = StageBoard(7600 + seed, 9, Objective.Hack); while (g._run.Squad.Count < 5) g._run.Squad.Add(Mission.MakeRecruit());
            foreach (var u in g._run.Squad) u.Benched = false; g.SetupMission(9); g.CachePresent = false; Look(g); Alone(g); Settle(g, null); var sq = g.MarchSquad; var r = new Random(seed); var gr = g.Grid;
            var tiles = Enumerable.Range(0, gr.AW * gr.H).Select(n => (x: n % gr.AW, y: n / gr.AW)).Where(t => gr.InBounds(t.x, t.y) && gr.IsFloor(t.x, t.y) && !g.Neck(gr, t.x, t.y)).ToList();
            var down = g.TowerWays.Where(w => gr.FloorAt(w.ox) == 0).ToList(); var up = g.TowerWays.Where(w => gr.FloorAt(w.ox) == 1).ToList(); var foot = down[r.Next(down.Count)];
            var near = gr.CostMap(foot.ox, foot.oy, null, out _, 40, toll: (_, _, _, _) => -1); foreach (var p in sq) (p.X, p.Y) = (-9, -9);
            var upstairs = tiles.Where(t => gr.FloorAt(t.x) == 1).ToList(); var first = upstairs[r.Next(upstairs.Count)];
            for (int i = 0; i < sq.Count; i++)
            {
                var pool = i == 0 ? new() { first } : tiles.Where(t => !sq.Any(q => (q.X, q.Y) == t) && (i == 1 ? gr.FloorAt(t.x) == 1 && Util.TileDist(t.x, t.y, first.x, first.y) < 4 : near[t.x, t.y] > 0)).ToList(); if (pool.Count == 0) continue;
                (sq[i].X, sq[i].Y) = pool[r.Next(pool.Count)]; sq[i].SyncPos(); (sq[i].Hp, sq[i].Wound) = (sq[i].MaxHp, 0);
            }
            if (sq.Any(p => p.X < 0)) continue; Look(g);
            (int x, int y) to; if (seed % 2 == 0) { var w = up[r.Next(up.Count)]; to = (w.x, w.y); for (int x = 0; x < gr.AW; x++) for (int y = 0; y < gr.H; y++) if (gr.InBounds(x, y) && g.WayUpAt(x, y) == w) to = (x, y); } else { var l = tiles.Where(t => gr.FloorAt(t.x) == 2).ToList(); to = l[r.Next(l.Count)]; }
            {   // somebody asleep in sight on their floor, where the way round them leads over the ground if there is one
                var e = g.Enemies[0]; (e.Alive, e.Hp, e.PodId, e.Alert, e.Scanned) = (true, e.MaxHp, 77, AlertLevel.Unaware, 99); var goal = g.WayUpAt(to.x, to.y) is { } climb ? (climb.x, climb.y) : to; var all = new HashSet<Unit>(sq);
                for (int n = 0; n < 300; n++)
                {
                    var at = upstairs[r.Next(upstairs.Count)]; var by = upstairs[r.Next(upstairs.Count)]; var t = upstairs[r.Next(upstairs.Count)]; float d = Util.TileDist(at.x, at.y, by.x, by.y);
                    if (d is < 1 or > 3 || Util.TileDist(at.x, at.y, t.x, t.y) < g.AlertRange + 2 || Util.TileDist(by.x, by.y, t.x, t.y) < g.AlertRange + 2) continue;
                    (sq[0].X, sq[0].Y) = at; (sq[1].X, sq[1].Y) = by; (e.X, e.Y) = t; foreach (var p in new[] { sq[0], sq[1], e }) p.SyncPos(); if (n % 20 == 0) Look(g); var k = g.Known();
                    if (g.LegFrom(sq[0], goal, null, k, g.Dangers(k, goal: goal), all, 0)?.Path.Any(p => gr.FloorAt(p.x) == 0) == true) { met++; break; }
                }
                Look(g);
            }
            if (!Send(g, to)) { refused++; continue; }
            tried++; int begun = g._turnCount; bool went = false; var high = sq.ToDictionary(p => p, p => gr.FloorAt(p.X)); string how = "";
            void Watch(Game h) { foreach (var p in sq) { int f = gr.FloorAt(p.X); if (f < high[p]) { if (!went) how = $"\n      {seed}: turn {h._turnCount - begun} {p.Name} {p.Cls} F{high[p]}>{f}, to {to} '{h._marchNote}' {string.Join(" ", sq.Select(q => $"{q.X},{q.Y}F{gr.FloorAt(q.X)}"))}"; went = true; } high[p] = Math.Max(f, high[p]); } }
            for (int guard = 0; guard < 14 && g.Phase == Phase.PlayerTurn && sq.Any(u => gr.FloorAt(u.X) < 2); guard++)
            {
                if (g._orders.Count == 0 && !Send(g, to)) { how += $" STUCK '{g._marchNote}'"; break; }
                int t = g._turnCount; g._walkEnd = g._armedAt = -9; g.RequestEndTurn(); Settle(g, Watch); if (g._turnCount == t && g.Phase == Phase.PlayerTurn && !g.MarchWaits) { g.EndPlayerTurn(); Settle(g, Watch); }
            }
            turns += g._turnCount - begun; if (went) back++; log += how;
        }
        if (back > 0) bad.Add($"(o) {back} of {tried} times somebody who was up already was sent back down:{log}"); if (met == 0 || tried == 0) bad.Add($"(o) vacuous: {met} ways round over the floor below in {tried} squads");
        return (bad, $"; (o) {tried} split squads, {refused} refused, {met} with somebody asleep on the way: {back} times somebody went back down, {turns} turns{(Environment.GetEnvironmentVariable("SIGHTLINE_MARCHSEEDS") != null ? log : "")}");
    }
}
