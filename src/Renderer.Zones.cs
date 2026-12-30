using System;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

// Ground marks of the zones that came with rooms: the DEFEND zone.
public static partial class Renderer
{
    public static Color HoldInk(Game g) => g.HoldNow() switch
    { Game.HoldState.Taken => Pal.Foe, Game.HoldState.Contested => Pal.Suspect, Game.HoldState.Held => Pal.Good, _ => Pal.VipGold };

    /// The zone's colour is who owns it now, and so is its pattern, because red threat plates and gold
    /// objectives share the floor with it: plain while it is ours or empty, striped while both sides stand in
    /// it, cross-hatched when only they do. Its count stands on its beacon (View3D.Beacons.cs).
    static void DrawHold(Game g)
    {
        if (!g.HoldLive) return;
        var state = g.HoldNow();
        Color c = HoldInk(g);
        bool theirs = state == Game.HoldState.Taken, both = state == Game.HoldState.Contested;
        float pulse = 0.5f + 0.5f * MathF.Sin((float)Now() * (theirs ? 6f : 2.5f));
        foreach (var (x, y) in g.HoldZone)
        {
            var r = Util.TileRect(x, y);
            Raylib.DrawRectangleRec(r, Raylib.Fade(c, (theirs || both ? 0.08f : 0.12f) + 0.08f * pulse));
            // stripes run on from tile to tile: three a tile, along the tile's own diagonal
            if (theirs || both)
                for (int k = 0; k < 3; k++)
                {
                    float o = r.Width * k / 3f, T = r.Width; var ink = Raylib.Fade(c, 0.42f + 0.25f * pulse);
                    void Stripe(Vector2 a, Vector2 b) => Raylib.DrawLineEx(new Vector2(r.X, r.Y) + a, new Vector2(r.X, r.Y) + b, 3f, ink);
                    Stripe(new(0, T - o), new(T - o, 0)); if (k > 0) Stripe(new(T, T - o), new(T - o, T));
                    if (theirs) { Stripe(new(o, 0), new(T, T - o)); if (k > 0) Stripe(new(0, o), new(T - o, T)); }
                }
            // only the rim is outlined: one zone, not twenty-five boxes
            Color line = Raylib.Fade(c, 0.9f); float w = theirs || both ? 5f : 3f;
            if (!g.InHold(x, y - 1)) Raylib.DrawLineEx(new Vector2(r.X, r.Y + 2), new Vector2(r.X + r.Width, r.Y + 2), w, line);
            if (!g.InHold(x, y + 1)) Raylib.DrawLineEx(new Vector2(r.X, r.Y + r.Height - 2), new Vector2(r.X + r.Width, r.Y + r.Height - 2), w, line);
            if (!g.InHold(x - 1, y)) Raylib.DrawLineEx(new Vector2(r.X + 2, r.Y), new Vector2(r.X + 2, r.Y + r.Height), w, line);
            if (!g.InHold(x + 1, y)) Raylib.DrawLineEx(new Vector2(r.X + r.Width - 2, r.Y), new Vector2(r.X + r.Width - 2, r.Y + r.Height), w, line);
        }
    }

    /// The ward around the finale's boss while its relays stand, and around a mid-boss that makes its stand, once a soldier can see it.
    static void DrawWard(Game g)
    {
        if (g.Enemies.Find(g.Warded) is not { Alive: true } boss || !Vision.Shows(boss)) return;
        var c = Util.TileCenter(boss.X, boss.Y); float t = (float)Now(), r = Cfg.Tile * 0.62f;
        // failing: the ring comes apart, short pieces flickering out of step
        bool fails = g.WardFailing; float arc = fails ? 20 : 42;
        Raylib.DrawCircleV(c, r, Raylib.Fade(Pal.Suspect, fails ? 0.05f : 0.14f));
        for (int k = 0; k < 6; k++)
        {
            float o = fails ? 3f * MathF.Sin(t * 5f + k * 2.4f) : 0f, a = fails ? 0.55f + 0.40f * MathF.Sin(t * 9f + k * 1.7f) : 0.9f;
            Raylib.DrawRing(c, r - 2 + o, r + 2 + o, k * 60 + t * 40, k * 60 + arc + t * 40, 10, Raylib.Fade(Pal.Suspect, a));
        }
    }
}
