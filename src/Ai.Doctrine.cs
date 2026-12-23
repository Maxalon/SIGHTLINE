namespace Sightline;

public static partial class Ai
{
    /// Classes whose job is to stay away from the squad (or that cannot move at all). They are left
    /// out of every "close with the enemy" rule and of the frozen-act count.
    internal static bool HoldsDistance(Unit e) =>
        e.Cls is "TURRET" or "SNIPER" or "BOMBARD" or "MEDIC" or "SPOTTER" or "SCREENER" or "PIKEMAN" or "CUSTODIAN"
        || (e.Cls == "MORTAR" && e.Grenades > 0);
}
