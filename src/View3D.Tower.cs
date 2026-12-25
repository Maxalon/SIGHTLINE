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
    /// How far the camera has risen with the floor in view: a place in the building keeps its place on the screen.
    static float _rise;
    static void Rise(Grid g)
    {
        float to = Atlas.Tall ? FloorH * Floor : 0f;
        _rise = FloorPin >= 0 || MathF.Abs(to - _rise) < 0.01f ? to : _rise + (to - _rise) * MathF.Min(1f, Raylib.GetFrameTime() * 9f);
    }

    /// What a floor is called. Only a tower counts them.
    public static string FloorName(int f) => f == 0 ? "GROUND" : !Atlas.Tall ? "UPSTAIRS" : f == Atlas.Top ? "ROOF" : $"FLOOR {f}";

    // ── what is above the cut ──
    /// The floors over the one in view: the next one as a frame with its walls and holes, the rest as plain storeys,
    /// so that a tower is a tower from the street and does not stand in the way of the room below.
    static void DrawTowerAbove(Grid g)
    {
        if (TopFloor <= Floor) return;
        Rlgl.DrawRenderBatchActive(); Rlgl.DisableDepthMask();
        var ink = LevelInk(2); bool mass = Floor == 0;
        foreach (var (x0, x1, shift, f) in g.Pages())
        {
            if (f <= Floor) continue;
            bool top = f == TopFloor; float h = FloorH * f, next = top ? LowH : FloorH;
            float line = mass ? (top ? 0.95f : 0.60f) : f == Floor + 1 ? 0.34f : top ? 0.28f : 0.13f;
            bool In(int x, int y) => x >= x0 && x < x1 && y >= 0 && y < g.H && g.Slab[x, y];
            for (int x = x0; x < x1; x++) for (int y = 0; y < g.H; y++)
            {
                if (!In(x, y)) continue;
                int wx = x - shift;
                foreach (var (dx, dy) in Side)
                {
                    if (In(x + dx, y + dy)) continue;
                    // the rim of a hole tells what is above the room in view; further up it is noise
                    bool hole = !Outer(g, x + dx, y + dy, x0, x1); if (hole && f > Floor + 1) continue;
                    float cx = wx + 0.5f + dx * 0.5f, cz = y + 0.5f + dy * 0.5f; int ax = Math.Abs(dy), az = Math.Abs(dx);
                    Vector3 a = new(cx - ax * 0.5f, h, cz - az * 0.5f), b = new(cx + ax * 0.5f, h, cz + az * 0.5f), up = new(0, next, 0);
                    Wire.Stroke(a, b, top || f == Floor + 1 ? 2.2f : 1.6f, Fade(ink, line));
                    if (hole) continue;
                    if (mass) { var skin = Fade(ink, dy != 0 ? 0.050f : 0.032f); Quad(a, b, b + up, a + up, skin); Quad(b, a, a + up, b + up, skin); }
                    if (top) Wire.Stroke(a + up, b + up, 1.6f, Fade(ink, line * 0.7f));
                    // the corners of the building
                    if (!In(x - ax, y - az)) Wire.Stroke(a, a + up, 1.8f, Fade(ink, line * 0.85f));
                    if (!In(x + ax, y + az)) Wire.Stroke(b, b + up, 1.8f, Fade(ink, line * 0.85f));
                }
            }
        }
        Rlgl.DrawRenderBatchActive(); Rlgl.EnableDepthMask();
    }
    /// Off the edge of the building, not in a hole of it.
    static bool Outer(Grid g, int x, int y, int x0, int x1)
    {
        bool Clear(int dx, int dy) { for (int i = x, j = y; i >= x0 && i < x1 && j >= 0 && j < g.H; i += dx, j += dy) if (g.Slab[i, j]) return false; return true; }
        return Clear(1, 0) || Clear(-1, 0) || Clear(0, 1) || Clear(0, -1);
    }

    /// The ways on and off the floor in view, on their tiles: an arrow and the floor it leads to.
    static void DrawWays(Game g, Camera3D cam)
    {
        if (!Atlas.Tall || g.MainSite is not { Tower: true } house || Floor > TopFloor) return;
        var s = house.Floors.ElementAt(Floor); float ppu = PixelsPerUnit(cam);
        void Mark(int x, int y, int to)
        {
            if (AllUnits(g).Any(u => u.Alive && u.X == x && u.Y == y && Vision.Shows(u))) return;
            var c = ToScreen(TileWorld(x, y, GroundY(g.Grid, x, y) + 0.05f), cam); bool up = to > Floor;
            string n = to == 0 ? "G" : to == Atlas.Top ? "RF" : $"{to}"; float w = Cfg.Measure(n, 13, 1f).X, wide = w + 21f, h = 17f;
            var ink = Pal.Mix(Pal.Friend, Pal.Txt, 0.65f); var r = new Rectangle(MathF.Round(c.X - wide / 2), MathF.Round(c.Y - h / 2), wide, h);
            Raylib.DrawRectangleRec(r, Pal.RGBA(7, 11, 16, 225)); Raylib.DrawRectangleLinesEx(r, 1f, Fade(ink, 0.75f));
            float ax = r.X + 9f, ay = r.Y + h / 2, d = up ? 1f : -1f;
            if (up) Raylib.DrawTriangle(new(ax, ay - 4.5f), new(ax - 5f, ay + 3.5f), new(ax + 5f, ay + 3.5f), ink);
            else Raylib.DrawTriangle(new(ax, ay + 4.5f), new(ax + 5f, ay - 3.5f), new(ax - 5f, ay - 3.5f), ink);
            Cfg.Text(n, new Vector2(r.X + 16f, r.Y + 2f), 13, 1f, ink);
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
        Hud.Cards.Add(r);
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
        float half = MathF.Abs(right.X) * house.W * 0.5f + MathF.Abs(right.Y) * Mission.TowerD * 0.5f, deep = MathF.Abs(back.X) * house.W * 0.5f + MathF.Abs(back.Y) * Mission.TowerD * 0.5f;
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
            var ink = Fade(on ? Pal.Friend : Pal.TxtDim, on ? 0.95f : 0.75f); float yb = Base(f), lo = xm - half * px, hi = xm + half * px;
            if (f == 0) Raylib.DrawRectangleRec(new Rectangle(q.X + 30, yb, q.X + q.Width - 4 - (q.X + 30), 2), ink);
            else
            {
                const int Cuts = 32; var s = floors[f];
                for (int i = 0; i < Cuts; i++)
                {
                    float t = (i + 0.5f) / Cuts * 2f - 1f; var at = mid + right * (t * half);
                    int cx = (int)MathF.Floor(at.X) - house.X + s.X, cy = (int)MathF.Floor(at.Y);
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
