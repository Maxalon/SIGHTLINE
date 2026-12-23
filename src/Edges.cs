using System;
using System.Numerics;

namespace Sightline;

/// ════════════════════ P28 — THE EDGE LAYER: WALLS BETWEEN TILES ════════════════════
/// A wall belongs on the BOUNDARY between two tiles, not on a tile of its own. A soldier can
/// hold either face of it, it blocks sight and gives cover, and it consumes no floor — which is
/// what a building wall actually is and what a `TileType.HighCover` tile can never be.
///
/// WHY THIS IS A GENERALISATION AND NOT A REWRITE. `Grid.GetCover` was already an edge model in
/// disguise: its `LevelAt(sx, sy)` asks "does the neighbouring tile have cover?", which is only
/// ever a proxy for "is there something on the edge between us?". A cover TILE is just an object
/// that blocks all four of its own edges at once. So the edge layer slots in underneath the
/// existing cover model rather than replacing it, and `Ai.cs` gains ZERO lines — exactly as C4
/// and P16 did, and for the same reason: both teams read one truth through
/// `Grid.GetCover` / `CostMap` / `HasLineOfSight`.
///
/// STORED ONCE PER EDGE. `Grid.EdgeV[x,y]` is the edge on the WEST side of tile (x,y);
/// `Grid.EdgeH[x,y]` is the edge on its NORTH side. Every boundary therefore has exactly one
/// home, so "the two tiles disagree about the wall between them" is not a bug that can be
/// written — it is a state that cannot be represented.
///
/// NOT A SAVE-FORMAT BREAK. `EdgeKind` is NOT one of the thirteen persisted-by-ordinal enums:
/// `Grid` never enters `SaveGame` (a mission is rebuilt from the map seed), so this enum may be
/// reordered freely. Verified by grep, not assumed.
public enum EdgeKind : byte
{
    None = 0,   // open boundary
    Low  = 1,   // waist high: stops a mover, gives LOW cover, you SEE and SHOOT over it
    High = 2,   // full height: stops a mover, gives HIGH cover, blocks sight
    Door = 3,   // an opening in a wall: passable, sight passes, and it shelters nobody
}

public static class Edges
{
    /// THE RESTORE FLAG (`SIGHTLINE_EDGES=0`). Off, every edge query answers `None`, so the board
    /// is the pre-P28 board exactly — not approximately. It gates the QUERIES rather than the
    /// arrays, so a harness that stamped edges by hand still gets the old behaviour.
    ///
    /// This is a LEVEL lever the moment a map actually declares an edge, so it severs the CRN
    /// stream like W1 did. Until then it is inert BY CONSTRUCTION: nothing builds an edge, so
    /// `Grid.AnyEdges` is false on every board and every predicate below short-circuits.
    public static bool Enabled = true;

    /// P40 — can a wall be knocked down? `SIGHTLINE_DESTRUCTEDGE=0` restores the pre-P40 board, in
    /// which a boundary is permanent. It exists because this is a GAMEPLAY lever and the house rule
    /// is that one which moves the CRN stream must be switchable so it can be attributed, and
    /// because it is the arm the AICOVTEST measurement below is read against.
    public static bool Destructible = true;

    /// Height in world units, for the 3D view. Mirrors View3D's own LowH/HighH so the projected
    /// board and the rules cannot disagree about what "high" means.
    public const float LowH = 0.55f, HighH = 1.9f;

    /// A mover is stopped by anything except an opening. Door is the only passable kind: it is
    /// the reason a building can have an inside worth entering.
    public static bool BlocksMove(EdgeKind e) => e == EdgeKind.Low || e == EdgeKind.High;

    /// Only a FULL-height wall stops sight. A low wall is the classic tactics trade — it protects
    /// you and it does not blind you — and a door is a hole.
    public static bool BlocksSight(EdgeKind e) => e == EdgeKind.High;

