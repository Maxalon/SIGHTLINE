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
        BossTele.Struck(u, dmg, _turnCount, BossTele.On ? ActiveAnim switch { ShotAnim s => s.Reaction ? "watch" : s.A.Weapon.Kind.ToString(), GrenadeAnim => "blast", _ => "other" } : null);
        if (dmg <= 0 || !Bosses.Holds(u) && !u.Stands || u.Hp - dmg > Bosses.Mark(u)) return dmg;
        if (!Bosses.Holds(u)) { if (MakesAStand(u, false) is { } come && Vision.Shows(u)) { ShowBanner(u.Name + " IS DOWN TO HALF", true, Audio.CueFor(Audio.GameEvent.Contact)); StandBanner(come); } return dmg; }
        int took = Bosses.Takes(u, dmg);
        if (took < dmg) Stats.Log(_turnCount, (int)Team.Enemy, $"{u.Name} holds at half: {dmg - took} of {dmg} stopped");
        if (!u.Enraged) Enrage(u);
        bool back = Retort(u);
        string more = ShowsItself(u), stand = MakesAStand(u, true);
        BossTele.Held(u, back, Phase != Phase.PlayerTurn ? "theirturn" : u.Pinned > 0 || u.Suppress > 0 ? "pinned" : u.HasStatus(StatusKind.Disoriented) || u.HasStatus(StatusKind.Stun) ? "dazed" : !Able(u) ? "other" : "nobody"); if (Vision.Shows(u) && stand != null) StandBanner(stand + (back ? ", it shoots back" : "") + (more == null ? "" : u.ChargeTurns > 0 ? ", its strike is coming" : ", " + more)); else if (Vision.Shows(u)) BannerSub = "it holds at half" + (back, more) switch { (true, null) => " and shoots back", (true, _) => " and shoots back; " + more, (false, null) => "", _ => "; " + more };
        return took;
    }

    /// Not on RECRUIT: the careless bot won 2.3 +-2.7 points less there with it, and a first run is not to get harder.
    public bool BossOpens => Bosses.Opens && !Sightline.Heat.IsRecruit(HeatLevel);
    /// It answers as what it is, not with the gun alone: the WARDEN shells whoever did it, the BULWARK turns its shield to them. The strike lands after the squad's next turn, and dies with it.
    string ShowsItself(Unit e)
    {
        if (!BossOpens || Phase != Phase.PlayerTurn || !Able(e) || Striker() is not { Alive: true, Downed: false, IsVip: false } by) return null;
        if (e.HasShieldArc) { FaceShield(e, by); return "it turns its shield"; }
        if (!e.HasSiege || e.ChargeTurns > 0) return null;
        CallStrike(e, by.X, by.Y, SiegeFuse + 1); BossTele.Did(e, "siege-held", _turnCount);
        return "its strike lands as your next turn ends";
    }
    /// Who is behind the blow that is landing; null: nobody, or fire.
    Unit Striker() => ActiveAnim switch { ShotAnim s => s.A, GrenadeAnim g => g.Thrower, _ => null };
    internal void CallStrike(Unit e, int x, int y, int fuse = SiegeFuse)
    {
        e.ChargeX = x; e.ChargeY = y; e.ChargeTurns = fuse;
        Fx.PopText(e.Pos + new Vector2(0, -30), "CHARGING STRIKE", Pal.Foe, 16f);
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
    bool Retort(Unit e, bool frag = false)
    {
        if (Phase != Phase.PlayerTurn || !Able(e)) return false;
        e.Ammo = Math.Max(1, e.Ammo);
        var by = Striker();
        if (frag && e.Grenades > 0 && by is { Alive: true, Downed: false, IsVip: false } && Util.TileDist(e.X, e.Y, by.X, by.Y) <= GrenadeRange && !Grid.Near(e.X, e.Y, by.X, by.Y, GrenadeAnim.Radius)
            && Grid.ThrowOpen(e.X, e.Y, by.X, by.Y) && !Enemies.Any(o => o != e && o.Alive && Grid.Near(by.X, by.Y, o.X, o.Y, GrenadeAnim.Radius)))
        {
            e.Grenades--; Fx.PopText(e.Pos + new Vector2(0, -30), "FRAG OUT", Pal.Foe, 16f); BossTele.Did(e, "frag-back", _turnCount);
            _anims.Insert(Math.Min(1, _anims.Count), new GrenadeAnim(e, by.X, by.Y));
            return true;
        }
        bool Can(Unit p) => p != null && p.Team == Team.Player && p.Alive && !p.Downed && !(p == Vip && CaptiveLocked) && CanTarget(e, p);
        var at = Can(by) ? by : Players.Where(Can).OrderByDescending(p => Combat.ExpectedDamage(p, Combat.ComputeOdds(Grid, e, p))).FirstOrDefault();
        if (at == null) return false;
        var res = Combat.Resolve(Grid, e, at);
        e.Ammo--;
        _anims.Insert(Math.Min(1, _anims.Count), new ShotAnim(e, at, res, reaction: true) { Retort = true });
        return true;
    }
}
