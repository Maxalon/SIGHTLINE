using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ THE FLOORS OF A BUILDING ════════════════════
/// One floor is worked on at a time, `Floor`. Below it a building is whole: its lower walls stand under an
/// opaque slab. Above it everything is cut away, and only a thin outline says that there is more. Units are
/// never cut away: one that stands on another floor keeps its marker, with a word on it.
///
/// Everything per tile runs once per PAGE of the atlas (`Pages`), in the grid's own columns, under a matrix
/// that puts the page over its building; `Wx` is the world column of a tile for everything else. A tile's
/// height comes from `Grid.LevelAt`, so a page needs no height of its own.
public static partial class View3D
{
    /// The floor the player works on: what is drawn, pointed at and walked to. 0 = the ground.
    public static int Floor
    {
        get => Math.Min(_floor, TopFloor);
        set => _floor = Math.Max(0, value);
    }
    static int _floor;
    /// The highest floor the squad knows of. A building shows how high it is from the outside, so one scanned
    /// tile of it is enough; an objective upstairs is named by HQ.
    public static int TopFloor { get; private set; }

    const float FloorH = TierH * Storeys.LevelsPerFloor, SlabT = 0.09f;

    // ── Where a tile is ──
    static int _x0, _x1 = int.MaxValue; static bool _page; static int _pageFloor;
    static int Wx(int x) => _page ? x : Atlas.X(x);

    /// Run `draw` for the ground and for every shown floor over it: columns _x0.._x1 of the grid, in the grid's own columns.
    static void Pages(Grid g, Action draw)
    {
        foreach (var (x0, x1, shift, f) in g.Pages())
        {
            if (f > Floor) continue;
            (_x0, _x1, _page, _pageFloor) = (x0, x1, true, f);
            if (shift != 0) { Rlgl.PushMatrix(); Rlgl.Translatef(-shift, 0f, 0f); }
            draw();
            if (shift != 0) Rlgl.PopMatrix();
        }
        _x0 = 0; _x1 = int.MaxValue; _page = false; _pageFloor = 0;
    }

    /// The tile that is on the picture over a place in the world.
    static (int x, int y) Shown(Grid g, int wx, int y) => g.Slab == null || !g.InBounds(wx, y) ? (wx, y) : g.Under(wx, y, Floor);
    /// Under a slab that is being shown.
    static bool Covered(Grid g, int x, int y) => g.Slab != null && Floor > g.FloorAt(x) && g.InBounds(x, y) && g.Up[x, y] is var u && u > 0 && g.FloorAt(u) <= Floor;
    /// Standing on a floor that is cut away.
    public static bool CutAway(Grid g, int x) => g.FloorAt(x) > Floor;

    static void KnowFloors(Game g)
    {
        var gr = g.Grid; TopFloor = 0;
        if (gr.Slab == null) return;
        if (Atlas.Tall) { TopFloor = Atlas.Top; return; }         // nobody needs a scan to see that a tower is one
        for (int x = 0; x < gr.AW; x++) for (int y = 0; y < gr.H; y++)
        {
            int f = gr.FloorAt(x) + (gr.Up[x, y] > 0 ? 1 : 0);
            if (f > TopFloor && (gr.Slab[x, y] || gr.Up[x, y] > 0) && Vision.At(x, y) != Vision.Unseen) TopFloor = f;
        }
        foreach (var b in Beacons(g)) TopFloor = Math.Max(TopFloor, gr.FloorAt(b.X));
        foreach (var u in g.Players) if (u.Alive) TopFloor = Math.Max(TopFloor, gr.FloorAt(u.X));
    }