    /// The cover level this edge grants a defender standing against it, on the same 0/1/2 scale
    /// `Grid.CoverInfo.Level` already uses, so every downstream rule (flanking, the crit-vs-exposed
    /// bonus, high ground seeing over LOW cover, the HUD pip, `Ai`'s tile scoring) prices it with
    /// no second implementation to drift.
    public static int CoverLevel(EdgeKind e) => e == EdgeKind.High ? 2 : e == EdgeKind.Low ? 1 : 0;

    // ══════════════════ SIGHTLINE_EDGETEST ══════════════════
    /// The edge layer's whole contract, asserted on a bare grid rather than on a built mission,
    /// so a failure names a RULE and not a map.
    ///
    /// WHAT IT CANNOT SEE: it proves the three predicates agree with the table above; it cannot
    /// prove any MAP places a sensible wall, and it deliberately does not try — nothing builds an
    /// edge yet (see Mission), so the layer is campaign-inert by construction and this test is the
    /// only thing in the repository that exercises it at all.
    public static string SelfTest()
    {
        var fails = new System.Collections.Generic.List<string>();
        void Is(bool cond, string what) { if (!cond) fails.Add(what); }
        bool savedEnabled = Enabled;

        Grid Fresh()
        {
            var g = new Grid();
            for (int x = 0; x < g.W; x++) for (int y = 0; y < g.H; y++) g.Tiles[x, y] = TileType.Floor;
            g.ClearEdges();
            return g;
        }
        bool CanStep(Grid g, int x0, int y0, int x1, int y1)
        {
            var c = g.CostMap(x0, y0, null, out _, 4);      // 4 = one orthogonal step (2) with slack
            return c[x1, y1] >= 0 && c[x1, y1] <= 3;
        }
        bool Reaches(Grid g, int x0, int y0, int x1, int y1)
        { var c = g.CostMap(x0, y0, null, out _, 9999); return c[x1, y1] >= 0; }

        Enabled = true;

        // (A) A HIGH edge stops the step — and BOTH tiles stay floor. That separation is the
        //     entire reason the layer exists: a wall consumes no ground.
        {
            var g = Fresh(); g.SetEdgeV(5, 5, EdgeKind.High);
            Is(!CanStep(g, 4, 5, 5, 5), "A: high edge did not stop the step");
            Is(g.IsFloor(4, 5) && g.IsFloor(5, 5), "A: an edge wall consumed a tile");
            Is(Reaches(g, 4, 5, 5, 5), "A: a single wall segment SEVERED the board");
            Is(!g.HasLineOfSight(4, 5, 5, 5), "A: high edge did not stop sight");
            Is(!g.HasLineOfSight(5, 5, 4, 5), "A: high edge is not symmetric");
        }

        // (B) A LOW edge stops a mover, does NOT stop sight, and grants LOW cover.
        {
            var g = Fresh(); g.SetEdgeV(5, 5, EdgeKind.Low);
            Is(!CanStep(g, 4, 5, 5, 5), "B: low edge did not stop the step");
            Is(g.HasLineOfSight(4, 5, 5, 5), "B: low edge blocked sight");
            Is(g.GetCover(5, 5, 2, 5).Level == 1, "B: low edge did not give LOW cover");
        }

        // (C) A DOOR is a hole: passable, sight-permeable, shelters nobody.
        {
            var g = Fresh(); g.SetEdgeV(5, 5, EdgeKind.Door);
            Is(CanStep(g, 4, 5, 5, 5), "C: door blocked movement");
            Is(g.HasLineOfSight(4, 5, 5, 5), "C: door blocked sight");
            Is(g.GetCover(5, 5, 2, 5).Level == 0, "C: a door gave cover");
        }

        // (D) COVER IS DIRECTIONAL, and this is what makes a wall a wall rather than a buff.
        //     A wall on the NORTH edge shelters against fire from the north and not from the south.
        {
            var g = Fresh(); g.SetEdgeH(5, 5, EdgeKind.High);      // north face of (5,5)
            Is(g.GetCover(5, 5, 5, 1).Level == 2, "D: no cover from the sheltered side");
            Is(g.GetCover(5, 5, 5, 9).Level == 0, "D: wall sheltered the UNPROTECTED side");
            Is(g.GetCover(5, 5, 5, 9).Flanked, "D: unprotected side did not read as flanked");
        }

        // (E) A diagonal cannot cut a walled corner. Conservative on purpose: it matches the tile
        //     rule directly above it in CostMap (both facing tiles must be walkable) instead of
        //     inventing a laxer model for edges. Connectivity is never severed by it — the two
        //     orthogonal routes are judged on their own, and leg (A) proves the board stays whole.
        {
            var g = Fresh();
            g.SetEdgeV(5, 5, EdgeKind.High);       // west face of (5,5)
            g.SetEdgeH(4, 5, EdgeKind.High);       // north face of (4,5)
            Is(!CanStep(g, 4, 4, 5, 5), "E: diagonal cut a fully walled corner");
        }

        // (F) A cover TILE still reads exactly as before — the two sources MAX together, they do
        //     not fight. A regression here would mean the edge layer broke the old model.
        {
            var g = Fresh(); g.Tiles[6, 5] = TileType.HighCover;
            Is(g.GetCover(5, 5, 9, 5).Level == 2, "F: cover TILE regressed");
            var g2 = Fresh(); g2.Tiles[6, 5] = TileType.LowCover; g2.SetEdgeV(6, 5, EdgeKind.High);
            Is(g2.GetCover(5, 5, 9, 5).Level == 2, "F: edge+tile did not compose to the stronger");
        }

        // (G) THE RESTORE FLAG. Off, every query answers None and the board is the pre-P28 board
        //     exactly. It gates the QUERIES, not the arrays, so even a hand-stamped edge is inert.
        {
            var g = Fresh(); g.SetEdgeV(5, 5, EdgeKind.High); g.SetEdgeH(5, 5, EdgeKind.High);
            Enabled = false;
            Is(CanStep(g, 4, 5, 5, 5), "G: SIGHTLINE_EDGES=0 still blocked movement");
            Is(g.HasLineOfSight(4, 5, 5, 5), "G: SIGHTLINE_EDGES=0 still blocked sight");
            Is(g.GetCover(5, 5, 5, 1).Level == 0, "G: SIGHTLINE_EDGES=0 still gave cover");
            Enabled = true;
        }

        // (H) ClearEdges really clears — including the AnyEdges fast-out, which every predicate
        //     checks first. A stale flag would be worse than a stale wall: it costs on every query
        //     and hides nothing.
        {
            var g = Fresh(); g.SetEdgeV(5, 5, EdgeKind.High);
            Is(g.AnyEdges, "H: AnyEdges did not arm");
            g.ClearEdges();
            Is(!g.AnyEdges, "H: AnyEdges survived ClearEdges");
            Is(CanStep(g, 4, 5, 5, 5), "H: a cleared edge still blocked movement");
        }

        Enabled = savedEnabled;
        // ── P40: DESTRUCTIBLE EDGES. Cover moved from tiles to edges in P28 and the damage model
        // did not follow it, which is the whole reason buildings shipped behind a flag: a soldier
        // behind a building wall could not be sapped, so the AI's cover-destruction branch fell
        // under AICOVTEST's dead-row floor and stayed there.
        {
            bool savedD = Destructible;
            Destructible = true;
            var g = Fresh();
            g.SetEdgeV(5, 5, EdgeKind.High);
            g.SetEdgeH(7, 7, EdgeKind.Low);
            g.SetEdgeV(9, 5, EdgeKind.Door);
            g.ResetEdgeHp();

            var hi = new Grid.EdgeRef(true, 5, 5);
            Is(g.DamageEdge(hi, 1) == Grid.CoverHit.Chipped && g.EdgeVAt(5, 5) == EdgeKind.High,
               "P41: a High wall did not chip");
            // P41 — THE PREDICATE BOTH RENDERERS KEY THEIR DAMAGE CUE ON. A chipped wall must be
            // distinguishable from an intact one in the DATA (0 < hp < max), or the fissures in
            // Renderer.DrawEdges and the shortened slab in View3D have nothing to read and a High
            // wall's first hit is invisible — which is exactly what P40 shipped.
            Is(g.EdgeVHp[5, 5] > 0 && g.EdgeVHp[5, 5] < g.MaxEdgeHp(EdgeKind.High),
               "P41: a chipped wall is indistinguishable from an intact one");
            Is(g.DamageEdge(hi, 1) == Grid.CoverHit.Downgraded && g.EdgeVAt(5, 5) == EdgeKind.Low,
               "P40: a High wall did not fall to Low");
            Is(g.DamageEdge(hi, 1) == Grid.CoverHit.Destroyed && g.EdgeVAt(5, 5) == EdgeKind.None,
               "P40: a Low wall did not clear");
            Is(g.DamageEdge(hi, 9) == Grid.CoverHit.None, "P40: an absent wall still took damage");

            // a full level in one blow, the way the sapper delivers it
            Is(g.DamageEdge(new Grid.EdgeRef(false, 7, 7), Grid.HighCoverHp) == Grid.CoverHit.Destroyed,
               "P40: a Low wall did not clear to a full-level hit");

            // A DOOR is already a hole. Breaching it is not an action worth an enemy's turn, and a
            // door that could be "destroyed" would silently become a wall-shaped nothing.
            Is(g.DamageEdge(new Grid.EdgeRef(true, 9, 5), 99) == Grid.CoverHit.None
               && g.EdgeVAt(9, 5) == EdgeKind.Door, "P40: a door took damage");

            // THE BREACH OPENS A ROUTE. This is the one damage call on this board that changes the
            // SHAPE of the map rather than the cost of standing somewhere, and CostMap is the model
            // both teams read — so the hole is a hole for everybody, by construction.
            var g2 = Fresh();
            for (int y = 0; y < g2.H; y++) g2.SetEdgeV(9, y, EdgeKind.High);   // a wall clean across
            g2.ResetEdgeHp();
            var before = g2.CostMap(2, 5, null, out _, 9999);
            Is(before[12, 5] < 0, "P40: the test wall did not divide the board");
            g2.DamageEdge(new Grid.EdgeRef(true, 9, 5), 99);
            g2.DamageEdge(new Grid.EdgeRef(true, 9, 5), 99);
            Is(g2.EdgeVAt(9, 5) == EdgeKind.None, "P40: two full hits did not clear a High wall");
            var after = g2.CostMap(2, 5, null, out _, 9999);
            Is(after[12, 5] >= 0, "P40: the breach did not open a route");

            // the restore flag, and it must be free rather than merely faithful
            Destructible = false;
            var g3 = Fresh();
            g3.SetEdgeV(5, 5, EdgeKind.High);
            g3.ResetEdgeHp();
            Is(g3.DamageEdge(new Grid.EdgeRef(true, 5, 5), 99) == Grid.CoverHit.None
               && g3.EdgeVAt(5, 5) == EdgeKind.High, "P40: DESTRUCTEDGE=0 still knocked a wall down");
            Destructible = savedD;
        }

        return fails.Count == 0
            ? "EDGETEST: PASS"
            : "EDGETEST: FAIL\n  " + string.Join("\n  ", fails);
    }
}

