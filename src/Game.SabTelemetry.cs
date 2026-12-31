using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// SIGHTLINE_KILLTELE=1 as well: where a SABOTAGE is fought. It reads the board; it draws nothing and changes nothing. One line a mission behind KIDLE:
//   KSAB   land and evac = a tile of each; sites = the machines with steps from the landing; between = steps from machine to machine (0-1, 1-2, 0-2); pods = job:how many:steps from the landing:tiles to the nearest machine
//          dies = job/turn/tiles to the nearest machine/whether a charge stood there already; plants = machine/turn/hostiles up/awake/within 6 tiles/known. A job in small letters: they were awake as the turn began.
public partial class Game
{
    readonly List<string> _saDies = new(), _saPlants = new(); readonly HashSet<Unit> _saDead = new(); string _saHead = "";
    List<Unit> SaAll => _trueEnemies ?? Enemies;
    char SaJob(Unit e) => HoldsTheExit(e) ? 'X' : e.PodId < 0 ? 'W' : Job(e.PodId).ToString()[0];
    float SaNear(Unit e) => SabotageSites.Min(s => Util.TileDist(s.x, s.y, e.X, e.Y));
    void SaBegin()
    {
        _saDies.Clear(); _saPlants.Clear(); _saDead.Clear(); _saHead = ""; if (Objective != Objective.Sabotage || SabotageSites.Count == 0) return;
        var man = Players.First(p => !p.IsVip); var cost = Grid.CostMap(man.X, man.Y, null, out _, 99999);
        int Way(int[,] c, int x, int y) { int b = 999; for (int k = 0; k < 9; k++) if (Grid.InBounds(x + k % 3 - 1, y + k / 3 - 1) && c[x + k % 3 - 1, y + k / 3 - 1] >= 0) b = Math.Min(b, c[x + k % 3 - 1, y + k / 3 - 1]); return b; }
        var from = SabotageSites.Select(s => { for (int k = 0; k < 9; k++) if (Grid.InBounds(s.x + k % 3 - 1, s.y + k / 3 - 1) && Grid.IsFloor(s.x + k % 3 - 1, s.y + k / 3 - 1)) return Grid.CostMap(s.x + k % 3 - 1, s.y + k / 3 - 1, null, out _, 99999); return cost; }).ToList();
        var ex = PendingEvac.Count > 0 ? PendingEvac.First() : (0, 0);
        _saHead = $"land {man.X}/{man.Y} evac {ex.Item1}/{ex.Item2} sites {string.Join(",", SabotageSites.Select(s => $"{s.x}/{s.y}/{Way(cost, s.x, s.y)}"))} between {(from.Count > 2 ? $"{Way(from[0], SabotageSites[1].x, SabotageSites[1].y)}/{Way(from[1], SabotageSites[2].x, SabotageSites[2].y)}/{Way(from[0], SabotageSites[2].x, SabotageSites[2].y)}" : "-")} pods {string.Join(",", SaAll.GroupBy(e => e.PodId).Select(g => $"{SaJob(g.First())}{(g.First().Answer == AnswerKind.None ? "" : g.First().Answer)}:{g.Count()}:{g.Min(e => cost[e.X, e.Y])}:{g.Min(SaNear):0}"))}";
    }
    void SaDead()
    {
        if (_saHead == "") return;
        foreach (var e in SaAll) if (!e.Alive && _saDead.Add(e)) { int i = Enumerable.Range(0, SabotageSites.Count).MinBy(k => Util.TileDist(SabotageSites[k].x, SabotageSites[k].y, e.X, e.Y)); _saDies.Add($"{SaJob(e)}/{_ktTurn}/{SaNear(e):0}/{(SabotageBlown.Contains(i) ? 1 : 0)}"); }
    }
    void SaPlant(int i)
    {
        if (!KtOn || _saHead == "") return; SaDead();
        var up = SaAll.Where(e => e.Alive).ToList(); _saPlants.Add($"{i}/{_ktTurn}/{up.Count}/{up.Count(e => e.Active)}/{up.Count(e => Util.TileDist(SabotageSites[i].x, SabotageSites[i].y, e.X, e.Y) <= 6)}/{IdKnown()}");
    }
    string SaLine(string key, bool win) { if (_saHead == "") return ""; SaDead(); return $"\nKSAB {key} {_saHead} dies {(_saDies.Count > 0 ? string.Join(",", _saDies) : "-")} plants {(_saPlants.Count > 0 ? string.Join(",", _saPlants) : "-")} set {SabotageBlown.Count} turns {_idTurns.Count} end {(!win ? "lost" : SaAll.All(e => !e.Alive) ? "clear" : "task")}"; }
}
