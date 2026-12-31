using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// WHAT BECOMES OF THE CALL (src/Game.Rally.cs). SIGHTLINE_CALLTELE=1: one CTELE line as the banner is shown (in a tower: Game.LastLook.cs) and one at the start of every player turn after it,
// with every hostile alive: called or awake at the call, how far from the place it was told, how far from the nearest soldier, what it knows. Read-only, no draw.
// SIGHTLINE_CALLWAIT=n, bots only: for n turns after the call the squad does what a player does who believes the banner: it stays and watches while nobody is in sight.
public partial class Game
{
    static readonly bool CallTele = Environment.GetEnvironmentVariable("SIGHTLINE_CALLTELE") == "1";
    int _callTurn = -1, _callNo, _callMission; readonly List<(int x, int y)> _callAt = new(); readonly HashSet<Unit> _callWho = new();

    void TeleCall(bool now)
    {
        if (!CallTele || Mode != GameMode.Campaign) return;
        if (now) { _callMission = _run.Mission; _callTurn = _turnCount; _callNo++; _callAt.Clear(); _callAt.AddRange(_called.Select(c => (c.x, c.y))); _callWho.Clear(); _callWho.UnionWith(Sleepers); }
        if (_callTurn < 0 || _callTurn > _turnCount || _callMission != _run.Mission) { _callTurn = -1; return; }
        var squad = Players.Where(p => p.Alive && !p.IsVip).ToList(); if (squad.Count == 0) return;
        string Of(Unit e)
        {
            _minds.TryGetValue(e.PodId, out var m); int told = _callAt.Count == 0 ? -1 : (int)_callAt.Min(c => Util.TileDist(e.X, e.Y, c.x, c.y)), near = (int)squad.Min(p => Util.TileDist(e.X, e.Y, p.X, p.Y));
            return $"{e.Cls}/{e.PodId}/{(_callWho.Contains(e) ? "called" : "other")}/{e.Alert}/{e.X},{e.Y}/told{told}/near{near}/{(SquadSeesTile(e.X, e.Y) ? "SEEN" : "-")}/{(m == null ? "nomind" : m.Contact ? "contact" : m.Seen.Count > 0 ? "believes" : "searches" + m.Searched)}{(_summoned.Contains(e.PodId) ? "/sum" : "")}{(e.Mobility <= 0 ? "/still" : "")}{(HoldsTheExit(e) ? "/exit" : "")}{(e.OnOverwatch ? "/ow" : "")}{(e.Routed > 0 ? "/routed" : "")}{(Bosses.Is(e) ? "/boss" : "")}";
        }
        Console.WriteLine($"CTELE slot {Stats.Slot} m {_run.Mission} obj {Objective} board {Grid.W}x{Grid.H} no {_callNo} at {_callTurn} t {_turnCount} evac {(EvacOpen ? 1 : 0)} hid {(SquadConcealed ? 1 : 0)} says {string.Join(";", _callAt)} squad {string.Join(";", squad.Select(p => $"{p.X},{p.Y}"))} foes {string.Join(" ", Enemies.Where(e => e.Alive).Select(Of))}");
    }

    static readonly int CallWait = int.TryParse(Environment.GetEnvironmentVariable("SIGHTLINE_CALLWAIT"), out int n) ? n : 0;
    bool WaitForThem(Unit u)
    {
        if (CallWait == 0 || _callTurn < 0 || _callMission != _run.Mission || _turnCount - _callTurn >= CallWait || Enemies.Any(e => e.Alive && SquadSeesTile(e.X, e.Y))) return false;
        if (u.Weapon != null && u.Ammo < u.Weapon.Clip && !u.IsVip && u.Carrying == null) { DoReload(); if (_anims.Count > 0 || !u.CanAct) return true; }
        if (u.Ammo > 0 && !u.IsVip && u.Carrying == null) DoOverwatch(); else DoHunker();
        return true;
    }
}
