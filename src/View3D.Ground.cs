using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ WHAT A PLACE IS MADE OF ════════════════════
/// Eight rooms that differed by their hue alone get a ground and a wall of their own, so that a place is
/// known in greyscale too:
///   STEEL deck plates    ARID wind ripples    TUNDRA pack-ice cracks    VERDANT height lines
///   ASH cracked paving    VOID a triangle lattice in drifts    NEON traces in the street    MAGMA cooled crust
/// The ground is a drawing over the WHOLE board, cut at the tile edges, so it runs on from tile to tile and
/// never repeats by the tile. It is made once per board and place from `Util.Hash3` alone and reads only the board's
/// size, so it can say nothing about what stands there; a tile's piece is drawn when that tile has been scanned.
/// It is the quietest thing on the board: reach, threat and paint all lie over it.
/// Under a roof the ground stops: every room and every floor has boards, the same in all eight places, on a plate a shade
/// lighter. Which side of a wall a tile is on is known once the tile has been scanned, and not before.
public static partial class View3D
{
    readonly struct Scratch
    {
        public readonly Vector2 A, B; public readonly float Tone;       // tile units on the board; 1 = as strong as this ground gets
        public Scratch(Vector2 a, Vector2 b, float tone) { A = a; B = b; Tone = tone; }
    }
    static Scratch[][] _ground; static (int w, int h, string place) _groundFor;

