using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// SIGHTLINE_MARKERTEST — claims about unit markers.
/// (A) unit state maps to the marker the manual describes, and no two states share one.
/// (B) a pointer anywhere on a marker picks that unit, where the ground picker alone gives the tile behind.
/// (C) nothing about a hostile out of sight reaches the frame or the picker; a last-seen mark stays
///     where the hostile was seen, does not move or vanish with it, and goes when the tile is looked at.
/// (G) no plate hops while units walk and the camera turns; (H) one on another floor is an outline.
public static partial class View3D
{
    public static string MarkerSelfTest()
    {
        var fails = new List<string>();
        var detail = new System.Text.StringBuilder();
        double rt = Renderer.TimePin, ht = Hud.TimePin; var mp = Hud.MousePin;
        try
        {
            Renderer.TimePin = Hud.TimePin = 12.0; Hud.MousePin = new Vector2(-9999, -9999);
            var game = new Game { NoPersist = true };
            game.StartMission(1);
            game.Phase = Phase.PlayerTurn;
            var grid = game.Grid;
            for (int x = 0; x < grid.W; x++) for (int y = 0; y < grid.H; y++)
            { grid.Tiles[x, y] = TileType.Floor; grid.Height[x, y] = 0; if (grid.Ground != null) grid.Ground[x, y] = GroundKind.None; }
            grid.ClearEdges(); grid.ClearHazards();
            var pal = game.Players.First(p => p.Alive && !p.IsVip); var foe = game.Enemies.First(e => e.Alive);
            foreach (var p in game.Players) if (p != pal) p.Alive = false;
            foreach (var e in game.Enemies) if (e != foe) e.Alive = false;

            // (A)
            void Is(string what, Mark want, Unit u, Unit sel = null)
            { var got = MarkOf(u, sel); if (got != want) fails.Add($"(A) {what} draws as {got}, want {want}"); }
            Unit Foe(AlertLevel a, string cls = "GRUNT", bool boss = false) => new() { Team = Team.Enemy, Cls = cls, Alert = a, IsBoss = boss, Hp = 5, Alive = true };
            Unit Pal_(int actions, bool vip = false, bool down = false) => new() { Team = Team.Player, Cls = "ASSAULT", ActionsLeft = actions, IsVip = vip, Downed = down, Hp = 5, Alive = true };
            Is("an unaware hostile", Mark.Dormant, Foe(AlertLevel.Unaware));
            Is("an unaware boss", Mark.Dormant, Foe(AlertLevel.Unaware, "ELITE", true));     // no peek at what sleeps
            Is("a suspicious hostile", Mark.Suspicious, Foe(AlertLevel.Suspicious));
            Is("an alert hostile", Mark.Alert, Foe(AlertLevel.Alert));
            Is("an alert elite", Mark.Boss, Foe(AlertLevel.Alert, "ELITE"));
            Is("a soldier with actions", Mark.Soldier, Pal_(2));
            Is("a soldier without", Mark.Spent, Pal_(0));
            var s = Pal_(2); Is("the selected soldier", Mark.Selected, s, s);
            Is("a downed soldier", Mark.Downed, Pal_(0, down: true));
            Is("the asset", Mark.Asset, Pal_(1, vip: true));
            if (Sides(Foe(AlertLevel.Alert)) == Sides(Pal_(2)) || Sides(Pal_(2)) == Sides(Pal_(1, vip: true))) fails.Add("(A) two teams share a shape");

            // (B)
            Vision.Enabled = false;
            foe.Alert = AlertLevel.Alert; foe.X = 9; foe.Y = 6; foe.SyncPos(); pal.X = 3; pal.Y = 3; pal.SyncPos();
            int asked = 0, behind = 0;
            foreach (var (p, y, z) in new[] { (DefaultPitch, DefaultYaw, 1f), (30f, 15f, 1f), (60f, 45f, 2f), (46f, 200f, 1f) })
            {
                PitchDeg = p; YawDeg = y; Zoom = z; Pan = Vector2.Zero; ClampPan(grid);
                foreach (var u in new[] { foe, pal })
                {
                    var b = MarkerAt(grid, u, game.Cam3D);
                    foreach (var at in new[] { b.Plate, b.Plate - new Vector2(0, b.R * 0.8f), b.Plate + new Vector2(b.R * 0.7f, 0), new Vector2(b.Hp.X + 3, b.Hp.Y + 3), b.Ground })
                    {
                        asked++;
                        if (!game.PickTile(at, out int tx, out int ty) || tx != u.X || ty != u.Y) fails.Add($"(B) p{p:0}/y{y:0}: a pointer on {u.Cls} at {at.X - b.Ground.X:0},{at.Y - b.Ground.Y:0} from its base picked {tx},{ty}, not {u.X},{u.Y}");
                        if (!PickTile(grid, at, game.Cam3D, out tx, out ty) || tx != u.X || ty != u.Y) behind++;
                    }
                }
            }
            detail.Append($"{asked} points on markers, {behind} over another tile; ");
            if (behind < 8) fails.Add($"(B) only {behind} probes lie over another tile — the leg cannot tell the pickers apart");
            game.Arming = Game.VerbRow("vault");
            var fb = MarkerAt(grid, foe, game.Cam3D);
            if (game.PickTile(fb.Plate, out int vx, out int vy) && vx == foe.X && vy == foe.Y) fails.Add("(B) a vault, which wants ground, picked the unit");
            game.Arming = null;

            // (C)
            PitchDeg = DefaultPitch; YawDeg = DefaultYaw; Zoom = 1f; Pan = Vector2.Zero;
            Vision.Enabled = true; Vision.Reset(grid); Vision.Stamp = 1;
            for (int y = 0; y < grid.H; y++) grid.SetEdgeV(12, y, EdgeKind.High);
            pal.Weapon = Weapon.Make(WeaponKind.Shotgun);
            void Look() { Vision.Refresh(grid, AllUnits(game)); game.RefreshContacts(); TrackSightings(game.Enemies); }
            Image Frame()
            {
                var cam = game.Cam3D; _live = game;
                Raylib.BeginDrawing(); Raylib.ClearBackground(Pal.Bg);
                Raylib.BeginMode3D(cam); DrawChips(grid, AllUnits(game)); Raylib.EndMode3D();
                DrawMarkers(grid, AllUnits(game), cam); DrawUnitState(game, AllUnits(game), cam);
                Raylib.EndDrawing(); return Raylib.LoadImageFromScreen();
            }
            int Diff(Image a, Image b)
            {
                int n = 0;
                for (int y = 0; y < a.Height; y += 2) for (int x = 0; x < a.Width; x += 2)
                { var p = Raylib.GetImageColor(a, x, y); var q = Raylib.GetImageColor(b, x, y); if (p.R != q.R || p.G != q.G || p.B != q.B) n++; }
                Raylib.UnloadImage(a); Raylib.UnloadImage(b); return n;
            }
            foe.X = 15; foe.Y = 6; foe.SyncPos(); Look();
            if (Vision.Shows(foe)) fails.Add("(C) the probe hostile is in sight behind a wall — the leg tests nothing");
            var with = Frame(); foe.Alive = false; var without = Frame(); foe.Alive = true;
            int leak = Diff(with, without);
            if (leak > 0) fails.Add($"(C) a hostile nobody can see changed {leak} pixels");
            var hb = MarkerAt(grid, foe, game.Cam3D);
            if (PickUnit(grid, AllUnits(game), hb.Plate, game.Cam3D) != null) fails.Add("(C) the pointer found a hostile nobody can see");
            if (LastSeen().Count != 0) fails.Add("(C) a last-seen mark for a hostile never seen");

            foe.X = 8; foe.Y = 6; foe.SyncPos(); Look();
            if (!Vision.Shows(foe) || LastSeen().Count != 0) fails.Add("(C) a hostile in sight has a last-seen mark, or is not shown");
            foe.X = 15; foe.SyncPos(); pal.X = 15; pal.Y = 0; pal.SyncPos();            // both leave; the wall hides tile 8,6
            foe.X = 1; foe.Y = 10; foe.SyncPos(); Vision.Stamp = 3; Look();
            bool At86() { var l = LastSeen(); return l.Count == 1 && l[0] == (8, 6); }
            if (!At86()) fails.Add("(C) no last-seen mark where the hostile was last seen");
            foe.X = 2; foe.SyncPos(); Look(); if (!At86()) fails.Add("(C) the mark followed a hostile nobody can see");
            foe.Alive = false; Look(); if (!At86()) fails.Add("(C) an unseen death took the mark away");
            pal.X = 6; pal.Y = 6; pal.SyncPos(); Look();
            if (LastSeen().Count != 0) fails.Add("(C) the mark outlived a look at its empty tile");

            {   // it steps out of sight from a tile the squad looks at: the mark lies where it went, and does not go on with it
                foe.Alive = true; foe.Alert = AlertLevel.Alert; foe.X = 11; foe.Y = 6; foe.SyncPos(); Vision.Stamp = 4; Look(); bool saw = Vision.Shows(foe);
                foe.X = 12; foe.SyncPos(); Look(); var l = LastSeen();
                if (!saw || Vision.Shows(foe) || Vision.At(11, 6) != Vision.Visible) fails.Add("(C) the step behind the wall is staged wrong");
                if (l.Count != 1 || l[0] != (12, 6)) fails.Add($"(C) a hostile steps out of sight before their eyes and the mark is {(l.Count == 0 ? "gone" : $"at {l[0]}")}");
                foe.X = 13; foe.SyncPos(); Look(); l = LastSeen(); if (l.Count != 1 || l[0] != (12, 6)) fails.Add("(C) the mark went on with a hostile nobody can see");
                pal.X = 13; pal.Y = 5; pal.SyncPos(); foe.X = 1; foe.Y = 10; foe.SyncPos(); Look(); if (Vision.At(12, 6) != Vision.Visible || LastSeen().Count != 0) fails.Add("(C) that mark outlived a look at its empty tile");
                pal.X = 6; pal.Y = 6; pal.SyncPos(); foe.X = 15; foe.Y = 1; foe.SyncPos(); Look();
            }
            foreach (bool hidden in new[] { false, true }) foreach (var m in new[] { Mark.Soldier, Mark.Selected, Mark.Asset })
                if (PlateInk(m, hidden) < PlateInk(Mark.Spent, hidden) + 0.25f) fails.Add($"(A) {m}{(hidden ? " behind a crate" : "")} is as dim as a soldier without actions");

            // (D) where they expect the squad: from what was on screen when the pod was, never from now
            {
                foe.Alive = true; foe.PodId = 77; foe.Alert = AlertLevel.Alert; foe.X = 8; foe.Y = 6; foe.SyncPos(); Vision.Reset(grid); _seen.Clear();
                void See() { Look(); TrackBeliefs(game); }
                game.DebugLearn(77, pal, 6, 6); See();
                pal.X = 15; pal.Y = 0; pal.SyncPos(); foe.X = 1; foe.Y = 10; foe.SyncPos(); See();
                bool Only(int x, int y) { var l = SuspectedTiles(game); return l.Count == 1 && l[0] == (x, y); }
                if (Vision.Shows(foe) || !Only(6, 6)) fails.Add("(D) no mark where a pod that is out of sight last knew a soldier");
                game.DebugLearn(77, pal, 3, 3); See();
                if (!Only(6, 6)) fails.Add("(D) the mark followed what a pod out of sight has learned since");
                Vision.Stamp += BeliefShown + 1; See();
                if (SuspectedTiles(game).Count != 0) fails.Add("(D) the mark never goes stale");
                // in sight: the mark stands until they had a turn for it and nobody came nearer, and is back with the next place they have in mind
                foe.X = 8; foe.Y = 6; foe.Mobility = 4; foe.Routed = 0; foe.SyncPos(); pal.X = 8; pal.Y = 9; pal.SyncPos(); game.DebugLearn(77, pal, 3, 3); See();
                void Turn(int x) { NoteSearch(game); foe.X = x; foe.SyncPos(); See(); CheckSearch(game); See(); }
                if (!Vision.Shows(foe) || game.PodInContact(77) || !Only(3, 3)) fails.Add($"(D) stage: no mark of a pod in sight that looks for somebody: {string.Join(" ", SuspectedTiles(game))}");
                Turn(7); if (!Only(3, 3)) fails.Add("(D) one comes nearer, and the mark is gone");
                Turn(7); if (SuspectedTiles(game).Count != 0) fails.Add("(D) nobody comes, and the mark still says they will");
                game.DebugLearn(77, pal, 4, 8); See(); if (!Only(4, 8)) fails.Add("(D) another place in mind, and no mark");
                NoteSearch(game); Vision.Enabled = true; (foe.X, foe.Y) = (1, 0); foe.SyncPos(); var eye = (pal.X, pal.Y); pal.X = 15; pal.Y = 0; pal.SyncPos(); Look(); bool dark = !Vision.Shows(foe); CheckSearch(game); if (dark && _searchOff.ContainsKey(77)) fails.Add("(D) the mark goes, and tells that one nobody sees stays away"); if (!dark) fails.Add("(D) stage: nobody out of sight");
                (pal.X, pal.Y) = eye; pal.SyncPos(); foe.X = 8; foe.Y = 6; foe.SyncPos(); game.Objective = Objective.Defend; game.HoldZone.Clear(); game.HoldZone.Add((4, 8)); See(); if (game.InHeldGround(4, 8) && SuspectedTiles(game).Count != 0) fails.Add("(D) the ground of a DEFEND is called a place to search");
                game.HoldZone.Clear(); game.Objective = Objective.Eliminate; pal.X = 6; pal.Y = 6; pal.SyncPos();
            }
            detail.Append("hidden hostile 0 px;");

            // (F) of two who stand together neither plate lies on the middle of the other's feet, however the camera is turned
            {
                int pairs = 0, on = 0; string first = null; Vision.Enabled = false; foe.Alive = pal.Alive = true; foe.Alert = AlertLevel.Alert; ResetCamera();
                foreach (float yaw in new[] { DefaultYaw, 0f, 45f, 90f, 200f }) foreach (float zoom in new[] { 1f, 1.6f, 2.4f }) for (int k = 0; k < 9; k++)
                {
                    if (k == 4) continue; (pal.X, pal.Y, foe.X, foe.Y) = (9, 5, 8 + k % 3, 4 + k / 3); pal.SyncPos(); foe.SyncPos(); YawDeg = yaw; Zoom = zoom; Pan = Vector2.Zero; var cam = game.Cam3D;
                    StepAside(grid, AllUnits(game), cam); MarkerBox a = MarkerAt(grid, pal, cam), b = MarkerAt(grid, foe, cam); var d = b.Plate - a.Ground; pairs++;
                    if (Vector2.Distance(a.Plate, b.Ground) >= a.R * 0.8f && MathF.Abs(d.X) + MathF.Abs(d.Y) >= b.R * 0.8f) continue; on++; first ??= $"yaw {yaw:0}, zoom {zoom}, offset {k % 3 - 1},{k / 3 - 1}";
                }
                _aside.Clear(); detail.Append($" {pairs} pairs, {on} with a plate on the other's feet;"); if (on > 0) fails.Add($"(F) in {on} of {pairs} pairs a plate lies on the other's feet, the first {first}");
            }
        }
        finally
        {
            Renderer.TimePin = rt; Hud.TimePin = ht; Hud.MousePin = mp; Vision.Enabled = false; Vision.Stamp = 0; _live = null; ResetCamera();
        }
        // (E) 4 to 7 in random places of 4x4 tiles: whoever stands there can be told from the others, and so can their health bars
        {
            int seen = 0, muddled = 0; Game.Crowds(40, 150, new(), (k, n) => { if (!k.StartsWith("crowd x1 ")) return; if (k.Contains(" 0 moments")) seen += n; if (k.Contains("moments with a muddle")) muddled += n; }, new());
            detail.Append($" {seen} crowds, {muddled} muddled;"); if (seen < 30 || muddled > 0) fails.Add($"(E) in {muddled} of {seen} crowds a marker lies on a third of another's plate or health bar");
        }
        // (G) somebody walks through a crowd and the camera turns and zooms: no plate jumps from one frame to the next
        {
            int hops = 0, frames = 0, plain = 0, words = 0, fro = 0, froOld = 0; bool was = Gliding;
            try { foreach (bool glide in new[] { false, true }) { Gliding = glide; Hops(6, 100, (k, n) => { if (k.EndsWith("plate hops")) { if (glide) hops += n; else plain += n; } if (glide && k.EndsWith("word hops")) words += n; if (glide && k.EndsWith("frames")) frames += n; }); }
                foreach (bool stay in new[] { false, true }) { WordsStay = stay; Hops(8, 200, (k, n) => { if (k.EndsWith("to and fro")) { if (stay) fro += n; else froOld += n; } }, talk: true); } }
            finally { WordsStay = true; Gliding = was; Renderer.TimePin = rt; Hud.TimePin = ht; }
            detail.Append($" {frames} frames in motion, {hops} hops of a plate ({plain} without the glide), {words} of a word, and of 8 crowds more {fro} words that go to and fro ({froOld} where they may);"); if (fro * 5 > froOld || froOld < 40) fails.Add($"(I) in 8 crowds {fro} words go to one side and back within a moment, {froOld} where nothing holds them");
            if (hops > 0 || plain < 10 || frames < 1000) fails.Add($"(G) in {frames} frames in motion a plate jumps {hops} times, {plain} without the glide");
        }
        // (H) one on another floor is an outline, one on this floor a filled plate, told apart without a colour
        {
            int tower0 = Storeys.Tower; bool act0 = Storeys.Act2, curve0 = Game.BoardCurve; int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile;
            try
            {
                Storeys.Act2 = true; Storeys.Tower = 5; Game.BoardCurve = true; Vision.Enabled = false; var g = Game.StageBoard(7, 5, Objective.Eliminate); g.BriefLines = null; g.Phase = Phase.PlayerTurn; g.DebugStage("clean,at2,foe2"); g.HoverValid = false; Vision.Enabled = false; _live = g;
                var e = g.Enemies.First(v => v.Alive && !v.IsBoss && g.Grid.FloorAt(v.X) == 2); foreach (var o in g.Players.Concat(g.Enemies)) if (o != e && o != g.Selected) o.Alive = false; e.Alert = AlertLevel.Alert; ForgetFloors(); CheckFloors(g); ResetCamera();
                float Bright(int f)
                {
                    Floor = f; Zoom = 1.8f; Pan = Vector2.Zero; ClampPan(g.Grid); var cam = g.Cam3D; var b = MarkerAt(g.Grid, e, cam); Raylib.BeginDrawing(); Raylib.ClearBackground(Pal.Bg); DrawMarkers(g.Grid, AllUnits(g), cam); Raylib.EndDrawing(); var im = Raylib.LoadImageFromScreen();
                    int lit = 0, all = 0;
                    for (int y = -20; y <= 20; y++) for (int x = -20; x <= 20; x++) if (MathF.Abs(x) + MathF.Abs(y) < 17) { var c = Raylib.GetImageColor(im, (int)(b.Plate.X + x * b.R * 0.05f), (int)(b.Plate.Y + y * b.R * 0.05f)); all++; if (c.R + c.G + c.B > 300) lit++; } Raylib.UnloadImage(im); if (b.Far != (f != 2)) fails.Add($"(H) floor {f} in view: far is {b.Far}"); return lit * 100f / all;
                }
                var street = (from x in Enumerable.Range(0, g.Grid.W) from y in Enumerable.Range(0, g.Grid.H) where g.Grid.IsFloor(x, y) && g.Grid.Up[x, y] <= 0 select (x, y)).First(); var (ex, ey) = (e.X, e.Y);
                (e.X, e.Y) = street; e.SyncPos(); Floor = 2; if (FloorTag(g.Grid, e) != null) fails.Add("(H) stage: the street is covered"); if (!MarkerAt(g.Grid, e, g.Cam3D).Far || FloorSaid(g.Grid, e) == null) fails.Add("(H) one on the street looks as if they stood on floor 2"); (e.X, e.Y) = (ex, ey); e.SyncPos();
                float here = Bright(2), there = Bright(1); detail.Append($" a plate filled to {here:0}% on this floor, {there:0}% on another;"); if (here < 50f || there > here * 0.65f) fails.Add($"(H) the plate of an alert hostile is as full on another floor ({there:0}%) as on this one ({here:0}%)");
            }
            finally { Storeys.Act2 = act0; Storeys.Tower = tower0; Game.BoardCurve = curve0; Vision.Enabled = false; _live = null; ForgetFloors(); ResetCamera(); Cfg.SetBoard(w0, h0, t0); Util.Reseed(0); }
        }
        return (fails.Count == 0
            ? "MARKERTEST: PASS (state maps to one marker each and team to a shape; a pointer on any part of a marker picks its unit; a hostile out of sight touches neither frame nor picker; a last-seen mark stays put until its tile is looked at; so does the mark where a lost pod expects the squad)"
            : "MARKERTEST: FAIL (" + string.Join(" | ", fails.Distinct()) + ")") + " [" + detail.ToString().TrimEnd() + "]";
    }
}
