using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// TERRACES, HILLS AND ROOFS for a big board with places on it (the rules: src/Levels.cs). SIGHTLINE_HEIGHT=0
// restores the board without them.
//
// A place is either a building you fight IN (walls on the edge layer, floor inside) or a block you fight ON
// (Site.Roof: solid, two levels high, stairs and ladders where the doors were). Never both: there is no floor
// under another here. Hills are the authored shapes below, set down in the open ground between the places.
//
// Util.Hash3 only, never a draw from Util.Rng. A hill never decides whether a mission can be won: every raised
// piece gets two ways up on different sides, and SettleLevels flattens whatever still cannot be walked to.
public static partial class Mission
{
    public static int LevelsFlattened;              // raised pieces SettleLevels had to take down (telemetry)

    static readonly (string Name, string[] Rows)[] Hills =
    {
        ("KNOLL",   new[] { ".11111.", "1122211", "1122211", "1111111", ".11111." }),
        ("RIDGE",   new[] { ".11111111.", "1122222211", "1122222211", ".11111111." }),
        ("BLUFF",   new[] { "..11111..", ".1112211.", "112222211", "112233211", "112233211", ".1122211.", "..11111.." }),
        ("STEPS",   new[] { "33322211", "33322211", "22222111", "22211111", "1111111.", ".11111.." }),
        ("SHELF",   new[] { "222211", "222211", "222111", "111111", ".1111." }),
        ("BENCH",   new[] { "11111111", "11111111", "1111....", "1111...." }),
        ("PLATFORM",new[] { "11111", "11111", "11111", "11111" }),
        ("SADDLE",  new[] { "2221111222", "2221111222", "1111111111", ".11111111." }),
    };

    static int[,] Shape(string[] rows, bool fx, bool fy, bool turn)
    {
        int w = rows[0].Length, h = rows.Length;
        var a = new int[turn ? h : w, turn ? w : h];
        for (int x = 0; x < w; x++) for (int y = 0; y < h; y++)
        {
            char c = rows[fy ? h - 1 - y : y][fx ? w - 1 - x : x];
            a[turn ? y : x, turn ? x : y] = c == '.' ? 0 : c - '0';
        }
        return a;
    }

    /// Which of a mission's places are blocks to fight on. Called by PlanRooms on the finished list.
    static void ChooseRoofs(List<Site> sites, int key, Objective obj, bool finale, bool holdOut)
    {
        static bool Suits(Site s) => s.Doors.Count >= 2 && s.Plan.Cast<char>().All(c => c == ' ' || char.IsUpper(c));
        var lesser = sites.Skip(1).Where(Suits).ToList();
        if (lesser.Count > 0) lesser[(int)(Util.Hash3(key, 5, 5) % (uint)lesser.Count)].Roof = true;
        // now and then the thing the squad came for is up there
        if (!finale && !holdOut && obj != Objective.Defend && Suits(sites[0]) && Util.Hash3(key, 6, 6) % 100 < 30)
        { foreach (var s in sites) s.Roof = false; sites[0].Roof = true; }
        foreach (var s in sites) if (s.Roof) s.Edges.Clear();
    }

    static readonly (int dx, int dy)[] Four = { (1, 0), (-1, 0), (0, 1), (0, -1) };
    static WayUp WayTo(int dx, int dy, bool ladder) => (WayUp)((dx, dy) switch { (1, 0) => 1, (-1, 0) => 2, (0, 1) => 3, _ => 4 } + (ladder ? 4 : 0));

