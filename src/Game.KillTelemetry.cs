using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// SIGHTLINE_KILLTELE=1 (with SIGHTLINE_AITELE=1): where the squad's damage comes from. It reads the board and its own counters; it draws nothing and changes nothing. One line a mission:
//   KTELE  own   HP hostiles lost in the squad's turns; foe = in their own (watch, fire); turnsown = turns of the squad
//          aimed, react   HP taken by shots that were ordered and by those of a watch, VOLLEY and the like; n and hit = shots ordered and hits
//          of `aimed`, and one HP can be in several: crit = what the crit added, line = what the specialist's rank added, back = shots after an action given back that turn,
//          hid = ambush shots
//   turns  one entry a turn of the squad with anybody in front of it: turn:HP that stood there:HP taken:kills:actions given back:hidden as it began.
//          In front = a hostile the squad saw as the turn began, or that it saw, woke, hurt or killed before it ended.
public partial class Game
{
    public static bool KillLog;
    bool KtOn => KillLog && Mode == GameMode.Campaign;
    readonly Dictionary<Unit, (int Hp, bool Front)> _kt = new(); readonly HashSet<Unit> _ktBack = new(); readonly List<string> _ktTurns = new();
    bool _ktHid, _ktOpen; int _ktBacks, _ktOwn, _ktFoe, _ktAimed, _ktReact, _ktN, _ktHit, _ktCrit, _ktLine, _ktAfter, _ktAmb, _ktTurn;

    void KtBegin() { if (!KtOn) return; _ktTurns.Clear(); _kt.Clear(); _ktOwn = _ktFoe = _ktAimed = _ktReact = _ktN = _ktHit = _ktCrit = _ktLine = _ktAfter = _ktAmb = _ktTurn = 0; _ktOpen = false; KtOpen(); }
    int KtLost() => _kt.Sum(p => Math.Max(0, p.Value.Hp - (p.Key.Alive ? p.Key.Hp : 0)));
    void KtOpen()
    {
        if (!KtOn || _ktOpen) return;
        _ktFoe += KtLost(); _kt.Clear(); _ktBack.Clear(); _ktBacks = 0; _ktHid = SquadConcealed; _ktOpen = true; _ktTurn++;
        foreach (var e in Enemies) if (e.Alive) _kt[e] = (e.Hp, Spotted(e));
    }
    void KtClose()
    {
        if (!KtOn || !_ktOpen) return;
        _ktOpen = false; int lost = KtLost(); _ktOwn += lost;
        int stood = _kt.Where(p => p.Value.Front || !p.Key.Alive || p.Key.Active || p.Key.Hp < p.Value.Hp || Spotted(p.Key)).Sum(p => p.Value.Hp);
        if (stood > 0) _ktTurns.Add($"{_ktTurn}:{stood}:{lost}:{_kt.Count(p => !p.Key.Alive)}:{_ktBacks}:{(_ktHid ? 1 : 0)}");
        foreach (var e in _kt.Keys.ToList()) _kt[e] = (e.Alive ? e.Hp : 0, false);
    }
    internal void KtBack(Unit u) { if (KtOn) { _ktBack.Add(u); _ktBacks++; } }
    /// Before the damage is taken off.
    internal void KtShot(ShotAnim s)
    {
        if (!KtOn || s.A.Team != Team.Player || s.D.Team != Team.Enemy) return;
        if (_ktOpen) _kt.TryAdd(s.D, (s.D.Hp, true));      // one that came in the middle of the turn
        if (s.Res.Odds.Ambush) BossTele.Lurked(s.D);
        int raw = s.Res.Hit ? s.Res.Damage : 0, hp = Math.Min(Bosses.Takes(s.D, raw), s.D.Hp);
        if (s.Reaction || Phase != Phase.PlayerTurn) { _ktReact += hp; return; }
        _ktN++; if (!s.Res.Hit) return;
        _ktHit++; _ktAimed += hp;
        int plain = s.Res.Crit ? Math.Max(1, (int)((raw - 1) / 1.5f)) : raw; _ktCrit += hp - Math.Min(hp, plain);
        _ktLine += hp - Math.Min(hp, Math.Max(1, raw - (int)(Specialist.Adds(Specialist.Level(s.A)) * (s.Res.Crit ? 1.5f : 1f))));
        if (_ktBack.Contains(s.A)) _ktAfter += hp;
        if (s.Res.Odds.Ambush) _ktAmb += hp;
    }
    string KillLine(Stats.MissionRec m)
    {
        if (!KtOn) return "";
        KtClose();
        return $"\nKTELE slot {Stats.Slot} m {m.Mission} win {(m.Win ? 1 : 0)} own {_ktOwn} foe {_ktFoe} turnsown {_ktTurn} aimed {_ktAimed} react {_ktReact} n {_ktN} hit {_ktHit} crit {_ktCrit} line {_ktLine} back {_ktAfter} hid {_ktAmb} turns {(_ktTurns.Count > 0 ? string.Join(",", _ktTurns) : "-")}";
    }
}
