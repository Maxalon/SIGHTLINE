using System;
using System.Collections.Generic;

namespace Sightline;

// STOREYS: a building with a floor over its rooms. SIGHTLINE_STOREYS=0 restores the board without them.
//
// THE ATLAS. A floor is an extra rectangle of the same 2D grid, right of the board behind an out-of-bounds
// column: tile (x, y) of a floor stands over world tile (Atlas.X(x), y). Rows never move, only columns do.
// `Grid.W` stays the width of the BOARD; `Grid.AW` is the width of everything, floors included. With no floors
// AW == W, Slab is null and every line below is the identity.
//
// The rules (docs/DESIGN.md §6.8). An upper floor is LEVEL 2, and the rules of height hold for it:
//   UP       by the stairs inside or the ladder outside
//   DOWN     the same way, or over an open edge
//   SIGHT    out of a window or an open edge; the floor itself stops it, except down the stairwell
//   BLASTS   stay on their floor
//   DISTANCE is measured on the map; two tiles on different floors are never nearer than 2 for each floor between
//
// More than one upper floor (a TOWER, src/Mission.Tower.cs): floor f is level 2f, and three lines are added. Each
// needs two floors to lie between two tiles, so none of them can be met on a board with one:
//   DOWN     on foot one floor at a time: a drop of more than Heights.Max levels is a fall, never a step
//   SIGHT    any floor that lies between two people, or over the way, hides them from each other
//   SOUND    a floor swallows Atlas.Muffle tiles of it (this one is asked for by Atlas.Tall)
public static class Storeys
{
    public static bool Enabled = true;
    public const int LevelsPerFloor = 2;
    /// SIGHTLINE_ACT=2, a developer's switch: every new run is act 2, whatever the profile has open; headless, every run is
    /// (Game.Act). Otherwise the act is the run's own (Run.Act). SIGHTLINE_TOWER=<n>: towers of this many floors in any act.
    public static bool Act2; public static int Tower;
    /// SIGHTLINE_GROUND=<0 to 6>, to look at it or to test it: every tower but the finale's stands on this ground floor (Mission.GroundNames).
    public static int Ground = -1;
    /// The first two missions of a tower act are in a building of three floors (docs/TOWER.md section 12). SIGHTLINE_ACT2OPENING=0: on act 1's 18x11 board.
    public static bool Opening = true;
    /// How a tower is climbed and held (docs/TOWER.md §3). Each has a switch that restores the tower without it:
    /// SIGHTLINE_TOWERLADDER=0, SIGHTLINE_TOWERPODS=0, SIGHTLINE_TOWEREXIT=0,
    /// SIGHTLINE_TOWERSTART=0.
    public static bool LongLadder = true, Held = true, NearPad = true, AtTheCorner = true;
    /// A body for floors (docs/TOWER.md §9): SIGHTLINE_DOORMAN=0 leaves him out.
    public static bool Doorman = true;
    /// The last mission of a tower campaign on its roof (docs/TOWER.md section 11). SIGHTLINE_ROOFFINALE=0: on act 1's board.
    public static bool RoofFinale = true;
    /// The PORTER's gun comes before his wire: SIGHTLINE_PORTERSHOT=0 is the one who always sees to the wire first (docs/TOWER.md §10).
    public static bool PorterShoots = true;
    /// The finale's lower relay stands by the ladder up. Off: in the middle of its floor.
    public static bool RelayAtLadder = true;
    /// The finale holds nobody back before both relays have a guard. Off: two are held back, whatever that leaves.
    public static bool BothGuarded = true;
    /// The second try of the finale on the roof meets the boss and two of its guard at most (src/Mission.Roof.cs).
    public static bool GuardFellBack = true;
    /// A fall of more than one floor kills in every tower, both sides. Off: in the finale only (Game.Deadly).
    public static bool FallKills = true;
    /// Who comes after a freed captive comes from both sides, from below and at the pad in turn: SIGHTLINE_TOWERPURSUIT=0 is from
    /// below only (docs/TOWER.md §10).
    public static bool PadPursuit = true;
    /// What is thrown to another floor needs an open line there, on both sides (Grid.ThrowOpen). SIGHTLINE_THROWLINE=0: it goes through the floor.
    public static bool ThrowsNeedLine = true;
}

