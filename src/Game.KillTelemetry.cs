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
//   KSQD   how the work is spread, one entry a soldier who began the mission: name:class:line:level of it:every piece, joined by +:HP taken by aimed shots:by PIERCE:by CERTAIN SHOT:on watch:by blasts:kills
//          :what crits added:what the specialist's rank added:after an action given back:most in one turn:what had stood in front in that turn:times shot at
//          :turns of the squad with a hostile in front, standing:of those, the best thing they did: hurt, missed, watched, other use (mark, pin, heal, item, verb), task, hunkered or reloaded, only moved, nothing
//          :the last two again, of turns that ended with a hostile in front still up. HP lost to fire, falls and barrels is nobody's: left.
//   KFOE   every hostile that was hurt by a soldier: class:max HP:dead:boss:blows, a blow is the verb's first letters and the HP it took (w = on watch and other reactions); then how often a mate shot back at a kill and the damage orders of the mission by name
//   KBOSS  a named boss that was hurt: name final hp dead by soldier/HP/turn for every blow
public partial class Game
{
    public static bool KillLog;
    bool KtOn => KillLog && Mode == GameMode.Campaign;
    readonly Dictionary<Unit, (int Hp, bool Front)> _kt = new(); readonly HashSet<Unit> _ktBack = new(); readonly List<string> _ktTurns = new();
    bool _ktHid, _ktOpen; int _ktBacks, _ktOwn, _ktFoe, _ktAimed, _ktReact, _ktN, _ktHit, _ktCrit, _ktLine, _ktAfter, _ktAmb, _ktTurn, _ktAnswers;

    sealed class KtMan { public Unit U; public string Who, Did = ""; public int Aim, Pierce, Sure, React, Blast, Kills, Crit, Line, Back, Most, Stood, In, Hot, Now; public readonly int[] Best = new int[8], Idle = new int[2]; public string Verb = ""; }
    readonly List<KtMan> _ktMen = new(); readonly List<(Unit On, KtMan By, int Hp, int Turn)> _ktBoss = new();
    readonly Dictionary<Unit, List<string>> _ktFoes = new(); readonly Dictionary<string, int> _ktOrders = new();
    string KtFoeLine(string key) => $"\nKFOE {key} foes {(_ktFoes.Count == 0 ? "-" : string.Join(",", _ktFoes.Select(p => $"{p.Key.Cls}:{p.Key.MaxHp}:{(p.Key.Alive ? 0 : 1)}:{(p.Key.IsBoss || Bosses.Is(p.Key) ? 1 : 0)}:{string.Join("/", p.Value)}")))} answers {_ktAnswers} orders {(_ktOrders.Count == 0 ? "-" : string.Join(",", _ktOrders.Select(p => $"{p.Key.Replace(' ', '_')}:{p.Value}")))}";
    KtMan KtOf(Unit u) => _ktMen.Find(m => m.U == u);
    static int KtKind(string v) => v switch
    {
        "SHOOT" or "BARREL" or "PIERCE" or "CERTAIN SHOT" or "SWEEP" or "SCYTHE" or "GRENADE" => 1,
        "OVERWATCH" or "FOCUS" or "BRACE" or "KILL LANE" or "DIG IN" or "FINAL FIRE" => 2,
        "HACK" or "PLANT" or "BEACON" or "EXTRACT" or "GRAB" or "PASS" or "BOARD" or "INTEL" or "CALLEVAC" => 4,
        "HUNKER" or "RELOAD" => 5,
        "MOVE" or "VAULT" or "SLIPSTREAM" or "BLITZ" or "RUNGUN" or "RUN & GUN" or "FURY" or "SHADOW" or "STEADY" or "REARM" => 6,
        _ => 3,
    };
    /// Every order, by name. The one who does it is the one selected: the bots select before they act.
    void KtDid(string verb) { if (_ktOpen && KtKind(verb) == 1) _ktOrders[verb] = _ktOrders.GetValueOrDefault(verb) + 1; if (_ktOpen && KtOf(Selected) is { } m) { m.Verb = verb; m.Did += (char)('0' + KtKind(verb)); } }
    /// After the damage is taken off, ward and hold included.
    internal void KtTook(Unit a, Unit d, int dmg, ShotAnim s = null)
    {
        if (!KtOn || dmg <= 0 || d.Team != Team.Enemy || KtOf(a) is not { } m) return;
        int hp = dmg + Math.Min(0, d.Hp); if (hp <= 0) return;
        bool own = _ktOpen && s is not { Reaction: true };
        if (s == null) m.Blast += hp; else if (!own) m.React += hp; else if (m.Verb == "PIERCE") m.Pierce += hp; else if (m.Verb == "CERTAIN SHOT") m.Sure += hp; else m.Aim += hp;
        if (!_ktFoes.TryGetValue(d, out var blows)) _ktFoes[d] = blows = new();
        blows.Add((s == null ? "b" : !own ? "w" : m.Verb switch { "PIERCE" => "p", "CERTAIN SHOT" => "c", "SWEEP" => "s", "SCYTHE" => "y", _ => "a" }) + hp);
        if (own) { m.Now += hp; m.Did += '0'; }
        if (s != null)
        {
            int plain = s.Res.Crit ? Math.Max(1, (int)((dmg - 1) / 1.5f)) : dmg; m.Crit += hp - Math.Min(hp, plain);
            m.Line += hp - Math.Min(hp, Math.Max(1, dmg - (int)(Specialist.Adds(Specialist.Level(a)) * (s.Res.Crit ? 1.5f : 1f)))); if (own && _ktBack.Contains(a)) m.Back += hp;
        }
        if (d.Hp <= 0) m.Kills++;
        if (Bosses.Is(d)) _ktBoss.Add((d, m, hp, _turnCount));
    }
    void KtMenOver(int stood)
    {
        bool left = _kt.Keys.Any(e => e.Alive && (e.Active || Spotted(e)));
        foreach (var m in _ktMen)
        {
            if (stood > 0 && m.U.Alive && !m.U.Downed)
            {
                int best = m.Did.Length == 0 ? 7 : m.Did.Min() - '0'; m.Hot++; m.Best[best]++; if (left && best >= 6) m.Idle[best - 6]++;
                if (m.Now > m.Most) (m.Most, m.Stood) = (m.Now, stood);
            }
            m.Did = ""; m.Now = 0;
        }
    }
    void KtMenBegin()
    {
        _ktMen.Clear(); _ktBoss.Clear(); _ktFoes.Clear(); _ktOrders.Clear(); _ktAnswers = 0; _idTurns.Clear(); _idHead = ""; Stats.OnAction = KtDid;
        foreach (var u in Players.Where(p => p.Alive && !p.IsVip))
        {
            int l = Specialist.Level(u);
            _ktMen.Add(new KtMan { U = u, Who = $"{u.Name.Replace(' ', '_')}:{u.Cls}:{Specialist.Name(Specialist.Of(u, _run.Doctrines).Line)}:{l}:{string.Join("+", u.Ups.Select(i => i.ToString()))}" });
        }
    }
    string KtMenLine(string key) => $"\nKSQD {key} men " + string.Join(" ", _ktMen.Select(m => $"{m.Who}:{m.Aim}:{m.Pierce}:{m.Sure}:{m.React}:{m.Blast}:{m.Kills}:{m.Crit}:{m.Line}:{m.Back}:{m.Most}:{m.Stood}:{m.In}:{m.Hot}:{string.Join("/", m.Best)}:{string.Join("/", m.Idle)}"))
        + string.Concat(_ktBoss.GroupBy(b => b.On).Select(g => $"\nKBOSS {key} name {g.Key.Name.Replace(' ', '_')} final {(g.Key.IsBoss ? 1 : 0)} hp {g.Key.MaxHp} dead {(g.Key.Alive ? 0 : 1)} by {string.Join(",", g.Select(b => $"{b.By.U.Name.Replace(' ', '_')}/{b.Hp}/{b.Turn}"))}"));

