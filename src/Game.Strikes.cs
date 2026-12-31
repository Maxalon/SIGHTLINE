using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// SHELLS ON THE WAY, IN WORDS. The marked tiles alone said neither what they are nor when it comes, and on another floor nothing did. Tells, decides nothing:
/// the patch has always been drawn whoever sees the gun (Renderer.DrawSiegeZones), so all of this is public, except whose gun it is.
public partial class Game
{
    public readonly record struct Strike(int X, int Y, bool Now);
    public IEnumerable<Strike> Strikes => Enemies.Where(e => e.Alive && e.ChargeTurns > 0).Select(e => new Strike(e.ChargeX, e.ChargeY, e.ChargeTurns == 1));
    /// `Now`: with the squad's next END TURN. In the hostiles' turn that is the turn to come.
    public string StrikeWhen(Strike s) => !s.Now ? "AS YOUR NEXT TURN ENDS" : Phase == Phase.PlayerTurn ? "AS THIS TURN ENDS" : "AS YOUR TURN ENDS";

    /// Who is hit if the turn ends as they stand.
    public List<Unit> UnderStrike => Players.Where(p => p.Alive && p.CarriedBy == null && !(p == Vip && CaptiveLocked) && Strikes.Any(s => s.Now && Grid.Near(p.X, p.Y, s.X, s.Y, SiegeRadius))).ToList();
    /// For END TURN's question. Null: nobody.
    string StrikeAsks => UnderStrike.Select(p => p.Name).ToList() is { Count: > 0 } u ? (u.Count > 2 ? $"{u.Count} ARE" : u.Count == 2 ? $"{u[0]} AND {u[1]} ARE" : $"{u[0]} IS") + " UNDER THE STRIKE" : null;
    /// The question is about somebody who is about to be shelled.
    public bool AsksOfStrike => EndTurnArmed && Idle > 0 && StrikeAsks != null;

    // ── what a hit really takes from the finale's boss ──
    /// The HP at which the ward comes back and stops the blow, while it still has one to come. Null for everybody else.
    public int? WardMark(Unit u) => u != null && _relays && !RelayStage && !_shell && u == Hvt && _wardBacks < WardBack && u.Hp >= NextMark ? NextMark : null;
    /// `dmg` after a mid-boss's hold and the ward: what the cards promise is what it takes (WardHolds, HalfHolds).
    public int Takes(Unit u, int dmg) => WardMark(u) is { } mark ? Math.Min(dmg, u.Hp - mark) : Bosses.Takes(u, dmg);
    /// The damage row of a shot that can reach that mark, a crit included.
    public string HoldText(Unit u, ShotOdds o)
    {
        if (WardMark(u) is not { } mark) return Bosses.HoldText(u, o);
        if (u.Hp - (int)MathF.Ceiling(o.DmgMaxEff * 1.5f) - 1 > mark) return null;
        int lo = Takes(u, o.DmgMinEff), hi = Takes(u, o.DmgMaxEff);
        return (lo == hi ? $"{lo}" : $"{lo}-{hi}") + $", ward at {mark}";
    }
    /// For the card of the finale's boss: what stops a blow, before it does.
    string WardLine(Unit u) => WardMark(u) is { } mark ? $"At {mark} HP its ward comes back: no hit takes it lower, and nothing hurts it {(Relight ? $"until the {RelayName(NextRelay)} is cut again" : "for a round")}. " : "";
    static string GuardLine(Unit u) => u.HvtGuarded ? $"A guard beside it takes {Combat.HvtGuardReduce} off every hit. " : "";
}
