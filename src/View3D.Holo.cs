using System;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ P70 — THE HOLOGRAM ════════════════════
/// The owner, 2026-10-01: "the game should look like a holographic projection of the battlefield.
/// Details in shapes, not entities. See it as a LiDAR scanner on every soldier that scans the
/// environment. The soldiers themselves are represented, not rendered." And, one message later:
/// "be careful with the visual style — if we limit colours and styling too much it will look bland
/// and boring very fast. Visual identity and colours help a lot."
///
/// So the projected view stops drawing a LIT BOARD (opaque bevelled blocks under a fake key light,
/// which is a tabletop seen from above and reads as 2D at any zoom that fits a big board) and draws
/// a RECONSTRUCTION: a dark projection plate, scan returns on the ground, every structure as bright
/// edges over a translucent body. Nothing is lit; everything EMITS.
///
/// COLOUR IS INFORMATION, NOT DECORATION, AND THERE IS A LOT OF IT. Every biome gets its own
/// hologram set — four roles, chosen so the eight rooms do not share a key hue:
///   KEY     structures: high cover, walls, the instrument's main read of "something solid".
///   SECOND  low cover and props: a contrasting hue so "waist-high" and "head-high" never share a
///           colour, which a single-hue hologram would make them do.
///   GROUND  the plate and its scan returns.
///   GLOW    the highest thing on the board; plateaus ramp from GROUND toward it by tier, so height
///           reads as a colour gradient as well as a shape (the storeys item will lean on this).
/// Red/orange stay the HOSTILE's, gold stays the OBJECTIVE's and cyan the SQUAD's — terrain sets
/// are picked around those: MAGMA's ground is cooled basalt, because on a red floor the red threat
/// plates vanished; its heat is in the vents, and its structures glow rose.
///
/// The tiers keep their meaning: VISIBLE is this set at full strength, scaled by how close the
/// observer stood (`Vision.Confidence`); REMEMBERED keeps P38/P39's line pass, recoloured from a
/// fixed instrument blue to this biome's KEY pulled toward grey, so a remembered room is still
/// that room; UNSEEN is still nothing at all.
///
/// PRESENTATION ONLY: no rule reads anything here, it spends no RNG draw (every scatter is
/// `Util.Hash3`) and moves no CRN stream. `SIGHTLINE_HOLO=0` restores the lit board exactly.
public static partial class View3D
{
    /// `SIGHTLINE_HOLO=0` draws the pre-P70 lit board.
    public static bool Holo = true;

    public readonly struct HoloSet
    {
        public readonly Color Key, Second, Ground, Glow;
        public HoloSet(Color key, Color second, Color ground, Color glow)
        { Key = key; Second = second; Ground = ground; Glow = glow; }
    }

    /// One set per biome, by NAME so a reorder of `Biome.All` cannot swap two rooms' identities.
    public static HoloSet HoloFor(Biome b) => b?.Name switch
    {
        "ARID" when Pal.Colorblind => AridCb,
        "VERDANT" when Pal.Colorblind => VerdantCb,
        "STEEL"   => new HoloSet(Pal.RGBA(118, 182, 255), Pal.RGBA(176, 150, 255), Pal.RGBA(52, 92, 150),  Pal.RGBA(214, 236, 255)),
        "ARID"    => new HoloSet(Pal.RGBA(240, 218, 172), Pal.RGBA(140, 214, 196), Pal.RGBA(118, 98, 70),  Pal.RGBA(255, 236, 190)),
        "TUNDRA"  => new HoloSet(Pal.RGBA(196, 238, 255), Pal.RGBA(126, 160, 255), Pal.RGBA(70, 116, 150), Pal.RGBA(240, 250, 255)),
        "VERDANT" => new HoloSet(Pal.RGBA(118, 236, 140), Pal.RGBA(110, 200, 255), Pal.RGBA(44, 112, 66),  Pal.RGBA(206, 255, 196)),
        "ASH"     => new HoloSet(Pal.RGBA(198, 198, 206), Pal.RGBA(130, 200, 210), Pal.RGBA(96, 84, 80),   Pal.RGBA(255, 240, 228)),
        "VOID"    => new HoloSet(Pal.RGBA(196, 140, 255), Pal.RGBA(110, 226, 236), Pal.RGBA(84, 56, 136), Pal.RGBA(236, 210, 255)),
        "NEON"    => new HoloSet(Pal.RGBA(76, 244, 232),  Pal.RGBA(255, 108, 204), Pal.RGBA(30, 104, 116), Pal.RGBA(206, 255, 250)),
        "MAGMA"   => new HoloSet(Pal.RGBA(216, 134, 186), Pal.RGBA(150, 176, 255), Pal.RGBA(84, 62, 82), Pal.RGBA(255, 236, 200)),
        _         => new HoloSet(Pal.RGBA(118, 182, 255), Pal.RGBA(176, 150, 255), Pal.RGBA(52, 92, 150),  Pal.RGBA(214, 236, 255)),
    };

