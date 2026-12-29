using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ A TALL BUILDING ════════════════════
/// The board shows one floor of a tower at a time, cut open (View3D.Floors.cs). What that cannot show is on the
/// SECTION at the right: the whole building from the side, one row a floor, with everybody the squad knows of on
/// the floor they stand on, what the mission wants, and the ways up. A click on a row looks at that floor. Left and
/// right on it are left and right on the screen, however the camera is turned. (docs/TOWER.md, the picture)
public static partial class View3D
{
    // ── how high a floor is drawn ──
    /// The floor in view and its two neighbours are as high as the rules say; the storeys beyond them are drawn
    /// this much higher, a little more in a house of few. It makes a 16x11 block a tower and leaves the fight as it was.
    static float Stretch => 2f + 0.3f * Math.Max(0, Mission.TowerHigh - 1 - Atlas.Top);
    /// The floor in view, on its way from the last one.
    static float _focus;
    /// The height of a level in the picture, the ground at 0. The one place where it is decided; `level` may lie
    /// between two (a ramp, a piece on its way up).
    static float Alt(float level)
    {
        if (!Atlas.Tall) return TierH * level;
        float f = level / Storeys.LevelsPerFloor;
        return FloorH * (f + (Stretch - 1f) * (MathF.Min(f, MathF.Max(0f, _focus - 1f)) + MathF.Max(0f, f - _focus - 1f)));
    }
    public static float AltPublic(float level) => Alt(level);       // harness read
    /// How far the camera has risen with the floor in view: a place in the building keeps its place on the screen.
    static float RiseY => Atlas.Tall ? Alt(_focus * Storeys.LevelsPerFloor) : 0f;
    static void Rise(Grid g)
    {
        float to = Atlas.Tall ? Floor : 0f;
        _focus = FloorPin >= 0 || MathF.Abs(to - _focus) < 0.01f ? to : _focus + (to - _focus) * MathF.Min(1f, Inp.GetFrameTime() * 9f);
    }

    /// What a floor is called. Only a tower counts them.
    public static string FloorName(int f) => f == 0 ? "GROUND" : !Atlas.Tall ? "UPSTAIRS" : f == Atlas.Top ? "ROOF" : $"FLOOR {f}";

    // ── the frame ──
    /// How the camera stands to a tower: from the street the whole building and the squad before it; inside, the
    /// whole floor. Either way between the roster and the section, so neither lies over a tile that matters, and
    /// the same for every floor.
    static void FrameTower(Grid g, List<Unit> squad)
    {
        float x0 = float.MaxValue, x1 = 0, z0 = float.MaxValue, z1 = 0;
        foreach (var (a, b, shift, f) in g.Pages())
            if (f > 0) for (int x = a; x < b; x++) for (int y = 0; y < g.H; y++)
                if (g.Slab[x, y]) { x0 = MathF.Min(x0, x - shift); x1 = MathF.Max(x1, x - shift + 1); z0 = MathF.Min(z0, y); z1 = MathF.Max(z1, y + 1); }
        bool street = squad != null && squad.Exists(u => Outside(g, u));
        float was = _focus; if (street) _focus = 0f;
        var box = new List<Vector3>(); float lo = RiseY, hi = street ? Alt(2 * Atlas.Top) + LowH : lo + HighH;
        foreach (float y in new[] { lo, hi }) { box.Add(new(x0, y, z0)); box.Add(new(x1, y, z0)); box.Add(new(x0, y, z1)); box.Add(new(x1, y, z1)); }
        if (street) foreach (var u in squad) if (u.Alive && g.FloorAt(u.X) == 0) { box.Add(new(u.WX, 0f, u.Y + 1)); box.Add(new(u.WX + 1, 0f, u.Y + 1)); box.Add(new(u.WX, HighH, u.Y)); box.Add(new(u.WX + 1, HighH, u.Y)); }
        var view = BoardView;
        (Vector2 lo, Vector2 hi) On(Camera3D cam)
        {
            Vector2 p = new(float.MaxValue), q = new(float.MinValue);
            foreach (var w in box) { var s = ToScreen(w, cam); p = Vector2.Min(p, s); q = Vector2.Max(q, s); }
            return (p, q);
        }
        Zoom = 1f; Pan = Vector2.Zero; float aspect = (float)Cfg.ScreenW / Cfg.ScreenH;
        var (p0, q0) = On(MakeCamera(g, aspect));
        Zoom = _openZoom = Util.Clamp(MathF.Min(view.Width / (q0.X - p0.X), view.Height / (q0.Y - p0.Y)), ZoomMin, 2.4f);
        var cam = MakeCamera(g, aspect); var (p1, q1) = On(cam);
        Pan = PanFor(new Vector2(view.X + view.Width * 0.5f, view.Y + view.Height * 0.5f) - (p1 + q1) * 0.5f, PixelsPerUnit(cam));
        _focus = was; ClampPan(g);
        _opening = street; _left = (Zoom, Pan, PitchDeg, YawDeg);
    }
    static bool Outside(Grid g, Unit u) => u.Alive && g.FloorAt(u.X) == 0 && g.Up[u.X, u.Y] == 0;

