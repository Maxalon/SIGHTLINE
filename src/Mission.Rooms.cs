using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// ROOMS — a big board contains places. SIGHTLINE_ROOMS=0 restores the board without them.
//
// One MAIN site and one or two lesser ones per big campaign board. A site is a SHELL (authored below: a
// floor plan whose walls, windows and doors live on the edge layer, so they cost no floor) furnished with
// a crop of one of the 35 authored arenas (Maps), dealt from the run's own no-repeat deck. The two halves
// vary independently, so a run does not see the same place twice.
//
// Everything here is a pure function of (map seed, mission, objective, board size): Util.Hash3 only, never
// a draw from Util.Rng. CONTINUE therefore rebuilds the same rooms.
//
// A room never decides whether a mission can be won: every shell has at least two ways in, a ring of one
// tile around it is kept clear so it can always be walked around, and SettleRooms checks the finished
// board and takes a shell's walls down if anything in it cannot be reached.
public static partial class Mission
{
    public static bool Rooms = true;
    /// SIGHTLINE_ROOMOBJ=0: the objective stands on its old literal tile and the rooms make way for it.
    public static bool RoomObjectives = true;

    public sealed partial class Site
    {
        public bool Main;
        public bool Roof;                                                      // a solid block to fight on, not a room (Mission.Levels.cs)
        public string Name;
        public int Arena, X, Y, W, H;
        public char[,] Plan;                                                   // region per local tile, ' ' = outside
        public (int x, int y) Seat;                                            // where an objective stands
        public readonly HashSet<(int x, int y)> Tiles = new();                 // interior
        public readonly List<(int x, int y, int ox, int oy)> Doors = new();    // outer entrances: inside tile, outside tile
        public readonly List<(bool vert, int x, int y, EdgeKind kind)> Edges = new();
        public (int x, int y) Centre => (X + W / 2, Y + H / 2);
        public bool Contains(int x, int y) => Tiles.Contains((x, y));
        public char RegionAt(int x, int y) => x < X || y < Y || x >= X + W || y >= Y + H ? ' ' : Plan[x - X, y - Y];
    }

    /// The sites of the board being built, main first. Handed over by Game.SetupMission and consumed by the
    /// next Build, so a self-test that calls Build on its own never inherits somebody else's rooms.
    public static List<Site> PendingRooms;
    public static int RoomsOpened;                  // sites SettleRooms had to take the walls off (telemetry)

    // ── the shells ──────────────────────────────────────────────────────────────────────────────────────
    // Plan rows: a capital letter is a room behind HIGH walls, a small one a yard behind LOW ones, a space
    // is outside. Two different neighbours have a wall between them. `Openings` are the exceptions, each
    // "x,y" + the side of that tile (N/E/S/W) + what is there: '+' door, 'o' window (see and shoot, no
    // passage), '.' a gap.
    sealed record Shell(string Name, string[] Plan, (int x, int y) Seat, string Openings);

    static string[] Rep(int n, string row) => Enumerable.Repeat(row, n).ToArray();
    static string[] Cat(params string[][] a) => a.SelectMany(r => r).ToArray();

