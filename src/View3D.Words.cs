using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ THE WORDS ON THE BOARD ════════════════════
/// One rule for everything that is written over the board, and one place that writes it.
///   * WHAT JUST HAPPENED stands over the marker, WHAT A UNIT IS beside it, WHAT IT SUFFERS under it.
///   * The OUTCOME of a shot is said first, always, and in full. Nothing moves it; whatever it needs to
///     cover is quiet until it is gone.
///   * NO WORD MAY READ AS SOMEBODY ELSE'S. It lies clearly nearer to its own unit than to any other, or a thread leads back to its own.
///     That comes before not covering things: what fits neither way is not said, if it can be left out at all.
///   * Any other word needs free room: over its unit or a little higher, two lines to a unit. No room, not said.
///   * The same word on neighbours is said once, with a count; one that its unit already wears is not said.
///   * What has to be said among packed units goes to the nearest place that covers no marker, on a thread to its own.
///   * A unit wears its two most pressing tags, all of them while it is pointed at. A tag that would lie on
///     another word or another marker goes to the other side or stays away.
/// Nothing slides: a word keeps the place it was given. No two boxes share a pixel (WORDTEST), and none lies under a card of the HUD.
/// Everything asks here during the frame and is placed and drawn last, so what is said does not depend on who
/// was drawn first. Only what is on the picture may ask or be in the way: a hidden hostile bends no word.
public static partial class View3D
{
    // ── Asking ───────────────────────────────────────────────────────────────────────────────
    /// What gives way to what. Up to Status it is there whatever happens; the rest is quiet under an outcome.
    enum Say { Odds, Status, Pointer, Urgent, Flag, State, Floor, Guess, Memory }

    sealed class Asked
    {
        public Say Rank; public Unit Who; public Vector2 Size; public Vector2[] Spots;
        public int Climb;                       // never dropped: from the first spot on up (-1) or down (1)
        public string Once;                     // said once in the picture
        public string Word;
        public bool Tag;                        // counts toward the two a unit wears
        public Action<Rectangle, bool> Draw;    // (where, quiet)
        public Rectangle At; public bool Quiet;
        public bool Stacked;                    // on the thread of the word beside it
        public bool Sign;                       // two lines at a place: off the feet of the markers too, wherever there is room
        public Color Ink; public bool Thread;   // away from its marker: a line in this colour leads back to it
        public Vector2? Point;                  // or from the place on the board it is about
        public int PlaceX, PlaceY;              // a sign: the tile it names
        public Action Bare;                     // a sign with no room: what is left of it
    }

    static readonly List<Asked> _asked = new();
    static readonly List<Rectangle> _said = new(), _loud = new();
    static readonly List<(Unit who, Rectangle r)> _bodies = new();
    static bool _wordsHeld;                     // inside DrawPlayable: everything asks before anything is written
    const int TagsWorn = 2;
    const float WordGap = 2f, TagRow = 17f;

    static Vector2 PillSize(string s) { var m = Cfg.Measure(s, 12, 1f); return new Vector2(MathF.Ceiling(m.X) + 8f, MathF.Ceiling(m.Y) + 2f); }

    /// A word on a dark pill; `x` of a spot is the middle when `centre`.
    static void AskPill(Say rank, Unit who, string s, Color ink, bool centre, bool tag, string once, int climb, params Vector2[] spots)
    {
        var z = PillSize(s);
        if (centre) for (int i = 0; i < spots.Length; i++) spots[i].X -= z.X * 0.5f;
        _asked.Add(new Asked { Rank = rank, Who = who, Size = z, Spots = spots, Climb = climb, Tag = tag, Once = once, Word = s, Ink = ink, Draw = (r, quiet) =>
        {
            if (quiet) return;
            Raylib.DrawRectangleRec(r, Pal.RGBA(7, 11, 16, 220));
            Raylib.DrawRectangleRec(new Rectangle(r.X, r.Y, 2, r.Height), ink);
            Cfg.Text(s, new Vector2(r.X + 5, r.Y + 1), 12, 1f, ink);
        } });
    }

    /// Between a plate and a word to its left: the arrow of another floor stands there.
    static float LeftAir(Unit u) => _live == null || FloorSaid(_live.Grid, u) == null ? 5f : MarkOf(u, _live.Selected) == Mark.Boss || _live.HasHvt && u == _live.Hvt ? 32f : 20f;

    /// A state of a unit: at its right shoulder, else at its left.
    static void AskTag(Say rank, Unit u, MarkerBox b, string s, Color ink, string once = null)
    {
        float w = PillSize(s).X, right = b.Plate.X + b.R + 5f, left = b.Plate.X - b.R - LeftAir(u) - w,      // clear of its floor arrow
              y = b.Plate.Y - b.R;
        int rows = Pointed(u) ? 6 : TagsWorn; var spots = new Vector2[rows * 2 + 2];
        for (int i = 0; i < rows; i++) { spots[i] = new Vector2(right, y + TagRow * i); spots[rows + i] = new Vector2(left, y + TagRow * i); }
        for (int i = 0; i < 2; i++) spots[rows * 2 + i] = new Vector2(MathF.Round(b.Plate.X - PillSize(s).X * 0.5f), y - 25f - TagRow * i);       // packed in on both sides: over its head
        AskPill(rank, u, s, ink, false, true, once, 0, spots);
    }

