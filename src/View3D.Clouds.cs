using System;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ SMOKE AND FIRE ════════════════════
/// Volumes, drawn the way a scan sees one: SMOKE is a stack of slices through the cloud, each a closed
/// drifting contour, over a faint body. The contour goes round the whole cloud and as high as a wall,
/// because that is the rule: nothing sees through. FIRE is a hot rim round the tiles that burn, and
/// tongues at their edges. Both are drawn before the units, so neither can cover one.
public static partial class View3D
{
    static readonly Color SmokeInk = Pal.RGBA(206, 216, 230), FlameInk = Pal.RGBA(255, 138, 48), FlameHot = Pal.RGBA(255, 226, 130);

    /// Is a cloud on this tile on the picture? A cloud hides its own far side, so one tile in sight
    /// shows the tiles behind it; one that nobody has any side of does not exist for the player.
    static bool CloudKnown(int x, int y)
    {
        if (Vision.At(x, y) == Vision.Unseen) return false;
        for (int dx = -2; dx <= 2; dx++) for (int dy = -2; dy <= 2; dy++)
            if (Vision.At(x + dx, y + dy) == Vision.Visible) return true;
        return false;
    }

    static bool[,] _cloud;
    static void DrawClouds(Game g)
    {
        var gr = g.Grid;
        if (_cloud == null || _cloud.GetLength(0) != gr.AW || _cloud.GetLength(1) != gr.H) _cloud = new bool[gr.AW, gr.H];
        bool Collect(int[,] src)
        {
            bool any = false;
            for (int x = 0; x < gr.AW; x++) for (int y = 0; y < gr.H; y++)
                any |= _cloud[x, y] = src[x, y] > 0 && CloudKnown(x, y) && !Covered(gr, x, y);
            return any;
        }
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableDepthMask();
        if (Collect(gr.Fire)) Pages(gr, () => Fire(gr));
        if (Collect(gr.Smoke)) Pages(gr, () => Smoke(gr));
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();
    }

    static bool InCloud(int x, int y) => x >= 0 && y >= 0 && x < _cloud.GetLength(0) && y < _cloud.GetLength(1) && _cloud[x, y];

    /// One slice: the outline of the cloud, `inset` in from its tiles, corners rounded, every point pushed
    /// about by one smooth field so the line stays closed while it drifts.
    static void Slice(Grid g, float h, float inset, float wobble, float px, float phase, Func<int, int, Color> ink)
    {
        const float cut = 0.30f;
        Vector3 W(float x, float z, float y0) => new(x + wobble * MathF.Sin(x * 2.1f + z * 3.3f + phase), y0 + h,
                                                     z + wobble * MathF.Cos(z * 2.4f - x * 2.9f + phase * 0.8f));
        for (int x = _x0; x < _x1; x++) for (int y = 0; y < g.H; y++)
        {
            if (!InCloud(x, y)) continue;
            float y0 = GroundY(g, x, y); var c = ink(x, y);
            foreach (var (dx, dy) in Side)
            {
                if (InCloud(x + dx, y + dy)) continue;
                int ax = -dy, ay = dx;
                float ox = x + 0.5f + dx * (0.5f - inset), oz = y + 0.5f + dy * (0.5f - inset);
                bool turnA = !InCloud(x - ax, y - ay), turnB = !InCloud(x + ax, y + ay);
                float a = turnA ? 0.5f - inset - cut : InCloud(x - ax + dx, y - ay + dy) ? 0.5f + inset : 0.5f;
                float b = turnB ? 0.5f - inset - cut : InCloud(x + ax + dx, y + ay + dy) ? 0.5f + inset : 0.5f;
                Vector3 P(float s) => W(ox + ax * s, oz + ay * s, y0);
                var prev = P(-a);
                for (int i = 1; i <= 3; i++) { var p = P(-a + (a + b) * i / 3f); Wire.Stroke(prev, p, px, c); prev = p; }
                if (!turnB) continue;
                // the rounded corner to the next side, which starts at the mirror of this end
                float e = 0.5f - inset;
                Vector3 C(float s, float n) => W(x + 0.5f + ax * s + dx * n, y + 0.5f + ay * s + dy * n, y0);
                var mid = C(e - cut * 0.29f, e - cut * 0.29f);
                Wire.Stroke(prev, mid, px, c); Wire.Stroke(mid, C(e, e - cut), px, c);
            }
        }
    }

