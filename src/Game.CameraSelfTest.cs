using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// The auto-cam half of SIGHTLINE_CAMERATEST (`View3D.CameraSelfTest` owns the result line). It runs
/// the method `Update` runs, on a real mission on a 40x24 board, one 1/60 s step at a time.
public partial class Game
{
    /// (M) THE FRAME OF A TOWER. From the street the whole squad is in the clear. With some upstairs and one in the street both are, wherever before the
    /// house that one walks, on every floor the picture can show, and looking at another floor moves nothing. With all of them inside a tile is
    /// 47 pixels or more and no panel lies on the outline of the floor. A picture the player has moved is left alone.
    public static void TowerFrameLeg(List<string> fails, System.Text.StringBuilder detail)
    {
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile, tower0 = Storeys.Tower; bool auto0 = Display.AutoCam, vision0 = Vision.Enabled, pin0 = View3D.CameraPinned, curve0 = BoardCurve; var ns = Hud.Panels.ToList(); int walks = 0; float least = 999f; var switched = new int[2];
        try
        {
            Display.AutoCam = false; View3D.CameraPinned = false; BoardCurve = true;
            foreach (int floors in new[] { 4, 5, 6 })
            {
                Storeys.Tower = floors; Vision.Enabled = false; Util.Reseed(12); var g = new Game { NoPersist = true, ForcedObjective = Objective.Hack }; g.StartMission(5); g.BriefLines = null; g.Phase = Phase.PlayerTurn; string at = $"(M) {floors} floors";
                if (g.MainSite is not { Tower: true } house) { fails.Add($"{at}: stage, no tower"); continue; }
                foreach (var e in g.Enemies) e.Alive = false; var gr = g.Grid; var squad = g.Players.Where(p => !p.IsVip).ToList(); var last = squad[^1];
                void Put(Unit u, (int x, int y) t) { (u.X, u.Y) = t; u.SyncPos(); }
                void Run(int n) { for (int i = 0; i < n; i++) { Inp.Feed = new() { Mouse = new(-4000, -4000), Dt = 1f / 60f }; try { View3D.CheckFloors(g); g.UpdateAutoCam(1f / 60f); } finally { Inp.Feed = null; } } }
                g.Selected = squad[0]; View3D.ForgetClear(); View3D.CheckFloors(g); View3D.FrameOnSquad(gr, g.Players);
                Hud.Panels.Clear(); for (int i = 0; i < 4; i++) Hud.Panels.Add(new Rectangle(8, 70 + i * 64, 132, 58)); Hud.Panels.Add(new Rectangle(8, 326, 132, 30)); Hud.Panels.Add(new Rectangle(20, 695, 250, 92)); Hud.Panels.Add(new Rectangle(292, 684, 670, 82)); Hud.Panels.Add(View3D.FloorChip);
                Run(5); foreach (var u in squad) if (!View3D.InTheClear(gr, u)) fails.Add($"{at}: {u.Name} is under a panel as the mission opens");
                float street = View3D.PixelsPerUnit(g.Cam3D);
                foreach (int up in new[] { 1, 2 })
                {
                    var s = house.Floors.ElementAt(up); var spots = s.Tiles.OrderBy(t => t.x + t.y).ToList(); for (int i = 0; i < squad.Count - 1; i++) Put(squad[i], spots[i * 9 + 4]);
                    for (int x = 5; x < 24; x += 3) for (int y = Mission.TowerY + Mission.TowerD + 1; y < 19; y += 2)
                    {
                        if (gr.Up[x, y] > 0) continue; Put(last, (x, y)); g.Selected = squad[0]; Run(200); walks++;
                        if (!View3D.InTheClear(gr, last)) fails.Add($"{at}: some on floor {up}, and the one in the street at {x},{y} is under a panel");
                        if (!View3D.InTheClear(gr, squad[0])) fails.Add($"{at}: one in the street at {x},{y}, and the one in hand on floor {up} is under a panel");
                    }
                    var rest = (View3D.Zoom, View3D.Pan); for (int f = 0; f <= View3D.TopFloor; f++) { View3D.LookAt(f); Run(120); if ((View3D.Zoom, View3D.Pan) != rest) { fails.Add($"{at}: looking at floor {f} moves the picture"); break; } }
                }
                Put(last, house.Floors.ElementAt(1).Tiles.ElementAt(20)); Run(300); float px = View3D.PixelsPerUnit(g.Cam3D); least = MathF.Min(least, px); if (px < 47f || px < street) fails.Add($"{at}: all inside, and a tile is {px:0.0} pixels, {street:0.0} from the street");
                for (int f = 1; f <= View3D.TopFloor; f++)
                {
                    View3D.LookAt(f); Run(120); var u = squad[0]; int bad = 0; foreach (var t in house.Floors.ElementAt(f).Tiles) { Put(u, t); if (!View3D.InTheClear(gr, u)) bad++; }
                    if (bad > 0) fails.Add($"{at}: on floor {f} a panel lies over {bad} of its places");
                }
                // the floor chosen by the switch: the soldier in hand stays clear of the panels, and the picture goes back where it was
                {
                    for (int i = 0; i < squad.Count; i++) Put(squad[i], (2 + i * 2, 17)); var hid = new int[2];
                    for (int off = 0; off < 2; off++)
                    {
                        View3D.StepsClear = off == 0; View3D.ForgetClear(); View3D.ForgetFloors(); g.SelectUnit(squad.MaxBy(u => u.Y * 100 - u.X)); View3D.CheckFloors(g); View3D.FrameOnSquad(gr, g.Players); Run(200); var rest = View3D.Pan;
                        for (int f = 1; f <= View3D.TopFloor; f++) { g.ChangeFloor(1); Run(200); if (View3D.Floor != f) fails.Add($"{at}: stage, the switch is on {View3D.Floor}, not {f}"); if (!View3D.InTheClear(gr, g.Selected)) hid[off]++; }
                        g.ChangeFloor(-View3D.TopFloor); Run(200); if (Vector2.Distance(View3D.Pan, rest) > 0.05f) fails.Add($"{at}: back on the ground the picture lies {Vector2.Distance(View3D.Pan, rest):0.00} tiles off");
                    }
                    View3D.StepsClear = true; switched[0] += hid[0]; switched[1] += hid[1]; if (hid[0] > 0) fails.Add($"{at}: on {hid[0]} floors chosen by the switch the soldier in hand is under a panel");
                }
                Put(squad[0], house.Floors.ElementAt(1).Tiles.ElementAt(4)); Put(last, house.Floors.ElementAt(1).Tiles.ElementAt(20)); Run(200); View3D.FrameOnSquad(gr, g.Players); View3D.Zoom += 0.3f; Run(5); var hand = (View3D.Zoom, View3D.Pan); Put(last, (12, 17)); Run(200); Put(last, house.Floors.ElementAt(1).Tiles.ElementAt(20)); Run(200); if (View3D.Zoom != hand.Zoom) fails.Add($"{at}: the zoom was taken from the player");
                // auto-cam has nothing to do where the whole floor is on the picture, and whoever stopped a march has the picture, and its floor, for a moment only
                g._autoCamManual = false; int slid = 0, places = 0;
                foreach (int home in new[] { 0, 1 })
                {
                    var spots = house.Floors.ElementAt(home).Tiles.OrderBy(t => t.x + t.y).ToList(); for (int i = 0; i < squad.Count - 1; i++) Put(squad[i], spots[i * 9 + 4]);
                    for (int x = 1; x < Mission.TowerBoardW; x += 3) for (int y = 1; y < Mission.TowerBoardH; y += 3)
                    {
                        if (gr.Up[x, y] > 0) continue; Put(last, (x, y)); var by = new (float, Vector2)[2]; places++;
                        for (int i = 0; i < 2; i++) { Display.AutoCam = i == 1; View3D.ForgetClear(); View3D.FrameOnSquad(gr, g.Players); g.SelectUnit(squad[0]); Run(100); g.SelectUnit(last); Run(150); by[i] = (View3D.Zoom, View3D.Pan); }
                        if (by[0] != by[1]) slid++;
                    }
                }
                if (slid > 0 || places < 20) fails.Add($"{at}: with one of them in hand auto-cam drags the whole floor off, {slid} of {places} places");
                Put(squad[0], house.Floors.ElementAt(1).Tiles.ElementAt(4)); Put(last, house.Floors.ElementAt(1).Tiles.ElementAt(20)); View3D.FrameOnSquad(gr, g.Players);
                Display.AutoCam = true; g.SelectUnit(squad[0]);
                var foe = g.Enemies[0]; (foe.Alive, foe.Hp) = (true, foe.MaxHp); Put(foe, house.Floors.ElementAt(2).Tiles.ElementAt(20)); g.BannerTimer = 0f; g._orders.Clear(); g.Note("NEW CONTACT", true); (g._noteFoe, g._noteBy) = (foe, g.Selected); Run(30);
                if (g.MarchFoe != foe) fails.Add($"{at}: stage, no contact"); if (View3D.Floor != 2) fails.Add($"{at}: the march stopped for one on floor 2, and the picture is on {View3D.Floor}"); Run(200); if (View3D.Floor != 1 || g.MarchFoe != foe) fails.Add($"{at}: the picture stays on floor {View3D.Floor} with the contact, the soldier in hand is on 1");
                foe.Alive = false; Display.AutoCam = false;
            }
            if (switched[1] == 0) fails.Add("(M) vacuous: no soldier under a panel without the mend"); detail.Append($"{switched[1]} floors chosen by the switch put the soldier in hand under a panel, {switched[0]} with the mend; ");
            detail.Append($"a tower's frame: {walks} places in the street, a tile {least:0.0} px inside; "); if (walks < 30) fails.Add($"(M) vacuous: {walks} places");
        }
        finally
        {
            View3D.StepsClear = true; Hud.Panels.Clear(); Hud.Panels.AddRange(ns); View3D.ForgetFloors(); View3D.ForgetClear(); Display.AutoCam = auto0; Vision.Enabled = vision0; View3D.CameraPinned = pin0; BoardCurve = curve0; Storeys.Tower = tower0; Cfg.SetBoard(w0, h0, t0);
        }
    }

