using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// How an answer pod keeps its own rule working (src/Mission.Answers.cs).
public static partial class Ai
{
    /// AID STATION: the medic works from behind its pod. The tile that keeps most of them in reach with the fewest
    /// known guns on it, then the worst wound it can treat from there.
    static EnemyPlan AidPlan(Game g, Unit e, List<(int x, int y, int c)> reach, (int, int)[,] from, List<Unit> players)
    {
        var pod = g.AliveEnemies().Where(a => a != e && a.PodId == e.PodId).ToList();
        if (pod.Count == 0) return null;
        bool Sees(int x, int y, Unit a) => Util.TileDist(x, y, a.X, a.Y) <= Game.AidReach && g.Grid.CanSee(x, y, a.X, a.Y);
        (int x, int y, int c) at = (e.X, e.Y, 0); float best = float.NegativeInfinity;
        foreach (var t in reach)
        {
            if (t.c > (OneAction && e.ActionsLeft == 1 ? 0 : e.MoveBudget) || g.Grid.IsFire(t.x, t.y)) continue;      // one action stays for the wound
            int kept = pod.Count(a => Sees(t.x, t.y, a)); if (kept == 0) continue;
            float s = kept * 14f, near = 99;
            foreach (var p in players)
            {
                float d = Util.TileDist(t.x, t.y, p.X, p.Y); near = Math.Min(near, d);
                if (d <= p.Weapon.MaxRange && g.Grid.CanSee(p.X, p.Y, t.x, t.y)) s -= 16f - g.Grid.GetCover(t.x, t.y, p.X, p.Y).Level * 4f;
            }
            s += Math.Min(near, 10f) * 1.5f - (t.c > 0 ? 1f : 0f);
            if (s > best) { best = s; at = t; }
        }
        if (float.IsNegativeInfinity(best)) return null;             // none of them in reach: the ordinary medic
        var plan = new EnemyPlan
        {
            HealTarget = pod.Where(a => a.Hp < a.MaxHp && a.Active && Sees(at.x, at.y, a)).OrderByDescending(a => a.MaxHp - a.Hp).FirstOrDefault(),
        };
        plan.Hunker = plan.HealTarget == null;
        if (at.c > 0) { plan.Path = g.Grid.ReconstructPath(from, e.X, e.Y, at.x, at.y); plan.MoveActions = 1; }
        return plan;
    }

    internal static (int x, int y, int hits) BestSiegeForTest(Game g, Unit e) => BestSiege(g, e);

    /// SNIPER NEST: it does not leave a tile it can shoot from. The best shot from here, or null.
    static EnemyPlan NestPlan(Game g, Unit e, List<Unit> players)
    {
        Unit at = null; float best = 0;
        foreach (var p in g.SeenPlayers())
        {
            if (p.Downed || !g.CanTarget(e, p)) continue;
            float v = Combat.ExpectedDamage(p, Combat.ComputeOdds(g.Grid, e, p)) * (p.IsVip ? 0.5f : 1f);
            if (v > best) { best = v; at = p; }
        }
        return at == null ? null : new EnemyPlan { ShootTarget = at };
    }

    /// Those who look after the others stay put when the pod wakes, so that it forms up round them.
    public static bool Anchors(Unit e) => e.Answer == AnswerKind.Wall && e.HasShieldArc || e.Answer == AnswerKind.Aid && e.Cls == "MEDIC";

    /// AID STATION, waking up: into cover, but not out of the medic's reach.
    static List<(int x, int y, int c)> ByTheMedic(Game g, Unit e, List<(int x, int y, int c)> reach)
    {
        var m = g.AliveEnemies().Find(a => a.PodId == e.PodId && a.Cls == "MEDIC"); if (m == null) return reach;
        var by = reach.Where(t => Util.TileDist(m.X, m.Y, t.x, t.y) <= Game.AidReach && g.Grid.CanSee(m.X, m.Y, t.x, t.y)).ToList();
        return by.Count > 0 ? by : reach;
    }

    /// SHIELD WALL: the tiles behind the shield, for whoever can get there; everything in reach for whoever cannot.
    static List<(int x, int y, int c)> ByTheShield(Game g, Unit e, List<(int x, int y, int c)> reach)
    {
        var s = g.AliveEnemies().Find(a => a != e && a.PodId == e.PodId && a.HasShieldArc);
        if (s == null || !(s.Pinned == 0 && s.Routed == 0)) return reach;
        var by = reach.Where(t => g.Grid.Near(s.X, s.Y, t.x, t.y, Game.WallReach)).ToList();
        return by.Count > 0 ? by : reach;
    }
}
