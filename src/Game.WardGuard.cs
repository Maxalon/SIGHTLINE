using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// ITS GUARD, AND ITS ANSWER: what the boss of act 1's finale does each time its ward comes back. The roof of act 2 has its own ones who come later (Game.Roof.cs) and needs neither.
// None of it on RECRUIT: there the careless bot won 5 of 100 finales more with the guard alone, which makes the first half lighter, and 5 fewer with both.
//
//   Guard    the two of its retinue are not on the board while the relays stand. The first time the ward comes back they step out beside it, one for every three
//            soldiers on their feet: a squad that is nearly gone meets fewer than there were. They are its bodyguard, so hits on it are softer while they live, and
//            whoever is not at the relay has somebody to shoot at. The relay stage is two bodies lighter; nobody is added to the force. SIGHTLINE_WARDGUARD=0.
//   Answer   it shoots back at whoever brought the ward back, or throws its frag at them, and the second time it shells the relay that burns: the strike lands as the
//            turn ends in which that relay can be cut, and dies with it. Not while it is pinned or dazed. SIGHTLINE_WARDANSWER=0.
public partial class Game
{
    public static int WardGuard = 2;         // how many wait in the ward
    public static bool WardAnswer = true;
    const int GuardPer = 3;                  // soldiers on their feet for each that steps out
    const float GuardWalk = 10f;             // steps from the mid-boss: two tiles away and behind a wall is another room
    /// The mid-boss' guard comes from round the corner, and not nearer to the squad than the boss is where there is a choice. SIGHTLINE_GUARDCLOSE=0.
    public static bool GuardClose = true;

    int GuardNow => RoofFight ? 0 : Math.Min(HeldBack, Players.Count(p => p.Alive && !p.Downed && !p.IsVip) / GuardPer);
    static string Guards(int n) => n == 1 ? "1 of its guard steps out" : $"{n} of its guard step out";
    /// It can be pinned: then it does nothing about it.
    public bool WardShootsBack => WardAnswer && _relays && !RoofFight && Relight && !Sightline.Heat.IsRecruit(HeatLevel);
    /// Its strike lies on the relay that burns.
    public bool RelayShelled => RelayLit && Hvt is { Alive: true, ChargeTurns: > 0 } b && (b.ChargeX, b.ChargeY) == SabotageSites[_lit];

    /// The ward is back, `_wardBacks` counts this time already and the relay burns. What the boss does about it, for the banner; null: nothing.
    string WardAnswers(Unit boss)
    {
        // they step out when the blow is over: it may be a blast that is still going through the hostiles
        string guard = GuardNow > 0 ? Guards(GuardNow) : null; if (!RoofFight && _reserve.Count > 0) Enqueue(new VerbAnim(g => g.GuardSteps(Hvt), 0f), AnimOwner);
        if (!WardShootsBack || !Able(boss)) return guard;
        bool shell = _wardBacks == 2 && boss.ChargeTurns == 0 && RelayLit;
        if (shell) { CallStrike(boss, SabotageSites[_lit].x, SabotageSites[_lit].y, SiegeFuse + (Phase == Phase.PlayerTurn ? 1 : 0)); BossTele.Did(boss, "siege-relay", _turnCount); }
        int frags = boss.Grenades; bool shot = Retort(boss, frag: true); if (shot) RtNote("answer");
        return string.Join(", ", new[] { boss.Grenades < frags ? "it throws its frag" : shot ? "it shoots back" : null, shell ? "it shells the relay" : null, guard }.Where(s => s != null)) is { Length: > 0 } said ? said : null;
    }