    static readonly Shell[] MainShells =
    {
        new("HALL", Rep(7, "AAAAAAAAAAA"), (6, 3),
            "0,3W+ 0,1Wo 0,5Wo 4,0N+ 8,0No 3,6S+ 7,6So 10,2E+ 10,5Eo"),
        new("TWIN ROOMS", Rep(7, "AAAAAABBBBBB"), (8, 3),
            "5,1E+ 5,4E. 5,5E. 0,3W+ 0,1Wo 0,5Wo 2,0N+ 9,0No 8,6S+ 3,6So 11,2E+ 11,5Eo"),
        new("ELBOW HOUSE", Cat(Rep(4, "AAAAAAAAAAA"), Rep(4, "AAAAA      ")), (6, 2),
            "0,2W+ 0,5Wo 2,7S+ 4,6Eo 7,3S+ 9,3So 10,1E+ 3,0No 8,0No"),
        new("COURTYARD", Cat(Rep(2, "yyyyyyyyyyyy"), Rep(4, "yyyyyyBBBBBy"), Rep(2, "yyyyyyyyyyyy")), (8, 3),
            "0,3W. 0,4W. 4,0N. 9,0N. 3,7S. 8,7S. 11,2E. 11,5E. 6,3W+ 6,5Wo 8,5S+ 10,4E+ 8,2No"),
        new("CROSS", Cat(Rep(2, "   AAAAA   "), Rep(4, "AAAAAAAAAAA"), Rep(2, "   AAAAA   ")), (5, 3),
            "0,3W+ 0,4Wo 5,0N+ 10,4E+ 10,3Eo 5,7S+ 3,1Wo 7,6Eo 1,2No 9,5So"),
        new("KEEP", Cat(Rep(2, "AAAAAAAAAAA"), Rep(4, "AAAABBBBAAA"), Rep(2, "AAAAAAAAAAA")), (5, 3),
            "0,3W+ 0,5Wo 5,0N+ 8,0No 10,4E+ 10,1Eo 3,7S+ 7,7So 4,3W+ 6,5S+ 7,3E+ 5,2No"),
        new("BARRACKS", Rep(7, "AAAABBBBCCCC"), (6, 3),
            "3,2E+ 3,5E. 7,4E+ 7,1E. 0,1W+ 0,4Wo 5,0N+ 6,6S+ 1,6So 10,0No 11,3E+ 9,6So"),
    };

    static readonly Shell[] LesserShells =
    {
        new("HUT", Rep(5, "AAAAAA"), (3, 2), "0,2W+ 5,3E+ 3,0No 2,4So 4,0N+"),
        new("SHED", Rep(5, "AAAAAAA"), (4, 2), "0,1Wo 0,3W+ 6,1E. 6,2E. 3,0N+ 4,4So 1,4So"),
        new("ELBOW", Cat(Rep(3, "AAAAAAA"), Rep(3, "AAA    ")), (3, 1), "0,1W+ 1,5S+ 6,1E+ 4,0No 0,4Wo 5,2So"),
        new("PEN", Rep(5, "yyyyyyy"), (3, 2), "0,2W. 3,0N. 6,1E. 4,4S."),
        new("SPLIT", Rep(5, "AAAABBBB"), (5, 2), "3,3E+ 0,1W+ 5,0N+ 7,3E+ 2,4S+ 1,0No 5,4So 0,3Wo"),
        new("BACK ROOM", Cat(Rep(4, "AAAAAA"), Rep(2, "AABBBB")), (3, 2), "2,5W+ 4,5S+ 0,1W+ 5,2E+ 3,0No 0,4Wo 5,4Eo 1,5So"),
        new("POST", Rep(4, "AAAAA"), (2, 2), "0,1W+ 4,2E+ 2,0No 1,3S+ 3,3So"),
    };

