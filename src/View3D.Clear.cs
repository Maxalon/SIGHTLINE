using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ CLEAR OF THE PANELS, AND ON THE PICTURE ════════════════════
/// Who matters now can be found: the soldier in hand, the hostile that is aimed at, the one the march stopped for, and in
/// their turn both ends of a shot at the squad. One of these starts it: a pick, a turn that begins, a soldier who has
/// walked, a target, a stop, a shot. Then the picture slides once, by the least that shows them, and rests.
///   * Where it has to slide, or may, it takes the place that shows most of the others, known hostiles first. For those alone
///     it goes no further than they are worth (`Awake` to `Mate`, in pixels), and never under a hand that has just picked somebody on the
///     board, nor while somebody is being aimed at.
///   * A soldier who is picked off the picture is fetched, as is the one whose turn it is. One who walks off it is not: the player looks elsewhere.
///   * A camera that is moved by anybody else meanwhile is theirs. AUTO-CAM keeps the soldier where it always did, so with it on
///     only the target can ask, and only as far as the soldier stays comfortable.
///   * Where the player's own slide ends with the soldier in hand half behind a panel, it goes on by those few pixels (`Settle`). Further
///     out was meant.
///   * A floor of a tower chosen by the switch: the squad stays on its own, and slides down the picture, at worst under the action bar. The picture
///     goes after the soldier in hand by those few pixels, and back when the next floor does not need it (`AfterStep`).
///   * The log gives way to whoever stands under it (`Hud.PlaceLog`), so for the others it hardly counts.
/// Nobody the squad cannot see moves anything. At a zoom that shows the whole board nothing can slide, and nothing does.
public static partial class View3D
{
    /// What the picture is asked to show. `Foe`: whom the march stopped for. `Hand`: the pointer is on the soldier.
    public readonly record struct Look(Unit Who, Unit At, Unit Foe, int Turn, int Picks, bool Hand);
    static Look _clearFor; static (int x, int y) _clearAt; static object _clearShot; static bool _clearFresh = true;     // fresh: the view has just been framed, nobody was asked for
    static Vector2? _clearTo; static (float, Vector2, float, float) _clearLeft; static float _clearRate;
    const float Glide = 7f, Quick = 13f;                    // a shot does not wait long
    const float MustAt = 20000f, MustWho = 10000f, MustFoe = 6000f, Awake = 160f, Asleep = 150f, Mate = 140f, UnderLog = 30f;

    static bool _stepped; static (Vector2 from, Vector2 to)? _lent;        // the picture as it was before it went after somebody
    public static bool StepsClear = true;         // off only for the self-test
    static void AfterStep(Game g, Unit u)
    {
        if (!_stepped || MathF.Abs(_focus - Floor) > 0.01f) return; _stepped = false; if (!StepsClear) return;
        var was = Pan; var home = _lent is { } l && (Vector2.Distance(Pan, l.to) < 0.02f || _clearTo == l.to) ? l.from : Pan; _lent = null;
        Pan = home; var there = WayClear(g, u, null, null, false, false, true); Vector2 At(Vector2 pan) { Pan = pan; return MarkerAt(g.Grid, u, MakeCamera(g.Grid, (float)Cfg.ScreenW / Cfg.ScreenH)).Plate; }
        if (there is { } to && Vector2.Distance(At(home), At(to)) <= Few) _lent = (home, to); Pan = was;
        if (Vector2.Distance(was, _lent?.to ?? home) > 0.02f) Slide(_lent?.to ?? home, Glide);
    }

    public static void ForgetClear() { _stepped = false; _lent = null; _clearFor = default; _clearAt = default; _clearTo = null; _clearShot = null; _clearFresh = true; }

    /// `at`: the hostile that is aimed at, unless the pointer is on it: then it is in plain view, and the board must not move under the hand.
    public static void KeepClear(Game g, Look k, bool autoCam, float dt)
    {
        if (CameraPinned || Framing || autoCam && _following || _clearFresh && Hud.Panels.Count == 0) return;       // a mission begins before its panels are drawn: nobody is behind one yet
        if (k.Who is not { Alive: true, Downed: false }) { _clearFor = default; _clearTo = null; _clearFresh = false; return; }
        if (k.At != null && (!k.At.Alive || !Vision.Shows(k.At))) k = k with { At = null };
        if (k.Foe != null && (!k.Foe.Alive || !Vision.Shows(k.Foe))) k = k with { Foe = null };
        var was = _clearFor; var at = (k.Who.X, k.Who.Y); bool fetch = !_clearFresh && (k.Who != was.Who || k.Picks != was.Picks || k.Turn != was.Turn || k.Foe != null && k.Foe != was.Foe); _clearFresh = false;
        if (fetch || at != _clearAt || k.At != null && k.At != was.At)
            Slide(WayClear(g, k.Who, k.At, k.Foe, autoCam, fetch, k.At != null || k.Hand && (k.Who != was.Who || k.Picks != was.Picks) || autoCam), Glide);
        (_clearFor, _clearAt) = (k, at); AfterStep(g, k.Who);
        GlideOn(dt);
    }

