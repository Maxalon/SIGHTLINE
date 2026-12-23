using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ OBJECTIVE BEACONS ════════════════════
/// What the mission wants, standing on the board as a mast with a name on it; past the edge of the
/// view, an arrow with the distance. HQ knows where its objectives are, so a beacon stands on ground
/// nobody has scanned too, on a dashed ring that says so. Hostiles never get one before `Vision.Shows`.
public static partial class View3D
{
    struct Beacon
    {
        public Vector2 At;                  // the world, in tiles, centre
        public int X, Y;                    // the tile
        public string Label, Note;
        public Color Ink;
        public bool ArrowOnly, Minor;       // the unit's own marker names it / not the mission itself
    }

    static List<Beacon> Beacons(Game g)
    {
        var l = new List<Beacon>();
        static string Upstairs(int x, string note) => Atlas.Floor(x) == 0 ? note : note == null ? "UPSTAIRS" : "UPSTAIRS  " + note;
        void Add(float x, float y, string s, string note, Color c, bool arrow = false, bool minor = false) =>
            l.Add(new Beacon { At = new Vector2(x + 0.5f - (int)x + Atlas.X((int)x), y + 0.5f), X = (int)x, Y = (int)y, Label = s, Note = Upstairs((int)x, note), Ink = c, ArrowOnly = arrow, Minor = minor });

        if (g.EvacZone.Count > 0)
        {
            float sx = 0, sy = 0; int n = 0;
            foreach (var t in g.EvacZone) if (!g.BeaconZone.Contains(t)) { sx += t.x; sy += t.y; n++; }
            if (n > 0) Add(sx / n, sy / n, "EVAC", null, Pal.Good);
            if (g.BeaconPlanted) Add(g.BeaconTile.x, g.BeaconTile.y, "EVAC", "FORWARD", Pal.Good);
        }
        if (g.HasTerminal && g.HackProgress < Game.HackRequired) Add(g.Terminal.x, g.Terminal.y, "TERMINAL", $"{g.HackProgress}/{Game.HackRequired}", Pal.VipGold);
        if (g.HasSabotage)
            for (int i = 0; i < g.SabotageSites.Count; i++)
                if (g.SabotageBlown.Contains(i))
                { if (g.RelayStage) Add(g.SabotageSites[i].Item1, g.SabotageSites[i].Item2, "RELAY", g.WardFailing ? "CUT - WARD FAILING" : "CUT", Pal.Good, minor: true); }
                else Add(g.SabotageSites[i].Item1, g.SabotageSites[i].Item2, g.RelayStage ? "RELAY" : "PLANT CHARGE", null, Pal.VipGold);
        if (g.HoldLive) Add(g.MainSite.Seat.x, g.MainSite.Seat.y, "HOLD", HoldNote(g), Renderer.HoldInk(g));
        if (g.HasLoot && !g.LootAboard && g.LootOnGround) Add(g.LootTile.x, g.LootTile.y, "DRIVE", null, Pal.VipGold);
        if (g.Vip != null && g.Vip.Alive && g.CaptiveLocked) Add(g.Vip.X, g.Vip.Y, "CAPTIVE", null, Pal.VipGold, arrow: true);
        if (g.HasHvt && g.Hvt.Alive && Vision.Shows(g.Hvt)) Add(g.Hvt.X, g.Hvt.Y, "TARGET", null, Pal.VipGold, arrow: true);
        if (g.CachePresent) Add(g.CacheX, g.CacheY, "INTEL", $"{g.CacheTurnsLeft} {(g.CacheTurnsLeft == 1 ? "TURN" : "TURNS")} LEFT", g.CacheTurnsLeft <= 2 ? Pal.Suspect : Pal.VipGold, minor: true);
        return l;
    }

    /// The zone's count, then what this round will do to it.
    static string HoldNote(Game g) => $"{g.HeldRounds}/{Game.HoldNeed}" + g.HoldNow() switch
    {
        Game.HoldState.Contested => "  CONTESTED",
        Game.HoldState.Taken => $"  LOSING IT {Math.Max(0, g.GroundLeft)}/{Game.GroundMax}",
        Game.HoldState.Held => "  HELD",
        _ => "  ENTER IT",
    };

    /// Where the mission wants the squad to go: its first objective, else the middle of the board.
    public static Vector2 Toward(Game g)
    {
        foreach (var b in Beacons(g)) if (!b.Minor && b.Ink.Equals(Pal.VipGold)) return b.At;
        foreach (var b in Beacons(g)) if (!b.Minor) return b.At;
        return new Vector2(g.Grid.W, g.Grid.H) * 0.5f;
    }