/// Where the columns of the live board's floors are. One board is live at a time; a Grid without floors never
/// asks. The one place a raw coordinate becomes a place in the world.
public static class Atlas
{
    static int From = int.MaxValue;     // the first column that is not the board
    static int[] Shift = Array.Empty<int>();
    static byte[] FloorOf = Array.Empty<byte>();

    /// The world column a tile stands on.
    public static int X(int x) => x < From ? x : x < Shift.Length ? x - Shift[x] : x;
    public static int Floor(int x) => x < From || x >= FloorOf.Length ? 0 : FloorOf[x];
    /// From one tile to another in the world, east positive.
    public static int Dx(int x0, int x1) => X(x1) - X(x0);
    /// How many floors lie between two tiles.
    public static int Apart(int x0, int x1) => Math.Abs(Floor(x0) - Floor(x1));

    /// A building with more than one floor over the ground.
    public static bool Tall => Top >= 2;
    /// The highest floor there is.
    public static int Top => FloorOf.Length > 0 ? FloorOf[^1] : 0;
    /// How many tiles of earshot one floor of a tall building costs.
    public const int Muffle = 7;
    /// How far a noise has to travel: the distance, and what the floors between swallow.
    public static float Ear(int ax, int ay, int bx, int by) => Util.TileDist(ax, ay, bx, by) + (Tall ? Muffle * Apart(ax, bx) : 0);

    public static void Clear() { From = int.MaxValue; Shift = Array.Empty<int>(); FloorOf = Array.Empty<byte>(); }
    public static void Set(int from, int[] shift, byte[] floorOf) { From = from; Shift = shift; FloorOf = floorOf; }
}

public partial class Grid
{
    /// The width of the whole atlas: the board, and every floor behind it.
    public int AW = Cfg.GridW;
    public bool[,] Slab;          // [AW, H]: this atlas tile is part of an upper floor. Null: no floors
    public int[,] Up;             // [AW, H]: the atlas column of the next floor over this tile, 0 = open sky
    int[] _shift; byte[] _floorOf;

    public int FloorAt(int x) => Slab == null ? 0 : Atlas.Floor(x);
    /// May a frag or a canister fly from the one tile to the other? On the same floor always, over cover and walls. To another
    /// floor only where one tile sees the other: through a hole, or past the outside.
    public bool ThrowOpen(int x0, int y0, int x1, int y1) => !Storeys.ThrowsNeedLine || FloorAt(x0) == FloorAt(x1) || CanSee(x0, y0, x1, y1);
    /// How high a tile's surface is, in levels: the ground's own height, or two levels for every floor.
    public int LevelAt(int x, int y) => HeightAt(x, y) + (Slab == null || x < W ? 0 : Storeys.LevelsPerFloor * Atlas.Floor(x));

    /// Back to a bare board.
    public void ClearFloors()
    {
        if (Slab != null) { Slab = null; Up = null; _shift = null; _floorOf = null; Resize(W); }
        Atlas.Clear();
    }

    /// A floor over the tiles `has` accepts (atlas coordinates of the floor below) in the box x0..x0+w-1.
    /// Returns its first column. Everything on it starts as bare floor.
    public int AddFloor(int x0, int w, Func<int, int, bool> has)
    {
        int rx = AW + 1, under = Atlas.Floor(x0), wx = Atlas.X(x0);
        Resize(rx + w);
        for (int l = 0; l < w; l++)
        {
            _shift[rx + l] = rx - wx; _floorOf[rx + l] = (byte)(under + 1);
            for (int y = 0; y < H; y++)
                if (InBounds(x0 + l, y) && has(x0 + l, y)) { Slab[rx + l, y] = true; Up[x0 + l, y] = rx + l; }
        }
        Atlas.Set(W, _shift, _floorOf);
        return rx;
    }

