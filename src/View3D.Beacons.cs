using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ OBJECTIVE BEACONS ════════════════════
/// What the mission wants, standing on the board as a mast with a name on it; past the edge of the
/// view, an arrow with the distance. HQ knows where its objectives are, so a beacon stands on ground
/// nobody has scanned too, on a dashed ring that says so. Hostiles never get one before `Vision.Shows`.
public static partial class View3D
{
    internal struct Beacon
    {
        public Vector2 At;                  // the world, in tiles, centre
        public int X, Y;                    // the tile
        public string Label, Note;
        public string More;                 // the whole of a long note: under the pointer only
        public Color Ink;
        public bool ArrowOnly, Minor;       // the unit's own marker names it / not the mission itself
    }

    internal static List<Beacon> Beacons(Game g)
    {
        var l = new List<Beacon>();
        static string Upstairs(int x, string note) => Atlas.Floor(x) == 0 ? note : note == null ? FloorName(Atlas.Floor(x)) : FloorName(Atlas.Floor(x)) + "  " + note;
        void Add(float x, float y, string s, string note, Color c, bool arrow = false, bool minor = false) =>
            l.Add(new Beacon { At = new Vector2(x + 0.5f - (int)x + Atlas.X((int)x), y + 0.5f), X = (int)x, Y = (int)y, Label = s, Note = Upstairs((int)x, note), Ink = c, ArrowOnly = arrow, Minor = minor });

        bool At(int i) => g.CanHack(g.Selected) && g.Grid.Near(g.Selected.X, g.Selected.Y, g.SabotageSites[i].Item1, g.SabotageSites[i].Item2, 1);
        if (g.EvacZone.Count > 0)
        {
            float sx = 0, sy = 0; int n = 0;
            foreach (var t in g.EvacZone) { sx += t.x; sy += t.y; n++; }
            if (n > 0) Add(sx / n, sy / n, "EVAC", g.EvacNote, Pal.Good);
        }
        if (g.HasTerminal && g.HackProgress < Game.HackRequired)
        {
            string how = g.WorkNote(g.Terminal.x, g.Terminal.y, "HACK"), more = null; if (Atlas.Tall && Atlas.Floor(g.Terminal.x) != Floor) (how, more) = ("", how.Length > 0 ? how : null);      // on another floor: a short sign, it lies among the units of this one
            Add(g.Terminal.x, g.Terminal.y, "TERMINAL", $"{g.HackProgress}/{Game.HackRequired}  {how}".TrimEnd(), Pal.VipGold); l[^1] = l[^1] with { More = more };
        }
        if (g.HasSabotage)
            for (int i = 0; i < g.SabotageSites.Count; i++)
                if (g.SabotageBlown.Contains(i))
                { if (g.RelayStage) Add(g.SabotageSites[i].Item1, g.SabotageSites[i].Item2, "RELAY", g.WardFailing ? "CUT - WARD FAILING" : "CUT", Pal.Good, minor: true); }
                else if (g.ChargeWaits(i)) Add(g.SabotageSites[i].Item1, g.SabotageSites[i].Item2, g.RelayStage ? "RELAY" : "PLANT CHARGE", At(i) ? "PRESS [H]" : g.WorkerAt(g.SabotageSites[i].Item1, g.SabotageSites[i].Item2) is { } able ? $"{able.Name} CAN {(g.RelayStage ? "CUT IT" : "PLANT IT")}" : null, Pal.VipGold);
        if (g.LiftOn)
            for (int i = 0; i < g.SabotageSites.Count; i++)
                if (g.RelayNote(i) is { } note)
                {
                    var (rx, ry) = g.SabotageSites[i]; l.RemoveAll(b => b.X == rx && b.Y == ry); int cut = note.IndexOf(" - LIFT");       // what to do now; what it costs not to stands in the bar on top and under the pointer
                    Add(rx, ry, g.RoofFight ? "RELAY" : g.RelayName(i), cut < 0 ? note : note[..cut], i == g.LitRelay ? Pal.VipGold : Pal.Suspect, minor: i != g.LitRelay);
                    if (cut >= 0) l[^1] = l[^1] with { More = note[(cut + 3)..] };
                }
        if (g.CallTile is { } call) Add(call.x, call.y, "TARGET", "THE LIFT IS HEADING HERE", Pal.VipGold);
        else if (g.LostTarget is { } lost) Add(lost.x, lost.y, "TARGET", lost.ago == 0 ? "LAST SEEN HERE" : $"LAST SEEN HERE {lost.ago} {(lost.ago == 1 ? "TURN" : "TURNS")} AGO", Pal.VipGold);
        if (g.HoldLive) Add(g.MainSite.Seat.x, g.MainSite.Seat.y, "HOLD", HoldNote(g), Renderer.HoldInk(g));
        if (g.HasLoot && !g.LootAboard && g.LootOnGround) Add(g.LootTile.x, g.LootTile.y, "DRIVE", g.CanGrab(g.Selected) ? "NOT YOURS YET: GRAB [H]" : g.WorkerAt(g.LootTile.x, g.LootTile.y) is { } near ? $"{near.Name} CAN GRAB IT" : null, Pal.VipGold);
        if (g.Vip != null && g.Vip.Alive && g.CaptiveLocked) Add(g.Vip.X, g.Vip.Y, "CAPTIVE", null, Pal.VipGold, arrow: !Atlas.Tall || Atlas.Floor(g.Vip.X) == Floor);      // on another floor a flag to click, like a relay
        if (g.HasHvt && g.Hvt.Alive && Vision.Shows(g.Hvt)) Add(g.Hvt.X, g.Hvt.Y, "TARGET", null, Pal.VipGold, arrow: true);
        if (g.CachePresent) Add(g.CacheX, g.CacheY, g.CacheIsSupplies ? "SUPPLIES" : "INTEL", g.CacheIsSupplies ? g.SuppliesSay : (g.HoverValid && (g.HoverX, g.HoverY) == (g.CacheX, g.CacheY) ? "STEP ON IT  " : "") + $"{g.CacheTurnsLeft} {(g.CacheTurnsLeft == 1 ? "TURN" : "TURNS")} LEFT", !g.CacheIsSupplies && g.CacheTurnsLeft <= 2 ? Pal.Suspect : Pal.VipGold, minor: true);
        if (g.CachePresent) l[^1] = l[^1] with { More = g.CacheIsSupplies ? "STEP ON IT: FULL CLIP, ALL ITEMS, CLASS ACTION READY" : "INTEL BUYS GEAR BETWEEN MISSIONS" };
        return l;
    }

