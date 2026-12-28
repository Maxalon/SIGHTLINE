using System;

namespace Sightline;

/// WHAT A NAMED BOSS IS MADE OF, mid-boss and finale alike (every body of class ELITE). Its numbers stand in Mission.MakeMidBoss and MakeFinaleBoss.
///   Nerve   it never breaks. Its pod may, and it fights on.
///   Floor   a hit of its gun, frag or strike does at least this much, whatever its target wears: armor, plating and counter-prep stop there.
///   Whole   and whatever was rolled. A graze is a near miss: armor stops at the floor there too, but a gun's low roll under it stays low.
public static class Bosses
{
    public static bool Nerve = true;                // SIGHTLINE_BOSSNERVE=0: it runs with its pod
    public static int Floor = 3;                    // SIGHTLINE_BOSSFLOOR=damage; 0: armor takes its hits down to 1

    public static bool Whole = true;                // SIGHTLINE_BOSSLEAST=0: a low roll of its gun stays below the floor, on a hit too

    public static bool Is(Unit u) => u is { Team: Team.Enemy, Cls: "ELITE" };
    public static bool Steady(Unit u) => Nerve && Is(u);
    // Whom Mission.MakeMidBoss sends for a faction, and what to know of it. The map and the briefing say it.
    static (string Name, string Says) Mid(Faction f) => f switch
    {
        Faction.Legion => ("BREAKER", "rages at low HP and again near death: burst it down"),
        Faction.Syndicate => ("BULWARK", "a shield covers its front: go round it or above it"),
        Faction.Wardens => ("WARDEN", "shells where you stand: keep moving"),
        _ => ("MARSHAL", "rages at low HP: burst it down"),
    };
    /// For a node of the map. Null: no mid-boss there.
    public static string MidLine(Run run, MissionNode n) => n.Kind is NodeKind.Event or NodeKind.Boss or NodeKind.Start
        || !Mission.MidBossFor(n.Mission, n.Kind == NodeKind.Elite, run != null && Game.IsFinalApproach(run.Map, n), false) ? null : MidLine(n.Faction);
    static string MidLine(Faction f) => $"MID-BOSS {Mid(f).Name}: {Mid(f).Says}";
    /// For the briefing: the one that stands on the board.
    public static string MidLine(System.Collections.Generic.IEnumerable<Unit> foes)
    {
        foreach (var e in foes) if (Is(e) && !e.IsBoss) return MidLine(Combat.MissionFaction).Replace(": ", " — ");
        return null;
    }

    /// The least a hit of `a` for `raw` leaves after the target's armor.
    public static int Least(Unit a, int raw, bool graze = false) => Floor > 0 && Is(a) ? Whole && !graze ? Floor : Math.Max(1, Math.Min(raw, Floor)) : 1;
    static string Hits => Whole ? $"its hits do at least {Floor}, whatever you wear; a graze can do less" : $"armor cannot take its hits below {Floor}";
    /// What it is, for the card under the pointer. Null for everybody else.
    public static string Line(Unit u) => !Is(u) || !u.Alive ? null : (Nerve, Floor > 0) switch
    {
        (true, true) => $"never breaks; {Hits}",
        (true, false) => "never breaks",
        (false, true) => Hits,
        _ => null,
    };
}
