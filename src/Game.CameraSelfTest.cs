using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// The auto-cam half of SIGHTLINE_CAMERATEST (`View3D.CameraSelfTest` owns the result line). It runs
/// the method `Update` runs, on a real mission on a 40x24 board, one 1/60 s step at a time.
public partial class Game
{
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
                    float lx = grid.W * 0.5f * (1f - 1f / zoom), ly = grid.H * 0.5f * (1f - 1f / zoom);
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
