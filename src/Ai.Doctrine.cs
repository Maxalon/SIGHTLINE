using System;
using System.Collections.Generic;

namespace Sightline;

public static partial class Ai
{
    /// Classes whose job is to stay away from the squad (or that cannot move at all). They are left
    /// out of every "close with the enemy" rule and of the frozen-act count.
    internal static bool HoldsDistance(Unit e) =>
        e.Cls is "TURRET" or "SNIPER" or "BOMBARD" or "MEDIC" or "SPOTTER" or "SCREENER" or "PIKEMAN" or "CUSTODIAN"
        || (e.Cls == "MORTAR" && e.Grenades > 0);

    /// The last one awake is a MEDIC and has a soldier in his sights: he shoots. He used to mend every scratch of his own instead,
    /// and against one tired gun that went on for ever. SIGHTLINE_LONEMEDIC=0 (Game.Unstick.cs).
    static bool MustFight(Game g, Unit e) => !g.Enemies.Exists(a => a != e && a.Alive && a.Active)
        && g.SeenPlayers().Exists(p => !p.Downed && Util.TileDist(e.X, e.Y, p.X, p.Y) <= e.Weapon.MaxRange && g.Grid.CanSee(e.X, e.Y, p.X, p.Y));

    // ══════════ B — EVERY GUN COUNTS (SIGHTLINE_AIGUNS=0 restores) ══════════
    /// The planner prices cover against the NEAREST soldier only, so a tile that hides from one gun
    /// and stands open to three others used to score like a safe one. This is the price of each
    /// further soldier with a loaded gun, range, sight and no cover in the way.
    public static bool AllGuns = true;
    const float GunPrice = 9f;
    /// Who shoves a soldier out of cover: the rushers, and everybody of the Legion.
    internal static bool Shoves(Unit e) => e.Cls is "BERSERKER" or "BRUISER" or "HUNTER" || Combat.MissionFaction == Faction.Legion;
    internal static bool AcceptsFire(Unit e) => e.RagesTwice || e.Cls is "BERSERKER" or "HOUND" or "DRONE" or "STRIKER";

    static float OtherGuns(Game g, List<Unit> players, Unit nearest, int tx, int ty)
    {
        int open = 0;
        foreach (var p in players)
        {
            if (p == nearest || p.Ammo <= 0 || Util.TileDist(p.X, p.Y, tx, ty) > p.Weapon.MaxRange) continue;
            if (g.Grid.GetCover(tx, ty, p.X, p.Y).Level > 0) continue;
            if (g.Grid.CanSee(p.X, p.Y, tx, ty)) open++;
        }
        return open * GunPrice;
    }

    // ══════════ C — THE MARCH (SIGHTLINE_AIMARCH=0 restores) ══════════
    /// An alerted hostile that cannot reach a shot used to weigh a full wall (36 points) against
    /// 1.4 points per tile of straight-line distance, so it dug in where it stood and stayed there.
    /// Out of contact it now closes along the real path, and takes cover on the way only when it is
    /// nearly free.
    public static bool March = true;
    /// Somebody two floors down is near in a straight line and far on foot. Such a march counted as nearly over, so full cover was worth a wall again and
    /// the marcher dug in behind it for good. Bosses only: their pod may hold the room. SIGHTLINE_FLOORMARCH=0.
    public static bool FloorMarch = true;
    const float HoldPull = 24f;      // a tile of the zone a DEFEND squad holds: worth more than one level of cover
    const int MarchFrom = 6;              // straight-line distance beyond which a unit marches
    const float MarchPull = 3f, PressPull = 9f, MarchCover = 5f;

    internal static int[,] WayTo(Game g, int x, int y) => MarchMap(g, x, y);
    static readonly Dictionary<(int, int), int[,]> _marchMaps = new();
    static (Grid grid, int turn, int tiles) _marchKey;
    /// True path distance (half-tiles) from (x,y), kept for one enemy turn: every hostile asks for
    /// the same few soldiers and a flood of a 48x30 board is the planner's dearest call.
    static int[,] MarchMap(Game g, int x, int y)
    {
        int h = 17; foreach (var t in g.Grid.Tiles) h = unchecked(h * 31 + (int)t);
        var key = (g.Grid, g.TurnNumber, h);
        if (key != _marchKey) { _marchMaps.Clear(); _marchKey = key; }
        if (!_marchMaps.TryGetValue((x, y), out var m)) _marchMaps[(x, y)] = m = g.Grid.CostMap(x, y, null, out _, 99999, toward: true);
        return m;
    }

    /// The map this hostile marches on, or null when it should fight by the ordinary rules.
    static int[,] MarchTo(Game g, Unit e, List<Unit> players, Unit nearest, Unit prey, int nd, bool comes = false)
    {
        if (!March || nearest == null || HoldsDistance(e) && !comes) return null;
        // on a board with levels a soldier overhead is near in a straight line and far on foot: go round to the ramp
        if (nd <= MarchFrom && !g.WalksUp && !comes && !(g.Grid.Levels && MarchMap(g, nearest.X, nearest.Y)[e.X, e.Y] > (nd + 3) * 2)) return null;
        if (prey != null) { var pm = MarchMap(g, prey.X, prey.Y); return pm[e.X, e.Y] >= 0 ? pm : null; }
        int[,] best = null; int bd = int.MaxValue;
        foreach (var p in players)
        {
            var m = MarchMap(g, p.X, p.Y);
            if (m[e.X, e.Y] >= 0 && m[e.X, e.Y] < bd) { bd = m[e.X, e.Y]; best = m; }
        }
        return best;
    }
}