    static void Smoke(Grid g)
    {
        float t = (float)Renderer.NowPublic;
        float Life(int x, int y) => Util.Clamp(g.Smoke[x, y] / (float)SmokeAnim.Turns, 0.4f, 1f);
        // the body: thin sheets, so three of them never add up to a lid
        for (int x = _x0; x < _x1; x++) for (int y = 0; y < g.H; y++)
        {
            if (!InCloud(x, y)) continue;
            float y0 = GroundY(g, x, y), a = Life(x, y);
            SurfaceQuad(g, x, y, 0.05f, 0f, Fade(SmokeInk, 0.15f * a));
            SurfaceQuad(g, x, y, 0.62f, 0f, Fade(SmokeInk, 0.055f * a));
        }
        for (int i = 0; i < 4; i++)
        {
            float h = 0.08f + i * 0.34f, k = 1f - i * 0.16f;
            Slice(g, h, 0.03f + i * 0.045f, 0.05f + 0.02f * i, i == 0 ? 2.8f : 2.2f, t * 0.7f + i * 1.9f, (x, y) => Fade(SmokeInk, 0.80f * k * Life(x, y)));
        }
        // what drifts inside: one small ring a tile, rising
        float px = Wire.PerPx;
        for (int x = _x0; x < _x1; x++) for (int y = 0; y < g.H; y++)
        {
            if (!InCloud(x, y)) continue;
            float ph = Hu(x, y, 5), u = (t * 0.16f + ph) % 1f, y0 = GroundY(g, x, y);
            var at = new Vector3(x + 0.25f + 0.5f * Hu(x, y, 6), y0 + 0.1f + u * 0.8f, y + 0.25f + 0.5f * Hu(x, y, 7));
            float r = 0.09f + 0.10f * u;
            Band(Flat(at, 0f), 0, r - px, r, px, Fade(SmokeInk, 0.38f * MathF.Sin(u * MathF.PI) * Life(x, y)));
        }
    }

    static void Fire(Grid g)
    {
        float t = (float)Renderer.NowPublic;
        float Life(int x, int y) => Util.Clamp(g.Fire[x, y] / (float)Grid.FireTurns, 0.35f, 1f);
        for (int x = _x0; x < _x1; x++) for (int y = 0; y < g.H; y++)
            if (InCloud(x, y))
                SurfaceQuad(g, x, y, 0.05f, 0f, Fade(FlameInk, (0.15f + 0.04f * MathF.Sin(t * 5f + Hu(x, y, 1) * 9f)) * Life(x, y)));
        Slice(g, 0.06f, 0.05f, 0.02f, 2.8f, t * 2f, (x, y) => Fade(FlameInk, 0.9f * Life(x, y)));
        // tongues, upright and turned to the camera, near the tile's corners: the middle is for whoever stands there
        var eye = ToCam; var side = Vector3.Normalize(new Vector3(eye.Z, 0, -eye.X));
        Rlgl.Begin(DrawMode.Triangles);
        for (int x = _x0; x < _x1; x++) for (int y = 0; y < g.H; y++)
        {
            if (!InCloud(x, y)) continue;
            float life = Life(x, y);
            for (int i = 0; i < 4; i++)
            {
                float q = Hu(x, y, 11 + i);
                var o = new Vector3(x + 0.5f + ((i & 1) == 0 ? -1 : 1) * (0.24f + 0.14f * q), GroundY(g, x, y) + 0.05f,
                                    y + 0.5f + ((i & 2) == 0 ? -1 : 1) * (0.24f + 0.14f * Hu(x, y, 21 + i)));
                float h = (0.26f + 0.20f * q) * (0.6f + 0.4f * life) * (0.80f + 0.20f * MathF.Sin(t * (7f + 3f * q) + q * 20f));
                var tip = o + new Vector3(0, h, 0) + side * (0.05f * MathF.Sin(t * 4.3f + q * 30f));
                void Tongue(float w, float k, Color c, float a)
                {
                    Vector3 l = o - side * w, r = o + side * w, m = Vector3.Lerp(o, tip, k);
                    Vtx(l, c, a); Vtx(r, c, a); Vtx(m, c, a * 0.45f); Vtx(l, c, a); Vtx(m, c, a * 0.45f); Vtx(r, c, a);
                }
                Tongue(0.085f, 1f, FlameInk, 0.85f * life); Tongue(0.042f, 0.60f, FlameHot, 0.95f * life);
            }
        }
        Rlgl.End();
    }
}
