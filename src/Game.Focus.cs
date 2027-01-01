using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// HOSTILES SHOOT AT ONE SOLDIER TOGETHER (PlanEnemySquad), at every heat; from ELITE CADRE on a little more. The board says whom.
///   In the squad's turn LIKELY TARGET: whom those on the picture would pick from where they stand, by the same sum. Nobody out of sight counts, so it
///   tells no secret, and it is said only with two guns or more on that soldier. In bot campaigns with the scan layer on (76 turns, heat 0 and 4) a word
///   given as the turn ended was right 84 times in 91 about somebody who is shot at, and 72 times about the first shot.
///   In their turn FOCUS FIRE: a second one aims at a soldier who has been shot at already.
public partial class Game
{
    public const int LikelyGuns = 2;
    readonly Dictionary<Unit, HashSet<Unit>> _firedAt = new();      // who has shot at whom in this turn of theirs
    Unit _pick; int _pickKey;

    void FiredAt(Unit by, Unit at) { if (!_firedAt.TryGetValue(at, out var l)) _firedAt[at] = l = new(); l.Add(by); }

    /// The word at this soldier now, null for none.
    public string FocusWord(Unit u)
    {
        if (u.Team != Team.Player || u.Downed || !u.Alive) return null;
        if (Phase == Phase.EnemyTurn)
        {
            int n = _firedAt.TryGetValue(u, out var l) ? l.Count : 0;
            if (IntentUnit is { } e && IntentPlan?.ShootTarget == u && Vision.Shows(e) && (l == null || !l.Contains(e))) n++;
            return n >= 2 ? "FOCUS FIRE" : null;
        }
        return Phase == Phase.PlayerTurn && !LockedOn(u) && LikelyTarget() == u ? "LIKELY TARGET" : null;
    }

    /// Summed again only when something on the picture has changed.
    Unit LikelyTarget()
    {
        var key = new HashCode(); key.Add(_turnCount); key.Add(SquadConcealed); key.Add(Vision.Stamp);
        foreach (var list in new[] { Players, Enemies })
            foreach (var u in list) if (u.Alive && Vision.Shows(u)) { key.Add(u.X); key.Add(u.Y); key.Add(u.Hp); key.Add(u.Ammo > 0); key.Add(u.Active); key.Add(u.Routed); key.Add(u.Downed); key.Add(u.Hunkered); key.Add(u.Shadowed); key.Add(u.Pinned); key.Add(u.CarriedBy != null); }
        int k = key.ToHashCode(); if (k != _pickKey) { _pickKey = k; _pick = FirstPick(out int guns); if (guns < LikelyGuns) _pick = null; }
        return _pick;
    }

    /// Whom those on the picture would pick if the turn ended now: the sum of PlanEnemySquad over what the squad can see. Null: nobody has a shot.
    public Unit FirstPick(out int guns)
    {
        guns = 0; Unit best = null; float top = float.NegativeInfinity;
        if (SquadConcealed) return null;
        var shooters = Enemies.Where(e => e.Alive && e.Active && Vision.Shows(e) && e.Ammo > 0 && e.Routed <= 0 && e.Cls != "MEDIC" && e.Cls != "SAPPER").ToList();
        foreach (var p in Players)
        {
            if (!p.Alive || p.Downed || p.CarriedBy != null || p == Vip && CaptiveLocked) continue;
            int n = 0; float hit = 0f;
            foreach (var e in shooters) if (!HiddenFrom(p, e) && CanTarget(e, p)) { n++; hit = MathF.Max(hit, Combat.ComputeOdds(Grid, e, p).HitChance); }
            if (n == 0) continue;
            var near = shooters.OrderBy(e => Util.TileDist(e.X, e.Y, p.X, p.Y)).First();
            float score = (1f - (p.MaxHp > 0 ? (float)p.Hp / p.MaxHp : 1f)) * 60f + (Grid.GetCover(p.X, p.Y, near.X, near.Y).Level == 0 ? 25f : 0f) + (p.IsVip ? 70f : 0f) + n * 22f + hit * 0.25f;
            if (score > top) { top = score; best = p; guns = n; }
        }
        return best;
    }

    /// The ground of a live DEFEND.
    public bool InHeldGround(int x, int y) => HoldLive && InHold(x, y);
}
