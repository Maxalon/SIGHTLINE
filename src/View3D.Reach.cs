using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ THE MOVE LANGUAGE ════════════════════
/// Where the selected soldier can go, and what standing there would mean.
///   solid contour   one action                  dashed contour   two actions (a dash)
///   shields         cover at the pointed tile, one per side: tall = high, short = low;
///                   red and split when a hostile in sight shoots past it
///   lines           hostiles that could be shot from there; solid amber = it would be flanked
/// Everything about hostiles here goes through `Vision.Shows`.
public static partial class View3D
{
    const byte Out = 0, Move = 1, Dash = 2;
    static byte[,] _reach;

    static bool Targeting(Game g) => g.Targeting;

    /// Ground the move language may speak of. On the big boards that is what has been scanned. A tower is climbed onto
    /// floors nobody has scanned, and there the soldier could go but the picture was silent; the path was already drawn.
    /// It says no more than the move range does, and that one knows nothing of hidden hostiles (KnownOccupied).
    static bool OnPlan(int x, int y) => Vision.At(x, y) != Vision.Unseen || Atlas.Tall;

    /// The two reaches as one map. A prop or a comrade in the middle of the reach is not a hole in it:
    /// any pocket made only of things that stand on the floor is filled, so the contour is one line
    /// round the ground that can be used and not a loop round every crate.
    static byte[,] Reach(Game g)
    {
        var gr = g.Grid; var s = g.Selected;
        var r = new byte[gr.AW, gr.H];
        int max = s.ActionsLeft >= 2 ? s.MoveBudget * 2 : s.MoveBudget;
        for (int x = 0; x < gr.AW; x++) for (int y = 0; y < gr.H; y++)
        {
            int c = g.MoveCost[x, y];
            if (c >= 0 && c <= max && OnPlan(x, y)) r[x, y] = c <= s.MoveBudget ? Move : Dash;
        }
        var done = new bool[gr.AW, gr.H]; var part = new List<(int x, int y)>();
        for (int x = 0; x < gr.AW; x++) for (int y = 0; y < gr.H; y++)
        {
            if (done[x, y] || r[x, y] != Out || !gr.InBounds(x, y)) continue;
            part.Clear(); part.Add((x, y)); done[x, y] = true;
            bool objects = true, onlyMove = true;
            for (int i = 0; i < part.Count; i++)
            {
                var (px, py) = part[i];
                if (gr.IsFloor(px, py) && g.SeenUnitAt(px, py) == null) objects = false;
                for (int k = 0; k < 4; k++)
                {
                    int nx = px + Side[k].x, ny = py + Side[k].y;
                    if (!gr.InBounds(nx, ny)) continue;
                    if (r[nx, ny] != Out) { if (r[nx, ny] == Dash) onlyMove = false; }
                    else if (!done[nx, ny]) { done[nx, ny] = true; part.Add((nx, ny)); }
                }
            }
            if (objects) foreach (var (px, py) in part) r[px, py] = onlyMove ? Move : Dash;
        }
        return r;
    }

    static readonly (int x, int y)[] Side = { (0, -1), (1, 0), (0, 1), (-1, 0) };

    /// The outline of a set of tiles, `inset` inside it, with proper corners.
    static void Contour(Grid g, Func<int, int, bool> has, Func<int, int, bool> skip, float inset, float px, Color c, bool dashed)
    {
        for (int x = _x0; x < _x1; x++) for (int y = 0; y < g.H; y++)
        {
            if (!has(x, y)) continue;
            foreach (var (dx, dy) in Side)
            {
                if (has(x + dx, y + dy) || skip != null && skip(x, y)) continue;
                int ax = -dy, ay = dx;                                              // along the side
                float End(int s)
                {
                    if (!has(x + ax * s, y + ay * s)) return 0.5f - inset;           // the outline turns away
                    return has(x + ax * s + dx, y + ay * s + dy) ? 0.5f + inset : 0.5f;   // turns out / runs on
                }
                var o = new Vector3(x + 0.5f + dx * (0.5f - inset), 0f, y + 0.5f + dy * (0.5f - inset));
                var along = new Vector3(ax, 0, ay);
                Vector3 a = o - along * End(-1), b = o + along * End(1);
                Vector3 On(Vector3 p) => p with { Y = SurfaceY(g, x, y, p.X, p.Z) + 0.055f };
                if (!dashed) { Wire.Stroke(On(a), On(b), px, c); continue; }
                for (float t = -0.5f; t < 0.5f; t += 1f / 3f)                        // in step from tile to tile
                {
                    float s0 = MathF.Max(t + 0.06f, -End(-1)), s1 = MathF.Min(t + 0.27f, End(1));
                    if (s1 > s0) Wire.Stroke(On(o + along * s0), On(o + along * s1), px, c);
                }
            }
        }
    }

