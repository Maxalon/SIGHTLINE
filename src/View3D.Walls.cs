using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ WALLS, DOORS, WINDOWS ════════════════════
/// A run of wall is one body, not a row of boxes. A door is an open frame over a lit threshold. A low
/// wall that continues a high one is a window: sill, open middle, head rail. Any other low wall is a
/// parapet and stays a plain low block.
///
/// GLASS. A wall or high cover standing between the camera and something the player is looking at (a
/// unit, the pointed tile, the path) keeps its outline and loses its body, so it hides nothing there.
public static partial class View3D
{
    static readonly HashSet<(bool v, int x, int y)> _glassEdge = new();
    static readonly HashSet<(int x, int y)> _glassTile = new();

    static void FindGlass(Game g)
    {
        _glassEdge.Clear(); _glassTile.Clear();
        var gr = g.Grid;
        var eye = ToCam;
        float flat = MathF.Sqrt(eye.X * eye.X + eye.Z * eye.Z);
        if (flat < 0.05f) return;
        float dx = eye.X / flat, dz = eye.Z / flat, rise = eye.Y / flat;
        // the wall on a grid line of the world, on the ground and on the floors in view; (tx, tz) is beside it
        void Edge(bool v, int tx, int tz, int ex, int ez, float at)
        {
            if (at < (Atlas.Tall && Floor > 0 ? Alt(2) : HighH) && EdgeAt(gr, v, ex, ez) != EdgeKind.None) _glassEdge.Add((v, ex, ez));
            int k = 1;
            if (Atlas.Tall) for (k = Floor; k > 0 && at < Alt(2 * k); ) k--;
            if (Floor == 0 || k == 0 || at < Alt(2 * k) || at >= (k < Floor ? Alt(2 * k + 2) : Alt(2 * k) + HighH)) return;
            int up = 0;
            for (int d = 0; d <= 1 && up == 0; d++)
            {
                int cx = v ? ex - d : ex, cz = v ? ez : ez - d;
                if (cx < gr.W && gr.InBounds(cx, cz) && gr.Up[cx, cz] > 0 && gr.Under(cx, cz, k).x is var c && gr.FloorAt(c) == k) up = c + ex - cx;
            }
            if (up > 0 && EdgeAt(gr, v, up, ez) != EdgeKind.None) _glassEdge.Add((v, up, ez));
        }
        void From(float x, float z, float h)
        {
            int tx = (int)MathF.Floor(x), tz = (int)MathF.Floor(z), sx = tx, sz = tz;
            if (tx >= gr.W || !gr.InBounds(tx, tz)) return;
            for (float s = 0.04f; h + s * rise < HighH + (gr.Levels ? MathF.Max(TierH * Heights.Max, Atlas.Tall ? Alt(2 * Floor) : 0f) : 0f); s += 0.04f)
            {
                int nx = (int)MathF.Floor(x + dx * s), nz = (int)MathF.Floor(z + dz * s);
                if (nx != tx) Edge(true, tx, tz, Math.Max(nx, tx), tz, h + s * rise);
                if (nx >= gr.W || !gr.InBounds(nx, tz)) return;
                if (nz != tz) Edge(false, nx, nz, nx, Math.Max(nz, tz), h + s * rise);
                if (!gr.InBounds(nx, nz)) return;
                tx = nx; tz = nz;
                if ((tx, tz) != (sx, sz) && Shown(gr, tx, tz).x is var c && gr.Tiles[c, tz] == TileType.HighCover && h + s * rise < HighH + Alt(KnownH(gr, c, tz))) _glassTile.Add((c, tz));
            }
        }
        void Look(float cx, float cz, float h)
        {
            From(cx, cz, h); From(cx - 0.33f, cz, h); From(cx + 0.33f, cz, h); From(cx, cz - 0.33f, h); From(cx, cz + 0.33f, h);
        }
        void Tile(int x, int y) { if (gr.InBounds(x, y)) Look(Wx(x) + 0.5f, y + 0.5f, GroundY(gr, x, y)); }
        foreach (var u in AllUnits(g))
            if (u.Alive && Vision.Shows(u)) { var w = ChipWorld(gr, u); Look(w.X, w.Z, w.Y); }
        if (g.HoverValid && Vision.At(g.HoverX, g.HoverY) != Vision.Unseen) Tile(g.HoverX, g.HoverY);
        foreach (var (x, y) in g.PathPreview) Tile(x, y);
        foreach (var o in _objects) Tile(o.X, o.Y);
    }

    const float WallT = 0.16f, JambW = 0.11f;