    // Colourblind mode moves the hostile to vermillion and the good news to teal, which peach sand and
    // leaf green both read close to; those two rooms go paler and leave the hue to the units.
    static readonly HoloSet AridCb = new(Pal.RGBA(238, 226, 196), Pal.RGBA(140, 190, 236), Pal.RGBA(120, 100, 66), Pal.RGBA(255, 244, 214)),
                            VerdantCb = new(Pal.RGBA(196, 240, 206), Pal.RGBA(132, 176, 255), Pal.RGBA(56, 104, 84), Pal.RGBA(230, 255, 232));

    static HoloSet HS => HoloFor(Scene);

    // ── The pass a primitive is being drawn in ──────────────────────────────────────────────
    /// `Solid` and `CoverProp` read this, the same one-seam discipline as `_wire`: every site that
    /// sets it clears it on the same straight line.
    const int HoloOff = 0, HoloLines = 1, HoloFill = 2, HoloDepth = 3;
    static int _holoPass;
    static bool _holoGlass;             // this prop stands in front of something: outline only
    static Color _holoCol;

    /// How opaque a structure's body is, before the per-face tone below. The body makes a wall read
    /// as a surface and not a cage; the ground behind it still reads through.
    const float FillA = 0.20f;
    /// The three faces a box shows, by how much of the beam they return: the top most, then the two
    /// sides at different strengths. Equal faces draw a flat hexagon; unequal ones draw a volume.
    const float ToneTop = 1.45f, ToneX = 1.05f, ToneZ = 0.60f;
    /// Creases (near-side edges inside the outline) against the outline. A box has three of them and
    /// they are its shape; a boulder has thirty and they are its texture.
    const float CreaseBox = 0.70f, CreaseProp = 0.34f;

    /// The direction from the board to the camera, for facing tests. Orthographic: one for the frame.
    static Vector3 ToCam
    {
        get
        {
            float p = PitchDeg * MathF.PI / 180f, y = YawDeg * MathF.PI / 180f;
            return new Vector3(MathF.Cos(p) * MathF.Sin(y), MathF.Sin(p), MathF.Cos(p) * MathF.Cos(y));
        }
    }

    /// Draw `body`'s lines a hair nearer the camera than the surfaces they belong to. In an
    /// orthographic view a shift along the view axis moves nothing on screen, only in depth, so an
    /// edge always beats its own face and never the face of something in front of it.
    static void LinesOver(Action body, float least = 0.03f)
    {
        // a ribbon lies across the view and not in the floor, so half its width would dip under the floor it is drawn on, and
        // a line close to horizontal would break into dashes: at least as far forward as that needs
        float p = PitchDeg * MathF.PI / 180f;
        var d = ToCam * MathF.Max(least, 1.5f * Wire.PerPx * MathF.Cos(p) / MathF.Sin(p));
        Rlgl.PushMatrix();
        Rlgl.Translatef(d.X, d.Y, d.Z);
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableDepthMask();          // a stroke's transparent rim must not hide its neighbour
        body();
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();
        Rlgl.PopMatrix();
    }

    /// A line drawn on the floor, inside LinesOver.
    static void Hair(Vector3 a, Vector3 b, Color c) => Wire.Stroke(a, b, Wire.CreasePx, c);

    static void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
    {
        Raylib.DrawTriangle3D(a, b, c, col); Raylib.DrawTriangle3D(a, c, d, col);
        Raylib.DrawTriangle3D(a, c, b, col); Raylib.DrawTriangle3D(a, d, c, col);   // winding-proof
    }

