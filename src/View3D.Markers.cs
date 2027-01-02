using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ UNIT MARKERS ════════════════════
/// A unit on the board is an abstract token in two parts:
///   * the BASE, a flat ring on its tile, real geometry, so walls hide it like anything else;
///   * the PLATE, an upright badge just above it, drawn over the board so it never disappears.
/// TEAM IS A SHAPE before it is a colour: squad round, hostile diamond, asset hexagon, on both parts.
/// STATE IS HOW THE PLATE IS FILLED: a solid plate is a unit that acts now (an alert hostile, the
/// selected soldier), a dark plate one that waits, a hollow one something not awake or not there.
public static partial class View3D
{
    public enum Mark { Soldier, Selected, Spent, Downed, Asset, Dormant, Suspicious, Alert, Boss }

    /// The one place unit state becomes a look. MARKERTEST pins it.
    public static Mark MarkOf(Unit u, Unit selected)
    {
        if (u.Team == Team.Player)
        {
            if (u.Downed) return Mark.Downed;
            if (u.IsVip) return Mark.Asset;
            if (u == selected) return Mark.Selected;
            return u.CanAct ? Mark.Soldier : Mark.Spent;
        }
        if (u.Alert == AlertLevel.Unaware) return Mark.Dormant;
        if (u.Alert == AlertLevel.Suspicious) return Mark.Suspicious;
        return u.IsBoss || u.Cls == "ELITE" ? Mark.Boss : Mark.Alert;
    }

    static readonly Color DormantInk = Pal.RGBA(172, 187, 206);

    static Color MarkInk(Mark m) => m switch
    {
        Mark.Soldier or Mark.Selected or Mark.Spent => Pal.Friend,
        Mark.Asset => Pal.VipGold,
        Mark.Dormant => DormantInk,
        Mark.Suspicious => Pal.Suspect,
        Mark.Boss => Pal.Elite,
        _ => Pal.Foe,                                  // alert hostiles, and a soldier bleeding out
    };

    static int Sides(Unit u) => u.Team == Team.Enemy ? 4 : u.IsVip ? 6 : 0;    // 0 = round

    /// The game behind the frame being drawn. Null in harness frames that stage bare units.
    static Game _live;

    // ── Shapes ───────────────────────────────────────────────────────────────────────────────
    /// The outline of a unit shape at parameter k/n of its perimeter; polygons keep straight sides
    /// and stand on a corner (diamond) or a flat (hexagon).
    static Vector2 Rim(int sides, float t)
    {
        if (sides == 0) { float a = t * MathF.PI * 2f; return new Vector2(MathF.Cos(a), MathF.Sin(a)); }
        float s = t * sides; int i = (int)MathF.Floor(s); float f = s - i;
        Vector2 C(int k) { float a = k * MathF.PI * 2f / sides; return new Vector2(MathF.Cos(a), MathF.Sin(a)); }
        return Vector2.Lerp(C(i), C(i + 1), f);
    }

    static void Vtx(Vector3 p, Color c, float a) { Rlgl.Color4ub(c.R, c.G, c.B, (byte)(c.A * a)); Rlgl.Vertex3f(p.X, p.Y, p.Z); }
    static void Band4(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, float inA, float outA)
    {   // a,b inner edge; c,d outer edge (c beyond b). Both windings: a mapping may mirror.
        Vtx(a, col, inA); Vtx(b, col, inA); Vtx(c, col, outA); Vtx(a, col, inA); Vtx(c, col, outA); Vtx(d, col, outA);
        Vtx(a, col, inA); Vtx(c, col, outA); Vtx(b, col, inA); Vtx(a, col, inA); Vtx(d, col, outA); Vtx(c, col, outA);
    }

    /// A band between two radii with soft edges (`soft` in the map's own units; the board target has
    /// no multisampling). `dash` leaves out every third segment.
    static void Band(Func<Vector2, Vector3> map, int sides, float r0, float r1, float soft, Color col, bool dash = false)
    {
        if (col.A == 0) return;
        int n = sides == 0 ? 36 : sides * 6;
        float k = sides == 0 ? 1f : 1f / MathF.Cos(MathF.PI / sides);
        float w = (r1 - r0) * k, inn = r1 - w; soft *= k;
        Rlgl.Begin(DrawMode.Triangles);
        for (int i = 0; i < n; i++)
        {
            if (dash && i % 3 == 2) continue;
            Vector2 a = Rim(sides, i / (float)n), b = Rim(sides, (i + 1) / (float)n);
            float lo = MathF.Max(0f, inn - soft);
            Band4(map(a * lo), map(b * lo), map(b * inn), map(a * inn), col, 0f, 1f);
            Band4(map(a * inn), map(b * inn), map(b * r1), map(a * r1), col, 1f, 1f);
            Band4(map(a * r1), map(b * r1), map(b * (r1 + soft)), map(a * (r1 + soft)), col, 1f, 0f);
        }
        Rlgl.End();
    }

    static void Disc(Func<Vector2, Vector3> map, int sides, float r, Color col, float rimA = 1f)
    {
        if (col.A == 0) return;
        int n = sides == 0 ? 36 : sides;
        var c = map(Vector2.Zero);
        Rlgl.Begin(DrawMode.Triangles);
        for (int i = 0; i < n; i++)
        {
            Vector3 a = map(Rim(sides, i / (float)n) * r), b = map(Rim(sides, (i + 1) / (float)n) * r);
            Vtx(c, col, 1f); Vtx(a, col, rimA); Vtx(b, col, rimA);
            Vtx(c, col, 1f); Vtx(b, col, rimA); Vtx(a, col, rimA);
        }
        Rlgl.End();
    }

    static Func<Vector2, Vector3> Flat(Vector3 w, float lift) => v => new Vector3(w.X + v.X, w.Y + lift, w.Z + v.Y);

    // ── The base ─────────────────────────────────────────────────────────────────────────────
    const float BaseR = 0.36f;

    /// Inside BeginMode3D. First what stands behind something, as two thin rings with the depth test
    /// off; then the bases themselves with it on, which cover those rings wherever they are in view.
    public static void DrawChips(Grid g, List<Unit> units)
    {
        float px = Wire.PerPx;
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableDepthTest();
        Rlgl.DisableDepthMask();
        foreach (var u in units)
        {
            if (!u.Alive || !Vision.Shows(u) || Elsewhere(g, u)) continue;
            Band(Flat(ChipWorld(g, u), 0.05f), Sides(u), BaseR - 0.025f, BaseR, px,
                 Fade(MarkInk(MarkOf(u, _live?.Selected)), 0.40f), dash: true);
        }
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthTest();
        foreach (var u in units) if (u.Alive && Vision.Shows(u) && !(_live != null && Elsewhere(g, u) && Buried(MarkerAt(g, u, _live.Cam3D)))) Base(g, u, px);
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();
    }