    public static void AutoCamLegs(List<string> fails, System.Text.StringBuilder detail)
    {
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile;
        bool auto0 = Display.AutoCam, vision0 = Vision.Enabled, pin0 = View3D.CameraPinned;
        try
        {
            Cfg.SetBoard(40, 24);
            Vision.Enabled = false; View3D.CameraPinned = false; Display.AutoCam = true;
            var g = new Game { NoPersist = true };
            g.StartMission(1);
            g.Phase = Phase.PlayerTurn;
            var who = g.Selected ?? g.Players[0];
            g.Selected = who;
            var grid = g.Grid;
            for (int x = 0; x < grid.W; x++) for (int y = 0; y < grid.H; y++) grid.Height[x, y] = 0;

            void Put(Unit u, int x, int y) { u.X = x; u.Y = y; u.SyncPos(); }
            Vector2 At(Unit u) => View3D.ChipScreen(grid, u, g.Cam3D);
            bool Comfy(Vector2 p) => Raylib.CheckCollisionPointRec(p, View3D.ComfortRect);
            void Run(int frames) { for (int i = 0; i < frames; i++) g.UpdateAutoCam(1f / 60f); }

            // ── (B) A COMFORTABLE FOCUS MOVES NOTHING; an uncomfortable one is brought back, in a
            // glide and not a cut, and the camera then rests through a further step. Every corner and
            // edge, several angles and zooms. Where the pan clamp stops it short, the focus must still
            // be clear of the HUD's two plates.
            int cells = 0, clamped = 0;
            foreach (var (pitch, yaw, zoom) in new[] { (40f, 30f, 2f), (40f, 30f, 3.2f), (52f, 0f, 2f), (30f, 135f, 2.4f), (70f, 270f, 2f) })
                foreach (var (tx, ty) in new[] { (0, 0), (39, 0), (0, 23), (39, 23), (20, 0), (20, 23), (0, 12), (39, 12),
                                                 (30, 17), (9, 6), (31, 12), (10, 17), (20, 5) })
                {
                    string tag = $"p{pitch}/y{yaw}/z{zoom} tile {tx},{ty}";
                    View3D.ResetCamera();
                    View3D.PitchDeg = pitch; View3D.YawDeg = yaw; View3D.Zoom = zoom;
                    Put(who, 20, 12);
                    var before = View3D.Pan;
                    if (!Comfy(At(who))) fails.Add($"(B) {tag}: the board's centre is not comfortable — the leg cannot start");
                    Run(120);
                    if (View3D.Pan != before) fails.Add($"(B) {tag}: the camera moved with its focus comfortable");

                    Put(who, tx, ty);
                    if (Comfy(At(who))) continue;
                    cells++;
                    Run(1);
                    float first = Vector2.Distance(View3D.Pan, before);
                    Run(300);
                    float whole = Vector2.Distance(View3D.Pan, before);
                    if (first <= 0f || first > whole * 0.25f) fails.Add($"(B) {tag}: the first frame covered {first:0.00} of {whole:0.00} tiles");
                    var p = At(who);
                    var pan = View3D.Pan; View3D.ClampPan(grid);
                    if (View3D.Pan != pan) fails.Add($"(B) {tag}: auto-cam left the pan outside the clamp");
                    float lx = grid.W * 0.5f * View3D.PanReach, ly = grid.H * 0.5f * View3D.PanReach;
                    bool atClamp = MathF.Abs(MathF.Abs(pan.X) - lx) < 0.06f || MathF.Abs(MathF.Abs(pan.Y) - ly) < 0.06f;
                    if (atClamp) clamped++;
                    if (!Comfy(p) && !atClamp) fails.Add($"(B) {tag}: settled with the focus at {p.X:0},{p.Y:0}, outside the comfortable area");
                    if (p.Y < Cfg.HudTopInset || p.Y > Cfg.ScreenH - Cfg.HudBotInset || p.X < 0 || p.X > Cfg.ScreenW)
                        fails.Add($"(B) {tag}: settled with the focus at {p.X:0},{p.Y:0}, under the HUD");
                    if (!atClamp)
                    {
                        Put(who, tx + (tx < 20 ? 1 : -1), ty);
                        Run(60);
                        if (View3D.Pan != pan) fails.Add($"(B) {tag}: a one-tile step after settling moved the camera again");
                    }
                }
            detail.Append($"auto-cam {cells} off-screen cells, {clamped} at the clamp; ");
            if (cells < 40 || cells - clamped < 10) fails.Add($"(B) only {cells} cells left the comfortable area ({clamped} at the clamp) — the leg tests too little");

            // ── (C) WHO HAS THE CAMERA. Off, taken by the player, or the autopilot: it stays put.
            void Away() { View3D.ResetCamera(); View3D.Zoom = 2.4f; Put(who, 39, 23); }
            bool Moves() { Away(); var a = View3D.Pan; Run(30); return View3D.Pan != a; }
            if (!Moves()) fails.Add("(C) the control does not move the camera — the leg cannot tell");
            Display.AutoCam = false; if (Moves()) fails.Add("(C) it follows with the setting off"); Display.AutoCam = true;
            g._autoCamManual = true; if (Moves()) fails.Add("(C) it follows after the player took the camera");
            g.ReframeCamera(); if (!Moves()) fails.Add("(C) C did not hand the camera back");
            g.AutoPlay = true; if (Moves()) fails.Add("(C) it follows under the autopilot"); g.AutoPlay = false;

            // ── (D) C reframes: the whole board normally, the squad when auto-cam owns the camera.
            Display.AutoCam = false; Away(); g.ReframeCamera();
            if (View3D.Zoom != 1f || View3D.Pan != Vector2.Zero) fails.Add("(D) C did not show the whole board");
            Display.AutoCam = true; Away(); g.ReframeCamera();
            if (View3D.Zoom <= 1.01f) fails.Add("(D) with auto-cam on, C left it at a zoom where it cannot pan");

            // ── (G) CLEAR OF THE PANELS. A soldier who is picked behind one comes out from under it, once and in a glide; so
            // does a hostile that is aimed at from the keys. Nothing moves for somebody in plain view, for a target under the
            // pointer, after the player has moved the picture, or at a zoom where the whole board shows.
            {
                var mark = g.Enemies[0]; var ns = Hud.Panels.ToList(); g.AutoPlay = false; Display.AutoCam = false;
                foreach (var o in g.Players) if (o != who) o.Alive = false;
                foreach (var o in g.Enemies) if (o != mark) o.Alive = false;
                Hud.Panels.Clear();
                for (int i = 0; i < 4; i++) Hud.Panels.Add(new Rectangle(8, 70 + i * 64, 132, 58));
                Hud.Panels.Add(new Rectangle(20, 695, 250, 92)); Hud.Panels.Add(new Rectangle(292, 684, 670, 82)); Hud.Panels.Add(new Rectangle(970, 520, 296, 150));
                // the picture slid so that this unit lies there
                void Under(Unit u, Vector2 at)
                { for (int i = 0; i < 3; i++) View3D.DragPan(grid, at - View3D.MarkerAt(grid, u, g.Cam3D).Plate, View3D.PixelsPerUnit(g.Cam3D)); }
                int tried = 0;
                try
                {
                    foreach (var spot in new Vector2[] { new(70, 100), new(130, 220), new(70, 320), new(150, 715), new(600, 676), new(1100, 600), new(1000, 540) }) foreach (float zoom in new[] { 1.8f, 2.6f })
                    {
                        string tag = $"{spot.X:0},{spot.Y:0} z{zoom}";
                        View3D.ResetCamera(); View3D.Zoom = zoom; Put(who, 20, 12); Put(mark, 24, 10); g.Selected = null; g.HoverValid = false; Run(2);
                        Under(who, spot); if (View3D.InTheClear(grid, who)) continue;       // the board ends before that
                        tried++; var was = View3D.Pan; g.Selected = who; Run(1);
                        float first = Vector2.Distance(was, View3D.Pan); Run(200); float whole = Vector2.Distance(was, View3D.Pan);
                        if (!View3D.InTheClear(grid, who)) fails.Add($"(G) {tag}: the soldier in hand is still behind a panel");
                        if (first <= 0f || first > whole * 0.25f) fails.Add($"(G) {tag}: the first frame covered {first:0.00} of {whole:0.00} tiles");
                        var rest = View3D.Pan; Run(60); if (View3D.Pan != rest) fails.Add($"(G) {tag}: it does not come to rest");
                        Under(who, spot); rest = View3D.Pan; Run(60); if (View3D.Pan != rest) fails.Add($"(G) {tag}: it took the picture back from the player");
                        // the target
                        Under(mark, spot); rest = View3D.Pan; g.AimMode = true; g.AimTarget = mark; (g.HoverX, g.HoverY, g.HoverValid) = (mark.X, mark.Y, true); Run(30);
                        if (View3D.Pan != rest && View3D.InTheClear(grid, who)) fails.Add($"(G) {tag}: the board moved under a pointer that is on the target");
                        Under(mark, spot); g.HoverValid = false; Run(200);
                        if (!View3D.InTheClear(grid, mark) || !View3D.InTheClear(grid, who)) fails.Add($"(G) {tag}: aimed at, and {(View3D.InTheClear(grid, mark) ? "the soldier" : "the target")} is behind a panel");
                        g.AimMode = false; g.AimTarget = null;
                    }
                    if (tried < 12) fails.Add($"(G) stage: only {tried} of 14 lay behind a panel");
                    View3D.ResetCamera(); g.Selected = null; Run(2); View3D.ResetCamera(); Put(who, 0, 0); g.Selected = who; Run(30);
                    if (View3D.Pan != Vector2.Zero) fails.Add("(G) the whole board is on the picture and it slid");
                    View3D.Zoom = 2.6f; Put(who, 20, 12); g.Selected = null; Run(2); Under(who, new(-300, 400)); g.Selected = who; Run(200);
                    if (!View3D.InTheClear(grid, who)) fails.Add("(G) a soldier who is picked off the picture is not fetched");
                    var off = View3D.Pan; Put(who, 39, 23); if (View3D.InTheClear(grid, who)) fails.Add("(G) stage: the walk does not leave the picture");
                    Run(60); if (View3D.Pan != off) fails.Add("(G) it follows a soldier who walks off the picture with auto-cam off");
                    g.SelectUnit(who); Run(200); if (!View3D.InTheClear(grid, who)) fails.Add("(G) the soldier in hand is asked for again and not fetched");
                    Put(who, 20, 12); Run(2); Under(who, new(1600, 400)); g._turnCount++; Run(200); if (!View3D.InTheClear(grid, who)) fails.Add("(G) a turn begins with the soldier off the picture");
                    Put(mark, 24, 10); g.AimMode = true; g.AimTarget = mark; Run(200); if (!View3D.InTheClear(grid, mark)) fails.Add("(G) a target off the picture is aimed at blind");
                    g.AimMode = false; g.AimTarget = null;
                    // (M) A MISSION BEGINS before its panels are drawn: once they are there, the soldier in hand comes out from behind them.
                    foreach (var spot in new Vector2[] { new(70, 220), new(130, 100), new(150, 720) })
                    {
                        var there = Hud.Panels.ToList(); View3D.ResetCamera(); View3D.Zoom = 2.2f; Put(who, 20, 12); g.Selected = who; Under(who, spot); View3D.ForgetClear(); Hud.Panels.Clear();
                        Run(5); Hud.Panels.AddRange(there); if (View3D.InTheClear(grid, who)) fails.Add($"(M) {spot}: stage"); Run(200); if (!View3D.InTheClear(grid, who)) fails.Add($"(M) {spot}: arrived, and the soldier in hand stands behind a panel");
                    }
                    // (H) THE OTHERS. An awake hostile behind a panel comes out as well when somebody is picked by card or a turn begins, and nobody
                    // is lost by it; not under the hand that picked on the board, and never for one the squad does not see.
                    foreach (var spot in new Vector2[] { new(600, 700), new(140, 720), new(80, 200), new(700, 745) }) foreach (int dx in new[] { -5, 5 })
                    {
                        string tag = $"{spot.X:0},{spot.Y:0} dx {dx}"; mark.Alert = AlertLevel.Alert; Vision.Enabled = false;
                        void Set() { View3D.ResetCamera(); View3D.Zoom = 2.2f; Put(who, 20, 12); Put(mark, 20 + dx, 12); g.Selected = null; g.HoverValid = false; Run(2); Under(mark, spot); }
                        Set(); bool free = View3D.InTheClear(grid, who); if (View3D.InTheClear(grid, mark)) { fails.Add($"(H) {tag}: stage"); continue; }
                        g.Selected = who; Run(200); if (!View3D.InTheClear(grid, mark) || !View3D.InTheClear(grid, who)) fails.Add($"(H) {tag}: picked, and the {(View3D.InTheClear(grid, who) ? "hostile" : "soldier")} is behind a panel");
                        var rest = View3D.Pan; Run(60); if (View3D.Pan != rest) fails.Add($"(H) {tag}: it does not rest");
                        g._turnCount++; Run(60); if (View3D.Pan != rest) fails.Add($"(H) {tag}: all in the clear, and a new turn moves the picture");
                        if (free)
                        {
                            Set(); rest = View3D.Pan; g.Selected = who; (g.HoverX, g.HoverY, g.HoverValid) = (who.X, who.Y, true); Run(60); if (View3D.Pan != rest) fails.Add($"(H) {tag}: the board moved under the hand that picked");
                            Set(); Vision.Enabled = true; Vision.Reset(grid); Vision.Contacts.Clear(); rest = View3D.Pan; g.Selected = who; Run(60);
                            if (Vision.Shows(mark)) fails.Add($"(H) {tag}: stage, the hostile is seen"); if (View3D.Pan != rest) fails.Add($"(H) {tag}: the picture moved for a hostile nobody sees");
                            Vision.Enabled = false;
                        }
                    }
                    // (K) THE PLAYER LETS GO with the soldier in hand half behind the bar: the picture goes on by a few pixels. Not while the hand is on it, not further out, not for one in the clear.
                    foreach (var spot in new Vector2[] { new(600, 672), new(500, 690), new(1500, 400), new(600, 1100), new(600, 400) })
                    {
                        g.Phase = Phase.PlayerTurn; mark.Alive = false; View3D.ResetCamera(); View3D.Zoom = 2.2f; Put(who, 20, 12); g.Selected = who; Run(200); Under(who, spot); var left = View3D.Pan; bool half = spot.Y is > 600 and < 800; g._slid = false;
                        void Hand(bool down) { Inp.Feed = new() { Mouse = new(600, 400), Dt = 1f / 60f }; if (down) Inp.Feed.Held.Add(MouseButton.Middle); g.HandleCamera(); g.UpdateAutoCam(1f / 60f); }
                        try { for (int i = 0; i < 20; i++) Hand(true); if (View3D.Pan != left) fails.Add($"(K) {spot}: it moves under the hand"); for (int i = 0; i < 200; i++) Hand(false); } finally { Inp.Feed = null; }
                        if (half && !View3D.InTheClear(grid, who)) fails.Add($"(K) {spot}: let go, and the soldier in hand is still half behind the bar"); if (!half && View3D.Pan != left) fails.Add($"(K) {spot}: let go, and it moved");
                    }
                    // one who lies there bleeding is worth as much as an awake hostile
                    foreach (var spot in new Vector2[] { new(600, 720), new(140, 720) })
                    {
                        var down = g.Players.First(p => p != who); (down.Alive, down.Downed) = (true, true); View3D.ResetCamera(); View3D.Zoom = 2.2f; Put(who, 20, 12); Put(down, 22, 13); g.Selected = null; g.HoverValid = false; Run(2); Under(down, spot);
                        bool Free() { var c = View3D.MarkerAt(grid, down, g.Cam3D).Ground; return !Hud.Panels.Exists(p => Raylib.CheckCollisionPointRec(c, p)); }
                        if (Free()) fails.Add($"(K) {spot}: stage, the one who is down is not covered"); g.Selected = who; Run(200); if (!Free()) fails.Add($"(K) {spot}: a panel lies on one who is down"); down.Alive = false;
                    }
                    // (N) what the mission wants, near enough to go to now, lies under the bar: it comes out when somebody is picked by card. Far off it moves nothing.
                    foreach (var spot in new Vector2[] { new(600, 712), new(800, 730) }) foreach (bool near in new[] { true, false }) foreach (bool on in new[] { true, false })
                    {
                        if (!near && !on) continue; (g.CachePresent, g.CacheTurnsLeft) = (true, 9); (g.CacheX, g.CacheY) = (20, 17); View3D.PlacesClear = on; View3D.ResetCamera(); View3D.Zoom = 2.2f; Put(who, near ? 20 : 4, near ? 12 : 17); g.Selected = null; g.HoverValid = false; Run(2);
                        for (int i = 0; i < 3; i++) { var b = View3D.PlaceBox(g, 20, 17); View3D.DragPan(grid, spot - new Vector2(b.X + b.Width / 2, b.Y + b.Height / 2), View3D.PixelsPerUnit(g.Cam3D)); }
                        bool Free() => !Hud.Panels.Exists(p => Raylib.CheckCollisionRecs(View3D.PlaceBox(g, 20, 17), p)); if (Free() || near && !View3D.InTheClear(grid, who)) { fails.Add($"(N) {spot} near {near}: stage"); continue; }
                        if (!near && !View3D.InTheClear(grid, who)) continue; g.Selected = who; Run(200); if (near && Free() != on) fails.Add($"(N) {spot}: the INTEL in reach, {(on ? "still under the bar" : "clear with the rule off")}"); if (!near && Free()) fails.Add($"(N) {spot}: it goes after INTEL far off");
                    }
                    View3D.PlacesClear = true; g.CachePresent = false;
                    mark.Alive = true;
                    // (L) a mate, and a hostile that sleeps, are brought out as well when somebody is picked by card or key. Not while the soldier in hand aims.
                    foreach (bool mate in new[] { true, false }) foreach (var spot in new Vector2[] { new(600, 720), new(70, 220) }) foreach (bool aims in new[] { false, true })
                    {
                        var hid = mate ? g.Players.First(p => p != who) : g.Enemies.First(e => e != mark); (hid.Alive, hid.Downed) = (true, false); hid.Alert = AlertLevel.Unaware; Vision.Enabled = false; g.Phase = Phase.PlayerTurn; string tag = $"{(mate ? "a mate" : "a sleeper")} at {spot.X:0},{spot.Y:0}";
                        View3D.ResetCamera(); View3D.Zoom = 2.2f; Put(who, 20, 12); Put(mark, 22, 9); Put(hid, spot.X < 100 ? 14 : 20, spot.X < 100 ? 12 : 17); g.HoverValid = false; g.Selected = aims ? who : null; Run(200); Under(hid, spot); var rest = View3D.Pan;
                        if (View3D.InTheClear(grid, hid) || !View3D.InTheClear(grid, who) || !View3D.InTheClear(grid, mark)) fails.Add($"(L) {tag}: stage");
                        if (aims) { g.AimMode = true; g.AimTarget = mark; Run(60); if (View3D.Pan != rest) fails.Add($"(L) {tag}: the picture moves for them while somebody aims"); g.AimMode = false; g.AimTarget = null; }
                        else { g.Selected = who; Run(200); if (!View3D.InTheClear(grid, hid) || !View3D.InTheClear(grid, who)) fails.Add($"(L) {tag}: still behind a panel"); }
                        hid.Alive = false;
                    }
                    // (I) A SHOT AT THE SQUAD in their turn: both ends on the picture. If nobody sees who fires, only the one who is shot at, and the picture does not tell where from.
                    foreach (var spot in new Vector2[] { new(1500, 500), new(-200, 300), new(600, 1000), new(600, 720) })
                    {
                        g.Phase = Phase.EnemyTurn; mark.Alert = AlertLevel.Alert;
                        Vector2 Shot(bool seen, int fx, int fy)
                        {
                            Vision.Enabled = true; Vision.Reset(grid); Vision.Contacts.Clear(); if (seen) Vision.Contacts.Add(mark);
                            View3D.ResetCamera(); View3D.Zoom = 2.2f; g._anims.Clear(); Put(who, 20, 12); Put(mark, 13, 12); Run(1); Under(seen ? mark : who, spot); Put(mark, seen ? 13 : fx, fy);
                            g._anims.Add(new ShotAnim(mark, who, default)); Run(90); return View3D.Pan;
                        }
                        Shot(true, 0, 12); if (!View3D.InTheClear(grid, mark) || !View3D.InTheClear(grid, who)) fails.Add($"(I) {spot}: a shot, and the {(View3D.InTheClear(grid, who) ? "shooter" : "one who is shot at")} is out of view");
                        var a = Shot(false, 5, 3); if (!View3D.InTheClear(grid, who)) fails.Add($"(I) {spot}: somebody is shot at out of view"); if (Shot(false, 34, 20) != a) fails.Add($"(I) {spot}: the picture tells where an unseen shooter stands");
                    }
                    // (J) whom the march stopped for
                    g.Phase = Phase.PlayerTurn; g._anims.Clear(); Vision.Enabled = false; View3D.ResetCamera(); View3D.Zoom = 2.2f; Put(who, 20, 12); Put(mark, 28, 12); g.Selected = who; Run(200); Under(mark, new(1500, 300));
                    View3D.KeepClear(g, new(who, null, null, g._turnCount, g._picks, false), false, 0f);
                    for (int i = 0; i < 200; i++) View3D.KeepClear(g, new(who, null, mark, g._turnCount, g._picks, false), false, 1f / 60f);
                    if (!View3D.InTheClear(grid, mark) || !View3D.InTheClear(grid, who)) fails.Add("(J) the march stopped for a hostile who is out of view");
                    // with auto-cam on, the soldier stays where auto-cam wants them
                    Display.AutoCam = true; g._autoCamManual = false; View3D.ResetCamera(); View3D.Zoom = 2f; Put(who, 20, 12); Put(mark, 13, 12); g.Selected = who; Run(200);
                    g.AimMode = true; g.AimTarget = mark; Run(300); var still = View3D.Pan; Run(120);
                    if (View3D.Pan != still) fails.Add("(G) auto-cam and the target pull the picture to and fro");
                    if (!Comfy(At(who))) fails.Add("(G) for the target's sake the soldier left the place auto-cam keeps them in");
                    g.AimMode = false; g.AimTarget = null;
                }
                finally { Hud.Panels.Clear(); Hud.Panels.AddRange(ns); View3D.ForgetClear(); g.Selected = who; }
                detail.Append($"{tried} soldiers behind a panel; ");
            }

            // ── (E) THE ENEMY TURN. A hostile nobody has scanned is never followed; the same hostile
            // on the picture is.
            var foe = g.Enemies[0];
            g._aiUnits.Clear(); g._aiUnits.Add(foe); g._aiIdx = 0;
            g.Phase = Phase.EnemyTurn;
            bool FoeMoves() { View3D.ResetCamera(); View3D.Zoom = 2.4f; var a = View3D.Pan; Run(30); return View3D.Pan != a; }
            Put(foe, 39, 0); Put(who, 0, 23);
            Vision.Enabled = true; Vision.Reset(grid); Vision.Contacts.Clear();
            if (Vision.Shows(foe)) fails.Add("(E) the probe hostile is on the picture — the leg tests nothing");
            if (FoeMoves()) fails.Add("(E) the camera followed a hostile nobody has scanned");
            Vision.Contacts.Add(foe);
            if (!FoeMoves()) fails.Add("(E) the camera did not follow a hostile on the picture");
        }
        finally
        {
            Vision.Contacts.Clear();
            Display.AutoCam = auto0; Vision.Enabled = vision0; View3D.CameraPinned = pin0;
            Cfg.SetBoard(w0, h0, t0);
        }
    }
}
