using System;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// Draws the battlefield, units and tactical overlays.
public static partial class Renderer
{
    // ---- the animation clock, with a harness-only PIN ----------------------------------------
    // Every pulsing/rotating/drifting element in this file reads the wall clock through Now().
    // In play that IS Raylib.GetTime(): TimePin is -1 and nothing but a self-test ever writes it.
    // A pixel probe cannot sample an unpinned animation phase and call the number a result, so
    // pinning the clock makes its frame reproducible without touching a shipped pixel.
    public static double TimePin = -1.0;
    static double Now() => TimePin >= 0.0 ? TimePin : Raylib.GetTime();
    /// The same clock, for the board renderer. CLAUDE.md's rule is that every wall-clock read
    /// in a drawing path goes through `Renderer.Now()` / `Hud.Now()` so `TimePin` can freeze a
    /// frame for a pixel test; `View3D` is a drawing path and its shader is driven by time, so it
    /// reads the clock here rather than calling `Raylib.GetTime()` and putting a second, unpinnable
    /// source of motion on the board.
    public static double NowPublic => Now();

    // how far raised terrain (and anything standing on it) lifts on screen
    public const float ElevLift = 8f;

    // W6 Task 3 — enemy-intent ENTRANCE POP. When a NEW hostile's telegraph appears (IntentUnit
    // changes), snap the eye to the mark: the target reticle enters with a brief scale/brightness
    // pop that eases out over ~POP_DUR seconds. We can't touch Game.cs, so we detect the change
    // renderer-side (a ref compare) and stamp the start time. Deterministic in the fixed-time
    // screenshot harness (GetTime is fixed per frame) — does NOT change the beat length; the beat
    // still clears on Game.ClearIntent. Purely a visual entrance.
    static object _lastIntentUnit;
    static float _intentPopStart = -100f;
    const float PopDur = 0.35f;

    // 5.5: a tiny shape glyph for a status effect (drawn beside its code under the
    // figure) so the effect is distinguishable by SHAPE, not colour alone — flame /
    // droplet / star-burst / swirl. Centred at (gx, gy), ~5px, inherits the status colour.
    static void DrawStatusGlyph(StatusKind k, float gx, float gy, Color c)
    {
        switch (k)
        {
            case StatusKind.Burning:   // upward flame (triangle) with an inner flicker
                Raylib.DrawLineEx(new Vector2(gx, gy - 5f), new Vector2(gx + 4f, gy + 4f), 1.4f, c);
                Raylib.DrawLineEx(new Vector2(gx + 4f, gy + 4f), new Vector2(gx - 4f, gy + 4f), 1.4f, c);
                Raylib.DrawLineEx(new Vector2(gx - 4f, gy + 4f), new Vector2(gx, gy - 5f), 1.4f, c);
                Raylib.DrawLineEx(new Vector2(gx, gy), new Vector2(gx, gy + 4f), 1.2f, c);
                break;
            case StatusKind.Bleed:     // teardrop: rounded base + pointed top
                Raylib.DrawCircleV(new Vector2(gx, gy + 2f), 3f, c);
                Raylib.DrawLineEx(new Vector2(gx - 3f, gy + 1f), new Vector2(gx, gy - 5f), 1.3f, c);
                Raylib.DrawLineEx(new Vector2(gx + 3f, gy + 1f), new Vector2(gx, gy - 5f), 1.3f, c);
                break;
            case StatusKind.Stun:      // star-burst: four crossing strokes
                Raylib.DrawLineEx(new Vector2(gx, gy - 5f), new Vector2(gx, gy + 5f), 1.3f, c);
                Raylib.DrawLineEx(new Vector2(gx - 5f, gy), new Vector2(gx + 5f, gy), 1.3f, c);
                Raylib.DrawLineEx(new Vector2(gx - 3.5f, gy - 3.5f), new Vector2(gx + 3.5f, gy + 3.5f), 1.1f, c);
                Raylib.DrawLineEx(new Vector2(gx - 3.5f, gy + 3.5f), new Vector2(gx + 3.5f, gy - 3.5f), 1.1f, c);
                break;
            default:                   // Disoriented: an inward swirl (shrinking arc)
            {
                Vector2 prev = new Vector2(gx + 5f, gy);
                for (int i = 1; i <= 7; i++)
                {
                    float a = i * (MathF.PI * 1.6f / 7f);
                    float rr = 5f - i * 0.6f;
                    var pt = new Vector2(gx + MathF.Cos(a) * rr, gy + MathF.Sin(a) * rr);
                    Raylib.DrawLineEx(prev, pt, 1.3f, c);
                    prev = pt;
                }
                break;
            }
        }
    }

    // W8: the WAVERING mark's shape — a jagged vertical CRACK (lightning zigzag), the "about to
    // break" cue beside the WVR code. Same doctrine as DrawStatusGlyph: meaning rides on the
    // SHAPE, the amber hue is reinforcement only, so the tag reads in the colorblind palette.
    static void DrawCrackGlyph(Vector2 c, Color col)
    {
        Raylib.DrawLineEx(new Vector2(c.X + 2.5f, c.Y - 6f), new Vector2(c.X - 2f, c.Y - 1f), 1.6f, col);
        Raylib.DrawLineEx(new Vector2(c.X - 2f, c.Y - 1f), new Vector2(c.X + 2f, c.Y + 1f), 1.6f, col);
        Raylib.DrawLineEx(new Vector2(c.X + 2f, c.Y + 1f), new Vector2(c.X - 2.5f, c.Y + 6f), 1.6f, col);
    }

    // tile draw rect/centre offset up onto the plateau top when elevated (per height tier)
    static Rectangle ElevRect(Game g, int x, int y)
    {
        var r = Util.TileRect(x, y);
        r.Y -= g.Grid.HeightAt(x, y) * ElevLift;
        return r;
    }
    static Vector2 ElevCenter(Game g, int x, int y)
    {
        var c = Util.TileCenter(x, y);
        c.Y -= g.Grid.HeightAt(x, y) * ElevLift;
        return c;
    }

    /// P44 — THE BOARD'S 2D FEEDBACK LAYER, SPLIT ON ONE QUESTION:
    /// **does this describe a REGION OF THE BOARD, or an OBJECT/EVENT ABOVE IT?**
    ///
    /// Everything here draws BOARD-PIXEL shapes at TILE positions, which is what
    /// `View3D.BoardPxMatrix` carries. Text inside these methods escapes the matrix through
    /// `Cfg.TextProject` and stays upright.
    ///
    /// P35 carried all of these onto the 3D board through one affine bridge, drawn AFTER
    /// the 3D pass — so a threat zone painted over the wall standing in front of it, and every
    /// decal rode at CHIP HEIGHT, which at a low camera reads as a disc hovering a foot off the
    /// floor. Both are the same mistake: half this list is not a layer over the board, it is paint
    /// ON the board, and paint on a floor is occluded by what stands on it and sits at the floor's
    /// own height, tier by tier.
    ///
    /// So the REGION half bakes into a board-sized texture and is drawn as real ground geometry
    /// inside the 3D pass (`View3D.BakeDecals` / `DrawDecalLayer`), where the depth buffer occludes
    /// it for free and each tile's quad sits at that tile's elevation. The OBJECT half keeps the
    /// bridge, because a reticle over a target, smoke rising off a tile, or a marker floating over
    /// a soldier's head are all things that are genuinely ABOVE the board and would be wrong lying
    /// flat on it.
    ///
    /// Borderline calls and why they went where they did:
    ///   * FIRE is ground — the flames are drawn inside a tile's footprint, and a burning tile is
    ///     a region you must not walk into.
    ///   * SMOKE and VENT STEAM are air — both are volumes that rise out of a tile, and a cloud
    ///     baked flat onto the floor stops being a cloud.
    ///   * GRENADE / ITEM / SHOVE previews are ground — every one of them is "these tiles".
    ///   * ENEMY INTENT is ground — it is a path across the floor.
    ///   * The MARK / PIN / BOUNTY indicators are air — they belong to a UNIT, not to a tile.
    public static void DrawGroundDecals(Game g)
    {
        DrawOverwatchThreat(g);
        DrawFocusCones(g);
        DrawThreat(g);
        DrawSiegeZones(g);
        DrawBannerAuras(g);
        DrawEvac(g);
        DrawHold(g);
        DrawWard(g);
        DrawTerminal(g);
        DrawSabotage(g);
        DrawIntelCache(g);
        DrawLoot(g);
        // Barrels are not here: `View3D.DrawTerrain` builds them as solids.
        DrawEnemyIntent(g);
        DrawScorch(g);
        DrawFire(g);
        DrawGrenade(g);
        DrawItem(g);
        DrawShove(g);
    }

    /// The other half: things that are above the board, drawn through the affine bridge exactly as
    /// P35 shipped them.
    public static void DrawAirOverlays(Game g)
    {
        float t = (float)Now();

        DrawSmoke(g);
        DrawVentSteam(g, t);
        DrawAim(g);
        DrawBarrelAimReticle(g);
        DrawCrossfire(g);
        DrawBountyMark(g);
        DrawMarkIndicators(g);
        DrawMark(g);
        DrawGrapple(g);
        DrawPinIndicators(g);
        DrawPin(g);
    }

    static void DrawEvac(Game g)
    {
        if (g.EvacZone.Count == 0) return;
        // the WIN-CONDITION must be the 2nd-most-salient thing on the board: a strong animated
        // pulsing fill + a chevron sweep, not a thin outline. Uses the friendly Good role colour.
        float pulse = 0.5f + 0.5f * MathF.Sin((float)Now() * 3f);
        // SIGNAL W3: the label anchors to ACTUAL member tiles of the zone's topmost row — the old
        // (minx,miny) bounding-box corner may not be a zone tile on L-shaped beacon-extended zones.
        int minY = int.MaxValue;
        foreach (var (_, y) in g.EvacZone) if (y < minY) minY = y;
        float lxSum = 0f; int lxCnt = 0;
        foreach (var (x, y) in g.EvacZone)
        {
            var r = Util.TileRect(x, y);
            // glowing fill — much stronger than before so the zone reads as "go here to win"
            Raylib.DrawRectangleRec(r, Raylib.Fade(Pal.Good, 0.16f + 0.16f * pulse));
            // animated upward chevrons inside the tile (the "extract / lift-out" cue)
            float ph = ((float)Now() * 0.8f) % 1f;
            for (int c = 0; c < 2; c++)
            {
                float cy = r.Y + r.Height * (0.85f - ((ph + c * 0.5f) % 1f) * 0.7f);
                float cx = r.X + r.Width * 0.5f;
                Color cc = Raylib.Fade(Pal.Good, 0.45f);
                Raylib.DrawLineEx(new Vector2(cx - 9, cy + 5), new Vector2(cx, cy - 4), 2f, cc);
                Raylib.DrawLineEx(new Vector2(cx, cy - 4), new Vector2(cx + 9, cy + 5), 2f, cc);
            }
            Raylib.DrawRectangleLinesEx(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4),
                                        2.5f, Raylib.Fade(Pal.Good, 0.6f + 0.4f * pulse));
            if (y == minY)
            {
                lxSum += r.X + r.Width * 0.5f; lxCnt++;
            }
        }
        // SIGNAL W3: the label sits VERTICALLY CENTRED in the topmost zone row on a dark pill —
        // the old placement (4px below the tile top) was occluded by the translucent top-bar HUD,
        // which fades out over the board's first ~24px (Cfg.OriginY=40 < the bar's 64px fade).
        // The x-anchor is the MEMBER tile nearest the row's mean x (a min/max midpoint can land
        // over non-zone tiles when a forward beacon splits the top row into two clusters).
        {
            float lxMean = lxSum / Math.Max(1, lxCnt), lax = lxMean, best = float.MaxValue;
            foreach (var (x, y) in g.EvacZone)
            {
                if (y != minY) continue;
                float cx0 = Cfg.OriginX + x * Cfg.Tile + Cfg.Tile * 0.5f;
                float d = Math.Abs(cx0 - lxMean);
                if (d < best) { best = d; lax = cx0; }
            }
            float lay = Cfg.OriginY + minY * Cfg.Tile + Cfg.Tile * 0.5f;
            float tw = Cfg.Measure("EVAC", 14, 1f).X;
            Raylib.DrawRectangleRounded(new Rectangle(lax - tw / 2f - 8f, lay - 11f, tw + 16f, 22f),
                                        0.5f, 8, Pal.RGBA(9, 13, 18, 210));
            Cfg.Text("EVAC", new Vector2((int)(lax - tw / 2f), (int)(lay - 7f)), 14, 1f, Pal.Good);
        }

