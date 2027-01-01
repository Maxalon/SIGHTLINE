using System;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

// WHAT THE END OF A FIGHT DOES TO THE PROJECTION (Game.EndMoment.cs has the clock).
//   Won      light runs out over the board from the body, or from the place the mission was about.
//   Finale   the mind behind the jamming is dead: where the light passes the whole field is scanned, for the first time, and whatever the Legion
//            still ran there goes out like a lamp. The view draws back until all of it is in the picture.
//   Lost     the squad WAS the scan. With the last of them the picture goes dark from its edges inwards, down to the tile they fell on.
public static partial class View3D
{
    static float _endFar;
    static (float zoom, Vector2 pan) _endShot;

    static float EndDist(Game.EndMoment e, int x, int y) => Vector2.Distance(new(Atlas.X(x), y), new(Atlas.X(e.X), e.Y));

    /// The light that is left round the last body.
    static float EndRadius(Game.EndMoment e)
    {
        float p = Util.Clamp((e.T - e.WaveAt) / 2.0f, 0f, 1f);
        return e.T > e.Length - 0.9f ? -1f : Util.Lerp(_endFar + 1f, 1.1f, 1f - (1f - p) * (1f - p));
    }

    public static void EndFrame(Game g, Game.EndMoment e, float dt)
    {
        var gr = g.Grid;
        EndGlance();
        if (e.T <= dt * 1.5f || _endFar <= 0f)
        {
            _endFar = 1f;
            for (int x = 0; x < gr.AW; x++) for (int y = 0; y < gr.H; y++) if (gr.InBounds(x, y) && Vision.At(x, y) != Vision.Unseen) _endFar = MathF.Max(_endFar, EndDist(e, x, y));
            _seen.Clear(); _shotFrom.Clear();
            if (TopFloor > 0) Floor = Util.Clamp(gr.FloorAt(e.X), 0, TopFloor);
            _endShot = EndShot(g, e);
        }
        // the camera: the place and who is left standing first; a finale then draws back over the whole field
        bool back = e.Kind == Game.EndKind.Finale && e.T > e.WaveAt + 0.3f;
        float zoom = back ? 1f : _endShot.zoom, k = 1f - MathF.Exp(-dt * (back ? 1.7f : 3.2f));
        var pan = back ? Vector2.Zero : _endShot.pan;
        Zoom = Util.Lerp(Zoom, zoom, k); Pan = Vector2.Lerp(Pan, pan, k); if (back) ClampPan(gr);      // a place at the edge is drawn up from under the word: past what a drag may do

        if (e.Kind == Game.EndKind.Finale)
        {
            if (e.T < e.WaveAt) return;
            for (int x = 0; x < gr.AW; x++) for (int y = 0; y < gr.H; y++) if (gr.InBounds(x, y) && EndDist(e, x, y) <= e.Wave) Vision.EndTile(x, y, true);
            foreach (var h in g.Enemies)
                if (h.Alive && !Vision.Gone.Contains(h) && EndDist(e, h.X, h.Y) <= e.Wave) { Vision.Gone.Add(h); g.Fx.Fall(h.Pos, Pal.Foe, true); g.Fx.Burst(h.Pos, Pal.Foe, 14, 190f, 0.7f, 3f, true); }
        }
        else if (e.Dark)
        {
            float r = EndRadius(e); Vision.Contacts.Clear();
            for (int x = 0; x < gr.AW; x++) for (int y = 0; y < gr.H; y++) if (gr.InBounds(x, y) && EndDist(e, x, y) > r) Vision.EndTile(x, y, false);
        }
    }