    void KtBegin() { if (!KtOn) return; KtMenBegin(); SaBegin(); _ktTurns.Clear(); _kt.Clear(); _ktOwn = _ktFoe = _ktAimed = _ktReact = _ktN = _ktHit = _ktCrit = _ktLine = _ktAfter = _ktAmb = _ktTurn = 0; _ktOpen = false; KtOpen(); }
    int KtLost() => _kt.Sum(p => Math.Max(0, p.Value.Hp - (p.Key.Alive ? p.Key.Hp : 0)));
    void KtOpen()
    {
        if (!KtOn || _ktOpen) return;
        _ktFoe += KtLost(); _kt.Clear(); _ktBack.Clear(); _ktBacks = 0; _ktHid = SquadConcealed; _ktOpen = true; _ktTurn++;
        foreach (var e in Enemies) if (e.Alive) _kt[e] = (e.Hp, Spotted(e));
        IdOpen();
    }
    void KtClose()
    {
        if (!KtOn || !_ktOpen) return;
        _ktOpen = false; int lost = KtLost(); _ktOwn += lost;
        int stood = _kt.Where(p => p.Value.Front || !p.Key.Alive || p.Key.Active || p.Key.Hp < p.Value.Hp || Spotted(p.Key)).Sum(p => p.Value.Hp);
        IdClose(); SaDead(); KtMenOver(stood);
        if (stood > 0) _ktTurns.Add($"{_ktTurn}:{stood}:{lost}:{_kt.Count(p => !p.Key.Alive)}:{_ktBacks}:{(_ktHid ? 1 : 0)}");
        foreach (var e in _kt.Keys.ToList()) _kt[e] = (e.Alive ? e.Hp : 0, false);
    }
    internal void KtBack(Unit u) { if (KtOn) { _ktBack.Add(u); _ktBacks++; } }
    /// Before the damage is taken off.
    internal void KtShot(ShotAnim s)
    {
        if (KtOn && KtOf(s.D) is { } aimedAt) aimedAt.In++;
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
        return $"\nKTELE slot {Stats.Slot} m {m.Mission} win {(m.Win ? 1 : 0)} own {_ktOwn} foe {_ktFoe} turnsown {_ktTurn} aimed {_ktAimed} react {_ktReact} n {_ktN} hit {_ktHit} crit {_ktCrit} line {_ktLine} back {_ktAfter} hid {_ktAmb} turns {(_ktTurns.Count > 0 ? string.Join(",", _ktTurns) : "-")}" + KtMenLine($"slot {Stats.Slot} m {m.Mission} win {(m.Win ? 1 : 0)}") + KtFoeLine($"slot {Stats.Slot} m {m.Mission} win {(m.Win ? 1 : 0)}") + IdLine($"slot {Stats.Slot} m {m.Mission} win {(m.Win ? 1 : 0)}", m.Win) + SaLine($"slot {Stats.Slot} m {m.Mission} win {(m.Win ? 1 : 0)}", m.Win);
    }
}
