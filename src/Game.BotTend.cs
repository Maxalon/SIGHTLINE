using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// The autopilot tends the wounded: stop the bleeding, and once the way out is the job, carry them to it.
public partial class Game
{
    readonly Dictionary<Unit, int> _laidDown = new();   // body -> turn it was set down, so it is not lifted twice in one

    /// Is getting out what is left to do?
    bool ExitPhase => EvacZone.Count > 0 && (Objective is Objective.Evac or Objective.Escort || EvacOpen || (AssetMission && AssetReached));

    bool LiftedThisTurn(Unit body) => _laidDown.TryGetValue(body, out int t) && t == _turnCount;

    /// The soldier who goes back for `body`: the nearest who can still get there. Null = nobody, it stays.
    Unit FetcherFor(Unit body)
    {
        if (!Carry || !ExitPhase || !body.Alive || !body.Downed || body.CarriedBy != null || _turnCount > 24) return null;
        if (EvacZone.Contains((body.X, body.Y))) return null;
        var map = Grid.CostMap(body.X, body.Y, null, out _, 99999, toward: true);
        Unit best = null; int bd = int.MaxValue;
        foreach (var p in Players)
        {
            if (!p.Alive || p.Downed || p.IsVip || p.Carrying != null || p == Carrier || p.Hp * 3 < p.MaxHp) continue;
            int d = map[p.X, p.Y];
            if (d < 0 || d >= bd || d > 32) continue;
            if (!body.Stabilized && d / Math.Max(1, p.MoveBudget * 2) + 1 >= body.DownedTurns) continue;   // they bleed out first
            bd = d; best = p;
        }
        return best;
    }

    bool Fetching(Unit u) => Carry && Players.Any(b => b.Downed && b.Alive && !LiftedThisTurn(b) && FetcherFor(b) == u);

    /// The whole answer to somebody down, for the soldier whose step it is. True when it spent the step.
    bool BotTend(Unit u)
    {
        if (u.IsVip || u.ActionsLeft <= 0) return false;
        Selected = u;
        bool medic = u.Ability == AbilityKind.Heal && CanAbility(u) && MostWoundedAdjacentAlly(u) is { Downed: true };
        if (medic) { int cd = u.AbilityCd; DoAbility(); if (u.AbilityCd != cd) return true; }
        if (u.Carrying != null)
        {
            if (ExitPhase && !EvacZone.Contains((u.X, u.Y)))
            {
                var goal = EvacZone.Where(t => !IsOccupiedByOther(t.x, t.y, u)).OrderBy(t => Util.TileDist(u.X, u.Y, t.x, t.y)).ToList();
                int left = u.ActionsLeft;
                if (goal.Count > 0 && TryMoveTowardTile(u, goal[0].x, goal[0].y) && (_anims.Count > 0 || u.ActionsLeft != left)) return true;
            }
            var b = u.Carrying;
            if (ExitPhase && EvacZone.Contains((u.X, u.Y)) && LayTile(u, b) is { } lay && !EvacZone.Contains(lay)) { DoHunker(); return true; }
            if (!ExitPhase && CarryClear(u, b)) return true;
            _cork = null;
            if (CanSetDown(u)) { SetDown(u); _laidDown[b] = _turnCount; return false; }   // free: the soldier's hands are back
            DoHunker(); return true;
        }
        if (TendTarget(u) is { } body && !LiftedThisTurn(body) && (!body.Stabilized || (ExitPhase && FetcherFor(body) == u)))
        { DoTend(); return true; }
        foreach (var p in Players)
            if (p.Downed && !LiftedThisTurn(p) && FetcherFor(p) == u && TryMoveTowardTile(u, p.X, p.Y)) return true;
        return false;
    }
}
