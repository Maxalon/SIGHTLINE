using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE FLOOR OVER THE MAIN PLACE (the grid: src/Storeys.cs, the rules: docs/DESIGN.md §6.8). SIGHTLINE_STOREYS=0
// restores the board without it.
//
// On some missions from the third on, the main place has a second floor: the same walls, windows on most sides,
// a stair inside and a ladder or two up the outside to an open balcony. What the squad came for may be up there.
//
// Util.Hash3 only, never a draw from Util.Rng. The floor never decides whether a mission can be won: PlanStorey
// gives up where there is no room for a stair and a ladder, and SettleStorey checks the finished board.
public static partial class Mission
{
    public const int StoreyFrom = 3;                // the first mission that may have one
    const int StoreyShare = 60;                     // % of the main places that are rooms, not a block to fight on
    public static int StoreysCleared, StoreysDropped;    // telemetry: furniture, or the floor, taken out by SettleStorey

    public sealed partial class Site
    {
        /// The floor over this place, in the grid's own columns (right of the board), or null.
        public Site Upper;
        /// The stair: the tile you come from, the two it climbs over, and its direction.
        public (int x, int y) Foot, Low, High, Dir;
        /// Ladders: the tile it stands on, and the way it climbs.
        public readonly List<(int x, int y, int dx, int dy)> Ladders = new();
        public bool GoalUp;
        /// Where an objective stands: the seat, or the one upstairs.
        public (int x, int y) Goal => GoalUp && Upper != null ? Upper.Goal : Seat;
        public bool OnStair(int x, int y) => Upper != null && ((x, y) == Low || (x, y) == High);
        /// The tile upstairs over one of this place's.
        public (int x, int y) Over(int x, int y) => (x - X - Out + Upper.X + Upper.Out, y);
        /// How many columns this floor starts further west than the house (the finale's roof).
        public int Out;
    }

