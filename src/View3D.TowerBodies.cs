using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

// THE LIVE WIRE OF A DOORMAN (docs/TOWER.md §9), wherever the squad knows of one: a barbed line across the way at both ends,
// its price on a sign under the floor chip, and the way in red on the section. Everything here asks Game.WiresKnown, which is
// what the squad has seen, never the doorman himself.
public static partial class View3D
{
    /// Does the chip of a way on this floor belong to a wired one? A stair's chip is at its foot, the wire at its head.
    static bool WireAt(Game g, int x, int y, bool up)
    {
        if (!up) return g.WiresKnown.Any(w => (w.x, w.y) == (x, y));
        var s = g.MainSite.Floors.ElementAt(Floor); var head = (x, y) == (s.Low.x, s.Low.y) ? (s.High.x, s.High.y) : (x, y);
        return g.WiresKnown.Any(w => (w.ox, w.oy) == head);
    }

    static void WireSign(Vector2 top)
    {
        string s = $"LIVE -{Game.WireDmg}"; float w = Cfg.Measure(s, 13, 1f).X + 12f; var r = new Rectangle(MathF.Round(top.X - w / 2), MathF.Round(top.Y), w, 17f);
        Raylib.DrawRectangleRec(r, Pal.Foe); Cfg.Text(s, new Vector2(r.X + 6f, r.Y + 2f), 13, 1f, Pal.Bg);
    }

    /// A line of barbs over the tile, at knee and at hip height, on whichever end is on the floor in view.
    static void DrawWires(Game g)
    {
        if (!Atlas.Tall) return;
        foreach (var w in g.WiresKnown)
            foreach (var (x, y) in new[] { (w.x, w.y), (w.ox, w.oy) })
            {
                if (g.Grid.FloorAt(x) != Floor) continue;
                float h = GroundY(g.Grid, x, y);
                Vector3 P(float a, float b, float up) => new(Wx(x) + 0.5f + a, h + up, y + 0.5f + b);
                for (int k = 0; k < 2; k++)
                {
                    float up = 0.16f + 0.22f * k, s = k == 0 ? 1f : -1f; const int N = 7;
                    Wire.Stroke(P(-0.44f, -0.44f * s, up), P(0.44f, 0.44f * s, up), 2.5f, Pal.Foe);
                    for (int i = 1; i < N; i++)
                    {
                        float t = -0.44f + 0.88f * i / N;
                        Wire.Stroke(P(t - 0.05f, t * s + 0.05f * s, up - 0.05f), P(t + 0.05f, t * s - 0.05f * s, up + 0.05f), 2f, Pal.Foe);
                    }
                }
                Corners(g.Grid, x, y, 0.06f, 0.03f, 0.30f, 3f, Pal.Foe);
            }
    }

    static void DrawSectionWires(Game g, List<Mission.Site> floors, Func<float, float, float> u, Func<int, float> row)
    {
        foreach (var w in g.WiresKnown)
        {
            int f = g.Grid.FloorAt(w.ox); var s = floors[f]; float ya = row(f), yb = row(f + 1); Vector2 a, b;
            if ((w.ox, w.oy) == (s.High.x, s.High.y))
            {
                int off = floors[0].X - s.X;
                a = new(u(s.Low.x + off + 0.5f - s.Dir.x * 0.5f, s.Low.y + 0.5f), ya); b = new(u(s.High.x + off + 0.5f + s.Dir.x * 0.5f, s.High.y + 0.5f), yb + 2);
            }
            else { float x = u(Atlas.X(w.ox) + 0.5f, w.oy + 0.5f); a = new(x, ya); b = new(x, yb + 2); }
            Raylib.DrawLineEx(a, b, 3f, Pal.Foe);
            // a cross on it: the colour alone does not carry it
            var m = (a + b) * 0.5f; Raylib.DrawCircleV(m, 6.5f, Pal.Bg);
            for (int k = -1; k <= 1; k += 2) Raylib.DrawLineEx(m + new Vector2(-4.5f, -4.5f * k), m + new Vector2(4.5f, 4.5f * k), 2.5f, Pal.Foe);
            // and what it is, by its foot, under the marks for people and tasks, on the side with more room
            const string word = "WIRE"; var q = SectionRow(f); float tw = Cfg.Measure(word, 12, 1f).X + 6f;
            var tag = new Rectangle(m.X > q.X + q.Width * 0.55f ? m.X - 7f - tw : m.X + 7f, q.Y + q.Height - 15f, tw, 13f); Raylib.DrawRectangleRec(tag, Fade(Pal.Bg, 0.94f)); Cfg.Text(word, new Vector2(tag.X + 3f, tag.Y + 1f), 12, 1f, Pal.Foe);
        }
    }
}