    /// The same for a mark that is painted elsewhere and only names itself here.
    public static void AskTag(Game g, Unit u, string s, Color ink) => FromPaint(g, u, b => AskTag(Say.State, u, b, s, ink));
    public static void AskOver(Game g, Unit u, string s, Color ink) => FromPaint(g, u, b => AskOver(Say.Pointer, u, b, s, ink));
    /// What the shove that is being aimed ends in: always said, in the place of the unit's name, which is quiet meanwhile.
    public static void AskEdge(Game g, Unit u, string s, Color ink) => FromPaint(g, u, b => AskPill(Say.Urgent, u, s, ink, true, false, "edge", -1, new Vector2(b.Plate.X, b.Plate.Y - b.R - 27f)));
    /// The painters draw through the bridge or onto the sheet, where a word would be measured in board pixels.
    static void FromPaint(Game g, Unit u, Action<MarkerBox> ask)
    {
        if (!_wordsHeld || !u.Alive || !Vision.Shows(u)) return;
        var (un, scale) = (Cfg.TextUnmap, Cfg.TextScale); (Cfg.TextUnmap, Cfg.TextScale) = (null, 1f);
        ask(MarkerAt(g.Grid, u, _wordCam));
        (Cfg.TextUnmap, Cfg.TextScale) = (un, scale);
    }
    static Camera3D _wordCam;

    /// A name over the marker, else beside it: one of them, the first asked.
    static void AskOver(Say rank, Unit u, MarkerBox b, string s, Color ink)
    {
        if (_asked.Exists(a => a.Who == u && a.Once == "over")) return;
        float y = b.Plate.Y - b.R - 25f;
        float beside = b.R + 5f + PillSize(s).X * 0.5f;
        AskPill(rank, u, s, ink, true, false, "over", 0, new Vector2(b.Plate.X, y),
                new Vector2(b.Plate.X + beside, b.Plate.Y - b.R), new Vector2(b.Plate.X - beside + 5f - LeftAir(u), b.Plate.Y - b.R), new Vector2(b.Plate.X, y - TagRow));
    }

    static Unit Weighed(Game g) => g.AimMode ? g.AimTarget : g.SeenUnitAt(g.HoverX, g.HoverY);
    /// Somebody the armed verb, or the shot that is weighed, would touch: it has the brackets of that.
    static bool AimedAt(Unit u) => _live is { } g && (g.AimMode && g.AimTarget == u || g.ShowOdds && Weighed(g) == u || g.Arming != null && g.TgtOk && g.TgtUnit == u);
    static bool Pointed(Unit u) => _live is { HoverValid: true } g && g.HoverX == u.X && g.HoverY == u.Y;

    // ── Placing ──────────────────────────────────────────────────────────────────────────────
    static bool Meets(Rectangle a, Rectangle b) =>
        a.X < b.X + b.Width + WordGap && b.X < a.X + a.Width + WordGap && a.Y < b.Y + b.Height + WordGap && b.Y < a.Y + a.Height + WordGap;
    static bool Clear(Rectangle r, List<Rectangle> of) { foreach (var o in of) if (Meets(r, o)) return false; return true; }
    static bool OffBodies(Rectangle r, Unit own)
    { foreach (var (who, o) in _bodies) if (who != own && Raylib.CheckCollisionRecs(r, o)) return false; return true; }
    static float Gap(Rectangle a, Rectangle b)
    {
        float dx = MathF.Max(0f, MathF.Max(b.X - a.X - a.Width, a.X - b.X - b.Width)), dy = MathF.Max(0f, MathF.Max(b.Y - a.Y - a.Height, a.Y - b.Y - b.Height));
        return MathF.Sqrt(dx * dx + dy * dy);
    }
    /// Would anybody take this for a word about `own`? It has to lie clearly nearer to its marker, foot included, than to any other.
    /// `with`: the others it is said about as well, as with a count.
    /// `under`: what it suffers stands under its foot; everything else belongs to the plate.
    static bool Reads(Rectangle r, Unit own, List<Unit> with = null, bool under = false)
    {
        if (own == null) return true;
        bool Mine(Unit u) => u == own || with != null && with.Contains(u);
        float mine = float.MaxValue; foreach (var (who, o, foot) in _tokens) if (Mine(who) && (!foot || under)) mine = MathF.Min(mine, Gap(r, o));
        if (mine == float.MaxValue) return true;                   // it has just fallen: there is no marker left to be near
        foreach (var (who, o, _) in _tokens) if (!Mine(who) && Gap(r, o) < mine + ReadsApart) return false;
        return true;
    }
    static bool Reads(Rectangle r, FloatText t) => Reads(r, t.Who, t.With);
    const float ReadsApart = 7f;
    static bool Reads(Rectangle r, Asked a) => Reads(r, a.Who, null, a.Rank == Say.Status);
    static readonly List<(Unit who, Rectangle r, bool foot)> _tokens = new();        // plate, health bar and foot of everybody on the picture
    static bool OnBoard(Rectangle r) => r.Y >= Cfg.HudTopInset + 2f && r.X >= 0f && r.X + r.Width <= Cfg.ScreenW && r.Y + r.Height <= WordFloor;
    const float WordFloor = Cfg.ScreenH - 30f;        // under it is the line of keys