    /// Known higher ground stands before the place, so a pointer on it would mean the ground in front: it is shown and picked like one nobody has scanned.
    static bool Behind(Game g, Beacon b)
    {
        if (!HiddenMarks || Atlas.Tall && Atlas.Floor(b.X) != Floor) return false; var cam = g.Cam3D;
        return PickTile(g.Grid, ToScreen(new Vector3(b.At.X, GroundY(g.Grid, b.X, b.Y) + 0.05f, b.At.Y), cam), cam, out int x, out int y) && (x, y) != (b.X, b.Y) && GroundY(g.Grid, x, y) > GroundY(g.Grid, b.X, b.Y);
    }
    /// SIGHTLINE_HIDDENMARKS=0: a scanned place behind higher ground has no ring, and a click on it goes to the ground in front.
    public static bool HiddenMarks = true;

    /// The dashed ring of a place nobody has scanned lies on the ground, for nobody knows how high it is. Known higher ground before it took the pointer away from it,
    /// and the squad was sent to the tile beside the INTEL.
    public static (int x, int y)? UnseenMarkAt(Game g, Vector2 m)
    {
        if (Vision.Tile == null || !Vision.Enabled) return null;
        var r = ToRay(m, g.Cam3D); if (r.Direction.Y > -1e-6f) return null;
        foreach (var b in Beacons(g))
        {
            if (b.ArrowOnly || !g.Grid.InBounds(b.X, b.Y) || Vision.At(b.X, b.Y) != Vision.Unseen && !Behind(g, b) || Atlas.Tall && Atlas.Floor(b.X) != Floor) continue;
            var p = r.Position + r.Direction * ((GroundY(g.Grid, b.X, b.Y) + 0.05f - r.Position.Y) / r.Direction.Y);
            if (Vector2.Distance(new Vector2(p.X, p.Z), b.At) <= 0.40f) return (b.X, b.Y);
        }
        return null;
    }