    // ── Which floor ──
    static (Unit who, int where) _floorFor;
    static (Unit who, int where, int picks)? _byHand;
    /// The player has just chosen a floor: it stays when a banner or a march's note that had the picture is over, as long as the same soldier is in hand and on the same floor.
    /// One who has just changed floor is followed first.
    public static void KeepFloor(Game g) => _byHand = g.Grid.Slab != null && g.Selected is { } s && !(_floorFor.who == s && _floorFor.where != FloorIn(g.Grid, s)) ? (s, FloorIn(g.Grid, s), g.Picks) : null;
    /// And it is the switch that chose it: in a tower the soldier in hand may now be behind a panel (View3D.Clear.cs).
    public static void FloorStepped(Game g) { KeepFloor(g); _stepped = Atlas.Tall; }
    static int FloorIn(Grid g, Unit u) => g.FloorAt(u.X) > 0 ? g.FloorAt(u.X) : g.Up[u.X, u.Y] > 0 ? 0 : -1;
    public static int FloorPin = -1;            // harness: a staged picture stays on this floor
    /// The picture goes where the selected soldier is, or the hostile that acts: when one is picked, and when it
    /// changes floor. Outside is the ground, but a hostile out there does not change the floor. In between the
    /// choice is the player's.
    static void FollowFloor(Game g)
    {
        KnowFloors(g);
        if (FloorPin >= 0) { Floor = FloorPin; return; }
        if (g.Grid.Slab == null) { _floor = 0; _floorFor = default; return; }
        var u = g.FloorFocus();
        if (u == null) return;
        int where = FloorIn(g.Grid, u);
        if ((u, where) == _floorFor) return;
        _floorFor = (u, where); if (_byHand == (u, where, g.Picks)) return;
        _byHand = null;
        if (where >= 0 || u.Team == Team.Player) Floor = Math.Max(0, where);
    }

    /// Harness: what a drawn frame does about floors, without the frame.
    public static void CheckFloors(Game g) { FollowFloor(g); Rise(g.Grid); GoInside(g); }
    public static void ForgetFloors() { TopFloor = _floor = 0; _focus = 0f; _opening = _framed = false; _frameTo = null; _floorFor = default; _byHand = null; }

    // ── What is above the cut ──
    /// The floors that are cut away, as a ghost round the rooms below: the line of the floor, and its outer
    /// walls (a wall to its top, a window to its sill, nothing where it is open).
    static void DrawCutAway(Grid g)
    {
        if (g.Slab == null || TopFloor <= Floor) return;
        if (Atlas.Tall) { DrawTowerAbove(g); return; }
        LinesOver(() => CutAwayLines(g), WallT);          // clear of the wall the floor rests on
    }

    static void CutAwayLines(Grid g)
    {
        var ink = LevelInk(2); Color rim = Fade(ink, 0.80f), wall = Fade(ink, 0.62f);
        for (int x = g.W; x < g.AW; x++) for (int y = 0; y < g.H; y++)
        {
            if (!g.Slab[x, y] || g.FloorAt(x) > TopFloor) continue;
            float h = TierH * g.LevelAt(x, y); int wx = Atlas.X(x);
            // how high the wall on one side of a tile stands: 0 = open
            float Top(int tx, int ty, int dx, int dy)
            {
                if (!g.InBounds(tx, ty) || g.InBounds(tx + dx, ty + dy)) return -1f;
                bool v = dx != 0; int ex = v ? Math.Max(tx, tx + dx) : tx, ey = v ? ty : Math.Max(ty, ty + dy);
                var k = EdgeAt(g, v, ex, ey);
                return k == EdgeKind.None ? 0f : k == EdgeKind.Low ? LowH : HighH;
            }
            foreach (var (dx, dy) in Side)
            {
                float t = Top(x, y, dx, dy); if (t < 0f) continue;
                float cx = wx + 0.5f + dx * 0.5f, cz = y + 0.5f + dy * 0.5f; int ax = Math.Abs(dy), az = Math.Abs(dx);
                Vector3 a = new(cx - ax * 0.5f, h, cz - az * 0.5f), b = new(cx + ax * 0.5f, h, cz + az * 0.5f), up = new(0, t, 0);
                Wire.Stroke(a, b, 2.2f, rim);
                if (t <= 0f) continue;
                Wire.Stroke(a + up, b + up, 2f, wall);
                if (Top(x - ax, y - az, dx, dy) != t) Wire.Stroke(a, a + up, 2f, wall);
                if (Top(x + ax, y + az, dx, dy) != t) Wire.Stroke(b, b + up, 2f, wall);
            }
        }
    }

