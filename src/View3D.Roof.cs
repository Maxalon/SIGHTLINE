using System;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

// THE EDGE OF THE FINALE'S ROOF (docs/TOWER.md section 11): what says, before anything happens, where a shove is the end.
public static partial class View3D
{
    /// Hazard stripes along every gap of the parapet, on the tile somebody can be pushed from, and arrows over the edge. The pattern says it
    /// without the colour.
    static void DrawLedges(Game g)
    {
        if (!Atlas.Tall || Floor != Atlas.Top) return;
        foreach (var (x, y, dx, dy) in g.Ledges())
        {
            float h = GroundY(g.Grid, x, y) + 0.05f; var c = Pal.Suspect;
            // a: along the gap, b: toward it
            Vector3 P(float a, float b) => new(Wx(x) + 0.5f + dx * b + Math.Abs(dy) * a, h, y + 0.5f + dy * b + Math.Abs(dx) * a);
            Wire.Stroke(P(-0.5f, 0.48f), P(0.5f, 0.48f), 4f, c);
            Wire.Stroke(P(-0.5f, 0.24f), P(0.5f, 0.24f), 1.5f, c);
            for (int i = 0; i < 4; i++) { float a = -0.5f + i * 0.25f; Wire.Stroke(P(a, 0.24f), P(a + 0.22f, 0.48f), 3.5f, c); }
            Wire.Stroke(P(-0.14f, 0.60f), P(0f, 0.76f), 2.5f, c); Wire.Stroke(P(0.14f, 0.60f), P(0f, 0.76f), 2.5f, c);
        }
    }
}
