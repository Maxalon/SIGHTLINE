using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// ════════════════════ WHAT THE MISSION IS ABOUT, AS THINGS ════════════════════
/// Models on the objective tiles (tools/props/kit.py, OBJECTIVE), and where a hunting pod believes the
/// squad to be. The beacon over a site names it; the model says what it is.
public static partial class View3D
{
    static readonly string[] ObjectModels = { "obj_terminal", "obj_relay", "obj_genset", "obj_cage", "obj_drive", "obj_case", "obj_padlight", "drum_fuel" };

    struct BoardObject { public string Model; public int X, Y; public float Ox, Oz, Scale; public Color Ink; public bool Seen; }
    static readonly List<BoardObject> _objects = new();

    static void ListObjects(Game g)
    {
        _objects.Clear();
        void Put(string m, int x, int y, Color ink, float scale = 1f, float ox = 0.5f, float oz = 0.5f, bool round = false)
        {
            byte at = Vision.At(x, y);
            if (at == Vision.Unseen || !round && g.SeenUnitAt(x, y) != null) return;      // whoever stands there comes first
            _objects.Add(new BoardObject { Model = m, X = x, Y = y, Ox = ox, Oz = oz, Scale = scale, Ink = ink, Seen = at == Vision.Visible });
        }
        if (g.HasTerminal) Put("obj_terminal", g.Terminal.x, g.Terminal.y, g.HackProgress >= Game.HackRequired ? Pal.Good : Pal.VipGold);
        if (g.HasSabotage || g.StagedFinale)
            for (int i = 0; i < g.SabotageSites.Count; i++)
                Put(g.StagedFinale ? "obj_relay" : "obj_genset", g.SabotageSites[i].Item1, g.SabotageSites[i].Item2,
                    g.LitRelay == i ? Pal.Suspect : g.SabotageBlown.Contains(i) ? Pal.Good : g.StagedFinale || g.ChargeWaits(i) ? Pal.VipGold : DormantInk);
        if (g.HasLoot && !g.LootAboard && g.LootOnGround) Put("obj_drive", g.LootTile.x, g.LootTile.y, Pal.VipGold, 1.15f);
        if (g.CachePresent) Put("obj_case", g.CacheX, g.CacheY, Pal.VipGold, 1.1f);
        if (g.Vip is { Alive: true } && g.CaptiveLocked) Put("obj_cage", g.Vip.X, g.Vip.Y, DormantInk, round: true);      // steel round a gold marker
        // a light on each outer corner of the landing pad
        foreach (var (x, y) in g.EvacZone)
            for (int k = 0; k < 4; k++)
            {
                int dx = (k & 1) == 0 ? -1 : 1, dy = (k & 2) == 0 ? -1 : 1;
                if (!g.EvacZone.Contains((x + dx, y)) && !g.EvacZone.Contains((x, y + dy)))
                    Put("obj_padlight", x, y, Pal.Good, 1.7f, 0.5f + dx * 0.36f, 0.5f + dy * 0.36f, round: true);
            }
    }

    static void ObjectProp(BoardObject o, Grid g, int pass)
    {
        var at = new Vector3(Wx(o.X) + o.Ox, GroundY(g, o.X, o.Y), o.Y + o.Oz);
        if (!Props) return;
        var m = _kit[o.Model];
        if (pass == HoloLines || pass == HoloOff)
        {
            var ink = pass == HoloOff ? Fade(Pal.Mix(o.Ink, Pal.TxtDim, 0.35f), 0.75f) : o.Ink;
            Wire.DrawFacing(o.Model, m, at, 0f, o.Scale, ToCam, ink, Fade(ink, 0.5f * ink.A / 255f));
            return;
        }
        if (o.Model == "obj_cage" && pass == HoloDepth) return;                              // bars hide nobody
        Rlgl.DrawRenderBatchActive();
        Raylib.DrawModelEx(m, at, Vector3.UnitY, 0f, Vector3.One * o.Scale, Fade(o.Ink, o.Model == "obj_cage" ? 0.12f : 0.42f));
        Rlgl.DrawRenderBatchActive();
    }

    // ── The fuel drum ────────────────────────────────────────────────────────────────────────
    static readonly Color BarrelInk = Pal.RGBA(255, 186, 64);