    /// The picture a fight ends on: the place, and round it those of the squad who still stand, as near as they fit above the word. On the body alone it was an
    /// empty corner of the board whenever the last one fell at the edge. Lost, it is the place alone: where the last of them lies.
    static (float zoom, Vector2 pan) EndShot(Game g, Game.EndMoment e)
    {
        var gr = g.Grid; var (zoom0, pan0) = (Zoom, Pan); float near = MathF.Max(Zoom, 1.45f);
        Vector2 On(int x, int y) => new(Atlas.X(x) + 0.5f - gr.W * 0.5f, y + 0.5f - gr.H * 0.5f);
        var all = new System.Collections.Generic.List<(int x, int y)> { (e.X, e.Y) };
        if (e.Won) foreach (var p in g.Players) if (p.Alive && !g.Aboard.Contains(p) && Atlas.Floor(p.X) == Atlas.Floor(e.X)) all.Add((p.X, p.Y));
        if (all.Count == 1) return (near, On(e.X, e.Y));
        var room = EndRoom;
        try
        {
            for (float z = near; ; z = MathF.Max(1f, z - 0.05f))
            {
                Zoom = z; Pan = On(e.X, e.Y); var cam = g.Cam3D; Vector2 lo = new(1e9f), hi = new(-1e9f);
                foreach (var (x, y) in all) { var c = ToScreen(TileWorld(x, y, GroundY(gr, x, y)), cam); lo = Vector2.Min(lo, c - new Vector2(0, PixelsPerUnit(cam) * 0.9f)); hi = Vector2.Max(hi, c); }      // the plate stands above its tile
                bool fits = hi.X - lo.X <= room.Width && hi.Y - lo.Y <= room.Height; if (!fits && z > 1f) continue;
                Pan += PanFor(new Vector2(room.X + room.Width * 0.5f, room.Y + room.Height * 0.5f) - (lo + hi) * 0.5f, PixelsPerUnit(cam)); return (z, Pan);
            }
        }
        finally { (Zoom, Pan) = (zoom0, pan0); }
    }
    /// The part of the picture that is free of the two dark bands and of the word.
    static Rectangle EndRoom => new(70f, Cfg.HudTopInset + 20f, Cfg.ScreenW - 140f, Cfg.ScreenH * 0.60f - Cfg.HudTopInset - 20f);

    public static void EndOver() { _endFar = 0f; Vision.Gone.Clear(); }

    /// In the 3D pass: the front of the light, or the edge of the dark.
    static void DrawEndWave(Game g)
    {
        if (g.Ending is not { } e || e.T < e.WaveAt) return;
        var gr = g.Grid; bool dark = !e.Won; var ink = dark ? Pal.Foe : e.Kind == Game.EndKind.Won ? Pal.Friend : Pal.Mix(Pal.Friend, Pal.RGBA(255, 255, 255), 0.35f);
        float broad = e.Kind == Game.EndKind.Finale ? 3.4f : 2.4f, r = dark ? e.Dark ? EndRadius(e) : 9f - (e.T - e.WaveAt) * 9f : e.Wave, strength = e.Kind == Game.EndKind.Won ? 0.55f : 0.7f;
        if (r < 0f) return;
        Rlgl.DrawRenderBatchActive(); Rlgl.DisableDepthMask(); Raylib.BeginBlendMode(BlendMode.Additive);
        for (int x = 0; x < gr.AW; x++) for (int y = 0; y < gr.H; y++)
        {
            if (!gr.InBounds(x, y) || gr.FloorAt(x) != Floor && TopFloor > 0 || Vision.At(x, y) == Vision.Unseen || Covered(gr, x, y)) continue;
            float d = EndDist(e, x, y), a = Front(d, r); var c = ink;
            if (e.Dark && r < 2f) { a = d < 0.5f ? 0.75f + 0.25f * MathF.Sin(e.T * 5f) : 0f; c = Pal.Friend; }       // the last light: where the last one fell
            if (e.Kind == Game.EndKind.Boss) a = MathF.Max(a, 0.7f * Front(d, r - 7f));
            if (a <= 0.02f) continue;
            float w = Wx(x), h = GroundY(gr, x, y) + 0.05f; const float m = 0.06f;
            Quad(new(w + m, h, y + m), new(w + m, h, y + 1 - m), new(w + 1 - m, h, y + 1 - m), new(w + 1 - m, h, y + m), Fade(c, a * strength * 0.5f));     // Quad lays each side once
        }
        Rlgl.DrawRenderBatchActive(); Raylib.EndBlendMode(); Rlgl.EnableDepthMask();

        // sharp in front, with a tail behind; a front that closes in has its tail outside, where it is dark already
        float Front(float d, float at) => dark ? MathF.Max(0f, 1f - MathF.Abs(at - d) / 1.3f) : at < d ? MathF.Max(0f, 1f - (d - at) / 0.6f) : MathF.Pow(MathF.Max(0f, 1f - (at - d) / broad), 1.6f);
    }
}