    /// Two signs about two places do not touch: they would read as one.
    static bool Apart(Rectangle r, Asked a) => a.Rank != Say.Flag && !(SignsStay && a.Rank == Say.Memory) || !_placed.Exists(o => Raylib.CheckCollisionRecs(Grown(o, SignsApart), r));
    const float SignsApart = 12f; static readonly List<Rectangle> _placed = new();
    static Dictionary<(Unit, string), int> _spots = new(), _spotsNow = new();
    /// Where a word stood in the frame before, from the plate of its unit, and since when that is its best place. While its place is free it stays there
    /// for a moment, though a better one has opened: in a crowd it went from one side to the other and back from frame to frame.
    public static bool WordsStay = true;          // off only for the self-test
    const double WordWaits = 0.6; const float WordStep = 8f;
    static Dictionary<(Unit, string), (Vector2 off, bool thread, double since, float wide)> _wordAt = new(), _wordNow = new();
    static bool Home(Asked a)
    {
        int own = a.Who == null || a.Rank == Say.Flag ? -1 : _bodies.FindIndex(b => b.who == a.Who); if (!WordsStay || own < 0) return Seek(a);
        var from = new Vector2(_bodies[own].r.X + _bodies[own].r.Width * 0.5f, _bodies[own].r.Y + _bodies[own].r.Height * 0.5f); var key = (a.Who, a.Word ?? a.Rank.ToString()); double now = Renderer.NowPublic;
        bool held = _wordAt.TryGetValue(key, out var had) && Gliding && !_cut; if (held && had.thread) had.off *= _bodies[own].r.Width / had.wide;        // the picture is zoomed: on its thread it goes along
        _near = held ? from + had.off : null; bool found = Seek(a); _near = null; if (a.Stacked) return found;
        Vector2 off = new Vector2(a.At.X, a.At.Y) - from;
        // from one place on a thread to the next is no gain at all
        if (held && (!found || Vector2.Distance(off, had.off) > WordStep) && now >= had.since && (now - had.since < WordWaits || found && a.Thread && had.thread))
        {
            var r = new Rectangle(MathF.Round(from.X + had.off.X), MathF.Round(from.Y + had.off.Y), a.Size.X, a.Size.Y);
            if (r.X >= 4f && r.X + r.Width <= Cfg.ScreenW - 4f && OnBoard(r) && Clear(r, _said) && Apart(r, a) && OffBodies(r, had.thread ? null : a.Who) && (Reads(r, a) || had.thread && !ThreadCrosses(a.Who, r)))
            {
                a.At = r; _threaded.Remove(a); a.Thread = had.thread && !Reads(r, a); if (a.Thread) _threaded.Add(a); _wordNow[key] = (had.off, had.thread, had.since, _bodies[own].r.Width); return true;
            }
        }
        if (found) _wordNow[key] = (off, a.Thread, now, _bodies[own].r.Width); return found;
    }
    static Vector2? _near;                        // where the word that is being placed stood
    static bool Seek(Asked a)
    {
        Rectangle Box(Vector2 p) => new(MathF.Round(Util.Clamp(p.X, 4f, Cfg.ScreenW - a.Size.X - 4f)), MathF.Round(p.Y), a.Size.X, a.Size.Y);
        if (a.Rank == Say.Flag && SignsStay) return HomeSign(a);
        if ((a.Rank == Say.Odds || a.Sign) && Beside(a)) return true;
        // the place it had in the frame before comes first (Home has seen to that, or this line does): a turning picture must not throw a tag from shoulder to shoulder
        int kept = !WordsStay && a.Who != null && a.Word != null && _spots.TryGetValue((a.Who, a.Word), out int had) && had < a.Spots.Length ? had : -1;
        // the word at the pointer: first where it lies on no thing the mission wants and on no mast, nor on the sign of a way, as long as that is one of its places
        if (SignsStay && a.Rank == Say.Pointer && a.Point != null && a.Who == null && !a.Sign)
            foreach (var p in a.Spots) { var r = Box(p); if (OnBoard(r) && Clear(r, _said) && OffBodies(r, null) && !_ways.Exists(o => Raylib.CheckCollisionRecs(r, o)) && !_places.Exists(o => o.at != (a.PlaceX, a.PlaceY) && Raylib.CheckCollisionRecs(r, o.r))) { a.At = r; return true; } }
        for (int i = kept < 0 ? 0 : -1; i < a.Spots.Length; i++)
        {
            int k = i < 0 ? kept : i; var r = Box(a.Spots[k]); if (!OnBoard(r) || !Clear(r, _said) || !Apart(r, a) || !OffBodies(r, a.Who) || !Reads(r, a) || a.Rank == Say.Floor && SignsStay && OnFeet(r, a.Who)) continue;
            a.At = r; if (a.Who != null && a.Word != null) _spotsNow[(a.Who, a.Word)] = k; return true;
        }
        if ((a.Rank <= Say.Urgent || a.Tag && a.Who != null && Pointed(a.Who)) && Beside(a)) return true;
        // what has to be known may lie on a marker, never on a word
        if (a.Rank <= Say.Urgent)
            foreach (var p in a.Spots) { var r = Box(p); if (OnBoard(r) && Clear(r, _said)) { a.At = r; a.Thread = !Reads(r, a); return true; } }
        if (a.Climb == 0) return false;
        var q = Box(a.Spots[0]); int way = a.Climb;
        for (int k = 0; k < 400; k++, q.Y += 3f * way)
        {
            if (q.Y < Cfg.HudTopInset + 2f) { q.Y = MathF.Max(a.Spots[0].Y, Cfg.HudTopInset + 2f); way = 1; }
            if (way == 1 && q.Y + q.Height > WordFloor) { if (a.Climb < 0) break; q.Y = a.Spots[0].Y; way = -1; }
            if (Clear(q, _said) && Apart(q, a) && (a.Rank != Say.Flag || OffBodies(Grown(q, 8f), null) && !_tokens.Exists(t => (t.foot || t.who.Downed) && Raylib.CheckCollisionRecs(q, t.r)))) break;
        }
        a.At = q; a.Thread = !Reads(q, a); return true;
    }

