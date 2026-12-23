using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ THE MOVE LANGUAGE ════════════════════
/// Where the selected soldier can go, and what standing there would mean.
///   solid contour   one action                  dashed contour   two actions (a dash)
///   shields         cover at the pointed tile, one per side: tall = high, short = low;
///                   red when a hostile in sight shoots past it
///   lines           hostiles that could be shot from there; solid amber = it would be flanked
/// Everything about hostiles here goes through `Vision.Shows`.
public static partial class View3D
{
    const byte Out = 0, Move = 1, Dash = 2;
    static byte[,] _reach;

    static bool Targeting(Game g) => g.Targeting;

    /// The two reaches as one map. A prop or a comrade in the middle of the reach is not a hole in it:
    /// any pocket made only of things that stand on the floor is filled, so the contour is one line
    /// round the ground that can be used and not a loop round every crate.
    static byte[,] Reach(Game g)
    {
        var gr = g.Grid; var s = g.Selected;
        var r = new byte[gr.W, gr.H];
        int max = s.ActionsLeft >= 2 ? s.MoveBudget * 2 : s.MoveBudget;
        for (int x = 0; x < gr.W; x++) for (int y = 0; y < gr.H; y++)
        {
            int c = g.MoveCost[x, y];
            if (c >= 0 && c <= max && Vision.At(x, y) != Vision.Unseen) r[x, y] = c <= s.MoveBudget ? Move : Dash;
        }
        var done = new bool[gr.W, gr.H]; var part = new List<(int x, int y)>();
        for (int x = 0; x < gr.W; x++) for (int y = 0; y < gr.H; y++)
        {
            if (done[x, y] || r[x, y] != Out) continue;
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
        for (int x = 0; x < g.W; x++) for (int y = 0; y < g.H; y++)
        {
            if (!has(x, y)) continue;
            float h = TierH * g.HeightAt(x, y) + 0.055f;
            foreach (var (dx, dy) in Side)
            {
                if (has(x + dx, y + dy) || skip != null && skip(x, y)) continue;
                int ax = -dy, ay = dx;                                              // along the side
                float End(int s)
                {
                    if (!has(x + ax * s, y + ay * s)) return 0.5f - inset;           // the outline turns away
                    return has(x + ax * s + dx, y + ay * s + dy) ? 0.5f + inset : 0.5f;   // turns out / runs on
                }
                var o = new Vector3(x + 0.5f + dx * (0.5f - inset), h, y + 0.5f + dy * (0.5f - inset));
                var along = new Vector3(ax, 0, ay);
                Vector3 a = o - along * End(-1), b = o + along * End(1);
                if (!dashed) { Wire.Stroke(a, b, px, c); continue; }
                for (float t = -0.5f; t < 0.5f; t += 1f / 3f)                        // in step from tile to tile
                {
                    float s0 = MathF.Max(t + 0.06f, -End(-1)), s1 = MathF.Min(t + 0.27f, End(1));
                    if (s1 > s0) Wire.Stroke(o + along * s0, o + along * s1, px, c);
                }
            }
        }
    }

    static bool Reaching(Game g) => g.MoveCost != null && g.Selected != null && g.Selected.CanAct && g.Selected.Team == Team.Player && !g.Selected.Downed && g.Phase == Phase.PlayerTurn;

    /// The ground half, inside BeginMode3D and under the units.
    static void DrawOverlays(Game g)
    {
        float Top(int x, int y) => TierH * g.Grid.HeightAt(x, y) + 0.045f;
        _reach = null;
        bool live = g.IsPlayerInteractive();
        if (live && Reaching(g))
        {
            var r = _reach = Reach(g);
            float dim = Targeting(g) ? 0.35f : 1f;
            byte R(int x, int y) => g.Grid.InBounds(x, y) ? r[x, y] : Out;
            var ink = Pal.Mix(Pal.Friend, Color.White, 0.15f);
            for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++)
                if (r[x, y] == Move && g.Grid.IsFloor(x, y)) GroundQuad(x, y, Top(x, y) - 0.012f, 0f, Fade(Pal.Friend, 0.055f * dim));
            Contour(g.Grid, (x, y) => R(x, y) != Out, (x, y) => R(x, y) == Move, 0.07f, 2.4f, Fade(ink, 0.70f * dim), dashed: true);
            Contour(g.Grid, (x, y) => R(x, y) == Move, null, 0.07f, 3.0f, Fade(ink, 0.95f * dim), dashed: false);
        }

        // The walk itself, from the soldier's feet: solid for the first action, dashed for the second.
        if (g.PathPreview.Count > 0 && g.Selected != null)
        {
            var c = Pal.Mix(Pal.Friend, Color.White, 0.55f);
            Vector3 P(int x, int y) => new(x + 0.5f, Top(x, y) + 0.03f, y + 0.5f);
            Vector3 prev = P(g.Selected.X, g.Selected.Y);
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

        if (g.HoverValid && Vision.At(g.HoverX, g.HoverY) != Vision.Unseen && g.SeenUnitAt(g.HoverX, g.HoverY) == null)
        {
            var c = g.KbCursor ? Pal.Accent : Pal.Txt;
            Corners(g.HoverX, g.HoverY, Top(g.HoverX, g.HoverY) + 0.012f, 0.03f, 0.28f, 3f, c);
            if (g.PathPreview.Count > 0) GroundQuad(g.HoverX, g.HoverY, Top(g.HoverX, g.HoverY), 0.05f, Fade(Pal.Friend, 0.16f));
        }
        else if (g.HoverValid && g.KbCursor) Corners(g.HoverX, g.HoverY, Top(g.HoverX, g.HoverY) + 0.012f, 0.03f, 0.28f, 3f, Pal.Accent);
        if (live) DrawDoomed(g);
        foreach (var u in g.Players) if (u.DugIn && u.Alive) DrawParapet(g, u);
    }

    /// DIG IN: a knee-high bank round the square it covers, open at the corners.
    static void DrawParapet(Game g, Unit u)
    {
        float y = TierH * g.Grid.HeightAt(u.X, u.Y) + 0.04f, x0 = u.X - 0.95f, x1 = u.X + 1.95f, z0 = u.Y - 0.95f, z1 = u.Y + 1.95f, c = 0.55f, h = 0.20f;
        void Bank(Vector3 a, Vector3 b)
        {
            var up = new Vector3(0, h, 0);
            Wire.Stroke(a, b, 3f, Fade(Pal.Good, 0.85f)); Wire.Stroke(a + up, b + up, 3f, Pal.Good); Wire.Stroke(a, a + up, 3f, Pal.Good); Wire.Stroke(b, b + up, 3f, Pal.Good);
            for (int i = 1; i < 4; i++) { var p = Vector3.Lerp(a, b, i / 4f); Wire.Stroke(p, p + up, 1.6f, Fade(Pal.Good, 0.6f)); }
        }
        Bank(new(x0 + c, y, z0), new(x1 - c, y, z0)); Bank(new(x0 + c, y, z1), new(x1 - c, y, z1));
        Bank(new(x0, y, z0 + c), new(x0, y, z1 - c)); Bank(new(x1, y, z0 + c), new(x1, y, z1 - c));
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
            float lo = TierH * g.Grid.HeightAt(x, y) + 0.03f;
            if (!g.Grid.IsCover(x, y)) Corners(x, y, lo + 0.03f, 0.05f, 0.9f, 2.4f, c);
            else Box(x + 0.02f, y + 0.02f, x + 0.98f, y + 0.98f, lo, (g.Grid.Tiles[x, y] == TileType.HighCover ? HighH : LowH) + 0.05f);
        }
        if (v.Through != null && g.TgtUnit is { } hit)
        {
            // through the wall and out of the other side, at the height of a chest
            Vector3 a = new(u.X + 0.5f, TierH * g.Grid.HeightAt(u.X, u.Y) + 0.5f, u.Y + 0.5f), way = Vector3.Normalize(new Vector3(hit.X - u.X, 0, hit.Y - u.Y));
            var b = a + way * v.Through(g, u);
            Wire.Stroke(a, b, 9f, Fade(v.Ink(), 0.30f)); Wire.Stroke(a, b, 3f, c);
        }
        if (v.Path != null)
        {
            var who = g.TgtUnit ?? u; Vector3 At(int x, int y) => new(x + 0.5f, TierH * g.Grid.HeightAt(x, y) + 0.10f, y + 0.5f);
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
                Corners(end.x, end.y, TierH * g.Grid.HeightAt(end.x, end.y) + 0.05f, 0.05f, 0.3f, 4f, c);
            }
        }
        if (v.Walls != null) foreach (var e in v.Walls(g, u, g.TgtX, g.TgtY))
        {
            float lo = TierH * g.Grid.HeightAt(g.TgtX, g.TgtY) + 0.03f, h = (g.Grid.KindOf(e) == EdgeKind.High ? HighH : LowH) + 0.05f;
            if (e.Vertical) Box(e.X - 0.09f, e.Y, e.X + 0.09f, e.Y + 1f, lo, h); else Box(e.X, e.Y - 0.09f, e.X + 1f, e.Y + 0.09f, lo, h);
        }
    }

    static void Corners(int x, int y, float h, float inset, float len, float px, Color c)
    {
        for (int k = 0; k < 4; k++)
        {
            float sx = (k & 1) == 0 ? 1 : -1, sz = (k & 2) == 0 ? 1 : -1;
            var p = new Vector3(x + 0.5f - sx * (0.5f - inset), h, y + 0.5f - sz * (0.5f - inset));
            Wire.Stroke(p, p + new Vector3(sx * len, 0, 0), px, c); Wire.Stroke(p, p + new Vector3(0, 0, sz * len), px, c);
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

    static bool Sees(Grid g, int x, int y, int tx, int ty) => g.HasLineOfSight(x, y, tx, ty, g.HeightAt(x, y) - g.HeightAt(tx, ty) >= 2);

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
        var a = ToScreen(TileWorld(x, y, TierH * g.Grid.HeightAt(x, y) + 0.5f), cam);
        foreach (var (e, flanked) in TargetsFrom(g, x, y))
        {
            var m = MarkerAt(g.Grid, e, cam);
            var d = Vector2.Normalize(m.Plate - a); var b = m.Plate - d * (m.R + 5f);
            var c = flanked ? Pal.Accent : Pal.Txt;
            if (flanked) Raylib.DrawLineEx(a, b, 2f, Fade(c, 0.85f)); else Dashes(a, b, 1.6f, Fade(c, 0.60f), 5f, 5f);
            var s = new Vector2(-d.Y, d.X);
            Raylib.DrawLineEx(b, b - d * 9f + s * 5f, 2f, c); Raylib.DrawLineEx(b, b - d * 9f - s * 5f, 2f, c);
            if (flanked) Pill("FLANK", new Vector2(m.Plate.X, m.Plate.Y - m.R - 21f), c, centre: true);
        }
    }

    /// Shields, last of all.
    static void DrawShields(Game g, Camera3D cam)
    {
        if (!Weighed(g, out int x, out int y)) return;
        bool here = g.PathPreview.Count == 0;
        bool red = false;
        foreach (var e in g.Enemies)
            if (e.Alive && e.Alert == AlertLevel.Alert && Vision.Shows(e) && Util.TileDist(x, y, e.X, e.Y) <= e.Weapon.MaxRange
                && Sees(g.Grid, e.X, e.Y, x, y) && g.Grid.GetCover(x, y, e.X, e.Y).Flanked) red = true;
        float px = PixelsPerUnit(cam);
        foreach (var (dx, dy) in Side)
        {
            int nx = x + dx, ny = y + dy;
            int lvl = Edges.CoverLevel(g.Grid.EdgeBetween(x, y, nx, ny));
            if (g.Grid.InBounds(nx, ny)) lvl = Math.Max(lvl, g.Grid.Tiles[nx, ny] == TileType.HighCover ? 2 : g.Grid.Tiles[nx, ny] == TileType.LowCover ? 1 : 0);
            if (lvl == 0) continue;
            var c = ToScreen(new Vector3(x + 0.5f + dx * 0.46f, TierH * g.Grid.HeightAt(x, y) + 0.28f, y + 0.5f + dy * 0.46f), cam);
            Shield(c, Util.Clamp(px * 0.17f, 7f, 11f), lvl == 2, Fade(red ? Pal.Foe : Pal.Txt, here ? 0.75f : 1f));
        }
    }

    /// A shield: full and tall for high cover, half filled and squat for low.
    static void Shield(Vector2 c, float r, bool high, Color col)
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
    }
}