    /// A box as outline plus near creases; its three hidden edges are not drawn.
    /// `cut` leaves out end faces that touch the next piece of the same wall.
    const int CutX0 = 1, CutX1 = 2, CutZ0 = 4, CutZ1 = 8;
    static void BoxLines(Vector3 c, float w, float h, float d, Color outline, Color crease, int cut = 0)
    {
        var e = ToCam;
        bool px = e.X > 0.001f, nx = e.X < -0.001f, pz = e.Z > 0.001f, nz = e.Z < -0.001f;
        float x0 = c.X - w * 0.5f, x1 = c.X + w * 0.5f, y0 = c.Y - h * 0.5f, y1 = c.Y + h * 0.5f, z0 = c.Z - d * 0.5f, z1 = c.Z + d * 0.5f;
        void L(bool f, bool g, float ax, float ay, float az, float bx, float by, float bz)
        {
            if (!f && !g) return;
            if ((cut & CutX0) != 0 && ax == x0 && bx == x0 || (cut & CutX1) != 0 && ax == x1 && bx == x1
                || (cut & CutZ0) != 0 && az == z0 && bz == z0 || (cut & CutZ1) != 0 && az == z1 && bz == z1) return;
            Wire.Stroke(new Vector3(ax, ay, az), new Vector3(bx, by, bz), f != g ? Wire.OutlinePx : Wire.CreasePx, f != g ? outline : crease);
        }
        L(true, nz, x0, y1, z0, x1, y1, z0); L(true, pz, x0, y1, z1, x1, y1, z1);
        L(true, nx, x0, y1, z0, x0, y1, z1); L(true, px, x1, y1, z0, x1, y1, z1);
        L(nz, false, x0, y0, z0, x1, y0, z0); L(pz, false, x0, y0, z1, x1, y0, z1);
        L(nx, false, x0, y0, z0, x0, y0, z1); L(px, false, x1, y0, z0, x1, y0, z1);
        L(nx, nz, x0, y0, z0, x0, y1, z0); L(px, nz, x1, y0, z0, x1, y1, z0);
        L(px, pz, x1, y0, z1, x1, y1, z1); L(nx, pz, x0, y0, z1, x0, y1, z1);
    }

    /// The faces of a box the camera can see, each at its own tone.
    static void BoxFill(Vector3 c, float w, float h, float d, Color col, float a, int cut = 0)
    {
        var e = ToCam;
        float x0 = c.X - w * 0.5f, x1 = c.X + w * 0.5f, y0 = c.Y - h * 0.5f, y1 = c.Y + h * 0.5f, z0 = c.Z - d * 0.5f, z1 = c.Z + d * 0.5f;
        float x = e.X >= 0f ? x1 : x0, z = e.Z >= 0f ? z1 : z0;
        Quad(new(x0, y1, z0), new(x0, y1, z1), new(x1, y1, z1), new(x1, y1, z0), Fade(col, a * ToneTop));
        if (MathF.Abs(e.X) > 0.001f && (cut & (e.X > 0f ? CutX1 : CutX0)) == 0) Side4(new(x, y0, z0), new(x, y0, z1), y1 - y0, col, a * ToneX);
        if (MathF.Abs(e.Z) > 0.001f && (cut & (e.Z > 0f ? CutZ1 : CutZ0)) == 0) Side4(new(x0, y0, z), new(x1, y0, z), y1 - y0, col, a * ToneZ);
    }

    /// An upright face, lit at the top and thin at the foot: the light of a projection comes off its edges, and what
    /// stands before the foot of a wall keeps its contrast.
    static void Side4(Vector3 a, Vector3 b, float h, Color col, float k)
    {
        Color foot = Fade(col, k * 0.50f), head = Fade(col, MathF.Min(1f, k * 1.45f)); Vector3 c = b with { Y = b.Y + h }, d = a with { Y = a.Y + h };
        void V(Vector3 p, Color q) { Rlgl.Color4ub(q.R, q.G, q.B, q.A); Rlgl.Vertex3f(p.X, p.Y, p.Z); }
        Rlgl.Begin(DrawMode.Triangles);
        V(a, foot); V(b, foot); V(c, head); V(a, foot); V(c, head); V(d, head); V(a, foot); V(c, head); V(b, foot); V(a, foot); V(d, head); V(c, head);
        Rlgl.End();
    }

