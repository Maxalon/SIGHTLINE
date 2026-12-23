using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// THE BOARD VIEW: a 3D camera over the tile grid.
///
/// The frame splits in two:
///   * TERRAIN, cover, chips and REGION feedback (threat zones, scorch, objective pads — see
///     View3D.Decal.cs) are geometry inside a Camera3D pass.
///   * Everything else stays 2D: badges, labels, reticles, particles and the action's own animation,
///     drawn after EndMode3D, at a projected screen position or through the affine bridge below.
///
/// 2D drawn after a 3D pass is not depth-tested, so a badge behind a building shows through it. For
/// a HOLOGRAM that is what the thing would do; the stalk under each marker says which tile it is on.
///
/// ORTHOGRAPHIC, not perspective: a tactics grid wants every tile the same size wherever it is.
public static partial class View3D
{
    /// Camera elevation above the horizon, degrees. 90 = straight down, 0 = ground
    /// level.
    public static float PitchDeg = DefaultPitch;

    /// Rotation around the board's vertical axis, degrees. 0 = north up.
    public static float YawDeg = DefaultYaw;

    /// Framing slack. 1.0 fits the board's rotated bounding box exactly; >1 pulls back.
    public static float Margin = 1.04f;

    // ── P33: CAMERA CONTROL ──────────────────────────────────────────────────────────────────
    /// Zoom, as a divisor on the fitted extent. 1 = the whole board framed (what MakeCamera
    /// computes); higher = closer. The board ALWAYS fits at Zoom 1 by construction, which is why
    /// a big map needs no pan until you have zoomed into it.
    public static float Zoom = 1f;

    /// A: frame the board in the band between the HUD's two plates (see MakeCamera). Presentation
    /// only; false restores the pre-A whole-screen framing.
    public static bool FitHudBand = true;
    public const float ZoomMin = 1f, ZoomMax = 3.5f;

    /// Ground-plane offset of the camera's target, in world units (tiles).
    public static Vector2 Pan;

    public const float PitchMin = 18f, PitchMax = 82f;

    /// The whole board at the opening angle. Bound to C (Game.ReframeCamera).
    public static void ResetCamera() { PitchDeg = DefaultPitch; YawDeg = DefaultYaw; Zoom = 1f; Pan = Vector2.Zero; _following = false; }

    /// P70 — THE OPENING ANGLE. It was 52 degrees of tilt and NO orbit, and square-on to the grid an
    /// orthographic box shows its top and ONE face, so the board read as a plan drawing at any zoom
    /// that fits a big map. 40 and 30 show a box's top and TWO faces, which is what makes a volume
    /// read as a volume; 30 is two of the 15-degree orbit stops, so the orbit keys still land on it.
    public const float DefaultPitch = 40f, DefaultYaw = 30f;

    /// Set by the harness (`SIGHTLINE_VIEW3DCAM`) so a staged camera survives mission setup.
    public static bool CameraPinned;

    /// P70 — OPEN ON THE SQUAD. On the home board the whole board still fits at
    /// zoom 1; on a big one the camera comes in to roughly a home board's width of ground around
    /// the squad, because a whole 40-wide board at fit zoom is a map, not a place.
    public static void FrameOnSquad(Grid g, List<Unit> squad)
    {
        if (CameraPinned || g == null) return;
        ResetCamera();
        if (g.W <= 18 && g.H <= 11) return;
        Zoom = Util.Clamp(g.W / 20f, ZoomMin, 2.4f);
        int n = 0; float sx = 0f, sz = 0f;
        if (squad != null)
            foreach (var u in squad) if (u.Alive) { sx += u.X + 0.5f; sz += u.Y + 0.5f; n++; }
        if (n > 0) Pan = new Vector2(sx / n - g.W * 0.5f, sz / n - g.H * 0.5f);
        ClampPan(g);
    }

    /// How far the target may stray and still leave the view full of board.
    ///
    /// At zoom z the camera sees 1/z of the fitted extent, so the target can range over
    /// (span - span/z) / 2 on each axis — EXACT at yaw 0 and a close approximation as the board
    /// rotates under it. At zoom 1 it collapses to zero, which is correct rather than a special
    /// case: the whole board is already on screen and there is nothing to pan to.
    public static void ClampPan(Grid g)
    {
        float sx = MathF.Max(0f, g.W * 0.5f * (1f - 1f / MathF.Max(Zoom, 0.01f)));
        float sz = MathF.Max(0f, g.H * 0.5f * (1f - 1f / MathF.Max(Zoom, 0.01f)));
        Pan = new Vector2(Util.Clamp(Pan.X, -sx, sx), Util.Clamp(Pan.Y, -sz, sz));
    }

    /// Screen-space drag -> ground-plane pan. A drag has to move the BOARD under the cursor, not
    /// the camera in some unrelated frame, so the delta is rotated into the yaw the player is
    /// actually looking along and un-foreshortened by the pitch. Without the pitch term a drag
    /// away from the camera moves the board far less than the hand does, which reads as the pan
    /// "sticking" at steep angles.
    ///
    /// THE ROTATION IS THE INVERSE, NOT THE ROTATION. The camera's screen-right axis on the ground
    /// plane is (cos yaw, -sin yaw) and its screen-up axis is -sin(pitch) * (sin yaw, cos yaw), so
    /// turning a SCREEN delta back into a WORLD one is solving that pair — which is R transposed.
    /// Written as R it is exactly right at yaw 0 and at yaw 180, and wrong everywhere else; that is
    /// why PICKTEST leg (B) drags at four yaws and not at one.
    public static void DragPan(Grid g, Vector2 screenDelta, float pxPerUnit)
    {
        Pan += PanFor(screenDelta, pxPerUnit);
        ClampPan(g);
    }

    /// The change in Pan that slides the picture by `screenDelta` pixels.
    static Vector2 PanFor(Vector2 screenDelta, float pxPerUnit)
    {
        float yaw = YawDeg * MathF.PI / 180f;
        float pitch = MathF.Max(0.2f, PitchDeg * MathF.PI / 180f);
        float dx = -screenDelta.X / pxPerUnit;
        float dz = -screenDelta.Y / pxPerUnit / MathF.Sin(pitch);
        return new Vector2( dx * MathF.Cos(yaw) + dz * MathF.Sin(yaw),
                           -dx * MathF.Sin(yaw) + dz * MathF.Cos(yaw));
    }

    // ── AUTO-CAM ─────────────────────────────────────────────────────────────────────────────
    /// Where a unit can stand without the camera needing to move: the band between the HUD's two
    /// plates, clear of the roster strip and soldier card on the left (they end at x 270) and of
    /// the combat log on the right (`Hud.LogPanelX`, 970), with about one tile of air on every side.
    public static Rectangle ComfortRect =>
        new(290f, Cfg.HudTopInset + 50f, 660f, Cfg.ScreenH - Cfg.HudBotInset - Cfg.HudTopInset - 100f);

    static bool _following;

    /// Follow one point: nothing happens while it is inside `ComfortRect`; once it leaves, the
    /// camera glides until the point is back at the rectangle's centre (or the pan clamp stops it),
    /// then rests again. Moving on every step instead would keep the board sliding under a player
    /// who is trying to read it.
    ///
    /// Only Pan moves. Zoom, tilt and orbit are the player's, and at zoom 1 the clamp is zero, so
    /// on a board that is already whole on screen this does nothing by construction.
    public static void Follow(Grid g, Vector3 focus, float dt)
    {
        var cam = MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH);
        var at = ToScreen(focus, cam);
        var r = ComfortRect;
        if (!_following && Raylib.CheckCollisionPointRec(at, r)) return;