    /// On the foot of somebody else: FLOOR 2 across the ring of a neighbour was taken for theirs.
    static bool OnFeet(Rectangle r, Unit own) => _tokens.Exists(t => t.foot && t.who != own && Raylib.CheckCollisionRecs(r, t.r));
    static bool OnOwnFoot(Rectangle r, Unit own) => own != null && _tokens.Exists(t => t.foot && t.who == own && Raylib.CheckCollisionRecs(r, t.r));

    /// A sign stands by the place it is about: over it, a little aside on its mast, or just under it. Where nothing of that is free it is not
    /// said for the moment, and only the mark on the place is left: sent on to the next free spot it stood floors lower among those
    /// who fight there, and its mast ran through the target that was being aimed at.
    /// It stays where it stood in the frame before for as long as that is free, and goes back to a better place only when that has been free for a while.
    public static bool SignsStay = true;          // off only for the self-test
    const float SignReach = 96f, NameCost = 45f; const double SignWaits = 0.7;
    static Dictionary<(string, int, int), (Vector2 off, double since)> _signAt = new(), _signNow = new();
    static bool HomeSign(Asked a)
    {
        float w = a.Size.X, h = a.Size.Y; var home = a.Spots[0]; bool edge = a.Point == null; var p = a.Point ?? default;
        Rectangle Box(Vector2 at) => new(MathF.Round(Util.Clamp(at.X, 4f, Cfg.ScreenW - w - 4f)), MathF.Round(at.Y), w, h);
        bool Free(Rectangle r) => OnBoard(r) && (edge || !SignsStay || r.Y >= Cfg.HudTopInset + 12f) && Clear(r, _said) && Apart(r, a) && OffBodies(Grown(r, 8f), null) && !_tokens.Exists(t => (t.foot || t.who.Downed) && Raylib.CheckCollisionRecs(r, t.r)) && !_marks.Exists(m => Raylib.CheckCollisionRecs(r, m.r) && m.at != (a.PlaceX, a.PlaceY))
            && !(edge && SignsStay && _pointers.Exists(q => Raylib.CheckCollisionCircleRec(new Vector2(q.R.X + q.R.Width * 0.5f, q.R.Y + q.R.Height * 0.5f), (q.R.Width * 0.5f - 6f) * 0.65f, r)));      // the words of an arrow lie on no arrowhead, its own included
        // right over somebody's plate it would be their name
        float Named(Rectangle r)
        {
            if (!SignsStay || edge) return 0f; float x = r.X + r.Width * 0.5f;
            foreach (var t in _tokens) if (!t.foot && !t.who.Downed && (t.who.X, t.who.Y) != (a.PlaceX, a.PlaceY) && MathF.Abs(t.r.X + t.r.Width * 0.5f - x) < t.r.Width && t.r.Y - r.Y - r.Height is > -2f and < 34f) return NameCost;
            return 0f;
        }
        float best = float.MaxValue; Rectangle at = default;
        void Try(Vector2 v, float cost) { if (cost < best && Box(v) is var r && Free(r) && (cost += Named(r)) < best) (best, at) = (cost, r); }
        float[] aside = edge ? SignsStay ? new[] { 0f, 0.5f + 20f / w, -0.5f - 20f / w } : new[] { 0f } : new[] { 0f, 0.25f, -0.25f, 0.5f - 8f / w, -0.5f + 8f / w };
        for (int k = 0; k < 400 && k * 3f < best; k++)
        {
            float d = k * 3f; if (edge && d > SignReach) break;
            foreach (float s in aside)
            {
                float x = home.X + s * w, c = d + MathF.Abs(s) * w * 0.6f;
                Try(new(x, home.Y - d), c);
                if (edge) Try(new(x, home.Y + d), c + 1f);
                else if (home.Y + d + h <= p.Y - 4f) Try(new(x, home.Y + d), c + 1f);          // the top bar is where it would stand
                if (!edge && d <= SignReach) Try(new(x, p.Y + 12f + d), c + 40f);
            }
        }
        var key = (a.Once, a.PlaceX, a.PlaceY); double now = Renderer.NowPublic;
        if (Gliding && !_cut && _signAt.TryGetValue(key, out var had))
        {
            var was = Box(home + had.off); bool good = Free(was); float off = Vector2.Distance(had.off, best < float.MaxValue ? new Vector2(at.X, at.Y) - home : had.off);
            if (good && off > 2f && now - had.since < SignWaits) { a.At = was; _signNow[key] = had; return true; }
            if (best == float.MaxValue) { _signNow[key] = (had.off, now); return false; }
            _signNow[key] = (new Vector2(at.X, at.Y) - home, now); a.At = at; return true;
        }
        if (best == float.MaxValue) return false;
        _signNow[key] = (new Vector2(at.X, at.Y) - home, now); a.At = at; return true;
    }
    /// Where somebody was seen last, on the picture: a sign over such a mark took its SEEN for its own.
    static readonly List<(Rectangle r, (int, int) at)> _marks = new();