    /// One tile of raised ground, drawn as part of its PLATEAU: faces and edges only where the
    /// ground actually steps, so a six-tile redoubt is one block with a faint tile grid on top and
    /// not six stacked boxes. A neighbour nobody has scanned counts as level: the instrument does not
    /// claim a cliff it has not seen.
    static void PlateauTile(Grid g, int x, int y, Color col, bool wire)
    {
        int h = g.LevelAt(x, y);
        float top = Alt(h);
        // the near edge of a tile a ramp comes up to is open: the ramp draws that step
        bool Ramped(int tx, int ty) => KnownRamp(g, tx, ty) && Grid.WayDir(g.Ways[tx, ty]) == (x - tx, y - ty) && g.LevelAt(tx, ty) == h - 1;
        int H(int tx, int ty) => !g.InBounds(tx, ty) ? _pageFloor > 0 ? h - 1 : 0 : Vision.At(tx, ty) == Vision.Unseen ? h : g.LevelAt(tx, ty);
        float Lo(int nh) => _pageFloor > 0 ? top - SlabT : Alt(nh);             // a floor is a slab, not a block
        var e = ToCam;
        var sides = new (int dx, int dy, Vector3 a, Vector3 b, bool seen, float tone)[]
        {
            (0, -1, new(x, top, y), new(x + 1, top, y), e.Z < -0.001f, ToneZ),
            (0, 1, new(x, top, y + 1), new(x + 1, top, y + 1), e.Z > 0.001f, ToneZ),
            (-1, 0, new(x, top, y), new(x, top, y + 1), e.X < -0.001f, ToneX),
            (1, 0, new(x + 1, top, y), new(x + 1, top, y + 1), e.X > 0.001f, ToneX),
        };
        if (!wire && _holoPass != HoloLines)
        {
            Color F(float t) => _holoPass == HoloDepth ? col : Fade(col, FillA * t);
            if (!KnownRamp(g, x, y) && !(Atlas.Tall && _holoPass == HoloFill)) Quad(new(x, top, y), new(x, top, y + 1), new(x + 1, top, y + 1), new(x + 1, top, y), F(ToneTop * (g.Levels ? 0.62f + 0.17f * Shade(h) : 0.8f)));
            foreach (var s in sides)
            {
                int nh = H(x + s.dx, y + s.dy);
                if (nh >= h || !s.seen) continue;
                float lo = Lo(nh);
                Quad(s.a with { Y = lo }, s.a, s.b, s.b with { Y = lo }, F(s.tone));
            }
            return;
        }
        var faint = Fade(col, 0.22f * col.A / 255f);
        foreach (var s in sides)
        {
            int nh = H(x + s.dx, y + s.dy);
            if (nh == h) { if (s.dx + s.dy > 0) Wire.Stroke(s.a, s.b, Wire.CreasePx, faint); continue; }
            if (nh > h) continue;                                   // the higher tile draws the step
            if (Ramped(x + s.dx, y + s.dy)) { Wire.Stroke(s.a, s.b, Wire.CreasePx, Fade(col, 0.5f * col.A / 255f)); continue; }
            Wire.Stroke(s.a, s.b, Wire.OutlinePx, col);
            if (!s.seen) continue;
            float lo = Lo(nh);
            // one line across the face for every level it rises: count them
            for (int k = nh + 1; k < h; k++) Wire.Stroke(s.a with { Y = Alt(k) }, s.b with { Y = Alt(k) }, Wire.CreasePx, Fade(col, 0.55f * col.A / 255f));
            Wire.Stroke(s.a with { Y = lo }, s.b with { Y = lo }, Wire.CreasePx, Fade(col, 0.6f * col.A / 255f));
            // uprights where the cliff ends: the next tile along is lower too, or steps out
            var along = new Vector3(MathF.Abs(s.dy), 0, MathF.Abs(s.dx));
            foreach (var (p, dir) in new[] { (s.a, -1), (s.b, 1) })
            {
                int ax = x + (int)along.X * dir, ay = y + (int)along.Z * dir;
                bool goesOn = H(ax, ay) == h && H(ax + s.dx, ay + s.dy) == nh;
                if (!goesOn) Wire.Stroke(p, p with { Y = lo }, Wire.OutlinePx, col);
            }
        }
    }

    /// A colour at the strength the scan supports. Visible terrain is never drawn below 55%:
    /// the far edge of sight is still IN sight, and must not be mistaken for memory.
    static Color HoloStrength(Color c, float conf) =>
        Pal.Mix(Pal.Mix(Pal.Mix(c, Pal.Bg, 0.45f), c, Util.Clamp(conf, 0f, 1f)), Pal.Bg, Back);