    /// A shot at the squad: whoever is shot at, and the shooter if the squad sees them. `shot` is one and the same as long as it lasts.
    public static void KeepShot(Game g, object shot, Unit by, Unit at, float dt)
    {
        if (CameraPinned || Framing) return;
        if (shot != null && shot != _clearShot && at.Alive) Slide(WayShot(g, by, at), Quick);
        _clearShot = shot; GlideOn(dt);
    }
    static Vector2? WayShot(Game g, Unit by, Unit at) => WayClear(g, at, null, by != null && by.Alive && Vision.Shows(by) ? by : null, false, true, true);
    /// Will the picture have to slide for this shot? Then it waits a moment.
    public static bool ShotSlides(Game g, Unit by, Unit at) => !CameraPinned && !Framing && WayShot(g, by, at) != null;

    /// The player has let go of the picture.
    public static void Settle(Game g, Unit u)
    {
        if (CameraPinned || Framing || u is not { Alive: true, Downed: false }) return;
        var cam = MakeCamera(g.Grid, (float)Cfg.ScreenW / Cfg.ScreenH); var b = MarkerAt(g.Grid, u, cam);
        if (Unpanelled(Face(b), out bool log) || log) return;
        if (WayClear(g, u, null, null, false, false, true) is not { } to) return;
        var was = Pan; Pan = to; var there = MarkerAt(g.Grid, u, MakeCamera(g.Grid, (float)Cfg.ScreenW / Cfg.ScreenH)).Plate; Pan = was;
        if (Vector2.Distance(there, b.Plate) <= Few) Slide(to, Glide);
    }
    public static bool PlacesClear = true; const int PlaceNear = 12;      // off only for the self-test
    const float Few = 140f;                                 // pixels: a marker and a bit

    static void Slide(Vector2? to, float rate) { if (_left != (Zoom, Pan, PitchDeg, YawDeg)) _framed = false; _clearTo = to; _clearRate = rate; _clearLeft = (Zoom, Pan, PitchDeg, YawDeg); }
    static void GlideOn(float dt)
    {
        if (_clearTo is not { } to) return;
        if (_clearLeft != (Zoom, Pan, PitchDeg, YawDeg)) { _clearTo = null; return; }
        Pan += (to - Pan) * (1f - MathF.Exp(-dt * _clearRate));
        if (Vector2.Distance(Pan, to) < 0.02f) { Pan = to; _clearTo = null; }
        _clearLeft = (Zoom, Pan, PitchDeg, YawDeg); if (_framed) _left = _clearLeft;       // a tower's frame is still its own
    }

    static Rectangle Grown(Rectangle r, float by) => new(r.X - by, r.Y - by, r.Width + 2f * by, r.Height + 2f * by);
    static Rectangle Moved(Rectangle r, Vector2 by) => new(r.X + by.X, r.Y + by.Y, r.Width, r.Height);