    static void PlanStorey(List<Site> sites, int gw, int gh, int mission, int key, Objective obj, bool finale, bool holdOut)
    {
        if (!Storeys.Enabled || !Heights.Enabled || sites.Count == 0 || mission < StoreyFrom || mission >= Run.MaxMissions || finale || holdOut || obj == Objective.Defend) return;
        var s = sites[0];
        if (s.Roof || Util.Hash3(key, 7, 7) % 100 >= StoreyShare) return;
        uint H(int a, int b) => Util.Hash3(key, a + 500, b);
        float N(int a, int b) => (H(a, b) & 1023) / 1023f;
        bool In((int x, int y) t) => char.IsUpper(s.RegionAt(t.x, t.y));
        var wall = s.Edges.ToDictionary(e => (e.vert, e.x, e.y), e => e.kind);
        EdgeKind Edge((int x, int y) a, (int x, int y) b) => wall.TryGetValue(a.y == b.y ? (true, Math.Max(a.x, b.x), a.y) : (false, a.x, Math.Max(a.y, b.y)), out var k) ? k : EdgeKind.None;
        bool Whole(ICollection<(int x, int y)> set, Func<(int x, int y), (int x, int y), bool> open)
        {
            if (set.Count == 0) return false;
            var seen = new HashSet<(int x, int y)> { set.First() }; var q = new List<(int x, int y)>(seen);
            for (int i = 0; i < q.Count; i++) foreach (var (dx, dy) in Four)
            { var n = (x: q[i].x + dx, y: q[i].y + dy); if (set.Contains(n) && open(q[i], n) && seen.Add(n)) q.Add(n); }
            return seen.Count == set.Count;
        }
        var floor = s.Tiles.Where(In).ToHashSet();
        if (floor.Count < 20) return;
        var doorway = new HashSet<(int x, int y)>();
        foreach (var e in s.Edges) if (e.kind is EdgeKind.Door or EdgeKind.None) { doorway.Add((e.x, e.y)); doorway.Add(e.vert ? (e.x - 1, e.y) : (e.x, e.y - 1)); }

        // the stair: against a wall, out of the way of the doors and of whatever stands in the middle
        ((int x, int y) foot, (int x, int y) lo, (int x, int y) hi, (int x, int y) d)? stair = null; float best = float.MinValue;
        foreach (var lo in floor.OrderBy(t => t.x * 100 + t.y)) foreach (var (dx, dy) in Four)
        {
            var foot = (x: lo.x - dx, y: lo.y - dy); var hi = (x: lo.x + dx, y: lo.y + dy); var top = (x: hi.x + dx, y: hi.y + dy);
            if (!floor.Contains(foot) || !floor.Contains(hi) || !floor.Contains(top)) continue;
            if (Edge(foot, lo) != EdgeKind.None || Edge(lo, hi) != EdgeKind.None || s.RegionAt(foot.x, foot.y) != s.RegionAt(top.x, top.y)) continue;
            if (doorway.Contains(lo) || doorway.Contains(hi) || doorway.Contains(top)) continue;
            if (new[] { lo, hi }.Any(t => Util.ChebyDist(t.x, t.y, s.Seat.x, s.Seat.y) <= 1)) continue;
            bool Lines(int ex, int ey) => Edge(lo, (lo.x + ex, lo.y + ey)) != EdgeKind.None && Edge(hi, (hi.x + ex, hi.y + ey)) != EdgeKind.None;
            if (!Lines(dy, dx) && !Lines(-dy, -dx)) continue;
            var below = floor.Where(t => t != hi).ToHashSet(); var above = floor.Where(t => t != hi && t != lo).ToHashSet();
            if (!Whole(below, (a, b) => Edge(a, b) is EdgeKind.None or EdgeKind.Door) || !Whole(above, (_, _) => true)) continue;
            float v = N(lo.x * 8 + dx, lo.y * 8 + dy); if (v > best) { best = v; stair = (foot, lo, hi, (dx, dy)); }
        }
        if (stair is not { } st) return;

        // the ladders: up a plain stretch of outside wall, far from the stair and from each other
        var spots = new List<(int x, int y, int dx, int dy)>();
        foreach (var t in floor.OrderBy(t => t.x * 100 + t.y)) foreach (var (dx, dy) in Four)
        {
            var o = (x: t.x - dx, y: t.y - dy); var from = (x: o.x - dx, y: o.y - dy);
            if (In(o) || from.x < 1 || from.y < 1 || from.x >= gw - 1 || from.y >= gh - 1 || t == st.lo || t == st.hi || doorway.Contains(t) || doorway.Contains(o)) continue;
            if (Edge(o, from) != EdgeKind.None || sites.Any(q => q != s && (q.Contains(o.x, o.y) || q.Contains(from.x, from.y)))) continue;
            spots.Add((o.x, o.y, dx, dy));
        }
        var toT = (x: st.hi.x + st.d.x, y: st.hi.y + st.d.y);
        for (int i = 0; i < (floor.Count >= 60 ? 2 : 1); i++)
        {
            var pick = spots.Where(p => s.Ladders.All(l => (l.dx, l.dy) != (p.dx, p.dy) && Util.ChebyDist(l.x, l.y, p.x, p.y) >= 5))
                .OrderByDescending(p => Math.Min(7, Util.ChebyDist(p.x + p.dx, p.y + p.dy, toT.x, toT.y)) + N(p.x * 8 + p.dx + 90, p.y * 8 + p.dy) * 3f).ToList();
            if (pick.Count > 0) s.Ladders.Add(pick[0]);
        }
        if (s.Ladders.Count == 0) return;
        (s.Foot, s.Low, s.High, s.Dir) = st;

        // the floor itself
        int ux = gw + 1;
        var u = s.Upper = new Site { Main = true, Name = s.Name + " UP", X = ux, Y = s.Y, W = s.W, H = s.H, Plan = new char[s.W, s.H], Arena = DeckPick(key, mission + 17) };
        for (int lx = 0; lx < s.W; lx++) for (int ly = 0; ly < s.H; ly++)
        {
            var t = (x: s.X + lx, y: s.Y + ly);
            u.Plan[lx, ly] = floor.Contains(t) && t != s.Low && t != s.High ? 'A' : ' ';
            if (u.Plan[lx, ly] == 'A') u.Tiles.Add((ux + lx, t.y));
        }
        var land = s.Ladders.Select(l => s.Over(l.x + l.dx, l.y + l.dy)).ToList();
        var arrive = s.Over(toT.x, toT.y);
        u.Doors.Add((arrive.x, arrive.y, s.High.x, s.High.y));
        for (int i = 0; i < land.Count; i++) u.Doors.Add((land[i].x, land[i].y, s.Ladders[i].x, s.Ladders[i].y));
        foreach (var (x, y) in u.Tiles) foreach (var (dx, dy) in Four)
        {
            if (u.Contains(x + dx, y + dy)) continue;
            var g0 = (x: x - ux + s.X + dx, y: y + dy);
            EdgeKind k = g0 == s.High && (dx, dy) == (-st.d.x, -st.d.y) ? EdgeKind.None        // the head of the stairs
                : g0 == s.Low || g0 == s.High ? EdgeKind.Low                                     // the rail round the well
                : (dx != 0 ? y : x - ux + s.X) % 3 == (int)(H(3, dx * 3 + dy) % 3) ? EdgeKind.High : EdgeKind.Low;   // two windows, a wall
            // the balcony: open where a ladder comes up, and one tile beside it
            for (int i = 0; i < land.Count; i++)
                if ((-s.Ladders[i].dx, -s.Ladders[i].dy) == (dx, dy) && ((x, y) == land[i] || (x, y) == (land[i].x + Math.Abs(dy), land[i].y + Math.Abs(dx)))) k = EdgeKind.None;
            u.Edges.Add(dx != 0 ? (true, dx > 0 ? x + 1 : x, y, k) : (false, x, dy > 0 ? y + 1 : y, k));
        }
        // the seat: as far from every way up as the floor allows, or straight over the one below
        float Room((int x, int y) t) => u.Doors.Min(d => Util.TileDist(d.x - ux, d.y, t.x - ux, t.y));
        var over = s.Over(s.Seat.x, s.Seat.y);
        u.Seat = u.Contains(over.x, over.y) && Room(over) >= 3 ? over : u.Tiles.OrderByDescending(Room).ThenBy(t => t.x * 100 + t.y).First();
        s.GoalUp = H(1, 1) % 100 < 50;
    }