    /// The last thing Build does to the ground.
    static void RaiseGround(Grid g, List<Site> sites, List<Unit> players, List<Unit> enemies, HashSet<(int, int)> evac,
                            (int x, int y)? terminal, List<(int x, int y)> charges, int missionNum)
    {
        g.ClearLevels();
        if (!Heights.Enabled || sites.Count == 0) return;
        g.Levels = true;
        Array.Clear(g.Height, 0, g.Height.Length);         // the old free-standing plateaus and the arena crops' bumps
        int key = (int)(Util.Hash3(DeckSeed, missionNum, 0x4E16) & 0x7fffffff);
        var taken = new HashSet<(int x, int y)>();
        void Take(int x, int y, int r) { for (int dx = -r; dx <= r; dx++) for (int dy = -r; dy <= r; dy++) taken.Add((x + dx, y + dy)); }
        foreach (var s in sites) foreach (var (x, y) in s.Tiles) Take(x, y, 1);
        foreach (var s in sites) if (s.Roof) RaiseRoof(g, s, sites, taken); else { foreach (var d in s.Doors) Take(d.ox * 2 - d.x, d.oy * 2 - d.y, 0); if (s.Tower) { RaiseTower(g, s, taken); return; } RaiseStair(g, s, taken); }     // a tower stands on flat ground
        foreach (var p in players) Take(p.X, p.Y, 2);
        foreach (var (x, y) in evac) Take(x, y, 1);
        if (terminal is { } t) Take(t.x, t.y, 1);
        if (charges != null) foreach (var c in charges) Take(c.x, c.y, 1);

        int want = Math.Clamp((g.W * g.H + 60) / 200, 2, 6), first = (int)(Util.Hash3(DeckSeed, 0x4E, 0) % (uint)Hills.Length);
        float px = (float)players.Average(p => p.X), py = (float)players.Average(p => p.Y);
        for (int i = 0, k = 0; i < want && k < want + Hills.Length; k++)
        {
            uint f = Util.Hash3(key, k, 1);
            var a = Shape(Hills[(first + missionNum * 3 + k) % Hills.Length].Rows, (f & 1) != 0, (f & 2) != 0, (f & 4) != 0);
            int w = a.GetLength(0), h = a.GetLength(1);
            (int x, int y) at = (-1, -1); float best = float.MinValue;
            for (int x = 0; x + w <= g.W; x++) for (int y = 0; y + h <= g.H; y++)
            {
                bool ok = true;
                for (int lx = 0; lx < w && ok; lx++) for (int ly = 0; ly < h && ok; ly++) ok = a[lx, ly] == 0 || !taken.Contains((x + lx, y + ly));
                if (!ok) continue;
                // spread over the board, and not on the squad's doorstep
                float v = (Util.Hash3(key + k, x, y) & 1023) / 1023f * 10f + Math.Min(12f, Util.TileDist((int)(x + w / 2f), (int)(y + h / 2f), (int)px, (int)py)) * 0.5f;
                if (v > best) { best = v; at = (x, y); }
            }
            if (at.x < 0) continue;
            for (int lx = 0; lx < w; lx++) for (int ly = 0; ly < h; ly++)
                if (a[lx, ly] > 0) g.Height[at.x + lx, at.y + ly] = a[lx, ly];
            // no hole between a hill and the corner of the board
            for (int lx = 0; lx < w; lx++) for (int ly = 0; ly < h; ly++)
                if (a[lx, ly] == 0 && Four.All(d => !g.InBounds(at.x + lx + d.dx, at.y + ly + d.dy) || g.Height[at.x + lx + d.dx, at.y + ly + d.dy] > 0))
                { a[lx, ly] = 1; g.Height[at.x + lx, at.y + ly] = 1; }
            for (int lx = 0; lx < w; lx++) for (int ly = 0; ly < h; ly++) if (a[lx, ly] > 0) Take(at.x + lx, at.y + ly, 2);
            var stood = enemies.Select(e => (e.X, e.Y)).ToHashSet();
            for (int lv = 1; lv <= Heights.Max; lv++) CutWays(g, at.x, at.y, w, h, lv, key + k * 16 + lv, stood, (px, py));
            i++;
        }
    }

    static void RaiseRoof(Grid g, Site s, List<Site> sites, HashSet<(int x, int y)> taken)
    {
        const int Top = 2;
        foreach (var (x, y) in s.Tiles) g.Height[x, y] = Top;
        void Clear(int x, int y) { g.Tiles[x, y] = TileType.Floor; g.Barrel[x, y] = false; }
        int stairs = 0;
        foreach (var d in s.Doors)
        {
            int dx = d.x - d.ox, dy = d.y - d.oy, bx = d.ox - dx, by = d.oy - dy;
            if (!g.InBounds(d.ox, d.oy)) continue;
            Clear(d.ox, d.oy); Clear(d.x, d.y);
            bool run = stairs < 2 && g.InBounds(bx - dx, by - dy) && !sites.Any(o => o != s && (o.Contains(bx, by) || o.Contains(bx - dx, by - dy)))
                       && g.Ways[bx, by] == WayUp.None && g.Ways[d.ox, d.oy] == WayUp.None;
            if (run)
            {
                // two tiles of stairs: ground to one, one to the roof
                stairs++; Clear(bx, by); Clear(bx - dx, by - dy);
                g.Height[d.ox, d.oy] = 1; g.Ways[d.ox, d.oy] = WayTo(dx, dy, false); g.Ways[bx, by] = WayTo(dx, dy, false);
                for (int ex = -1; ex <= 1; ex++) for (int ey = -1; ey <= 1; ey++) { taken.Add((bx + ex, by + ey)); taken.Add((bx - dx + ex, by - dy + ey)); }
            }
            else if (g.Ways[d.ox, d.oy] == WayUp.None && g.Height[d.ox, d.oy] == 0) g.Ways[d.ox, d.oy] = WayTo(dx, dy, true);
        }
    }