    /// The next floor of a tower, over the world tiles `has` accepts in the columns wx..wx+w-1. Unlike AddFloor's
    /// it may span a hole in the floor below: `Up` then leads from what is there to stand on straight to it.
    public int AddStorey(int wx, int w, Func<int, int, bool> has)
    {
        int rx = AW + 1, f = (_floorOf == null ? 0 : _floorOf[AW - 1]) + 1;
        Resize(rx + w);
        for (int l = 0; l < w; l++) { _shift[rx + l] = rx - wx; _floorOf[rx + l] = (byte)f; }
        Atlas.Set(W, _shift, _floorOf);
        for (int l = 0; l < w; l++) for (int y = 0; y < H; y++)
            if (InBounds(wx + l, y) && has(wx + l, y)) { var u = Under(wx + l, y, f - 1); Slab[rx + l, y] = true; Up[u.x, y] = rx + l; }
        return rx;
    }

    /// The column of the floor DIRECTLY over a tile, 0 where the next one is higher up or there is none.
    public int Over(int x, int y) => Up[x, y] is var u && u > 0 && _floorOf[u] == FloorAt(x) + 1 ? u : 0;

    /// The board, then every floor: its columns, how far they lie from the world's, and which floor it is.
    public IEnumerable<(int x0, int x1, int shift, int floor)> Pages()
    {
        yield return (0, W, 0, 0);
        for (int a = W; a < AW; )
        {
            int f = _floorOf[a], b = a + 1;
            while (b < AW && _shift[b] == _shift[a] && _floorOf[b] == f) b++;
            if (f > 0) yield return (a, b, _shift[a], f);
            a = b;
        }
    }

    void Resize(int aw)
    {
        T[,] Fit<T>(T[,] a, int w)
        {
            var b = new T[w, a.GetLength(1)];
            for (int x = 0; x < Math.Min(w, a.GetLength(0)); x++) for (int y = 0; y < a.GetLength(1); y++) b[x, y] = a[x, y];
            return b;
        }
        bool grow = aw > AW;
        Tiles = Fit(Tiles, aw); Height = Fit(Height, aw); Smoke = Fit(Smoke, aw); CoverHp = Fit(CoverHp, aw); CoverSeed = Fit(CoverSeed, aw);
        Fire = Fit(Fire, aw); Barrel = Fit(Barrel, aw); Ground = Fit(Ground, aw); Ways = Fit(Ways, aw);
        EdgeV = Fit(EdgeV, aw + 1); EdgeH = Fit(EdgeH, aw);
        if (EdgeVHp != null) { EdgeVHp = Fit(EdgeVHp, aw + 1); EdgeHHp = Fit(EdgeHHp, aw); }
        if (grow)
        {
            Slab = Slab == null ? new bool[aw, H] : Fit(Slab, aw); Up = Up == null ? new int[aw, H] : Fit(Up, aw);
            Array.Resize(ref _shift, aw); Array.Resize(ref _floorOf, aw);
            for (int x = AW; x < aw; x++) for (int y = 0; y < H; y++) CoverSeed[x, y] = NoSeed;
        }
        AW = aw;
    }

    /// The tile of floor `floor` over world tile (wx, y), or the highest one under it: what is there to stand on.
    public (int x, int y) Under(int wx, int y, int floor)
    {
        int x = wx;
        for (int f = 0; f < floor && Slab != null && InBounds(x, y) && Up[x, y] is var u && u > 0 && _floorOf[u] <= floor; f++) x = u;
        return (x, y);
    }

    /// The tile on ANOTHER floor that one orthogonal step from (x, y) leads to: off the rim of a floor to what is
    /// below, or up to the rim of a floor from where the sky is open. (-1, -1) where there is none.
    public (int x, int y) Across(int x, int y, int dx, int dy)
    {
        if (Slab == null) return (-1, -1);
        int nx = x + dx, ny = y + dy;
        if (InBounds(nx, ny)) return Over(x, y) == 0 && Over(nx, ny) is var o && o > 0 ? (o, ny) : (-1, -1);
        int f = FloorAt(x);
        if (f == 0) return (-1, -1);
        var t = Under(Atlas.X(x) + dx, ny, f - 1);
        return InBounds(t.x, t.y) ? t : (-1, -1);
    }

    /// The tile beside this one, on this floor or, past its rim, below.
    public (int x, int y) Beside(int x, int y, int dx, int dy) =>
        Slab == null || InBounds(x + dx, y + dy) || FloorAt(x) == 0 ? (x + dx, y + dy) : Across(x, y, dx, dy) is { x: >= 0 } t ? t : (x + dx, y + dy);

