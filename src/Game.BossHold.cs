using System;
using System.Linq;
using System.Numerics;

namespace Sightline;

// A MID-BOSS THAT HAS NOT FIRED YET HOLDS AT HALF. A good squad used to kill one in five of them before their first turn, and half never did more than 3 damage.
// The blow that would take it to half its HP or below stops there; it rages now instead of on its next turn, and in the squad's turn it shoots
// back. A weak squad has been shot at by then and never meets the rule. SIGHTLINE_BOSSHOLD=0 (src/Bosses.cs).
public partial class Game
{
    /// What `dmg` takes from this unit while it still has its hold.
    int HalfHolds(Unit u, int dmg)
    {
        BossTele.Struck(u, dmg, _turnCount);
        if (dmg <= 0 || !Bosses.Holds(u) || u.Hp - dmg > Bosses.Mark(u)) return dmg;
        int took = Bosses.Takes(u, dmg);
        if (took < dmg) Stats.Log(_turnCount, (int)Team.Enemy, $"{u.Name} holds at half: {dmg - took} of {dmg} stopped");
        Enrage(u);
        bool back = Retort(u); BossTele.Held(u, back, Phase != Phase.PlayerTurn ? "theirturn" : u.Pinned > 0 || u.Suppress > 0 ? "pinned" : u.HasStatus(StatusKind.Disoriented) || u.HasStatus(StatusKind.Stun) ? "dazed" : !Able(u) ? "other" : "nobody"); if (Vision.Shows(u)) BannerSub = back ? "it holds at half and shoots back" : "it holds at half";
        return took;
    }

    void Enrage(Unit e)
    {
        e.Enraged = true;
        e.Aim += 15; e.Mobility += 2;
        Fx.PopText(e.Pos + new Vector2(0, -34), "ENRAGED", Pal.Foe, 20f);
        if (!Vision.Shows(e)) return;
        Fx.AddShake(8f);
        ShowBanner(e.Name + " ENRAGED", true, Audio.CueFor(Audio.GameEvent.Contact));
    }

    /// The shot back: at whoever did it if they can be hit from here, else at whoever is hit best. In its own side's turn it needs none, it is about to act.
    bool Retort(Unit e)
    {
        if (Phase != Phase.PlayerTurn || !Able(e)) return false;
        e.Ammo = Math.Max(1, e.Ammo);
        var by = ActiveAnim switch { ShotAnim s => s.A, GrenadeAnim g => g.Thrower, _ => null };
        bool Can(Unit p) => p != null && p.Team == Team.Player && p.Alive && !p.Downed && !(p == Vip && CaptiveLocked) && CanTarget(e, p);
        var at = Can(by) ? by : Players.Where(Can).OrderByDescending(p => Combat.ExpectedDamage(p, Combat.ComputeOdds(Grid, e, p))).FirstOrDefault();
        if (at == null) return false;
        var res = Combat.Resolve(Grid, e, at);
        e.Ammo--;
        _anims.Insert(Math.Min(1, _anims.Count), new ShotAnim(e, at, res, reaction: true) { Retort = true });
        return true;
    }
}
