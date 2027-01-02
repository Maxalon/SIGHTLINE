using System;
using System.Linq;

namespace Sightline;

// THE LIFT FOR THE CAPTIVE. On the 18x11 board the cage is two moves from the landing and the EVAC two from the cage, and a captive was out the moment they stood in it: whoever
// opened the cage at once and sent them ahead won a RESCUE in turn 1, four times in five, before one hostile had acted. Now the cage calls the lift, and it lands when the second
// turn after that begins. The captive may run there at once and wait, or stay behind the squad: they have to live through two of the hostiles' turns either way, and when to open the cage is a question.
// With nobody left to fight the lift is there at once. A big board needs none of it: nobody was out of one before turn 5, and there everybody has to board.
// SIGHTLINE_SMALLLIFT=0: out at once, as before; other values: so many turns. Measured: docs/measurements/opening96/. Test: SIGHTLINE_SMALLLIFTTEST.
public partial class Game
{
    public static int SmallLift = 2;
    int _freedTurn;                 // the turn the cage was opened in, 0 before
    bool LiftRule => SmallLift > 0 && !BigBoard && Objective == Objective.Rescue;
    /// Turns until the captive's lift lands; 0: it is there, or there is none to wait for.
    public int LiftIn => LiftRule && !CaptiveLocked && _freedTurn > 0 && AliveEnemies().Count > 0 ? Math.Max(0, _freedTurn + SmallLift - _turnCount) : 0;
    bool CaptiveOut => !CaptiveLocked && EvacZone.Contains((Vip.X, Vip.Y)) && LiftIn == 0;

    static string Turns(int n) => n == 1 ? "1 TURN" : $"{n} TURNS";
    string LiftBrief => LiftRule ? $" Their lift lands {(SmallLift == 1 ? "the turn" : $"{SmallLift} turns")} after the cage opens: keep them alive until then." : null;
    /// For the sign on the EVAC and for the plate of the captive who waits there.
    string LiftNote => LiftIn > 0 ? $"LIFT LANDS IN {Turns(LiftIn)}" : LiftRule && !CaptiveLocked ? "LIFT IS HERE" : null;
    public bool AwaitsLift => LiftIn > 0 && EvacZone.Contains((Vip.X, Vip.Y));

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
