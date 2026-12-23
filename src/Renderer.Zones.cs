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

    /// The zone's colour is who owns it now. Its count stands on its beacon (View3D.Beacons.cs).
    static void DrawHold(Game g)
    {
        if (!g.HoldLive) return;
        var state = g.HoldNow();
        Color c = HoldInk(g);
        float pulse = 0.5f + 0.5f * MathF.Sin((float)Now() * (state == Game.HoldState.Taken ? 6f : 2.5f));
        foreach (var (x, y) in g.HoldZone)
        {
            var r = Util.TileRect(x, y);
            Raylib.DrawRectangleRec(r, Raylib.Fade(c, 0.12f + 0.08f * pulse));
            // only the rim is outlined: one zone, not twenty-five boxes
            Color line = Raylib.Fade(c, 0.85f);
            if (!g.InHold(x, y - 1)) Raylib.DrawLineEx(new Vector2(r.X, r.Y + 2), new Vector2(r.X + r.Width, r.Y + 2), 3f, line);
            if (!g.InHold(x, y + 1)) Raylib.DrawLineEx(new Vector2(r.X, r.Y + r.Height - 2), new Vector2(r.X + r.Width, r.Y + r.Height - 2), 3f, line);
            if (!g.InHold(x - 1, y)) Raylib.DrawLineEx(new Vector2(r.X + 2, r.Y), new Vector2(r.X + 2, r.Y + r.Height), 3f, line);
            if (!g.InHold(x + 1, y)) Raylib.DrawLineEx(new Vector2(r.X + r.Width - 2, r.Y), new Vector2(r.X + r.Width - 2, r.Y + r.Height), 3f, line);
        }
    }

    /// The ward around the finale's boss while its relays stand, once a soldier can see it.
    static void DrawWard(Game g)
    {
        if (!g.RelayStage || g.Hvt == null || !g.Hvt.Alive || !Vision.Shows(g.Hvt)) return;
        var c = Util.TileCenter(g.Hvt.X, g.Hvt.Y); float t = (float)Now(), r = Cfg.Tile * 0.62f;
        Raylib.DrawCircleV(c, r, Raylib.Fade(Pal.Suspect, 0.14f));
        for (int k = 0; k < 6; k++) Raylib.DrawRing(c, r - 2, r + 2, k * 60 + t * 40, k * 60 + 42 + t * 40, 10, Raylib.Fade(Pal.Suspect, 0.9f));
    }
}