    static void Base(Grid g, Unit u, float px)
    {
        var m = MarkOf(u, _live?.Selected);
        var ink = MarkInk(m);
        var w = ChipWorld(g, u);
        int sides = Sides(u);
        if (Elsewhere(g, u) && m != Mark.Downed) { Band(Flat(w, 0.05f), sides, BaseR * 0.62f - px * 1.5f, BaseR * 0.62f, px, Fade(ink, 0.55f)); return; }     // no filled foot: it would seem to stand on the floor in view
        float t = (float)Renderer.NowPublic, pulse = 0.5f + 0.5f * MathF.Sin(t * 4f);
        float lift = 0.05f;                                            // clear of the floor plate and its lines
        if (m == Mark.Downed)
        {
            Band(Flat(w, lift), sides, BaseR - 0.08f, BaseR, px, Fade(ink, 0.55f + 0.4f * pulse), dash: true);
            return;
        }
        // a hop leaves its shadow where the feet will land
        if (u.HopLift > 0f) Disc(Flat(w with { Y = w.Y - u.HopLift / Cfg.Tile }, lift), sides, BaseR * 0.8f, Fade(Pal.Bg, 0.6f));

        bool quiet = m is Mark.Dormant or Mark.Spent;
        Disc(Flat(w, lift), sides, BaseR + 0.02f, Fade(Pal.Bg, 0.85f));                       // knock the floor back
        Disc(Flat(w, lift + 0.004f), sides, BaseR, Fade(ink, quiet ? 0.10f : 0.38f), 0.55f);
        Band(Flat(w, lift + 0.008f), sides, BaseR - (quiet ? 0.03f : 0.055f), BaseR, px, Fade(ink, quiet ? 0.55f : 1f), dash: m == Mark.Dormant);
        if (m == Mark.Selected)
        {
            Band(Flat(w, lift), 0, 0.44f, 0.485f, px, Fade(Pal.Accent, 0.65f + 0.35f * pulse));
            Band(Flat(w, lift), 0, 0.44f, 0.485f, 0.10f, Fade(Pal.Accent, 0.12f + 0.12f * pulse));
        }
        if (m == Mark.Boss)
            Band(Flat(w, lift), sides, 0.47f, 0.50f, u.IsBoss ? 0.06f + 0.05f * pulse : px, Fade(ink, 0.8f));
        if (_live != null && _live.HasHvt && u == _live.Hvt)
            Band(Flat(w, lift), 0, 0.54f, 0.58f, px, Fade(Pal.VipGold, 0.55f + 0.35f * pulse));
        if (_live != null && u.Team == Team.Player && !u.IsVip && _live.SquadConcealed && m != Mark.Selected)
            Band(Flat(w, lift), 0, 0.45f, 0.47f, px, Fade(Pal.Friend, 0.35f + 0.3f * pulse), dash: true);

        // Facing: a dart just off the base. A hostile that has not noticed anyone shows none.
        if (m is Mark.Dormant or Mark.Asset) return;
        var f = new Vector3(MathF.Cos(u.Facing), 0, MathF.Sin(u.Facing)); var s = new Vector3(-f.Z, 0, f.X);
        var o = w with { Y = w.Y + lift + 0.008f };
        float r = m == Mark.Selected ? 0.50f : BaseR * (sides == 4 ? 0.98f : 1.08f);
        Vector3 tip = o + f * (r + 0.21f), l = o + f * r + s * 0.15f, b = o + f * (r + 0.05f), k = o + f * r - s * 0.15f;
        var dart = Fade(m == Mark.Selected ? Pal.Accent : ink, quiet ? 0.5f : 1f);
        Quad(tip, l, b, k, dart);
    }

    // ── The plate ────────────────────────────────────────────────────────────────────────────
    /// Where a marker is on screen. One layout for the draw, the picker and everything that has to
    /// keep clear of it.
    public struct MarkerBox
    {
        public Vector2 Ground, Plate;       // the base's centre and the plate's centre
        public float R, Px;                 // plate radius; pixels per tile
        public Rectangle Hp;
        public bool Hidden;                 // something stands in front of it
        public bool Away;                   // one of the squad on another floor than the one in view: faint, and only the plate takes the pointer
        public bool Far;                    // anybody on another floor
        public Rectangle Bounds => new(Plate.X - R * 1.25f, Plate.Y - R * 1.25f, R * 2.5f, Ground.Y - Plate.Y + R * 1.25f + Px * 0.3f);
    }

    /// Markers of units that stand side by side step apart, so that each plate and each health bar can be read; the
    /// stem still ends on the tile. Worked out once a frame for everything on the picture (a hidden hostile pushes
    /// nobody), sideways only, and it grows with the overlap: nothing jumps while somebody walks past.
    /// Never further than from one plate to the next: past that it would stand over somebody else's tile.
    /// Where the place itself changes at once (two change sides, a crowd gets dense) the plate glides to it (`Gliding`).
    static readonly Dictionary<Unit, float> _aside = new();
    static void StepAside(Grid g, List<Unit> units, Camera3D cam)
    {
        double now = Renderer.NowPublic; float dt = (float)(now - _asideAt); _asideAt = now;
        // no glide out of another board, after a pause, or for a staged frame at a pinned moment
        bool cut = !Gliding || g != _asideOn || dt < 0f || dt > 0.25f || dt == 0f && Renderer.TimePin >= 0.0; _asideOn = g; _cut = cut; if (cut) _dense = false;
        Dictionary<Unit, float> was = cut ? null : new(_aside); PlaceAside(g, units, cam); if (cut) { _asideKnown.Clear(); foreach (var u in units) _asideKnown.Add(u); return; }
        float k = 1f - MathF.Exp(-dt * AsideRate);
        foreach (var u in units)
        {
            if (!_asideKnown.Contains(u) || !u.Alive || !Vision.Shows(u)) continue;
            float to = _aside.GetValueOrDefault(u), from = was.GetValueOrDefault(u), at = from + Util.Clamp((to - from) * k, -AsideFast * dt, AsideFast * dt);
            if (MathF.Abs(to - at) < 0.5f) at = to; if (at == 0f) _aside.Remove(u); else _aside[u] = at;
        }
        _asideKnown.Clear(); foreach (var u in units) if (u.Alive && Vision.Shows(u)) _asideKnown.Add(u);        // one who comes into sight is in place at once
    }
    /// Off: plates are where they belong in every frame, and hop (the motion probe and MARKERTEST (G) compare).
    public static bool Gliding = true;
    const float AsideRate = 14f, AsideFast = 280f;     // a second; pixels a second
    static double _asideAt; static Grid _asideOn; static bool _dense, _cut; static readonly HashSet<Unit> _asideKnown = new();