        // Forward BEACON marker: a raised mast + pulsing broadcast rings on its centre tile, so the
        // player-planted extraction point reads as a distinct, deliberate object (not just more zone).
        if (g.BeaconPlanted)
        {
            var bc = Util.TileCenter(g.BeaconTile.x, g.BeaconTile.y);
            float bp = 0.5f + 0.5f * MathF.Sin((float)Now() * 4f);
            // expanding broadcast rings
            for (int ring = 0; ring < 2; ring++)
            {
                float rr = 8f + ((float)Now() * 22f + ring * 14f) % 26f;
                Raylib.DrawCircleLines((int)bc.X, (int)bc.Y, rr, Raylib.Fade(Pal.Good, 0.4f * (1f - rr / 34f)));
            }
            // the mast + emitter
            Raylib.DrawLineEx(new Vector2(bc.X, bc.Y + 8f), new Vector2(bc.X, bc.Y - 10f), 2.4f, Pal.Good);
            Raylib.DrawCircleV(new Vector2(bc.X, bc.Y - 11f), 3f + 1.5f * bp, Raylib.Fade(Pal.Good, 0.6f + 0.4f * bp));
            Cfg.Text("BEACON", new Vector2((int)bc.X - 20, (int)(bc.Y + Cfg.Tile / 2 - 6)), 12, 1f, Pal.Good);
        }
    }

    // Hack objective: a console tile with a segmented progress ring.
    static void DrawTerminal(Game g)
    {
        if (!g.HasTerminal) return;
        var (tx, ty) = g.Terminal;
        var r = ElevRect(g, tx, ty);
        var c = ElevCenter(g, tx, ty);
        bool done = g.HackProgress >= Game.HackRequired;
        Color col = done ? Pal.Good : Pal.Accent;
        float pulse = 0.5f + 0.5f * MathF.Sin((float)Now() * 3f);

        // pad — strong pulsing glow + a radial bloom so the hack objective reads at 2nd-salience
        Raylib.DrawRectangleRec(r, Raylib.Fade(col, 0.13f + 0.12f * pulse));
        Raylib.DrawCircleV(c, 24f, Raylib.Fade(col, 0.06f + 0.07f * pulse));
        Raylib.DrawRectangleLinesEx(new Rectangle(r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6),
                                    2.5f, Raylib.Fade(col, 0.5f + 0.4f * pulse));

        // segmented hack-progress ring
        float seg = 360f / Game.HackRequired;
        for (int i = 0; i < Game.HackRequired; i++)
        {
            bool filled = i < g.HackProgress;
            Raylib.DrawRing(c, 15, 19, -90 + i * seg + 5, -90 + (i + 1) * seg - 5, 14,
                            Raylib.Fade(col, filled ? 0.95f : 0.18f));
        }

        // console box + screen blip
        Raylib.DrawRectangleRec(new Rectangle(c.X - 9, c.Y - 11, 18, 22), Pal.RGBA(14, 20, 28));
        Raylib.DrawRectangleLinesEx(new Rectangle(c.X - 9, c.Y - 11, 18, 22), 1.5f, col);
        Raylib.DrawRectangleRec(new Rectangle(c.X - 5, c.Y - 7, 10, 6), Raylib.Fade(col, 0.6f + 0.4f * pulse));

        // FUL-3: a row-0 marker label would sit under the top bar — flip it below the tile.
        float tly = r.Y - 13 < 30 ? r.Y + r.Height + 2 : r.Y - 13;
        Cfg.Text("TERMINAL", new Vector2((int)c.X - 26, (int)tly), 11, 1f, col);
    }

    // SABOTAGE charge sites: a blinking demolition console per site; armed once planted.
    static void DrawSabotage(Game g)
    {
        if (!g.HasSabotage) return;
        for (int i = 0; i < g.SabotageSites.Count; i++)
        {
            var (tx, ty) = g.SabotageSites[i];
            bool blown = g.SabotageBlown.Contains(i);
            var r = ElevRect(g, tx, ty);
            var c = ElevCenter(g, tx, ty);
            // OBJECTIVE accent (amber) — NOT red — so a charge site can never be misread as an
            // enemy. Armed (done) flips to the friendly Good colour.
            Color col = blown ? Pal.Good : Pal.Accent;
            float pulse = 0.5f + 0.5f * MathF.Sin((float)Now() * 3f + i);

            // a strong pulsing glow fill so the win-condition site reads at 2nd-salience
            Raylib.DrawRectangleRec(r, Raylib.Fade(col, 0.12f + (blown ? 0f : 0.14f * pulse)));
            // a soft radial bloom centred on the charge so it glows off the muted floor
            if (!blown) Raylib.DrawCircleV(c, 22f, Raylib.Fade(col, 0.06f + 0.07f * pulse));
            Raylib.DrawRectangleLinesEx(new Rectangle(r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6),
                                        2.5f, Raylib.Fade(col, blown ? 0.4f : 0.5f + 0.4f * pulse));
            // charge box + light
            Raylib.DrawRectangleRec(new Rectangle(c.X - 8, c.Y - 9, 16, 18), Pal.RGBA(14, 20, 28));
            Raylib.DrawRectangleLinesEx(new Rectangle(c.X - 8, c.Y - 9, 16, 18), 1.5f, col);
            Raylib.DrawCircleV(new Vector2(c.X, c.Y), 3.8f, Raylib.Fade(col, blown ? 0.9f : 0.55f + 0.45f * pulse));

            // FUL-3: a row-0 marker label would sit under the top bar — flip it below the tile.
            float cly = r.Y - 13 < 30 ? r.Y + r.Height + 2 : r.Y - 13;
            Cfg.Text(g.RelayStage ? blown ? "CUT" : "RELAY" : blown ? "ARMED" : "CHARGE", new Vector2((int)c.X - 18, (int)cly), 10, 1f, col);
        }
    }

    // W10 INTEL CACHE: a pulsing VipGold DIAMOND on the pickup tile (the asset colour — gold ==
    // "worth walking to", matching the VIP/HVT-exposed read). Blinks urgently once the expiry
    // clock is nearly out, so the routing bet stays honest at a glance.
    static void DrawIntelCache(Game g)
    {
        if (!g.CachePresent) return;
        var r = ElevRect(g, g.CacheX, g.CacheY);
        var c = ElevCenter(g, g.CacheX, g.CacheY);
        float t = (float)Now();
        bool expiring = g.CacheTurnsLeft <= 2;
        // expiring: a harder, faster blink; fresh: a soft pulse
        float pulse = expiring ? (MathF.Sin(t * 8f) > 0f ? 1f : 0.25f) : 0.5f + 0.5f * MathF.Sin(t * 3f);
        Color col = Pal.VipGold;

        // tile wash + soft radial bloom (2nd-salience, like the terminal/charge sites)
        Raylib.DrawRectangleRec(r, Raylib.Fade(col, 0.10f + 0.10f * pulse));
        Raylib.DrawCircleV(c, 20f, Raylib.Fade(col, 0.05f + 0.06f * pulse));

        // the gold diamond: a filled 4-gon (45-degree square) + a bright core + a thin outline ring
        float rad = 9f + 1.5f * pulse;
        Raylib.DrawPoly(c, 4, rad, 45f, Raylib.Fade(col, 0.85f));
        Raylib.DrawPoly(c, 4, rad * 0.45f, 45f, Pal.RGBA(255, 250, 230));
        Raylib.DrawPolyLinesEx(c, 4, rad + 3f, 45f, 1.6f, Raylib.Fade(col, 0.45f + 0.4f * pulse));

        // label + the remaining-turns clock (the expiry is a promise, so print it)
        // FUL-3: a row-0 label would sit under the top bar — flip it below the tile (the turns
        // clock steps down with it). Placement now avoids row 0, but stay robust to old saves.
        bool flip = r.Y - 13 < 30;
        Cfg.Text("INTEL", new Vector2((int)c.X - 15, (int)(flip ? r.Y + r.Height + 2 : r.Y - 13)), 11, 1f, col);
        string tt = $"{g.CacheTurnsLeft}T";
        float tw = Cfg.Measure(tt, 10, 1f).X;
        Cfg.Text(tt, new Vector2((int)(c.X - tw / 2), (int)(r.Y + r.Height + (flip ? 15 : 1))), 10, 1f,
                          expiring ? Pal.Foe : Raylib.Fade(col, 0.8f));
    }

    // B4 STEAL: the loot. On the ground, a pulsing gold drive on its tile (objective salience, like the
    // terminal); in someone's hands, a small gold chip riding over the carrier so the player always
    // knows who must not go down.
    static void DrawLoot(Game g)
    {
        if (!g.HasLoot || g.LootAboard) return;
        float t = (float)Now();
        float pulse = 0.5f + 0.5f * MathF.Sin(t * 3f);
        Color col = Pal.VipGold;
        if (g.LootOnGround)
        {
            var r = ElevRect(g, g.LootTile.x, g.LootTile.y);
            var c = ElevCenter(g, g.LootTile.x, g.LootTile.y);
            Raylib.DrawRectangleRec(r, Raylib.Fade(col, 0.12f + 0.12f * pulse));
            Raylib.DrawCircleV(c, 22f, Raylib.Fade(col, 0.06f + 0.07f * pulse));
            var body = new Rectangle(c.X - 10, c.Y - 6, 20, 12);
            Raylib.DrawRectangleRec(body, Pal.RGBA(14, 20, 28));
            Raylib.DrawRectangleLinesEx(body, 1.6f, col);
            Raylib.DrawRectangleRec(new Rectangle(c.X + 4, c.Y - 3, 4, 6), Raylib.Fade(col, 0.6f + 0.4f * pulse));
            Raylib.DrawRectangleLinesEx(new Rectangle(r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6), 2f,
                                        Raylib.Fade(col, 0.45f + 0.4f * pulse));
            bool flip = r.Y - 14 < 30;
            Cfg.Text("DRIVE", new Vector2((int)c.X - 17, (int)(flip ? r.Y + r.Height + 2 : r.Y - 14)), 12, 1f, col);
        }
        else if (g.Carrier != null && g.Carrier.Alive)
        {
            var p = g.Carrier.Pos + new Vector2(0, -Cfg.Tile * 0.46f);
            Raylib.DrawPoly(p, 4, 6f + pulse, 45f, Raylib.Fade(col, 0.9f));
            Raylib.DrawPolyLinesEx(p, 4, 9f + pulse, 45f, 1.4f, Raylib.Fade(col, 0.5f + 0.4f * pulse));
        }
    }

    // W10 BOUNTY secondary: a small gold chevron + tag over the marked specialist so the bonus
    // target reads on the board, not just in the top bar. Gold (asset/objective), never red.
    static void DrawBountyMark(Game g)
    {
        if (g.Secondary != SecondaryKind.Bounty || g.BountyTarget == null || !g.BountyTarget.Alive || !Vision.Shows(g.BountyTarget)) return;
        var u = g.BountyTarget;
        float t = (float)Now();
        float bob = 2f * MathF.Sin(t * 4f);
        var p = u.Pos + new Vector2(0, -34 + bob);
        Color col = Pal.VipGold;
        // downward chevron (two strokes) + a tiny diamond above it
        Raylib.DrawLineEx(p + new Vector2(-6, -5), p + new Vector2(0, 1), 2.4f, col);
        Raylib.DrawLineEx(p + new Vector2(6, -5), p + new Vector2(0, 1), 2.4f, col);
        Raylib.DrawPoly(p + new Vector2(0, -10), 4, 3.5f, 45f, Raylib.Fade(col, 0.9f));
    }

    // RESONANCE T2 — the INCOMING-FIRE FORECAST overlay. The board used to answer "is this tile
    // exposed?" with one identical tick; it now answers "how much fire am I standing in?" with a
    // GRADED PIP STACK in the tile's top-right corner: one small triangle per bearing gun, capped
    // at three (3+). The COUNT is the signal, so the read survives Pal.SetColorblind and a
    // greyscale squint (DESIGN.md 3.H: shape-redundancy, never hue alone) — alpha only reinforces
    // it. A FLANK adds one short underline bar beneath the stack ("your cover does nothing here").
    //
    // Everything numeric (best hit%, expected damage, which gun) lives in the HOVER CARD, not on
    // the board: 3.C/3.H forbid a field of numbers over the play surface. Detail on demand.
    //
    // SIMPLE mode restores the pre-T2 minimal read (one tick on any tile where a gun has a clean
    // shot) for players who want the quiet board back. Same glyph/alpha/pulse; the trigger now
    // comes from ComputeOdds's CoverLevel, so unlike the old raw GetCover test it also respects
    // high-ground see-over, the DRONE's cover-ignoring attack and SHIELD arcs.
    static void DrawThreat(Game g)
    {
        if (g.Selected == null || !g.IsPlayerInteractive() || g.AimMode || g.GrenadeMode) return;
        if (g.Selected.Team != Team.Player || !g.Selected.CanAct) return;
        if (g.Threat == null || g.MoveCost == null) return;

        bool full = g.ThreatPref >= Game.ThreatFull;
        float pulse = 0.6f + 0.4f * MathF.Sin((float)Now() * 4f);
        for (int x = 0; x < g.Grid.W; x++)
            for (int y = 0; y < g.Grid.H; y++)
            {
                var c = g.Threat[x, y];
                bool here = x == g.Selected.X && y == g.Selected.Y;
                if (!here && g.MoveCost[x, y] <= 0) continue;
                var r = ElevRect(g, x, y);

                if (!full)
                {
                    // SIMPLE: the pre-T2 tick, on the pre-T2 condition (seen with NO cover).
                    if (!c.Exposed) continue;
                    var p0 = new Vector2(r.X + r.Width - 9, r.Y + 9);
                    Raylib.DrawPoly(p0, 3, 4.5f, -90f, Raylib.Fade(Pal.Foe, 0.32f + 0.18f * pulse));
                    Raylib.DrawPolyLinesEx(p0, 3, 4.5f, -90f, 1.2f, Raylib.Fade(Pal.Foe, 0.45f));
                    continue;
                }

                int tier = c.Tier;
                if (tier <= 0) continue;
                // NOISE FLOOR. On an open arena with six alerted hostiles, SOME gun bears on nearly
                // every reachable tile, so marking all of them spends the board's signal budget on
                // the ambient condition. Draw only what changes a decision: a gun with a clean shot
                // (exactly the pre-T2 trigger, preserved), TWO OR MORE guns (the blind spot this
                // wave exists to fix), or one covered gun that still shoots well. The suppressed
                // case — a single covered gun at poor odds — is still fully reported by the hover
                // card, so nothing is hidden from a player who asks; it is only kept off the board.
                if (!c.Exposed && c.Guns < 2 && c.BestHit < 50) continue;
                // A DANGER METER, not a scatter of ticks: 1-3 bottom-aligned bars of rising height
                // in the tile's top-right corner, read exactly like signal strength. The first
                // draft stacked 1-3 separate triangles down the tile edge and, across 80+ reachable
                // tiles, that read as speckled TEXTURE rather than as a number (own squint test).
                // One compact glyph per tile whose SILHOUETTE grows with the count keeps the count
                // legible at a squint, survives greyscale/SIGHTLINE_CB, and leaves the board calm.
                // TWO CHANNELS, because count alone is not danger. The BAR COUNT is the honest
                // number of guns (that is the blind spot T2 exists to fix); the INTENSITY is how
                // hard the best of them actually shoots, straight off the forecast's BestHit. So a
                // tile in cover from two distant rifles sits at the bottom of the range and a tile
                // three flankers can hit at 90% burns — which is what the eye needs at a squint.
                // A first draft keyed intensity to the count and the whole reachable set read as
                // one uniform red speckle (own squint test on the mission-2 capture).
                //
                // STATIC alpha (no Raylib.GetTime pulse): standing information about the ground,
                // not an alarm — ~50 breathing glyphs is exactly the motion noise 3.C warns about,
                // and it keeps one more clock read out of the renderer. SIMPLE keeps its pulse.
                float heat = Util.Clamp((c.BestHit - 15) / 65f, 0f, 1f);   // ~15% -> floor, ~80%+ -> full
                float a = 0.16f + 0.60f * heat;
                Color fill = Raylib.Fade(Pal.Foe, a);
                Color line = Raylib.Fade(Pal.FoeDk, Math.Min(0.9f, a + 0.20f));
                const float bw = 3.5f, gap = 1.5f;
                float baseY = r.Y + 18f, rx = r.X + r.Width - 6f;
                for (int i = 0; i < tier; i++)
                {
                    float hgt = 4f + i * 4f;                                // 4 / 8 / 12 px
                    var bar = new Rectangle(rx - (tier - i) * (bw + gap) + gap, baseY - hgt, bw, hgt);
                    Raylib.DrawRectangleRec(bar, fill);
                    Raylib.DrawRectangleLinesEx(bar, 0.8f, line);
                }
                // FLANK: a foot-rule the bars stand on — "your cover does nothing on this tile".
                // A second, non-hue channel welded to the same glyph, so it can't read as a 4th bar.
                if (c.Flanked)
                {
                    float wdt = tier * (bw + gap) + 1f;
                    Raylib.DrawRectangleRec(new Rectangle(rx - wdt, baseY + 1.2f, wdt, 1.8f),
                                            Raylib.Fade(Pal.Foe, Math.Min(0.95f, a + 0.25f)));
                }
            }
    }

    // SIEGE artillery danger zone: a persistent, bold pulsing-red 3x3 over each charging BOMBARD's
    // aimed center, shown for the WHOLE player turn (and as the shell lands) so the squad has a full
    // turn to react. Reads the LIVE charge state straight off the enemies (NOT a cached list), so a
    // killed SIEGE's zone clears on the next frame (the kill-interrupt). Bolder than DrawThreat's
    // corner pips — this is an "it WILL hit here" warning. Uses Pal.Foe (colorblind-safe danger hue)
    // + a rotating warning triangle (shape redundancy) + a dashed source->zone line.
    static void DrawSiegeZones(Game g)
    {
        float t = (float)Now();
        float pulse = 0.55f + 0.45f * MathF.Sin(t * 5f);
        foreach (var e in g.Enemies)
        {
            if (!e.Alive || !e.HasSiege || e.ChargeTurns <= 0) continue;   // live charge only (W5: HasSiege flag — covers a siege-armed boss too)
            for (int dx = -Game.SiegeRadius; dx <= Game.SiegeRadius; dx++)
                for (int dy = -Game.SiegeRadius; dy <= Game.SiegeRadius; dy++)
                {
                    int x = e.ChargeX + dx, y = e.ChargeY + dy;
                    if (!g.Grid.InBounds(x, y)) continue;
                    var r = ElevRect(g, x, y);
                    Raylib.DrawRectangleRec(r, Raylib.Fade(Pal.Foe, 0.16f + 0.12f * pulse));        // pulsing red fill
                    Raylib.DrawRectangleLinesEx(r, 1.5f, Raylib.Fade(Pal.Foe, 0.55f + 0.30f * pulse));
                }
            // a rotating warning triangle at the center (non-color shape cue) + a dashed line gun->zone
            var cc = ElevCenter(g, e.ChargeX, e.ChargeY);
            Raylib.DrawPoly(cc, 3, 9f, -90f + t * 40f, Raylib.Fade(Pal.Foe, 0.7f));
            if (Vision.Shows(e)) DashedLine(e.Pos, cc, 2.4f, Raylib.Fade(Pal.Foe, 0.8f), (t * 30f) % 14f, 8f, 6f);
        }
    }

    // W8 — WARBRINGER banner aura: the Chebyshev BannerRange square around each LIVE, ACTIVE
    // banner-bearer, inside which pods cannot rout and rally faster. Drawn as a SUBTLE amber
    // outline (clamped to the board) + small diamond ticks at the corners — the shape echo of the
    // bearer's diamond ring, so the zone reads back to its source without hue (DESIGN.md 3.H).
    // Deliberately far quieter than the siege zone: it is standing terrain-of-the-fight info, not
    // an "it WILL hit here" warning. Reads live state, so a killed banner's aura clears next frame.
    static void DrawBannerAuras(Game g)
    {
        float t = (float)Now();
        float pulse = 0.75f + 0.25f * MathF.Sin(t * 2.2f);
        foreach (var e in g.Enemies)
        {
            if (!e.Alive || !e.Active || !e.HasBanner) continue;
            if (!Vision.Shows(e)) continue;   // P70
            int x0 = Math.Max(0, e.X - Game.BannerRange), x1 = Math.Min(g.Grid.W - 1, e.X + Game.BannerRange);
            int y0 = Math.Max(0, e.Y - Game.BannerRange), y1 = Math.Min(g.Grid.H - 1, e.Y + Game.BannerRange);
            var tl = Util.TileRect(x0, y0);
            var br = Util.TileRect(x1, y1);
            var rect = new Rectangle(tl.X + 2, tl.Y + 2, br.X + br.Width - tl.X - 4, br.Y + br.Height - tl.Y - 4);
            Raylib.DrawRectangleLinesEx(rect, 2.2f, Raylib.Fade(Pal.Suspect, 0.34f * pulse));
            // corner diamonds (the ring-shape echo; rotation 0 = diamond, see the diaRing note)
            foreach (var c in new[] { new Vector2(rect.X, rect.Y), new Vector2(rect.X + rect.Width, rect.Y),
                                      new Vector2(rect.X, rect.Y + rect.Height), new Vector2(rect.X + rect.Width, rect.Y + rect.Height) })
                Raylib.DrawPoly(c, 4, 5.5f, 0f, Raylib.Fade(Pal.Suspect, 0.60f * pulse));
        }
    }

    // Enemy-overwatch danger overlay (player turn only): every Active enemy that is on
    // OVERWATCH will REACT-FIRE at the first soldier who moves into a tile it can see+hit.
    // That reaction is otherwise invisible, so wash the watched tiles in a faint danger-red
    // and mark each overwatcher with a reticle. A tile is "watched" iff it mirrors exactly
    // what Game.OnUnitEnteredTile / CanTarget test for a reaction: the enemy has ammo, the
    // tile is within its weapon MaxRange (Euclidean, matching Util.TileDist) and the enemy
    // has line of sight to it (with the same commanding-height-over-high-cover rule). So the
    // overlay never lies — a tile lit here is a tile that genuinely draws a reaction shot.
    //
    // Kept deliberately SUBTLE (low alpha) and visually DISTINCT from DrawThreat's corner
    // pips: this is a soft full-tile wash + a watcher reticle, not a per-tile triangle, so a
    // squint still reads the selected unit, the nearest foe and the objective first.
    // COUNTERPLAY: the player's FOCUSED overwatch braced cones — a friendly gold kill-lane wash over the
    // tiles a focused watcher actually covers (mirrors the reaction gate: range + LoS + InOwCone), plus the
    // two cone-edge rays from the soldier so the "braced this way" read is unmistakable.
    static void DrawFocusCones(Game g)
    {
        if (g.Phase != Phase.PlayerTurn) return;
        System.Collections.Generic.List<Unit> watchers = null;
        foreach (var p in g.Players)
            if (p.Alive && p.OnOverwatch && p.OwFocused && p.Ammo > 0)
                (watchers ??= new System.Collections.Generic.List<Unit>()).Add(p);
        if (watchers == null) return;

        float pulse = 0.5f + 0.5f * MathF.Sin((float)Now() * 3.0f);
        // SIGNAL W3: wash lifted 0.06-0.11 -> 0.14-0.21 — the old floor was below llvmpipe/monitor
        // perceptibility over a dark biome floor. Deliberately a tier ABOVE the enemy threat wash
        // (DrawOverwatchThreat runs 0.07-0.12): a friendly braced lane is a plan the player made
        // and must read at a glance, while staying under the objective/selection signal tier.
        Color wash = Raylib.Fade(Pal.VipGold, 0.14f + 0.07f * pulse);
        for (int x = 0; x < g.Grid.W; x++)
            for (int y = 0; y < g.Grid.H; y++)
            {
                if (!g.Grid.IsFloor(x, y)) continue;
                foreach (var w in watchers)
                {
                    // P10: through the SHARED Game.WatchCovers (range + commanding LoS + cone).
                    if (!g.WatchCovers(w, x, y)) continue;
                    Raylib.DrawRectangleRec(ElevRect(g, x, y), wash);
                    break;
                }
            }
        // cone-edge rays + a braced direction chevron at the soldier
        foreach (var w in watchers)
            DrawConeRays(g, w, Pal.VipGold, pulse);
    }

    /// FUL-8: the cone-edge rays + direction chevron for a FOCUSED watcher — factored out of
    /// DrawFocusCones so the enemy PIKEMAN's foe-red lane draws the SAME vocabulary as the player's
    /// gold brace (it IS the same verb) and the two reads can never drift.
    static void DrawConeRays(Game g, Unit w, Color baseCol, float pulse)
    {
        float hlift = g.Grid.IsHigh(w.X, w.Y) ? ElevLift : 0f;
        var c = w.Pos - new Vector2(0, hlift);
        float ang = MathF.Atan2(w.OwDirY, w.OwDirX);
        float len = w.Weapon.MaxRange * Cfg.Tile;
        Color edge = Raylib.Fade(baseCol, 0.30f + 0.15f * pulse);
        for (int s = -1; s <= 1; s += 2)
        {
            float a = ang + s * 0.7853982f;   // +-45 degrees
            Raylib.DrawLineEx(c, c + new Vector2(MathF.Cos(a) * len, MathF.Sin(a) * len), 2f, edge);
        }
        // SIGNAL W3: a short double chevron just past the figure, pointing down the cone axis,
        // so "braced THIS way" reads at the soldier even when the edge rays run off-board.
        var dir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
        var cperp = new Vector2(-dir.Y, dir.X);
        Color chev = Raylib.Fade(baseCol, 0.65f + 0.25f * pulse);
        for (int i = 0; i < 2; i++)
        {
            var tip = c + dir * (38f + i * 9f);
            Raylib.DrawLineEx(tip - dir * 8f + cperp * 7f, tip, 2.4f, chev);
            Raylib.DrawLineEx(tip, tip - dir * 8f - cperp * 7f, 2.4f, chev);
        }
    }

    static void DrawOverwatchThreat(Game g)
    {
        if (g.Phase != Phase.PlayerTurn) return;

        // collect the live overwatchers once (cheap; usually 0-2)
        System.Collections.Generic.List<Unit> watchers = null;
        foreach (var e in g.Enemies)
        {
            if (!e.Alive || !e.Active || !e.OnOverwatch || e.Ammo <= 0) continue;
            if (!Vision.Shows(e)) continue;   // P70: an unseen watcher's lane would announce it
            (watchers ??= new System.Collections.Generic.List<Unit>()).Add(e);
        }
        if (watchers == null) return;

        float pulse = 0.5f + 0.5f * MathF.Sin((float)Now() * 3.2f);
        // P10 THE HELD LANE — wash lifted 0.07-0.12 -> 0.11-0.16 (mean 0.095 -> 0.135, +42%).
        // C2's code review measured the old band as invisible on a warm biome even at 2.6x
        // contrast, and ROADMAP carried it as an open defect: "the one visual that is supposed to
        // communicate 'this ground is denied' communicates nothing". It could not simply be raised
        // then, because a plain enemy overwatch had no cone and the wash therefore covered nearly
        // the whole open board — a signal that marks everything marks nothing, and making it
        // BRIGHTER would only have made the board unreadable. Now that the ordinary enemy watch
        // picks a lane (Ai.ChooseLane) the washed region is a fraction of the floor
        // (SIGHTLINE_LANETEST leg (d) is that census, made mechanical), so the alpha can rise.
        // Still a TIER BELOW the player's own braced lane (DrawFocusCones, 0.14-0.21, mean 0.175):
        // a lane the player planned must out-read a lane the opponent planned, or the board starts
        // arguing with the plan. And still under the objective/selection signal tier.
        Color wash = Raylib.Fade(Pal.Foe, 0.11f + 0.05f * pulse);

        // wash every watched tile (a tile may be watched by more than one enemy — the
        // overlapping fills naturally read as a denser, more dangerous kill-zone)
        for (int x = 0; x < g.Grid.W; x++)
            for (int y = 0; y < g.Grid.H; y++)
            {
                if (!g.Grid.IsFloor(x, y)) continue;   // only walkable tiles can be moved into
                foreach (var w in watchers)
                {
                    // FUL-8 truth gate: a FOCUSED enemy watcher (the PIKEMAN's plant, and since P10
                    // every ordinary enemy overwatch) only reacts inside its cone — the red wash must
                    // mirror the OnUnitEnteredTile gate exactly, or the board lies about where walking
                    // is safe. P10: through the SHARED Game.WatchCovers, which IS that gate's geometry.
                    if (!g.WatchCovers(w, x, y)) continue;
                    var r = ElevRect(g, x, y);
                    Raylib.DrawRectangleRec(r, wash);
                    break;   // one wash per tile is enough; overlap is conveyed by adjacency
                }
            }

        // FUL-8 PIKEMAN: a braced+focused enemy watcher shows its cone edges + chevron in foe-red
        // over the wash — the same lane vocabulary as the player's own BRACE, because it IS the
        // player's own BRACE pointed back at the squad.
        // P10 THE HELD LANE: the gate is now `OwFocused` alone, so an ORDINARY focused enemy watch
        // draws the same rays. The two are deliberately NOT differentiated by the lane art — they
        // are the same geometric promise ("I react in here") — and the unit tag already separates
        // the verbs: DrawUnitBadges paints "BRC" (Pal.Good) for a brace and "OW" (Pal.Accent) for a
        // watch, which is where the stagger-vs-kill distinction belongs.
        foreach (var w in watchers)
            if (w.OwFocused) DrawConeRays(g, w, Pal.Foe, pulse);

        // mark each overwatcher with a danger reticle so the SOURCE of the kill-zone reads, plus a
        // slow expanding "watching" pulse ring that draws the eye to the threat without occluding it.
        float t = (float)Now();
        foreach (var w in watchers)
        {
            float hlift = g.Grid.IsHigh(w.X, w.Y) ? ElevLift : 0f;
            var c = w.Pos - new Vector2(0, hlift + 30f);   // float the reticle just above the figure
            Color rc = Raylib.Fade(Pal.Foe, 0.5f + 0.4f * pulse);
            // expanding sweep ring (the "actively watching" cue)
            float sweep = (t * 0.9f + w.Bob) % 1f;
            Raylib.DrawRing(c, 9f + sweep * 7f, 10.4f + sweep * 7f, 0, 360, 28, Raylib.Fade(Pal.Foe, (1f - sweep) * 0.35f));
            Raylib.DrawRing(c, 7.5f, 9.2f, 0, 360, 28, rc);
            // crosshair ticks
            Raylib.DrawLineEx(new Vector2(c.X - 11f, c.Y), new Vector2(c.X - 5f, c.Y), 1.8f, rc);
            Raylib.DrawLineEx(new Vector2(c.X + 5f, c.Y), new Vector2(c.X + 11f, c.Y), 1.8f, rc);
            Raylib.DrawLineEx(new Vector2(c.X, c.Y - 11f), new Vector2(c.X, c.Y - 5f), 1.8f, rc);
            Raylib.DrawLineEx(new Vector2(c.X, c.Y + 5f), new Vector2(c.X, c.Y + 11f), 1.8f, rc);
            Raylib.DrawCircleV(c, 1.8f, rc);
        }
    }

    // Enemy-intent telegraph (the Into-the-Breach fairness lever). During the brief beat before
    // a hostile acts, Game sets IntentUnit + IntentPlan (the SAME plan it then executes). We draw,
    // in semantic enemy-red:
    //   * the intended MOVE PATH as an animated dashed line from the unit through its plan Path;
    //   * a soft wash on the tiles the unit will THREATEN from its post-move (IntentDest) tile;
    //   * a bold reticle/X on its TARGET (the soldier it shoots, or the grenade/item tile).
    // It's deliberately bold (this is the "it's about to hit you" warning) but on-theme, and it
    // clears the instant the beat ends (Game.ClearIntent) so it never lingers into the action.
    static void DrawEnemyIntent(Game g)
    {
        var e = g.IntentUnit;
        var plan = g.IntentPlan;
        if (e == null || plan == null || !e.Alive) return;
        if (!Vision.Shows(e)) return;   // P70: an unseen hostile's plan is not on the picture

        float t = (float)Now();
        float pulse = 0.6f + 0.4f * MathF.Sin(t * 5f);
        Color danger = Pal.Foe;

        // W6 Task 3: detect a NEW telegraph (unit changed) and stamp the entrance-pop start. `pop`
        // is 1 at entry and eases to 0 over PopDur — the reticle uses it for a scale + brightness
        // punch so the eye SNAPS to the mark the instant the enemy beat begins.
        if (!ReferenceEquals(e, _lastIntentUnit)) { _lastIntentUnit = e; _intentPopStart = t; }
        float popT = Util.Clamp((t - _intentPopStart) / PopDur, 0f, 1f);
        float pop = 1f - Util.EaseOutQuad(popT);           // 1 -> 0 over PopDur (fast in, settles)

        var (dx, dy) = g.IntentDest;            // where the unit will stand after moving

        // 1) THREATENED TILES — a faint red wash on every floor tile the unit could fire on from
        // its destination (same LoS+range test the renderer uses elsewhere). Shows the kill-zone
        // the move creates. Skipped for pure support plans (medic) where there's no shot threat.
        bool support = plan.HealTarget != null && plan.ShootTarget == null && !plan.Grenade;
        if (!support && e.Weapon != null)
        {
            Color wash = Raylib.Fade(danger, 0.05f + 0.04f * pulse);
            int maxR = e.Weapon.MaxRange;
            for (int x = 0; x < g.Grid.W; x++)
                for (int y = 0; y < g.Grid.H; y++)
                {
                    if (!g.Grid.IsFloor(x, y)) continue;
                    if (Util.TileDist(dx, dy, x, y) > maxR) continue;
                    bool commanding = g.Grid.HeightAt(dx, dy) - g.Grid.HeightAt(x, y) >= 2;
                    if (!g.Grid.HasLineOfSight(dx, dy, x, y, commanding)) continue;
                    Raylib.DrawRectangleRec(ElevRect(g, x, y), wash);
                }
        }

        // 2) MOVE PATH — an animated dashed red line from the unit through each planned tile,
        // ending in a chevron stack at the destination. Dashes scroll along the path to read as
        // motion/intent. Only drawn when the unit actually moves.
        if (plan.Path.Count > 0)
        {
            Vector2 prev = ElevCenter(g, e.X, e.Y);
            float phase = (t * 26f) % 16f;        // scrolling dash offset
            foreach (var (px, py) in plan.Path)
            {
                Vector2 cur = ElevCenter(g, px, py);
                DashedLine(prev, cur, 3f, Raylib.Fade(danger, 0.85f), phase, 9f, 7f);
                prev = cur;
            }
            // destination marker: a bold pulsing double-ring footprint where the unit ends up, so
            // the "it moves to HERE" read is unmistakable amid the cover.
            Vector2 dest = ElevCenter(g, dx, dy);
            Raylib.DrawRing(dest, 13f, 16f, 0, 360, 32, Raylib.Fade(danger, 0.18f + 0.18f * pulse));  // soft outer halo
            Raylib.DrawRing(dest, 9f, 12f, 0, 360, 32, Raylib.Fade(danger, 0.65f + 0.30f * pulse));   // crisp inner ring
            Raylib.DrawCircleV(dest, 3f, Raylib.Fade(danger, 0.9f));
        }

        // 3) TARGET MARKER — the most important read: WHO/WHERE the attack lands.
        bool haveTarget = false; Vector2 tc = default; float reach = 0f;
        if (plan.ShootTarget != null && plan.ShootTarget.Alive)
        {
            tc = ElevCenter(g, plan.ShootTarget.X, plan.ShootTarget.Y);
            reach = 17f; haveTarget = true;
        }
        else if (plan.Grenade)
        {
            tc = ElevCenter(g, plan.GrenX, plan.GrenY);
            reach = 19f; haveTarget = true;
            // grenade blast footprint (Chebyshev radius 1) so the player sees the splash
            for (int ox = -1; ox <= 1; ox++)
                for (int oy = -1; oy <= 1; oy++)
                {
                    int bx = plan.GrenX + ox, by = plan.GrenY + oy;
                    if (!g.Grid.InBounds(bx, by)) continue;
                    Raylib.DrawRectangleRec(ElevRect(g, bx, by), Raylib.Fade(danger, 0.10f + 0.06f * pulse));
                }
        }
        else if (plan.UseItem && g.Grid.InBounds(plan.ItemTx, plan.ItemTy))
        {
            tc = ElevCenter(g, plan.ItemTx, plan.ItemTy);
            reach = 17f; haveTarget = true;
        }

        if (haveTarget)
        {
            // aim-line from the firer's post-move position to the mark — a bold animated dashed red
            // beam (the dashes flow toward the target so "fire travels THIS way at THAT unit" reads
            // instantly), backed by a faint solid underlay so it never breaks up against dark tiles.
            Vector2 from = ElevCenter(g, dx, dy);
            Raylib.DrawLineEx(from, tc, 1.8f, Raylib.Fade(danger, 0.28f));                 // faint continuous underlay
            DashedLine(from, tc, 3.0f, Raylib.Fade(danger, 0.95f), (t * 34f) % 14f, 8f, 6f); // flowing dashed beam
            // W6 Task 3 — BOLD reticle so the mark snaps out during the enemy beat. Bigger base
            // radius + a heavier crisp ring + brighter X, plus an ENTRANCE POP: on appear the ring
            // flares out ~10px and the whole mark brightens, then eases back to the settled size.
            // Four crosshair tick-marks (cardinal) added for a clear "locked on target" read that
            // survives the colorblind palette (shape, not just hue).
            float rr = (reach + 3.5f) + 2.5f * pulse + 12f * pop;                          // pop expands the ring
            float ptA = 0.35f * pop;                                                        // extra brightness on entry
            Raylib.DrawRing(tc, rr + 2.5f, rr + 6f + 4f * pop, 0, 360, 40, Raylib.Fade(danger, (0.20f + 0.16f * pulse) + ptA)); // wide glow
            Raylib.DrawRing(tc, rr, rr + 3.2f, 0, 360, 40, Raylib.Fade(danger, 1.0f));      // heavy crisp ring
            float k = rr * 0.62f;
            Raylib.DrawLineEx(new Vector2(tc.X - k, tc.Y - k), new Vector2(tc.X + k, tc.Y + k), 3.2f, Raylib.Fade(danger, 1.0f));
            Raylib.DrawLineEx(new Vector2(tc.X - k, tc.Y + k), new Vector2(tc.X + k, tc.Y - k), 3.2f, Raylib.Fade(danger, 1.0f));
            // cardinal crosshair ticks just outside the ring (a target-lock bracket)
            for (int c = 0; c < 4; c++)
            {
                float aa = c * (MathF.PI / 2f);
                var dd = new Vector2(MathF.Cos(aa), MathF.Sin(aa));
                Raylib.DrawLineEx(tc + dd * (rr + 3f), tc + dd * (rr + 8f + 4f * pop), 2.6f, Raylib.Fade(danger, 0.9f + 0.1f * pop));
            }
            Raylib.DrawCircleV(tc, 3.0f + 2f * pop, Raylib.Fade(Pal.RGBA(255, 225, 225), 1.0f));   // bright centre dot
        }

        // 4) a small intent caption above the acting unit so the plan reads at a glance
        string verb = plan.SapTile != null ? "BREACH"
                    : plan.HealTarget != null ? "MEND"
                    : plan.Grenade ? "FRAG"
                    : plan.UseItem ? (e.EnemyItem == ItemKind.Smoke ? "SMOKE" : "FLASH")
                    : plan.ShootTarget != null ? "FIRING"
                    : plan.Overwatch ? "OVERWATCH"
                    : plan.Path.Count > 0 ? "MOVING"
                    : plan.Hunker ? "HUNKER" : "HOLD";
        Vector2 cap = e.Pos - new Vector2(0, (g.Grid.IsHigh(e.X, e.Y) ? ElevLift : 0f) + 44f);
        var sz = Cfg.Measure(verb, 14f, 1f);
        // a definitive bordered pill (opaque dark fill + thin danger outline) so the verb reads as a
        // hard label, not a wash — the player can name the threat at a glance.
        var pill = new Rectangle(cap.X - sz.X / 2f - 5, cap.Y - 2, sz.X + 10, sz.Y + 4);
        Raylib.DrawRectangleRounded(pill, 0.5f, 6, Raylib.Fade(Pal.RGBA(24, 6, 6), 0.92f));
        Raylib.DrawRectangleLinesEx(pill, 1f, Raylib.Fade(danger, 0.7f + 0.25f * pulse));   // square outline (RoundedLines is version-volatile)
        Cfg.Text(verb, new Vector2(cap.X - sz.X / 2f, cap.Y), 14f, 1f,
                          Raylib.Fade(Pal.RGBA(255, 215, 215), 1f));
    }

    // A scrolling dashed line between two points (used by the intent telegraph's move path).
    // `phase` shifts the dash pattern along the segment for an animated "marching ants" feel.
    static void DashedLine(Vector2 a, Vector2 b, float thick, Color col, float phase, float dash, float gap)
    {
        Vector2 d = b - a;
        float len = d.Length();
        if (len < 0.001f) return;
        Vector2 dir = d / len;
        float period = dash + gap;
        float s = -((phase) % period);
        while (s < len)
        {
            float s0 = MathF.Max(s, 0f);
            float s1 = MathF.Min(s + dash, len);
            if (s1 > s0)
                Raylib.DrawLineEx(a + dir * s0, a + dir * s1, thick, col);
            s += period;
        }
    }

    // Death scorch decals: a dark burn blob + a faint team-tinted scorch ring at each spot a unit
    // fell, fading out over its life. Drawn on the ground (under the figures) so a kill reads as a
    // lingering mark on the battlefield rather than an instant disappearance. Cheap (a couple of
    // ellipses/rings per decal) and bounded (Game caps the list).
    static void DrawScorch(Game g)
    {
        foreach (var s in g.Scorches)
        {
            float k = Util.Clamp(s.Life / s.MaxLife, 0f, 1f);    // 1 at birth -> 0 at death
            float spread = Util.Lerp(0.6f, 1f, 1f - k);          // the burn settles/spreads slightly as it ages
            // dark charred core (flattened to read as on-the-ground)
            float rx = 16f * spread, ry = 7f * spread;
            Raylib.DrawEllipse((int)s.Pos.X, (int)(s.Pos.Y + 16f), rx, ry, Raylib.Fade(Pal.RGBA(12, 12, 14), 0.55f * k));
            Raylib.DrawEllipse((int)s.Pos.X, (int)(s.Pos.Y + 16f), rx * 0.6f, ry * 0.6f, Raylib.Fade(Pal.RGBA(4, 4, 6), 0.6f * k));
            // faint team-tinted ember ring around the edge of the scorch (the side of the team that fell)
            Raylib.DrawRing(s.Pos + new Vector2(0, 16f), rx * 0.9f, rx, 0, 360, 28, Raylib.Fade(s.Tint, 0.30f * k));
        }
    }

    // ---- Environmental hazards (Wave 2) -----------------------------------------------------
    // Explosive barrels + burning floor tiles, primitive-drawn in the game's
    // geometric aesthetic and tinted to a warning hue so the squint test flags them as
    // "dangerous / interactable" — they must never read as ordinary cover or floor.

    /// The vent's STEAM, drawn above the figures beside DrawSmoke — because the thing it is
    /// telling you is exactly what smoke tells you: nothing sees through this tile. Same visual
    /// family on purpose (soft grey puffs), warmed a touch so it reads as steam off hot rock.
    static void DrawVentSteam(Game g, float t)
    {
        if (!Terrain.Enabled || !g.Grid.AnyVent) return;
        for (int x = 0; x < g.Grid.W; x++)
            for (int y = 0; y < g.Grid.H; y++)
            {
                if (g.Grid.Ground[x, y] != GroundKind.Vent) continue;
                var c = Util.TileCenter(x, y);
                float ph = (x * 3 + y) * 0.83f;
                float rise = (t * 13f + ph * 7f) % 30f;
                float fade = 1f - rise / 30f;
                float drift = MathF.Sin(t * 0.9f + ph) * 3.5f;
                Raylib.DrawCircleV(c + new Vector2(drift, 2f - rise * 0.5f), Cfg.Tile * 0.40f,
                                   Raylib.Fade(Pal.RGBA(198, 190, 184), 0.30f * fade));
                Raylib.DrawCircleV(c + new Vector2(-drift * 0.7f, 8f - rise * 0.8f), Cfg.Tile * 0.30f,
                                   Raylib.Fade(Pal.RGBA(176, 168, 164), 0.26f * fade));
                // a low, always-present haze so the sight-blocker never disappears between puffs
                Raylib.DrawCircleV(c + new Vector2(0, -2f), Cfg.Tile * 0.44f,
                                   Raylib.Fade(Pal.RGBA(186, 178, 174), 0.20f));
            }
    }

    static void DrawFire(Game g)
    {
        float t = (float)Now();
        Color core  = Pal.RGBA(255, 224, 120);   // hot inner
        Color flame = Pal.RGBA(244, 132, 40);    // main tongue
        Color deep  = Pal.RGBA(176, 52, 20);     // outer/cooler
        Color smoke = Pal.RGBA(40, 32, 30);

        for (int x = 0; x < g.Grid.W; x++)
            for (int y = 0; y < g.Grid.H; y++)
            {
                int turns = g.Grid.Fire[x, y];
                if (turns <= 0) continue;
                var c = Util.TileCenter(x, y);
                // life 0..1 from remaining turns: near 0 = guttering/dimmer/shorter
                float life = Util.Clamp(turns / (float)Grid.FireTurns, 0.0f, 1f);
                float a = 0.45f + 0.45f * life;

                // a warm glow wash on the tile so the deny-ground reads even at a glance
                Raylib.DrawCircleV(c + new Vector2(0, 6f), Cfg.Tile * 0.5f, Raylib.Fade(deep, 0.10f * a));

                // deterministic-ish per-tile phase so adjacent tiles flicker out of sync
                float phase = (x * 7 + y * 13) * 0.7f;
                // base of the flames sits a touch below tile centre
                float baseY = c.Y + Cfg.Tile * 0.22f;
                float h0 = Cfg.Tile * (0.42f + 0.18f * life);   // tongue height scaled by life

                // 3 layered tongues: outer deep, mid flame, inner core — each a flickering triangle
                for (int layer = 0; layer < 3; layer++)
                {
                    float lf = 1f - layer * 0.30f;                          // inner layers shorter
                    float flick = 0.78f + 0.22f * MathF.Sin(t * (7f + layer * 2.3f) + phase + layer);
                    float sway  = MathF.Sin(t * 4f + phase + layer * 1.7f) * (3f - layer);
                    float hh = h0 * lf * flick;
                    float hw = Cfg.Tile * (0.20f - layer * 0.045f);
                    Color col = layer == 0 ? deep : (layer == 1 ? flame : core);
                    var tip = new Vector2(c.X + sway, baseY - hh);
                    var bL  = new Vector2(c.X - hw,   baseY);
                    var bR  = new Vector2(c.X + hw,   baseY);
                    // Raylib back-face-culls clockwise triangles in screen space (y-down), so the
                    // winding MUST be counter-clockwise: bottom-left -> bottom-right -> tip. (See the
                    // CLAUDE.md DrawTriangle gotcha.) The earlier bL->tip->bR order was culled.
                    Raylib.DrawTriangle(bL, bR, tip, Raylib.Fade(col, a));
                }

                // a rising smoke puff above the flame, fading out
                float sUp = (t * 16f + phase * 9f) % 26f;
                Raylib.DrawCircleV(new Vector2(c.X + MathF.Sin(t * 2f + phase) * 4f, baseY - h0 - sUp),
                                   3f + sUp * 0.10f, Raylib.Fade(smoke, 0.22f * a * (1f - sUp / 26f)));

                // tiny ember sparks flicking off the top
                for (int s = 0; s < 2; s++)
                {
                    float sp = (t * 1.4f + phase + s * 3.1f) % 1f;
                    var ep = new Vector2(c.X + MathF.Sin((phase + s) * 2.3f + t) * 6f, baseY - h0 * (0.6f + sp));
                    Raylib.DrawCircleV(ep, 1.3f, Raylib.Fade(core, (1f - sp) * 0.7f * a));
                }
            }
    }

    // When the selected soldier is aiming at a shootable barrel, draw a distinct red
    // targeting reticle on it + a faint Chebyshev-1 blast-radius preview so the player
    // sees they can detonate it and roughly what the blast will catch.
    static void DrawBarrelAimReticle(Game g)
    {
        if (!g.AimMode || !g.BarrelAimValid) return;
        var c = ElevCenter(g, g.BarrelAimX, g.BarrelAimY);
        float t = (float)Now();
        Color col = Pal.Foe;

        // faint blast-radius wash over the Chebyshev-1 footprint
        for (int x = g.BarrelAimX - 1; x <= g.BarrelAimX + 1; x++)
            for (int y = g.BarrelAimY - 1; y <= g.BarrelAimY + 1; y++)
                if (g.Grid.InBounds(x, y))
                    Raylib.DrawRectangleRec(ElevRect(g, x, y), Raylib.Fade(col, 0.10f));
        // blast ring around the footprint
        Raylib.DrawCircleLines((int)c.X, (int)c.Y, Cfg.Tile * 1.35f, Raylib.Fade(col, 0.45f));

        // a spinning reticle on the barrel itself (4 ticking arcs — distinct from the round enemy reticle)
        float ang = t * 70f;
        float rr = 16f;
        for (int i = 0; i < 4; i++)
        {
            float a0 = ang + i * 90f;
            Raylib.DrawRing(c, rr, rr + 3f, a0, a0 + 50f, 8, col);
        }
        // crosshair ticks
        Raylib.DrawLineEx(c + new Vector2(-22, 0), c + new Vector2(-12, 0), 2f, col);
        Raylib.DrawLineEx(c + new Vector2( 12, 0), c + new Vector2( 22, 0), 2f, col);
        Raylib.DrawLineEx(c + new Vector2(0, -22), c + new Vector2(0, -12), 2f, col);
        Raylib.DrawLineEx(c + new Vector2(0,  12), c + new Vector2(0,  22), 2f, col);
        // a small inner diamond (rotated square) to read as "explosive target"
        float d = 6f;
        Raylib.DrawLineEx(c + new Vector2(0, -d), c + new Vector2(d, 0), 1.8f, col);
        Raylib.DrawLineEx(c + new Vector2(d, 0), c + new Vector2(0, d), 1.8f, col);
        Raylib.DrawLineEx(c + new Vector2(0, d), c + new Vector2(-d, 0), 1.8f, col);
        Raylib.DrawLineEx(c + new Vector2(-d, 0), c + new Vector2(0, -d), 1.8f, col);
    }

    // ---- per-class silhouettes (the figure's primary identifying shape) ------------------------
    // Each class gets a distinctive primitive-drawn cue inside its body radius so a SNIPER, GUNNER,
    // TURRET, BERSERKER, DRONE, etc. read apart at a glance — NOT just an N-sided poly. Meaning rides
    // on shape (colorblind-safe); everything inherits the team colour `c` + the focal `a` (figAlpha),
    // and `s` is the flinch body-scale so the silhouette pops with the body. `ang` is the unit facing.
    //
    // Small oriented primitives are built from a forward vector (fdir) + its perpendicular (perp), so
    // a wedge/barrel points where the unit faces. All offsets are in px, scaled by `s`.
    static void DrawSilhouette(Unit u, Vector2 p, Color c, float a, float s, float ang)
    {
        Color col = Raylib.Fade(c, a);
        var fdir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
        var perp = new Vector2(-fdir.Y, fdir.X);
        // local helpers (capture col/p/fdir/perp/s) -------------------------------------------------
        Vector2 At(float fwd, float side) => p + fdir * (fwd * s) + perp * (side * s);
        // a filled forward wedge (triangle): nose ahead, base behind — the "pointing somewhere" cue.
        // DrawTriangle backface-culls by winding, so order the verts by signed area (robust at any facing).
        void Wedge(float nose, float backFwd, float halfW, float alpha)
            => FillTri(At(nose, 0), At(backFwd, -halfW), At(backFwd, halfW), Raylib.Fade(c, a * alpha));
        void Bar(float fwd, float halfLen, float thick, float alpha)    // a line across the facing (perp bar)
            => Raylib.DrawLineEx(At(fwd, -halfLen), At(fwd, halfLen), thick * s, Raylib.Fade(c, a * alpha));
        void Barrel(float from, float to, float thick) // a line along the facing (a gun barrel)
            => Raylib.DrawLineEx(At(from, 0), At(to, 0), thick * s, col);
        // RESONANCE V3 — TOPOLOGY, not width. GRUNT/SCOUT/HUNTER were the same wedge at 6.5 /
        // 4.5 / 4.0 half-width: two pixels apart at play distance, which is no difference at
        // all. They now differ in what the shape IS — filled / hollow / not-a-body-at-all.
        void WedgeOutline(float nose, float backFwd, float halfW, float thick, float alpha)
        {
            var v0 = At(nose, 0); var v1 = At(backFwd, -halfW); var v2 = At(backFwd, halfW);
            var cc = Raylib.Fade(c, a * alpha);
            Raylib.DrawLineEx(v0, v1, thick * s, cc);
            Raylib.DrawLineEx(v1, v2, thick * s, cc);
            Raylib.DrawLineEx(v2, v0, thick * s, cc);
        }
        void Chevron(float apexFwd, float halfW, float depth, float thick, float alpha)
        {
            var cc = Raylib.Fade(c, a * alpha);
            Raylib.DrawLineEx(At(apexFwd - depth, -halfW), At(apexFwd, 0), thick * s, cc);
            Raylib.DrawLineEx(At(apexFwd - depth,  halfW), At(apexFwd, 0), thick * s, cc);
        }

        switch (u.Cls)
        {
            // ---------------- players ----------------
            case "ASSAULT":            // aggressive forward wedge + a shouldered rifle. V3: the
                                       // shoulder bar is what separates it from the enemy GRUNT
                                       // wedge at a squint (the closed team ring does the rest).
                Wedge(9f, -5f, 7f, 1f);
                Barrel(2f, 12f, 2.2f);                       // a short rifle barrel out the nose
                Bar(-3.5f, 6.5f, 2.2f, 0.95f);               // the stock across the shoulders
                break;
            case "RANGER":             // a slim forward dart (fast flanker) + a blade tick
                Wedge(9f, -3f, 4.5f, 1f);
                Raylib.DrawLineEx(At(-1f, 4.5f), At(6f, 1.5f), 2f * s, col);   // angled blade
                break;
            case "SHARPSHOOTER":       // a compact body + a LONG barrel line (marksman)
                Raylib.DrawCircleV(At(-2f, 0), 4f * s, col);
                Barrel(-2f, 16f, 2.2f);
                Raylib.DrawCircleV(At(16f, 0), 1.8f * s, col);   // muzzle bead
                break;
            case "GUNNER":             // a WIDE bipod stance: a heavy cross-bar + two splayed legs
                Bar(3f, 9f, 3.2f, 1f);                       // the weapon, held broad
                Raylib.DrawLineEx(At(3f, -7f), At(-4f, -10f), 2f * s, col);  // left leg
                Raylib.DrawLineEx(At(3f,  7f), At(-4f,  10f), 2f * s, col);  // right leg
                Barrel(3f, 12f, 2.4f);
                break;
            case "CORPSMAN":           // a rounded medic body (the white cross is drawn separately)
                Raylib.DrawCircleV(p, 5.5f * s, col);
                break;

            // ---------------- enemies ----------------
            case "GRUNT":              // V3 topology: a SOLID filled wedge, nothing else. The
                                       // plain slab of a shape is the baseline the other two
                                       // enemy line troops are read against.
                Wedge(8.5f, -5f, 7f, 1f);
                break;
            case "SCOUT":              // V3 topology: a HOLLOW wedge — same outline, no mass.
                                       // "light, sees you, isn't a wall" reads from the void.
                WedgeOutline(9f, -4.5f, 6.5f, 1.9f, 1f);
                Raylib.DrawCircleV(At(-1f, 0), 1.7f * s, col);   // a lone sensor pip inside
                break;
            case "BRUISER":            // a bulky wide hexagon (tanky LMG)
                Raylib.DrawPoly(p, 6, 8.5f * s, MathF.Atan2(fdir.Y, fdir.X) * 180f / MathF.PI, col);
                Barrel(2f, 12f, 3f);                         // a fat barrel
                break;
            case "SNIPER":             // compact body + long barrel (like the sharpshooter, foe-tinted)
                Raylib.DrawCircleV(At(-2f, 0), 4f * s, col);
                Barrel(-2f, 16f, 2.2f);
                Raylib.DrawCircleV(At(16f, 0), 1.8f * s, col);
                break;
            case "TURRET":             // an EMPLACED block base + a stubby swivel barrel (immobile nest)
                Raylib.DrawRectanglePro(new Rectangle(p.X, p.Y, 13f * s, 13f * s), new Vector2(6.5f * s, 6.5f * s), 0f, col);
                Barrel(2f, 13f, 3.4f);
                break;
            case "BERSERKER":          // a SPIKY crown — short spikes radiating (a frenzied rusher)
            {
                Raylib.DrawCircleV(p, 4.5f * s, col);
                for (int i = 0; i < 8; i++)
                {
                    float aa = i * (MathF.PI / 4f);
                    var d = new Vector2(MathF.Cos(aa), MathF.Sin(aa));
                    Raylib.DrawLineEx(p + d * (4.5f * s), p + d * (9.5f * s), 1.8f * s, col);
                }
                break;
            }
            case "ELITE":              // a bold 8-point star (the boss reads as a crown)
                Raylib.DrawPoly(p, 8, 9f * s, 0f, col);
                Raylib.DrawPolyLines(p, 4, 10f * s, 45f, col);
                break;
            case "MEDIC":              // a rounded body (the green cross is drawn separately)
                Raylib.DrawCircleV(p, 5.5f * s, col);
                break;
            case "DRONE":              // a hovering ROTOR: a small core + two rotor blades (an X)
                Raylib.DrawCircleV(p, 3.2f * s, col);
                Raylib.DrawLineEx(p + new Vector2(-8f, -8f) * s, p + new Vector2(8f, 8f) * s, 1.8f * s, col);
                Raylib.DrawLineEx(p + new Vector2(-8f,  8f) * s, p + new Vector2(8f, -8f) * s, 1.8f * s, col);
                Raylib.DrawCircleV(p + new Vector2(-8f, -8f) * s, 1.6f * s, col);
                Raylib.DrawCircleV(p + new Vector2( 8f, -8f) * s, 1.6f * s, col);
                Raylib.DrawCircleV(p + new Vector2(-8f,  8f) * s, 1.6f * s, col);
                Raylib.DrawCircleV(p + new Vector2( 8f,  8f) * s, 1.6f * s, col);
                break;
            case "SHIELD":             // a compact body biased BEHIND its arc (the arc is drawn separately)
                Raylib.DrawCircleV(At(-3f, 0), 5.5f * s, col);
                break;
            case "SAPPER":             // a sturdy square breacher body (the demo charge is drawn separately)
                Raylib.DrawRectanglePro(new Rectangle(p.X, p.Y, 11f * s, 11f * s), new Vector2(5.5f * s, 5.5f * s),
                                        MathF.Atan2(fdir.Y, fdir.X) * 180f / MathF.PI, col);
                break;
            case "HUNTER":             // V3 topology: TWIN CHEVRONS and no body at all — the
                                       // flanker reads as pure direction, not as a unit standing
                                       // there. Nothing else on the board is two nested V's.
                Chevron(10f, 6f, 6f, 2.4f, 1f);
                Chevron(4f, 6f, 6f, 2.2f, 0.8f);
                break;
            case "MORTAR":             // a stout body + a back-tilted tube (the lob arc is drawn separately)
                Raylib.DrawCircleV(At(-2f, 0), 5f * s, col);
                Raylib.DrawLineEx(At(-3f, 0), At(-3f, 0) - fdir * (10f * s) + new Vector2(0, -9f * s), 3f * s, col);  // tube angled up-back
                break;
            case "SPOTTER":            // a SENSOR/DESIGNATOR: a small core + an antenna mast topped by a
                                       // forward-facing dish bracket (the scan rings are drawn separately).
                                       // Reads as "equipment, not a shooter" — distinct from the medic circle.
            {
                Raylib.DrawCircleV(At(-2f, 0), 4f * s, col);                       // compact core (sits back)
                var mastTop = At(-2f, 0) + new Vector2(0, -11f * s);              // antenna mast straight up
                Raylib.DrawLineEx(At(-2f, 0), mastTop, 1.8f * s, col);
                // a small parabolic dish bracket at the mast top, opening along the facing
                Raylib.DrawLineEx(mastTop, mastTop + fdir * (5f * s) + perp * (3.5f * s), 1.8f * s, col);
                Raylib.DrawLineEx(mastTop, mastTop + fdir * (5f * s) - perp * (3.5f * s), 1.8f * s, col);
                Raylib.DrawCircleV(mastTop, 1.6f * s, col);                       // dish hub
                break;
            }
            case "LANCER":             // a PHALANX trooper: a compact body behind a raised LANCE (a long
                                       // forward spear) + a short shoulder bar (the shield-wall shoulder).
                                       // Reads as "formation / polearm", distinct from the rifleman wedge.
                Raylib.DrawCircleV(At(-3f, 0), 4.5f * s, col);   // body sits back behind the lance
                Barrel(-3f, 15f, 2.4f);                          // the long lance reaching forward
                Raylib.DrawCircleV(At(15f, 0), 1.8f * s, col);   // the spear tip
                Bar(-3f, 6f, 2.4f, 0.9f);                        // a shoulder bar across the back (the wall edge)
                break;
            case "HOUND":              // a SWARM beast: a low lean body with TWIN forward fangs/prongs (a
                                       // predator's open maw), angrier + more angular than the HUNTER dart.
                Wedge(7f, -4f, 4f, 1f);                          // a small lean body wedge
                Raylib.DrawLineEx(At(7f, 0), At(12f, 3.5f), 2f * s, col);   // upper fang
                Raylib.DrawLineEx(At(7f, 0), At(12f, -3.5f), 2f * s, col);  // lower fang
                break;
            case "STRIKER":            // a LEAPER (WRAITH): a slim forward dart with two BACKWARD motion-
                                       // streaks (a blur of speed), so it reads as "fast repositioner",
                                       // distinct from the HUNTER dart (plain) and HOUND (fanged maw).
                Wedge(9f, -3f, 3.5f, 1f);                        // a sharp forward dart body
                Raylib.DrawLineEx(At(-3f,  2.5f), At(-10f,  4.5f), 1.6f * s, Raylib.Fade(c, a * 0.8f));  // trailing streak
                Raylib.DrawLineEx(At(-3f, -2.5f), At(-10f, -4.5f), 1.6f * s, Raylib.Fade(c, a * 0.8f));  // trailing streak
                Raylib.DrawLineEx(At(-3f,  0f),   At( -8f,  0f),   1.4f * s, Raylib.Fade(c, a * 0.5f));  // faint center wake
                break;
            case "SCREENER":           // a ZONER (HAZE): a compact CANISTER body + a small forward EMITTER
                                       // nozzle venting a puff of three haze dots — reads as "smoke/gas
                                       // dispenser", distinct from the SPOTTER's antenna + the MEDIC circle.
                Raylib.DrawRectanglePro(new Rectangle(p.X, p.Y, 8f * s, 10f * s), new Vector2(4f * s, 5f * s),
                                        MathF.Atan2(fdir.Y, fdir.X) * 180f / MathF.PI, col);   // upright canister
                Raylib.DrawLineEx(At(3f, 0), At(7f, 0), 2.2f * s, col);                        // emitter nozzle
                Raylib.DrawCircleV(At(9.5f,  0.5f), 2.0f * s, Raylib.Fade(c, a * 0.55f));      // venting haze puff
                Raylib.DrawCircleV(At(11.5f, 2.5f), 1.6f * s, Raylib.Fade(c, a * 0.40f));
                Raylib.DrawCircleV(At(11.5f, -2f),  1.4f * s, Raylib.Fade(c, a * 0.30f));
                break;
            case "BOMBARD":            // a STOUT howitzer: a heavy squat body + a short fat tube angled
                                       // up-forward (artillery), distinct from the MORTAR's thin back-tube.
                                       // The pulsing charging core is drawn separately while ChargeTurns>0.
            {
                Raylib.DrawRectanglePro(new Rectangle(p.X, p.Y, 13f * s, 9f * s), new Vector2(6.5f * s, 4.5f * s),
                                        MathF.Atan2(fdir.Y, fdir.X) * 180f / MathF.PI, col);   // squat carriage
                // a short fat muzzle, tilted up (artillery elevation): along facing but lifted
                var muzBase = At(2f, 0);
                var muzTip = At(8f, 0) + new Vector2(0, -7f * s);
                Raylib.DrawLineEx(muzBase, muzTip, 4f * s, col);
                Raylib.DrawCircleV(muzTip, 2.2f * s, col);                                      // muzzle mouth
                break;
            }
            case "WARBRINGER":         // a STANDARD-BEARER (SIGNIFER, W8): a compact body gripping a
                                       // tall banner pole flying a triangular pennant — reads as
                                       // "carries the standard", nothing like the SPOTTER's dish mast.
            {
                Raylib.DrawCircleV(At(-2f, 0), 4.5f * s, col);                    // bearer body
                var pole = At(-2f, 0);
                var poleTop = pole + new Vector2(0, -13f * s);
                Raylib.DrawLineEx(pole, poleTop, 2f * s, col);                    // the standard pole
                FillTri(poleTop, poleTop + new Vector2(9f * s, 2.5f * s),
                        poleTop + new Vector2(0, 5f * s), col);                   // the pennant
                Raylib.DrawCircleV(poleTop, 1.7f * s, col);                       // finial
                break;
            }
            case "CUSTODIAN":          // an OBJECTIVE KEEPER (SEXTON, W8): a PADLOCK — squat lock
                                       // body under a shackle arc, keyhole punched out — reads as
                                       // "re-locks your progress" at a glance (shape-only meaning).
            {
                Raylib.DrawRectanglePro(new Rectangle(p.X, p.Y + 2.5f * s, 11f * s, 8f * s),
                                        new Vector2(5.5f * s, 4f * s), 0f, col);  // lock body
                Raylib.DrawRing(p + new Vector2(0, -1.5f * s), 3f * s, 5f * s, 180f, 360f, 12, col); // shackle
                Raylib.DrawCircleV(p + new Vector2(0, 2.5f * s), 1.6f * s,
                                   Raylib.Fade(Pal.RGBA(8, 10, 14), a));          // keyhole
                break;
            }
            case "PIKEMAN":            // a LANE-HOLDER (SARISSA, FUL-8): a squat braced body under a LONG
                                       // pike set diagonally up the lane, with a crossbar (lugs) near the
                                       // base — at squint: "a line pointing down a lane". Distinct from
                                       // the LANCER's level spear + shoulder bar (its pike is RAISED).
            {
                Raylib.DrawRectanglePro(new Rectangle(p.X, p.Y, 10f * s, 7f * s), new Vector2(5f * s, 3.5f * s),
                                        MathF.Atan2(fdir.Y, fdir.X) * 180f / MathF.PI, col);   // squat planted body
                var butt = At(-4f, 0);
                var tip  = At(13f, 0) + new Vector2(0, -8f * s);   // the pike, angled up-forward
                Raylib.DrawLineEx(butt, tip, 2.2f * s, col);
                Raylib.DrawCircleV(tip, 1.8f * s, col);            // pike head
                var pdir  = Vector2.Normalize(tip - butt);
                var pperp = new Vector2(-pdir.Y, pdir.X);
                var lug   = butt + pdir * (9f * s);                // crossbar lugs across the shaft
                Raylib.DrawLineEx(lug + pperp * (3.5f * s), lug - pperp * (3.5f * s), 2f * s, col);
                break;
            }
            default:                   // fallback: a neutral pentagon
                Raylib.DrawPoly(p, 5, 7.5f * s, 0f, col);
                break;
        }
    }

    /// CODEX (W6) preview glyph: draw a class/archetype silhouette in isolation (bestiary / class
    /// cards) — presentation only, reuses the exact same DrawSilhouette shapes the board uses so the
    /// codex art can never drift from the in-game art. `cls` is the archetype string (e.g. "SNIPER"),
    /// `ang` the facing in radians (default east). No Unit/board state is touched.
    // W12 review: one cached stub instead of a fresh Unit (+6 backing Lists) per call — the glyph
    // now runs per-frame in the roster chips (x6), so the allocation was hot-path. DrawSilhouette
    // reads ONLY u.Cls, and rendering is single-threaded, so per-call reassignment is safe.
    static readonly Unit _codexGlyphStub = new Unit();
    /// The five player archetypes. Used only to decide which CHASSIS a codex glyph wears —
    /// board-side the same question is answered by Unit.Team.
    static readonly string[] PlayerClasses = { "ASSAULT", "RANGER", "SHARPSHOOTER", "GUNNER", "CORPSMAN" };
    static bool IsPlayerClass(string cls)
    {
        for (int i = 0; i < PlayerClasses.Length; i++) if (PlayerClasses[i] == cls) return true;
        return false;
    }
    public static void DrawCodexGlyph(string cls, Vector2 p, Color c, float scale, float ang = 0f)
    {
        // V3: the board now says TEAM with a chassis ring (closed+doubled friendly / broken
        // hostile), so the field manual has to wear the same ring or the two drift apart —
        // which is the exact bug the HUNTER chevrons had. Only the LARGE presentation glyphs
        // (bestiary cards, class cards, offer cards) get it: the tiny 0.8-0.95 row glyphs sit
        // in 26px rows next to their own label and a ring there would just be clutter.
        if (scale >= 1.2f)
        {
            float r = 13f * scale;
            if (IsPlayerClass(cls))
            {
                Raylib.DrawRing(p, r - 1.8f, r + 0.6f, 0, 360, 48, Raylib.Fade(c, 0.85f));
                Raylib.DrawRing(p, r + 2.8f, r + 3.9f, 0, 360, 48, Raylib.Fade(c, 0.45f));
            }
            else
            {
                for (int k = 0; k < 3; k++)
                    Raylib.DrawRing(p, r - 1.8f, r + 0.6f, k * 120f + 16f, k * 120f + 104f, 18,
                                    Raylib.Fade(c, 0.85f));
            }
        }
        _codexGlyphStub.Cls = cls;
        DrawSilhouette(_codexGlyphStub, p, c, 1f, scale, ang);
    }

    // A filled triangle that is robust to vertex winding: Raylib's DrawTriangle backface-culls by
    // winding order, so we compute the signed area and swap two verts if needed. Lets the oriented
    // silhouette wedges fill correctly no matter which way a unit is facing.
    static void FillTri(Vector2 a, Vector2 b, Vector2 cc, Color col)
    {
        float area = (b.X - a.X) * (cc.Y - a.Y) - (cc.X - a.X) * (b.Y - a.Y);
        if (area < 0f) Raylib.DrawTriangle(a, b, cc, col);
        else           Raylib.DrawTriangle(a, cc, b, col);
    }

    // combat status effects (3.5): stacked chips below the figure — W5: dropped to clear the
    // bigger body. SIGNAL W3: decision-critical codes grew 10 -> 13px and sit on a dark pill
    // backing (with a faint status-coloured rim) so BRN/BLD/STN/DAZ read at play distance over
    // any biome floor or overlay wash; the chip row centres under the figure.
    /// P46 — `anchor` is the unit's projected screen position.
    public static void DrawUnitStatusChips(Game g, Unit u, Vector2? anchor)
    {
        // W2: a DRY hostile earns a chip in this row. It lives HERE and not in DrawUnitBadges because this
        // is the LATE, opaque pass — the pass that exists precisely so a chip is never buried under
        // an adjacent body — and the wave's first attempt hand-rolled its own pill below the body,
        // straight into the p.Y+24..+42 band this function owns and paints over. Empty magazine is
        // the one ammo state that changes what the player should do, so it gets the durable slot.
        bool dry = ShowEnemyAmmo(u) && u.Ammo <= 0;
        if (!u.Alive || (u.Statuses.Count == 0 && !u.Downed && !dry)) return;
        float hlift = g.Grid.IsHigh(u.X, u.Y) ? ElevLift : 0f;
        bool drone = u.Team == Team.Enemy && u.Cls == "DRONE";
        float hover = drone ? 11f + MathF.Sin((float)Now() * 3f + u.Bob) * 2f : 0f;
        float bob = MathF.Sin((float)Now() * 2.2f + u.Bob) * 1.6f;
        Vector2 p = anchor ?? (u.Pos - new Vector2(0, hlift) + new Vector2(0, bob - hover) + u.Recoil);
        const float chipH = 18f;
        // FUL-7: the DOWN countdown pill leads the row — red "DOWN 3/2/1" while the timer runs,
        // amber "STABLE" once frozen (Pal.Foe/Pal.Suspect: both palette-safe; the glyph carries
        // the state without hue per DESIGN 3.H — a falling chevron vs a level bar). Review F4:
        // with NO soldier left standing the freeze fails (the orphan tick runs even stabilized)
        // — the pill shows that countdown too, never a lying steady "STABLE".
        bool downAnyUp = u.Downed && g.Players.Any(q => q.Alive && !q.Downed && !q.IsVip);
        string downCode = u.Downed
            ? (u.Stabilized ? (downAnyUp ? "STABLE" : $"STABLE {u.DownedTurns}") : $"DOWN {u.DownedTurns}")
            : null;
        Color downCol = u.Stabilized ? Pal.Suspect : Pal.Foe;
        float rowW = 0f;
        if (dry)
            rowW += 17f + Cfg.Measure("DRY", 13, 1f).X + 8f + 3f;
        if (downCode != null)
            rowW += 17f + Cfg.Measure(downCode, 13, 1f).X + 8f + 3f;
        foreach (var s in u.Statuses)
            if (s.Turns > 0)
                rowW += 17f + Cfg.Measure(StatusDef.Code(s.Kind), 13, 1f).X + 8f + 3f;
        if (rowW <= 0f) return;
        float cxs = p.X - (rowW - 3f) / 2f;
        float cys = p.Y + 24f;
        if (dry)
        {
            // amber, in the chip idiom, with an EMPTY-MAGAZINE glyph so the state reads by shape as
            // well as by the word (DESIGN.md 3.H — the coded-state rule the status glyphs follow).
            float twD = Cfg.Measure("DRY", 13, 1f).X;
            float wD = 17f + twD + 8f;
            Raylib.DrawRectangleRounded(new Rectangle(cxs - 1f, cys - 1f, wD + 2f, chipH + 2f),
                                        0.5f, 6, Raylib.Fade(Pal.Suspect, 0.40f));
            Raylib.DrawRectangleRounded(new Rectangle(cxs, cys, wD, chipH), 0.5f, 6, Pal.RGBA(9, 13, 18, 216));
            float mx = cxs + 9f, my = cys + chipH * 0.5f;
            Raylib.DrawRectangleLinesEx(new Rectangle(mx - 3f, my - 5f, 6f, 10f), 1.5f, Pal.Suspect);
            Cfg.Text("DRY", new Vector2((int)(cxs + 17f), (int)(cys + 2f)), 13, 1f, Pal.Suspect);
            cxs += wD + 3f;
        }
        if (downCode != null)
        {
            float tw0 = Cfg.Measure(downCode, 13, 1f).X;
            float w0 = 17f + tw0 + 8f;
            Raylib.DrawRectangleRounded(new Rectangle(cxs - 1f, cys - 1f, w0 + 2f, chipH + 2f),
                                        0.5f, 6, Raylib.Fade(downCol, 0.55f));
            Raylib.DrawRectangleRounded(new Rectangle(cxs, cys, w0, chipH), 0.5f, 6, Pal.RGBA(9, 13, 18, 216));
            float gx = cxs + 9f, gy = cys + chipH * 0.5f;
            if (u.Stabilized)
            {   // level bar = the bleeding stopped, state held
                Raylib.DrawLineEx(new Vector2(gx - 4f, gy), new Vector2(gx + 4f, gy), 2f, downCol);
                Raylib.DrawLineEx(new Vector2(gx - 1f, gy - 3f), new Vector2(gx + 1f, gy - 3f), 2f, downCol);
            }
            else
            {   // falling chevron = going down, clock running
                Raylib.DrawLineEx(new Vector2(gx - 4f, gy - 3f), new Vector2(gx, gy + 3f), 2f, downCol);
                Raylib.DrawLineEx(new Vector2(gx + 4f, gy - 3f), new Vector2(gx, gy + 3f), 2f, downCol);
            }
            Cfg.Text(downCode, new Vector2((int)(cxs + 17f), (int)(cys + 2f)), 13, 1f, downCol);
            cxs += w0 + 3f;
        }
        foreach (var s in u.Statuses)
        {
            if (s.Turns <= 0) continue;
            Color sc = s.Kind switch
            {
                StatusKind.Burning => Pal.RGBA(255, 140, 40),
                StatusKind.Bleed => Pal.RGBA(210, 50, 50),
                StatusKind.Stun => Pal.RGBA(225, 205, 95),
                _ => Pal.RGBA(150, 120, 220),       // Disoriented
            };
            string code = StatusDef.Code(s.Kind);
            float tw = Cfg.Measure(code, 13, 1f).X;
            float w = 17f + tw + 8f;
            // faint coloured rim = a slightly larger rounded rect UNDER the dark pill
            // (DrawRectangleRoundedLines is version-volatile — never use it)
            Raylib.DrawRectangleRounded(new Rectangle(cxs - 1f, cys - 1f, w + 2f, chipH + 2f),
                                        0.5f, 6, Raylib.Fade(sc, 0.40f));
            Raylib.DrawRectangleRounded(new Rectangle(cxs, cys, w, chipH), 0.5f, 6, Pal.RGBA(9, 13, 18, 216));
            // 5.5: the shape glyph so the effect reads without relying on hue or the code text
            DrawStatusGlyph(s.Kind, cxs + 9f, cys + chipH * 0.5f, sc);
            Cfg.Text(code, new Vector2((int)(cxs + 17f), (int)(cys + 2f)), 13, 1f, sc);
            cxs += w + 3f;
        }
    }

    /// P46 — a unit's own state, drawn around a screen ANCHOR: HP pips, the overwatch/brace badge,
    /// the hunker mark, enemy ammo pips, the stance/suppression/rout/wavering tags, the elite name
    /// and the VIP diamond. `View3D` passes the unit projected into
    /// screen space.
    ///
    /// It does NOT include the status CHIP row — that is a deliberately LATE, opaque pass over all
    /// figures (`DrawUnitStatusChips`), because a chip pill buried under a vertically adjacent body
    /// is decision-critical state lost.
    public static void DrawUnitBadges(Game g, Unit u, Vector2 p, bool elite, bool vip)
    {
        // hp pips
        // FUL-7: the HP bar hides while DOWNED — a 0-HP bar under a countdown pill would lie
        // twice (the pill row below owns the read: DOWN n / STABLE).
        if (!u.Downed) DrawHpPips(u, p);

        // status icons — W5: lifted to clear the enlarged (24px) body + the raised HP pips.
        float ix = p.X - 10, iy = p.Y - 35;
        if (u.OnOverwatch)
        {
            // UNDERTOW W2 — a BRACED watcher reads distinctly (green "BRC") from a lethal watch (accent "OW"):
            // it disrupts rather than kills, so its badge shouldn't imply a kill-lane.
            Color owc = u.OwBrace ? Pal.Good : Pal.Accent;
            Raylib.DrawCircle((int)p.X, (int)(p.Y - 34), 6f, Raylib.Fade(owc, 0.25f));
            Cfg.Text(u.OwBrace ? "BRC" : "OW", new Vector2((int)(p.X - (u.OwBrace ? 11 : 9)), (int)(p.Y - 39)), 10, 1f, owc);
        }
        if (u.Hunkered)
            Raylib.DrawPoly(new Vector2(p.X, p.Y - 35), 4, 6f, 45f, Pal.Good);
        // W2 THE OPPONENT ACTS — the enemy AMMO read. Running a hostile dry is a real tempo window
        // (it spends its next action changing the mag instead of shooting), so it has to be BAITABLE
        // rather than invisible: enemy ammo appeared nowhere in Hud.cs or Renderer.cs before this
        // wave. The COUNT is a thin pip row tucked directly under the HP pips, in the only free band
        // on the token (see ShowEnemyAmmo); the DRY state itself is a chip in DrawUnitStatusChips,
        // because that is the late, opaque pass and the first version of this — a hand-rolled pill
        // below the body — was silently overpainted by the chip row on any hostile carrying a status
        // effect. Gated on Game.AiIdleFix: docs/DESIGN.md §5.1 makes the reload verb and its read ONE
        // decision, so the dial must revert both or the claim is false.
        if (ShowEnemyAmmo(u)) DrawEnemyAmmoPips(u, p);

        // active ability stance tag (friendly) / suppression tag (enemy) — pushed out past the wider body
        if (u.RunGun) Cfg.Text("R&G", new Vector2((int)(p.X + 18), (int)(p.Y - 34)), 11, 1f, Pal.Accent);
        else if (u.Blitz) Cfg.Text("BLZ", new Vector2((int)(p.X + 18), (int)(p.Y - 34)), 11, 1f, Pal.Accent);
        else if (u.Steady) Cfg.Text("AIM", new Vector2((int)(p.X + 18), (int)(p.Y - 34)), 11, 1f, Pal.Good);
        if (u.Team == Team.Enemy && u.Suppress > 0)
            Cfg.Text("SUPP", new Vector2((int)(p.X + 17), (int)(p.Y - 34)), 11, 1f, Pal.Foe);
        // UNDERTOW W3 — a ROUTED (broken) enemy reads clearly: it's fleeing + shooting wild, so the
        // player knows this threat is temporarily neutralized (the earned comeback beat).
        if (u.Team == Team.Enemy && u.Routed > 0)
            Cfg.Text("ROUT", new Vector2((int)(p.X + 17), (int)(p.Y - 34)), 11, 1f, Pal.Good);
        // SIGNAL W8 — WAVERING: this pod is ONE KILL from breaking (Game.PodWavering — banner-held
        // members are excluded so the mark never lies). Amber "WVR" + a jagged CRACK glyph on the
        // figure's left (mutually exclusive with ROUT by definition; shape carries the meaning
        // without hue per DESIGN.md 3.H, same doctrine as DrawStatusGlyph). The comeback lever,
        // telegraphed: the player can PLAN the breaking kill instead of being surprised by it.
        else if (u.Team == Team.Enemy && g.PodWavering(u))
        {
            Cfg.Text("WVR", new Vector2((int)(p.X - 39), (int)(p.Y - 39)), 11, 1f, Pal.Suspect);
            DrawCrackGlyph(new Vector2(p.X - 46f, p.Y - 33f), Pal.Suspect);
        }

        // combat status effects: drawn in DrawUnitStatusChips as a LATE pass over all figures
        // (SIGNAL W3 review) — an opaque chip pill must never be buried under an adjacent body.

        // elite boss name / rage tag (uses the unit's actual name so mid-bosses read right).
        // W5: a FRENZIED (second rage tier) breaker outranks the plain ENRAGED tag.
        if (elite)
        {
            string tag = u.Frenzied ? u.Name + " FRENZIED" : (u.Enraged ? u.Name + " ENRAGED" : u.Name);
            Cfg.Text(tag, new Vector2((int)(p.X - (int)Cfg.Measure(tag, 11, 1f).X / 2), (int)(p.Y - 42)), 11, 1f, Pal.Elite);
        }

        // VIP / captive marker: diamond + tag above the asset
        if (vip)
        {
            bool caged = g.CaptiveLocked && u == g.Vip;
            Color vc = caged ? Pal.RGBA(180, 184, 194) : Pal.VipGold;
            Raylib.DrawPoly(new Vector2(p.X, p.Y - 39), 4, 5.5f, 45f, vc);
            Raylib.DrawPolyLinesEx(new Vector2(p.X, p.Y - 39), 4, 5.5f, 45f, 1.5f, Pal.Txt);
            string vtag = caged ? "CAPTIVE" : (u.Name == "CAPTIVE" ? "FREED" : "VIP");
            Cfg.Text(vtag, new Vector2((int)(p.X - (int)Cfg.Measure(vtag, 12, 1f).X / 2), (int)(p.Y - 53)), 12, 1f, vc);
            if (caged)   // cage bars over the figure
                for (int i = -1; i <= 1; i++)
                    Raylib.DrawLineEx(new Vector2(p.X + i * 6, p.Y - 12), new Vector2(p.X + i * 6, p.Y + 12),
                                      1.5f, Raylib.Fade(Pal.Txt, 0.6f));
        }
    }

    /// W2: is the enemy AMMO read live for this unit? Hostiles only, real magazine, already in
    /// CONTACT (a dormant "?" pod must give nothing away), not a corpse — and only while
    /// `Game.AiIdleFix` is on, because docs/DESIGN.md §5.1 binds the read and the reload verb into a
    /// single decision: with the dial off hostiles never reload, and a permanent DRY badge would
    /// then advertise a state the player can do nothing with.
    public static bool ShowEnemyAmmo(Unit u)
        => Game.AiIdleFix && u != null && u.Team == Team.Enemy && u.Weapon != null
           && u.Weapon.Clip > 0 && u.Alert == AlertLevel.Alert && !u.Downed;

    /// W2: the hostile's remaining rounds, as a thin pip row in the 4px band between the HP pips
    /// (which end at p.Y-26) and the top of the 24px body disc — HP above, ammo below, the same
    /// stacking the player's own bottom bar uses. This band is the ONLY space on the token that
    /// nothing else paints: below the body is `DrawUnitStatusChips`, which owns p.Y+24..+42 and
    /// paints LATE (the first version of this row sat at p.Y+29 and was entirely inside that band),
    /// and everything above p.Y-28 belongs to the overwatch badge, the hunker diamond and the
    /// elite/VIP tags. Deliberately small — a supporting read, not a second HP bar. The ACTIONABLE
    /// state (empty) is not here at all; it is the DRY chip, which cannot be overpainted.
    static void DrawEnemyAmmoPips(Unit u, Vector2 p)
    {
        int clip = Math.Min(u.Weapon.Clip, 8);                    // a deep mag caps the row's width
        int have = Math.Min(Math.Max(u.Ammo, 0), clip);
        float totalW = clip * 5f - 2f;
        float sx = p.X - totalW / 2f;
        for (int i = 0; i < clip; i++)
            Raylib.DrawRectangle((int)(sx + i * 5f), (int)(p.Y - 25f), 3, 3,
                                 i < have ? Raylib.Fade(Pal.Foe, 0.95f) : Pal.RGBA(96, 106, 122));
    }

    static void DrawHpPips(Unit u, Vector2 p)
    {
        int max = u.MaxHp;
        int per = max > 10 ? 2 : 1; // group hp if large
        int segs = (int)MathF.Ceiling(max / (float)per);
        float totalW = segs * 6f - 2f;
        float sx = p.X - totalW / 2f;
        float y = p.Y - 30f;   // W5: lifted to clear the enlarged (24px) body disc
        for (int i = 0; i < segs; i++)
        {
            int hpAtSeg = (i + 1) * per;
            bool full = u.Hp >= hpAtSeg;
            bool partial = !full && u.Hp > i * per;
            Color c = full || partial
                ? (u.Team == Team.Player ? Pal.Good : Pal.Foe)
                : Pal.RGBA(40, 48, 60);
            Raylib.DrawRectangle((int)(sx + i * 6f), (int)y, 4, 4, c);
        }
    }

    static void DrawGrenade(Game g)
    {
        if (!g.GrenadeMode || g.Selected == null) return;
        var origin = g.Selected.Pos;

        // throw-range ring
        Raylib.DrawCircleLines((int)origin.X, (int)origin.Y, Game.GrenadeRange * Cfg.Tile,
                               Raylib.Fade(Pal.Accent, 0.35f));

        if (!g.HoverValid) return;
        Color col = g.GrenValid ? Pal.Accent : Pal.TxtDim;

        // blast preview (Chebyshev radius 1)
        for (int x = g.GrenTx - GrenadeAnim.Radius; x <= g.GrenTx + GrenadeAnim.Radius; x++)
            for (int y = g.GrenTy - GrenadeAnim.Radius; y <= g.GrenTy + GrenadeAnim.Radius; y++)
            {
                if (!g.Grid.InBounds(x, y)) continue;
                Raylib.DrawRectangleRec(Util.TileRect(x, y), Raylib.Fade(col, 0.22f));
            }

        var target = Util.TileCenter(g.GrenTx, g.GrenTy);
        // arc preview
        if (g.GrenValid)
        {
            Vector2 prev = origin;
            for (int i = 1; i <= 12; i++)
            {
                float k = i / 12f;
                var p = Vector2.Lerp(origin, target, k);
                p.Y -= MathF.Sin(k * MathF.PI) * 60f;
                Raylib.DrawLineEx(prev, p, 2f, Raylib.Fade(Pal.Accent, 0.5f));
                prev = p;
            }
        }
        Raylib.DrawCircleLines((int)target.X, (int)target.Y, 14, col);
        Raylib.DrawCircleLines((int)target.X, (int)target.Y, 4, col);
    }

    // Smoke clouds: a drifting translucent haze drawn over the board (and units).
    static void DrawSmoke(Game g)
    {
        float t = (float)Now();
        for (int x = 0; x < g.Grid.W; x++)
            for (int y = 0; y < g.Grid.H; y++)
            {
                if (g.Grid.Smoke[x, y] <= 0) continue;
                var c = Util.TileCenter(x, y);
                // a couple of offset puffs per tile, gently drifting, fading as it expires
                float life = Util.Clamp(g.Grid.Smoke[x, y] / (float)SmokeAnim.Turns, 0.35f, 1f);
                float a = 0.55f * life;
                float drift = MathF.Sin(t * 0.8f + (x * 3 + y)) * 3f;
                Raylib.DrawCircleV(c + new Vector2(drift, -2), Cfg.Tile * 0.62f, Raylib.Fade(Pal.RGBA(176, 184, 194), a));
                Raylib.DrawCircleV(c + new Vector2(-drift, 4), Cfg.Tile * 0.5f, Raylib.Fade(Pal.RGBA(150, 158, 168), a * 0.9f));
            }
    }

    // Utility-item targeting preview: range ring + a per-kind footprint.
    static void DrawItem(Game g)
    {
        if (!g.ItemMode || g.Selected == null) return;
        var origin = g.Selected.Pos;
        var kind = g.Selected.Item;
        Raylib.DrawCircleLines((int)origin.X, (int)origin.Y, Game.ItemRange * Cfg.Tile, Raylib.Fade(Pal.Friend, 0.35f));
        if (!g.HoverValid) return;
        Color col = g.ItemValid ? Pal.Friend : Pal.TxtDim;

        if (kind == ItemKind.Barricade)
        {
            Raylib.DrawRectangleRec(Util.TileRect(g.ItemTx, g.ItemTy), Raylib.Fade(col, 0.3f));
            Raylib.DrawRectangleLinesEx(Util.TileRect(g.ItemTx, g.ItemTy), 2f, col);
        }
        else  // smoke / flash: 3x3 blast footprint
        {
            int rad = SmokeAnim.Radius;
            for (int x = g.ItemTx - rad; x <= g.ItemTx + rad; x++)
                for (int y = g.ItemTy - rad; y <= g.ItemTy + rad; y++)
                    if (g.Grid.InBounds(x, y))
                        Raylib.DrawRectangleRec(Util.TileRect(x, y), Raylib.Fade(col, 0.2f));
            var tc = Util.TileCenter(g.ItemTx, g.ItemTy);
            Raylib.DrawCircleLines((int)tc.X, (int)tc.Y, 14, col);
        }
    }

    // SHOVE targeting preview: ring every shovable adjacent enemy, and for the hovered valid
    // target draw the push direction + destination (or a collision indicator if it's blocked).
    static void DrawShove(Game g)
    {
        if (!g.ShoveMode || g.Selected == null) return;
        var u = g.Selected;
        float t = (float)Now();

        // ring all valid (adjacent, alive) enemy targets so the player sees what's shovable.
        foreach (var e in g.Enemies)
        {
            if (!e.Alive || Util.ChebyDist(u.X, u.Y, e.X, e.Y) > 1) continue;
            float pulse = 20f + MathF.Sin(t * 6f) * 2.5f;
            Raylib.DrawCircleLines((int)e.Pos.X, (int)e.Pos.Y, pulse, Raylib.Fade(Pal.Friend, 0.7f));
        }

        var tgt = g.ShoveTarget;
        if (tgt == null || !g.ShoveValid) return;

        int dx = Util.Sign(tgt.X - u.X), dy = Util.Sign(tgt.Y - u.Y);
        int destX = tgt.X + dx, destY = tgt.Y + dy;
        bool clear = g.Grid.IsFloor(destX, destY) && !g.IsOccupiedByOther(destX, destY, tgt);

        var from = tgt.Pos;
        var arrowEnd = from + new Vector2(dx, dy) * (Cfg.Tile * (clear ? 0.95f : 0.55f));
        Color col = clear ? Pal.Friend : Pal.Foe;

        // push arrow from the target toward the destination
        Raylib.DrawLineEx(from, arrowEnd, 2.4f, Raylib.Fade(col, 0.9f));
        var perp = new Vector2(-dy, dx);
        Raylib.DrawLineEx(arrowEnd, arrowEnd - new Vector2(dx, dy) * 8f + perp * 6f, 2.2f, Raylib.Fade(col, 0.9f));
        Raylib.DrawLineEx(arrowEnd, arrowEnd - new Vector2(dx, dy) * 8f - perp * 6f, 2.2f, Raylib.Fade(col, 0.9f));

        if (clear)
        {
            // destination tile highlight
            Raylib.DrawRectangleRec(Util.TileRect(destX, destY), Raylib.Fade(Pal.Friend, 0.25f));
            Raylib.DrawRectangleLinesEx(Util.TileRect(destX, destY), 2f, Pal.Friend);
        }
        else
        {
            // collision indicator: a red burst marker where it would slam (off the target edge)
            var slam = from + new Vector2(dx, dy) * (Cfg.Tile * 0.55f);
            float r = 9f + MathF.Sin(t * 9f) * 2f;
            Raylib.DrawCircleLines((int)slam.X, (int)slam.Y, r, Pal.Foe);
            // a small "X" to read as "blocked / impact"
            Raylib.DrawLineEx(slam + new Vector2(-5, -5), slam + new Vector2(5, 5), 2f, Pal.Foe);
            Raylib.DrawLineEx(slam + new Vector2(-5, 5), slam + new Vector2(5, -5), 2f, Pal.Foe);
        }
    }

    // Always-on MARK indicator: a rotating diamond reticle + "MARKED" tag over every designated
    // foe, so the squad-wide focus-fire target reads on the board (not just in the tooltip). Drawn
    // for every marked enemy regardless of mode, since the mark persists through the enemy turn.
    static void DrawMarkIndicators(Game g)
    {
        float t = (float)Now();
        foreach (var e in g.Enemies)
        {
            if (!e.Alive || !e.Marked || !Vision.Shows(e)) continue;
            var c = e.Pos;
            float ang = t * 70f;
            float r = 26f + MathF.Sin(t * 5f) * 2.5f;
            // a spinning open diamond reticle (focus-fire target)
            for (int k = 0; k < 4; k++)
            {
                float a0 = ang + k * 90f;
                var p0 = c + AngVec(a0) * r;
                var p1 = c + AngVec(a0 + 90f) * r;
                Raylib.DrawLineEx(p0, p1, 2.2f, Raylib.Fade(Pal.Foe, 0.9f));
            }
            // four corner ticks
            for (int k = 0; k < 4; k++)
            {
                float a0 = k * 90f + 45f;
                var pa = c + AngVec(a0) * (r - 5f);
                var pb = c + AngVec(a0) * (r + 5f);
                Raylib.DrawLineEx(pa, pb, 2f, Raylib.Fade(Pal.Foe, 0.85f));
            }
            Cfg.Text("MARKED", new Vector2(c.X - 22, c.Y - r - 16), 12, 1f, Pal.Foe);
        }
    }

    static Vector2 AngVec(float deg) { float r = deg * MathF.PI / 180f; return new Vector2(MathF.Cos(r), MathF.Sin(r)); }

    // MARK targeting preview: while the sharpshooter is in MarkMode, ring every legal target and
    // draw a designator line from the soldier to the hovered foe (green=valid, dim=invalid).
    static void DrawMark(Game g)
    {
        if (!g.MarkMode || g.Selected == null) return;
        var u = g.Selected;
        float t = (float)Now();
        foreach (var e in g.Enemies)
        {
            if (!e.Alive || e.Marked || !Vision.Shows(e)) continue;
            if (!g.Grid.HasLineOfSight(u.X, u.Y, e.X, e.Y)) continue;
            float pulse = 22f + MathF.Sin(t * 6f) * 2.5f;
            Raylib.DrawCircleLines((int)e.Pos.X, (int)e.Pos.Y, pulse, Raylib.Fade(Pal.Good, 0.6f));
        }
        var tgt = g.MarkTarget;
        if (tgt == null) return;
        Color col = g.MarkValid ? Pal.Good : Pal.TxtDim;
        Raylib.DrawLineEx(u.Pos, tgt.Pos, 1.8f, Raylib.Fade(col, 0.7f));
        float ang = t * 90f;
        Raylib.DrawRing(tgt.Pos, 20, 23, ang, ang + 70, 16, col);
        Raylib.DrawRing(tgt.Pos, 20, 23, ang + 180, ang + 250, 16, col);
        Raylib.DrawCircleLines((int)tgt.Pos.X, (int)tgt.Pos.Y, 26, Raylib.Fade(col, 0.6f));
    }

    // GRAPPLE targeting preview: ring every foe in reach, and on the hovered target draw a pull
    // arrow from the foe TOWARD the assault (the tile it'll be yanked to), green=valid.
    static void DrawGrapple(Game g)
    {
        if (!g.GrappleMode || g.Selected == null) return;
        var u = g.Selected;
        float t = (float)Now();
        foreach (var e in g.Enemies)
        {
            if (!e.Alive || !Vision.Shows(e) || Util.ChebyDist(u.X, u.Y, e.X, e.Y) > g.GrappleReachFor(u)) continue;   // JUGGERNAUT: reach 1
            float pulse = 20f + MathF.Sin(t * 6f) * 2.5f;
            Raylib.DrawCircleLines((int)e.Pos.X, (int)e.Pos.Y, pulse, Raylib.Fade(Pal.Friend, 0.7f));
        }
        var tgt = g.GrappleTarget;
        if (tgt == null || !g.GrappleValid) return;

        int dx = Util.Sign(u.X - tgt.X), dy = Util.Sign(u.Y - tgt.Y);   // pull direction = toward the assault
        int destX = tgt.X + dx, destY = tgt.Y + dy;
        var from = tgt.Pos;
        var arrowEnd = from + new Vector2(dx, dy) * (Cfg.Tile * 0.9f);
        Raylib.DrawLineEx(from, arrowEnd, 2.4f, Raylib.Fade(Pal.Friend, 0.9f));
        var perp = new Vector2(-dy, dx);
        Raylib.DrawLineEx(arrowEnd, arrowEnd - new Vector2(dx, dy) * 8f + perp * 6f, 2.2f, Raylib.Fade(Pal.Friend, 0.9f));
        Raylib.DrawLineEx(arrowEnd, arrowEnd - new Vector2(dx, dy) * 8f - perp * 6f, 2.2f, Raylib.Fade(Pal.Friend, 0.9f));
        if (g.Grid.IsFloor(destX, destY) && !g.IsOccupiedByOther(destX, destY, tgt))
        {
            Raylib.DrawRectangleRec(Util.TileRect(destX, destY), Raylib.Fade(Pal.Friend, 0.25f));
            Raylib.DrawRectangleLinesEx(Util.TileRect(destX, destY), 2f, Pal.Friend);
        }
    }

    // Always-on SUPPRESSED indicator (gunner SUPPRESSING FIRE): a downward "pinned" bracket cage over
    // every pinned foe, so area denial reads on the board (shape-redundant — it's a distinct cage glyph,
    // not just a colour). Drawn for every pinned enemy regardless of mode (the pin holds through the enemy
    // turn). Pulses gently so it reads as a live debuff.
    static void DrawPinIndicators(Game g)
    {
        float t = (float)Now();
        foreach (var e in g.Enemies)
        {
            if (!e.Alive || e.Pinned <= 0 || !Vision.Shows(e)) continue;
            var c = e.Pos;
            float r = 22f, jit = MathF.Sin(t * 7f) * 1.5f;
            Color col = Raylib.Fade(Pal.Foe, 0.85f);
            // four corner brackets pressing inward (a "held down" cage)
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            {
                var corner = c + new Vector2(sx * r, sy * (r + jit));
                Raylib.DrawLineEx(corner, corner - new Vector2(sx * 8f, 0), 2.2f, col);
                Raylib.DrawLineEx(corner, corner - new Vector2(0, sy * 8f), 2.2f, col);
            }
            Cfg.Text("PINNED", new Vector2(c.X - 22, c.Y - r - 16), 11, 1f, Pal.Foe);
        }
    }

    // SUPPRESSING FIRE targeting preview: while the gunner is in PinMode, ring every legal target and
    // paint the 3x3 zone footprint under the hovered foe (everyone in it gets pinned).
    static void DrawPin(Game g)
    {
        if (!g.PinMode || g.Selected == null) return;
        var u = g.Selected;
        float t = (float)Now();
        foreach (var e in g.Enemies)
        {
            if (!e.Alive || !Vision.Shows(e) || Util.TileDist(u.X, u.Y, e.X, e.Y) > Game.PinRange) continue;
            if (!g.Grid.HasLineOfSight(u.X, u.Y, e.X, e.Y)) continue;
            float pulse = 22f + MathF.Sin(t * 6f) * 2.5f;
            Raylib.DrawCircleLines((int)e.Pos.X, (int)e.Pos.Y, pulse, Raylib.Fade(Pal.Foe, 0.55f));
        }
        var tgt = g.PinTarget;
        if (tgt == null) return;
        Color col = g.PinValid ? Pal.Foe : Pal.TxtDim;
        Raylib.DrawLineEx(u.Pos, tgt.Pos, 1.8f, Raylib.Fade(col, 0.6f));
        // 3x3 zone footprint (the suppression area)
        for (int oy = -1; oy <= 1; oy++)
        for (int ox = -1; ox <= 1; ox++)
        {
            int zx = tgt.X + ox, zy = tgt.Y + oy;
            if (!g.Grid.InBounds(zx, zy)) continue;
            Raylib.DrawRectangleRec(Util.TileRect(zx, zy), Raylib.Fade(col, 0.16f));
            Raylib.DrawRectangleLinesEx(Util.TileRect(zx, zy), 1.4f, Raylib.Fade(col, 0.55f));
        }
    }

    static void DrawAim(Game g)
    {
        if (!g.AimMode || g.AimTarget == null || g.Selected == null) return;
        var a = g.Selected.Pos;
        var d = g.AimTarget.Pos;
        Color col = g.AimValid ? Pal.Foe : Pal.TxtDim;
        Raylib.DrawLineEx(a, d, 1.6f, Raylib.Fade(col, 0.55f));

        float t = (float)Now();
        float ang = t * 90f;
        Raylib.DrawRing(d, 18, 21, ang, ang + 60, 16, col);
        Raylib.DrawRing(d, 18, 21, ang + 120, ang + 180, 16, col);
        Raylib.DrawRing(d, 18, 21, ang + 240, ang + 300, 16, col);
        Raylib.DrawCircleLines((int)d.X, (int)d.Y, 24, Raylib.Fade(col, 0.6f));
    }

    // CROSSFIRE telegraph (Wave 2 mechanic made visible). The crossfire bonus (+aim/+crit when a
    // target is converged on from two diverging angles) is surfaced in the shot tooltip but is
    // INVISIBLE on the board, so the player can't SEE the pincer while positioning. When the player
    // is actively AIMING at an enemy, OR hovering an enemy the selected soldier could shoot, AND that
    // shot is a genuine crossfire, draw a faint converging-fire prong from EACH threatening squadmate
    // to the target so the pincer geometry reads at a glance.
    //
    // GATING (harness byte-stability): only the INTERACTIVE aim/hover path. The headless SIGHTLINE_SHOT
    // autopilot never sets AimMode and isn't hovering a shootable enemy on a normal frame, so this is
    // naturally inert there; we also require g.AimMode OR g.ShowOdds (set only by UpdateHoverAndAim's
    // hover-to-shoot branch) on the player turn with a live selected soldier, which the shot harness
    // doesn't satisfy. Never draws on the enemy turn or with no selection.
    //
    // COLOUR: the friendly/good accent (Pal.Good), NOT the enemy red of the aim line — crossfire is a
    // PLAYER advantage, and the red aim line already points at the foe, so the green prongs read
    // distinctly as "your other guns are also on this target". Thin + low-alpha (squint test).
    static void DrawCrossfire(Game g)
    {
        var aimer = g.Selected;
        if (aimer == null || g.Phase != Phase.PlayerTurn || !g.IsPlayerInteractive()) return;
        if (aimer.Team != Team.Player) return;

        // Resolve the single target under consideration on the interactive path:
        //  - aim mode: the locked-in aim target (mirrors DrawAim's gate),
        //  - otherwise: the hovered enemy the selected soldier could shoot (mirrors the
        //    UpdateHoverAndAim hover-to-shoot branch, which is the only other thing that sets ShowOdds).
        Unit target = null;
        if (g.AimMode)
        {
            if (g.AimTarget != null && g.AimTarget.Alive && g.AimValid) target = g.AimTarget;
        }
        else if (g.ShowOdds && g.HoverValid)
        {
            var hov = g.UnitAt(g.HoverX, g.HoverY);
            if (hov != null && hov.Alive && hov.Team == Team.Enemy && g.CanTarget(aimer, hov)) target = hov;
        }
        if (target == null) return;

        // The mechanic itself decides whether this is a crossfire (so the indicator can never lie /
        // drift from Combat's thresholds). Only light up when it's genuinely a pincer.
        if (!Combat.InCrossfire(g.Grid, aimer, target)) return;

        var d = target.Pos;
        float t = (float)Now();
        // gentle travelling dash so the converging fire reads as live/active without flashing.
        float phase = t * 2.2f;

        int prongs = 0;
        var all = Combat.AllUnits;
        if (all != null)
        {
            for (int i = 0; i < all.Count; i++)
            {
                var ally = all[i];
                if (ally == null || ally == aimer) continue;       // the aimer's own line is the red aim line
                if (!ally.Alive) continue;
                if (ally.Team != aimer.Team) continue;             // same squad only
                if (ally.Cls == "VIP") continue;                   // non-combatant asset (VIP / caged captive)
                if (ally.X == target.X && ally.Y == target.Y) continue;
                // credible converging threat = an actual line of sight to the target (the dominant gate in
                // Combat.InCrossfire). Drawing only LoS allies keeps every prong an honest second gun.
                if (!g.Grid.HasLineOfSight(ally.X, ally.Y, target.X, target.Y)) continue;

                DrawCrossfireProng(ally.Pos, d, phase);
                prongs++;
            }
        }
        if (prongs == 0) return;   // nothing to show (defensive; InCrossfire implies >=1)

        // converging-arrows glyph + label at the target so the pincer is named, not just inferred.
        float pulse = 0.55f + 0.45f * MathF.Sin(t * 4f);
        Color lab = Raylib.Fade(Pal.Good, 0.85f * pulse + 0.15f);
        // two small chevrons pointing inward toward the target centre (a >< convergence cue)
        Raylib.DrawLineEx(new Vector2(d.X - 16, d.Y - 6), new Vector2(d.X - 9, d.Y), 1.8f, lab);
        Raylib.DrawLineEx(new Vector2(d.X - 16, d.Y + 6), new Vector2(d.X - 9, d.Y), 1.8f, lab);
        Raylib.DrawLineEx(new Vector2(d.X + 16, d.Y - 6), new Vector2(d.X + 9, d.Y), 1.8f, lab);
        Raylib.DrawLineEx(new Vector2(d.X + 16, d.Y + 6), new Vector2(d.X + 9, d.Y), 1.8f, lab);
        var lp = new Vector2((int)d.X - 30, (int)(d.Y + 22));
        Cfg.Text("CROSSFIRE", lp, 11, 1f, lab);
    }

    // One converging-fire prong: a thin low-alpha line from a squadmate to the target, with a short
    // brighter travelling dash sliding toward the target (reads as live, directional fire) and a small
    // arrowhead at the target end. All Pal.Good, all faint — reinforces the pincer without clutter.
    static void DrawCrossfireProng(Vector2 from, Vector2 to, float phase)
    {
        var seg = to - from;
        float len = seg.Length();
        if (len < 1f) return;
        var dir = seg / len;

        // base line: very faint full-length connector.
        Raylib.DrawLineEx(from, to, 1.4f, Raylib.Fade(Pal.Good, 0.32f));

        // travelling highlight: a short bright dash that slides from the ally toward the target.
        float dashLen = 18f;
        float headRoom = 22f;                                   // stop short so it doesn't fight the target reticle
        float travel = ((phase % 1f) + 1f) % 1f * MathF.Max(1f, len - headRoom);
        var ds = from + dir * travel;
        var de = from + dir * MathF.Min(len - headRoom, travel + dashLen);
        Raylib.DrawLineEx(ds, de, 2.2f, Raylib.Fade(Pal.Good, 0.5f));

        // arrowhead near the target end (pointing inward) — the "fire arrives here" cue.
        var tip = to - dir * (headRoom - 4f);
        var perp = new Vector2(-dir.Y, dir.X);
        Raylib.DrawLineEx(tip, tip - dir * 7f + perp * 4f, 1.8f, Raylib.Fade(Pal.Good, 0.55f));
        Raylib.DrawLineEx(tip, tip - dir * 7f - perp * 4f, 1.8f, Raylib.Fade(Pal.Good, 0.55f));
    }
}
