using System;
using System.Linq;

namespace Sightline;

/// SIGHTLINE_FORKTELE=1: what a fork on the campaign map offered and what the missions behind it cost. It reads the run and changes nothing.
///   FORK   as the next node is chosen: who is fit (hurtgo: wounded and going), and every option as kind/task/pay/light or heavy/floors; * is the one taken.
///   FDONE  a mission is over: node, task, won or not, who went and who came home.
///   FHEAL  the debrief: HP the squad is short of after field medicine, which is what a SUPPLY heal is worth; w: how much of it a wound holds back.
public static class ForkTele
{
    public static bool On;
    static int _short, _capped, _men, _fresh;
    static string Task(MissionNode n, Run r) => n.Kind == NodeKind.Event ? "EVENT" : Game.PlaysAs(n.Card.Objective, n.Mission, r).ToString();
    public static void Chosen(Run r, int id)
    {
        if (!On) return;
        var men = r.Squad.Where(u => u.Alive && !u.IsVip).ToList(); var go = men.Where(u => !u.Benched).ToList();
        string opts = string.Join(" ", r.NextNodes().Select(n => (n.Id == id ? "*" : "") + $"{n.Kind}/{Task(n, r)}/{n.Intel}/{n.Card?.EnemyDelta ?? 0}/{(n.Kind == NodeKind.Event ? 0 : Mission.TowerFloors(n.Mission, n.Card.Objective, r.MapSeed, r.Act))}"));
        Console.WriteLine($"FORK slot {Stats.Slot} act {r.Act} heat {r.StartHeat} m {r.Mission + 1} men {men.Count} wounds {men.Count(u => u.Wound > 0)} hurtgo {go.Count(u => u.Wound > 0)} short {men.Sum(u => u.MaxHp - u.Hp)} goshort {go.Sum(u => u.MaxHp - u.Hp)} intel {r.Intel} : {opts}");
    }
    public static void Done(Stats.MissionRec m)
    {
        if (On) Console.WriteLine($"FDONE slot {Stats.Slot} heat {m.Heat} m {m.Mission} {m.NodeKind} {m.Objective} win {(m.Win ? 1 : 0)} went {m.SquadStart} home {m.SquadSurvived} foes {m.EnemiesStart} turns {m.Turns}");
    }
    public static void Debrief() { _short = _capped = _men = _fresh = 0; }
    public static void Man(Unit u, int hp) { _men++; _short += u.MaxHp - hp; if (u.Wound > 0) { _fresh++; _capped += u.MaxHp - hp; } }
    public static void HealIs(Run r, bool full) { if (On) Console.WriteLine($"FHEAL slot {Stats.Slot} act {r.Act} heat {r.StartHeat} m {r.Mission} {r.CurrentNode?.Kind} supply {(full ? 1 : 0)} men {_men} wounded {_fresh} short {_short} w {_capped}"); }
}
