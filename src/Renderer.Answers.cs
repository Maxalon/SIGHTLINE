using System;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

// The ground marks of the answer pods (src/Game.Answers.cs). Each says which of its rules holds right now, and
// goes when the rule does. Nothing is drawn from a hostile that is not on the picture; a lock is drawn on the
// soldier it is on, and its line only when the sniper can be seen.
public static partial class Renderer
{
    static void DrawAnswers(Game g)
    {
        if (!Answers.On) return;
        float t = (float)Now(), pulse = 0.6f + 0.4f * MathF.Sin(t * 4f);
        bool pack = false;
        foreach (var e in g.Enemies)
        {
            if (!e.Alive || e.Answer == AnswerKind.None || !Vision.Shows(e)) continue;
            pack |= e.Answer == AnswerKind.Pack && e.Active;
            if (e.Answer == AnswerKind.Wall && e.HasShieldArc && Game.Able(e))
                foreach (var m in g.Enemies)
                {
                    if (m == e || !m.Alive || m.PodId != e.PodId || !Vision.Shows(m) || !g.Grid.Near(e.X, e.Y, m.X, m.Y, Game.WallReach)) continue;
                    Joined(g, e.X, e.Y, m.X, m.Y, (a, b) => Raylib.DrawLineEx(a, b, 3f, Raylib.Fade(Pal.Foe, 0.55f)));
                    // the covered side: a bar in front of the one who shelters, facing where the shield faces
                    OnSpot(g, m.X, m.Y, c =>
                    {
                        var f = new Vector2(e.ShieldDx, e.ShieldDy); var side = new Vector2(-f.Y, f.X); float h = Cfg.Tile * 0.42f;
                        Raylib.DrawLineEx(c + f * h - side * h, c + f * h + side * h, 5f, Raylib.Fade(Pal.Foe, 0.85f));
                    });
                }
            if (e.Answer == AnswerKind.Aid && g.KeeperOf(e) is { } medic && Vision.Shows(medic))
                Joined(g, medic.X, medic.Y, e.X, e.Y, (a, b) => DashedLine(a, b, 2.4f, Raylib.Fade(Pal.Suspect, 0.8f), (t * 24f) % 12f, 6f, 6f));
        }
        foreach (var p in g.Players)
        {
            if (!p.Alive || p.Downed || p.IsVip || p.CarriedBy != null) continue;
            if (pack && g.Alone(p, p.X, p.Y))
                OnSpot(g, p.X, p.Y, c => { for (int i = 0; i < 8; i++) Raylib.DrawRing(c, Cfg.Tile * 0.64f, Cfg.Tile * 0.71f, i * 45f + t * 20f, i * 45f + 24f + t * 20f, 4, Raylib.Fade(Pal.Foe, 0.8f)); });
            foreach (var e in g.Enemies)
            {
                if (e.LockOn != p || !g.LockHolds(e, p)) continue;
                OnSpot(g, p.X, p.Y, c =>
                {
                    float r = Cfg.Tile * 0.56f;
                    Raylib.DrawRing(c, r - 2f, r + 1.5f, 0, 360, 32, Raylib.Fade(Pal.Foe, 0.5f + 0.4f * pulse));
                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        Raylib.DrawLineEx(c + new Vector2(dx, dy) * (r - 7f), c + new Vector2(dx, dy) * (r + 8f), 3f, Raylib.Fade(Pal.Foe, 0.95f));
                });
                if (Vision.Shows(e)) Joined(g, e.X, e.Y, p.X, p.Y, (a, b) => Raylib.DrawLineEx(a, b, 2f, Raylib.Fade(Pal.Foe, 0.35f + 0.35f * pulse)));
            }
        }
    }

    static void OnSpot(Game g, int x, int y, Action<Vector2> draw) => OnPages(g, f => { if (!Util.OnSheet && g.Grid.Slab == null || f == Atlas.Floor(x)) draw(ElevCenter(g, x, y)); });
}
