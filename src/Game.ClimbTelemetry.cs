using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Sightline;

// CLIMB: one line per finished tower mission about its quiet turns (docs/TOWER.md section 16). SIGHTLINE_AITELE=1.
// A player turn is QUIET when, as it begins and again as it ends, nobody has a target, no awake hostile is within 8 tiles by ear
// (a floor counts 7) and no hostile, awake or not, is seen by the squad or sees it. It reads the board; it draws nothing and changes nothing.
public partial class Game
{
    const int ClimbNear = 8;
    sealed class ClimbCount
    {
        public readonly StringBuilder Turns = new();        // one letter a turn: s on the street, q quiet, w quiet but a hostile walks unaware within 8 tiles, c contact
        public readonly StringBuilder Lead = new();         // the floor of the soldier who is furthest up, as the turn ends
        public string Start = "";
        public bool Begun, Busy, Entered; public int Task = -1;
        public readonly SortedSet<int> Trod = new(), Held = new(), Fought = new();
        public readonly List<string> Tail = new();           // the turns with one hostile left (LastOneNote)
        public string TailWho = "";
        public readonly HashSet<Unit> Fallen = new(); public readonly List<string> Dies = new(); public string Left = "-";   // who died: job, floor, turn; who stood as the task was done: job, floor, a awake
    }

    bool ClimbBusy() => Players.Any(p => p.Alive && !p.Downed && !p.IsVip && Enemies.Any(e => e.Alive && CanTarget(p, e)))
        || Enemies.Any(e => e.Alive && (SquadSeesTile(e.X, e.Y) || e.Active && (_minds.TryGetValue(e.PodId, out var m) && m.InSight.Count > 0
            || Players.Any(p => p.Alive && !p.IsVip && Atlas.Ear(p.X, p.Y, e.X, e.Y) <= ClimbNear))));
    void ClimbOpen()
    {
        if (!FightOn || MainSite is not { Tower: true }) return;
        var c = _ft.Climb;
        if (!c.Begun) c.Start = string.Join(",", Enemies.Where(e => e.PodId >= 0).GroupBy(e => e.PodId).Select(g => $"{Job(g.Key).ToString()[0]}{Grid.FloorAt(g.First().X)}x{g.Count()}"));
        c.Begun = true; c.Busy = ClimbBusy(); LastOneNote(); ClimbDead();
    }
    string ClimbWho(Unit e) => $"{(e.PodId < 0 ? 'W' : HoldsTheExit(e) ? 'X' : Job(e.PodId).ToString()[0])}{Grid.FloorAt(e.X)}";
    void ClimbDead()
    {
        var c = _ft.Climb; var all = _trueEnemies ?? Enemies; foreach (var e in all) if (!e.Alive && c.Fallen.Add(e)) c.Dies.Add($"{ClimbWho(e)}t{c.Turns.Length}");
        if (c.Left == "-" && TaskSteps >= Objective switch { Objective.Hack => HackRequired, Objective.Sabotage => 3, Objective.Steal or Objective.Rescue or Objective.Escort => 1, _ => 99 }) c.Left = $"t{c.Turns.Length}:" + string.Join("+", all.Where(e => e.Alive).Select(e => ClimbWho(e) + (e.Active ? "a" : "")));
    }
    /// A player turn begins with one hostile left: b broken, h hurt and falling back, a awake, d unaware; capital when somebody can shoot
    /// it from where they stand; then its floor and how many moves the nearest soldier is from it (9: more).
    void LastOneNote()
    {
        if (Enemies.Count < 2 || Enemies.Count(e => e.Alive) != 1) return;
        var e = Enemies.First(e => e.Alive); var men = Players.Where(p => p.Alive && !p.Downed && !p.IsVip).ToList(); if (men.Count == 0) return;
        var walk = Grid.CostMap(e.X, e.Y, null, out _, 99999, toward: true);
        char k = e.Routed > 0 ? 'b' : !e.Active ? 'd' : e.Hp <= Math.Max(1, e.MaxHp * 3 / 10) ? 'h' : 'a';
        if (men.Any(p => CanTarget(p, e))) k = char.ToUpperInvariant(k);
        _ft.Climb.TailWho = e.Cls; _ft.Climb.Tail.Add($"{k}{Grid.FloorAt(e.X)}{Math.Min(9, men.Min(p => walk[p.X, p.Y] < 0 ? 99 : (walk[p.X, p.Y] + p.MoveBudget - 1) / Math.Max(1, p.MoveBudget)))}");
    }
    /// The floors nobody of the squad ever saw a quarter of.
    string UnseenFloors() => !Vision.Enabled || MainSite is not { Tower: true } t ? "?" : string.Concat(t.Floors.Select((s, f) => (s, f)).Where(q => q.s.Tiles.Count(a => Vision.At(a.x, a.y) != Vision.Unseen) * 4 < q.s.Tiles.Count).Select(q => q.f)) is { Length: > 0 } u ? u : "-";
    void ClimbClose()
    {
        if (!FightOn || !_ft.Climb.Begun) return;
        var c = _ft.Climb; var men = Players.Where(p => p.Alive && !p.IsVip).ToList(); if (men.Count == 0) return;
        foreach (var p in men) if (Grid.FloorAt(p.X) > 0 || MainSite.Contains(p.X, p.Y)) { c.Entered = true; c.Trod.Add(Grid.FloorAt(p.X)); }
        foreach (var e in Enemies) if (e.Alive && (Grid.FloorAt(e.X) > 0 || MainSite.Contains(e.X, e.Y))) c.Held.Add(Grid.FloorAt(e.X));
        ClimbDead(); bool busy = ClimbBusy() || c.Busy;
        bool walks = Enemies.Any(e => e.Alive && !e.Active && men.Any(p => Atlas.Ear(p.X, p.Y, e.X, e.Y) <= ClimbNear));
        c.Turns.Append(busy ? 'c' : !c.Entered ? 's' : walks ? 'w' : 'q'); c.Lead.Append(men.Max(p => Grid.FloorAt(p.X)));
        if (c.Task < 0 && (EvacOpen || Objective == Objective.Steal && !LootOnGround || Vip != null && !CaptiveLocked)) c.Task = c.Turns.Length;
    }
    string ClimbLine() { if (!_ft.Climb.Begun) return ""; ClimbDead(); return $"\nCLIMB floors {MainSite?.Floors.Count() ?? 0} obj {Objective} pods {_ft.Climb.Start} turns {_ft.Climb.Turns} lead {_ft.Climb.Lead} task {_ft.Climb.Task} trod {string.Concat(_ft.Climb.Trod)} held {string.Concat(_ft.Climb.Held)} fought {(_ft.Climb.Fought.Count > 0 ? string.Concat(_ft.Climb.Fought) : "-")} men {Players.Count(p => p.Alive && !p.IsVip)}"
        + $" unseen {UnseenFloors()} field {(Enemies.All(e => !e.Alive) ? 1 : 0)} done {(Objective is Objective.Eliminate or Objective.Decapitate || EvacOpen || TaskExtractRules && TaskDone ? 1 : 0)} ground {MainSite?.Name.Replace(' ', '_')} last {(_ft.Climb.Tail.Count > 0 ? _ft.Climb.TailWho + ":" + string.Join(",", _ft.Climb.Tail) : "-")} dies {(_ft.Climb.Dies.Count > 0 ? string.Join(",", _ft.Climb.Dies) : "-")} left {_ft.Climb.Left}"; }
}