    // the opening shot is still up, and the camera it left: once anybody else has moved that, this is over
    static bool _opening; static (float, Vector2, float, float) _left;
    /// When the last of the squad is in the building, the camera glides once from the street to the floor.
    static void GoInside(Game g)
    {
        if (!_opening || !Atlas.Tall || g.Grid.Slab == null || FloorPin >= 0 || CameraPinned) return;
        if (_left != (Zoom, Pan, PitchDeg, YawDeg)) { _opening = false; return; }
        if (g.Players.Exists(u => Outside(g.Grid, u))) return;
        var (zoom, pan) = (Zoom, Pan); FrameTower(g.Grid, g.Players);
        float k = 1f - MathF.Exp(-Inp.GetFrameTime() * 4f);
        if (MathF.Abs(Zoom - zoom) < 0.01f && Vector2.Distance(Pan, pan) < 0.03f) return;           // there: FrameTower has set the last bit
        Zoom = _openZoom = zoom + (Zoom - zoom) * k; Pan = pan + (Pan - pan) * k;
        _opening = true; _left = (Zoom, Pan, PitchDeg, YawDeg);
    }

    // ── what is above the cut ──
    /// The floors over the one in view: the next one as a frame with its walls and holes, the rest as plain storeys,
    /// so that a tower is a tower from the street and does not stand in the way of the room below.
    static void DrawTowerAbove(Grid g)
    {
        if (TopFloor <= Floor) return;
        bool mass = Floor == 0;
        Rlgl.DrawRenderBatchActive(); Rlgl.DisableDepthMask();
        foreach (var (x0, x1, shift, f) in g.Pages())
        {
            if (f <= Floor) continue;
            bool top = f == TopFloor;
            float line = mass ? (top ? 0.95f : 0.50f) : f == Floor + 1 ? 0.34f : top ? 0.30f : 0.11f;
            Shell(g, x0, x1, shift, f, line, mass ? 0.95f : f == Floor + 1 ? 0.34f : 0.30f, mass ? 0.065f : 0f, false);
        }
        Rlgl.DrawRenderBatchActive(); Rlgl.EnableDepthMask();
    }

    /// The floors under the one in view, as the faces of the building the camera sees: lit at the top and fading
    /// toward the street, with the corners running all the way down. That is what says how high up the squad is.
    static void DrawTowerBelow(Grid g)
    {
        if (!Atlas.Tall || Floor == 0) return;
        Rlgl.DrawRenderBatchActive(); Rlgl.DisableDepthMask();
        foreach (var (x0, x1, shift, f) in g.Pages())
        {
            float lit = MathF.Pow(0.72f, Floor - 1 - f);
            if (f == 0)                                     // the ground has no slab: its walls stand under the first floor's
            { foreach (var (a0, a1, s, k) in g.Pages()) if (k == 1) Shell(g, a0, a1, s, 0, 0f, 0.80f * lit, 0.085f * lit, true); }
            else if (f < Floor) Shell(g, x0, x1, shift, f, 0.45f * lit, 0.80f * lit, 0.085f * lit, true);
        }
        Rlgl.DrawRenderBatchActive(); Rlgl.EnableDepthMask();
    }

