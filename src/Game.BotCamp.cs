using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE BOT THAT LETS THEM COME: the way a player by hand won missions 4 to 6. It walks up like the others, and once it knows of a
// hostile near enough to come it stops: a sure shot from where the soldier stands, then a step to the best place to watch from, and a
// watch. After CampPatience turns in which nothing was fired and nobody new was seen it plays on as the ordinary search player.
// SIGHTLINE_BOTCAMP=chance[,patience[,hidden]]: the least chance it still aims a shot at by hand (101 = never); hidden=1: only until the
// squad is known, then the ordinary player; hidden=2: the same and it sets no watch, which tells the
// waiting from the watching; hidden=3: as 2, and it springs the ambush by hand when somebody has the shot. Search player only. Off by default.
public partial class Game
{
    public static int BotCamp, CampPatience = 3; public static bool CampHidden, CampBlind, CampAmbush;
    const int CampNear = 16;
    int _campLast; readonly HashSet<string> _campKnown = new();
    void ResetCamp() { _campLast = 0; _campKnown.Clear(); }

    bool CampStep(Unit u)
    {
        if (BotCamp <= 0 || !BotSearch || CampHidden && !SquadConcealed || u.IsVip || u.Carrying != null || u.HasStatus(StatusKind.Disoriented)) return false;
        if (HoldLive && !InHold(u.X, u.Y)) return false;              // it is held from inside, watch or no watch
        var squad = Players.Where(p => p.Alive && !p.Downed && !p.IsVip).ToList();
        var near = Enemies.Where(e => e.Alive && e.Mobility > 0 && squad.Any(p => Util.TileDist(p.X, p.Y, e.X, e.Y) <= CampNear)).ToList();
        if (near.Count == 0) return false;
        foreach (var e in near) if (_campKnown.Add(e.Name + e.Cls)) _campLast = _turnCount;
        if (_turnCount - _campLast > CampPatience) return false;
        if (u.Ammo == 0 || u.Ammo == 1 && u.ActionsLeft > 1) { DoReload(); return true; }
        // a sure shot from here, once the squad is known anyway
        if (!SquadConcealed && !AttackSpent(u))
        {
            var at = Enemies.Where(e => SearchCanShoot(u, e) && !Warded(e)).Select(e => (e, o: SmartOdds(u, u.X, u.Y, e))).Where(t => t.o.HitChance >= BotCamp)
                            .OrderByDescending(t => SearchShotValue(u, u.X, u.Y, t.e, false)).Select(t => t.e).FirstOrDefault();
            if (at != null && CanTarget(u, at)) { IssueShoot(at); return true; }
        }
        // the ambush by hand: the shot the ordinary bot would open with (SmartStep), and the ordinary bot goes on from there
        if (CampAmbush && SquadConcealed && BestShotFrom(u, u.X, u.Y) is var (at2, worth) && at2 != null && worth >= 8f) { BreakConcealment(u, at2, u.HasMod(WeaponMod.Suppressor)); return true; }
        PriceApproaches(); if (_approach.Count == 0) return false;
        float Place(int x, int y) => BestWatch(u, x, y, out _, out _) - WExposure * Incoming(u, x, y, false, false, null);
        float here = Place(u.X, u.Y), best = here + 0.5f; (int x, int y)? to = null;
        if (u.ActionsLeft > 1)
        {
            int[,] cm; using (Truth()) cm = Grid.CostMap(u.X, u.Y, (x, y) => IsOccupiedByOther(x, y, u), out _, u.MoveBudget, CanTraverse(u));
            for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++)
            {
                if (cm[x, y] <= 0 || Grid.IsFire(x, y) || Grid.IsVent(x, y) || HoldLive && !InHold(x, y) || SquadConcealed && near.Any(e => Util.TileDist(x, y, e.X, e.Y) <= RevealRange + 1)) continue;
                float v = Place(x, y); if (v > best) { best = v; to = (x, y); }
            }
        }
        if (to is { } t2) { IssueMove(t2.x, t2.y); if (_anims.Count > 0) return true; }
        if (BestWatch(u, u.X, u.Y, out int dx, out int dy) <= 0) { if (SquadConcealed) return false; DoHunker(); return true; }
        if (CampBlind) { DoHunker(); return true; }
        if ((dx, dy) != (0, 0) && Upgrades.Works(UpId.KillLane) && VerbReady(u, UpId.KillLane)) IssueKillLane(u, dx, dy);
        if (!u.OnOverwatch) SearchWatch(u);
        return !u.CanAct || u.OnOverwatch;
    }
    /// Somebody fired: the fight is on, they may still be coming.
    internal void CampNews() => _campLast = _turnCount;
}
