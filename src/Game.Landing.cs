using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE WAY OFF THE LANDING. Cover is dealt round the squad without asking how six of them get out of it: on one big board in ten somebody had ten tiles or more to go round, in one in twenty a soldier
// was shut in by the mates who stood in the gaps, and now and then the whole squad began in a pocket (a heat 8 HACK cost two turns or a frag for it). Now up to three pieces of cover are left out where that
// makes the longest way round shorter. No die is drawn and nothing else on the board changes. SIGHTLINE_LANDING=0: as it was.
public partial class Game
{
    public static bool OpenLandings = true;
    public static int LandingOpened;                                // pieces left out on the last board: for the tests
    const int LandingRound = 6, LandingPieces = 3;                  // tiles round the squad that are looked at, pieces at most
    const int LandingSlack = 14;                                    // steps of cost a soldier may lose going round: seven tiles

    /// How each soldier gets to where the mission is about, in steps of cost: with the mates standing where they landed, and with no cover near the landing at all. Shut in counts as thirty tiles round.
    List<(int real, int open)> LandingWays()
    {
        var men = Players.Where(p => p.Alive && !p.IsVip).ToList(); var task = TaskAt(); if (task.Count == 0 && Sites.Count > 0) task = new() { Sites[0].Seat };
        if (men.Count == 0 || task.Count == 0) return new();
        var was = LandingCover(men); foreach (var (x, y, _) in was) Grid.Tiles[x, y] = TileType.Floor;
        var open = men.Select(u => LandingWay(u, men, task, true)).ToList(); foreach (var (x, y, t) in was) Grid.Tiles[x, y] = t;
        return men.Select((u, i) => (LandingWay(u, men, task, false) is >= 0 and var w ? w : open[i] + 60, open[i])).Where(w => w.Item2 >= 0).ToList();
    }
    List<(int x, int y, TileType t)> LandingCover(List<Unit> men)
    {
        int cx = (int)men.Average(p => p.X), cy = (int)men.Average(p => p.Y); var l = new List<(int, int, TileType)>();
        for (int x = cx - LandingRound; x <= cx + LandingRound; x++) for (int y = cy - LandingRound; y <= cy + LandingRound; y++)
            if (x >= 0 && x < Grid.W && Grid.InBounds(x, y) && Grid.Tiles[x, y] != TileType.Floor && !Grid.IsBarrel(x, y)) l.Add((x, y, Grid.Tiles[x, y]));
        return l;
    }
    int LandingWay(Unit u, List<Unit> men, List<(int x, int y)> task, bool through)
    {
        var c = Grid.CostMap(u.X, u.Y, (x, y) => !through && men.Any(p => p != u && p.X == x && p.Y == y), out _, 1 << 20, CanTraverse(u)); int b = -1;
        foreach (var (tx, ty) in task) for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if (Grid.InBounds(tx + dx, ty + dy) && c[tx + dx, ty + dy] is >= 0 and var v && (b < 0 || v < b)) b = v;
        return b;
    }

    void OpenTheLanding()
    {
        LandingOpened = 0; if (!OpenLandings || !BigBoard || Atlas.Tall) return;
        for (; LandingOpened < LandingPieces; LandingOpened++)
        {
            var now = LandingWays(); if (now.Count == 0 || now.Max(w => w.real - w.open) < LandingSlack) return;
            int Lost(List<(int real, int open)> w) => w.Sum(q => Math.Max(0, q.real - q.open - 4));          // two tiles round are nothing
            int had = Lost(now), best = had - 8; (int x, int y) at = (-1, -1); var men = Players.Where(p => p.Alive && !p.IsVip).ToList();
            foreach (var (x, y, t) in LandingCover(men))
            {
                if (!men.Any(p => Util.ChebyDist(p.X, p.Y, x, y) <= 4)) continue;
                Grid.Tiles[x, y] = TileType.Floor; int lost = Lost(LandingWays()); Grid.Tiles[x, y] = t; if (lost < best) (best, at) = (lost, (x, y));
            }
            if (at.x < 0) return;
            Grid.ClearCover(at.x, at.y);
        }
    }
}