    static bool Reaching(Game g) => g.MoveCost != null && g.Selected != null && g.Selected.CanAct && g.Selected.Team == Team.Player && !g.Selected.Downed && g.Phase == Phase.PlayerTurn;

    /// The ground half, inside BeginMode3D and under the units.
    static void DrawOverlays(Game g)
    {
        float Top(int x, int y) => GroundY(g.Grid, x, y) + 0.045f;
        _reach = null;
        bool live = g.IsPlayerInteractive();
        if (live && !g.SquadPicked && Reaching(g))
        {
            var r = _reach = Reach(g);
            float dim = Targeting(g) ? 0.35f : 1f;
            byte R(int x, int y) => g.Grid.InBounds(x, y) && !Covered(g.Grid, x, y) ? r[x, y] : Out;
            var ink = Pal.Mix(Pal.Friend, Color.White, 0.15f);
            Pages(g.Grid, () =>
            {
            if (Atlas.Tall && _pageFloor != Floor) return;      // one outline, and it is on the floor in view
            for (int x = _x0; x < _x1; x++) for (int y = 0; y < g.Grid.H; y++)
                if (R(x, y) == Move && g.Grid.IsFloor(x, y)) SurfaceQuad(g.Grid, x, y, 0.033f, 0f, Fade(Pal.Friend, 0.055f * dim));
            Contour(g.Grid, (x, y) => R(x, y) != Out, (x, y) => R(x, y) == Move, 0.07f, 2.4f, Fade(ink, 0.70f * dim), dashed: true);
            Contour(g.Grid, (x, y) => R(x, y) == Move, null, 0.07f, 3.0f, Fade(ink, 0.95f * dim), dashed: false);
            });
        }

        // The walk itself, from the soldier's feet: solid for the first action, dashed for the second.
        if (g.PathPreview.Count > 0 && g.Selected != null)
        {
            var c = Pal.Mix(g.ThroughWire(g.HoverX, g.HoverY) ? Pal.Foe : Pal.Friend, Color.White, 0.55f);
            Vector3 P(int x, int y) => new(Wx(x) + 0.5f, Top(x, y) + 0.03f, y + 0.5f);
            Vector3 prev = P(g.Selected.X, g.Selected.Y);
            if (g.Grid.Slab != null)            // the stretch under or over the floor in view, faintly through it
            {
                Rlgl.DrawRenderBatchActive(); Rlgl.DisableDepthTest();
                var q = prev; foreach (var (px, py) in g.PathPreview) { var pt = P(px, py); Wire.Stroke(Vector3.Lerp(q, pt, 0.2f), Vector3.Lerp(q, pt, 0.8f), 2f, Fade(c, 0.45f)); q = pt; }
                Rlgl.DrawRenderBatchActive(); Rlgl.EnableDepthTest();
            }
            foreach (var (px, py) in g.PathPreview)
            {
                var pt = P(px, py);
                if (g.MoveCost[px, py] > g.Selected.MoveBudget)
                { Wire.Stroke(Vector3.Lerp(prev, pt, 0.10f), Vector3.Lerp(prev, pt, 0.40f), 3f, c); Wire.Stroke(Vector3.Lerp(prev, pt, 0.60f), Vector3.Lerp(prev, pt, 0.90f), 3f, c); }
                else Wire.Stroke(prev, pt, 3f, c);
                prev = pt;
            }
            Disc(Flat(prev, 0.004f), 0, 0.13f, c);
        }

        if (g.HoverValid && (Vision.At(g.HoverX, g.HoverY) != Vision.Unseen || g.PathPreview.Count > 0 && OnPlan(g.HoverX, g.HoverY)) && g.SeenUnitAt(g.HoverX, g.HoverY) == null)
        {
            var c = g.KbCursor ? Pal.Accent : Pal.Txt;
            Corners(g.Grid, g.HoverX, g.HoverY, 0.057f, 0.03f, 0.28f, 3f, c);
            if (g.PathPreview.Count > 0) SurfaceQuad(g.Grid, g.HoverX, g.HoverY, 0.045f, 0.05f, Fade(Pal.Friend, 0.16f));
        }
        else if (g.HoverValid && g.KbCursor) Corners(g.Grid, g.HoverX, g.HoverY, 0.057f, 0.03f, 0.28f, 3f, Pal.Accent);
        if (live) { DrawMarch(g); DrawLay(g); DrawDoomed(g); }
        DrawWires(g); DrawLedges(g);
        foreach (var u in g.Players) if (u.DugIn && u.Alive && !CutAway(g.Grid, u.X)) DrawParapet(g, u);
    }