    static Site Place(Shell s, int x, int y, bool fx, bool fy, bool main, int biome, int seed)
    {
        int w = s.Plan[0].Length, h = s.Plan.Length;
        var t = new Site { Main = main, Name = s.Name, X = x, Y = y, W = w, H = h, Plan = new char[w, h] };
        int Fx(int lx) => fx ? w - 1 - lx : lx; int Fy(int ly) => fy ? h - 1 - ly : ly;
        for (int lx = 0; lx < w; lx++) for (int ly = 0; ly < h; ly++) t.Plan[Fx(lx), Fy(ly)] = s.Plan[ly][lx];
        t.Seat = (x + Fx(s.Seat.x), y + Fy(s.Seat.y));

        char R(int lx, int ly) => lx < 0 || ly < 0 || lx >= w || ly >= h ? ' ' : t.Plan[lx, ly];
        var kinds = new Dictionary<(bool v, int x, int y), EdgeKind>();
        void Wall(bool v, int ex, int ey, char a, char b)
        {
            if (a == b) return;
            var k = char.IsUpper(a) || char.IsUpper(b) ? EdgeKind.High : EdgeKind.Low;
            // the biome's wear: a stretch of wall fallen to a parapet, or gone
            if (k == EdgeKind.High)
            {
                var (low, gone) = Wear[Math.Clamp(biome, 0, Wear.Length - 1)];
                int roll = (int)(Util.Hash3(seed, ex * 71 + (v ? 1 : 0), ey + 9000) % 100);
                if (roll < gone) k = EdgeKind.None; else if (roll < gone + low) k = EdgeKind.Low;
            }
            kinds[(v, ex, ey)] = k;
        }
        for (int ly = 0; ly < h; ly++) for (int lx = 0; lx <= w; lx++) Wall(true, x + lx, y + ly, R(lx - 1, ly), R(lx, ly));
        for (int lx = 0; lx < w; lx++) for (int ly = 0; ly <= h; ly++) Wall(false, x + lx, y + ly, R(lx, ly - 1), R(lx, ly));

        foreach (var o in s.Openings.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            int comma = o.IndexOf(','); char side = o[^2], kind = o[^1];
            int lx = Fx(int.Parse(o[..comma])), ly = Fy(int.Parse(o[(comma + 1)..^2]));
            if (fx && side is 'E' or 'W' && fx) side = side == 'E' ? 'W' : 'E';
            if (fy && side is 'N' or 'S' && fy) side = side == 'N' ? 'S' : 'N';
            var (dx, dy) = side switch { 'E' => (1, 0), 'W' => (-1, 0), 'S' => (0, 1), _ => (0, -1) };
            var key = dx != 0 ? (true, x + lx + (dx > 0 ? 1 : 0), y + ly) : (false, x + lx, y + ly + (dy > 0 ? 1 : 0));
            kinds[key] = kind switch { '+' => EdgeKind.Door, 'o' => EdgeKind.Low, _ => EdgeKind.None };
        }
        foreach (var (k, v) in kinds) t.Edges.Add((k.v, k.x, k.y, v));
        for (int lx = 0; lx < w; lx++) for (int ly = 0; ly < h; ly++) if (t.Plan[lx, ly] != ' ') t.Tiles.Add((x + lx, y + ly));
        foreach (var (v, ex, ey, k) in t.Edges)
        {
            if (k is not (EdgeKind.Door or EdgeKind.None)) continue;
            var a = v ? (x: ex - 1, y: ey) : (x: ex, y: ey - 1); var b = (x: ex, y: ey);
            if (t.Tiles.Contains(a) == t.Tiles.Contains(b)) continue;
            var (i, u) = t.Tiles.Contains(a) ? (a, b) : (b, a);
            t.Doors.Add((i.x, i.y, u.x, u.y));
        }
        return t;
    }

    // per biome (STEEL ARID TUNDRA VERDANT ASH VOID NEON MAGMA): % of plain wall fallen to a parapet, % gone
    static readonly (int low, int gone)[] Wear = { (0, 0), (12, 4), (8, 0), (10, 4), (12, 8), (4, 8), (0, 0), (6, 8) };

    // ── where they go ───────────────────────────────────────────────────────────────────────────────────

