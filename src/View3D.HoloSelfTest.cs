using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// SIGHTLINE_HOLOTEST — P70, the hologram and the scan layer as the player's default.
///
/// (A) COLOUR DISCIPLINE. Eight biome sets, pairwise distinct KEYs, a KEY and a SECOND that never
///     share a hue, and no terrain colour within reach of the four colours that already MEAN
///     something on this board — the squad's cyan, the hostile's red, the boss's orange and the
///     objective's gold. The owner asked for a lot of colour; this is what keeps a lot of colour
///     from turning into noise. The reserved distances hold in colourblind mode too.
/// (B) THE PASS IS LIVE: the same staged frame with `Holo` on and off differs substantially.
/// (C) UNSCANNED GROUND DRAWS NOTHING. With the layer on and nothing scanned, the board is the bare
///     backing, bar its boundary — against a control with the layer off, so the leg cannot pass by
///     drawing nothing.
/// (D) WHAT YOU CAN SHOOT, YOU CAN SEE. A hostile 15 tiles out on open ground is past the scan but
///     inside a sniper's reach: it is a contact. Behind a high wall it is not. Out of everyone's
///     reach it is not.
/// (E) A NEW MISSION STARTS UNSCANNED. Before P70 the memory carried over between same-sized boards.
/// (F) THE OPENING CAMERA: angled; the home board fits whole; a big board opens zoomed in on the
///     squad; a harness-staged camera is left alone.
public static partial class View3D
{
    public static string HoloSelfTest()
    {
        var fails = new List<string>();
        var detail = new System.Text.StringBuilder();

        // ── (A) colour discipline ─────────────────────────────────────────────────────────────
        float D(Color a, Color b) => MathF.Sqrt((a.R - b.R) * (a.R - b.R) + (a.G - b.G) * (a.G - b.G) + (a.B - b.B) * (a.B - b.B));
        bool cb0 = Pal.Colorblind; int nSets = 0;
        foreach (bool cb in new[] { false, true })
        {
        Pal.SetColorblind(cb);
        var reserved = new (string n, Color c)[] { ("squad", Pal.Friend), ("hostile", Pal.Foe), ("boss", Pal.Elite),
                                                   ("objective", Pal.VipGold), ("accent", Pal.Accent) };
        const float MinReserved = 55f, MinKeys = 40f, MinPair = 60f;
        var sets = Biome.All.Select(b => (b.Name, HoloFor(b))).ToArray();
        for (int i = 0; i < sets.Length; i++)
        {
            var (n, hs) = sets[i];
            if (D(hs.Key, hs.Second) < MinPair) fails.Add($"(A) {(cb ? "colourblind " : "")}{n}: KEY and SECOND are {D(hs.Key, hs.Second):0} apart");
            foreach (var (rn, rc) in reserved)
            {
                if (D(hs.Second, rc) < MinReserved) fails.Add($"(A) {(cb ? "colourblind " : "")}{n}: SECOND is {D(hs.Second, rc):0} from the {rn} colour");
                if (D(hs.Key, rc) < MinReserved) fails.Add($"(A) {(cb ? "colourblind " : "")}{n}: KEY is {D(hs.Key, rc):0} from the {rn} colour");
            }
            for (int j = i + 1; j < sets.Length; j++)
                if (D(hs.Key, sets[j].Item2.Key) < MinKeys && !cb) fails.Add($"(A) {(cb ? "colourblind " : "")}{n} and {sets[j].Name} share a key hue");
        }
        nSets = sets.Length;
        }
        Pal.SetColorblind(cb0);
        detail.Append($"{nSets} sets; ");

        // ── render legs ───────────────────────────────────────────────────────────────────────
        float savedP = PitchDeg, savedY = YawDeg, savedZ = Zoom; var savedPan = Pan;
        bool savedHolo = Holo, savedVision = Vision.Enabled, savedPinned = CameraPinned;
        double savedRT = Renderer.TimePin, savedHT = Hud.TimePin;
        var savedMouse = Hud.MousePin;
        try
        {
            Renderer.TimePin = 12.0; Hud.TimePin = 12.0; Hud.MousePin = new Vector2(-9999, -9999);
            Vision.Enabled = false; CameraPinned = false;
            var game = new Game { NoPersist = true };
            game.StartMission(1);
            var grid = game.Grid;
            Scene = game.Biome;
            float aspect = (float)Cfg.ScreenW / Cfg.ScreenH;
            ResetCamera();

            Image Frame3D()
            {
                var cam = MakeCamera(grid, aspect);
                Raylib.BeginDrawing();
                Raylib.ClearBackground(Pal.Bg);
                Raylib.BeginMode3D(cam);
                DrawTerrain(grid);
                Raylib.EndMode3D();
                Raylib.EndDrawing();
                return Raylib.LoadImageFromScreen();
            }
            int Diff(Image a, Image b)
            {
                int n = 0;
                for (int y = 0; y < a.Height; y += 2)
                    for (int x = 0; x < a.Width; x += 2)
                    {
                        var ca = Raylib.GetImageColor(a, x, y); var cb = Raylib.GetImageColor(b, x, y);
                        if (ca.R != cb.R || ca.G != cb.G || ca.B != cb.B) n++;
                    }
                return n;
            }
            // (B) live
            Holo = true;  var on = Frame3D();
            Holo = false; var off = Frame3D();
            Holo = true;
            int moved = Diff(on, off), total = (on.Width / 2) * (on.Height / 2);
            Raylib.UnloadImage(on); Raylib.UnloadImage(off);
            detail.Append($"holo vs lit {100f * moved / total:0}% px; ");
            if (moved < total * 0.05f) fails.Add($"(B) the hologram changed only {100f * moved / total:0.0}% of the frame");

            // (C) unscanned ground is the same picture whatever is on it: only the board's size and the biome
            // may show. Everything a board can carry is stamped on the second one. The same change on a
            // scanned board is the control.
            {
                void Clear()
                {
                    for (int x = 0; x < grid.W; x++) for (int y = 0; y < grid.H; y++)
                    { grid.Tiles[x, y] = TileType.Floor; grid.Height[x, y] = 0; grid.Barrel[x, y] = false; grid.Ground[x, y] = GroundKind.None; }
                    grid.ClearEdges(); grid.ClearLevels(); grid.Levels = true;
                }
                void Stamp()
                {
                    for (int x = 12; x < 17; x++) for (int y = 3; y < 8; y++) grid.Height[x, y] = x > 14 ? 3 : 2;
                    grid.Ways[12, 2] = WayUp.LadderS; grid.Height[11, 5] = 1; grid.Ways[11, 5] = WayUp.RampE; grid.Ways[10, 5] = WayUp.RampE;
                    grid.Height[8, 4] = 2; grid.Barrel[9, 6] = true; grid.Tiles[10, 5] = TileType.HighCover; grid.Tiles[11, 7] = TileType.LowCover;
                    for (int x = 6; x < 12; x++) for (int y = 2; y < 4; y++) grid.Ground[x, y] = GroundKind.Rift;
                    for (int y = 4; y < 9; y++) grid.SetEdgeV(5, y, y == 5 ? EdgeKind.Door : y == 7 ? EdgeKind.Low : EdgeKind.High);
                }
                int[] px = new int[2]; var lattice = new List<string>();
                for (int scanned = 0; scanned < 2; scanned++)
                {
                    Vision.Enabled = scanned == 0; if (Vision.Enabled) Vision.Reset(grid);
                    Clear(); var a = Frame3D(); Stamp(); var b = Frame3D();
                    px[scanned] = Diff(a, b);
                    if (scanned == 0)
                    {
                        // the middle of the board stays near black, whichever place this is
                        var was = Scene;
                        foreach (var place in Biome.All)
                        {
                            Scene = place; var c0 = Frame3D(); int hot = 0;
                            for (int y = (int)(Cfg.ScreenH * 0.4f); y < Cfg.ScreenH * 0.55f; y++) for (int x = (int)(Cfg.ScreenW * 0.4f); x < Cfg.ScreenW * 0.6f; x++)
                            { var c = Raylib.GetImageColor(c0, x, y); hot = Math.Max(hot, Math.Max(c.R, Math.Max(c.G, c.B))); }
                            Raylib.UnloadImage(c0); lattice.Add($"{place.Name} {hot}");
                            if (hot > 110) fails.Add($"(C) unscanned ground is as bright as {hot}/255 in {place.Name}");
                            if (hot < 20) fails.Add($"(C) unscanned ground shows no lattice (brightest {hot}/255) in {place.Name}");
                        }
                        Scene = was;
                    }
                    Raylib.UnloadImage(a); Raylib.UnloadImage(b);
                }
                detail.Append($"terrain moved {px[0]} px unscanned, {px[1]} scanned; unscanned brightness {string.Join(", ", lattice)}; ");
                if (px[0] != 0) fails.Add($"(C) terrain nobody has scanned changed {px[0]} pixels");
                if (px[1] < 2000) fails.Add($"(C) the control moved only {px[1]} pixels - the leg cannot tell");
            }

            // (H) a line drawn on the floor is a line, not dashes, at every tilt and zoom: along the lattice of unscanned
            // ground and of scanned ground, no stretch where it is gone.
            {
                float worst = 0f; string at = null;
                foreach (bool scanned in new[] { false, true }) foreach (float pitch in new[] { 22f, 40f, 70f }) foreach (float yaw in new[] { 4f, 15f, 75f }) foreach (float zoom in new[] { 1f, 2f })
                {
                    ResetCamera(); PitchDeg = pitch; YawDeg = yaw; Zoom = zoom; Vision.Enabled = !scanned; if (!scanned) Vision.Reset(grid);
                    for (int x = 0; x < grid.W; x++) for (int y = 0; y < grid.H; y++)
                    { grid.Tiles[x, y] = TileType.Floor; grid.Height[x, y] = 0; grid.Barrel[x, y] = false; grid.Ground[x, y] = GroundKind.None; }
                    grid.ClearEdges(); grid.ClearLevels();
                    var cam = MakeCamera(grid, aspect); var img = Frame3D(); int n = 0, gone = 0;
                    var lit = new List<float>();
                    for (float x = 7.05f; x < 11f; x += 0.02f)
                    {
                        if (MathF.Abs(x - MathF.Round(x)) < 0.12f) continue;                       // not where another line crosses
                        var p = ToScreen(new Vector3(x, scanned ? 0.004f : -0.02f, 5f), cam); int px = (int)p.X, py = (int)p.Y; if (px < 2 || py < 6 || px > img.Width - 3 || py > img.Height - 7) continue;
                        float top = 0f; for (int d = -1; d <= 1; d++) { var c = Raylib.GetImageColor(img, px, py + d); top = MathF.Max(top, c.R + c.G + c.B); }
                        lit.Add(top); n++;
                    }
                    Raylib.UnloadImage(img); if (n < 40) { fails.Add($"(H) stage: {n} points of the line are on the glass"); continue; }
                    var bed = MakeBed(scanned); lit.Sort(); float full = lit[(int)(n * 0.9f)] - bed; foreach (float v in lit) if (v - bed < 0.25f * full) gone++;
                    if (gone > worst * n) { worst = (float)gone / n; at = $"{(scanned ? "scanned" : "unscanned")}, pitch {pitch}, yaw {yaw}, zoom {zoom}"; }
                }
                float MakeBed(bool scanned) { var c = Pal.Mix(Pal.Bg, HS.Ground, scanned ? 0.30f : 0.10f); return c.R + c.G + c.B; }
                detail.Append($"floor lines: at worst {100f * worst:0}% of one is missing; ");
                if (worst > 0.12f) fails.Add($"(H) {100f * worst:0}% of a line on the floor is missing ({at})");
                ResetCamera(); Vision.Enabled = false;
            }

            // (J) every place has a ground of its own, as strong as the others': what its marks add to the bare plate
            {
                var was = Scene; Vision.Enabled = false; ResetCamera(); Zoom = 2f; var ink = new List<(string n, float v)>();
                foreach (var place in Biome.All)
                {
                    Scene = place; _plainGround = true; var bare = Frame3D(); _plainGround = false; var img = Frame3D(); float sum = 0f; int n = 0;
                    var cam = MakeCamera(grid, aspect);
                    for (float y = 3f; y < 8f; y += 0.04f) for (float x = 5f; x < 13f; x += 0.04f)
                    {
                        if (MathF.Abs(x - MathF.Round(x)) < 0.11f || MathF.Abs(y - MathF.Round(y)) < 0.11f) continue;      // what runs along the lattice is the lattice
                        var p = ToScreen(new Vector3(x, 0f, y), cam); var (a, b) = (Raylib.GetImageColor(bare, (int)p.X, (int)p.Y), Raylib.GetImageColor(img, (int)p.X, (int)p.Y));
                        sum += MathF.Abs(a.R + a.G + a.B - b.R - b.G - b.B); n++;
                    }
                    Raylib.UnloadImage(bare); Raylib.UnloadImage(img); ink.Add((place.Name, sum / n));
                }
                Scene = was; ResetCamera(); float mid = ink.Select(k => k.v).OrderBy(v => v).ElementAt(ink.Count / 2);
                detail.Append($"ground marks {string.Join(", ", ink.Select(k => $"{k.n} {k.v:0.0}"))}; ");
                foreach (var (n, v) in ink) if (v < 0.5f * mid || v > 2f * mid) fails.Add($"(J) the ground of {n} is {(v < mid ? "next to nothing" : "louder than the rest")}: {v:0.0} where the middle one has {mid:0.0}");
            }

            // (I) the floor of a room is another than the ground outside, and says so on scanned tiles only
            {
                var (was, live) = (game.Sites, _live); _live = game;
                try
                {
                    int Told(bool scan)
                    {
                        Vision.Enabled = scan; if (scan) Vision.Reset(grid);
                        game.Sites = new(); var a = Frame3D();
                        var s = new Mission.Site { X = 5, Y = 3, W = 5, H = 5, Plan = new char[5, 5] };
                        for (int x = 0; x < 5; x++) for (int y = 0; y < 5; y++) { s.Plan[x, y] = 'A'; s.Tiles.Add((5 + x, 3 + y)); }
                        game.Sites = new() { s }; var b = Frame3D(); int d = Diff(a, b); Raylib.UnloadImage(a); Raylib.UnloadImage(b); return d;
                    }
                    int seen = Told(false), dark = Told(true); detail.Append($"a room moves {seen} px scanned, {dark} unscanned; ");
                    if (seen < 1500) fails.Add($"(I) the floor of a room looks like the ground outside ({seen} px)");
                    if (dark != 0) fails.Add($"(I) a room nobody has scanned shows ({dark} px)");
                }
                finally { game.Sites = was; _live = live; Vision.Enabled = false; }
            }

            // (G) a house with two floors: what is cut away, or under the slab, or not scanned, is not drawn; the
            // floor in view is; and paint on it lands on it.
            {
                var (keep, w0, h0, t0) = (game.Grid, Cfg.GridW, Cfg.GridH, Cfg.Tile); var mine = grid;
                try
                {
                    int Moved(int floor, bool scan, bool upstairs)
                    {
                        Image Shot(bool stuff)
                        {
                            grid = game.Grid = Game.House(out int R); int x = upstairs ? R + 3 : 9;
                            if (stuff) { grid.Tiles[x, 3] = TileType.HighCover; grid.Barrel[x + 1, 3] = true; grid.Tiles[x, 7] = TileType.LowCover; }
                            Vision.Enabled = scan; if (scan) Vision.Reset(grid);
                            KnowFloors(game); TopFloor = 1; _floor = floor;
                            return Frame3D();
                        }
                        var a = Shot(false); var b = Shot(true); int n = Diff(a, b); Raylib.UnloadImage(a); Raylib.UnloadImage(b); return n;
                    }
                    int cut = Moved(0, false, true), shown = Moved(1, false, true), under = Moved(1, false, false), below = Moved(0, false, false), dark = Moved(1, true, true);
                    detail.Append($"floors: furniture upstairs moves {shown} px in view, {cut} cut away, {dark} unscanned, downstairs {below} and {under} under the slab; ");
                    if (cut != 0) fails.Add($"(G) a floor that is cut away still draws its furniture ({cut} px)");
                    if (under != 0) fails.Add($"(G) furniture under the slab is drawn through it ({under} px)");
                    if (dark != 0) fails.Add($"(G) an unscanned floor gives away what stands on it ({dark} px)");
                    if (shown < 300 || below < 300) fails.Add($"(G) the floor in view shows {shown} px of its furniture, the ground {below}");

                    grid = game.Grid = Game.House(out int r0); Vision.Enabled = false; TopFloor = 1; (DecalProbeX, DecalProbeY) = (r0 + 4, 4);
                    foreach (int floor in new[] { 1, 0 })
                    {
                        _floor = floor; var cam = MakeCamera(grid, aspect);
                        Raylib.BeginDrawing(); Raylib.ClearBackground(Pal.RGBA(0, 0, 0)); BakeDecals(game);
                        Raylib.BeginMode3D(cam); DrawTerrain(grid); DrawDecalLayer(grid); Raylib.EndMode3D(); Raylib.EndDrawing();
                        var img = Raylib.LoadImageFromScreen(); var at = ToScreen(TileWorld(r0 + 4, 4, FloorH), cam); var c = Raylib.GetImageColor(img, (int)at.X, (int)at.Y); Raylib.UnloadImage(img);
                        if ((c.R > 180 && c.G < 90 && c.B > 180) != (floor == 1)) fails.Add($"(G) paint on a tile upstairs, looking at floor {floor}: the pixel is {c.R},{c.G},{c.B}");
                    }
                }
                finally { DecalProbeX = DecalProbeY = -1; grid = game.Grid = mine; Atlas.Clear(); ForgetFloors(); Vision.Enabled = false; Cfg.SetBoard(w0, h0, t0); }
            }

            // ── (D) contacts ────────────────────────────────────────────────────────────────
            {
                for (int x = 0; x < grid.W; x++) for (int y = 0; y < grid.H; y++)
                { grid.Tiles[x, y] = TileType.Floor; grid.Height[x, y] = 0; }
                grid.ClearEdges();
                if (grid.Ground != null) for (int x = 0; x < grid.W; x++) for (int y = 0; y < grid.H; y++) grid.Ground[x, y] = GroundKind.None;
                grid.ClearHazards();
                var sniper = game.Players.First(p => p.Alive && !p.IsVip);
                foreach (var p in game.Players) if (p != sniper) p.Alive = false;   // only one pair of eyes
                var foe = game.Enemies.First(e => e.Alive);
                foreach (var e in game.Enemies) if (e != foe) e.Alive = false;
                sniper.Weapon = Weapon.Make(WeaponKind.Sniper);
                sniper.X = 1; sniper.Y = 5; sniper.SyncPos();
                foe.X = 16; foe.Y = 5; foe.SyncPos();
                Vision.Enabled = true; Vision.Reset(grid);
                void Look() { Vision.Refresh(grid, game.Players.Concat(game.Enemies).ToList()); game.RefreshContacts(); }
                Look();
                if (Vision.At(foe.X, foe.Y) == Vision.Visible) fails.Add("(D) the probe hostile is inside the scan — the leg tests nothing");
                if (!Vision.Shows(foe)) fails.Add("(D) a hostile under a sniper's line of fire is not on the picture");
                for (int y = 0; y < grid.H; y++) grid.SetEdgeV(10, y, EdgeKind.High);
                Look();
                if (Vision.Shows(foe)) fails.Add("(D) a hostile behind a high wall is on the picture");
                grid.ClearEdges();
                sniper.Weapon = Weapon.Make(WeaponKind.Shotgun);
                Look();
                if (Vision.Shows(foe)) fails.Add("(D) a hostile out of every weapon's reach and past the scan is on the picture");
                Vision.Enabled = false; game.RefreshContacts();
                if (!Vision.Shows(foe)) fails.Add("(D) with the layer off a hostile is hidden");
            }

            // ── (E) a new mission starts unscanned ──────────────────────────────────────────
            {
                var g2 = new Game { NoPersist = true };
                Vision.Enabled = true;
                g2.StartMission(1);
                Vision.Refresh(g2.Grid, g2.Players.ToList());
                var p0 = g2.Players.First(p => p.Alive);
                if (Vision.At(p0.X, p0.Y) != Vision.Visible) fails.Add("(E) the squad's own tile is not scanned after a refresh");
                g2.DebugResetupMission();
                int lit = 0;
                for (int x = 0; x < g2.Grid.W; x++) for (int y = 0; y < g2.Grid.H; y++) if (Vision.At(x, y) != Vision.Unseen) lit++;
                if (lit > 0) fails.Add($"(E) the next mission opened with {lit} tiles already scanned from the last");
                Vision.Enabled = false;
            }

            // ── (F) the opening camera ──────────────────────────────────────────────────────
            {
                PitchDeg = 70f; YawDeg = 0f; Zoom = 2f; Pan = new Vector2(3, 3);
                FrameOnSquad(grid, game.Players);
                if (PitchDeg != DefaultPitch || YawDeg != DefaultYaw) fails.Add("(F) the opening framing is not the default angle");
                if (grid.W <= 18 && (Zoom != 1f || Pan != Vector2.Zero)) fails.Add("(F) the home board does not open whole");
                if (YawDeg % 90f == 0f) fails.Add("(F) the default framing is square-on to the grid — boxes show one face");

                int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile;
                try
                {
                    Cfg.SetBoard(40, 24);
                    var big = new Grid();
                    var squad = new List<Unit>();
                    foreach (var p in game.Players.Take(3)) { var u = Mission.TrainingSquad()[0]; squad.Add(u); }
                    for (int i = 0; i < squad.Count; i++) { squad[i].X = 2 + i; squad[i].Y = 20; squad[i].SyncPos(); }
                    FrameOnSquad(big, squad);
                    if (Zoom <= 1.01f) fails.Add($"(F) a 40x24 board opened at zoom {Zoom:0.00} — the whole map, not the squad");
                    if (!(Pan.X < 0f && Pan.Y > 0f)) fails.Add($"(F) a squad in the bottom-left corner opened the camera at pan {Pan.X:0.0},{Pan.Y:0.0}");
                    detail.Append($"40x24 zoom {Zoom:0.0} pan {Pan.X:0},{Pan.Y:0}; ");
                    CameraPinned = true; PitchDeg = 70f; Zoom = 1.5f;
                    FrameOnSquad(big, squad);
                    if (PitchDeg != 70f || Zoom != 1.5f) fails.Add("(F) a pinned camera was re-framed");
                    CameraPinned = false;
                }
                finally { Cfg.SetBoard(w0, h0, t0); }
            }
        }
        catch (Exception e) { fails.Add($"threw: {e.GetType().Name}: {e.Message}"); }
        finally
        {
            PitchDeg = savedP; YawDeg = savedY; Zoom = savedZ; Pan = savedPan;
            Holo = savedHolo; Vision.Enabled = savedVision; CameraPinned = savedPinned;
            Vision.Contacts.Clear();
            Renderer.TimePin = savedRT; Hud.TimePin = savedHT; Hud.MousePin = savedMouse;
        }

        return fails.Count == 0
            ? "HOLOTEST: PASS (eight biome hologram sets with distinct keys, no terrain colour near the squad / hostile / "
              + "boss / objective colours; the pass is live; unscanned ground looks the same whatever is on it; "
              + "a hostile under a line of fire is shown and one behind a wall or out of reach is not; a new mission "
              + "starts unscanned; the camera opens angled, whole on the home board and on the squad on a big one) ["
              + detail.ToString().TrimEnd() + "]"
            : "HOLOTEST: FAIL (" + string.Join(" | ", fails.Distinct()) + ") [" + detail.ToString().TrimEnd() + "]";
    }
}
