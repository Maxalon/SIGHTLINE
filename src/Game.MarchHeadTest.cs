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
        return (bad, sum);
    }
}
