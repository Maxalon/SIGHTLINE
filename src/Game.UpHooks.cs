using System;
using System.Numerics;

namespace Sightline;

// What triggered upgrades do. Each is the On of one row in Upgrades.All; Upgrades.Fire calls them.
public partial class Game
{
    /// One extra action on a kill, once per soldier per turn. Every refund (the flank kill's too) goes
    /// through this guard, so they never add up to a chain and the autopilot's loop stays bounded.
    static bool RefundKill(Game g, Unit u, string from = "test")
    {
        if (g.Phase != Phase.PlayerTurn || !g._refundedThisTurn.Add(u)) return false;
        LineTele.Refund(u, from); g.FtBack(); g.KtBack(u);
        u.ActionsLeft = Math.Min(3, u.ActionsLeft + 1);
        u.FiredThisTurn = false; u.ThrewThisTurn = false;   // a refund re-enables the attack
        return true;
    }

    /// Why somebody can act again stands in the log too: the word over the head is gone before it is read, and it comes once a turn only.
    void LogRefund(Unit u, string why) => Stats.Log(_turnCount, (int)Team.Player, $"{u.Name}: {why} gives 1 action back, once a turn");

    public static void UpGrenadier(UpCtx c)
    {
        if (c.Actor.Grenades >= Upgrades.Grenades(c.Actor)) return;
        if (c.Actor.RestockedThisTurn) return;   // a throw does not end the turn, so once a turn
        c.Actor.RestockedThisTurn = true;
        c.Actor.Grenades++;
    }

    public static void UpScavenger(UpCtx c)
    {
        int before = c.Actor.Hp;
        if (before >= c.Actor.MaxHp) return;
        c.Actor.Hp = Math.Min(c.Actor.MaxHp, before + 2); ArmorTele.Heal(c.Actor.Hp - before);
        c.G.Fx.PopText(c.Actor.Pos + new Vector2(0, -16), $"+{c.Actor.Hp - before}", Pal.Good, 18f, outcome: true);
    }

    public static void UpAdrenaline(UpCtx c)
    {
        if (!RefundKill(c.G, c.Actor, "ADR")) return;
        c.G.LogRefund(c.Actor, "ADRENALINE"); c.G.Fx.PopText(c.Actor.Pos + new Vector2(0, -16), "ADRENALINE", Pal.Accent, 18f);
    }

    /// MOMENTUM. Unlike the universal flank-kill refund it asks for no flank.
    public static void UpMomentum(UpCtx c)
    {
        if (!Combat.KillRefundsAction(c.Actor) || !RefundKill(c.G, c.Actor, "MOM")) return;
        c.G.LogRefund(c.Actor, "MOMENTUM");
        c.G.Fx.PopText(c.Actor.Pos + new Vector2(0, -40), "+1 ACTION", Pal.Accent, 22f);
        c.G.Fx.PopText(c.Actor.Pos + new Vector2(0, -22), "MOMENTUM", Pal.Good, 16f);
        c.G.Fx.Burst(c.Actor.Pos, Pal.Accent, 10, 140f, 0.42f, 3f, true);
        Audio.Cue(Audio.GameEvent.Ability);
    }

    public static void UpVenom(UpCtx c)
    {
        if (c.Target.Hp > 0) c.Target.AddStatus(StatusKind.Bleed, 2);
    }

    /// RECLAIMER: a kill inside a focused cone re-arms the watch. The spent round stays spent.
    public static void UpReclaimer(UpCtx c)
    {
        c.Actor.OnOverwatch = true;
        c.Actor.ReactedThisTurn = false;
        Stats.RecordProc("RCL");
        c.G.Fx.PopText(c.Actor.Pos + new Vector2(0, -30), "RECLAIMED", Pal.Accent, 17f);
        c.G.Fx.Flash(c.Actor.Pos, Pal.Accent, 18f, 0.14f, 0.45f);
    }
}