    /// One storey from the outside: the line of its floor, its corners, and a skin between them.
    static void Shell(Grid g, int x0, int x1, int shift, int f, float line, float corner, float skin, bool facing)
    {
        var ink = LevelInk(2); bool top = f == TopFloor; float h = Alt(2 * f), next = top ? LowH : Alt(2 * f + 2) - h; var eye = ToCam;
        bool In(int x, int y) => x >= x0 && x < x1 && y >= 0 && y < g.H && g.Slab[x, y];
        bool Body(int x, int y) => In(x, y) && y < Mission.TowerY + Mission.TowerD;      // a balcony hangs on it: a line and no wall
        for (int x = x0; x < x1; x++) for (int y = 0; y < g.H; y++)
        {
            if (!In(x, y)) continue;
            int wx = x - shift; bool body = Body(x, y);
            foreach (var (dx, dy) in Side)
            {
                if ((body ? Body(x + dx, y + dy) : In(x + dx, y + dy)) || facing && dx * eye.X + dy * eye.Z <= 0.001f) continue;
                // the rim of a hole tells what is above the room in view; further up it is noise
                bool hole = !In(x + dx, y + dy) && !Outer(g, x + dx, y + dy, x0, x1); if (hole && (facing || f > Floor + 1)) continue;
                float cx = wx + 0.5f + dx * 0.5f, cz = y + 0.5f + dy * 0.5f; int ax = Math.Abs(dy), az = Math.Abs(dx);
                Vector3 a = new(cx - ax * 0.5f, h, cz - az * 0.5f), b = new(cx + ax * 0.5f, h, cz + az * 0.5f), up = new(0, next, 0);
                if (line > 0f) Wire.Stroke(a, b, top || f == Floor + 1 ? 2.2f : 1.6f, Fade(ink, line));
                if (hole || !body) continue;
                if (skin > 0f) { var c = Fade(ink, dy != 0 ? skin : skin * 0.64f); Quad(a, b, b + up, a + up, c); if (!facing) Quad(b, a, a + up, b + up, c); }
                if (top) Wire.Stroke(a + up, b + up, 1.6f, Fade(ink, line * 0.7f));
                // the corners of the building
                if (!Body(x - ax, y - az)) Wire.Stroke(a, a + up, 2.4f, Fade(ink, corner));
                if (!Body(x + ax, y + az)) Wire.Stroke(b, b + up, 2.4f, Fade(ink, corner));
            }
        }
    }
    /// Off the edge of the building, not in a hole of it.
    static bool Outer(Grid g, int x, int y, int x0, int x1)
    {
        bool Clear(int dx, int dy) { for (int i = x, j = y; i >= x0 && i < x1 && j >= 0 && j < g.H; i += dx, j += dy) if (g.Slab[i, j]) return false; return true; }
        return Clear(1, 0) || Clear(-1, 0) || Clear(0, 1) || Clear(0, -1);
    }

    static readonly List<Rectangle> _signs = new();         // those that had to step aside, for the words of this frame
    /// The middle of a sign this large beside somebody's foot: right, left or under it, where nobody else is.
    static Vector2 Beside(Game g, Camera3D cam, Unit on, float wide, float h)
    {
        var b = MarkerAt(g.Grid, on, cam); var foot = FootOf(b); float dx = foot.Width * 0.5f + wide * 0.5f + 3f;
        var spots = new[] { new Vector2(b.Ground.X + dx, b.Ground.Y), new Vector2(b.Ground.X - dx, b.Ground.Y), new Vector2(b.Ground.X, foot.Y + foot.Height + h * 0.5f + 2f) };
        foreach (var c in spots)
        {
            var r = new Rectangle(c.X - wide * 0.5f, c.Y - h * 0.5f, wide, h);
            if (!AllUnits(g).Any(u => u != on && u.Alive && Vision.Shows(u) && MarkerAt(g.Grid, u, cam) is var o && (Raylib.CheckCollisionRecs(r, FootOf(o)) || !u.Downed && Raylib.CheckCollisionRecs(r, Face(o))))) return c;
        }
        return spots[0];
    }