    /// Where the places of the mission are on the picture, and where one was seen last, for the log to keep off them: a pointer on the log is not on the place under it.
    public static List<Rectangle> PlaceBoxes(Game g)
    {
        var l = new List<Rectangle>();
        foreach (var b in Beacons(g)) if (!b.ArrowOnly && g.Grid.InBounds(b.X, b.Y) && (!Atlas.Tall || Atlas.Floor(b.X) == Floor)) l.Add(TileBox(g, b.X, b.Y));
        if (Vision.Tile == _seenFor) foreach (var (u, s) in _seen) if (Fresh(u, s) && g.Grid.InBounds(s.X, s.Y) && (!Atlas.Tall || Atlas.Floor(s.X) == Floor)) l.Add(TileBox(g, s.X, s.Y));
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
    static Rectangle BoardView => new(196, Cfg.HudTopInset + 26, Cfg.ScreenW - 196 - (Atlas.Tall ? 212 : 40), Cfg.ScreenH - Cfg.HudTopInset - Cfg.HudBotInset - 52);

    /// Can a point be pointed at where it is? In a tower a place is in plain view well outside that part, between the
    /// cards and beside the bar: an arrow at the edge, with a distance, would send the eye away from it.
    /// A soldier's own plate is in view wherever it is drawn whole and no card covers its middle.
    static bool InPlainView(Vector2 p, Rectangle view, bool body = false, bool place = false)
    {
        float m = body ? 0f : 12f, side = body ? 26f : 12f, c = body ? 0f : 10f, b = body ? 30f : 0f;
        if (Atlas.Tall && FloorChip is var s && Raylib.CheckCollisionPointRec(p, new Rectangle(s.X - b, s.Y - b, s.Width + 2f * b, s.Height + 2f * b))) return false;      // the section lies over it, or over the brackets round it
        if (Raylib.CheckCollisionPointRec(p, view)) return true;
        return (body || place || Atlas.Tall) && p.X > side && p.X < Cfg.ScreenW - side && p.Y > Cfg.HudTopInset + m && p.Y < WordFloor - m
            && !Hud.Cards.Exists(k => p.X > k.X - c && p.X < k.X + k.Width + c && p.Y > k.Y - c && p.Y < k.Y + k.Height + c);
    }

    /// What was drawn this frame about a place out of view, arrowheads and their words: a click there looks at the place and orders nobody.
    static readonly List<(Rectangle R, int X, int Y)> _pointers = new();
    public static (int x, int y)? PointerAt(Vector2 m)
    {
        for (int i = _pointers.Count - 1; i >= 0; i--) if (Raylib.CheckCollisionPointRec(m, _pointers[i].R)) return (_pointers[i].X, _pointers[i].Y);
        return null;
    }
    /// The flags of what the mission wants. The tile behind such a flag is not the place it names.
    static readonly List<(Rectangle R, int X, int Y)> _flags = new();
    public static (int x, int y)? FlagAt(Vector2 m)
    {
        foreach (var f in _flags) if (Raylib.CheckCollisionPointRec(m, f.R)) return (f.X, f.Y);
        return null;
    }
    /// What the mission wants on another floor, by the thing itself and not by its flag: seen past the edge of the floor in view or through an open hall. What stands on the floor in view is picked by its tile.
    public static (int x, int y)? BodyAt(Game g, Vector2 m)
    {
        if (!Atlas.Tall) return null;
        var done = g.HasSabotage ? g.SabotageBlown.Select(i => (g.SabotageSites[i].Item1, g.SabotageSites[i].Item2)) : Enumerable.Empty<(int, int)>();       // a relay that is cut has its flag and its model still
        foreach (var (x, y) in Wanted(g).Select(b => (b.x, b.y)).Concat(done))
            if (Atlas.Floor(x) != Floor && BodyBox(g, x, y) is { } r && Raylib.CheckCollisionPointRec(m, r)) return (x, y);
        return null;
    }
    /// Where its model stands in the picture; null when it is not drawn.
    public static Rectangle? BodyBox(Game g, int x, int y)
    {
        if (Vision.At(x, y) == Vision.Unseen || CutAway(g.Grid, x) || Shown(g.Grid, Atlas.X(x), y) != (x, y) || g.SeenUnitAt(x, y) != null) return null;
        var foot = TileWorld(x, y, GroundY(g.Grid, x, y)); Vector2 a = ToScreen(foot, g.Cam3D), b = ToScreen(foot with { Y = foot.Y + 1f }, g.Cam3D); float r = PixelsPerUnit(g.Cam3D) * 0.35f;
        return new(a.X - r, b.Y, 2f * r, a.Y - b.Y + r);
    }
    public static bool HasFlag(Game g, int x, int y) => Beacons(g).Exists(b => (b.X, b.Y) == (x, y) && !b.ArrowOnly);
    public static Vector2? FlagSpot(int x, int y) => _flags.FindIndex(f => (f.X, f.Y) == (x, y)) is >= 0 and var i ? new(_flags[i].R.X + _flags[i].R.Width / 2, _flags[i].R.Y + _flags[i].R.Height / 2) : null;
    public static void StageFlag(Rectangle? r, int x, int y) { _flags.Clear(); if (r is { } at) _flags.Add((at, x, y)); }
    /// For the self-test: would brackets round somebody here be drawn, or an arrow at the edge?
    public static bool BracketsAt(Vector2 p) => InPlainView(p, BoardView, body: true);
    /// Self-tests draw no frame.
    public static void StagePointer(Rectangle? r, int x, int y) { _pointers.Clear(); if (r is { } at) _pointers.Add((at, x, y)); }
    static Rectangle Head(Vector2 at, float size) => new(at.X - size - 6f, at.Y - size - 6f, 2f * size + 12f, 2f * size + 12f);

    static void DrawBeacons(Game g, Camera3D cam)
    {
        _pointers.Clear(); Heads.Clear(); _flags.Clear(); _held.Clear(); Masts.Clear(); _places.Clear();
        if (g.Phase != Phase.PlayerTurn && g.Phase != Phase.EnemyTurn) return;
        var view = BoardView;
        foreach (var u in AllUnits(g)) if (u.Alive && Vision.Shows(u)) { var b = MarkerAt(g.Grid, u, cam); _held.Add(FootOf(b)); if (!u.Downed) _held.Add(Face(b)); }
        float px = PixelsPerUnit(cam), t = (float)Renderer.NowPublic, pulse = 0.5f + 0.5f * MathF.Sin(t * 3f);
        var all = Beacons(g);
        // several of a kind on several floors (charges, relays): one flag, for this floor's or else the nearest floor's. The section has them all
        int Off(Beacon b) => Math.Abs(Atlas.Floor(b.X) - Floor);
        if (Atlas.Tall) all.RemoveAll(b => b.Ink.Equals(Pal.VipGold) && all.Exists(o => o.Label == b.Label && (Off(o) < Off(b) || Off(o) == Off(b) && Atlas.Floor(o.X) > Atlas.Floor(b.X))));
        // shells on the way, last: where, and when. On this floor, or where they come down on one of ours; the section has the others
        foreach (var s in g.Strikes)
            if (!Atlas.Tall || Atlas.Floor(s.X) == Floor || g.Players.Any(p => p.Alive && g.Grid.Near(p.X, p.Y, s.X, s.Y, Game.SiegeRadius)))
                all.Add(new Beacon { At = new Vector2(Atlas.X(s.X) + 0.5f, s.Y + 0.5f), X = s.X, Y = s.Y, Label = Atlas.Floor(s.X) > 0 && Atlas.Floor(s.X) != Floor ? $"STRIKE, {FloorName(Atlas.Floor(s.X))}" : "STRIKE", Note = "LANDS " + g.StrikeWhen(s), Ink = Pal.Foe });
        foreach (var b in all)
        {
            int tx = b.X, ty = b.Y;
            if (b.Minor && Atlas.Tall && Atlas.Floor(tx) != Floor) continue;       // the section has it
            var w = new Vector3(b.At.X, GroundY(g.Grid, tx, ty) + 0.05f, b.At.Y);
            var p = ToScreen(w, cam);
            // one who wears the name on a plate is in view when that is, as with everybody else
            if (b.ArrowOnly && g.SeenUnitAt(tx, ty) is { } wears && InPlainView(MarkerAt(g.Grid, wears, cam).Plate, view, body: true)) continue;
            if (!InPlainView(p, view, place: !b.ArrowOnly && b.Label != "STRIKE" && !b.Label.StartsWith("STRIKE,"))) { if (!(b.Minor && b.Ink.Equals(Pal.Good))) EdgeArrow(g, b, p, view); continue; }     // done: nowhere to go
            if (b.ArrowOnly) continue;

            bool scanned = Vision.At(tx, ty) != Vision.Unseen;
            float top = p.Y - px * (b.Minor ? 0.85f : 1.35f) - 10f;
            if (g.SeenUnitAt(tx, ty) != null) top -= 34f + px * 0.3f;              // over the head of whoever stands there
            if (!Atlas.Tall || Atlas.Floor(tx) == Floor) _places.Add((TileBox(g, tx, ty), (tx, ty))); _places.Add((new Rectangle(p.X - 5f, top, 10f, MathF.Max(0f, p.Y - top)), (tx, ty)));
            void Mast(float to)
            {
                if (Atlas.Tall && Atlas.Floor(tx) != Floor)             // over or under this floor: no ring, it would lie on the wrong one
                {
                    float d = Atlas.Floor(tx) > Floor ? -1f : 1f; var ink = Fade(b.Ink, 0.8f);
                    foreach (var (a, z) in Seen(p.X, MathF.Min(to, p.Y), MathF.Max(to, p.Y))) Dashes(new Vector2(p.X, z), new Vector2(p.X, a), 2f, ink, 5f, 4f);
                    Raylib.DrawLineEx(p + new Vector2(-6f, 0f), p + new Vector2(0f, 6f * d), 2f, ink); Raylib.DrawLineEx(p + new Vector2(6f, 0f), p + new Vector2(0f, 6f * d), 2f, ink);
                }
                else if (!scanned || Behind(g, b))
                {
                    Vector3 Map(Vector2 v) { var q = ToScreen(new Vector3(w.X + v.X, w.Y, w.Z + v.Y), cam); return new Vector3(q.X, q.Y, 0); }
                    Disc(Map, 0, 0.40f, Fade(b.Ink, 0.10f + 0.06f * pulse), 0.4f);
                    Band(Map, 0, 0.38f - 2f / px, 0.38f, 1f / px, Fade(b.Ink, 0.85f), dash: true);
                    foreach (var (a, z) in Seen(p.X, MathF.Min(to, p.Y), MathF.Max(to, p.Y))) Dashes(new Vector2(p.X, z), new Vector2(p.X, a), 2f, Fade(b.Ink, 0.7f), 5f, 4f);
                }
                else foreach (var (a, z) in Seen(p.X, MathF.Min(to, p.Y), MathF.Max(to, p.Y))) Raylib.DrawRectangleGradientV((int)p.X - 1, (int)a, b.Minor ? 2 : 3, (int)(z - a), At(a), At(z));
                Color At(float y) => Fade(b.Ink, 0.9f - 0.55f * MathF.Abs(y - to) / MathF.Max(1f, MathF.Abs(p.Y - to)));
            }
            AskFlag(b.Label, b.Note, new Vector2(p.X, top), p, (tx, ty), b.Ink, b.Minor, Mast, b.Label.StartsWith("STRIKE") ? null : (tx, ty), b.More);
        }

        if (g.Phase == Phase.PlayerTurn && g.Selected is { Alive: true } me && !InPlainView(MarkerAt(g.Grid, me, cam).Plate, view, body: true))
            EdgeArrow(g, new Beacon { At = new Vector2(me.WX + 0.5f, me.Y + 0.5f), X = me.X, Y = me.Y, Label = me.Name, Ink = Pal.Friend }, MarkerAt(g.Grid, me, cam).Plate, view);
        void Point(Unit u, string word, Color ink)
        {
            if (SignsStay && AimedAt(u)) return;                    // the sights are on it: they have the brackets, and the card says who it is
            var b = MarkerAt(g.Grid, u, cam);
            if (InPlainView(b.Plate, view, body: true)) { Brackets(b.Plate, b.R + 8f, Fade(ink, 0.55f + 0.45f * pulse)); AskPill(Say.Urgent, u, word, ink, true, false, null, -1, new Vector2(b.Plate.X, b.Plate.Y - b.R - 29f)); }
            else EdgeArrow(g, new Beacon { At = new Vector2(u.WX + 0.5f, u.Y + 0.5f), X = u.X, Y = u.Y, Label = word, Ink = ink }, b.Plate, view);
        }
        if (g.Arriving is { } boss) Point(boss, "MID-BOSS", Pal.Elite);
        else if (g.MarchFoe is { } met) Point(met, "CONTACT", MarkInk(MarkOf(met, null)));       // what stopped the march
        // the marked edge is out of the picture: an arrow to the nearest of it
        if (g.WhenceRim.Count > 0 && !g.WhenceRim.Any(t => InPlainView(ToScreen(TileWorld(t.x, t.y, 0f), cam), view)))
        {
            var mid = new Vector2(view.X + view.Width * 0.5f, view.Y + view.Height * 0.5f); var (x, y, _, _) = g.WhenceRim.MinBy(t => Vector2.Distance(ToScreen(TileWorld(t.x, t.y, 0f), cam), mid));
            EdgeArrow(g, new Beacon { At = new Vector2(x + 0.5f, y + 0.5f), X = x, Y = y, Label = "INBOUND", Ink = Pal.Foe }, ToScreen(TileWorld(x, y, 0f), cam), view);
        }
        AskHeard(g, cam, view); DrawShotMarks(g, cam, view);
        // a mark of memory under a panel: a small arrow in its own words, for the two newest
        if (g.Phase == Phase.PlayerTurn) foreach (var (s, at) in SeenUnderPanels(g.Grid, cam).Take(LedMarks)) EdgeArrow(g, new Beacon { X = s.X, Y = s.Y, Label = SeenLabel(s), Ink = DormantInk, Minor = true }, at, view);
        foreach (var e in g.Enemies)
        {
            if (!e.Alive || e.Alert != AlertLevel.Alert || !Vision.Shows(e) || g.HasHvt && e == g.Hvt) continue;
            var p = MarkerAt(g.Grid, e, cam).Plate;
            if (InPlainView(p, view, body: true)) continue;
            Arrow(p, view, MarkInk(MarkOf(e, null)), 7f, default, out var tip, out _); _pointers.Add((Head(tip, 7f), e.X, e.Y));
        }
    }

    /// The stretches of a sign's mast that stand on the picture: it passes behind everybody's plate and health bar.
    static readonly List<(float x, float a, float z)> Masts = new();         // harness read: those of the last frame
    static List<(float a, float z)> Seen(float x, float from, float to)
    {
        var l = new List<(float a, float z)> { (from, to) };
        foreach (var r in _bodies.Select(b => b.r).Concat(_cuts.Where(c => c.Y + c.Height != from || MathF.Abs(x - c.X - c.Width * 0.5f) > c.Width * 0.5f)))
        {
            if (x < r.X - 4f || x > r.X + r.Width + 4f) continue; float a = r.Y - 4f, z = r.Y + r.Height + 4f;
            for (int i = l.Count - 1; i >= 0; i--)
            {
                var s = l[i]; if (s.z <= a || s.a >= z) continue; l.RemoveAt(i);
                if (a - s.a > 3f) l.Add((s.a, a)); if (s.z - z > 3f) l.Add((z, s.z));
            }
        }
        l.RemoveAll(s => s.z <= s.a); foreach (var (a, z) in l) Masts.Add((x, a, z)); return l;
    }

    /// A name plate whose bottom centre is `foot`, or higher when a word or a marker has that spot.
    static void AskFlag(string label, string note, Vector2 foot, Vector2 at, (int x, int y) tile, Color ink, bool minor, Action<float> mast, (int x, int y)? place = null, string more = null)
    {
        int fs = minor ? 12 : 14;
        var m = Cfg.Measure(label, fs, 1f); var n = note == null ? Vector2.Zero : Cfg.Measure(note, 12, 1f);
        float wd = MathF.Max(m.X, n.X) + 14f, h = m.Y + (note == null ? 0 : n.Y) + 6f;
        _asked.Add(new Asked { Rank = Say.Flag, Size = new Vector2(wd, h), Climb = -1, Spots = new[] { new Vector2(foot.X - wd * 0.5f, foot.Y - h) }, Point = at, PlaceX = tile.x, PlaceY = tile.y, Once = "sign " + label, Bare = () => mast(at.Y), Draw = (r, quiet) =>
        {
            mast(r.Y + r.Height > at.Y && SignsStay ? r.Y : r.Y + r.Height);
            if (quiet) return;
            // the pointer is on it and means what is behind it: seen through
            bool on = _live is { Phase: Phase.PlayerTurn } && Raylib.CheckCollisionPointRec(Hud.Mouse(), r), takes = on && place is { } p && _live.FlagTakes(Hud.Mouse(), p); float f = on && !takes ? 0.22f : 1f, back = f; if (more != null) f = 1f;         // its own explanation is shown beside it then: the name stays readable, only its plate is seen through
            Raylib.DrawRectangleRec(r, Fade(Pal.RGBA(7, 11, 16, 225), 225f / 255f * back));
            if (place is { } t) _flags.Add((r, t.x, t.y)); if (takes) Raylib.DrawRectangleLinesEx(r, 1f, ink);
            Raylib.DrawRectangleRec(new Rectangle(r.X, r.Y + r.Height - 2, r.Width, 2), Fade(ink, f));
            Cfg.Text(label, new Vector2(MathF.Round(r.X + (wd - m.X) * 0.5f), r.Y + 3), fs, 1f, Fade(ink, f));
            if (more != null && _live is { Phase: Phase.PlayerTurn } g && (on || place is { } spot && g.HoverValid && (g.HoverX, g.HoverY) == spot)) _more = () =>
            {
                string all = $"{label}: {more}"; var z = PillSize(all); float x = MathF.Round(Util.Clamp(r.X + r.Width * 0.5f - z.X * 0.5f, 4f, Cfg.ScreenW - z.X - 4f)), y = r.Y - z.Y - 2f; if (y < Cfg.HudTopInset + 2f) y = r.Y + r.Height + 2f;
                Raylib.DrawRectangleRec(new Rectangle(x, y, z.X, z.Y), Pal.RGBA(7, 11, 16, 240)); Raylib.DrawRectangleRec(new Rectangle(x, y, 2, z.Y), ink); Cfg.Text(all, new Vector2(x + 5, y + 1), 12, 1f, Pal.Txt);
            };
            if (note != null) Cfg.Text(note, new Vector2(MathF.Round(r.X + (wd - n.X) * 0.5f), r.Y + 3 + m.Y), 12, 1f, Fade(Pal.Txt, f));
        } });
    }

    /// The things the mission wants, where they stand on the floor in view, and their masts: the word at the pointer keeps off those it is not about.
    static readonly List<(Rectangle r, (int, int) at)> _places = new();

    /// What stands on the picture, and the arrows drawn so far: an arrow keeps off both.
    static readonly List<Rectangle> _held = new();
    static Rectangle FootOf(MarkerBox b) => new(b.Ground.X - b.Px * 0.36f, b.Ground.Y - b.Px * 0.20f, b.Px * 0.72f, b.Px * 0.40f);
    /// Where the words of an arrow go: inward of it.
    static Rectangle PlateOf(Vector2 at, Vector2 dir, Vector2 words)
    { var o = at - dir * (18f + MathF.Abs(dir.X) * words.X * 0.5f + MathF.Abs(dir.Y) * words.Y * 0.5f); return new(o.X - words.X * 0.5f - 6f, o.Y - words.Y * 0.5f - 2f, words.X + 12f, words.Y + 4f); }

    static readonly List<Vector2> Heads = new();        // harness read: the arrowheads that were drawn

    /// An arrowhead on the edge of the view, toward a point outside it. Where it or its words would lie on somebody it goes along the edge, and still points there.
    static void Arrow(Vector2 to, Rectangle v, Color ink, float size, Vector2 words, out Vector2 at, out Vector2 dir)
    {
        var c = new Vector2(v.X + v.Width * 0.5f, v.Y + v.Height * 0.5f);
        var d = to - c;
        float k = MathF.Min(v.Width * 0.5f / MathF.Max(1e-3f, MathF.Abs(d.X)), v.Height * 0.5f / MathF.Max(1e-3f, MathF.Abs(d.Y)));
        at = c + d * MathF.Min(1f, k); dir = Vector2.Normalize(d);
        bool side = MathF.Abs(at.X - c.X) > v.Width * 0.5f - 1f; float least = float.MaxValue; Vector2 home = at;
        // `lift`: no room along the edge, for the log is there: along the top of the log
        for (int lift = 0; lift < 2 && (lift == 0 || least >= 400f && Hud.LogBox.Height > 0f && home.X > Hud.LogPanelX - 60f); lift++) for (int i = 0; i <= 56; i++)
        {
            float by = (i + 1) / 2 * (i % 2 == 0 ? 8f : -8f); var p = lift == 1 ? new Vector2(Util.Clamp(home.X + by, v.X, v.X + v.Width), MathF.Max(v.Y, MathF.Min(home.Y, Hud.LogBox.Y - 24f))) : side ? new Vector2(home.X, Util.Clamp(home.Y + by, v.Y, v.Y + v.Height)) : new Vector2(Util.Clamp(home.X + by, v.X, v.X + v.Width), home.Y);
            var way = Vector2.Normalize(to - p); var head = Head(p, size); var plate = PlateOf(p, way, words); float cost = MathF.Abs(by) + lift * 60f;
            foreach (var h in _held) { if (Raylib.CheckCollisionRecs(head, h)) cost += 400f; if (words != default && Raylib.CheckCollisionRecs(plate, h)) cost += 400f; }
            foreach (var h in Hud.Panels) if (Raylib.CheckCollisionRecs(head, Grown(h, 5f)) || words != default && Raylib.CheckCollisionRecs(plate, h)) cost += 400f;
            if (cost < least) (least, at, dir) = (cost, p, way);
            if (least <= MathF.Abs(by) + lift * 60f) break;
        }
        _held.Add(Head(at, size)); if (words != default) _held.Add(Grown(PlateOf(at, dir, words), SignsApart + 1f));      // else the words would climb away from their arrow
        var tipAt = Head(at, 0f); if (SignsStay && Hud.Cards.Exists(k => Raylib.CheckCollisionRecs(k, tipAt))) return;       // it would shine through the banner that lies over it
        Vector2 o = dir, s = new(-o.Y, o.X), a = at;
        void Tri(float r, Color col)
        { Vector2 x = a + o * r * 1.25f, y = a - o * r * 0.75f + s * r * 0.8f, z = a - o * r * 0.75f - s * r * 0.8f; Raylib.DrawTriangle(x, z, y, col); Raylib.DrawTriangle(x, y, z, col); }
        Heads.Add(at); Tri(size + 4f, Fade(Pal.Bg, 0.85f)); Tri(size, ink);
    }

    static void EdgeArrow(Game g, Beacon b, Vector2 p, Rectangle view)
    {
        var from = g.Selected ?? g.Players.Find(u => u.Alive);
        int far = from == null ? 0 : (int)MathF.Round(Util.TileDist(from.X, from.Y, b.X, b.Y));
        string note = far == 0 ? from != null && b.Label != from.Name ? $"AT {from.Name}" : Atlas.Tall && Atlas.Floor(b.X) != Floor ? FloorName(Atlas.Floor(b.X)) : "OFF VIEW" : $"{far} TILE{(far == 1 ? "" : "S")}" + (Atlas.Floor(b.X) > 0 && b.Label != from.Name ? "  " + FloorName(Atlas.Floor(b.X)) : "");
        var m = Cfg.Measure(b.Label, 13, 1f); var n = Cfg.Measure(note, 12, 1f);
        var words = new Vector2(MathF.Max(m.X, n.X), m.Y + n.Y);
        Arrow(p, view, b.Ink, b.Minor ? 8f : 11f, words, out var at, out var dir); _pointers.Add((Head(at, b.Minor ? 8f : 11f), b.X, b.Y)); var o = PlateOf(at, dir, words);
        _asked.Add(new Asked { Rank = Say.Flag, Size = new Vector2(o.Width, o.Height), Climb = -1, PlaceX = b.X, PlaceY = b.Y, Once = "edge " + b.Label, Spots = new[] { new Vector2(o.X, o.Y) }, Draw = (r, quiet) =>
        {
            if (quiet) return;
            _pointers.Add((r, b.X, b.Y)); bool hot = Raylib.CheckCollisionPointRec(Hud.Mouse(), r);
            Raylib.DrawRectangleRec(r, Pal.RGBA(7, 11, 16, 215)); if (hot) Raylib.DrawRectangleLinesEx(r, 1f, b.Ink);
            Cfg.Text(b.Label, new Vector2(MathF.Round(r.X + (r.Width - m.X) * 0.5f), r.Y + 2), 13, 1f, b.Ink);
            Cfg.Text(note, new Vector2(MathF.Round(r.X + (r.Width - n.X) * 0.5f), r.Y + 2 + m.Y), 12, 1f, Pal.Txt);
        } });
    }
}
