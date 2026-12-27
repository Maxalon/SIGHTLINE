using System;

namespace Sightline;

/// WHAT A NAMED BOSS IS MADE OF, mid-boss and finale alike (every body of class ELITE). Its numbers stand in Mission.MakeMidBoss and MakeFinaleBoss.
///   Nerve   it never breaks. Its pod may, and it fights on.
public static class Bosses
{
    public static bool Nerve = true;                // SIGHTLINE_BOSSNERVE=0: it runs with its pod

    public static bool Is(Unit u) => u is { Team: Team.Enemy, Cls: "ELITE" };
    public static bool Steady(Unit u) => Nerve && Is(u);
    /// What it is, for the card under the pointer. Null for everybody else.
    public static string Line(Unit u) => Is(u) && u.Alive && Nerve ? "never breaks" : null;
}