    /// The edge hostiles were just said to come over: chevrons that point in, beside the board, where no ground says anything about itself.
    static void DrawWhence(Game g)
    {
        float t = (float)Renderer.NowPublic * 1.4f;
        foreach (var (x, y, dx, dy) in g.WhenceRim) for (int k = 0; k < 2; k++)
        {
            float cx = x + 0.5f - dx * (1.05f - k * 0.36f), cz = y + 0.5f - dy * (1.05f - k * 0.36f), a = 0.45f + 0.5f * MathF.Max(0f, MathF.Sin(t * MathF.PI - k * 1.1f));
            Vector3 tip = new(cx + dx * 0.2f, 0.06f, cz + dy * 0.2f), l = new(cx - dx * 0.1f + dy * 0.36f, 0.06f, cz - dy * 0.1f + dx * 0.36f), r = new(cx - dx * 0.1f - dy * 0.36f, 0.06f, cz - dy * 0.1f - dx * 0.36f);
            Wire.Stroke(l, tip, 3f, Fade(Pal.Foe, a)); Wire.Stroke(tip, r, 3f, Fade(Pal.Foe, a));
        }
    }

    /// The ways on and off the floor in view, on their tiles, or beside whoever stands there: an arrow and the floor it leads to.
    static void DrawWays(Game g, Camera3D cam)
    {
        if (!Atlas.Tall || g.MainSite is not { Tower: true } house || Floor > TopFloor) return;
        var s = house.Floors.ElementAt(Floor); float ppu = PixelsPerUnit(cam);
        void Mark(int x, int y, int to)
        {
            var on = AllUnits(g).Find(u => u.Alive && u.X == x && u.Y == y && Vision.Shows(u));
            var c = ToScreen(TileWorld(x, y, GroundY(g.Grid, x, y) + 0.05f), cam); bool up = to > Floor;
            string n = to == 0 ? "G" : to == Atlas.Top ? "RF" : $"{to}"; float w = Cfg.Measure(n, 13, 1f).X, wide = w + 21f, h = 17f;
            if (on != null) c = Beside(g, cam, on, wide, h);
            var ink = Pal.Mix(Pal.Friend, Pal.Txt, 0.65f); var r = new Rectangle(MathF.Round(c.X - wide / 2), MathF.Round(c.Y - h / 2), wide, h);
            Raylib.DrawRectangleRec(r, Pal.RGBA(7, 11, 16, 225)); Raylib.DrawRectangleLinesEx(r, 1f, Fade(ink, 0.75f));
            float ax = r.X + 9f, ay = r.Y + h / 2, d = up ? 1f : -1f;
            if (up) Raylib.DrawTriangle(new(ax, ay - 4.5f), new(ax - 5f, ay + 3.5f), new(ax + 5f, ay + 3.5f), ink);
            else Raylib.DrawTriangle(new(ax, ay + 4.5f), new(ax + 5f, ay - 3.5f), new(ax - 5f, ay - 3.5f), ink);
            Cfg.Text(n, new Vector2(r.X + 16f, r.Y + 2f), 13, 1f, ink);
            if (on != null) _signs.Add(r);
            if (WireAt(g, x, y, up)) WireSign(new Vector2(c.X, r.Y + h + 2f));
        }
        if (s.Upper != null) { Mark(s.Low.x, s.Low.y, Floor + 1); foreach (var l in s.Ladders) Mark(l.x, l.y, Floor + 1); }
        if (Floor > 0) foreach (var d in s.Doors) Mark(d.x, d.y, Floor - 1);
    }

    // ── the section ──
    const float SecW = 186f, SecRow = 40f, SecHead = 25f;
    static Rectangle SectionRect => new(Cfg.ScreenW - SecW - 14f, 70f, SecW, SecHead + SecRow * (TopFloor + 1) + 7f);
    static Rectangle SectionRow(int f) { var r = SectionRect; return new(r.X + 1, r.Y + SecHead + SecRow * (TopFloor - f), r.Width - 2, SecRow); }
    public static Rectangle SectionRowPublic(int f) => SectionRow(f);
    /// The floor whose row is under a point of the screen, -1 for none.
    public static int SectionAt(Vector2 m)
    {
        if (!Atlas.Tall || TopFloor == 0) return -1;
        for (int f = 0; f <= TopFloor; f++) if (Raylib.CheckCollisionPointRec(m, SectionRow(f))) return f;
        return -1;
    }
    public static void LookAt(int f) => Floor = Util.Clamp(f, 0, TopFloor);

