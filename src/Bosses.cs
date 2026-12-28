using System;

namespace Sightline;

/// WHAT A NAMED BOSS IS MADE OF, mid-boss and finale alike (every body of class ELITE). Its numbers stand in Mission.MakeMidBoss and MakeFinaleBoss.
///   Nerve   it never breaks. Its pod may, and it fights on.
///   Hold    a mid-boss that has not fired a shot yet: what would take it to half its HP or below stops there. It rages at that moment and shoots back at
///           whoever did it (Game.BossHold.cs), so it happens once. The finale's boss has its ward for that.
///   Hunt    it always learns who shot it (Game.ShotAt), and on the way to another floor it does not dig in behind the first full cover (Ai.FloorMarch).
///   Floor   a hit of its gun, frag or strike does at least this much, whatever its target wears: armor, plating and counter-prep stop there.
public static class Bosses
{
    public static bool Nerve = true;                // SIGHTLINE_BOSSNERVE=0: it runs with its pod
    public static bool Hold = true;                 // SIGHTLINE_BOSSHOLD=0: a good squad shoots a mid-boss before it has done anything
    public static int Floor = 3;                    // SIGHTLINE_BOSSFLOOR=damage; 0: armor takes its hits down to 1

    public static bool Is(Unit u) => u is { Team: Team.Enemy, Cls: "ELITE" };
    public static bool Steady(Unit u) => Nerve && Is(u);
    /// Has it still got its hold? A squad slow enough to be shot at first has met the boss already, and pays nothing more.
    public static bool Holds(Unit u) => Hold && Is(u) && !u.IsBoss && u.Alive && !u.Enraged && !u.HasFired && u.Hp > Mark(u);
    public static int Mark(Unit u) => u.MaxHp / 2;
    /// What `dmg` really takes from it.
    public static int Takes(Unit u, int dmg) => Holds(u) ? Math.Min(dmg, u.Hp - Mark(u)) : dmg;
    /// The damage row of a shot whose best hit, a crit included, would reach the mark; null while none can.
    public static string HoldText(Unit u, ShotOdds o)
    {
        if (u == null || !Holds(u) || u.Hp - (int)MathF.Ceiling(o.DmgMaxEff * 1.5f) - 1 > Mark(u)) return null;
        int lo = Takes(u, o.DmgMinEff), hi = Takes(u, o.DmgMaxEff);
        return (lo == hi ? $"{lo}" : $"{lo}-{hi}") + $", holds at {Mark(u)}";
    }
    /// The least a hit of `a` for `raw` leaves after the target's armor.
    public static int Least(Unit a, int raw) => Floor > 0 && Is(a) ? Math.Max(1, Math.Min(raw, Floor)) : 1;
    /// What it is, for the card under the pointer. Null for everybody else.
    public static string Line(Unit u) => Holds(u) ? $"until it has fired, one hit cannot take it below {Mark(u)} HP: it stops there, rages and shoots back at once, unless pinned or dazed. " + Plain(u) : Plain(u);
    static string Plain(Unit u) => !Is(u) || !u.Alive ? null : (Nerve, Floor > 0) switch
    {
        (true, true) => $"never breaks; armor cannot take its hits below {Floor}",
        (true, false) => "never breaks",
        (false, true) => $"armor cannot take its hits below {Floor}",
        _ => null,
    };
}