    /// The floor and its walls, and the ground under the stair. Called where the rooms are stamped.
    static void StampStorey(Grid g, Site s, HashSet<(int, int)> occupied)
    {
        if (s.Upper == null) return;
        var u = s.Upper;
        int rx = g.AddFloor(s.X, s.W, (x, y) => u.Contains(x - s.X + u.X, y));
        if (rx != u.X) throw new InvalidOperationException($"the floor lies at {rx}, planned at {u.X}");
        foreach (var (v, x, y, k) in u.Edges) if (v) g.SetEdgeV(x, y, k); else g.SetEdgeH(x, y, k);
        // nobody walks out of the head of the stair at ground level
        if (s.Dir.x != 0) g.SetEdgeV(s.High.x + (s.Dir.x > 0 ? 1 : 0), s.High.y, EdgeKind.High); else g.SetEdgeH(s.High.x, s.High.y + (s.Dir.y > 0 ? 1 : 0), EdgeKind.High);
        foreach (var l in s.Ladders)
        {
            g.Tiles[l.x, l.y] = TileType.Floor; g.Tiles[l.x - l.dx, l.y - l.dy] = TileType.Floor;
            occupied.Add((l.x, l.y)); occupied.Add((l.x - l.dx, l.y - l.dy));
        }
        Furnish(g, u, occupied);
        foreach (var t in u.Tiles) occupied.Add(t);
    }

    /// The stair and the ladders, once the ground has its heights.
    static void RaiseStair(Grid g, Site s, HashSet<(int x, int y)> taken)
    {
        if (s.Upper == null) return;
        g.Height[s.High.x, s.High.y] = 1;
        g.Ways[s.Low.x, s.Low.y] = g.Ways[s.High.x, s.High.y] = WayTo(s.Dir.x, s.Dir.y, false);
        foreach (var l in s.Ladders) { g.Ways[l.x, l.y] = WayTo(l.dx, l.dy, true); taken.Add((l.x, l.y)); taken.Add((l.x - l.dx, l.y - l.dy)); }
    }

    /// The last word on the finished board: every tile up there can be walked to and walked away from, by the
    /// stair and without it. First the furniture goes, then the floor. True if the floor had to go: whoever
    /// calls moves what stood on it (Game.SettleStorey).
    public static bool SettleStorey(Grid g, List<Site> sites, List<Unit> players)
    {
        if (g.Slab == null || players.Count == 0) return false;
        if (sites[0].Tower) { SettleTower(g, sites[0], players); return false; }
        var s = sites.First(q => q.Upper != null); var u = s.Upper;
        bool Good()
        {
            int[,] Map(bool toward, bool noStair) => g.CostMap(players[0].X, players[0].Y, (x, y) => noStair && (x, y) == s.High, out _, 99999, toward: toward);
            var a = Map(false, false); var b = Map(true, false); var c = Map(false, true);
            bool stair = g.LevelStep(s.High.x, s.High.y, u.Doors[0].x, u.Doors[0].y) >= 0 && a[s.High.x, s.High.y] >= 0;
            return stair && u.Tiles.All(t => !g.IsFloor(t.x, t.y) || a[t.x, t.y] >= 0 && b[t.x, t.y] >= 0 && c[t.x, t.y] >= 0);
        }
        if (Good()) return false;
        foreach (var (x, y) in u.Tiles) { g.Tiles[x, y] = TileType.Floor; g.Barrel[x, y] = false; g.SetCoverHp(x, y); }
        foreach (var (x, y) in s.Ladders.Select(l => (l.x, l.y)).Concat(s.Ladders.Select(l => (l.x - l.dx, l.y - l.dy))).Append(s.Foot).Append(s.Low).Append(s.High))
        { g.Tiles[x, y] = TileType.Floor; g.Barrel[x, y] = false; g.SetCoverHp(x, y); }
        StoreysCleared++;
        if (Good()) return false;
        StoreysDropped++;
        return true;
    }
}