    /// The tile halfway along a throw, on the higher of the two floors where it reaches that far.
    public (int x, int y) Midway(int x0, int y0, int x1, int y1) => FloorAt(x0) == FloorAt(x1) ? ((x0 + x1) / 2, (y0 + y1) / 2)
        : Under((Atlas.X(x0) + Atlas.X(x1)) / 2, (y0 + y1) / 2, Math.Max(FloorAt(x0), FloorAt(x1)));

    /// What stands on the boundary between a floor's rim and the step off it: the upper side's wall.
    public EdgeKind RimEdge(int x0, int y0, int x1, int y1)
    {
        int dx = Atlas.Dx(x0, x1), dy = y1 - y0;
        return FloorAt(x0) > FloorAt(x1) ? EdgeBetween(x0, y0, x0 + dx, y0 + dy) : EdgeBetween(x1, y1, x1 - dx, y1 - dy);
    }

    /// The sight rule where a floor is involved, walked in the world from the upper end. Outside a building it is
    /// LevelSight; inside one it runs along the floor of whoever stands higher, and that floor hides what is under it.
    internal bool FloorSight(int x0, int y0, int x1, int y1)
    {
        int h0 = LevelAt(x0, y0), h1 = LevelAt(x1, y1), w0 = Atlas.X(x0), w1 = Atlas.X(x1);
        if (h1 > h0 || h1 == h0 && (w1 < w0 || w1 == w0 && y1 < y0)) (x0, y0, x1, y1, h0, h1, w0, w1) = (x1, y1, x0, y0, h1, h0, w1, w0);
        bool steep = h0 - h1 >= 2;
        int wall = steep ? h0 : h0 + 2, top = FloorAt(x0), low = (steep ? h1 : h0) / Storeys.LevelsPerFloor;
        // the surface the line passes over a world tile on
        (int x, int y) On(int wx, int y)
        {
            if (wx == w0 && y == y0) return (x0, y0);
            if (steep && top > 0) { var t = Under(wx, y, top); if (InBounds(t.x, t.y) && FloorAt(t.x) == top) return t; }
            return Under(wx, y, low);
        }
        bool Stops((int x, int y) t) => InBounds(t.x, t.y)
            && (LevelAt(t.x, t.y) >= wall || Tiles[t.x, t.y] == TileType.HighCover && h0 < LevelAt(t.x, t.y) + 2 || IsVapor(t.x, t.y));
        bool edges = AnyEdges && Edges.Enabled, deep = top - FloorAt(x1) >= 2;
        bool Shut((int x, int y) a, (int x, int y) b) => edges && Edges.BlocksSight(FloorAt(a.x) == FloorAt(b.x) ? EdgeBetween(a.x, a.y, b.x, b.y) : RimEdge(a.x, a.y, b.x, b.y));
        int dx = Math.Abs(w1 - w0), dy = Math.Abs(y1 - y0), sx = w0 < w1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx - dy;
        if (dx == 0 && dy == 0) return x0 == x1;
        bool pointBlank = Math.Max(dx, dy) <= 1 && FloorAt(x0) == FloorAt(x1);
        var end = (x: x1, y: y1); var at = (x: x0, y: y0);
        for (int cx = w0, cy = y0, guard = 0; guard < 1000; guard++)
        {
            int e2 = 2 * err; bool stepX = e2 > -dy, stepY = e2 < dx;
            int nx = stepX ? cx + sx : cx, ny = stepY ? cy + sy : cy;
            var to = On(nx, ny); bool last = nx == w1 && ny == y1;
            if (last && to != end) return false;                   // it lies under a floor the line runs over
            if (deep && FloorAt(to.x) != top && Up[to.x, to.y] is var over && over > 0 && _floorOf[over] < top) return false;   // a floor between the two
            if (stepX && stepY)
            {
                if (!pointBlank)
                {
                    var a = On(nx, cy); var b = On(cx, ny);
                    if (Stops(a) && Stops(b)) return false;
                    if ((Shut(at, a) || Shut(a, to)) && (Shut(at, b) || Shut(b, to))) return false;
                }
            }
            else if (Shut(at, to)) return false;
            if (last) return true;
            if (Stops(to)) return false;
            if (stepX) { err -= dy; cx += sx; }
            if (stepY) { err += dx; cy += sy; }
            at = to;
        }
        return false;
    }
}
