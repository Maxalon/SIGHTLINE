using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// SIGHTLINE_LINETELE=1: what the squad's upgrade lines (Specialist.cs) look like and what they pay. It reads the game and changes nothing.
///   LINE     as a mission begins, one entry a soldier in the field: name:line:count:own pieces of it:level:longest line of own pieces alone:every line as long as the longest
///   LINEDMG  as it is over: HP the squad's shots took, how much of that is the line bonus, HP shots took from the squad, how much the bonus kept off
///   LINEOFFER  a hand of doctrines or perks the bot was dealt, and which it took (-1 = none)
///   LINEUP   a pick that made somebody more than they were: a doctrine or a piece, and how many soldiers rose
public static class LineTele
{
    public static bool On;
    static string _key; static int _dealt, _bonus, _taken, _saved; static bool _hooked;

    static void Flush()
    {
        if (_key != null) Console.WriteLine($"LINEDMG {_key} dealt {_dealt} bonus {_bonus} taken {_taken} saved {_saved}");
        _key = null; _dealt = _bonus = _taken = _saved = 0;
    }
    public static void MissionBegins(Run run, IEnumerable<Unit> field)
    {
        if (!On || run == null) return;
        Flush(); if (!_hooked) { _hooked = true; AppDomain.CurrentDomain.ProcessExit += (_, _) => Flush(); }
        _key = $"slot {Stats.Slot} m {run.Mission}";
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
        if (a.Team == Team.Player && Specialist.Level(a) is var l) { int eff = Math.Min(dmg, d.Hp); _dealt += eff; _bonus += eff - Math.Min(Math.Max(1, dmg - l * Specialist.Damage), eff); }
        else if (d.Team == Team.Player)
        {
            _taken += Math.Min(dmg, d.Hp); int raw = d.Armor + Upgrades.Sum(d, Stat.Armor);
            _saved += Math.Min(Combat.ArmorCap, raw + Specialist.Level(d) * Specialist.Armor) - Math.Min(Combat.ArmorCap, raw);
        }
    }
    public static void Pick(Run run, string what, int rose) { if (On && rose > 0) Console.WriteLine($"LINEUP slot {Stats.Slot} m {run.Mission} by {what} rose {rose}"); }
    public static void Offer(Run run, string what, IEnumerable<UpId> hand, int took) { if (On) Console.WriteLine($"LINEOFFER slot {Stats.Slot} m {run.Mission} {what} {string.Join(",", hand)} took {took}"); }
}
