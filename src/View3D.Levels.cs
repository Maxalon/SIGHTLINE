using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ HEIGHT ON THE BOARD ════════════════════
/// Terraces, ramps, ladders and roofs (rules: src/Levels.cs). Ground nobody has scanned is drawn, picked
/// and pointed at as if it were flat: `KnownH` is the only way anything here asks how high a tile is.
public static partial class View3D
{
    static int KnownH(Grid g, int x, int y) => !g.InBounds(x, y) ? 0 : x >= g.W ? g.LevelAt(x, y) : Vision.At(x, y) != Vision.Unseen ? g.Height[x, y] : ReferenceEquals(_capOf, g) ? _cap[x, y] : 0;

    /// The middle of a roof seen only by its edge is not a pit. An unscanned pocket whose whole rim is known,
    /// and raised to one level, is drawn as dark ground at that level: read off the rim, never off the pocket.
    static int[,] _cap; static Grid _capOf;
    static void CapUnknown(Grid g)
    {
        _capOf = null; if (!g.Levels || !Vision.Enabled) return;
        _cap = new int[g.W, g.H];
        var done = new bool[g.W, g.H]; var part = new List<(int x, int y)>();
        for (int sx = 0; sx < g.W; sx++) for (int sy = 0; sy < g.H; sy++)
        {
            if (done[sx, sy] || Vision.At(sx, sy) != Vision.Unseen) continue;
            part.Clear(); part.Add((sx, sy)); done[sx, sy] = true; int rim = -1;
            for (int i = 0; i < part.Count; i++) foreach (var (dx, dy) in Side)
            {
                int nx = part[i].x + dx, ny = part[i].y + dy;
                if (nx >= g.W || !g.InBounds(nx, ny)) rim = 0;
                else if (Vision.At(nx, ny) != Vision.Unseen) { int h = g.Height[nx, ny]; rim = rim == -1 || rim == h ? h : 0; }
                else if (!done[nx, ny]) { done[nx, ny] = true; part.Add((nx, ny)); }
            }
            foreach (var (x, y) in part) _cap[x, y] = Math.Max(0, rim);
        }
        _capOf = g;
    }
    static bool KnownRamp(Grid g, int x, int y) => g.IsRamp(x, y) && Vision.At(x, y) != Vision.Unseen;

    /// The height of a tile's surface under a point of it: level, or the slope of its ramp.
    static float SurfaceY(Grid g, int x, int y, float wx, float wz)
    {
        int h = KnownH(g, x, y);
        if (!KnownRamp(g, x, y)) return Alt(h);
        var (dx, dy) = Grid.WayDir(g.Ways[x, y]);
        return Alt(h + Util.Clamp(0.5f + (wx - Wx(x) - 0.5f) * dx + (wz - y - 0.5f) * dy, 0f, 1f));
    }

    /// The surface at the middle of a tile: where things standing on it stand.
    /// Where on the screen the middle of a tile is.
    public static System.Numerics.Vector2 TilePoint(Game g, int x, int y) => ToScreen(TileWorld(x, y, GroundY(g.Grid, x, y)), g.Cam3D);
    /// About what a tile covers there.
    public static Rectangle TileBox(Game g, int x, int y) { var p = TilePoint(g, x, y); float r = PixelsPerUnit(g.Cam3D) * 0.4f; return new Rectangle(p.X - r, p.Y - r, 2f * r, 2f * r); }
    /// The top of a tile's own block, on whichever floor. Props of the object pass stand on it.
    public static float TopOf(Grid g, int x, int y) => Alt(g.LevelAt(x, y));
    /// For the self-test: how high somebody on the tile stands.
    public static float StandAt(Grid g, int x, int y) => StandY(g, Atlas.X(x) + 0.5f, y + 0.5f, g.FloorAt(x));
    public static Vector3 Foot(Grid g, int x, int y) => TileWorld(x, y, GroundY(g, x, y));
    static float GroundY(Grid g, int x, int y) => Alt(KnownH(g, x, y) + (KnownRamp(g, x, y) ? 0.5f : 0f));

    /// A quad laid on a tile's surface.
    static void SurfaceQuad(Grid g, int x, int y, float lift, float inset, Color c)
    {
        if (!KnownRamp(g, x, y)) { GroundQuad(x, y, Alt(KnownH(g, x, y)) + lift, inset, c); return; }
        Vector3 P(float px, float pz) => new(px, SurfaceY(g, x, y, px, pz) + lift, pz);
        float a = Wx(x) + inset, b = a + 1 - 2 * inset, p = y + inset, q = y + 1 - inset;
        Raylib.DrawTriangle3D(P(a, p), P(a, q), P(b, q), c);
        Raylib.DrawTriangle3D(P(a, p), P(b, q), P(b, p), c);
    }

