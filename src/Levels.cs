using System;

namespace Sightline;

// HEIGHT — a big board has ground on four levels, 0 to 3. SIGHTLINE_HEIGHT=0 restores the old board, where
// a raised tile was only a bonus and anybody could walk up any side of it. The rules (docs/DESIGN.md §6.7):
//   UP      by a ramp (one level) or a ladder (any), and nowhere else
//   DOWN    over any edge, for one extra tile of movement and no damage
//   AIM     above the target is +15 aim, +10 crit and over its LOW cover; one level or three, the same
//   SIGHT   goes both ways. Two levels apart, only the edge sees down and only the edge is seen
//   COVER   a step up beside you is LOW cover, two are HIGH, against anyone not standing on it;
//           the edge you stand at is LOW cover against anyone below
//   REACH   hands and blasts reach one level up or down
//   FALL    pushed over an edge: 1 damage a level, never the last hit point
// Everything here is live only on a board that says so (`Grid.Levels`, set by Mission.RaiseGround).
public static class Heights
{
    public static bool Enabled = true;
    public const int Max = 3;
    /// SIGHTLINE_LADDERTOP=0: the map of the way TO a place takes a ladder for one of two floors where two holes line up.
    public static bool OneFloor = true;
    public const int RampCost = 2, LadderCost = 4, DropCost = 2;     // half-tiles, on top of the step
    /// What a tile's height is worth to a planner, in old "levels": standing above is the prize, how far
    /// above is not.
    public static float Worth(Grid g, int x, int y)
    {
        int h = g.LevelAt(x, y);
        return !g.Levels || h == 0 ? h : 0.85f + 0.15f * h;
    }
}

/// The way up that stands on a tile: which side it climbs, and how.
public enum WayUp : byte { None, RampE, RampW, RampS, RampN, LadderE, LadderW, LadderS, LadderN }

public partial class Grid
{
    public bool Levels;           // this board plays by the height rules
    public WayUp[,] Ways;

    public WayUp WayAt(int x, int y) => Levels && InBounds(x, y) ? Ways[x, y] : WayUp.None;
    public bool IsRamp(int x, int y) => WayAt(x, y) is >= WayUp.RampE and <= WayUp.RampN;
    public static (int dx, int dy) WayDir(WayUp w) => w == WayUp.None ? (0, 0)
        : (((int)w - 1) % 4) switch { 0 => (1, 0), 1 => (-1, 0), 2 => (0, 1), _ => (0, -1) };
    /// Where the figure stands, in levels: half way up on a ramp. For drawing; the rules use HeightAt.
    public float Elev(int x, int y) => LevelAt(x, y) + (IsRamp(x, y) ? 0.5f : 0f);

    public void ClearLevels()
    {
        Levels = false;
        Array.Clear(Ways, 0, Ways.Length);
    }

    /// The extra price of one step between orthogonal neighbours, or -1 where there is no way up.
    public int LevelStep(int x0, int y0, int x1, int y1)
    {
        if (!Levels) return 0;
        int d = LevelAt(x1, y1) - LevelAt(x0, y0);
        if (d == 0) return 0;
        if (d > 0 && Unsure != null && (Unsure[x0, y0] || Unsure[x1, y1]) && FloorAt(x0) == FloorAt(x1)) return Heights.RampCost;
        var (lx, ly) = d > 0 ? (x0, y0) : (x1, y1);
        var w = Ways[lx, ly]; var (wx, wy) = WayDir(w);
        bool linked = w != WayUp.None && Atlas.X(lx) + wx == Atlas.X(d > 0 ? x1 : x0) && ly + wy == (d > 0 ? y1 : y0);
        if (linked && w <= WayUp.RampN && Math.Abs(d) == 1) return d > 0 ? Heights.RampCost : 0;
        if (d < -Heights.Max) return -1;            // two floors: that is a fall
        if (d < 0) return Heights.DropCost;
        // it hangs from the next floor. Where the holes of two floors lie over each other, the rim two floors up is no top of it
        if (linked && Heights.OneFloor && FloorAt(d > 0 ? x1 : x0) - FloorAt(lx) > 1) return -1;
        return linked && w >= WayUp.LadderE ? Heights.LadderCost : -1;
    }

