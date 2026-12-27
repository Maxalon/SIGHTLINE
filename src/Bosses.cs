using System;

namespace Sightline;

/// WHAT A NAMED BOSS IS MADE OF, mid-boss and finale alike (every body of class ELITE). Its numbers stand in Mission.MakeMidBoss and MakeFinaleBoss.
///   Nerve   it never breaks. Its pod may, and it fights on.
///   Floor   a hit of its gun, frag or strike does at least this much, whatever its target wears: armor, plating and counter-prep stop there.
public static class Bosses
{
    public static bool Nerve = true;                // SIGHTLINE_BOSSNERVE=0: it runs with its pod
    public static int Floor = 3;                    // SIGHTLINE_BOSSFLOOR=damage; 0: armor takes its hits down to 1

    public static int MidHp = 5;                    // SIGHTLINE_MIDBOSSHP=points a mid-boss has on top of its 14 and 2 a tier

    public static bool Is(Unit u) => u is { Team: Team.Enemy, Cls: "ELITE" };
    public static bool Steady(Unit u) => Nerve && Is(u);
    /// The least a hit of `a` for `raw` leaves after the target's armor.
    public static int Least(Unit a, int raw) => Floor > 0 && Is(a) ? Math.Max(1, Math.Min(raw, Floor)) : 1;
    /// What it is, for the card under the pointer. Null for everybody else.
    public static string Line(Unit u) => !Is(u) || !u.Alive ? null : (Nerve, Floor > 0) switch
    {
        (true, true) => $"never breaks; armor cannot take its hits below {Floor}",
        (true, false) => "never breaks",
        (false, true) => $"armor cannot take its hits below {Floor}",
        _ => null,
    };
}
