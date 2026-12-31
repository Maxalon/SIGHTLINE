using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// SWIFT IN THE TIME THE BOARD TAKES. The bonus asked for seven turns on every board, also in a tower of six floors and with the drive at the far end of a wide one,
// where hardly anybody earns it. Now the turns are reckoned from the walk: from the squad to what the mission is about, and on to the zone where there is one from
// the start, with every stair; four turns to fight in; and in a tower one more for every two floors. Never under the old seven. Reckoned when the mission is set up;
// for a target nobody has seen, from the size of the board. ELIMINATE stays at seven: nearly every one won is won by then. HACK and SABOTAGE do not count the way
// out that opens later, for clearing the field ends them too. No draw of its own.
// SIGHTLINE_SWIFTFIT=0: seven everywhere.
public partial class Game
{
    public static bool SwiftFits = true;
    public const int SwiftBase = 7;
    public int SwiftTurns = SwiftBase;
    const int SwiftFight = 4, SwiftStride = 24;      // turns, and what a soldier walks in one, in half tiles

    void ReckonSwift()
    {
        SwiftTurns = SwiftBase; if (!SwiftFits) return;
        var men = Players.Where(p => p.Alive && !p.IsVip).ToList(); if (men.Count == 0) return;
        var at = (men[0].X, men[0].Y); var left = new List<(int x, int y)>();
        if (HasTerminal) left.Add(Terminal);
        if (HasSabotage) left.AddRange(SabotageSites.Select(s => (s.Item1, s.Item2)));
        if (HasLoot) left.Add(LootTile);
        if (CaptiveLocked && Vip != null) left.Add((Vip.X, Vip.Y));
        int[,] From((int x, int y) t) => Grid.CostMap(t.x, t.y, null, out _, 99999);
        // the thing itself may stand on a tile nobody walks on
        int To(int[,] m, (int x, int y) t)
        {
            int best = 99999;
            for (int x = 0; x < Grid.AW; x++) for (int y = Math.Max(0, t.y - 1); y <= Math.Min(Grid.H - 1, t.y + 1); y++) if (m[x, y] >= 0 && Grid.Near(x, y, t.x, t.y, 1)) best = Math.Min(best, m[x, y]);
            return best;
        }
        var map = From(at); int way = 0;
        if (Objective is Objective.Decapitate) foreach (int c in map) way = Math.Max(way, c * 2 / 3);      // somewhere out there
        while (left.Count > (SabRule ? SabotageSites.Count - ChargesAsked : 0))
        {
            var next = left.OrderBy(t => To(map, t)).First(); int c = To(map, next); left.Remove(next); if (c >= 99999) continue;
            way += c; var stand = next; if (!Grid.IsFloor(next.x, next.y)) for (int i = 0; i < 9; i++) { var t = (x: next.x + i % 3 - 1, y: next.y + i / 3 - 1); if (Grid.InBounds(t.x, t.y) && map[t.x, t.y] == c) stand = t; }
            map = From(stand);
        }
        if (EvacZone.Count > 0 && Objective is Objective.Evac or Objective.Escort or Objective.Rescue or Objective.Steal) { int c = EvacZone.Select(t => map[t.Item1, t.Item2]).Where(c => c >= 0).DefaultIfEmpty(0).Min(); way += c; }
        SwiftTurns = Math.Max(SwiftBase, (way + SwiftStride - 1) / SwiftStride + SwiftFight + (Atlas.Tall ? Atlas.Top / 2 : 0));
    }
}