    bool LevelDiagonal(int x, int y, int dx, int dy)
    {
        int h = Height[x, y];
        return Height[x + dx, y + dy] == h && Height[x + dx, y] == h && Height[x, y + dy] == h;
    }

    /// Can a body be pushed or pulled one tile this way, how many levels does it drop, and where does it land?
    public bool Push(int x, int y, int dx, int dy, out int fall) => Push(x, y, dx, dy, out fall, out _, out _);
    public bool Push(int x, int y, int dx, int dy, out int fall, out int nx, out int ny)
    {
        fall = 0; nx = x + dx; ny = y + dy;
        // off the rim of a floor: only where no wall stands, and not round a corner
        if (Slab != null && !InBounds(nx, ny) && dx * dy == 0 && Across(x, y, dx, dy) is { x: >= 0 } t)
        {
            (nx, ny) = t;
            if (!IsFloor(nx, ny) || Edges.BlocksMove(RimEdge(x, y, nx, ny))) return false;
            fall = LevelStep(x, y, nx, ny) == 0 ? 0 : LevelAt(x, y) - LevelAt(nx, ny);
            return true;
        }
        if (!IsFloor(x + dx, y + dy)) return false;
        if (!Levels) return true;
        int d = Height[x + dx, y + dy] - Height[x, y];
        if (d > 0) return dx * dy == 0 && LevelStep(x, y, x + dx, y + dy) == Heights.RampCost;
        fall = dx * dy == 0 && LevelStep(x, y, x + dx, y + dy) == 0 ? 0 : -d;
        return true;
    }

    /// The one sight rule on a board with levels. It is walked from the upper end, so it is the same both ways.
    internal bool LevelSight(int x0, int y0, int x1, int y1)
    {
        // a line that starts, ends or runs as high as a floor asks the floors too
        if (Slab != null && (x0 >= W || x1 >= W || Math.Min(HeightAt(x0, y0), HeightAt(x1, y1)) >= Storeys.LevelsPerFloor)) return FloorSight(x0, y0, x1, y1);
        int h0 = HeightAt(x0, y0), h1 = HeightAt(x1, y1);
        if (h1 > h0 || h1 == h0 && (x1 < x0 || x1 == x0 && y1 < y0)) (x0, y0, x1, y1, h0, h1) = (x1, y1, x0, y0, h1, h0);
        if (Slab != null && h0 - h1 >= 2 && Up[x1, y1] > 0) return false;                  // under a floor
        int wall = h0 - h1 >= 2 ? h0 : h0 + 2;               // ground this high hides what is behind it
        bool Stops(int x, int y) => InBounds(x, y)
            && (Height[x, y] >= wall || Tiles[x, y] == TileType.HighCover && h0 < Height[x, y] + 2 || IsVapor(x, y));
        int dx = Math.Abs(x1 - x0), dy = Math.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx - dy;
        bool pointBlank = Math.Max(dx, dy) <= 1, edges = AnyEdges && Edges.Enabled;
        for (int cx = x0, cy = y0, guard = 0; guard < 1000; guard++)
        {
            if (cx == x1 && cy == y1) return true;
            int e2 = 2 * err; bool stepX = e2 > -dy, stepY = e2 < dx;
            if (stepX && stepY)
            {
                if (!pointBlank)
                {
                    if (Stops(cx + sx, cy) && Stops(cx, cy + sy)) return false;
                    if (edges && (EdgeStopsSight(cx, cy, cx + sx, cy) || EdgeStopsSight(cx + sx, cy, cx + sx, cy + sy))
                              && (EdgeStopsSight(cx, cy, cx, cy + sy) || EdgeStopsSight(cx, cy + sy, cx + sx, cy + sy))) return false;
                }
            }
            else if (edges && EdgeStopsSight(cx, cy, stepX ? cx + sx : cx, stepY ? cy + sy : cy)) return false;
            if (stepX) { err -= dy; cx += sx; }
            if (stepY) { err += dx; cy += sy; }
            if ((cx != x1 || cy != y1) && Stops(cx, cy)) return false;
        }
        return false;
    }