    /// In their own turn (a watch brought the ward back) they only step out: the squad sees them before they act.
    void GuardSteps(Unit boss)
    {
        int n = GuardNow; if (_reserve.Count > n) _reserve.RemoveRange(n, _reserve.Count - n);
        if (n == 0 || boss is not { Alive: true }) { _reserve.Clear(); return; }
        bool body = boss.IsBoss;       // the finale's are its bodyguard: hits on it are softer while they live
        var walk = Grid.CostMap(boss.X, boss.Y, null, out _, 99999);
        var men = Players.Where(p => p.Alive && !p.Downed && !p.IsVip).ToList(); var near = men.OrderBy(p => Util.TileDist(p.X, p.Y, boss.X, boss.Y)).First();
        float Nearest(int x, int y) => men.Min(p => Util.TileDist(p.X, p.Y, x, y));
        // near enough to guard it; then where the squad has a line on them, and behind something
        var at = Enumerable.Range(0, Grid.AW * Grid.H).Select(k => (x: k % Grid.AW, y: k / Grid.AW))
            .Where(t => walk[t.x, t.y] > 0 && Grid.IsFloor(t.x, t.y) && !IsOccupiedByOther(t.x, t.y, null) && !Grid.IsFire(t.x, t.y) && !Grid.Barrel[t.x, t.y])
            .OrderBy(t => Util.ChebyDist(t.x, t.y, boss.X, boss.Y) <= Combat.HvtGuardRange && !(GuardClose && !body && walk[t.x, t.y] > GuardWalk) ? 0 : walk[t.x, t.y]).ThenBy(t => SquadSeesTile(t.x, t.y) ? 0 : 1)
            .ThenBy(t => GuardClose && !body && Nearest(t.x, t.y) < Nearest(boss.X, boss.Y) ? 1 : 0)
            .ThenByDescending(t => Grid.GetCover(t.x, t.y, near.X, near.Y).Level).ThenBy(t => walk[t.x, t.y]).ThenBy(t => t.x * 100 + t.y).Take(n).ToList();
        if (body) { _hvtGuards.Clear(); foreach (var e in Enemies) e.IsHvtGuard = false; }
        foreach (var to in at)
        {
            var e = _reserve[0]; _reserve.RemoveAt(0);
            (e.X, e.Y) = to; e.PodId = boss.PodId; e.Alert = AlertLevel.Alert; e.SyncPos(); e.BeginTurn(); if (Phase == Phase.EnemyTurn) e.ActionsLeft = 0; e.OnOverwatch = false; e.IsHvtGuard = body;
            if (!body && !SquadSeesTile(e.X, e.Y)) _unmet.Add(e);
            Enemies.Add(e); if (body) _hvtGuards.Add(e);
            if (Vision.Shows(e)) Fx.Burst(e.Pos, Pal.Suspect, 16, 180f, 0.5f, 3.5f, true);
        }
        _podOrig[boss.PodId] = 1 + at.Count; RtNote("guard", at.Count);
        RefreshCombatRoster(); RefreshContacts(); UpdateHvtGuard();
        if (!body) SayStepped(boss, Enemies.Skip(Enemies.Count - at.Count));
        Learn(boss.PodId, near, near.X, near.Y);
    }

    /// The mid-boss' guard: they were just there, unmarked, and could be taken for hostiles one had overlooked.
    void SayStepped(Unit boss, IEnumerable<Unit> who)
    {
        _stepped.Clear(); _stepped.AddRange(who); _steppedTurn = _turnCount + (Phase == Phase.EnemyTurn ? 1 : 0);
        foreach (var e in _stepped.Where(Vision.Shows))
        {
            Fx.PopText(e.Pos + new System.Numerics.Vector2(0, -34), "STEPS OUT", Pal.Suspect, 18f);
            Stats.Log(_turnCount, (int)Team.Enemy, Vision.Shows(boss) ? $"{e.Name} steps out: {boss.Name}'s guard" : $"{e.Name} steps out");
        }
    }

    // ── words ──
    string AnswerBrief => (HeldBack > 0 && !RoofFight, WardShootsBack) switch
    {
        (true, true) => $"4. Each time it shoots back or throws its frag, unless pinned or dazed. First its guard steps out, one for every {GuardPer} of you standing. The second time it shells the relay: cut it and get clear.",
        (true, false) => $"4. The first time, its guard steps out: one for every {GuardPer} of you standing.",
        (false, true) => "4. Each time it shoots back or throws its frag, unless pinned or dazed. The second time it shells the relay: cut it and get clear.",
        _ => null,
    };
    /// What the next return of the ward brings, a sentence with a space before it; empty when nothing does.
    string NextAnswer => NextRelay < 0 || RoofFight ? "" : string.Join(" and ", new[] { WardShootsBack ? "it shoots back unless pinned or dazed" : null, WardShootsBack && _wardBacks == 1 ? "it shells that relay" : null, GuardNow > 0 ? Guards(GuardNow) : null }.Where(s => s != null)) is { Length: > 0 } s
        ? $" Then {s}." : "";
}
