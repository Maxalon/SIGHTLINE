using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// Part of MARCHTEST. Who would be stranded if somebody came in sight now: a soldier without an action where a stair or a ladder comes up, and one of the squad still below it.
    /// Asked whenever nobody moves; one soldier counts once a turn.
    internal sealed class HeadCount
    {
        readonly HashSet<(int run, int turn, Unit u)> _heads = new(), _alone = new(); public int Heads => _heads.Count; public int Alone => _alone.Count; public string Log = "";
        public void Look(Game g, int run)
        {
            if (g._anims.Count > 0 || g.Phase != Phase.PlayerTurn) return;
            foreach (var u in g.CanMarch)
            {
                if (u.ActionsLeft > 0 || !g.TowerWays.Any(w => (w.x, w.y) == (u.X, u.Y) && g.CanMarch.Any(p => g.Grid.FloorAt(p.X) == g.Grid.FloorAt(w.ox)))) continue;
                bool alone = !g.CanMarch.Any(p => p != u && SamePlace(g.Grid, (p.X, p.Y), (u.X, u.Y)));
                if (_heads.Add((run, g._turnCount, u))) Log += $"\n     {run} t{g._turnCount} {u.Name} {u.X},{u.Y} F{g.Grid.FloorAt(u.X)}{(alone ? " ALONE" : "")}: {string.Join(" ", g.CanMarch.Select(p => $"{p.X},{p.Y}F{g.Grid.FloorAt(p.X)}a{p.ActionsLeft}"))}";
                if (alone) _alone.Add((run, g._turnCount, u));
            }
        }
    }

    /// (t) Six soldiers, twelve towers, one order over several floors.
    static (List<string> bad, string sum) MarchHeadTest(int wide, Action<Game> Alone, Func<Game, (int x, int y), bool> Send, Action<Game, Action<Game>> Settle, Action<Game> Look)
    {
        var bad = new List<string>(); var heads = new HeadCount(); int turns = 0, climbs = 0, lost = 0; string log = "";
        for (int seed = 0; seed < Math.Max(12, wide); seed++)
        {
            Storeys.Tower = 6; var g = StageBoard(7800 + seed, 9, Objective.Eliminate); while (g._run.Squad.Count < 6) g._run.Squad.Add(Mission.MakeRecruit());
            foreach (var u in g._run.Squad) (u.Benched, u.Wound) = (false, 0); g.SetupMission(9); g.CachePresent = false; Look(g); Alone(g); Settle(g, null); var sq = g.MarchSquad; int up = 3 + seed % 2, begun = g._turnCount;
            var c = g.Known().CostMap(sq[0].X, sq[0].Y, null, out _, 99999); var r = new Random(seed);
            var there = Enumerable.Range(0, g.Grid.AW * g.Grid.H).Select(n => (x: n % g.Grid.AW, y: n / g.Grid.AW)).Where(t => g.Grid.InBounds(t.x, t.y) && g.Grid.FloorAt(t.x) == up && g.Grid.IsFloor(t.x, t.y) && c[t.x, t.y] > 0 && !g.Neck(g.Grid, t.x, t.y)).ToList(); var to = there[r.Next(there.Count)];
            for (int guard = 0; guard < 40 && g.Phase == Phase.PlayerTurn && sq.Any(u => g.Grid.FloorAt(u.X) != up); guard++)
            {
                if (g._orders.Count == 0 && !Send(g, to)) break;
                int t = g._turnCount; g._walkEnd = g._armedAt = -9; g.RequestEndTurn(); Settle(g, h => heads.Look(h, seed)); if (g._turnCount == t && g.Phase == Phase.PlayerTurn && !g.MarchWaits) { g.EndPlayerTurn(); Settle(g, null); }
            }
            climbs++; turns += g._turnCount - begun; if (sq.Any(u => g.Grid.FloorAt(u.X) != up)) lost++; log += $" {seed}:{g._turnCount - begun}";
        }
        string sum = $"; (t) {climbs} climbs of six in {turns} turns: {heads.Heads} times somebody spent on a head with others below, {heads.Alone} of them alone up there, {lost} not all there{(wide > 0 ? log + heads.Log : "")}";
        // without the rule (SIGHTLINE_MARCHHEAD=0) these twelve: 13 times, once alone, 73 turns. Of 60 towers (SIGHTLINE_MARCHSEEDS=60) 80 times in 370 turns, and now none in 382; the bar was five turns in a hundred
        if (wide == 0 && (heads.Heads > 0 || lost > 0 || turns > 80)) bad.Add($"(t) somebody without an action on a head {heads.Heads} times, {lost} climbs not done, {turns} turns:{log}{heads.Log}");
        return (bad, sum);
    }

    /// (u) Over the ground: turns in which a squad that had a way to go hardly got on.
    static (List<string> bad, string sum) MarchPaceTest(int wide, Action<Game> Alone, Func<Game, (int x, int y), bool> Send, Action<Game, Action<Game>> Settle, Action<Game> Look)
    {
        var bad = new List<string>(); int turns = 0, slow = 0, ways = 0, silent = 0; var gaps = new List<int>(); string log = "";
        for (int seed = 0; seed < Math.Max(12, wide); seed++)
        {
            Storeys.Tower = seed % 2 == 0 ? 6 : 0; var g = StageBoard(7900 + seed, 9, Objective.Eliminate); while (g._run.Squad.Count < 6) g._run.Squad.Add(Mission.MakeRecruit());
            foreach (var u in g._run.Squad) (u.Benched, u.Wound) = (false, 0); g.SetupMission(9); g.CachePresent = false; Look(g); Alone(g); Settle(g, null); var sq = g.MarchSquad; var r = new Random(seed);
            var c = g.Known().CostMap(sq[0].X, sq[0].Y, null, out _, 99999); var d = g.Dangers(g.Known());
            var far = Enumerable.Range(0, g.Grid.W * g.Grid.H).Select(n => (x: n % g.Grid.W, y: n / g.Grid.W)).Where(t => g.Grid.IsFloor(t.x, t.y) && c[t.x, t.y] > 60 && d[t.x, t.y] == 0).ToList(); if (far.Count == 0) continue; var to = far[r.Next(far.Count)];
            if (!Send(g, to)) continue; ways++;
            for (int guard = 0; guard < 20 && g.Phase == Phase.PlayerTurn; guard++)
            {
                if (g._orders.Count == 0 && (g.MarchNote?.Contains("IS THERE") == true || !Send(g, to))) break;
                var k = g.Known(); var left = g._orders.Keys.ToDictionary(u => u, u => g.Leg(u, g._orders[u].Slot, null, k, g.Dangers(k), new HashSet<Unit>(g.Players))?.Cost ?? 0); var was = sq.Select(u => (u.X, u.Y)).ToList();
                int t = g._turnCount; g._marchNote = null; g._walkEnd = g._armedAt = -9; g.RequestEndTurn(); string note = null; Settle(g, h => note = h.MarchNote ?? note); if (g._turnCount == t && g.Phase == Phase.PlayerTurn && !g.MarchWaits) { g.EndPlayerTurn(); Settle(g, null); }
                if (g._orders.Count == 0 || g._turnCount == t) continue; turns++; k = g.Known(); var now = left.Keys.Where(g._orders.ContainsKey).ToDictionary(u => u, u => g.Leg(u, g._orders[u].Slot, null, k, g.Dangers(k), new HashSet<Unit>(g.Players))?.Cost ?? 0);
                if (now.Count == 6 && now.Values.Min() > 12) gaps.Add((now.Values.Max() - now.Values.Min()) / 2);
                var on = now.Where(q => left[q.Key] > 24).Select(q => (left[q.Key] - q.Value) / 2).ToList(); if (on.Count < 3 || on.Average() >= 4) continue;
                slow++; if (note == null) silent++; log += $"\n     {seed} x{Storeys.Tower} t{t} to {to}: {string.Join(" ", sq.Zip(was).Select(z => $"{z.First.Name[..3]} {z.Second}>{z.First.X},{z.First.Y}:{z.First.ActionsLeft} {(left.TryGetValue(z.First, out var l) ? l / 2 : -1)}>{(now.TryGetValue(z.First, out var n) ? n / 2 : -1)}"))} '{note}'";
            }
        }
        // with SIGHTLINE_MARCHFILE=0 these: 56 turns, 9 of them slow; with SIGHTLINE_MARCHTELLS=0 no word of the slow ones
        if (wide == 0 && (turns > 48 || slow > 5 || silent > 1)) bad.Add($"(u) {turns} turns, {slow} of them slow, {silent} without a word:{log}");
        return (bad, $"; (u) {ways} squads over the ground in {turns} turns, {slow} of them under four tiles a head, {silent} without a word, the first {gaps.DefaultIfEmpty(0).Average():0.0} tiles before the last when a turn ends, {gaps.DefaultIfEmpty(0).Max()} at most and over nine {gaps.Count(n => n > 9)} times{(wide > 0 ? log : "")}");
    }
}