    /// Where a piece in motion is: level on its tile, and through a step it takes the edge in a short slope
    /// (up a ladder, off a ledge) instead of jumping at the boundary.
    /// `floor` is the highest floor the piece may stand on: past the rim, and over a stairwell, it is lower.
    static float StandY(Grid g, float wx, float wz, int floor = 0)
    {
        int x = Util.Clamp((int)MathF.Floor(wx), 0, g.W - 1), y = Util.Clamp((int)MathF.Floor(wz), 0, g.H - 1);
        float At(int tx, int ty)
        {
            if (floor > 0 && g.Under(tx, ty, floor) is var t && t.x >= g.W) return Alt(g.LevelAt(t.x, ty) + (g.IsRamp(t.x, ty) ? SlopeAt(t.x, tx, ty) : 0f));
            return Alt(g.Height[tx, ty] + (g.IsRamp(tx, ty) ? SlopeAt(tx, tx, ty) : 0f));
        }
        float SlopeAt(int c, int tx, int ty) { var (dx, dy) = Grid.WayDir(g.Ways[c, ty]); return Util.Clamp(0.5f + (wx - tx - 0.5f) * dx + (wz - ty - 0.5f) * dy, 0f, 1f); }
        float h = At(x, y); if (!g.Levels) return h;
        const float Ease = 0.28f;
        float fx = wx - x, fz = wz - y; int nx = x + (fx < 0.5f ? -1 : 1), ny = y + (fz < 0.5f ? -1 : 1);
        float ex = MathF.Min(fx, 1f - fx), ez = MathF.Min(fz, 1f - fz);
        if (ex < Ease && ex <= ez && nx < g.W && g.InBounds(nx, y)) h += (At(nx, y) - h) * 0.5f * (1f - ex / Ease);
        else if (ez < Ease && g.InBounds(x, ny)) h += (At(x, ny) - h) * 0.5f * (1f - ez / Ease);
        return h;
    }

    // ── The 2D feedback layer lies on one plane; this moves a point of it up to where its tile is ──
    static Grid _liftOn;
    /// What to add to a board-pixel position so it lands on the raised ground under it. Zero on a flat board
    /// and outside the air pass. The view is orthographic: up on the screen is a fixed shift along the floor.
    public static Vector2 Lift(Vector2 px)
    {
        if (_liftOn == null) return Vector2.Zero;
        float wx = (px.X - Cfg.OriginX) / Cfg.Tile, wz = (px.Y - Cfg.OriginY) / Cfg.Tile;
        int tx = (int)MathF.Floor(wx), tz = (int)MathF.Floor(wz);
        if (tx >= _liftOn.W || !_liftOn.InBounds(tx, tz)) return Vector2.Zero;
        float h = StandY(_liftOn, wx, wz, FloorOver(px, tx, tz)); if (h == 0f) return Vector2.Zero;
        var e = ToCam;
        return new Vector2(-e.X, -e.Z) * (h * Cfg.Tile / e.Y);
    }

    /// Which floor something in the air layer belongs to, where there is more than one: that of whoever stands
    /// there, and the one in view when that is nobody or two.
    static int FloorOver(Vector2 px, int tx, int tz)
    {
        if (_liftOn.Slab == null) return 0;
        if (_liftOn.Up[tx, tz] == 0) return TopFloor;
        int f = -1;
        if (_live != null && _live.Grid == _liftOn)
            foreach (var l in new[] { _live.Players, _live.Enemies }) foreach (var u in l)
                if (Vision.Shows(u) && Vector2.DistanceSquared(u.Pos, px) < Cfg.Tile * Cfg.Tile * 0.3f) { int k = FloorOf(_liftOn, u); f = f < 0 || f == k ? k : Floor; }
        return f < 0 ? Floor : f;
    }

    /// The floor a piece is drawn on. Through a step between two it is the upper one, until it stands.
    static int FloorOf(Grid g, Unit u)
    {
        int f = g.FloorAt(u.X);
        return g.Slab == null || Vector2.DistanceSquared(u.Pos, Util.TileCenter(u.X, u.Y)) < 1f ? f : Math.Max(f, u.DrawFloor);
    }

