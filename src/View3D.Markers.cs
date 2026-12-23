using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

public static partial class View3D
{
    /// A flat ring with a real hole. Raylib has no 3D annulus, and a smaller transparent disc drawn on
    /// top of a disc does not cut one: a see-through marker built that way is a solid blob.
    /// `sides` makes it a circle (24+), a square turned on its corner (4) or a hexagon (6).
    static void Annulus(Vector3 c, float r0, float r1, int sides, float turnDeg, Color col)
    {
        float step = MathF.PI * 2f / sides, t = turnDeg * MathF.PI / 180f;
        for (int i = 0; i < sides; i++)
        {
            float a = t + i * step, b = a + step;
            var u = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var v = new Vector3(MathF.Cos(b), 0, MathF.Sin(b));
            Quad(c + u * r0, c + u * r1, c + v * r1, c + v * r0, col);
        }
    }
}
