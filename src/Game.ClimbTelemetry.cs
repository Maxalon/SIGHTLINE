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
    }

    bool ClimbBusy() => Players.Any(p => p.Alive && !p.Downed && !p.IsVip && Enemies.Any(e => e.Alive && CanTarget(p, e)))
        || Enemies.Any(e => e.Alive && (SquadSeesTile(e.X, e.Y) || e.Active && (_minds.TryGetValue(e.PodId, out var m) && m.InSight.Count > 0
            || Players.Any(p => p.Alive && !p.IsVip && Atlas.Ear(p.X, p.Y, e.X, e.Y) <= ClimbNear))));
    void ClimbOpen()
    {
        if (!FightOn || MainSite is not { Tower: true }) return;
        var c = _ft.Climb;
        if (!c.Begun) c.Start = string.Join(",", Enemies.Where(e => e.PodId >= 0).GroupBy(e => e.PodId).Select(g => $"{Job(g.Key).ToString()[0]}{Grid.FloorAt(g.First().X)}x{g.Count()}"));
        c.Begun = true; c.Busy = ClimbBusy();
    }
    void ClimbClose()
    {
        if (!FightOn || !_ft.Climb.Begun) return;
        var c = _ft.Climb; var men = Players.Where(p => p.Alive && !p.IsVip).ToList(); if (men.Count == 0) return;
        foreach (var p in men) if (Grid.FloorAt(p.X) > 0 || MainSite.Contains(p.X, p.Y)) { c.Entered = true; c.Trod.Add(Grid.FloorAt(p.X)); }
        foreach (var e in Enemies) if (e.Alive && (Grid.FloorAt(e.X) > 0 || MainSite.Contains(e.X, e.Y))) c.Held.Add(Grid.FloorAt(e.X));
        bool busy = ClimbBusy() || c.Busy;
        bool walks = Enemies.Any(e => e.Alive && !e.Active && men.Any(p => Atlas.Ear(p.X, p.Y, e.X, e.Y) <= ClimbNear));
        c.Turns.Append(busy ? 'c' : !c.Entered ? 's' : walks ? 'w' : 'q'); c.Lead.Append(men.Max(p => Grid.FloorAt(p.X)));
        if (c.Task < 0 && (EvacOpen || Objective == Objective.Steal && !LootOnGround || Vip != null && !CaptiveLocked)) c.Task = c.Turns.Length;
    }
    string ClimbLine() => !_ft.Climb.Begun ? "" : $"\nCLIMB floors {MainSite?.Floors.Count() ?? 0} obj {Objective} pods {_ft.Climb.Start} turns {_ft.Climb.Turns} lead {_ft.Climb.Lead} task {_ft.Climb.Task} trod {string.Concat(_ft.Climb.Trod)} held {string.Concat(_ft.Climb.Held)} fought {(_ft.Climb.Fought.Count > 0 ? string.Concat(_ft.Climb.Fought) : "-")} men {Players.Count(p => p.Alive && !p.IsVip)}";
}