    /// DIG IN: a knee-high bank round the ground it covers.
    static void DrawParapet(Game g, Unit u)
    {
        const float h = 0.20f, cut = 0.42f, back = 0.05f;
        var up = new Vector3(0, h, 0);
        bool In(int x, int y) => g.Grid.InBounds(x, y) && g.Grid.Near(u.X, u.Y, x, y, 1);
        for (int x = u.X - 1; x <= u.X + 1; x++) for (int y = u.Y - 1; y <= u.Y + 1; y++)
        {
            if (!In(x, y)) continue;
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                if (In(x + dx, y + dy)) continue;
                // open at the corners
                float lo = In(x - dy, y - dx) ? 0f : cut, hi = In(x + dy, y + dx) ? 1f : 1f - cut;
                if (dx + dy < 0) (lo, hi) = (1f - hi, 1f - lo);
                float ox = dx > 0 ? 1f - back : back, oz = dy > 0 ? 1f - back : back;
                Vector3 P(float k) { float px = Wx(x) + (dx != 0 ? ox : k), pz = y + (dy != 0 ? oz : k); return new(px, SurfaceY(g.Grid, x, y, px, pz) + 0.04f, pz); }
                Vector3 a = P(lo), b = P(hi);
                Wire.Stroke(a, b, 3f, Fade(Pal.Good, 0.85f)); Wire.Stroke(a + up, b + up, 3f, Pal.Good);
                if (lo > 0f) Wire.Stroke(a, a + up, 3f, Pal.Good); if (hi < 1f) Wire.Stroke(b, b + up, 3f, Pal.Good);
                for (float k = 0.25f; k < 1f; k += 0.5f) if (k > lo && k < hi) { var p = P(k); Wire.Stroke(p, p + up, 1.6f, Fade(Pal.Good, 0.6f)); }
            }
        }
    }

    /// The cover and walls an armed verb would take down, drawn as the solids they are about to stop being.
    static void DrawDoomed(Game g)
    {
        if (g.Arming is not { } v || g.Selected is not { } u || !g.TgtOk) return;
        var c = Pal.Mix(v.Ink(), Color.White, 0.55f);
        void Frame(Vector3 a, Vector3 b, Vector3 d, Vector3 e, float h)      // four feet and a roof
        {
            var up = new Vector3(0, h, 0); var p = new[] { a, b, d, e };
            for (int i = 0; i < 4; i++)
            {
                Wire.Stroke(p[i], p[(i + 1) % 4], 4.5f, c); Wire.Stroke(p[i] + up, p[(i + 1) % 4] + up, 4.5f, c); Wire.Stroke(p[i], p[i] + up, 4.5f, c);
            }
            Wire.Stroke(a, d + up, 3f, c); Wire.Stroke(b, e + up, 3f, c);    // struck through
        }
        void Box(float x0, float z0, float x1, float z1, float y, float h) => Frame(new(x0, y, z0), new(x1, y, z0), new(x1, y, z1), new(x0, y, z1), h);
        if (v.Tiles != null) foreach (var (x, y) in v.Tiles(g, u, g.TgtX, g.TgtY))
        {
            float lo = GroundY(g.Grid, x, y) + 0.03f;
            if (!g.Grid.IsCover(x, y)) Corners(g.Grid, x, y, 0.06f, 0.05f, 0.9f, 2.4f, c);
            else Box(Wx(x) + 0.02f, y + 0.02f, Wx(x) + 0.98f, y + 0.98f, lo, (g.Grid.Tiles[x, y] == TileType.HighCover ? HighH : LowH) + 0.05f);
        }
        if (v.Through != null && g.TgtUnit is { } hit)
        {
            // through the wall and out of the other side, at the height of a chest
            Vector3 a = new(u.WX + 0.5f, GroundY(g.Grid, u.X, u.Y) + 0.5f, u.Y + 0.5f), m = new(hit.WX + 0.5f, GroundY(g.Grid, hit.X, hit.Y) + 0.5f, hit.Y + 0.5f);
            var flat = new Vector3(m.X - a.X, 0, m.Z - a.Z); var b = m + Vector3.Normalize(flat) * MathF.Max(0f, v.Through(g, u) - flat.Length());
            foreach (var (p, q) in new[] { (a, m), (m, b) }) { Wire.Stroke(p, q, 9f, Fade(v.Ink(), 0.30f)); Wire.Stroke(p, q, 3f, c); }
            if (v.Stops?.Invoke(g, u) == true)      // and the wall it ends in: a frame across the line
            {
                var side = Vector3.Normalize(new Vector3(-flat.Z, 0, flat.X)) * 0.34f; var up = new Vector3(0, 0.34f, 0); var p = new[] { b - side - up, b + side - up, b + side + up, b - side + up };
                for (int i = 0; i < 4; i++) Wire.Stroke(p[i], p[(i + 1) % 4], 4.5f, c);
                Wire.Stroke(p[0], p[2], 3f, c); Wire.Stroke(p[1], p[3], 3f, c);
            }
        }
        if (v.Path != null)
        {
            var who = g.TgtUnit ?? u; Vector3 At(int x, int y) => new(Wx(x) + 0.5f, GroundY(g.Grid, x, y) + 0.10f, y + 0.5f);
            var from = At(who.X, who.Y); var way = Vector3.Zero; (int x, int y) end = (who.X, who.Y);
            foreach (var (x, y) in v.Path(g, u, g.TgtX, g.TgtY))
            {
                var to = At(x, y); way = Vector3.Normalize(to - from); end = (x, y);
                Wire.Stroke(from, to, 7f, v.Ink()); from = to;
            }
            if (end != (who.X, who.Y))
            {
                var side = new Vector3(-way.Z, 0, way.X);
                Wire.Stroke(from, from - way * 0.34f + side * 0.26f, 7f, v.Ink()); Wire.Stroke(from, from - way * 0.34f - side * 0.26f, 7f, v.Ink());
                Corners(g.Grid, end.x, end.y, 0.05f, 0.05f, 0.3f, 4f, c);
            }
        }
        if (v.Walls != null) foreach (var e in v.Walls(g, u, g.TgtX, g.TgtY))
        {
            float lo = GroundY(g.Grid, g.TgtX, g.TgtY) + 0.03f, h = (g.Grid.KindOf(e) == EdgeKind.High ? HighH : LowH) + 0.05f;
            float ex = Wx(g.TgtX) + e.X - g.TgtX;
            if (e.Vertical) Box(ex - 0.09f, e.Y, ex + 0.09f, e.Y + 1f, lo, h); else Box(ex, e.Y - 0.09f, ex + 1f, e.Y + 0.09f, lo, h);
        }
    }

    static void Corners(Grid g, int x, int y, float h, float inset, float len, float px, Color c)
    {
        for (int k = 0; k < 4; k++)
        {
            float sx = (k & 1) == 0 ? 1 : -1, sz = (k & 2) == 0 ? 1 : -1;
            var p = new Vector3(Wx(x) + 0.5f - sx * (0.5f - inset), 0f, y + 0.5f - sz * (0.5f - inset));
            Vector3 On(Vector3 q) => q with { Y = SurfaceY(g, x, y, q.X, q.Z) + h };
            Wire.Stroke(On(p), On(p + new Vector3(sx * len, 0, 0)), px, c); Wire.Stroke(On(p), On(p + new Vector3(0, 0, sz * len)), px, c);
        }
    }

    // ── What standing there would mean ───────────────────────────────────────────────────────
    /// The tile being weighed: the pointed one if the soldier can get there, else where they stand.
    static bool Weighed(Game g, out int x, out int y)
    {
        x = y = 0;
        if (!g.IsPlayerInteractive() || g.Selected == null || g.Selected.Team != Team.Player || g.Selected.Downed || g.Arming is { Arc: true }) return false;
        bool there = g.HoverValid && g.PathPreview.Count > 0;
        x = there ? g.HoverX : g.Selected.X; y = there ? g.HoverY : g.Selected.Y;
        return true;
    }

    static bool Sees(Grid g, int x, int y, int tx, int ty) => g.CanSee(x, y, tx, ty);

    /// Hostiles the selected soldier could fire on from a tile, by the rule `CanTarget` uses. Harness-readable.
    public static List<(Unit foe, bool flanked)> TargetsFrom(Game g, int x, int y)
    {
        var l = new List<(Unit, bool)>();
        if (g.Selected?.Weapon == null) return l;
        foreach (var e in g.Enemies)
            if (e.Alive && Vision.Shows(e) && Util.TileDist(x, y, e.X, e.Y) <= g.Selected.Weapon.MaxRange && Sees(g.Grid, x, y, e.X, e.Y))
                l.Add((e, e.Alert != AlertLevel.Unaware && g.Grid.GetCover(e.X, e.Y, x, y).Flanked));
        return l;
    }

    /// Lines, drawn after the markers: the arrowhead must not end up under a tag.
    static void DrawSightLines(Game g, Camera3D cam)
    {
        if (!Weighed(g, out int x, out int y) || g.PathPreview.Count == 0) return;
        var a = ToScreen(TileWorld(x, y, GroundY(g.Grid, x, y) + 0.5f), cam);
        foreach (var (e, flanked) in TargetsFrom(g, x, y))
        {
            var m = MarkerAt(g.Grid, e, cam);
            var d = Vector2.Normalize(m.Plate - a); var b = m.Plate - d * (m.R + 5f);
            var c = flanked ? Pal.Accent : Pal.Txt;
            if (flanked) Raylib.DrawLineEx(a, b, 2f, Fade(c, 0.85f)); else Dashes(a, b, 1.6f, Fade(c, 0.60f), 5f, 5f);
            var s = new Vector2(-d.Y, d.X);
            Raylib.DrawLineEx(b, b - d * 9f + s * 5f, 2f, c); Raylib.DrawLineEx(b, b - d * 9f - s * 5f, 2f, c);
            if (flanked) AskOver(Say.Pointer, e, m, "FLANK", c);
        }
    }

    /// Shields, last of all.
    static void DrawShields(Game g, Camera3D cam)
    {
        if (!Weighed(g, out int x, out int y)) return;
        bool here = g.PathPreview.Count == 0;
        bool red = false; var put = new List<Vector2>();
        foreach (var e in g.Enemies)
            if (e.Alive && e.Alert == AlertLevel.Alert && Vision.Shows(e) && Util.TileDist(x, y, e.X, e.Y) <= e.Weapon.MaxRange
                && Sees(g.Grid, e.X, e.Y, x, y) && g.Grid.GetCover(x, y, e.X, e.Y).Flanked) red = true;
        float px = PixelsPerUnit(cam);
        foreach (var (dx, dy) in Side)
        {
            int nx = x + dx, ny = y + dy;
            int lvl = Edges.CoverLevel(g.Grid.EdgeBetween(x, y, nx, ny));
            if (g.Grid.InBounds(nx, ny)) lvl = g.Grid.SideCover(x, y, nx, ny, lvl);
            if (lvl == 0) continue;
            var c = ToScreen(new Vector3(Wx(x) + 0.5f + dx * 0.46f, GroundY(g.Grid, x, y) + 0.28f, y + 0.5f + dy * 0.46f), cam);
            float r = Util.Clamp(px * 0.17f, 7f, 11f);
            var at = OffMarkers(g, c, r, x, y, cam, put); put.Add(at); ShieldsAt?.Add((c, at, r, red));
            if (Vector2.Distance(at, c) > r * 1.6f) Raylib.DrawLineEx(at, c, 1.4f, Fade(red ? Pal.Foe : Pal.Txt, 0.6f));      // back to the edge it is about
            Shield(at, r, lvl == 2, Fade(red ? Pal.Foe : Pal.Txt, here ? 0.75f : 1f), red);
        }
    }

    public static List<(Vector2 raw, Vector2 at, float r, bool split)> ShieldsAt;       // ACCESSTEST

    /// Beside the markers: on no health bar, no plate and no other shield, at the nearest place that is free, on its own side of the tile if there is one. It may stand on a foot, but it looks for better.
    static Vector2 OffMarkers(Game g, Vector2 c, float r, int x, int y, Camera3D cam, List<Vector2> put)
    {
        var near = AllUnits(g).Where(u => u.Alive && !u.Downed && Vision.Shows(u)).Select(u => (u, b: MarkerAt(g.Grid, u, cam))).Where(o => Vector2.Distance(o.b.Plate, c) < 160f).ToList();      // on the picture: one on another floor counts
        float w = r * 1.35f + 2f, h = r * 1.8f + 1f; var mid = ToScreen(new Vector3(Wx(x) + 0.5f, GroundY(g.Grid, x, y) + 0.28f, y + 0.5f), cam); var way = Vector2.Normalize(c - mid);
        bool Free(Vector2 p)
        {
            foreach (var o in put) if (MathF.Abs(o.X - p.X) < 2f * w && MathF.Abs(o.Y - p.Y) < 2f * h) return false;
            foreach (var (u, b) in near)
            {
                if (p.X + w > b.Hp.X && p.X - w < b.Hp.X + b.Hp.Width && p.Y + h > b.Hp.Y && p.Y - h < b.Hp.Y + b.Hp.Height) return false;
                float dx = MathF.Max(0f, MathF.Abs(p.X - b.Plate.X) - w), dy = MathF.Max(0f, MathF.Abs(p.Y - b.Plate.Y) - h);
                if (u.Team == Team.Enemy ? dx + dy < b.R + 2f : dx * dx + dy * dy < (b.R + 2f) * (b.R + 2f)) return false;
            }
            return true;
        }
        var at = c; float least = float.MaxValue;
        for (float d = 0f; d <= 78f; d += 3f) for (int i = 0; i < (d == 0f ? 1 : 24); i++)
        {
            float a = i * MathF.Tau / 24f; var by = new Vector2(MathF.Cos(a), MathF.Sin(a)); float cost = d * (1.3f - 0.3f * Vector2.Dot(by, way)); if (cost >= least) continue;
            var p = c + by * d; if (Vector2.Dot(p - mid, way) <= r * 0.6f) cost += 40f;
            foreach (var (_, b) in near) if (Vector2.Distance((p + c) * 0.5f, b.Plate) < b.R) cost += 15f;       // its thread across a plate
            foreach (var (u, b) in near) if ((u.X, u.Y) != (x, y) && Raylib.CheckCollisionRecs(new(p.X - w, p.Y - h, 2f * w, 2f * h), FootOf(b))) cost += 18f;
            if (cost < least && Free(p)) (least, at) = (cost, p);
        }
        return at;
    }

    /// A shield: full and tall for high cover, half filled and squat for low, split where it does not hold.
    static void Shield(Vector2 c, float r, bool high, Color col, bool split)
    {
        float h = high ? r * 1.35f : r * 0.85f;
        Vector2[] Shape(float k) => new[] { new Vector2(-r * k, -h * k), new(r * k, -h * k), new(r * k, h * 0.15f * k), new(0, h * k), new(-r * k, h * 0.15f * k) };
        void Fill(Vector2[] p, Color f)
        { for (int i = 1; i < p.Length - 1; i++) { Raylib.DrawTriangle(c + p[0], c + p[i], c + p[i + 1], f); Raylib.DrawTriangle(c + p[0], c + p[i + 1], c + p[i], f); } }
        Fill(Shape(1.35f), Fade(Pal.Bg, col.A / 255f * 0.85f));
        Fill(Shape(1f), col);
        if (!high)
        {   // hollow upper half
            float i = 1.8f;
            Raylib.DrawRectangleRec(new Rectangle(c.X - r + i, c.Y - h + i, 2 * r - 2 * i, h * 0.95f - i), Pal.Bg);
        }
        if (split)
        {
            Vector2 a = c + new Vector2(r * 0.95f, -h * 1.25f), b = c + new Vector2(-r * 0.95f, h * 1.05f);
            Raylib.DrawLineEx(a, b, 4.5f, Pal.Bg); Raylib.DrawLineEx(a, b, 1.6f, Pal.Txt);
        }
    }
}