    /// The sites for one mission. Main first; the lesser ones are ordered west to east.
    public static List<Site> PlanRooms(int seed, int mission, Objective obj, int gw, int gh, int biome,
                                       int shape, bool finale, bool redeploy = false)
    {
        var sites = new List<Site>();
        if (gw < 28 || gh < 17) return sites;
        int key = (int)(Util.Hash3(seed, mission, redeploy ? 0x7B1 : 0x7B0) & 0x7fffffff);
        uint H(int a, int b) => Util.Hash3(key, a, b);

        var squad = SpawnTableFor(shape, gw, gh, LandingShift(obj, mission));
        int sx0 = squad.Min(t => t.x), sx1 = squad.Max(t => t.x), sy0 = squad.Min(t => t.y), sy1 = squad.Max(t => t.y);
        var start = ((sx0 + sx1) / 2f, (sy0 + sy1) / 2f);
        // surrounded (ENVELOP) with nobody to hunt: the squad starts in the place, and the force around it
        bool holdOut = shape == DeployEnvelop && (obj == Objective.Defend || obj == Objective.Eliminate);
        var (lx, ly) = (gw / 2, gh / 2);                                        // the literal objective

        bool exits = obj is not (Objective.Eliminate or Objective.Decapitate or Objective.Defend);   // either far corner may be the way out

        bool Fits(int x, int y, int w, int h, bool main, int gap)
        {
            bool Near(int x0, int y0, int x1, int y1, int by) => x <= x1 + by && x + w - 1 >= x0 - by && y <= y1 + by && y + h - 1 >= y0 - by;
            if (x < 2 || y < 2 || x + w > gw - 2 || y + h > gh - 2) return false;
            if (!(main && holdOut) && Near(sx0, sy0, sx1, sy1, 2)) return false;
            if (exits && (Near(gw - 2, 0, gw - 1, 3, 2) || Near(gw - 2, gh - 4, gw - 1, gh - 1, 2))) return false;
            if (!RoomObjectives && Near(lx - 5, ly - 3, lx + 5, ly + 3, 0)) return false;
            foreach (var o in sites) if (Near(o.X, o.Y, o.X + o.W - 1, o.Y + o.H - 1, gap)) return false;
            return true;
        }
        Site Best(Shell[] book, int deck, bool main, float tx, float ty, int salt)
        {
            // the shell is dealt from a per-run order, so neighbouring missions do not repeat one
            for (int gap = 3; gap >= 2; gap--) for (int k = 0; k < book.Length; k++)
            {
                var s = book[(int)((Util.Hash3(seed, main ? 71 : 72, 0) + (uint)(deck + k)) % (uint)book.Length)];
                int w = s.Plan[0].Length, h = s.Plan.Length;
                float bs = float.MaxValue; (int x, int y) at = (-1, -1);
                for (int x = 2; x + w <= gw - 2; x++) for (int y = 2; y + h <= gh - 2; y++)
                {
                    if (!Fits(x, y, w, h, main, gap)) continue;
                    float d = MathF.Abs(x + w / 2f - tx) + MathF.Abs(y + h / 2f - ty)
                              + (H(salt * 1000 + x, y) & 1023) / 1023f * 5f;
                    if (d < bs) { bs = d; at = (x, y); }
                }
                if (at.x < 0) continue;
                uint f = H(salt, 77);
                var t = Place(s, at.x, at.y, (f & 1) != 0, (f & 2) != 0, main, biome, key + salt);
                t.Arena = DeckPick(main ? seed : seed ^ (salt * 7919), mission);
                return t;
            }
            return null;
        }

        float R(int a) => (H(a, 31) & 1023) / 1023f;
        float up = R(1) < 0.5f ? -1 : 1;
        var (mx, my) = finale ? (gw * 0.76f, gh * 0.5f)
            : obj switch
            {
                _ when holdOut => start,
                Objective.Defend => (gw * 0.42f, gh * (0.42f + 0.16f * R(2))),
                Objective.Decapitate => (gw * 0.70f, gh * (0.35f + 0.30f * R(2))),
                Objective.Eliminate => (gw * 0.58f, gh * (0.35f + 0.30f * R(2))),
                _ => (gw * 0.56f, gh * (0.42f + 0.22f * R(2))),
            };
        var main = Best(MainShells, mission, true, mx, my, 1) ?? Best(LesserShells, mission, true, mx, my, 1);   // a tight board gets a small one
        if (main == null) return sites;
        sites.Add(main);
        var (cx, cy) = main.Centre;

        // the lesser sites: the first between the squad and the main one, the second on the far side of it
        int lesser = finale || gw >= 36 ? 2 : 1;
        var near = holdOut ? (x: gw * 0.80f, y: cy + up * gh * 0.2f) : (x: start.Item1 + (cx - start.Item1) * 0.5f, y: cy + up * gh * 0.28f);
        var far = (x: MathF.Min(gw - 8, cx + gw * 0.18f), y: cy - up * gh * 0.32f);
        if (exits)
        {
            // on the way out: extraction is the north-east corner, a task's is whichever east corner is further
            bool south = (obj is Objective.Hack or Objective.Sabotage) && cy < gh / 2;
            far = ((cx + gw) / 2f + 1, south ? (cy + gh) / 2f + 2 : cy / 2f - 1);
            near.y = cy + (south ? -1 : 1) * gh * 0.28f;
        }
        if (finale) { near = (gw * 0.40f, gh * 0.18f); far = (gw * 0.52f, gh * 0.84f); }      // one relay after the other, not both on the way
        for (int i = 0; i < lesser; i++)
        {
            var (tx, ty) = i == 0 ? near : far;
            var t = Best(LesserShells, mission * 2 + i, false, tx, ty, 2 + i);
            if (t != null) sites.Add(t);
        }
        if (Heights.Enabled) ChooseRoofs(sites, key, obj, finale, holdOut);
        PlanStorey(sites, gw, gh, mission, key, obj, finale, holdOut);
        return sites;
    }

