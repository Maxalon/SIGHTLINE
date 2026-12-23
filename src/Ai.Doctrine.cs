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

    // ══════════ B — EVERY GUN COUNTS (SIGHTLINE_AIGUNS=0 restores) ══════════
    /// The planner prices cover against the NEAREST soldier only, so a tile that hides from one gun
    /// and stands open to three others used to score like a safe one. This is the price of each
    /// further soldier with a loaded gun, range, sight and no cover in the way.
    public static bool AllGuns = true;
    const float GunPrice = 9f;
    internal static bool AcceptsFire(Unit e) => e.RagesTwice || e.Cls is "BERSERKER" or "HOUND" or "DRONE" or "STRIKER";

    static float OtherGuns(Game g, List<Unit> players, Unit nearest, int tx, int ty)
    {
        int open = 0;
        foreach (var p in players)
        {
            if (p == nearest || p.Ammo <= 0 || Util.TileDist(p.X, p.Y, tx, ty) > p.Weapon.MaxRange) continue;
            if (g.Grid.GetCover(tx, ty, p.X, p.Y).Level > 0) continue;
            if (g.Grid.HasLineOfSight(p.X, p.Y, tx, ty, g.Grid.HeightAt(p.X, p.Y) - g.Grid.HeightAt(tx, ty) >= 2)) open++;
        }
        return open * GunPrice;
    }
}