    /// A drum with a dark band and a slash of hazard marks on it, in whichever pass is running. Its SHAPE is
    /// what tells it from cover in a room of the same colour.
    static void Drum(Vector3 at)
    {
        if (!Props) { Solid(at with { Y = at.Y + 0.32f }, 0.52f, 0.64f, 0.52f, _holoCol, _holoCol); return; }
        var m = _kit["drum_fuel"];
        if (_wire) { var w = WireTint(_wireDim); Wire.DrawFacing("drum_fuel", m, at, 0f, 1f, ToCam, w, Fade(w, 0.4f * w.A / 255f)); return; }
        if (_holoPass == HoloLines)
        {
            Wire.DrawFacing("drum_fuel", m, at, 0f, 1f, ToCam, _holoCol, Fade(_holoCol, 0.30f));
            var e = ToCam; var f = Vector3.Normalize(new Vector3(e.X, 0, e.Z)); var s = new Vector3(f.Z, 0, -f.X);
            for (int i = -1; i <= 1; i++)
            {
                var c = at + f * 0.27f + s * (i * 0.12f);
                Wire.Stroke(c + new Vector3(0, 0.26f, 0) - s * 0.05f, c + new Vector3(0, 0.41f, 0) + s * 0.05f, 4f, _holoCol);
            }
            return;
        }
        Rlgl.DrawRenderBatchActive();
        Raylib.DrawModelEx(m, at, Vector3.UnitY, 0f, Vector3.One, Fade(_holoCol, 0.55f));
        Rlgl.DrawRenderBatchActive();
    }

    // ── Where they think the squad is ────────────────────────────────────────────────────────
    /// What an alerted pod had in mind the last time one of it was in sight. Written only then, so once the
    /// pod is off the picture the mark says nothing about what it has learned since, or whether it lives.
    static readonly Dictionary<int, (int x, int y)> _belief = new();
    static byte[,] _beliefFor;
    const int BeliefShown = 3;           // rounds without sight of the pod before the guess is worth nothing

    static void TrackBeliefs(Game g)
    {
        if (!Vision.Enabled || Vision.Tile != _beliefFor) { _belief.Clear(); _searchOff.Clear(); _searchers.Clear(); _beliefFor = Vision.Tile; }
        foreach (var e in g.Enemies)
            if (e.Alive && e.PodId >= 0 && Vision.Shows(e))
            { if (e.Active && g.PodExpects(e.PodId) is { } at) _belief[e.PodId] = at; else _belief.Remove(e.PodId); }
        if (_searchOff.Count > 0) { var now = g.Suspicions().Where(s => !s.noise).Select(s => (s.who[0].PodId, (s.x, s.y))).ToList(); foreach (var (pod, at) in _searchOff.ToList()) if (!now.Contains((pod, at)) && (g.PodExpects(pod) != at || g.PodInContact(pod))) _searchOff.Remove(pod); }
    }

    /// The mark says they WILL come, so it goes once they had a turn for it and nobody came nearer, all of them in sight: one that only digs in, wavers or runs.
    /// It is back as soon as they have another place in mind, or the same one anew.
    static readonly Dictionary<int, (int x, int y)> _searchOff = new();
    static readonly List<(int pod, int x, int y, List<(Unit who, int way)> from)> _searchers = new();
    /// As the squad's turn ends: who would have to come, and how far they have to go.
    public static void NoteSearch(Game g)
    {
        _searchers.Clear(); if (g.AutoPlay) return;
        foreach (var (x, y, noise, who) in g.Suspicions().ToList())
            if (!noise) { var way = g.Grid.CostMap(x, y, null, out _, 99999); _searchers.Add((who[0].PodId, x, y, who.ConvertAll(e => (e, way[e.X, e.Y])))); }
    }
    /// And as the next one begins.
    public static void CheckSearch(Game g)
    {
        foreach (var (pod, x, y, from) in _searchers)
        {
            var way = g.Grid.CostMap(x, y, null, out _, 99999);
            if (!from.Exists(f => f.who.Alive && (!Vision.Shows(f.who) || way[f.who.X, f.who.Y] is >= 0 and var left && (left < f.way || f.way < 0))))      // one who went out of sight may be on the way
                _searchOff[pod] = (x, y); else _searchOff.Remove(pod);
        }
        _searchers.Clear();
    }

    struct Suspicion { public int X, Y; public string Label; public List<(int x, int y)> From; }

