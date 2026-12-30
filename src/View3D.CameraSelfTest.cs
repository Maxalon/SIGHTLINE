using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// SIGHTLINE_CAMERATEST — the board camera: what it frames, and who it follows.
///
/// (A) THE OPENING FRAMING. At Zoom 1, on 18x11, 36x22 and 48x30, at four yaws and three pitches,
///     every corner of the board, at the floor AND at the tallest geometry's height, projects inside
///     the band between the top bar and the action bar. `FitHudBand = false` is the control, and it
///     must FAIL that on at least one board, or the leg cannot tell the fix from the defect.
/// (B)-(E) AUTO-CAM, driven through the real `Game.UpdateAutoCam` — see `Game.AutoCamLegs`.
/// (G)-(J) CLEAR OF THE PANELS (`View3D.KeepClear`, `KeepShot`), in the same place.
/// (M) THE FRAME OF A TOWER, there too.
/// (F) A display.json that still carries a retired key loads, and keeps its other settings.
public static partial class View3D
{
    public static string CameraSelfTest()
    {
        var fails = new List<string>();
        var detail = new System.Text.StringBuilder();
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile;
        float p0 = PitchDeg, y0 = YawDeg, z0 = Zoom; var pan0 = Pan; bool fit0 = FitHudBand;
        float aspect = (float)Cfg.ScreenW / Cfg.ScreenH;
        float top = Cfg.HudTopInset, bot = Cfg.ScreenH - Cfg.HudBotInset;
        try
        {
            // returns the worst overshoot (px) of any corner past the band, 0 if all inside
            float Worst(int w, int h)
            {
                Cfg.SetBoard(w, h);
                var g = new Grid();
                var cam = MakeCamera(g, aspect);
                float worst = 0f;
                foreach (float hy in new[] { 0f, HighH + TierH * 2f })
                    foreach (var (cx, cz) in new[] { (0f, 0f), (w, 0f), (0f, h), ((float)w, (float)h) })
                    {
                        var sp = Raylib.GetWorldToScreenEx(new Vector3(cx, hy, cz), cam, Cfg.ScreenW, Cfg.ScreenH);
                        worst = MathF.Max(worst, MathF.Max(top - sp.Y, sp.Y - bot));
                        worst = MathF.Max(worst, MathF.Max(-sp.X, sp.X - Cfg.ScreenW));
                    }
                return worst;
            }

            // ── (A) the board fits the band; the control does not ──────────────────────────────
            int cells = 0; float controlWorst = 0f;
            foreach (var (w, h) in new[] { (18, 11), (36, 22), (48, 30) })
            {
                float boardWorst = 0f;
                foreach (float pitch in new[] { 52f, PitchMin, PitchMax })
                    foreach (float yaw in new[] { 0f, 45f, 90f, 180f })
                    {
                        PitchDeg = pitch; YawDeg = yaw; Zoom = 1f; Pan = Vector2.Zero;
                        FitHudBand = true;  float on = Worst(w, h);
                        FitHudBand = false; float off = Worst(w, h);
                        FitHudBand = true;
                        cells++;
                        boardWorst = MathF.Max(boardWorst, on);
                        controlWorst = MathF.Max(controlWorst, off);
                        if (on > 1f)
                            fails.Add($"(A) {w}x{h} pitch {pitch} yaw {yaw}: a board corner lands {on:F0}px outside the band between the bars");
                    }
                detail.Append($"{w}x{h} worst {boardWorst:F1}px; ");
            }
            detail.Append($"control (whole-screen framing) worst {controlWorst:F0}px over {cells} cells; ");
            if (controlWorst <= 1f)
                fails.Add("(A) the whole-screen control never put a corner under the bars — the leg cannot tell the fix from the defect");

            // ── (B)-(E) auto-cam ─────────────────────────────────────────────────────────────────
            Game.AutoCamLegs(fails, detail);
            Game.TowerFrameLeg(fails, detail);

            // ── (F) an old settings file ─────────────────────────────────────────────────────────
            var old = System.Text.Json.JsonSerializer.Deserialize(
                "{\"FlatView\":true,\"AutoCam\":true,\"UiScaleIdx\":3}", Display.DisplayJson.Default.Dto);
            if (old == null || !old.AutoCam || old.UiScaleIdx != 3)
                fails.Add("(F) a display.json carrying the retired FlatView key lost the settings beside it");
        }
        catch (Exception e) { fails.Add($"threw: {e.Message}"); }
        finally
        {
            ResetCamera(); PitchDeg = p0; YawDeg = y0; Zoom = z0; Pan = pan0; FitHudBand = fit0;
            Cfg.SetBoard(w0, h0, t0);
        }
        return fails.Count == 0
            ? "CAMERATEST: PASS (the opening framing puts every board corner, floor and tallest-geometry height, inside "
              + "the band between the top bar and the action bar on 18x11, 36x22 and 48x30, and the whole-screen control "
              + "does not; auto-cam rests while its focus is comfortable, glides when it is not, obeys the pan clamp, "
              + "yields to the player until C, and never follows a hostile nobody has scanned; an old settings file "
              + "loads) [" + detail + "]"
            : "CAMERATEST: FAIL (" + string.Join(" | ", fails.Distinct()) + ") [" + detail + "]";
    }
}
