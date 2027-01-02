using System;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ IMPACTS WITH HEIGHT ════════════════════
/// `Fx.Volumes` are the events that are bigger than a spark, drawn in the board's own space and tested against
/// its depth, so a wall in front of one hides it:
///   a BLAST   a dome of scan lines that swells to its true radius, a wave that lights the ground it runs over,
///             and shards that are thrown up and come down
///   a FALL    the marker of whoever dropped comes apart into slices that rise and thin out
/// Everything is a function of the burst's age and its place: no dice, nothing kept. Ground nobody has scanned
/// is not lit.
public static partial class View3D
{
    /// `h` board pixels straight up, as a shift along the floor for whatever draws through the bridge.
    public static Vector2 Rise(float h) { var e = ToCam; return e.Y < 0.05f ? Vector2.Zero : new Vector2(-e.X, -e.Z) * (h / e.Y); }

    static void DrawVolumes(Game g)
    {
        if (g.Fx.Volumes.Count == 0) return;
        Rlgl.DrawRenderBatchActive(); Rlgl.DisableDepthMask();
        foreach (var b in g.Fx.Volumes)
        {
            float wx = (b.Pos.X - Cfg.OriginX) / Cfg.Tile, wz = (b.Pos.Y - Cfg.OriginY) / Cfg.Tile;
            int tx = (int)MathF.Floor(wx), tz = (int)MathF.Floor(wz);
            if (tx < 0 || tx >= g.Grid.W || tz < 0 || tz >= g.Grid.H) continue;
            _liftOn = g.Grid; int floor = FloorOver(b.Pos, tx, tz); _liftOn = null;
            if (floor > Floor && g.Grid.Slab != null && g.Grid.Up[tx, tz] > 0) continue;      // on a floor that is cut away
            var (sx, sz) = Shown(g.Grid, tx, tz);
            // how high the ground is where nobody has looked is not for a blast to tell
            var at = new Vector3(wx, Vision.At(sx, sz) == Vision.Unseen ? 0f : StandY(g.Grid, wx, wz, floor), wz);
            float age = 1f - Util.Clamp(b.Life / b.MaxLife, 0f, 1f);
            if (b.Rubble) Breaking(at, b, age); else if (b.Fall) Falling(at, b, age); else Blast(g.Grid, at, b, age);
        }
        Rlgl.DrawRenderBatchActive(); Rlgl.EnableDepthMask();
    }

    /// Light adds up; the lines do not, or their colour would be lost to white.
    static void Glow(Vector3 at, float r, Color c, float a)
    {
        a *= Display.Calm(0.3f); if (a <= 0f) return;
        Raylib.BeginBlendMode(BlendMode.Additive); Disc(Facing(at), 0, r, Fade(c, a), 0f); Raylib.EndBlendMode();
    }

    /// A direction on a disc facing the camera.
    static Func<Vector2, Vector3> Facing(Vector3 w)
    {
        var e = ToCam; var side = Vector3.Normalize(new Vector3(e.Z, 0, -e.X)); var up = Vector3.Cross(e, side);
        return v => w + side * v.X + up * v.Y;
    }

    static void Blast(Grid g, Vector3 at, FxVolume b, float age)
    {
        float swell = Util.EaseOutQuad(MathF.Min(1f, 0.18f + age * 1.9f)), r = b.R * swell, fade = MathF.Pow(1f - age, 1.15f);
        var hot = Pal.Mix(b.Color, Color.White, 0.55f);

        // the flash: over in a tenth of a second, soft at its rim
        float flash = Util.Clamp(1f - age * 5f, 0f, 1f);
        var heart = at with { Y = at.Y + 0.35f };
        Glow(heart, b.R * 0.95f, b.Color, 0.42f * flash); Glow(heart, b.R * 0.32f, hot, 0.55f * flash);

        // the dome, by its parallels and meridians, its true radius on the floor
        const int N = 28, Rows = 4, Ribs = 12;
        Vector3 P(float turn, float lat) => at + new Vector3(MathF.Cos(turn) * MathF.Cos(lat) * r, MathF.Sin(lat) * r * 0.85f + 0.03f, MathF.Sin(turn) * MathF.Cos(lat) * r);
        for (int k = 0; k < Rows; k++)
        {
            float lat = k * MathF.PI * 0.5f / Rows; var c = Fade(k == 0 ? hot : b.Color, fade * (k == 0 ? 1f : 0.90f - 0.12f * k));
            for (int i = 0; i < N; i++) Wire.Stroke(P(i * MathF.Tau / N, lat), P((i + 1) * MathF.Tau / N, lat), k == 0 ? 4.5f : 3f, c);
        }
        for (int i = 0; i < Ribs; i++) for (int k = 0; k < Rows; k++)
            Wire.Stroke(P(i * MathF.Tau / Ribs, k * MathF.PI * 0.5f / Rows), P(i * MathF.Tau / Ribs, (k + 1) * MathF.PI * 0.5f / Rows), 2.4f, Fade(b.Color, 0.60f * fade));

        // the wave on the ground, a tile further than the blast reaches and fainter there: light, not a rule
        float front = b.R * 1.9f * Util.EaseOutQuad(age); int reach = (int)MathF.Ceiling(b.R * 2f);
        for (int dx = -reach; dx <= reach; dx++) for (int dz = -reach; dz <= reach; dz++)
        {
            int x = (int)MathF.Floor(at.X) + dx, z = (int)MathF.Floor(at.Z) + dz; if (x < 0 || x >= g.W || z < 0 || z >= g.H) continue;
            var (sx, sz) = Shown(g, x, z); if (Vision.At(sx, sz) == Vision.Unseen || g.IsRift(sx, sz)) continue;
            float d = MathF.Sqrt(dx * dx + dz * dz), near = 1f - MathF.Abs(d - front) / 0.9f;
            if (near > 0f) SurfaceQuad(g, sx, sz, 0.05f, 0.04f, Fade(b.Color, 0.42f * near * (1f - age) * (d > b.R ? 0.45f : 1f)));
        }

        // shards, thrown and falling
        float t = age * b.MaxLife;
        for (int i = 0; i < 18; i++)
        {
            float q = Hu((int)(at.X * 7f), (int)(at.Z * 7f), 40 + i), w = Hu((int)(at.X * 7f), (int)(at.Z * 7f), 70 + i), turn = (i + q) * MathF.Tau / 18f;
            var dir = new Vector3(MathF.Cos(turn), 0, MathF.Sin(turn)) * b.R * (1.0f + 1.5f * w);
            Vector3 S(float s) => at + dir * s + new Vector3(0, MathF.Max(0.02f, 0.15f + (2.6f + 3.2f * q) * s - 7.5f * s * s), 0);
            Wire.Stroke(S(MathF.Max(0f, t - 0.045f)), S(t), 2.6f + 1.4f * w, Fade(i % 3 == 0 ? hot : b.Color, MathF.Min(1f, (1f - age) * 1.8f)));
        }
    }

