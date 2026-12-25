using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// TWO BODIES FOR FLOORS (docs/TOWER.md §9). The force is rolled, answered and seated; here two of its bodies, the
// plainest there are, get another class. Nobody is added, and gun, health, aim and pod stay as they were dealt. Nothing here draws from
// Util.Rng. Towers only.
public static partial class Mission
{
    /// How much is lost when this body becomes another one: 0 a way of shooting and no more, 1 a class with a trick of its
    /// own, 2 one of an answer pod who does not carry its rule. 9: never.
    static int Spare(Unit e)
    {
        if (!e.Alive || e.PodId < 0 || e.IsBoss || e.HasBanner || e.HasShieldArc || e.HasSiege || e.Mobility < 3
            || e.Cls is "ELITE" or "TURRET" or "MEDIC" or "CUSTODIAN" or "SPOTTER") return 9;
        if (e.Answer != AnswerKind.None) return e.Cls == "SNIPER" ? 9 : 2;
        return e.Cls is "GRUNT" or "SCOUT" or "BRUISER" or "HUNTER" or "LANCER" ? 0 : 1;
    }
    static void Recast(Unit e, string name, string cls) { e.Name = name; e.Cls = cls; e.Answer = AnswerKind.None; }

    static void DealTowerBodies(Grid g, Site ground, List<Unit> enemies)
    {
        if (!ground.Tower || !Storeys.Doorman && !Storeys.Roper) return;
        var floors = ground.Floors.ToList(); int n = floors.Count;
        // the one a DECAPITATE is about stays what it is
        var target = PendingObjective == Objective.Decapitate ? HvtPick(enemies) : null;
        var free = enemies.Where(e => e != target && Spare(e) < 9).ToList();
        if (Storeys.Doorman)
        {
            var task = floors[n - 2];
            var e = free.Where(e => g.FloorAt(e.X) == n - 2).OrderBy(Spare).ThenBy(e => enemies.IndexOf(e)).FirstOrDefault();
            if (e != null)
            {
                free.Remove(e); Recast(e, "PORTER", "DOORMAN");
                var w = task.Doors[(int)(Util.Hash3(ground.X * 31 + e.MaxHp, n, task.Doors[0].x) % (uint)task.Doors.Count)];
                e.Wire = (w.x, w.y, w.ox, w.oy);
                bool Free(int x, int y) => g.InBounds(x, y) && g.IsFloor(x, y) && g.FloorAt(x) == n - 2 && !task.Doors.Any(d => d.x == x && d.y == y)
                    && !enemies.Any(o => o != e && o.X == x && o.Y == y) && (x, y) != task.Seat && (x, y) != task.High && (x, y) != task.Low;
                var seats = task.Tiles.Where(t => Free(t.x, t.y) && Util.TileDist(t.x, t.y, w.x, w.y) is >= 2 and <= Game.WireReach).ToList();
                if (seats.Count > 0) (e.X, e.Y) = seats.OrderByDescending(t => g.GetCover(t.x, t.y, w.x, w.y).Level * 3 + (g.CanSee(t.x, t.y, w.x, w.y) ? 2 : 0))
                    .ThenBy(t => Util.TileDist(t.x, t.y, w.x, w.y)).ThenBy(t => t.x * 100 + t.y).First();
            }
        }
        if (Storeys.Roper)
        {
            // not one of those who guard the task: he is the one who goes where the squad is
            int Rank(Unit e) => !PodJobs.TryGetValue(e.PodId, out var j) ? 2 : j.Role == PodRole.Reaction ? 0 : j.Role == PodRole.Patrol ? 1 : 3;
            var e = free.OrderBy(Rank).ThenBy(Spare).ThenBy(e => enemies.IndexOf(e)).FirstOrDefault();
            if (e != null) Recast(e, "HOOK", "ROPER");
        }
    }
}
