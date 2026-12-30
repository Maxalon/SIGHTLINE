using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// SIGHTLINE_LINETELE=1: what the squad's upgrade lines (Specialist.cs) look like and what they pay. It reads the game and changes nothing.
///   LINE     as a mission begins, one entry a soldier in the field: name:line:count:own pieces of it:level:longest line of own pieces alone:every line as long as the longest
///   LINEDMG  as it is over: HP the squad's shots took, how much of that is the line bonus, HP shots took from the squad, how much the bonus kept off
///   LINEOFFER  a hand of doctrines or perks the bot was dealt, and which it took (-1 = none)
///   LINEACT  actions given back: soldier-turns (all / with a hostile awake), how many had one, how many two or more, by source, and by the soldier's
///            line as line:turns:actions; contacts = pods that woke, wiped = of those, dead to the last before any of them had acted once
///   LINEUP   a pick that made somebody more than they were: a doctrine or a piece, and how many soldiers rose
public static class LineTele
{
    public static bool On;
    static string _key; static int _dealt, _bonus, _taken, _saved; static bool _hooked;

    static void Flush()
    {
        if (_key != null) Console.WriteLine($"LINEDMG {_key} dealt {_dealt} bonus {_bonus} taken {_taken} saved {_saved}");
        if (_key != null) { FlushActs(); ArmorTele.Flush(_key); }
        _key = null; _dealt = _bonus = _taken = _saved = 0;
    }
    public static void MissionBegins(Run run, IEnumerable<Unit> field, IEnumerable<Unit> foes)
    {
        if (!On || run == null) return;
        Flush(); if (!_hooked) { _hooked = true; AppDomain.CurrentDomain.ProcessExit += (_, _) => Flush(); }
        _key = $"slot {Stats.Slot} m {run.Mission}"; _run = run; _field = field.ToList(); See(foes); ArmorTele.Begin(_field);
        Console.WriteLine($"LINE {_key} doctrines {string.Join(",", run.Doctrines.Select(d => Upgrades.Of(d)?.Code))} squad " + string.Join(" ", field.Where(u => u.Alive && !u.IsVip).Select(u =>
        {
            var (t, n) = Specialist.Of(u, run.Doctrines);
            int own = u.Ups.Count(id => Upgrades.Works(id) && Upgrades.Of(id) is { } r && r.Kind != UpKind.Utility && (r.Tags & t) != 0);
            return $"{u.Name.Replace(' ', '_')}:{(n == 0 ? "-" : Specialist.Name(t))}:{n}:{own}:{Specialist.Level(u)}:{Specialist.Of(u, Array.Empty<UpId>()).Count}:{string.Join("+", Specialist.Longest(u, run.Doctrines).Select(Specialist.Name))}";
        })));
    }
    /// Before the damage is taken off.
    public static void Shot(Unit a, Unit d, bool hit, int dmg)
    {
        if (!On || !hit) return;
        if (a.Team == Team.Player && Specialist.Level(a) is var l) { int eff = Math.Min(dmg, d.Hp); _dealt += eff; _bonus += eff - Math.Min(Math.Max(1, dmg - Specialist.Adds(l)), eff); }
        else if (d.Team == Team.Player)
        {
            _taken += Math.Min(dmg, d.Hp); int raw = d.Armor + Upgrades.Sum(d, Stat.Armor);
            _saved += Math.Min(Combat.ArmorCap, raw + Specialist.Level(d) * Specialist.Armor) - Math.Min(Combat.ArmorCap, raw);
        }
    }
    public static void Pick(Run run, string what, int rose) { if (On && rose > 0) Console.WriteLine($"LINEUP slot {Stats.Slot} m {run.Mission} by {what} rose {rose}"); }
    public static void Offer(Run run, string what, IEnumerable<UpId> hand, int took) { if (On) Console.WriteLine($"LINEOFFER slot {Stats.Slot} m {run.Mission} {what} {string.Join(",", hand)} took {took}"); }

    // ---- actions given back, and contacts that never got to act ----
    static Run _run; static List<Unit> _field = new(); static int _turns, _hot, _one, _more;
    static readonly Dictionary<Unit, int> _back = new(); static readonly SortedDictionary<string, int> _from = new(StringComparer.Ordinal), _lineTurns = new(StringComparer.Ordinal), _lineBack = new(StringComparer.Ordinal);
    static readonly Dictionary<int, HashSet<Unit>> _pods = new(); static readonly HashSet<int> _acted = new();
    public static void Refund(Unit u, string from) { if (!On) return; _back[u] = _back.GetValueOrDefault(u) + 1; _from[from] = _from.GetValueOrDefault(from) + 1; }
    public static void Acted(Unit e) { if (On && e.PodId >= 0) _acted.Add(e.PodId); }
    static void See(IEnumerable<Unit> foes) { foreach (var e in foes) if (e.PodId >= 0) { if (!_pods.TryGetValue(e.PodId, out var p)) _pods[e.PodId] = p = new(); p.Add(e); } }
    public static void TurnOver(IEnumerable<Unit> foes)
    {
        if (!On || _key == null) return;
        See(foes); bool hot = _back.Count > 0 || foes.Any(e => e.Alive && e.Active);
        foreach (var u in _field)
        {
            if (u.IsVip || !u.Alive || u.Downed) continue;
            int n = _back.GetValueOrDefault(u); var l = Specialist.Of(u, _run.Doctrines).Line; string k = l == Tag.None ? "-" : Specialist.Name(l);
            _turns++; if (!hot) continue; _hot++; if (n == 1) _one++; else if (n > 1) _more++;
            _lineTurns[k] = _lineTurns.GetValueOrDefault(k) + 1; _lineBack[k] = _lineBack.GetValueOrDefault(k) + n;
        }
        _back.Clear();
    }
    static void FlushActs()
    {
        if (_back.Count > 0) TurnOver(Array.Empty<Unit>());         // the turn that won it
        var woke = _pods.Where(p => p.Value.Any(e => !e.Alive || e.Active)).ToList();
        Console.WriteLine($"LINEACT {_key} turns {_turns} hot {_hot} one {_one} more {_more} from {string.Join(",", _from.Select(f => $"{f.Key}:{f.Value}"))} lines {string.Join(",", _lineTurns.Select(f => $"{f.Key}:{f.Value}:{_lineBack[f.Key]}"))}"
            + $" contacts {woke.Count} wiped {woke.Count(p => !_acted.Contains(p.Key) && p.Value.All(e => !e.Alive))}");
        _turns = _hot = _one = _more = 0; _back.Clear(); _from.Clear(); _lineTurns.Clear(); _lineBack.Clear(); _pods.Clear(); _acted.Clear();
    }
}
