using System;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

// Ground marks of the zones that came with rooms: the DEFEND zone.
public static partial class Renderer
{
    /// The zone's colour is who owns it now; the bars along its south edge are what is left of the ground.
    static void DrawHold(Game g)
    {
        if (!g.HoldLive) return;
        var state = g.HoldNow();
        Color c = state switch { Game.HoldState.Taken => Pal.Foe, Game.HoldState.Contested => Pal.Suspect, Game.HoldState.Held => Pal.Good, _ => Pal.Accent };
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
        int minY = g.HoldZone.Min(t => t.y); float cx = Util.TileCenter(g.MainSite.Seat.x, minY).X, cy = Util.TileCenter(0, minY).Y;
        string label = $"HOLD {g.HeldRounds}/{Game.HoldNeed}"; float w = Cfg.Measure(label, 14, 1f).X;
        Raylib.DrawRectangleRounded(new Rectangle(cx - w / 2 - 8, cy - 11, w + 16, 22), 0.5f, 8, Pal.RGBA(9, 13, 18, 210));
        Cfg.Text(label, new Vector2((int)(cx - w / 2), (int)(cy - 7)), 14, 1f, c);
    }

    /// The ward around the finale's boss while its relays stand, once a soldier can see it.
    static void DrawWard(Game g)
    {
        if (!g.RelayStage || g.Hvt == null || !g.Hvt.Alive || !Vision.Shows(g.Hvt)) return;
        var c = Util.TileCenter(g.Hvt.X, g.Hvt.Y); float t = (float)Now(), r = Cfg.Tile * 0.62f;
        Raylib.DrawCircleV(c, r, Raylib.Fade(Pal.Suspect, 0.14f));
        for (int k = 0; k < 6; k++) Raylib.DrawRing(c, r - 2, r + 2, k * 60 + t * 40, k * 60 + 42 + t * 40, 10, Raylib.Fade(Pal.Suspect, 0.9f));
        float w = Cfg.Measure("WARDED", 12, 1f).X;
        Cfg.Text("WARDED", new Vector2((int)(c.X - w / 2), (int)(c.Y + r + 12)), 12, 1f, Pal.Suspect);
    }
}
