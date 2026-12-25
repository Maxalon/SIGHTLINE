using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE FINALE ON THE ROOF: mission 10 of a tower campaign (docs/TOWER.md section 11). SIGHTLINE_ROOFFINALE=0 plays it on act 1's
// board. This file is the board and who stands where; the fight is src/Game.Roof.cs.
//
// The tower is an ordinary one up to the floor under the roof. The roof is bigger than the house: it hangs over the street on three
// sides, has a raised pad, a skylight over the relay room, and gaps in its parapet.
//
// Util.Hash3 only, never a draw from Util.Rng. Not one body more than the force SpawnEnemies has rolled.
public static partial class Mission
{
    public const int RoofFloors = 5;                // of the finale, where nobody forces another height

    static readonly Deck Helideck = new("HELIDECK", 0, (17, 5), new[] {
        "rrrrrrrrrrrrrrrrrrrr",
        "rrrrrrrrrrrrrrrrrrrr",
        "rrrrrrrrrrrrrrrrrrrr",
        "rrrrrrrrrrrrrrrrrrrr",
        "rrrrrrrrrrrrrrrrrrrr",
        "rrrrrrrrrr~~~rrrrrrr",
        "rrrrrrrrrr~~~rrrrrrr",
        "rrrrrrrrrrrrrrrrrrrr",
        "rrrrrrrrrrrrrrrrrrrr",
        "rrrrrrrrrrrrrrrrrrrr",
        "rrrrrrrrrrrrrrrrrrrr",
        "rrrrrrrrrrrrrrrrrrrr",
        "rrrrrrrrrrrrrrrrrrrr" }, new[] {
        "....................",
        "....oo........o.....",
        "........##.........o",
        ".o......##..........",
        "................o...",
        "...#..o.............",
        "...#..o.............",
        "..................o.",
        "........o...........",
        "..oo........##....o.",
        "......#.....##......",
        ".#.......o.....oo...",
        "...................." },
        "0,6W. 0,7W. 11,0N. 12,0N. 19,5E. 19,6E.")
    {
        Out = (2, 2),
        Raise = new[] {
        "....................",
        "....................",
        "....................",
        "...............11111",
        "...............11111",
        "..............>11111",
        "...............11111",
        "...............11111",
        ".................^..",
        "....................",
        "....................",
        "....................",
        "...................." },
    };

    /// Raised ground of the tower being planned, by atlas tile: '1' a level, '<' '>' '^' 'v' the ramp up to it. Read by RaiseTower.
    static readonly Dictionary<(int x, int y), char> _raised = new();

    static void RaisePad(Grid g)
    {
        foreach (var (t, c) in _raised)
            if (c == '1') g.Height[t.x, t.y] = 1; else { var (dx, dy) = c switch { '>' => (1, 0), '<' => (-1, 0), 'v' => (0, 1), _ => (0, -1) }; g.Ways[t.x, t.y] = WayTo(dx, dy, false); }
        _raised.Clear();
    }

    /// Is the building being planned the finale's?
    static bool RoofBuild(List<Site> sites) => sites is { Count: > 0 } && sites[0].Tower && sites[0].Floors.Last().Name == Helideck.Name;

    /// The two floors with a relay, the lower one first.
    public static int[] RelayFloors(int n) => new[] { n - 3, n - 2 };
    /// The floor the squad starts on: the one under the lower relay.
    public static int RoofStart(int n) => Math.Max(0, n - 4);

    /// Where the squad stands: round the place where the fire ladder brought it in. Null: in the street, like in any tower.
    static (int x, int y)[] RoofLanding(Site ground)
    {
        var all = ground.Floors.ToList(); int f = RoofStart(all.Count); if (f == 0) return null;
        var s = all[f]; var at = s.Doors[1]; var (rx, ry) = (at.x, at.y);
        bool Free((int x, int y) t) => s.RegionAt(t.x, t.y) == s.RegionAt(rx, ry) && !s.Doors.Any(d => (d.x, d.y) == t) && !s.OnStair(t.x, t.y) && !s.Ladders.Any(l => (l.x, l.y) == t || (l.x - l.dx, l.y - l.dy) == t);
        var spots = s.Tiles.Where(Free).OrderBy(t => Util.TileDist(t.x - s.X, t.y, rx - s.X, ry)).ThenBy(t => t.x * 100 + t.y).ToList();
        // no two shoulder to shoulder where it can be helped
        var pick = spots.Where(t => ((t.x + t.y) & 1) == 0).Take(8).ToList(); pick.AddRange(spots.Where(t => !pick.Contains(t)).Take(8 - pick.Count));
        return pick.OrderBy(t => Util.TileDist(t.x - s.X, t.y, rx - s.X, ry)).ToArray();
    }