    /// The place nearest to where it belongs that covers no word and no marker. Bases, brackets and a thread across somebody
    /// else's marker are to be avoided too, but not at any price.
    static bool Beside(Asked a)
    {
        if (Anchor(a) is not { } plate) return false;
        Vector2 c = new(plate.X + plate.Width * 0.5f, plate.Y + plate.Height * 0.5f), z = a.Size;
        float best = float.MaxValue; bool far = false;
        void Try(Vector2 p, float cost, bool thread)
        {
            if (cost >= best) return;
            var r = new Rectangle(MathF.Round(Util.Clamp(p.X, 4f, Cfg.ScreenW - z.X - 4f)), MathF.Round(p.Y), z.X, z.Y);
            if (!OnBoard(r) || !Clear(r, _said) || !OffBodies(Grown(r, thread ? 4f : 0f), null)) return;
            bool reads = Reads(r, a); if (!thread && !reads) return;
            if (!reads) { if (ThreadLength(plate, r) < 8f) return; cost += 40f; }
            foreach (var b in _bases) if (Raylib.CheckCollisionRecs(r, b)) cost += 14f;
            if (SignsStay && OnOwnFoot(r, a.Who)) cost += 40f;
            if (a.Point != null && Raylib.CheckCollisionRecs(r, Grown(plate, 12f))) cost += 30f;           // the tile it is about
            if (thread && _near is { } by) cost += MathF.Min(30f, 0.2f * Vector2.Distance(by, new Vector2(r.X, r.Y)));
            if (thread)
                for (int k = 1; k < 8; k++)
                { var q = Vector2.Lerp(new(Util.Clamp(c.X, r.X, r.X + r.Width), Util.Clamp(c.Y, r.Y, r.Y + r.Height)), c, k / 8f); foreach (var (who, b) in _bodies) if ((a.Who == null || who != a.Who) && Raylib.CheckCollisionPointRec(q, b)) cost += 12f; }
            if (cost < best) (best, a.At, far) = (cost, r, thread);
        }
        for (int i = 0; i < a.Spots.Length; i++) Try(a.Spots[i], i * 10f, false);
        if (best <= 0f) return true;
        // more about one that has a word on a thread already: the same block
        if (a.Who != null && best == float.MaxValue) foreach (var o in _threaded) if (o.Who == a.Who)
        {
            Try(new Vector2(o.At.X, o.At.Y + o.At.Height + WordGap + 1f), 11f, true); Try(new Vector2(o.At.X, o.At.Y - z.Y - WordGap - 1f), 12f, true);
            if (best < float.MaxValue) { _threaded.Add(a); return a.Stacked = a.Thread = true; }
        }
        // round the marker, by the gap between the two
        for (float y = -132f; y <= 132f; y += 6f) for (float x = -150f; x <= 150f; x += 10f)
        {
            var p = new Vector2(c.X + x - z.X * 0.5f, c.Y + y - z.Y * 0.5f);
            float dx = MathF.Max(0f, MathF.Abs(x) - z.X * 0.5f), dy = MathF.Max(0f, MathF.Abs(y) - z.Y * 0.5f), gap = MathF.Sqrt(dx * dx + dy * dy) - plate.Width * 0.5f;
            Try(p, 12f + MathF.Max(0f, gap) + 0.06f * MathF.Abs(x), true);
        }
        a.Thread = far; if (far) _threaded.Add(a); return best < float.MaxValue;
    }
    /// What a word belongs to: the plate of its unit, or the place it is about.
    static Rectangle? Anchor(Asked a)
    {
        if (a.Who == null) return a.Point is { } p ? new Rectangle(p.X - 8f, p.Y - 8f, 16f, 16f) : null;
        int own = _bodies.FindIndex(b => b.who == a.Who); if (own >= 0) return _bodies[own].r;
        int lies = _tokens.FindIndex(t => t.who == a.Who); return lies < 0 ? null : _tokens[lies].r;        // somebody who is down is the ring on the floor: their word keeps off those who stand round them
    }
    static readonly List<Asked> _threaded = new();
    static readonly List<Rectangle> _bases = new();        // the feet of the markers, and the brackets round those that are aimed at

    static Action _more;                                   // the whole of a sign that is pointed at, over everything else
    /// Harness read: every word of the last frame that belongs to a unit.
    static readonly List<(Unit who, Rectangle at, string word, bool thread)> Placed = new();
    /// Harness read: every sign of the last frame about a place.
    static readonly List<Rectangle> Flagged = new();
    /// Harness read: the signs of the ways on their tiles, and the word at the pointer.
    static readonly List<Rectangle> WaysSeen = new(); static Rectangle? AtPointer;
    /// Harness read: the signs that found no room.
    static int Bared;
    static readonly List<Rectangle> _cuts = new();         // everything that is written: a mast passes behind it
    static bool Led(Unit own, Rectangle r) => _bodies.FindIndex(b => b.who == own) is >= 0 and var i && ThreadLength(_bodies[i].r, r) >= 4f;
    /// Does the line from this box to its owner run over somebody else's plate or health bar?
    static bool ThreadCrosses(Unit own, Rectangle r)
    {
        int i = _bodies.FindIndex(b => b.who == own); if (i < 0) return false;
        var p = _bodies[i].r; Vector2 c = new(p.X + p.Width * 0.5f, p.Y + p.Height * 0.5f), from = new(Util.Clamp(c.X, r.X, r.X + r.Width), Util.Clamp(c.Y, r.Y, r.Y + r.Height));
        for (int k = 1; k < 16; k++) { var q = Vector2.Lerp(from, c, k / 16f); foreach (var (who, b) in _bodies) if (who != own && Raylib.CheckCollisionPointRec(q, b)) return true; }
        return false;
    }

    static float ThreadLength(Rectangle plate, Rectangle r)
    {
        Vector2 c = new(plate.X + plate.Width * 0.5f, plate.Y + plate.Height * 0.5f);
        return Vector2.Distance(c, new Vector2(Util.Clamp(c.X, r.X, r.X + r.Width), Util.Clamp(c.Y, r.Y, r.Y + r.Height))) - plate.Width * 0.5f;
    }
    static void DrawThread(Asked a)
    {
        if (Anchor(a) is not { } plate) return;
        Vector2 c = new(plate.X + plate.Width * 0.5f, plate.Y + plate.Height * 0.5f);
        var from = new Vector2(Util.Clamp(c.X, a.At.X, a.At.X + a.At.Width), Util.Clamp(c.Y, a.At.Y, a.At.Y + a.At.Height));
        var d = Vector2.Distance(from, c); if (ThreadLength(plate, a.At) < 4f) return;
        var to = c + (from - c) / d * (plate.Width * 0.5f + 2f);
        Raylib.DrawLineEx(from, to, 4f, Fade(Pal.Bg, 0.7f)); Raylib.DrawLineEx(from, to, 1.6f, a.Ink.A == 0 ? Pal.TxtDim : a.Ink); Raylib.DrawCircleV(to, 2.5f, a.Ink.A == 0 ? Pal.TxtDim : a.Ink);
    }

