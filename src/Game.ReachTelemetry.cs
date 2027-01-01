using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// REACHTELE: one line a mission with SIGHTLINE_AITELE=1. It reads the board and its own counters; it draws nothing and changes nothing.
//   uses   one entry a PIERCE (P) or CERTAIN SHOT (C): turn/verb/one part a hostile on the line, joined by +, the one it was aimed at first:
//          tiles off:walls between:seen (1) or not (0) as the order was given:awake:HP it took:dead:HP it had
//   foe    one entry a shot of a hostile: turn:seen (1) or not as it was ordered:tiles off:hit, 2 a crit, 0 a miss:HP it took:down:1 in a soldier's turn or on a move (watch, shot back):its gun:1 if it had never been seen
public partial class Game
{
    sealed class RxHit { public Unit On; public int Far, Walls, Hp, Had; public bool Seen, Awake; }
    readonly List<(string Head, Unit By, List<RxHit> On)> _rxUses = new(); readonly List<string> _rxFoe = new(); readonly HashSet<Unit> _rxEver = new();
    bool RxOn => AiTele.On && Mode == GameMode.Campaign;

    void RxBegin() { _rxUses.Clear(); _rxFoe.Clear(); _rxEver.Clear(); }
    void RxUse(char verb, Unit u, Unit at, IEnumerable<Unit> line)
    {
        if (!RxOn) return;
        _rxUses.Add(($"{_turnCount}/{verb}", u, line.OrderByDescending(e => e == at).Select(e =>
        {
            float far = Util.TileDist(u.X, u.Y, e.X, e.Y);
            return new RxHit { On = e, Far = (int)MathF.Round(far), Walls = WallsTo(u, e), Seen = SeesNow(e), Awake = e.Active, Had = e.Hp };
        }).ToList()));
    }
    internal void RxTook(ShotAnim s)
    {
        if (!RxOn) return;
        int took = s.Res.Hit ? Math.Max(0, s.Res.Damage + Math.Min(0, s.D.Hp)) : 0;
        if (s.A.Team == Team.Player) { if (s.Quick) for (int i = _rxUses.Count - 1; i >= 0; i--) if (_rxUses[i].By == s.A) { if (_rxUses[i].On.Find(h => h.On == s.D) is { } h) h.Hp += took; break; } return; }
        if (s.D.Team == Team.Player) _rxFoe.Add($"{_turnCount}:{(s.Res.Dark ? 0 : 1)}:{MathF.Round(Util.TileDist(s.A.X, s.A.Y, s.D.X, s.D.Y))}:{(!s.Res.Hit ? 0 : s.Res.Crit ? 2 : 1)}:{took}:{(s.D.Hp <= 0 ? 1 : 0)}:{(s.Reaction ? 1 : 0)}:{s.A.Weapon.Kind}:{(s.Res.Dark && !_rxEver.Contains(s.A) ? 1 : 0)}");
    }
    string RxLine(Stats.MissionRec m) => !RxOn ? "" : $"\nREACHTELE slot {Stats.Slot} heat {m.Heat} m {m.Mission} obj {m.Objective} win {(m.Win ? 1 : 0)} turns {m.Turns} board {Grid.W}x{Grid.H} uses "
        + (_rxUses.Count == 0 ? "-" : string.Join(",", _rxUses.Select(s => s.Head + "/" + string.Join("+", s.On.Select(h => $"{h.Far}:{h.Walls}:{(h.Seen ? 1 : 0)}:{(h.Awake ? 1 : 0)}:{h.Hp}:{(h.Had > 0 && h.Hp >= h.Had ? 1 : 0)}:{h.Had}")))))
        + " foe " + (_rxFoe.Count == 0 ? "-" : string.Join(",", _rxFoe));
}
