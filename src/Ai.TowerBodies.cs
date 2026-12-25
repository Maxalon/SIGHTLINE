using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public static partial class Ai
{
    /// DOORMAN: the tiles from which his wire stays live, for as long as there is one in reach.
    static List<(int x, int y, int c)> ByTheWire(Game g, Unit e, List<(int x, int y, int c)> reach, List<Unit> players)
    {
        var w = e.Wire.Value; int f = g.Grid.FloorAt(e.X); var (x, y) = g.Grid.FloorAt(w.x) == f ? (w.x, w.y) : (w.ox, w.oy);
        var by = reach.Where(t => g.Grid.FloorAt(t.x) == f && Util.TileDist(t.x, t.y, x, y) <= Game.WireReach).ToList();
        // the gun before the wire: with nobody to shoot at from beside it he goes where there is
        if (by.Count > 0 && g.PorterFights(e) && !by.Any(t => t.c <= e.MoveBudget && players.Any(p => Util.TileDist(t.x, t.y, p.X, p.Y) <= e.Weapon.MaxRange && g.Grid.CanSee(t.x, t.y, p.X, p.Y)))) return reach;
        return by.Count > 0 ? by : reach;
    }
}