    /// Everything asked for since the frame began, and every floating word: placed, then written.
    static void DrawWords(Game g, Camera3D cam)
    {
        (_spots, _spotsNow) = (_spotsNow, _spots); _spotsNow.Clear(); if (!Gliding || _cut) _spots.Clear();
        (_wordAt, _wordNow) = (_wordNow, _wordAt); _wordNow.Clear(); (_signAt, _signNow) = (_signNow, _signAt); _signNow.Clear(); _cuts.Clear(); var bare = new List<Asked>();
        _said.Clear(); _loud.Clear(); _bodies.Clear(); _bases.Clear(); _tokens.Clear(); _threaded.Clear(); _placed.Clear();
        if (TopFloor > 0) _said.Add(FloorChip);
        _said.AddRange(_signs); _signs.Clear(); WaysSeen.Clear(); WaysSeen.AddRange(_ways); AtPointer = null;
        _said.AddRange(Hud.Cards);                  // a card is drawn over the board: a word under it is not said
        foreach (var u in AllUnits(g))
        {
            if (!u.Alive || !Vision.Shows(u)) continue;
            var b = MarkerAt(g.Grid, u, cam); float r = b.R * (u.Team == Team.Enemy ? 0.72f : 0.9f);       // a diamond's box is half empty
            var foot = FootOf(b); _tokens.Add((u, foot, !u.Downed));
            if (u.Downed) continue;
            _tokens.Add((u, new Rectangle(b.Plate.X - r, b.Plate.Y - r, r * 2f, r * 2f), false)); _tokens.Add((u, b.Hp, false));
            _bodies.Add((u, new Rectangle(b.Plate.X - r, b.Plate.Y - r, r * 2f, r * 2f))); _bodies.Add((u, b.Hp));
            _bases.Add(foot);
            if (_asked.Exists(a => a.Who == u && a.Rank == Say.Odds)) _bases.Add(new Rectangle(b.Plate.X - b.R - 9f, b.Plate.Y - b.R - 9f, b.R * 2f + 18f, b.R * 2f + 18f));
        }
        // nothing is said of one who is out of the picture: it would stand at the edge, over nobody. The arrow there says who and how far
        _asked.RemoveAll(a => a.Who != null && a.Rank != Say.Odds && !Raylib.CheckCollisionRecs(MarkerAt(g.Grid, a.Who, cam).Bounds, new Rectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH)));
        // a shot is weighed: what is on the target the card beside it says, and of the others only what may shoot back or fall is news now
        if (g.ShowOdds && Weighed(g) is { } aim)
            _asked.RemoveAll(a => a.Who == aim ? a.Tag && Hud.CardTells(a.Word) || a.Rank == Say.Status && !aim.Downed : a.Tag && a.Rank == Say.State);
        // a shove over an edge is aimed: what it ends in is the one thing said of the one who is shoved, and the states of the others wait
        if (_asked.Find(a => a.Once == "edge") is { } edge)
            _asked.RemoveAll(a => a != edge && a.Who != null && (a.Who == edge.Who ? a.Rank != Say.Odds && a.Rank != Say.Status : a.Tag && (a.Rank == Say.State || a.Word == "LEDGE")));
        var order = _asked.OrderBy(a => a.Rank).ToList(); _asked.Clear(); _more = null;
        int i = 0;
        for (; i < order.Count && order[i].Rank <= Say.Status; i++) if (Home(order[i])) _said.Add(order[i].At);
        var shown = order.GetRange(0, i); var firm = new List<Rectangle>(_said);

        _liftOn = g.Grid.Levels ? g.Grid : null;
        BoardPxAxes(cam, FxPlaneY, out _ax, out _az, out _at0); _scale = BoardPxScale(cam); _ppu = PixelsPerUnit(cam);
        foreach (var t in g.Fx.Texts) if (t.Told == Told.New) Whose(g, t);
        PlaceOutcomes(g.Fx.Texts, firm);

        // what stands: laid out as if nobody spoke, so that it does not hop about; then quiet where somebody does
        var worn = new Dictionary<Unit, int>(); var once = new HashSet<string>();
        for (; i < order.Count; i++)
        {
            var a = order[i]; if (a.Rank >= Say.Flag && _ways.Count > 0) { if (SignsStay) _said.AddRange(_ways); _ways.Clear(); }
            if (a.Tag && !Pointed(a.Who) && worn.GetValueOrDefault(a.Who) >= TagsWorn) continue;
            if (a.Rank == Say.Floor && !Pointed(a.Who) && once.Contains(a.Once)) continue;       // ROOF is said of one of them: the others wear the same arrow, and say it under the pointer
            if (!Home(a)) { if (a.Bare != null) bare.Add(a); continue; }
            if (a.Tag) worn[a.Who] = worn.GetValueOrDefault(a.Who) + 1;
            if (a.Once != null) once.Add(a.Once);
            _said.Add(a.At); if (a.Rank == Say.Flag) _placed.Add(a.At); a.Quiet = !Clear(a.At, _loud); shown.Add(a);
            if (!a.Quiet) firm.Add(a.At);
        }
        // a word that has just become the tag beside it needs no saying
        foreach (var t in g.Fx.Texts) if (t.Told == Told.New && !t.Outcome && shown.Exists(a => a.Tag && !a.Quiet && a.Who == t.Who && a.Word == t.Text)) t.Told = Told.Dropped;
        PlaceWords(g.Fx.Texts, firm);
        foreach (var t in g.Fx.Texts) t.Astray = t.Told == Told.Said && !Reads(FloatBox(t), t);