    /// How far what is being drawn steps back because it is on a floor under the one in view: that one is where the
    /// player works, and its cover and walls come first.
    static float Back => _pageFloor >= Floor ? 0f : Atlas.Tall ? 0.52f : 0.34f;

    /// The REMEMBERED tier's colour under the hologram: the room's KEY, cooled and greyed, with
    /// confidence still carried by brightness AND saturation (two cues, as P39 wanted).
    static Color HoloMemory(float conf)
    {
        float k = Util.Clamp(conf, 0f, 1f);
        var hot = Pal.Mix(HS.Key, Pal.RGBA(160, 182, 204), 0.45f);
        var cold = Pal.Mix(hot, Pal.RGBA(86, 96, 110), 0.6f);
        return Raylib.Fade(Pal.Mix(cold, hot, k), (0.30f + 0.55f * k) * (1f - 0.8f * Back));
    }

    // ── THE PLATE ────────────────────────────────────────────────────────────────────────────
    /// The ground as the instrument has it: a dark plate where ground is known, a lattice in the
    /// room's ground hue, and scan RETURNS — short ticks scattered per tile, denser and brighter
    /// where the observer stood close. A return is a fact ("the beam hit floor here"), which is
    /// why the plate carries texture without carrying a single painted pixel of material.
    static void HoloPlate(Grid g)
    {
        var hs = HS;
        Color plateHot = Pal.Mix(Pal.Bg, hs.Ground, 0.30f), plateCold = Pal.Mix(Pal.Bg, hs.Ground, 0.12f);
        for (int y = 0; y < g.H; y++)
            for (int x = _x0; x < _x1; x++)
            {
                byte st = Vision.At(x, y);
                if (st == Vision.Unseen)
                {
                    if (KnownH(g, x, y) is int cap && cap > 0) { GroundQuad(x, y, Alt(cap) - 0.004f, _pageFloor > 0 ? 0f : 0.02f, _pageFloor > 0 ? Pal.Mix(Pal.Bg, LevelInk(2), Atlas.Tall ? 0.07f : 0.19f) : Pal.Mix(Pal.Bg, hs.Ground, 0.22f)); }
                    continue;
                }
                if (Terrain.Enabled && g.Ground != null && g.Ground[x, y] == GroundKind.Rift) { GroundQuad(x, y, -0.01f, 0f, Pal.Bg); continue; }
                float conf = Vision.Confidence(x, y);
                var c = st == Vision.Visible ? Pal.Mix(plateCold, plateHot, conf) : plateCold;
                if (Indoors(x, y)) c = Pal.Mix(c, FloorInk, st == Vision.Visible ? 0.10f : 0.04f);
                if (g.Levels && (g.LevelAt(x, y) > 0 || g.IsRamp(x, y))) { SolidGround(g, x, y, c); continue; }
                GroundQuad(x, y, 0f, 0f, c);
            }

        LinesOver(() => PlateLines(g));
    }