    /// Why (x0,y0) has no line to (x1,y1), for the card; null when it has one. It asks the sight rule itself, with
    /// one kind of obstacle taken away at a time, so it cannot blame what is not in the way. Cold: a card's worth.
    public string WhyNoSight(int x0, int y0, int x1, int y1)
    {
        if (CanSee(x0, y0, x1, y1)) return null;
        var (edges, smoke, vent, tiles) = (AnyEdges, Smoke, AnyVent, Tiles);
        bool Clear(bool walls, bool cloud, bool steam, bool blocks)
        {
            try { if (walls) AnyEdges = false; if (cloud) Smoke = new int[AW, H]; if (steam) AnyVent = false;
                if (blocks) { Tiles = (TileType[,])tiles.Clone(); for (int x = 0; x < AW; x++) for (int y = 0; y < H; y++) if (Tiles[x, y] == TileType.HighCover) Tiles[x, y] = TileType.Floor; }
                return CanSee(x0, y0, x1, y1); }
            finally { (AnyEdges, Smoke, AnyVent, Tiles) = (edges, smoke, vent, tiles); }
        }
        bool Without(bool walls, bool vapor, bool blocks = false) => Clear(walls, vapor, vapor, blocks);
        // a thrown cloud passes, a vent's steam stays: the word is the one that is there
        string Vapor(bool walls, bool blocks = false) => !vent || Clear(walls, true, false, blocks) ? "smoke" : Clear(walls, false, true, blocks) ? "steam" : "smoke and steam";
        if (Without(true, false)) return "a wall is in the way";
        if (Without(false, true)) return Vapor(false) is var v && v.Contains(" and ") ? v + " are in the way" : v + " is in the way";
        if (Without(false, false, true)) return "high cover is in the way";
        if (Without(true, true)) return $"a wall and {Vapor(true)} are in the way";
        if (Without(true, false, true)) return "a wall and high cover are in the way";
        if (Without(false, true, true)) return $"{Vapor(false, true)} and high cover are in the way";
        if (Without(true, true, true)) return $"a wall, high cover and {Vapor(true, true)} are in the way";
        // two levels apart only the edge sees and is seen: is the upper one standing at it?
        int d = LevelAt(x0, y0) - LevelAt(x1, y1);
        string ground = Slab != null && FloorAt(x0) != FloorAt(x1) ? "the floor is in the way" : "higher ground is in the way";
        if (Math.Abs(d) < 2) return ground;
        var (ux, uy, lx, ly) = d > 0 ? (x0, y0, x1, y1) : (x1, y1, x0, y0);
        int dx = Atlas.Dx(ux, lx), dy = ly - uy, ax = Math.Abs(dx), ay = Math.Abs(dy);
        int nx = ux + (2 * ax > ay ? Math.Sign(dx) : 0), ny = uy + (2 * ay > ax ? Math.Sign(dy) : 0);      // the line's first step
        if (!InBounds(nx, ny) || LevelAt(nx, ny) < LevelAt(ux, uy) || Slab != null && FloorAt(ux) > 0 && !Slab[nx, ny]) return ground;
        if (Slab != null && Up[lx, ly] > 0 && FloorAt(ux) != FloorAt(lx)) return ground;       // it has a ceiling: no edge helps
        return d > 0 ? "too far from the edge to look down" : "it stands too far back from the edge";
    }

    /// The best cover this side of a tile can give anybody: what the shields on the board show.
    public int SideCover(int x, int y, int nx, int ny, int level) =>
        Levels ? LevelCover(x, y, nx, ny, Math.Min(LevelAt(x, y), LevelAt(nx, ny)), level)
               : Math.Max(level, Tiles[nx, ny] == TileType.HighCover ? 2 : Tiles[nx, ny] == TileType.LowCover ? 1 : 0);

    /// What the ground itself, and cover standing on another level, does for somebody on (tx,ty) shot at
    /// from level `from`. `level` is the edge wall's own cover.
    int LevelCover(int tx, int ty, int nx, int ny, int from, int level)
    {
        int h = LevelAt(tx, ty), d = LevelAt(nx, ny) - h;
        int block = Tiles[nx, ny] == TileType.HighCover ? 2 : Tiles[nx, ny] == TileType.LowCover ? 1 : 0;
        level = Math.Max(level, d >= 0 ? block : block + d);
        if (d > 0 && from < h + d) level = Math.Max(level, Math.Min(2, d));
        if (d < 0 && from < h) level = Math.Max(level, 1);
        return level;
    }
}