    /// Ways onto every piece of ground at `lv` or higher inside the box: a ramp two tiles wide where there is
    /// room, on two sides (three for a big piece), and a ladder up one sheer face.
    static void CutWays(Grid g, int bx, int by, int w, int h, int lv, int salt, HashSet<(int, int)> stood, (float x, float y) squad)
    {
        var done = new HashSet<(int x, int y)>();
        bool In(int x, int y) => x >= bx - 1 && y >= by - 1 && x <= bx + w && y <= by + h && g.InBounds(x, y);
        for (int sx = bx; sx < bx + w; sx++) for (int sy = by; sy < by + h; sy++)
        {
            if (g.Height[sx, sy] < lv || !done.Add((sx, sy))) continue;
            var piece = new List<(int x, int y)> { (sx, sy) };
            for (int q = 0; q < piece.Count; q++) foreach (var (dx, dy) in Four)
            {
                var n = (x: piece[q].x + dx, y: piece[q].y + dy);
                if (In(n.x, n.y) && g.Height[n.x, n.y] >= lv && done.Add(n)) piece.Add(n);
            }
            var foot = new List<(int x, int y, int dx, int dy, int rise)>();
            foreach (var (x, y) in piece) foreach (var (dx, dy) in Four)
            {
                int lx = x - dx, ly = y - dy;
                if (!g.InBounds(lx, ly) || g.Height[lx, ly] >= lv || g.Ways[lx, ly] != WayUp.None || stood.Contains((lx, ly))) continue;
                int ax = lx - dx, ay = ly - dy;                                    // the tile you come from
                if (!g.InBounds(ax, ay) || g.Height[ax, ay] != g.Height[lx, ly] || g.EdgeStopsMove(ax, ay, lx, ly) || g.EdgeStopsMove(lx, ly, x, y)) continue;
                foot.Add((lx, ly, dx, dy, g.Height[x, y] - g.Height[lx, ly]));
            }
            var ways = new List<(int x, int y)>();
            void Cut((int x, int y, int dx, int dy, int rise) c)
            {
                g.Ways[c.x, c.y] = WayTo(c.dx, c.dy, c.rise != 1);
                foreach (var (x, y) in new[] { (c.x, c.y), (c.x + c.dx, c.y + c.dy), (c.x - c.dx, c.y - c.dy) }) { g.Tiles[x, y] = TileType.Floor; g.Barrel[x, y] = false; }
                ways.Add((c.x, c.y));
            }
            float Noise((int x, int y, int dx, int dy, int rise) c) => (Util.Hash3(salt, c.x * 8 + c.dx, c.y * 8 + c.dy) & 1023) / 1023f;
            int want = piece.Count >= 26 ? 3 : 2;
            for (int i = 0; i < want; i++)
            {
                // well apart if there is room, on a small top at least not the same ramp
                List<(int x, int y, int dx, int dy, int rise)> open = new();
                for (int gap = 2; gap >= 1 && open.Count == 0; gap--)
                    open = foot.Where(c => (c.rise == 1 || gap == 1 && c.rise > 1) && g.Ways[c.x, c.y] == WayUp.None && ways.All(o => Util.ChebyDist(o.x, o.y, c.x, c.y) > gap)).ToList();
                if (open.Count == 0) break;
                bool Pair((int x, int y, int dx, int dy, int rise) c) => open.Any(o => o.dx == c.dx && o.dy == c.dy && (o.x, o.y) == (c.x + Math.Abs(c.dy), c.y + Math.Abs(c.dx)));
                var pick = open.OrderByDescending(c => (Pair(c) ? 4f : 0f) + Noise(c) * 3f
                    + (i == 0 ? -Util.TileDist(c.x, c.y, (int)squad.x, (int)squad.y) * 0.25f : ways.Min(o => Util.TileDist(o.x, o.y, c.x, c.y)) * 0.6f)).First();
                Cut(pick);
                var mate = open.FirstOrDefault(o => o.dx == pick.dx && o.dy == pick.dy && (o.x, o.y) == (pick.x + Math.Abs(pick.dy), pick.y + Math.Abs(pick.dx)));
                if (mate.rise == 1) Cut(mate);
            }
            var sheer = foot.Where(c => c.rise >= 2 && g.Ways[c.x, c.y] == WayUp.None && ways.All(o => Util.ChebyDist(o.x, o.y, c.x, c.y) > 2)).OrderByDescending(Noise).ToList();
            if (sheer.Count > 0) Cut(sheer[0]);
        }
    }