    static void PlateLines(Grid g)
    {
        var hs = HS;
        bool bound = Wire.Begin(g.W, Renderer.NowPublic);
        Color grid = Pal.Mix(hs.Ground, hs.Key, 0.25f), ink = GroundInk, boards = FloorInk;
        var marks = _pageFloor == 0 ? GroundOf(g) : null;
        for (int y = 0; y < g.H; y++)
            for (int x = _x0; x < _x1; x++)
            {
                byte st = Vision.At(x, y);
                if (st == Vision.Unseen)
                {
                    if (KnownH(g, x, y) is int cap && cap > 0)
                    {
                        float cy = Alt(cap) + 0.004f; var cc = Fade(grid, 0.30f);
                        Hair(new(x, cy, y), new(x + 1, cy, y), cc); Hair(new(x, cy, y), new(x, cy, y + 1), cc);
                    }
                    continue;
                }
                if (Terrain.Enabled && g.Ground != null && g.Ground[x, y] == GroundKind.Rift) continue;
                bool vis = st == Vision.Visible;
                float conf = Vision.Confidence(x, y);
                if (g.Levels && KnownRamp(g, x, y)) continue;
                float y0 = (g.Levels ? Alt(g.LevelAt(x, y)) : 0f) + 0.004f;
                var gc = Raylib.Fade(grid, vis ? 0.30f + 0.35f * conf : 0.16f);
                Hair(new Vector3(x, y0, y), new Vector3(x + 1, y0, y), gc);
                Hair(new Vector3(x, y0, y), new Vector3(x, y0, y + 1), gc);
                if (x == _x1 - 1) Hair(new Vector3(x + 1, y0, y), new Vector3(x + 1, y0, y + 1), gc);
                if (y == g.H - 1) Hair(new Vector3(x, y0, y + 1), new Vector3(x + 1, y0, y + 1), gc);

                if (Indoors(x, y)) { if (_pageFloor >= Floor) FloorMarks(x, y, y0 + 0.002f, vis, conf, boards); }
                else if (marks != null && x < g.W && !(Atlas.Tall && Floor > 0)) GroundMarks(marks[y * g.W + x], y0 + 0.002f, vis, conf, ink);

                // Returns: a fleck where the beam came back, and only where the look was close. The ground's own
                // drawing (View3D.Ground.cs) is the texture.
                int n = vis && conf > 0.35f ? 1 : 0;
                var rc = Raylib.Fade(Pal.Mix(hs.Ground, hs.Glow, vis ? 0.20f + 0.25f * conf : 0.10f),
                                     vis ? 0.30f + 0.25f * conf : 0.16f);
                float hgt = g.LevelAt(x, y) > 0 ? Alt(g.LevelAt(x, y)) + 0.006f : 0.008f;
                for (int i = 0; i < n; i++)
                {
                    float px = x + 0.1f + Hu(x, y, i * 2 + 1) * 0.8f, pz = y + 0.1f + Hu(x, y, i * 2 + 2) * 0.8f;
                    const float s = 0.03f;
                    Hair(new Vector3(px - s, hgt, pz), new Vector3(px + s, hgt, pz), rc);
                    Hair(new Vector3(px, hgt, pz - s), new Vector3(px, hgt, pz + s), rc);
                }
            }
        if (bound) Wire.End();
    }

