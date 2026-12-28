using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ CLEAR OF THE PANELS ════════════════════
/// The soldier in hand and the hostile that is aimed at do not stay behind the roster, the bar or the log. Picking
/// either is the only thing that starts it (or the soldier having walked there): once, by the least that shows both,
/// and then the picture rests. A camera that is moved by anybody else meanwhile is theirs. AUTO-CAM keeps the soldier
/// where it always did, so with it on only the target can ask, and only as far as the soldier stays comfortable.
/// A soldier off the picture stays there with it off, as before; a target does not, for that is about to be shot at.
/// At a zoom that shows the whole board nothing can slide, and nothing does.
public static partial class View3D
{
    static (Unit who, int x, int y, Unit at) _clearFor;
    static Vector2? _clearTo; static (float, Vector2, float, float) _clearLeft;

    public static void ForgetClear() { _clearFor = default; _clearTo = null; }

    /// `at`: the hostile that is aimed at, unless the pointer is on it: then it is in plain view, and the board must not move under the hand.
    public static void KeepClear(Game g, Unit u, Unit at, bool autoCam, float dt)
    {
        if (CameraPinned || _opening || autoCam && _following) return;
        if (u is not { Alive: true, Downed: false }) { ForgetClear(); return; }
        if (at != null && (!at.Alive || !Vision.Shows(at))) at = null;
        var key = (u, u.X, u.Y, at);
        if (key != _clearFor) { _clearFor = key; _clearTo = WayClear(g.Grid, u, at, autoCam); _clearLeft = (Zoom, Pan, PitchDeg, YawDeg); }
        if (_clearTo is not { } to) return;
        if (_clearLeft != (Zoom, Pan, PitchDeg, YawDeg)) { _clearTo = null; return; }
        Pan += (to - Pan) * (1f - MathF.Exp(-dt * 7f));
        if (Vector2.Distance(Pan, to) < 0.02f) { Pan = to; _clearTo = null; }
        _clearLeft = (Zoom, Pan, PitchDeg, YawDeg);
    }

    static Rectangle Grown(Rectangle r, float by) => new(r.X - by, r.Y - by, r.Width + 2f * by, r.Height + 2f * by);

    /// Is this part of the picture free of every panel, and on the glass?
    static bool Unpanelled(Rectangle r)
    {
        if (r.X < 0f || r.X + r.Width > Cfg.ScreenW || r.Y < Cfg.HudTopInset || r.Y + r.Height > WordFloor) return false;
        foreach (var p in Hud.Panels) if (Raylib.CheckCollisionRecs(p, r)) return false;
        return true;
    }
    /// Plate and health bar: what has to be read.
    static Rectangle Face(MarkerBox b) => new(MathF.Min(b.Plate.X - b.R, b.Hp.X), b.Plate.Y - b.R, MathF.Max(b.R * 2f, b.Hp.Width), b.R * 2f + 2f + b.Hp.Height);
    /// Harness read: nothing of the HUD lies over this unit's plate or health bar.
    public static bool InTheClear(Grid g, Unit u) => Unpanelled(Face(MarkerAt(g, u, MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH))));

    /// Where the camera has to slide, or null: nothing is covered, or nothing would help.
    static Vector2? WayClear(Grid g, Unit u, Unit at, bool autoCam)
    {
        var cam = MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH); float ppu = PixelsPerUnit(cam);
        var me = MarkerAt(g, u, cam); var it = at == null ? default : MarkerAt(g, at, cam);
        // a soldier who is off the picture altogether is not covered: the player looks elsewhere, and an arrow says where they are
        bool mine = !autoCam && Raylib.CheckCollisionPointRec(me.Plate, new Rectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH));
        if ((!mine || Unpanelled(Face(me))) && (at == null || Unpanelled(Face(it)))) return null;
        var was = Pan;
        try
        {
            // both with air round them, both, then the one the player has just asked for
            for (int go = 0; go < 3; go++)
            {
                float air = go == 0 ? 22f : 5f; bool both = go < 2;
                for (float r = 12f; r <= 900f; r += 12f) for (int k = 0; k < 32; k++)
                {
                    var by = new Vector2(MathF.Cos(k * MathF.Tau / 32f), MathF.Sin(k * MathF.Tau / 32f)) * r;
                    bool Ok(MarkerBox b) { var f = Grown(b.Bounds, air); return Unpanelled(new Rectangle(f.X + by.X, f.Y + by.Y, f.Width, f.Height)); }
                    if (autoCam) { if (!Raylib.CheckCollisionPointRec(me.Plate + by, ComfortRect)) continue; }
                    else if ((both || at == null) && !Ok(me)) continue;
                    if (at != null && !Ok(it)) continue;
                    Pan = was + PanFor(by, ppu); var free = Pan; ClampPan(g);
                    if (Vector2.Distance(free, Pan) < 0.01f) return Pan;
                }
            }
            return null;
        }
        finally { Pan = was; }
    }
}