    static float Noise(float x, float y, int salt)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y); float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
        return Util.Lerp(Util.Lerp(Hu(ix, iy, salt), Hu(ix + 1, iy, salt), fx), Util.Lerp(Hu(ix, iy + 1, salt), Hu(ix + 1, iy + 1, salt), fx), fy);
    }

    static Scratch[][] GroundOf(Grid g)
    {
        string place = Scene?.Name ?? "";
        if (_ground != null && _groundFor == (g.W, g.H, place)) return _ground;
        var tiles = new List<Scratch>[g.W * g.H];
        for (int i = 0; i < tiles.Length; i++) tiles[i] = new();
        // cut at the tile edges: every tile draws its own piece, and only its own
        void Line(Vector2 a, Vector2 b, float tone)
        {
            Span<float> at = stackalloc float[16]; int n = 0; at[n++] = 0f;
            void Cuts(float p, float q, Span<float> to)
            {
                if (MathF.Abs(q - p) < 1e-5f) return;
                for (int k = (int)MathF.Ceiling(MathF.Min(p, q)); k <= MathF.Max(p, q) && n < 15; k++) { float t = (k - p) / (q - p); if (t > 0.001f && t < 0.999f) to[n++] = t; }
            }
            Cuts(a.X, b.X, at); Cuts(a.Y, b.Y, at); at[n++] = 1f; at[..n].Sort();
            for (int i = 0; i + 1 < n; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, at[i]), q = Vector2.Lerp(a, b, at[i + 1]), m = (p + q) * 0.5f;
                int x = (int)MathF.Floor(m.X), y = (int)MathF.Floor(m.Y);
                if (x >= 0 && y >= 0 && x < g.W && y < g.H && Vector2.DistanceSquared(p, q) > 1e-5f) tiles[y * g.W + x].Add(new Scratch(p, q, tone));
            }
        }
        // the lines where a field has a value
        void Level(Func<float, float, float> f, float at, float step, Func<float, float, float> tone)
        {
            Span<Vector2> c = stackalloc Vector2[4], cut = stackalloc Vector2[4];
            for (float y = 0; y < g.H - 0.001f; y += step) for (float x = 0; x < g.W - 0.001f; x += step)
            {
                float k = tone(x, y); if (k <= 0.05f) continue;
                c[0] = new(x, y); c[1] = new(x + step, y); c[2] = new(x + step, y + step); c[3] = new(x, y + step); int n = 0;
                for (int i = 0; i < 4; i++)
                {
                    var (p, q) = (c[i], c[(i + 1) % 4]); float u = f(p.X, p.Y) - at, v = f(q.X, q.Y) - at;
                    if (u < 0f != v < 0f) cut[n++] = Vector2.Lerp(p, q, u / (u - v));
                }
                for (int i = 0; i + 1 < n; i += 2) Line(cut[i], cut[i + 1], k);
            }
        }
        // cells round scattered points, by the line halfway between neighbours
        void Cells(float size, int salt, Func<float, float, float> tone)
        {
            Vector2 Seed(int i, int j) => new((i + 0.15f + 0.7f * Hu(i, j, salt)) * size, (j + 0.15f + 0.7f * Hu(i, j, salt + 1)) * size);
            for (int j = -1; j * size < g.H + size; j++) for (int i = -1; i * size < g.W + size; i++)
            {
                var s = Seed(i, j); var poly = new List<Vector2> { s + new Vector2(-9, -9), s + new Vector2(9, -9), s + new Vector2(9, 9), s + new Vector2(-9, 9) };
                var by = new List<(int, int)> { (0, 0), (0, 0), (0, 0), (0, 0) };         // whose line runs from this corner to the next
                for (int dj = -2; dj <= 2; dj++) for (int di = -2; di <= 2; di++)
                {
                    if (di == 0 && dj == 0) continue;
                    var o = Seed(i + di, j + dj); var nrm = o - s; float lim = Vector2.Dot(nrm, (o + s) * 0.5f);
                    var next = new List<Vector2>(); var nby = new List<(int, int)>();
                    for (int k = 0; k < poly.Count; k++)
                    {
                        Vector2 p = poly[k], q = poly[(k + 1) % poly.Count]; float u = Vector2.Dot(nrm, p) - lim, v = Vector2.Dot(nrm, q) - lim;
                        if (u <= 0f) { next.Add(p); nby.Add(by[k]); }
                        if (u <= 0f != v <= 0f) { next.Add(Vector2.Lerp(p, q, u / (u - v))); nby.Add(u <= 0f ? (di, dj) : by[k]); }
                    }
                    poly = next; by = nby;
                }
                for (int k = 0; k < poly.Count; k++)
                {
                    if (by[k].CompareTo((0, 0)) <= 0) continue;                                          // each line once
                    Vector2 p = poly[k], q = poly[(k + 1) % poly.Count], m = (p + q) * 0.5f; float t = tone(m.X, m.Y);
                    if (t > 0.05f) Line(p, q, t);
                }
            }
        }
        float Patch(float x, float y, float scale, int salt) => Util.Clamp((Noise(x * scale, y * scale, salt) - 0.35f) * 3f, 0f, 1f);
        switch (place)
        {
            case "ARID":        // crests that run on, and lose themselves
                Level((x, y) => MathF.Sin((0.35f * x + y + 2.6f * Noise(x * 0.19f, y * 0.19f, 3)) * MathF.Tau * 0.62f), 0.35f, 0.25f, (x, y) => 0.25f + 0.75f * Patch(x, y, 0.33f, 5));
                break;
            case "TUNDRA":
                Cells(2.6f, 11, (x, y) => 0.35f + 0.65f * Patch(x, y, 0.4f, 13)); Cells(1.1f, 17, (x, y) => 0.55f * Patch(x, y, 0.28f, 19));
                break;
            case "VERDANT":
                foreach (float at in new[] { 0.30f, 0.40f, 0.50f, 0.60f, 0.70f }) Level((x, y) => 0.8f * Noise(x * 0.17f, y * 0.17f, 23) + 0.2f * Noise(x * 0.5f, y * 0.5f, 29), at, 0.25f, (_, _) => at == 0.50f ? 1f : 0.6f);
                break;
            case "ASH":         // big slabs, and cracks through them
                for (int y = 0; y <= g.H; y += 2) for (int x = 0; x < g.W; x++) if (Hu(x, y, 31) < 0.80f) Line(new(x, y), new(x + 1, y), 0.7f);
                for (int y = 0; y < g.H; y += 2) for (int x = y / 2 % 2; x <= g.W; x += 3) if (Hu(x, y, 33) < 0.80f) Line(new(x + 0.5f, y), new(x + 0.5f, y + 2), 0.7f);
                // cracks that run out and fork, spread over the place. None closes: an outline on the ground is how the board says something
                for (int j = 0; j * 2 < g.H; j++) for (int i = 0; i * 2 < g.W; i++)
                {
                    if (Hu(i, j, 35) > 0.85f) continue;
                    void Crack(Vector2 p, float way, int n, int salt)
                    {
                        for (int k = 0; k < n; k++)
                        {
                            way += 1.5f * (Hu(i, j, salt + k) - 0.5f); var q = p + (0.22f + 0.30f * Hu(i, j, salt + 10 + k)) * new Vector2(MathF.Cos(way), MathF.Sin(way));
                            Line(p, q, 1f - 0.6f * k / n); if (n > 4 && k is 1 or 3) Crack(q, way + (k == 1 ? 0.9f : -0.9f), 2, salt + 20 + 10 * k); p = q;
                        }
                    }
                    Crack(new((i + Hu(i, j, 36)) * 2f, (j + Hu(i, j, 37)) * 2f), MathF.Tau * Hu(i, j, 38), 6, 100);
                }
                break;
            case "VOID":
            {
                float k = MathF.Sqrt(3f); float On(Vector2 p) => 0.85f * Util.Clamp((Noise(p.X * 0.22f, p.Y * 0.22f, 41) - 0.42f) * 4f, 0f, 1f);
                for (int j = 0; j <= (int)(g.H / (k * 0.5f)) + 1; j++) for (int i = -1; i <= g.W; i++)
                {
                    Vector2 p = new(i + (j & 1) * 0.5f, j * k * 0.5f), e = p + new Vector2(1, 0), d = p + new Vector2(0.5f, k * 0.5f), c = p + new Vector2(-0.5f, k * 0.5f);
                    foreach (var q in new[] { e, d, c }) { float t = On((p + q) * 0.5f); if (t > 0.05f) Line(p, q, t); }
                }
                break;
            }
            case "NEON":        // a trace leaves a tile where the next one takes it up; an end is a node
            {
                bool H(int x, int y) => Hu(x, y, 43) < 0.56f; bool V(int x, int y) => Hu(x, y, 47) < 0.50f;
                for (int y = 0; y < g.H; y++) for (int x = 0; x < g.W; x++)
                {
                    var ends = new List<Vector2>(); if (H(x, y)) ends.Add(new(x, y + 0.5f)); if (H(x + 1, y)) ends.Add(new(x + 1, y + 0.5f)); if (V(x, y)) ends.Add(new(x + 0.5f, y)); if (V(x, y + 1)) ends.Add(new(x + 0.5f, y + 1));
                    var mid = new Vector2(x + 0.5f, y + 0.5f);
                    if (ends.Count == 2) { var a = Vector2.Lerp(ends[0], mid, 0.45f); var b = Vector2.Lerp(ends[1], mid, 0.45f); Line(ends[0], a, 0.8f); Line(a, b, 0.8f); Line(b, ends[1], 0.8f); }
                    else foreach (var e in ends) Line(e, Vector2.Lerp(e, mid, ends.Count == 1 ? 0.80f : 1f), 0.8f);
                    if (ends.Count == 1) { float r = 0.10f; for (int i = 0; i < 4; i++) { float a = i * MathF.PI / 2f, b = a + MathF.PI / 2f; Line(mid + r * new Vector2(MathF.Cos(a), MathF.Sin(a)), mid + r * new Vector2(MathF.Cos(b), MathF.Sin(b)), 1.2f); } }
                }
                break;
            }
            case "MAGMA":
                Cells(1.55f, 53, (x, y) => 0.30f + 0.90f * Patch(x, y, 0.24f, 59));
                break;
            default:            // STEEL: big plates in a bond, a wide joint between them, bolted down; every other one with a tread
                for (int y = 0; y < g.H; y += 2) for (int x = -(y / 2 % 2) * 2; x < g.W; x += 4)
                {
                    const float j = 0.07f; float x0 = x + j, x1 = x + 4f - j, y0 = y + j, y1 = y + 2f - j, c = 0.16f;         // the corners are cut
                    Line(new(x0 + c, y0), new(x1 - c, y0), 0.72f); Line(new(x0 + c, y1), new(x1 - c, y1), 0.72f); Line(new(x0, y0 + c), new(x0, y1 - c), 0.72f); Line(new(x1, y0 + c), new(x1, y1 - c), 0.72f);
                    Line(new(x0, y0 + c), new(x0 + c, y0), 0.72f); Line(new(x1 - c, y0), new(x1, y0 + c), 0.72f); Line(new(x1, y1 - c), new(x1 - c, y1), 0.72f); Line(new(x0 + c, y1), new(x0, y1 - c), 0.72f);
                    float kind = Hu(x, y, 61);
                    if (kind < 0.16f) for (int i = 0; i < 8; i++) Line(new(x + 0.95f + i * 0.3f, y + 0.4f), new(x + 0.95f + i * 0.3f, y + 1.6f), 0.6f);       // a grating
                    else if (kind < 0.60f)                                                                                                                    // a tread: bars in turn this way and that
                        for (int r = 0; r < 4; r++) for (int i = 0; i < 8; i++)
                        {
                            Vector2 m = new(x + 0.42f + i * 0.45f, y + 0.36f + r * 0.43f), d = new(0.085f, (i + r & 1) == 0 ? 0.085f : -0.085f);
                            Line(m - d, m + d, 0.55f);
                        }
                }
                break;
        }
        _groundFor = (g.W, g.H, place);
        return _ground = Array.ConvertAll(tiles, l => l.ToArray());
    }

    static bool _plainGround;                   // HOLOTEST (J): the plates without what is drawn on them
    /// The lines of one tile's ground. `y` is the height they lie at.
    static void GroundMarks(Scratch[] marks, float y, bool vis, float conf, Color ink)
    {
        if (_plainGround) return;
        float a = vis ? 0.26f + 0.26f * conf : 0.15f;
        foreach (var m in marks) Hair(new Vector3(m.A.X, y, m.A.Y), new Vector3(m.B.X, y, m.B.Y), Raylib.Fade(ink, MathF.Min(1f, a * m.Tone)));
    }

    // ── the floors of a building ──
    static bool[,] _rooms; static object _roomsFor;
    /// The scanned board's rooms, from the mission's plan. A yard behind a low wall and the roof of a tower are outside.
    static void KnowRooms(Grid g)
    {
        var sites = _live != null && ReferenceEquals(_live.Grid, g) ? _live.Sites : null;
        if (sites == null) { _rooms = null; _roomsFor = null; return; }
        if (ReferenceEquals(_roomsFor, sites) && _rooms.GetLength(0) == g.AW && _rooms.GetLength(1) == g.H) return;
        _roomsFor = sites; _rooms = new bool[g.AW, g.H];
        foreach (var s in sites)
        {
            if (s.Roof) continue;
            int f = 0;
            foreach (var room in s.Floors)
            {
                if (!(s.Tower && f > 0 && room.Upper == null))
                    foreach (var (x, y) in room.Tiles) if (g.InBounds(x, y) && (f > 0 || char.IsUpper(room.RegionAt(x, y)))) _rooms[x, y] = true;
                f++;
            }
        }
    }
    static bool Indoors(int x, int y) => _rooms != null && x < _rooms.GetLength(0) && _rooms[x, y];

    static Color FloorInk => Pal.Mix(HS.Ground, HS.Key, 0.55f);

    /// One tile of boards: they run away from the camera's side of the board, three to a tile, with their ends staggered.
    static void FloorMarks(int x, int y, float h, bool vis, float conf, Color ink)
    {
        var c = Raylib.Fade(ink, vis ? 0.15f + 0.17f * conf : 0.08f);
        for (int i = 0; i < 3; i++)
        {
            float a = x + i / 3f;
            if (i > 0) Hair(new(a, h, y), new(a, h, y + 1f), c);
            if ((y + (int)(Hu(Atlas.X(x), i, 83) * 3f)) % 3 == 0) { float e = y + 0.2f + 0.6f * Hu(Atlas.X(x), y, 87 + i); Hair(new(a, h, e), new(a + 1f / 3f, h, e), c); }
        }
    }

    static Color GroundInk => Scene?.Name switch
    {
        // the crust still glows in its cracks, too dark and too brown to be taken for a hostile's red
        "MAGMA" => Pal.Colorblind ? Pal.Mix(HS.Ground, HS.Key, 0.45f) : Pal.RGBA(196, 116, 66),      // there the hostiles are orange
        "NEON" => Pal.Mix(HS.Ground, HS.Second, 0.55f),
        _ => Pal.Mix(HS.Ground, HS.Glow, 0.40f),
    };

    /// The dark a piece of cover stands in, so that it stands and does not float.
    static void Footing(int x, int y, float h)
    {
        const float r0 = 0.40f, r1 = 0.66f; var c = Pal.Bg; float cx = x + 0.5f, cz = y + 0.5f;
        Rlgl.Begin(DrawMode.Triangles);
        for (int i = 0; i < 4; i++)
        {
            var (ax, az) = i switch { 0 => (-1, -1), 1 => (1, -1), 2 => (1, 1), _ => (-1, 1) }; var (bx, bz) = i switch { 0 => (1, -1), 1 => (1, 1), 2 => (-1, 1), _ => (-1, -1) };
            Band4(new(cx + ax * r0, h, cz + az * r0), new(cx + bx * r0, h, cz + bz * r0), new(cx + bx * r1, h, cz + bz * r1), new(cx + ax * r1, h, cz + az * r1), c, 0.75f, 0f);
        }
        Rlgl.End();
    }

    // ── the walls ──
    /// What the camera sees of one tile of high wall, over its plain faces: a few lines, the same material all along
    /// the run. `P(a, h)` is a point of the face, `a` along the wall and `h` up it, H the wall's height.
    static void WallFace(Func<float, float, Vector3> P, float H, int x, int y, Color ink)
    {
        void L(float a0, float h0, float a1, float h1, float k = 0.40f) => Wire.Stroke(P(a0, h0 * H), P(a1, h1 * H), Wire.CreasePx, Fade(ink, k * ink.A / 255f));
        float q = Hu(x, y, 71), w = Hu(x, y, 73);
        switch (Scene?.Name)
        {
            case "ARID":        // courses of block, the joints broken
                for (int i = 1; i <= 3; i++) L(0f, i * 0.25f, 1f, i * 0.25f, 0.34f);
                for (int i = 0; i < 4; i++) L((i & 1) == 0 ? 0.5f : 0.02f, i * 0.25f, (i & 1) == 0 ? 0.5f : 0.02f, (i + 1) * 0.25f, 0.34f);
                break;
            case "TUNDRA":      // a lip of snow and what hangs from it
                L(0f, 0.86f, 0.22f, 0.74f + 0.06f * q, 0.7f); L(0.22f, 0.74f + 0.06f * q, 0.45f, 0.88f, 0.7f); L(0.45f, 0.88f, 0.70f, 0.66f + 0.12f * w, 0.7f); L(0.70f, 0.66f + 0.12f * w, 1f, 0.86f, 0.7f);
                break;
            case "VERDANT":     // creepers
                for (int i = 0; i < 3; i++)
                {
                    float a = 0.14f + 0.32f * i + 0.10f * Hu(x, y, 75 + i), len = 0.30f + 0.55f * Hu(x, y, 79 + i);
                    L(a, 1f, a + 0.05f, 1f - len * 0.5f, 0.6f); L(a + 0.05f, 1f - len * 0.5f, a - 0.02f, 1f - len, 0.6f); L(a + 0.05f, 1f - len * 0.5f, a + 0.13f, 1f - len * 0.5f + 0.08f, 0.6f); L(a - 0.02f, 1f - len, a - 0.09f, 1f - len + 0.08f, 0.6f);
                }
                break;
            case "ASH":         // cracks, not in every tile
                if (q < 0.65f) { float a = 0.2f + 0.5f * w; L(a, 1f, a + 0.10f, 0.74f, 0.65f); L(a + 0.10f, 0.74f, a - 0.02f, 0.55f, 0.65f); L(a - 0.02f, 0.55f, a + 0.08f, 0.30f, 0.65f); L(a + 0.10f, 0.74f, a + 0.26f, 0.62f, 0.5f); }
                break;
            case "VOID":        // facets
                L(0f, 0f, 0.5f, 1f); L(0.5f, 1f, 1f, 0f);
                break;
            case "NEON":        // a tube of light along the top, and a sign now and then
                Wire.Stroke(P(0f, 0.80f * H), P(1f, 0.80f * H), 3f, Fade(HS.Second, 0.80f * ink.A / 255f));
                if (q < 0.22f) { L(0.25f, 0.25f, 0.75f, 0.25f, 0.7f); L(0.25f, 0.62f, 0.75f, 0.62f, 0.7f); L(0.25f, 0.25f, 0.25f, 0.62f, 0.7f); L(0.75f, 0.25f, 0.75f, 0.62f, 0.7f); L(0.34f, 0.44f, 0.34f + 0.32f * w, 0.44f, 0.8f); }
                break;
            case "MAGMA":       // a pair of pipes with a flange
                L(0f, 0.62f, 1f, 0.62f, 0.5f); L(0f, 0.72f, 1f, 0.72f, 0.5f); L(0.5f, 0.57f, 0.5f, 0.77f, 0.7f); L(0.57f, 0.57f, 0.57f, 0.77f, 0.7f);
                break;
            default:            // STEEL: pressed panels
                L(0.12f, 0.16f, 0.88f, 0.16f, 0.36f); L(0.12f, 0.80f, 0.88f, 0.80f, 0.36f); L(0.12f, 0.16f, 0.12f, 0.80f, 0.36f); L(0.88f, 0.16f, 0.88f, 0.80f, 0.36f);
                break;
        }
    }
}