    static void PlaceAside(Grid g, List<Unit> units, Camera3D cam)
    {
        _aside.Clear();
        var on = units.FindAll(u => u.Alive && !u.Downed && Vision.Shows(u)); int n = on.Count; if (n < 2) return;
        var box = on.ConvertAll(u => MarkerAt(g, u, cam));
        // `near` 0: one stands well over the other, and they may share a column
        (float dx, float wide, float near) Pair(float[] x, int i, int j)
        {
            float tall = box[i].R + box[j].R + 8f;
            return (x[j] - x[i], MathF.Max(box[i].R + box[j].R, (box[i].Hp.Width + box[j].Hp.Width) * 0.5f) + 3f, Util.Clamp((tall * 1.1f - MathF.Abs(box[j].Plate.Y - box[i].Plate.Y)) / (tall * 0.2f), 0f, 1f));
        }
        // `feet`: off the feet of the one behind as well, or nobody sees which tile that is
        float[] Place(bool feet, out float worst)
        {
            var x = new float[n]; for (int i = 0; i < n; i++) x[i] = box[i].Plate.X;
            for (int pass = 0; pass < 8; pass++)
            {
                for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++)
                {
                    var (dx, wide, near) = Pair(x, i, j); if (near <= 0f || MathF.Abs(dx) >= wide) continue;
                    float was = box[j].Plate.X - box[i].Plate.X, push = (wide - MathF.Abs(dx)) * 0.5f * near * (was < 0f ? -1f : 1f);
                    x[i] -= push; x[j] += push;
                }
                if (feet) for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
                {
                    if (i == j || box[i].Away || box[j].Away) continue;
                    float wide = box[i].R * 0.72f + box[j].Px * 0.16f, dx = x[i] - box[j].Ground.X, near = Util.Clamp((box[i].R * 1.1f - MathF.Abs(box[i].Plate.Y - box[j].Ground.Y)) / (box[i].R * 0.4f), 0f, 1f);
                    if (near > 0f && MathF.Abs(dx) < wide) x[i] += (wide - MathF.Abs(dx)) * 0.5f * near * (box[i].Plate.X < box[j].Ground.X ? -1f : 1f);
                }
            }
            for (int i = 0; i < n; i++) x[i] = Util.Clamp(x[i], box[i].Plate.X - box[i].R * 2f, box[i].Plate.X + box[i].R * 2f);
            worst = 0f; for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++) { var (dx, wide, near) = Pair(x, i, j); worst = MathF.Max(worst, near * (1f - MathF.Abs(dx) / wide)); }
            return x;
        }
        // in a crowd the plates come first; back only when it has clearly thinned out, or a turning picture would switch to and fro
        var at = Place(true, out float muddle); bool dense = muddle > (_dense ? 0.1f : 0.2f) && Place(false, out float less) is var plain && less < muddle && (at = plain) != null; _dense = Gliding && dense;
        for (int i = 0; i < n; i++) if (at[i] - box[i].Plate.X is var d && MathF.Abs(d) > 0.5f) _aside[on[i]] = d;
    }

    /// On another floor of a tower than the one in view. Such a marker is an outline: small, hollow, without a filled foot, with the arrow that
    /// says up or down; what it wears is told when it is pointed at. The soldier in hand is drawn in full wherever they are.
    static bool Elsewhere(Grid g, Unit u) => Atlas.Tall && u != _live?.Selected && FloorSaid(g, u) != null;

    /// And not at all where a panel lies over it: half a mark under the buttons, the top line or the line of keys is nobody. The section of the floors has everybody, and one who is awake gets the arrow at the edge.
    static bool Buried(MarkerBox b)
    {
        if (!b.Far) return false; if (b.Plate.Y < Cfg.HudTopInset + b.R || b.Plate.Y > WordFloor - b.R - 10f) return true;
        foreach (var p in Hud.Cards) if (!p.Equals(Hud.LogBox) && Raylib.CheckCollisionPointRec(b.Plate, Grown(p, b.R * 0.5f))) return true;
        return false;
    }

    public static MarkerBox MarkerAt(Grid g, Unit u, Camera3D cam)
    {
        var w = ChipWorld(g, u);
        var b = new MarkerBox { Px = PixelsPerUnit(cam), Ground = ToScreen(w with { Y = w.Y + 0.05f }, cam) };
        b.R = Util.Clamp(b.Px * 0.33f, 12f, 24f);
        if (u.Team == Team.Enemy) b.R *= 1.24f;                       // a diamond holds less than a disc
        if (u.IsBoss || u.Cls == "ELITE") b.R *= 1.15f;
        bool away = b.Far = Elsewhere(g, u);                          // the floor in view comes first
        b.Away = away && u.Team == Team.Player && FloorTag(g, u) != null;                       // one of ours the roster shows as well: a small mark, no more
        if (away) b.R = u.Team == Team.Player ? MathF.Max(8f, b.R * 0.5f) : MathF.Max(9f, b.R * 0.68f);
        b.Plate = b.Ground - new Vector2(-_aside.GetValueOrDefault(u), b.R + 11f + b.Px * 0.14f);
        float hw = MathF.Max(away ? 20f : 28f, b.R * 1.7f);
        b.Hp = new Rectangle(MathF.Round(b.Plate.X - hw * 0.5f), MathF.Round(b.Plate.Y + b.R + 2f), MathF.Round(hw), away ? 4f : 6f);
        b.Hidden = !VisibleFrom(g, w with { Y = w.Y + 0.55f }, Vector3.Normalize(cam.Position - cam.Target));
        return b;
    }

    /// The whole marker of `u` on the picture, plate, bar and feet; empty when it is not on it.
    public static Rectangle MarkerRect(Game g, Unit u)
    {
        if (!u.Alive || !Vision.Shows(u) && u.Team == Team.Enemy) return default;
        var b = MarkerAt(g.Grid, u, g.Cam3D); float r = MathF.Max(b.R, b.Px * 0.4f) + 4f; return new Rectangle(MathF.Min(b.Plate.X, b.Ground.X) - r, b.Plate.Y - b.R - 4f, MathF.Abs(b.Plate.X - b.Ground.X) + 2f * r, b.Ground.Y + b.Px * 0.25f - b.Plate.Y + b.R + 8f);
    }

    static List<Unit> FarToNear(Grid g, List<Unit> units, Camera3D cam)
    {
        var o = units.FindAll(u => u.Alive && Vision.Shows(u));
        o.Sort((a, b) => Vector3.Distance(cam.Position, ChipWorld(g, b)).CompareTo(Vector3.Distance(cam.Position, ChipWorld(g, a))));
        return o;
    }

    /// The marker under a screen point, nearest the camera first, or null. The whole token is the
    /// target: plate, health bar, stem and base.
    public static Unit PickUnit(Grid g, List<Unit> units, Vector2 at, Camera3D cam)
    {
        var o = FarToNear(g, units, cam);
        for (int i = o.Count - 1; i >= 0; i--) if (OnMarker(g, o[i], at, cam)) return o[i];
        return null;
    }
    /// Is this screen point on the marker of `u`, where it stands?
    public static bool OnMarker(Grid g, Unit u, Vector2 at, Camera3D cam)
    {
        var b = MarkerAt(g, u, cam); var d = at - b.Plate;
        bool plate = !u.Downed && (u.Team == Team.Enemy ? MathF.Abs(d.X) + MathF.Abs(d.Y) <= b.R + 4f : d.Length() <= b.R + 2f);
        bool stem = !u.Downed && MathF.Abs(d.X) <= 7f && at.Y > b.Plate.Y && at.Y < b.Ground.Y;
        if (b.Away) return plate;           // the tiles behind it belong to the floor in view
        if (plate || stem || Raylib.CheckCollisionPointRec(at, b.Hp)) return true;
        var ray = ToRay(at, cam); var w = ChipWorld(g, u);
        var p = ray.Position + ray.Direction * ((w.Y + 0.05f - ray.Position.Y) / ray.Direction.Y);
        return Vector2.Distance(new Vector2(p.X, p.Z), new Vector2(w.X, w.Z)) <= BaseR + 0.04f;
    }

    public static void DrawMarkers(Grid g, List<Unit> units, Camera3D cam)
    {
        if (_live != null) DrawHeard(_live, cam); DrawLastSeen(g, cam); if (EdgeTidy && _live != null) DrawGuardLinks(_live, cam);        // under the markers it passes
        _atWork.Clear(); _goesDown.Clear(); foreach (var u in FarToNear(g, units, cam)) Plate(g, u, cam);
        foreach (var (u, q) in _goesDown) GoesDown(g, u, q, cam);
        foreach (var (q, c, r, a) in _atWork) AtWork(q, c, r, a);                 // over them all, or the next marker lies on it
    }

    /// How strongly a plate is drawn. Dim is the word for a soldier with no action left, so one of ours behind a crate keeps the full ink; a hostile there is dimmed.
    static float PlateInk(Mark m, bool hidden) => m is Mark.Spent ? 0.62f : m is Mark.Soldier or Mark.Selected or Mark.Asset ? 1f : hidden ? 0.60f : m == Mark.Dormant ? 0.85f : 1f;

    static readonly List<(Gesture Q, Vector2 C, float R, float A)> _atWork = new(); static readonly List<(Unit U, Gesture Q)> _goesDown = new();
    /// A board pixel count that is as wide as one of the screen's: what flies over the board must not get thinner with its size.
    public static float BoardPx => Wire.PerPx * Cfg.Tile;

    /// Going down: the plate tips over to the side it was facing, sinks to its ring and goes out there; the team's colour runs out of it on the way.
    static void GoesDown(Grid g, Unit u, Gesture q, Camera3D cam)
    {
        var b = MarkerAt(g, u, cam); if (Buried(b)) return;
        float t = Util.Clamp(q.Age * 1.35f, 0f, 1f), k = t * t * (3f - 2f * t), fade = Util.Clamp((1f - q.Age) * 3.5f, 0f, 1f), side = MathF.Cos(u.Facing) < 0f ? -1f : 1f;
        float turn = side * k * 1.35f, flat = 1f - 0.62f * k, cs = MathF.Cos(turn), sn = MathF.Sin(turn), r = b.R; var ink = Pal.Mix(Pal.Friend, Pal.Foe, MathF.Min(1f, t * 1.6f));
        var c = Vector2.Lerp(b.Plate, b.Ground, k) + new Vector2(side * b.R * 0.5f * k, 0f);
        Vector3 Map(Vector2 v) => new(c.X + v.X * cs - v.Y * sn, c.Y + (v.X * sn + v.Y * cs) * flat, 0f);
        int sides = Sides(u); Disc(Map, sides, r + 2.5f, Fade(Pal.Bg, 0.7f * fade), 1f); Disc(Map, sides, r, Fade(Pal.Mix(Pal.Bg, ink, 0.30f), 0.92f * fade)); Band(Map, sides, r - 2.6f, r, 0.9f, Fade(ink, fade));
        for (int i = 0; i < 2; i++) { var p = Map(new Vector2(-r * 0.45f, (i * 2 - 1) * r * 0.45f)); var e = Map(new Vector2(r * 0.45f, (1 - i * 2) * r * 0.45f)); Raylib.DrawLineEx(new(p.X, p.Y), new(e.X, e.Y), 2.6f, Fade(ink, fade * t)); }
    }

    static void Plate(Grid g, Unit u, Camera3D cam)
    {
        var m = MarkOf(u, _live?.Selected);
        Gesture does = null; if (_live != null && _live.Fx.Gestures.Count > 0) does = _live.Fx.Gestures.Find(q => q.Who == u);
        if (m == Mark.Downed) { if (does?.What == Hands.Drop) _goesDown.Add((u, does)); return; }          // then it lies flat: the ring and the DOWN pill say it
        var b = MarkerAt(g, u, cam); if (Buried(b)) return;
        float hit = Util.Clamp(u.Flash, 0f, 1f) * Display.Calm(0.6f);
        var ink = Pal.Mix(MarkInk(m), Color.White, hit * 0.22f);                 // struck: a white rim (below), the colour stays: who was hit is the news
        float t = (float)Renderer.NowPublic;

        // The kick. All of it is data the animations already write: recoil rocks the plate back along
        // the facing, a hit shoves and swells it, a walk leans it into the step.
        var w = ChipWorld(g, u);
        var fwd = (ToScreen(w + new Vector3(MathF.Cos(u.Facing), 0, MathF.Sin(u.Facing)), cam) - ToScreen(w, cam)) / b.Px;
        var side = new Vector2(-fwd.Y, fwd.X);
        var c = b.Plate + (fwd * (u.WalkLean * 0.10f - u.RecoilAnim * 0.26f - u.FlinchAnim * 0.18f)
                         + side * (MathF.Sin(u.FlinchAnim * 22f) * u.FlinchAnim * 0.09f)) * b.Px;
        float lean = fwd.X * (u.WalkLean * 0.30f - u.RecoilAnim * 0.35f - u.FlinchAnim * 0.30f);
        float r = b.R * (1f + u.FlinchAnim * 0.16f) * (m == Mark.Selected ? 1.08f : 1f);
        if (u.Cls == "DRONE") c.Y -= 3f + MathF.Sin(t * 3f + u.Bob) * 2f;
        // hands at work: the plate dips, and what is done with them stands round it
        if (does?.What == Hands.Arrive) { float fall = 1f - Util.EaseOutQuad(MathF.Min(1f, does.Age * 2.4f)); c.Y -= fall * b.Px * 1.1f; }
        else if (does?.What == Hands.Throw) { float s = does.Age * 0.24f; c += fwd * b.Px * (s < 0.1f ? -0.24f * MathF.Sin(s / 0.1f * MathF.PI * 0.5f) : 0.30f * (1f - (s - 0.1f) / 0.14f)); }
        else if (does != null && does.What != Hands.Mend) { float dip = MathF.Sin(MathF.Min(1f, does.Age * 1.4f) * MathF.PI); c.Y += dip * b.Px * (does.What == Hands.DigIn ? 0.16f : does.What == Hands.Load ? 0.06f : -0.07f); if (does.What == Hands.DigIn) r *= 1f - 0.14f * dip; }
        Vector3 Map(Vector2 v) => new(c.X + v.X - v.Y * lean, c.Y + v.Y, 0f);

        int sides = Sides(u);
        bool dim = b.Hidden && u.Team == Team.Enemy; float a = PlateInk(m, b.Hidden);
        if (u.Shadowed > 0) a *= 0.7f; if (b.Far) a = MathF.Min(a, b.Away ? 0.45f : u.Team == Team.Player ? 0.7f : 0.8f);
        bool solid = !dim && !b.Far && u.Shadowed == 0 && (m is Mark.Selected or Mark.Alert or Mark.Boss);

        Raylib.DrawLineEx(c + Vector2.Normalize(b.Ground - c) * (r * 0.9f), b.Ground, 2f, Fade(ink, 0.55f * a));      // the stem
        Disc(Map, sides, r + 2.5f, Fade(Pal.Bg, 0.55f * a), 1f);                                    // a dark seat: off any floor
        var body = m switch { Mark.Alert => Pal.Mix(ink, Pal.FoeDk, 0.30f), Mark.Boss => Pal.Mix(ink, Pal.EliteDk, Pal.Colorblind ? 0.75f : 0.55f), _ => Pal.Mix(ink, Pal.FriendDk, 0.12f) };
        Disc(Map, sides, r, solid ? Fade(body, 0.96f) : Fade(m == Mark.Suspicious ? Pal.Mix(Pal.Bg, Pal.Suspect, 0.22f) : Pal.Mix(Pal.Bg, ink, 0.10f), 0.90f * a));
        Band(Map, sides, r - (m is Mark.Dormant or Mark.Spent || dim || b.Far ? 1.6f : 2.4f), r, 0.9f, Fade(solid ? Pal.Mix(ink, Color.White, 0.15f) : ink, a), dash: m == Mark.Dormant || u.Shadowed > 0);
        if (does != null && does.What != Hands.Throw) _atWork.Add((does, c, r, a));
        if (hit > 0f) Band(Map, sides, r - 0.5f, r + 1f + 1.2f * hit, 0.9f, Fade(Color.White, 0.55f * hit * a));
        if (m == Mark.Boss) Band(Map, sides, r + 3.5f, r + 5.5f, 0.9f, Fade(ink, a));
        if (_live != null && _live.HoverValid && _live.HoverX == u.X && _live.HoverY == u.Y && _live.IsPlayerInteractive())
            Band(Map, sides, r + 1.5f, r + 3f, 0.9f, Fade(Color.White, m == Mark.Boss ? 0.5f : 0.9f));     // between two rings of its own: white on white, and the glow ate the marker

        var mark = Fade(solid ? Pal.Bg : ink, a);
        if (m is Mark.Dormant or Mark.Suspicious) BigText(m == Mark.Dormant ? "?" : "!", c, r * 1.35f, mark);
        else if (m == Mark.Asset)
        {
            bool caged = _live != null && _live.CaptiveLocked && u == _live.Vip;
            Disc(v => new Vector3(c.X + v.X, c.Y + v.Y, 0), 4, r * 0.55f, mark);
            if (caged) for (int i = -1; i <= 1; i++) Raylib.DrawLineEx(c + new Vector2(i * r * 0.5f, -r * 0.8f), c + new Vector2(i * r * 0.5f, r * 0.8f), 2f, Fade(Pal.Txt, 0.9f));
        }
        else Renderer.DrawClassGlyph(u.Cls, c, mark, r * (sides == 4 ? 0.52f : 0.66f));

        // on another floor than the one in view: an arrow to it. The word stands beside one of a group (Say.Floor)
        if (FloorSaid(g, u) != null)
        {
            var q = new Vector2(c.X - r - (m == Mark.Boss || _live != null && _live.HasHvt && u == _live.Hvt ? 20f : 8f), c.Y); float up = CutAway(g, u.X) ? 1f : -1f;       // clear of the brackets and the second ring
            Raylib.DrawCircleV(q, 8f, Fade(Pal.Bg, 0.85f));
            for (int i = 0; i < 2; i++)
            {
                var tip = q + new Vector2(0, (i * 5f - 5f) * up);
                Raylib.DrawLineEx(tip, tip + new Vector2(-4.5f, 4.5f * up), 2f, Pal.Txt); Raylib.DrawLineEx(tip, tip + new Vector2(4.5f, 4.5f * up), 2f, Pal.Txt);
            }
        }
        if (_live != null && _live.HasHvt && u == _live.Hvt && !AimedAt(u)) Brackets(c, r + 7f, Fade(Pal.VipGold, 0.75f + 0.25f * MathF.Sin(t * 4.2f)));
    }

    /// A magazine: its rounds click in round the plate one by one. Digging in: a shell closes on it. A watch: a ring goes out.
    static void AtWork(Gesture q, Vector2 c, float r, float a)
    {
        float t = q.Age, fade = Util.Clamp((1f - t) * 4f, 0f, 1f) * MathF.Max(a, 0.8f);
        if (q.What == Hands.Load)
            for (int i = 0; i < q.N; i++)
            {
                float a0 = (i + 0.12f) * 360f / q.N - 90f, a1 = (i + 0.88f) * 360f / q.N - 90f; bool there = t * 1.35f > (i + 1f) / (q.N + 1f);
                Raylib.DrawRing(c, r + 5f, r + 8.5f, a0, a1, 8, Fade(there ? Pal.Txt : Pal.TxtDim, fade * (there ? 1f : 0.35f)));
            }
        else if (q.What == Hands.DigIn)
        {
            // a six-sided shell closes on it and sits for a moment (four corners were mostly under the neighbours)
            float close = Util.EaseOutQuad(MathF.Min(1f, t * 2.2f)), rr = r + 3.5f + 20f * (1f - close), wide = 2f + 2.5f * close;
            Band(v => new Vector3(c.X + v.X, c.Y + v.Y, 0f), 6, rr, rr + wide, 0.9f, Fade(Pal.Good, fade * (0.4f + 0.6f * close)));
        }
        else if (q.What == Hands.Mend)
        {
            float close = Util.EaseOutQuad(MathF.Min(1f, t * 1.7f)), rr = r + 4f + 20f * (1f - close);
            Raylib.DrawRing(c, rr, rr + 3f, 0f, 360f, 40, Fade(Pal.Good, fade * (0.35f + 0.65f * close)));
            for (int i = 0; i < 3; i++)        // three crosses rise beside it
            {
                float s = Util.Clamp(t * 1.5f - i * 0.18f, 0f, 1f); if (s <= 0f || s >= 1f) continue;
                var p = c + new Vector2((i - 1) * r * 0.95f, r * 0.2f - s * r * 1.5f); float h = 5.5f - i % 2, al = MathF.Min(1f, (1f - s) * 2.5f);
                Raylib.DrawLineEx(p - new Vector2(h, 0), p + new Vector2(h, 0), 3f, Fade(Pal.Good, al)); Raylib.DrawLineEx(p - new Vector2(0, h), p + new Vector2(0, h), 3f, Fade(Pal.Good, al));
            }
        }
        else if (q.What == Hands.Arrive)
        {
            // a beam from above, and its shape closing on it: it is new here
            float beam = Util.Clamp(1f - t * 2.2f, 0f, 1f), rr = r + 5f + 26f * (1f - Util.EaseOutQuad(MathF.Min(1f, t * 1.6f)));
            if (beam > 0f) for (int i = 0; i < 6; i++) { float y = r + i * r * 0.9f; Raylib.DrawLineEx(c - new Vector2(0, y), c - new Vector2(0, y + r * 0.9f), 5f * beam, Fade(Pal.Foe, 0.85f * beam * (1f - i / 6f))); }
            Band(v => new Vector3(c.X + v.X, c.Y + v.Y, 0f), 4, rr, rr + 3f, 0.9f, Fade(Pal.Foe, fade));
        }
        else Raylib.DrawRing(c, r + 2f + 18f * Util.EaseOutQuad(t), r + 4.5f + 18f * Util.EaseOutQuad(t), 0f, 360f, 40, Fade(Pal.Accent, fade * (1f - 0.5f * t)));
    }

    static void BigText(string s, Vector2 c, float size, Color col)
    {
        int fs = (int)MathF.Max(13f, size);
        var m = Cfg.Measure(s, fs, 1f);
        Cfg.Text(s, new Vector2(MathF.Round(c.X - m.X * 0.5f), MathF.Round(c.Y - m.Y * 0.5f)), fs, 1f, col);
    }

    static void Brackets(Vector2 c, float r, Color col)
    {
        float l = r * 0.45f;
        for (int k = 0; k < 4; k++)
        {
            float sx = (k & 1) == 0 ? -1 : 1, sy = (k & 2) == 0 ? -1 : 1;
            var p = c + new Vector2(sx, sy) * r;
            Raylib.DrawLineEx(p, p - new Vector2(sx * l, 0), 2.5f, col); Raylib.DrawLineEx(p, p - new Vector2(0, sy * l), 2.5f, col);
        }
    }

    // ── What a marker carries ────────────────────────────────────────────────────────────────
    /// Health under the plate, rounds under that, stances to its right, names above.
    public static void DrawUnitState(Game g, List<Unit> units, Camera3D cam)
    {
        var order = FarToNear(g.Grid, units, cam);
        if (!EdgeTidy) DrawGuardLinks(g, cam);
        foreach (var u in order)
        {
            var b = MarkerAt(g.Grid, u, cam);
            if (Buried(b)) continue;
            bool plain = !b.Far || Pointed(u) || AimedAt(u);
            if (!u.Downed && (plain || u.Hp < u.MaxHp)) HpBar(u, b);
            if (plain && Renderer.ShowEnemyAmmo(u))
            {
                int clip = Math.Min(u.Weapon.Clip, 8), have = Math.Min(Math.Max(u.Ammo, 0), clip);
                for (int i = 0; i < clip; i++)
                    Raylib.DrawRectangle((int)(b.Hp.X + b.Hp.Width * 0.5f - (clip * 5 - 2) * 0.5f + i * 5), (int)(b.Hp.Y + b.Hp.Height + 1), 3, 3, i < have ? Pal.Txt : Pal.RGBA(74, 84, 100));
            }
            Tags(g, u, b);
        }
        foreach (var u in order)
        {
            if (Renderer.StatusRowSize(g, u) is not { X: > 0f } size) continue;
            var b = MarkerAt(g.Grid, u, cam); if (Buried(b) || b.Far && !u.Downed && !Pointed(u) && !AimedAt(u)) continue;
            var at = new Vector2(b.Ground.X - size.X * 0.5f, b.Ground.Y + b.Px * 0.26f + 4f);
            _asked.Add(new Asked { Rank = Say.Status, Who = u, Size = size, Climb = 1, Spots = new[] { at, at + new Vector2(0, size.Y + 3f), at + new Vector2(0, 2f * size.Y + 6f) },
                                   Draw = (r, _) => Renderer.DrawUnitStatusChips(g, u, new Vector2(r.X + r.Width * 0.5f, r.Y - 24f)) });
        }
        DrawShot(g, cam);
        DrawVerbMarks(g, cam);
        if (!_wordsHeld) DrawWords(g, cam);                            // a staged frame of nothing but units
    }

    /// The shot being weighed: who fires, at whom, and the chance, at the target where the eye already
    /// is. The card beside it explains the number.
    static void DrawShot(Game g, Camera3D cam)
    {
        var a = g.Selected;
        var d = g.AimMode || g.ShowOdds ? Weighed(g) : null;
        if (a == null || d == null || !a.Alive || !d.Alive || !Vision.Shows(d)) return;
        bool ok = g.ShowOdds && (!g.AimMode || g.AimValid);
        Color ink = ok ? Pal.Txt : Pal.TxtDim;
        MarkerBox from = MarkerAt(g.Grid, a, cam), to = MarkerAt(g.Grid, d, cam);
        var dir = Vector2.Normalize(to.Plate - from.Plate + new Vector2(0.001f, 0));
        Vector2 p0 = from.Plate + dir * (from.R + 5f), p1 = to.Plate - dir * (to.R * 1.1f + 9f);
        if (Vector2.Dot(p1 - p0, dir) > 6f)
        {
            Raylib.DrawLineEx(p0, p1, 5f, Fade(Pal.Bg, 0.55f));
            Dashes(p0, p1, 2.2f, Fade(ink, ok ? 0.95f : 0.6f), 9f, 6f, ok ? (float)Renderer.NowPublic * 1.6f : 0f);
            var s = new Vector2(-dir.Y, dir.X);
            Raylib.DrawLineEx(p1, p1 - dir * 9f + s * 6f, 2.2f, ink); Raylib.DrawLineEx(p1, p1 - dir * 9f - s * 6f, 2.2f, ink);
        }
        Brackets(to.Plate, to.R + 8f, ink);
        if (!g.ShowOdds) return;
        int hit = g.HoverOdds.HitChance;
        string t = hit + "%";
        var m = Cfg.Measure(t, 24, 1f);
        // over the plate, or under the base when the top bar is in the way
        Color band = hit >= 70 ? Pal.Good : hit >= 40 ? Pal.Accent : Pal.Foe;
        float x = to.Plate.X - m.X * 0.5f - 7f, up = to.Plate.Y - to.R - 19f - m.Y;
        _asked.Add(new Asked { Rank = Say.Odds, Who = d, Ink = band, Size = new Vector2(m.X + 14f, m.Y + 4f), Climb = -1, Spots = new[] { new Vector2(x, up), new Vector2(x, to.Ground.Y + to.Px * 0.3f + 5f) }, Draw = (r, _) =>
        {
            Raylib.DrawRectangleRec(r, Pal.RGBA(7, 11, 16, 235));
            Raylib.DrawRectangleRec(new Rectangle(r.X, r.Y + r.Height - 2f, r.Width, 2f), band);
            Cfg.Text(t, new Vector2(r.X + 7f, r.Y + 1f), 24, 1f, band);
        } });
    }

    /// Whom the armed verb would touch, and the word for what happens to them.
    static void DrawVerbMarks(Game g, Camera3D cam)
    {
        var push = Push; Push = default;
        if (EdgeTidy && g.Arming is { At: Aimed.Foe or Aimed.Ally } pick && g.Selected is { Alive: true } by)
            foreach (var e in pick.At == Aimed.Foe ? g.Enemies : g.Players)
            {
                if (!e.Alive || !Vision.Shows(e) || e.Downed && pick.At == Aimed.Foe || !g.VerbTakes(pick, by, e.X, e.Y)) continue;
                var b = MarkerAt(g.Grid, e, cam); var c = e.Downed ? b.Ground : b.Plate; float r = (e.Downed ? b.Px * 0.42f : b.R) + 3.5f + 1f * MathF.Sin((float)Renderer.NowPublic * 6f);
                Band(v => new Vector3(c.X + v.X, c.Y + v.Y, 0f), e.Downed ? 0 : Sides(e), r, r + 1.6f, 0.9f, Fade(pick.Ink(), 0.8f));
            }
        if (push.who is { Alive: true } shoved && Vision.Shows(shoved)) DrawPush(g, shoved, push.dx, push.dy, push.clear, push.ink, cam);
        if (g.Arming is not { Marks: { } marks } v || g.Selected is not { } u || !g.TgtOk) return;
        foreach (var (who, say) in g.AsFired(u, () => new List<(Unit who, string say)>(marks(g, u, g.TgtX, g.TgtY))))
        {
            if (!who.Alive || !Vision.Shows(who)) continue;
            var b = MarkerAt(g.Grid, who, cam); bool missed = say != null && say.EndsWith("MISSED");
            var ink = missed ? Pal.TxtDim : v.Id is "grenade" or "item" && who.Team == Team.Player ? Pal.Foe : v.Ink();       // a blast on our own
            if (!missed) Brackets(b.Plate, b.R + 7f, ink);
            if (say != null) WordOver(who, b, say, ink);
        }
    }

    /// Who the armed shove moves and where to, from the air pass of this frame: drawn on the floor they stand on, from their feet outward. Chest high, it ran through the health bars of a crowd.
    public static (Unit who, int dx, int dy, bool clear, Color ink) Push;
    static void DrawPush(Game g, Unit u, int dx, int dy, bool clear, Color ink, Camera3D cam)
    {
        var w = ChipWorld(g.Grid, u); Vector2 At(float d) => ToScreen(new Vector3(w.X + dx * d, w.Y + 0.05f, w.Z + dy * d), cam);
        Vector2 a = At(0.40f), b = At(clear ? 1.05f : 0.62f); float len = Vector2.Distance(a, b); if (len < 2f) return; var d = (b - a) / len; var s = new Vector2(-d.Y, d.X);
        foreach (var (wide, col) in new[] { (6f, Fade(Pal.Bg, 0.7f)), (3f, ink) })
        { Raylib.DrawLineEx(a, b, wide, col); Raylib.DrawLineEx(b + d, b - d * 9f + s * 7f, wide, col); Raylib.DrawLineEx(b + d, b - d * 9f - s * 7f, wide, col); }
        if (clear) return;
        Raylib.DrawCircleLinesV(b, 9f, Pal.Foe); Raylib.DrawLineEx(b + new Vector2(-5, -5), b + new Vector2(5, 5), 2f, Pal.Foe); Raylib.DrawLineEx(b + new Vector2(-5, 5), b + new Vector2(5, -5), 2f, Pal.Foe);
    }

    static void WordOver(Unit u, MarkerBox b, string say, Color ink)
    {
        var m = Cfg.Measure(say, 15, 1f); float x = b.Plate.X - m.X * 0.5f - 6f;
        _asked.Add(new Asked { Rank = Say.Odds, Who = u, Ink = ink, Size = new Vector2(m.X + 12f, m.Y + 5f), Climb = -1, Spots = new[] { new Vector2(x, b.Plate.Y - b.R - 14f - m.Y), new Vector2(x, b.Ground.Y + b.Px * 0.3f + 4f) }, Draw = (r, _) =>
        {
            Raylib.DrawRectangleRec(r, Pal.RGBA(7, 11, 16, 240));
            Raylib.DrawRectangleRec(new Rectangle(r.X, r.Y + r.Height - 2f, r.Width, 2f), ink);
            Cfg.Text(say, new Vector2(r.X + 6f, r.Y + 2f), 15, 1f, ink);
        } });
    }

    static void HpBar(Unit u, MarkerBox b)
    {
        var r = b.Hp;
        int per = u.MaxHp > 24 ? 4 : u.MaxHp > 10 ? 2 : 1, segs = Math.Max(1, (u.MaxHp + per - 1) / per);
        Color full = u.Team == Team.Enemy ? Pal.Foe : u.Hp * 3 <= u.MaxHp ? Pal.Suspect : Pal.Life;
        if (u.Team == Team.Enemy && u.Alert == AlertLevel.Unaware) full = DormantInk;
        Raylib.DrawRectangleRec(new Rectangle(r.X - 1.5f, r.Y - 1.5f, r.Width + 3f, r.Height + 3f), Pal.RGBA(6, 9, 13, 235));
        for (int i = 0; i < segs; i++)
        {
            float x0 = MathF.Round(r.X + r.Width * i / segs), x1 = MathF.Round(r.X + r.Width * (i + 1) / segs) - 1f;
            Raylib.DrawRectangleRec(new Rectangle(x0, r.Y, MathF.Max(1f, x1 - x0), r.Height), u.Hp > i * per ? full : Pal.RGBA(46, 54, 68));
        }
    }

    static void Tags(Game g, Unit u, MarkerBox b)
    {
        // in the order of what the next decision needs: what shoots back, what it cannot do, what it hides behind
        bool far = b.Far && !Pointed(u);                                 // on another floor: what shoots, no more
        void Tag(string s, Color c, bool urgent = false) { if (!far || urgent) Ask(s, c, urgent); }
        void Ask(string s, Color c, bool urgent) => AskTag(urgent ? Say.Urgent : Say.State, u, b, s, c);
        bool foe = u.Team == Team.Enemy;
        if (u.OnOverwatch) Tag((u.OwBrace ? "BRACE" : "OVERWATCH") + (u.ExtraReacts > 0 ? $" x{Math.Min(u.Ammo, 1 + u.ExtraReacts)}" : ""), foe ? Pal.Foe : u.OwBrace ? Pal.Good : Pal.Accent, urgent: true);
        if (!foe && g.LockedOn(u)) Tag("LOCKED ON", Pal.Foe, true);
        // pointed at: what it is doing. The shot card has no room for it, and it covers the one that says so
        if (foe && Pointed(u) && u.Routed <= 0 && DoingTag(g, u) is { } doing) Tag(doing, u.Active ? Pal.Suspect : Pal.Txt);
        if (!foe && g.FocusWord(u) is { } focus) Tag(focus, Pal.Foe);
        if (u.Carrying != null) Tag("CARRY", Pal.Good);
        if (g.OnMarch(u)) Tag(">>", Pal.Friend);
        if (u.Shadowed > 0) Tag($"SHADOW {u.Shadowed}", Pal.Friend);
        if (u.Fury > 0) Tag($"FURY {u.Fury}", Pal.Accent);
        if (foe)
        {
            if (g.ItsGuard(u)) Tag("ITS GUARD", Pal.Suspect);
            if (u.Routed > 0) Tag(g.LastOne(u) ? "SHAKEN" : "FLEES", Pal.Good);
            else if (g.PodWavering(u)) Tag("WAVERS", Pal.Suspect);      // one kill from breaking
            if (u.IsHvtGuard && g.HasHvt && g.Hvt.HvtGuarded) Tag("GUARD", Pal.VipGold);
        }
        if (u.DugIn) Tag("DUG IN", Pal.Good); else if (u.Hunkered) Tag("HUNKER", foe ? Pal.Foe : Pal.Good);
        if (foe && u.Scanned > 0) Tag("SCANNED", Pal.Friend);
        if (g.AtLedge(u.X, u.Y) && !far) Tag("LEDGE", Pal.Suspect, !foe);       // our own danger is said whatever stands there; the edge itself is hatched
        bool flag = Atlas.Tall && g.CaptiveLocked && u == g.Vip && Atlas.Floor(u.X) != Floor && !Pointed(u);       // their flag says who, and on which floor
        if (!u.Downed && !flag && FloorSaid(g.Grid, u) is { } floor) AskTag(Say.Floor, u, b, floor, Pal.Txt, once: floor);

        if (g.Warded(u)) AskOver(Say.Urgent, u, b, g.WardFailing ? "WARD FAILING" : "WARDED", Pal.Suspect);
        if (foe && (u.IsBoss || u.Cls == "ELITE") && u.Alert == AlertLevel.Alert)
        {
            // its rage is news; the name alone, over a crown, only where there is room, and the card has it
            if (u.Frenzied || u.Enraged) AskOver(Say.Urgent, u, b, u.Name + (u.Frenzied ? " FRENZIED" : " ENRAGED"), Pal.Elite);
            else if (!far && !Pointed(u) && Weighed(g) != u) AskOver(Say.Guess, u, b, u.Name, Pal.Elite);
        }
        if (g.HasHvt && u == g.Hvt && !(foe && (u.IsBoss || u.Cls == "ELITE") && u.Alert == AlertLevel.Alert)) AskOver(Say.Urgent, u, b, "TARGET", Pal.VipGold);
        if (g.Secondary == SecondaryKind.Bounty && u == g.BountyTarget) AskOver(Say.Urgent, u, b, "BONUS", Pal.VipGold);
        if (g.HasLoot && u == g.Carrier) AskOver(Say.Urgent, u, b, "DRIVE", Pal.VipGold);
        if (u.IsVip && !flag) AskOver(Say.Urgent, u, b, g.CaptiveLocked && u == g.Vip ? Pointed(u) && !g.SquadPicked ? g.CageWord : g.AssetLoud && g.SquadConcealed ? "CAPTIVE: FREEING IS LOUD" : "CAPTIVE" : g.AwaitsLift ? "WAITS FOR THE LIFT" : g.VipWaits ? "WAITS HERE" : u.Name == "CAPTIVE" ? Game.LeashHold ? "FOLLOWS" : "FREED" : "VIP", Pal.VipGold);
    }

    static string DoingTag(Game g, Unit u) =>
        g.EnemyIsSearching(u) ? "SEARCHING" : u.Active || g.DormantDoing(u) is not { } d ? null : d.StartsWith("INV") ? "INVESTIGATING" : g.HoldsTheExit(u) ? "HOLDS THE EVAC" : "ON PATROL";

    /// Who is keeping the target alive: a dashed line from it to each guard in range that is in sight.
    static void DrawGuardLinks(Game g, Camera3D cam)
    {
        if (!g.HasHvt || !g.Hvt.Alive || !g.Hvt.HvtGuarded || !Vision.Shows(g.Hvt)) return;
        var a = ToScreen(ChipWorld(g.Grid, g.Hvt), cam);
        foreach (var e in g.Enemies)
        {
            if (!e.Alive || !e.IsHvtGuard || !Vision.Shows(e) || Util.ChebyDist(e.X, e.Y, g.Hvt.X, g.Hvt.Y) > Combat.HvtGuardRange) continue;
            Dashes(a, ToScreen(ChipWorld(g.Grid, e), cam), 2f, Fade(Pal.VipGold, 0.8f));
        }
    }

    static void Dashes(Vector2 a, Vector2 b, float w, Color c, float on = 7f, float off = 5f, float phase = 0f)
    {
        float len = Vector2.Distance(a, b); if (len < 1f) return;
        var d = (b - a) / len;
        for (float s = -((on + off) * (1f - phase % 1f)); s < len; s += on + off)
        {
            float s0 = MathF.Max(0f, s), s1 = MathF.Min(len, s + on);
            if (s1 > s0) Raylib.DrawLineEx(a + d * s0, a + d * s1, w, c);
        }
    }

    // ── Last seen ────────────────────────────────────────────────────────────────────────────
    /// A contact that left the picture stays on it as a memory: hollow, dashed, no plate standing up,
    /// and the number of turns since. It is where the hostile WAS. The record is written only while it
    /// is in sight, so the mark says nothing about what happened since, an unseen death included; it goes once
    /// a soldier looks at that tile and finds nobody there. Whoever steps out of sight from a tile the squad still looks at
    /// left by the next one, before their eyes: the mark lies there, or nothing would say where the target of the mission went.
    struct Sighting { public int X, Y, Turn; public string Cls; public AlertLevel Alert; public bool Scout; }
    static readonly Dictionary<Unit, Sighting> _seen = new();
    static readonly HashSet<Unit> _inSight = new();     // shown when last asked
    /// A scout flight was bought for this mission: every hostile gets its mark as the squad lands (src/Support.cs).
    public static bool Scout;
    static byte[,] _seenFor;             // the scan these belong to; a new mission starts a new one

    public static void TrackSightings(List<Unit> hostiles)
    {
        if (!Vision.Enabled || Vision.Tile != _seenFor) { _seen.Clear(); _inSight.Clear(); _seenFor = Vision.Tile; }
        if (!Vision.Enabled) return;
        if (Scout) { Scout = false; foreach (var e in hostiles) if (e.Alive) _seen[e] = new Sighting { X = e.X, Y = e.Y, Turn = Vision.Stamp, Cls = e.Cls, Alert = e.Alert, Scout = true }; }
        foreach (var e in hostiles)
        {
            if (!Vision.Shows(e)) continue;
            _shotFrom.Remove(e);        // it was seen since it fired: one hostile, one mark
            if (e.Alive) _seen[e] = new Sighting { X = e.X, Y = e.Y, Turn = Vision.Stamp, Cls = e.Cls, Alert = e.Alert };
            else _seen.Remove(e);
        }
        foreach (var kv in new List<KeyValuePair<Unit, Sighting>>(_seen))
        {
            var (u, s) = (kv.Key, kv.Value); if (u.Alive && Vision.Shows(u) || Vision.At(s.X, s.Y) != Vision.Visible) continue;
            if (u.Alive && _inSight.Contains(u) && OneStep(s.X, s.Y, u.X, u.Y)) { (s.X, s.Y) = (u.X, u.Y); _seen[u] = s; } else _seen.Remove(u);
        }
        _inSight.Clear(); foreach (var e in hostiles) if (e.Alive && Vision.Shows(e)) _inSight.Add(e);
    }

    static bool OneStep(int ax, int ay, int bx, int by) => (ax, ay) != (bx, by) && Atlas.Apart(ax, bx) <= 1 && Math.Abs(Atlas.Dx(ax, bx)) <= 1 && Math.Abs(ay - by) <= 1;

    /// The operator has watched this one die: no mark. A death nobody saw leaves the mark, for what is not known is not told.
    public static void SawFall(Unit u) { _seen.Remove(u); _shotFrom.Remove(u); }

    /// The tiles that carry a last-seen mark now.
    public static List<(int x, int y)> LastSeen()
    {
        var l = new List<(int, int)>(); if (Vision.Tile != _seenFor) return l;       // another mission's
        foreach (var (u, s) in _seen) if (!(u.Alive && Vision.Shows(u))) l.Add((s.X, s.Y));
        return l;
    }

    /// Where the squad has it from memory, and how many turns ago that was; null if it never saw it, or has looked there since and found nobody.
    public static (int x, int y, int ago)? SightingOf(Unit u) => u != null && Vision.Enabled && Vision.Tile == _seenFor && !(u.Alive && Vision.Shows(u)) && _seen.TryGetValue(u, out var s) ? (s.X, s.Y, Math.Max(0, Vision.Stamp - s.Turn)) : null;

    /// The flight was sold as "and its kind": its marks say it in words, for the glyph is some ten pixels on a board seen whole.
    /// And how old they are, from the second turn on: a patrol has walked on.
    static string ScoutLabel(Sighting s) => (s.Cls == "ELITE" ? "BOSS" : Codex.NameFor(s.Cls)).ToUpperInvariant() + (Vision.Stamp > s.Turn ? $" -{Vision.Stamp - s.Turn}T" : "");
    public static List<string> ScoutLabels() => _seen.Values.Where(s => s.Scout).Select(ScoutLabel).ToList();
    /// Those that matter now and lie on the floor in view under a panel: one that was awake, seen in the last three rounds, the newest first.
    static List<(Sighting s, Vector2 at)> SeenUnderPanels(Grid g, Camera3D cam)
    {
        var l = new List<(Sighting s, Vector2 at)>(); if (Vision.Tile != _seenFor) return l;
        foreach (var (u, s) in _seen)
        {
            if (!Fresh(u, s) || Atlas.Tall && g.FloorAt(s.X) != Floor) continue; var c = MarkSpot(g, s, cam);
            foreach (var p in Hud.Panels) if (Raylib.CheckCollisionPointRec(c, p)) { l.Add((s, c)); break; }
        }
        l.Sort((a, b) => a.s.Turn != b.s.Turn ? b.s.Turn - a.s.Turn : a.s.X != b.s.X ? a.s.X - b.s.X : a.s.Y - b.s.Y); return l;
    }
    const int LedMarks = 2;                 // arrows at a time
    static bool Fresh(Unit u, Sighting s) => !(u.Alive && Vision.Shows(u)) && (s.Alert == AlertLevel.Alert || _live?.SeenAndLost == u) && Vision.Stamp - s.Turn <= 3;
    static Vector2 MarkSpot(Grid g, Sighting s, Camera3D cam) => ToScreen(TileWorld(s.X, s.Y, GroundY(g, s.X, s.Y) + 0.05f), cam);
    static Rectangle SeenBox(Grid g, Sighting s, Camera3D cam) { var c = MarkSpot(g, s, cam); float mr = PixelsPerUnit(cam) * 0.36f; return new(c.X - mr, c.Y - mr * 0.7f, mr * 2f, mr * 1.4f); }
    static IEnumerable<Rectangle> SeenBoxes(Grid g, Camera3D cam) => _seen.Where(k => !(k.Key.Alive && Vision.Shows(k.Key)) && !(Atlas.Tall && g.FloorAt(k.Value.X) != Floor)).Select(k => SeenBox(g, k.Value, cam));
    static string SeenLabel(Sighting s) => s.Scout ? ScoutLabel(s) : Vision.Stamp <= s.Turn ? "LAST SEEN" : $"SEEN -{Vision.Stamp - s.Turn}T";
    static void DrawLastSeen(Grid g, Camera3D cam)
    {
        var led = _live is { Phase: Phase.PlayerTurn } ? SeenUnderPanels(g, cam).Take(LedMarks).Select(l => (l.s.X, l.s.Y)).ToList() : new();
        foreach (var (u, s) in _seen)
        {
            if (u.Alive && Vision.Shows(u) || Atlas.Tall && g.FloorAt(s.X) != Floor) continue;      // the section has the other floors
            var w = TileWorld(s.X, s.Y, GroundY(g, s.X, s.Y) + 0.05f);
            var ink = Pal.Mix(s.Alert == AlertLevel.Alert ? Pal.Foe : DormantInk, Pal.TxtDim, 0.20f);
            Vector3 Map(Vector2 v) { var p = ToScreen(new Vector3(w.X + v.X, w.Y, w.Z + v.Y), cam); return new Vector3(p.X, p.Y, 0); }
            float px = 1f / PixelsPerUnit(cam);
            Disc(Map, 4, 0.44f, Fade(Pal.Bg, 0.80f));                       // a dark seat: off the lines of the floor and the walls
            Band(Map, 4, 0.40f - 2.2f * px, 0.40f, 0.9f * px, ink, dash: true);
            var c = ToScreen(w, cam); if (SignsStay) _marks.Add((SeenBox(g, s, cam), (s.X, s.Y)));
            Renderer.DrawClassGlyph(s.Scout || s.Alert == AlertLevel.Alert ? s.Cls : null, c, ink, PixelsPerUnit(cam) * 0.17f);
            if (led.Contains((s.X, s.Y)) || _live?.LostTarget is { } lost && u == _live.Hvt && (lost.x, lost.y) == (s.X, s.Y)) continue;                         // its arrow says it, or the mark of the target
            string label = SeenLabel(s);
            float half = PixelsPerUnit(cam) * 0.31f; var size = PillSize(label);
            AskPill(Say.Memory, null, label, ink, true, false, null, 0, new Vector2(c.X, c.Y + half), new Vector2(c.X, c.Y - half - size.Y), new Vector2(c.X + half * 1.5f + size.X * 0.5f, c.Y - size.Y * 0.5f), new Vector2(c.X - half * 1.5f - size.X * 0.5f, c.Y - size.Y * 0.5f));
            if (s.Scout) (_asked[^1].Sign, _asked[^1].Point) = (true, c);       // a pod on a board seen whole: its words have no room beside the marks, so on a thread
        }
    }
}