    /// Harness read: how far (px) the air layer misses the ground it should lie on, worst tile, over a few angles.
    public static float LiftError(Grid g)
    {
        float p0 = PitchDeg, y0 = YawDeg, worst = 0f; var on = _liftOn; _liftOn = g;
        foreach (var (p, y) in new[] { (DefaultPitch, DefaultYaw), (55f, 130f), (PitchMin, 250f) })
        {
            PitchDeg = p; YawDeg = y; var cam = MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH);
            for (int x = 0; x < g.W; x++) for (int z = 0; z < g.H; z++)
            {
                var c = Util.TileCenter(x, z);
                worst = MathF.Max(worst, Vector2.Distance(ProjectBoardPx(c + Lift(c), cam), ToScreen(TileWorld(x, z, FxPlaneY + TierH * g.Elev(x, z)), cam)));
            }
        }
        (PitchDeg, YawDeg, _liftOn) = (p0, y0, on);
        return worst;
    }

    // ── Ramps and ladders ────────────────────────────────────────────────────────────────────
    /// How strongly a level glows. Absolute, so nothing about the board's highest ground shows anywhere else.
    /// In a tower every floor has the ink of the first one: the picture shows one at a time.
    static int Shade(int h) => Atlas.Tall && h >= 4 ? 2 + h % 2 : h;
    static Color LevelInk(int h) => h != Shade(h) ? LevelInk(Shade(h)) : Pal.Mix(Pal.Mix(HS.Ground, HS.Key, h >= 2 ? 0.85f : 0.62f), HS.Glow, h switch { 1 => 0.08f, 2 => 0.55f, _ => 0.95f });

    /// The body of a raised tile: opaque, so a hill is ground and not a cage, remembered or in sight, and paler
    /// with every level.
    static void SolidGround(Grid g, int x, int y, Color plate)
    {
        bool ramp = g.IsRamp(x, y); int h = g.LevelAt(x, y);
        float lv = Shade(h) + (ramp ? 0.5f : 0f);
        var ink = LevelInk(Math.Max(1, h));
        // on a hill the paler ground says "higher"; a tower's floors are looked at one at a time, and paint for that
        // only takes the contrast from what stands on them (docs/TOWER.md, the picture)
        Color top = Pal.Mix(plate, ink, Atlas.Tall ? !ramp && _pageFloor == Floor ? 0.06f : 0.02f : 0.05f + 0.065f * lv), face = Pal.Mix(Pal.Mix(plate, Pal.Bg, 0.45f), ink, 0.07f);
        SurfaceQuad(g, x, y, -0.004f, 0f, top);
        foreach (var (dx, dy) in Side)
        {
            float cx = x + 0.5f + dx * 0.5f, cz = y + 0.5f + dy * 0.5f;
            Vector3 a = new(cx - dy * 0.5f, 0, cz - dx * 0.5f), b = new(cx + dy * 0.5f, 0, cz + dx * 0.5f);
            // a neighbour nobody has scanned counts as level with this one: no cliff is claimed
            float lo = g.InBounds(x + dx, y + dy) ? Vision.At(x + dx, y + dy) == Vision.Unseen ? Alt(h) : Alt(g.LevelAt(x + dx, y + dy)) : _pageFloor > 0 ? Alt(h) - SlabT : 0f;
            float ha = SurfaceY(g, x, y, a.X, a.Z) - 0.004f, hb = SurfaceY(g, x, y, b.X, b.Z) - 0.004f;
            if (MathF.Max(ha, hb) <= lo) continue;
            Quad(a with { Y = MathF.Min(lo, ha) }, a with { Y = ha }, b with { Y = hb }, b with { Y = MathF.Min(lo, hb) }, dx != 0 ? face : Pal.Mix(face, Pal.Bg, 0.35f));
        }
    }

    /// A ramp: a wedge with treads across it and arrows up its middle.
    static void RampTile(Grid g, int x, int y, Color col, bool wire)
    {
        var (dx, dy) = Grid.WayDir(g.Ways[x, y]);
        int l = g.LevelAt(x, y); float lo = Alt(l), hi = Alt(l + 1);
        Vector3 P(float along, float across, float h) => new(x + 0.5f + dx * along - dy * across, h, y + 0.5f + dy * along + dx * across);
        float Y(float along) => lo + (hi - lo) * (along + 0.5f);
        bool Mate(int s) => g.InBounds(x - dy * s, y + dx * s) && g.Ways[x - dy * s, y + dx * s] == g.Ways[x, y] && g.Height[x - dy * s, y + dx * s] == g.Height[x, y] && Vision.At(x - dy * s, y + dx * s) != Vision.Unseen;
        if (!wire && _holoPass != HoloLines)
        {
            Color F(float t) => _holoPass == HoloDepth ? col : Fade(col, FillA * t);
            Quad(P(-0.5f, -0.5f, lo), P(-0.5f, 0.5f, lo), P(0.5f, 0.5f, hi), P(0.5f, -0.5f, hi), F(1.9f));
            for (int s = -1; s <= 1; s += 2)
                if (!Mate(s)) { Vector3 a = P(-0.5f, 0.5f * s, lo), b = P(0.5f, 0.5f * s, lo), c = P(0.5f, 0.5f * s, hi); Raylib.DrawTriangle3D(a, b, c, F(1f)); Raylib.DrawTriangle3D(a, c, b, F(1f)); }
            return;
        }
        float al = col.A / 255f;
        var bright = Fade(Pal.Mix(col, Color.White, 0.35f), al);
        for (int s = -1; s <= 1; s += 2)
        {
            if (Mate(s)) continue;
            Wire.Stroke(P(-0.5f, 0.5f * s, lo), P(0.5f, 0.5f * s, hi), Wire.OutlinePx, bright);
            Wire.Stroke(P(0.5f, 0.5f * s, lo), P(0.5f, 0.5f * s, hi), Wire.CreasePx, Fade(col, 0.7f * al));
        }
        Wire.Stroke(P(-0.5f, -0.5f, lo), P(-0.5f, 0.5f, lo), Wire.CreasePx, bright);
        for (int i = 1; i <= 4; i++) { float a = -0.5f + i * 0.2f; Wire.Stroke(P(a, -0.5f, Y(a)), P(a, 0.5f, Y(a)), Wire.CreasePx, Fade(col, 0.42f * al)); }
        for (int i = 0; i < 2; i++)
        {
            float a = -0.12f + i * 0.28f;
            Wire.Stroke(P(a - 0.15f, -0.17f, Y(a - 0.15f) + 0.01f), P(a, 0f, Y(a) + 0.01f), 3f, bright);
            Wire.Stroke(P(a - 0.15f, 0.17f, Y(a - 0.15f) + 0.01f), P(a, 0f, Y(a) + 0.01f), 3f, bright);
        }
    }

    /// A ladder against the face it climbs: two rails that stand up over the edge, and rungs. Drawn only when
    /// both ends are known, so it never says how high unscanned ground is.
    static void Ladder(Grid g, int x, int y, Color col)
    {
        var w = g.WayAt(x, y); if (w < WayUp.LadderE) return;
        var (dx, dy) = Grid.WayDir(w);
        if (!g.InBounds(x + dx, y + dy)) return;
        int up = g.Slab == null ? 0 : g.Up[x + dx, y + dy];            // to a floor: the building shows how high it is
        if (up == 0 && Vision.At(x + dx, y + dy) == Vision.Unseen) return;
        float lo = Alt(g.LevelAt(x, y)), hi = Alt(up > 0 ? g.LevelAt(up, y + dy) : g.LevelAt(x + dx, y + dy));
        Vector3 P(float across, float h) => new(x + 0.5f + dx * 0.40f - dy * across, h, y + 0.5f + dy * 0.40f + dx * across);
        var bright = Fade(Pal.Mix(col, Color.White, 0.45f), col.A / 255f);
        for (int s = -1; s <= 1; s += 2) Wire.Stroke(P(0.20f * s, lo), P(0.20f * s, hi + 0.26f), 3f, bright);
        for (float h = lo + 0.12f; h < hi + 0.2f; h += 0.17f) Wire.Stroke(P(-0.20f, h), P(0.20f, h), 2f, bright);
        // the foot, so it can be found from above
        Vector3 F(float a, float b) => new(x + 0.5f + dx * a - dy * b, lo + 0.02f, y + 0.5f + dy * a + dx * b);
        Wire.Stroke(F(0.02f, -0.17f), F(0.17f, 0f), 3f, bright); Wire.Stroke(F(0.02f, 0.17f), F(0.17f, 0f), 3f, bright);
    }

    // ── What the pointed tile is, in one line ────────────────────────────────────────────────
    /// Which level, and how the selected soldier gets there. Null where there is nothing to say.
    public static string LevelLine(Game g, int x, int y)
    {
        if (g.MarchLine(x, y) is { } march) return march;
        var says = LevelWord(g, x, y); return g.WalkFrees ? (says == null ? "" : says + "  ") + g.FreesWord : says;
    }
    static string LevelWord(Game g, int x, int y)
    {
        var gr = g.Grid;
        // the outline says it too, but it is easy to overlook; and the second action is the one that shoots
        string price = g.PathPreview.Count == 0 || g.Selected is not { } walker ? null : walker.Slipstreaming ? g.MoveActions(x, y) == 0 ? "SLIPSTREAM: FREE" : "SLIPSTREAM: ONE ACTION" : g.MoveActions(x, y) > 1 ? walker.ActionsLeft > 2 ? "2 OF 3 ACTIONS" : "BOTH ACTIONS" : null;
        if (g.WorkNextTurn(x, y) is { } verb) price = (price ?? "LAST ACTION") + (g.WorkFromBeside(x, y) ? $", {verb} THIS TURN FROM BESIDE IT" : $", {verb} NEXT TURN");
        if (g.OutFrom(x, y) is { } way) price = price == null ? way : $"{price}, {way}";
        if (g.CorksMove(x, y) is { } corks) price = (price ?? "LAST ACTION") + ", " + corks;
        if (g.PathPreview.Count > 0 && g.SurgeFrom(g.Selected, x, y) is { } tired) price = (price == null ? "" : price + ", ") + $"FROM THERE: SURGE FOR {tired.Name}";
        // on flat ground too: who is in the way, and that one action is not enough
        if (price == null && g.PathPreview.Count == 0 && g.MoveCost != null && g.Selected is { Team: Team.Player, CanAct: true } && gr.InBounds(x, y) && OnPlan(x, y) && gr.IsFloor(x, y) && gr.LevelAt(x, y) == 0 && g.SeenUnitAt(x, y) == null
            && (g.InTheWay(x, y) != null || g.MoveCost[x, y] > 0) && g.MoveRefusal(x, y) is { } flat) return flat;
        if (!gr.Levels || !gr.InBounds(x, y) || !OnPlan(x, y) || !gr.IsFloor(x, y)) return price;
        int h = gr.LevelAt(x, y); var s = g.Selected;
        if (s == null || s.Team != Team.Player || g.MoveCost == null) return h == 0 ? null : gr.FloorAt(x) > 0 ? FloorName(gr.FloorAt(x)) : $"LEVEL {h}";
        int from = gr.LevelAt(s.X, s.Y);
        bool ramp = false, ladder = false; int drop = 0;
        var at = (x: s.X, y: s.Y);
        foreach (var (px, py) in g.PathPreview)
        {
            int d = gr.LevelAt(px, py) - gr.LevelAt(at.x, at.y);
            if (d != 0)
            {
                int c = gr.LevelStep(at.x, at.y, px, py);
                if (d > 0) { if (c == Heights.LadderCost) ladder = true; else ramp = true; }
                else if (c == Heights.DropCost) drop -= d;
            }
            at = (px, py);
        }
        string how = ladder ? "LADDER +2 TILES" : ramp ? "RAMP +1 TILE" : drop > 0 ? "DROP +1 TILE" : null;
        if (g.PathPreview.Count == 0 && h > from && g.MoveCost[x, y] < 0) how = Atlas.Tall ? g.TooFar(x, y) : gr.FloorAt(x) > 0 ? "TAKE THE STAIR OR A LADDER" : "TAKE A RAMP OR LADDER";
        if ((Atlas.Tall || h > 0) && g.PathPreview.Count == 0 && g.MoveCost[x, y] > s.MoveBudget) how = "TOO FAR FOR ONE ACTION";
        if (h == 0 && how == null && price != null && !g.ThroughWire(x, y) && !g.AtLedge(x, y)) return price;
        if (price != null) how = (how == null ? "" : how + "  ") + price;
        if (g.PathPreview.Count == 0 && g.InTheWay(x, y) is { } mate) how = $"{mate.Name} {(g.BlocksLadder ? "BLOCKS THE LADDER" : "IS IN THE WAY")}";
        if (g.PathPreview.Count == 0 && s != null && (x, y) == (s.X, s.Y)) how = null;
        // the foot of a way to a floor that is not in view: say where it goes and how to look
        var (wdx, wdy) = Grid.WayDir(gr.WayAt(x, y));
        if (gr.Slab != null && gr.WayAt(x, y) != WayUp.None && gr.InBounds(x + wdx, y + wdy) && (Floor == 0 && gr.FloorAt(x) == 0 || Atlas.Tall && gr.FloorAt(x) == Floor)
            && (gr.Up[x + wdx, y + wdy] > 0 || gr.Up[x, y] == 0 && StairOf(g, x, y))) return (gr.IsRamp(x, y) ? "STAIR" : "LADDER") + $" TO {FloorName(gr.FloorAt(x) + 1)}" + (g.MainSite is { Tower: true } && WireAt(g, x, y, true) ? $"  LIVE WIRE -{Game.WireDmg}" : "") + "  [PAGE UP] TO LOOK";
        if (g.ThroughWire(x, y)) how = (how == null ? "" : how + "  ") + $"LIVE WIRE -{Game.WireDmg}";
        if (g.AtLedge(x, y)) how = (how == null ? "" : how + "  ") + "LEDGE: A SHOVE OVER IT KILLS";
        if (h == 0 && how == null) return null;
        return (h == 0 ? "GROUND" : gr.FloorAt(x) > 0 ? FloorName(gr.FloorAt(x)) : Atlas.Tall ? "STAIR" : $"LEVEL {h}") + (how == null ? "" : "  " + how);
    }

    static bool StairOf(Game g, int x, int y) => g.SiteAt(x, y) is { } b && b.OnStair(x, y);

    /// What burns on the way that is drawn, as far as the squad has scanned it. Null: nothing does. PYROMANIACS never catch fire, but every hot tile sears.
    public static string HotWay(Game g)
    {
        bool On(Func<int, int, bool> hot) => g.PathPreview.Any(t => Vision.At(t.x, t.y) != Vision.Unseen && hot(t.x, t.y));
        int hot = g.PathPreview.Count(t => Vision.At(t.x, t.y) != Vision.Unseen && (g.Grid.IsVent(t.x, t.y) || g.Grid.IsFire(t.x, t.y)));
        return hot == 0 ? null : $"THROUGH {(On(g.Grid.IsVent) ? "A VENT" : "FIRE")}: -{hot * Unit.BurnDamage} HP" + (Combat.HasRunBoon(Boon.Pyromaniacs) ? "" : ", THEN IT BURNS");
    }

    static void DrawLevelLine(Game g, Camera3D cam)
    {
        if (!g.HoverValid || !g.IsPlayerInteractive()) return;
        int x = g.HoverX, y = g.HoverY; string s; Color ink;
        if (g.Arming is { Arc: true } or { At: Aimed.Foe or Aimed.Ally } && g.VerbRefusal(g.Arming, g.Selected, x, y) is { } no) (s, ink) = (no, Pal.Foe);
        else
        {
            if (Targeting(g) || g.SeenUnitAt(x, y) is { } on && (on.Team != Team.Player || g.WayUpAt(x, y) == null && !(g.SquadPicked && g.MarchPointed != null))) return;       // one of ours on the way up hides what it is; and the squad can be sent to the captive
            s = LevelLine(g, x, y); var hot = HotWay(g); if (s == null && hot == null) return;
            ink = g.MarchPointed is { } mp ? mp.No != null ? Pal.Suspect : Pal.Friend : hot != null || g.ThroughWire(x, y) || Atlas.Tall && s.Contains("LIVE WIRE") || g.AtLedge(x, y) ? Pal.Foe : g.InTheWay(x, y) != null || g.PathPreview.Count > 0 && s != null && (s.Contains("BOTH ACTIONS") || s.Contains("OF 3 ACTIONS")) ? Pal.Accent : g.PathPreview.Count > 0 ? Pal.Friend : Pal.TxtDim;
            if (hot != null) s = s == null ? hot : s + "  " + hot;
        }
        var p = ToScreen(TileWorld(x, y, GroundY(g.Grid, x, y)), cam);
        float half = PixelsPerUnit(cam) * 0.52f, low = p.Y + half - 1f, side = half + 6f + PillSize(s).X * 0.5f;
        AskPill(Say.Pointer, null, s, ink, true, false, null, 1, new Vector2(p.X, low), new Vector2(p.X, p.Y - half - 34f), new Vector2(p.X, low + 18f), new Vector2(p.X + side, p.Y - 8f), new Vector2(p.X - side, p.Y - 8f), new Vector2(p.X + side * 0.6f, low + 4f), new Vector2(p.X - side * 0.6f, low + 4f));
        (_asked[^1].Point, _asked[^1].PlaceX, _asked[^1].PlaceY) = (p, x, y);
    }
}