    /// A pod in sight that has lost the squad, or is after a noise: the truth, which its member on screen is
    /// acting out. A pod out of sight: the memory above, joined to its LAST SEEN marks.
    static List<Suspicion> Suspicions(Game g)
    {
        var l = new List<Suspicion>(); var shown = new HashSet<int>();
        foreach (var e in g.Enemies) if (e.Alive && Vision.Shows(e)) shown.Add(e.PodId);
        foreach (var (x, y, noise, who) in g.Suspicions())
            if (noise || !_searchOff.TryGetValue(who[0].PodId, out var off) || off != (x, y)) l.Add(new Suspicion { X = x, Y = y, Label = noise ? "HEARD A NOISE HERE" : "THEY WILL SEARCH HERE", From = who.ConvertAll(e => (e.X, e.Y)) });
        foreach (var (pod, at) in _belief)
        {
            if (shown.Contains(pod) || g.Hunted(pod) || _searchOff.TryGetValue(pod, out var off) && off == at) continue;
            var from = new List<(int x, int y)>();
            foreach (var (u, s) in _seen) if (u.PodId == pod && u.Mobility > 0 && s.Alert == AlertLevel.Alert && Vision.Stamp - s.Turn <= BeliefShown) from.Add((s.X, s.Y));
            // a soldier still standing there is no news
            if (from.Count > 0 && !g.Players.Exists(p => p.Alive && Util.ChebyDist(p.X, p.Y, at.x, at.y) <= 1))
                l.Add(new Suspicion { X = at.x, Y = at.y, Label = "THEY WILL SEARCH HERE", From = from });
        }
        l.RemoveAll(s => g.InHeldGround(s.X, s.Y));       // the ground of a DEFEND: all of them come there, whoever they know of
        return l;
    }

    public static bool SearchStubs = true;        // off only for the self-test
    const float SearchStub = 42f; static float SearchRun;       // harness read: the longest stretch of it that was drawn
    static void DrawSuspicions(Game g, Camera3D cam)
    {
        if (g.Phase != Phase.PlayerTurn && g.Phase != Phase.EnemyTurn) return;
        float t = (float)Renderer.NowPublic, ppu = PixelsPerUnit(cam), px = 1f / ppu, pulse = 0.5f + 0.5f * MathF.Sin(t * 3f);
        var ink = Pal.Suspect; var named = new HashSet<(int, int)>();
        foreach (var s in Suspicions(g))
        {
            Vector2 At(int x, int y) => ToScreen(TileWorld(x, y, GroundY(g.Grid, x, y) + 0.05f), cam);
            if (Atlas.Tall && g.Grid.FloorAt(s.X) != Floor) continue;
            var w = TileWorld(s.X, s.Y, GroundY(g.Grid, s.X, s.Y) + 0.05f);
            Vector3 Map(Vector2 v) { var p = ToScreen(new Vector3(w.X + v.X, w.Y, w.Z + v.Y), cam); return new Vector3(p.X, p.Y, 0); }
            var c = ToScreen(w, cam);
            foreach (var (fx, fy) in s.From)
            {
                var from = At(fx, fy); var d = c - from; float len = d.Length();
                if (len < 40f) continue;
                d /= len;
                Vector2 a = from + d * 20f, b = c - d * (ppu * 0.36f + 4f), n = new(-d.Y, d.X);
                SearchRun = MathF.Max(SearchRun, !SearchStubs || Vector2.Distance(a, b) <= 2f * SearchStub + 20f ? Vector2.Distance(a, b) : SearchStub);
                // a way that is short is drawn whole; of a long one only how it sets out and how it arrives: right across the board it read as an order, or as a line of sight
                float way = Vector2.Distance(a, b);
                if (way <= 2f * SearchStub + 20f || !SearchStubs) Dashes(a, b, 2f, Fade(ink, 0.65f), 6f, 6f, t * 0.8f);
                else
                {
                    Dashes(a, a + d * SearchStub, 2f, Fade(ink, 0.65f), 6f, 6f, t * 0.8f); Dashes(b - d * SearchStub, b, 2f, Fade(ink, 0.65f), 6f, 6f, t * 0.8f);
                    var e = a + d * (SearchStub + 2f); Raylib.DrawLineEx(e, e - d * 7f + n * 4f, 2f, ink); Raylib.DrawLineEx(e, e - d * 7f - n * 4f, 2f, ink);
                }
                Raylib.DrawLineEx(b, b - d * 9f + n * 5f, 2f, ink); Raylib.DrawLineEx(b, b - d * 9f - n * 5f, 2f, ink);
            }
            if (!named.Add((s.X, s.Y))) continue;                       // two pods, one place
            // the squad's own round shape, hollow: an idea of a soldier, not one
            Disc(Map, 0, 0.36f, Fade(ink, 0.10f + 0.06f * pulse), 1f);
            Band(Map, 0, 0.36f - 2f * px, 0.36f, px, Fade(ink, 0.95f), dash: true);
            if (g.SeenUnitAt(s.X, s.Y) == null) BigText("?", c, ppu * 0.42f, ink);
            AskPill(Say.Guess, null, s.Label, ink, true, false, null, 0, new Vector2(c.X, c.Y + ppu * 0.27f), new Vector2(c.X, c.Y - ppu * 0.32f - 18f));
        }
    }

    /// Harness read: the tiles marked now.
    public static List<(int x, int y)> SuspectedTiles(Game g) => Suspicions(g).ConvertAll(s => (s.X, s.Y));
}