        var from = Pan;
        Pan += PanFor(new Vector2(r.X + r.Width * 0.5f, r.Y + r.Height * 0.5f) - at, PixelsPerUnit(cam));
        ClampPan(g);
        var want = Pan;
        _following = Vector2.Distance(from, want) > 0.05f;
        Pan = _following ? from + (want - from) * (1f - MathF.Exp(-dt * 6f)) : from;   // ~6/s: a smooth glide
    }

    // ── Projection ───────────────────────────────────────────────────────────────────────────
    /// World -> screen and screen -> ray, in the game's OWN 1280x800 coordinates.
    ///
    /// Raylib's short forms read the live WINDOW size. This game draws into a Cfg.ScreenW x
    /// Cfg.ScreenH target and scales that to the window, and the mouse is mapped back into the same
    /// coordinates (`Display.UpdateMouse`), so in any other window size, fullscreen included, the
    /// short forms put every glyph beside its chip and every click on the wrong tile. Nothing in
    /// `src/` may call them directly.
    public static Vector2 ToScreen(Vector3 world, Camera3D cam) => Raylib.GetWorldToScreenEx(world, cam, Cfg.ScreenW, Cfg.ScreenH);
    public static Ray ToRay(Vector2 screen, Camera3D cam) => Raylib.GetScreenToWorldRayEx(screen, cam, Cfg.ScreenW, Cfg.ScreenH);

    /// The centre of a unit's drawn chip, in the world and on screen, and half the figure's width in
    /// tiles.
    public static Vector3 ChipCentre(Grid g, Unit u)
    {
        var cw = ChipWorld(g, u);
        return cw with { Y = cw.Y + ChipFloat + ChipH };
    }
    public static Vector2 ChipScreen(Grid g, Unit u, Camera3D cam) => ToScreen(ChipCentre(g, u), cam);
    public const float ChipHalfExtent = 0.41f;

    /// Screen pixels per world unit at the camera's current framing. Orthographic FovY IS the
    /// vertical extent in world units, so this is one division — but it has to be taken from the
    /// LIVE camera rather than recomputed, or a drag disagrees with the frame it is dragging.
    public static float PixelsPerUnit(Camera3D cam) => Cfg.ScreenH / MathF.Max(cam.FovY, 0.001f);

    // ── World mapping ────────────────────────────────────────────────────────────────────────
    // Tile (x,y) occupies the unit square [x,x+1] x [y,y+1] on the XZ plane; +Y is up. One tile is
    // one world unit, so a height of 1.0 is exactly one tile wide — the proportion a person reads
    // as "chest high" on a grid this size.
    const float LowH = 0.45f;    // low cover: hip height, you can see over it
    const float HighH = 1.15f;   // high cover: taller than a soldier — the only sight blocker
    const float TierH = 0.5f;    // one elevation tier
    public static float TierHPublic => TierH;   // harness read (WALKTEST leg A)
    const float CapH = 0.06f;    // the lit top plate that makes a box read as a solid
    const float ChipR = 0.38f;      // soldier chip radius
    const float ChipH = 0.13f;      // chip thickness
    public static float ChipHPublic => ChipH;   // harness read (UNITSTATETEST anchors)
    const float ChipFloat = 0.30f;  // how far the chip hovers above its tile — the GAP is what
                                    // makes it read as a piece resting on the projection

    public static Vector3 TileWorld(int x, int y, float h = 0f) => new Vector3(x + 0.5f, h, y + 0.5f);

    // ── P45 THE PIECE WALKS ──────────────────────────────────────────────────────────────────
    /// A unit's DRAWN position, in world units.
    ///
    /// `Unit.Pos` is the tweened board-pixel centre `MoveStepAnim` writes, and it is the only honest
    /// source for where a piece IS; the tile index would turn a six-tile walk into six teleports.
    ///
    /// The conversion is exactly the inverse of `Util.TileCenter`, which is why a stationary unit
    /// lands on its tile's centre, to the float — WALKTEST leg (A) asserts
    /// that rather than trusting it.
    ///
    /// TWO TRANSIENTS HAVE TO BE UNPICKED, because `Pos` is a 2D vector and fakes verticality
    /// inside it, and this view has a real third axis:
    ///   * `Unit.HopLift` — the vault's lift, which `MoveStepAnim` SUBTRACTS from `Pos.Y`. Mapped
    ///     naively, a leap over a wall becomes a slide NORTHWARD. It is added back on the ground
    ///     plane and spent on world Y instead, which is what a leap is.
    ///   * `Unit.Recoil` — a real ground-plane displacement (knockback, muzzle kick), so it stays
    ///     on the ground plane.
    /// Elevation is sampled at the tile the piece is currently OVER, so a step onto a plateau pops
    /// at the tile boundary.
    public static Vector3 ChipWorld(Grid g, Unit u)
    {
        var p = u.Pos + u.Recoil;
        float wx = (p.X - Cfg.OriginX) / Cfg.Tile;
        float wz = (p.Y + u.HopLift - Cfg.OriginY) / Cfg.Tile;      // undo the fake vertical
        int tx = Util.Clamp((int)MathF.Floor(wx), 0, g.W - 1);
        int tz = Util.Clamp((int)MathF.Floor(wz), 0, g.H - 1);
        return new Vector3(wx, TierH * g.Height[tx, tz] + u.HopLift / Cfg.Tile, wz);
    }

    /// Frame the whole board for the current pitch/yaw. Orthographic FovY is the VERTICAL extent in
    /// world units; the horizontal extent is FovY * aspect. The board's footprint rotates with yaw,
    /// so the bounding box has to be recomputed per angle or the board drifts out of frame at 45.
    public static Camera3D MakeCamera(Grid g, float aspect)
    {
        float pitch = PitchDeg * MathF.PI / 180f;
        float yaw = YawDeg * MathF.PI / 180f;
        var target = new Vector3(g.W * 0.5f + Pan.X, (HighH + TierH) * 0.35f, g.H * 0.5f + Pan.Y);

        float cs = MathF.Abs(MathF.Cos(yaw)), sn = MathF.Abs(MathF.Sin(yaw));
        float spanX = g.W * cs + g.H * sn;        // screen-horizontal footprint after rotation
        float spanZ = g.W * sn + g.H * cs;        // footprint running away from the camera
        // Depth compresses by sin(pitch) on screen; add headroom for the tallest geometry.
        float needV = spanZ * MathF.Sin(pitch) + (HighH + TierH * 2f) * MathF.Cos(pitch) + 1.0f;
        float needH = spanX + 1.0f;
        // A — THE HUD BAND. With the projected view as the default, "the whole board framed" has
        // to mean framed where it can be READ: between the top bar and the action bar, not under
        // them. The vertical fit is taken against the band's height and the image is then slid so
        // the board's centre sits on the band's centre. FitHudBand=false is the pre-A framing.
        float band = FitHudBand ? Cfg.ScreenH - Cfg.HudTopInset - Cfg.HudBotInset : Cfg.ScreenH;
        float fovY = MathF.Max(needV * Cfg.ScreenH / band, needH / MathF.Max(aspect, 0.01f)) * Margin
                   / Util.Clamp(Zoom, ZoomMin, ZoomMax);

        var dir = new Vector3(MathF.Cos(pitch) * MathF.Sin(yaw),
                              MathF.Sin(pitch),
                              MathF.Cos(pitch) * MathF.Cos(yaw));
        if (FitHudBand)
        {
            // screen-up in world space; moving the camera DOWN it by d slides the image UP by d
            var fwd = -dir;
            var right = Vector3.Normalize(Vector3.Cross(fwd, new Vector3(0, 1, 0)));
            var screenUp = Vector3.Cross(right, fwd);
            float bandMidPx = Cfg.HudTopInset + band * 0.5f - Cfg.ScreenH * 0.5f;   // < 0: above centre
            target += screenUp * (bandMidPx * fovY / Cfg.ScreenH);
        }
        Wire.Eye = dir;
        Wire.PerPx = fovY / Cfg.ScreenH;
        return new Camera3D
        {
            Position = target + dir * 40f,   // ortho: distance affects only clipping/depth precision
            Target = target,
            Up = new Vector3(0, 1, 0),
            FovY = fovY,
            Projection = CameraProjection.Orthographic,
        };
    }

    static Color Fade(Color c, float a) => Raylib.Fade(c, a);

    // ── The 3D pass: terrain only ────────────────────────────────────────────────────────────
    /// FACE SHADING IS FAKED ON PURPOSE. Raylib's DrawCube takes ONE colour and does no lighting, so
    /// a plain cube renders every face identically and reads as a flat card — which defeats the
    /// entire point of an angled camera. The fix is the same trick the 2D renderer already uses, and
    /// the palette was already built for it: every cover and plateau colour ships as a SIDE/TOP pair
    /// (CoverHi/CoverHiTop, HighSide/HighA). So each solid is drawn as a dark body in the side
    /// colour plus a thin bright CAP in the top colour, and the volume reads instantly.
    /// P30 — ONE LIT, BEVELLED MESH instead of two flat cubes.
    ///
    /// This used to be `DrawCube` for the body plus a second, brighter `DrawCube` sitting on top
    /// faking a lit cap. Raylib's default shader applies NO lighting, so every face of a cube is
    /// the same flat colour and terrain built from it reads as coloured paper however the camera
    /// is angled. That — not the camera — is why the projected view still looked 2D.
    ///
    /// `Mesh3D.BevelBox` bakes the key light into per-vertex colours, and the default shader
    /// multiplies texel x material x vertex, so the per-draw tint still supplies the biome/team
    /// colour on top. The chamfer is what makes the silhouette catch a highlight.
    ///
    /// EVERY CALL SITE IS UNCHANGED: same centre-and-size signature, so plateaus, cover, barrels
    /// and anything added later all gain the lighting through this one chokepoint. `top` becomes
    /// the tint (the bake only ever DARKENS, so tinting with the brighter of the pair lands the
    /// lit face where the old flat cap sat); `side` and `capA` are kept for signature
    /// compatibility and are deliberately unused.
    static void Solid(Vector3 centre, float w, float h, float d, Color side, Color top, float capA = 1f)
    {
        // P38 — the remembered tier. A cover block's hard-edge set would include its BEVEL (each
        // chamfer face sits ~45 degrees off its neighbours), which draws every silhouette twice
        // and reads as a doubled line rather than a scanned box. The box's twelve edges are what a
        // scan of a box actually tells you, so this primitive states them directly instead of
        // extracting them from a mesh whose chamfer is a lighting device.
        if (_wire)
        {
            var t = WireTint(_wireDim);
            if (Holo) BoxLines(centre, w, h, d, t, Fade(t, CreaseBox * t.A / 255f)); else Wire.Box(centre, w, h, d, t);
            return;
        }
        // P70 — the hologram's two passes: bright edges, then a translucent body.
        if (_holoPass == HoloLines) { BoxLines(centre, w, h, d, _holoCol, Fade(_holoCol, CreaseBox)); return; }
        if (_holoPass == HoloFill) { BoxFill(centre, w, h, d, _holoCol, FillA); return; }
        if (_holoPass == HoloDepth) { BoxFill(centre, w, h, d, _holoCol, 1f); return; }
        // The bake only ever darkens, so tint with a LIFT: the lit top face then lands where the
        // old flat cap sat instead of a third under it.
        var tint = Pal.RGBA(Math.Min(255, top.R * 5 / 4), Math.Min(255, top.G * 5 / 4),
                            Math.Min(255, top.B * 5 / 4), top.A);
        Raylib.DrawModelEx(Blocks, centre with { Y = centre.Y - h * 0.5f }, Vector3.UnitY, 0f,
                           new Vector3(w, h, d), tint);
    }

    // The unit block, built once on first use because UploadMesh needs a live GL context. Scaled
    // per draw: the lighting is BAKED into the vertices, so a non-uniform scale cannot break the
    // shading the way it would break a runtime normal.
    /// Scale a colour toward black by the knowledge factor. REMEMBERED terrain is DIMMED, never
    /// recoloured: brightness alone then carries "how well do we know this", which leaves hue free
    /// to mean something else later.
    static Color Known(Color c, float f) =>
        Pal.RGBA((int)(c.R * f), (int)(c.G * f), (int)(c.B * f), c.A);

    // ── P38: THE REMEMBERED TIER, AS ONE FLAG ────────────────────────────────────────────────
    /// Set for the duration of one object's draw; every solid primitive below reads it and lands
    /// as LINES instead of a lit body. ONE SEAM rather than a branch at each call site, for the
    /// same reason `Game.PickTile` is one seam: a second draw site added later gets the tier free
    /// and cannot forget it.
    static bool _wire;
    /// The tier's own brightness, carried beside the flag. `Solid` cannot derive it: `Known()`
    /// scales a colour's RGB and leaves its ALPHA alone, so the alpha a primitive receives says
    /// nothing about how well the surface is known. Reading it from there happens to work today
    /// only because `_wire` is set for exactly one tier — which is the kind of accident that comes
    /// apart the moment a second one wants lines.
    static float _wireDim = 1f;

    /// A remembered surface does not take the biome's material — it never had one, because nobody
    /// has light on it. It takes the SCAN's colour: the room's own edge hue pulled most of the way
    /// to a cold instrument blue, so a remembered board still reads as that place while reading as
    /// a reconstruction of it rather than a view of it.
    /// P39 — a remembered line's brightness IS the squad's confidence in it, and the number comes
    /// from what the squad did: how close it stood and how long ago (`Vision.Confidence`). A
    /// low-confidence line also loses saturation, because two cues beat one for anybody reading
    /// this at a glance or without full colour vision — and the range is floored well above zero,
    /// since a memory this layer stops drawing is a memory the player is not told they have.
    static Color WireTint(float conf)
    {
        if (Holo) return HoloMemory(conf);   // P70: the room's own key, cooled, not a fixed blue
        float k = Util.Clamp(conf, 0f, 1f);
        var hot = Pal.Mix(Scene.Edge, Pal.RGBA(150, 214, 240), 0.72f);
        var cold = Pal.Mix(hot, Pal.RGBA(96, 116, 132), 0.55f);      // less sure -> less colour
        return Fade(Pal.Mix(cold, hot, k), 0.34f + 0.62f * k);
    }

    /// THE DISCIPLINE, since this is a mutable flag read by a primitive: every site that SETS it
    /// clears it on the same straight line, with no `return` or `continue` between the two. The
    /// obvious alternative — a scope helper taking a lambda — allocates a closure per TILE per
    /// FRAME (1,120 of them on a big board, 67k a second at 60fps) in the hottest loop the renderer
    /// has, to buy safety against a shape this code does not contain.

    /// Cover and plateaus take the room's hue, so eight biomes read as eight places.
    static Color Biomed(Color c, float pull = 0.55f) =>
        Pal.Mix(Pal.Mix(c, Scene.Tint, pull), Pal.RGBA(8, 11, 15), 0.10f);

    // ── P31: THE AUTHORED PROP KIT ───────────────────────────────────────────────────────────
    // assets/props/*.glb, generated by tools/props/props.py in P28 and unused until now. Every
    // solid on the board being a box is most of why the projected view reads as bland: the 2D
    // renderer draws crates with strapping, ferns, plateau hatching and barrel bands, and 3D
    // replaced the lot with one grey cuboid.
    //
    // LOADED ONCE, LAZILY (UploadMesh needs a live GL context) and through Cfg.AssetPath, never a
    // bare relative path. If any mesh fails to resolve the whole kit is declared absent and every
    // call site falls back to the bevelled block — a missing asset must degrade the LOOK, never
    // drop terrain the player is standing behind.
    static Model _tree, _crate, _wallHi, _wallLo, _wallDoor, _rock, _slag, _sign, _ahuHi, _ahuLo;
    static bool _propsTried, _propsOk;

    static bool Props
    {
        get
        {
            if (_propsTried) return _propsOk;
            _propsTried = true;
            Model L(string n) => Raylib.LoadModel(Cfg.AssetPath($"assets/props/{n}.glb"));
            _tree = L("tree"); _crate = L("crate");
            _wallHi = L("wall_high"); _wallLo = L("wall_low"); _wallDoor = L("wall_door");
            _rock = L("rock"); _slag = L("slag"); _sign = L("sign");   // P36 — the biome species
            _ahuHi = L("ahu_high"); _ahuLo = L("ahu_low");   // STEEL, from the CAD route (tools/props/stl2glb.py)
            _propsOk = _tree.MeshCount > 0 && _crate.MeshCount > 0 && _wallHi.MeshCount > 0
                    && _wallLo.MeshCount > 0 && _wallDoor.MeshCount > 0
                    && _rock.MeshCount > 0 && _slag.MeshCount > 0 && _sign.MeshCount > 0
                    && _ahuHi.MeshCount > 0 && _ahuLo.MeshCount > 0;
            if (!_propsOk)
                Console.Error.WriteLine("VIEW3D: assets/props/*.glb did not load - falling back to blocks.");
            return _propsOk;
        }
    }

    /// P36 — THE BIOME'S OWN COVER. C4 and P16 made five biomes MECHANICAL and P31 gave them a
    /// ground layer, but every biome's COVER was the same crate: the room recoloured and the things
    /// in it did not, which is RESONANCE V3's "forty-five grey widgets in a coloured room" wearing
    /// a different hat.
    ///
    /// Returns the biome's species and the scale it wants, or a null model for "no species, use the
    /// kit default". Only the biomes with an obvious vocabulary get one — ASH is a
    /// burn scar and TUNDRA is a snowfield, and a crate is the right answer in both.
    ///
    /// **A SPECIES IS A CHANGE OF MATERIAL, NOT OF WHAT THE TILE DOES.** Every one of these is built
    /// to the crate's envelope and swapped in on the same scale factors, so the silhouette a player
    /// reads as "waist-high thing I can shoot over" is the same in every room. Nothing here is read
    /// by `Grid`, `Ai` or `Combat`; `Grid.CoverSeed`, which picks the variant, is documented as
    /// purely visual and is ignored by every rule.
    /// The `Wire` cache key for whatever `BiomeSpecies` + the crate fallback just chose. It must
    /// track that routing exactly: two different meshes under one key would hand the second one the
    /// first one's edges, and the result — a boulder drawn with a tree's silhouette — is a bug that
    /// looks like a style.
    static string SpeciesKey(bool high)
    {
        switch (Scene?.Name)
        {
            case "STEEL":   return high ? "ahu_high" : "ahu_low";
            case "VERDANT": return high ? "tree" : "crate";
            case "ARID":    return "rock";
            case "MAGMA":   return "slag";
            case "NEON":    return "sign";
            default:        return "crate";
        }
    }

    /// The yaw a prop stands at. Built plant stands square to the room; everything else keeps the
    /// per-tile scatter it always had.
    static float PropYaw(int v) => Scene?.Name == "STEEL" ? (v % 4) * 90f : (v * 37) % 360;

    static Model BiomeSpecies(bool high, out float scale)
    {
        scale = high ? 1.45f : 0.95f;
        switch (Scene?.Name)
        {
            case "STEEL":   scale = 1f; return high ? _ahuHi : _ahuLo;   // modelled at size, one mesh per height
            case "VERDANT": if (!high) return default; scale = 1.25f; return _tree;
            case "ARID":    scale = high ? 1.55f : 1.10f; return _rock;
            case "MAGMA":   scale = high ? 1.30f : 0.92f; return _slag;
            case "NEON":    scale = high ? 1.35f : 1.00f; return _sign;
            default:        return default;
        }
    }

    /// A stable, per-tile variant roll. `Grid.CoverSeed` is documented as "PURELY VISUAL: stable
    /// per-tile identity of the drawn cover VOLUME" — exactly the slot a prop choice belongs in,
    /// already persisted for the mission and already ignored by every rule.
    static int Variant(Grid g, int x, int y) =>
        Math.Abs(g.CoverSeed[x, y] == Grid.NoSeed ? (x * 31 + y * 17) : g.CoverSeed[x, y]);

    /// Cover, as an OBJECT rather than a cuboid. A tree IS high cover in a forest, so VERDANT's
    /// blocks become trees; elsewhere a crate stack alternates with the plain block so a line of
    /// cover stops reading as extruded wallpaper.
    static void CoverProp(Grid g, int x, int y, float baseY, bool high, float vf)
    {
        Color tint = Known(Biomed(high ? Pal.CoverHiTop : Pal.CoverLoTop), vf);
        // The .glb kit carries its OWN baked key light AND ambient occlusion in vertex colours
        // (roughly 0.27..1.0), and the shader multiplies that by the tint. Tinting a prop with the
        // same colour a flat block gets therefore darkens it TWICE and the mesh lands as a near
        // black silhouette — detail rendered invisible, which is worse than the cuboid it replaced.
        // Props get their own lift so the LIT faces land where a block's lit face does.
        Color propTint = Pal.RGBA(Math.Min(255, tint.R * 9 / 5), Math.Min(255, tint.G * 9 / 5),
                                  Math.Min(255, tint.B * 9 / 5), tint.A);
        if (Props)
        {
            int v = Variant(g, x, y);
            Model m; float sc;
            var species = BiomeSpecies(high, out float speciesScale);
            // The species is the ROOM's answer and wins where it exists; VERDANT's tree has always
            // taken every high-cover tile and the other three do the same, because a landscape whose
            // boulders are half crates reads as a landscape with crates in it.
            if (species.MeshCount > 0) { m = species; sc = speciesScale; }
            else if ((v & 1) == 0) { m = _crate; sc = high ? 1.45f : 0.95f; }
            else { Solid(TileWorld(x, y, baseY + (high ? HighH : LowH) * 0.5f),
                         high ? 0.92f : 0.86f, high ? HighH : LowH, high ? 0.92f : 0.86f, tint, tint); return; }
            if (_holoPass == HoloLines)
            {
                Wire.DrawFacing(SpeciesKey(high), m, TileWorld(x, y, baseY), PropYaw(v), sc, ToCam,
                                _holoCol, Fade(_holoCol, CreaseProp));
                return;
            }
            if (_holoPass == HoloFill || _holoPass == HoloDepth)
            {
                Rlgl.DrawRenderBatchActive();
                Raylib.DrawModelEx(m, TileWorld(x, y, baseY), Vector3.UnitY, PropYaw(v),
                                   Vector3.One * sc, Fade(_holoCol, FillA * 1.7f));
                Rlgl.DrawRenderBatchActive();
                return;
            }
            if (_wire)
            {
                // THIS is where the extractor earns its keep: a tree, a boulder, a slag heap and a
                // hoarding are all arbitrary meshes, and none of them was authored with a wireframe
                // in mind. `Wire.For` turns any of them into a line set once, on first sight.
                var wt = WireTint(_wireDim);
                Wire.DrawFacing(SpeciesKey(high), m, TileWorld(x, y, baseY), PropYaw(v), sc, ToCam,
                                wt, Fade(wt, CreaseProp * wt.A / 255f));
                return;
            }
            Rlgl.DrawRenderBatchActive();
            Raylib.DrawModelEx(m, TileWorld(x, y, baseY), Vector3.UnitY, PropYaw(v),
                               Vector3.One * sc, propTint);
            Rlgl.DrawRenderBatchActive();
            return;
        }
        Solid(TileWorld(x, y, baseY + (high ? HighH : LowH) * 0.5f),
              high ? 0.92f : 0.86f, high ? HighH : LowH, high ? 0.92f : 0.86f, tint, tint);
    }

    static Model _block; static bool _blockReady;
    static Model Blocks
    {
        get
        {
            if (!_blockReady)
            {
                _block = Raylib.LoadModelFromMesh(Mesh3D.BevelBox(1f, 1f, 1f, 0.07f, 0.52f));
                _blockReady = true;
            }
            return _block;
        }
    }

    // ── P30: THE EDGE LAYER IN THREE DIMENSIONS ──────────────────────────────────────────────
    /// P28 put walls on tile BOUNDARIES and taught the 2D renderer to draw them; the projected
    /// view never learned, so a building placed under SIGHTLINE_BUILDINGS=1 was simply INVISIBLE
    /// here — the one thing a 3D view should show better than a top-down one.
    ///
    /// A wall is a thin slab straddling the grid line, never a filled cell: the player has to be
    /// able to see that both tiles beside it are still standable. A door is two jambs and a lintel
    /// so the opening reads as a way through rather than as a gap in the geometry.
    public static void DrawEdges(Grid g)
    {
        if (g == null || !g.AnyEdges || !Edges.Enabled) return;
        DrawEdgePass(g, false);
        if (Vision.Enabled) WirePass(g, () => DrawEdgePass(g, true));
    }

    /// Run one wireframe pass with the confidence shader bound, or plainly if it is unavailable.
    /// Once per pass, twice per frame — not per object.
    static void WirePass(Grid g, Action body)
    {
        bool bound = Wire.Begin(g.W, Renderer.NowPublic);
        body();
        if (bound) Wire.End();
    }

    static void DrawEdgePass(Grid g, bool wantWire)
    {
        float T = 0.16f;
        // P48 — A WALL GETS A SIDE COLOUR AND A TOP COLOUR, like every other solid on this board.
        // It was drawn with `CoverHiTop` on BOTH — the bright CAP colour on its flanks as well —
        // so a wall had no shading at all and read as a pale translucent pane rather than as
        // masonry. Nobody saw it because until this wave no shipped board declared an edge; the
        // first authored room made it obvious in one screenshot. Same trick the terrain has used
        // since P30, and the palette was already built for it (every cover colour ships as a
        // SIDE/TOP pair).
        void Slab(Vector3 baseCentre, float w, float h, float d, Color side, Color top) =>
            Solid(baseCentre with { Y = baseCentre.Y + h * 0.5f }, w, h, d, side, top);

        // P41 — a chipped wall is drawn
        // SHORTER and darker rather than cracked: at this scale a crack on a 0.16-wide slab is a
        // couple of pixels and says nothing, while a wall visibly sagging toward its next tier is
        // legible from any camera angle.
        float Hurt(int[,] hp, int ex, int ey, EdgeKind k)
        {
            if (hp == null || k == EdgeKind.Door) return 1f;
            int max = g.MaxEdgeHp(k);
            if (max <= 0 || hp[ex, ey] <= 0 || hp[ex, ey] >= max) return 1f;
            return 0.72f;                       // hurt but standing
        }

        for (int x = 0; x <= g.W; x++)
            for (int y = 0; y < g.H; y++)
            {
                var k = g.EdgeV[x, y]; if (k == EdgeKind.None) continue;
                byte w0 = Vision.FaceVAt(x, y, 0), w1 = Vision.FaceVAt(x, y, 1);
                if (w0 == Vision.Unseen && w1 == Vision.Unseen) continue;
                if ((Math.Max(w0, w1) == Vision.Remembered) != wantWire) continue;
                // ONE SIDE KNOWN = ONE PLANE. Half the thickness, flush to the face that was
                // actually observed, so the operator cannot read a depth nobody has been round
                // the back to measure. Both sides known and the wall gets its real thickness.
                float th = (w0 != Vision.Unseen && w1 != Vision.Unseen) ? T : T * 0.5f;
                float off = (w0 != Vision.Unseen && w1 != Vision.Unseen) ? 0f
                          : (w0 != Vision.Unseen ? -T * 0.25f : T * 0.25f);
                float vf = Vision.Dim(Math.Max(w0, w1));
                var at = new Vector3(x + off, 0f, y + 0.5f);
                // A wall is remembered only if NEITHER face is in sight now; one live face means
                // you are looking at the wall, and the far side's staleness is already carried by
                // the half-thickness above.
                _wire = Math.Max(w0, w1) == Vision.Remembered;
                _wireDim = _wire ? Vision.ConfidenceV(x, y) : vf;
                if (_holoPass != HoloOff) _holoCol = HoloStrength(Pal.Mix(HS.Key, HS.Glow, 0.15f), Vision.ConfidenceV(x, y));
                if (k == EdgeKind.Door)
                {
                    Slab(at with { Z = y + 0.18f }, th, HighH * 0.95f, 0.36f, Known(Biomed(Pal.CoverHi), vf), Known(Biomed(Pal.CoverHiTop), vf));
                    Slab(at with { Z = y + 0.82f }, th, HighH * 0.95f, 0.36f, Known(Biomed(Pal.CoverHi), vf), Known(Biomed(Pal.CoverHiTop), vf));
                    Slab(at with { Y = HighH * 0.78f }, th, HighH * 0.22f, 1f, Known(Biomed(Pal.CoverHi), vf), Known(Biomed(Pal.CoverHiTop), vf));
                }
                else Slab(at, th, (k == EdgeKind.High ? HighH : LowH) * Hurt(g.EdgeVHp, x, y, k),
                          1f, Known(Biomed(Pal.CoverHi), vf), Known(Biomed(Pal.CoverHiTop), vf));
                _wire = false; _wireDim = 1f;
            }
        for (int x = 0; x < g.W; x++)
            for (int y = 0; y <= g.H; y++)
            {
                var k = g.EdgeH[x, y]; if (k == EdgeKind.None) continue;
                byte n0 = Vision.FaceHAt(x, y, 0), n1 = Vision.FaceHAt(x, y, 1);
                if (n0 == Vision.Unseen && n1 == Vision.Unseen) continue;
                if ((Math.Max(n0, n1) == Vision.Remembered) != wantWire) continue;
                float th = (n0 != Vision.Unseen && n1 != Vision.Unseen) ? T : T * 0.5f;
                float off = (n0 != Vision.Unseen && n1 != Vision.Unseen) ? 0f
                          : (n0 != Vision.Unseen ? -T * 0.25f : T * 0.25f);
                float vf = Vision.Dim(Math.Max(n0, n1));
                var at = new Vector3(x + 0.5f, 0f, y + off);
                _wire = Math.Max(n0, n1) == Vision.Remembered;
                _wireDim = _wire ? Vision.ConfidenceH(x, y) : vf;
                if (_holoPass != HoloOff) _holoCol = HoloStrength(Pal.Mix(HS.Key, HS.Glow, 0.15f), Vision.ConfidenceH(x, y));
                if (k == EdgeKind.Door)
                {
                    Slab(at with { X = x + 0.18f }, 0.36f, HighH * 0.95f, th, Known(Biomed(Pal.CoverHi), vf), Known(Biomed(Pal.CoverHiTop), vf));
                    Slab(at with { X = x + 0.82f }, 0.36f, HighH * 0.95f, th, Known(Biomed(Pal.CoverHi), vf), Known(Biomed(Pal.CoverHiTop), vf));
                    Slab(at with { Y = HighH * 0.78f }, 1f, HighH * 0.22f, th, Known(Biomed(Pal.CoverHi), vf), Known(Biomed(Pal.CoverHiTop), vf));
                }
                else Slab(at, 1f, (k == EdgeKind.High ? HighH : LowH) * Hurt(g.EdgeHHp, x, y, k),
                          th, Known(Biomed(Pal.CoverHi), vf), Known(Biomed(Pal.CoverHiTop), vf));
                _wire = false; _wireDim = 1f;
            }
    }

    public static void DrawTerrain(Grid g)
    {
        if (Holo) { DrawTerrainHolo(g); return; }   // P70
        // Floor: a slab per tile in the board's own checker, so the ground reads as TILES rather
        // than as a void with things standing in it.
        for (int y = 0; y < g.H; y++)
            for (int x = 0; x < g.W; x++)
            {
                if (Terrain.Enabled && g.Ground != null && g.Ground[x, y] == GroundKind.Rift) continue;
                byte st = Vision.At(x, y); if (st == Vision.Unseen) continue;
                float f = Vision.Dim(st);
                Raylib.DrawCube(TileWorld(x, y, -0.05f), 1f, 0.1f, 1f,
                                Known(((x + y) & 1) == 0 ? Scene.FloorA : Scene.FloorB, f));
            }
        DrawGround(g);     // P31: the biome's mechanical ground layer

        // Per-TILE outlines rather than board-spanning lines: a line drawn across the whole board
        // would run through ground nobody has looked at, which is the one thing this layer exists
        // to stop. The lattice has to stop where the knowledge does.
        for (int y = 0; y < g.H; y++)
            for (int x = 0; x < g.W; x++)
            {
                byte st = Vision.At(x, y); if (st == Vision.Unseen) continue;
                var c = Known(Scene.Grid, Vision.Dim(st));
                Raylib.DrawLine3D(new Vector3(x, 0.006f, y), new Vector3(x + 1, 0.006f, y), c);
                Raylib.DrawLine3D(new Vector3(x, 0.006f, y), new Vector3(x, 0.006f, y + 1), c);
                if (x == g.W - 1) Raylib.DrawLine3D(new Vector3(x + 1, 0.006f, y), new Vector3(x + 1, 0.006f, y + 1), c);
                if (y == g.H - 1) Raylib.DrawLine3D(new Vector3(x, 0.006f, y + 1), new Vector3(x + 1, 0.006f, y + 1), c);
            }

        var e = Fade(Pal.Accent, 0.55f);
        Raylib.DrawLine3D(new Vector3(0, 0.03f, 0), new Vector3(g.W, 0.03f, 0), e);
        Raylib.DrawLine3D(new Vector3(g.W, 0.03f, 0), new Vector3(g.W, 0.03f, g.H), e);
        Raylib.DrawLine3D(new Vector3(g.W, 0.03f, g.H), new Vector3(0, 0.03f, g.H), e);
        Raylib.DrawLine3D(new Vector3(0, 0.03f, g.H), new Vector3(0, 0.03f, 0), e);

        DrawObjects(g, false);                 // everything in sight, lit
        // P39 — THE WIREFRAME IS ITS OWN PASS, and that is what the shader costs. A bind per tile
        // would flush rlgl's batch 1,120 times a frame to change nothing between them, so the
        // remembered tier is drawn in one group with the program bound once around it. The second
        // walk over the board is a handful of microseconds; the flushes would not be.
        //
        // With discovery OFF — the shipped default — `Vision.At` answers VISIBLE everywhere, so
        // there is no remembered tier at all and the whole second pass is skipped rather than run
        // to draw nothing.
        if (Vision.Enabled) WirePass(g, () => DrawObjects(g, true));

        DrawEdges(g);      // P30: the walls P28 put between tiles, finally visible in 3D
    }

    /// One tier of the board's OBJECTS — plateaus, cover and barrels. `wantWire` picks which:
    /// false draws what is in sight, true draws what is only remembered.
    static void DrawObjects(Grid g, bool wantWire)
    {
        for (int y = 0; y < g.H; y++)
            for (int x = 0; x < g.W; x++)
            {
                byte tier = Vision.At(x, y);
                if (tier == Vision.Unseen) continue;             // P30: not known, not drawn

                // A RIFT is impassable but TRANSPARENT and gives no cover (P16), so it must read as
                // ABSENCE, never as an obstacle — a hole cut clean through the plate.
                if (Terrain.Enabled && g.Ground != null && g.Ground[x, y] == GroundKind.Rift)
                {
                    Raylib.DrawCube(TileWorld(x, y, -0.55f), 0.99f, 1.0f, 0.99f, Pal.Bg);
                    Raylib.DrawCubeWires(TileWorld(x, y, -0.05f), 0.99f, 0.02f, 0.99f, Fade(Pal.HighEdge, 0.30f));
                    continue;
                }

                if ((tier == Vision.Remembered) != wantWire) continue;   // P39: one tier per pass
                float vf = Vision.Dim(tier);
                // P38 — the object tier. THE FLOOR STAYS A SLAB whichever tier it is on, and that
                // is deliberate: ground you have walked is ground you KNOW, and outlining it too
                // would make a remembered board read as an unseen one. What memory costs you is
                // the THINGS on it, so the things are what go to lines.
                _wire = tier == Vision.Remembered;
                _wireDim = _wire ? Vision.Confidence(x, y) : vf;
                int h = g.Height[x, y];
                float baseY = 0f;
                if (h > 0)
                {
                    float ht = TierH * h;
                    if (_wire && Holo) PlateauTile(g, x, y, WireTint(_wireDim), wire: true);
                    else Solid(TileWorld(x, y, ht * 0.5f), 1f, ht, 1f,
                          Known(Biomed(Pal.HighSide), vf), Known(Biomed(((x + y) & 1) == 0 ? Pal.HighA : Pal.HighB), vf));
                    baseY = ht;
                }

                var t = g.Tiles[x, y];
                if (t == TileType.LowCover) CoverProp(g, x, y, baseY, false, vf);
                else if (t == TileType.HighCover) CoverProp(g, x, y, baseY, true, vf);

                if (g.Barrel[x, y])
                    Solid(TileWorld(x, y, baseY + 0.32f), 0.52f, 0.64f, 0.52f,
                          Known(Pal.RGBA(110, 82, 24), vf), Known(Pal.VipGold, vf));
                _wire = false; _wireDim = 1f;
            }
    }

    /// ── P31: THE GROUND LAYER, IN THREE DIMENSIONS ──────────────────────────────────────────
    /// Five biomes are MECHANICAL (undergrowth covers, ice speeds, vents burn, sand drags, a rift
    /// cannot be crossed), so each of those tiles has to show it: a rule with no picture is unfair.
    ///
    /// Deterministic scatter from `Util.Hash3`, never `Util.Rng`: this runs inside the draw, and a
    /// clock- or stream-seeded shape here would make the ground crawl between frames AND spend
    /// draws the flywheel is counting.
    static void DrawGround(Grid g)
    {
        if (!Terrain.Enabled || g.Ground == null) return;
        float Hg(int x, int y, int salt) => (Util.Hash3(x * 73856093, y * 19349663, salt) & 0xFFFFu) / 65536f;

        for (int y = 0; y < g.H; y++)
            for (int x = 0; x < g.W; x++)
            {
                byte st = Vision.At(x, y); if (st == Vision.Unseen) continue;
                float f = Vision.Dim(st);
                if (g.Height[x, y] > 0) continue;         // ground never sits on raised terrain
                var c = new Vector3(x + 0.5f, 0f, y + 0.5f);
                switch (g.Ground[x, y])
                {
                    case GroundKind.Undergrowth:
                        // Blades, not a mat: the fern has to read as something you stand IN.
                        for (int i = 0; i < 5; i++)
                        {
                            float bx = x + 0.18f + Hg(x, y, i * 7 + 1) * 0.64f;
                            float bz = y + 0.18f + Hg(x, y, i * 7 + 2) * 0.64f;
                            float bh = 0.16f + Hg(x, y, i * 7 + 3) * 0.20f;
                            Raylib.DrawCube(new Vector3(bx, bh * 0.5f, bz), 0.07f, bh, 0.07f,
                                            Known(Pal.RGBA(52, 104 + (int)(Hg(x, y, i) * 40), 58), f));
                        }
                        break;
                    case GroundKind.Ice:
                        // A drift is flat and it CATCHES the light — the one ground that is bright.
                        Raylib.DrawCube(c with { Y = 0.012f }, 0.98f, 0.02f, 0.98f,
                                        Known(Pal.RGBA(132, 168, 196), f));
                        break;
                    case GroundKind.Sand:
                        Raylib.DrawCube(c with { Y = 0.010f }, 0.98f, 0.02f, 0.98f,
                                        Known(Pal.RGBA(122, 96, 52), f));
                        break;
                    case GroundKind.Vent:
                        // Recessed and hot: the fissure reads as a cut in the plate with fire in it.
                        Raylib.DrawCube(c with { Y = 0.008f }, 0.96f, 0.02f, 0.96f, Known(Pal.RGBA(26, 14, 10), f));
                        for (int i = 0; i < 3; i++)
                        {
                            float ex = x + 0.24f + Hg(x, y, i * 11 + 4) * 0.52f;
                            float ez = y + 0.24f + Hg(x, y, i * 11 + 5) * 0.52f;
                            Raylib.DrawCube(new Vector3(ex, 0.03f, ez), 0.16f, 0.03f, 0.16f,
                                            Known(Pal.RGBA(196, 88, 30), f));
                        }
                        break;
                }
            }
    }

    // ── The unit pass: CHIPS, not map pins ───────────────────────────────────────────────────
    /// The tallest solid standing on a tile (plateau + whatever sits on it), in world units.
    /// Used by the occlusion test — this is "what could hide something".
    static float SolidTop(Grid g, int x, int y)
    {
        if (!g.InBounds(x, y)) return 0f;
        if (Terrain.Enabled && g.Ground != null && g.Ground[x, y] == GroundKind.Rift) return 0f;
        float h = TierH * g.Height[x, y];
        var t = g.Tiles[x, y];
        if (t == TileType.LowCover) h += LowH;
        else if (t == TileType.HighCover) h += HighH;
        else if (g.Barrel[x, y]) h += 0.64f;
        return h;
    }

    /// Is this world point visible from the camera, or is a solid in the way?
    ///
    /// The CHIP itself needs no help — it is real 3D geometry, so the depth buffer occludes it
    /// correctly and for free. This exists for the GLYPH on its top face, which is 2D drawn after
    /// EndMode3D and therefore not depth-tested. Marching the view ray is exact enough and cheap:
    /// orthographic means one shared direction for the whole board, so this is a short walk over
    /// tile heights, not a raycast against geometry.
    static bool VisibleFrom(Grid g, Vector3 p, Vector3 toCamera)
    {
        for (float t = 0.55f; t < 48f; t += 0.2f)
        {
            Vector3 q = p + toCamera * t;
            int tx = (int)MathF.Floor(q.X), tz = (int)MathF.Floor(q.Z);
            if (!g.InBounds(tx, tz)) return true;          // ray left the board — nothing left to hide it
            if (q.Y < SolidTop(g, tx, tz) - 0.03f) return false;
        }
        return true;
    }

    /// A soldier reads as a CHIP resting on the projection — a translucent disc floating just above
    /// its tile with a light pooled underneath and its marker on the top face. Not a map pin: a pin
    /// says "a location on a diagram", a chip says "a piece on a table", and the second is the thing
    /// a hologram operator is looking at.
    /// One soldier chip. Modelled as a shallow CUP, not a plain disc: an outer wall rising a little
    /// above a recessed inner face. That lip is what makes it read as a machined token rather than a
    /// coloured circle, and it is the shape that catches an edge highlight.
    static void Chip(Grid g, Unit u, bool ghost)
    {
        bool friend = u.Team == Team.Player;
        Color ring = u.IsVip ? Pal.VipGold : (friend ? Pal.Friend : Pal.Elite);
        Color dk = u.IsVip ? Pal.VipDk : (friend ? Pal.FriendDk : Pal.EliteDk);

        var w = ChipWorld(g, u);
        float baseY = w.Y;
        float cx = w.X, cz = w.Z;
        float y = baseY + ChipFloat;

        // A ring, made by overdraw: Raylib has no annulus, and DrawCylinderWires is not one either
        // — it draws a vertical line per slice, which reads as gear teeth. That hatching WAS the
        // prominent-lines artifact on the chip edges.
        void Ring(float atY, float rad, float thick, Color c, float a, Color inner, float innerA)
        {
            Raylib.DrawCylinder(new Vector3(cx, atY, cz), rad, rad, 0.004f, 44, Fade(c, a));
            Raylib.DrawCylinder(new Vector3(cx, atY + 0.003f, cz), rad - thick, rad - thick, 0.004f, 44, Fade(inner, innerA));
        }

        if (ghost)
        {
            // Two thin rings and nothing else: "someone is there, behind this".
            var g0 = new Vector3(cx, y + 0.012f, cz);
            Annulus(g0, ChipR * 0.86f, ChipR * 0.93f, 32, 0f, Fade(ring, 0.35f));
            Annulus(g0 with { Y = y + ChipH }, ChipR * 0.86f, ChipR * 0.93f, 32, 0f, Fade(ring, 0.35f));
            return;
        }

        // light pooled on the tile: three stacked discs rather than one, so it falls off toward the
        // edge instead of reading as a flat sticker
        Raylib.DrawCylinder(new Vector3(cx, baseY + 0.055f, cz), 0.48f, 0.48f, 0.004f, 32, Fade(ring, 0.16f));
        Raylib.DrawCylinder(new Vector3(cx, baseY + 0.060f, cz), 0.38f, 0.38f, 0.004f, 32, Fade(ring, 0.26f));
        Raylib.DrawCylinder(new Vector3(cx, baseY + 0.065f, cz), 0.24f, 0.24f, 0.004f, 32, Fade(ring, 0.40f));

        // The lip stays a drawn RING rather than lathed geometry: it is a highlight, and it is what
        // keeps the chip legible at full-board zoom where the whole mesh is a few pixels tall.
        Ring(y + 0.135f, ChipR * 0.885f, 0.048f, ring, 0.9f, dk, 0.95f);
    }

    static Model _chipModel;
    static bool _chipReady;

    /// Lazy because a mesh upload needs a live GL context, which does not exist at type init.
    /// LoadModelFromMesh rather than a bare Mesh + Material: DrawModel sets up the material,
    /// transform and shader state itself, where hand-rolled DrawMesh calls interleaved with rlgl's
    /// batched primitives left state the batch then drew under — visible as huge coloured wedges at
    /// exactly the yaws where more chips were occluded (so more batched ghost geometry preceded the
    /// mesh draws). The mesh data was never wrong: 1728/1728 verts, bbox +-0.38, counts correct.
    static void EnsureChipMesh()
    {
        if (_chipReady) return;
        _chipModel = Raylib.LoadModelFromMesh(Mesh3D.Lathe(Mesh3D.ChipProfile, 48));
        _chipReady = true;
    }

    /// THE 3D HALF — must be called INSIDE BeginMode3D. (It was not, the first time: the cylinder
    /// calls landed outside the 3D pass and every chip silently vanished, leaving only the 2D
    /// glyphs floating on an empty board. Raylib does not complain; it just draws nothing.)
    ///
    /// THE X-RAY PASS, and why it needs no shader. The obvious idea — a shader making the BLOCKS
    /// translucent — is the wrong lever: it would mean you always see through walls, which throws
    /// away the occlusion the view exists to give. The effect belongs on the CHIP.
    ///
    /// Two passes, ordered, and the result is exact PER PIXEL:
    ///   1. GHOST with the depth test OFF, so it paints over whatever is in front of it.
    ///   2. SOLID with the depth test ON, which covers the ghost everywhere the chip is genuinely
    ///      visible and leaves it standing everywhere the chip is not.
    /// So a chip half behind a wall is half solid and half x-ray, on the exact pixel boundary, with
    /// no depth-function control (which Raylib does not expose) and no shader.
    ///
    /// Rlgl.DrawRenderBatchActive() before each state change is NOT optional: Raylib batches draw
    /// calls, so flipping depth state without flushing applies it to geometry already queued.
    /// P30 — A HOSTILE IS ONLY DRAWN WHERE THE SQUAD CAN SEE IT.
    ///
    /// The first build of the discovery layer gated TERRAIN and forgot the units, so on a big
    /// board the enemy chips sat out in the black, plainly visible on ground nobody had scanned.
    /// That does not merely leak information, it defeats the entire mechanic: an operator who can
    /// see every hostile has no reason to care what the terrain memory says.
    ///
    /// VISIBLE only, never REMEMBERED: terrain that was seen an hour ago is still where it was,
    /// but a soldier who was seen an hour ago has moved. Drawing a stale hostile at a stale tile
    /// would be an outright lie rather than an honest memory. Friendlies are always drawn — HQ
    /// knows where it sent its own people.
    static bool Shown(Unit u) => Vision.Shows(u);

    public static void DrawChips(Grid g, List<Unit> units)
    {
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableDepthTest();
        Rlgl.DisableDepthMask();     // the ghost must not write depth or it occludes the solid pass
        foreach (var u in units) if (u.Alive && Shown(u)) Chip(g, u, ghost: true);
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();
        Rlgl.EnableDepthTest();

        foreach (var u in units) if (u.Alive && Shown(u)) Chip(g, u, ghost: false);

        // MESH DRAWS GO TOGETHER, ONCE — never interleaved with batched primitives.
        // Raylib has two drawing paths that do not mix freely: DrawCube/DrawCylinder queue into
        // rlgl's vertex batch under the default shader, while DrawMesh binds its own VAO and shader
        // and draws immediately. Interleaving them per-unit left the batch drawing under the mesh's
        // shader state and painted huge garbage wedges across the frame. One flush, every mesh, one
        // flush back is both correct and cheaper than 2N context switches.
        EnsureChipMesh();
        Rlgl.DrawRenderBatchActive();
        foreach (var u in units)
        {
            if (!u.Alive || !Shown(u)) continue;
            bool friend = u.Team == Team.Player;
            Color dk = u.IsVip ? Pal.VipDk : (friend ? Pal.FriendDk : Pal.EliteDk);
            var cw = ChipWorld(g, u);
            Raylib.DrawModel(_chipModel, cw with { Y = cw.Y + ChipFloat }, 1f, Fade(dk, 0.97f));
        }
        Rlgl.DrawRenderBatchActive();
    }

    /// THE 2D HALF — the marker on each chip's top face, drawn after EndMode3D and therefore not
    /// depth-tested, so it carries the occlusion test itself.
    public static void DrawMarkers(Grid g, List<Unit> units, Camera3D cam)
    {
        Vector3 toCam = Vector3.Normalize(cam.Position - cam.Target);
        var order = new List<Unit>(units);
        order.Sort((a, b) => Vector3.Distance(cam.Position, ChipWorld(g, b))
                            .CompareTo(Vector3.Distance(cam.Position, ChipWorld(g, a))));
        Vector2 o = ToScreen(new Vector3(0, 0, 0), cam);
        float px = Vector2.Distance(o, ToScreen(new Vector3(1, 0, 0), cam));

        foreach (var u in order)
        {
            if (!u.Alive || !Shown(u)) continue;   // P30: no glyph for a hostile nobody can see
            var cw = ChipWorld(g, u);
            var top = cw with { Y = cw.Y + ChipFloat + ChipH + 0.05f };
            // Paired with the x-ray pass below the glyph: an occluded chip keeps its identity but
            // drops out of the foreground read, so you can see WHO is behind the wall without them
            // competing with the units you actually have eyes on.
            bool vis = VisibleFrom(g, top, toCam);
            float a = vis ? 1f : 0.45f;

            bool friend = u.Team == Team.Player;
            Color ring = u.IsVip ? Pal.VipGold : (friend ? Pal.Friend : Pal.Elite);
            Vector2 sp = ToScreen(top, cam);
            string ini = string.IsNullOrEmpty(u.Name) ? "?" : u.Name.Substring(0, 1);
            int fs = (int)MathF.Max(13f, px * 0.52f);
            Vector2 m = Cfg.Measure(ini, fs, 1f);
            Cfg.Text(ini, sp - m * 0.5f, fs, 1f, Fade(ring, a));
        }
    }

    // ── P46 THE PIECE CARRIES ITS STATE ──────────────────────────────────────────────────────
    /// A unit's own state — HP, ammo, stance, statuses — at the unit. For a hostile this is the only
    /// place on screen that says any of it: the roster strip is friendlies only.
    ///
    /// TWO PASSES, and the second one is not tidiness: the status CHIP row is opaque, and an opaque
    /// pill buried under a vertically adjacent body is decision-critical state lost. Both run
    /// over a list sorted back-to-front.
    public static void DrawUnitState(Game g, List<Unit> units, Camera3D cam)
    {
        var grid = g.Grid;
        var order = new List<Unit>(units);
        order.Sort((a, b) => Vector3.Distance(cam.Position, ChipWorld(grid, b))
                            .CompareTo(Vector3.Distance(cam.Position, ChipWorld(grid, a))));

        Vector2 Anchor(Unit u)
        {
            var cw = ChipWorld(grid, u);
            return ToScreen(cw with { Y = cw.Y + ChipFloat + ChipH + 0.05f }, cam);
        }

        foreach (var u in order)
        {
            if (!u.Alive || !Shown(u)) continue;
            bool friend = u.Team == Team.Player;
            Renderer.DrawUnitBadges(g, u, Anchor(u),
                                    u.Team == Team.Enemy && u.Cls == "ELITE", friend && u.IsVip);
        }
        foreach (var u in order)
        {
            if (!u.Alive || !Shown(u)) continue;
            Renderer.DrawUnitStatusChips(g, u, Anchor(u));
        }
    }

    /// One full projected frame. Caller owns BeginDrawing/EndDrawing.
    /// P31 — the room this board is IN: cover, plateaus and floor take their hue from it.
    public static Biome Scene = Biome.All[0];



    // ══════════════════ SIGHTLINE_PICKTEST ══════════════════
    /// THE INPUT PATH, ASSERTED. A projected view that draws beautifully and picks the wrong tile
    /// is not playable, and nothing else in this repository can tell the difference — every other
    /// check looks at pixels or at rules, and this is the seam BETWEEN them.
    ///
    /// (A) A ROUND TRIP over every tile of a board WITH PLATEAUS: project the centre of a tile's own
    /// top to a pixel with the camera the frame is drawn with, hand that pixel back to the picker,
    /// and get the same tile. Run at many camera states, because the failures that matter (an axis
    /// flipped, a half-tile offset, a height ignored) are invisible at one angle and obvious at
    /// another. At a shallow tilt a plateau genuinely hides the floor behind it; which tile a pixel
    /// should give is therefore decided by an independent fine march along the ray, never by the
    /// picker, and a hidden centre must give the tile that hides it.
    /// (E) THE WINDOW SIZE DOES NOT MATTER: the game draws at 1280x800 and scales, so the same game
    /// pixel gives the same tile, and the same tile the same pixel, in any window.
    ///
    /// Needs a real window, for (E).
    public static string PickSelfTest()
    {
        var fails = new System.Collections.Generic.List<string>();
        var g = new Grid();
        for (int x = 0; x < g.W; x++) for (int y = 0; y < g.H; y++) g.Tiles[x, y] = TileType.Floor;
        float savedP = PitchDeg, savedY = YawDeg, savedZ = Zoom;
        var savedPan = Pan;
        int checkedTiles = 0, raisedTiles = 0, hiddenTiles = 0;

        // Plateaus of both tiers: a block, a tier-2 redoubt inside a tier-1 step, lone pillars, and
        // raised tiles on all four edges and in two corners.
        for (int x = 3; x <= 6; x++) for (int y = 2; y <= 4; y++) g.Height[x, y] = 1;
        for (int x = 10; x <= 14; x++) for (int y = 5; y <= 8; y++) g.Height[x, y] = 1;
        for (int x = 11; x <= 13; x++) for (int y = 6; y <= 7; y++) g.Height[x, y] = 2;
        g.Height[8, 2] = 2; g.Height[8, 9] = 1; g.Height[0, 5] = 1; g.Height[g.W - 1, 3] = 2;
        g.Height[5, 0] = 2; g.Height[9, g.H - 1] = 2; g.Height[0, 0] = 1; g.Height[g.W - 1, g.H - 1] = 1;

        // The nearest column between this tile's top centre and the camera, or the tile itself.
        (int x, int y) Seen(int x, int y, Vector3 toCam)
        {
            var from = TileWorld(x, y, TierH * g.Height[x, y]);
            var hit = (x, y);
            for (float t = 0.002f; from.Y + toCam.Y * t <= TierH * 2f + 0.01f; t += 0.002f)
            {
                var q = from + toCam * t;
                int qx = (int)MathF.Floor(q.X), qy = (int)MathF.Floor(q.Z);
                if ((qx, qy) != (x, y) && g.InBounds(qx, qy) && q.Y < TierH * g.Height[qx, qy]) hit = (qx, qy);
            }
            return hit;
        }

        // P33 added ZOOM and PAN, and they are exactly the states a round-trip can break in a way
        // four fixed angles cannot see: both move the camera TARGET, which is the term the inverse
        // has to undo. The last four rows are the new ones.
        var states = new[]
        {
            (52f,   0f, 1f,   0f,  0f),
            (40f,  20f, 1f,   0f,  0f),
            (64f, -35f, 1f,   0f,  0f),
            (30f,  45f, 1f,   0f,  0f),
            (52f,   0f, 2.2f, 0f,  0f),          // zoomed, centred
            (52f,   0f, 2.2f, 3.5f, -2.5f),      // zoomed and panned, no yaw
            (44f,  30f, 3.5f, -4f,  3f),         // zoomed, panned and rotated — all three at once
            (22f, 135f, 1.8f, 2f,   2f),         // a shallow tilt past the pitch the board opens on
            (DefaultPitch, DefaultYaw, 1f, 0f, 0f),   // what every mission opens on
            (DefaultPitch, 120f, 1.5f, 1f, -1f), (DefaultPitch, 210f, 1f, 0f, 0f), (DefaultPitch, 300f, 1f, 0f, 0f),
            (PitchMin, 45f, 1f, 0f, 0f), (PitchMax, 90f, 1f, 0f, 0f),
        };

        foreach (var (pd, yd, z, panX, panY) in states)
        {
            PitchDeg = pd; YawDeg = yd; Zoom = z;
            Pan = new Vector2(panX, panY);
            ClampPan(g);                          // a state the player could not reach is not a test
            var cam = MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH);
            string tag = $"p{pd:0}/y{yd:0}/z{Zoom:0.0}/pan{Pan.X:0.0},{Pan.Y:0.0}";
            int bad = 0;
            for (int y = 0; y < g.H; y++)
                for (int x = 0; x < g.W; x++)
                {
                    var screen = ToScreen(TileWorld(x, y, TierH * g.Height[x, y]), cam);
                    var (ex, ey) = Seen(x, y, Vector3.Normalize(cam.Position - cam.Target));
                    checkedTiles++;
                    if (g.Height[x, y] > 0) raisedTiles++;
                    if ((ex, ey) != (x, y)) hiddenTiles++;
                    if (!PickTile(g, screen, cam, out int px, out int py) || px != ex || py != ey)
                        if (++bad <= 2) fails.Add($"{tag}: tile {x},{y} (tier {g.Height[x, y]}) picked as {px},{py}, the picture shows {ex},{ey}");
                }
            if (bad > 2) fails.Add($"{tag}: {bad} tiles mis-picked in total");

            // A pixel well outside the board must be refused, not clamped to an edge tile — a
            // picker that clamps makes the whole HUD margin act like a live board click.
            var far = ToScreen(new Vector3(g.W + 25f, 0f, g.H + 25f), cam);
            if (PickTile(g, far, cam, out _, out _)) fails.Add($"{tag}: a point off the board picked a tile");
        }

        if (hiddenTiles == 0) fails.Add("no camera state hid a tile behind a plateau — the occlusion half tests nothing");
        if (hiddenTiles > checkedTiles / 4) fails.Add($"{hiddenTiles} of {checkedTiles} tiles are hidden — the round trip is mostly occluders");

        // ── Leg (E): the window size.
        {
            PitchDeg = DefaultPitch; YawDeg = DefaultYaw; Zoom = 1.4f; Pan = Vector2.Zero;
            var cam = MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH);
            var ask = new[] { new Vector2(420f, 260f), new Vector2(640f, 366f), new Vector2(810f, 470f) };
            List<(Vector2 s, int x, int y)> Read()
            {
                var o = new List<(Vector2, int, int)>();
                foreach (var a in ask) { PickTile(g, a, cam, out int x, out int y); o.Add((ProjectBoardPx(Util.TileCenter(4, 4), cam), x, y)); }
                return o;
            }
            var native = Read();
            Raylib.SetWindowSize(960, 700);
            for (int i = 0; i < 5; i++) { Raylib.BeginDrawing(); Raylib.EndDrawing(); }
            if (Raylib.GetScreenWidth() == Cfg.ScreenW) fails.Add("(E) the window did not resize — the leg tests nothing");
            var resized = Read();
            Raylib.SetWindowSize(Cfg.ScreenW, Cfg.ScreenH);
            for (int i = 0; i < 5; i++) { Raylib.BeginDrawing(); Raylib.EndDrawing(); }
            for (int i = 0; i < ask.Length; i++)
                if (native[i] != resized[i])
                    fails.Add($"(E) in a 960x700 window pixel {ask[i].X:0},{ask[i].Y:0} picks {resized[i].x},{resized[i].y} (natively {native[i].x},{native[i].y}) and tile 4,4 projects to {resized[i].s.X:0},{resized[i].s.Y:0} (natively {native[i].s.X:0},{native[i].s.Y:0})");
        }

        // The pan legs ask whether the ground moved with the hand, which is only one question on
        // flat ground: over a step the same drag legitimately uncovers a different tile.
        Array.Clear(g.Height);

        // ── Leg (B): the PAN CONTRACT. A drag has to move the BOARD under the hand, so the tile
        // under a pixel before the drag must be the tile under pixel+delta after it. This is what
        // the yaw rotation and the 1/sin(pitch) term in DragPan are FOR, and neither of them is
        // visible to the round-trip above, which never calls DragPan at all.
        foreach (var (pd, yd) in new[] { (52f, 0f), (40f, 60f), (30f, -120f), (70f, 210f) })
        {
            PitchDeg = pd; YawDeg = yd; Zoom = 2.5f; Pan = Vector2.Zero;
            var cam0 = MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH);
            var anchor = new Vector2(Cfg.ScreenW * 0.5f, Cfg.ScreenH * 0.5f);
            if (!PickTile(g, anchor, cam0, out int bx, out int by)) { fails.Add($"pan p{pd:0}/y{yd:0}: centre picked nothing"); continue; }

            var delta = new Vector2(60f, 40f);
            DragPan(g, delta, PixelsPerUnit(cam0));
            var cam1 = MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH);
            if (!PickTile(g, anchor + delta, cam1, out int ax, out int ay))
                fails.Add($"pan p{pd:0}/y{yd:0}: dragged point picked nothing");
            else if (ax != bx || ay != by)
                fails.Add($"pan p{pd:0}/y{yd:0}: board slipped under the drag — {bx},{by} -> {ax},{ay}");
        }

        // ── Leg (C): the clamp. At zoom 1 the whole board is framed, so there is nowhere to pan
        // and Pan must collapse to zero rather than drifting the board off one edge.
        Zoom = 1f; Pan = new Vector2(9f, -9f); ClampPan(g);
        if (Pan != Vector2.Zero) fails.Add($"clamp: zoom 1 left pan at {Pan.X:0.0},{Pan.Y:0.0}");
        Zoom = 3f; Pan = new Vector2(999f, -999f); ClampPan(g);
        float limX = g.W * 0.5f * (1f - 1f / 3f), limY = g.H * 0.5f * (1f - 1f / 3f);
        if (MathF.Abs(Pan.X - limX) > 0.01f || MathF.Abs(Pan.Y + limY) > 0.01f)
            fails.Add($"clamp: zoom 3 let pan reach {Pan.X:0.00},{Pan.Y:0.00} (limit {limX:0.00},{limY:0.00})");

        // ── Leg (D): ResetCamera returns EVERY term, not the two it started life with. A reset
        // that forgets zoom or pan strands the player looking at a corner with no way back.
        PitchDeg = 11f; YawDeg = 123f; Zoom = 3.4f; Pan = new Vector2(4f, 4f);
        ResetCamera();
        if (PitchDeg != DefaultPitch || YawDeg != DefaultYaw || Zoom != 1f || Pan != Vector2.Zero)
            fails.Add($"reset: left p{PitchDeg:0}/y{YawDeg:0}/z{Zoom:0.0}/pan{Pan.X:0.0},{Pan.Y:0.0}");

        PitchDeg = savedP; YawDeg = savedY; Zoom = savedZ; Pan = savedPan;
        return fails.Count == 0
            ? $"PICKTEST: PASS ({checkedTiles} tile round-trips over {states.Length} camera states, {raisedTiles} of them raised and {hiddenTiles} hidden behind a plateau; window-size/pan/clamp/reset legs OK)"
            : "PICKTEST: FAIL\n  " + string.Join("\n  ", fails);
    }

    // ══════════════════ P34 — THE BRIDGE'S SELF-TEST ══════════════════
    /// What this pins, and why each leg exists.
    ///
    /// (A) THE rlgl MATRIX CONVENTION. `Rlgl.MultMatrixf` wants the TRANSPOSE of the
    ///     System.Numerics layout — translation in M14/M24, not M41/M42 — and nothing in the type
    ///     system says so. Passed the wrong way it does not throw and does not warn: the whole Fx
    ///     layer simply draws at the board's top-left corner, which is a plausible-looking bug to
    ///     chase for an hour. CLAUDE.md's Raylib gotchas list is full of this class, so the leg
    ///     DRAWS A PIXEL THROUGH THE REAL STACK and reads the framebuffer back, rather than
    ///     asserting arithmetic that would agree with itself either way.
    /// (B) THE MAP IS THE CAMERA'S. `ProjectBoardPx(TileCenter(x,y))` must equal
    ///     `ToScreen(TileWorld(x,y, FxPlaneY))` for every tile — i.e. the affine shortcut
    ///     agrees with Raylib's own projection, at every camera state, or a tracer lands one tile
    ///     off at yaw 45 and nowhere else.
    /// (C) SHAKE MOVES THE IMAGE BY THE SHAKE. `ApplyShake` folds a pixel offset into a 3D camera
    ///     through its own screen axes; the leg projects a fixed world point with and without it
    ///     and checks the screen delta IS the offset asked for. Sign errors here are invisible in
    ///     a still frame and read as "the shake feels wrong" in motion.
    /// (D) THE BRIDGE AND THE BOARD SHAKE TOGETHER. The matrix is built from the shaken camera on
    ///     purpose; if it were built from the unshaken one, the board would shake and every tracer
    ///     over it would stand still. The leg checks the bridge's own output moved by the same
    ///     amount as (C).
    ///
    /// Needs a real window: two of the four legs read the live framebuffer.
    public static string FxBridgeSelfTest()
    {
        var fails = new System.Collections.Generic.List<string>();
        var g = new Grid();
        for (int x = 0; x < g.W; x++) for (int y = 0; y < g.H; y++) g.Tiles[x, y] = TileType.Floor;
        float savedP = PitchDeg, savedY = YawDeg, savedZ = Zoom; var savedPan = Pan;

        // ── (A) the convention, measured through the real stack.
        {
            PitchDeg = 52f; YawDeg = 0f; Zoom = 1f; Pan = Vector2.Zero;
            var cam = MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH);
            var probe = Util.TileCenter(g.W / 2, g.H / 2);
            var want = ProjectBoardPx(probe, cam);

            Raylib.BeginDrawing();
            Raylib.ClearBackground(Pal.RGBA(0, 0, 0));
            Rlgl.PushMatrix();
            Rlgl.MultMatrixf(BoardPxMatrix(cam));
            Raylib.DrawRectangle((int)probe.X - 3, (int)probe.Y - 3, 7, 7, Pal.RGBA(255, 0, 255));
            Rlgl.PopMatrix();
            Raylib.EndDrawing();

            var img = Raylib.LoadImageFromScreen();
            var hit = Raylib.GetImageColor(img, (int)want.X, (int)want.Y);
            if (hit.R < 200 || hit.B < 200)
                fails.Add($"(A) nothing drawn at the projected point {want.X:0},{want.Y:0} — rlgl matrix convention");
            Raylib.UnloadImage(img);
        }

        // ── (B) the affine shortcut against Raylib's own projection, at five camera states.
        foreach (var (pd, yd, z, pnx, pny) in new[]
                 { (52f, 0f, 1f, 0f, 0f), (40f, 45f, 1f, 0f, 0f), (22f, -100f, 1f, 0f, 0f),
                   (52f, 0f, 2.4f, 3f, -2f), (70f, 210f, 1.8f, -2f, 2f) })
        {
            PitchDeg = pd; YawDeg = yd; Zoom = z; Pan = new Vector2(pnx, pny); ClampPan(g);
            var cam = MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH);
            float worst = 0f; int wx = -1, wy = -1;
            for (int y = 0; y < g.H; y++)
                for (int x = 0; x < g.W; x++)
                {
                    var viaBridge = ProjectBoardPx(Util.TileCenter(x, y), cam);
                    var viaRaylib = ToScreen(TileWorld(x, y, FxPlaneY), cam);
                    float d = Vector2.Distance(viaBridge, viaRaylib);
                    if (d > worst) { worst = d; wx = x; wy = y; }
                }
            if (worst > 0.05f)
                fails.Add($"(B) p{pd:0}/y{yd:0}/z{z:0.0}: bridge and GetWorldToScreen disagree by {worst:0.000}px at tile {wx},{wy}");
        }

        // ── (C) + (D) shake, on the camera and through the bridge.
        {
            PitchDeg = 52f; YawDeg = 37f; Zoom = 1f; Pan = Vector2.Zero;
            var probeWorld = TileWorld(g.W / 2, g.H / 2, FxPlaneY);
            var probePx = Util.TileCenter(g.W / 2, g.H / 2);
            var calm = MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH);
            var calmScreen = ToScreen(probeWorld, calm);
            var calmBridge = ProjectBoardPx(probePx, calm);

            var shake = new Vector2(9f, -5f);
            var shook = MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH);
            ApplyShake(ref shook, shake, 0f);
            var moved = ToScreen(probeWorld, shook) - calmScreen;
            if (Vector2.Distance(moved, shake) > 0.2f)
                fails.Add($"(C) shake {shake.X:0},{shake.Y:0} moved the image by {moved.X:0.0},{moved.Y:0.0}");

            var movedBridge = ProjectBoardPx(probePx, shook) - calmBridge;
            if (Vector2.Distance(movedBridge, moved) > 0.05f)
                fails.Add($"(D) the board moved {moved.X:0.0},{moved.Y:0.0} and the Fx bridge moved {movedBridge.X:0.0},{movedBridge.Y:0.0}");

            // the zoom punch is a pure extent scale — bigger pulse, tighter frame, never a shift
            var punched = MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH);
            float beforeFov = punched.FovY;
            ApplyShake(ref punched, Vector2.Zero, 0.25f);
            if (MathF.Abs(punched.FovY - beforeFov / 1.25f) > 0.001f)
                fails.Add($"(C) a 0.25 zoom punch took FovY {beforeFov:0.000} to {punched.FovY:0.000}");
            if (punched.Position != calm.Position || punched.Target != calm.Target)
                fails.Add("(C) the zoom punch moved the camera as well as its extent");
        }

        // ── (E) P35: THE TEXT ESCAPE. Three claims, and the middle one is the subtle one.
        //   1. A glyph drawn under the bridge lands at the PROJECTED position, upright — not at the
        //      raw board pixel, and not sheared into the transform with everything else.
        //   2. `Cfg.Measure` reports widths in BOARD space, such that a call site centring by
        //      `pos -= Measure/2` gets EXACTLY the screen-space offset it meant. Stated as the
        //      identity it is: project(p - unmap(v)) == project(p) - v. Skip this and every centred
        //      label slides half its own width diagonally at yaw 45 while looking perfect at yaw 0.
        //   3. EndBridge disarms. A leaked escape would project the HUD.
        {
            PitchDeg = 44f; YawDeg = 62f; Zoom = 1f; Pan = Vector2.Zero;
            var cam = MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH);
            // Pick the tile whose projected position is FURTHEST from its raw board pixel, and
            // refuse to run the ink half unless that distance is large compared with the glyph.
            // At the board's centre the two coincide to within a glyph's width, and a leg that
            // looks for ink "here but not there" when here and there overlap proves nothing.
            Vector2 anchor = Vector2.Zero, want = Vector2.Zero; float far = -1f;
            for (int y = 0; y < g.H; y++)
                for (int x = 0; x < g.W; x++)
                {
                    var raw = Util.TileCenter(x, y);
                    var prj = ProjectBoardPx(raw, cam);
                    float d = Vector2.Distance(raw, prj);
                    if (d > far) { far = d; anchor = raw; want = prj; }
                }
            if (far < 120f) fails.Add($"(E) no tile projects further than {far:0}px from its board pixel — the ink leg would be vacuous");

            Raylib.BeginDrawing();
            Raylib.ClearBackground(Pal.RGBA(0, 0, 0));
            BeginBridge(cam);

            if (Cfg.TextProject == null || Cfg.TextUnmap == null)
                fails.Add("(E) BeginBridge did not arm the text escape");
            else
            {
                if (Vector2.Distance(Cfg.TextProject(anchor), want) > 0.05f)
                    fails.Add("(E) the armed projector disagrees with ProjectBoardPx");
                foreach (var v in new[] { new Vector2(40f, 0f), new Vector2(0f, 17f), new Vector2(-23f, 9f) })
                {
                    var lhs = ProjectBoardPx(anchor - Cfg.TextUnmap(v), cam);
                    var rhs = want - v;
                    if (Vector2.Distance(lhs, rhs) > 0.05f)
                        fails.Add($"(E) unmap is not the inverse: a {v.X:0},{v.Y:0} screen offset came back as {(want - lhs).X:0.0},{(want - lhs).Y:0.0}");
                }
            }
            // The expected UPRIGHT screen extent, measured through the same font and the same size
            // the escape is about to draw at. Taken from Raylib directly rather than from
            // Cfg.Measure, which under the bridge deliberately answers in BOARD space — and rather
            // than from a constant, because this self-test runs before the game loads its atlases
            // and a hard-coded 60x24 measures a font that is not there.
            float escScale = Cfg.TextScale;
            var flatSize = Raylib.MeasureTextEx(Cfg.FontFor(24f), "HHHH", Cfg.Scaled(24f) * escScale, 1f);
            Cfg.Text("HHHH", anchor, 24f, 1f, Pal.RGBA(255, 0, 255));
            EndBridge();
            Raylib.EndDrawing();

            if (Cfg.TextProject != null || Cfg.TextUnmap != null || Cfg.TextScale != 1f)
                fails.Add("(E) EndBridge left the text escape armed");

            // THE INK LEG MEASURES SHAPE, NOT POSITION, and that is the whole point. Without the
            // escape the glyph still lands near the projected anchor — the pushed matrix takes it
            // there — so "is there ink here" cannot tell the two apart and a leg written that way
            // passes with the escape deleted. What the escape actually buys is that the glyph is
            // UPRIGHT, so the claim is about its ink BOUNDING BOX: at yaw 62 / pitch 44 a 4-glyph
            // run measures about 50x20 drawn upright and about 49x45 sheared into the ground plane.
            // The width barely moves. The HEIGHT is the discriminator, so that is what is asserted.
            var img = Raylib.LoadImageFromScreen();
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            for (int dy = -120; dy <= 120; dy++)
                for (int dx = -120; dx <= 120; dx++)
                {
                    int px = (int)want.X + dx, py = (int)want.Y + dy;
                    if (px < 0 || py < 0 || px >= Cfg.ScreenW || py >= Cfg.ScreenH) continue;
                    var c = Raylib.GetImageColor(img, px, py);
                    if (c.R <= 150 || c.B <= 150) continue;
                    if (px < minX) minX = px; if (px > maxX) maxX = px;
                    if (py < minY) minY = py; if (py > maxY) maxY = py;
                }
            Raylib.UnloadImage(img);

            if (maxX < minX) fails.Add($"(E) no glyph ink anywhere near the projected anchor {want.X:0},{want.Y:0}");
            else
            {
                float inkH = maxY - minY + 1, inkW = maxX - minX + 1;
                float wantH = flatSize.Y, wantW = flatSize.X;
                if (inkH > wantH * 1.5f)
                    fails.Add($"(E) the glyph is {inkH:0}px tall against {wantH:0} upright — it was drawn INTO the transform, sheared");
                if (inkW < wantW * 0.6f || inkW > wantW * 1.6f)
                    fails.Add($"(E) the glyph is {inkW:0}px wide against {wantW:0} expected");
            }
        }

        PitchDeg = savedP; YawDeg = savedY; Zoom = savedZ; Pan = savedPan;
        return fails.Count == 0
            ? "FXBRIDGETEST: PASS (rlgl convention drawn and read back; bridge matches GetWorldToScreen within 0.05px on 990 tiles over 5 camera states; shake and punch pinned; text escapes the matrix and Measure inverts it)"
            : "FXBRIDGETEST: FAIL\n  " + string.Join("\n  ", fails);
    }

    // ══════════════════ P32 — PLAYABLE: PICKING AND OVERLAYS ══════════════════
    /// Screen pixel -> board tile, through the camera: the first tile COLUMN the view ray enters on
    /// its way down.
    ///
    /// A tile's surface is at TierH * Height, and one screen pixel lies over a different tile at each
    /// height, so the answer depends on what is standing there. The ray is walked tile by tile from
    /// the board's highest tier to the floor, and the first tile whose top it reaches wins — which is
    /// the one drawn nearest the camera. A plateau's side wall picks the plateau. Orthographic: the
    /// direction is the same for every pixel, so there is no perspective term and no epsilon.
    ///
    /// Cover, barrels and chips do not take part: a tile is picked by its FLOOR, so ground behind a
    /// high wall stays clickable.
    public static bool PickTile(Grid g, Vector2 screen, Camera3D cam, out int tx, out int ty)
    {
        tx = ty = -1;
        var r = ToRay(screen, cam);
        var d = r.Direction;
        if (d.Y > -1e-6f) return false;

        int maxTier = 0;
        for (int x = 0; x < g.W; x++) for (int y = 0; y < g.H; y++) maxTier = Math.Max(maxTier, g.Height[x, y]);

        float t = (TierH * maxTier - r.Position.Y) / d.Y, tFloor = -r.Position.Y / d.Y;
        var p = r.Position + d * t;
        int cx = (int)MathF.Floor(p.X), cy = (int)MathF.Floor(p.Z);
        int sx = d.X >= 0f ? 1 : -1, sy = d.Z >= 0f ? 1 : -1;
        while (true)
        {
            // where the ray leaves this tile, and how low it has got by then
            float ex = MathF.Abs(d.X) < 1e-6f ? float.MaxValue : (cx + (sx > 0 ? 1 : 0) - r.Position.X) / d.X;
            float ey = MathF.Abs(d.Z) < 1e-6f ? float.MaxValue : (cy + (sy > 0 ? 1 : 0) - r.Position.Z) / d.Z;
            float exit = MathF.Min(ex, ey);
            if (exit >= tFloor || r.Position.Y + d.Y * exit <= TierH * g.HeightAt(cx, cy))
            {
                // Off the board there is no column: keep walking until the floor plane.
                if (g.InBounds(cx, cy) || exit >= tFloor) break;
            }
            // Through a corner (every diagonal ray at a 45 degree orbit does it) the next tile is the
            // one opposite; stepping one axis at a time would test a tile the ray only grazes.
            bool corner = MathF.Abs(ex - ey) < 1e-3f;
            if (corner || ex < ey) cx += sx;
            if (corner || ey < ex) cy += sy;
        }
        tx = cx; ty = cy;
        return g.InBounds(tx, ty);
    }

    /// A flat quad on the ground plane. Overlays are drawn as REAL GEOMETRY rather than projected
    /// 2D, so they are depth-tested against the terrain for free — a move-range tile behind a wall
    /// is occluded by that wall without anyone writing an occlusion test.
    /// Harness only — DECALTEST leg (H) draws the interaction layer's own primitive.
    public static void GroundQuadPublic(int x, int y, float h, float inset, Color c) => GroundQuad(x, y, h, inset, c);

    static void GroundQuad(int x, int y, float h, float inset, Color c)
    {
        float a = x + inset, b = x + 1 - inset, p = y + inset, q = y + 1 - inset;
        Raylib.DrawTriangle3D(new(a, h, p), new(a, h, q), new(b, h, q), c);
        Raylib.DrawTriangle3D(new(a, h, p), new(b, h, q), new(b, h, p), c);
    }
    static void GroundOutline(int x, int y, float h, float inset, Color c)
    {
        float a = x + inset, b = x + 1 - inset, p = y + inset, q = y + 1 - inset;
        Raylib.DrawLine3D(new(a, h, p), new(b, h, p), c); Raylib.DrawLine3D(new(b, h, p), new(b, h, q), c);
        Raylib.DrawLine3D(new(b, h, q), new(a, h, q), c); Raylib.DrawLine3D(new(a, h, q), new(a, h, p), c);
    }

    /// The interactive feedback a tactics game cannot be played without: where can I go, what will
    /// I walk, what am I pointing at. Deliberately NOT a port of Renderer.cs's ~480 2D draw calls —
    /// this is the short list that turns "a picture of a board" into "a board you can act on", and
    /// everything else (roster, action bar, cards, numbers) is screen-space HUD that already works
    /// unchanged because it never knew about the board's projection in the first place.
    static void DrawOverlays(Game g)
    {
        float Top(int x, int y) => TierH * g.Grid.HeightAt(x, y) + 0.03f;

        // MOVE RANGE — every tile the selected soldier can reach this turn.
        if (g.MoveCost != null && g.Selected != null)
            for (int y = 0; y < g.Grid.H; y++)
                for (int x = 0; x < g.Grid.W; x++)
                {
                    if (g.MoveCost[x, y] < 0) continue;
                    if (Vision.At(x, y) == Vision.Unseen) continue;
                    bool dash = g.MoveCost[x, y] > g.Selected.MoveBudget;   // second-action reach
                    // Quiet FILL, legible EDGE. The move overlay is a plate lying on lit geometry,
                    // so a heavy alpha buries the terrain this view exists to show. Carry the
                    // information in the outline and let the fill only group it.
                    var c = dash ? Fade(Pal.Accent, 0.07f) : Fade(Pal.Friend, 0.09f);
                    GroundQuad(x, y, Top(x, y), 0.08f, c);
                    GroundOutline(x, y, Top(x, y) + 0.002f, 0.08f, Fade(dash ? Pal.Accent : Pal.Friend, 0.30f));
                }

        // PATH PREVIEW — the actual walk, not a straight line to the cursor.
        if (g.PathPreview.Count > 0)
        {
            Vector3 prev = default; bool have = false;
            foreach (var (px, py) in g.PathPreview)
            {
                var pt = new Vector3(px + 0.5f, Top(px, py) + 0.04f, py + 0.5f);
                if (have) Raylib.DrawLine3D(prev, pt, Pal.Accent);
                Raylib.DrawCube(pt, 0.10f, 0.02f, 0.10f, Pal.Accent);
                prev = pt; have = true;
            }
        }

        // HOVER — the tile under the cursor, always drawn last so it wins.
        if (g.HoverValid)
            GroundOutline(g.HoverX, g.HoverY, Top(g.HoverX, g.HoverY) + 0.006f, 0.02f, Pal.Txt);
    }

    // ══════════════════ P34 — THE BOARD-PIXEL BRIDGE ══════════════════
    /// The whole `Fx` layer and every `Anim` draw in this game work in BOARD-PIXEL space: the 2D
    /// coordinates `Util.TileCenter` produces, drawn inside `BeginMode2D`. That is thousands of
    /// lines across `Fx.cs`, `Anim.cs` and `Renderer.cs`, and porting it call-by-call to 3D was
    /// never going to happen — which is why the projected view shipped with no tracers, no floating
    /// damage numbers, no particles and no screen shake, i.e. with pillar 2 switched off.
    ///
    /// IT DOES NOT NEED PORTING, because the map is AFFINE. The projected camera is ORTHOGRAPHIC,
    /// so a ground-plane point maps to a screen point with no perspective divide: board pixel ->
    /// tile is a scale and an offset, tile -> screen is a fixed 2x2 (the camera's two ground axes,
    /// sheared by yaw and squashed by pitch) plus an offset. Compose them and the entire 2D layer
    /// is one matrix away from being correct in 3D.
    ///
    /// So `Fx` and the anims are drawn UNCHANGED, with that matrix pushed on rlgl's stack — the
    /// same mechanism `BeginMode2D` itself uses. A tracer between two tiles lands between those
    /// two tiles; an impact ring lies on the ground and is squashed by the pitch exactly as the
    /// ground is; dust drifts along the board, not up the screen.
    ///
    /// THE ONE THING THAT MUST NOT GO THROUGH IT IS TEXT. A floating damage number sheared into the
    /// ground plane is unreadable, and at yaw 45 it is a parallelogram. `Fx.ProjectText` gets the
    /// anchor projected and the glyphs drawn upright — see `Fx.DrawText`.
    ///
    /// Everything here rides at CHIP HEIGHT rather than at the floor, because the layer is almost
    /// all combat feedback (muzzles, tracers, impacts, blood) and combat happens at the height of
    /// the pieces, not under them.
    public const float FxPlaneY = ChipFloat + ChipH;

    /// rlgl wants the TRANSPOSE of the System.Numerics convention — translation in M14/M24, not
    /// M41/M42. Measured, not assumed: a translate-only matrix pushed the un-transposed way leaves
    /// the drawn rect at the origin. This is exactly the "version-volatile signature" class
    /// CLAUDE.md warns about, so the assertion lives in `FxBridgeSelfTest` rather than in a comment.
    public static Matrix4x4 BoardPxMatrix(Camera3D cam, float worldY = FxPlaneY)
    {
        BoardPxAxes(cam, worldY, out Vector2 ax, out Vector2 az, out Vector2 t);
        var m = new Matrix4x4();
        m.M11 = ax.X; m.M12 = az.X; m.M13 = 0f; m.M14 = t.X;
        m.M21 = ax.Y; m.M22 = az.Y; m.M23 = 0f; m.M24 = t.Y;
        m.M33 = 1f;
        m.M44 = 1f;
        return m;
    }

    /// The affine map, as its parts: screen = ax * boardPx.X + az * boardPx.Y + t.
    public static void BoardPxAxes(Camera3D cam, float worldY, out Vector2 ax, out Vector2 az, out Vector2 t)
    {
        var p0 = ToScreen(new Vector3(0f, worldY, 0f), cam);
        ax = (ToScreen(new Vector3(1f, worldY, 0f), cam) - p0) / Cfg.Tile;
        az = (ToScreen(new Vector3(0f, worldY, 1f), cam) - p0) / Cfg.Tile;
        t  = p0 - ax * Cfg.OriginX - az * Cfg.OriginY;
    }

    /// One board pixel through the bridge, for the call sites that need a POINT rather than a
    /// pushed transform (text anchors, anything measured before it is drawn).
    public static Vector2 ProjectBoardPx(Vector2 px, Camera3D cam, float worldY = FxPlaneY)
    {
        BoardPxAxes(cam, worldY, out Vector2 ax, out Vector2 az, out Vector2 t);
        return ax * px.X + az * px.Y + t;
    }

    /// An ISOTROPIC scale for things the bridge must not shear — glyph sizes, mostly. The map
    /// squashes one axis and not the other, so there is no single honest answer; the square root
    /// of the AREA scale is the one that keeps a number the same visual weight as the board it is
    /// floating over, at every pitch.
    public static float BoardPxScale(Camera3D cam, float worldY = FxPlaneY)
    {
        BoardPxAxes(cam, worldY, out Vector2 ax, out Vector2 az, out _);
        float area = MathF.Abs(ax.X * az.Y - ax.Y * az.X);
        return MathF.Sqrt(MathF.Max(area, 1e-6f));
    }

    /// Screen shake and the hit-stop zoom punch, applied to the board camera.
    ///
    /// A 3D camera has no offset or zoom field, so both are folded into the camera itself: the punch scales the
    /// orthographic extent, and the shake slides BOTH position and target along the camera's own
    /// screen-right and screen-up axes, which is the only offset that moves the image without
    /// turning the camera. `ppu` converts the shake's PIXELS into the world units those axes are in.
    ///
    /// Doing it on the camera rather than on the final image is what keeps the Fx bridge honest:
    /// the matrix is built FROM this camera, so the board and everything drawn over it shake
    /// together instead of sliding apart by the shake amount.
    public static void ApplyShake(ref Camera3D cam, Vector2 shakePx, float pulse)
    {
        if (pulse > 0.0001f) cam.FovY /= 1f + pulse;
        if (shakePx == Vector2.Zero) return;
        float ppu = Cfg.ScreenH / MathF.Max(cam.FovY, 0.001f);
        float yaw = YawDeg * MathF.PI / 180f, pitch = PitchDeg * MathF.PI / 180f;
        var right = new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw));
        var up    = new Vector3(-MathF.Sin(pitch) * MathF.Sin(yaw), MathF.Cos(pitch),
                                -MathF.Sin(pitch) * MathF.Cos(yaw));
        var d = right * (-shakePx.X / ppu) + up * (shakePx.Y / ppu);
        cam.Position += d;
        cam.Target += d;
    }

    /// The PLAYABLE frame: the same board the screenshot hook draws, plus the interaction layer.
    /// Called from Game.DrawBoardLayer; Hud.Draw runs after it.
    public static void DrawPlayable(Game g)
    {
        Raylib.ClearBackground(Pal.Bg);
        Vision.Stamp = g.Turn;          // P39: the clock a memory's AGE is measured against
        Vision.Refresh(g.Grid, AllUnits(g));
        g.RefreshContacts();            // P70: what a soldier can shoot is on the picture
        // Give cover that appeared since the last frame (a barricade, a wall shot down to rubble)
        // its visual identity. Idempotent, so no stamping site has to remember; `Variant` reads it.
        g.Grid.SeedCoverVolumes();
        var cam = MakeCamera(g.Grid, (float)Cfg.ScreenW / Cfg.ScreenH);
        ApplyShake(ref cam, g.Fx.ShakeOffset, g.CamPulse);
        BakeDecals(g);              // binds its own framebuffer — before BeginMode3D
        Raylib.BeginMode3D(cam);
        DrawTerrain(g.Grid);
        DrawDecalLayer(g.Grid);     // P44: the REGION half, as real ground geometry
        DrawOverlays(g);
        DrawChips(g.Grid, AllUnits(g));
        Raylib.EndMode3D();
        DrawMarkers(g.Grid, AllUnits(g), cam);
        DrawUnitState(g, AllUnits(g), cam);
        DrawFxLayer(g, cam);
    }

    // ── P44 THE DECAL LAYER ──────────────────────────────────────────────────────────────────
    /// PAINT ON A FLOOR IS OCCLUDED BY WHAT STANDS ON IT.
    ///
    /// P35 carried all 27 of `Renderer`'s board-feedback methods into this view through one affine
    /// bridge, drawn AFTER the 3D pass — so a threat zone painted straight over the wall standing
    /// in front of it, and every decal rode at `FxPlaneY` (chip height), which at a low camera
    /// reads as a disc hovering a foot off the ground. Those are one defect: half that list is not
    /// a layer OVER the board, it is paint ON it.
    ///
    /// The fix is not to re-author 27 methods as 3D geometry — that would throw away their noise
    /// textures, glyphs and labels, which is most of what they are. It is to bake the REGION half
    /// into a board-sized texture in its own board-pixel coordinates (where it is already
    /// written), and then draw that texture as ground geometry, ONE QUAD PER TILE AT THAT TILE'S
    /// OWN ELEVATION. Depth-testing then comes from the depth buffer for free, the decal steps up
    /// and down the plateaus with the floor, and not one `Renderer` call site changed.
    ///
    /// `Renderer.DrawGroundDecals` / `DrawAirOverlays` is where the split itself is argued.

    static RenderTexture2D _decal;
    static int _decalW, _decalH;

    /// Harness only: bake a solid magenta tile INSTEAD of the real overlays, so the occlusion and
    /// elevation claims can be measured against ink whose position and colour are known exactly
    /// rather than against whatever a live threat zone happened to paint.
    public static int DecalProbeX = -1, DecalProbeY = -1;

    public static uint DecalTextureId => _decal.Texture.Id;
    public static int DecalW => _decalW;
    public static int DecalH => _decalH;
    public static float DecalLiftPublic => DecalLift;

    /// Harness only — the two halves DECALTEST drives directly, so it can measure the bake and the
    /// draw separately instead of only through a whole frame.
    public static void BakeDecalsPublic(Game g) => BakeDecals(g);
    public static void DrawDecalLayerPublic(Grid g) => DrawDecalLayer(g);

    static void EnsureDecalTarget(Grid g)
    {
        int w = g.W * Cfg.Tile, h = g.H * Cfg.Tile;
        if (_decal.Id != 0 && _decalW == w && _decalH == h) return;
        if (_decal.Id != 0) Raylib.UnloadRenderTexture(_decal);
        _decal = Raylib.LoadRenderTexture(w, h);
        // The sheet is authored at one board pixel per texel and then stretched across whatever the
        // camera's zoom makes of a tile, so POINT filtering turns every decal into a staircase the
        // moment anybody zooms in. Bilinear costs nothing here and the layer is soft-edged paint.
        Raylib.SetTextureFilter(_decal.Texture, TextureFilter.Bilinear);
        _decalW = w; _decalH = h;
    }

    /// Render the region half into `_decal`, in BOARD PIXELS with the board's screen origin
    /// translated away — which is the coordinate system every one of those methods already draws
    /// in, so they need no argument and no rewrite.
    ///
    /// The re-entry at the end is load-bearing: see `Display.TargetBound`.
    static void BakeDecals(Game g)
    {
        EnsureDecalTarget(g.Grid);
        bool nested = Display.TargetBound;

        Raylib.BeginTextureMode(_decal);
        Raylib.ClearBackground(Pal.RGBA(0, 0, 0, 0));
        // ALPHA INTO A TRANSPARENT TARGET IS NOT THE DEFAULT BLEND, AND THE SYMPTOM IS SUBTLE.
        // Ordinary alpha blending writes dst.a = src.a, so a 50%-alpha decal drawn onto a cleared
        // (a=0) sheet lands as rgb*0.5 with a=0.5, and compositing THAT over the board halves it
        // again: every decal comes out at a quarter strength and the wave reads as "the overlays
        // got dimmer". The fix is separate factors — colour blends normally, alpha ACCUMULATES —
        // which leaves the sheet's colour premultiplied, so the quads below composite it with
        // AlphaPremultiply. GL constants spelled out: SRC_ALPHA / ONE_MINUS_SRC_ALPHA / ONE /
        // ONE_MINUS_SRC_ALPHA, FUNC_ADD both.
        Rlgl.SetBlendFactorsSeparate(0x0302, 0x0303, 1, 0x0303, 0x8006, 0x8006);
        Raylib.BeginBlendMode(BlendMode.CustomSeparate);
        Rlgl.PushMatrix();
        Rlgl.Translatef(-Cfg.OriginX, -Cfg.OriginY, 0f);
        _decalText.Clear();
        Cfg.TextSink = _decalText;          // labels are replayed upright by the AIR pass, not baked
        try
        {
            if (DecalProbeX >= 0)
                Raylib.DrawRectangle(Cfg.OriginX + DecalProbeX * Cfg.Tile, Cfg.OriginY + DecalProbeY * Cfg.Tile,
                                     Cfg.Tile, Cfg.Tile, Pal.RGBA(255, 0, 255, 255));
            else
                Renderer.DrawGroundDecals(g);
        }
        finally
        {
            // A LEAKED SINK IS WORSE THAN A LEAKED TRANSFORM: `TextProject` misplaces type, this
            // would make every string in the game disappear until the next bake. It is the one
            // global in this file worth a finally.
            Cfg.TextSink = null;
        }
        Rlgl.PopMatrix();
        Raylib.EndBlendMode();
        Raylib.EndTextureMode();

        if (nested) Raylib.BeginTextureMode(Display.ActiveTarget);
    }

    static readonly List<(string t, Vector2 pos, float size, float spacing, Color tint, bool title)> _decalText = new();

    /// Replay the labels the bake set aside, through the bridge, with the text escape armed — so
    /// they land upright at exactly the board position they occupied before P44.
    static void DrawDecalText()
    {
        foreach (var (t, pos, size, spacing, tint, title) in _decalText)
            if (title) Cfg.TitleText(t, pos, size, spacing, tint);
            else Cfg.Text(t, pos, size, spacing, tint);
    }

    /// The baked sheet, as one textured quad per tile at that tile's top.
    ///
    /// Per-tile rather than one board-sized quad for three reasons, all of which are the point:
    /// a single quad would have to pick ONE height and would sink into every plateau; it would
    /// paint over tiles nobody has looked at, and `Vision` is the one thing this view exists to
    /// respect; and a decal crossing a step SHOULD be cut by that step, because it is paint.
    static void DrawDecalLayer(Grid g)
    {
        var tex = _decal.Texture;
        if (tex.Id == 0) return;

        // A render texture is stored bottom-up, so v runs the other way. Measured, not assumed —
        // DECALTEST leg (C) puts the probe tile off-centre precisely so a flipped sheet fails.
        Raylib.BeginBlendMode(BlendMode.AlphaPremultiply);   // the sheet's colour is premultiplied
        // PAINT IS TESTED AGAINST DEPTH AND DOES NOT WRITE IT. A transparent fragment still writes
        // the depth buffer, and the sheet covers EVERY tile — so with the mask on, the quads sat
        // 0.005 above `DrawOverlays`' ground plates and silently swallowed the move range, the path
        // preview and the hover box: the whole interaction layer, gone, with nothing drawn over it.
        // Measured on the first build of this wave, and leg (H) is there so it cannot come back.
        Rlgl.DisableDepthMask();
        Rlgl.SetTexture(tex.Id);
        Rlgl.Begin(DrawMode.Quads);
        Rlgl.Color4ub(255, 255, 255, 255);
        for (int y = 0; y < g.H; y++)
            for (int x = 0; x < g.W; x++)
            {
                if (Vision.At(x, y) == Vision.Unseen) continue;
                if (Terrain.Enabled && g.Ground != null && g.Ground[x, y] == GroundKind.Rift) continue;
                float h = TierH * g.HeightAt(x, y) + DecalLift;
                float u0 = x / (float)g.W, u1 = (x + 1) / (float)g.W;
                float v0 = 1f - y / (float)g.H, v1 = 1f - (y + 1) / (float)g.H;
                // Same winding as GroundQuad, which is the one known-good ground facing here.
                Rlgl.TexCoord2f(u0, v0); Rlgl.Vertex3f(x,     h, y);
                Rlgl.TexCoord2f(u0, v1); Rlgl.Vertex3f(x,     h, y + 1);
                Rlgl.TexCoord2f(u1, v1); Rlgl.Vertex3f(x + 1, h, y + 1);
                Rlgl.TexCoord2f(u1, v0); Rlgl.Vertex3f(x + 1, h, y);
            }
        Rlgl.End();
        Rlgl.SetTexture(0);
        // AND THE FLUSH IS PART OF THE FIX, NOT TIDINESS. `Rlgl.End()` does not draw anything —
        // rlgl accumulates into a batch and submits it later (at `EndMode3D`, or whenever a texture
        // or blend change forces it). GL state is read AT SUBMIT TIME, so disabling the depth mask
        // and re-enabling it around the vertex calls left the mask ENABLED for every one of them
        // and changed nothing at all. Measured: leg (H) stayed red through exactly that version.
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();
        Raylib.EndBlendMode();
    }

    /// How far a decal floats over its tile's top. Big enough to beat depth precision at a 40-unit
    /// ortho camera, small enough that it still reads as paint rather than as a card.
    const float DecalLift = 0.035f;

    /// P34 — the 2D feedback layer, over the projected board, through the bridge.
    ///
    /// Drawn AFTER the 3D pass and therefore over everything, on purpose. There is nowhere else to put it:
    /// these are screen-space primitives with no depth, and the ground plane is opaque, so
    /// "under the board" means "invisible". Over reads as atmosphere between the operator and the
    /// hologram, which is what this view is supposed to be anyway.
    static void DrawFxLayer(Game g, Camera3D cam)
    {
        BeginBridge(cam);
        // P44: the REGION half has already been drawn as ground geometry inside the 3D pass, so
        // only the things genuinely ABOVE the board come through the bridge.
        DrawDecalText();
        Renderer.DrawAirOverlays(g);
        g.Fx.DrawAmbient();
        g.ActiveAnim?.Draw(g);
        g.Fx.Draw();
        g.Fx.DrawText();
        EndBridge();
    }

    /// P35 — push the bridge matrix AND arm the text escape, as one operation, because they are one
    /// operation: any code drawing under this transform may paint a glyph, and a glyph under this
    /// transform is a parallelogram. P34 shipped them apart (`Fx.ProjectText`, a special case for
    /// the one call site that was known to draw text), and the first overlay ported in P35 — EVAC,
    /// which paints a label — showed why that does not generalise.
    ///
    /// `TextUnmap` is the LINEAR part inverted, with no translation: it turns a screen-space
    /// measurement back into the board-space offset a centring call site is about to subtract. See
    /// the long note on `Cfg.TextProject`.
    public static void BeginBridge(Camera3D cam, float worldY = FxPlaneY)
    {
        BoardPxAxes(cam, worldY, out Vector2 ax, out Vector2 az, out Vector2 tr);
        Rlgl.PushMatrix();
        Rlgl.MultMatrixf(BoardPxMatrix(cam, worldY));

        float det = ax.X * az.Y - ax.Y * az.X;
        if (MathF.Abs(det) < 1e-6f) det = det < 0f ? -1e-6f : 1e-6f;   // degenerate only at pitch 0
        Cfg.TextProject = px => ax * px.X + az * px.Y + tr;
        Cfg.TextUnmap = v => new Vector2(( az.Y * v.X - az.X * v.Y) / det,
                                         (-ax.Y * v.X + ax.X * v.Y) / det);
        Cfg.TextScale = BoardPxScale(cam, worldY);
    }

    public static void EndBridge()
    {
        Cfg.TextProject = null;
        Cfg.TextUnmap = null;
        Cfg.TextScale = 1f;
        Rlgl.PopMatrix();
    }

    /// P33 — the camera's state, as one line of chrome. It exists because ORBIT costs the player
    /// "north": once the board is turned, a mission's deployment edge is no longer the bottom of
    /// the screen and there is nothing on the board itself to re-anchor to. The chip is drawn in
    /// the CHROME pass (Game.DrawHudLayer), not with the board, so it contributes nothing to the
    /// bloom — the same seam every other number in this game is on.
    ///
    /// It says nothing at rest. A line that is always there is a line nobody reads, and a camera
    /// sitting at its opening framing has nothing to report; the chip appears the moment one of
    /// the three terms leaves its default and names only the terms that moved.
    public static void DrawCameraChip()
    {
        var parts = new List<string>();
        // No degree sign: the baked atlases carry ASCII plus nine punctuation codepoints and U+00B0
        // is not one of them, so it paints as '?'. Adding it would repack both atlases and move
        // every glyph in the game for one cosmetic character.
        if (MathF.Abs(YawDeg - DefaultYaw) > 0.5f) parts.Add($"YAW {YawDeg:0} DEG");
        if (MathF.Abs(PitchDeg - DefaultPitch) > 0.5f) parts.Add($"TILT {PitchDeg:0} DEG");
        if (Zoom > 1.01f) parts.Add($"x{Zoom:0.0}");
        if (parts.Count == 0) return;

        string line = string.Join("   ", parts) + "   [C] RESET";
        // TOP RIGHT, under the END TURN plate. P33 put it bottom-left, which collides with the
        // fifth roster card — the VIP / CAPTIVE slot an ESCORT or RESCUE mission fills, so the one
        // objective whose asset you most need to see is the one it covers. The band under the top
        // bar is empty at every screen this view can be on, and the centred BONUS line stops well
        // short of it.
        var sz = Cfg.Measure(line, 14, 1f);
        int x = Cfg.ScreenW - (int)sz.X - 20, y = 52;
        Raylib.DrawRectangle(x - 8, y - 5, (int)sz.X + 16, (int)sz.Y + 10, Pal.RGBA(8, 12, 17, 170));
        Raylib.DrawRectangleLinesEx(new Rectangle(x - 8, y - 5, (int)sz.X + 16, (int)sz.Y + 10), 1f,
                                    Pal.RGBA(90, 130, 160, 110));
        Cfg.Text(line, new Vector2(x, y), 14, 1f, Pal.TxtDim);
    }

    public static List<Unit> AllUnitsPublic(Game g) => AllUnits(g);   // harness read


    static List<Unit> AllUnits(Game g)
    {
        var all = new List<Unit>(g.Players);
        all.AddRange(g.Enemies);
        return all;
    }

    public static void DrawFrame(Grid g, List<Unit> units)
    {
        Raylib.ClearBackground(Pal.Bg);
        Vision.Refresh(g, units);   // P30: what HQ knows, before anything is drawn from it
        var cam = MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH);
        Raylib.BeginMode3D(cam);
        DrawTerrain(g);
        DrawChips(g, units);      // real geometry: the depth buffer occludes these for free
        Raylib.EndMode3D();
        DrawMarkers(g, units, cam);

        string label = $"PITCH {PitchDeg:0} DEG   YAW {YawDeg:0} DEG";
        Cfg.Text(label, new Vector2(18, 14), 18, 1f, Pal.TxtDim);
    }
}