    /// The part of the frame the board owns: clear of the roster, the bars and the log.
    static Rectangle BoardView => new(196, Cfg.HudTopInset + 26, Cfg.ScreenW - 196 - 40, Cfg.ScreenH - Cfg.HudTopInset - Cfg.HudBotInset - 52);

    static void DrawBeacons(Game g, Camera3D cam)
    {
        if (g.Phase != Phase.PlayerTurn && g.Phase != Phase.EnemyTurn) return;
        var view = BoardView;
        float px = PixelsPerUnit(cam), t = (float)Renderer.NowPublic, pulse = 0.5f + 0.5f * MathF.Sin(t * 3f);
        _plates.Clear();
        foreach (var list in new[] { g.Players, g.Enemies })
            foreach (var u in list)
                if (u.Alive && Vision.Shows(u)) { var k = MarkerAt(g.Grid, u, cam); _plates.Add(new Rectangle(k.Plate.X - k.R, k.Plate.Y - k.R, k.R * 2f, k.R * 2f + 8f)); }
        foreach (var b in Beacons(g))
        {
            int tx = b.X, ty = b.Y;
            var w = new Vector3(b.At.X, GroundY(g.Grid, tx, ty) + 0.05f, b.At.Y);
            var p = ToScreen(w, cam);
            if (!Raylib.CheckCollisionPointRec(p, view)) { if (!(b.Minor && b.Ink.Equals(Pal.Good))) EdgeArrow(g, b, p, view); continue; }     // done: nowhere to go
            if (b.ArrowOnly) continue;

            bool scanned = Vision.At(tx, ty) != Vision.Unseen;
            float top = p.Y - px * (b.Minor ? 0.85f : 1.35f) - 10f;
            if (g.SeenUnitAt(tx, ty) != null) top -= 34f + px * 0.3f;              // over the head of whoever stands there
            top = Flag(b.Label, b.Note, new Vector2(p.X, top), b.Ink, b.Minor);
            if (!scanned)
            {
                Vector3 Map(Vector2 v) { var q = ToScreen(new Vector3(w.X + v.X, w.Y, w.Z + v.Y), cam); return new Vector3(q.X, q.Y, 0); }
                Disc(Map, 0, 0.40f, Fade(b.Ink, 0.10f + 0.06f * pulse), 0.4f);
                Band(Map, 0, 0.38f - 2f / px, 0.38f, 1f / px, Fade(b.Ink, 0.85f), dash: true);
                Dashes(p, new Vector2(p.X, top), 2f, Fade(b.Ink, 0.7f), 5f, 4f);
            }
            else Raylib.DrawRectangleGradientV((int)p.X - 1, (int)top, b.Minor ? 2 : 3, (int)(p.Y - top), Fade(b.Ink, 0.9f), Fade(b.Ink, 0.35f));
        }

        if (g.Phase == Phase.PlayerTurn && g.Selected is { Alive: true } me && !Raylib.CheckCollisionPointRec(MarkerAt(g.Grid, me, cam).Plate, view))
            EdgeArrow(g, new Beacon { At = new Vector2(me.WX + 0.5f, me.Y + 0.5f), X = me.X, Y = me.Y, Label = me.Name, Ink = Pal.Friend }, MarkerAt(g.Grid, me, cam).Plate, view);
        foreach (var e in g.Enemies)
        {
            if (!e.Alive || e.Alert != AlertLevel.Alert || !Vision.Shows(e) || g.HasHvt && e == g.Hvt) continue;
            var p = MarkerAt(g.Grid, e, cam).Plate;
            if (Raylib.CheckCollisionPointRec(p, view)) continue;
            Arrow(p, view, MarkInk(MarkOf(e, null)), 7f, out _, out _);
        }
    }

    static readonly List<Rectangle> _plates = new();   // this frame's, so two masts close together do not share a line

    /// The first height at or above `y` where a plate covers no other plate and no unit's marker.
    static float Settle(float x, float y, float wd, float h)
    {
        if (TopFloor > 0 && Raylib.CheckCollisionRecs(FloorChip, new Rectangle(x - 3, y - 3, wd + 6, h + 6))) y = FloorChip.Y + FloorChip.Height + 6;
        for (int i = 0; i < _plates.Count; i++)
            if (Raylib.CheckCollisionRecs(_plates[i], new Rectangle(x - 3, y, wd + 6, h + 3))) { y = _plates[i].Y - h - 4; i = -1; }
        _plates.Add(new Rectangle(x, y, wd, h));
        return y;
    }

