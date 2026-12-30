using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ SHOT AT FROM OUT OF SIGHT ════════════════════
/// Somebody nobody sees shoots at the squad. What the squad knows then: who was shot at, from which side, what kind of gun by its sound
/// and very roughly how far. That stands beside the one who was shot at, with what answers it, until the squad's next turn is over: the
/// marks point at them down the line of the shot. Never the shooter, its class or its tile: the round, too, is drawn only as it comes in.
/// It goes when the shooter is seen, or when somebody looks at the place it fired from.
public static partial class View3D
{
    internal readonly record struct ShotMark(Unit At, int X, int Y, Vector2 To, string Gun, string Far, int Floors, int FromX, int FromY, int Turn);
    static readonly Dictionary<Unit, ShotMark> _shotFrom = new(); static byte[,] _shotFor;

    /// The kind of gun, as it sounds.
    public static string GunHeard(Unit by) => by.Weapon.Kind switch { WeaponKind.Sniper => "SNIPER", WeaponKind.Shotgun => "SHOTGUN", WeaponKind.Lmg => "LMG", WeaponKind.Smg => "SMG", _ => "RIFLE" };

    public static void NoteShot(Unit by, Unit at, int turn)
    {
        if (!Vision.Enabled || Vision.Shows(by)) return;
        if (Vision.Tile != _shotFor) { _shotFrom.Clear(); _shotFor = Vision.Tile; }
        var to = new Vector2(by.WX - at.WX, by.Y - at.Y); if (to != Vector2.Zero) to = Vector2.Normalize(to);
        float d = Util.TileDist(by.X, by.Y, at.X, at.Y);
        _shotFrom[by] = new(at, at.X, at.Y, to, GunHeard(by), d < 10f ? "NEAR" : d < 15f ? "10+ TILES" : "15+ TILES", Atlas.Floor(by.X) - Atlas.Floor(at.X), by.X, by.Y, turn);
    }

    internal static List<ShotMark> ShotMarks(Game g)
    {
        var l = new List<ShotMark>(); if (!Vision.Enabled || Vision.Tile != _shotFor) return l;
        foreach (var (u, s) in _shotFrom)
            if (g.Turn - s.Turn <= 1 && Vision.At(s.FromX, s.FromY) != Vision.Visible && !(u.Alive && Vision.Shows(u))) l.Add(s);
        return l;
    }

    /// Whoever was shot at may have walked off since, or been carried: the mark stays where the shot came in, and names nobody then.
    static bool Left(ShotMark s) => (s.At.X, s.At.Y) != (s.X, s.Y);
    internal static string ShotWord(ShotMark s) => $"UNSEEN {s.Gun} {(Left(s) ? "AIMED HERE" : "ON " + s.At.Name)}, {s.Far}" + (s.Floors > 0 ? ", FROM ABOVE" : s.Floors < 0 ? ", FROM BELOW" : "");
    /// What helps against somebody who cannot be shot back at. Smoke only while one of the squad has some.
    internal static string ShotAnswer(Game g) =>
        g.Players.Any(p => p.Alive && !p.Downed && Enumerable.Range(0, 2).Any(i => p.UtilityIn(i) == ItemKind.Smoke && p.ChargeIn(i) > 0)) ? "A WALL OR SMOKE BETWEEN STOPS IT" : "A WALL BETWEEN STOPS IT";

    static void DrawShotMarks(Game g, Camera3D cam, Rectangle view)
    {
        float pulse = 0.5f + 0.5f * MathF.Sin((float)Renderer.NowPublic * 4f);
        var said = new HashSet<(int, int, string)>(); var told = new HashSet<(int, int)>();       // what helps is the same for every shot at one place: said once
        foreach (var s in ShotMarks(g))
        {
            var w = TileWorld(s.X, s.Y, GroundY(g.Grid, s.X, s.Y) + 0.05f); var c = ToScreen(w, cam);
            if (!InPlainView(c, view)) { EdgeArrow(g, new Beacon { At = new Vector2(Atlas.X(s.X) + 0.5f, s.Y + 0.5f), X = s.X, Y = s.Y, Label = Left(s) ? $"UNSEEN {s.Gun} AIMED HERE" : $"{s.At.Name}: {s.Gun} FIRE", Ink = Pal.Foe }, c, view); continue; }
            if (Atlas.Tall && g.Grid.FloorAt(s.X) != Floor) continue;
            Vector2 On(float along, float aside) => ToScreen(new Vector3(w.X + s.To.X * along - s.To.Y * aside, w.Y, w.Z + s.To.Y * along + s.To.X * aside), cam);
            if (s.To != Vector2.Zero)
                for (int i = 0; i < 3; i++)
                {
                    float r = 0.75f + 0.42f * i; var ink = Fade(Pal.Foe, 1f - 0.14f * i - 0.18f * pulse);
                    foreach (int side in new[] { -1, 1 }) { Raylib.DrawLineEx(On(r, 0f), On(r + 0.26f, 0.28f * side), 8f, Fade(Pal.Bg, 0.6f)); Raylib.DrawLineEx(On(r, 0f), On(r + 0.26f, 0.28f * side), 4f, ink); }
                    Vector2 a = On(r + 0.26f, 0.28f), b = On(r + 0.26f, -0.28f), tip = On(r, 0f), lo = Vector2.Min(tip, Vector2.Min(a, b)), hi = Vector2.Max(tip, Vector2.Max(a, b));
                    _signs.Add(new Rectangle(lo.X - 2f, lo.Y - 2f, hi.X - lo.X + 4f, hi.Y - lo.Y + 4f));       // no word on them
                }
            if (said.Add((s.X, s.Y, ShotWord(s)))) Sign(ShotWord(s), told.Add((s.X, s.Y)) ? ShotAnswer(g) : "", On(s.To == Vector2.Zero ? 0f : 2.1f, 0f), c);
        }
    }

    /// The words at the outer end of the marks, away from whoever they point at.
    static void Sign(string word, string note, Vector2 end, Vector2 from)
    {
        var m = Cfg.Measure(word, 13, 1f); var n = note == "" ? Vector2.Zero : Cfg.Measure(note, 12, 1f); var z = new Vector2(MathF.Ceiling(MathF.Max(m.X, n.X)) + 14f, MathF.Ceiling(m.Y + n.Y) + 5f);
        Vector2 under = new(end.X - z.X * 0.5f, end.Y + 6f), over = new(end.X - z.X * 0.5f, end.Y - z.Y - 6f), right = new(end.X + 10f, end.Y - z.Y * 0.5f), left = new(end.X - z.X - 10f, end.Y - z.Y * 0.5f), d = end - from;
        var (near, far) = d.Y >= 0f ? (under, over) : (over, under); var (side, other) = d.X >= 0f ? (right, left) : (left, right);
        _asked.Add(new Asked { Rank = Say.Pointer, Sign = true, Size = z, Ink = Pal.Foe, Point = end, Spots = MathF.Abs(d.X) > MathF.Abs(d.Y) ? new[] { side, near, far, other } : new[] { near, side, other, far }, Draw = (r, quiet) =>
        {
            if (quiet) return;
            Raylib.DrawRectangleRec(r, Pal.RGBA(7, 11, 16, 225)); Raylib.DrawRectangleRec(new Rectangle(r.X, r.Y, 2, r.Height), Pal.Foe);
            Cfg.Text(word, new Vector2(r.X + 7f, r.Y + 2f), 13, 1f, Pal.Foe); if (note != "") Cfg.Text(note, new Vector2(r.X + 7f, r.Y + 2f + m.Y), 12, 1f, Pal.Txt);
        } });
    }
}
