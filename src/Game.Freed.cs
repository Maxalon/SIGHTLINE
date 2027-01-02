using System;
using System.Linq;

namespace Sightline;

// THE CAPTIVE NEEDS A TURN. A freed captive had both actions at once. On the 18x11 board the cage is two moves from the landing and the EVAC two
// from the cage, so a RESCUE could be won in turn 1, before one hostile had acted. Now whoever is freed there is on their feet when the next turn begins:
// their captors have one turn first, and when to open the cage is a question. Only on 18x11: on a big board the way out is several turns long, and has people on it.
// SIGHTLINE_FREEDWAITS=0: both actions at once, as before; 2: they need the turn on every board. Measured: docs/measurements/opening96/. Test: SIGHTLINE_FREEDTEST.
public partial class Game
{
    public static int FreedWaits = 1;
    /// On this board somebody who is freed walks from the next turn on.
    public bool FreedNextTurn => FreedWaits > 1 || FreedWaits == 1 && !BigBoard;
    int _freedTurn;                 // the turn the cage was opened in, 0 before
    /// Out of the cage, and not on their feet yet.
    public bool JustFreed => FreedNextTurn && Vip is { Alive: true } && !CaptiveLocked && _freedTurn > 0 && _freedTurn == _turnCount;

    void OnTheirFeet()
    {
        _freedTurn = _turnCount; Vip.BeginTurn(); if (FreedNextTurn) Vip.ActionsLeft = 0;
    }

    /// SIGHTLINE_BOTRUSH=1: the player who won in turn 1. On 18x11 whoever is nearest goes to the cage, and the captive runs as soon as it can. No other bot sends the captive ahead.
    public static bool BotRush;
    bool RushStep()
    {
        if (!BotRush || BigBoard || Objective != Objective.Rescue || Vip is not { Alive: true }) return false;
        if (!CaptiveLocked)
        {
            if (!Vip.CanAct || EvacZone.Contains((Vip.X, Vip.Y))) return false;
            Selected = Vip; RecomputeMoveCost(); var way = Grid.CostMap(Vip.X, Vip.Y, (x, y) => IsOccupiedByOther(x, y, Vip), out _, 9999);
            var to = EvacZone.Where(t => way[t.x, t.y] > 0).OrderBy(t => way[t.x, t.y]).FirstOrDefault((-1, -1));
            return to.Item1 >= 0 && TryMoveTowardTile(Vip, to.Item1, to.Item2);
        }
        var near = Players.Where(p => p.CanAct && !p.IsVip).OrderBy(p => Util.TileDist(p.X, p.Y, Vip.X, Vip.Y)).FirstOrDefault(); if (near == null) return false;
        Selected = near; RecomputeMoveCost(); return TryMoveTowardTile(near, Vip.X, Vip.Y);
    }
}
