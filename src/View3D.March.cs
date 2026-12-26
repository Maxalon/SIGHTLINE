using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// What an order to march looks like (Game.March.cs): the way, a ring where each turn ends, and the turn's number on it.
public static partial class View3D
{
    /// What the mission wants fetched or worked at: the things a march stops beside.
    public static IEnumerable<(int x, int y, string what)> Wanted(Game g) =>
        Beacons(g).Where(b => b.Label != "EVAC" && b.Label != "HOLD" && b.Note?.StartsWith("CUT") != true).Select(b => (b.X, b.Y, b.Label));

    static Vector3 MarchAt(Game g, int x, int y) => new(Wx(x) + 0.5f, GroundY(g.Grid, x, y) + 0.08f, y + 0.5f);

    /// Inside BeginMode3D. What is on another floor is faint and shows through.
    static void DrawMarch(Game g)
    {
        if (g.MarchDrawn is not { } plan) return;
        bool pointed = plan == g.MarchPointed; var ink = Pal.Mix(Pal.Friend, Color.White, 0.45f);
        foreach (bool here in new[] { false, true })
        {
            if (!here) { Rlgl.DrawRenderBatchActive(); Rlgl.DisableDepthTest(); }
            foreach (var l in plan.Legs)
            {
                var at = (x: l.U.X, y: l.U.Y); var prev = MarchAt(g, at.x, at.y);
                for (int i = 0; i < l.Path.Count; i++)
                {
                    var t = l.Path[i]; var p = MarchAt(g, t.x, t.y); bool on = g.Grid.FloorAt(t.x) == Floor;
                    if (on == here)
                    {
                        Wire.Stroke(Vector3.Lerp(prev, p, 0.12f), Vector3.Lerp(prev, p, 0.88f), on ? 2.6f : 1.8f, Fade(ink, (pointed ? 0.9f : 0.5f) * (on ? 1f : 0.4f)));
                        if (l.Ends.Contains(i)) Ring3(p, i == l.Path.Count - 1 ? 0.34f : 0.24f, on ? 3f : 2f, Fade(ink, (pointed ? 1f : 0.65f) * (on ? 1f : 0.45f)));
                    }
                    prev = p;
                }
            }
            if (!here) { Rlgl.DrawRenderBatchActive(); Rlgl.EnableDepthTest(); }
        }
    }

    static void Ring3(Vector3 c, float r, float w, Color ink)
    {
        const int n = 16; Vector3 P(int i) { float a = i * MathF.Tau / n; return new(c.X + MathF.Cos(a) * r, c.Y, c.Z + MathF.Sin(a) * r); }
        for (int i = 0; i < n; i++) Wire.Stroke(P(i), P(i + 1), w, ink);
    }

    /// The numbers, on the way of whoever takes longest: a squad arrives together.
    static void DrawMarchTurns(Game g, Camera3D cam)
    {
        if (!g.IsPlayerInteractive() || g.MarchDrawn is not { Legs.Count: > 0 } plan) return;
        var l = plan.Legs.OrderByDescending(q => q.Ends.Count).First(); var ink = Pal.Mix(Pal.Friend, Color.White, 0.45f);
        for (int i = 0; i < l.Ends.Count; i++)
        {
            if (l.Ends[i] < 0) continue;
            var t = l.Path[l.Ends[i]]; if ((t.x, t.y) == (g.HoverX, g.HoverY)) continue;         // the line at the pointer has the number
            var c = ToScreen(MarchAt(g, t.x, t.y), cam); string n = $"{i + 1}"; var m = Cfg.Measure(n, 13, 1f);
            bool on = g.Grid.FloorAt(t.x) == Floor;
            Cfg.Text(n, new Vector2(MathF.Round(c.X - m.X / 2), MathF.Round(c.Y - m.Y / 2)), 13, 1f, Fade(ink, on ? 1f : 0.5f));
        }
    }
}

public static partial class Hud
{
    public static Rectangle SquadChip;

    /// WHOLE SQUAD, under the soldiers it stands for.
    static void DrawSquadChip(Game g)
    {
        SquadChip = default;
        if (!g.MarchOpen || !Game.BigBoard && g.Grid.Slab == null || RosterChips.Count < 2) return;
        float y = 0; foreach (var c in RosterChips) y = MathF.Max(y, c.rect.Y + c.rect.Height);
        var r = new Rectangle(8, y + 8, 132, 28); bool on = g.SquadPicked, hot = Raylib.CheckCollisionPointRec(Mouse(), r);
        Cards.Add(r); if (g.IsPlayerInteractive()) SquadChip = r;
        Raylib.DrawRectangleRounded(r, 0.2f, 6, on ? Pal.RGBA(26, 36, 48) : Pal.Panel);
        Raylib.DrawRectangleLinesEx(r, 1.5f, on ? Pal.Accent : hot ? Pal.Friend : Pal.PanelBd);
        Cfg.Text(on ? "CLICK WHERE TO" : "WHOLE SQUAD", new Vector2(r.X + 9, r.Y + 8), 12, 1f, on ? Pal.Accent : Pal.Txt);
        if (!on) Cfg.Text("I", new Vector2(r.X + r.Width - 14, r.Y + 8), 12, 1f, Pal.TxtDim);
    }

    /// Why the march stopped, or that it has arrived: under the top bar until the turn is over.
    static void DrawMarchNote(Game g)
    {
        if (g.MarchNote is not { } s || g.Phase != Phase.PlayerTurn) return;
        float w = Cfg.Measure(s, 14, 1f).X + 28; var ink = g.MarchNoteBad ? Pal.Suspect : Pal.Friend;
        var r = new Rectangle(MathF.Round((Cfg.ScreenW - w) / 2), Cfg.HudTopInset + 6, w, 26);
        Cards.Add(r);
        Raylib.DrawRectangleRec(r, Pal.RGBA(7, 11, 16, 235)); Raylib.DrawRectangleLinesEx(r, 1.5f, Raylib.Fade(ink, 0.8f));
        Cfg.Text(s, new Vector2(r.X + 14, r.Y + 6), 14, 1f, ink);
    }
}