    /// Bodies of the force that are not on the board yet: they come up during the fight. Taken over by Game.TakeJobs.
    public static readonly List<Unit> PendingReserve = new();

    /// Who stands where. The boss's pod on the roof; the next one spread over the two relays; the third and the fourth are held back; whoever
    /// is left guards the upper relay.
    static void SeatRoof(Grid g, Site ground, List<Unit> players, List<Unit> enemies, HashSet<(int, int)> occupied)
    {
        PodJobs.Clear(); PendingReserve.Clear();
        // the floors exist now, so the squad can stand on one
        if (RoofLanding(ground) is { } landing)
            for (int i = 0; i < players.Count && i < landing.Length; i++)
            {
                occupied.Remove((players[i].X, players[i].Y)); (players[i].X, players[i].Y) = landing[i]; players[i].SyncPos(); occupied.Add(landing[i]);
                g.Tiles[landing[i].x, landing[i].y] = TileType.Floor; g.Barrel[landing[i].x, landing[i].y] = false;
            }
        // nothing stands in the street where somebody may come down
        foreach (var (v, x, y, k) in ground.Floors.Last().Edges)
            if (k == EdgeKind.None) for (int side = -1; side <= 0; side++)
            {
                var (ax, ay) = v ? (x + side, y) : (x, y + side); var top = ground.Floors.Last(); if (top.Contains(ax, ay)) continue;
                int wx = ax - top.X + TowerX - top.Out; if (wx < 0 || wx >= g.W || ay < 0 || ay >= g.H || ground.Contains(wx, ay)) continue;
                g.Tiles[wx, ay] = TileType.Floor; g.Barrel[wx, ay] = false; occupied.Add((wx, ay));
            }
        var all = ground.Floors.ToList(); int n = all.Count, roof = n - 1; var relay = RelayFloors(n);
        var pods = enemies.GroupBy(e => e.PodId).OrderBy(p => p.Key).Select(p => p.ToList()).ToList();
        int spare = pods.Max(p => p[0].PodId) + 1;
        void Seat(List<Unit> who, int floor, int job)
        {
            if (who.Count == 0) return;
            var seats = Posts(g, all[floor], who.Count + 6, occupied, (_, _, _) => true, 0).Where(t => !occupied.Contains(t)).ToList();
            // a floor so full that no good post is left: any tile
            if (seats.Count < who.Count) seats.AddRange(all[floor].Tiles.Where(t => g.IsFloor(t.x, t.y) && !occupied.Contains(t) && !seats.Contains(t) && !all[floor].OnStair(t.x, t.y)).OrderBy(t => Util.TileDist(t.x, t.y, all[floor].Seat.x, all[floor].Seat.y)).ThenBy(t => t.x * 100 + t.y).Take(who.Count - seats.Count));
            for (int i = 0; i < who.Count && i < seats.Count; i++) { (who[i].X, who[i].Y) = seats[i]; occupied.Add(seats[i]); }
            PodJobs[job] = new(PodRole.Guard, floor);
        }
        for (int p = 0; p < pods.Count; p++)
        {
            var pod = pods[p];
            if (p == 0)
            {
                // the boss on its pad, off the ramps and the rim
                var top = all[roof]; (pod[0].X, pod[0].Y) = top.Seat; occupied.Add(top.Seat);
                Seat(pod.Skip(1).ToList(), roof, pod[0].PodId);
            }
            else if (p == 1)
            {
                var low = pod.Skip(1).ToList(); foreach (var e in low) e.PodId = spare;
                Seat(pod.Take(1).ToList(), relay[1], pod[0].PodId); Seat(low, relay[0], spare);
            }
            else if (p is 2 or 3) PendingReserve.AddRange(pod);
            else Seat(pod, relay[1], pod[0].PodId);
        }
        foreach (var e in PendingReserve) enemies.Remove(e);
    }
}
