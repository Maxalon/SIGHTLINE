using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// SIGHTLINE_KILLTELE=1 as well: what a soldier COULD do as the turn began, beside the best thing they did. It reads the board; it draws nothing and changes nothing. One line a mission:
//   KIDLE  end = how the mission closed (clear, task, lost); turns, parted by commas:
//          turn/hostiles up/known as it began/known as it ended/awake/hidden/task steps done/orders for the task, then a |soldier each:
//          class/best thing done as in KSQD (0 to 7)/could: S a shot of 45% from the tile, M one after a move, W only a worse one, L near enough for the gun after a move and no line, R out of reach, N nobody known
//          /tiles to the nearest known hostile, -1 none/steps of a move to the task, in actions, -1 no task left
public partial class Game
{
    readonly List<string> _idTurns = new(); readonly Dictionary<KtMan, string> _idCan = new(); string _idHead = "";

    int TaskSteps => Objective switch { Objective.Hack => HackProgress, Objective.Sabotage => SabotageBlown.Count, Objective.Steal => LootAboard ? 2 : Carrier != null ? 1 : 0, Objective.Rescue or Objective.Escort => Vip != null && !CaptiveLocked ? 1 : 0, _ => 0 };
    List<(int x, int y)> TaskAt() => EvacZone.Count > 0 && (EvacOpen || ExtractObjective(Objective) && AssetReached) ? EvacZone.ToList()
        : HasTerminal && HackProgress < HackRequired ? new() { Terminal } : Objective == Objective.Sabotage ? SabotageSites.Where((_, i) => !SabotageBlown.Contains(i)).ToList()
        : LootOnGround ? new() { LootTile } : Vip != null && CaptiveLocked ? new() { (Vip.X, Vip.Y) } : new();
    int IdKnown() => Enemies.Count(Spotted);

    void IdOpen()
    {
        _idCan.Clear(); var known = Enemies.Where(Spotted).ToList(); var task = TaskAt();
        _idHead = $"{_ktTurn}/{Enemies.Count(e => e.Alive)}/{known.Count}/{{0}}/{Enemies.Count(e => e.Alive && e.Active)}/{(SquadConcealed ? 1 : 0)}/{TaskSteps}";
        foreach (var m in _ktMen)
        {
            var u = m.U; if (!u.Alive || u.Downed || !Players.Contains(u)) continue;
            var cost = Grid.CostMap(u.X, u.Y, (x, y) => KnownOccupied(x, y, u), out _, 99999, CanTraverse(u)); int step = Math.Max(1, u.MoveBudget);
            int near = known.Count == 0 ? -1 : known.Min(e => Util.ChebyDist(u.X, u.Y, e.X, e.Y)); int here = 0, there = 0; bool close = false;
            int ox = u.X, oy = u.Y, ammo = u.Ammo;
            int Hit(int x, int y)
            {
                int b = 0; u.X = x; u.Y = y;
                foreach (var e in known) { if (Warded(e) || Util.TileDist(x, y, e.X, e.Y) > u.Weapon.MaxRange) continue; close = true; if (Grid.CanSee(x, y, e.X, e.Y)) b = Math.Max(b, Combat.ComputeOdds(Grid, u, e).HitChance); }
                u.X = ox; u.Y = oy; return b;
            }
            if (known.Count > 0)
            {
                here = Hit(ox, oy);
                if (here < 45) for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++) if (cost[x, y] > 0 && cost[x, y] <= step && there < 45) there = Math.Max(there, Hit(x, y));
            }
            int way = task.Count == 0 ? -1 : task.Min(t => { int b = 9999; for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if (Grid.InBounds(t.x + dx, t.y + dy) && cost[t.x + dx, t.y + dy] >= 0) b = Math.Min(b, cost[t.x + dx, t.y + dy]); return b == 9999 ? 99 : (b + step - 1) / step; });
            _idCan[m] = $"{(known.Count == 0 ? 'N' : here >= 45 ? 'S' : there >= 45 ? 'M' : Math.Max(here, there) > 0 ? 'W' : close ? 'L' : 'R')}/{near}/{way}";
        }
    }
    void IdClose()
    {
        if (_idHead == "") return;
        _idTurns.Add(string.Format(_idHead, IdKnown()) + "/" + _ktMen.Sum(m => m.Did.Count(c => c == '4')) + string.Concat(_ktMen.Where(m => _idCan.ContainsKey(m)).Select(m => $"|{m.U.Cls}/{(m.Did.Length == 0 ? 7 : m.Did.Min() - '0')}/{_idCan[m]}")));
        _idHead = "";
    }
    string IdLine(string key, bool win) => $"\nKIDLE {key} obj {Objective} big {(BigBoard ? 1 : 0)} steps {TaskSteps} end {(!win ? "lost" : AliveEnemies().Count == 0 ? "clear" : "task")} turns {(_idTurns.Count > 0 ? string.Join(",", _idTurns) : "-")}";
}