    /// A body on another floor wears it in its DOWN pill: it has no plate for the arrow.
    public static string OtherFloor(Game g, Unit u) => FloorTag(g.Grid, u);
    /// The word on a unit that is not on the floor in view.
    static string FloorTag(Grid g, Unit u) => g.Slab == null ? null : CutAway(g, u.X) ? FloorName(g.FloorAt(u.X)) : Atlas.Tall && g.FloorAt(u.X) != Floor && (g.FloorAt(u.X) > 0 || Covered(g, u.X, u.Y)) ? FloorName(g.FloorAt(u.X)) : Covered(g, u.X, u.Y) ? "BELOW" : null;
    /// What a marker says: in a tower also one on the street in plain view is not on the floor in view. Drawn like the others they seemed to stand on it.
    static string FloorSaid(Grid g, Unit u) => FloorTag(g, u) ?? (Atlas.Tall && g.FloorAt(u.X) != Floor ? FloorName(g.FloorAt(u.X)) : null);

    // ── The switch ──
    /// On the frame when there is more than one floor to look at: which one it is, and a click for the next.
    public static Rectangle FloorChip => TopFloor > 0 && Atlas.Tall ? SectionRect : TopFloor > 0 ? new Rectangle(Cfg.ScreenW - 176, _chipY, 156, 26) : default;
    const float ChipTop = 82f; static float _chipY = ChipTop;
    /// It hangs over the board, so it steps down when a marker, or a thing the mission wants, or the room for its name, is under it; never from under the pointer.
    static void PlaceFloorChip(Game g, Camera3D cam)
    {
        if (TopFloor == 0 || Atlas.Tall || Raylib.CheckCollisionPointRec(Hud.Mouse(), FloorChip)) return;
        bool Free() => !AllUnits(g).Exists(u => u.Alive && Vision.Shows(u) && Raylib.CheckCollisionRecs(FloorChip, MarkerAt(g.Grid, u, cam).Bounds)) && !(SignsStay && PlaceBoxes(g).Exists(r => Raylib.CheckCollisionRecs(FloorChip, new Rectangle(r.X - 20f, r.Y, r.Width + 40f, r.Height + 50f))));
        if (Free()) return;
        for (_chipY = ChipTop; _chipY < ChipTop + 34f * 6; _chipY += 34f) if (Free()) return;
        _chipY = ChipTop;
    }

    public static void DrawFloorChip(Game g)
    {
        if (TopFloor == 0) return;
        if (Atlas.Tall) { DrawSection(g); return; }
        var r = FloorChip; bool hot = Raylib.CheckCollisionPointRec(Hud.Mouse(), r);
        Hud.Panel(r);
        Raylib.DrawRectangleRec(r, Pal.RGBA(8, 12, 17, 215));
        Raylib.DrawRectangleLinesEx(r, 1f, hot ? Pal.Accent : Pal.RGBA(90, 130, 160, 160));
        for (int f = 0; f <= TopFloor; f++)          // a small stack: the filled one is the floor in view
        {
            var b = new Rectangle(r.X + 8, r.Y + r.Height - 8 - f * 7, 16, 5);
            if (f == Floor) Raylib.DrawRectangleRec(b, Pal.Accent); else Raylib.DrawRectangleLinesEx(b, 1f, Pal.TxtDim);
        }
        Cfg.Text(Floor == 0 ? "GROUND FLOOR" : Floor == 1 ? "UPSTAIRS" : $"FLOOR {Floor}", new Vector2(r.X + 32, r.Y + 6), 13, 1f, hot ? Pal.Txt : Pal.Mix(Pal.Txt, Pal.TxtDim, 0.3f));
    }

    /// The next floor up, or back to the ground from the top.
    public static void StepFloor(int by, bool wrap)
    {
        if (TopFloor == 0) return;
        int f = Floor + by;
        Floor = wrap ? (f + TopFloor + 1) % (TopFloor + 1) : Util.Clamp(f, 0, TopFloor);
    }
}
