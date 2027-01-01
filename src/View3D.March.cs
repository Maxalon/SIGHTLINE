using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// What an order to march looks like (Game.March.cs): the way, a ring where each turn ends, and the turn's number on it.
public static partial class View3D
{
    /// What the mission wants fetched or worked at: the things a march stops beside. A relay that is cut, or burns only later, is a small mark and no work for anybody; the last mission's SUPPLIES wait until somebody is sent.
    public static IEnumerable<(int x, int y, string what)> Wanted(Game g) =>
        Beacons(g).Where(b => b.Label != "EVAC" && b.Label != "HOLD" && (!b.Minor || b.Label == "INTEL")).Select(b => (b.X, b.Y, b.Label));

    /// Where such a thing stands in the picture, its mark over it included.
    public static Rectangle PlaceBox(Game g, int x, int y) { var c = ToScreen(MarchAt(g, x, y), g.Cam3D); float r = PixelsPerUnit(g.Cam3D) * 0.5f; return new(c.X - r, c.Y - 2f * r, 2f * r, 3f * r); }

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

    /// Where [E] would lay the body somebody carries: a frame on the ground with the cross of the verb in it.
    static void DrawLay(Game g)
    {
        if (g.LayMark is not { } m || g.Grid.FloorAt(m.x) != Floor) return;
        var ink = m.trouble == null ? Pal.Good : Pal.Suspect; var c = MarchAt(g, m.x, m.y); const float r = 0.36f, a = 0.17f;
        SurfaceQuad(g.Grid, m.x, m.y, 0.045f, 0.12f, Fade(ink, 0.14f));
        for (int i = 0; i < 4; i++)
        {
            float s = i < 2 ? -r : r; bool flat = i % 2 == 0;                          // four broken sides
            Vector3 p = c + (flat ? new Vector3(-r, 0, s) : new Vector3(s, 0, -r)), q = c + (flat ? new Vector3(r, 0, s) : new Vector3(s, 0, r));
            for (float k = 0f; k < 0.99f; k += 0.4f) Wire.Stroke(Vector3.Lerp(p, q, k), Vector3.Lerp(p, q, k + 0.2f), 2.2f, ink);
        }
        Wire.Stroke(c - new Vector3(a, 0, 0), c + new Vector3(a, 0, 0), 3.2f, ink); Wire.Stroke(c - new Vector3(0, 0, a), c + new Vector3(0, 0, a), 3.2f, ink);
    }
    static void DrawLayWord(Game g, Camera3D cam)
    {
        if (g.LayMark is not { } m || g.Grid.FloorAt(m.x) != Floor) return;
        var p = ToScreen(MarchAt(g, m.x, m.y), cam); float d = PixelsPerUnit(cam) * 0.4f;
        string s = "[E] SETS DOWN" + (m.trouble == null ? "" : ", " + m.trouble); float half = PillSize(s).X * 0.5f + d * 1.3f;      // close to the mark or not at all: the mark says the same
        AskPill(Say.Flag, null, s, m.trouble == null ? Pal.Good : Pal.Suspect, true, false, null, 0, new Vector2(p.X, p.Y + d), new Vector2(p.X, p.Y - d - 18f), new Vector2(p.X - half, p.Y - 9f), new Vector2(p.X + half, p.Y - 9f));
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
    static Rectangle _marchNote;            // where the note lies: no card is laid over it
    static Vector2 UnderNote(Vector2 p, float w, float h) => _marchNoteEnd > 0f && Raylib.CheckCollisionRecs(_marchNote, new Rectangle(p.X, p.Y, w, h)) ? p with { Y = _marchNoteEnd + 6f } : p;
    static float _marchNoteEnd;              // the line under the note, 0 without one: a banner starts there

    /// WHOLE SQUAD, under the soldiers it stands for.
    static void DrawSquadChip(Game g)
    {
        SquadChip = default;
        if (!g.MarchOpen || !Game.BigBoard && g.Grid.Slab == null || RosterChips.Count < 2) return;
        float y = 0; foreach (var c in RosterChips) y = MathF.Max(y, c.rect.Y + c.rect.Height);
        var r = new Rectangle(8, y + 8, 132, 28); bool on = g.SquadPicked, hot = Raylib.CheckCollisionPointRec(Mouse(), r);
        Panel(r); if (g.IsPlayerInteractive()) SquadChip = r;
        Raylib.DrawRectangleRounded(r, 0.2f, 6, on ? Pal.RGBA(26, 36, 48) : Pal.Panel);
        Raylib.DrawRectangleLinesEx(r, 1.5f, on ? Pal.Accent : hot ? Pal.Friend : Pal.PanelBd);
        Cfg.Text(on ? "CLICK WHERE TO" : g.StayTag ?? "WHOLE SQUAD", new Vector2(r.X + 9, r.Y + 8), 12, 1f, on || g.StayTag != null ? Pal.Accent : Pal.Txt);
        if (!on) { Cfg.Text("I", new Vector2(r.X + r.Width - 14, r.Y + 8), 12, 1f, Pal.TxtDim); return; }
        string how = g.StayHow ?? "CLICK A SOLDIER'S CARD TO LEAVE THEM HERE"; var by = new Rectangle(r.X + r.Width + 8, r.Y + 2, Cfg.Measure(how, 12, 1f).X + 18, 24);       // beside it, not in the way of a click
        Cards.Add(by); Raylib.DrawRectangleRec(by, Pal.RGBA(7, 11, 16, 220)); Cfg.Text(how, new Vector2(by.X + 9, by.Y + 6), 12, 1f, Pal.Txt);
    }

    /// Why the march stopped, or that it has arrived: under the top bar until the turn is over.
    static void DrawMarchNote(Game g)
    {
        _marchNoteEnd = 0f;
        if (g.MarchNote is not { } s || g.Phase != Phase.PlayerTurn) return;
        // too long for the room between the squad's cards and the section: two lines, broken between two sentences
        int cut = -1; if (Cfg.Measure(s, 14, 1f).X > Cfg.ScreenW - 440) for (int i = s.IndexOf(". "); i >= 0; i = s.IndexOf(". ", i + 1)) if (cut < 0 || Math.Abs(i - s.Length / 2) < Math.Abs(cut - s.Length / 2)) cut = i;
        string[] rows = cut < 0 ? new[] { s } : new[] { s[..cut], s[(cut + 2)..].TrimStart() };
        float w = MathF.Max(Cfg.Measure(rows[0], 14, 1f).X, Cfg.Measure(rows[^1], 14, 1f).X) + 28; var ink = g.AsksOfStrike ? Pal.Foe : g.MarchNoteBad ? Pal.Suspect : Pal.Friend;
        var r = new Rectangle(MathF.Round((Cfg.ScreenW - w) / 2), Cfg.HudTopInset + 6, w, 8 + 18 * rows.Length);
        Cards.Add(_marchNote = r); _marchNoteEnd = r.Y + r.Height;
        Raylib.DrawRectangleRec(r, Pal.RGBA(7, 11, 16, 235)); Raylib.DrawRectangleLinesEx(r, 1.5f, Raylib.Fade(ink, 0.8f));
        for (int i = 0; i < rows.Length; i++) Cfg.Text(rows[i], new Vector2(r.X + 14, r.Y + 6 + 18 * i), 14, 1f, ink);
    }
}