    /// Is this part of the picture free of every panel, and on the glass?
    static bool Unpanelled(Rectangle r) => Unpanelled(r, out _);
    /// `log`: only the log lies there.
    static bool Unpanelled(Rectangle r, out bool log)
    {
        log = false;
        if (r.X < 0f || r.X + r.Width > Cfg.ScreenW || r.Y < Cfg.HudTopInset || r.Y + r.Height > WordFloor) return false;
        foreach (var p in Hud.Panels) if (Raylib.CheckCollisionRecs(p, r)) { if (!p.Equals(Hud.LogBox)) { log = false; return false; } log = true; }
        return !log;
    }
    /// Plate and health bar: what has to be read.
    static Rectangle Face(MarkerBox b) => new(MathF.Min(b.Plate.X - b.R, b.Hp.X), b.Plate.Y - b.R, MathF.Max(b.R * 2f, b.Hp.Width), b.R * 2f + 2f + b.Hp.Height);
    /// Harness read: nothing of the HUD lies over this unit's plate or health bar.
    public static bool InTheClear(Grid g, Unit u) => Unpanelled(Face(MarkerAt(g, u, MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH))));
    /// The faces of everybody on the picture, for a panel that gives way to them.
    public static List<Rectangle> Faces(Game g)
    {
        var l = new List<Rectangle>(); var cam = g.Cam3D;
        foreach (var u in AllUnits(g)) if (u.Alive && Vision.Shows(u) && !(Atlas.Tall && FloorTag(g.Grid, u) != null)) l.Add(u.Downed ? FootOf(MarkerAt(g.Grid, u, cam)) : Face(MarkerAt(g.Grid, u, cam)));
        return l;
    }

    /// Where the camera has to slide, or null: nothing is covered, or nothing would help. `fetch`: the soldier is wanted even from off the
    /// picture. `only`: nobody but these three may start it.
    static Vector2? WayClear(Game game, Unit u, Unit at, Unit foe, bool autoCam, bool fetch, bool only)
    {
        var g = game.Grid; var cam = MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH); float ppu = PixelsPerUnit(cam);
        var me = MarkerAt(g, u, cam); var glass = new Rectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH);
        bool off = !Raylib.CheckCollisionPointRec(me.Plate, glass), mine = !autoCam && (fetch || !off);      // one who is not wanted from there still comes along with the target
        var must = new List<(MarkerBox b, float w)>(); var rest = new List<(Rectangle r, float w)>();
        if (at != null) must.Add((MarkerAt(g, at, cam), MustAt));
        if (mine || !autoCam && at != null) must.Add((me, MustWho));
        if (foe != null && foe != at && !autoCam) must.Add((MarkerAt(g, foe, cam), MustFoe));
        if (!autoCam)
            foreach (var o in AllUnits(game))
            {
                if (o == u || o == at || o == foe || !o.Alive || !Vision.Shows(o) || Atlas.Tall && FloorTag(g, o) != null) continue;
                if (o.Downed) { rest.Add((FootOf(MarkerAt(g, o, cam)), Awake)); continue; }        // no plate, but somebody has to find them
                rest.Add((Face(MarkerAt(g, o, cam)), o.Team == Team.Player ? Mate : o.Active ? Awake : Asleep));
            }
        // what the mission wants, near enough to go to now: under the action bar a click on it was lost
        if (!autoCam && PlacesClear) foreach (var (px, py, _) in Wanted(game)) if (g.FloorAt(px) == g.FloorAt(u.X) && !Atlas.Tall && Util.ChebyDist(px, py, u.X, u.Y) <= PlaceNear) rest.Add((PlaceBox(game, px, py), Mate));
        float Rest(Vector2 by) { float c = 0f; foreach (var (r, w) in rest) if (!Unpanelled(Moved(r, by), out bool log)) c += log ? MathF.Min(w, UnderLog) : w; return c; }

        // as it is
        float now = Rest(Vector2.Zero); bool asked = false;
        foreach (var (b, w) in must) if (!Unpanelled(Face(b))) { now += w; asked |= mine || w != MustWho; }
        Rectangle first = default; float most = 0f;
        if (!asked)
        {
            if (only) return null;
            foreach (var (r, w) in rest) if (!Unpanelled(r, out bool log) && !log) if (w > most) (most, first) = (w, r);
            if (most == 0f) return null;
        }
        else foreach (var (b, w) in must) if (w > most && !Unpanelled(Face(b))) (most, first) = (w, Face(b));

        var was = Pan; Vector2 ex = PanFor(new(1f, 0f), ppu), ey = PanFor(new(0f, 1f), ppu); float det = ex.X * ey.Y - ex.Y * ey.X;
        Vector2? best = null; float least = now - 20f; var comfort = ComfortRect;
        try
        {
            // the most pressing of those covered, on every place of the glass; what the edge of the board leaves of that is what counts
            for (float y = Cfg.HudTopInset + 12f; y < WordFloor; y += 12f) for (float x = 12f; x < Cfg.ScreenW; x += 12f)
            {
                var by = new Vector2(x - first.X - first.Width * 0.5f, y - first.Y - first.Height * 0.5f);
                if (by.Length() * 0.9f >= least) continue;
                Pan = was + PanFor(by, ppu); ClampPan(g); var d = Pan - was;
                by = new Vector2((d.X * ey.Y - d.Y * ey.X) / det, (d.Y * ex.X - d.X * ex.Y) / det);
                float cost = by.Length(); if (cost >= least) continue;
                if (autoCam && !Raylib.CheckCollisionPointRec(me.Plate + by, comfort)) continue;
                foreach (var (b, w) in must)
                {
                    var r = Moved(b.Bounds, by); if (!Unpanelled(Grown(r, 5f))) cost += w; else if (!Unpanelled(Grown(r, 22f))) cost += 25f;
                    if (off && w == MustWho) cost += 1.4f * Gap(new Rectangle(b.Plate.X + by.X, b.Plate.Y + by.Y, 0f, 0f), comfort);      // fetched: well inside, not to the edge
                }
                if (cost < least && (cost += Rest(by)) < least) (least, best) = (cost, Pan);
            }
        }
        finally { Pan = was; }
        return best is { } to && Vector2.Distance(to, was) > 0.02f ? best : null;
    }
}