    static EdgeKind EdgeAt(Grid g, bool v, int x, int y) =>
        v ? (x < 0 || x > g.AW || y < 0 || y >= g.H ? EdgeKind.None : g.EdgeV[x, y])
          : (x < 0 || x >= g.AW || y < 0 || y > g.H ? EdgeKind.None : g.EdgeH[x, y]);

    /// Low, and in line with something tall at the end of its run: glazing in a facade, not a parapet.
    public static bool IsWindow(Grid g, bool v, int x, int y)
    {
        if (EdgeAt(g, v, x, y) != EdgeKind.Low) return false;
        for (int s = -1; s <= 1; s += 2)
            for (int i = 1; i < 40; i++)
            {
                var k = EdgeAt(g, v, v ? x : x + s * i, v ? y + s * i : y);
                if (k is EdgeKind.High or EdgeKind.Door) return true;
                if (k != EdgeKind.Low) break;
            }
        return false;
    }

    readonly struct Known2
    {
        public readonly byte Tier; public readonly float Off, Th, Conf;
        public Known2(byte tier, float off, float th, float conf) { Tier = tier; Off = off; Th = th; Conf = conf; }
    }

    /// What is known of one edge. ONE SIDE KNOWN = ONE PLANE: half the thickness, flush to the observed
    /// face, so nobody reads a depth nobody has been round the back to measure.
    static Known2 KnowEdge(bool v, int x, int y)
    {
        byte a = v ? Vision.FaceVAt(x, y, 0) : Vision.FaceHAt(x, y, 0), b = v ? Vision.FaceVAt(x, y, 1) : Vision.FaceHAt(x, y, 1);
        // the outer walls of a floor show from the outside: a building in sight has all of them, as a memory at least
        if (a == Vision.Unseen && b == Vision.Unseen && (Atlas.Floor(x) > 0 || v && Atlas.Floor(x - 1) > 0)) return new Known2(Vision.Remembered, 0f, WallT * 0.5f, 0.45f);
        bool both = a != Vision.Unseen && b != Vision.Unseen;
        return new Known2(Math.Max(a, b), both ? 0f : a != Vision.Unseen ? -WallT * 0.25f : WallT * 0.25f, both ? WallT : WallT * 0.5f,
                          v ? Vision.ConfidenceV(x, y) : Vision.ConfidenceH(x, y));
    }

    static float HurtScale(Grid g, bool v, int x, int y, EdgeKind k)
    {
        var hp = v ? g.EdgeVHp : g.EdgeHHp;
        if (hp == null || k == EdgeKind.Door) return 1f;
        int max = g.MaxEdgeHp(k);
        return max <= 0 || hp[x, y] <= 0 || hp[x, y] >= max ? 1f : 0.72f;      // hurt but standing: it sags
    }

    /// A floor's walls stand on it. Under a shown floor the walls between rooms are hidden and the outer ones end
    /// at the slab.
    static void HoloWalls(Grid g, bool wantWire)
    {
        if (_pageFloor > 0) { Rlgl.PushMatrix(); Rlgl.Translatef(0f, Alt(2 * _pageFloor), 0f); }
        for (int o = 0; o < 2; o++)
        {
            bool v = o == 0;
            for (int x = _x0; x < (v ? _x1 + 1 : _x1); x++)
                for (int y = 0; y < (v ? g.H : g.H + 1); y++)
                {
                    var k = EdgeAt(g, v, x, y);
                    if (k == EdgeKind.None) continue;
                    var kn = KnowEdge(v, x, y);
                    if (kn.Tier == Vision.Unseen || (kn.Tier == Vision.Remembered) != wantWire) continue;
                    bool a = Covered(g, v ? x - 1 : x, v ? y : y - 1), b = Covered(g, x, y);
                    if (a && b) continue;
                    HoloWall(g, v, x, y, k, kn, wantWire, a || b);
                }
        }
        if (_pageFloor > 0) Rlgl.PopMatrix();
    }

