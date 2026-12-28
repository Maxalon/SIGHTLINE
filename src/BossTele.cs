using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// SIGHTLINE_BOSSTELE=1: what a named boss does with its life, and where the wounds of the downed go. It reads the game and changes nothing.
///   BOSS   one line a boss and mission, printed as the next mission begins or the program ends. turns: enemy turns it began awake and
///          unwarded. routed: of those, broken. entry: broken as it began the first. acts: turns it was given something to do. hurt: HP lost before the first.
///          shots, hits, dmg, max: its gun. blast, blastdmg: soldiers caught by its grenades and strikes. downs: soldiers its damage dropped.
///          held: 1 when it held at half. back: shots of `shots` it fired in the squad's turn for it.
///   DOWN   one line a soldier who went down and came home: the verb that stood them up, and the wound they brought to the barracks.
public static class BossTele
{
    public static bool On;
    sealed class Rec { public string Key; public Unit U; public bool Final; public int Turns, Routed, Entry, Hurt, Shots, Hits, Dmg, Max, Blast, BlastDmg, Downs, Floored, Held, Back; }
    static readonly List<Rec> _recs = new(); static bool _hooked;
    static readonly Dictionary<Unit, string> _verb = new();
    static Rec Of(Unit u) => _recs.FirstOrDefault(r => r.U == u);

    static void Flush()
    {
        foreach (var r in _recs)
            Console.WriteLine($"BOSS {r.Key} name {r.U.Name} final {(r.Final ? 1 : 0)} hp {r.U.MaxHp} left {(r.U.Alive ? r.U.Hp : 0)} dead {(r.U.Alive ? 0 : 1)} turns {r.Turns} routed {r.Routed} entry {r.Entry} hurt {r.Hurt} shots {r.Shots} hits {r.Hits} dmg {r.Dmg} max {r.Max} blast {r.Blast} blastdmg {r.BlastDmg} downs {r.Downs} floored {r.Floored} held {r.Held} back {r.Back}");
        _recs.Clear(); _verb.Clear();
    }
    public static void MissionBegins(Run run, IEnumerable<Unit> foes)
    {
        if (!On || run == null) return;
        Flush(); if (!_hooked) { _hooked = true; AppDomain.CurrentDomain.ProcessExit += (_, _) => Flush(); }
        foreach (var e in foes.Where(e => e.Cls == "ELITE")) _recs.Add(new Rec { Key = $"slot {Stats.Slot} m {run.Mission}", U = e, Final = e.IsBoss });
    }
    /// Its own turn begins. `broken`: before the count ticks.
    public static void Turn(Unit e, bool broken)
    {
        if (!On || Of(e) is not { } r) return;
        if (r.Turns++ == 0) { r.Entry = broken ? 1 : 0; r.Hurt = e.MaxHp - e.Hp; }
        if (broken) r.Routed++;
    }
    /// Before the damage is taken off.
    public static void Shot(Unit a, Unit d, bool hit, int dmg)
    {
        if (!On || d.Team != Team.Player || Of(a) is not { } r) return;
        r.Shots++; if (!hit) return;
        int took = Math.Min(dmg, d.Hp); r.Hits++; r.Dmg += took; r.Max = Math.Max(r.Max, took); if (took >= d.Hp) r.Downs++;
    }
    public static void Blast(Unit a, Unit d, int dmg)
    {
        if (!On || a == null || d.Team != Team.Player || d.Hp <= 0 || Of(a) is not { } r) return;
        int took = Math.Min(dmg, d.Hp); r.Blast++; r.BlastDmg += took; r.Max = Math.Max(r.Max, took); if (took >= d.Hp) r.Downs++;
    }
    public static void Held(Unit u, bool back) { if (On && Of(u) is { } r) { r.Held++; if (back) r.Back++; } }
    public static void Floored(Unit a) { if (On && Of(a) is { } r) r.Floored++; }
    public static void Stood(Unit u, string verb) { if (On) _verb[u] = verb; }
    /// After the debrief has set the wounds.
    public static void Home(Run run, IEnumerable<Unit> field)
    {
        if (!On) return;
        foreach (var u in field.Where(u => u.WasDownedThisMission && u.Alive && !u.IsVip)) Console.WriteLine($"DOWN slot {Stats.Slot} m {run.Mission} verb {_verb.GetValueOrDefault(u, "evac")} wound {u.Wound}");
    }
}