        Placed.Clear(); if (shown.Find(a => a.Rank == Say.Pointer && a.Who == null && a.Point != null && !a.Sign) is { } said) AtPointer = said.At;
        Flagged.Clear(); foreach (var a in shown) if (a.Rank == Say.Flag && !a.Quiet) Flagged.Add(a.At);
        foreach (var a in shown) if (a.Who != null && !a.Quiet) Placed.Add((a.Who, a.At, a.Word ?? a.Rank.ToString(), a.Thread && (a.Stacked || Led(a.Who, a.At))));
        foreach (var t in g.Fx.Texts) if (t.Told == Told.Said && t.Count == 1 && t.Who is { Alive: true }) Placed.Add((t.Who, FloatBox(t), t.Text, t.Astray && Led(t.Who, FloatBox(t))));
        foreach (var a in shown) if (a.Thread && !a.Quiet && !(a.Stacked && _threaded.Exists(o => o.Who == a.Who && !o.Stacked && !o.Quiet))) DrawThread(a);
        if (SignsStay) { foreach (var a in shown) if (!a.Quiet) _cuts.Add(a.At); foreach (var t in g.Fx.Texts) if (t.Told == Told.Said) _cuts.Add(FloatBox(t)); }
        foreach (var a in bare) a.Bare();
        foreach (var a in shown) a.Draw(a.At, a.Quiet);
        Bared = bare.Count; _marks.Clear(); _ways.Clear();
        foreach (var t in g.Fx.Texts) if (t.Told == Told.Said) DrawFloat(t);
        _more?.Invoke();
        _liftOn = null;             // not before: a word is drawn where it was placed, and that is over raised ground
    }

    // ── What just happened ───────────────────────────────────────────────────────────────────
    static Vector2 _ax, _az, _at0; static float _scale = 1f, _ppu = 40f;

    /// Whom a word was asked for: it hangs over that unit's marker, or over the place when it is nobody's.
    static void Whose(Game g, FloatText t)
    {
        t.Foot = t.Anchor + new Vector2(0, 26f); t.Who = null;
        foreach (var u in AllUnits(g))
        {
            float dy = u.Pos.Y - t.Anchor.Y;
            if (MathF.Abs(u.Pos.X - t.Anchor.X) > 2f || dy < 8f || dy > 80f || !Vision.Shows(u)) continue;
            if (t.Who == null || MathF.Abs(dy - 34f) < MathF.Abs(t.Foot.Y - t.Anchor.Y - 34f)) (t.Who, t.Foot) = (u, u.Pos);
        }
    }

    /// The glass over that marker, where the first line of its words ends.
    static Vector2 HeadOf(FloatText t)
    {
        var p = t.Foot + Lift(t.Foot); p = _ax * p.X + _az * p.Y + _at0;
        return new Vector2(p.X, p.Y - (t.Who != null ? 2.5f * Util.Clamp(_ppu * 0.33f, 12f, 24f) + 13f + _ppu * 0.14f : _ppu * 0.3f));
    }

    /// Type size on the glass: it follows the zoom, an outcome only so far.
    static float FloatPx(FloatText t) => MathF.Max(12f, t.Size * MathF.Max(_scale, t.Outcome ? 0.72f : 0f));
    static string FloatSay(FloatText t) => t.Count > 1 ? $"{t.Text}  x{t.Count}" : t.Text;
    static Rectangle FloatBox(FloatText t)
    {
        var m = Cfg.Measure(FloatSay(t), FloatPx(t), 1f); var h = HeadOf(t) + t.Off * _ppu;
        float w = MathF.Ceiling(m.X) + 8f, tall = MathF.Ceiling(m.Y) + 1f;
        return new Rectangle(MathF.Round(Util.Clamp(h.X - w * 0.5f, 4f, Cfg.ScreenW - w - 4f)), MathF.Round(h.Y - tall), w, tall);
    }

    static readonly float[] Sidestep = { 0f, 14f, -14f, 28f, -28f };
    /// The nearest free place over the marker, up to `climb` px higher; under it only when the top bar is in the way.
    /// An outcome that finds nothing above goes under too.
    static bool Settle(FloatText t, float climb, Func<Rectangle, bool> free)
    {
        t.Off = default; int side = FloatBox(t).Y < Cfg.HudTopInset + 2f ? 1 : 0;
        for (int below = side; below < (t.Outcome ? 2 : side + 1); below++)
            for (float y = 0f; y <= climb; y += 3f)
                foreach (float x in Sidestep)
                {
                    t.Off = new Vector2(x, below == 0 ? -y : y) / _ppu;
                    if (below == 1) t.Off.Y += (2.5f * Util.Clamp(_ppu * 0.33f, 12f, 24f) + 40f) / _ppu;
                    var r = FloatBox(t);
                    if (OnBoard(r) && free(r)) return true;
                }
        return false;
    }

    static void PlaceOutcomes(List<FloatText> all, List<Rectangle> firm)
    {
        bool Free(Rectangle r) => Clear(r, _loud) && Clear(r, firm);
        // over its own unit; where that would read as somebody else's, on a thread
        void Place(FloatText t) { if (!Settle(t, 60f, r => Free(r) && Reads(r, t)) && !Settle(t, 600f, r => Free(r) && (Reads(r, t) || Led(t.Who, r)))) Settle(t, 600f, Free); }
        foreach (var t in all)                                         // the ones already there stay
            if (t.Outcome && t.Told == Told.Said) { if (!Free(FloatBox(t))) Place(t); _loud.Add(FloatBox(t)); }
        foreach (var t in all.Where(t => t.Outcome && t.Told == Told.New).OrderByDescending(t => t.Size).ToList())
        {
            var mine = all.FindAll(o => o.Outcome && o.Told == Told.Said && o.Foot == t.Foot);
            if (mine.Count >= 3) { _loud.Remove(FloatBox(mine[0])); mine[0].Told = Told.Dropped; }
            Place(t); t.Told = Told.Said; _loud.Add(FloatBox(t));
        }
        foreach (var t in all)                                         // a word keeps its place until an outcome wants it
        {
            if (t.Outcome || t.Told != Told.Said) continue;
            if (Free(FloatBox(t))) _loud.Add(FloatBox(t)); else t.Told = Told.Dropped;
        }
    }

    static void PlaceWords(List<FloatText> all, List<Rectangle> firm)
    {
        var fresh = all.Where(t => !t.Outcome && t.Told == Told.New).OrderByDescending(t => t.Size).ToList();     // the size says how much it matters
        if (fresh.Count == 0) return;
        // the same word on neighbours, said at the same time, is one word
        var into = new Dictionary<FloatText, FloatText>();             // a row of neighbours hangs together
        for (int i = 0; i < fresh.Count; i++)
        {
            var t = fresh[i]; var r = FloatBox(t); r = new Rectangle(r.X - _ppu, r.Y - 2f * _ppu, r.Width + 2f * _ppu, r.Height + 4f * _ppu);
            var same = all.Find(o => o != t && o.Text == t.Text && !o.Outcome && MathF.Abs(o.Life - t.Life) < 0.5f
                                     && (o.Told == Told.Said || fresh.IndexOf(o) is >= 0 and var k && k < i && (o.Told == Told.New || into.ContainsKey(o))) && Raylib.CheckCollisionRecs(FloatBox(o), r));
            if (same == null) continue;
            same = into.GetValueOrDefault(same, same); into[t] = same;
            t.Told = Told.Dropped; if (t.Who != null) (same.With ??= new()).Add(t.Who);
            if (same.Told != Told.Said) { same.Count++; continue; }
            var was = FloatBox(same); _loud.Remove(was); same.Count++;        // already written: the count goes on if it fits
            if (!OnBoard(FloatBox(same)) || !Clear(FloatBox(same), _loud) || !Clear(FloatBox(same), firm)) same.Count--;
            _loud.Add(FloatBox(same));
        }
        foreach (var t in fresh)
        {
            if (t.Told != Told.New) continue;
            var mine = all.FindAll(o => o.Told == Told.Said && o.Foot == t.Foot);
            if (mine.Count >= 2)
            {
                var old = mine.Find(o => !o.Outcome && o.Life < o.MaxLife - 0.45f);       // the newer word is the news
                if (old == null) { t.Told = Told.Dropped; continue; }
                _loud.Remove(FloatBox(old)); old.Told = Told.Dropped;
            }
            bool ok = Settle(t, t.Count > 1 ? 90f : 60f, r => Clear(r, _loud) && Clear(r, firm) && OffBodies(r, null) && Reads(r, t));
            t.Told = ok ? Told.Said : Told.Dropped;
            if (ok) _loud.Add(FloatBox(t));
        }
    }

    static void DrawFloat(FloatText t)
    {
        var r = FloatBox(t); if (t.Astray) DrawThread(new Asked { Who = t.Who, At = r, Ink = Fade(t.Color, Util.Clamp(t.Life / (t.MaxLife * 0.4f), 0f, 1f)) });
        string s = FloatSay(t); float px = FloatPx(t), age = t.MaxLife - t.Life;
        float k = Util.Clamp(t.Life / (t.MaxLife * 0.4f), 0f, 1f);
        // big hits snap up from small with a longer spring, small words barely
        float popDur = 0.12f + 0.10f * t.Pop, pop = age < popDur ? Util.EaseOutBack(age / popDur) : 1f, min = 0.6f - 0.25f * t.Pop;
        float grown = MathF.Min(min + (1f - min) * pop, 1.08f), seat = MathF.Min(grown, 1f); px = MathF.Max(6f, px * grown);
        var m = Cfg.Measure(s, px, 1f);
        var at = new Vector2(MathF.Round(r.X + (r.Width - m.X) * 0.5f), MathF.Round(r.Y + (r.Height - m.Y) * 0.5f));
        Raylib.DrawRectangleRounded(new Rectangle(r.X + r.Width * (1f - seat) * 0.5f, r.Y + r.Height * (1f - seat) * 0.5f, r.Width * seat, r.Height * seat), 0.35f, 4, Fade(Pal.RGBA(7, 11, 16), (t.Outcome ? 0.55f : 0.72f) * k));
        Cfg.Text(s, at + new Vector2(1.5f, 1.5f), px, 1f, Fade(Pal.RGBA(0, 0, 0), k * 0.7f));
        // the first frames of a big number are white: a flash of damage
        var c = t.Pop > 0.4f ? Pal.Mix(Pal.RGBA(255, 255, 255), t.Color, Util.Clamp(age / 0.05f, 0f, 1f)) : t.Color;
        Cfg.Text(s, at, px, 1f, Fade(c, k));
    }
}
