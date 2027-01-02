using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// WALKTELE: one line per finished mission of a campaign, with SIGHTLINE_AITELE=1: the turns in which nothing happened. It reads the board; it draws nothing and changes nothing.
// A turn is the squad's and the hostiles' after it. It is EMPTY when nobody was in sight as it began nor as the squad ended it, nobody died, no hostile shot or threw, and the squad lost no HP.
//   t   an entry a turn, parted by commas: what/phase/way/up/those who stand
//       what   e empty, f not
//       phase  p before the first contact, b task still to do, o on the way out
//       way    moves of a whole action from the foremost soldier to the nearest place of the task or the way out, -1 none
//       up     hostiles standing
//       those  a letter and tiles to the nearest soldier each, parted by dots: x sleeps at the EVAC, k keeps a post for good, g sleeping guard, p sleeping patrol, s any other sleeper, a awake, c called and on its way
public partial class Game
{
    sealed class WalkCount { public readonly List<string> T = new(); public string Head = ""; public bool Met, Fight, Foe; public int Dead, Hp; }
    WalkCount _wk;

    int WkHp() => Players.Where(p => !p.IsVip).Sum(p => p.Alive && !p.Downed ? p.Hp : 0);
    string WkWho(Unit e)
    {
        var job = _jobs.TryGetValue(e.PodId, out var j) ? j.Role : Mission.PodRole.None;
        char c = e.Active ? _summoned.Contains(e.PodId) ? 'c' : 'a' : HoldsTheExit(e) ? 'x' : KeepsPost(e) ? 'k' : job == Mission.PodRole.Guard ? 'g' : job == Mission.PodRole.Patrol ? 'p' : 's';
        return $"{c}{MdFar(e.X, e.Y)}";
    }
    void WkOpen()
    {
        if (_wk == null) return;
        var task = TaskAt(); int way = -1;
        if (task.Count > 0) foreach (var u in Players.Where(p => p.Alive && !p.Downed && !p.IsVip))
        {
            var cost = Grid.CostMap(u.X, u.Y, (x, y) => false, out _, 99999, CanTraverse(u)); int step = Math.Max(1, u.MoveBudget), b = 9999;
            foreach (var (tx, ty) in task) for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if (Grid.InBounds(tx + dx, ty + dy) && cost[tx + dx, ty + dy] >= 0) b = Math.Min(b, cost[tx + dx, ty + dy]);
            if (b < 9999 && (way < 0 || (b + step - 1) / step < way)) way = (b + step - 1) / step;
        }
        bool seen = Enemies.Any(Spotted); _wk.Met |= seen; _wk.Fight = seen; _wk.Dead = Enemies.Count(e => !e.Alive); _wk.Hp = WkHp(); _wk.Foe = false;
        bool home = EvacZone.Count > 0 && (EvacOpen || ExtractObjective(Objective) && AssetReached); var up = Enemies.Where(e => e.Alive).ToList();
        _wk.Head = $"{{0}}/{(home ? 'o' : '-')}/{way}/{up.Count}/{string.Join(".", up.Select(WkWho))}";
    }
    void WkBegin() { _wk = AiTele.On && Mode == GameMode.Campaign ? new() : null; WkOpen(); }
    void WkShot(Unit a) { if (_wk != null && a is { Team: Team.Enemy }) _wk.Fight = true; }
    void WkFoeTurn() { if (_wk == null || _wk.Foe) return; _wk.Foe = true; _wk.Fight |= Enemies.Any(Spotted); }
    void WkOwnTurn() { if (_wk is not { Foe: true }) return; WkClose(); WkOpen(); }
    void WkClose()
    {
        if (_wk.Head == "") return;
        bool f = _wk.Fight || Enemies.Count(e => !e.Alive) != _wk.Dead || WkHp() < _wk.Hp; bool met = _wk.Met || f; 
        _wk.T.Add(string.Format(_wk.Head, f ? 'f' : 'e').Replace("/-/", met ? "/b/" : "/p/")); _wk.Met = met; _wk.Head = "";
    }
    string WalkLine(Stats.MissionRec m)
    {
        if (_wk == null) return "";
        WkClose();
        return $"\nWALKTELE slot {Stats.Slot} pol {m.Policy} heat {m.Heat} m {m.Mission} obj {m.Objective} win {(m.Win ? 1 : 0)} turns {m.Turns} board {Grid.W}x{Grid.H} tower {(Atlas.Tall ? 1 : 0)} force {m.EnemiesStart} added {m.EnemiesAdded} start {m.SquadStart} alive {m.SquadSurvived} freed {_freedTurn} end {(!m.Win ? "lost" : AliveEnemies().Count == 0 ? "clear" : "task")} t {(_wk.T.Count == 0 ? "-" : string.Join(",", _wk.T))}";
    }
}