    /// The whole board before anybody has looked at it: where it ends, and an empty lattice to measure
    /// distance by. It reads the board's SIZE and the biome and nothing else, so it cannot leak; HOLOTEST
    /// (C) compares it over two different boards. Known ground is drawn over it.
    static void HoloBackdrop(Grid g)
    {
        var hs = HS;
        const float y = -0.02f;
        Quad(new(0, y, 0), new(0, y, g.H), new(g.W, y, g.H), new(g.W, y, 0), Pal.Mix(Pal.Bg, hs.Ground, 0.10f));
        var ink = Pal.Mix(hs.Ground, hs.Key, 0.35f);
        LinesOver(() =>
        {
            for (int x = 1; x < g.W; x++) Hair(new(x, y, 0), new(x, y, g.H), Raylib.Fade(ink, x % 5 == 0 ? 0.38f : 0.19f));
            for (int z = 1; z < g.H; z++) Hair(new(0, y, z), new(g.W, y, z), Raylib.Fade(ink, z % 5 == 0 ? 0.38f : 0.19f));
        });
        // the rim, heavier at the corners: the projection has an edge
        var e = Raylib.Fade(hs.Key, 0.34f); var hot = Raylib.Fade(hs.Key, 0.75f);
        Vector3[] c = { new(0, 0.03f, 0), new(g.W, 0.03f, 0), new(g.W, 0.03f, g.H), new(0, 0.03f, g.H) };
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = c[i], b = c[(i + 1) % 4], d = Vector3.Normalize(b - a) * 1.5f;
            Wire.Stroke(a, b, 2f, e); Wire.Stroke(a, a + d, 3f, hot); Wire.Stroke(b, b - d, 3f, hot);
        }
    }

    static float Hu(int x, int y, int salt) =>
        (Util.Hash3(x * 73856093, y * 19349663, salt + 0x4011) & 0xFFFFu) / 65536f;

    // ── THE STRUCTURES ───────────────────────────────────────────────────────────────────────
    /// The VISIBLE tier's objects in one hologram pass: DEPTH, FILL or LINES. See `DrawTerrainHolo`.
    static void HoloObjects(Grid g, int pass)
    {
        var hs = HS;
        int maxH = 1;
        for (int y = 0; y < g.H; y++) for (int x = _x0; x < _x1; x++) maxH = Math.Max(maxH, KnownH(g, x, y));
        for (int y = 0; y < g.H; y++)
            for (int x = _x0; x < _x1; x++)
            {
                if (Terrain.Enabled && g.Ground != null && g.Ground[x, y] == GroundKind.Rift) continue;
                if (Vision.At(x, y) != Vision.Visible || Covered(g, x, y)) continue;
                float conf = Vision.Confidence(x, y);
                _holoPass = pass;
                int h = g.LevelAt(x, y);
                float baseY = 0f;
                if (h > 0)
                {
                    // HEIGHT IS A COLOUR TOO: ground hue at the first tier, ramping to GLOW at the top.
                    float t = maxH <= 1 ? 0.55f : 0.30f + 0.70f * (h - 1) / (float)(maxH - 1);
                    _holoCol = HoloStrength(g.Levels ? LevelInk(h) : Pal.Mix(Pal.Mix(hs.Ground, hs.Key, 0.6f), hs.Glow, t * 0.6f), conf);
                    float ht = Alt(h);
                    PlateauTile(g, x, y, _holoCol, wire: false);
                    baseY = ht;
                }
                if (g.WayAt(x, y) != WayUp.None)
                {
                    _holoCol = HoloStrength(LevelInk(h + 1), conf);
                    if (g.IsRamp(x, y)) RampTile(g, x, y, _holoCol, wire: false); else if (pass == HoloLines) Ladder(g, x, y, _holoCol);
                }
                var tt = g.Tiles[x, y];
                if (pass == HoloFill && tt is (TileType.HighCover or TileType.LowCover)) Footing(x, y, baseY + 0.008f);
                if (tt == TileType.HighCover)
                {
                    _holoCol = HoloStrength(hs.Key, conf);
                    _holoGlass = _glassTile.Contains((x, y));
                    if (!(_holoGlass && pass == HoloDepth)) CoverProp(g, x, y, baseY, true, 1f);
                    _holoGlass = false;
                }
                else if (tt == TileType.LowCover) { _holoCol = HoloStrength(hs.Second, conf); CoverProp(g, x, y, baseY, false, 1f); }
                if (g.Barrel[x, y])
                {
                    _holoCol = HoloStrength(BarrelInk, conf);   // explosive: hazard amber everywhere
                    Drum(TileWorld(x, y, baseY));
                }
                _holoPass = HoloOff;
            }
    }

    /// The biome's mechanical ground (C4/P16), as returns in its own colour rather than as painted
    /// slabs: fern blades are vertical green ticks, a drift is a pale outlined sheet, sand is a
    /// hatch, a vent is a hot cross-cut. These hues are the ground's identity and they are what
    /// tells the operator WHY a tile costs what it costs.
    static void HoloGround(Grid g)
    {
        if (!Terrain.Enabled || g.Ground == null) return;
        for (int y = 0; y < g.H; y++)
            for (int x = _x0; x < _x1; x++)
            {
                byte st = Vision.At(x, y); if (st == Vision.Unseen) continue;
                if (g.LevelAt(x, y) > 0) continue;
                float a = st == Vision.Visible ? 0.55f + 0.4f * Vision.Confidence(x, y) : 0.25f;
                switch (g.Ground[x, y])
                {
                    case GroundKind.Undergrowth:
                    {
                        var c = Raylib.Fade(Pal.RGBA(110, 236, 120), a);
                        for (int i = 0; i < 6; i++)
                        {
                            float bx = x + 0.15f + Hu(x, y, i * 7 + 1) * 0.7f, bz = y + 0.15f + Hu(x, y, i * 7 + 2) * 0.7f;
                            float bh = 0.14f + Hu(x, y, i * 7 + 3) * 0.22f;
                            Raylib.DrawLine3D(new Vector3(bx, 0.01f, bz), new Vector3(bx + 0.03f, bh, bz), c);
                        }
                        break;
                    }
                    case GroundKind.Ice:
                    {
                        var c = Pal.RGBA(170, 220, 255);
                        Raylib.DrawCube(TileWorld(x, y, 0.012f), 0.94f, 0.012f, 0.94f, Raylib.Fade(c, a * 0.22f));
                        Raylib.DrawCubeWires(TileWorld(x, y, 0.014f), 0.94f, 0.0f, 0.94f, Raylib.Fade(c, a * 0.8f));
                        break;
                    }
                    case GroundKind.Sand:
                    {
                        var c = Raylib.Fade(Pal.RGBA(236, 190, 110), a * 0.7f);
                        for (int i = 0; i < 4; i++)
                        {
                            float o = 0.12f + i * 0.25f;
                            Hair(new Vector3(x + o, 0.012f, y + 0.08f), new Vector3(x + o + 0.12f, 0.012f, y + 0.92f), c);
                        }
                        break;
                    }
                    case GroundKind.Vent:
                    {
                        var c = Raylib.Fade(Pal.RGBA(255, 120, 50), Math.Min(1f, a + 0.2f));
                        Hair(new Vector3(x + 0.15f, 0.02f, y + 0.2f), new Vector3(x + 0.85f, 0.02f, y + 0.8f), c);
                        Hair(new Vector3(x + 0.85f, 0.02f, y + 0.2f), new Vector3(x + 0.15f, 0.02f, y + 0.8f), c);
                        Raylib.DrawCube(TileWorld(x, y, 0.01f), 0.6f, 0.01f, 0.6f, Raylib.Fade(c, a * 0.25f));
                        break;
                    }
                }
            }
    }

    /// The whole terrain under the hologram. Order: plate, ground, every visible BODY into the depth
    /// buffer only, the same bodies translucent (depth-tested against themselves, so only the nearest
    /// surface shows), then LINES. The depth pass is what turns a tangle of see-through cages into
    /// objects standing in front of one another, and it also teaches the depth buffer where the
    /// bodies are for everything drawn later: floor paint and unit bases hide behind a wall.
    ///
    /// The REMEMBERED tier has outlines and no body: nobody has eyes on it, so it hides nothing.
    static void DrawTerrainHolo(Grid g)
    {
        HoloBackdrop(g);
        CapUnknown(g);
        KnowRooms(g);
        Pages(g, () => { HoloPlate(g); LinesOver(() => HoloGround(g)); });

        bool OnShow(BoardObject o) => !Covered(g, o.X, o.Y) && !CutAway(g, o.X);
        void Bodies(int pass)
        {
            Pages(g, () => HoloObjects(g, pass));
            if (pass != HoloLines) foreach (var ob in _objects) if (ob.Seen && OnShow(ob)) ObjectProp(ob, g, pass);
            if (g.AnyEdges && Edges.Enabled) { _holoPass = pass; DrawEdgePass(g, false); _holoPass = HoloOff; }
        }

        Rlgl.DrawRenderBatchActive();
        Rlgl.ColorMask(false, false, false, false);
        Bodies(HoloDepth);
        Rlgl.DrawRenderBatchActive();
        Rlgl.ColorMask(true, true, true, true);

        Rlgl.DisableDepthMask();
        Bodies(HoloFill);
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();

        LinesOver(() =>
        {
            bool bound = Wire.Begin(g.W, Renderer.NowPublic);
            Bodies(HoloLines);
            foreach (var ob in _objects) if (ob.Seen && OnShow(ob)) ObjectProp(ob, g, HoloLines);
            if (bound) Wire.End();
            if (Vision.Enabled) WirePass(g, () => { Pages(g, () => DrawObjects(g, true)); foreach (var ob in _objects) if (!ob.Seen && OnShow(ob)) ObjectProp(ob, g, HoloOff); });
            if (Vision.Enabled && g.AnyEdges && Edges.Enabled) WirePass(g, () => DrawEdgePass(g, true));
        });

        // rifts: a cut through the plate, drawn as its rim (where the squad has not scanned, the rim is as far as it knows)
        if (Terrain.Enabled && g.Ground != null) LinesOver(() =>
        {
            bool Rift(int x, int y) => x >= 0 && y >= 0 && x < g.W && y < g.H && g.Ground[x, y] == GroundKind.Rift && Vision.At(x, y) != Vision.Unseen;
            var c = Raylib.Fade(HS.Key, 0.60f);        // not the second colour: in VOID that is next to the blue of the reach
            for (int y = 0; y < g.H; y++) for (int x = 0; x < g.W; x++)
            {
                if (!Rift(x, y)) continue;
                if (!Rift(x, y - 1)) Hair(new(x, 0f, y), new(x + 1, 0f, y), c);
                if (!Rift(x, y + 1)) Hair(new(x, 0f, y + 1), new(x + 1, 0f, y + 1), c);
                if (!Rift(x - 1, y)) Hair(new(x, 0f, y), new(x, 0f, y + 1), c);
                if (!Rift(x + 1, y)) Hair(new(x + 1, 0f, y), new(x + 1, 0f, y + 1), c);
            }
        });
    }
}