// ══════════════════ P29 — SIGHTLINE_BOARDSIZETEST ══════════════════
public static class BoardSize
{
    /// The board became a runtime size in P29. Two things then need guarding, and neither has a
    /// natural home anywhere else: that the SHIPPED default did not move, and that the camera's
    /// pan bounds actually follow the board rather than a constant nobody re-derived.
    public static string SelfTest()
    {
        var fails = new System.Collections.Generic.List<string>();
        void Is(bool c, string w) { if (!c) fails.Add(w); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile;

        // (A) THE SHIPPED GAME IS UNCHANGED. Every authored arena and every archived balance
        //     number assumes 18x11 at 64px; a default that drifted would invalidate all of it
        //     without a single test going red anywhere else.
        Is(Cfg.GridW == 18 && Cfg.GridH == 11 && Cfg.Tile == 64,
           $"A: default board moved to {Cfg.GridW}x{Cfg.GridH}@{Cfg.Tile} (want 18x11@64)");
        Is(Mission.ArenasFitBoard, "A: the authored arenas do not fit the DEFAULT board");
        Is(Cfg.BoardW <= Cfg.ScreenW && Cfg.BoardH + 40 <= Cfg.ScreenH,
           "A: the default board no longer fits the screen");

        // (B) At zoom 1 the whole board is framed, whatever its size, so there is nowhere to pan and
        //     the board's centre sits in the middle of the band between the HUD's two plates.
        // (C) Zoomed in, the camera reaches the board's edge band and not one tile further: the
        //     target may leave the centre by (span - span/zoom) / 2 on each axis.
        // (D) SetBoard takes, the derived tile stays in range, the 18x11 arenas are refused.
        float p0 = View3D.PitchDeg, y0 = View3D.YawDeg, z0 = View3D.Zoom; var pan0 = View3D.Pan;
        foreach (var (bw, bh) in new[] { (w0, h0), (40, 28) })
        {
            if (bw != w0) Cfg.SetBoard(bw, bh);
            Is(Cfg.GridW == bw && Cfg.GridH == bh, "D: SetBoard did not take");
            Is(Cfg.Tile >= 16 && Cfg.Tile <= 64, $"D: derived tile {Cfg.Tile} out of range");
            Is(Mission.ArenasFitBoard == (bw == w0), $"D: ArenasFitBoard is {Mission.ArenasFitBoard} on {bw}x{bh}");
            var g = new Grid();
            View3D.ResetCamera();
            View3D.Pan = new Vector2(500f, -500f); View3D.ClampPan(g);
            Is(View3D.Pan == Vector2.Zero, $"B: {bw}x{bh} panned to {View3D.Pan.X},{View3D.Pan.Y} at zoom 1");
            var mid = View3D.ToScreen(new Vector3(bw / 2f, 0f, bh / 2f), View3D.MakeCamera(g, (float)Cfg.ScreenW / Cfg.ScreenH));
            float band = (Cfg.HudTopInset + Cfg.ScreenH - Cfg.HudBotInset) / 2f;
            Is(MathF.Abs(mid.X - Cfg.ScreenW / 2f) < 1f && MathF.Abs(mid.Y - band) < 40f,
               $"B: the centre of a {bw}x{bh} board lands at {mid.X:F0},{mid.Y:F0}, the band's middle is {Cfg.ScreenW / 2},{band:F0}");
            View3D.Zoom = 2f;
            foreach (int sgn in new[] { 1, -1 })
            {
                View3D.Pan = new Vector2(9999f * sgn, 9999f * sgn); View3D.ClampPan(g);
                Is(MathF.Abs(View3D.Pan.X - sgn * bw / 4f) < 0.01f && MathF.Abs(View3D.Pan.Y - sgn * bh / 4f) < 0.01f,
                   $"C: {bw}x{bh} at zoom 2 pans to {View3D.Pan.X:F2},{View3D.Pan.Y:F2}, want {sgn * bw / 4f:F2},{sgn * bh / 4f:F2}");
            }
        }
        View3D.PitchDeg = p0; View3D.YawDeg = y0; View3D.Zoom = z0; View3D.Pan = pan0;

        Cfg.SetBoard(w0, h0, t0);
        Is(Cfg.GridW == w0 && Cfg.GridH == h0 && Cfg.Tile == t0, "F: failed to restore the board");

        return fails.Count == 0 ? "BOARDSIZETEST: PASS"
                                : "BOARDSIZETEST: FAIL\n  " + string.Join("\n  ", fails);
    }
}