    static void DrawSection(Game g)
    {
        var r = SectionRect; int hot = SectionAt(Hud.Mouse()); var gr = g.Grid;
        if (g.MainSite is not { Tower: true } house) return;
        Hud.Panel(r);
        Raylib.DrawRectangleRec(r, Pal.RGBA(7, 11, 16, 232));
        Raylib.DrawRectangleLinesEx(r, 1f, Pal.RGBA(90, 130, 160, 150));
        var floors = house.Floors.ToList();
        int named = hot >= 0 ? hot : Floor;
        string head = FloorName(named), what = floors[Math.Min(named, floors.Count - 1)].Name;
        Cfg.Text(head, new Vector2(r.X + 8, r.Y + 6), 13, 1f, named == Floor ? Pal.Accent : Pal.Txt);
        if (what != head) { float w = Cfg.Measure(what, 12, 1f).X; Cfg.Text(what, new Vector2(MathF.Max(r.X + 14 + Cfg.Measure(head, 13, 1f).X, r.X + r.Width - 8 - w), r.Y + 7), 12, 1f, Pal.TxtDim); }

        // a place in the world, along the screen: the building's own width fills the row
        float yaw = YawDeg * MathF.PI / 180f; var right = new Vector2(MathF.Cos(yaw), -MathF.Sin(yaw)); var back = new Vector2(-MathF.Sin(yaw), -MathF.Cos(yaw));
        var mid = new Vector2(house.X + house.W * 0.5f, house.Y + Mission.TowerD * 0.5f);
        // the finale's roof reaches past the house, and the row is as wide as the widest floor
        float Half(Mission.Site s) => MathF.Abs(right.X) * s.W * 0.5f + MathF.Abs(right.Y) * (Mission.TowerD * 0.5f + s.Out);
        float half = Half(floors[^1]), deep = MathF.Abs(back.X) * floors[^1].W * 0.5f + MathF.Abs(back.Y) * (Mission.TowerD * 0.5f + floors[^1].Out);
        float x0 = r.X + 34f, x1 = r.X + r.Width - 10f, xm = (x0 + x1) * 0.5f, px = (x1 - x0) * 0.5f / half;
        float U(float wx, float wy) => xm + Vector2.Dot(new Vector2(wx, wy) - mid, right) * px;
        float Deep(float wx, float wy) => Util.Clamp(Vector2.Dot(new Vector2(wx, wy) - mid, back) / deep, -1f, 1f);
        float Base(int f) { var q = SectionRow(f); return q.Y + q.Height - 4f; }

        for (int f = 0; f <= TopFloor; f++)
        {
            var q = SectionRow(f); bool on = f == Floor;
            if (on) Raylib.DrawRectangleRec(new Rectangle(q.X + 2, q.Y, q.Width - 4, q.Height), Fade(Pal.Accent, 0.13f));
            else if (f == hot) Raylib.DrawRectangleRec(new Rectangle(q.X + 2, q.Y, q.Width - 4, q.Height), Fade(Pal.Txt, 0.08f));
            if (on) Raylib.DrawRectangleRec(new Rectangle(q.X + 2, q.Y, 3, q.Height), Pal.Accent);
            Cfg.Text(f == 0 ? "G" : f == Atlas.Top ? "RF" : $"{f}", new Vector2(q.X + 11, q.Y + 11), 14, 1f, on ? Pal.Accent : Pal.Mix(Pal.Txt, Pal.TxtDim, 0.4f));
            // the slab, open where the middle of the floor is, and the two outer walls
            var ink = Fade(on ? Pal.Friend : Pal.TxtDim, on ? 0.95f : 0.75f); float yb = Base(f), own = Half(floors[f]), lo = xm - own * px, hi = xm + own * px;
            if (f == 0) Raylib.DrawRectangleRec(new Rectangle(q.X + 30, yb, q.X + q.Width - 4 - (q.X + 30), 2), ink);
            else
            {
                const int Cuts = 32; var s = floors[f];
                for (int i = 0; i < Cuts; i++)
                {
                    float t = (i + 0.5f) / Cuts * 2f - 1f; var at = mid + right * (t * own);
                    int cx = (int)MathF.Floor(at.X) - house.X + s.X + s.Out, cy = (int)MathF.Floor(at.Y);
                    if (cy >= house.Y && cy < house.Y + Mission.TowerD && !s.Contains(cx, cy)) continue;
                    Raylib.DrawRectangleRec(new Rectangle(lo + (hi - lo) * i / Cuts, yb, (hi - lo) / Cuts + 0.6f, 2), ink);
                }
            }
            if (f < TopFloor) foreach (float x in new[] { lo, hi }) Raylib.DrawRectangleRec(new Rectangle(x - 1, yb - SecRow + 2, 1.5f, SecRow - 2), Fade(ink, 0.55f));
        }
        // the ways from floor to floor: steps for the stair, rungs for a ladder
        for (int f = 0; f < TopFloor; f++)
        {
            var s = floors[f]; float ya = Base(f), yb = Base(f + 1); var c = Fade(Pal.Txt, f == Floor || f + 1 == Floor ? 0.80f : 0.38f);
            int off = house.X - s.X;
            Vector2 a = new(U(s.Low.x + off + 0.5f - s.Dir.x * 0.5f, s.Low.y + 0.5f), ya), b = new(U(s.High.x + off + 0.5f + s.Dir.x * 0.5f, s.High.y + 0.5f), yb + 2);
            const int Steps = 5; var p = a;
            for (int i = 1; i <= Steps; i++) { var n = Vector2.Lerp(a, b, i / (float)Steps); Raylib.DrawLineEx(p, new Vector2(p.X, n.Y), 1.5f, c); Raylib.DrawLineEx(new Vector2(p.X, n.Y), n, 1.5f, c); p = n; }
            foreach (var l in s.Ladders)
            {
                float x = U(l.x + off + 0.5f + l.dx * 0.4f, l.y + 0.5f + l.dy * 0.4f);
                for (int k = -1; k <= 1; k += 2) Raylib.DrawLineEx(new Vector2(x + k * 2.5f, ya), new Vector2(x + k * 2.5f, yb - 1), 1f, c);
                for (float y = yb + 3; y < ya; y += 5f) Raylib.DrawLineEx(new Vector2(x - 2.5f, y), new Vector2(x + 2.5f, y), 1f, c);
            }
        }
        DrawSectionWires(g, floors, U, Base);
        // a floor the squad hears somebody on (src/Game.LastLook.cs): the whole floor, never where on it
        foreach (int f in g.HeardOn)
        {
            var q = SectionRow(f); float t = 0.55f + 0.45f * MathF.Sin((float)Renderer.NowPublic * 3f);
            Raylib.DrawRectangleRec(new Rectangle(q.X + 30, q.Y + 1, q.Width - 34, q.Height - 5), Fade(Pal.Suspect, 0.10f + 0.10f * t));
            float hw = Cfg.Measure("HEARD", 12, 1f).X; Raylib.DrawRectangleRec(new Rectangle(xm - hw * 0.5f - 4, q.Y + 2, hw + 8, 14), Fade(Pal.Bg, 0.92f));
            Cfg.Text("HEARD", new Vector2(xm - Cfg.Measure("HEARD", 12, 1f).X * 0.5f, q.Y + 3), 12, 1f, Fade(Pal.Suspect, 0.6f + 0.4f * t));
        }
        // and one they were just said to come onto: again the floor, not the stair
        foreach (int f in g.WhenceFloors)
        {
            var q = SectionRow(f); float t = 0.55f + 0.45f * MathF.Sin((float)Renderer.NowPublic * 4f), w = Cfg.Measure("INBOUND", 12, 1f).X;
            Raylib.DrawRectangleRec(new Rectangle(q.X + 30, q.Y + 1, q.Width - 34, q.Height - 5), Fade(Pal.Foe, 0.10f + 0.10f * t));
            Raylib.DrawRectangleRec(new Rectangle(xm - w * 0.5f - 4, q.Y + 2, w + 8, 14), Fade(Pal.Bg, 0.94f)); Cfg.Text("INBOUND", new Vector2(xm - w * 0.5f, q.Y + 3), 12, 1f, Pal.Foe);
        }
        // shells on the way: under whom, on the floor where they come down
        foreach (var s in g.Strikes)
        {
            var q = SectionRow(gr.FloorAt(s.X)); float t = 0.55f + 0.45f * MathF.Sin((float)Renderer.NowPublic * 5f), w = Cfg.Measure("STRIKE", 12, 1f).X + 8, x = U(Atlas.X(s.X) + 0.5f, s.Y + 0.5f), reach = MathF.Max(9f, (Game.SiegeRadius + 0.5f) * px);
            Raylib.DrawRectangleRec(new Rectangle(x - reach, q.Y + 1, reach * 2, q.Height - 5), Fade(Pal.Foe, 0.22f + 0.20f * t));
            var tag = new Rectangle(Util.Clamp(x - w * 0.5f, q.X + 30, q.X + q.Width - 4 - w), q.Y + q.Height - 18, w, 14); Raylib.DrawRectangleRec(tag, Fade(Pal.Bg, 0.94f)); Cfg.Text("STRIKE", new Vector2(tag.X + 4, tag.Y + 1), 12, 1f, Pal.Foe);
        }
        // what the mission wants, then who is where; the back of the building is higher in the row
        Vector2 Pip(float wx, float wy, int f) { var q = SectionRow(f); return new(Util.Clamp(U(wx, wy), x0 - 6f, x1 + 6f), q.Y + q.Height * 0.5f - 1f - Deep(wx, wy) * 7f); }
        foreach (var b in Beacons(g))
        {
            var c = Pip(b.At.X, b.At.Y, gr.FloorAt(b.X)); float t = 0.6f + 0.4f * MathF.Sin((float)Renderer.NowPublic * 3f);
            for (int i = 0; i < 4; i++) { Vector2 A(int k) => c + new Vector2(MathF.Cos(k * MathF.PI / 2), MathF.Sin(k * MathF.PI / 2)) * (b.Minor ? 4f : 7.5f); Raylib.DrawLineEx(A(i), A(i + 1), b.Minor ? 1.5f : 2f, Fade(b.Ink, b.Minor ? 0.8f : t)); }
        }
        // memory: where a hostile was last seen, hollow, and where a pod thinks the squad is
        foreach (var (u, m) in _seen)
        {
            if (u.Alive && Vision.Shows(u)) continue;
            Raylib.DrawPolyLinesEx(Pip(Atlas.X(m.X) + 0.5f, m.Y + 0.5f, gr.FloorAt(m.X)), 4, 5f, 0f, 1.5f, Pal.Mix(m.Alert == AlertLevel.Alert ? Pal.Foe : DormantInk, Pal.TxtDim, 0.35f));
        }
        foreach (var m in Suspicions(g)) { var c = Pip(Atlas.X(m.X) + 0.5f, m.Y + 0.5f, gr.FloorAt(m.X)); Cfg.Text("?", new Vector2(c.X - 3f, c.Y - 8f), 14, 1f, Pal.Suspect); }
        foreach (var u in AllUnits(g).Where(u => u.Alive && Vision.Shows(u)).OrderBy(u => u == g.Selected ? 1 : 0))
        {
            var c = Pip(u.WX + 0.5f, u.Y + 0.5f, gr.FloorAt(u.X)); bool foe = u.Team != Team.Player;
            var ink = foe ? MarkInk(MarkOf(u, null)) : u.IsVip ? Pal.VipGold : Pal.Friend;
            if (foe) { Raylib.DrawPoly(c, 4, 6f, 0f, Pal.Bg); Raylib.DrawPoly(c, 4, 4.8f, 0f, ink); }
            else { Raylib.DrawCircleV(c, 4.8f, Pal.Bg); Raylib.DrawCircleV(c, 3.6f, u.Downed ? Pal.TxtDim : ink); if (u == g.Selected) Raylib.DrawRing(c, 5.4f, 7f, 0, 360, 24, Pal.Accent); }
        }
    }
}
