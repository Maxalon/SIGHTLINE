using System;

namespace Sightline;

/// WHAT A NAMED BOSS IS MADE OF, mid-boss and finale alike (every body of class ELITE). Its numbers stand in Mission.MakeMidBoss and MakeFinaleBoss.
///   Nerve   it never breaks. Its pod may, and it fights on.
///   Hold    a mid-boss that has not fired a shot yet: what would take it to half its HP or below stops there. It rages at that moment and shoots back at
///           whoever did it (Game.BossHold.cs), so it happens once. The finale's boss has its ward for that.
///   Stands  in missions 8 and 9 of act 1, above RECRUIT, it holds there fired or not, behind a ward for a round, and two of its group step out (Game.MidStand.cs).
///   Opens   and it answers as what it is: a WARDEN calls a strike on them, a BULWARK turns its shield. A WARDEN's first strike goes at a single soldier as well. Not on RECRUIT.
///   Hunt    it always learns who shot it (Game.ShotAt), and on the way to another floor it does not dig in behind the first full cover (Ai.FloorMarch).
///   Floor   a hit of its gun, frag or strike does at least this much, whatever its target wears: armor, plating and counter-prep stop there.
///   Whole   and whatever was rolled. A graze is a near miss: armor stops at the floor there too, but a gun's low roll under it stays low.
public static class Bosses
{
    public static bool Nerve = true;                // SIGHTLINE_BOSSNERVE=0: it runs with its pod
    public static bool Hold = true;                 // SIGHTLINE_BOSSHOLD=0: a good squad shoots a mid-boss before it has done anything
    public static int Floor = 3;                    // SIGHTLINE_BOSSFLOOR=damage; 0: armor takes its hits down to 1

    public static bool Opens = true;                // SIGHTLINE_BOSSOPENS=0: a mid-boss that holds at half answers with its gun alone, and a WARDEN shells groups only. RECRUIT is always so (Game.BossOpens)
    /// Its first strike goes at a single soldier too. No strike has been called while its aim is still where it was made, on the corner of the board.
    public static bool Opening(Unit u) => Is(u) && !u.IsBoss && !u.HasFired && u.ChargeX == 0 && u.ChargeY == 0;

    public static bool Whole = true;                // SIGHTLINE_BOSSLEAST=0: a low roll of its gun stays below the floor, on a hit too

    public static bool Is(Unit u) => u is { Team: Team.Enemy, Cls: "ELITE" };
    public static bool Steady(Unit u) => Nerve && Is(u);
    // Whom Mission.MakeMidBoss sends for a faction, and what to know of it. The map and the briefing say it.
    static (string Name, string Says) Mid(Faction f) => f switch
    {
        Faction.Legion => ("BREAKER", Hold ? "at half HP it shoots back: pin or daze it first" : "rages at low HP and again near death: burst it down"),
        Faction.Syndicate => ("BULWARK", "a shield covers its front: go round it or above it"),
        Faction.Wardens => ("WARDEN", "shells where you stand: keep moving"),
        _ => ("MARSHAL", Hold ? "at half HP it shoots back: pin or daze it first" : "rages at low HP: burst it down"),
    };
    /// For a node of the map. Null: no mid-boss there.
    public static string MidLine(Run run, MissionNode n) => n.Kind is NodeKind.Event or NodeKind.Boss or NodeKind.Start
        || !Mission.MidBossFor(n.Mission, n.Kind == NodeKind.Elite, run != null && Game.IsFinalApproach(run.Map, n), false) ? null : MidLine(n.Faction) + (Game.StandsAt(run, n.Mission) ? $". Down to half, {(Game.MidWard > 0 ? "a ward covers it for a turn" : "")}{(Game.MidWard > 0 && Game.MidGuard > 0 ? " and " : "")}{(Game.MidGuard > 0 ? "its guard may step out" : "")}" : "");
    static string MidLine(Faction f) => $"MID-BOSS {Mid(f).Name}: {Mid(f).Says}";
    /// For the briefing: the one that stands on the board.
    public static string MidLine(System.Collections.Generic.IEnumerable<Unit> foes)
    {
        foreach (var e in foes) if (Is(e) && !e.IsBoss) return MidLine(Combat.MissionFaction).Replace(": ", " — ");
        return null;
    }

    /// Has it still got its hold? A squad slow enough to be shot at first has met the boss already, and pays nothing more.
    public static bool Holds(Unit u) => Hold && Is(u) && !u.IsBoss && u.Alive && (u.Stands && Game.MidWard > 1 || !u.Enraged && !u.HasFired) && u.Hp > Mark(u);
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
    public static int Least(Unit a, int raw, bool graze = false) => Floor > 0 && Is(a) ? Whole && !graze ? Floor : Math.Max(1, Math.Min(raw, Floor)) : 1;
    static string Hits => Whole ? $"its hits do at least {Floor} (a graze less), whatever you wear" : $"armor cannot take its hits below {Floor}";
    /// What a mid-boss does and what answers it, in one line: for its arrival (Game.Arrival.cs) and the head of its card. Nothing here that RECRUIT leaves out.
    public static string Meets(Unit u) =>
        u.HasSiege ? "shells marked tiles: step off them, or kill it before they land"
        : u.HasShieldArc ? "a shield covers its front: go round it or above it"
        : Holds(u) ? "at half HP it shoots back: pin or daze it first"
        : u.Frenzied || u.Enraged && !u.RagesTwice ? "in a rage: kill it before it shoots again" : u.Enraged ? "in a rage, and it rages once more near death: burst it down" : "rages at low HP: burst it down";
    /// Its card is all its own, with the answer first, and does without the manual's line for every named boss.
    public static bool OwnCard(Unit u) => Is(u) && !u.IsBoss;
    static string Head(Unit u) => OwnCard(u) && u.Alive && u.ChargeTurns == 0 && !(Holds(u) && !u.HasSiege && !u.HasShieldArc) && Meets(u) is var s ? char.ToUpperInvariant(s[0]) + s[1..] + ". " : "";
    /// What it is, for the card under the pointer. Null for everybody else.
    public static string Line(Unit u, bool opens = false, bool warded = false) => (u is { Alive: true, ChargeTurns: > 0 } && Is(u) ? $"Its strike lands as {(u.ChargeTurns > 1 ? "your next" : "this")} turn ends, unless it falls first. " : warded && !u.HasSiege && !u.HasShieldArc ? "" : Head(u)) + Known(u, opens) is { Length: > 0 } says ? says : null;
    static string Known(Unit u, bool opens) => Holds(u) ? $"Pin or daze it first, or {(u.Stands ? "" : $"at {Mark(u)} HP ")}it shoots back{(opens && u.HasSiege && u.ChargeTurns == 0 ? " and calls a strike on the shooter" : opens && u.HasShieldArc ? " and turns its shield to the shooter" : "")}. {(u.Stands ? "" : $"It rages there, and no hit takes it below {Mark(u)} HP until it has fired. ")}" + Plain(u) : Plain(u);
    static string Plain(Unit u) => !Is(u) || !u.Alive ? null : (Nerve, Floor > 0) switch
    {
        (true, true) => $"It never breaks; {Hits}",
        (true, false) => "It never breaks",
        (false, true) => Hits,
        _ => null,
    };
}