    /// What stood there, in pieces: the edges of the block are thrown outwards, turn over, come down and lie for a moment.
    static void Breaking(Vector3 at, FxVolume b, float age)
    {
        float t = age * b.MaxLife, tall = b.Low ? 0.42f : 0.95f, fade = MathF.Min(1f, (1f - age) * 2.6f); var hot = Pal.Mix(b.Color, Color.White, 0.5f);
        for (int i = 0; i < 16; i++)
        {
            float q = Hu((int)at.X, (int)at.Z, 130 + i), w = Hu((int)at.X, (int)at.Z, 160 + i), turn = (i + 0.6f * q) * MathF.Tau / 16f, h0 = tall * (0.15f + 0.85f * w);
            var dir = new Vector3(MathF.Cos(turn), 0, MathF.Sin(turn)); float up = 0.9f + 1.9f * q, g2 = 5.5f;
            float land = (up + MathF.Sqrt(up * up + 4f * g2 * h0)) / (2f * g2), s = MathF.Min(t, land);                     // once down it stays where it is
            var c = at + dir * (0.34f + (0.7f + 1.1f * w) * s) + new Vector3(0, MathF.Max(0.04f, h0 + up * s - g2 * s * s), 0);
            float spin = (3f + 9f * q) * s + q * 6f, len = 0.10f + 0.13f * w, lie = t >= land ? 0f : 1f;
            var along = new Vector3(MathF.Cos(spin) * -dir.Z, MathF.Sin(spin) * lie, MathF.Cos(spin) * dir.X); var across = dir * (len * 0.55f);
            var ink = Fade(t < 0.12f ? hot : b.Color, fade);
            Vector3 p0 = c - along * len, p1 = c + along * len, p2 = c + across + new Vector3(0, 0.05f * lie, 0);
            Wire.Stroke(p0, p1, 2.6f, ink); Wire.Stroke(p1, p2, 2f, ink); Wire.Stroke(p2, p0, 2f, ink);
        }
        float front = 0.45f + 0.75f * Util.EaseOutQuad(MathF.Min(1f, age * 2.2f)), px = Wire.PerPx, ring = Util.Clamp(1f - age * 2.2f, 0f, 1f);
        if (ring > 0f) Band(Flat(at, 0.05f), 0, front - 2f * px, front, px, Fade(b.Color, 0.7f * ring));
    }

    /// Whoever fell, in the outline of their side: squares for the hostiles, rings for the squad.
    static void Falling(Vector3 at, FxVolume b, float age)
    {
        float px = Wire.PerPx; int sides = b.Hostile ? 4 : 0;
        for (int i = 0; i < 6; i++)
        {
            float own = Util.Clamp(age * 1.7f - i * 0.10f, 0f, 1f); if (own >= 1f) continue;
            float h = 0.06f + i * 0.17f + own * (0.40f + 0.20f * i), r = 0.40f * (1f - 0.08f * i) * (1f + 0.45f * own), k = 1f - own * own;
            float slide = (Hu((int)at.X, (int)at.Z, 90 + i) - 0.5f) * 0.5f * own;
            Band(Flat(at + new Vector3(slide, 0, -slide), h), sides, r - 2.2f * px, r, px, Fade(b.Color, k));
        }
        float flash = Util.Clamp(1f - age * 5f, 0f, 1f);
        Glow(at with { Y = at.Y + 0.4f }, 0.6f, b.Color, 0.45f * flash);
        for (int i = 0; i < 10; i++)
        {
            float q = Hu((int)at.X, (int)at.Z, 100 + i), turn = (i + q) * MathF.Tau / 10f, t = age * b.MaxLife;
            var dir = new Vector3(MathF.Cos(turn), 0, MathF.Sin(turn)) * (0.9f + 0.9f * q);
            Vector3 S(float s) => at + dir * s + new Vector3(0, MathF.Max(0.02f, 0.45f + (1.6f + 1.6f * q) * s - 6.5f * s * s), 0);
            Wire.Stroke(S(MathF.Max(0f, t - 0.04f)), S(t), 2.4f, Fade(b.Color, MathF.Min(1f, (1f - age) * 1.6f)));
        }
    }
}