    // ── laying them down ────────────────────────────────────────────────────────────────────────────────

    /// Nobody is stationed on top of an objective.
    static void ClearSeats(Grid g, List<Site> sites, List<Unit> enemies, HashSet<(int, int)> occupied)
    {
        foreach (var s in sites) foreach (var e in enemies)
        {
            if ((e.X, e.Y) != s.Seat) continue;
            var to = s.Tiles.Where(t => t != s.Seat && !occupied.Contains(t)).OrderBy(t => Util.TileDist(t.x, t.y, e.X, e.Y)).ThenBy(t => t.x * 100 + t.y).First();
            occupied.Remove((e.X, e.Y)); (e.X, e.Y) = to; occupied.Add(to);
        }
    }

    static void StampRooms(Grid g, List<Site> sites, HashSet<(int, int)> occupied, List<Unit> enemies)
    {
        foreach (var s in sites)
        {
            if (s.Tower) StampTower(g, s, occupied);
            else
            {
                foreach (var (v, x, y, k) in s.Edges) if (v) g.SetEdgeV(x, y, k); else g.SetEdgeH(x, y, k);
                Furnish(g, s, occupied);
                StampStorey(g, s, occupied);
            }
            foreach (var (x, y) in s.Tiles)
                for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) occupied.Add((x + dx, y + dy));
            foreach (var d in s.Doors) occupied.Add((d.ox * 2 - d.x, d.oy * 2 - d.y));     // the step beyond the threshold
        }
    }

    /// The inside of a site: a crop of its arena, laid around the doors, the seat and whoever stands there.
    static void Furnish(Grid g, Site s, HashSet<(int, int)> occupied)
    {
        var keep = new HashSet<(int x, int y)> { s.Seat };
        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) keep.Add((s.Seat.x + dx, s.Seat.y + dy));
        foreach (var (v, x, y, k) in s.Edges)
        {
            if (k is not (EdgeKind.Door or EdgeKind.None)) continue;
            keep.Add((x, y)); keep.Add(v ? (x - 1, y) : (x, y - 1));
        }
        if (s.Roof) foreach (var d in s.Doors) keep.Add((d.x, d.y));
        if (s.Upper != null)
        {
            keep.Add(s.Foot); keep.Add(s.Low); keep.Add(s.High); keep.Add((s.High.x + s.Dir.x, s.High.y + s.Dir.y));
            foreach (var l in s.Ladders) { keep.Add((l.x, l.y)); keep.Add((l.x - l.dx, l.y - l.dy)); }
        }
        bool Free((int x, int y) t) => !keep.Contains(t) && !occupied.Contains(t);
        var tpl = Maps.ArenaAt(s.Arena).Tiles;
        int th = tpl.Length, tw = tpl[0].Length;
        (int x, int y) crop = (0, 0); float best = float.MaxValue;
        for (int ox = 0; ox + s.W <= tw; ox++) for (int oy = 0; oy + s.H <= th; oy++)
        {
            int cover = 0;
            foreach (var t in s.Tiles) if (Free(t) && tpl[oy + t.y - s.Y][ox + t.x - s.X] is 'o' or '#') cover++;
            // about one tile in five: enough to fight from, not so much that the room is a maze
            float d = MathF.Abs(cover / (float)s.Tiles.Count - 0.19f) + (Util.Hash3(s.X * 64 + s.Y, ox, oy) & 1023) / 1023f * 0.05f;
            if (d < best) { best = d; crop = (ox, oy); }
        }
        foreach (var t in s.Tiles)
        {
            char c = tpl[crop.y + t.y - s.Y][crop.x + t.x - s.X];
            if (c == '^') g.Height[t.x, t.y] = 1; else if (c == '=') g.Height[t.x, t.y] = 2;
            if (!Free(t)) continue;
            if (c == 'o') g.Tiles[t.x, t.y] = TileType.LowCover; else if (c == '#') g.Tiles[t.x, t.y] = TileType.HighCover;
        }
        // no pockets: every floor tile inside, and so every other door, can be walked to from the first
        // door without going outside
        for (int pass = 0; pass < 40; pass++)
        {
            var seen = new HashSet<(int x, int y)>(); var q = new Queue<(int x, int y)>();
            seen.Add((s.Doors[0].x, s.Doors[0].y)); q.Enqueue((s.Doors[0].x, s.Doors[0].y));
            while (q.Count > 0)
            {
                var (x, y) = q.Dequeue();
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    if (s.Contains(x + dx, y + dy) && g.Tiles[x + dx, y + dy] == TileType.Floor
                        && !g.EdgeStopsMove(x, y, x + dx, y + dy) && !(s.Upper != null && (x + dx, y + dy) == s.High) && seen.Add((x + dx, y + dy))) q.Enqueue((x + dx, y + dy));
            }
            var shut = s.Tiles.Where(t => g.Tiles[t.x, t.y] == TileType.Floor && !seen.Contains(t) && !(s.Upper != null && t == s.High)).OrderBy(t => t.x * 100 + t.y).ToList();
            if (shut.Count == 0) break;
            bool opened = false;
            foreach (var t in s.Tiles.Where(t => g.Tiles[t.x, t.y] != TileType.Floor).OrderBy(t => t.x * 100 + t.y))
            {
                bool a = false, b = false;
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var n = (t.x + dx, t.y + dy);
                    if (!s.Tiles.Contains(n) || g.EdgeStopsMove(t.x, t.y, n.Item1, n.Item2)) continue;
                    a |= seen.Contains(n); b |= shut.Contains(n);
                }
                if (a && b) { g.Tiles[t.x, t.y] = TileType.Floor; opened = true; break; }
            }
            if (!opened) { foreach (var t in s.Tiles) g.Tiles[t.x, t.y] = TileType.Floor; break; }
        }
    }

    /// The last word on the finished board: whatever cannot be reached in or through a site opens it up.
    /// `need` is every tile the mission depends on.
    public static void SettleRooms(Grid g, List<Site> sites, List<Unit> players, IEnumerable<(int x, int y)> need)
    {
        if (sites == null || sites.Count == 0 || players.Count == 0) return;
        var must = need.ToList();
        for (int i = 0; i <= sites.Count; i++)
        {
            var cost = g.CostMap(players[0].X, players[0].Y, null, out _, 99999);
            Site bad = sites.FirstOrDefault(s => s.Edges.Count > 0 && (cost[s.Seat.x, s.Seat.y] < 0
                || s.Tiles.Any(t => g.IsFloor(t.x, t.y) && cost[t.x, t.y] < 0)));
            if (bad == null && must.Any(t => cost[t.x, t.y] < 0))
            {
                // only if it is a wall that is in the way
                bool e0 = Edges.Enabled; Edges.Enabled = false;
                var open = g.CostMap(players[0].X, players[0].Y, null, out _, 99999); Edges.Enabled = e0;
                if (must.Any(t => cost[t.x, t.y] < 0 && open[t.x, t.y] >= 0)) bad = sites.FirstOrDefault(s => s.Edges.Count > 0);
            }
            if (bad == null) return;
            foreach (var (v, x, y, _) in bad.Edges) if (v) g.SetEdgeV(x, y, EdgeKind.None); else g.SetEdgeH(x, y, EdgeKind.None);
            bad.Edges.Clear(); RoomsOpened++;
        }
    }
}