    /// A name plate whose bottom centre is `foot`, or higher when another plate has that spot. Returns
    /// the height it took.
    static float Flag(string label, string note, Vector2 foot, Color ink, bool minor)
    {
        int fs = minor ? 12 : 14;
        var m = Cfg.Measure(label, fs, 1f); var n = note == null ? Vector2.Zero : Cfg.Measure(note, 12, 1f);
        float wd = MathF.Max(m.X, n.X) + 14f, h = m.Y + (note == null ? 0 : n.Y) + 6f;
        float x = MathF.Round(foot.X - wd * 0.5f), y = MathF.Round(foot.Y - h);
        y = Settle(x, y, wd, h);
        Raylib.DrawRectangleRec(new Rectangle(x, y, wd, h), Pal.RGBA(7, 11, 16, 225));
        Raylib.DrawRectangleRec(new Rectangle(x, y + h - 2, wd, 2), ink);
        Cfg.Text(label, new Vector2(MathF.Round(foot.X - m.X * 0.5f), y + 3), fs, 1f, ink);
        if (note != null) Cfg.Text(note, new Vector2(MathF.Round(foot.X - n.X * 0.5f), y + 3 + m.Y), 12, 1f, Pal.Txt);
        return y + h;
    }

    /// An arrowhead on the edge of the view, toward a point outside it.
    static void Arrow(Vector2 to, Rectangle v, Color ink, float size, out Vector2 at, out Vector2 dir)
    {
        var c = new Vector2(v.X + v.Width * 0.5f, v.Y + v.Height * 0.5f);
        var d = to - c;
        float k = MathF.Min(v.Width * 0.5f / MathF.Max(1e-3f, MathF.Abs(d.X)), v.Height * 0.5f / MathF.Max(1e-3f, MathF.Abs(d.Y)));
        at = c + d * MathF.Min(1f, k); dir = Vector2.Normalize(d);
        if (at.X > Hud.LogPanelX - 60f) at.Y = MathF.Min(at.Y, Hud.LogTop - 18f);
        Vector2 o = dir, s = new(-o.Y, o.X), a = at;
        void Tri(float r, Color col)
        { Vector2 x = a + o * r * 1.25f, y = a - o * r * 0.75f + s * r * 0.8f, z = a - o * r * 0.75f - s * r * 0.8f; Raylib.DrawTriangle(x, z, y, col); Raylib.DrawTriangle(x, y, z, col); }
        Tri(size + 4f, Fade(Pal.Bg, 0.85f)); Tri(size, ink);
    }

    static void EdgeArrow(Game g, Beacon b, Vector2 p, Rectangle view)
    {
        Arrow(p, view, b.Ink, b.Minor ? 8f : 11f, out var at, out var dir);
        var from = g.Selected ?? g.Players.Find(u => u.Alive);
        int far = from == null ? 0 : (int)MathF.Round(Util.TileDist(from.X, from.Y, b.X, b.Y));
        string note = far == 0 ? "OFF VIEW" : $"{far} TILES" + (Atlas.Floor(b.X) > 0 && b.Label != from.Name ? "  UPSTAIRS" : "");
        var m = Cfg.Measure(b.Label, 13, 1f); var n = Cfg.Measure(note, 12, 1f);
        float wd = MathF.Max(m.X, n.X), h = m.Y + n.Y;
        var o = at - dir * (18f + MathF.Abs(dir.X) * wd * 0.5f + MathF.Abs(dir.Y) * h * 0.5f);
        o.Y = Settle(MathF.Round(o.X - wd * 0.5f) - 6, MathF.Round(o.Y - h * 0.5f) - 2, wd + 12, h + 4) + 2 + h * 0.5f;
        Raylib.DrawRectangleRec(new Rectangle(MathF.Round(o.X - wd * 0.5f) - 6, MathF.Round(o.Y - h * 0.5f) - 2, wd + 12, h + 4), Pal.RGBA(7, 11, 16, 215));
        Cfg.Text(b.Label, new Vector2(MathF.Round(o.X - m.X * 0.5f), MathF.Round(o.Y - h * 0.5f)), 13, 1f, b.Ink);
        Cfg.Text(note, new Vector2(MathF.Round(o.X - n.X * 0.5f), MathF.Round(o.Y - h * 0.5f + m.Y)), 12, 1f, Pal.Txt);
    }
}