    static void HoloWall(Grid g, bool v, int x, int y, EdgeKind k, Known2 kn, bool wire, bool capped)
    {
        float HighH = capped ? Alt(2 * _pageFloor + 2) - Alt(2 * _pageFloor) - SlabT : View3D.HighH, DoorH = HighH - 0.17f, RailLo = HighH - 0.12f;
        bool glass = !wire && _glassEdge.Contains((v, x, y));
        if (glass && _holoPass == HoloDepth) return;
        // a tower's rooms are small: three walls and two doors stand behind one another, and at a house's strength they
        // add up to white
        bool tall = Atlas.Tall;
        var body = HoloStrength(Pal.Mix(HS.Key, HS.Glow, 0.15f), tall ? kn.Conf * 0.6f : kn.Conf);
        var line = wire ? WireTint(kn.Conf) : glass ? Fade(body, 0.60f) : body;
        if (capped && tall && wire) line = Fade(line, 0.55f * line.A / 255f);         // the facade below: Shell draws its mass
        float fill = (tall ? 0.7f : 1f) * (glass ? FillA * 0.22f : FillA), h = HurtScale(g, v, x, y, k);
        bool window = k == EdgeKind.Low && IsWindow(g, v, x, y);

        // the neighbour along the run carries straight on: no end face between the two
        bool Joins(int s)
        {
            int nx = v ? x : x + s, ny = v ? y + s : y;
            if (EdgeAt(g, v, nx, ny) != k) return false;
            var n = KnowEdge(v, nx, ny);
            return n.Tier == kn.Tier && n.Off == kn.Off && HurtScale(g, v, nx, ny, k) == h && (k != EdgeKind.Low || IsWindow(g, v, nx, ny) == window)
                   && (wire || _glassEdge.Contains((v, nx, ny)) == glass);
        }
        void Part(float a0, float a1, float h0, float h1, float th, bool openA, bool openB, Color ink, float fa)
        {
            float mid = (a0 + a1) * 0.5f, len = a1 - a0, hh = h1 - h0;
            var c = v ? new Vector3(x + kn.Off, (h0 + h1) * 0.5f, y + mid) : new Vector3(x + mid, (h0 + h1) * 0.5f, y + kn.Off);
            float w = v ? th : len, d = v ? len : th;
            int cut = (openA ? v ? CutZ0 : CutX0 : 0) | (openB ? v ? CutZ1 : CutX1 : 0);
            if (wire || _holoPass == HoloLines) BoxLines(c, w, hh, d, ink, Fade(ink, CreaseBox * ink.A / 255f), cut);
            else BoxFill(c, w, hh, d, body, _holoPass == HoloDepth ? 1f : fa, cut);
        }
        Vector3 At(float a, float t, float hh) => v ? new(x + kn.Off + t, hh, y + a) : new(x + a, hh, y + kn.Off + t);

        if (k == EdgeKind.Door)
        {
            var lit = wire ? line : Fade(Pal.Mix(body, Color.White, tall ? 0.20f : 0.40f), line.A / 255f);
            Part(0f, JambW, 0f, HighH, kn.Th * 1.35f, false, false, lit, fill * 1.6f);
            Part(1f - JambW, 1f, 0f, HighH, kn.Th * 1.35f, false, false, lit, fill * 1.6f);
            Part(JambW, 1f - JambW, DoorH, HighH, kn.Th, true, true, lit, fill * 1.6f);
            // the threshold: a lit mat through the opening, which is what says "way through" from above
            if (!wire && _holoPass == HoloFill)
                Quad(At(JambW, -0.24f, 0.02f), At(JambW, 0.24f, 0.02f), At(1f - JambW, 0.24f, 0.02f), At(1f - JambW, -0.24f, 0.02f), Fade(HS.Glow, tall ? 0.17f : 0.30f));
            if (wire || _holoPass == HoloLines)
                for (int s = -1; s <= 1; s += 2)
                    Wire.Stroke(At(JambW, 0.24f * s, 0.025f), At(1f - JambW, 0.24f * s, 0.025f), Wire.CreasePx, Fade(lit, 0.75f * lit.A / 255f));
            return;
        }
        bool jA = Joins(-1), jB = Joins(1);
        Part(0f, 1f, 0f, (k == EdgeKind.High ? HighH : LowH) * h, kn.Th, jA, jB, line, fill);
        if (k == EdgeKind.High && !glass && !wire && _holoPass == HoloLines && !capped)
        {
            float to = (v ? ToCam.X : ToCam.Z) >= 0f ? kn.Th * 0.5f : -kn.Th * 0.5f;
            WallFace((a, up) => At(a, to, up), HighH * h, x, y, tall ? Fade(line, 0.7f) : line);
        }
        if (!window) return;
        Part(0f, 1f, RailLo, HighH, kn.Th * 0.6f, jA, jB, line, fill);
        if (wire || _holoPass == HoloLines)        // two short glints: glass, and nothing in the way of a shot
            for (int i = 0; i < 2; i++)
                Wire.Stroke(At(0.36f + i * 0.13f, 0f, 0.60f), At(0.52f + i * 0.13f, 0f, 0.86f), Wire.CreasePx, Fade(line, 0.45f * line.A / 255f));
    }
}
