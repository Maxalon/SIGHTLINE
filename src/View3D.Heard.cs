using System;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

public static partial class View3D
{
    /// Who was heard on the way in (src/Game.Heard.cs): a dashed circle on the floor and its words on the rim, never on a tile inside. No mast and no ring: nothing here is a place to go to.
    static Vector2 HeardRim(Game g, int x, int y, float a, Camera3D cam)
        => ToScreen(new Vector3(x + 0.5f + MathF.Cos(a) * Game.HeardWide, 0.05f, y + 0.5f + MathF.Sin(a) * Game.HeardWide), cam);

    static void DrawHeard(Game g, Camera3D cam)
    {
        if (g.Heard is not { } at || g.Phase != Phase.PlayerTurn && g.Phase != Phase.EnemyTurn) return;
        var ink = Pal.Mix(DormantInk, Pal.TxtDim, at.ago * 0.25f); float px = 1f / PixelsPerUnit(cam);
        Vector3 Map(Vector2 v) { var p = ToScreen(new Vector3(at.x + 0.5f + v.X, 0.05f, at.y + 0.5f + v.Y), cam); return new Vector3(p.X, p.Y, 0); }
        Disc(Map, 0, Game.HeardWide, Fade(ink, 0.05f), 2f);
        Band(Map, 0, Game.HeardWide - 2.4f * px, Game.HeardWide, 0.9f * px, Fade(ink, 0.9f), dash: true);
    }

    static void AskHeard(Game g, Camera3D cam, Rectangle view)
    {
        if (g.Heard is not { } at) return;
        // the highest point of the rim that is in plain view: the words stand over the circle, or inside its edge where that is under the top bar
        var rim = Enumerable.Range(0, 24).Select(i => HeardRim(g, at.x, at.y, i * MathF.PI / 12f, cam)).Where(p => InPlainView(p, view)).ToList();
        var mid = ToScreen(new Vector3(at.x + 0.5f, 0.05f, at.y + 0.5f), cam);
        if (rim.Count == 0 && !InPlainView(mid, view)) { EdgeArrow(g, new Beacon { At = new Vector2(at.x + 0.5f, at.y + 0.5f), X = at.x, Y = at.y, Label = g.HeardWho, Ink = DormantInk, Minor = true }, mid, view); return; }
        var foot = rim.Count > 0 ? rim.MinBy(p => p.Y) : mid;
        AskFlag(g.HeardWho, g.HeardWhen, foot + new Vector2(0f, -4f), foot, (at.x, at.y), DormantInk, true, _ => { });
    }
}
