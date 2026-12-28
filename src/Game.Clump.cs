using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    // ── A CLUMP IS A TARGET ──
    // Whoever has a frag and can lob it at two soldiers standing together does so, whatever its shot is worth (Ai.Plan's grenade option,
    // Ai.BestGrenade). The card of a tile says so before the soldier stands there, from what the squad can see and nothing else.
    long _clumpKey; string _clumpWord;

    /// What a frag, or a strike, would make of this soldier and those beside that tile. Null: no clump, or nobody in sight who could.
    public string ClumpWord(Unit u, int x, int y)
    {
        if (u == null || u.Downed || u == Vip && CaptiveLocked) return null;
        long key = HashCode.Combine(_threatSig, x, y, System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(u), Enemies.Sum(e => e.Grenades * 8 + e.ActionsLeft + e.ChargeTurns), Players.Count(p => p.Alive && !p.Downed));
        if (key != _clumpKey) { _clumpKey = key; _clumpWord = FindClump(u, x, y); }
        return _clumpWord;
    }

    string FindClump(Unit u, int x, int y)
    {
        var stand = Players.Where(p => p.Alive && !p.Downed && p.CarriedBy == null && !(p == Vip && CaptiveLocked)).Select(p => (p, x: p == u ? x : p.X, y: p == u ? y : p.Y)).ToList();
        // every blast that takes this soldier and somebody else, the largest first
        var blasts = stand.Select(c => (c.p, c.x, c.y, who: stand.Where(q => Grid.Near(c.x, c.y, q.x, q.y, GrenadeAnim.Radius)).Select(q => q.p).ToList()))
            .Where(b => b.who.Count >= 2 && b.who.Contains(u)).OrderByDescending(b => b.who.Count).ToList();
        if (blasts.Count == 0) return null;
        var foes = Enemies.Where(e => e.Alive && e.Active && Vision.Shows(e)).ToList();
        bool Spared(Unit by, (Unit p, int x, int y, List<Unit> who) b, bool awake) =>       // it never throws at its own
            Enemies.Any(a => a != by && a.Alive && (a.Active || !awake) && Vision.Shows(a) && Grid.Near(b.x, b.y, a.X, a.Y, GrenadeAnim.Radius));
        int Count(Unit by, (Unit p, int x, int y, List<Unit> who) b) => HiddenFrom(b.p, by) ? 0 : b.who.Count(q => !HiddenFrom(q, by));

        var throwers = new List<Unit>(); int most = 0;
        foreach (var e in foes.Where(e => e.Grenades > 0))
        {
            var from = ThrowTiles(e, u, x, y); int best = 0;
            foreach (var b in blasts)
                if (Count(e, b) is var n && n >= 2 && n > best && !Spared(e, b, false) && from.Any(t => Util.TileDist(t.x, t.y, b.x, b.y) <= GrenadeRange
                    && !Grid.Near(t.x, t.y, b.x, b.y, GrenadeAnim.Radius) && Grid.HasLineOfSight(t.x, t.y, b.x, b.y))) best = n;
            if (best == 0) continue;
            throwers.Add(e); most = Math.Max(most, best);
        }
        if (throwers.Count > 0)
            return $"{most} TOGETHER: one frag{(throwers.Count == 1 ? $" from {throwers[0].Name}" : "")} can hit {(most == 2 ? "both" : "all " + most)}, up to 5 each";

        foreach (var e in foes.Where(e => e.HasSiege && e.ChargeTurns == 0 && e.Routed == 0))
            if (blasts.Where(b => !b.p.IsVip && GunSees(e, b.p) && !Spared(e, b, true)).Select(b => Count(e, b)).DefaultIfEmpty(0).Max() is >= 2 and var n)
                return $"{n} TOGETHER: one strike from {e.Name} can hit {(n == 2 ? "both" : "all " + n)}, a turn after it is marked";
        return null;
    }

    /// Where it can stand and still have an action to throw with: one move, over ground the squad has seen.
    List<(int x, int y)> ThrowTiles(Unit e, Unit u, int ux, int uy)
    {
        var from = new List<(int x, int y)> { (e.X, e.Y) };
        if (e.HasStatus(StatusKind.Stun)) return from;
        var cost = Grid.CostMap(e.X, e.Y, (x, y) => (x, y) == (ux, uy) || !(x == u.X && y == u.Y) && KnownOccupied(x, y, e), out _, e.MoveBudget);
        for (int x = 0; x < Grid.AW; x++)
            for (int y = 0; y < Grid.H; y++)
                if (cost[x, y] > 0 && Vision.At(x, y) != Vision.Unseen) from.Add((x, y));
        return from;
    }

    /// A hostile's frag, on its card. The MORTAR's own line says it already.
    public static string FragLine(Unit e) => e is { Alive: true, Grenades: > 0, Team: Team.Enemy } && e.Cls != "MORTAR"
        ? $"Has {(e.Grenades == 1 ? "a frag" : e.Grenades + " frags")}, and throws at two of yours who stand together" : null;

    // ── THE KILL THAT ENDS THE MISSION ──
    /// Nobody is patched up once it is over, and who is at half HP or less by then goes home wounded (Run.DebriefSurvivors). Said on the card of the last
    /// shot while somebody could still help. Null otherwise. `most`: what the shot can do at best.
    public string LastShotCost(Unit d, int most)
    {
        if (d == null || Mode != GameMode.Campaign || d.Hp > most || !(Objective == Objective.Eliminate && AliveEnemies().Count == 1 || Objective == Objective.Decapitate && d == Hvt && !Bosses.Holds(d))) return null;
        if (_run.Mission >= Run.MaxMissions) return null;       // no mission after this one
        if (!Players.Any(p => p.Alive && !p.Downed && !p.IsVip && p.Ability == AbilityKind.Heal)) return null;
        var hurt = Players.Where(p => p.Alive && !p.IsVip && !p.Downed && p.Wound == 0 && p.Hp <= p.MaxHp / 2).ToList();
        return hurt.Count == 0 ? null : hurt.Count == 1 ? $"{hurt[0].Name} GOES HOME WOUNDED" : $"{hurt.Count} GO HOME WOUNDED";
    }
}
