using System;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

// THE EDGE (docs/TOWER.md sections 2 and 11): what says, before anything happens, where a shove is the end.
public static partial class View3D
{
    public static bool EdgeTidy = true;           // off only for the self-test
    static int StripedFeet;                       // harness read: stripes drawn under somebody
    /// Hazard stripes along every edge with more than one floor under it, on the tile somebody can be pushed from, and arrows over the edge. The pattern says it
    /// without the colour.
    static void DrawLedges(Game g)
    {
        if (!Atlas.Tall) return;
        foreach (var (x, y, dx, dy) in g.Ledges(Floor))
        {
            float h = GroundY(g.Grid, x, y) + 0.05f; var c = Pal.Suspect;
            // a: along the gap, b: toward it
            Vector3 P(float a, float b) => new(Wx(x) + 0.5f + dx * b + Math.Abs(dy) * a, h, y + 0.5f + dy * b + Math.Abs(dx) * a);
            Wire.Stroke(P(-0.5f, 0.48f), P(0.5f, 0.48f), 4f, c);
            // somebody visible stands here: the edge and its arrow stay, the stripes would run through their feet
            bool stood = EdgeTidy && g.UnitAt(x, y) is { } u && (u.Team == Team.Player || Vision.Shows(u)); float out_ = stood ? 0.16f : 0f;
            if (!stood && g.SeenUnitAt(x, y) != null) StripedFeet++;
            if (!stood) Wire.Stroke(P(-0.5f, 0.24f), P(0.5f, 0.24f), 1.5f, c);
            if (!stood) for (int i = 0; i < 4; i++) { float a = -0.5f + i * 0.25f; Wire.Stroke(P(a, 0.24f), P(a + 0.22f, 0.48f), 3.5f, c); }
            Wire.Stroke(P(-0.14f, 0.60f + out_), P(0f, 0.76f + out_), 2.5f, c); Wire.Stroke(P(0.14f, 0.60f + out_), P(0f, 0.76f + out_), 2.5f, c);
        }
    }
}