    /// After the last thing that shapes the board: ground nobody can walk to, or walk away from, is taken down.
    public static void SettleLevels(Grid g, List<Site> sites, List<Unit> players, IEnumerable<(int x, int y)> need)
    {
        if (!g.Levels || players.Count == 0) return;
        var must = need.ToList();
        for (int pass = 0; pass < 60; pass++)
        {
            var to = g.CostMap(players[0].X, players[0].Y, null, out _, 99999);
            var back = g.CostMap(players[0].X, players[0].Y, null, out _, 99999, toward: true);
            bool Lost(int x, int y) => to[x, y] < 0 || back[x, y] < 0;
            // boxed in by its own cover: a block goes, not the hill
            bool opened = false;
            for (int x = 0; x < g.W && !opened; x++) for (int y = 0; y < g.H && !opened; y++)
            {
                if (!g.IsFloor(x, y) || !Lost(x, y)) continue;
                foreach (var (dx, dy) in Four)
                    if (g.InBounds(x + dx, y + dy) && !g.IsFloor(x + dx, y + dy) && !g.IsRift(x + dx, y + dy) && g.Height[x + dx, y + dy] == g.Height[x, y]
                        && Four.Any(f => g.InBounds(x + dx + f.dx, y + dy + f.dy) && g.Height[x + dx + f.dx, y + dy + f.dy] == g.Height[x, y]
                                         && g.IsFloor(x + dx + f.dx, y + dy + f.dy) && !Lost(x + dx + f.dx, y + dy + f.dy) && !g.EdgeStopsMove(x + dx, y + dy, x + dx + f.dx, y + dy + f.dy))
                        && !g.EdgeStopsMove(x, y, x + dx, y + dy))
                    { g.Tiles[x + dx, y + dy] = TileType.Floor; g.Barrel[x + dx, y + dy] = false; g.SetCoverHp(x + dx, y + dy); g.CoverSeed[x + dx, y + dy] = Grid.NoSeed; opened = true; break; }
            }
            if (opened) continue;
            (int x, int y) bad = (-1, -1);
            for (int x = 0; x < g.W && bad.x < 0; x++) for (int y = 0; y < g.H && bad.x < 0; y++)
            {
                if (!g.IsFloor(x, y) || !Lost(x, y)) continue;
                if (g.Height[x, y] > 0) bad = (x, y);
                // a pocket at the foot of a hill: the hill that closes it goes
                else foreach (var (dx, dy) in Four) if (g.HeightAt(x + dx, y + dy) > 0) bad = (x + dx, y + dy);
            }
            if (bad.x < 0) return;
            var q = new List<(int x, int y)> { bad }; var seen = new HashSet<(int, int)> { bad };
            for (int i = 0; i < q.Count; i++) foreach (var (dx, dy) in Four)
            {
                var n = (x: q[i].x + dx, y: q[i].y + dy);
                if (g.HeightAt(n.x, n.y) > 0 && seen.Add(n)) q.Add(n);
            }
            foreach (var (x, y) in q) { g.Height[x, y] = 0; g.Ways[x, y] = WayUp.None; }
            LevelsFlattened++;
            for (int x = 0; x < g.W; x++) for (int y = 0; y < g.H; y++)
            {
                var (dx, dy) = Grid.WayDir(g.Ways[x, y]);
                if (g.Ways[x, y] != WayUp.None && g.HeightAt(x + dx, y + dy) <= g.Height[x, y] && !(g.Slab != null && g.InBounds(x + dx, y + dy) && g.Up[x + dx, y + dy] > 0)) g.Ways[x, y] = WayUp.None;
            }
        }
    }
}
