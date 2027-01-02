using System;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

public struct UiButton
{
    public Rectangle Rect;
    public string Id;
    public string Label;
    public string Key;
    public bool Enabled;
    public bool Selected;
    public Color Accent;
    public string Note;             // in the corner: used up, or the turns until it is back
    public string Again;            // in hand, and this is what a second press does: said in place of its name
    public bool Primary, Context;   // the four big verbs; a verb the situation offers right now
}

/// All on-screen UI: top/bottom bars, action buttons, shot tooltip, overlays.
/// Button rects are stored after Draw so Game can hit-test clicks.
public static partial class Hud   // A3: the AUDIO CHECK screen lives in Hud.Audition.cs
{
    // ── RESONANCE C1 (VOICE) — text-fitting contract, shared with src/Voice.cs ──────────────
    // Every string Voice generates has to physically fit the chrome that draws it, so the widths
    // and sizes live HERE (next to the draw code that uses them) and SIGHTLINE_VOICETEST measures
    // against them. Change a width below and the self-test re-checks every generated line for
    // free; write a line too long and the test fails instead of the game shipping an ellipsis.
    /// Combat-log panel width. C1 deliberately LEFT THIS ALONE at its historic 296: widening it
    /// would have pushed the panel further under the centred 760px tip/lesson card that then
    /// clipped its left edge, and the ledger losing pixels to flavour is exactly backwards. The
    /// barks were written to the width instead, and VOICETEST measures every one of them.
    /// R1 REVIEW FIX: the clash itself is closed — the tip card now yields this column whenever
    /// the log is on screen (Hud.TipCardBox), and VOICETEST asserts the two never overlap.
    /// Authored width of the combat-log panel at 100% text scale.
    public const float LogPanelWBase = 296f;
    /// R2 FIX 3 — the panel GROWS with the TEXT SIZE setting instead of the words shrinking into
    /// it. The barks are written to this column and VOICETEST measures every one of them, but it
    /// measured them only at 100%: at 110% four and at 120% fourteen of the 36 (A3-widened) barks
    /// ran past the edge. Shortening fourteen lines to fit a fixed box would pay for a
    /// READABILITY setting with worse writing — exactly backwards. The panel scales instead, and
    /// the FIELD TIP card (which already yields this column, Hud.TipCardBox) simply slides a
    /// little further left: at 120% LogPanelX is 911, and the card needs only 780. Never SHRINKS
    /// below the authored width (scales under 1.0 only make the column roomier).
    public static float LogPanelW => MathF.Round(LogPanelWBase * MathF.Max(1f, Cfg.UiScale));
    public const float LogPadX = 9f;
    /// Usable text column inside the combat log.
    public static float LogTextWidth => LogPanelW - LogPadX * 2f;
    /// Point size of a combat-log row.
    public const int LogRowFontSize = 12;
    /// R2 FIX 3 — vertical pitch between combat-log rows, MEASURED rather than hard-coded.
    /// It was a flat 14f at font 12: correct at 100%, but W5's TEXT SIZE setting ships {0.90,
    /// 1.00, 1.10, 1.20} and at 120% the glyph box is 14.4px, so consecutive rows touched.
    /// Deriving it from Cfg.Measure keeps it exactly 14 at every scale <= 100% (identical
    /// pixels to before) and opens the rows up as the type grows. VOICETEST asserts it at
    /// every shipped scale.
    public static float LogRowPitch() => MathF.Max(14f, MathF.Ceiling(Cfg.Measure("Ag", LogRowFontSize, 1f).Y) + 2f);
    /// Right margin between the combat-log panel and the screen edge (DrawCombatLog's `x`).
    public const float LogPanelMarginX = 14f;
    /// Left edge of the combat-log panel — the column the centred tip/lesson cards must not cross.
    public static float LogPanelX => Cfg.ScreenW - LogPanelW - LogPanelMarginX;   // 970 at 100%
    /// Shared width of the FIELD TIP / TRAINING lesson / briefing card chrome.
    public const int TipCardW = 760;
    /// Where the combat log's panel starts, for whatever else wants that corner. Far below when it is empty.
    public static float LogTop = float.MaxValue;
    /// Clear air kept between the tip card's right edge and the log panel's left edge.
    public const float TipCardGap = 8f;
    /// Minimum left margin for the tip card once it has been shifted off the log.
    public const float TipCardMinX = 12f;

    /// R1 REVIEW FIX — where the tip/lesson card actually starts.
    ///
    /// The card is 760px CENTRED, so on a 1280px screen it spans x 260..1020 while the combat-log
    /// panel starts at x 970 (= LogPanelX). Both are anchored to `_barTop`, so their y-ranges
    /// always meet: the card's 0.96-alpha background used to paint over the leftmost ~50px of
    /// every log line — the speaker's name, about 5-6 characters, on every row. That is not an
    /// edge case: most FieldTip.When predicates require a live threat, so tips fire mid-fight,
    /// precisely when the log is populated and load-bearing ("why did that happen?").
    ///
    /// Wave C1 solved this for the BRIEFING by simply killing the card once the log has an entry
    /// (Game.UpdateBriefing) — correct there, because a briefing is flavour. A teaching card is
    /// not flavour and cannot be dropped, so it YIELDS SPACE instead: while the log is on screen
    /// the card slides left until its right edge clears LogPanelX, and only narrows if the slide
    /// runs out of room (it does not at 1280: 970 - 8 - 760 = 202 >= TipCardMinX). With no log
    /// drawn the card is exactly where it always was, centred.
    ///
    /// Pure + static so SIGHTLINE_VOICETEST can assert the no-overlap contract without a frame.
    public static (float x, int w) TipCardBox(bool logVisible)
    {
        int w = TipCardW;
        float x = Cfg.ScreenW / 2f - w / 2f;
        if (!logVisible) return (x, w);
        float limit = LogPanelX - TipCardGap;
        if (x + w > limit) x = limit - w;
        if (x < TipCardMinX) { w -= (int)MathF.Ceiling(TipCardMinX - x); x = TipCardMinX; }
        return (x, w);
    }
    /// Briefing card: same 760px chrome as the FIELD TIP / lesson cards, same 16px padding.
    public const int BriefCardW = 760, BriefCardWide = 860, BriefPad = 16, BriefFontSize = 15;
    public const int BriefBodyWidth = BriefCardW - BriefPad * 2;
    /// Run epilogue on the end card: a centred column no wider than the stat-slab row.
    public const int EpilogueWidth = 704, EpilogueFontSize = 14;

    /// How many rows `s` occupies once wrapped to `maxW` at `size`. Voice's self-test uses it to
    /// guarantee a briefing line never silently becomes a paragraph.
    public static int WrapCount(string s, int size, int maxW) => WrapText(s, size, maxW).Count;

    public static Rectangle EndTurnRect;
    public static UiButton[] ActionButtons = Array.Empty<UiButton>();
    public static System.Collections.Generic.List<(Rectangle rect, Unit unit)> RosterChips = new();
    public static Rectangle PauseResume, PauseMute, PauseShake, PauseFlash, PauseThreat, PauseFullscreen, PauseWindow, PauseAbandon;
    public static Rectangle PauseBright, PauseGamma, PauseColorblind, PauseAutoCam, PauseCodex;
    // W5 THE DOORS (audit wildcard-3): the pause card had 18 controls and no way out of the game,
    // and Raylib's exit key is deliberately Null (ESC cancels aim / opens pause), so ESC cannot
    // close the window either. Until W5 the only sanctioned exits were ABANDON RUN — which destroys
    // the run — or alt-F4.
    public static Rectangle PauseQuit;
    public static Rectangle PauseAudio;   // A3: pause-menu entry to the AUDIO CHECK screen
    public static Rectangle PauseAnimSpeed, PauseUiScale;   // W5 ON-RAMP comfort controls
    /// RESONANCE A2 — the four mix faders (MASTER / SFX / MUSIC / UI), indexed to match
    /// Display.VolNames. Click or drag anywhere in the track to set the level.
    public static readonly Rectangle[] PauseVol = new Rectangle[4];
    // CODEX / FIELD MANUAL (W6): category tab rects + BACK, published by DrawCodex for hit-testing.
    public static readonly System.Collections.Generic.List<Rectangle> CodexTabBtns = new();
    public static Rectangle CodexBack;
    public static float CodexScrollMax;   // clamp bound for Game.CodexScroll (content overflow px)
    public static Rectangle HeatMinus, HeatPlus;   // intro Heat/Ascension +/- selector
    public static Rectangle[] MissionCards = new Rectangle[3];
    public static System.Collections.Generic.List<(int Id, Rectangle Rect)> NodeBtns = new();
    public static Rectangle[] ShopBtns = new Rectangle[Game.ShopName.Length + 4];
    public static Rectangle ShopProceed;
    public static Rectangle[] EventBtns = new Rectangle[3];   // W4: FIELD EVENT choice buttons
    // ARMORY sub-screen (re-arm a soldier): a toggle button + per-weapon rows.
    public static Rectangle ArmoryToggle, LoadoutBtn;
    public static System.Collections.Generic.List<Rectangle> ArmoryWeaponBtns = new();
    // bench mechanic (S3-A): toggled in the barracks debrief for wounded soldiers
    public static System.Collections.Generic.List<(Unit unit, Rectangle rect)> BenchBtns = new();
    // run-scoped boon offer (Wave 3): the pick-1-of-3 boon cards in the barracks
    public static System.Collections.Generic.List<(Boon boon, Rectangle rect)> BoonBtns = new();
    // run-opening squad DRAFT (Wave 3): candidate cards + starting-boon cards + the DEPLOY button
    public static System.Collections.Generic.List<(Unit unit, Rectangle rect)> DraftCardBtns = new();
    public static System.Collections.Generic.List<(Boon boon, Rectangle rect)> DraftBoonBtns = new();
    public static System.Collections.Generic.List<(Contract contract, Rectangle rect)> DraftContractBtns = new();
    public static Rectangle DraftConfirm;
    public static Rectangle DraftBack;   // W1 mode-seam: BACK to the intro without founding a run
    public static Rectangle DraftReroll; // W9: paid draft-pool re-roll (salvage sink)
    public static Rectangle ShopReroll;  // W9: paid requisition-slate re-roll (salvage sink)
    // W9: per-soldier REHAB chips (buy off a scar), published by DrawSquadRow for hit-testing.
    public static System.Collections.Generic.List<(Unit unit, Rectangle rect)> RehabBtns = new();

    // ---------------- UI motion (panel pop-in juice) ----------------
    // Panels/cards animate in (slide + fade + scale) the first time they appear, instead
    // of popping. We key each animated element by a stable string and record the wall-clock
    // time it was first drawn (this frame); progress is (now - firstSeen)/duration eased.
    // Keys that go untouched for a moment are pruned so re-appearing panels re-animate
    // (e.g. re-entering the barracks). Deterministic w.r.t. when a phase becomes active:
    // by a fixed screenshot frame the intro/HUD has been visible long enough to settle.
    static readonly System.Collections.Generic.Dictionary<string, float> _animSeen = new();
    static readonly System.Collections.Generic.HashSet<string> _animTouched = new();
    static double _animLastPrune;

    /// C5 THE HARD EDGES — the HUD's CLOCK, in one place. Twelve draw sites read the wall clock
    /// directly (pulses, blinks, the backdrop phase), which is exactly why CLAUDE.md says a test
    /// that reads pixels must pin the clock: `Renderer.TimePin` has done this for the board since
    /// W4, and the chrome had no equivalent — so FITTEST's screen audit was reproducible only up
    /// to whatever second it ran in, and a blinking cursor could change a frame's fingerprint.
    /// -1 in play: `Now()` is `Raylib.GetTime()` verbatim.
    public static double TimePin = -1.0;
    static double Now() => TimePin >= 0.0 ? TimePin : Inp.GetTime();

    /// C5 REVIEW FIX (E2) — the HUD's POINTER, in one place, for the same reason as its clock.
    /// Thirty draw sites read `Mouse()` live: hover fills, hover cards, and the
    /// threat card, which ANCHORS ITSELF at the cursor. FITTEST's screen audit pinned the clock,
    /// the entrance animations and the RNG and left the pointer free, so an audited frame still
    /// depended on where the cursor happened to be — measured as a ~3% flake (a TOOLTIP-HOVER /
    /// TOOLTIP-AIM fingerprint collision) and as a 16-check disagreement in the assertion count
    /// between two machines running the same commit. A flaky gate is not a gate.
    /// `NaN` (the default) means "read the real pointer"; nothing but the harness writes it.
    public static Vector2 MousePin = new Vector2(float.NaN, float.NaN);
    // C5 THE HARD EDGES — harness-only POINTER PIN, so a pixel-reading self-test audits a frame
    // whose hover state is fixed instead of wherever the pointer happens to sit. NaN in normal
    // play, where this must read the real pointer.
    // LEAD FIX at the C3 merge: this line shipped as `... ? Mouse() : MousePin`, i.e. it called
    // ITSELF on the unpinned path — infinite recursion, stack overflow, and BOARDTEST aborted with
    // no verdict line at all. A mass-replace of `Raylib.GetMousePosition()` had rewritten the one
    // call site that WAS the replacement. It survived its own wave's merge because `<no result
    // line>` contains no "FAIL" and the sweep's exit code was still hollow; C3's exit statement,
    // landing in the same merge, is what turned it into a refusal.
    // PARALLAX: public, because Game.Update's hover resolution and its keyboard-cursor handoff
    // must see the SAME pointer the audited draw sees — the FITTEST screen audit settles a staged
    // screen through three Update frames, and a live pointer read there (plus a spurious X
    // pointer delta under Xvfb, timing-dependent) handed the keyboard cursor back to the mouse
    // and un-staged TOOLTIP-HOVER on ~1 run in 6 (`screenNotStaged ... identical frame to
    // TOOLTIP-AIM`). Real play: MousePin is NaN, so both read the live pointer exactly as before.
    // P43 THE SURFACE: the pointer is reported in the coordinates of whatever UI SURFACE is bound.
    // Outside a bind — every chrome draw site — `Surface.MapPointer` is
    // the identity and this line is exactly what it always was. Inside one (the action bar on the
    // console) it is the panel's own coordinates, which is the space `UiButton.Rect` is in, so
    // every hover test below works on a surface without knowing there is one.
    public static Vector2 Mouse() => Surface.MapPointer(RawMouse());
    /// The pointer in SCREEN pixels, whatever is bound — for the few things that are about the
    /// physical pointer rather than about a panel (the keyboard-cursor handoff, board picking).
    public static Vector2 RawMouse() => float.IsNaN(MousePin.X) ? Inp.GetMousePosition() : MousePin;
    /// A pinned pointer does not move: no delta, so the keyboard cursor keeps control under a pin.
    public static Vector2 MouseDelta() => float.IsNaN(MousePin.X) ? Inp.GetMouseDelta() : Vector2.Zero;

    /// C5 THE HARD EDGES — harness-only entrance-animation PIN. `>= 0` makes every panel
    /// entrance report that progress instead of reading the wall clock, so a self-test can audit
    /// a SETTLED frame (1f) deterministically rather than waiting real seconds for 60 screens x
    /// 4 text scales to slide in. -1 in every normal run: PanelAnim is untouched in play.
    public static float AnimPin = -1f;

    /// C5 — the PLATE PROBE: every fixed-size control reports (label, its plate, the box the
    /// label actually paints into). FITTEST's screen audit asserts containment on the LIVE
    /// frame, so a button whose label outgrew its chrome at a text scale is a failure at the
    /// draw call rather than in a transcription of it. Null in every normal run.
    public static Action<string, Rectangle, Rectangle> PlateProbe;

    static void Plate(string label, Rectangle plate, Vector2 at, Vector2 box)
    {
        if (PlateProbe != null) PlateProbe(label, plate, new Rectangle(at.X, at.Y, box.X, box.Y));
    }

    /// Eased 0..1 entrance progress for the element identified by `key`. `dur` is the
    /// settle time (seconds). `delay` staggers the start (e.g. roster rows cascade).
    static float PanelAnim(string key, float dur = 0.22f, float delay = 0f)
    {
        if (AnimPin >= 0f) return AnimPin;
        float now = (float)Now();
        _animTouched.Add(key);
        if (!_animSeen.TryGetValue(key, out float t0)) { t0 = now; _animSeen[key] = now; }
        float t = (now - t0 - delay) / MathF.Max(0.0001f, dur);
        return Util.Clamp(t, 0f, 1f);
    }

    /// Call once per frame (from Draw) AFTER all PanelAnim() calls for the frame: forget
    /// keys that weren't drawn this frame so they re-animate next time they appear.
    static void PruneAnims()
    {
        double now = Now();
        // Prune a few times a second — cheap and avoids churn within a single frame.
        if (now - _animLastPrune < 0.05) { _animTouched.Clear(); return; }
        _animLastPrune = now;
        if (_animSeen.Count != _animTouched.Count)
        {
            var stale = new System.Collections.Generic.List<string>();
            foreach (var k in _animSeen.Keys) if (!_animTouched.Contains(k)) stale.Add(k);
            foreach (var k in stale) _animSeen.Remove(k);
        }
        _animTouched.Clear();
    }

    // W5: TRUE when DrawBackdropLayer paints an OPAQUE full-screen ground for this phase. Those
    // screens used to draw the in-mission chrome first and then bury it under the backdrop; now
    // the backdrop lands in the EARLIER (bloom-source) pass, so the chrome has to be SKIPPED
    // instead of covered — otherwise the top bar and the action bar paint over the main menu.
    // BARRACKS is deliberately absent: it draws no backdrop of its own (it scrims the live board),
    // so its frame order is identical to before the split.
    //
    // W5-FIX (review blocker 1): AUDIO CHECK belongs HERE and used to be listed with BARRACKS as a
    // screen that "draws no backdrop". It draws one — `Hud.DrawAudition` opened with its own
    // `DrawTacticalBackdrop` call — and because that call sat in the CHROME pass, i.e. AFTER
    // BuildBloom, the composite added the LIVE BOARD's glow straight through the opaque audition
    // screen. Measured post-FX ON against a d350416 build: 16,887 px brightened by >20 luma,
    // peak +189, worst over the MASTER fader row. This list and DrawBackdropLayer's switch are
    // ONE registry now — SIGHTLINE_BACKDROPTEST asserts they agree, and that no screen builder
    // paints a backdrop from the chrome pass ever again.
    public static bool BackdropOwnsFrame(Game g) => BackdropPhase(g.Phase);

    /// The registry itself, as a pure predicate over Phase so a self-test can enumerate it.
    /// Must be TRUE for exactly the phases DrawBackdropLayer's switch paints.
    public static bool BackdropPhase(Phase p) =>
        p == Phase.Intro || p == Phase.Win || p == Phase.Lose
        || p == Phase.SkirmishSetup || p == Phase.WarRoom
        || p == Phase.Codex || p == Phase.Draft || p == Phase.AudioCheck;

    /// Where the last frame's cards lie. The words on the board (View3D.Words) are placed before the HUD is drawn, and keep off these.
    public static readonly List<Rectangle> Cards = new();
    /// Those of them that stay where they are, whatever is pointed at: the camera keeps the soldier in hand clear of these.
    public static readonly List<Rectangle> Panels = new();
    public static void Panel(Rectangle r) { Cards.Add(r); Panels.Add(r); }

    public static void Draw(Game g)
    {
        if (g.Ending != null) { DrawEnding(g, g.Ending); return; }
        if (BackdropOwnsFrame(g))
        {
            DrawOverlays(g);
            if (g.Paused) DrawPause(g);
            if (g.EditingTag) DrawTagEditor(g);
            PruneAnims();
            return;
        }
        DrawTopBar(g);
        if (g.Phase == Phase.PlayerTurn || g.Phase == Phase.EnemyTurn)
        {
            DrawRoster(g);
            DrawBoonStrip(g);   // active run boons, just under the top bar
            DrawCombatLog(g);   // rolling combat ledger, lower-right above the action bar
        }
        DrawBottomBar(g);
        if (g.Phase == Phase.PlayerTurn || g.Phase == Phase.EnemyTurn)
        {
            if (g.TutorialText != null) DrawTutorial(g);
            // T1: the TRAINING OP's lesson card — same chrome, its own counter.
            else if (g.TrainingText != null)
                DrawTipCard(g, $"TRAINING OP  {g.TrainCount}/{g.TrainOf}  ·  {Game.TrainLessons[g.TrainStep].Code}",
                            g.TrainingText, Pal.Accent, "GOES ON AS YOU PLAY: NO KEY CLOSES IT");
            // FUL-12 -> T1: the just-in-time field tips ride the same card chrome (green accent —
            // a tip, not a lesson); the mutual-exclusion lives in Game.UpdateFieldTips.
            else if (g.CalloutText != null) DrawTipCard(g, g.CalloutHead, g.CalloutText, Pal.Good, "[SPACE] CLOSES IT");
            // RESONANCE C1 — the mission BRIEFING. Last in this chain on purpose: it is flavour,
            // and both teaching layers above it outrank it absolutely (a lesson card and a
            // briefing must never share the slot). Draw-only — it is never hit-tested, so it
            // cannot swallow a click; Game.UpdateBriefing owns the timer and the dismissal.
            else if (g.BriefLines != null) DrawBriefCard(g);
        }
        // over the cards: what the pointer asks for is wanted now, and a lesson about FIRE must not lie on the odds, nor on what the button does
        DrawActionHelp(g);
        DrawTooltip(g);
        DrawThreatCard(g);  // RESONANCE T2: incoming-fire forecast for the hovered destination tile
        DrawHudHovers(g);   // W11: objective-readout + boon-chip hover tooltips
        DrawBanner(g);
        DrawOverlays(g);
        if (g.Paused) DrawPause(g);
        if (g.EditingTag) DrawTagEditor(g);
        PruneAnims();   // forget panel-entrance keys not drawn this frame (re-animate on re-show)
    }

    // Onboarding tutorial callout (3.12): a non-blocking tip card above the action bar.
    static void DrawTutorial(Game g)
        => DrawTipCard(g, $"TRAINING  {g.TutCount}/{Game.TutLessons.Length}", g.TutorialText, Pal.Accent, "GOES ON AS YOU PLAY: NO KEY CLOSES IT");       // SPACE at it was an order to the soldier selected

    /// The shared tip-card chrome (FUL-12: factored out so the BRACE field tip and the tutorial
    /// lessons are the same visual object — one accent color apart).
    public static Rectangle TipCard;      // where it was last drawn: a click on a field tip or the briefing closes it and orders nobody about behind it
    static (string body, int turn) _tipPlaced; static bool _tipHigh, _tipMoved;
    static (Vector3 at, float zoom) _tipCam; static double _tipStill;
    /// Settled as it comes and once a turn. It may come while the picture still slides or a pod scatters: once more, then, when all stands still, but
    /// only off something it lies on and to where it lies on nothing. So it never moves twice while it is read.
    internal static bool TipGoesHigh(Game g, string body, Rectangle low, Rectangle high, bool still)
    {
        int Low() => Hidden(g, low); int High() => Hidden(g, high);
        if (_tipPlaced != (body, g.TurnNumber)) { _tipPlaced = (body, g.TurnNumber); _tipMoved = false; _tipHigh = High() < Low(); }
        else if (still && !_tipMoved && (_tipHigh ? High() : Low()) > 0 && (_tipHigh ? Low() : High()) == 0) { _tipMoved = true; _tipHigh = !_tipHigh; }
        return _tipHigh;
    }
    static int TipHighY => (int)(Cfg.HudTopInset + 84f);       // under a banner
    /// Whom and what a card there would lie on: hostiles first, then the soldier in hand and what the mission wants on this floor, then the squad and the INTEL.
    static int Hidden(Game g, Rectangle r)
    {
        int Of(Unit v, int worth) => v.Alive && Vision.Shows(v) && Raylib.CheckCollisionRecs(r, View3D.MarkerAt(g.Grid, v, g.Cam3D).Bounds) ? worth : 0;
        return g.Enemies.Sum(e => Of(e, 4)) + g.Players.Sum(p => Of(p, p == g.Selected ? 3 : 2))
            + View3D.Wanted(g).Where(b => View3D.TopFloor == 0 || g.Grid.FloorAt(b.x) == View3D.Floor).Sum(b => Raylib.CheckCollisionRecs(r, View3D.PlaceBox(g, b.x, b.y)) ? b.what == "INTEL" ? 2 : 3 : 0);
    }
    static void DrawTipCard(Game g, string head, string body, Color accent, string foot = null)
    {
        // R1: yield the log's column rather than paint over the ledger (see Hud.TipCardBox).
        var box = TipCardBox(Stats.CombatLog.Count > 0);
        int w = box.w, x = (int)box.x, pad = 16;
        // word-wrap the body at ~size 15
        var lines = WrapText(body, 15, w - pad * 2);
        int h = 40 + lines.Count * 20 + 10;
        // W11: anchor ABOVE the action bar's top row (_barTop) — the W10 bar can wrap into extra
        // upward rows, and the old fixed y=600 card sat on top of them. Never lower than 600.
        int y = Math.Min(600, (int)_barTop - h - 8);
        // Where it hides least: over the bar, or under the top bar.
        if (_tipCam != (g.Cam3D.Target, g.Cam3D.FovY) || g.Animating) { _tipCam = (g.Cam3D.Target, g.Cam3D.FovY); _tipStill = Now(); }
        if (TipGoesHigh(g, body, new Rectangle(x, y, w, h), new Rectangle(x, TipHighY, w, h), Now() - _tipStill > 0.4)) y = TipHighY;
        var card = TipCard = new Rectangle(x, y, w, h);
        Cards.Add(card);
        Raylib.DrawRectangleRounded(card, 0.08f, 8, Raylib.Fade(Pal.RGBA(10, 16, 24), 0.96f));
        Raylib.DrawRectangleLinesEx(card, 1.8f, accent);
        Raylib.DrawRectangle(x, y, 5, h, accent);

        Cfg.Text(head, new Vector2(x + pad, y + 10), 14, 1f, accent);
        if (foot != null) Cfg.Text(foot, new Vector2(x + w - pad - Cfg.Measure(foot, 12, 1f).X, y + 11), 12, 1f, Pal.TxtDim);
        int ty = y + 36;
        foreach (var ln in lines) { Cfg.Text(ln, new Vector2(x + pad, ty), 15, 1f, Pal.Txt); ty += 20; }
    }

    /// W5-FIX (review blocker 5): how many times the briefing card has actually been PAINTED
    /// since the counter was last zeroed. SIGHTLINE_BRIEFTEST used to certify "the briefing plays
    /// its full 11 s" by reading Game.BriefTimer — the MODEL. A reviewer put `&& false` on the
    /// dispatch in Hud.Draw so the card could never draw; the test still PASSed with the full 11 s.
    /// This wave's whole thesis is that a defect hid because nothing observed the draw side, so
    /// the test now counts frames on which THIS METHOD RAN.
    public static int BriefCardDraws;

    /// RESONANCE C1 — the mission BRIEFING card. Deliberately the FIELD TIP chrome, one accent
    /// apart (Friend blue = "this is context", Accent = "this is a lesson", Good = "this is a
    /// tip"), so the game has ONE card slot and the player never has to learn a second place to
    /// look. Three lines, each pre-measured by VOICETEST to fit without wrapping past two rows.
    /// Fades out over its last half-second so it leaves quietly instead of blinking away.
    static void DrawBriefCard(Game g)
    {
        var lines = g.BriefLines;
        if (lines == null || lines.Length == 0) return;
        BriefCardDraws++;   // W5-FIX: the ONLY draw-side observation of this card (BRIEFTEST)
        float a = Util.Clamp(g.BriefTimer / 0.6f, 0f, 1f);        // fade the final 0.6s
        int w = BriefCardW, x = Cfg.ScreenW / 2 - w / 2, pad = BriefPad;
        var rows = new System.Collections.Generic.List<string>();
        foreach (var ln in lines) rows.AddRange(WrapText(ln, BriefFontSize, w - pad * 2));
        if (rows.Count > 12)        // a tower's finale has much to say: wider, between the roster and the section of the floors
        {
            w = BriefCardWide; x = Cfg.ScreenW / 2 - w / 2; rows.Clear();
            foreach (var ln in lines) rows.AddRange(WrapText(ln, BriefFontSize, w - pad * 2));
        }
        int h = 40 + rows.Count * 20 + 10;
        int y = Math.Min(600, (int)_barTop - h - 8);
        var card = TipCard = new Rectangle(x, y, w, h);
        Cards.Add(card);
        Raylib.DrawRectangleRounded(card, 0.08f, 8, Raylib.Fade(Pal.RGBA(10, 16, 24), 0.94f * a));
        Raylib.DrawRectangleLinesEx(card, 1.8f, Raylib.Fade(Pal.Friend, a));
        Raylib.DrawRectangle(x, y, 5, h, Raylib.Fade(Pal.Friend, a));

        Cfg.Text(g.BriefHead ?? "BRIEFING", new Vector2(x + pad, y + 10), 14, 1f, Raylib.Fade(Pal.Friend, a));
        // a quiet right-aligned hint that this goes away on its own (and on any input)
        string skip = "any key or click closes it  -  the objective line above brings it back";
        if (Cfg.Measure(g.BriefHead ?? "BRIEFING", 14, 1f).X + Cfg.Measure(skip, 11, 1f).X + 16 > w - pad * 2) skip = "any key or click closes it";
        float sw = Cfg.Measure(skip, 11, 1f).X;
        Cfg.Text(skip, new Vector2(x + w - pad - sw, y + 12), 11, 1f, Raylib.Fade(Pal.TxtDim, 0.75f * a));
        int ty = y + 36;
        foreach (var ln in rows) { Cfg.Text(ln, new Vector2(x + pad, ty), BriefFontSize, 1f, Raylib.Fade(Pal.Txt, a)); ty += 20; }
    }

    // Greedy word-wrap to a pixel width.
    /// C5 — THE ONE WIDTH PREDICATE. "Does this string fit this column?" was asked three
    /// different ways in this file: `WrapText` truncated the measurement to an int (letting up to
    /// a pixel through), `Clip` compared the raw float (letting nothing through), and `WrapLines`
    /// compared the raw float again. The first two disagreeing cost the WAR ROOM three characters
    /// and an ellipsis at the 110% text size (see Clip). `WrapLines` is the same trap still armed —
    /// no call site mixes it with Clip TODAY, which is exactly how the other one stayed hidden.
    /// All three now ask here, so they cannot drift again.
    public static bool FitsWidth(string text, int size, int maxW)
        => (int)Cfg.Measure(text, size, 1f).X <= maxW;

    static System.Collections.Generic.List<string> WrapText(string s, int size, int maxW)
    {
        var outl = new System.Collections.Generic.List<string>();
        var words = s.Split(' ');
        string cur = "";
        foreach (var word in words)
        {
            string trial = cur.Length == 0 ? word : cur + " " + word;
            if (!FitsWidth(trial, size, maxW) && cur.Length > 0) { outl.Add(cur); cur = word; }
            else cur = trial;
        }
        if (cur.Length > 0) outl.Add(cur);
        return outl;
    }

    // ---------------- custom tag editor ----------------
    static void DrawTagEditor(Game g)
    {
        Raylib.DrawRectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH, Raylib.Fade(Pal.RGBA(5, 8, 11), 0.7f));
        int w = 460, h = 180;
        int x = Cfg.ScreenW / 2 - w / 2, y = Cfg.ScreenH / 2 - h / 2;
        var card = new Rectangle(x, y, w, h);
        Raylib.DrawRectangleRounded(card, 0.06f, 8, Pal.Panel);
        Raylib.DrawRectangleLinesEx(card, 1.5f, Pal.Accent);

        string who = g.TagTarget != null ? g.TagTarget.Name : "";
        Cfg.Text($"TAG  {who}", new Vector2(x + w / 2 - (int)Cfg.Measure($"TAG  {who}", 22, 1f).X / 2, y + 20), 22, 1f, Pal.Accent);

        var box = new Rectangle(x + 30, y + 64, w - 60, 40);
        Raylib.DrawRectangleRounded(box, 0.2f, 6, Pal.RGBA(10, 15, 21));
        Raylib.DrawRectangleLinesEx(box, 1.5f, Pal.PanelBd);
        string shown = g.TagBuffer + (((int)(Now() * 2) % 2 == 0) ? "_" : " ");
        Cfg.Text(shown, new Vector2((int)box.X + 12, (int)box.Y + 11), 20, 1f, Pal.Txt);
        if (g.TagBuffer.Length == 0)
            Cfg.Text("(blank = auto tags)", new Vector2((int)box.X + 12, (int)box.Y + 46), 12, 1f, Pal.TxtDim);

        string hint = "Type a role  -  [Enter] save  -  [Esc] cancel  -  [Backspace] delete";
        Cfg.Text(hint, new Vector2(x + w / 2 - (int)Cfg.Measure(hint, 12, 1f).X / 2, y + h - 26), 12, 1f, Pal.TxtDim);
    }

    /// The label to show for a soldier: a player-set custom tag if present, else the
    /// top auto-derived strengths. Returns (text, isCustom).
    static (string text, bool custom) DisplayTag(Unit u)
    {
        if (!string.IsNullOrEmpty(u.CustomTag)) return (u.CustomTag, true);
        if (Specialist.Level(u) > 0) return (Specialist.Label(u), false);     // the roster strip holds one line
        var sp = Specialties(u);
        return sp.Count == 0 ? ("", false) : (string.Join(" ", sp.GetRange(0, Math.Min(2, sp.Count))), false);
    }

    /// C6: the main menu's footer line, exposed so SIGHTLINE_SHIPTEST can assert the build stamp
    /// is actually PAINTED rather than merely available. Ship.Version comes off the assembly, so
    /// there is one place to bump and no second copy to forget.
    public static string IntroFooter => "GEOMETRY · PARTICLES · NO QUARTER   ·   " + Ship.VersionLabel;

    // ---------------- pause / settings ----------------
    /// The card's first-row verb. RESUME wherever something is genuinely in flight (a fight, or —
    /// P12 C5 — LAST STAND's mid-stand barracks detour, which is always a live stand); BACK on the
    /// intro and in the CAMPAIGN barracks, where nothing was paused and it is a SETTINGS card.
    /// Exposed so SIGHTLINE_SETTINGSTEST can assert the label the player reads in each phase.
    public static string PauseResumeLabel(Game g) => g.CardCanAbandon ? "RESUME" : "BACK";
    /// The card's title, by the same rule.
    public static string PauseTitle(Game g) => g.CardCanAbandon ? "PAUSED" : "SETTINGS";

    static void DrawPause(Game g)
    {
        // scrim fades in with the card so the pause lands rather than snaps
        float in_ = PanelAnim("pause", 0.13f);
        Raylib.DrawRectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH, Raylib.Fade(Pal.RGBA(5, 8, 11), 0.82f * Util.EaseOutQuad(in_)));
        // A2: TWO COLUMNS. The single stack was already 771px tall inside an 800px window —
        // there was physically nowhere to put the four mix faders. Splitting display settings
        // (left) from audio + exits (right) buys the room and reads better at twelve rows.
        // W5 ON-RAMP: two more left-column rows (ANIM SPEED, TEXT SIZE). The card height is now
        // DERIVED from the row count instead of hand-tuned, so the next row can't silently push
        // the controls hint off the bottom edge.
        const int leftRows = 12;
        int bw0 = 320, bh0 = 42, gap0 = 10;
        int w = 760, h = 84 + leftRows * bh0 + (leftRows - 1) * gap0 + 38;
        int x = Cfg.ScreenW / 2 - w / 2, y = Cfg.ScreenH / 2 - h / 2;
        y -= (int)((1f - Util.EaseOutQuad(in_)) * 14f);
        var card = new Rectangle(x, y, w, h);
        PauseCard = card;   // review round 1: published so SETTINGSTEST can fit the armed sentence to it
        Raylib.DrawRectangleRounded(card, 0.05f, 8, Pal.Panel);
        Raylib.DrawRectangleLinesEx(card, 1.5f, Pal.PanelBd);

        string title = PauseTitle(g);
        Cfg.TitleText(title, new Vector2(x + w / 2 - (int)Cfg.TitleMeasure(title, 40, 1f).X / 2, y + 22), 40, 1f, Pal.Friend);
        // C6: the build stamp, where a player who is about to file a bug report is already looking.
        // Right-aligned into the card's empty top-right corner (the title is centred), so it stays
        // clear of every row at every TEXT SIZE instead of competing with the centred controls hint.
        string ver = Ship.VersionLabel;
        Cfg.Text(ver, new Vector2((int)(x + w - 22 - Cfg.Measure(ver, 12, 1f).X), y + 26), 12, 1f,
                 Raylib.Fade(Pal.TxtDim, 0.75f));

        int bw = bw0, bh = bh0, gap = gap0;
        int cx1 = x + 40, cx2 = x + 400, top = y + 84;

        // ---- left column: display / view settings ----
        int by = top;
        PauseResume     = new Rectangle(cx1, by, bw, bh); by += bh + gap;
        PauseFullscreen = new Rectangle(cx1, by, bw, bh); by += bh + gap;
        PauseWindow     = new Rectangle(cx1, by, bw, bh); by += bh + gap;
        PauseShake      = new Rectangle(cx1, by, bw, bh); by += bh + gap;
        PauseFlash      = new Rectangle(cx1, by, bw, bh); by += bh + gap;
        PauseThreat     = new Rectangle(cx1, by, bw, bh); by += bh + gap;
        PauseBright     = new Rectangle(cx1, by, bw, bh); by += bh + gap;
        PauseGamma      = new Rectangle(cx1, by, bw, bh); by += bh + gap;   // W9: true gamma (post-FX)
        PauseColorblind = new Rectangle(cx1, by, bw, bh); by += bh + gap;
        PauseAutoCam    = new Rectangle(cx1, by, bw, bh); by += bh + gap;
        PauseAnimSpeed  = new Rectangle(cx1, by, bw, bh); by += bh + gap;   // W5 comfort
        PauseUiScale    = new Rectangle(cx1, by, bw, bh);                   // W5 comfort

        DrawButtonRect(PauseResume, PauseResumeLabel(g), "ESC", true, false, Pal.Friend);
        DrawButtonRect(PauseFullscreen, Display.Fullscreen ? "FULLSCREEN: ON" : "FULLSCREEN: OFF", "F11", true, !Display.Fullscreen, Pal.Accent);   // R1: was "F" — F is FOCUS
        DrawButtonRect(PauseWindow, "WINDOW: " + Display.SizeLabel, "", true, false, Pal.Accent);
        DrawButtonRect(PauseShake, g.Fx.ShakeOn ? "SCREEN SHAKE: ON" : "SCREEN SHAKE: OFF", "", true, !g.Fx.ShakeOn, Pal.Accent);
        DrawButtonRect(PauseFlash, Display.ReduceFlash ? "REDUCE FLASH: ON" : "REDUCE FLASH: OFF", "", true, Display.ReduceFlash, Pal.Accent);
        // RESONANCE T2: three-state — OFF / SIMPLE (the pre-T2 single exposure tick) / FULL (graded
        // incoming-fire pips + hover card + danger-tinted path). Cycles on click.
        string tpLabel = g.ThreatPref == Game.ThreatOff ? "THREAT PREVIEW: OFF"
                       : g.ThreatPref == Game.ThreatSimple ? "THREAT PREVIEW: SIMPLE"
                       : "THREAT PREVIEW: FULL";
        DrawButtonRect(PauseThreat, tpLabel, "", true, g.ThreatPref == Game.ThreatOff, Pal.Accent);
        DrawButtonRect(PauseBright, "BRIGHTNESS: " + Display.BrightLabel, "", true, false, Pal.Accent);
        DrawButtonRect(PauseGamma, "GAMMA: " + (Display.PostFX || !Display.Enabled ? Display.GammaLabel : "NEEDS POST-FX"), "", true, false, Pal.Accent);
        DrawButtonRect(PauseColorblind, Pal.Colorblind ? "COLORBLIND: ON" : "COLORBLIND: OFF", "", true, Pal.Colorblind, Pal.Accent);
        DrawButtonRect(PauseAutoCam, Display.AutoCam ? "AUTO-CAM: ON" : "AUTO-CAM: OFF", "", true, Display.AutoCam, Pal.Accent);
        // W5 ON-RAMP — the two comfort controls. ANIM SPEED multiplies the animation-queue dt only
        // (the queue's state machine is untouched); TEXT SIZE scales the body-text layer.
        DrawButtonRect(PauseAnimSpeed, "ANIM SPEED: " + Display.AnimSpeedLabel, "F2", true, Display.AnimSpeedIdx != 0, Pal.Accent);
        DrawButtonRect(PauseUiScale, "TEXT SIZE: " + Display.UiScaleLabel, "", true, Display.UiScaleIdx != 1, Pal.Accent);

        // ---- right column: the audio mix, then the exits ----
        by = top;
        PauseMute = new Rectangle(cx2, by, bw, bh); by += bh + 10;
        DrawButtonRect(PauseMute, Audio.Enabled ? "AUDIO: ON" : "AUDIO: OFF", "M", true, !Audio.Enabled, Pal.Accent);

        int sh = 34, sgap = 8;
        for (int i = 0; i < 4; i++)
        {
            PauseVol[i] = new Rectangle(cx2, by, bw, sh);
            DrawVolSlider(PauseVol[i], Display.VolNames[i], Display.Vol(i), Audio.Enabled);
            by += sh + sgap;
        }
        // RESONANCE A3: the AUDIO CHECK entry sits directly under the faders it belongs with —
        // additive, in the right column's existing dead space, so the two-column layout above and
        // the bottom-aligned exits below are untouched.
        PauseAudio = new Rectangle(cx2, by + 6, bw, bh);
        DrawButtonRect(PauseAudio, "AUDIO CHECK", "U", true, false, Pal.Accent);

        // bottom-align the two exits with the left column's last row, so the card reads as
        // two balanced columns rather than one long one next to a short one
        // SETTINGS EVERYWHERE: ABANDON is a row only over a FIGHT. On the intro there is no run to
        // abandon. In the CAMPAIGN BARRACKS there is one, but nothing is being fought: the won mission
        // is saved on arrival (Game.EnterBarracks), QUIT says what it costs, and AbandonRun would close
        // a mission Stats already closed. So that card offers BACK and QUIT TO DESKTOP only.
        // P12 (C5): that reasoning is about the CAMPAIGN CHECKPOINT and does NOT transfer to LAST
        // STAND, which never writes save.json. Endless reaches Phase.Barracks only through
        // CheckEndless's mid-stand offer detour, so a stand is ALWAYS live there and END STAND —
        // the LOSSLESS exit, which banks the best wave — belongs on the card. `CardCanAbandon` is
        // the predicate; `CardInFight` still gates the camera legend below, which is a fight's.
        // The two remaining exits stay bottom-aligned with the left column.
        int exitRows = g.CardCanAbandon ? 3 : 2;
        by = top + leftRows * bh + (leftRows - 1) * gap - (exitRows * bh + (exitRows - 1) * gap);
        PauseCodex   = new Rectangle(cx2, by, bw, bh); by += bh + gap;
        if (g.CardCanAbandon) { PauseAbandon = new Rectangle(cx2, by, bw, bh); by += bh + gap; }
        else PauseAbandon = new Rectangle(0, 0, 0, 0);   // no stale rect for a click to find
        PauseQuit    = new Rectangle(cx2, by, bw, bh);
        DrawButtonRect(PauseCodex, "FIELD MANUAL", "K", true, false, Pal.Good);
        if (g.CardCanAbandon)
        {
            // W1 mode-seam: the abandon verb is mode-true — a stand/fight is not a campaign "run".
            string abandonLbl = g.Mode == GameMode.Endless ? "END STAND"
                              : g.Mode == GameMode.Skirmish ? "ABANDON FIGHT"
                              : g.Mode == GameMode.Training ? "END DRILL"          // T1: nothing to abandon
                              : "ABANDON RUN";
            DrawButtonRect(PauseAbandon, g.AbandonArmed ? $"{(g.Mode == GameMode.Endless ? "END" : "ABANDON")} - CLICK AGAIN" : abandonLbl, "", true, g.AbandonArmed, Pal.Foe);
        }
        // W5 THE DOORS: QUIT TO DESKTOP, with an ARMED confirm rather than a modal — one more
        // click, and the honest sentence about what it costs. It is NOT red: quitting is a normal
        // thing a person needs to do, and the reserved danger colour belongs to ABANDON, which is
        // the destructive verb of the two.
        DrawButtonRect(PauseQuit, g.QuitArmed ? "QUIT - CLICK AGAIN" : "QUIT TO DESKTOP", "Q",
                       true, g.QuitArmed, g.QuitArmed ? Pal.Foe : Pal.Accent);
        if (g.QuitArmed || g.AbandonArmed)
        {
            // SETTINGS EVERYWHERE: phase- and mode-true. Centred on the QUIT plate, whose centre sits
            // 200 px from the card's right edge, so the sentence is capped at 50 chars (Game.QuitWarning).
            string warn = g.AbandonArmed ? g.AbandonWarning : g.QuitWarning;
            float ww = Cfg.Measure(warn, 12, 1f).X;
            Cfg.Text(warn, new Vector2((int)(PauseQuit.X + PauseQuit.Width / 2 - ww / 2), (int)(PauseQuit.Y + PauseQuit.Height + 5)),
                     12, 1f, Pal.Accent);
        }

        // SETTINGS EVERYWHERE: the camera legend is a FIGHT's legend; outside one the footer says
        // the one thing a player at the settings card needs to know.
        if (g.QuitArmed || g.AbandonArmed) return;       // what it costs stands there
        string ctl = g.CardInFight ? "Wheel zoom  -  Middle-drag pan  -  [C] reset camera  -  Arrows/WASD + [Space]"
                                   : "Every change is saved as you make it  -  [Esc] back";
        Cfg.Text(ctl, new Vector2(x + w / 2 - (int)Cfg.Measure(ctl, 12, 1f).X / 2, y + h - 24), 12, 1f, Pal.TxtDim);
    }

    /// A2 mix fader: a labelled track with a filled level and a percentage. Dimmed whole when
    /// audio is muted, so the faders never look live while nothing can be heard.
    static void DrawVolSlider(Rectangle r, string label, float v, bool live)
    {
        var bg = live ? Pal.RGBA(18, 23, 30) : Pal.RGBA(15, 18, 22);
        Raylib.DrawRectangleRec(r, bg);
        Raylib.DrawRectangleLinesEx(r, 1f, Pal.PanelBd);

        // label row on top, track underneath — they must not overlap, or the handle draws
        // straight through the percentage at 100%
        // C5 REVIEW FIX: these two went through Raylib.DrawTextEx directly — so they were frozen
        // while every other string in the game scaled with the TEXT SIZE setting, and invisible to
        // Cfg.InkProbe (FITTEST's screen audit could not see them, on a screen it claims to audit).
        // CLAUDE.md: "Text goes through Cfg.Text / Cfg.Measure, never Raylib.DrawTextEx directly."
        Cfg.Text(label, new Vector2(r.X + 9, r.Y + 4), 13, 1f, live ? Pal.Txt : Pal.TxtDim);
        string pct = $"{(int)MathF.Round(v * 100f)}%";
        float pw = Cfg.Measure(pct, 13, 1f).X;
        Cfg.Text(pct, new Vector2(r.X + r.Width - 9 - pw, r.Y + 4), 13, 1f, live ? Pal.Txt : Pal.TxtDim);

        var track = new Rectangle(r.X + 8, r.Y + 23, r.Width - 16, 6);
        Raylib.DrawRectangleRec(track, Pal.RGBA(34, 40, 50));
        float f = Util.Clamp(v, 0f, 1f);
        if (f > 0f) Raylib.DrawRectangleRec(new Rectangle(track.X, track.Y, track.Width * f, track.Height),
                                            live ? Pal.Accent : Pal.TxtDim);
        // the handle — short, and clamped inside the track so it never leaves the row
        float hx = Util.Clamp(track.X + track.Width * f, track.X + 2f, track.X + track.Width - 2f);
        Raylib.DrawRectangle((int)hx - 2, (int)track.Y - 5, 4, 16, live ? Pal.Friend : Pal.TxtDim);
    }

    /// W9: true when any alive unit's on-screen figure overlaps `chip` — the roster strip
    /// covers board column 0 (and grazes col 1), so a soldier standing there used to vanish
    /// under the HUD. The unit is projected through the board camera (no shake — same as mouse
    /// picking) from where its chip is DRAWN; the half-extent approximates the figure. A hostile
    /// nobody has scanned is not on the picture, so it covers nothing and moves no card.
    static bool ChipOccluded(Game g, Rectangle chip, bool ignoreDormant = false)
    {
        var cam = g.Cam3D;
        float half = View3D.ChipHalfExtent * View3D.PixelsPerUnit(cam);
        bool Hits(Unit v)
        {
            if (!v.Alive || !Vision.Shows(v)) return false;
            var sp = View3D.ChipScreen(g.Grid, v, cam);
            return Raylib.CheckCollisionRecs(chip, new Rectangle(sp.X - half, sp.Y - half, half * 2, half * 2)) || Raylib.CheckCollisionRecs(chip, View3D.MarkerAt(g.Grid, v, cam).Bounds);      // the plate hangs higher than the figure
        }
        foreach (var v in g.Players) if (Hits(v)) return true;
        foreach (var v in g.Enemies)
        {
            if (ignoreDormant && !v.Active) continue;   // a quiet slate marker isn't worth hiding a verb for
            if (Hits(v)) return true;
        }
        return false;
    }

    // W5 ON-RAMP: the roster chip's height (and the strip's row pitch) follow the user text scale.
    // The chip is a FIXED 58px box with the role tag drawn on its LAST row at y+45, so at 110/120%
    // that tag's baseline crosses the border. Growing the box by a few px is much cheaper — and far
    // less fragile — than re-flowing the five stacked rows inside it. Exactly 58/64 at 100%, so the
    // authored layout (and every headless screenshot) is unchanged.
    /// W5: an authored row pitch converted to the user's text scale. Used where several text rows
    /// are stacked at hand-tuned offsets inside a fixed box; a pitch that stays put while the glyphs
    /// grow is how a scaled layout starts overprinting itself. Identity at 100% and below (the
    /// authored layout already fits smaller type), so no headless screenshot moves by a pixel.
    static int TextRow(int authored) => (int)MathF.Round(authored * MathF.Max(1f, Cfg.UiScale));
    /// W9 REVIEW FIX: METATEST needs the SAME row pitch the cards are laid out with, not a copy.
    public static int TextRowPublic(int authored) => TextRow(authored);

    static int ChipGrow => (int)MathF.Round(MathF.Max(0f, Cfg.UiScale - 1f) * 30f);
    static int ChipH => 58 + ChipGrow;
    static int ChipPitch => ChipH + 6;

    public static double HoldViewUntil;      // a relay went dark: the picture stays on it before the next soldier takes it
    static Vector2 _fireClick = new(-99, -99); static bool _fell; static double _fellUntil;
    /// A second quick click on a hostile that has just died is not an order to walk there.
    public static void ClickedToFire(Vector2 m) { _fireClick = m; _fell = false; }
    public static void HostileFell() => _fell = true;
    /// Once per frame in which the board takes orders: the half second starts when the picture is free again, not at the death.
    public static void FreeForOrders() { if (_fell) { _fell = false; _fellUntil = Inp.GetTime() + 0.5; } }
    public static bool StrayClick(Vector2 m) => Inp.GetTime() < _fellUntil && Vector2.Distance(m, _fireClick) < 24f;

    public static Unit Laying;               // a spent carrier, picked by the player: setting down is free, so the selection may stay
    public static Unit SpentCard; public static double SpentCardUntil;       // the card of a soldier who is done was clicked: the roster says so beside it

    public static readonly System.Collections.Generic.List<Unit> GlassCards = new();       // harness read: whose cards the board shows through
    static void DrawRoster(Game g)
    {
        RosterChips.Clear(); GlassCards.Clear();
        // A card has ONE place. The board runs under the strip and bodies walk there: cards used to step out of the way, into a
        // slot below or down to a rail, and a click on the way to one found the next one, or the board. Now a card with somebody
        // behind it turns to glass where it is, and is solid again while the pointer is over the strip.
        var alive = new List<Unit>(g.AlivePlayers());
        int n = alive.Count; bool over = Mouse().X < 148f;
        for (int idx = 0; idx < n; idx++)
        {
            var u = alive[idx];
            // its place (what a click is tested against) + a one-time
            // staggered slide-in from the left edge so the strip assembles itself when combat opens.
            var rest = new Rectangle(8, 70 + idx * ChipPitch, 132, ChipH);
            float slideIn = PanelAnim("roster:" + u.Name, 0.28f, idx * 0.05f);
            var r = new Rectangle(rest.X - (1f - Util.EaseOutQuad(slideIn)) * 26f, rest.Y, rest.Width, rest.Height);
            bool sel = g.Selected == u;
            bool spent = g.Phase == Phase.PlayerTurn && !u.CanAct;
            float a = spent ? 0.5f : 1f;
            bool glass = !over && ChipOccluded(g, rest);
            if (glass) GlassCards.Add(u);
            float fillA = glass ? a * 0.22f : a;
            float txtA  = glass ? a * 0.85f : a;

            // FUL-7: a DOWNED soldier's chip goes to the red DOWN state — danger border + rail so
            // the roster strip mirrors the board's read (the tag line below names the countdown).
            bool down = u.Downed;
            PanelShadow(r, fillA);
            Panel(r);
            Raylib.DrawRectangleRounded(r, 0.16f, 6, Raylib.Fade(down ? Pal.RGBA(38, 20, 22) : (sel ? Pal.RGBA(26, 36, 48) : Pal.Panel), fillA));
            Raylib.DrawRectangleLinesEx(r, 1.5f, Raylib.Fade(down ? Pal.Foe : (sel ? Pal.Accent : Pal.PanelBd), fillA));
            Raylib.DrawRectangle((int)r.X, (int)r.Y, 3, (int)r.Height, Raylib.Fade(down ? Pal.Foe : (sel ? Pal.Accent : Pal.Friend), fillA));

            Cfg.Text(u.Name, new Vector2((int)r.X + 9, (int)r.Y + 5), 13, 1f, Raylib.Fade(Pal.Txt, txtA));
            int nameW = (int)Cfg.Measure(u.Name, 13, 1f).X;
            // status word (right): DOWN outranks all (FUL-7), then OW/HK, else a live BOND aura
            var (tag, tagInk) = down ? (u.CarriedBy != null ? "SAFE" : u.Stabilized ? "STABLE" : "DOWN", u.Stabilized ? Pal.Suspect : Pal.Foe)
                : g.Stays(u) ? ("STAYS", Pal.Accent) : u.OnOverwatch ? ("WATCH", Pal.Accent) : u.Hunkered ? ("HUNKER", Pal.Good) : g.OnMarch(u) ? ("MARCH", Pal.Friend) : g.Goes(u) ? ("GOES", Pal.Friend) : g.LeftOut(u) ? ("STAYS", Pal.TxtDim) : u.BondAura ? ("BOND", Pal.VipGold) : ("", Pal.Txt);
            int tagX = (int)(r.X + r.Width - 7 - Cfg.Measure(tag, 12, 1f).X);
            if (tag != "") Cfg.Text(tag, new Vector2(tagX, (int)r.Y + 5), 12, 1f, Raylib.Fade(tagInk, txtA));
            if (!string.IsNullOrEmpty(u.Nickname))   // earned callsign, in quotes, as much of it as the word leaves room for
            {
                int nickX = (int)r.X + 9 + nameW + 5, room = (tag == "" ? (int)(r.X + r.Width) - 5 : tagX - 5) - nickX;
                string nick = $"\"{u.Nickname}\"";
                if (Cfg.Measure(nick, 12, 1f).X <= room) Cfg.Text(nick, new Vector2(nickX, (int)r.Y + 6), 12, 1f, Raylib.Fade(Pal.VipGold, txtA));
            }

            // hp bar
            var bar = new Rectangle(r.X + 9, r.Y + 23, 102, 6);
            Raylib.DrawRectangleRounded(bar, 0.5f, 4, Raylib.Fade(Pal.RGBA(10, 15, 21), txtA));
            float frac = u.MaxHp > 0 ? u.Hp / (float)u.MaxHp : 0;
            if (frac > 0)
            {
                Color hc = frac > 0.5f ? Pal.Life : (frac > 0.25f ? Pal.Accent : Pal.Foe);
                Raylib.DrawRectangleRounded(new Rectangle(bar.X, bar.Y, bar.Width * frac, bar.Height), 0.5f, 4, Raylib.Fade(hc, txtA));
            }
            // AP pips
            for (int i = 0; i < Pips(u); i++)
            {
                var pip = Pips(u) > 2 ? new Rectangle(r.X + 9 + i * 15, r.Y + 34, 12, 6) : new Rectangle(r.X + 9 + i * 22, r.Y + 34, 18, 6);
                bool on = i < u.ActionsLeft;
                Raylib.DrawRectangleRounded(pip, 0.5f, 4, Raylib.Fade(on ? Pal.Accent : Pal.RGBA(28, 39, 51), txtA));
            }
            // the short form: SQUADDIE and longer ran into the class glyph, and half the squad is one by mission 2
            Cfg.Text(u.IsVip ? "ASSET" : Run.RankShort[Util.Clamp(u.Rank, 0, Run.RankShort.Length - 1)], new Vector2((int)r.X + 58, (int)r.Y + 33), 12, 1f, Raylib.Fade(u.IsVip ? Pal.VipGold : Pal.TxtDim, txtA));
            // W12: the class silhouette in the chip's lower-right corner — the same shape the board
            // draws, so chip -> soldier matching is instant even before names are learned.
            Renderer.DrawCodexGlyph(u.Cls, new Vector2(r.X + 117, r.Y + 34),
                Raylib.Fade(u.IsVip ? Pal.VipGold : Pal.Friend, (sel ? 1f : 0.75f) * txtA), 0.8f);

            // role tag: DOWN countdown (FUL-7) outranks WOUNDED (red), else custom tag / strengths; the captive's has the lift
            if (u == g.Vip && g.LiftIn > 0)
            {
                string lift = $"LIFT: {g.LiftIn} {(g.LiftIn == 1 ? "TURN" : "TURNS")}"; if (Cfg.Measure(lift, 12, 1f).X > r.Width - 14) lift = $"LIFT: {g.LiftIn}";
                Cfg.Text(lift, new Vector2((int)r.X + 9, (int)r.Y + 45), 12, 1f, Raylib.Fade(Pal.VipGold, txtA));
            }
            if (!u.IsVip)
            {
                if (down)
                {
                    // review F4: the freeze needs a standing squad — during the orphan tick the
                    // chip shows the countdown too, never a lying steady "HOLDING ON".
                    bool holdUp = g.Players.Any(q => q.Alive && !q.Downed && !q.IsVip);
                    string dtag = u.CarriedBy != null ? $"CARRIED BY {u.CarriedBy.Name}" : u.Stabilized ? (holdUp ? "HOLDING ON" : $"FADING ({u.DownedTurns})")
                                               : $"BLEEDING OUT ({u.DownedTurns})";
                    if (Cfg.Measure(dtag, 12, 1f).X > r.Width - 14) dtag = u.CarriedBy != null ? "CARRIED" : u.Stabilized ? dtag : $"BLEEDS ({u.DownedTurns})";       // large text: the count stays, the word gives way
                    Cfg.Text(dtag,
                        new Vector2((int)r.X + 9, (int)r.Y + 45), 12, 1f, Raylib.Fade(u.Stabilized ? Pal.Suspect : Pal.Foe, txtA));
                }
                else if (u.Wound > 0 || Wounds.DownStays && u.WasDownedThisMission)
                    Cfg.Text(u.Wound == 0 ? "WENT DOWN" : Wounds.Stay ? "WOUNDED" : $"WOUNDED ({u.Wound})", new Vector2((int)r.X + 9, (int)r.Y + 45), 12, 1f, Raylib.Fade(Pal.Foe, txtA));
                else
                {
                    var (own, custom) = DisplayTag(u);
                    int room = (int)r.Width - 14; if (Cfg.Measure(own, 12, 1f).X > room) own = Clip(own.Replace("SPECIALIST", "SPEC."), 12, room);      // two lines at once: KILL/ARMOR
                    if (own.Length > 0)
                        Cfg.Text(own, new Vector2((int)r.X + 9, (int)r.Y + 45), 12, 1f, Raylib.Fade(custom ? Pal.Friend : Pal.Accent, txtA));
                }
            }

            RosterChips.Add((rest, u));   // hit-test the resting position, not the mid-slide rect
            if (u == SpentCard && !u.CanAct && Inp.GetTime() < SpentCardUntil)
            {
                var say = new Rectangle(r.X + r.Width + 8, r.Y + 8, Cfg.Measure("NO ACTIONS LEFT", 13, 1f).X + 16, 24);
                Raylib.DrawRectangleRec(say, Pal.RGBA(8, 12, 17, 225)); Raylib.DrawRectangleLinesEx(say, 1f, Pal.Accent);
                Cfg.Text("NO ACTIONS LEFT", new Vector2(say.X + 8, say.Y + 5), 13, 1f, Pal.Accent);
            }
        }
        DrawSquadChip(g);
    }

    // ---------------- top bar ----------------
    // W10 (owner feedback — "looks terrible"): the bar is three DELIBERATE zones sharing one
    // vertical center (cy 26): LEFT turn/phase + concealment, CENTER mission + objective (+
    // secondary bonus below), RIGHT squad/hostile counts + labeled pressure meter + heat + mute
    // + END TURN. The right zone lays out right-to-left from the screen edge and the center
    // group clamps into the remaining span, so the zones can never collide. Subtle hairline
    // separators mark the zone boundaries. Every pre-W10 readout survives — just regrouped.
    static void DrawTopBar(Game g)
    {
        // FUL-11 CEREMONY — the m6 finale rides a red-tinged top plate (+ a hairline red top
        // edge) so the capstone fight is marked from the first frame to the last. Value/alpha
        // match the normal plate exactly — only the hue shifts toward the danger role, so no
        // readout loses contrast (squint test) and heat-0 non-finale missions stay byte-stable.
        bool finale = g.Mode == GameMode.Campaign && g.RunState != null
                   && g.RunState.Mission >= Run.MaxMissions;
        Color plateTop = finale ? Pal.RGBA(30, 9, 13, 235) : Pal.RGBA(8, 12, 17, 235);
        Color plateBot = finale ? Pal.RGBA(30, 9, 13, 0)   : Pal.RGBA(8, 12, 17, 0);
        // dark as far as the second row of text, and only then gone: the board runs on under it
        int solid = (int)Cfg.HudTopInset - 4;
        Raylib.DrawRectangle(0, 0, Cfg.ScreenW, solid, plateTop); Raylib.DrawRectangleGradientV(0, solid, Cfg.ScreenW, 22, plateTop, plateBot);
        if (finale) Raylib.DrawRectangle(0, 0, Cfg.ScreenW, 2, Raylib.Fade(Pal.Foe, 0.45f));
        const int cy = 26;   // shared vertical center for the whole bar
        // FUL-12: pill hover anchors are re-published per frame; a pill not drawn this frame must
        // not keep a stale rect alive (an empty rect can never be hovered).
        HoverBox = default; _turnPillRect = _concealedRect = _heatRect = _pressureRect = _cacheRect = _bonusRect = default;

        // ---- LEFT ZONE: turn/phase + concealment ------------------------------------------
        bool playerTurn = g.Phase != Phase.EnemyTurn;
        string turnTxt = playerTurn ? "PLAYER TURN" : "ENEMY TURN";
        Color turnCol = playerTurn ? Pal.Friend : Pal.Foe;
        float lx = 16;
        float pillW = Cfg.Measure(turnTxt, 16, 1f).X + 30;
        var pill = new Rectangle(lx, cy - 15, pillW, 30);
        Raylib.DrawRectangleRounded(pill, 0.4f, 8, Pal.Panel);
        Raylib.DrawRectangleLinesEx(pill, 1.5f, Raylib.Fade(turnCol, 0.6f));
        CenterText(turnTxt, pill, 16, turnCol);
        _turnPillRect = pill;
        lx += pillW + 10;

        // 4.4 concealment pill: while the squad is hidden, a pulsing CONCEALED pill rides next
        // to the turn pill (same stealth-state family); it vanishes the moment stealth breaks.
        bool showConcealed = g.SquadConcealed && (g.Phase == Phase.PlayerTurn || g.Phase == Phase.EnemyTurn);
        if (showConcealed)
        {
            // W5 (audit newplayer-3): the pulse used to run 0.55 +- 0.45, i.e. a FLOOR of 0.10 for
            // the label and 0.05 for the border, on a ~1.8 s period — so for part of every cycle
            // the pill read as OFF. Concealment is the first rule the onboarding teaches and the
            // one that decides where the whole first fight starts; the auditor (and a reviewer
            // before them) both misread a trough-phase frame as "not concealed". Measured: peak
            // luma-sum in the label box swung 2.2x (193/206/418/237) at CONSTANT game state.
            // It still breathes — 0.78 +- 0.22, i.e. 56%..100% — but the state never disappears,
            // and the border no longer takes an extra 0.5x on top of the trough.
            float pulse = ConcealPulse((float)Now());
            float cw = Cfg.Measure("CONCEALED", 14, 1f).X + 26;
            var cpill = new Rectangle(lx, cy - 15, cw, 30);
            Raylib.DrawRectangleRounded(cpill, 0.4f, 8, Pal.Panel);
            Raylib.DrawRectangleLinesEx(cpill, 1.5f, Raylib.Fade(Pal.Friend, (OldChrome ? 0.5f : 0.85f) * pulse));
            CenterText("CONCEALED", cpill, 14, Raylib.Fade(Pal.Friend, pulse));
            _concealedRect = cpill;
            lx += cw + 10;
        }
        float leftEnd = lx;

        // ---- RIGHT ZONE (laid out right-to-left): END TURN, mute, heat, pressure, counts ----
        float rx = Cfg.ScreenW - 20;
        // end turn (turns into a confirm prompt if soldiers still have actions)
        EndTurnRect = new Rectangle(Cfg.ScreenW - 170, cy - 15, 150, 30);
        bool canEnd = g.IsPlayerInteractive();
        if (Game.Swift && g.Phase == Phase.EnemyTurn) DrawButtonRect(EndTurnRect, "FASTER", "SPACE", true, g.Hurrying, Pal.Foe);      // held down
        else if (g.Walking) DrawButtonRect(EndTurnRect, "HALT", "ESC", true, true, Pal.Accent);
        else if (g.MarchWaits) DrawButtonRect(EndTurnRect, g.MarchCount is { } go ? $"MARCH {go}" : "MARCH ON", "ENT", canEnd, false, Pal.Friend);
        else if (g.EndTurnArmed)
            DrawButtonRect(EndTurnRect, "CONFIRM?", "ENT", canEnd, true, Pal.Accent);
        else
            DrawButtonRect(EndTurnRect, "END TURN", "ENT", canEnd, false, Pal.Accent);
        rx = EndTurnRect.X - 16;
        DrawMarchNote(g);

        // mute indicator (small, dim — a persistent state, not a signal)
        if (!Audio.Enabled)
        {
            float mw = Cfg.Measure("MUTED (M)", 12, 1f).X;
            Cfg.Text("MUTED (M)", new Vector2(rx - mw, cy - 6), 12, 1f, Pal.TxtDim);
            rx -= mw + 16;
        }

        // Difficulty indicator. Off at heat 0 (so the standard fight stays byte-identical); RED
        // above it, and W5 adds a GREEN chip at the RECRUIT rung — the player should never be in
        // doubt which difficulty their run is being played at, in either direction.
        bool hRecruit = Sightline.Heat.IsRecruit(g.HeatLevel);
        if (g.HeatLevel > 0 || hRecruit)
        {
            string ht = Sightline.Heat.Label(g.HeatLevel);
            Color hc = hRecruit ? Pal.Good : Pal.Foe;
            float hw = Cfg.Measure(ht, 14, 1f).X + 22;
            var hp = new Rectangle(rx - hw, cy - 13, hw, 26);
            Raylib.DrawRectangleRounded(hp, 0.4f, 8, Pal.Panel);
            Raylib.DrawRectangleLinesEx(hp, 1.5f, Raylib.Fade(hc, 0.6f));
            CenterText(ht, hp, 14, hc);
            _heatRect = hp;
            rx -= hw + 16;
        }

        // anti-turtle PRESSURE meter (camp-friendly campaign objectives only): a LABELED stack —
        // the word above, the rung pips below — so the pips are never a mystery row of boxes.
        if (g.Mode != GameMode.Endless && g.Mode != GameMode.Skirmish && g.PressureClockHud)
        {
            float pw = PressureMeterWidth(g);
            DrawPressureMeter(g, rx - pw, cy);
            _pressureRect = new Rectangle(rx - pw - 3, cy - 16, pw + 6, 32);   // label + pip stack
            rx -= pw + 18;
        }

        // squad / hostile counts (the VIP isn't a combatant, so it's excluded from the tally).
        // Wave 4: a faction mission names its enemy by FACTION (a persistent reminder of who
        // you're fighting + which positional rule is in effect); otherwise the generic HOSTILES.
        int friends = g.AlivePlayers().Count(p => !p.IsVip);
        rx -= DrawCounterR(rx, cy, Pal.Foe, g.FoeCountHud) + 18;
        rx -= DrawCounterR(rx, cy, Pal.Friend, $"{friends}  SQUAD") + 18;
        float rightStart = rx + 2;

        // subtle zone separators (hairlines, not chrome)
        Raylib.DrawRectangle((int)leftEnd + 2, cy - 12, 1, 24, Raylib.Fade(Pal.PanelBd, 0.9f));
        Raylib.DrawRectangle((int)rightStart - 2, cy - 12, 1, 24, Raylib.Fade(Pal.PanelBd, 0.9f));

        // ---- CENTER ZONE: mission + objective (+ secondary bonus on a second line) ----------
        // Accent discipline (60-30-10): the objective readout uses ONE primary accent (amber, the
        // "objective" role) so it doesn't compete with the genuine state colors (green/red) used
        // for the secondary-bonus tracker + the pressure meter. The exception is a gold ASSET/HVT
        // objective (escort/rescue/decapitate), where gold is the semantic role for the thing you
        // protect or hunt — and the objective glyph carries the type by shape regardless of hue.
        string preTxt; Color preCol; string objTxt; Color objCol; bool glyph = false;
        if (g.Mode == GameMode.Endless)
        {
            // PROGRAM HORIZON W2: LAST STAND replaces the objective readout with the WAVE/BEST counter.
            preTxt = "LAST STAND"; preCol = Raylib.Fade(Pal.Foe, 0.85f);
            objTxt = g.EndlessHud; objCol = Pal.Foe;
        }
        else if (g.Mode == GameMode.Skirmish)
        {
            // PROGRAM HORIZON W4: SKIRMISH/DAILY show "SKIRMISH — <OBJ>" or "DAILY <stamp>  BEST n".
            preTxt = ""; preCol = Pal.TxtDim;
            objTxt = g.SkirmishHud; objCol = g.DailyMode ? Pal.Accent : Pal.Friend;
        }
        else if (g.Mode == GameMode.Training)
        {
            // T1: the drill is not "MISSION 1/6" — saying so would be the first thing the onboarding
            // lies about. It reports the lesson it is on, or CLEAR THE FIELD once teaching is done.
            preTxt = "TRAINING OP"; preCol = Raylib.Fade(Pal.Good, 0.85f);
            objTxt = g.TrainStep >= 0
                ? $"{Game.TrainLessons[g.TrainStep].Code}   {g.TrainCount}/{g.TrainOf}"
                : "CLEAR THE FIELD" + g.FoesLeftTag;
            objCol = Pal.Good;
        }
        else
        {
            // FUL-11: the finale's prefix names the moment in the danger hue (the LAST STAND
            // precedent for a red pre-label); every other mission keeps the dim counter.
            preTxt = finale ? "FINALE" : $"MISSION {g.RunState.Mission}/{Run.MaxMissions}";
            preCol = finale ? Raylib.Fade(Pal.Foe, 0.85f) : Pal.TxtDim;
            glyph = true;
            switch (g.Objective)
            {
                case Objective.Hack or Objective.Sabotage when g.WayOutHud is { } wayOut: objTxt = wayOut; objCol = Pal.Good; break;
                case Objective.Evac: objTxt = "EXTRACT"; objCol = Pal.Accent; break;
                case Objective.Hack: objTxt = $"HACK {g.HackProgress}/{Game.HackRequired}"; objCol = Pal.Accent; break;
                case Objective.Sabotage: objTxt = $"SABOTAGE {g.SabotageBlown.Count}/{g.ChargesAsked}"; objCol = Pal.Accent; break;
                case Objective.Escort: objTxt = "ESCORT VIP"; objCol = Pal.VipGold; break;
                case Objective.Rescue: objTxt = g.CaptiveLocked ? "RESCUE CAPTIVE" : g.CaptiveHud; objCol = Pal.VipGold; break;
                case Objective.Steal: objTxt = g.CanGrab(g.Selected) ? "GRAB THE DRIVE [H]" : g.LootOnGround ? "STEAL THE DRIVE" : "EXTRACT THE DRIVE"; objCol = Pal.VipGold; break;
                case Objective.Defend when g.HoldLive:
                    var hold = g.HoldNow();
                    objTxt = $"HOLD {g.HeldRounds}/{Game.HoldNeed}  GROUND {Math.Max(0, g.GroundLeft)}/{Game.GroundMax}" + (hold == Game.HoldState.Contested ? "  CONTESTED" : hold == Game.HoldState.Taken ? "  LOSING IT" : hold == Game.HoldState.Empty ? "  ENTER THE ZONE" : "");
                    objCol = hold == Game.HoldState.Taken ? Pal.Foe : hold == Game.HoldState.Contested ? Pal.Suspect : Pal.Accent; break;
                case Objective.Defend: objTxt = $"DEFEND {Math.Min(g.Turn, Game.DefendTurns)}/{Game.DefendTurns}"; objCol = Pal.Accent; break;
                case Objective.Decapitate when g.RelayStage:
                    objTxt = g.WardFailing ? "WARD FAILING - GET READY" : $"1/2  CUT THE RELAYS {g.SabotageBlown.Count}/{g.SabotageSites.Count}"; objCol = Pal.Accent; break;
                case Objective.Decapitate when g.LiftOn:
                    objTxt = g.LiftText; objCol = g.LiftLeft <= 2 ? Pal.Foe : g.RelayLit ? Pal.Suspect : Pal.VipGold; break;
                case Objective.Decapitate when g.WardIsBack: objTxt = "2/2  THE WARD IS BACK"; objCol = Pal.Suspect; break;
                case Objective.Decapitate:
                    // W4 GUARDED HVT: read the guarded state at a glance — danger-red "TARGET GUARDED"
                    // while a bodyguard shields it (peel the guards first), gold "KILL THE TARGET" once
                    // it's open to a kill.
                    if (g.HasHvt && !Vision.Shows(g.Hvt)) { objTxt = g.HuntHud; objCol = Pal.VipGold; }   // its guard state is not known yet
                    else if (g.HasHvt && g.Hvt.HvtGuarded) { objTxt = "TARGET GUARDED"; objCol = Pal.Foe; }
                    else if (g.HasHvt)                { objTxt = "KILL THE TARGET"; objCol = Pal.VipGold; }
                    else                              { objTxt = "KILL THE TARGET"; objCol = Pal.VipGold; }
                    break;
                default: objTxt = "ELIMINATE" + g.FoesLeftTag; objCol = Pal.Accent; break;
            }
        }
        // measure the group: [prefix]  [glyph] OBJECTIVE — centered on the screen, clamped into
        // the span the left/right zones leave free so it can never collide with either.
        float preW = string.IsNullOrEmpty(preTxt) ? 0 : Cfg.Measure(preTxt, 14, 1f).X + 14;
        float glyphW = glyph ? 25 : 0;
        float objW = Cfg.Measure(objTxt, 16, 1f).X;
        if (preW + glyphW + objW > rightStart - leftEnd - 28) (preTxt, preW) = ("", 0);      // the objective before the mission's number
        float total = preW + glyphW + objW;
        float cx = Cfg.ScreenW / 2f - total / 2f;
        cx = Util.Clamp(cx, leftEnd + 14, rightStart - total - 14);
        if (!string.IsNullOrEmpty(preTxt))
            Cfg.Text(preTxt, new Vector2((int)cx, cy - 7), 14, 1f, preCol);
        // 5.4/5.5: a semantic glyph left of the objective text (shape redundancy, not hue alone)
        if (glyph) DrawObjectiveIcon(g.Objective, cx + preW + 8, cy, objCol);
        Cfg.Text(objTxt, new Vector2((int)(cx + preW + glyphW), cy - 8), 16, 1f, objCol);
        // W11: publish the objective group's rect so hovering the readout explains the goal
        // (DrawHudHovers → Codex.ObjectiveDesc — the codex line, one source of truth).
        _objectiveRect = new Rectangle(cx - 4, cy - 15, total + 8, 30);

        // optional secondary objective (3.9): green while on track, red once blown — a smaller
        // second line centered under the objective group so mission + bonus read as one block.
        // W10: the INTEL CACHE clock rides the SAME line, right of the bonus (gold — it matches the
        // board diamond), so the whole "extra value on this map" story reads in one glance.
        {
            string sec = g.Secondary != SecondaryKind.None ? g.SecondaryLine : "";
            string cache = g.CachePresent ? g.CacheIsSupplies ? "SUPPLIES ON THE FIELD" : $"CACHE: {g.CacheTurnsLeft} TURN{(g.CacheTurnsLeft == 1 ? "" : "S")}" : "";
            float sw = string.IsNullOrEmpty(sec) ? 0 : Cfg.Measure(sec, 12, 1f).X;
            float cw = string.IsNullOrEmpty(cache) ? 0 : Cfg.Measure(cache, 12, 1f).X;
            float gap = (sw > 0 && cw > 0) ? 14f : 0f;
            var next = g.WaveHud is { now: true } lands ? lands : g.RallyHud is { now: true } sets ? sets : g.WaveHud ?? g.RallyHud; string wave = next?.say; float vw = wave == null ? 0 : Cfg.Measure(wave, 12, 1f).X + (sw + cw > 0 ? 14f : 0f);
            float total2 = vw + sw + gap + cw;
            if (total2 > 0)
            {
                float sx = Util.Clamp(cx + preW + (glyphW + objW) / 2f - total2 / 2f, leftEnd + 14, rightStart - total2 - 14);
                if (wave != null) { Cfg.Text(wave, new Vector2((int)sx, 44), 12, 1f, next.Value.now ? Pal.Foe : Pal.Accent); sx += vw; }
                if (sw > 0)
                {
                    Cfg.Text(sec, new Vector2((int)sx, 44), 12, 1f, g.SecondaryState switch { Game.BonusState.Earned => Pal.Good, Game.BonusState.Lost => Pal.Foe, _ => Pal.Txt });
                    _bonusRect = new Rectangle(sx - 2, 42, sw + 4, 16);
                }
                if (cw > 0)
                {
                    Cfg.Text(cache, new Vector2((int)(sx + sw + gap), 44), 12, 1f,
                                      !g.CacheIsSupplies && g.CacheTurnsLeft <= 2 ? Pal.Foe : Pal.VipGold);
                    _cacheRect = new Rectangle(sx + sw + gap - 2, 42, cw + 4, 16);
                }
            }
        }
    }

    /// Right-zone counter: a team dot + count/label at 14px, vertically centered on `cy`,
    /// RIGHT-aligned so callers can flow the top bar right-to-left. Returns the drawn width.
    static float DrawCounterR(float rightX, int cy, Color dot, string text)
    {
        float tw = Cfg.Measure(text, 14, 1f).X;
        float w = 16 + tw;
        Raylib.DrawCircle((int)(rightX - w + 5), cy, 5.5f, dot);
        Cfg.Text(text, new Vector2((int)(rightX - tw), cy - 7), 14, 1f, Pal.Txt);
        return w;
    }

    /// Width of the labeled pressure stack (max of the word + the pip row) for right-to-left layout.
    static float PressureMeterWidth(Game g)
    {
        float lw = Cfg.Measure("PRESSURE", 12, 1f).X;
        float pips = Game.PressureMax * 12 - 3;   // pipW 9 + gap 3
        return MathF.Max(lw, pips);
    }

    // Anti-turtle PRESSURE meter: a labeled stack — the word (red once
    // the clock escalates) above N rung pips that fill hollow -> solid red. The active rung
    // pulses, and at max the frames flash, so the rising threat reads at a glance. Tinted red
    // only when live (a genuine threat state). Shape-redundant (filled vs hollow), so it works
    // in the colorblind palette too.
    static void DrawPressureMeter(Game g, float x, int cy)
    {
        int rung = g.Pressure, max = Game.PressureMax;
        bool maxed = rung >= max;
        bool live = rung > 0;
        const string lbl = "PRESSURE";
        float w = PressureMeterWidth(g);
        float lw = Cfg.Measure(lbl, 12, 1f).X;
        Cfg.Text(lbl, new Vector2((int)(x + w / 2 - lw / 2), cy - 14), 12, 1f, live ? Pal.Foe : Pal.TxtDim);
        const int pipW = 9, pipH = 12, gap = 3;
        float px = x + w / 2 - (max * (pipW + gap) - gap) / 2f;
        float pulse = 0.6f + 0.4f * (float)Math.Sin(Now() * 5.0);
        for (int i = 0; i < max; i++)
        {
            var r = new Rectangle(px + i * (pipW + gap), cy + 1, pipW, pipH);
            bool filled = i < rung;
            if (filled)
            {
                // solid red fill; the leading (newest) rung pulses + gets a bright top edge so the
                // "current level" reads at a glance.
                bool lead = i == rung - 1;
                Raylib.DrawRectangleRec(r, lead ? Raylib.Fade(Pal.Foe, pulse) : Pal.Foe);
                if (lead) Raylib.DrawRectangle((int)r.X, (int)r.Y, (int)r.Width, 2, Pal.RGBA(255, 210, 200));
            }
            else
            {
                // empty rungs get a faint filled body so the hollow vs solid contrast is obvious
                // (and shape-redundant for colorblind mode), then an outline.
                Raylib.DrawRectangleRec(r, Pal.RGBA(26, 22, 24));
            }
            Raylib.DrawRectangleLinesEx(r, 1f, Raylib.Fade(maxed ? Pal.Foe : Pal.TxtDim, maxed ? pulse : 0.6f));
        }
    }

    // ---------------- active-boons strip ----------------
    // Small gold chips with each doctrine's name, or one with their number when there is no room, right-anchored just under the
    // top bar so the player always sees which run modifiers are live. Draws nothing when the
    // run has no boons (so heat-0 / boon-less runs stay byte-identical). Render-only.
    static void DrawBoonStrip(Game g)
    {
        _boonChips.Clear();   // W11: republished every frame for the hover tooltip (DrawHudHovers)
        var boons = g.RunState?.ActiveBoons.ConvertAll(b => b);
        if (boons == null || boons.Count == 0) return;

        const float size = 12f, padX = 7f, h = 18f, gap = 5f, y = 46f;
        // measure right-to-left so the strip hugs the screen's right edge (clear of the
        // left roster strip, the heat pill and the end-turn button above it)
        float x = Cfg.ScreenW - 20f;
        var chips = boons.Select(b => (word: BoonDef.Name(b), title: BoonDef.Name(b), says: BoonDef.Desc(b))).ToList();
        if (chips.Sum(c => Cfg.Measure(c.word, size, 1f).X + padX * 2f + gap) > 330f)
            chips = new() { ($"{boons.Count} DOCTRINES", "YOUR DOCTRINES", string.Join("\n", chips.Select(c => $"{c.word}: {c.says}"))) };
        for (int i = chips.Count - 1; i >= 0; i--)
        {
            string code = chips[i].word;
            float tw = Cfg.Measure(code, size, 1f).X;
            float w = tw + padX * 2f;
            x -= w;
            var chip = new Rectangle(x, y, w, h);
            Panel(chip);
            Raylib.DrawRectangleRounded(chip, 0.4f, 6, Raylib.Fade(Pal.Panel, 0.85f));
            Raylib.DrawRectangleLinesEx(chip, 1f, Raylib.Fade(Pal.VipGold, 0.55f));
            Cfg.Text(code, new Vector2(x + padX, y + 3f), size, 1f, Pal.VipGold);
            _boonChips.Add((chips[i].title, chips[i].says, chip));
            x -= gap;
        }
    }

    // W11: hover-tooltip anchors for the passive readouts (objective line + boon chips).
    // FUL-12: joined by the top-bar pill anchors (turn / concealed / heat / pressure / cache),
    // so EVERY top-bar pill hover produces a card.
    static Rectangle _objectiveRect, _bonusRect;
    public static Rectangle ObjectiveRect => _objectiveRect;
    static Rectangle _turnPillRect, _concealedRect, _heatRect, _pressureRect, _cacheRect;
    internal static Rectangle HeatPill => _heatRect;
    internal static Rectangle MarchNoteBox => _marchNoteEnd > 0f ? _marchNote : default;
    internal static Rectangle HoverBox;       // the card DrawHoverCard drew last, this frame
    static readonly System.Collections.Generic.List<(string title, string says, Rectangle rect)> _boonChips = new();

    /// FUL-12 helper: is this pill hovered (or force-framed for a headless shot)? A pill absent
    /// this frame has an EMPTY rect, so neither path can conjure a card for chrome that isn't there.
    static bool PillHover(Game g, Vector2 m, Rectangle r, string forceId)
        => r.Width > 0 && (Raylib.CheckCollisionPointRec(m, r) || (g.NoPersist && _forcedHover == forceId));

    /// W11: lightweight hover tooltips for the passive readouts — the objective line ("what am I
    /// actually doing?") and the gold boon codes ("what does STK mean?"). Live phases only; the
    /// LAST STAND wave counter is self-describing, so Endless skips the objective card.
    /// FUL-12: every top-bar pill now answers a hover — the card text states the RULE each pill
    /// tracks, pulling its numbers from the live constants so the explanation can never drift.
    static void DrawHudHovers(Game g)
    {
        if (g.Phase != Phase.PlayerTurn && g.Phase != Phase.EnemyTurn) return;
        var m = Mouse();

        if (g.Mode != GameMode.Endless
            && (Raylib.CheckCollisionPointRec(m, _objectiveRect) || (g.NoPersist && _forcedHover == "obj")))
        {
            DrawHoverCard(Codex.ObjectiveName(g.Objective), (g.ZoneRule ?? Codex.ObjectiveDesc(g.Objective)) + (g.BriefKept != null ? " Click to read the briefing again." : ""),
                          _objectiveRect.X, _objectiveRect.Y + _objectiveRect.Height + 6, Pal.Accent);
            return;
        }
        if (PillHover(g, m, _turnPillRect, "turn"))
        {
            bool pt = g.Phase != Phase.EnemyTurn;
            DrawHoverCard(pt ? "PLAYER TURN" : "ENEMY TURN",
                pt ? "Each soldier has 2 actions: move, then fire / overwatch / support. FIRE costs 1 action and never ends the turn. END TURN [Enter] hands the board to the enemy."
                   : "Hostiles are acting. Your overwatch, focus cones and braces fire as they move." + (Game.Swift ? " Hold [Space] to hurry them." : ""),
                _turnPillRect.X, _turnPillRect.Y + _turnPillRect.Height + 6, pt ? Pal.Friend : Pal.Foe);
            return;
        }
        if (PillHover(g, m, _concealedRect, "concealed"))
        {
            DrawHoverCard("CONCEALED",
                $"The enemy hasn't seen the squad. Your first attack from hiding is an AMBUSH (+{Combat.AmbushAim} aim, +{Combat.AmbushCrit} crit). Attacking, or moving right beside a foe, breaks concealment.",
                _concealedRect.X, _concealedRect.Y + _concealedRect.Height + 6, Pal.Friend);
            return;
        }
        if (PillHover(g, m, _heatRect, "heat"))
        {
            bool cardRecruit = Sightline.Heat.IsRecruit(g.HeatLevel);
            var mods = Sightline.Heat.Active(g.HeatLevel).Select(hm => (hm.Name, Sightline.Heat.Card(hm, g.Mode))).ToList();
            DrawHoverCard(Sightline.Heat.Label(g.HeatLevel),
                cardRecruit
                    ? $"The on-ramp rung, below standard — {string.Join(".  ", mods.Select(r => $"{r.Item1}: {r.Item2}"))}.  Same objectives and roster; no intel bonus, and a win here does not raise the heat ceiling."
                    : string.Join(" ", new[] { g.DailyMode ? "Set by the day." : null, g.Mode == GameMode.Campaign ? $"Pays +{Sightline.Heat.IntelBonus(g.HeatLevel)} intel per mission." : null }.Where(s => s != null)),
                _heatRect.X, _heatRect.Y + _heatRect.Height + 6, cardRecruit ? Pal.Good : Pal.Foe, rows: cardRecruit ? null : mods);
            return;
        }
        if (PillHover(g, m, _pressureRect, "pressure"))
        {
            DrawHoverCard("PRESSURE",
                g.PressureCard,
                _pressureRect.X, _pressureRect.Y + _pressureRect.Height + 6, g.Pressure > 0 ? Pal.Foe : Pal.TxtDim);
            return;
        }
        if (PillHover(g, m, _bonusRect, "bonus"))
        {
            DrawHoverCard(g.SecondaryName, g.SecondaryCard, _bonusRect.X, _bonusRect.Y + _bonusRect.Height + 6,
                g.SecondaryState switch { Game.BonusState.Earned => Pal.Good, Game.BonusState.Lost => Pal.Foe, _ => Pal.Txt });
            return;
        }
        if (PillHover(g, m, _cacheRect, "cache"))
        {
            DrawHoverCard(g.CacheIsSupplies ? "SUPPLIES" : "INTEL CACHE",
                g.CacheIsSupplies ? "The first soldier short of something to step onto it gets a full magazine, every utility item and the class action back. It stays until then." : $"A gold cache is on the field: the first soldier to step onto it banks +{Game.CacheIntelMin}-{Game.CacheIntelMax} intel. It goes dark in {g.CacheTurnsLeft} player turn{(g.CacheTurnsLeft == 1 ? "" : "s")} — a risk/reward detour.",
                _cacheRect.X, _cacheRect.Y + _cacheRect.Height + 6, Pal.VipGold);
            return;
        }
        foreach (var (chip, u) in RosterChips)
            if (Raylib.CheckCollisionPointRec(m, chip) && ChipSays(u) is { Length: > 0 } says) { DrawHoverCard(u.Name, says, chip.X + chip.Width + 8, chip.Y, Pal.Accent, off: View3D.MarkerRect(g, u)); return; }
        if (g.PointsAtBoard(m) && !Cards.Exists(c => Raylib.CheckCollisionPointRec(m, c)) && g.PickTile(m, out int dx, out int dy) && g.Players.Find(p => p.Alive && p.Downed && (p.X, p.Y) == (dx, dy)) is { } lies)
        { var foot = View3D.MarkerRect(g, lies); DrawHoverCard(lies.Name, Game.DownCard(lies), foot.X + foot.Width + 8, foot.Y, Pal.Foe, off: foot); return; }
        foreach (var (title, says, chip) in _boonChips)
        {
            if (!Raylib.CheckCollisionPointRec(m, chip) && !(g.NoPersist && _forcedHover == "boon")) continue;
            DrawHoverCard(title, says,
                          chip.X, chip.Y + chip.Height + 6, Pal.VipGold);
            return;
        }
    }

    // W11 harness seam for DrawHudHovers (screenshot only): SIGHTLINE_HOVERHUD=obj|boon frames the
    // objective / first-boon-chip hover card headless. FUL-12 adds turn|concealed|heat|pressure|cache
    // for the pill cards (each only fires when its pill actually drew this frame). Read once; null in
    // every normal run, and the use sites gate on g.NoPersist so a stray env var can never force a
    // card in live play.
    static readonly string _forcedHover = Environment.GetEnvironmentVariable("SIGHTLINE_HOVERHUD");

    /// A small anchored hover card: accent title + wrapped body (~300px column), clamped on-screen.
    /// `rows`: a table above the text, the names in one column and what they do in the next.
    static void DrawHoverCard(string title, string body, float ax, float ay, Color accent, int wide = 300, System.Collections.Generic.List<(string name, string does)> rows = null, Rectangle off = default)
    {
        var lines = string.IsNullOrEmpty(body) ? new() : body.Split('\n').SelectMany(p => WrapText(p, 12, wide)).ToList();
        int w = (int)Cfg.Measure(title, 14, 1f).X;
        foreach (var ln in lines) w = Math.Max(w, (int)Cfg.Measure(ln, 12, 1f).X);
        int col = 0; var table = new System.Collections.Generic.List<(string name, string does)>();
        foreach (var (name, does) in rows ?? new())
        {
            col = Math.Max(col, (int)Cfg.Measure(name, 12, 1f).X + 14); int at = 0;
            foreach (var part in does.Split("; ")) foreach (var ln in WrapText(char.ToUpperInvariant(part[0]) + part[1..], 12, wide)) { table.Add((at++ == 0 ? name : null, ln)); w = Math.Max(w, col + (int)Cfg.Measure(ln, 12, 1f).X); }
        }
        foreach (var (_, does) in table) w = Math.Max(w, col + (int)Cfg.Measure(does, 12, 1f).X);
        w += 20; int gaps = table.Count(r => r.name != null) * 4;
        int h = 28 + (lines.Count + table.Count) * 16 + gaps + 8;
        int x = Util.Clamp((int)ax, 8, Cfg.ScreenW - w - 8);
        int y = (int)UnderNote(new Vector2(x, Util.Clamp((int)ay, 8, Cfg.ScreenH - h - 8)), w, h).Y;
        // it names somebody on the board: beside them, not over them
        if (off.Width > 0 && Raylib.CheckCollisionRecs(off, new Rectangle(x, y, w, h)))
        {
            int under = (int)(off.Y + off.Height) + 6, over = (int)off.Y - 6 - h, right = (int)(off.X + off.Width) + 6;
            if (over >= Cfg.HudTopInset && y - over <= under - y) y = over; else if (under + h <= Cfg.ScreenH - 8) y = under; else if (over >= Cfg.HudTopInset) y = over; else if (right + w <= Cfg.ScreenW - 8) x = right;
        }
        var box = HoverBox = new Rectangle(x, y, w, h);
        Cards.Add(box);
        Raylib.DrawRectangleRounded(box, 0.14f, 6, Pal.RGBA(10, 14, 19, 252));
        Raylib.DrawRectangleLinesEx(box, 1.2f, Raylib.Fade(accent, 0.8f));
        Cfg.Text(title, new Vector2(x + 10, y + 8), 14, 1f, accent);
        int ty = y + 28;
        for (int i = 0; i < table.Count; i++)
        {
            if (table[i].name is { } name) { if (i > 0) ty += 4; Cfg.Text(name, new Vector2(x + 10, ty), 12, 1f, Pal.Accent); }
            Cfg.Text(table[i].does, new Vector2(x + 10 + col, ty), 12, 1f, Pal.Txt); ty += 16;
        }
        if (table.Count > 0) ty += 4;
        foreach (var ln in lines) { Cfg.Text(ln, new Vector2(x + 10, ty), 12, 1f, rows == null ? Pal.Txt : Pal.TxtDim); ty += 16; }
    }

    /// Where the log lies now: the one panel that gives way to whoever stands under it.
    public static Rectangle LogBox;
    static bool _logSet; static float _logY, _logH; static (int rows, float lift) _logAt; static double _logClock, _logWrong;
    public static void ForgetLog() => _logSet = false;

    /// The ground of a DEFEND on the picture: the fight is there also where nobody stands. The log keeps off it if it can, but is not put away for it.
    static System.Collections.Generic.List<Rectangle> HoldGround(Game g) => g.AutoPlay ? new() : g.HoldZone.Select(t => View3D.TileBox(g, t.Item1, t.Item2)).ToList();
    const float HoldWeighs = 8f;        // of all of it; a line dropped weighs 1
    const float PlaceWeighs = 8f;       // one place of the mission: the INTEL, the terminal, the drive
    public static bool LogOffPlaces = true;      // off only for the self-test

    /// Top and height of the log. It hides nobody on the picture: it drops its oldest lines, or lifts itself over them, whichever costs less, and goes
    /// home when home has been free for a while. Somebody who only walks through does not move it.
    static (float y, float h) PlaceLog(Game g, float x, float w, float bottom, float over, float lh, int shown)
    {
        const float air = 5f, highest = 210f; const int least = 2;
        var faces = g.AutoPlay ? null : View3D.Faces(g);
        bool Free(int rows, float lift)
        {
            if (rows == 0 || faces == null) return true;
            var r = new Rectangle(x - air, bottom - lift - over - rows * lh - air, w + 2f * air, over + rows * lh + 2f * air);
            foreach (var f in faces) if (Raylib.CheckCollisionRecs(f, r)) return false;
            return true;
        }
        var hold = HoldGround(g);
        var places = g.AutoPlay || !LogOffPlaces ? new() : View3D.PlaceBoxes(g);
        float Hides(int rows, float lift) { var r = new Rectangle(x, bottom - lift - over - rows * lh, w, over + rows * lh); return PlaceWeighs * places.Count(t => Raylib.CheckCollisionRecs(t, r)) + (hold.Count == 0 ? 0f : HoldWeighs * hold.Count(t => Raylib.CheckCollisionRecs(t, r)) / hold.Count); }
        (int rows, float lift) want = (0, 0f); float cost = float.MaxValue;
        for (int rows = shown; rows >= Math.Min(least, shown); rows--) for (float lift = 0f; bottom - lift - over - rows * lh >= highest; lift += 12f)
        {
            float c = (shown - rows) + (lift > 0f ? 1.5f + lift / 60f : 0f); if (c < cost) c += Hides(rows, lift);
            if (c < cost && Free(rows, lift)) (cost, want) = (c, (rows, lift));
        }
        double now = Now(); float dt = (float)Math.Clamp(now - _logClock, 0, 0.1); _logClock = now;
        var at = (rows: Math.Min(_logAt.rows, shown), _logAt.lift);
        if (at.rows > 0 && _logAt.rows == _logShown && shown > _logShown) at.rows = shown;       // a line more, and nobody in the way before
        _logShown = shown;
        if (!_logSet) { at = want; _logWrong = now; }
        else if (at == want) _logWrong = now;
        else if (now - _logWrong > (Free(at.rows, at.lift) && at.rows > 0 ? 1.2 : 0.25)) { at = want; _logWrong = now; }
        _logAt = at;
        float h = at.rows == 0 ? 0f : over + at.rows * lh, y = bottom - at.lift - h, k = _logSet ? 1f - MathF.Exp(-dt * 12f) : 1f;
        _logH += (h - _logH) * k; _logY += (y - _logY) * k; _logSet = true;
        if (MathF.Abs(h - _logH) < 0.5f && MathF.Abs(y - _logY) < 0.5f) (_logY, _logH) = (y, h);
        return (_logY, _logH);
    }
    static int _logShown;

    /// The newest entries as rows, at most `cap`: an entry too long for the panel goes on in the next row, set in, and loses no word.
    static System.Collections.Generic.List<(Stats.LogEntry e, string line, float inset)> LogRows(int cap)
    {
        const float inset = 10f; var log = Stats.CombatLog; var rows = new System.Collections.Generic.List<(Stats.LogEntry, string, float)>(); int wide = (int)LogTextWidth;
        for (int i = log.Count - 1; i >= 0 && rows.Count < cap; i--)
        {
            string text = log[i].Text ?? ""; var l = FitsWidth(text, LogRowFontSize, wide) ? new System.Collections.Generic.List<string> { text } : WrapText(text, LogRowFontSize, wide - (int)inset);
            for (int k = l.Count - 1; k >= 0 && rows.Count < cap; k--) rows.Add((log[i], Clip(l[k], LogRowFontSize, wide), k == 0 ? 0f : inset));
        }
        rows.Reverse(); return rows;
    }

    // ---------------- in-mission combat log ----------------
    // A compact, always-visible ledger of the last few consequential events (Stats.CombatLog,
    // always-on backend) anchored lower-right above the action bar. Team-colored + outcome-tinted,
    // very low-alpha background so it never fights the board, and it gives way to units (PlaceLog). Render-only.
    static void DrawCombatLog(Game g)
    {
        var log = LogRows(6);
        // Never draw an empty labeled void: with no events there's nothing to ledger, so the
        // panel is simply hidden until the first shot lands. The chrome height also tracks the
        // actual entry count (capped) so early in a mission it's a small 1-2 line strip, not a
        // tall dark box with one line at the top.
        LogTop = float.MaxValue; LogBox = default;
        if (log.Count == 0) { _logSet = false; return; }
        float w = LogPanelW;
        const float padX = LogPadX, padY = 6f;
        float lh = LogRowPitch();                       // R2 FIX 3: scales with the TEXT SIZE setting
        float headH = MathF.Max(18f, lh + 4f);          // the "LOG" header sits on the same type
        int shown = log.Count;
        float over = headH + padY;
        // bottom edge sits just above the action bar's TOP row (the W10 bar can wrap to extra
        // rows that grow upward; _barTop tracks it) and clear of the unit card (x 20..270)
        float x = LogPanelX;               // one source of truth — Hud.TipCardBox keeps clear of it
        var (y, h) = PlaceLog(g, x, w, MathF.Min(712f, _barTop - 8f), over, lh, shown);
        if (h < over + lh * 0.5f) return;               // somebody stands wherever it could go
        shown = Math.Min(shown, (int)((h - over) / lh + 0.05f));
        LogTop = y;
        var panel = LogBox = new Rectangle(x, y, w, h);

        // low-alpha frame so the board reads through it
        Panel(panel);
        Raylib.DrawRectangleRounded(panel, 0.10f, 6, Raylib.Fade(Pal.RGBA(8, 12, 17), 0.62f));
        Raylib.DrawRectangleLinesEx(panel, 1f, Raylib.Fade(Pal.PanelBd, 0.6f));
        // tiny header
        Cfg.Text("LOG", new Vector2(x + padX, y + 4f), 12, 1f, Pal.TxtDim);

        float ty = y + h - padY - shown * lh;           // while it folds the newest lines stay where they are
        int start = Math.Max(0, log.Count - shown);
        for (int i = start; i < log.Count; i++)
        {
            var (e, line, inset) = log[i];
            // base color by team (Player=0 -> Friend, else Foe), then tint by outcome
            Color c = e.Team == 0 ? Pal.Friend : Pal.Foe;
            switch (e.Outcome)
            {
                // theirs stays red: in the colour of our own good shots it was read as one
                case "KILL":  if (e.Team == 0) c = Pal.VipGold; break;            // bright: a death
                case "CRIT":  if (e.Team == 0) c = Pal.Accent;  break;            // crit pop
                case "GRAZE":
                case "MISS":  c = Pal.TxtDim;  break;            // dim: low-consequence
                // C1 VOICE: a soldier bark. Deliberately a QUIETER, cooler tone than every
                // mechanical line — the ledger's job is still "why did that happen", and the
                // words must never out-shout the numbers they sit between.
                case Voice.LogTag: c = Pal.Mix(Pal.TxtDim, Pal.Friend, 0.45f); break;
            }
            Cfg.Text(line, new Vector2(x + padX + inset, ty), 12, 1f, c);
            ty += lh;
        }
    }

    /// Truncate `text` (with an ellipsis) so it fits within `maxW` px at `size`.
    /// RESONANCE V1 — largest size in [minSize, maxSize] at which `text` fits `maxW`.
    /// Preferred over Clip for short proper names (shop titles): shrinking a couple of points
    /// keeps the WHOLE name readable, where an ellipsis throws information away.
    /// C5 — the FLOOR PROBE: fires when a shrink-to-fit falls all the way to its minimum, i.e.
    /// the point at which the next step is losing words. VOICETEST asserts this statically for the
    /// shop / war-room card bodies; this reports it for every fitter on a LIVE frame.
    public static Action<string, int, int> FloorProbe;

    static int FitSize(string text, int maxSize, int minSize, int maxW)
    {
        for (int s = maxSize; s > minSize; s--)
            if (Cfg.Measure(text, s, 1f).X <= maxW) return s;
        if (FloorProbe != null) FloorProbe(text, minSize, maxW);
        return minSize;
    }

    /// R2 FIX 3 — the largest size in (minSize..maxSize] at which `text` wraps into at most
    /// `rows` rows of width `maxW`, falling back to minSize. The card chrome in this game is
    /// fixed-pixel while W5's TEXT SIZE setting scales the type, so at 120% two-row bodies became
    /// three: the shop's Clip backstop then ellipsized mid-word ("…installed on a soldi…") and the
    /// WAR ROOM's `li < 2` cap dropped the third row's words entirely with no sign it had. One
    /// step of type shrink is strictly better than losing words — VOICETEST asserts every card
    /// body in the game fits at every shipped scale WITHOUT reaching the floor.
    public static int FitWrap(string text, int maxSize, int minSize, int maxW, int rows)
    {
        for (int sz = maxSize; sz > minSize; sz--)
            if (WrapText(text, sz, maxW).Count <= rows) return sz;
        if (FloorProbe != null) FloorProbe(text, minSize, maxW);
        return minSize;
    }

    /// R2 FIX 3 — the FIXED-PIXEL body columns whose text must survive every shipped TEXT SIZE.
    /// Derived here, once, from the same literals the draw code lays out with, so VOICETEST can
    /// assert the fit without a frame and the two can never drift apart.
    public const int ShopCardW = 808;                                            // DrawRequisition's card
    public const int ShopBodyWidth = (ShopCardW - 60 - 16) / 2 - 28 - 24;        // 314: col width less pad + icon gutter
    public const int WarColWidth = (Cfg.ScreenW - 60 * 2 - 24 * 2) / 3;          // 370: DrawWarRoom's three columns
    public const int WarUnlockBodyWidth = WarColWidth - 24 - 24;                 // 322: card inset, then its own padding
    public const int WarAchDescWidth = WarColWidth - 34 - 112;                   // 224: row inset less the progress lane
    /// Card-body type: authored size, the smallest size the fitter may fall to, and the row budget.
    public const int CardBodySize = 12, CardBodyMinSize = 10, CardBodyRows = 2;

    /// C5 — the TRUNCATION PROBE: fires whenever Clip actually throws characters away, with the
    /// original string. Ellipsis is the one failure mode a geometry audit cannot see (the painted
    /// box FITS — that is what Clip did), and it is information the player was meant to have.
    /// Null in every normal run.
    public static Action<string, int, int> ClipProbe;

    static string Clip(string text, int size, int maxW)
    {
        if (string.IsNullOrEmpty(text)) return text;
        // C5 THE HARD EDGES — DEFECT: the WRAPPER and the CLIPPER disagreed by less than a pixel,
        // and the player paid three characters for it. WrapText decides a line fits with
        // `(int)Measure(...) > maxW` — the int cast lets up to a pixel of overflow through — while
        // this used to decide with the raw float. So a 224.7px string in a 224px column was ONE
        // line to FitWrap (which therefore stopped shrinking) and TOO WIDE to Clip (which then ate
        // the tail): the WAR ROOM painted "Win a run with no soldier l…" at the 110% text size,
        // and VOICETEST could not see it because its assertion goes through WrapCount — the same
        // int-cast path that called the string fine. Both now ask the width question the same way.
        if (FitsWidth(text, size, maxW)) return text;
        if (ClipProbe != null) ClipProbe(text, size, maxW);
        while (text.Length > 1 && Cfg.Measure(text + "…", size, 1f).X > maxW)
            text = text.Substring(0, text.Length - 1);
        return text + "…";
    }

    /// The HP number on its bar, glyph by glyph: dark ink on the fill, light ink on the empty part. One dark ink made 7/13 read as 7/1.
    static void HpNumber(Unit u, Rectangle bar, float frac)
    {
        string s = $"{u.Hp}/{u.MaxHp}"; var m = Cfg.Measure(s, 12, 1f);
        float x0 = MathF.Round(bar.X + (bar.Width - m.X) * 0.5f), y = MathF.Round(bar.Y + (bar.Height - m.Y) * 0.5f), edge = bar.X + bar.Width * frac;
        for (int i = 0; i < s.Length; i++)
        {
            float a = i == 0 ? 0f : Cfg.Measure(s[..i], 12, 1f).X + 1f, b = Cfg.Measure(s[..(i + 1)], 12, 1f).X;
            Cfg.Text(s[i].ToString(), new Vector2(x0 + a, y), 12, 1f, x0 + (a + b) * 0.5f < edge ? Pal.RGBA(8, 14, 10) : Pal.Txt);
        }
    }

    // ---------------- bottom bar ----------------
    static void DrawBottomBar(Game g)
    {
        int barY = Cfg.ScreenH - 106; // floating panel anchored to the screen bottom (decoupled from the board)
        // a taller scrim so the board reading under the floating bar stays legible
        Raylib.DrawRectangleGradientV(0, Cfg.ScreenH - 150, Cfg.ScreenW, 150,
                                      Pal.RGBA(8, 12, 17, 0), Pal.RGBA(8, 12, 17, 238));

        // P43 THE SURFACE — the action bar's PLACEMENT is a policy. By default this is the flat
        // strip it has always been (`Begin` returns false and pushes nothing); with the console
        // placement the same draw lands on a horizontal world plane in front of the hologram.
        // The pivot is the PREVIOUS frame's `_barTop`, which is what `ActionButtons` itself is
        // hit-tested from, so the surface and the rects are always from the same frame.
        bool onSurface = Surface.Begin(Surface.Slot.ActionBar,
                                       View3D.MakeCamera(g.Grid, (float)Cfg.ScreenW / Cfg.ScreenH), _barTop);
        DrawActionButtons(g, barY);
        if (onSurface) Surface.End();

        // The unit card is `Slot.Chrome` — it stays on the screen — so it is drawn AFTER the bar,
        // or the console's full-width slab covers it. On the flat placement the two never overlap,
        // so the reorder changes nothing there.
        var u = g.Selected;
        if (u != null && u.Team == Team.Player)
            DrawUnitCard(u, 20, barY);

        // hint — pinned to the strip BELOW the bar's bottom row (the bar grows upward, so this
        // baseline never collides with buttons at any row count)
        string hint = "click to move or fire  -  [Tab] next soldier  -  [C] camera  -  [Esc] menu";
        int hw = (int)Cfg.Measure(hint, 13, 1f).X;
        Cards.Add(new Rectangle(Cfg.ScreenW - hw - 24, Cfg.ScreenH - 26, hw, 16));
        Cfg.Text(hint, new Vector2(Cfg.ScreenW - hw - 24, Cfg.ScreenH - 26), 13, 1f, Pal.TxtDim);
    }

    static void DrawUnitCard(Unit u, int x, int y)
    {
        // Pop the card in (slide up) when the selection changes — keyed per unit so
        // switching soldiers re-triggers the entrance (old key prunes when it stops drawing).
        float in_ = PanelAnim("unitcard:" + u.Name, 0.16f);
        y += (int)((1f - Util.EaseOutBack(in_)) * 14f);

        var card = new Rectangle(x, y, 250, 92);
        PanelShadow(card, 1f, 0.12f);
        Panel(card);
        Raylib.DrawRectangleRounded(card, 0.12f, 8, Pal.Panel);
        Raylib.DrawRectangleLinesEx(card, 1f, Pal.PanelBd);
        Raylib.DrawRectangle((int)card.X, (int)card.Y, 3, (int)card.Height, Pal.Friend);

        Cfg.Text(u.Name, new Vector2(x + 14, y + 10), 20, 1f, Pal.Txt);
        int nw = (int)Cfg.Measure(u.Name, 20, 1f).X;
        Cfg.Text(u.Cls, new Vector2(x + 20 + nw, y + 15), 12, 1f, u.IsVip ? Pal.VipGold : Pal.Friend);
        string rank = u.IsVip ? "ASSET" : u.RankName;
        if (Cfg.Measure(rank, 12, 1f).X + Cfg.Measure(u.Cls, 12, 1f).X + nw + 20 > 250 - 14 - 8) rank = Run.RankShort[Util.Clamp(u.Rank, 0, Run.RankShort.Length - 1)];      // SHARPSHOOTER ran into SQUADDIE
        Cfg.Text(rank, new Vector2(x + 250 - (int)Cfg.Measure(rank, 12, 1f).X - 14, y + 13), 12, 1f, u.IsVip ? Pal.VipGold : Pal.Accent);

        // hp bar
        var bar = new Rectangle(x + 14, y + 38, 222, 13);
        Raylib.DrawRectangleRounded(bar, 0.5f, 6, Pal.RGBA(10, 15, 21));
        float frac = u.MaxHp > 0 ? u.Hp / (float)u.MaxHp : 0;
        if (frac > 0)
        {
            var fill = new Rectangle(bar.X, bar.Y, bar.Width * frac, bar.Height);
            Color hc = frac > 0.5f ? Pal.Life : (frac > 0.25f ? Pal.Accent : Pal.Foe);
            Raylib.DrawRectangleRounded(fill, 0.5f, 6, hc);
        }
        HpNumber(u, bar, frac);

        for (int i = 0; i < Pips(u); i++)
        {
            var pip = Pips(u) > 2 ? new Rectangle(x + 14 + i * 18, y + 60, 15, 7) : new Rectangle(x + 14 + i * 26, y + 60, 22, 7);
            bool on = i < u.ActionsLeft;
            Raylib.DrawRectangleRounded(pip, 0.5f, 4, on ? Pal.Accent : Pal.RGBA(28, 39, 51));
        }
        // grenade count
        string gren = u.UtilityIn(0) == ItemKind.Frag || u.Grenades > 0 ? $"FRAG x{u.Grenades}" : $"{Unit.ItemNameOf(u.UtilityIn(0))} x{u.ChargeIn(0)}";
        bool grenLeft = u.Grenades + (u.UtilityIn(0) == ItemKind.Frag ? 0 : u.ChargeIn(0)) > 0;
        Cfg.Text(gren, new Vector2(x + 72, y + 60), 12, 1f, grenLeft ? Pal.Accent : Pal.TxtDim);
        // ammo
        string ammo = $"AMMO {u.Ammo}/{u.Weapon.Clip}";
        Cfg.Text(ammo, new Vector2(x + 250 - (int)Cfg.Measure(ammo, 12, 1f).X - 14, y + 60), 12, 1f, u.Ammo == 0 ? Pal.Foe : Pal.TxtDim);
    }

    // ── W5 THE WORDS (audit newplayer-7) ──────────────────────────────────────────────────────
    /// Every action-bar verb, its hotkey, and its help text — read straight out of ActionDesc so
    /// the Field Manual and the bar's own tooltip are ONE source. The audit found three verbs
    /// (SHOVE and the four utility items among them) whose ONLY explanation in the entire product
    /// was a 9-second just-in-time card that burns permanently the first time it shows; if the
    /// player was mid-thought or alt-tabbed, that verb was gone for good. There was also no
    /// controls reference anywhere in 45k lines.
    ///
    /// ORDER: the bar's own reading order, so the tab and the bar agree.
    static readonly (string Id, string Label, string Key)[] AllVerbs =
    {
        ("shoot",     "FIRE",       "1"),
        ("overwatch", "OVERWATCH",  "2"),
        ("hunker",    "HUNKER",     "3"),
        ("grenade",   "FRAG",       "4"),
        ("reload",    "RELOAD",     "R"),
        ("ability",   "SIGNATURE",  "5"),
        ("item",      "UTILITY",    "6"),
        ("verb2",     "SECOND ABILITY", "7"),
        ("capstone",  "CAPSTONE",   "8"),
        ("hack",      "USE: HACK / PLANT / GRAB", "H"),
        ("stabilize", "TEND", "E"),
        ("board",     "BOARD",      "J"),
        ("callevac",  "CALL EVAC",  "Z"),
        // cut; its restore flag brings it back (Game.VerbCut)
        ("vault",     "VAULT",      "9"),
    };
    public static (string Id, string Label, string Key)[] VerbTable => Array.FindAll(AllVerbs, v => !Game.VerbCut(v.Id));

    /// The help text for a verb id, with no live game. See VerbTable.
    public static string VerbHelp(string id, Game g = null) => ActionDesc(g, id);

    // ── THE FRONT DOOR: the rest of the bindings, as DATA ────────────────────────────────────
    /// Every player-facing binding that is NOT an action-bar verb (VerbTable) and NOT a main-menu
    /// door (IntroDoors + Game.IntroKeys), grouped the way the FIELD MANUAL's VERBS & KEYS tab
    /// prints them. `SIGHTLINE_KEYTABLE=1` prints README's controls tables from all three, so a
    /// binding reaches the manual and the README from one row here. The bound set this must cover
    /// is DERIVED, never remembered: `grep -ohE 'KeyboardKey\.[A-Z][a-z0-9]*' src/*.cs | sort -u`
    /// (plus the three mouse reads and held Shift in Renderer.cs). Before this table the README
    /// was missing H, X, E, G, V and every main-menu letter, and called [6] "FLASH".
    public static readonly (string Group, string Input, string Action)[] KeyTable =
    {
        ("SELECTING & MOVING", "Left-click a soldier", "select it"),
        ("SELECTING & MOVING", "Left-click a tile", "move there - inside the solid line is one action, out to the dashed line is a dash (both actions)"),
        ("SELECTING & MOVING", "Left-click a tile out of reach, or a tower's stair arrow", "order a march there; END TURN, now MARCH ON, walks each turn's part until something happens"),
        ("SELECTING & MOVING", "I", "WHOLE SQUAD: the next click sends everybody (or click the chip under the roster)"),
        ("SELECTING & MOVING", "Left-click a hostile", "fire on it"),
        ("SELECTING & MOVING", "Tab", "cycle to the next soldier"),
        ("SELECTING & MOVING", "Hold Shift", "list every modifier on the hit card"),
        ("SELECTING & MOVING", "Arrows / WASD", "drive the keyboard cursor"),
        ("SELECTING & MOVING", "Space", "act on the cursor tile (move, fire, or the armed verb)"),
        ("SELECTING & MOVING", "Enter", "end the turn"),
        ("SELECTING & MOVING", "Esc / Right-click", "cancel an aim, a targeting mode or a march; Esc again opens the pause card"),
        ("CAMERA", "Wheel", "zoom"),
        ("CAMERA", "PageUp / PageDown, Shift + wheel", "look at the next floor of a building up / down (or click the floor switch or the section, right)"),
        ("CAMERA", "Middle-drag, Shift + arrows", "pan (in fullscreen, so does pushing the pointer against an edge)"),
        ("CAMERA", "C", "reset the camera (AUTO-CAM on the pause card follows the action on its own)"),
        ("CAMERA", "[ / ]", "orbit the board 15 degrees"),
        ("CAMERA", ", / .", "tilt the camera down / up"),
        ("IN A MISSION", "Hold Space", "hurry the hostiles' turn (or hold the mouse button on FASTER)"),
        ("IN A MISSION", "T", "write a custom tag on the selected soldier (Enter confirms, Backspace edits, Esc cancels)"),
        ("IN A MISSION", "V", "show every verb while the onboarding is still staging the action bar"),
        ("IN A MISSION", "P", "restart the drill (TRAINING OP only)"),
        ("EVERYWHERE", "Esc", "the pause card in a fight; the same card opens as SETTINGS on the main menu and in the barracks"),
        ("EVERYWHERE", "K", "FIELD MANUAL - from the main menu, the barracks and the pause card (Esc or K closes it)"),
        ("EVERYWHERE", "Q", "QUIT TO DESKTOP - from the pause card (arm, then confirm) or the main menu"),
        ("EVERYWHERE", "M", "mute / unmute"),
        ("EVERYWHERE", "F11", "fullscreen"),
        ("EVERYWHERE", "F2", "cycle animation speed"),
        ("MAIN MENU", "Left / Right, A / D, Kp- / Kp+", "dial the DIFFICULTY card (RECRUIT, STANDARD, HEAT 1-8 as earned)"),
        ("MAIN MENU", "Up / Down", "choose the ACT of the next run (once a second act is open)"),
        ("OTHER SCREENS", "DRAFT: Enter / R / Esc", "deploy the founding squad / re-roll the pool / back"),
        ("OTHER SCREENS", "BARRACKS: Enter / A / Esc / K", "proceed to deployment / open or close the LOADOUT / SETTINGS (or back out of the LOADOUT) / FIELD MANUAL"),
        ("OTHER SCREENS", "END CARD: Enter / W / Esc", "new run (after TRAINING OP: run the drill again) / WAR ROOM / main menu"),
        ("OTHER SCREENS", "FIELD MANUAL: Up / Down (W / S), hold Left / Right (A / D), Esc / K", "change tab / scroll / back"),
        // P12 (C6): the [TAB] faction cycler was live on the screen and in its own legend, and in
        // neither this table nor the README the generator builds from it.
        ("OTHER SCREENS", "SKIRMISH SETUP: Left / Right (A / D), Tab (Shift-Tab reverses), Up / Down (W / S, + / -), Enter, Esc", "objective / opposition / heat / deploy / back"),
        // P13: the scroll half was missing. THE CUE MAP gave the cue table Up/Down and the wheel
        // (Game.HandleAudition) and did not come back here, so both the in-game FIELD MANUAL and
        // the generated README block told a player the screen had two keys when it has four.
        ("OTHER SCREENS", "AUDIO CHECK: Up / Down or Wheel, M, Esc or U", "scroll the cue table / mute / back"),
        ("OTHER SCREENS", "WAR ROOM: Esc", "back"),
    };

    // ── P12 THE CONFIRMED EIGHT (C6): THE SKIRMISH SETUP LEGEND, AS DATA ────────────────────
    /// The line SKIRMISH SETUP paints under its panel — and the CONTRACT the FIELD MANUAL's row
    /// for that screen must satisfy. THE MODES GET THE BESTIARY added the [TAB] faction dial, put
    /// it in the on-screen legend and in the screen's blurb, and left the KeyTable row (the SINGLE
    /// source for the manual's VERBS & KEYS tab AND for README's generated block) on its pre-wave
    /// text: the screen advertised a binding the manual and the README did not carry, for a whole
    /// program. `Manual` is the spelling the KeyTable row must use for that key; MODETEST leg (11)
    /// asserts every entry here is named by that row, in BOTH halves. Add a dial to the screen and
    /// the sweep now makes you carry it to the manual.
    public static readonly (string Key, string What, string Manual)[] SkirmishLegend =
    {
        ("< >",   "objective",  "Left / Right"),
        ("TAB",   "opposition", "Tab"),
        ("+/-",   "heat",       "+ / -"),
        ("ENTER", "deploy",     "Enter"),
    };
    /// The legend exactly as the screen paints it, composed from the table above.
    public static string SkirmishLegendLine
    {
        get
        {
            var sb = new System.Text.StringBuilder();
            foreach (var e in SkirmishLegend)
            {
                if (sb.Length > 0) sb.Append("   ·   ");
                sb.Append(e.Key).Append(' ').Append(e.What);
            }
            return sb.ToString();
        }
    }
    /// The KeyTable row that documents one screen (matched on the row's "NAME: " prefix), or a
    /// default pair when the manual has no row for it at all. Harness seam for the gate above.
    public static (string Input, string Action) KeyTableRow(string screen)
    {
        foreach (var k in KeyTable) if (k.Input.StartsWith(screen + ":")) return (k.Input, k.Action);
        return (null, null);
    }

    /// README's controls tables, as markdown, from VerbTable + KeyTable + IntroDoors. Hand-run
    /// via `SIGHTLINE_KEYTABLE=1`; paste the output over the block between README's KEYTABLE
    /// markers. Verb rows carry the SAME help text the action bar's tooltip and the manual show.
    public static string KeyTableMarkdown()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("**In a mission - the verbs** (every one is also a button on the action bar, labelled with its key)");
        sb.AppendLine();
        sb.AppendLine("| Key / verb | What it does |");
        sb.AppendLine("|------------|--------------|");
        foreach (var v in VerbTable)
            sb.AppendLine($"| **{v.Key}** / {v.Label} | {VerbHelp(v.Id).Replace("|", "/")} |");
        string group = null;
        foreach (var k in KeyTable)
        {
            if (k.Group != group)
            {
                group = k.Group;
                sb.AppendLine();
                sb.AppendLine($"**{Title(group)}**");
                sb.AppendLine();
                sb.AppendLine("| Input | Action |");
                sb.AppendLine("|-------|--------|");
                if (group == "MAIN MENU")
                    foreach (var d in IntroDoors)
                        sb.AppendLine($"| **{IntroDoorKey(d.Id)}** / {d.Label} | {d.Caption}{(d.Id == "continue" ? " (only while a save exists)" : "")} |");
            }
            sb.AppendLine($"| **{k.Input}** | {k.Action} |");
        }
        return sb.ToString();
        static string Title(string s)
        {
            var w = s.ToLowerInvariant().Split(' ');
            for (int i = 0; i < w.Length; i++) if (w[i].Length > 1) w[i] = char.ToUpperInvariant(w[i][0]) + w[i].Substring(1);
            return string.Join(" ", w);
        }
    }

    /// W5 CHROMETEST seam: run the REAL action-bar layout for `g` and hand back the rects it
    /// publishes. Layout and paint are one pass by design (widths come from measured labels), so
    /// this draws — call it inside a BeginDrawing/EndDrawing pair. Harness-only.
    public static UiButton[] ProbeActionBar(Game g)
    {
        DrawActionButtons(g, Cfg.ScreenH - 106);
        return ActionButtons;
    }

    static void DrawActionButtons(Game g, int y)
    {
        var u = g.Selected;
        bool interactive = g.IsPlayerInteractive() && u != null && u.Team == Team.Player;
        bool hasTargets = interactive && g.HasAnyTarget(u);

        // THE SLOT MAP. Every verb has one cell for the whole campaign, so a hand can learn it:
        //
        //   [ FIRE ][ OVERWATCH ][ HUNKER ][ FRAG ][ RELOAD ] | [ SIGNATURE ][ UTILITY ][ 7 ][ 8 ]
        //
        // A rookie has the first five; each later rank fills the next cell and moves nobody. 7 is the
        // SERGEANT's second verb, 8 the CAPTAIN's capstone.
        //
        // Verbs the SITUATION offers stand in their own row above, and only while they can be used:
        // the objective's, the way out, a squadmate bleeding out. Each keeps its own column there, so
        // one arriving never moves another.
        bool can = interactive && u.CanAct;
        bool gun = can && u.Ammo > 0, watch = interactive && g.WatchFree(u);
        var ab = u != null ? u.Ability : AbilityKind.None;
        string Charges(string name, int n) => n > 1 ? $"{name} x{n}" : name;
        // a utility slot; two frags are one button with two uses
        (string, string, string, bool, bool) Pocket(int slot, string id, string key)
        {
            var k = u?.UtilityIn(slot) ?? (slot == 0 ? ItemKind.Frag : ItemKind.None);
            if (k == ItemKind.None || (slot == 1 && k == ItemKind.Frag && u.UtilityIn(0) == ItemKind.Frag)) return default;
            if (k == ItemKind.Frag) return (id, Charges("FRAG", u?.Grenades ?? 0), key, interactive && g.CanThrowFrag(u), g.Armed("grenade"));
            return (id, Charges(Unit.ItemNameOf(k), u.ChargeIn(slot)), key, interactive && g.CanUseItem(u, slot), g.Armed("item") && u.ItemSlot == slot);
        }
        (string, string, string, bool, bool) Taught(UpId up, string id, string key)
        {
            if (Game.VerbOf(up) is not { } v) return default;
            return (id, Upgrades.Of(up).Name, key, interactive && v.Can(g, u), g.Armed(v.Id));
        }
        // beside the name it made the longest of them wider than its button
        string Off(string id) => id == "ability" && u.Slipstreaming ? "ARMED" : id == "capstone" && u.CapUsed ? "USED" : (id == "ability" ? u.AbilityCd : id == "verb2" ? u.VerbCd : 0) is > 0 and var cd ? $"IN {cd}" : null;
        var cells = new (string id, string label, string key, bool enabled, bool sel)[]
        {
            // TEMPO: FIRE is 1 action and does NOT end the turn; the second shot of a turn is at -aim.
            ("shoot", "FIRE", "1", gun && hasTargets && !g.AttackSpent(u), g.AimMode),
            ("overwatch", "OVERWATCH", "2", watch, g.Armed("watch") || (u != null && u.OnOverwatch)),
            ("hunker", "HUNKER", "3", can, u != null && (u.Hunkered || Game.HunkerAsks(u))),
            Pocket(0, "grenade", "4"),
            ("reload", "RELOAD", "R", can && u.Ammo < u.Weapon.Clip, false),
            ab == AbilityKind.None ? default : ("ability", u.AbilityName, "5",
                interactive && g.CanAbility(u), u.Slipstreaming || g.Arming?.Slot == "ability"),
            Pocket(1, "item", "6"),
            Taught(u?.Verb2 ?? UpId.None, "verb2", "7"),
            Taught(u?.Capstone ?? UpId.None, "capstone", "8"),
        };
        const int slots = 9, basics = 5;
        const float bh = 40, gapX = 6, gapY = 6, groupGap = 14, slotH = 68;
        const float bx0 = 300;
        float right = Cfg.ScreenW - 20;
        float NeedW(string label, string key) => ActionIconZone + Cfg.Measure(label, ActionLabelFs, 1f).X + Cfg.Measure(key, 12, 1f).X + 14 + 10;
        float slotW = (right - bx0 - groupGap - gapX * (slots - 1)) / slots;

        float yBase = y + 26, yTop = yBase + bh - slotH;
        var btns = new System.Collections.Generic.List<UiButton>();
        float barRight = bx0 + basics * slotW + (basics - 1) * gapX;     // as far as this soldier's verbs reach
        for (int i = 0; i < cells.Length; i++)
        {
            var c = cells[i];
            if (c.id == null) continue;
            var r = new Rectangle(bx0 + i * (slotW + gapX) + (i >= basics ? groupGap : 0), yTop, slotW, slotH);
            barRight = MathF.Max(barRight, r.X + slotW);
            if (!g.VerbRevealed(c.id)) continue;
            btns.Add(new UiButton { Rect = r, Id = c.id, Label = c.label, Key = c.key, Enabled = c.enabled, Selected = c.sel, Accent = Pal.Friend, Primary = true, Note = Off(c.id), Again = g.Arming?.Slot == c.id ? Game.AgainLabel(g.Arming) : c.id == "hunker" && Game.HunkerAsks(u) ? "CONFIRM?" : null });
        }

        // The situation's row. `slot` is whether this mission can ever offer the verb (its column is
        // reserved), `now` whether it does at this moment.
        _barTop = yTop;
        {
            float x = bx0;
            void Offer(bool slot, bool now, string id, string label, string widest, string key, Color ink, bool enabled = true)
            {
                if (!slot) return;
                float w = NeedW(widest ?? label, key);
                if (now && (id == "showall" || g.VerbRevealed(id)))
                {
                    btns.Add(new UiButton { Rect = new Rectangle(x, yTop - bh - gapY, w, bh), Id = id, Label = label, Key = key, Enabled = enabled, Accent = ink, Context = enabled });
                    _barTop = yTop - bh - gapY;
                }
                x += w + gapX;
            }
            // STABILIZE shows, dark, from the moment somebody is down: that there is an answer is news.
            Offer(true, u?.Carrying != null || g.Players.Any(p => p.Alive && p.Downed && p.CarriedBy == null), "stabilize", u?.Carrying != null ? "SET DOWN" : "TEND", "SET DOWN", "E", Pal.Good,
                interactive && (g.CanSetDown(u) || g.TendTarget(u) != null));
            Offer(g.HasHackAction, interactive && (g.CanHack(u) || g.WorkAtHand), "hack", g.RelayStage || g.RelayLit ? "CUT" : g.HasSabotage ? "PLANT" : g.HasLoot ? g.LootVerbLabel(u) : "HACK", "PLANT", "H", Pal.VipGold, interactive && g.CanHack(u));
            int leaves = g.ExtractionLive ? g.LeftIfCalled.Count() : 0;      // whom the call leaves to die
            Offer(g.ExtractionLive, interactive && g.CanBoard(u), "board", "BOARD", null, "J", Pal.Good);
            Offer(g.ExtractionLive, interactive && g.CanCallEvac, "callevac", leaves > 0 ? g.CallArmed ? $"SURE? {leaves} DIE{(leaves == 1 ? "S" : "")}" : $"CALL EVAC, {leaves} DIE{(leaves == 1 ? "S" : "")}" : "CALL EVAC", "CALL EVAC, 9 DIE", "Z", leaves > 0 ? Pal.Foe : Pal.Good);
            // what a restore flag brings back
            Offer(!Game.VerbCut("vault"), interactive && g.CanVault(u), "vault", "VAULT", null, "9", Pal.Friend);
            // The way out of the staged onboarding bar is always there while the staging is.
            Offer(g.VerbStagingActive || g.OnboardingActive && g.ShowAllVerbs, true, "showall", g.ShowAllVerbs ? "ALL VERBS" : "SHOW ALL", "ALL VERBS", "V", Pal.PanelBd);
        }

        ActionButtons = btns.ToArray();
        // W11 de-occlusion, FUL-3-corrected: when a living unit stands under an actual BUTTON
        // (incl. the unit an active anim is walking/shooting through that strip), THAT button —
        // not the whole bar — fades so the fight stays visible through it. One scalar used to
        // ghost every verb to 0.3 because a single dormant pod idled under one corner; now the
        // dim is truly per-button, the floor is 0.45 (labels stay legible), and dormant pods
        // don't count as cover-worthy. Mousing over the bar restores it instantly — it never
        // stops being interactive; it just yields visually while the board needs the pixels.
        var barRect = new Rectangle(bx0, yTop, barRight - bx0, slotH);
        bool mouseOnBar = Raylib.CheckCollisionPointRec(Mouse(), barRect);
        // W5 (audit visual-7): ONE backing plate under the whole bar. Twelve chips floating over
        // the battlefield with board texture and gold overlay lines running between them was the
        // untidiest composition in the in-mission UI; a single quiet ground makes it read as one
        // instrument panel. Low alpha and behind everything, so the board still shows through and
        // the per-button occlusion dim below still does its job.
        {
            // P43: on the console the plate is the CONSOLE TOP, so it is opaque and it runs on past
            // the bottom of the frame — under the surface's foreshortening that overhang comes back
            // up into view as the apron the verbs sit on. On the screen it is the quiet backing it
            // has always been.
            if (Surface.Active)
            {
                // The console spans the whole station and runs off both sides and past the near
                // edge of the frame — a surface with four visible corners is a card lying on the
                // floor, not a table you are standing at. The BACK LIP is the one bright line: it
                // is where the console stops and the hologram begins, and it is the edge that tells
                // the eye this plane is horizontal and the board is sitting on it.
                int x0 = -80, w = Cfg.ScreenW + 160;
                int y0 = (int)(barRect.Y - 26), h = (int)barRect.Height + 300;
                Raylib.DrawRectangleGradientV(x0, y0, w, h, Pal.RGBA(16, 23, 32, 252), Pal.RGBA(4, 6, 9, 255));
                for (int i = 1; i <= 3; i++)                           // machined rules across the top
                    Raylib.DrawRectangle(x0, y0 + 14 * i, w, 1, Raylib.Fade(Pal.PanelBd, 0.16f));
                Raylib.DrawRectangle(x0, y0 - 2, w, 2, Raylib.Fade(Pal.PanelBd, 0.85f));
                Raylib.DrawRectangle(x0, y0 - 5, w, 2, Raylib.Fade(Pal.Accent, 0.30f));
            }
            var plate = new Rectangle(barRect.X - 8, barRect.Y - 8, barRect.Width + 16, barRect.Height + 14);
            Panel(plate);
            Raylib.DrawRectangleRounded(plate, 0.10f, 8, Raylib.Fade(Pal.RGBA(8, 12, 17), mouseOnBar ? 0.80f : 0.62f));
            Raylib.DrawRectangleLinesEx(plate, 1f, Raylib.Fade(Pal.PanelBd, 0.45f));
        }
        // During a lesson the bar points at it: the verb it is about stays bright, the others step back a little. Never so far that one that can be used looks like one that is off.
        string lesson = g.LessonVerb is { Length: > 0 } verb && Array.Exists(ActionButtons, b => b.Id == verb && b.Enabled) ? verb : null;
        foreach (var b in ActionButtons)
        {
            // W11's de-occlusion asks whether a unit stands under the bar's SCREEN pixels. On the
            // console the bar is a surface in front of the hologram, not a strip over it, and
            // `b.Rect` is in the panel's coordinates — so the question has no meaning there and
            // answering it would dim the verbs against a board they are not covering.
            float dim = !mouseOnBar && !Surface.Active && ChipOccluded(g, b.Rect, true) ? b.Enabled ? 0.8f : 0.45f : 1f;      // see-through, never as faint as a verb that is off
            if (!mouseOnBar && lesson != null && b.Id != lesson) dim = Math.Min(dim, b.Enabled ? 0.8f : 0.45f);
            DrawActionButton(b, dim);
        }

        // An armed verb says what it wants, in one line over the bar.
        if (u != null && (g.Arming?.Hint?.Invoke(g, u) ?? (g.StanceOpen && !g.AimMode ? StanceHint(u) : null)) is { } hint)
        {
            string line = hint + "    ESC puts it away";
            int fs = FitSize(line, 14, 11, Cfg.ScreenW - 40);
            var m = Cfg.Measure(line, fs, 1f);
            _barTop -= 30f;
            var box = new Rectangle(StripX(bx0 - 8, m.X + 24), _barTop, m.X + 24, 24);
            Cards.Add(box);               // why a foe is refused stood under this line
            Raylib.DrawRectangleRec(box, Pal.RGBA(8, 12, 17, 225));
            Raylib.DrawRectangleRec(new Rectangle(box.X, box.Y, 3, box.Height), g.Arming?.Ink() ?? Pal.Accent);
            Cfg.Text(line, new Vector2(box.X + 12, box.Y + 5), fs, 1f, Pal.Txt);
        }
        // and what it costs, then what it may cost (src/Game.ReturnFire.cs)
        foreach (var (pay, ink) in new[] { (g.ThrowCost(), Pal.Accent), (g.LineNote(), Pal.Accent), (g.ArmedAnswer(), Pal.Foe) })
        {
            if (pay == null) continue;
            _barTop -= 26f;
            float wide = Cfg.Measure(pay, 14, 1f).X + 24; var box = new Rectangle(StripX(bx0 - 8, wide), _barTop, wide, 24);
            Cards.Add(box);
            Raylib.DrawRectangleRec(box, Pal.RGBA(8, 12, 17, 225));
            Raylib.DrawRectangleRec(new Rectangle(box.X, box.Y, 3, box.Height), ink);
            Cfg.Text(pay, new Vector2(box.X + 12, box.Y + 5), 14, 1f, ink);
        }

    }

    /// The lines over the bar begin where it begins, and further left if they would run out of the window.
    static float StripX(float x, float w) => MathF.Max(8f, MathF.Min(x, Cfg.ScreenW - 8f - w));

    static string StanceHint(Unit u) => $"{u.AbilityName}: {u.AbilityDesc}.";

    /// Action-bar metrics shared by the sizer and the renderer: the icon gutter width and the
    /// one fixed label size (buttons are sized to fit it, so it never shrinks or ellipsizes).
    const int ActionIconZone = 28;
    const int ActionLabelFs = 15;
    /// Top edge of the (possibly multi-row) action bar this frame — the combat log and any
    /// panel that must stay clear of the bar anchors above it. Defaults to the one-row top.
    static float _barTop = 720f;

    /// How strongly to draw what cannot be used, given its strength at 100% brightness: a darker setting would drown it in the panel.
    public static float Faint(float a) { float b = MathF.Min(1f, Display.Brightness); return MathF.Min(1f, a / (b * b)); }

    /// Draw one action button: background + border via DrawButtonRect, then overlay a
    /// small procedural icon in the left quarter of the button (14px zone) that uses the
    /// same text color so enabled/disabled/selected states and colorblind mode all work.
    static void DrawActionButton(UiButton b, float dim = 1f)
    {
        // First draw the standard background + border.  We still use DrawButtonRect for
        // the chrome; the label text is re-drawn below shifted right by the icon width.
        // W11: `dim` (0.3 when a unit stands under the bar) scales every layer's alpha.
        var r = b.Rect;
        bool enabled = b.Enabled;
        bool selected = b.Selected;
        string label = b.Again ?? b.Label;
        string key   = b.Key;
        Color accent = b.Accent;

        bool hover = enabled && Raylib.CheckCollisionPointRec(Mouse(), r);
        Color bg = selected ? Pal.RGBA(40, 34, 12) : (hover ? Pal.RGBA(22, 32, 44) : Pal.Panel);
        // what the moment asks for breathes: TEND, HACK, PASS, BOARD are there only while they can be used, and were easy to miss
        float ask = enabled && !selected && b.Context && b.Id != "showall" ? 0.5f + 0.5f * MathF.Sin((float)Renderer.NowPublic * 3.5f) : 0f;
        if (enabled && !selected && (b.Primary || b.Context)) bg = Pal.Mix(bg, accent, (hover ? 0.24f : b.Context ? 0.16f : 0.10f) + 0.18f * ask);
        Cards.Add(r);
        // one that stands over the board and cannot be used: on a ground of its own, its word as plain as the board behind it is busy
        bool lone = !enabled && !b.Primary; if (lone) Raylib.DrawRectangleRounded(r, 0.22f * MathF.Min(1f, 40f / r.Height), 6, Raylib.Fade(Pal.RGBA(8, 12, 17), 0.88f));
        Raylib.DrawRectangleRounded(r, 0.22f * MathF.Min(1f, 40f / r.Height), 6, Raylib.Fade(bg, (enabled ? 1f : Faint(0.4f)) * dim));
        Color bd = selected ? Pal.Accent : (hover || b.Context ? accent : b.Primary && enabled ? Pal.Mix(Pal.PanelBd, accent, 0.55f) : Pal.PanelBd);
        Raylib.DrawRectangleLinesEx(r, 1.5f + 1.2f * ask, Raylib.Fade(bd, (enabled ? 1f : Faint(0.35f)) * dim));

        // Text color (same as DrawButtonRect).
        Color tc = selected ? Pal.Accent : (enabled ? Pal.Txt : Pal.TxtDim);
        float a = enabled ? dim : lone ? Faint(0.85f) : Faint(0.5f) * dim;
        Color ic = Raylib.Fade(tc, a);   // icon color — tracks text so CB / disabled states work

        // Icon zone: left 22px of the button interior, vertically centred. The glyph itself sits
        // at ~x+9 (it's ~12px wide, so its right edge is ~x+15); reserving 22px leaves a clear
        // ~7px gutter before any label text so the glyph never kisses its word.
        const int iconZone = ActionIconZone;
        float ix = r.X + 15f;
        float iy = r.Y + r.Height / 2f;

        if (b.Primary)
        {
            // Glyph over name, key in the corner: big enough to find without reading.
            float cx = r.X + r.Width * 0.5f;
            Rlgl.PushMatrix();
            Rlgl.Translatef(cx, r.Y + r.Height * 0.38f, 0f);
            Rlgl.Scalef(1.9f, 1.9f, 1f);
            DrawActionIcon(IconFor(b), 0f, 0f, enabled && !selected ? Raylib.Fade(Pal.Mix(accent, Color.White, 0.25f), a) : ic);
            Rlgl.PopMatrix();
            int pf = ActionLabelFs;
            while (pf > 11 && Cfg.Measure(label, pf, 1f).X > r.Width - 10) pf--;     // a long ability name on a large text setting
            var lm = Cfg.Measure(label, pf, 1f);
            var lp = new Vector2(MathF.Round(cx - lm.X * 0.5f), MathF.Round(r.Y + r.Height - lm.Y - 9f));
            Plate(label, r, lp, lm);
            Cfg.Text(label, lp, pf, 1f, Raylib.Fade(tc, a));
            if (b.Note != null) Cfg.Text(b.Note, new Vector2(r.X + 7, r.Y + 9), 12, 1f, Raylib.Fade(Pal.Suspect, dim));
            var km = Cfg.Measure(key, 12, 1f);
            var kb = new Rectangle(r.X + r.Width - km.X - 13, r.Y + 7, km.X + 6, 16);
            Raylib.DrawRectangleLinesEx(kb, 1f, Raylib.Fade(tc, 0.4f * dim));
            Cfg.Text(key, new Vector2(kb.X + 3, kb.Y + 2), 12, 1f, Raylib.Fade(tc, 0.7f * dim));
            return;
        }
        DrawActionIcon(IconFor(b), ix, iy, ic);

        // Label + key: the button was SIZED to this content (DrawActionButtons W10), so the full
        // word always fits — no shrink loop, no ellipsis, one consistent label size bar-wide.
        int fs = ActionLabelFs;
        int lw = (int)Cfg.Measure(label, fs, 1f).X;
        int startX = (int)r.X + iconZone;
        int ty     = (int)(r.Y + r.Height / 2 - fs / 2);
        // C5: the action bar's plates are SIZED to this content (W10) — so if a label plus its
        // key badge ever leaves the plate, the sizing rule and the drawing rule have drifted.
        int kwid = string.IsNullOrEmpty(key) ? 0 : 8 + (int)Cfg.Measure(key, 12, 1f).X + 6;
        Plate(label, r, new Vector2(startX, ty), new Vector2(lw + kwid, Cfg.Measure(label, fs, 1f).Y));
        Cfg.Text(label, new Vector2(startX, ty), fs, 1f, Raylib.Fade(tc, a));
        if (!string.IsNullOrEmpty(key))
        {
            int keyX = startX + lw + 8;
            var kr = new Rectangle(keyX, r.Y + r.Height / 2 - 8, (int)Cfg.Measure(key, 12, 1f).X + 6, 16);
            Raylib.DrawRectangleLinesEx(kr, 1f, Raylib.Fade(tc, 0.4f * dim));
            Cfg.Text(key, new Vector2(keyX + 3, (int)(r.Y + r.Height / 2 - 6)), 12, 1f, Raylib.Fade(tc, 0.7f * dim));
        }
    }

    /// Draw a small (~12-14px) procedural icon centred at (cx, cy) in color ic.
    /// Each icon is made of 2D primitives (lines, polys, circles, rects) — no textures.
    /// Designs:
    ///   shoot    — a right-pointing chevron (bullet tip) with a short muzzle line
    ///   grenade  — a small circle (body) + a short stub fuse at the top
    ///   overwatch — two concentric arcs forming an eye/sector
    ///   hunker   — a downward chevron inside a thin shield arc
    ///   reload   — a three-quarter arc with an arrowhead tail
    ///   hack     — two interlocked squares (circuitry)
    ///   ability  — a four-point star (spark)
    ///   item     — a small canister (rect + cap line)
    static string IconFor(UiButton b) => b.Id is "grenade" or "item" ? (b.Label.StartsWith("FRAG") ? "grenade" : "item") : b.Id is "verb2" or "capstone" ? VerbIcon(b.Label) : b.Id;

    /// The icon of a taught verb, by the name on its button (a cooldown may follow it).
    static string VerbIcon(string label)
    {
        foreach (var v in Game.TargetVerbs) if (v.Up != UpId.None && label.StartsWith(Upgrades.Of(v.Up).Name)) return v.Id;
        return "ability";
    }

    static void DrawActionIcon(string id, float cx, float cy, Color c)
    {
        void L(float x0, float y0, float x1, float y1, float w = 1.7f) => Raylib.DrawLineEx(new Vector2(cx + x0, cy + y0), new Vector2(cx + x1, cy + y1), w, c);
        switch (id)
        {
            case "shoot":
            {
                // Right-pointing chevron (arrowhead): two lines meeting at a tip
                float tip = cx + 7f, mid = cy;
                float backY = 6f;
                Raylib.DrawLineEx(new Vector2(cx - 1f, mid - backY), new Vector2(tip, mid), 1.8f, c);
                Raylib.DrawLineEx(new Vector2(cx - 1f, mid + backY), new Vector2(tip, mid), 1.8f, c);
                // Short barrel line behind the chevron
                Raylib.DrawLineEx(new Vector2(cx - 7f, mid), new Vector2(cx - 1f, mid), 1.8f, c);
                break;
            }
            case "snap":
            {
                // Double right chevron (>>) — conveys a fast, lighter "snap" shot vs FIRE's single chevron.
                float mid = cy, backY = 5.5f;
                foreach (float ox in new[] { -5f, 1f })
                {
                    Raylib.DrawLineEx(new Vector2(cx + ox, mid - backY), new Vector2(cx + ox + 5f, mid), 1.7f, c);
                    Raylib.DrawLineEx(new Vector2(cx + ox, mid + backY), new Vector2(cx + ox + 5f, mid), 1.7f, c);
                }
                break;
            }
            case "grenade":
            {
                // Oval body + short fuse line at top
                Raylib.DrawCircleLines((int)cx, (int)(cy + 2f), 5f, c);
                Raylib.DrawLineEx(new Vector2(cx, cy - 3f), new Vector2(cx, cy - 8f), 1.8f, c);
                // Small angled cap
                Raylib.DrawLineEx(new Vector2(cx - 2f, cy - 8f), new Vector2(cx + 2f, cy - 8f), 1.5f, c);
                break;
            }
            case "overwatch":
            {
                // Eye-shaped sector: two short arcs (approximated as poly lines)
                // Draw an outward arc (upper) and inward arc (lower) to suggest an eye
                int segs = 8;
                float r1 = 7f, r2 = 3.5f;
                float startA = -MathF.PI * 0.55f, endA = -MathF.PI * -0.55f; // roughly left-to-right
                // outer arc
                for (int i = 0; i < segs; i++)
                {
                    float t0 = startA + (endA - startA) * i / segs;
                    float t1 = startA + (endA - startA) * (i + 1) / segs;
                    Raylib.DrawLineEx(
                        new Vector2(cx + MathF.Cos(t0) * r1, cy + MathF.Sin(t0) * r1),
                        new Vector2(cx + MathF.Cos(t1) * r1, cy + MathF.Sin(t1) * r1),
                        1.5f, c);
                }
                // inner arc (mirrored vertically for the lower lid)
                float startB = MathF.PI * 0.55f, endB = MathF.PI * -0.55f;
                for (int i = 0; i < segs; i++)
                {
                    float t0 = startB + (endB - startB) * i / segs;
                    float t1 = startB + (endB - startB) * (i + 1) / segs;
                    Raylib.DrawLineEx(
                        new Vector2(cx + MathF.Cos(t0) * r1, cy + MathF.Sin(t0) * r1),
                        new Vector2(cx + MathF.Cos(t1) * r1, cy + MathF.Sin(t1) * r1),
                        1.5f, c);
                }
                // pupil dot
                Raylib.DrawCircleV(new Vector2(cx, cy), r2, c);
                break;
            }
            case "breach":       // a wall with a hole blown in it
                L(-7, -6, -2, -6); L(3, -6, 7, -6); L(-7, 6, -3, 6); L(2, 6, 7, 6); L(-7, -6, -7, 6); L(7, -6, 7, 6);
                L(-3, 0, 3, 0); L(0, -3, 0, 3); L(-2, -2, 2, 2); L(-2, 2, 2, -2);
                break;
            case "flush":        // a foe leaving to the right, two rounds behind it
                L(-8, -4, -3, -4); L(-8, 4, -3, 4); L(1, -5, 6, 0, 2.2f); L(6, 0, 1, 5, 2.2f); L(-1, 0, 6, 0);
                break;
            case "shadow":       // a head and shoulders that are mostly not there
                Raylib.DrawRing(new Vector2(cx, cy - 4), 2.6f, 4.2f, 200, 340, 12, c); L(-6, 7, -4, 2); L(6, 7, 4, 2); L(-2, 2, 2, 2); L(-7, -7, 7, 7, 1.2f);
                break;
            case "pierce":       // a round out of the far side of a wall
                L(-9, 0, 9, 0, 2.2f); L(9, 0, 5, -3); L(9, 0, 5, 3); L(-1, -8, -1, -2); L(-1, 2, -1, 8); L(3, -8, 3, -2); L(3, 2, 3, 8);
                break;
            case "killlane":     // a lane with two rounds in it
                L(-7, 7, -3, -8); L(7, 7, 3, -8); L(0, 6, 0, 2, 2.4f); L(0, -1, 0, -5, 2.4f);
                break;
            case "sweep":        // a fan of fire
                L(-7, 6, 8, -6); L(-7, 6, 9, 0); L(-7, 6, 9, 6); L(-7, 6, 2, -8); L(-8, 7, -5, 4, 3f);
                break;
            case "digin":        // a head over a bank
                Raylib.DrawCircleV(new Vector2(cx, cy - 4), 2.8f, c); L(-8, 1, 8, 1, 2.4f); L(-8, 1, -8, 7); L(8, 1, 8, 7); L(-4, 1, -4, 6, 1.2f); L(0, 1, 0, 6, 1.2f); L(4, 1, 4, 6, 1.2f);
                break;
            case "surge":         // a syringe
                L(-7, 7, -3, 3, 1.4f); L(-4, 0, 0, 4); L(-4, 0, 3, -7); L(0, 4, 7, -3); L(3, -7, 7, -3); L(4, -4, 8, -8); L(6, -9, 9, -6);
                break;
            case "scan":         // rings from a point
                Raylib.DrawCircleV(new Vector2(cx, cy + 6), 2f, c);
                for (int i = 1; i <= 3; i++) Raylib.DrawRing(new Vector2(cx, cy + 6), i * 4.4f - 0.8f, i * 4.4f + 0.6f, 215, 325, 14, c);
                break;
            case "fury":         // three teeth
                L(-8, 6, -5, -8); L(-5, -8, -2, 6); L(-2, 6, 1, -8); L(1, -8, 4, 6); L(4, 6, 8, -8); L(-9, 8, 9, 8, 2.4f);
                break;
            case "scythe":       // a run with three cuts
                L(-9, 7, 7, -5, 2.6f); L(7, -5, 2, -5); L(7, -5, 6, 0); L(-6, -2, -3, 6); L(-2, -5, 1, 3); L(4, 6, 7, 2);
                break;
            case "certain":      // a ring and a dead centre
                Raylib.DrawRing(new Vector2(cx, cy), 6.6f, 8.2f, 0, 360, 24, c); Raylib.DrawCircleV(new Vector2(cx, cy), 2.8f, c); L(-10, 0, -5, 0); L(5, 0, 10, 0); L(0, -10, 0, -5); L(0, 5, 0, 10);
                break;
            case "finalfire":    // fire all round
                for (int i = 0; i < 8; i++) { float a = i * MathF.PI / 4; float cs = MathF.Cos(a), sn = MathF.Sin(a); L(cs * 4, sn * 4, cs * 9, sn * 9, i % 2 == 0 ? 2.6f : 1.4f); }
                Raylib.DrawCircleV(new Vector2(cx, cy), 2.4f, c);
                break;
            case "triage":       // a cross in a ring
                Raylib.DrawRing(new Vector2(cx, cy), 7.8f, 9.4f, 0, 360, 24, c); L(-5, 0, 5, 0, 3.4f); L(0, -5, 0, 5, 3.4f);
                break;
            case "rungun":       // two chevrons and the shot after them
                L(-7, -5, -3, 0); L(-3, 0, -7, 5); L(-2, -5, 2, 0); L(2, 0, -2, 5); L(4, 0, 8, 0, 2.4f);
                break;
            case "hunker":
            {
                // Downward-pointing chevron (duck-down arrow)
                float tip = cy + 6f;
                float hw = 6f, top = cy - 3f;
                Raylib.DrawLineEx(new Vector2(cx - hw, top), new Vector2(cx, tip), 1.8f, c);
                Raylib.DrawLineEx(new Vector2(cx + hw, top), new Vector2(cx, tip), 1.8f, c);
                // Short shield-cap line across the top
                Raylib.DrawLineEx(new Vector2(cx - hw, top), new Vector2(cx + hw, top), 1.5f, c);
                break;
            }
            case "showall":
            {
                // T1: a 2x2 grid of small squares — "the whole set", distinct from every verb glyph
                // in the bar (none of which is a repeated block motif) and legible at 12px.
                for (int gx = 0; gx < 2; gx++)
                    for (int gy = 0; gy < 2; gy++)
                        Raylib.DrawRectangleLinesEx(
                            new Rectangle(cx - 6f + gx * 7f, cy - 6f + gy * 7f, 5f, 5f), 1.4f, c);
                break;
            }
            case "reload":
            {
                // Three-quarter circular arc with an arrowhead at one end
                int segs = 9;
                float rad = 6f;
                float startA = MathF.PI * 0.3f; // start angle (slightly past bottom-right)
                float sweep  = MathF.PI * 1.6f; // about 290 degrees
                for (int i = 0; i < segs; i++)
                {
                    float t0 = startA + sweep * i / segs;
                    float t1 = startA + sweep * (i + 1) / segs;
                    Raylib.DrawLineEx(
                        new Vector2(cx + MathF.Cos(t0) * rad, cy + MathF.Sin(t0) * rad),
                        new Vector2(cx + MathF.Cos(t1) * rad, cy + MathF.Sin(t1) * rad),
                        1.8f, c);
                }
                // arrowhead at the end of the arc
                float eA = startA + sweep;
                var ep = new Vector2(cx + MathF.Cos(eA) * rad, cy + MathF.Sin(eA) * rad);
                // tangent direction: perpendicular to radius at eA
                float tang = eA + MathF.PI / 2f;
                var t1v = new Vector2(ep.X + MathF.Cos(tang) * 4f, ep.Y + MathF.Sin(tang) * 4f);
                var t2v = new Vector2(ep.X - MathF.Cos(tang) * 4f, ep.Y - MathF.Sin(tang) * 4f);
                // Move arrow tip slightly further along the arc direction
                var tip2 = new Vector2(ep.X + MathF.Cos(eA) * 3.5f, ep.Y + MathF.Sin(eA) * 3.5f);
                Raylib.DrawLineEx(t1v, tip2, 1.5f, c);
                Raylib.DrawLineEx(t2v, tip2, 1.5f, c);
                break;
            }
            case "hack":
            {
                // Two small interlocked squares (circuitry / terminal)
                float s = 4.5f;
                // left square
                var r1 = new Rectangle(cx - 8f, cy - s, s * 2f, s * 2f);
                Raylib.DrawRectangleLinesEx(r1, 1.2f, c);
                // right square, partially overlapping
                var r2 = new Rectangle(cx + 1f, cy - s, s * 2f, s * 2f);
                Raylib.DrawRectangleLinesEx(r2, 1.2f, c);
                // short connecting line at center
                Raylib.DrawLineEx(new Vector2(cx - 1f, cy), new Vector2(cx + 1f, cy), 1.5f, c);
                break;
            }
            case "callevac":
            {
                // B1: a signal flare — a ring with four short rays (calling the bird in)
                Raylib.DrawCircleLinesV(new Vector2(cx, cy), 4f, c);
                for (int k = 0; k < 4; k++)
                {
                    float a = k * MathF.PI / 2f + MathF.PI / 4f;
                    var d = new Vector2(MathF.Cos(a), MathF.Sin(a));
                    Raylib.DrawLineEx(new Vector2(cx, cy) + d * 6f, new Vector2(cx, cy) + d * 9f, 1.5f, c);
                }
                break;
            }
            case "board":
            {
                // Up-arrow lifting into a landing-zone bracket
                Raylib.DrawLineEx(new Vector2(cx, cy + 6f), new Vector2(cx, cy - 5f), 1.8f, c);
                Raylib.DrawLineEx(new Vector2(cx, cy - 5f), new Vector2(cx - 3.5f, cy - 1f), 1.8f, c);
                Raylib.DrawLineEx(new Vector2(cx, cy - 5f), new Vector2(cx + 3.5f, cy - 1f), 1.8f, c);
                // LZ bracket under the arrow
                Raylib.DrawLineEx(new Vector2(cx - 6f, cy + 6f), new Vector2(cx + 6f, cy + 6f), 1.6f, c);
                break;
            }
            case "ability":
            {
                // Four-point star / spark: two crossing lines at different angles
                float len = 7f, lenD = 5f;
                // cardinal arms
                Raylib.DrawLineEx(new Vector2(cx, cy - len), new Vector2(cx, cy + len), 1.6f, c);
                Raylib.DrawLineEx(new Vector2(cx - len, cy), new Vector2(cx + len, cy), 1.6f, c);
                // diagonal arms (shorter)
                Raylib.DrawLineEx(new Vector2(cx - lenD, cy - lenD), new Vector2(cx + lenD, cy + lenD), 1.2f, c);
                Raylib.DrawLineEx(new Vector2(cx + lenD, cy - lenD), new Vector2(cx - lenD, cy + lenD), 1.2f, c);
                // center dot
                Raylib.DrawCircleV(new Vector2(cx, cy), 1.5f, c);
                break;
            }
            case "item":
            {
                // Small canister: a thin rectangle body + a cap line on top
                float w2 = 4f, h2 = 7f;
                var body = new Rectangle(cx - w2, cy - h2 + 3f, w2 * 2f, h2 * 2f - 3f);
                Raylib.DrawRectangleLinesEx(body, 1.2f, c);
                // top cap
                Raylib.DrawLineEx(new Vector2(cx - w2 + 1f, cy - h2 + 3f), new Vector2(cx + w2 - 1f, cy - h2 + 3f), 1.5f, c);
                Raylib.DrawLineEx(new Vector2(cx - w2 + 1f, cy - h2 + 3f), new Vector2(cx - w2 + 1f, cy - h2), 1.5f, c);
                Raylib.DrawLineEx(new Vector2(cx + w2 - 1f, cy - h2 + 3f), new Vector2(cx + w2 - 1f, cy - h2), 1.5f, c);
                Raylib.DrawLineEx(new Vector2(cx - w2 + 1f, cy - h2), new Vector2(cx + w2 - 1f, cy - h2), 1.5f, c);
                break;
            }
            case "stabilize":
            {
                // FUL-7: a medical cross over a steadying baseline (the bleed stopped).
                Raylib.DrawLineEx(new Vector2(cx, cy - 7f), new Vector2(cx, cy + 1f), 2.4f, c);   // cross vertical
                Raylib.DrawLineEx(new Vector2(cx - 4f, cy - 3f), new Vector2(cx + 4f, cy - 3f), 2.4f, c);  // cross bar
                Raylib.DrawLineEx(new Vector2(cx - 8f, cy + 5f), new Vector2(cx + 8f, cy + 5f), 1.6f, c);  // level baseline
                break;
            }
            case "vault":
            {
                // An up-arc leaping over a low bar (the cover tile being vaulted).
                Raylib.DrawLineEx(new Vector2(cx - 7f, cy + 5f), new Vector2(cx + 7f, cy + 5f), 1.8f, c);   // the cover bar
                // a leaping arc over it
                var p0 = new Vector2(cx - 7f, cy + 3f);
                var p1 = new Vector2(cx,      cy - 7f);
                var p2 = new Vector2(cx + 7f, cy + 3f);
                Raylib.DrawLineEx(p0, p1, 1.6f, c);
                Raylib.DrawLineEx(p1, p2, 1.6f, c);
                // arrowhead at the landing
                Raylib.DrawLineEx(p2, new Vector2(cx + 4f, cy + 1f), 1.5f, c);
                Raylib.DrawLineEx(p2, new Vector2(cx + 9f, cy + 1f), 1.5f, c);
                break;
            }
        }
    }

    /// A small primitive-drawn glyph for the mission objective, drawn left of the
    /// objective text in the top bar (5.4/5.5: shape redundancy so the objective reads
    /// by icon as well as colour). Inherits the objective's accent colour.
    static void DrawObjectiveIcon(Objective o, float cx, float cy, Color c)
    {
        switch (o)
        {
            case Objective.Hack:   // terminal brackets [ ] with a centre node
                Raylib.DrawLineEx(new Vector2(cx - 6f, cy - 5f), new Vector2(cx - 6f, cy + 5f), 1.6f, c);
                Raylib.DrawLineEx(new Vector2(cx - 6f, cy - 5f), new Vector2(cx - 3f, cy - 5f), 1.6f, c);
                Raylib.DrawLineEx(new Vector2(cx - 6f, cy + 5f), new Vector2(cx - 3f, cy + 5f), 1.6f, c);
                Raylib.DrawLineEx(new Vector2(cx + 6f, cy - 5f), new Vector2(cx + 6f, cy + 5f), 1.6f, c);
                Raylib.DrawLineEx(new Vector2(cx + 6f, cy - 5f), new Vector2(cx + 3f, cy - 5f), 1.6f, c);
                Raylib.DrawLineEx(new Vector2(cx + 6f, cy + 5f), new Vector2(cx + 3f, cy + 5f), 1.6f, c);
                Raylib.DrawCircleV(new Vector2(cx, cy), 2f, c);
                break;
            case Objective.Evac:   // extraction: up-arrow rising out of a baseline
                Raylib.DrawLineEx(new Vector2(cx - 6f, cy + 6f), new Vector2(cx + 6f, cy + 6f), 1.6f, c);
                Raylib.DrawLineEx(new Vector2(cx, cy + 5f), new Vector2(cx, cy - 6f), 1.8f, c);
                Raylib.DrawLineEx(new Vector2(cx - 4f, cy - 2f), new Vector2(cx, cy - 6f), 1.8f, c);
                Raylib.DrawLineEx(new Vector2(cx + 4f, cy - 2f), new Vector2(cx, cy - 6f), 1.8f, c);
                break;
            case Objective.Escort: // VIP diamond (matches the on-board VIP marker)
                Raylib.DrawLineEx(new Vector2(cx, cy - 7f), new Vector2(cx + 6f, cy), 1.6f, c);
                Raylib.DrawLineEx(new Vector2(cx + 6f, cy), new Vector2(cx, cy + 7f), 1.6f, c);
                Raylib.DrawLineEx(new Vector2(cx, cy + 7f), new Vector2(cx - 6f, cy), 1.6f, c);
                Raylib.DrawLineEx(new Vector2(cx - 6f, cy), new Vector2(cx, cy - 7f), 1.6f, c);
                break;
            case Objective.Sabotage: // demolition charge: body + radiating spark
            {
                Raylib.DrawCircleLines((int)cx, (int)(cy + 1f), 4f, c);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * MathF.PI / 3f;
                    Raylib.DrawLineEx(new Vector2(cx + MathF.Cos(a) * 5f, cy + 1f + MathF.Sin(a) * 5f),
                                      new Vector2(cx + MathF.Cos(a) * 7.5f, cy + 1f + MathF.Sin(a) * 7.5f), 1.4f, c);
                }
                break;
            }
            case Objective.Rescue: // cage: a box with two vertical bars
                Raylib.DrawRectangleLinesEx(new Rectangle(cx - 6f, cy - 6f, 12f, 12f), 1.4f, c);
                Raylib.DrawLineEx(new Vector2(cx - 2f, cy - 6f), new Vector2(cx - 2f, cy + 6f), 1.3f, c);
                Raylib.DrawLineEx(new Vector2(cx + 2f, cy - 6f), new Vector2(cx + 2f, cy + 6f), 1.3f, c);
                break;
            case Objective.Defend: // shield: flat top, sides taper to a bottom point
                Raylib.DrawLineEx(new Vector2(cx - 6f, cy - 6f), new Vector2(cx + 6f, cy - 6f), 1.6f, c);
                Raylib.DrawLineEx(new Vector2(cx - 6f, cy - 6f), new Vector2(cx - 6f, cy + 1f), 1.6f, c);
                Raylib.DrawLineEx(new Vector2(cx + 6f, cy - 6f), new Vector2(cx + 6f, cy + 1f), 1.6f, c);
                Raylib.DrawLineEx(new Vector2(cx - 6f, cy + 1f), new Vector2(cx, cy + 7f), 1.6f, c);
                Raylib.DrawLineEx(new Vector2(cx + 6f, cy + 1f), new Vector2(cx, cy + 7f), 1.6f, c);
                break;
            case Objective.Decapitate: // HVT: a reticle ring with crosshair ticks + two target "eyes"
                Raylib.DrawCircleLines((int)cx, (int)cy, 7f, c);
                Raylib.DrawCircleLines((int)cx, (int)cy, 7.5f, c);   // thicker ring (single-mark)
                Raylib.DrawLineEx(new Vector2(cx - 9f, cy), new Vector2(cx - 5f, cy), 1.5f, c);
                Raylib.DrawLineEx(new Vector2(cx + 5f, cy), new Vector2(cx + 9f, cy), 1.5f, c);
                Raylib.DrawLineEx(new Vector2(cx, cy - 9f), new Vector2(cx, cy - 5f), 1.5f, c);
                Raylib.DrawLineEx(new Vector2(cx, cy + 5f), new Vector2(cx, cy + 9f), 1.5f, c);
                Raylib.DrawCircleV(new Vector2(cx - 2.5f, cy - 1f), 1.4f, c);   // marked "eyes"
                Raylib.DrawCircleV(new Vector2(cx + 2.5f, cy - 1f), 1.4f, c);
                break;
            default:               // Eliminate: crosshair (target reticle)
                Raylib.DrawCircleLines((int)cx, (int)cy, 6f, c);
                Raylib.DrawLineEx(new Vector2(cx - 8f, cy), new Vector2(cx - 3f, cy), 1.5f, c);
                Raylib.DrawLineEx(new Vector2(cx + 3f, cy), new Vector2(cx + 8f, cy), 1.5f, c);
                Raylib.DrawLineEx(new Vector2(cx, cy - 8f), new Vector2(cx, cy - 3f), 1.5f, c);
                Raylib.DrawLineEx(new Vector2(cx, cy + 3f), new Vector2(cx, cy + 8f), 1.5f, c);
                break;
        }
    }

    // Hover help for the action buttons (explains FIRE/GRENADE/abilities/etc.).
    // W11: the body word-wraps to a ~400px column and the box grows 17px per line — the ~270-char
    // BEACON desc used to be laid out as ONE line (~1600px wide on a 1280px screen: mostly off-
    // screen, unreadable). Every verb's full help now fits on screen by construction.
    static void DrawActionHelp(Game g)
    {
        if (ActionButtons == null || g.Phase is not (Phase.PlayerTurn or Phase.EnemyTurn)) return;      // under the sheets of the barracks the bar is only a shadow
        var m = Mouse();
        foreach (var b in ActionButtons)
        {
            // Harness seam (screenshot only): SIGHTLINE_HELPBTN=<id> treats that button as hovered,
            // so a SPECIFIC verb's help card can be framed headless (Program.cs's cursor park can
            // only hit whichever button happens to sit at its fixed point). Inert when unset.
            bool hover = Raylib.CheckCollisionPointRec(m, b.Rect) || (g.NoPersist && _forcedHelpId != null && b.Id == _forcedHelpId);
            if (!hover) continue;
            string desc = ActionDesc(g, b.Id);
            if (string.IsNullOrEmpty(desc)) return;
            string title = b.Label;
            var lines = WrapText(desc, 12, 380);
            if (!b.Enabled && (b.Id == "shoot" ? g.WhyNoFire(g.Selected) : g.WhyNoButton(b.Id, g.Selected)) is { } no) lines.Insert(0, "GREY BECAUSE: " + no);
            int bodyW = 0;
            foreach (var ln in lines) bodyW = Math.Max(bodyW, (int)Cfg.Measure(ln, 12, 1f).X);
            int w = Math.Max((int)Cfg.Measure(title, 14, 1f).X, bodyW) + 20;
            int h = 34 + lines.Count * 17 + 8;
            int x = (int)(b.Rect.X + b.Rect.Width / 2 - w / 2);
            int y = (int)b.Rect.Y - h - 8;
            x = Util.Clamp(x, 8, Cfg.ScreenW - w - 8);
            var box = new Rectangle(x, y, w, h);
            Cards.Add(box);
            Raylib.DrawRectangleRounded(box, 0.14f, 6, Pal.RGBA(10, 14, 19, 252));
            Raylib.DrawRectangleLinesEx(box, 1.2f, Pal.Friend);
            Cfg.Text(title, new Vector2(x + 10, y + 8), 14, 1f, Pal.Accent);
            int ty = y + 28;
            foreach (var ln in lines) { Cfg.Text(ln, new Vector2(x + 10, ty), 12, 1f, Pal.Txt); ty += 17; }
            return;
        }
    }

    // W11 harness seam for DrawActionHelp (read once; null in every normal run, and the use site
    // gates on g.NoPersist so a stray env var can never pin a help card open in live play).
    static readonly string _forcedHelpId = Environment.GetEnvironmentVariable("SIGHTLINE_HELPBTN");

    // W5 (audit newplayer-7): the FIELD MANUAL's VERBS & KEYS tab is generated from THIS switch
    // rather than authored twice, so a verb's help text and its manual entry can never drift.
    // `g` may be NULL — the codex has no live game — and the four situational entries below fall
    // back to a generic sentence when it is.
    /// What the selected soldier has under a utility button.
    static ItemKind Pocketed(Game g, string id) => id == "item" || id == "grenade" ? g?.Selected?.UtilityIn(id == "item" ? 1 : 0) ?? ItemKind.None : ItemKind.None;

    static string ActionDesc(Game g, string id)
    {
        switch (id)
        {
            case "shoot": return "Aimed shot at a target in range + line of sight. Costs 1 action and does NOT end the turn: move behind cover with the other one, for " + Game.SecondShot + ".";
            case "grenade" or "item" when Pocketed(g, id) is var k && k != ItemKind.None && k != ItemKind.Frag:
                return Unit.ItemDescOf(k) + ". " + (Game.IsAttack(k) ? "1 action; it is this turn's attack." : "1 action.") + " One use a mission, more with a rig.";
            case "grenade" or "item" when id == "grenade" || Pocketed(g, id) == ItemKind.Frag: return $"Throw a frag: always hits, a 3x3 blast on both teams; it breaks low cover and sets off barrels. As loud as a shot: patrols near it come to look, and a hidden squad is seen. One a mission. "
                + "1 action; it is this turn's attack, so shoot OR throw - then move.";
            case "stabilize":
                return g?.Selected?.Carrying != null
                    ? "Set them down on the marked tile beside you. Free. They stay stable. BOARD takes you both out."
                    : "Pick up a DOWNED squadmate beside you. The bleeding stops and nothing can hurt them while you carry them - but you move at half speed and cannot attack. 1 action. [E] again sets them down.";
            case "vault": return "Leap an adjacent cover tile to the open floor beyond it - cross an impassable screen to flank or escape. 1 action, won't end your turn, once/turn.";
            case "overwatch": return $"Fire at the first foe that moves in this soldier's own sight and range, on their turn, unless the chance is under {Combat.ReactFloor}%. Works while concealed; the shot gives the squad away. Press again to watch all round, or click a tile to watch only that way at +{Combat.FocusOwAim} aim. Ends the turn.";
            case "hunker" when g?.Selected is { IsVip: true } && Game.LeashSafe && !g.CaptiveLocked: return "Keep down: harder to hit, no crits, and they wait here until the squad has moved on.";
            case "hunker": return "Hunker down for extra cover defense; you can't be crit. Ends their turn, so press it twice.";
            case "hack": return g == null ? "Work the objective site: HACK a terminal, or PLANT a demolition charge on a sabotage target. Costs 1 action."
                : g.HasSabotage
                ? g.RelayLit ? "Cut the burning relay next to you. The ward falls at once, and the target can be hurt again." + g.ShockHint + " Loud: patrols hear it, and a hidden squad is seen. Costs 1 action."
                : g.RelayStage ? $"Cut the relay next to you ({g.SabotageBlown.Count}/{g.SabotageSites.Count} cut). Both down, and the ward falls as your next turn begins.{g.ShockHint} Loud: patrols hear it, and a hidden squad is seen. Costs 1 action."
                : $"Plant a demolition charge on an adjacent site ({g.SabotageBlown.Count}/{g.ChargesAsked} set).{g.ChargeHint} Loud: patrols hear it, and a hidden squad is seen. Costs 1 action."
                : g.HasLoot ? (g.Selected == g.Carrier ? "Hand the drive to a soldier beside you." : "Pick up the drive. A carrier who goes down drops it.") + " Costs 1 action."
                : $"Work the terminal from beside it ({g.HackProgress}/{Game.HackRequired} done, one a turn for the whole squad). Loud: patrols hear it, and a hidden squad is seen. Costs 1 action.";
            case "board" when g != null && g.BoardStrands(g.Selected):
                return g.Objective == Objective.Steal
                    ? "The last soldier on the ground can't board while the drive is still out there. Grab it first."
                    : "The last soldier on the ground can't board while the captive is still caged. Free them first.";
            case "board": return "Board the extraction from inside the zone. The soldier leaves the field and is safe. Ends their turn.";
            case "callevac" when g != null && g.ExtractionLive:
            {
                if (g.WhyNoCall() is { } not) return $"Call the extraction in and end the mission. Not yet: {not.ToLowerInvariant()}.";
                var left = g.LeftIfCalled.Select(p => p.Name).ToList(); int zone = g.Players.Count(p => p.Alive) - left.Count;
                return $"Call the extraction in and end the mission. {g.Aboard.Count} aboard{(zone > 0 ? $" and {zone} in the zone get" : g.Aboard.Count == 1 ? " gets" : " get")} out. " + (left.Count == 0 ? "Nobody is left behind." : $"LEFT BEHIND TO DIE: {string.Join(", ", left)}.");
            }
            case "callevac": return "Call the extraction in. Everyone aboard or in the zone gets out - anyone else is LEFT BEHIND and dies.";
            case "reload": return "Reload your weapon to full.";
            case "showall": return "The action bar is STAGED while you are learning - it shows only the verbs the lessons have covered. Turn this on to see every verb now; the choice is remembered.";
            case "ability":
                if (g == null) return "Your class's signature ability, on a cooldown. PATCH / GRAPPLE / MARK / SLIPSTREAM / SUPPR. FIRE - see the CLASSES tab for which soldier carries which.";
                return g.Selected != null && g.Selected.Ability != AbilityKind.None
                    ? g.Selected.AbilityDesc + (g.Selected.AbilityCd > 0
                        ? $"  (cooldown: {g.Selected.AbilityCd} turn{(g.Selected.AbilityCd == 1 ? "" : "s")})"
                        : $"  (cooldown {Unit.AbilityCooldownFor(g.Selected.Ability)} turn{(Unit.AbilityCooldownFor(g.Selected.Ability) == 1 ? "" : "s")})")
                    : "";
            case "verb2" or "capstone" when g?.Selected is { } s && Upgrades.Of(id == "verb2" ? s.Verb2 : s.Capstone) is { } row:
                return char.ToUpperInvariant(row.Text[0]) + row.Text[1..] + "."
                     + (id == "capstone" ? s.CapUsed ? "  (used: one a mission)" : "  (one a mission)"
                        : s.VerbCd > 0 ? $"  (cooldown: {s.VerbCd} turn{(s.VerbCd == 1 ? "" : "s")})" : $"  (cooldown {row.Cd} turns)");
            case "verb2": return "Learned at SERGEANT: one of the class's two second abilities, on a cooldown. Press it to see what it would do; press it again, click or hit Space to do it.";
            case "capstone": return "Learned at CAPTAIN: the class's capstone, one use a mission.";
            case "item":
                if (g == null) return "The second utility, from rank 2: your class's own unless you fit another. ONE charge per mission. SMOKE blocks line of sight and overwatch through it; FLASH disorients everyone in the blast; BARRICADE drops low cover on an empty tile; INCENDIARY sets a 3x3 fire field.";
                return "";
            default: return "";
        }
    }

    // ---------------- tooltip ----------------
    // Perfect-information contract (DESIGN.md): the shot odds must explain WHY the number
    // is what it is. We surface EVERY modifier Combat.ComputeOdds applies — the struct
    // flags (cover/flank/high-ground/steady/ambush) PLUS the ones that ride on live
    // attacker/target state (bonds, earned traits, range/exposure perks, suppression,
    // wounds, daze, target hunker/smoke). Each badge's condition mirrors ComputeOdds
    // EXACTLY so the explanation always matches the math. Display-only; no rule changes.
    /// W9 REVIEW FIX — run ONLY the shot tooltip, for the headless UI-truth test. Same method, same
    /// argument, no other panel drawing over the capture, so every string the test reads is
    /// unambiguously the tooltip's own. Test-only; nothing in normal play calls it.
    public static void DebugDrawBanner(Game g) => DrawBanner(g);
    public static void DebugDrawTooltip(Game g) => DrawTooltip(g);
    /// Action pips on a card: two, and a third while RUN & GUN or a kill's refund has given one.
    static int Pips(Unit u) => Math.Max(2, u.ActionsLeft);

    /// Where a `w` x `h` card about a shot goes: beside the target, on whichever side covers neither
    /// the target, the shooter, the line between them nor anyone else worth looking at. It follows the
    /// TARGET and not the cursor, so it is the same for the mouse, Tab and the keyboard.
    public static Vector2 CardClearOfShot(Game g, Unit shooter, Unit target, int w, int h)
    {
        float top = Cfg.HudTopInset + 6, bottom = MathF.Min(_barTop, Cfg.ScreenH - 126) - 8 - h;
        Vector2 Fit(Vector2 p) => UnderNote(new(Util.Clamp(p.X, 150, Cfg.ScreenW - w - 8), Util.Clamp(p.Y, top, MathF.Max(top, bottom))), w, h);
        if (target == null) { var m = Mouse(); return Fit(new Vector2(m.X - w / 2, m.Y - h - 18)); }
        var cam = g.Cam3D;
        var t = View3D.MarkerAt(g.Grid, target, cam).Bounds;
        var from = shooter != null ? View3D.MarkerAt(g.Grid, shooter, cam).Bounds : t;
        Vector2 a = new(from.X + from.Width / 2, from.Y + from.Height / 2), b = new(t.X + t.Width / 2, t.Y + t.Height / 2);
        // clear of the words a stance hangs at the marker's shoulder
        float gap = target.Hunkered || target.OnOverwatch || shooter == null && (target.Routed > 0 || g.PodWavering(target)) ? 86f : 34f;
        var spots = new[]
        {
            new Vector2(t.X + t.Width + gap, b.Y - h * 0.5f), new Vector2(t.X - gap - w, b.Y - h * 0.5f),
            new Vector2(b.X - w * 0.5f, t.Y - gap - h),       new Vector2(b.X - w * 0.5f, t.Y + t.Height + gap),
            new Vector2(t.X + t.Width + gap, top),            new Vector2(t.X - gap - w, top),
            new Vector2(Cfg.ScreenW - w - 8, top),            new Vector2(150, bottom),
        }.ToList();
        // a tower: beside the section of the floors, and under it
        var floors = CardsMind || Atlas.Tall ? View3D.FloorChip : default; bool tall = Atlas.Tall && floors.Width > 0f;
        if (floors.Width > 0f && !tall) spots.Add(new(Cfg.ScreenW - w - 8, floors.Y + floors.Height + 8f));
        if (tall) { float x = floors.X - w - 8f; spots.AddRange(new Vector2[] { new(x, b.Y - h * 0.5f), new(x, top), new(x, t.Y - gap - h), new(x, t.Y + t.Height + gap), new(b.X - w * 0.5f, floors.Y + floors.Height + 8f), new(Cfg.ScreenW - w - 8, floors.Y + floors.Height + 8f) }); }
        int known = spots.Count;
        Vector2 best = Fit(spots[0]); float bestCost = float.MaxValue;
        for (int i = 0; i < spots.Count; i++)
        {
            var p = Fit(spots[i]);
            var card = new Rectangle(p.X, p.Y, w, h);
            float cost = i < known ? i * 8f : 50f + 0.1f * Vector2.Distance(p + new Vector2(w, h) * 0.5f, b);                             // the order above is a preference
            if (Raylib.CheckCollisionRecs(card, t)) cost += 2000f;
            if (Raylib.CheckCollisionRecs(card, from)) cost += 700f;
            if (floors.Width > 0f && Raylib.CheckCollisionRecs(card, floors)) cost += 350f;
            cost += Minded(g, card, 110f);
            for (int k = 1; k < 24; k++) if (Raylib.CheckCollisionPointRec(Vector2.Lerp(a, b, k / 24f), card)) cost += 30f;
            foreach (var list in new[] { g.Players, g.Enemies })
                foreach (var o in list)
                    if (o.Alive && o != target && o != shooter && Vision.Shows(o) && Raylib.CheckCollisionRecs(card, View3D.MarkerAt(g.Grid, o, cam).Bounds)) cost += o == g.Selected ? 400f : 60f;
            if (cost < bestCost) { bestCost = cost; best = p; }
            // a tower is a small place: if each of them is in the way of something, anywhere. On an open board only when it is more than one of the squad
            if (i == known - 1 && (tall ? bestCost > 60f : CardsMind && bestCost > 110f)) for (float y = top; y <= bottom; y += 30f) for (float x = 150f; x <= Cfg.ScreenW - w - 8; x += 40f) spots.Add(new Vector2(x, y));
        }
        return best;
    }

    /// What a card that comes and goes should not lie on either: the things the mission wants on the floor in view, and the briefing while it is read.
    static float Minded(Game g, Rectangle card, float worth)
    {
        if (!CardsMind) return 0f;
        float cost = g.BriefLines != null && Raylib.CheckCollisionRecs(card, TipCard) ? 500f : 0f;
        foreach (var (x, y, what) in View3D.Wanted(g)) if ((View3D.TopFloor == 0 || g.Grid.FloorAt(x) == View3D.Floor) && Raylib.CheckCollisionRecs(card, View3D.PlaceBox(g, x, y))) cost += what == "INTEL" ? worth * 0.5f : worth;
        return cost;
    }
    public static bool CardsMind = true;          // off only for the self-test

    /// Where a card about the tile under the pointer goes: below and right of it, or whichever corner or side covers
    /// the fewest of those who are on the picture.
    internal static Vector2 CardByPointer(Game g, int w, int h)
    {
        var m = Mouse(); var cam = g.Cam3D; Vector2 best = default; float least = float.MaxValue; int i = 0;
        foreach (var p in new Vector2[] { new(m.X + 16, m.Y + 18), new(m.X - 16 - w, m.Y + 18), new(m.X + 16, m.Y - 18 - h), new(m.X - 16 - w, m.Y - 18 - h), new(m.X + 70, m.Y - h * 0.5f), new(m.X - 70 - w, m.Y - h * 0.5f), new(m.X - w * 0.5f, m.Y + 70), new(m.X - w * 0.5f, m.Y - 60 - h),
            new(m.X + 150, m.Y + 18), new(m.X - 150 - w, m.Y + 18), new(m.X + 150, m.Y - 18 - h), new(m.X - 150 - w, m.Y - 18 - h) })
        {
            var card = new Rectangle(Util.Clamp((int)p.X, 8, Cfg.ScreenW - w - 8), Util.Clamp((int)p.Y, Cfg.HudTopInset, Cfg.ScreenH - h - 8), w, h);
            (card.X, card.Y) = UnderNote(new(card.X, card.Y), w, h) is var q ? (q.X, q.Y) : default;
            float cost = 6f * i++;
            if (Raylib.CheckCollisionPointRec(m, card)) cost += 300f;
            foreach (var u in View3D.AllUnitsPublic(g))
                if (u.Alive && Vision.Shows(u) && View3D.MarkerAt(g.Grid, u, cam).Bounds is var b && Raylib.CheckCollisionRecs(card, b)) cost += u == g.Selected ? 160f : 100f;
            foreach (var r in Panels) if (Raylib.CheckCollisionRecs(card, r)) cost += 60f;
            cost += Minded(g, card, 80f);
            if (cost < least) (least, best) = (cost, new(card.X, card.Y));
        }
        return best;
    }

    /// A boss's marks are numbers ("AT 24 HP"), so its HP is one too. For anybody else the DMG row of the shot card has it, and the head of a card without a shot.
    internal static string BossHp(Unit d) => d != null && Bosses.Is(d) ? HpWord(d) : null;
    internal static string HpWord(Unit d) => $"{Math.Max(0, d.Hp)}/{d.MaxHp} HP";

    /// Harness: draw the shot card as with Shift held.
    public static bool TooltipFull;

    /// Words of a marker that this card says itself, one way or the other.
    public static bool CardTells(string tag) => tag is "MARKED" or "CROSSFIRE" or "PINNED" or "FLEES" or "WAVERS" or "HUNKER";

    const string Corks = "last action here";
    static void DrawTooltip(Game g)
    {
        if (g.Phase is not (Phase.PlayerTurn or Phase.EnemyTurn)) return;
        if (!g.ShowOdds) { if (!g.OurShotFlies) DrawHoverIdCard(g); return; }
        var o = g.HoverOdds;

        // Recover the same attacker/target pair ComputeOdds was called with (see
        // Game.UpdateHoverAndAim): attacker is always the selected soldier; the target is
        // the locked aim target in aim mode, else the enemy under the cursor.
        Unit a = g.Selected;
        Unit d = g.AimMode ? g.AimTarget : g.UnitAt(g.HoverX, g.HoverY);

        // The reasons are the terms the odds were summed from (Combat.ComputeOdds with a list), not a
        // second reading of the rules. Each is a (label, value) pair: the label in plain text, the
        // signed value in its role color, right-aligned in one column.
        bool full = Inp.IsKeyDown(KeyboardKey.LeftShift) || Inp.IsKeyDown(KeyboardKey.RightShift) || TooltipFull;
        var flags = new System.Collections.Generic.List<(string label, string val, Color col)>();
        foreach (var l in g.HoverLines)
        {
            if (l.Base && !full) continue;
            string S(int n, string what) => n == 0 ? null : l.Base && l.Label == "AIM" ? $"{n} {what}" : $"{(n > 0 ? "+" : "")}{n} {what}";
            string val = string.Join(", ", new[] { S(l.Aim, "aim"), S(l.Crit, "crit"), l.Note }.Where(x => x != null));
            var col = l.Base ? Pal.Txt : l.Aim < 0 || l.Crit < 0 ? Pal.Foe : l.Aim > 0 || l.Crit > 0 ? Pal.Good : Pal.Accent;
            flags.Add((l.Label, val, col));
        }

        // — not part of the odds, but worth knowing before the shot —
        if (a != null && d != null)
        {
            if (g.LastShotCost(d, Combat.MostDamage(d, o)) is { } cost) flags.Add(("ENDS THE MISSION", cost, Pal.Suspect));
            if (d.Pinned > 0)                                 flags.Add(("PINNED", "shoots wild", Pal.Good));  // a gunner has pinned this foe (it shoots wild + can't dash)

            if (d.HvtGuarded)                                 flags.Add(("GUARD BESIDE IT", $"-{Combat.HvtGuardReduce} damage", Pal.Foe));      // already in the damage row: this says why

            // target obscured in smoke (it's shootable — LoS clears the endpoint tile —
            // but harder to make out). Neutral tag: smoke is not in the hit% math.
            if (g.Grid.IsSmoke(d.X, d.Y))                     flags.Add(("SMOKED", "sight only", Pal.TxtDim));

            // SIGNAL W8 — pod-morale telegraph: the hovered foe's pod is ONE KILL from the rout
            // threshold. "GROUP alive/orig | NEXT KILL: THE REST FLEE" makes the breaking kill a PLAN; if a
            // WARBRINGER's banner holds this member, say THAT instead (the mark must never lie —
            // and the line points the player at the counter: the banner).
            if (d.Team == Team.Enemy && g.PodAtWaverPoint(d))
            {
                var (alive, orig) = g.PodStrength(d.PodId);
                if (g.BannerNear(d)) flags.Add(($"GROUP {alive}/{orig}", "HELD BY BANNER", Pal.Foe));
                else                 flags.Add(($"GROUP {alive}/{orig}", "NEXT KILL: THE REST FLEE", Pal.Suspect));
            }
        }

        if (g.CorksTheWay(a) is { } way) flags.Add((way, Corks, Pal.Foe));
        if (!g.KeptInSight(d) && g.AnswerWord(a, d, o) is { } back) flags.Add(("IF IT FALLS", back, Pal.Foe));      // src/Game.ReturnFire.cs

        // Three reasons are read, nine are not: the largest ones stay (a keyword with no number, such
        // as FLANKED, counts as large) in the order above, and Shift opens the rest.
        int more = 0;
        if (flags.Count > 4 && !full)
        {
            static int Weight(string v)
            {
                if (v is Game.AnswerSays or Game.TwoSay or Corks) return 50;   // what the shot costs outweighs what it gains
                if (v.EndsWith(" damage")) return 40;      // PYRE, PACK HUNT: a point of damage outweighs a point of aim
                int best = -1, n = 0; bool any = false;
                foreach (char ch in v + " ") { if (char.IsDigit(ch)) { n = n * 10 + (ch - '0'); any = true; } else { if (any) best = Math.Max(best, n); n = 0; any = false; } }
                return best < 0 ? 30 : best;
            }
            var keep = flags.OrderByDescending(f => Weight(f.val)).Take(3).ToHashSet();
            more = flags.Count - 3;
            flags.RemoveAll(f => !keep.Contains(f));
            flags.Add(($"{more} more", "hold Shift", Pal.TxtDim));
        }

        // Layout (W10, owner feedback): ONE modifier per line at a legible 13px with real line
        // spacing; labels left in plain text, signed values right-aligned in one consistent
        // column. The panel grows to honestly fit its content (placement logic unchanged).
        const int lineH = 19, fontFlag = 13, pad = 12, colGap = 22;
        bool graze = o.GrazeFloor > 0;
        int hdr = graze ? 100 : 80;                        // HIT / CRIT / DMG (+ GRAZE) header rows

        // W11 ENEMY ID: a hostile under the cursor is NAMED — "VIPER — SNIPER" + the bestiary's
        // first clause — above the odds, so the roster is learned where it's fought. Shares
        // Codex.BlurbFor with the codex/banner/lose-card, so the ID text can never drift.
        string idTitle = null;
        System.Collections.Generic.List<string> idLines = null;
        if (d != null && d.Team == Team.Enemy)
        {
            string clause = Codex.BlurbClause(d.Cls);
            if (!string.IsNullOrEmpty(clause))
            {
                idTitle = Codex.CardTitle(d);
                idLines = Bosses.OwnCard(d) ? new() : WrapText(clause, 12, 300);
                if (g.AnswerLine(d) is { } pod) idLines.AddRange(WrapText(pod, 12, 300));
                if (g.BodyLine(d) is { } own) idLines.AddRange(WrapText(own, 12, 300));
                if (Game.FragLine(d) is { } frag) idLines.AddRange(WrapText(frag, 12, 300));
                if (d.Routed > 0) idLines.AddRange(WrapText(g.RoutLine(d), 12, 300));
            }
        }
        // what its marker does not wear while this card is up (View3D.Words.cs), unless a row below says it
        var on = new System.Collections.Generic.List<string>(); void On(bool is_, string word) { if (is_ && !flags.Exists(f => f.label == word)) on.Add(word); }
        int onFrom = idLines?.Count ?? 0;
        if (d != null && idTitle != null)
        {
            foreach (var s in d.Statuses) On(s.Turns > 0, $"{StatusDef.Name(s.Kind)} {s.Turns}" + (s.Kind == StatusKind.Burning && Game.BurnsOut(d) && !g.KeptInSight(d) ? ", DIES OF IT AS THEIR TURN BEGINS" : ""));
            On(Renderer.ShowEnemyAmmo(d) && d.Ammo <= 0, "EMPTY MAGAZINE"); On(d.Marked, "MARKED"); On(d.Hunkered && !d.DugIn, "HUNKERED"); On(o.Crossfire, "CROSSFIRE");
            On(d.Routed <= 0 && g.PodWavering(d) && !flags.Exists(f => f.label.StartsWith("GROUP ")), "WAVERS");
            if (on.Count > 0) idLines.AddRange(WrapText("ON IT: " + string.Join(", ", on), 12, 300));
        }
        string hpWord = BossHp(d);
        int idH = idTitle != null ? 26 + idLines.Count * 14 + 6 : 0;

        int maxLab = 0, maxVal = 0;
        foreach (var f in flags)
        {
            maxLab = Math.Max(maxLab, (int)Cfg.Measure(f.label, fontFlag, 1f).X);
            maxVal = Math.Max(maxVal, (int)Cfg.Measure(f.val, fontFlag, 1f).X);
        }
        int w = Math.Max(190, maxLab + colGap + maxVal) + pad * 2;
        if (idTitle != null)
        {
            w = Math.Max(w, (int)Cfg.Measure(idTitle, 14, 1f).X + (hpWord == null ? 0 : (int)Cfg.Measure(hpWord, 14, 1f).X + colGap) + pad * 2);
            foreach (var ln in idLines)
                w = Math.Max(w, (int)Cfg.Measure(ln, 12, 1f).X + pad * 2);
        }
        int h = idH + hdr + flags.Count * lineH + (flags.Count > 0 ? 10 : 4);

        var at = CardClearOfShot(g, a, d, w, h);
        int x = (int)at.X, y = (int)at.Y;

        var box = new Rectangle(x, y, w, h);
        Cards.Add(box);
        Raylib.DrawRectangleRounded(box, 0.12f, 8, Pal.RGBA(10, 14, 19, 251));
        // W9 color roles (DESIGN.md §3.H — one job per accent): the frame is a neutral panel
        // border, so RED returns to threat-only duty and an 8% desperation shot no longer sits
        // inside a decorative red box that means nothing.
        Raylib.DrawRectangleLinesEx(box, 1.5f, Pal.PanelBd);

        // the ID header block (name in threat-red — it's a hostile — clause in dim text), then a
        // hairline; the odds rows below all shift down by idH.
        if (idTitle != null)
        {
            Cfg.Text(idTitle, new Vector2(x + pad, y + 9), 14, 1f, Pal.Foe);
            if (hpWord != null) Cfg.Text(hpWord, new Vector2(x + w - pad - (int)Cfg.Measure(hpWord, 14, 1f).X, y + 9), 14, 1f, Pal.Txt);
            int iy = y + 27;
            for (int i = 0; i < idLines.Count; i++) { Cfg.Text(idLines[i], new Vector2(x + pad, iy), 12, 1f, i < onFrom ? Pal.TxtDim : Pal.Txt); iy += 14; }
            Raylib.DrawRectangle(x + pad, y + idH - 3, w - pad * 2, 1, Pal.RGBA(38, 49, 63, 200));
        }
        int oy = y + idH;   // top of the odds block

        // HIT is banded by CONFIDENCE (mirrors the HP-bar banding precedent in DrawUnitCard):
        // >=70 good / 40-69 caution / <40 threat — so a desperation shot reads red, not
        // reassuring green. The % text itself is the redundant channel (5.1 rule), so the
        // meaning survives the colorblind palette.
        Cfg.Text("HIT", new Vector2(x + pad, oy + 12), 13, 1f, Pal.TxtDim);
        string hit = $"{o.HitChance}%";
        Color hitCol = o.HitChance >= 70 ? Pal.Good : (o.HitChance >= 40 ? Pal.Accent : Pal.Foe);
        Cfg.Text(hit, new Vector2(x + w - (int)Cfg.Measure(hit, 24, 1f).X - pad, oy + 8), 24, 1f, hitCol);

        Cfg.Text("CRIT", new Vector2(x + pad, oy + 38), 13, 1f, Pal.TxtDim);
        string crit = $"{o.CritChance}%";
        Cfg.Text(crit, new Vector2(x + w - (int)Cfg.Measure(crit, 16, 1f).X - pad, oy + 36), 16, 1f, Pal.Accent);

        // DMG is a neutral fact, not a threat — plain text hue. The damage range and the graze
        // band are SEPARATE fields (W10): "DMG 3-5" then "GRAZE 3" on its own line, so the
        // consolation floor never reads as part of the full-hit range.
        Cfg.Text("DMG", new Vector2(x + pad, oy + 58), 13, 1f, Pal.TxtDim);
        // W9: the EFFECTIVE band (after THIS defender's reduction), not the raw weapon band. Against
        // a guarded HVT this row read 3-5 for a shot that deals 1-2, with GRAZE 1 right beneath it.
        // against what it has left, so that "does this kill?" needs no counting of bars
        string dmg = d == null ? $"{o.DmgMinEff}-{o.DmgMaxEff}" : Game.Against(o.DmgMinEff, o.DmgMaxEff, d, row: true, kept: g.KeptInSight(d));
        if (g.HoldText(d, o) is { } held) dmg = held;      // a mid-boss that still holds at half, the ward of the finale: what this shot can really take
        Cfg.Text(dmg, new Vector2(x + w - (int)Cfg.Measure(dmg, 16, 1f).X - pad, oy + 56), 16, 1f, Pal.Txt);
        // Graze safety net: a near-miss still hits for this guaranteed floor instead of whiffing
        // (so missing is never *nothing*). Its own row, in the Accent hue used for graze FX so it
        // reads as "the consolation hit", not the full damage.
        if (graze)
        {
            Cfg.Text("GRAZE", new Vector2(x + pad, oy + 78), 13, 1f, Pal.TxtDim);
            string gz = $"{(d == null ? o.GrazeFloor : g.Takes(d, o.GrazeFloor))} on near miss";
            Cfg.Text(gz, new Vector2(x + w - (int)Cfg.Measure(gz, 13, 1f).X - pad, oy + 77), 13, 1f, Pal.Accent);
        }

        // a hairline above the badges separates them from the headline numbers
        if (flags.Count > 0)
            Raylib.DrawRectangle(x + pad, oy + hdr - 6, w - pad * 2, 1, Pal.RGBA(38, 49, 63, 200));

        for (int i = 0; i < flags.Count; i++)
        {
            int fyy = oy + hdr + i * lineH;
            // label: plain readable text (FLANKED keeps its warning accent — it's a keyword, not a number)
            Color labCol = flags[i].label == "FLANKED" ? Pal.Accent : Pal.Txt;
            Cfg.Text(flags[i].label, new Vector2(x + pad, fyy), fontFlag, 1f, labCol);
            // value: right-aligned signed magnitude in its role color (Foe penalty / Good bonus)
            int vw = (int)Cfg.Measure(flags[i].val, fontFlag, 1f).X;
            Cfg.Text(flags[i].val, new Vector2(x + w - pad - vw, fyy), fontFlag, 1f, flags[i].col);
        }
    }

    // FUL-12 harness seam (screenshot only): SIGHTLINE_IDHOVER=1 frames the ID card on the first
    // dormant enemy headless. Read once; null in normal runs; the use site gates on g.NoPersist.
    static readonly string _forcedIdHover = Environment.GetEnvironmentVariable("SIGHTLINE_IDHOVER");

    /// FUL-12: the un-shootable hover still teaches. DrawTooltip bails without odds (concealed
    /// squad, dormant pod, no LoS / out of range), which left dormant enemies un-identifiable by
    /// hover — exactly the bodies a concealed opening is planned around. This card is the odds
    /// tooltip's ID header alone (same Codex source — the text can never drift) plus an honest
    /// ALERT-STATE line, so the player can read WHO is sleeping before deciding whom to wake.
    static void DrawHoverIdCard(Game g)
    {
        if (g.Phase != Phase.PlayerTurn && g.Phase != Phase.EnemyTurn) return;
        if (g.Paused || g.EditingTag) return;
        Unit d = null;
        bool forced = g.NoPersist && _forcedIdHover == "1";
        if (forced)
        {
            foreach (var e in g.Enemies) if (e.Alive && !e.Active) { d = e; break; }
        }
        else
        {
            // FUL-12 review fix: derive the tile from the LIVE mouse (same transform
            // UpdateHoverAndAim uses) — g.HoverX/Y only refresh in UpdatePlayer, so during the
            // enemy turn / anim playback the card would follow the cursor while identifying the
            // STALE tile's unit (and mis-label an enemy that walked onto it). Display-only.
            // a sign at the edge or a button may lie over it: the click is theirs, and the card would leave a missing shot unexplained
            if (g.PickTile(Mouse(), out int hx, out int hy) && g.PointsAtBoard(Mouse()))
            {
                var u = g.SeenUnitAt(hx, hy);
                if (u != null && u.Team == Team.Enemy) d = u;
            }
        }
        if (d == null) return;
        string clause = Codex.BlurbClause(d.Cls);
        if (string.IsNullOrEmpty(clause)) return;   // unknown archetype: no half-empty card

        string title = Codex.CardTitle(d);
        var lines = Bosses.OwnCard(d) ? new() : WrapText(clause, 12, 300);
        if (g.AnswerLine(d) is { } pod) lines.AddRange(WrapText(pod, 12, 300));
        if (g.BodyLine(d) is { } own) lines.AddRange(WrapText(own, 12, 300));
        if (Game.FragLine(d) is { } frag) lines.AddRange(WrapText(frag, 12, 300));
        // on the picture and not in this soldier's line: say what is in it, instead of leaving a missing shot unexplained
        // with another verb in hand it is that one's rules that count, and the pointer says what is against it
        if (g.NoShotLine(d) is { } why) lines.AddRange(WrapText("NO SHOT: " + why, 12, 300));
        // the alert-state line mirrors the real awareness tiers (4.3) + rout, worst-first
        (string txt, Color col) state =
              d.Routed > 0                        ? (g.RoutLine(d), Pal.Suspect)
            : g.EnemyIsSearching(d)               ? ("SEARCHING — has lost sight of the squad", Pal.Suspect)
            : g.PodWavering(d)                    ? ("WAVERS — kill one of its group and the rest flee", Pal.Suspect)
            : d.Alert == AlertLevel.Alert && g.KeepsPost(d) ? ("STAYS AT ITS POST — knows the squad is here", Pal.Foe)
            : d.Alert == AlertLevel.Alert         ? ("ALERT — knows the squad is here", Pal.Foe)
            : d.Alert == AlertLevel.Suspicious    ? ("SUSPICIOUS — moving to investigate", Pal.Suspect)
            : g.DormantDoing(d) != null           ? (g.DormantDoing(d), Pal.TxtDim)
            :                                       ("DORMANT — hasn't noticed the squad", Pal.TxtDim);

        const int pad = 12;
        string hpWord = HpWord(d);
        int w = (int)Cfg.Measure(title, 14, 1f).X + (hpWord == null ? 0 : (int)Cfg.Measure(hpWord, 14, 1f).X + 22);
        foreach (var ln in lines) w = Math.Max(w, (int)Cfg.Measure(ln, 12, 1f).X);
        w = Math.Max(w, (int)Cfg.Measure(state.txt, 12, 1f).X) + pad * 2;
        int h = 27 + lines.Count * 14 + 6 + 18 + 8;

        var at = CardClearOfShot(g, null, d, w, h);
        int x = (int)at.X, y = (int)at.Y;

        var box = new Rectangle(x, y, w, h);
        Cards.Add(box);
        Raylib.DrawRectangleRounded(box, 0.12f, 8, Pal.RGBA(10, 14, 19, 251));
        Raylib.DrawRectangleLinesEx(box, 1.5f, Pal.PanelBd);
        Cfg.Text(title, new Vector2(x + pad, y + 9), 14, 1f, Pal.Foe);
        if (hpWord != null) Cfg.Text(hpWord, new Vector2(x + w - pad - (int)Cfg.Measure(hpWord, 14, 1f).X, y + 9), 14, 1f, Pal.Txt);
        int iy = y + 27;
        foreach (var ln in lines) { Cfg.Text(ln, new Vector2(x + pad, iy), 12, 1f, Pal.TxtDim); iy += 14; }
        Raylib.DrawRectangle(x + pad, iy + 2, w - pad * 2, 1, Pal.RGBA(38, 49, 63, 200));
        Cfg.Text(state.txt, new Vector2(x + pad, iy + 7), 12, 1f, state.col);
    }

    // ---------------- RESONANCE T2: the incoming-fire hover card ----------------
    // The board carries the COUNT (graded pips); this carries the DETAIL, on demand only. It answers
    // the defensive question the game never answered before T2: if I stand there, how many guns bear
    // on me, how well does the best of them shoot, how much damage is that, am I flanked, and am I
    // walking into a reaction lane. Every number is the forecast Game.ComputeThreat derived straight
    // from Combat.ComputeOdds, so it cannot disagree with the shot that actually gets fired.
    //
    // Deliberately yields to the two cards that already own the hover: the shot tooltip (aiming) and
    // the enemy-ID card (cursor on a hostile). It only ever speaks about an EMPTY REACHABLE tile.
    static void DrawThreatCard(Game g)
    {
        if (g.Phase != Phase.PlayerTurn || !g.IsPlayerInteractive()) return;
        if (g.Paused || g.EditingTag || g.ShowOdds) return;
        if (g.Targeting) return;
        if (g.ThreatPref < Game.ThreatFull || g.Threat == null || g.MoveCost == null) return;
        var sel = g.Selected;
        if (sel == null || sel.Team != Team.Player || !sel.CanAct) return;

        if (!g.PickTile(Mouse(), out int tx, out int ty)) return;
        if (g.UnitAt(tx, ty) != null && !(tx == sel.X && ty == sel.Y)) return;   // a body owns its own hover
        bool here = tx == sel.X && ty == sel.Y;
        if (!here && g.MoveCost[tx, ty] <= 0) return;                            // unreachable: nothing to forecast

        var c = g.Threat[tx, ty];
        string clump = g.ClumpWord(sel, tx, ty);      // two of the squad side by side, and somebody in sight with a frag
        bool anyFoe = clump != null;
        foreach (var e in g.Enemies) if (e.Alive && e.Active && e.Ammo > 0) { anyFoe = true; break; }
        if (!anyFoe) return;   // nothing is shooting at anyone — a "you are safe" card would be noise

        // NO CARD ON A CLEAN TILE. The absence of a danger meter on the board already says "nothing
        // bears on this"; popping an affirmation panel under the cursor on every one of ~130
        // reachable tiles would put permanent chrome over the play surface for zero new information.
        // The card speaks only when there IS fire to report.
        if (c.Guns == 0 && clump == null) return;

        var lines = new System.Collections.Generic.List<(string txt, Color col)>();
        if (!here && g.MoveRefusal(tx, ty) is { } no) lines.Add((no, Pal.Accent));       // nobody gets there, and this card lies where a click would say so
        string title = c.Guns == 0 ? "A CLUMP IS A TARGET" : "FIRE FROM WHERE THEY STAND";
        if (clump != null) foreach (var ln in WrapText(clump, 12, 330)) lines.Add((ln, Pal.Foe));
        Color accent = Pal.Foe;
        if (c.Guns > 0)
        {
            string guns = c.Guns == 1 ? "1 hostile bears" : $"{c.Guns} hostiles bear";
            lines.Add(($"{guns}  ·  best {c.BestHit}%  ·  ~{Math.Max(1, (int)MathF.Round(c.ExpDmg))} dmg", Pal.Txt));
            // Only the EXCEPTIONAL cover state earns a line. "EXPOSED" is the modal condition on most
            // boards, and a line every player reads on every tile is a line nobody reads.
            lines.Add(("only those you see, before they move", Pal.TxtDim));
        }
        if (c.Flanked) lines.Add(("FLANKED — cover won't protect you here", Pal.Foe));
        if (!string.IsNullOrEmpty(c.WorstCls))
        {
            string nm = string.IsNullOrEmpty(c.WorstName) ? Codex.NameFor(c.WorstCls) : c.WorstName;
            lines.Add((nm == c.WorstCls || c.WorstCls == "ELITE" && !string.IsNullOrEmpty(c.WorstName) ? $"worst gun: {nm}" : $"worst gun: {nm} — {c.WorstCls}", Pal.TxtDim));
        }
        if (c.Watched)
            lines.Add((here ? "OVERWATCH LANE — you are standing in a reaction lane"
                            : "OVERWATCH LANE — entering draws a reaction", Pal.Suspect));
        // C4 — what the GROUND under this tile does. Same rule as the cover line above: only the
        // EXCEPTIONAL state earns a row, so a plain floor tile still says nothing.
        switch (g.Grid.GroundAt(tx, ty))
        {
            case GroundKind.Undergrowth:
                lines.Add(($"UNDERGROWTH — low cover from every angle past {Terrain.FoliageMinDist} tiles", Pal.Good)); break;
            case GroundKind.Ice:
                lines.Add(("SLICK ICE — crossing the drift costs half a step", Pal.Good)); break;
            case GroundKind.Vent:
                bool fireproof = Combat.HasRunBoon(Boon.Pyromaniacs);
                lines.Add((here ? $"THERMAL VENT — {(fireproof ? "" : "you are burning; ")}nothing sees across this tile"
                                : $"THERMAL VENT — blocks sight; {(fireproof ? $"stepping on it costs {Unit.BurnDamage} HP" : "standing here sets you alight")}", Pal.Foe)); break;
            // P16. The RIFT line names the ABSENCES as well as the block, because the absences are
            // the surprising half: every other impassable thing on this board also stops a bullet.
            case GroundKind.Rift:
                lines.Add(("RIFT — nothing crosses; fire and sight cross freely, and it gives no cover", Pal.Foe)); break;
            case GroundKind.Sand:
                lines.Add((here ? "SOFT SAND — leaving costs nothing; entering sand costs half a step more"
                                : "SOFT SAND — a step onto sand costs half a step more", Pal.Suspect)); break;
        }

        const int pad = 11, lh = 16;
        // C5 REVIEW FIX: the THREAT CARD measured and painted through raylib directly — the card
        // that answers "what happens to me if I stand HERE?" was the one card that never grew with
        // the text-size setting, and the one card FITTEST's ink probe could not see.
        int w = (int)Cfg.Measure(title, 14, 1f).X;
        foreach (var (t, _) in lines) w = Math.Max(w, (int)Cfg.Measure(t, 12, 1f).X);
        w += pad * 2;
        int h = 26 + lines.Count * lh + 7;

        var spot = CardByPointer(g, w, h);
        int x = (int)spot.X, y = (int)spot.Y;
        var box = new Rectangle(x, y, w, h);
        Cards.Add(box);
        Raylib.DrawRectangleRounded(box, 0.12f, 8, Pal.RGBA(10, 14, 19, 248));
        Raylib.DrawRectangleLinesEx(box, 1.4f, Raylib.Fade(accent, 0.85f));
        Cfg.Text(title, new Vector2(x + pad, y + 8), 14, 1f, accent);
        int ly = y + 26;
        foreach (var (t, col) in lines) { Cfg.Text(t, new Vector2(x + pad, ly), 12, 1f, col); ly += lh; }

        // the SAME danger-meter glyph the board draws, echoed on the title row — the player learns
        // the board's vocabulary straight off the card, with no legend screen.
        for (int i = 0; i < c.Tier; i++)
        {
            float hgt = 4f + i * 3.2f;
            Raylib.DrawRectangleRec(new Rectangle(x + w - pad - (c.Tier - i) * 4.6f, y + 20 - hgt, 3f, hgt), accent);
        }
    }

    // ---------------- turn banner sweep ----------------
    public static bool BannerWraps = true;                      // the restore switch
    public static Rectangle BannerBox { get; private set; }     // where the last one lay (harness read)
    static void DrawBanner(Game g)
    {
        if (g.BannerTimer <= 0) return;
        float a = Util.Clamp(g.BannerTimer / 0.5f, 0f, 1f);
        if (g.BannerTimer > g.BannerMax - 0.3f) a = Util.Clamp((g.BannerMax - g.BannerTimer) / 0.3f, 0f, 1f);
        Color c = g.BannerEnemy ? Pal.Foe : Pal.Friend;
        // A strip under the top bar and not a band across the fight: the turn changing is news, but
        // what it is about is on the board.
        const int fs = 24;
        bool hasSub = !string.IsNullOrEmpty(g.BannerSub);     // NEW CONTACT's behaviour clause
        var tm = Cfg.Measure(g.BannerText, fs, 1f);
        // The line under it stays between the roster and the section: a whole kind's card ran over both, from edge to edge.
        int room = BannerWraps ? Cfg.ScreenW - 2 * 200 - 56 : Cfg.ScreenW - 80, subFs = hasSub ? FitSize(g.BannerSub, 14, BannerWraps ? 14 : 10, room) : 14;
        var subs = hasSub ? WrapText(g.BannerSub, subFs, room) : new();
        var sm = hasSub ? new Vector2(subs.Max(l => Cfg.Measure(l, subFs, 1f).X), Cfg.Measure(g.BannerSub, subFs, 1f).Y + (subs.Count - 1) * (subFs + 4)) : Vector2.Zero;
        float w = MathF.Max(260f, MathF.Max(tm.X, sm.X) + 56f), h = tm.Y + 16f + (hasSub ? sm.Y + 4f : 0f);
        float x = MathF.Round((Cfg.ScreenW - w) * 0.5f), y = MathF.Round(MathF.Max(Cfg.HudTopInset + 12f, _marchNoteEnd > 0f ? _marchNoteEnd + 16f : 0f) - (1f - a) * 10f);      // under the march's note, which stays
        Cards.Add(BannerBox = new Rectangle(x, y, w, h));
        Raylib.DrawRectangleRec(new Rectangle(x, y, w, h), Raylib.Fade(Pal.RGBA(8, 12, 17), a * 0.92f));
        Raylib.DrawRectangleRec(new Rectangle(x, y + h - 2f, w, 2f), Raylib.Fade(c, a));
        Raylib.DrawRectangleRec(new Rectangle(x, y, 4f, h), Raylib.Fade(c, a));
        Raylib.DrawRectangleRec(new Rectangle(x + w - 4f, y, 4f, h), Raylib.Fade(c, a));
        Cfg.Text(g.BannerText, new Vector2(MathF.Round((Cfg.ScreenW - tm.X) * 0.5f), y + 8f), fs, 1f, Raylib.Fade(c, a));
        for (int i = 0; i < subs.Count; i++) Cfg.Text(subs[i], new Vector2(MathF.Round((Cfg.ScreenW - Cfg.Measure(subs[i], subFs, 1f).X) * 0.5f), y + 10f + tm.Y + i * (subFs + 4)), subFs, 1f, Raylib.Fade(Pal.Txt, a * 0.92f));
    }

    // ---------------- overlays ----------------
    static void DrawOverlays(Game g)
    {
        if (g.Phase == Phase.Intro)
        {
            DrawIntro(g);
            DrawActRow(g);
            _supportHover = default; DrawHeatSelector(g);
            if (_supportHover is { tier: > 0 } s) DrawHoverCard("FIELD SUPPORT", $"You have lost {(s.tier == 1 ? "a run" : $"{s.tier} runs or more in a row")}: {Game.SupportSays(s.tier)}.", s.chip.X, s.chip.Y + s.chip.Height + 6, Pal.Good);
        }
        else if (g.Phase == Phase.Barracks)
            DrawBarracks(g);
        else if (g.Phase == Phase.Win)
            DrawEndScreen(g, true);
        else if (g.Phase == Phase.Lose)
            DrawEndScreen(g, false);
        else if (g.Phase == Phase.Draft)
            DrawDraft(g);
        else if (g.Phase == Phase.WarRoom)
            DrawWarRoom(g);
        else if (g.Phase == Phase.Codex)
            DrawCodex(g);
        else if (g.Phase == Phase.SkirmishSetup)
            DrawSkirmishSetup(g);
        else if (g.Phase == Phase.AudioCheck)
            DrawAudition(g);   // A3: the cue/mix audition screen
    }

    // ============================================================================
    //  TITLE / INTRO  — an animated geometric title screen (replaces the flat card).
    //  A drifting tactical grid + a horizontal scanning "sightline" sweep + slow
    //  parallax reticle motifs behind a stylized SIGHTLINE wordmark, with the rules
    //  set as an elegant left-railed briefing. All motion is driven by GetTime() so
    //  a fixed screenshot frame is reproducible (content may differ frame-to-frame,
    //  which is fine + intended); no per-frame RNG.
    // ============================================================================
    // ── THE FRONT DOOR: the intro's doors as DATA ────────────────────────────────────────────
    /// Every plate on the main menu: its id (the dispatch id in Game.IntroKeys, plus "deploy" for
    /// the primary verb, which is dispatched on Enter above that table), the label painted on the
    /// plate, and the caption the shared slot shows while the plate is hovered. DrawIntro paints
    /// FROM this table and SIGHTLINE_KEYTABLE prints the README's main-menu rows from it, so the
    /// plate, its chip, the key the dispatch reads and the controls table cannot drift apart.
    public static readonly (string Id, string Label, string Caption)[] IntroDoors =
    {
        ("deploy",   "DEPLOY SQUAD", $"NEW CAMPAIGN - draft a squad, pick a doctrine, survive {Run.MaxMissions} operations"),
        ("continue", "CONTINUE RUN", "CONTINUE - resume your saved campaign run"),
        ("training", "TRAINING OP",  "TRAINING OP - a short live-fire drill; nothing is saved, restart it any time"),
        ("endless",  "LAST STAND",   "LAST STAND - endless horde survival; how many waves can you hold?"),
        ("warroom",  "WAR ROOM",     "WAR ROOM - spend salvage on unlocks; achievements + hall of fame"),
        ("codex",    "FIELD MANUAL", "FIELD MANUAL - every enemy, class and rule in one reference"),
        ("skirmish", "SKIRMISH",     "SKIRMISH - one custom fight; pick the objective, the opposition and the heat"),
        ("daily",    "DAILY",        "DAILY - today's seeded run, one attempt, ranked by turns"),
        ("audio",    "AUDIO CHECK",  "AUDIO CHECK - hear every cue, sweep the music, move the mix; measured numbers beside each"),
        ("settings", "SETTINGS",     "SETTINGS - text size, colourblind palette, brightness, gamma, animation speed, the mix"),
        ("quit",     "QUIT",         "QUIT - close the game; a campaign in progress resumes from its last save"),
    };
    public static string IntroDoorLabel(string id) { foreach (var d in IntroDoors) if (d.Id == id) return d.Label; return id; }
    public static string IntroDoorCaption(string id) { foreach (var d in IntroDoors) if (d.Id == id) return d.Caption; return ""; }
    /// The caption's colour follows the plate's semantic role: the danger mode is Foe, the on-ramp
    /// is Good, the two benches are Accent, everything else is the quiet TxtDim.
    static Color IntroDoorColor(string id) => id switch
    {
        "endless" => Pal.Foe, "training" => Pal.Good, "audio" => Pal.Accent, "settings" => Pal.Accent, _ => Pal.TxtDim,
    };
    /// The key chip a door carries, as the plate paints it. DEPLOY SQUAD is dispatched on Enter
    /// (Game.HandleOverlayClick, above the IntroKeys table); every other door reads Game.IntroKeys.
    public static string IntroDoorKey(string id) => id == "deploy" ? KeyName(KeyboardKey.Enter) : KeyName(Game.IntroKey(id));
    /// A key as the chrome names it. Letters are themselves; the few named keys get the word.
    public static string KeyName(KeyboardKey k) => k switch
    {
        KeyboardKey.Enter => "ENTER", KeyboardKey.Escape => "Esc", KeyboardKey.Space => "SPACE",
        KeyboardKey.Tab => "TAB", KeyboardKey.Null => null, _ => k.ToString().ToUpperInvariant(),
    };

    /// THE FRONT DOOR: a door drawn WITHOUT a key hint, counted. SETTINGSTEST's front-door leg
    /// asserts the count does not move across a frame of the intro, so a plate can never again ship
    /// with its key unlabelled while the dispatch reads it (DEPLOY SQUAD did, for every wave since
    /// the doors were built: nine chips on the screen and none on the primary verb).
    public static int IntroNullHintDraws;
    static bool _introDrawing;
    /// The DIFFICULTY card's rect, published each intro frame for the caption-fit assertion.
    const int HeatCardW = 320, HeatCardGap = 40;
    public static Rectangle HeatCard;

    /// The resting caption on a COLD profile — no drill seen, no save, no LAST STAND best. The
    /// one always-visible line of guidance on the menu used to name the danger mode; on a fresh
    /// profile it now points at the on-ramp. Returns once TrainingSeen, a save, or a best wave.
    public const string ColdNudge = "NEW HERE? TRAINING OP [N] teaches the verbs in a few minutes - nothing is saved";
    public static bool IntroCold(Game g) => !Display.TrainingSeen && g.ActsOpen == 1 && !SaveGame.Exists && g.EndlessBestWave == 0;

    /// The DIFFICULTY card's second row: how the NEXT rung is earned, or null when "MAX UNLOCKED: n"
    /// is the more useful fact (dialled below an earned ceiling, or at the ceiling itself). Stated
    /// because Game.UnlockHeatOnWin's rule — win AT the cap to raise it, and RECRUIT never raises
    /// it — was written nowhere a player could read. Rung 0 shares the row with "< RECRUIT", so it
    /// gets the short form; the card is 320 px and the row must fit at 120% text size.
    public static string HeatUnlockRule(int level, int unlocked)
    {
        if (unlocked >= Sightline.Heat.Max) return null;
        if (level < unlocked && unlocked > 0) return null;
        return level == 0 ? $"A WIN UNLOCKS HEAT {unlocked + 1}"
                          : $"WIN AT HEAT {unlocked} TO UNLOCK HEAT {unlocked + 1}";
    }

    static (int tier, Rectangle chip) _supportHover;
    static void DrawIntro(Game g)
    {
        _introDrawing = true;
        try { DrawIntroBody(g); }
        finally { _introDrawing = false; }
    }

    static void DrawIntroBody(Game g)
    {
        float t = (float)Now();   // backdrop drawn by DrawBackdropLayer (bloom-source pass)

        int W = Cfg.ScreenW, H = Cfg.ScreenH;

        // ---- wordmark ----
        // A large letter-spaced SIGHTLINE with a crosshair "I"-tick motif, a soft glow,
        // and a scan line sweeping vertically through the glyphs.
        float titleIn = PanelAnim("introTitle", 0.5f);
        int tfs = 92;
        string word = "SIGHTLINE";
        float spacing = 6f;
        Vector2 wm = Cfg.TitleMeasure(word, tfs, spacing);
        float wx = W / 2f - wm.X / 2f;
        float wy = 150f - (1f - Util.EaseOutBack(titleIn)) * 26f;   // settle down + slight overshoot
        // soft glow halo (a few offset dim copies)
        Color glow = Raylib.Fade(Pal.Friend, 0.12f * titleIn);
        for (int i = 1; i <= 3; i++)
            Cfg.TitleText(word, new Vector2(wx, wy - i), tfs, spacing, glow);
        // a subtle vertical accent gradient over the wordmark via a clipped scan band
        Cfg.TitleText(word, new Vector2(wx, wy), tfs, spacing, Raylib.Fade(Pal.Txt, titleIn));
        // scan line passing down through the wordmark (loops every ~3.5s)
        float scanT = (t * 0.30f) % 1f;
        float scanY = wy + scanT * tfs;
        Raylib.DrawRectangleGradientH((int)wx - 10, (int)scanY, (int)wm.X + 20, 2,
            Raylib.Fade(Pal.Friend, 0f), Raylib.Fade(Pal.Friend, 0.5f * titleIn));
        Raylib.DrawRectangleGradientH((int)(wx + wm.X / 2), (int)scanY, (int)(wm.X / 2) + 10, 2,
            Raylib.Fade(Pal.Friend, 0.5f * titleIn), Raylib.Fade(Pal.Friend, 0f));
        // bracket ticks framing the wordmark (target-reticle motif)
        float bo = 18f + 6f * MathF.Sin(t * 1.6f);   // breathing offset
        DrawCornerBrackets(new Rectangle(wx - bo, wy + 6, wm.X + bo * 2, tfs - 4), Raylib.Fade(Pal.Friend, 0.55f * titleIn), 16f);

        // subtitle
        float subIn = PanelAnim("introSub", 0.4f, 0.18f);
        string sub = "TURN-BASED SQUAD TACTICS";
        int sfs = 18;
        Vector2 sm = Cfg.Measure(sub, sfs, 3f);
        Cfg.Text(sub, new Vector2(W / 2f - sm.X / 2f, wy + tfs + 8), sfs, 3f,
            Raylib.Fade(Pal.TxtDim, subIn));
        // thin divider under the subtitle that wipes outward
        float divW = (sm.X + 80) * Util.EaseOutQuad(subIn);
        Raylib.DrawRectangle((int)(W / 2f - divW / 2f), (int)(wy + tfs + 36), (int)divW, 1, Raylib.Fade(Pal.Friend, 0.4f * subIn));

        // ---- the pitch, in ONE line ----
        // RESONANCE T1: this was a SIX-bullet rules wall (actions, cover, flanking, high ground,
        // abilities, promotions) — the exact artefact DESIGN.md 3.G says not to ship: a manual in
        // front of a player who has not taken a turn yet. The rules are now TAUGHT (TRAINING OP,
        // the mission-1 lesson strip, the just-in-time field tips) and REFERENCED (FIELD MANUAL);
        // the intro's job is to say what the game is and get out of the way.
        // Kept SHORT on purpose: the HEAT/ASCENSION panel occupies the right ~28% of this row, so a
        // long centred line runs under it.
        string pitch = $"One squad. {Run.MaxMissions} escalating missions. They carry it all.";
        int ry0 = (int)(wy + tfs + 70);
        float railIn = PanelAnim("introRail", 0.5f, 0.25f);
        {
            // T1's single pitch line, routed through V1's UI atlas helpers (Cfg.Text/Cfg.Measure)
            // so 15px copy is baked from the 20px atlas, not downscaled from the 64px display one.
            float a = Util.EaseOutQuad(railIn);
            int pfs = 15;
            Vector2 pm = Cfg.Measure(pitch, pfs, 1f);
            while (pfs > 11 && W / 2f + pm.X / 2f + 32 > Cfg.ScreenW - HeatCardW - HeatCardGap) pm = Cfg.Measure(pitch, --pfs, 1f);       // the difficulty card begins there
            int px = (int)(W / 2f - pm.X / 2f);
            int py = ry0 + (int)((1f - a) * 8f);
            // the rail motif survives as two small diamond end-caps bracketing the line
            Raylib.DrawRectanglePro(new Rectangle(px - 18, py + 8, 6, 6), new Vector2(3, 3), 45f, Raylib.Fade(Pal.Friend, a));
            Raylib.DrawRectanglePro(new Rectangle(px + (int)pm.X + 18, py + 8, 6, 6), new Vector2(3, 3), 45f, Raylib.Fade(Pal.Friend, a));
            Cfg.Text(pitch, new Vector2(px, py), pfs, 1f, Raylib.Fade(Pal.Txt, 0.92f * a));
        }

        // ---- buttons ----
        // W12 coherent hierarchy: the CAMPAIGN verbs (CONTINUE/DEPLOY) are the only filled
        // Pal.Friend primaries; LAST STAND keeps the sole Foe-red plate (danger mode); the four
        // utility modes sit in a neutral-outline 2x2 grid of EQUAL width. One shared CAPTION SLOT
        // (the old LAST STAND blurb line) explains whichever button the mouse is over.
        var introMouse = Mouse();
        float btnIn = PanelAnim("introBtns", 0.3f, 0.55f);
        int by = ry0 + 46;
        by += (int)((1f - Util.EaseOutQuad(btnIn)) * 14f);
        string btn = IntroDoorLabel("deploy");
        string secondBtn = SaveGame.Exists ? (Acts.Tag(SaveGame.ResumeAct) is { } act ? $"CONTINUE {act}" : IntroDoorLabel("continue")) : null;
        if (secondBtn != null)
        {
            // THE FRONT DOOR: 240 wide (was 220). "[ENTER]" is the widest chip on the screen, and
            // beside a 12-character label at 120% text size a 220 plate had no row for both.
            int bw = 240, gap = 22;
            OverlayBtn2 = new Rectangle(W / 2 - bw - gap / 2, by, bw, 50);
            OverlayBtn  = new Rectangle(W / 2 + gap / 2, by, bw, 50);
            DrawOverlayButton(OverlayBtn2, secondBtn, Pal.Friend, IntroDoorKey("continue"), btnIn, SaveGame.ResumeLine);   // "MISSION 5, TURN 7"
            DrawOverlayButton(OverlayBtn, btn, Pal.Friend, IntroDoorKey("deploy"), btnIn);
        }
        else
        {
            OverlayBtn = new Rectangle(W / 2 - 130, by, 260, 50);
            OverlayBtn2 = new Rectangle(0, 0, 0, 0);
            DrawOverlayButton(OverlayBtn, btn, Pal.Friend, IntroDoorKey("deploy"), btnIn);
        }

        // PROGRAM HORIZON W2: LAST STAND (endless horde survival) — the danger mode keeps the
        // screen's ONLY red plate, with a persisted BEST WAVE label so the run has a target to beat.
        // RESONANCE T1: TRAINING OP — the scripted drill. It sits directly under the campaign
        // verbs (it is the on-ramp TO them, not a side mode) and is ALWAYS here, so a returning
        // player can re-run the drill forever. On a profile that has never finished it, it takes
        // the Good/green plate as a first-run invitation; afterwards it recedes to a ghost outline.
        float trIn = PanelAnim("introTraining", 0.3f, 0.58f);
        int trBy = by + 62;
        OverlayBtn8 = new Rectangle(W / 2 - 130, trBy, 260, 44);
        if (!Display.TrainingSeen) DrawOverlayButton(OverlayBtn8, IntroDoorLabel("training"), Pal.Good, IntroDoorKey("training"), trIn);
        else                       DrawGhostButton(OverlayBtn8, IntroDoorLabel("training"), IntroDoorKey("training"), trIn);

        if (IntroCold(g)) { const string first = "NEW HERE? START WITH THIS >"; Cfg.Text(first, new Vector2(OverlayBtn8.X - 14 - Cfg.Measure(first, 13, 1f).X, trBy + 15), 13, 1f, Raylib.Fade(Pal.Good, trIn)); }

        float lsIn = PanelAnim("introLastStand", 0.3f, 0.62f);
        int lsBy = trBy + 56;
        OverlayBtn3 = new Rectangle(W / 2 - 130, lsBy, 260, 44);
        DrawOverlayButton(OverlayBtn3, IntroDoorLabel("endless"), Pal.Foe, IntroDoorKey("endless"), lsIn);

        // 2x2 utility grid: WAR ROOM / FIELD MANUAL / SKIRMISH / DAILY — same width, same
        // neutral outline (no semantic fill: none of these is a danger or a primary verb).
        float wrIn = PanelAnim("introWarRoom", 0.3f, 0.68f);
        float cxIn = PanelAnim("introCodex", 0.3f, 0.72f);
        float smIn = PanelAnim("introSkirmish", 0.3f, 0.76f);
        // THE FRONT DOOR: 188 wide (was 172) — FIELD MANUAL's 12 characters at 120% plus its [K]
        // chip need ~180 px of row, measured by SETTINGSTEST's front-door leg, which now fails
        // the moment a chip is painted into its label at any shipped text size.
        int miniW = 188, miniGap = 12;
        int wrBy = lsBy + 74;
        OverlayBtn4 = new Rectangle(W / 2 - miniW - miniGap / 2, wrBy, miniW, 40);
        DrawGhostButton(OverlayBtn4, IntroDoorLabel("warroom"), IntroDoorKey("warroom"), wrIn);
        OverlayBtn5 = new Rectangle(W / 2 + miniGap / 2, wrBy, miniW, 40);
        DrawGhostButton(OverlayBtn5, IntroDoorLabel("codex"), IntroDoorKey("codex"), cxIn);
        int smBy = wrBy + 48;
        OverlayBtn6 = new Rectangle(W / 2 - miniW - miniGap / 2, smBy, miniW, 40);
        DrawGhostButton(OverlayBtn6, IntroDoorLabel("skirmish"), IntroDoorKey("skirmish"), smIn);
        OverlayBtn7 = new Rectangle(W / 2 + miniGap / 2, smBy, miniW, 40);
        DrawGhostButton(OverlayBtn7, IntroDoorLabel("daily"), IntroDoorKey("daily"), smIn);
        // RESONANCE A3: AUDIO CHECK — a third utility row. It is a tuning bench rather than a
        // mode, so it takes the same neutral outline.
        // SETTINGS EVERYWHERE: SETTINGS pairs with it — the two benches share the row (the
        // settings card was reachable ONLY from a fight before this door existed; ROADMAP "Left
        // open by C5"). Key [O]: derived free by grep before binding (I J O Z were free; now I J Z).
        float acIn = PanelAnim("introAudio", 0.3f, 0.80f);
        int acBy = smBy + 48;
        OverlayBtn9 = new Rectangle(W / 2 - miniW - miniGap / 2, acBy, miniW, 40);
        DrawGhostButton(OverlayBtn9, IntroDoorLabel("audio"), IntroDoorKey("audio"), acIn);
        IntroSettingsBtn = new Rectangle(W / 2 + miniGap / 2, acBy, miniW, 40);
        DrawGhostButton(IntroSettingsBtn, IntroDoorLabel("settings"), IntroDoorKey("settings"), acIn);
        // W5 THE DOORS: the front door swings both ways. Same neutral outline as the utility grid —
        // leaving is not a mode, and it is certainly not a danger. It takes the last row alone, at
        // the grid's full width: the exit reads as the exit, after everything the menu offers.
        float qIn = PanelAnim("introQuit", 0.3f, 0.84f);
        int qBy = acBy + 48;
        IntroQuitBtn = new Rectangle(W / 2 - miniW - miniGap / 2, qBy, miniW * 2 + miniGap, 40);
        DrawGhostButton(IntroQuitBtn, IntroDoorLabel("quit"), IntroDoorKey("quit"), qIn);

        // ---- shared caption slot (between LAST STAND and the grid) ----
        // Hovering ANY mode button explains it here; at rest it carries LAST STAND's best-wave
        // target (the line's historical job), so the slot is never empty chrome.
        int bestWave = g.EndlessBestWave;
        string caption; Color capCol = Pal.TxtDim;
        if (Raylib.CheckCollisionPointRec(introMouse, OverlayBtn))
            caption = $"NEW CAMPAIGN - draft a squad, pick a doctrine, survive {Run.MaxMissions} operations";
        else if (secondBtn != null && Raylib.CheckCollisionPointRec(introMouse, OverlayBtn2))
            caption = "CONTINUE - resume your saved campaign run";
        else if (Raylib.CheckCollisionPointRec(introMouse, OverlayBtn3))
        { caption = "LAST STAND - endless horde survival; how many waves can you hold?"; capCol = Pal.Foe; }
        else if (Raylib.CheckCollisionPointRec(introMouse, OverlayBtn4))
            caption = "WAR ROOM - spend salvage on unlocks; achievements + hall of fame";
        else if (Raylib.CheckCollisionPointRec(introMouse, OverlayBtn5))
            caption = "FIELD MANUAL - every enemy, class and rule in one reference";
        else if (Raylib.CheckCollisionPointRec(introMouse, OverlayBtn6))
            caption = "SKIRMISH - one custom fight; pick the objective, the opposition and the heat";
        else if (Raylib.CheckCollisionPointRec(introMouse, OverlayBtn7))
            caption = $"DAILY - today's seeded run against the {g.TodayDailyForceName}, one attempt, ranked by turns";   // THE MODES GET THE BESTIARY: the day's force, named before the attempt
        else if (Raylib.CheckCollisionPointRec(introMouse, OverlayBtn8))
        { caption = "TRAINING OP - a short live-fire drill; nothing is saved, restart it any time"; capCol = Pal.Good; }
        else if (Raylib.CheckCollisionPointRec(introMouse, OverlayBtn9))
        { caption = "AUDIO CHECK - hear every cue, sweep the music, move the mix; measured numbers beside each"; capCol = Pal.Accent; }
        else if (Raylib.CheckCollisionPointRec(introMouse, IntroSettingsBtn))
        { caption = "SETTINGS - text size, colourblind palette, brightness, gamma, animation speed, the mix"; capCol = Pal.Accent; }
        else if (Raylib.CheckCollisionPointRec(introMouse, IntroQuitBtn))
        { caption = "QUIT - close the game; a campaign in progress resumes from its last save"; capCol = Pal.TxtDim; }
        else
        {
            caption = bestWave > 0 ? $"LAST STAND BEST: {bestWave} WAVE{(bestWave == 1 ? "" : "S")}" : "ENDLESS HORDE SURVIVAL";
            if (bestWave > 0) capCol = Pal.Foe;
        }

        // THE FRONT DOOR: the hovered door is resolved by the SAME hit-test the click uses
        // (Game.IntroHit — it already skips CONTINUE while no save exists), and its caption and
        // colour come off the IntroDoors table, so the eleven hand-written branches are gone.
        string hoverId = Raylib.CheckCollisionPointRec(introMouse, OverlayBtn) ? "deploy" : g.IntroHit(introMouse);
        if (hoverId != null) { caption = IntroDoorCaption(hoverId); capCol = IntroDoorColor(hoverId); }
        else if (SaveGame.RetiredSaveNotice != null) { caption = SaveGame.RetiredSaveNotice; capCol = Pal.VipGold; }
        else if (bestWave > 0) { caption = $"LAST STAND BEST: {bestWave} WAVE{(bestWave == 1 ? "" : "S")}"; capCol = Pal.Foe; }
        // THE FRONT DOOR: on a COLD profile the one always-visible line of guidance used to name
        // the danger mode ("ENDLESS HORDE SURVIVAL") while TRAINING OP's explanation was hover-only.
        // The nudge points at the on-ramp and says what it costs (nothing); it yields the moment the
        // drill is seen, a save exists or a LAST STAND best is on the books.
        else if (IntroCold(g)) { caption = ColdNudge; capCol = Pal.Good; }
        else caption = "ENDLESS HORDE SURVIVAL";
        Vector2 bwm = Cfg.Measure(caption, 12, 1f);
        Cfg.Text(caption, new Vector2((int)(W / 2f - bwm.X / 2f), lsBy + 50), 12, 1f,
            Raylib.Fade(capCol, 0.9f * Util.EaseOutQuad(Util.Clamp(lsIn, 0f, 1f))));

        // C6: the faint footer stamp, which this comment has called a "version/footer stamp" since
        // it was written while carrying NO VERSION. A bug report could not name a build. It now
        // does, from the assembly (Ship.Version <- <Version> in Sightline.csproj), and the same
        // string appears on the pause card so a player never has to quit to read it. Measured
        // rather than offset by a hand-typed 150px, so it stays centred at every TEXT SIZE.
        Vector2 fm = Cfg.Measure(IntroFooter, 12, 1f);
        Cfg.Text(IntroFooter, new Vector2((int)(W / 2f - fm.X / 2f), H - 30), 12, 1f, Raylib.Fade(Pal.TxtDim, 0.6f));
    }

    // ── W5 THE FIRST HOUR: the ATMOSPHERE half of the overlay screens ─────────────────────────
    /// The animated tactical backdrop (and each screen's colour wash) for whichever full-screen
    /// overlay is up. Split out of the six screen builders so `Display.RenderFrame` can put it in
    /// the BLOOM-SOURCE pass — where a soft full-screen glow belongs — while the screen's PLATES
    /// AND TYPE are painted on top of the bright pass and stay as authored (audit visual-2: the
    /// bloom was flooding a saturated button's own label; TRAINING OP measured 2.19:1 with
    /// post-FX on against 8.67:1 with it off, and 10.76:1 after this split).
    ///
    /// This is the atmosphere/chrome seam, not the screen/HUD seam: everything here is
    /// full-screen, type-free and deliberately soft, so nothing in it can lose contrast to a
    /// blur. Screens with no backdrop of their own (BARRACKS, live play) draw nothing and fall
    /// through to the board underneath, exactly as before.
    ///
    /// EVERY DrawTacticalBackdrop CALL IN THE PROJECT LIVES IN THIS SWITCH. That is an invariant,
    /// not a convention — SIGHTLINE_BACKDROPTEST drives every Phase through the chrome pass and
    /// fails if any screen builder paints a backdrop of its own (which is exactly how AUDIO CHECK
    /// spent this wave punching the board's bloom through its own opaque screen).
    public static void DrawBackdropLayer(Game g)
    {
        float t = (float)Now();
        switch (g.Phase)
        {
            case Phase.Intro:
                DrawTacticalBackdrop(t, Pal.Friend, 0.0f);
                break;
            case Phase.Win:
            case Phase.Lose:
            {
                Color accent = g.Phase == Phase.Win ? Pal.Good : Pal.Foe;
                DrawTacticalBackdrop(t, accent, 0f);
                // an extra colour wash to grade the whole frame toward win-green / lose-red
                Raylib.DrawRectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH,
                                     Raylib.Fade(accent, g.Phase == Phase.Win ? 0.06f : 0.08f));
                break;
            }
            case Phase.SkirmishSetup: DrawTacticalBackdrop(t, Pal.Friend, 0.15f); break;
            case Phase.WarRoom:       DrawTacticalBackdrop(t, Pal.Accent, 0f); break;
            case Phase.Codex:         DrawTacticalBackdrop(t, Pal.Good, 0f); break;
            case Phase.Draft:
                DrawTacticalBackdrop(t, Pal.Friend, 0f);
                Raylib.DrawRectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH, Raylib.Fade(Pal.RGBA(6, 9, 13), 0.82f));
                break;
            // W5-FIX: AudClock, NOT GetTime. The audition screen is deliberately clock-free (see
            // Hud.Audition.cs' header) so its frames are reproducible; reading GetTime here would
            // cost it that, and with it the post-FX-OFF byte-identity that made blocker 1
            // measurable in the first place.
            case Phase.AudioCheck: DrawTacticalBackdrop(g.AudClock, Pal.Accent, 0f); break;
        }
        // W5, and this cost a screenshot to find: the SCRIM SCREENS need their wash in the
        // BLOOM SOURCE too. PAUSE, the tag editor and the whole BARRACKS family dim the live
        // board from the CHROME pass — which now runs AFTER BuildBloom, and the composite ADDS
        // `glow * 1.45` on top of whatever the chrome laid down. So the scrim darkened the board
        // and the board's own glow punched straight back through it: the pause card ended up with
        // the squad's cyan halos blooming over its scrim, which is the exact opposite of what a
        // scrim is for. Laying the same wash here attenuates the bright-pass input, so the glow
        // is gone before the composite can add it back.
        //
        // The board therefore takes the wash TWICE (once here, once in the chrome pass, which
        // still owns dimming the HUD) and reads darker under a modal than it did pre-W5. That is
        // deliberate and it is the better of the two available errors: the card is the focus.
        //
        // W5-FIX (review): ...but ONLY where the justification exists. With post-FX off there is
        // no bright pass to attenuate and nothing to punch back through, so the second wash was
        // pure loss — measured on a pure-board strip under the pause card, 15.44 -> 9.24 luma
        // (−40%) for no benefit at all. Gate it on the composite actually running.
        float scrim = BloomScrimAlpha(g);
        if (scrim > 0f)
            Raylib.DrawRectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH, Raylib.Fade(Pal.RGBA(5, 8, 11), scrim));
    }

    /// The wash the BLOOM-SOURCE pass lays over the live board, so the board's own glow is gone
    /// from the bright pass before the composite can add it back over a modal card. ZERO when the
    /// composite is not running: with post-FX off there is no bright pass to attenuate and the
    /// second wash is pure loss (measured on a pure-board strip under the pause card, 15.44 ->
    /// 9.24 luma, −40%, for no benefit). SIGHTLINE_BACKDROPTEST asserts both halves.
    public static float BloomScrimAlpha(Game g) => BloomScrimAlpha(g, Display.Enabled && Display.PostFX);
    public static float BloomScrimAlpha(Game g, bool compositeRuns) => compositeRuns ? BoardScrimAlpha(g) : 0f;

    /// The alpha of the full-screen wash the CHROME pass is about to lay over the live board.
    /// Screens with an OPAQUE backdrop are handled by DrawBackdropLayer's switch above and are
    /// deliberately absent. BARRACKS covers its whole modal family (REQUISITION / perk / spec /
    /// boon / field event, all drawn inside DrawBarracks at 0.85-0.90) with the lightest of them:
    /// the heavier ones simply get a little more attenuation than they strictly need.
    static float BoardScrimAlpha(Game g)
        => g.Paused ? 0.82f * Util.EaseOutQuad(PanelAnim("pause", 0.13f))
         : g.EditingTag ? 0.70f
         : g.Phase == Phase.Barracks ? 0.85f
         : 0f;

    /// W5-FIX: how many full-screen backdrops have been painted since the counter was last
    /// zeroed. SIGHTLINE_BACKDROPTEST zeroes it, runs one pass, and reads it — the ONLY way to
    /// observe "did this phase paint a backdrop, and from WHICH pass" without a framebuffer read.
    /// Free in the shipped game (one increment per frame at most).
    public static int BackdropPaints;

    /// A reusable animated geometric backdrop: an opaque graded fill, a slow-drifting
    /// perspective-ish grid, a horizontal scanning sightline, drifting reticle rings,
    /// and a few primitive "tracer" streaks. Used by the intro + the win/lose screens
    /// (tinted by `accent`). `warp` (0..1) bends the grid toward the horizon for variety.
    static void DrawTacticalBackdrop(float t, Color accent, float warp)
    {
        BackdropPaints++;   // W5-FIX: the structural gate's only observation point (BACKDROPTEST)
        int W = Cfg.ScreenW, H = Cfg.ScreenH;

        // 1) Opaque vertical graded base so the live board/HUD underneath is hidden.
        Raylib.DrawRectangleGradientV(0, 0, W, H, Pal.RGBA(8, 11, 16), Pal.RGBA(5, 7, 11));
        // a soft radial-ish vignette via two corner darkenings
        Raylib.DrawRectangleGradientV(0, H - 220, W, 220, Pal.RGBA(5, 7, 11, 0), Pal.RGBA(2, 3, 5, 180));

        // 2) Drifting grid. Vertical + horizontal lines scroll slowly; a subtle parallax
        // brightness ripple sweeps across so it reads as alive, not static.
        int cell = 56;
        float driftX = (t * 9f) % cell;
        float driftY = (t * 6f) % cell;
        Color gl = Raylib.Fade(accent, 0.05f);
        for (float x = -driftX; x < W; x += cell)
        {
            // brightness ripple based on horizontal position + time
            float rip = 0.5f + 0.5f * MathF.Sin((x / W) * 6.28318f + t * 0.8f);
            Raylib.DrawLine((int)x, 0, (int)x, H, Raylib.Fade(accent, 0.035f + 0.035f * rip));
        }
        for (float y = -driftY; y < H; y += cell)
            Raylib.DrawLine(0, (int)y, W, (int)y, gl);

        // 3) Scanning sightline: a bright horizontal beam sweeping top->bottom on a slow
        // loop, with a soft falloff above/below and a moving reticle node riding it.
        float sweep = (t * 0.07f) % 1f;
        int sy = (int)(sweep * H);
        Raylib.DrawRectangle(0, sy - 1, W, 2, Raylib.Fade(accent, 0.22f));
        Raylib.DrawRectangleGradientV(0, sy - 60, W, 60, Raylib.Fade(accent, 0f), Raylib.Fade(accent, 0.06f));
        Raylib.DrawRectangleGradientV(0, sy, W, 60, Raylib.Fade(accent, 0.06f), Raylib.Fade(accent, 0f));
        // reticle node sweeping horizontally along the beam (independent phase)
        float nodeX = (0.5f + 0.5f * MathF.Sin(t * 0.5f)) * W;
        Raylib.DrawCircleLines((int)nodeX, sy, 9f, Raylib.Fade(accent, 0.5f));
        Raylib.DrawLine((int)nodeX - 16, sy, (int)nodeX - 11, sy, Raylib.Fade(accent, 0.6f));
        Raylib.DrawLine((int)nodeX + 11, sy, (int)nodeX + 16, sy, Raylib.Fade(accent, 0.6f));

        // 4) Parallax reticle motifs: a few slowly-rotating concentric rings drifting in
        // the background (deterministic from fixed seeds + time — no RNG).
        DrawDriftRing(W * 0.16f, H * 0.30f, 70f, t * 0.20f, accent, 0.10f);
        DrawDriftRing(W * 0.84f, H * 0.66f, 96f, -t * 0.14f, accent, 0.09f);
        DrawDriftRing(W * 0.70f, H * 0.20f, 48f, t * 0.30f, accent, 0.08f);

        // 5) Drifting particle dust (primitive points on deterministic sinusoidal paths).
        for (int i = 0; i < 26; i++)
        {
            float px = (MathF.Sin(i * 12.9898f) * 0.5f + 0.5f) * W;
            float baseY = (MathF.Sin(i * 78.233f) * 0.5f + 0.5f) * H;
            float py = (baseY + t * (8f + (i % 5) * 4f)) % H;     // slow downward drift
            float tw = 0.3f + 0.7f * (0.5f + 0.5f * MathF.Sin(t * 1.7f + i));   // twinkle
            float r = 1f + (i % 3) * 0.6f;
            Raylib.DrawCircleV(new Vector2(px, py), r, Raylib.Fade(accent, 0.10f * tw));
        }

        // 6) A couple of long diagonal "tracer" streaks crossing the field on a loop.
        for (int s = 0; s < 2; s++)
        {
            float phase = (t * 0.13f + s * 0.5f) % 1f;
            float sxp = phase * (W + 400) - 200;
            float syp = H * (0.2f + 0.5f * s) + MathF.Sin(t * 0.6f + s) * 30f;
            Raylib.DrawLineEx(new Vector2(sxp, syp), new Vector2(sxp + 120, syp + 26), 1.5f, Raylib.Fade(accent, 0.10f));
            Raylib.DrawCircleV(new Vector2(sxp + 120, syp + 26), 2f, Raylib.Fade(accent, 0.18f));
        }
    }

    /// A slowly-rotating concentric-ring reticle motif at (cx,cy), used as parallax decor.
    static void DrawDriftRing(float cx, float cy, float rad, float rot, Color c, float alpha)
    {
        Raylib.DrawCircleLines((int)cx, (int)cy, rad, Raylib.Fade(c, alpha));
        Raylib.DrawCircleLines((int)cx, (int)cy, rad * 0.6f, Raylib.Fade(c, alpha * 0.8f));
        // 4 rotating tick marks
        for (int i = 0; i < 4; i++)
        {
            float a = rot + i * MathF.PI / 2f;
            float c0 = MathF.Cos(a), s0 = MathF.Sin(a);
            Raylib.DrawLineEx(new Vector2(cx + c0 * rad, cy + s0 * rad),
                              new Vector2(cx + c0 * (rad + 12), cy + s0 * (rad + 12)), 1.4f, Raylib.Fade(c, alpha * 1.4f));
        }
    }

    /// Draw four L-shaped corner brackets just outside `r` (a target-frame motif).
    static void DrawCornerBrackets(Rectangle r, Color c, float len)
    {
        float x0 = r.X, y0 = r.Y, x1 = r.X + r.Width, y1 = r.Y + r.Height;
        // TL
        Raylib.DrawLineEx(new Vector2(x0, y0), new Vector2(x0 + len, y0), 2f, c);
        Raylib.DrawLineEx(new Vector2(x0, y0), new Vector2(x0, y0 + len), 2f, c);
        // TR
        Raylib.DrawLineEx(new Vector2(x1, y0), new Vector2(x1 - len, y0), 2f, c);
        Raylib.DrawLineEx(new Vector2(x1, y0), new Vector2(x1, y0 + len), 2f, c);
        // BL
        Raylib.DrawLineEx(new Vector2(x0, y1), new Vector2(x0 + len, y1), 2f, c);
        Raylib.DrawLineEx(new Vector2(x0, y1), new Vector2(x0, y1 - len), 2f, c);
        // BR
        Raylib.DrawLineEx(new Vector2(x1, y1), new Vector2(x1 - len, y1), 2f, c);
        Raylib.DrawLineEx(new Vector2(x1, y1), new Vector2(x1, y1 - len), 2f, c);
    }

    // ============================================================================
    //  VICTORY / DEFEAT  — a cinematic end screen with an animated reveal, a held
    //  emphatic title, counting-up stats, and a colour-graded geometric backdrop.
    // ============================================================================
    static void DrawEndScreen(Game g, bool win)
    {
        if (g.Mode == GameMode.Campaign && g.RunState != null) { DrawCampaignEnd(g, win); return; }      // Hud.End.cs
        float t = (float)Now();
        Color accent = win ? Pal.Good : Pal.Foe;
        // backdrop + win/lose colour wash drawn by DrawBackdropLayer (post-FX pass)

        int W = Cfg.ScreenW;
        var run = g.RunState;

        // ---- in-card victory confetti (win only) — a tasteful drifting fountain that reads
        //      as celebration behind the title; deterministic per index (no state), low alpha.
        if (win) DrawCardConfetti(t);

        // ---- big held title ----
        float titleIn = PanelAnim("endTitle", 0.6f);
        string title = win ? "VICTORY"
                           : (string.IsNullOrEmpty(g.LoseTitle) ? "RUN OVER" : g.LoseTitle);
        int tfs = 92;
        Vector2 tm = Cfg.TitleMeasure(title, tfs, 4f);
        float tx = W / 2f - tm.X / 2f;
        float ty = 64f - (1f - Util.EaseOutBack(Util.Clamp(titleIn, 0f, 1f))) * 30f;
        // emphatic glow that pulses (a held, "earned" feel)
        float pulse = 0.5f + 0.5f * MathF.Sin(t * 2.2f);
        for (int i = 1; i <= 4; i++)
            Cfg.TitleText(title, new Vector2(tx, ty - i), tfs, 4f, Raylib.Fade(accent, (0.10f + 0.05f * pulse) * titleIn));
        Cfg.TitleText(title, new Vector2(tx, ty), tfs, 4f, Raylib.Fade(win ? Pal.Txt : Pal.Foe, titleIn));
        DrawCornerBrackets(new Rectangle(tx - 24, ty + 8, tm.X + 48, tfs - 10), Raylib.Fade(accent, 0.5f * titleIn), 20f);

        // ---- subtitle / reason ----
        float subIn = PanelAnim("endSub", 0.4f, 0.2f);
        int mission = run?.Mission ?? 1;
        string sub;
        if (g.Mode == GameMode.Endless)
        {
            // PROGRAM HORIZON W2: LAST STAND end card — waves survived + the persisted best.
            int best = g.EndlessBestWave;
            sub = $"SURVIVED {g.Wave} WAVE{(g.Wave == 1 ? "" : "S")}"
                + (best > 0 ? $"   ·   BEST {best}" : "");
        }
        else if (g.Mode == GameMode.Skirmish)
        {
            // PROGRAM HORIZON W4: SKIRMISH/DAILY end card — the single-mission result + (daily) the best.
            string label = g.DailyMode ? $"DAILY {g.DailyStamp}" : "SKIRMISH";
            if (win)
            {
                sub = $"{label} — {Game.SkirmishObjectiveLabel(g.Objective)} cleared in {g.Turn} turn{(g.Turn == 1 ? "" : "s")}";
                if (g.DailyMode && g.DailyBest > 0) sub += $"   ·   BEST {g.DailyBest}";
            }
            else sub = string.IsNullOrEmpty(g.LoseReason) ? $"{label} failed." : $"{label} — {g.LoseReason}";
        }
        else if (g.Mode == GameMode.Training)
            // T1: the drill's end card never talks about a campaign it did not touch.
            sub = win
                ? $"Drill complete in {g.Turn} turn{(g.Turn == 1 ? "" : "s")}. Nothing was saved - now deploy for real."
                : (string.IsNullOrEmpty(g.LoseReason) ? "Drill ended." : g.LoseReason);
        else
        {
            sub = win
                ? $"All {Run.MaxMissions} missions cleared. The squad stands victorious."
                : (string.IsNullOrEmpty(g.LoseReason) ? $"The squad fell on mission {mission}." : g.LoseReason);
            if (Acts.Tag(g.Act) is { } act) sub = $"{act}   ·   {sub}";
        }
        Vector2 sm = Cfg.Measure(sub, 16, 1f);
        Cfg.Text(sub, new Vector2(W / 2f - sm.X / 2f, ty + tfs + 2), 16, 1f, Raylib.Fade(Pal.TxtDim, subIn));

        // W11 HONEST LOSSES — name the run-killer: the archetype with the most soldier kills this
        // run (Game.DeathsByClass, bumped in KillUnit) plus the bestiary's counterplay clause, so a
        // loss teaches the counter instead of just stinging. Silent when nothing died to a known
        // archetype ("?" buckets DoT/environment/friendly). The blocks below shift down to make room.
        int causeShift = 0;
        if (!win)
        {
            string topCls = null; int topN = 0;
            foreach (var kv in g.DeathsByClass)
                if (kv.Key != "?" && (kv.Value > topN ||
                    (kv.Value == topN && topCls != null && string.CompareOrdinal(kv.Key, topCls) < 0)))
                { topCls = kv.Key; topN = kv.Value; }
            if (topCls != null && topN > 0)
            {
                string head = $"CAUSE OF DEATH: {Codex.CalledClass(topCls)} x{topN}";
                string tip = Codex.TipFor(topCls);
                string tail = string.IsNullOrEmpty(tip) ? "" : $" — {tip}";
                float hw2 = Cfg.Measure(head, 14, 1f).X;
                float tw2 = tail.Length > 0 ? Cfg.Measure(tail, 14, 1f).X : 0;
                float cx0 = W / 2f - (hw2 + tw2) / 2f;
                float cy0 = ty + tfs + 24;
                Cfg.Text(head, new Vector2((int)cx0, (int)cy0), 14, 1f, Raylib.Fade(Pal.Foe, subIn));
                if (tail.Length > 0)
                    Cfg.Text(tail, new Vector2((int)(cx0 + hw2), (int)cy0), 14, 1f, Raylib.Fade(Pal.Txt, 0.85f * subIn));
                causeShift = 24;
            }
        }

        // FUL-12 SIGNPOSTS — the meta payoff, read from FIELDS (AwardMetaRunEnd/UnlockHeatOnWin),
        // never re-parsed out of Report strings. All-zero under the harness/autoplay (NoPersist
        // keeps the award path dark), so plain end-card shots are unchanged. HEAT UNLOCKED leads
        // (the ladder opening is the headline), then one gold line per fresh achievement.
        {
            float metaY = ty + tfs + 24 + causeShift;
            if (g.EndHeatUnlocked > 0)
            {
                string hl = $"HEAT {g.EndHeatUnlocked} UNLOCKED{(g.Act > 1 ? $" IN {Acts.Tag(g.Act)}" : "")} — a harder ladder rung is open";
                float hw3 = Cfg.Measure(hl, 15, 1f).X;
                Cfg.Text(hl, new Vector2((int)(W / 2f - hw3 / 2f), (int)metaY), 15, 1f, Raylib.Fade(Pal.Foe, subIn));
                metaY += 21; causeShift += 21;
            }
            int shownAch = 0;
            foreach (var name in g.EndAchievements)
            {
                if (shownAch++ >= 3) break;   // cap: a monster run-end can't push the dossier off-screen
                string al = $"ACHIEVEMENT — {name}  (+{MetaProg.AchievementSalvage} SALVAGE)";
                float aw2 = Cfg.Measure(al, 13, 1f).X;
                Cfg.Text(al, new Vector2((int)(W / 2f - aw2 / 2f), (int)metaY), 13, 1f, Raylib.Fade(Pal.VipGold, subIn));
                metaY += 19; causeShift += 19;
            }
        }

        // ---- counting-up stat slabs (missions / intel / kills / heat) ----
        int totalKills = 0;
        if (run?.Squad != null) foreach (var u in run.Squad) if (u.Alive) totalKills += u.Kills;     // who fell is counted below, and stays in the squad where no debrief follows
        if (run?.Memorial != null) foreach (var f in run.Memorial) totalKills += f.Kills;   // count the fallen's lifetime kills too
        int missionsShown = win ? Run.MaxMissions : Math.Max(0, mission - 1);

        // `over` (W5): an optional literal to print INSTEAD of the counted number — the difficulty
        // slab needs a word at the RECRUIT rung, because counting up to "-1" would read as a
        // penalty rather than as the name of the setting the run was played on.
        // P1 — TWO ACCENTS, NOT FIVE. The slab row used to be a rainbow (green / cyan / blue /
        // red / gold), and DIFFICULTY-in-red read as a WARNING when a high heat is the single
        // most impressive number on the card. Every slab is now neutral chrome; exactly ONE
        // carries the card's accent (the headline: how far the run got). The difficulty slab
        // shows its rung as a row of PIPS instead of a colour, which is what makes it read as
        // an achievement — and, being shape, it survives SIGHTLINE_CB=1 unchanged.
        Color neutral = Pal.TxtDim;
        var stats = new System.Collections.Generic.List<(string label, int value, Color col, string over)>
        {
            g.Mode == GameMode.Training ? ("DRILL", 0, accent, win ? "DONE" : "LOST")
                : ("MISSIONS CLEARED", missionsShown, accent, null),    // the one highlighted slab
            ("INTEL UNSPENT",    run?.Intel ?? 0, neutral, null),       // what is left, not what was earned: nobody counts that
            ("CONFIRMED KILLS",  totalKills, neutral, null),
        };
        int endHeat = run?.HeatLevel ?? 0;
        bool endRecruit = Sightline.Heat.IsRecruit(endHeat);
        if (g.Mode == GameMode.Training) stats.RemoveAt(1); else stats.Add(("DIFFICULTY", endRecruit ? 0 : endHeat, neutral, endRecruit ? "RECRUIT" : null));
        // FUL-12: the SALVAGE bounty gets a real slab. Only when the meta path actually banked
        // some, so harness/autoplay cards keep their 4-slab row.
        if (g.EndSalvage > 0) stats.Add(("SALVAGE BANKED", g.EndSalvage, neutral, null));
        int heatSlab = 3;   // index of the DIFFICULTY slab, for the pip strip below

        float statsIn = PanelAnim("endStats", 0.3f, 0.45f);
        int n = stats.Count;
        int slabW = 200, gap = 16;
        int totalW = n * slabW + (n - 1) * gap;
        int sx0 = W / 2 - totalW / 2;
        int sy = (int)(ty + tfs + 36) + causeShift;   // W11: everything below yields to the cause line
        // count-up factor: ramps 0->1 over ~0.9s after the slabs appear
        float countF = Util.EaseOutQuad(PanelAnim("endCount", 0.9f, 0.5f));
        for (int i = 0; i < n; i++)
        {
            float in_ = Util.Clamp((statsIn - i * 0.10f) / 0.6f, 0f, 1f);
            if (in_ <= 0f) continue;
            var slab = new Rectangle(sx0 + i * (slabW + gap), sy + (int)((1f - Util.EaseOutQuad(in_)) * 16f), slabW, 82);
            float a = Util.EaseOutQuad(in_);
            bool lead = i == 0;   // P1: only the headline slab wears the accent
            Raylib.DrawRectangleRounded(slab, 0.10f, 8, Raylib.Fade(Pal.Panel, 0.92f * a));
            Raylib.DrawRectangleLinesEx(slab, lead ? 1.6f : 1.2f, Raylib.Fade(stats[i].col, (lead ? 0.60f : 0.32f) * a));
            Raylib.DrawRectangle((int)slab.X, (int)slab.Y, lead ? 4 : 2, (int)slab.Height, Raylib.Fade(stats[i].col, (lead ? 1f : 0.55f) * a));
            // big counted number — accent on the headline, plain Txt everywhere else
            int shownVal = (int)MathF.Round(stats[i].value * countF);
            string num = stats[i].over ?? shownVal.ToString();
            float numSz = stats[i].over != null ? 26f : 42f;   // a word needs to fit the slab a numeral was sized for
            Vector2 nmz = Cfg.Measure(num, numSz, 1f);
            Cfg.Text(num, new Vector2(slab.X + slab.Width / 2 - nmz.X / 2, slab.Y + (numSz < 42f ? 24 : 14)), numSz, 1f,
                     Raylib.Fade(lead ? stats[i].col : Pal.Txt, a));
            // DIFFICULTY: a rung-pip strip under the numeral. Filled pips = the heat that was
            // actually played; hollow pips = the rungs above it. Shape, not hue.
            if (i == heatSlab && g.Mode != GameMode.Training && !endRecruit && endHeat > 0)
            {
                const int maxPip = 8;
                float pw = 9f, py = slab.Y + 55;
                float px0 = slab.X + slab.Width / 2f - (maxPip * pw - 3f) / 2f;
                for (int k = 0; k < maxPip; k++)
                {
                    var pr = new Rectangle(px0 + k * pw, py, pw - 3f, 4f);
                    if (k < endHeat) Raylib.DrawRectangleRec(pr, Raylib.Fade(accent, 0.9f * a));
                    else Raylib.DrawRectangleLinesEx(pr, 1f, Raylib.Fade(Pal.TxtDim, 0.5f * a));
                }
            }
            Vector2 lz = Cfg.Measure(stats[i].label, 12, 1f);
            Cfg.Text(stats[i].label, new Vector2(slab.X + slab.Width / 2 - lz.X / 2, slab.Y + 64), 12, 1f, Raylib.Fade(Pal.TxtDim, a));
        }

        // W5 THE DOORS (audit newplayer-2): the salvage slab showed a number with no meaning and
        // no route. One quiet line under the row says what it is FOR; the WAR ROOM button below is
        // the way there. The loss card is the highest-leverage retention moment in the product —
        // the player has just lost their first squad and is deciding whether there is a second run.
        if (g.EndSalvage > 0)
        {
            const string spend = "spend it in the WAR ROOM";
            float sw = Cfg.Measure(spend, 12, 1f).X;
            // centred under the SALVAGE slab (the last one in the row), not under the whole card:
            // the line explains that number, and a caption under the row would read as a footnote
            // on MISSIONS CLEARED.
            float salvCx = sx0 + (n - 1) * (slabW + gap) + slabW / 2f;
            Cfg.Text(spend, new Vector2((int)(salvCx - sw / 2f), sy + 100 - TextRow(12)), 12, 1f,
                     Raylib.Fade(Pal.Accent, 0.85f * Util.EaseOutQuad(statsIn)));
        }

        // ---- two-column dossier: SURVIVING SQUAD (+ MVP) | KIA MEMORIAL ------------------
        int dy = sy + 100;
        int colGap = 28;
        int wide = Math.Max(totalW, 4 * slabW + 3 * gap), colW = (wide - colGap) / 2;       // the drill has two slabs, and its names need the room all the same
        int lx = W / 2 - wide / 2, rx = lx + colW + colGap;
        float rosterIn = PanelAnim("endRoster", 0.45f, 0.55f);
        float kiaIn = PanelAnim("endKia", 0.45f, 0.7f);

        // identify the MVP (top kills among the surviving squad) so it can be highlighted.
        Unit mvp = null;
        if (run?.Squad != null)
            foreach (var u in run.Squad) if (u is { IsVip: false, Alive: true } && (mvp == null || u.Kills > mvp.Kills)) mvp = u;

        const int endBtnH = 46, endBtnGap = 16, endBottomPad = 26;
        int dh = Math.Clamp(Cfg.ScreenH - endBottomPad - endBtnH - endBtnGap - dy, 150, 254);

        DrawSurvivorPanel(g, run, mvp, lx, dy, colW, dh, rosterIn);
        DrawMemorialPanel(run, g.Mode == GameMode.Training, rx, dy, colW, dh, kiaIn);

        EndDoors(g, win, dy + dh + endBtnGap, PanelAnim("endBtn", 0.3f, 0.85f));
    }

    // ---- NEW RUN / MAIN MENU buttons (the intro's two-button pattern) ----
    // W1 mode-seam: the end card is no longer a one-way door — MAIN MENU returns to the intro
    // without founding a run, so a finished LAST STAND / SKIRMISH / DAILY can't strong-arm the
    // player into overwriting a live campaign. NEW RUN says so when it WILL overwrite one; the
    // disk read is NoPersist-gated so headless shots stay byte-stable (harness never touches disk).
    /// Out of the shop: promotions come next, then the map.
    static void ProceedPlate(Game g) { bool sure = Game.Asks("shop"); DrawOverlayButton(ShopProceed, sure ? $"KEEP {g.RunState.Intel} INTEL?" : "PROCEED", sure ? Pal.Suspect : Pal.Friend, "Enter"); }

    static void EndDoors(Game g, bool win, int by, float btnIn)
    {
        int W = Cfg.ScreenW; string newRun = win && g.EndActOpened > 0 ? $"START {Acts.Tag(g.EndActOpened)}" : !g.NoPersist && SaveGame.Exists ? "NEW RUN (overwrites save)" : "NEW RUN";
        const string again = "DRILL AGAIN"; bool drill = g.Mode == GameMode.Training;
        string campaign = "START A CAMPAIGN" + (!g.NoPersist && SaveGame.Exists ? " (overwrites save)" : "");
        if (drill) newRun = win ? campaign : again;
        string third = !drill ? "WAR ROOM" : win ? again : campaign;
        bool same = !win && g.Again != null; const string draft = "NEW DRAFT"; if (same) newRun = "SAME CLASSES AGAIN";      // straight to the briefing; the draft is the second button then
        int bgap = 22;
        int bw1 = Math.Max(210, (int)Cfg.Measure(newRun, 18, 1f).X + 92), bwd = same ? Math.Max(172, (int)Cfg.Measure(draft, 18, 1f).X + 60) : -bgap;
        int bw2 = 200, bw3 = Math.Max(172, (int)Cfg.Measure(third, 18, 1f).X + 60);
        OverlayBtn  = new Rectangle(W / 2 - (bw1 + bgap + bwd + bgap + bw2 + bgap + bw3) / 2, by, bw1, 46);
        EndDraftBtn = same ? new Rectangle(OverlayBtn.X + bw1 + bgap, by, bwd, 46) : default;
        OverlayBtn2 = new Rectangle(OverlayBtn.X + bw1 + bgap + bwd + bgap, by, bw2, 46);
        EndWarRoomBtn = new Rectangle(OverlayBtn2.X + bw2 + bgap, by, bw3, 46);
        // W12 hierarchy: the forward verb keeps the filled Pal.Friend primary plate (matching the
        // intro's CONTINUE/DEPLOY); MAIN MENU drops to the neutral-outline ghost.
        DrawOverlayButton(OverlayBtn, newRun, Pal.Friend, "Enter", btnIn);
        DrawGhostButton(OverlayBtn2, "MAIN MENU", "Esc", btnIn);
        if (same) DrawGhostButton(EndDraftBtn, draft, "D", btnIn);
        DrawGhostButton(EndWarRoomBtn, third, "W", btnIn);
        if (!drill && g.EndReach?.Now == true) Raylib.DrawRectangleLinesEx(new Rectangle(EndWarRoomBtn.X, EndWarRoomBtn.Y + (1f - Util.EaseOutQuad(btnIn)) * 12f, EndWarRoomBtn.Width, EndWarRoomBtn.Height), 2f, Raylib.Fade(Pal.Good, btnIn));      // something can be bought there
    }

    // ============================================================================
    //  SKIRMISH SETUP  — pick ONE fight's OBJECTIVE + HEAT, then START (PROGRAM HORIZON W4).
    //  A compact centred panel over the tactical backdrop: an objective cycler (◀ label ▶),
    //  a heat dial (- N +), and START / BACK. Rects are published for Game.HandleSkirmishSetup.
    // ============================================================================
    static void DrawSkirmishSetup(Game g)
    {
        float t = (float)Now();   // backdrop drawn by DrawBackdropLayer (bloom-source pass)
        int W = Cfg.ScreenW;

        // title
        float titleIn = PanelAnim("skTitle", 0.5f);
        string title = "SKIRMISH";
        int tfs = 64;
        Vector2 tm = Cfg.Measure(title, tfs, 4f);
        float tx = W / 2f - tm.X / 2f;
        float ty = 120f - (1f - Util.EaseOutBack(Util.Clamp(titleIn, 0f, 1f))) * 22f;
        for (int i = 1; i <= 3; i++)
            Cfg.TitleText(title, new Vector2(tx, ty - i), tfs, 4f, Raylib.Fade(Pal.Friend, 0.10f * titleIn));
        Cfg.TitleText(title, new Vector2(tx, ty), tfs, 4f, Raylib.Fade(Pal.Txt, titleIn));
        DrawCornerBrackets(new Rectangle(tx - 20, ty + 6, tm.X + 40, tfs - 8), Raylib.Fade(Pal.Friend, 0.5f * titleIn), 16f);

        string blurb = "One custom fight — pick the objective, the opposition and the heat, then deploy.";
        Vector2 bm = Cfg.Measure(blurb, 15, 1f);
        Cfg.Text(blurb, new Vector2(W / 2f - bm.X / 2f, ty + tfs + 4), 15, 1f, Raylib.Fade(Pal.TxtDim, titleIn));

        // centred panel
        float pIn = PanelAnim("skPanel", 0.4f, 0.2f);
        var heatSays = WrapText(g.SkirmishHeat == 0 ? "The designed fight, no modifiers." : Sightline.Heat.Together(g.SkirmishHeat, GameMode.Skirmish), 12, 404);
        int pw = 460, ph = 350 + (heatSays.Count == 0 ? 0 : heatSays.Count * TextRow(15) + 18);   // THE MODES GET THE BESTIARY: +90 for the FACTION row
        int px = W / 2 - pw / 2, py = (int)(ty + tfs + 40);
        var panel = new Rectangle(px, py, pw, ph);
        Raylib.DrawRectangleRounded(panel, 0.06f, 8, Raylib.Fade(Pal.Panel, 0.94f * pIn));
        Raylib.DrawRectangleLinesEx(panel, 1.5f, Raylib.Fade(Pal.Friend, 0.5f * pIn));

        // --- OBJECTIVE cycler ---
        int rowY = py + 34;
        Cfg.Text("OBJECTIVE", new Vector2(px + 28, rowY), 13, 1f, Raylib.Fade(Pal.TxtDim, pIn));
        int cyc = rowY + 26, cycH = 44;
        // W12: steppers are utilities, not verbs — neutral ghosts (red stays LAST STAND's).
        SkirmObjPrev = new Rectangle(px + 28, cyc, 44, cycH);
        SkirmObjNext = new Rectangle(px + pw - 28 - 44, cyc, 44, cycH);
        DrawGhostButton(SkirmObjPrev, "<", null, pIn);
        DrawGhostButton(SkirmObjNext, ">", null, pIn);
        var objBox = new Rectangle(px + 84, cyc, pw - 84 * 2, cycH);
        Raylib.DrawRectangleRounded(objBox, 0.16f, 8, Raylib.Fade(Pal.Bg, 0.6f * pIn));
        Raylib.DrawRectangleLinesEx(objBox, 1.2f, Raylib.Fade(Pal.Accent, 0.4f * pIn));
        string objLabel = Game.SkirmishObjectiveLabel(g.SkirmishObjective);
        DrawObjectiveIcon(g.SkirmishObjective, objBox.X + 26, objBox.Y + objBox.Height / 2, Pal.Accent);
        Vector2 om = Cfg.Measure(objLabel, 22, 1f);
        Cfg.Text(objLabel, new Vector2(objBox.X + objBox.Width / 2 - om.X / 2 + 12, objBox.Y + objBox.Height / 2 - om.Y / 2), 22, 1f, Raylib.Fade(Pal.Txt, pIn));

        // --- FACTION cycler (THE MODES GET THE BESTIARY) --- the objective row's own chrome, one
        // size down: ghost < > steppers, a bordered box with the dial's label, and the roster clause
        // the campaign fork's hover uses as a 12px caption, so ANY says what it will deal and a
        // named faction says who it fields before the player commits.
        int fRowY = cyc + cycH + 22;
        Cfg.Text("OPPOSITION", new Vector2(px + 28, fRowY), 13, 1f, Raylib.Fade(Pal.TxtDim, pIn));
        int fy = fRowY + 24, fH = 40;
        SkirmFacPrev = new Rectangle(px + 28, fy, 44, fH);
        SkirmFacNext = new Rectangle(px + pw - 28 - 44, fy, 44, fH);
        DrawGhostButton(SkirmFacPrev, "<", null, pIn);
        DrawGhostButton(SkirmFacNext, ">", null, pIn);
        var facBox = new Rectangle(px + 84, fy, pw - 84 * 2, fH);
        Raylib.DrawRectangleRounded(facBox, 0.16f, 8, Raylib.Fade(Pal.Bg, 0.6f * pIn));
        Raylib.DrawRectangleLinesEx(facBox, 1.2f, Raylib.Fade(g.SkirmishFaction.HasValue ? Pal.Foe : Pal.TxtDim, 0.4f * pIn));
        string facLabel = Game.SkirmishFactionLabel(g.SkirmishFaction);
        CenterText(facLabel, facBox, 20, Raylib.Fade(g.SkirmishFaction.HasValue ? Pal.Foe : Pal.Txt, pIn));
        string facCap = g.SkirmishFaction.HasValue
            ? Run.FactionRosterLine(g.SkirmishFaction.Value)
            : "dealt at deploy: a mixed force, or one of the three factions";
        Vector2 fcm = Cfg.Measure(facCap, 12, 1f);
        Cfg.Text(facCap, new Vector2(px + pw / 2f - fcm.X / 2f, fy + fH + 5), 12, 1f, Raylib.Fade(Pal.TxtDim, pIn));

        // --- HEAT dial ---
        int hRowY = fy + fH + 5 + 14 + 16;
        Cfg.Text("HEAT / ASCENSION", new Vector2(px + 28, hRowY), 13, 1f, Raylib.Fade(Pal.TxtDim, pIn));
        int hy = hRowY + 26, hH = 40;
        SkirmHeatMinus = new Rectangle(px + 28, hy, 44, hH);
        SkirmHeatPlus  = new Rectangle(px + 28 + 44 + 8 + 120, hy, 44, hH);
        DrawGhostButton(SkirmHeatMinus, "-", null, pIn);
        DrawGhostButton(SkirmHeatPlus, "+", null, pIn);
        var heatBox = new Rectangle(px + 28 + 44 + 8, hy, 120, hH);
        Raylib.DrawRectangleRounded(heatBox, 0.2f, 8, Raylib.Fade(Pal.Bg, 0.6f * pIn));
        bool sRecruit = Sightline.Heat.IsRecruit(g.SkirmishHeat);
        string heatTxt = g.SkirmishHeat > 0 ? $"HEAT {g.SkirmishHeat}" : sRecruit ? "RECRUIT" : "STANDARD";
        Color heatCol = g.SkirmishHeat > 0 ? Pal.Foe : sRecruit ? Pal.Good : Pal.TxtDim;
        CenterText(heatTxt, heatBox, 18, Raylib.Fade(heatCol, pIn));
        // W12: the unlock hint brightened a step — it is the ladder's call to action, not chrome.
        string cap = g.UnlockedHeat > 0 ? $"unlocked to {g.UnlockedHeat}" : "win at heat to unlock more";
        Cfg.Text(cap, new Vector2(px + 28 + 44 + 8 + 120 + 44 + 14, hy + 12), 12, 1f,
            Raylib.Fade(g.UnlockedHeat > 0 ? Pal.RGBA(164, 178, 198) : Pal.Accent, pIn));

        // what that heat does to this one fight, and nothing that only a campaign has
        int hinfoY = hy + hH + 10;
        for (int i = 0; i < heatSays.Count; i++)
            Cfg.Text(heatSays[i], new Vector2(px + 28, hinfoY + i * TextRow(15)), 12, 1f, Raylib.Fade(Pal.RGBA(164, 178, 198), pIn));

        // --- START / BACK ---
        // W12 one-button baseline: DEPLOY is the screen's single filled primary (Pal.Friend, the
        // same verb-plate the intro uses); BACK drops to the neutral-outline ghost.
        float btnIn = PanelAnim("skBtns", 0.3f, 0.35f);
        int bY = py + ph - 56;
        SkirmStart = new Rectangle(px + pw / 2 - 8 - 150, bY, 150, 44);
        SkirmBack  = new Rectangle(px + pw / 2 + 8, bY, 130, 44);
        DrawOverlayButton(SkirmStart, "DEPLOY", Pal.Friend, "Enter", btnIn);
        DrawGhostButton(SkirmBack, "BACK", "Esc", btnIn);

        string legend = SkirmishLegendLine;
        Vector2 lgm = Cfg.Measure(legend, 12, 1f);
        Cfg.Text(legend, new Vector2(W / 2f - lgm.X / 2f, py + ph + 18), 12, 1f, Raylib.Fade(Pal.TxtDim, 0.6f));
    }

    // ============================================================================
    //  WAR ROOM  — cross-run meta-progression (PROGRAM HORIZON W3). Persistent SALVAGE,
    //  lifetime stats, achievements, a HALL OF FAME, and an additive unlock shop. All
    //  data comes from the cached g.WarRoom snapshot (loaded on entry; no per-frame I/O).
    // ============================================================================
    static void DrawWarRoom(Game g)
    {
        float t = (float)Now();   // backdrop drawn by DrawBackdropLayer (bloom-source pass)
        var p = g.WarRoom;
        if (p == null) return;

        int W = Cfg.ScreenW;

        // ---- title + SALVAGE readout ----
        float titleIn = PanelAnim("warTitle", 0.5f);
        string title = "WAR ROOM";
        int tfs = WarTitleSize;
        Vector2 tm = Cfg.Measure(title, tfs, 4f);
        float tx = W / 2f - tm.X / 2f;
        float ty = WarTitleY - (1f - Util.EaseOutBack(Util.Clamp(titleIn, 0f, 1f))) * 22f;
        for (int i = 1; i <= 3; i++)
            Cfg.TitleText(title, new Vector2(tx, ty - i), tfs, 4f, Raylib.Fade(Pal.Accent, 0.10f * titleIn));
        Cfg.TitleText(title, new Vector2(tx, ty), tfs, 4f, Raylib.Fade(Pal.Txt, titleIn));
        DrawCornerBrackets(new Rectangle(tx - 20, ty + 6, tm.X + 40, tfs - 8), Raylib.Fade(Pal.Accent, 0.5f * titleIn), 16f);

        // SALVAGE bank, centred under the title. P1: the cramped 13px lifetime run-on that used
        // to sit here has moved DOWN into the CAREER footer as real stat cells — see below.
        string salv = $"SALVAGE  {p.Salvage}";
        Vector2 svm = Cfg.Measure(salv, 26, 1f);
        Cfg.Text(salv, new Vector2(W / 2f - svm.X / 2f, ty + tfs + 6), 26, 1f, Raylib.Fade(Pal.VipGold, titleIn));
        string from = $"missions and kills pay, a won run most, an achievement {MetaProg.AchievementSalvage}"; float fx = W / 2f + svm.X / 2f + 18f;
        Cfg.Text(from, new Vector2(fx, ty + tfs + 15), FitSize(from, 12, 9, (int)(W - 60 - fx)), 1f, Raylib.Fade(Pal.TxtDim, titleIn));

        // ---- three-column layout: ACHIEVEMENTS | HALL OF FAME | UNLOCKS ----
        // P1: the three content-sized panels used to end at three different heights above a
        // ~25%-tall empty band with BACK floating alone in it. The band is now a full-width
        // CAREER footer, and the columns are capped so they always clear it.
        int top = (int)(ty + tfs + 52);
        int colGap = 24;
        int marginX = 60;
        int colW = (W - marginX * 2 - colGap * 2) / 3;
        const int footerH = 82;
        int footerY = WarFooterY;
        int colH = footerY - top - 16;
        int c0 = marginX, c1 = marginX + colW + colGap, c2 = marginX + (colW + colGap) * 2;

        // FUL-12: each panel is sized to its CONTENT (capped at the column height) — three equal
        // full-height slabs left short columns mostly empty chrome. The formulas mirror each
        // panel's real row math (header 44 + row pitch + the row's visual depth), so the border
        // hugs the last row; the in-panel break conditions still govern overflow at the cap.
        int achH = Math.Min(colH, 44 + MetaProg.All.Length * WarAchRow + 6);
        int hofRows = p.Legends?.Count ?? 0;
        int hofH = hofRows == 0 ? 86 : Math.Min(colH, 44 + hofRows * 34 + 8);
        int ownedN = 0, unownedN = 0, commissionN = 0;
        foreach (var u in MetaProg.ListedUnlocks())
            if (p.Unlocks.Contains((int)u)) ownedN++;
            else if (MetaProg.IsHeatGated(u)) commissionN++;   // P18: a ledger row, never a card
            else unownedN++;
        int unlH = WarUnlockPlan(colH, ownedN, unownedN, Math.Min(1, commissionN)).panelH;

        DrawWarAchievements(p, c0, top, colW, achH, PanelAnim("warAch", 0.4f, 0.15f));
        DrawWarHallOfFame(p, c1, top, colW, hofH, PanelAnim("warHof", 0.4f, 0.25f));
        DrawWarUnlocks(g, p, c2, top, colW, unlH, PanelAnim("warUnl", 0.4f, 0.35f));

        // ---- CAREER footer (P1) — the lifetime numbers as a full-width row of cells ----
        // This band is what closes the L-shaped void: it grounds the three columns on a common
        // baseline and gives BACK something to sit under instead of floating in empty space.
        float footIn = PanelAnim("warCareer", 0.4f, 0.45f);
        if (footIn > 0f)
        {
            var foot = new Rectangle(marginX, footerY, W - marginX * 2, footerH);
            DrawWarPanel(foot, "CAREER", Pal.VipGold, footIn);
            (string lbl, string val, bool hot)[] cells =
            {
                ("RUNS",         p.Runs.ToString(), false),
                ("WINS",         p.Wins.ToString(), false),
                ("WIN RATE",     p.Runs > 0 ? $"{(int)MathF.Round(100f * p.Wins / p.Runs)}%" : "-", false),
                ("BEST MISSION", p.BestMissions.ToString(), false),
                ("BEST WAVE",    p.BestWave.ToString(), false),
                // P18 DEEP RESERVE raises the cap; the footer must read the cap this profile RUNS at,
                // or it under-reports the thing the unlock was bought for.
                ("VETERANS",     $"{p.Veterans}/{p.VeteranCap}", p.VeteranCap > SaveGame.MaxVeterans),
                ("DAILY STREAK", p.DailyStreak.ToString(), p.DailyStreak > 0),
            };
            // more than one act: each has its own record in place of the lifetime numbers
            if (p.Acts.Count > 1)
                cells = p.Acts.SelectMany(a => new (string, string, bool)[]
                {
                    ($"{Acts.Tag(a.Act)} WINS / RUNS", $"{a.Wins} / {a.Runs}", false),
                    ($"{Acts.Tag(a.Act)} BEST", a.Runs == 0 || a.Wins == 0 && a.Best == 0 ? "-" : a.Wins > 0 ? Sightline.Heat.IsRecruit(a.HeatWon) ? "RECRUIT" : $"HEAT {a.HeatWon}" : $"MISSION {a.Best}", false),
                }).Concat(cells.Skip(4)).ToArray();
            // B5: no reserve, no VETERANS cell (the restore arm keeps it)
            if (!MetaProg.VeteranReserve) cells = cells.Where(c => c.Item1 != "VETERANS").ToArray();
            float cellW = (foot.Width - 28) / cells.Length;
            for (int i = 0; i < cells.Length; i++)
            {
                float ccx = foot.X + 14 + cellW * (i + 0.5f);
                if (i > 0)
                    Raylib.DrawRectangle((int)(foot.X + 14 + cellW * i), (int)foot.Y + 34, 1, 34,
                                         Raylib.Fade(Pal.PanelBd, footIn));
                Color vc = cells[i].hot ? Pal.VipGold : Pal.Txt;
                int vfs = FitSize(cells[i].val, 26, 16, (int)cellW - 10);
                float vw = Cfg.Measure(cells[i].val, vfs, 1f).X;
                Cfg.Text(cells[i].val, new Vector2((int)(ccx - vw / 2f), (int)foot.Y + 32), vfs, 1f,
                         Raylib.Fade(vc, footIn));
                int lfs = FitSize(cells[i].lbl, 11, 8, (int)cellW - 6);
                float lwx = Cfg.Measure(cells[i].lbl, lfs, 1f).X;
                Cfg.Text(cells[i].lbl, new Vector2((int)(ccx - lwx / 2f), (int)foot.Y + 62), lfs, 1f,
                         Raylib.Fade(Pal.TxtDim, footIn));
            }
        }

        // P18: the NEXT COMMISSION row's hover card, painted LAST so it sits over the footer and
        // the neighbouring column rather than under them. Set by DrawWarUnlocks, cleared here.
        if (_warCommHover.HasValue)
        {
            var cu = _warCommHover.Value;
            bool cmet = MetaProg.UnlockHeatMet(cu, p.BestHeatWon);
            // (WrapText splits on spaces only — no newline handling — so the two sentences are
            // joined with a space and wrap naturally.)
            string cbody = MetaProg.UnlockDesc(cu) + "  "
                         + (cmet ? $"Costs {MetaProg.UnlockCost(cu)} salvage."
                                 : $"Locked until a campaign is WON at heat {MetaProg.UnlockHeatGate(cu)} or above.");
            DrawHoverCard(MetaProg.UnlockName(cu), cbody, _warCommHoverAt.X, _warCommHoverAt.Y,
                          cmet ? Pal.Good : Pal.VipGold);
            _warCommHover = null;
        }

        // ---- BACK button (centred, under the footer) ----
        float backIn = PanelAnim("warBack", 0.3f, 0.5f);
        int by = footerY + footerH + 18;
        WarRoomBack = new Rectangle(W / 2 - 120, by, 240, 44);
        DrawOverlayButton(WarRoomBack, "BACK", Pal.Friend, "Esc", backIn);
    }

    // ============================================================================
    //  CODEX / FIELD MANUAL (PROGRAM HORIZON W6) — a browsable read-only reference.
    //  Left: a category tab column (selected highlighted). Right: a scrollable panel
    //  of the current category's entries (title + code chip + wrapped desc; a
    //  DrawCodexGlyph silhouette left of the text for ENEMIES/CLASSES). All content
    //  is assembled by Codex.Build() from the existing Def strings — no new data.
    // ============================================================================
    static void DrawCodex(Game g)
    {
        float t = (float)Now();   // backdrop drawn by DrawBackdropLayer (bloom-source pass)
        CodexTabBtns.Clear();

        var cats = g.CodexCats;
        int W = Cfg.ScreenW;

        // ---- title ----
        float titleIn = PanelAnim("codexTitle", 0.5f);
        string title = "FIELD MANUAL";
        int tfs = 56;
        Vector2 tm = Cfg.Measure(title, tfs, 4f);
        float tx = W / 2f - tm.X / 2f;
        float ty = 34f - (1f - Util.EaseOutBack(Util.Clamp(titleIn, 0f, 1f))) * 20f;
        for (int i = 1; i <= 3; i++)
            Cfg.TitleText(title, new Vector2(tx, ty - i), tfs, 4f, Raylib.Fade(Pal.Good, 0.10f * titleIn));
        Cfg.TitleText(title, new Vector2(tx, ty), tfs, 4f, Raylib.Fade(Pal.Txt, titleIn));
        DrawCornerBrackets(new Rectangle(tx - 20, ty + 6, tm.X + 40, tfs - 8), Raylib.Fade(Pal.Good, 0.5f * titleIn), 16f);
        string subtitle = "The whole vocabulary — enemies, classes, and every earned edge.";
        Vector2 sm = Cfg.Measure(subtitle, 13, 1f);
        Cfg.Text(subtitle, new Vector2(W / 2f - sm.X / 2f, ty + tfs + 4), 13, 1f, Raylib.Fade(Pal.TxtDim, titleIn));

        if (cats == null || cats.Count == 0)
        {
            CodexBack = new Rectangle(W / 2 - 120, Cfg.ScreenH - 66, 240, 44);
            DrawOverlayButton(CodexBack, "BACK", Pal.Friend, "Esc", 1f);
            return;
        }
        int tab = Math.Clamp(g.CodexTab, 0, cats.Count - 1);

        // ---- layout: tab column (left) + content panel (right) ----
        int top = (int)(ty + tfs + 34);
        int marginX = 60;
        int tabW = 190, colGap = 20;
        int panelX = marginX + tabW + colGap;
        int panelW = W - panelX - marginX;
        int panelH = Cfg.ScreenH - top - 82;

        // tab column
        float tabsIn = PanelAnim("codexTabs", 0.4f, 0.12f);
        int tabH = 34, tabGap = 6;
        int tabTotal = cats.Count * (tabH + tabGap);
        // if the tab list ever grows past the column, shrink the row height to fit (defensive).
        if (tabTotal > panelH) { tabH = Math.Max(22, (panelH - cats.Count * tabGap) / cats.Count); }
        int tyy = top;
        for (int i = 0; i < cats.Count; i++)
        {
            var r = new Rectangle(marginX, tyy, tabW, tabH);
            CodexTabBtns.Add(r);
            bool sel = i == tab;
            bool hover = Raylib.CheckCollisionPointRec(Mouse(), r);
            Color bg = sel ? Pal.RGBA(24, 40, 32) : (hover ? Pal.RGBA(20, 30, 40) : Pal.Panel);
            Raylib.DrawRectangleRounded(r, 0.16f, 6, Raylib.Fade(bg, tabsIn));
            Raylib.DrawRectangleLinesEx(r, 1.4f, Raylib.Fade(sel ? Pal.Good : Pal.PanelBd, tabsIn));
            if (sel) Raylib.DrawRectangle((int)r.X, (int)r.Y, 3, (int)r.Height, Raylib.Fade(Pal.Good, tabsIn));
            Color tc = sel ? Pal.Good : (hover ? Pal.Txt : Pal.TxtDim);
            Cfg.Text(cats[i].Name, new Vector2(r.X + 14, r.Y + tabH / 2 - 7), 14, 1f, Raylib.Fade(tc, tabsIn));
            // entry count chip on the right
            string cnt = cats[i].Entries.Count.ToString();
            Vector2 cw = Cfg.Measure(cnt, 12, 1f);
            Cfg.Text(cnt, new Vector2(r.X + tabW - cw.X - 12, r.Y + tabH / 2 - 6), 12, 1f, Raylib.Fade(Pal.TxtDim, tabsIn));
            tyy += tabH + tabGap;
        }

        // content panel
        float panIn = PanelAnim("codexPanel", 0.4f, 0.18f);
        var panel = new Rectangle(panelX, top, panelW, panelH);
        Raylib.DrawRectangleRounded(panel, 0.03f, 8, Raylib.Fade(Pal.Panel, 0.92f * panIn));
        Raylib.DrawRectangleLinesEx(panel, 1.2f, Raylib.Fade(Pal.Good, 0.4f * panIn));

        var cat = cats[tab];
        bool glyph = cat.HasGlyph;
        int pad = 18;
        int contentX = panelX + pad;
        int contentW = panelW - pad * 2;
        int glyphCol = glyph ? 52 : 0;   // width reserved for the silhouette preview
        int textX = contentX + glyphCol;
        int textW = contentW - glyphCol;

        // Scissor the panel so scrolled rows clip cleanly at the panel edges.
        Display.Scissor(panel.X + 1, panel.Y + 1, panel.Width - 2, panel.Height - 2);
        float scroll = g.CodexScroll;
        int rowY = top + pad - (int)scroll;
        int drawnBottom = rowY;
        foreach (var en in cat.Entries)
        {
            // measure the wrapped body first so we can size + skip the row.
            var lines = WrapText(en.Desc.Replace("\n", " • "), 13, textW);
            int rowH = 24 + lines.Count * 17 + 12;   // header + body + spacing
            int rowBottom = rowY + rowH;

            // only draw rows that intersect the panel viewport (cheap culling).
            if (rowBottom >= top && rowY <= top + panelH)
            {
                // header: title + optional code chip
                Cfg.Text(en.Title, new Vector2(textX, rowY), 17, 1f, Pal.Txt);
                if (!string.IsNullOrEmpty(en.Code))
                {
                    int titW = (int)Cfg.Measure(en.Title, 17, 1f).X;
                    var chip = new Rectangle(textX + titW + 10, rowY + 1, Cfg.Measure(en.Code, 12, 1f).X + 14, 16);
                    Raylib.DrawRectangleRounded(chip, 0.4f, 6, Raylib.Fade(Pal.Good, 0.18f));
                    Raylib.DrawRectangleLinesEx(chip, 1f, Raylib.Fade(Pal.Good, 0.5f));
                    CenterText(en.Code, chip, 12, Pal.Good);
                }
                // body
                int by2 = rowY + 24;
                foreach (var ln in lines) { Cfg.Text(ln, new Vector2(textX, by2), 13, 1f, Pal.TxtDim); by2 += 17; }
                // silhouette preview (ENEMIES/CLASSES), centred in the reserved glyph column
                if (glyph && !string.IsNullOrEmpty(en.Glyph))
                {
                    var gp = new Vector2(contentX + glyphCol / 2f - 4f, rowY + rowH / 2f - 6f);
                    // team-tinted: classes friendly-blue, enemies foe-red (ELITE the boss orange).
                    Color gc = cat.Name == "CLASSES" ? Pal.Friend : (en.Glyph == "ELITE" ? Pal.Elite : Pal.Foe);
                    Renderer.DrawCodexGlyph(en.Glyph, gp, gc, 1.4f, 0f);
                }
                // thin divider under the row
                Raylib.DrawLine(textX, rowBottom - 6, textX + textW, rowBottom - 6, Raylib.Fade(Pal.PanelBd, 0.5f));
            }
            rowY = rowBottom;
            drawnBottom = rowBottom;
        }
        Raylib.EndScissorMode();

        // scroll clamp bound: total content height beyond the viewport (consumed by Game.HandleCodexInput).
        int contentHeight = (drawnBottom + (int)scroll) - (top + pad);
        CodexScrollMax = MathF.Max(0f, contentHeight - (panelH - pad * 2));

        // a subtle scrollbar when the content overflows
        if (CodexScrollMax > 1f)
        {
            float frac = panelH / (float)(contentHeight + pad);
            float barH = MathF.Max(30f, panelH * Util.Clamp(frac, 0.05f, 1f));
            float barT = (scroll / MathF.Max(1f, CodexScrollMax)) * (panelH - barH);
            var bar = new Rectangle(panel.X + panel.Width - 6, panel.Y + 2 + barT, 4, barH);
            Raylib.DrawRectangleRounded(bar, 0.5f, 4, Raylib.Fade(Pal.Good, 0.5f));
        }

        // ---- footer hint + BACK ----
        Cfg.Text("Up/Down select  ·  Wheel scroll  ·  [Esc]/[K] back",
            new Vector2(panelX, Cfg.ScreenH - 70), 12, 1f, Raylib.Fade(Pal.TxtDim, 0.85f));
        float backIn = PanelAnim("codexBack", 0.3f, 0.3f);
        CodexBack = new Rectangle(W - marginX - 200, Cfg.ScreenH - 74, 200, 44);
        DrawOverlayButton(CodexBack, "BACK", Pal.Friend, "Esc", backIn);
    }

    static void DrawWarPanel(Rectangle panel, string header, Color accent, float anim)
    {
        Raylib.DrawRectangleRounded(panel, 0.05f, 8, Raylib.Fade(Pal.Panel, 0.90f * anim));
        Raylib.DrawRectangleLinesEx(panel, 1.2f, Raylib.Fade(accent, 0.40f * anim));
        Raylib.DrawRectangle((int)panel.X, (int)panel.Y, 3, (int)panel.Height, Raylib.Fade(accent, anim));
        Cfg.Text(header, new Vector2(panel.X + 14, panel.Y + 12), 15, 1f, Raylib.Fade(accent, anim));
    }

    /// W12: measurable progress toward an achievement, read purely from the profile snapshot.
    /// Binary feats (FLAWLESS, DAILY_WIN) read 0-or-done; heat feats read the best WON heat that
    /// the (capped) legends list still remembers — a preview, not a ledger.
    static (int cur, int max) AchProgress(Game.WarRoomProfile p, string id)
    {
        int wonHeat = 0;
        if (p.Legends != null)
            foreach (var l in p.Legends)
                if (l != null && l.Won && l.Heat > wonHeat) wonHeat = l.Heat;   // W9: a null row must never fault the DRAW path
        int Reached() => p.Runs > 0 ? p.BestMissions + 1 : 0;      // the profile counts missions won
        return id switch
        {
            "FIRST_WIN" => (Math.Min(p.Wins, 1), 1),
            "HEAT3" => (Math.Min(wonHeat, 3), 3),
            "HEAT6" => (Math.Min(wonHeat, 6), 6),
            "FLAWLESS" => (0, 1),
            "FIRST_RUN" => (Math.Min(p.Runs, 1), 1),
            "MISSION3" => (Math.Min(Reached(), MetaProg.ThirdMission), MetaProg.ThirdMission),
            "DEEP" => (Math.Min(Reached(), MetaProg.DeepMission), MetaProg.DeepMission),
            "STAND5" => (Math.Min(p.BestWave, 5), 5),
            "STAND10" => (Math.Min(p.BestWave, 10), 10),
            "DAILY_WIN" => (p.DailyStreak > 0 ? 1 : 0, 1),
            "STREAK5" => (Math.Min(p.DailyStreak, 5), 5),
            _ => (0, 1),
        };
    }

    static void DrawWarAchievements(Game.WarRoomProfile p, int x, int y, int w, int h, float anim)
    {
        if (anim <= 0f) return;
        DrawWarPanel(new Rectangle(x, y, w, h), "ACHIEVEMENTS", Pal.Accent, anim);
        int rowY = y + 44;
        foreach (var a in MetaProg.All)
        {
            if (rowY > y + h - 40) break;
            bool got = p.Achievements.Contains(a.Id);
            Color nameCol = got ? Pal.VipGold : Pal.Txt;
            float rowA = anim * (got ? 1f : 0.7f);
            // a small filled/empty marker
            var mk = new Rectangle(x + 14, rowY + 2, 12, 12);
            if (got) Raylib.DrawRectangleRounded(mk, 0.3f, 4, Raylib.Fade(Pal.VipGold, rowA));
            else Raylib.DrawRectangleLinesEx(mk, 1.2f, Raylib.Fade(Pal.TxtDim, rowA));
            Cfg.Text(a.Name, new Vector2(x + 34, rowY), 14, 1f, Raylib.Fade(nameCol, rowA));
            // R2 FIX 3: was Clip -> an ellipsis at 120%. One row, shrink-to-fit, Clip only as backstop.
            int adW = w - 34 - 112;
            int adFs = FitWrap(a.Desc, CardBodySize, CardBodyMinSize, adW, 1);
            Cfg.Text(Clip(a.Desc, adFs, adW), new Vector2(x + 34, rowY + 16), adFs, 1f, Raylib.Fade(Pal.TxtDim, rowA));
            // W12: a per-achievement PROGRESS BAR (right lane) — earned = full gold; in-progress
            // = amber fill with the cur/max fraction, so "how close am I?" reads at a glance.
            // Review fix: an UNEARNED achievement caps its shown progress at max-1 — a full bar
            // beside an empty checkbox (possible when the profile stat outran a stale/demo award
            // set) would read as a contradiction, and only the award itself may fill the bar.
            var (cur, max) = got ? (1, 1) : AchProgress(p, a.Id);
            if (!got) cur = Math.Min(cur, max - 1);
            string fracTxt = got ? "DONE" : $"{cur}/{max}";
            float ftw = Cfg.Measure(fracTxt, 12, 1f).X;
            Cfg.Text(fracTxt, new Vector2((int)(x + w - 12 - ftw), rowY + 2), 12, 1f,
                Raylib.Fade(got ? Pal.VipGold : Pal.TxtDim, rowA));
            var bar = new Rectangle(x + w - 12 - 88, rowY + 18, 88, 7);
            Raylib.DrawRectangleRounded(bar, 0.5f, 4, Raylib.Fade(Pal.RGBA(10, 15, 21), rowA));
            float frac = max > 0 ? cur / (float)max : 0f;
            if (frac > 0f)
                Raylib.DrawRectangleRounded(new Rectangle(bar.X, bar.Y, bar.Width * frac, bar.Height), 0.5f, 4,
                    Raylib.Fade(got ? Pal.VipGold : Pal.Accent, rowA));
            rowY += WarAchRow;
        }
    }

    // ── THE FIT — the HALL OF FAME legend row stops running into the panel it lives in ─────────
    //
    // The row packed identity AND score into one unbounded 12 px sub-line drawn at a literal
    // x+66: "SERGEANT SHARPSHOOTER · 17 K · H3" measured 46 px clear of the panel's cyan inner
    // border at 100%, 24 px at 110% and 2 px at 120% — and the staged profile is not the worst
    // case, because Run.Ranks carries LIEUTENANT and real legends carry three-digit kill counts.
    // The border was going to be the thing that stopped the text. Splitting the line is a reflow,
    // not a shrink: the SCORE (kills + heat) right-aligns to the panel's content edge, where it
    // also columnises across rows, and the IDENTITY (rank + class) keeps the sub-line to itself.
    // Nothing is clipped, nothing goes below the 12 px floor.
    public const int WarLegendTextX = 66, WarLegendPadR = 14;
    public const int WarLegendNameFs = 14, WarLegendSubFs = 12, WarLegendScoreFs = 12;
    public static string WarLegendSub(SaveGame.LegendDto l) => OldFit ? WarLegendOldLine(l) : $"{l.Rank} {l.Cls}";
    public static string WarLegendScore(SaveGame.LegendDto l) => OldFit ? "" : $"{l.Kills} K  ·  H{l.Heat}";
    static string WarLegendOldLine(SaveGame.LegendDto l) => $"{l.Rank} {l.Cls}  ·  {l.Kills} K  ·  H{l.Heat}";
    /// The row's usable text width inside a panel `panelW` wide.
    public static int WarLegendTextW(int panelW) => panelW - WarLegendTextX - WarLegendPadR;

    static void DrawWarHallOfFame(Game.WarRoomProfile p, int x, int y, int w, int h, float anim)
    {
        if (anim <= 0f) return;
        DrawWarPanel(new Rectangle(x, y, w, h), "HALL OF FAME", Pal.Friend, anim);
        int rowY = y + 44;
        if (p.Legends == null || p.Legends.Count == 0)
        {
            Cfg.Text("- no legends yet -", new Vector2(x + 14, rowY), 13, 1f, Raylib.Fade(Pal.TxtDim, anim));
            Cfg.Text("Finish a run to enshrine them.", new Vector2(x + 14, rowY + 18), 12, 1f, Raylib.Fade(Pal.TxtDim, anim));
            return;
        }
        foreach (var l in p.Legends)
        {
            if (l == null) continue;   // W9: a null row must never fault the DRAW path
            if (rowY > y + h - 30) break;
            Color tag = l.Won ? Pal.VipGold : Pal.TxtDim;
            string status = l.Won ? "WON" : "KIA";
            Cfg.Text(status, new Vector2(x + 14, rowY + 2), 12, 1f, Raylib.Fade(tag, anim));
            // FUL-12: the class glyph leads each legend (gold for a run-winner, dim for the
            // fallen) — the same silhouette language as the board/roster/end card.
            Renderer.DrawCodexGlyph(l.Cls, new Vector2(x + 52, rowY + 13), Raylib.Fade(l.Won ? Pal.VipGold : Pal.TxtDim, 0.9f * anim), 0.8f);
            Cfg.Text(l.Name ?? "", new Vector2(x + WarLegendTextX, rowY), WarLegendNameFs, 1f,
                     Raylib.Fade(l.Won ? Pal.Txt : Pal.TxtDim, anim));
            // THE FIT: the score half is right-aligned to the panel's own content edge and the
            // identity half keeps the sub-line to itself. See WarLegendSub/WarLegendScore.
            string score = WarLegendScore(l);
            float scw = Cfg.Measure(score, WarLegendScoreFs, 1f).X;
            Cfg.Text(score, new Vector2(x + w - WarLegendPadR - scw, rowY + 3), WarLegendScoreFs, 1f,
                     Raylib.Fade(l.Won ? Pal.VipGold : Pal.TxtDim, 0.9f * anim));
            Cfg.Text(WarLegendSub(l), new Vector2(x + WarLegendTextX, rowY + 16), WarLegendSubFs, 1f,
                     Raylib.Fade(Pal.TxtDim, anim));
            rowY += 34;
        }
    }

    // W9 THE REPAIR — the WAR ROOM's settled column geometry as NAMED constants, and the UNLOCKS
    // column's row plan as a PURE function. Both exist so a headless test can assert the thing that
    // silently broke: that every UNOWNED unlock actually gets a card, and therefore a
    // WarRoomBuyBtns hit-rect, at every owned/unowned split — including the FRESH PROFILE, which is
    // the state every new player is in and the one state the screenshot harness cannot photograph
    // (DebugWarRoom hard-codes a 2-owned demo profile, which happens to fit).
    // During the title's entrance ease the column top runs up to 22px HIGHER, so the settled values
    // below are the TIGHTEST case and the right thing to hold the fit against.
    public const int WarTitleY = 40, WarTitleSize = 64, WarFooterY = 618;
    public static int WarColumnTop => WarTitleY + WarTitleSize + 52;
    public static int WarColumnHeight => WarFooterY - WarColumnTop - 16;
    static int WarAchRow => Math.Min(42, (WarColumnHeight - 50) / MetaProg.All.Length);

    /// The UNLOCKS column's layout decision, derived once and used by both the panel-height call in
    /// DrawWarRoom and the card loop in DrawWarUnlocks. `drawn` is how many COMPACT cards the loop
    /// will actually paint — it must always equal unownedN-1 (the hero card carries the other one),
    /// or an unlock is invisible AND unbuyable. Rows shrink to fit rather than the list truncating.
    /// P18 "THE SECOND AXIS": `commissionN` is the heat-gated column's NEXT COMMISSION row — 0 or 1,
    /// and never more.
    ///
    /// THE MEASUREMENT THAT SET THAT NUMBER. This column had EIGHT PIXELS of slack in the state
    /// FITTEST audits (2 owned / 4 unowned wants 202px of compact cards in 210px of room), so the
    /// first cut — which gave the three new unlocks ordinary cards — compressed the pitch, dropped
    /// the compact cards from two description rows to one, and made Hud.Clip ellipsize FOUR unlock
    /// descriptions at every UI scale. FITTEST caught it (textEllipsized, WARROOM, @90/100/110%).
    /// So a heat-gated unlock NEVER takes card space: it is a 24px ledger row until bought, after
    /// which it becomes an ordinary OWNED receipt. One row is what the 8px of slack can buy, and it
    /// is also the column's own NEXT UNLOCK idiom applied to the second axis — the next step, plus
    /// a count of what stands behind it. See docs/DEVLOG.md §THE SECOND AXIS.
    public static (int panelH, int pitch, int cardH, int descRows, int bodySize, int drawn)
        WarUnlockPlan(int colH, int ownedN, int unownedN, int lockedN = 0)
    {
        int heroH = unownedN > 0 ? 106 : 0;
        int compactN = Math.Max(0, unownedN - 1);
        int ledgerN = ownedN + lockedN;
        int panelH = Math.Min(colH, 44 + heroH + compactN * 70 + ledgerN * 24 + 8);
        int rowY = 44 + heroH;
        int room = (panelH - 8) - rowY - ledgerN * 24;
        int pitch = 70, cardH = 62, descRows = CardBodyRows, bodySize = CardBodySize;
        if (compactN > 0 && compactN * pitch - 8 > room)
        {
            pitch = Math.Max(26, room / compactN);
            cardH = Math.Max(20, pitch - 6);      // 6, not 8: a fresh profile's four cards have room for both rows at 120% text then
            // W9 REVIEW FIX — THE 12px SMALL-TEXT FLOOR IS A HARD RULE, and the first cut broke it on
            // the very screen this repair exists for. At 0 owned / 6 unowned the plan lands
            // cardH = 49 -> descRows = 1, and the old code then asked FitWrap to squeeze a whole
            // sentence into ONE row: FitWrap's floor is CardBodyMinSize = 10, NOT 12, so five of six
            // unlock descriptions rendered at 10px — in the one profile state every new player is in.
            // A compressed row now keeps CardBodySize (12) and ELLIPSIZES through Clip instead of
            // shrinking below the floor; when even one 12px row will not fit the card, the body is
            // dropped entirely rather than painted at sub-floor type. A name + BUY chip is legible
            // and honest; 10px type is neither, and the description still reads in full on the
            // NEXT UNLOCK hero card as each entry becomes the cheapest.
            descRows = cardH >= 27 + 2 * TextRow(13) ? CardBodyRows
                     : cardH >= 27 + TextRow(13)     ? 1
                     : 0;
        }
        int drawn = 0;
        for (int i = 0; i < compactN; i++)
        {
            if (rowY + cardH > panelH) break;
            drawn++; rowY += pitch;
        }
        return (panelH, pitch, cardH, descRows, bodySize, drawn);
    }

    // P18: the NEXT COMMISSION row the pointer is over this frame (DrawWarUnlocks sets it,
    // DrawWarRoom paints and clears it after the footer so the card is never overdrawn).
    static MetaUnlock? _warCommHover;
    static Vector2 _warCommHoverAt;

    static void DrawWarUnlocks(Game g, Game.WarRoomProfile p, int x, int y, int w, int h, float anim)
    {
        WarRoomBuyBtns.Clear();
        if (anim <= 0f) return;
        DrawWarPanel(new Rectangle(x, y, w, h), "UNLOCKS", Pal.Good, anim);
        int rowY = y + 44;

        // W12: the column leads with a NEXT UNLOCK preview — the cheapest unowned unlock, with a
        // live salvage-progress bar toward its price. The rest of the catalogue (incl. W9's
        // CROSS-TRAINING / QUARTERMASTER / STANDING RESERVE) lists below; OWNED entries collapse
        // to one-line receipts so the column stays a shop, not a ledger.
        // P18: a heat-gated unlock is never the NEXT UNLOCK hero and never a compact card — it is a
        // ledger row (see WarUnlockPlan for the 8px that decided that). Two reasons beyond space: a
        // hero card carries a salvage progress bar, and a bar filling toward a purchase the profile
        // is not allowed to make would be the kind of lie this project keeps having to repair; and
        // the axis reads as an axis when it has its own line, not when it is shuffled in by price.
        MetaUnlock? next = null;
        int nextCost = int.MaxValue;
        foreach (var u in MetaProg.ListedUnlocks())
            if (!p.Unlocks.Contains((int)u) && !MetaProg.IsHeatGated(u) && MetaProg.UnlockCost(u) < nextCost)
            { next = u; nextCost = MetaProg.UnlockCost(u); }

        if (next.HasValue)
        {
            var u = next.Value;
            bool afford = p.Salvage >= nextCost;
            var card = new Rectangle(x + 12, rowY, w - 24, 96);
            Raylib.DrawRectangleRounded(card, 0.08f, 6, Raylib.Fade(Pal.RGBA(24, 22, 12), 0.92f * anim));
            Raylib.DrawRectangleLinesEx(card, 1.4f, Raylib.Fade(Pal.VipGold, 0.75f * anim));
            Cfg.Text("NEXT UNLOCK", new Vector2(card.X + 12, card.Y + 7), 12, 1f, Raylib.Fade(Pal.VipGold, anim));
            Cfg.Text(MetaProg.UnlockName(u), new Vector2(card.X + 12, card.Y + 22), 16, 1f, Raylib.Fade(Pal.Txt, anim));
            // R2 FIX 3: `li < 2` silently DROPPED a third row's words at 120%. Shrink to fit instead.
            int nuW = (int)card.Width - 24;
            int nuFs = FitWrap(MetaProg.UnlockDesc(u), CardBodySize, CardBodyMinSize, nuW, CardBodyRows);
            var descLines = WrapText(MetaProg.UnlockDesc(u), nuFs, nuW);
            for (int li = 0; li < descLines.Count && li < CardBodyRows; li++)
                Cfg.Text(descLines[li], new Vector2(card.X + 12, card.Y + 44 + li * TextRow(13)), nuFs, 1f, Raylib.Fade(Pal.TxtDim, anim));
            // salvage progress toward the price + the BUY chip
            var bar = new Rectangle(card.X + 12, card.Y + 76 + 2 * (TextRow(13) - 13), card.Width - 116, 8);   // under the text rows, which grow with the text size
            Raylib.DrawRectangleRounded(bar, 0.5f, 4, Raylib.Fade(Pal.RGBA(10, 15, 21), anim));
            float bfrac = Util.Clamp(p.Salvage / (float)Math.Max(1, nextCost), 0f, 1f);
            if (bfrac > 0f)
                Raylib.DrawRectangleRounded(new Rectangle(bar.X, bar.Y, bar.Width * bfrac, bar.Height), 0.5f, 4,
                    Raylib.Fade(afford ? Pal.Good : Pal.VipGold, anim));
            string bank = afford ? "READY" : $"{p.Salvage}/{nextCost}";
            var chip = new Rectangle(card.X + card.Width - 92, card.Y + card.Height - 28, 80, 20);
            bool hover = afford && Raylib.CheckCollisionPointRec(Mouse(), chip);
            Color chipCol = afford ? (hover ? Pal.Good : Pal.RGBA(30, 44, 34)) : Pal.RGBA(26, 22, 16);
            Raylib.DrawRectangleRounded(chip, 0.3f, 6, Raylib.Fade(chipCol, anim));
            Raylib.DrawRectangleLinesEx(chip, 1f, Raylib.Fade(afford ? Pal.Good : Pal.VipGold, 0.6f * anim));
            CenterText(afford ? Game.Asks("buy" + u) ? "SURE?" : $"BUY {nextCost}" : bank, chip, 12, Raylib.Fade(afford ? Pal.Txt : Pal.VipGold, anim));
            WarRoomBuyBtns.Add((u, chip));
            rowY += 106;
        }

        // remaining unowned unlocks: compact cards.
        // W9 THE REPAIR — SIZE THE ROWS TO THE ROOM instead of `break`ing off the end of the list.
        // On a FRESH PROFILE (0 owned) the six-entry catalogue wants 44 + 106 + 5*70 + 8 = 508px in a
        // 446px column, so the old overflow `break` fired on the FIFTH compact card and silently
        // dropped STANDING RESERVE — no card, no BUY chip, no scroll bar, no "+N more". And because
        // the break preceded WarRoomBuyBtns.Add, no hit-rect was published either, so it was
        // UNBUYABLE, not merely off-screen: a permanent unlock the player banks salvage toward, third
        // cheapest in the game, invisible in the one profile state every new player is in. (The
        // harness could never photograph it — DebugWarRoom hard-codes a 2-owned demo profile, which
        // is exactly the configuration that fits.)
        // Shrinking the pitch keeps every entry present and clickable, and degrades gracefully as the
        // catalogue grows: full 62px cards with two description rows while they fit, then ONE row at
        // the 12px floor with an ellipsis, then a name + BUY ledger row with no body at all.
        // NOTE (W9 review): the first cut of this comment claimed "description text still goes
        // through FitWrap, so the 12px floor is untouched". That was FALSE in both halves — FitWrap's
        // floor is CardBodyMinSize = 10, and on a fresh profile it duly painted five of six
        // descriptions at 10px. The compressed rows no longer go through FitWrap at all.
        // `owned * 24` is reserved for the receipts below.
        int ownedRows = 0, unownedRows = 0, commissionRows = 0;
        foreach (var u in MetaProg.ListedUnlocks())
            if (p.Unlocks.Contains((int)u)) ownedRows++;
            else if (MetaProg.IsHeatGated(u)) commissionRows++;
            else unownedRows++;
        var plan = WarUnlockPlan(h, ownedRows, unownedRows, Math.Min(1, commissionRows));
        int pitch = plan.pitch, cardH = plan.cardH, descRows = plan.descRows;
        foreach (var u in MetaProg.ListedUnlocks())
        {
            if (p.Unlocks.Contains((int)u) || (next.HasValue && u == next.Value)) continue;
            if (MetaProg.IsHeatGated(u)) continue;   // P18: the COMMISSION ledger row below
            if (rowY + cardH > y + h) break;   // true safety net; with the pitch above it should never fire
            int cost = MetaProg.UnlockCost(u);
            bool afford = p.Salvage >= cost;
            var card = new Rectangle(x + 12, rowY, w - 24, cardH);
            Raylib.DrawRectangleRounded(card, 0.10f, 6, Raylib.Fade(Pal.RGBA(14, 20, 28), 0.9f * anim));
            Raylib.DrawRectangleLinesEx(card, 1f, Raylib.Fade(Pal.PanelBd, 0.6f * anim));
            Cfg.Text(MetaProg.UnlockName(u), new Vector2(card.X + 12, card.Y + 7), 14, 1f, Raylib.Fade(Pal.Txt, anim));
            int cuW = (int)card.Width - 24;
            if (descRows > 0)
            {
                // W9 REVIEW FIX: only the UNCOMPRESSED card may run the shrink-to-fit fitter (whose
                // floor is CardBodyMinSize = 10). A compressed card paints at the 12px floor and
                // ellipsizes below, so no unlock description is ever rendered at sub-floor type.
                int cuFs = descRows >= CardBodyRows
                    ? FitWrap(MetaProg.UnlockDesc(u), CardBodySize, CardBodyMinSize, cuW, descRows)   // R2 FIX 3
                    : plan.bodySize;
                var dl = WrapText(MetaProg.UnlockDesc(u), cuFs, cuW);
                for (int li = 0; li < dl.Count && li < descRows; li++)
                {
                    // W9: on the LAST row we are allowed to paint, ellipsize rather than cutting a
                    // word in half — a shrunk row still has to read as a finished sentence or a
                    // deliberate "there's more", never as a rendering accident.
                    bool last = li == descRows - 1 && dl.Count > descRows;
                    string row = last ? Clip(dl[li] + " " + string.Join(" ", dl.GetRange(li + 1, dl.Count - li - 1)), cuFs, cuW)
                                      : dl[li];
                    Cfg.Text(row, new Vector2(card.X + 12, card.Y + 27 + li * TextRow(13)), cuFs, 1f, Raylib.Fade(Pal.TxtDim, anim));
                }
            }
            var chip = new Rectangle(card.X + card.Width - 82, card.Y + 5, 70, 18);
            bool hover = afford && Raylib.CheckCollisionPointRec(Mouse(), chip);
            Color chipCol = afford ? (hover ? Pal.Good : Pal.RGBA(30, 44, 34)) : Pal.RGBA(30, 24, 24);
            Raylib.DrawRectangleRounded(chip, 0.3f, 6, Raylib.Fade(chipCol, anim));
            Raylib.DrawRectangleLinesEx(chip, 1f, Raylib.Fade(afford ? Pal.Good : Pal.Foe, 0.6f * anim));
            CenterText(Game.Asks("buy" + u) ? "SURE?" : $"BUY {cost}", chip, 12, Raylib.Fade(afford ? Pal.Txt : Pal.TxtDim, anim));
            WarRoomBuyBtns.Add((u, chip));   // hit-testable regardless of affordability (Game refuses)
            rowY += pitch;
        }

        // P18 "THE SECOND AXIS": the LOCKED heat-gated entries, as one-line signposts. They name the
        // rung that opens them, so the WAR ROOM answers "what does the ladder still pay me?" on the
        // screen where the question is asked. Each still publishes a hit-rect — the existing
        // invariant is that EVERY unowned unlock has one — and Game.TryBuyUnlock refuses it with the
        // shop's own "no" cue, so a click is answered instead of swallowed.
        // ── P18 "THE SECOND AXIS": the NEXT COMMISSION ────────────────────────────────────────
        // One row: the unowned heat-gated unlock with the lowest rung, plus a count of what stands
        // behind it. It reads BUY <cost> once the rung has been cleared and CLEAR HEAT n before —
        // so the row is the answer to "the shop is empty, what does the ladder still pay me?", and
        // it is the same row either way, which is what makes clearing a rung visibly change it.
        // It always publishes a hit-rect (the standing invariant is that every unowned unlock has
        // one); Game.TryBuyUnlock answers a locked click with the shop's own "no" cue.
        MetaUnlock? nextComm = null; int commBehind = 0;
        foreach (var u in MetaProg.ListedUnlocks())
        {
            if (p.Unlocks.Contains((int)u) || !MetaProg.IsHeatGated(u)) continue;
            if (!nextComm.HasValue || MetaProg.UnlockHeatGate(u) < MetaProg.UnlockHeatGate(nextComm.Value))
            { if (nextComm.HasValue) commBehind++; nextComm = u; }
            else commBehind++;
        }
        if (nextComm.HasValue && rowY <= y + h - 26)
        {
            var u = nextComm.Value;
            bool met = MetaProg.UnlockHeatMet(u, p.BestHeatWon);
            int cost = MetaProg.UnlockCost(u);
            bool afford = met && p.Salvage >= cost;
            Color mark = met ? Pal.Good : Pal.VipGold;
            Raylib.DrawRectangleLinesEx(new Rectangle(x + 16, rowY + 3, 10, 10), 1.2f, Raylib.Fade(mark, 0.85f * anim));
            string nm = MetaProg.UnlockName(u) + (commBehind > 0 ? $"  (+{commBehind} more)" : "");
            Cfg.Text(nm, new Vector2(x + 34, rowY), 13, 1f, Raylib.Fade(met ? Pal.Txt : Pal.TxtDim, 0.9f * anim));
            string right = met ? $"BUY {cost}" : $"CLEAR HEAT {MetaProg.UnlockHeatGate(u)}";
            float rw = Cfg.Measure(right, 12, 1f).X;
            var commChip = new Rectangle((int)(x + w - 20 - rw), rowY, rw + 8, 18);
            if (met)
            {
                bool hov = afford && Raylib.CheckCollisionPointRec(Mouse(), commChip);
                Raylib.DrawRectangleRounded(commChip, 0.3f, 6, Raylib.Fade(hov ? Pal.Good : Pal.RGBA(24, 34, 30), anim));
            }
            Cfg.Text(right, new Vector2((int)(x + w - 16 - rw), rowY + 2), 12, 1f,
                     Raylib.Fade(met ? (afford ? Pal.Good : Pal.TxtDim) : Pal.VipGold, 0.9f * anim));
            WarRoomBuyBtns.Add((u, commChip));
            // The row has no body text (24px is all the column's 8px of slack can buy — see
            // WarUnlockPlan), so the DESCRIPTION lives in a hover card. Without it a commission is
            // a name and a price with no statement of what it does, and the WAR ROOM is the only
            // screen in the game where an unlock is described at all.
            var commRow = new Rectangle(x + 12, rowY - 2, w - 24, 22);
            if (Raylib.CheckCollisionPointRec(Mouse(), commRow))
            {
                _warCommHover = u;
                _warCommHoverAt = new Vector2(x - 316, rowY - 52);
            }
            rowY += 24;
        }

        // owned unlocks: one-line receipts
        foreach (var u in MetaProg.ListedUnlocks())
        {
            if (!p.Unlocks.Contains((int)u)) continue;
            if (rowY > y + h - 26) break;
            var mk = new Rectangle(x + 16, rowY + 3, 10, 10);
            Raylib.DrawRectangleRounded(mk, 0.3f, 4, Raylib.Fade(Pal.Good, 0.9f * anim));
            Cfg.Text(MetaProg.UnlockName(u), new Vector2(x + 34, rowY), 13, 1f, Raylib.Fade(Pal.Txt, 0.8f * anim));
            string own = "OWNED";
            float ow = Cfg.Measure(own, 12, 1f).X;
            Cfg.Text(own, new Vector2((int)(x + w - 16 - ow), rowY + 2), 12, 1f, Raylib.Fade(Pal.Good, 0.75f * anim));
            rowY += 24;
        }
    }

    /// Left dossier column: the SURVIVING SQUAD roster (name/nickname, rank, kills, a trait),
    /// with the top-kills soldier flagged MVP. Part of the run-summary payoff card.
    /// RESONANCE C1 — gather the end card's own numbers into Voice.RunFacts and ask for the
    /// epilogue. Pure read: every field below is already on screen somewhere on this card, which
    /// is the point — the epilogue NARRATES the telemetry, it never invents any. Returns null for
    /// the three non-campaign modes and for a card with no run behind it.
    static (string cls, int n) TopKiller(Game g)
    {
        string topCls = null; int topN = 0;
        foreach (var kv in g.DeathsByClass)
            if (kv.Key != "?" && (kv.Value > topN ||
                (kv.Value == topN && topCls != null && string.CompareOrdinal(kv.Key, topCls) < 0)))
            { topCls = kv.Key; topN = kv.Value; }
        return (topCls, topN);
    }

    static System.Collections.Generic.List<string> BuildEpilogue(Game g, Run run, bool win, int mission, Unit mvp, int totalKills, int survivors)
    {
        if (run == null || g.Mode != GameMode.Campaign) return null;

        // the archetype that killed the most soldiers this run (same source as the CAUSE OF DEATH
        // line above; "?" buckets DoT/environment/friendly fire and is not a name worth telling).
        var (topCls, topN) = TopKiller(g);

        // the finale kit's named boss — only spoken on a win, where it is the thing that fell last.
        string boss = null;
        if (win && run.Map != null && run.Map.Count > 0)
            boss = Run.FinaleBossName(run.Map[run.Map.Count - 1].Faction);

        return Voice.Epilogue(new Voice.RunFacts
        {
            Win = win,
            Missions = win ? Run.MaxMissions : Math.Max(0, mission - 1),
            MapSeed = run.MapSeed,
            Heat = run.HeatLevel,
            Kills = totalKills,
            Survivors = survivors,
            MvpName = mvp != null && mvp.Kills > 0 ? mvp.Name : null,
            MvpKills = mvp?.Kills ?? 0,
            TopEnemyName = topCls != null && topN > 0 ? Codex.NameFor(topCls) : null,
            TopEnemyCls = topCls,
            TopEnemyKills = topN,
            BossName = boss,
            Memorial = run.Memorial,
        });
    }

    static void DrawSurvivorPanel(Game g, Run run, Unit mvp, int x, int y, int w, int h, float anim)
    {
        if (anim <= 0f) return;
        var panel = new Rectangle(x, y, w, h);
        Raylib.DrawRectangleRounded(panel, 0.06f, 8, Raylib.Fade(Pal.Panel, 0.90f * anim));
        Raylib.DrawRectangleLinesEx(panel, 1.2f, Raylib.Fade(Pal.Good, 0.40f * anim));
        Cfg.Text("SURVIVING SQUAD", new Vector2(x + 14, y + 12), 15, 1f, Raylib.Fade(Pal.Good, anim));
        // W5 THE DOORS: say what surviving is FOR. The reserve is the run-to-run half of pillar 3
        // and the end card never named it. The count is Game.EndReserve — the measured delta of
        // SaveGame.VeteranCount() across the award — so it can never claim more than landed.
        int hdrDrop = 0;
        if (g != null && g.EndReserve > 0)
        {
            string res = $"{g.EndReserve} JOIN THE RESERVE - recallable at the next draft";
            Cfg.Text(res, new Vector2(x + 14, y + 31), 12, 1f, Raylib.Fade(Pal.Good, 0.80f * anim));
            hdrDrop = 20;
        }

        var squad = run?.Squad;
        int rowY = y + 40 + hdrDrop;
        int shown = 0;
        if (squad != null)
        {
            // six come home and four rows fit: then two columns
            int heads = squad.Count(u => u is { IsVip: false, Alive: true }), rowH = 17 + TextRow(15), room = y + h - 4 - rowY, pitch = 34;
            int top = rowY, full = w, left = x; bool two = heads * pitch - (pitch - rowH) > room;
            if (two) { w = full / 2; pitch = Math.Clamp(room / ((heads + 1) / 2), 30, 34); }
            int fit = Math.Max(1, (room - rowH) / pitch + 1);
            foreach (var u in squad)
            {
                if (u is not { IsVip: false, Alive: true }) continue;
                if (two && shown == fit) { x = left + full / 2; rowY = top; }
                if (rowY + rowH > y + h - 3) break;
                bool isMvp = u == mvp && u.Kills > 0;
                float a = anim;
                // FUL-12: the board's class glyph leads the row (same silhouette language as the
                // roster/draft), so WHO came home reads by shape before the name is even parsed.
                Renderer.DrawCodexGlyph(u.Cls, new Vector2(x + 26, rowY + 13), Raylib.Fade(isMvp ? Pal.VipGold : Pal.Friend, a), 0.9f);
                // name + nickname
                string nm = u.FullName;
                Cfg.Text(nm, new Vector2(x + 44, rowY), 15, 1f, Raylib.Fade(isMvp ? Pal.VipGold : Pal.Txt, a));
                float nmw = Cfg.Measure(nm, 15, 1f).X;
                if (isMvp)
                    Cfg.Text("MVP", new Vector2(x + 44 + nmw + 8, rowY + 2), 12, 1f, Raylib.Fade(Pal.VipGold, a));
                // rank + a trait code on a dim sub-line
                bool recall = g != null && g.EndReserve > 0 && u.Rank >= 1; string rc = $"recall {MetaProg.RecallCost(u.Rank)}";
                float subW = w - 44 - 14 - (recall ? Cfg.Measure(rc, 11, 1f).X + 8 : 0);
                string trait = u.Traits != null && u.Traits.Count > 0 ? "  " + TraitDef.Name(u.Traits[0]) : "", shortRank = Run.RankShort[Util.Clamp(u.Rank, 0, Run.RankShort.Length - 1)];
                string sub = new[] { $"{u.RankName} {u.Cls}{trait}", $"{shortRank} {u.Cls}{trait}", $"{u.RankName} {u.Cls}", $"{shortRank} {u.Cls}", u.Cls }.FirstOrDefault(t => Cfg.Measure(t, 12, 1f).X <= subW) ?? Clip(u.Cls, 12, (int)subW);
                Cfg.Text(sub, new Vector2(x + 44, rowY + 17), 12, 1f, Raylib.Fade(Pal.TxtDim, a));
                // kills, right-aligned
                string ks = $"{u.Kills} K";
                float kw = Cfg.Measure(ks, 14, 1f).X;
                Cfg.Text(ks, new Vector2(x + w - 14 - kw, rowY + 4), 14, 1f, Raylib.Fade(Pal.Friend, a));
                // W5: what it costs to call them back. Only for soldiers who actually enshrined
                // (Rank >= 1 is the reserve gate) and only when some of them did — a MERCENARY
                // CLAUSE run banks no reserve, so quoting a price there would be a lie.
                if (recall)
                {
                    float rw = Cfg.Measure(rc, 11, 1f).X;
                    Cfg.Text(rc, new Vector2(x + w - 14 - rw, rowY + 20), 11, 1f, Raylib.Fade(Pal.TxtDim, 0.9f * a));
                }
                rowY += pitch;
                shown++;
            }
        }
        if (shown == 0)
            Cfg.Text("- no survivors -", new Vector2(x + 14, rowY), 13, 1f, Raylib.Fade(Pal.TxtDim, anim));
    }

    /// Right dossier column: the KIA MEMORIAL — the soldiers lost across the whole run, with
    /// rank/class + the mission they fell on. Honours attrition; reads from Run.Memorial.
    static void DrawMemorialPanel(Run run, bool drill, int x, int y, int w, int h, float anim)
    {
        if (anim <= 0f) return;
        var panel = new Rectangle(x, y, w, h);
        Raylib.DrawRectangleRounded(panel, 0.06f, 8, Raylib.Fade(Pal.Panel, 0.90f * anim));
        Raylib.DrawRectangleLinesEx(panel, 1.2f, Raylib.Fade(Pal.Foe, 0.40f * anim));
        var mem = run?.Memorial;
        int count = mem?.Count ?? 0;
        Cfg.Text($"KIA MEMORIAL  ({count})", new Vector2(x + 14, y + 12), 15, 1f, Raylib.Fade(Pal.Foe, anim));

        int rowY = y + 40;
        if (count == 0)
        {
            Cfg.Text("- no losses -", new Vector2(x + 14, rowY), 13, 1f, Raylib.Fade(Pal.Good, 0.85f * anim));
            Cfg.Text("The whole squad came home.", new Vector2(x + 14, rowY + 20), 12, 1f, Raylib.Fade(Pal.TxtDim, anim));
            return;
        }
        // Show the most recent fallen first; cap to what fits, with an overflow tally.
        int maxRows = (h - 50) / 34;
        int start = Math.Max(0, count - maxRows);
        for (int i = count - 1; i >= start; i--)
        {
            var f = mem[i];
            // FUL-12: class glyph in memorial red — the fallen keep their silhouette identity.
            Renderer.DrawCodexGlyph(f.Cls, new Vector2(x + 26, rowY + 13), Raylib.Fade(Pal.Foe, 0.75f * anim), 0.9f);
            Cfg.Text(f.Name, new Vector2(x + 44, rowY), 15, 1f, Raylib.Fade(Pal.Txt, 0.92f * anim));
            string sub = $"{f.Rank} {f.Cls}{(drill ? "" : $"  -  fell on mission {f.Mission}")}";
            Cfg.Text(sub, new Vector2(x + 44, rowY + 17), 12, 1f, Raylib.Fade(Pal.TxtDim, anim));
            rowY += 34;
        }
        if (start > 0)
            Cfg.Text($"+ {start} more", new Vector2(x + 14, rowY), 12, 1f, Raylib.Fade(Pal.Foe, 0.8f * anim));
    }

    /// In-card celebratory confetti (win only): a deterministic drifting fountain of cheerful
    /// specks rendered straight from time (no particle state) so it animates without touching
    /// the live Fx system. Tasteful: low count, low alpha, behind the title text.
    static readonly Color[] _endConfetti =
    {
        Pal.Good, Pal.Friend, Pal.VipGold, Pal.Accent, Pal.RGBA(120, 220, 255),
    };
    static void DrawCardConfetti(float t)
    {
        int W = Cfg.ScreenW;
        const int N = 60;
        for (int i = 0; i < N; i++)
        {
            // frozen per-speck constants from the index -> deterministic, no allocation
            float fx = (i * 97 % 100) / 100f;           // 0..1 horizontal slot
            float phase = (i * 53 % 100) / 100f;        // fall phase offset
            float speed = 0.5f + (i * 31 % 100) / 100f * 0.7f;
            float sway = 18f + (i * 17 % 40);
            float prog = (t * speed * 0.18f + phase) % 1f;       // 0 (top) -> 1 (bottom)
            float yy = prog * (Cfg.ScreenH + 40) - 20;
            float xx = fx * W + MathF.Sin(t * 1.3f + i) * sway;
            float fade = 0.16f * (1f - prog);                    // brightest at top, fades down
            var col = _endConfetti[i % _endConfetti.Length];
            float sz = 2.5f + (i % 3);
            Raylib.DrawCircleV(new Vector2(xx, yy), sz, Raylib.Fade(col, fade));
        }
    }

    /// The run-scoped BOON pick (Wave 3): a pick-1-of-3 doctrine card shown in the barracks before
    /// the campaign-map node choice. Boons last the whole run (discarded at run end) and stack, so
    /// every run develops a different character. Cards are clickable (rects cached in BoonBtns).
    // ── THE FIT — the MID-RUN doctrine card sizes to its own text, exactly as the DRAFT one does.
    //
    // W5-FIX-2 content-sized the doctrine card on the draft screen and gated it (CHROMETEST leg C).
    // This screen draws the SAME sixteen descriptions from a second, older call site that kept a
    // literal 188 px box: FIELD DRILLS (98 chars, the catalogue's only description over 60) wrapped
    // to four lines whose last one landed ON the "[ CHOOSE ]" call-to-action at the DEFAULT text
    // size, and to five at 120%. Same authored string, same defect, different code path — which is
    // why the gate below asserts every boon against the box that DRAWS it rather than against the
    // one screen a screenshot happened to catch.
    public const int BoonOfferCardW = 300, BoonOfferGap = 22, BoonOfferMinH = 188;
    public const int BoonOfferBodyTop = 86, BoonOfferFs = 14, BoonOfferPadB = 12;
    public const int BoonOfferChooseUp = 30;          // [ CHOOSE ] baseline = cardH - this
    public static int BoonOfferLineH => BoonOfferFs + 6;                 // WrapLines' own step
    public static int BoonOfferBodyW => BoonOfferCardW - 36;
    public static int BoonOfferLineCount(Boon b)
        => WrapLines(BoonDef.Desc(b), BoonOfferBodyW, BoonOfferFs, 0).Count;
    /// Where the LAST body line's ink actually lands, through the real font at the live UI scale —
    /// measured, not re-derived from the constants the height formula uses (W5-FIX's lesson: a
    /// test that recomputes the sizer's own arithmetic cannot fail).
    public static float BoonOfferInkBottom(Boon b)
        => BoonOfferBodyTop + (Math.Max(1, BoonOfferLineCount(b)) - 1) * BoonOfferLineH
         + Cfg.Measure(BoonDef.Desc(b), BoonOfferFs, 1f).Y;
    public static int BoonOfferCardH(int lines)
        => OldFit ? BoonOfferMinH
         : Math.Max(BoonOfferMinH, BoonOfferBodyTop + Math.Max(1, lines) * BoonOfferLineH
                                 + BoonOfferPadB + BoonOfferChooseUp);

    static void DrawBoonOffer(Game g, Run run)
    {
        Raylib.DrawRectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH, Raylib.Fade(Pal.RGBA(5, 8, 11), 0.9f));
        int n = run.BoonOffer.Count;
        int cw = BoonOfferCardW, gap = BoonOfferGap;
        // the row is even: every card takes the height the TALLEST description needs
        int bLines = 1;
        foreach (var b0 in run.BoonOffer) bLines = Math.Max(bLines, BoonOfferLineCount(b0));
        int ch = BoonOfferCardH(bLines);
        bool anyWorks = run.BoonOffer.Any(b => (Synergy.WorksWith(run, UpIds.Of(b)) ?? Specialist.Helps(run, UpIds.Of(b))) != null);
        if (anyWorks) ch += WorksRows * WorksRow + 6;
        bool lines = Specialist.Begun(run);
        if (lines) ch += WorksRows * WorksRow + 6;
        int totalW = n * cw + (n - 1) * gap;
        int x0 = Cfg.ScreenW / 2 - totalW / 2;
        int y0 = Cfg.ScreenH / 2 - ch / 2 - 10;

        string title = "FIELD DOCTRINE";
        var about = lines ? WrapText(Specialist.Short, 14, totalW) : new(); int up = about.Count * TextRow(20);
        Cfg.TitleText(title, new Vector2(Cfg.ScreenW / 2 - (int)Cfg.TitleMeasure(title, 34, 1f).X / 2, y0 - 76 - up), 34, 1f, Pal.VipGold);
        string sub = "CHOOSE ONE FOR THE SQUAD  -  it lasts the whole run";
        Cfg.Text(sub, new Vector2(Cfg.ScreenW / 2 - (int)Cfg.Measure(sub, 14, 1f).X / 2, y0 - 34 - up), 14, 1f, Pal.TxtDim);
        for (int i = 0; i < about.Count; i++) Cfg.Text(about[i], new Vector2(Cfg.ScreenW / 2 - (int)Cfg.Measure(about[i], 14, 1f).X / 2, y0 - 8 - up + i * TextRow(20)), 14, 1f, Pal.Txt);

        var mouse = Mouse();
        for (int i = 0; i < n; i++)
        {
            var boon = run.BoonOffer[i];
            var r = new Rectangle(x0 + i * (cw + gap), y0, cw, ch);
            bool picked = PickedCard.Width > 0, hover = Raylib.CheckCollisionPointRec(mouse, r) && (!picked || r.Equals(PickedCard));      // one card is lit: the picked one, wherever the pointer has been left
            PanelShadow(r, 1f);
            Raylib.DrawRectangleRounded(r, 0.06f, 8, hover || r.Equals(PickedCard) ? Pal.RGBA(26, 36, 48) : Pal.Panel);
            Raylib.DrawRectangleLinesEx(r, hover || r.Equals(PickedCard) ? 2.5f : 1.5f, r.Equals(PickedCard) ? Pal.Good : hover ? Pal.VipGold : Pal.PanelBd);
            Cfg.Text(BoonDef.Name(boon), new Vector2((int)r.X + 18, (int)r.Y + 34), 22, 1f, Pal.Txt);
            // description (word-wrapped)
            foreach (var (line, dy) in WrapLines(BoonDef.Desc(boon), BoonOfferBodyW, BoonOfferFs, 0))
                Cfg.Text(line, new Vector2((int)r.X + 18, (int)r.Y + BoonOfferBodyTop + dy), BoonOfferFs, 1f, Pal.TxtDim);
            float foot = r.Y + ch - BoonOfferChooseUp - 6;
            string whose = lines ? Specialist.DoctrineCard(run, UpIds.Of(boon)) : null;
            DrawWorksWith(whose, r.X + 18, BoonOfferBodyW, foot, false, Specialist.Rises(whose) ? Pal.Good : whose?.StartsWith(Specialist.NoStep) == true ? Pal.TxtDim : Pal.Friend);
            var with = Synergy.WorksWith(run, UpIds.Of(boon)); string helps = with == null ? Specialist.Helps(run, UpIds.Of(boon)) : null;
            DrawWorksWith(with ?? (lines ? helps : helps?.Replace("STILL ", "")), r.X + 18, BoonOfferBodyW, foot - (lines ? WorksRows * WorksRow : 0), false, helps?.StartsWith("STILL") == true ? Pal.Good : null);
            Cfg.Text(r.Equals(PickedCard) ? $"{TakeItKey} [{i + 1}]" : $"CHOOSE [{i + 1}]", new Vector2((int)r.X + 18, (int)r.Y + ch - BoonOfferChooseUp), BoonOfferFs, 1f, hover || r.Equals(PickedCard) ? Pal.Good : Pal.Accent);
            BoonBtns.Add((boon, r));
        }

        // active boons so far (a small strip beneath)
        if (run.ActiveBoons.Count > 0)
        {
            var have = WrapText("YOU HAVE: " + string.Join(", ", run.ActiveBoons.Select(BoonDef.Name)), 13, Cfg.ScreenW - 80);
            for (int i = 0; i < Math.Min(2, have.Count); i++) Cfg.Text(have[i], new Vector2(Cfg.ScreenW / 2 - (int)Cfg.Measure(have[i], 13, 1f).X / 2, y0 + ch + (have.Count > 1 ? 16 + i * 17 : 24)), 13, 1f, Pal.Accent);
        }
        foreach (var (boon, r) in BoonBtns)                           // under the pointer: what the abilities named on the card do
            if (Raylib.CheckCollisionPointRec(Mouse(), r) && Synergy.PartnerTexts(run, UpIds.Of(boon), null) is { Length: > 0 } says) FootNote(says, Cfg.ScreenW / 2, y0 + ch + 52, 900);
    }

    /// Greedy word-wrap helper: returns (line, yOffset) pairs for `text` within `width` px at `size`.
    // W5: the CONCEALED pill's pulse envelope, as ONE expression the renderer and
    // SIGHTLINE_CHROMETEST both read — a test that re-implements the curve it is guarding proves
    // nothing. Floor 0.56, ceiling 1.00: it still breathes, but the state never reads as "off".
    /// Off-switch for all three W5 chrome repairs (SIGHTLINE_OLDCHROME=1 restores the pre-W5
    /// action-bar order, pill envelope and fixed doctrine-card height), so SIGHTLINE_CHROMETEST is
    /// falsifiable without reverting the tree. Default OFF.
    public static readonly bool OldChrome = Environment.GetEnvironmentVariable("SIGHTLINE_OLDCHROME") == "1";

    /// Off-switch for wave THE FIT's five text-scale repairs (SIGHTLINE_OLDFIT=1 restores the
    /// fixed-pixel geometry each one replaced: the 300px draft card, the 188px FIELD DOCTRINE
    /// card, the armory price on the blurb's own band, the unbounded HALL OF FAME legend line and
    /// the literal 190/280px draft button plates). SIGHTLINE_FITTEST fails on every one of them,
    /// so the gate is falsifiable without reverting the tree. Default OFF.
    public static readonly bool OldFit = Environment.GetEnvironmentVariable("SIGHTLINE_OLDFIT") == "1";
    static float PulseMid => OldChrome ? 0.55f : 0.78f;
    static float PulseAmp => OldChrome ? 0.45f : 0.22f;
    public static float ConcealPulseFloor => PulseMid - PulseAmp;
    public static float ConcealPulseCeil => PulseMid + PulseAmp;
    public static float ConcealPulse(float t) => PulseMid + PulseAmp * MathF.Sin(t * 3.5f);

    /// W5 CHROMETEST seams: the draft card's geometry, so the test measures the SAME numbers the
    /// renderer lays out with rather than a copy of them. The operator blurb sits on its own row
    /// ABOVE the class-glyph disc (that is the repair for audit newplayer-6's second half), so
    /// the assertion is a VERTICAL clearance plus a width that fits the longest authored blurb —
    /// not a horizontal inset, which is what the disc used to force.
    public const int DraftCardH = 150, DraftGridGap = 24;
    public const int DraftBlurbTop = 12 + 76, DraftBlurbFs = 12;

    /// THE FIT: the operator card was a literal 300 px while its blurb column (cw-32 = 268 px)
    /// carried a 37-character sentence — 266 px at 100%, i.e. TWO pixels of margin, and 293/320 px
    /// at the 110%/120% text sizes the game ships. W5 moved the class-glyph disc out of the blurb
    /// row and asserted the fit, but only at 100%, so the two larger sizes silently ellipsized
    /// ("picks off th…") on the screen where a player picks their squad for the whole run.
    /// The card now derives its width from the RUN CONTRACT row below it — 3 cards + 2 gaps ==
    /// that row's 1230 px — so the candidate grid stops being the one narrow row on the screen
    /// (the same composition argument, and the same reclaim, W5-FIX-2 made for the doctrine row)
    /// and the blurb column grows 268 -> 362 px. Growing the chrome, not shrinking the writing.
    public static int DraftRowW()
    {
        // B5: the SCREEN's composition row — measured as the full six-card contract row whether or
        // not every contract is on offer. With two retired, a row that tracked the OFFERED count
        // shrank to 924 px and narrowed every candidate card under it until three class blurbs
        // ellipsized at 110%/120% (CHROMETEST + FITTEST caught it). The offered cards centre in it.
        int cn = AllDraftContractCards.Length;
        int cw = Math.Min(222, (Cfg.ScreenW - 48 - (cn - 1) * DraftContractGap) / cn);
        return cn * cw + (cn - 1) * DraftContractGap;
    }
    public static int DraftCardW() => OldFit ? 300 : (DraftRowW() - 2 * DraftGridGap) / 3;
    public static int DraftBlurbWidth() => DraftCardW() - 32;
    public static int DraftBlurbBottom() => DraftBlurbTop + DraftBlurbFs;
    /// The card's other two measured text columns, so the gate covers the whole card and not
    /// just the one line the last wave happened to look at.
    public static int DraftAbilityWidth() => DraftCardW() - 16 - ((int)(GlyphDiscR * 2) + 16);
    public const int DraftAbilityFs = 12;
    public static float DraftGlyphTop() => DraftCardH - (GlyphDiscR + 8) - GlyphDiscR;
    /// Every authored class blurb, so the test can assert none of them ellipsizes.
    public static string[] ClassBlurbsForTest()
        => new[] { ClassBlurb("ASSAULT"), ClassBlurb("RANGER"), ClassBlurb("SHARPSHOOTER"),
                   ClassBlurb("GUNNER"), ClassBlurb("CORPSMAN"), ClassBlurb("?") };

    // W5: the draft card's class-glyph backing disc radius. Named because the operator blurb's
    // wrap width is derived from it — the two must move together or the ring eats the text again.
    const float GlyphDiscR = 20f;

    /// W5: the doctrine card's height for a description that wraps to `lines` lines. The body
    /// starts at y+38 and WrapLines steps 13+6 = 19 px; +10 leaves the last descender clear of the
    /// border. SIGHTLINE_CHROMETEST asserts this against every boon in the catalogue.
    public const int DraftBoonBodyTop = 38, DraftBoonLineH = 19, DraftBoonPadB = 10;
    public const int DraftBoonFs = 13, DraftBoonGap = 22;

    /// W5-FIX (review blocker 2): the doctrine row now spans exactly the same width as the RUN
    /// CONTRACT row directly beneath it (it used to be 932 px against that row's 1230 — the one
    /// mismatched width on the screen). That is a composition fix that happens to pay for itself:
    /// a 395 px card wraps FIELD DRILLS' description in three lines where a 296 px one needed
    /// four at 120% text, and four lines is what pushed the DEPLOY row off the bottom. The height
    /// is reclaimed from the horizontal slack the screen was already wasting.
    public static int DraftBoonCardW() => (DraftRowW() - 2 * DraftBoonGap) / 3;
    public static int DraftBoonCardHeight(int lines)
        => OldChrome ? 74 : Math.Max(74, DraftBoonBodyTop + Math.Max(1, lines) * DraftBoonLineH + DraftBoonPadB);

    /// W5: the wrapped-line count the doctrine card sizer uses, exposed so the self-test measures
    /// the SAME wrap the renderer does rather than a re-implementation of it.
    public static int DraftBoonLineCount(Boon b, int cardW = 0)
        => WrapLines(BoonDef.Desc(b), (cardW > 0 ? cardW : DraftBoonCardW()) - 28, DraftBoonFs, 0).Count;

    /// W5-FIX: where the LAST line of a doctrine description actually lands, measured through the
    /// real font at the real UI scale — not re-derived from the same constants the height formula
    /// uses. CHROMETEST's old assertion compared `need` against `Math.Max(74, need)` and so could
    /// never fail; this one can, and does the moment the 19 px step stops clearing the glyph.
    public static float DraftBoonInkBottom(Boon b, int cardW = 0)
    {
        int lines = DraftBoonLineCount(b, cardW);
        return DraftBoonBodyTop + (Math.Max(1, lines) - 1) * DraftBoonLineH
             + Cfg.Measure(BoonDef.Desc(b), DraftBoonFs, 1f).Y;
    }

    // ── W5-FIX (review blocker 2): the draft screen's VERTICAL STACK, computed in ONE place ────
    //
    // The defect this replaces: W5 made the doctrine card size to its content (74 -> 105 for a
    // 3-line boon, which is what FIELD DRILLS is) and every row below it simply moved down by the
    // difference. `DraftConfirm` derives from the contract row, so at the DEFAULT 100% text size
    // the BACK / DEPLOY / RE-ROLL POOL row was sliced through the middle by the bottom of the
    // screen, and at 120% it was off it entirely — and RE-ROLL POOL has no keyboard alternative,
    // so a squeezed layout made a real control unreachable. One overflow was traded for a worse
    // one.
    //
    // The fix keeps the content-sized card (the sentence is the point) and RECLAIMS the height
    // from the gaps instead, in a fixed order of least harm, with a floor on each. The stack is
    // computed BEFORE anything is drawn, so the candidate grid participates in the reclaim rather
    // than pinning everything below it. `Overflow` is the px the stack STILL cannot fit after
    // every gap has been given up: it is 0 for the whole shipped catalogue at all four text
    // sizes, CHROMETEST asserts that, and the DEPLOY row is additionally hard-clamped on screen
    // so the failure mode of a future copy edit is a tight layout, never an unreachable button.
    public const int DraftConfirmH = 46, DraftBottomPad = 8, DraftBtnGap = 14;

    // ── THE FIT — the draft's bottom row: three plates that are sized by their own labels ──────
    //
    // W5-FIX-2 fixed WHERE this row sits (it was sliced by the bottom of the screen, and clean
    // off it at 120%) and gated that with CHROMETEST. What it did not fix is how WIDE the plates
    // are: RE-ROLL POOL was a literal 190 px carrying a label that measures 216 px at 120%, so
    // the text hung ~13 px past BOTH vertical borders of its own plate — the 'RE' started left of
    // the plate's left edge. DEPLOY was a literal 280 px and its longest state label,
    // "DEPLOY  (PAY nnn SALVAGE)", measures 324 px at 120%.
    //
    // Both are now measured — but from the WIDEST label the button can ever show, never from the
    // one it happens to be showing. A plate that resized as the draft filled up would move BACK
    // and RE-ROLL under the player's cursor, which is exactly the defect CHROMETEST leg (A)
    // exists to forbid on the action bar.
    public const int DraftDeployFs = 18, DraftRerollFs = 13, DraftBackFs = 16, DraftBackHintFs = 12;
    /// Every label the DEPLOY plate can carry, with the widest numbers the fields can hold.
    public static string[] DraftDeployLabels() => new[]
    {
        "DEPLOY", "DEPLOY  (PAY 999 SALVAGE)", "NEED 999 MORE SALVAGE",
        $"SELECT {Game.DraftCap} MORE", "PICK A DOCTRINE", OverSave,
    };
    const string OverSave = "OVERWRITE THE SAVED RUN?";
    public static int DraftConfirmW()
    {
        if (OldFit) return 280;
        float wid = 0f;
        foreach (var s in DraftDeployLabels()) wid = MathF.Max(wid, Cfg.Measure(s, DraftDeployFs, 1f).X);
        return Math.Max(280, (int)wid + 24);
    }
    public static string DraftRerollLabel => $"RE-ROLL POOL  ({MetaProg.DraftRerollCost} SALVAGE)";
    public static int DraftRerollW()
        => OldFit ? 190 : Math.Max(190, (int)Cfg.Measure(DraftRerollLabel, DraftRerollFs, 1f).X + 28);
    public static int DraftBackW()
        => OldFit ? 120
         : Math.Max(120, (int)(Cfg.Measure("BACK", DraftBackFs, 1f).X
                             + Cfg.Measure("[Esc]", DraftBackHintFs, 1f).X) + 26);
    /// The whole row's horizontal extent, so the gate can assert it stays on the canvas.
    public static int DraftBtnRowW() => DraftBackW() + DraftBtnGap + DraftConfirmW() + DraftBtnGap + DraftRerollW();

    /// Squeezable gaps, in the order the layout gives them up (last entry goes first).
    ///   0 grid top · 1 candidate row gap (counts twice) · 2 grid -> doctrine head
    ///   3 doctrine head -> cards · 4 doctrine cards -> contract head · 5 contract head -> cards
    ///   6 contract cards -> info line · 7 info line -> DEPLOY row
    static readonly int[] DraftGapNat = { 134, 18, 10, 20, 10, 22, 10, 22 };
    // Floors are set by what each gap CARRIES at the LARGEST text size (120%), not by taste:
    //   g[0] clears the "N / 4 SELECTED" counter (18 px -> 21.6 px, drawn at y=98)
    //   g[3] clears "STARTING DOCTRINE"  (18 px header, drawn 4 px above the gap)
    //   g[5] clears "RUN CONTRACT"       (16 px header, drawn 2 px above the gap)
    //   g[7] clears the "FIRST OP / HEAT" preview line (14 px -> 16.8 px)
    //   g[1] g[2] g[4] g[6] are air and give the most.
    // Squeezing g[5] to 14 collided "RUN CONTRACT" with the top border of its own cards on the
    // very first screenshot after this fix — these floors are that screenshot's answer, and the
    // whole-catalogue x four-text-sizes assertion in CHROMETEST is what keeps them honest.
    static readonly int[] DraftGapMin = { 122, 10, 4, 18, 6, 19, 6, 18 };

    /// The contract row's cards, as one list — the stack has to measure them before the screen
    /// can be laid out, so the renderer can no longer own the array privately.
    static readonly Contract[] AllDraftContractCards =
        { Contract.None, Contract.IronVeterans, Contract.HighStakes,
          Contract.Spearhead, Contract.MercenaryClause, Contract.LivingLegends };
    // B5: MERCENARY CLAUSE (cheap recalls / never enshrined) and LIVING LEGENDS (its downside erases a
    // reserve record) both trade on the veteran reserve; without it one is meaningless and the other
    // all upside. They are not offered until item F redesigns them. The enum is append-only.
    static readonly Contract[] RetiredDraftContractCards =
        { Contract.None, Contract.IronVeterans, Contract.HighStakes, Contract.Spearhead };
    /// The contracts this profile's WAR ROOM has opened (MetaProg.OrderOf), dealt after the others. Game.BeginDraft fills it.
    public static readonly System.Collections.Generic.List<Contract> DraftOrders = new();
    public static Contract[] DraftContractCards => (MetaProg.VeteranReserve ? AllDraftContractCards : RetiredDraftContractCards).Concat(DraftOrders).ToArray();

    /// The contract card's width and the row's content height, measured through the real font at
    /// the live UI scale. Shared by the renderer and by CHROMETEST — the stack needs the height
    /// before it can place anything, so it cannot stay private to DrawDraft.
    public const int DraftContractGap = 12;
    public static int DraftContractCardW()
        => Math.Min(222, (Cfg.ScreenW - 48 - (DraftContractCards.Length - 1) * DraftContractGap)
                         / DraftContractCards.Length);
    /// Seven cards on the row leave 15 letters too little room at 120% text.
    public static int DraftContractNameFs(Contract c)
    {
        int fs = 16;
        while (fs > 12 && Cfg.Measure(ContractDef.Name(c), fs, 1f).X > DraftContractCardW() - 22) fs--;
        return fs;
    }
    public static int DraftContractH()
    {
        int ccw = DraftContractCardW();
        int descBottom = 47;   // one-line floor (desc top 30 + line height 17)
        foreach (var c in DraftContractCards)
            foreach (var (_, dy) in WrapLines(ContractDef.Desc(c), ccw - 22, 12, 0))
                descBottom = Math.Max(descBottom, 30 + dy + 17);   // WrapLines' lh = size + 6
        return descBottom + 4;
    }

    public struct DraftStack
    {
        public int GridTop, GridRowGap;
        public int BoonHeadY, BoonY, BoonH;
        public int ConHeadY, ConY, ConH;
        public int InfoY, ConfirmY;
        public int Bottom, Squeeze, Overflow;
    }

    public static DraftStack DraftLayout(int boonLines, int conH)
    {
        var g = (int[])DraftGapNat.Clone();
        int bH = DraftBoonCardHeight(boonLines);
        // everything that is not a gap: two candidate rows + the two card rows + the DEPLOY plate
        int solid = 2 * DraftCardH + bH + conH + DraftConfirmH;
        int limit = Cfg.ScreenH - DraftBottomPad;
        int GapTotal() { int t = g[1]; foreach (var v in g) t += v; return t; }   // g[1] twice
        int deficit = solid + GapTotal() - limit;
        int squeeze = 0;
        for (int i = g.Length - 1; i >= 0 && deficit > 0; i--)
        {
            int per = i == 1 ? 2 : 1;                     // the row gap is spent twice
            int give = Math.Min((g[i] - DraftGapMin[i]) * per, deficit);
            int step = give / per;
            g[i] -= step; deficit -= step * per; squeeze += step * per;
        }

        var s = new DraftStack { GridTop = g[0], GridRowGap = g[1], BoonH = bH, ConH = conH, Squeeze = squeeze };
        s.BoonHeadY = s.GridTop + 2 * (DraftCardH + s.GridRowGap) + g[2];
        s.BoonY = s.BoonHeadY + g[3];
        s.ConHeadY = s.BoonY + bH + g[4];
        s.ConY = s.ConHeadY + g[5];
        s.InfoY = s.ConY + conH + g[6];
        s.ConfirmY = s.InfoY + g[7];
        s.Overflow = Math.Max(0, deficit);
        // Last-resort clamp: a control the player cannot reach is worse than a tight row. This
        // only ever fires when Overflow > 0, which CHROMETEST refuses to let ship.
        if (s.ConfirmY + DraftConfirmH > limit) s.ConfirmY = limit - DraftConfirmH;
        s.Bottom = s.ConfirmY + DraftConfirmH;
        return s;
    }

    /// THE FIT seam: the renderer's OWN wrap, so the gate measures the lines that will actually
    /// be painted rather than a re-implementation of the wrapper (W5-FIX's lesson).
    public static System.Collections.Generic.List<(string, int)> WrapLinesForTest(string text, int width, int size)
        => WrapLines(text, width, size, 0);

    static System.Collections.Generic.List<(string, int)> WrapLines(string text, int width, int size, int _)
    {
        var lines = new System.Collections.Generic.List<(string, int)>();
        var words = text.Split(' ');
        string cur = "";
        int dy = 0, lh = size + 6;
        foreach (var w in words)
        {
            string test = cur.Length == 0 ? w : cur + " " + w;
            if (!FitsWidth(test, size, width) && cur.Length > 0)     // C5: the shared predicate
            { lines.Add((cur, dy)); dy += lh; cur = w; }
            else cur = test;
        }
        if (cur.Length > 0) lines.Add((cur, dy));
        return lines;
    }

    // ============================================================================
    //  W4 — FIELD EVENT screen ("?" beat). Mirrors DrawBoonOffer: scrim + panel + title +
    //  word-wrapped flavor + 2-3 stacked choice buttons (label + outcome preview sub-line).
    //  Illegal choices (unaffordable / roster full) are greyed out + non-clickable. Rects are
    //  cached in EventBtns; Game.HandleEventClick hit-tests them.
    // ============================================================================
    // ── P1 — EVENT RISK TIERS ────────────────────────────────────────────────────────────
    // Derived purely from the outcomes a choice already carries, so the catalogue stays data
    // and nothing new is persisted. Four tiers, ranked by how badly the arm can bite:
    //   GAMBLE  a seeded roll: it can go either way
    //   LASTING COST  nothing is rolled, and what it takes stays (scar / wound / heat / losing a soldier)
    //   COST    a certain price paid for a certain reward (intel spent, resource traded)
    //   CLEAR   a pure gain, or walking away with nothing
    const int RiskClear = 0, RiskCost = 1, RiskLasts = 2, RiskGamble = 3;

    static int OutcomeRisk(EventOutcome o)
    {
        if (o.ChancePct > 0 && o.ChancePct < 100) return RiskGamble;
        switch (o.Kind)
        {
            case EventOutcomeKind.GambleIntel:
                return RiskGamble;
            case EventOutcomeKind.GrantScar:
            case EventOutcomeKind.WoundSoldier:
            case EventOutcomeKind.AddHeat:
            case EventOutcomeKind.ReleaseSoldier:
                return RiskLasts;
            case EventOutcomeKind.Intel:
                return o.Amount < 0 ? RiskCost : RiskClear;
            default:
                return o.Cost > 0 ? RiskCost : RiskClear;
        }
    }

    internal static (int tier, string label, Color col) ChoiceRisk(EventChoice ch)
    {
        int t = OutcomeRisk(ch.Outcome);
        if (ch.HasSecond) t = Math.Max(t, OutcomeRisk(ch.Outcome2));
        if (ch.HasThird)  t = Math.Max(t, OutcomeRisk(ch.Outcome3));
        bool walk = !ch.HasSecond && !ch.HasThird && ch.Outcome.Kind == EventOutcomeKind.Nothing;
        return t switch
        {
            RiskGamble => (RiskGamble, "GAMBLE", Pal.Foe),
            RiskLasts  => (RiskLasts,  "LASTING COST", Pal.Foe),
            RiskCost   => (RiskCost,   "COST",   Pal.Suspect),
            _          => (RiskClear,  walk ? "WALK AWAY" : "CLEAR", walk ? Pal.TxtDim : Pal.Good),
        };
    }

    /// The risk mark: a ring plus one interior primitive, in the codex's glyph language.
    /// CLEAR = a solid pip (nothing in the way), COST = a minus bar (you pay), LASTING COST = two of them, GAMBLE = a
    /// split cross (it can go either way).
    static void DrawRiskIcon(int tier, float cx, float cy, Color c)
    {
        Raylib.DrawCircleLinesV(new Vector2(cx, cy), 9f, c);
        switch (tier)
        {
            case RiskGamble:
                Raylib.DrawLineEx(new Vector2(cx - 4.5f, cy - 4.5f), new Vector2(cx + 4.5f, cy + 4.5f), 2f, c);
                Raylib.DrawLineEx(new Vector2(cx + 4.5f, cy - 4.5f), new Vector2(cx - 4.5f, cy + 4.5f), 2f, c);
                break;
            case RiskLasts:
                foreach (float dy in new[] { -2.5f, 2.5f }) Raylib.DrawLineEx(new Vector2(cx - 5f, cy + dy), new Vector2(cx + 5f, cy + dy), 2f, c);
                break;
            case RiskCost:
                Raylib.DrawLineEx(new Vector2(cx - 5f, cy), new Vector2(cx + 5f, cy), 2.2f, c);
                break;
            default:
                Raylib.DrawCircleV(new Vector2(cx, cy), 3.2f, c);
                break;
        }
    }

    /// The event card, and the room for a line that says what an answer brings.
    const int EventCardW = 620;
    /// What the next rung brings, whole: one line, or two at a large text.
    public static System.Collections.Generic.List<string> RungLines(string says) => says == null ? new() : WrapText(says, 12, EventTextW);
    public const int EventTextW = EventCardW - 64 - 62;

    static void DrawEventScreen(Game g)
    {
        for (int i = 0; i < EventBtns.Length; i++) EventBtns[i] = new Rectangle(0, 0, 0, 0);
        var ev = g.ActiveEvent;
        if (ev == null) return;

        Raylib.DrawRectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH, Raylib.Fade(Pal.RGBA(5, 8, 11), 0.9f));

        int n = ev.Choices.Length; bool ahead = EventCatalog.Ahead(g.RunState, g.EventNode);
        const int w = EventCardW;
        List<string> Notes(EventChoice c) { var l = RungLines(EventCatalog.HeatSays(g.RunState, c)); if (EventCatalog.WhoSays(g.RunState, c) is { } who) l.Insert(0, who); return l; }
        int High(EventChoice c) => Notes(c).Count is var more && more > 0 ? 68 + more * 16 : 64;       // a line or two more, for who it is and what the rung brings
        const int btnGap = 14;
        // panel sizes to fit the (wrapped) flavor + the choice stack
        var flavorLines = WrapText(EventCatalog.FlavorOf(ev, ahead), 15, w - 64);
        int flavorH = flavorLines.Count * 21;
        // P1: the card used to reserve ~90px of dead slab under the last option (the old
        // constant was 150 + ... + 30, against a real content bottom of 98 + ...). Sized to a
        // 22px bottom pad now, so the card ends where the choices do.
        int h = 120 + flavorH + ev.Choices.Sum(c => High(c) + btnGap);
        int x = Cfg.ScreenW / 2 - w / 2;
        int y = Cfg.ScreenH / 2 - h / 2;
        y -= (int)((1f - Util.EaseOutQuad(PanelAnim("event", 0.15f))) * 16f);
        var card = new Rectangle(x, y, w, h);
        PanelShadow(card, 1f);
        Raylib.DrawRectangleRounded(card, 0.04f, 8, Pal.Panel);
        Raylib.DrawRectangleLinesEx(card, 1.8f, Pal.Suspect);

        // "?" chip + title
        Cfg.Text("?", new Vector2(x + 34, y + 26), 40, 1f, Pal.Suspect);
        Cfg.TitleText(ev.Title, new Vector2(x + 72, y + 32), 30, 1f, Pal.Txt);
        string sub = ahead ? $"INTEL {g.RunState.Intel}   |   " : $"FIELD EVENT   |   INTEL {g.RunState.Intel}";
        Cfg.Text(sub, new Vector2(x + 72, y + 66), 12, 1f, Pal.TxtDim);
        if (ahead) Cfg.Text($"THEN THE MISSION: {ObjName(Game.PlaysAs(g.EventNode.Card.Objective, g.EventNode.Mission, g.RunState))}, PAYS {g.EventNode.Intel}", new Vector2(x + 72 + Cfg.Measure(sub, 12, 1f).X, y + 66), 12, 1f, Pal.Accent);

        // flavor (word-wrapped)
        int fy = y + 96;
        foreach (var ln in flavorLines)
        {
            Cfg.Text(ln, new Vector2(x + 32, fy), 15, 1f, Pal.TxtDim);
            fy += 21;
        }

        // choice buttons
        var mouse = Mouse();
        int by = fy + 16;
        for (int i = 0; i < n && i < EventBtns.Length; i++)
        {
            var ch = ev.Choices[i];
            bool legal = g.ChoiceLegal(ch); int btnH = High(ch);
            var r = new Rectangle(x + 32, by, w - 64, btnH);
            EventBtns[i] = r;
            bool hover = legal && Raylib.CheckCollisionPointRec(mouse, r);
            // P1 RISK TELEGRAPH: three identical grey slabs told the player nothing about which
            // arm was the gamble. The tier is derived here from the choice's own outcomes (no
            // change to Events.cs, no new persisted field) and is signalled THREE ways — a left
            // risk rail, a drawn mark, and a word — so it survives SIGHTLINE_CB=1 on shape alone.
            var (tier, tierLbl, tierCol) = ChoiceRisk(ch);
            if (r.Equals(PickedCard)) (tierLbl, tierCol) = (TakeIt, Pal.Foe);
            bool dear = EventCatalog.CostOf(ch) > g.RunState.Intel + g.PayAhead; if (dear) tierLbl = "TOO DEAR";
            Color fill = !legal ? Pal.RGBA(18, 22, 28) : (hover ? Pal.RGBA(30, 40, 52) : Pal.RGBA(20, 28, 38));
            Color bd = !legal ? Pal.PanelBd : (hover ? tierCol : Pal.PanelBd);
            Raylib.DrawRectangleRounded(r, 0.10f, 6, fill);
            Raylib.DrawRectangleLinesEx(r, hover ? 2.2f : 1.4f, bd);
            Color railCol = legal ? tierCol : Pal.RGBA(60, 66, 74);
            Raylib.DrawRectangle((int)r.X, (int)r.Y + 6, 3, (int)r.Height - 12, railCol);
            DrawRiskIcon(tier, r.X + 28, r.Y + r.Height / 2f, legal ? tierCol : Pal.RGBA(70, 76, 84));
            Color lblCol = !legal ? Pal.TxtDim : (hover ? Pal.Suspect : Pal.Txt);
            // the tier word (and, in its place, that the purse and the pay to come do not reach) is right-aligned on the label row; the label gets the space that is left
            int tw = (int)Cfg.Measure(tierLbl, 11, 1f).X;
            Cfg.Text(tierLbl, new Vector2((int)(r.X + r.Width - tw - 14), (int)r.Y + 14), 11, 1f,
                     legal ? tierCol : dear ? Pal.Foe : Pal.TxtDim);
            string label = $"{i + 1}  {EventCatalog.LabelOf(ch, ahead)}", says = EventCatalog.PreviewOf(g.RunState, g.EventNode, ch);
            int labMaxW = (int)r.Width - 48 - tw - 24;
            int labFs = FitSize(label, 18, 14, labMaxW);
            Cfg.Text(Clip(label, labFs, labMaxW), new Vector2((int)r.X + 48, (int)r.Y + 12 + (18 - labFs) / 2), labFs, 1f, lblCol);
            // FUL-10 review: the old fixed reason "(need more intel / roster full)" LIED for the
            // new gates (no scarred soldier / lone roster) — keep it honest and generic.
            string prev = legal ? says : says + (dear ? "" : "   (requirements not met)");
            int prevFs = FitSize(prev, 13, 10, EventTextW);
            Cfg.Text(Clip(prev, prevFs, EventTextW), new Vector2((int)r.X + 48, (int)r.Y + 38), prevFs, 1f, legal ? Pal.TxtDim : Pal.Foe);
            var notes = Notes(ch);
            for (int k = 0; k < notes.Count; k++) Cfg.Text(notes[k], new Vector2((int)r.X + 48, (int)r.Y + 58 + k * 16), 12, 1f, !legal ? Pal.TxtDim : notes[k].StartsWith("WHO: ") ? Pal.Friend : Pal.Suspect);
            by += btnH + btnGap;
        }
    }

    // ============================================================================
    //  RUN-OPENING SQUAD DRAFT (Wave 3) — "ASSEMBLE STRIKE TEAM".
    //  Pick DraftCap recruits of 6 (each card shows name/class/weapon/HP-AIM-MOB + a
    //  role one-liner + its signature ability) AND one of 3 starting boons, then DEPLOY.
    //  Perfect-information: every stat + the mission-1 objective + chosen Heat are shown.
    //  All clickable rects cached in DraftCardBtns / DraftBoonBtns / DraftConfirm.
    // ============================================================================
    static void DrawDraft(Game g)
    {
        DraftCardBtns.Clear();
        DraftBoonBtns.Clear();
        DraftContractBtns.Clear();

        float t = (float)Now();   // backdrop + dim wash drawn by DrawBackdropLayer

        int W = Cfg.ScreenW;
        var mouse = Mouse();

        // ---- title ----
        string title = Acts.Tag(g.PendingAct) is { } act0 ? act0 + ": ASSEMBLE STRIKE TEAM" : "ASSEMBLE STRIKE TEAM";
        var tm = Cfg.TitleMeasure(title, 40, 2f);
        Cfg.TitleText(title, new Vector2(W / 2f - tm.X / 2f, 26), 40, 2f, Pal.Txt);
        // W12 first-run onboarding: when a RECOMMENDED loadout is pre-selected, the subtitle says
        // so — a brand-new player can press DEPLOY immediately, or re-pick anything. Reverts to the
        // standard line once nothing is picked any more (e.g. after a paid pool re-roll).
        bool recActive = g.DraftHasRecommendation && g.DraftPicked.Count > 0;
        string sub = recActive
            ? "A recommended first squad is pre-selected - press DEPLOY, or re-pick anything."
            : $"Pick {Game.DraftCap} soldiers and one doctrine. You start the run with them.";
        var sm = Cfg.Measure(sub, 15, 1f);
        Cfg.Text(sub, new Vector2(W / 2f - sm.X / 2f, 74), 15, 1f, recActive ? Pal.Good : Pal.TxtDim);

        // selection counter
        int picked = g.DraftPicked.Count;
        string cnt = $"{picked} / {Game.DraftCap} SELECTED";
        Color cntCol = picked == Game.DraftCap ? Pal.Good : Pal.Accent;
        var cm = Cfg.Measure(cnt, 18, 1f);
        Cfg.Text(cnt, new Vector2(W / 2f - cm.X / 2f, 98), 18, 1f, cntCol);

        // W9: the SALVAGE bank + the live recall bill, whenever the pool carries a priced veteran.
        // Reads only the cached g.DraftSalvage (loaded at BeginDraft) — never disk, never per frame.
        bool anyVet = false;
        foreach (var u0 in g.DraftPool) if (u0.FromReserve) { anyVet = true; break; }
        if (anyVet)
        {
            int bill = g.DraftRecallCost;
            string bank = bill > 0 ? $"SALVAGE  {g.DraftSalvage}   ·   RECALL BILL  {bill}" : $"SALVAGE  {g.DraftSalvage}";
            var bkm = Cfg.Measure(bank, 14, 1f);
            Color bankCol = bill > 0 && !g.DraftRecallAffordable ? Pal.Foe : Pal.VipGold;
            Cfg.Text(bank, new Vector2(W - bkm.X - 40, 100), 14, 1f, bankCol);
        }

        // ---- the vertical stack, computed BEFORE anything below the header is drawn -------
        // W5-FIX (review blocker 2): one layout pass owns every y on this screen, so a doctrine
        // card that grows to fit its text cannot push the DEPLOY row off the bottom. See
        // Hud.DraftLayout. The contract row's own height is content-sized too and is measured
        // first, because the stack needs it.
        int bLines = 1;
        foreach (var bo in g.DraftBoonOffer)
            bLines = Math.Max(bLines, DraftBoonLineCount(bo));
        var st = DraftLayout(bLines, DraftContractH());

        // ---- candidate cards: 6 in two rows of 3 ----
        int cols = 3, cw = DraftCardW(), chH = DraftCardH, gx = DraftGridGap, gy = st.GridRowGap;
        int gridW = cols * cw + (cols - 1) * gx;
        int x0 = W / 2 - gridW / 2;
        int y0 = st.GridTop;
        for (int i = 0; i < g.DraftPool.Count; i++)
        {
            var u = g.DraftPool[i];
            int col = i % cols, row = i / cols;
            var r = new Rectangle(x0 + col * (cw + gx), y0 + row * (chH + gy), cw, chH);
            bool sel = g.DraftPicked.Contains(u);
            bool hover = Raylib.CheckCollisionPointRec(mouse, r);
            // a card is "blocked" (can't add more) only matters visually when not already picked
            bool full = !sel && picked >= Game.DraftCap;

            bool vet = u.FromReserve;   // COUNTERPLAY: a recalled veteran carrying earned progression
            PanelShadow(r, 1f);
            Color body = sel ? Pal.RGBA(20, 38, 30) : (hover && !full ? Pal.RGBA(24, 34, 46) : Pal.Panel);
            if (vet && !sel) body = Pal.Mix(body, Pal.VipGold, 0.10f);   // warm the veteran card
            Raylib.DrawRectangleRounded(r, 0.07f, 8, full ? Raylib.Fade(body, 0.55f) : body);
            Color bd = sel ? Pal.Good : (vet ? Pal.VipGold : (hover && !full ? Pal.Friend : Pal.PanelBd));
            Raylib.DrawRectangleLinesEx(r, sel ? 3f : (vet ? 2f : 1.5f), full ? Raylib.Fade(bd, 0.5f) : bd);

            float a = full ? 0.55f : 1f;
            int px = (int)r.X + 16, py = (int)r.Y + 12;
            // VETERAN ribbon (top-right corner). A small gold diamond marker (drawn, not a font glyph —
            // the baked atlas has no star) + the word, so it reads in any palette.
            // W9: an individually unaffordable veteran greys like a full-team card (still clickable —
            // only CONFIRM refuses, so picks stay rearrangeable toward what the bank can cover).
            int recall = vet ? g.DraftRecallFee(u) : 0;   // FUL-10: MRC's half-price shows live on the card
            bool broke = vet && recall > g.DraftSalvage;
            if (broke && !sel) a = Math.Min(a, 0.55f);
            if (vet)
            {
                string vtag = "VETERAN";
                var vm = Cfg.Measure(vtag, 12, 1f);
                float vx = r.X + cw - vm.X - 12;
                Cfg.Text(vtag, new Vector2(vx, py + 2), 12, 1f, Raylib.Fade(Pal.VipGold, a));
                float dcy = py + 8;
                Raylib.DrawPoly(new Vector2(vx - 8, dcy), 4, 4f, 45f, Raylib.Fade(Pal.VipGold, a));
                // W9 priced recall: the fee (10+8xRank), right-aligned under the ribbon. Red when the
                // bank can't cover this card alone; charged only at CONFIRM (never at pick time).
                string fee = $"RECALL {recall}";
                var fm = Cfg.Measure(fee, 12, 1f);
                Cfg.Text(fee, new Vector2(r.X + cw - fm.X - 12, py + 18), 12, 1f,
                    Raylib.Fade(broke ? Pal.Foe : Pal.VipGold, a));
            }
            // name — nickname shown for veterans who earned one; class label drawn inline ONLY for fresh
            // recruits (a veteran's longer FullName + the corner ribbon would collide; its class goes in
            // the dossier line below instead).
            string nm = vet ? u.FullName : u.Name;
            Cfg.Text(nm, new Vector2(px, py), 22, 1f, Raylib.Fade(Pal.Txt, a));
            if (!vet)
            {
                int nw = (int)Cfg.Measure(nm, 22, 1f).X;
                Cfg.Text(u.Cls, new Vector2(px + nw + 8, py + 5), 13, 1f, Raylib.Fade(Pal.Friend, a));
            }
            // weapon
            string wpn = u.Weapon != null ? u.Weapon.Name : "-";
            bool cross = MetaProg.Deeds && !vet && u.Weapon != null && u.Weapon.Kind != Weapon.ArmoryOptions(u.Cls)[0];      // what CROSS-TRAINING bought has to be seen
            Cfg.Text(cross ? wpn + "  ·  CROSS-TRAINED" : wpn, new Vector2(px, py + 30), 13, 1f, Raylib.Fade(cross ? Pal.VipGold : Pal.TxtDim, a));
            // stat line
            string stats = $"HP {u.MaxHp}    AIM {u.Aim}    MOVE {u.Mobility}";
            Cfg.Text(stats, new Vector2(px, py + 52), 15, 1f, Raylib.Fade(Pal.Txt, a));
            // role one-liner — for veterans, a dossier of class + earned progression instead of the class blurb
            // W5 (audit newplayer-6, second half): the class-glyph disc owned the card's
            // bottom-right corner at radius 22 centred on (cw-34, chH-36), which put it straight
            // through the BLURB row — FLINT's "picks off threats" had its last word eaten by the
            // ring, and so did NOX's and BRIAR's. Two changes, and deliberately in this order:
            // the disc drops into the corner (below), which clears the blurb row completely so
            // the longest blurb keeps every character; and the two SHORT lines that still share
            // rows with it wrap-inset by the disc's footprint. Clipping the blurb would have been
            // cheaper and worse — the sentence is the whole point of the row.
            int glyphInset = (int)(GlyphDiscR * 2) + 16;
            if (vet)
            {
                string dossier = $"{u.Cls} · {u.RankName} · {u.Kills}k · {u.Perks.Count}P/{u.Traits.Count}T";
                Cfg.Text(Clip(dossier, 12, cw - 32), new Vector2(px, py + 76), 12, 1f, Raylib.Fade(Pal.VipGold, a));
            }
            else
                Cfg.Text(Clip(cross ? Weapon.KindBlurb(u.Weapon.Kind) : ClassBlurb(u.Cls), cross ? 11 : 12, cw - 32), new Vector2(px, py + 76), cross ? 11 : 12, 1f, Raylib.Fade(Pal.TxtDim, a));
            // signature ability
            Cfg.Text(Clip((u.HasSignature ? "ABILITY: " : "AT SQUADDIE: ") + u.AbilityName, 12, cw - 16 - glyphInset),
                     new Vector2(px, py + 96), 12, 1f, Raylib.Fade(Pal.Accent, a));
            // pick state line
            string tag = sel ? "[ SELECTED ]" : (full ? "TEAM FULL" : "[ SELECT ]");
            Color tagCol = sel ? Pal.Good : (full ? Pal.TxtDim : (hover ? Pal.Friend : Pal.Accent));
            Cfg.Text(tag, new Vector2(px, (int)r.Y + chH - 22), 13, 1f, Raylib.Fade(tagCol, a));

            // W12: the board's class silhouette anchors the card's bottom-right corner — the same
            // shape the battlefield (and now the barracks/roster) draws, on a faint backing disc.
            // W5: dropped from (cw-34, chH-36) to the true corner, so its top edge clears the
            // blurb row's descenders. GlyphDiscR is shared with the wrap-inset above.
            var glyP = new Vector2(r.X + cw - (GlyphDiscR + 10), r.Y + chH - (GlyphDiscR + 8));
            Color glyC = vet ? Pal.VipGold : Pal.Friend;
            Raylib.DrawCircleV(glyP, GlyphDiscR, Raylib.Fade(glyC, 0.08f * a));
            Renderer.DrawCodexGlyph(u.Cls, glyP, Raylib.Fade(glyC, 0.9f * a), 1.35f);

            // W12 first-run RECOMMENDED badge (fresh recruits only, so it never fights the
            // VETERAN ribbon that owns the same corner on recalled cards).
            if (!vet && g.DraftRecommended.Contains(u))
            {
                string rec = "RECOMMENDED";
                var rm = Cfg.Measure(rec, 12, 1f);
                var chipR = new Rectangle(r.X + cw - rm.X - 24, py + 2, rm.X + 14, 17);
                Raylib.DrawRectangleRounded(chipR, 0.4f, 6, Raylib.Fade(Pal.Good, 0.16f * a));
                Raylib.DrawRectangleLinesEx(chipR, 1f, Raylib.Fade(Pal.Good, 0.7f * a));
                CenterText(rec, chipR, 12, Raylib.Fade(Pal.Good, a));
            }

            DraftCardBtns.Add((u, r));
        }

        // ---- starting boon (pick 1 of 3) ----
        int boonY = st.BoonHeadY;
        string bh = "STARTING DOCTRINE";
        var bhm = Cfg.Measure(bh, 18, 1f);
        Cfg.Text(bh, new Vector2(W / 2f - bhm.X / 2f, boonY - 4), 18, 1f, Pal.VipGold);

        // W5 (audit newplayer-6): the doctrine card height was FIXED at 74 while the description
        // wrapped from y+38 in 17px steps, so any description that ran to three lines put its last
        // line at y+72..85 — clearly below the panel's own bottom border, on the first screen a
        // new player touches. (FIELD DRILLS is the offer that does it: "...DRAG/VAULT twice per
        // turn)" hangs outside the box.) Size to content instead: measure every offered boon, take
        // the tallest, apply it to all three so the row stays even. DraftCardHeight is the shared
        // formula — SIGHTLINE_CHROMETEST asserts it against every boon in the catalogue, so a
        // future copy edit that adds a line cannot silently overflow again.
        int bn = g.DraftBoonOffer.Count, bcw = DraftBoonCardW(), bgap = DraftBoonGap;
        int bch = st.BoonH;
        int btotal = bn * bcw + (bn - 1) * bgap;
        int bx0 = W / 2 - btotal / 2;
        int by = st.BoonY;
        for (int i = 0; i < bn; i++)
        {
            var boon = g.DraftBoonOffer[i];
            var r = new Rectangle(bx0 + i * (bcw + bgap), by, bcw, bch);
            bool sel = g.DraftSelectedBoon.HasValue && g.DraftSelectedBoon.Value == boon;
            bool hover = Raylib.CheckCollisionPointRec(mouse, r);
            PanelShadow(r, 1f);
            Raylib.DrawRectangleRounded(r, 0.08f, 8, sel ? Pal.RGBA(40, 34, 12) : (hover ? Pal.RGBA(26, 36, 48) : Pal.Panel));
            Raylib.DrawRectangleLinesEx(r, sel ? 3f : 1.5f, sel ? Pal.VipGold : (hover ? Pal.VipGold : Pal.PanelBd));
            Cfg.Text(BoonDef.Name(boon), new Vector2((int)r.X + 14, (int)r.Y + 10), 18, 1f, sel ? Pal.VipGold : Pal.Txt);
            foreach (var (line, dy) in WrapLines(BoonDef.Desc(boon), bcw - 28, DraftBoonFs, 0))
                Cfg.Text(line, new Vector2((int)r.X + 14, (int)r.Y + DraftBoonBodyTop + dy), DraftBoonFs, 1f, Pal.TxtDim);
            // W12 first-run RECOMMENDED badge on the pre-selected safe doctrine (top-right corner).
            if (g.DraftRecommendedBoon.HasValue && g.DraftRecommendedBoon.Value == boon)
            {
                string rec = "RECOMMENDED";
                var rm = Cfg.Measure(rec, 12, 1f);
                var chipR = new Rectangle(r.X + bcw - rm.X - 24, r.Y + 8, rm.X + 14, 17);
                Raylib.DrawRectangleRounded(chipR, 0.4f, 6, Raylib.Fade(Pal.Good, 0.16f));
                Raylib.DrawRectangleLinesEx(chipR, 1f, Raylib.Fade(Pal.Good, 0.7f));
                CenterText(rec, chipR, 12, Pal.Good);
            }
            DraftBoonBtns.Add((boon, r));
        }

        // ---- run CONTRACT (W6): a compact selector row (STANDARD opt-out + the 3 contracts) ----
        // Mirrors the boon row but more compact. STANDARD (= Contract.None) is the default if nothing
        // is clicked, so the row never blocks the deploy. The selected card highlights.
        int conY = st.ConHeadY;
        string ch = "RUN CONTRACT  (optional)";
        var chm = Cfg.Measure(ch, 16, 1f);
        Cfg.Text(ch, new Vector2(W / 2f - chm.X / 2f, conY - 2), 16, 1f, Pal.Accent);

        // cards: STANDARD then the contracts (None == STANDARD opt-out).
        // FUL-10 re-fit: six cards now — width shrinks to fit the row on screen, and the card
        // height grows to the TALLEST wrapped desc (wrap, never truncate: the no-ellipsis rule).
        var conCards = DraftContractCards;
        int cn = conCards.Length, cgap = DraftContractGap;
        int ccw = DraftContractCardW();
        int cch = st.ConH;
        int ctotal = cn * ccw + (cn - 1) * cgap;
        int cx0 = W / 2 - ctotal / 2;
        int cy = st.ConY;
        // selected? null DraftSelectedContract means STANDARD (Contract.None) is the effective pick.
        Contract effSel = g.DraftSelectedContract ?? Contract.None;
        for (int i = 0; i < cn; i++)
        {
            var c = conCards[i];
            var r = new Rectangle(cx0 + i * (ccw + cgap), cy, ccw, cch);
            bool sel = effSel == c;
            bool hover = Raylib.CheckCollisionPointRec(mouse, r);
            PanelShadow(r, 1f);
            Raylib.DrawRectangleRounded(r, 0.10f, 8, sel ? Pal.RGBA(14, 34, 44) : (hover ? Pal.RGBA(24, 34, 46) : Pal.Panel));
            Raylib.DrawRectangleLinesEx(r, sel ? 3f : 1.5f, sel ? Pal.Accent : (hover ? Pal.Friend : Pal.PanelBd));
            Cfg.Text(ContractDef.Name(c), new Vector2((int)r.X + 12, (int)r.Y + 8), DraftContractNameFs(c), 1f, sel ? Pal.Accent : Pal.Txt);
            foreach (var (line, dy) in WrapLines(ContractDef.Desc(c), ccw - 22, 12, 0))
                Cfg.Text(line, new Vector2((int)r.X + 12, (int)r.Y + 30 + dy), 12, 1f, Pal.TxtDim);
            // STANDARD card is the implicit opt-out: still clickable (deselects back to None), but
            // the input handler only registers the real contracts (5 as of FUL-10) -> clicking STANDARD is a no-op
            // selection-wise; we add it to the rects anyway so a future tweak can wire it.
            if (c != Contract.None) DraftContractBtns.Add((c, r));
        }

        // ---- mission-1 + heat preview ----
        string m1 = $"FIRST OP: {ObjectiveLabel(Run.ObjectiveFor(1))}   ·   {Sightline.Heat.Label(g.PendingHeat)}";
        if (g.PendingAct > 1) m1 = $"{Acts.Of(g.PendingAct).Card}   ·   {m1}";
        var m1m = Cfg.Measure(m1, 14, 1f);
        int infoY = st.InfoY;
        Cfg.Text(m1, new Vector2(W / 2f - m1m.X / 2f, infoY), 14, 1f, Pal.TxtDim);

        // ---- DEPLOY button (greyed until exactly DraftCap soldiers + a boon are chosen) ----
        // W9: a complete draft whose recall bill exceeds the bank shows the SHORTFALL instead —
        // ConfirmDraft refuses it, so the button is honest about why nothing will happen.
        bool ready = g.DraftReady;
        bool payable = g.DraftRecallAffordable;
        int recallBill = g.DraftRecallCost;
        int dbw = DraftConfirmW(), dbh = DraftConfirmH;
        DraftConfirm = new Rectangle(W / 2 - dbw / 2, st.ConfirmY, dbw, dbh);
        bool dhover = ready && payable && Raylib.CheckCollisionPointRec(mouse, DraftConfirm);
        Color deployCol = ready && payable ? Game.Asks("draft") ? Pal.Suspect : (dhover ? Pal.RGBA(92, 200, 251) : Pal.Good)
                        : (ready ? Pal.RGBA(64, 34, 34) : Pal.RGBA(40, 50, 63));
        if (dhover) Raylib.DrawRectangleRounded(new Rectangle(DraftConfirm.X - 3, DraftConfirm.Y - 3, dbw + 6, dbh + 6), 0.3f, 8, Raylib.Fade(deployCol, 0.25f));
        Raylib.DrawRectangleRounded(DraftConfirm, 0.3f, 8, Raylib.Fade(deployCol, ready && payable ? 1f : 0.5f));
        string dl = ready ? (recallBill > 0 ? $"DEPLOY  (PAY {recallBill} SALVAGE)" : "DEPLOY") : $"SELECT {Game.DraftCap - picked} MORE";
        if (ready && !payable) dl = $"NEED {recallBill - g.DraftSalvage} MORE SALVAGE";
        // when all 4 are picked but no doctrine chosen, the "SELECT 0 MORE" default is wrong -> prompt the doctrine
        if (!ready && picked == Game.DraftCap && !g.DraftSelectedBoon.HasValue) dl = "PICK A DOCTRINE";
        if (ready && payable && Game.Asks("draft")) dl = OverSave;
        var dlm = Cfg.Measure(dl, 18, 1f);
        Cfg.Text(dl, new Vector2((int)(DraftConfirm.X + dbw / 2 - dlm.X / 2), (int)(DraftConfirm.Y + dbh / 2 - 9)), 18, 1f,
            ready && payable ? Pal.RGBA(3, 18, 26) : (ready ? Pal.Foe : Pal.TxtDim));
        if (ready && payable && !Game.Asks("draft"))
            Cfg.Text("[ENTER]", new Vector2((int)(DraftConfirm.X + dbw - 56), (int)(DraftConfirm.Y + dbh - 16)), 12, 1f, Pal.RGBA(3, 18, 26));

        // ---- BACK to the intro (W1 mode-seam: the skirmish setup's escape hatch, mirrored) ----
        // W12: neutral-outline ghost — BACK is never a primary verb, so it never gets a filled plate.
        int bkw = DraftBackW();
        DraftBack = new Rectangle(DraftConfirm.X - bkw - DraftBtnGap, DraftConfirm.Y, bkw, dbh);
        DrawGhostButton(DraftBack, "BACK", "Esc", 1f);

        // ---- W9: paid pool RE-ROLL (repeatable salvage sink; Game refuses the click when broke) ----
        int rrw = DraftRerollW();
        DraftReroll = new Rectangle(DraftConfirm.X + dbw + DraftBtnGap, DraftConfirm.Y, rrw, dbh);
        bool rrCan = g.DraftSalvage >= MetaProg.DraftRerollCost;
        bool rrHov = rrCan && Raylib.CheckCollisionPointRec(mouse, DraftReroll);
        Raylib.DrawRectangleRounded(DraftReroll, 0.3f, 8, rrHov ? Pal.RGBA(30, 44, 34) : Pal.RGBA(14, 20, 28));
        Raylib.DrawRectangleLinesEx(DraftReroll, 1.4f, rrCan ? (rrHov ? Pal.VipGold : Pal.PanelBd) : Pal.RGBA(40, 46, 54));
        string rrl = DraftRerollLabel;
        var rrm = Cfg.Measure(rrl, DraftRerollFs, 1f);
        Cfg.Text(rrl, new Vector2((int)(DraftReroll.X + rrw / 2 - rrm.X / 2), (int)(DraftReroll.Y + dbh / 2 - 10)), DraftRerollFs, 1f,
            rrCan ? (rrHov ? Pal.VipGold : Pal.Txt) : Pal.TxtDim);
        // W5-FIX: the hotkey, advertised. This control had no keyboard route at all until now.
        var rkm = Cfg.Measure("[R]", 12, 1f);
        Cfg.Text("[R]", new Vector2((int)(DraftReroll.X + rrw / 2 - rkm.X / 2), (int)(DraftReroll.Y + dbh - 15)), 12, 1f,
            Raylib.Fade(rrCan ? Pal.TxtDim : Pal.RGBA(60, 68, 78), 0.9f));
    }

    /// A short prose role one-liner per class, for the draft candidate cards.
    static string ClassBlurb(string cls) => cls switch
    {
        // W5: trimmed by four characters. At 12px this was the ONE class blurb wider than the
        // draft card's text column (cw-32), so it was the only line still ellipsizing after the
        // glyph disc moved out of its row. The sentence is the point of the row; a shorter one
        // that fits beats a longer one that does not.
        "ASSAULT" => "Assault rifleman; closes and clears.",
        "RANGER" => "Shotgun flanker; brutal up close.",
        "SHARPSHOOTER" => "Long-range sniper; picks off threats.",
        "GUNNER" => "Heavy LMG; suppresses and pins.",
        "CORPSMAN" => "Field medic; in-combat sustain.",
        _ => "Versatile operator.",
    };

    /// Objective enum -> a short readout label (mirrors the top bar), for the draft preview.
    static string ObjectiveLabel(Objective o) => o switch
    {
        Objective.Evac => "EXTRACT",
        Objective.Hack => "HACK TERMINAL",
        Objective.Sabotage => "SABOTAGE",
        Objective.Escort => "ESCORT VIP",
        Objective.Rescue => "RESCUE",
        Objective.Defend => "DEFEND",
        Objective.Decapitate => "KILL TARGET",
        _ => "ELIMINATE",
    };

    static void DrawBarracks(Game g)
    {
        var run = g.RunState;
        BenchBtns.Clear();   // clear before the shop/perk early-returns so no stale rects linger
        BoonBtns.Clear();
        DebriefBtn = default; RehabBtns.Clear(); _squadRows.Clear();   // W9: scar buy-off chips are re-published per frame by DrawSquadRow
        if (g.Relieving) { DrawPromotions(g, g.Promo); return; }
        if (g.ReportOpen) { DrawReport(run); return; }
        if (!g.ShopDone) { DrawRequisition(g); return; }
        if (g.Promo is { } promo) { DrawPromotions(g, promo); return; }
        if (run.BoonOffer.Count > 0) { DrawBoonOffer(g, run); return; }
        if (g.EventPending) { DrawEventScreen(g); return; }   // W4: a "?" FIELD EVENT takes over the barracks frame
        var squad = run.Squad;
        Raylib.DrawRectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH, Raylib.Fade(Pal.RGBA(5, 8, 11), 0.85f));

        int w = 900;
        int rows = squad.Count;
        const int rowPitch = 44;   // tightened so a full 6-soldier roster + debrief + map fits 800px tall
        // W12 — the campaign map is SIZED TO FIT: what stands above it is measured, and the map gets ALL the height left inside the screen (150..250). With six
        // soldiers, an event, the fallen and 120% text the cards of the next operations say a line less instead.
        float k = MathF.Max(1f, Cfg.UiScale);
        string met = run.EventMet ? run.Report.Find(s => s.StartsWith("EVENT: ")) : null; var fallen = run.Memorial;
        bool hasMap = run.Map.Count > 0 && run.NextNodes().Count > 0;
        int metH = met != null ? (int)(24 * k) : 0, fellH = fallen.Count > 0 ? 28 : 0, above = 100 /*title+sub*/ + 22 /*deploy header*/ + rows * rowPitch + 6;
        int opRows = Math.Clamp((int)((778 - 224 - above - metH - fellH - 12 - 30 * k) / (16 * k)), 2, 5), opsH = hasMap ? (int)(30 * k + Math.Min(opRows, run.NextNodes().Max(n => OpRows(run, n).Count)) * 16 * k) + 12 : 0;
        int contentH = above + metH + fellH + opsH;
        const int mapChrome = 24 /*section header*/ + 20 /*legend*/ + 19 /*class key*/ + 11 /*bottom pad*/;
        int mapH = hasMap ? Math.Clamp(Cfg.ScreenH - 24 - contentH - mapChrome, 150, 250)
                          : 128;   // legacy deploy-card fallback keeps its fixed footprint
        int h = contentH + mapChrome + mapH;
        int x = Cfg.ScreenW / 2 - w / 2;
        int y = Cfg.ScreenH / 2 - h / 2;
        // quick slide-down entrance (≈0.15s, settles well before any click on the map/bench)
        y -= (int)((1f - Util.EaseOutQuad(PanelAnim("barracks", 0.15f))) * 16f);
        var card = new Rectangle(x, y, w, h);
        Raylib.DrawRectangleRounded(card, 0.04f, 8, Pal.Panel);
        Raylib.DrawRectangleLinesEx(card, 1.5f, Pal.PanelBd);

        bool wasEvent = run.EventMet;      // its column has no mission to win or lose
        string title = wasEvent ? "EVENT RESOLVED" : $"MISSION {run.Mission} {(run.LastFailed ? "FAILED" : "COMPLETE")}";
        Cfg.TitleText(title, new Vector2(x + w / 2 - (int)Cfg.TitleMeasure(title, 38, 1f).X / 2, y + 26), 38, 1f, run.LastFailed && !wasEvent ? Pal.Foe : Pal.Good);
        bool bRecruit = Sightline.Heat.IsRecruit(run.HeatLevel);
        string sub = run.HeatLevel > 0 || bRecruit
            ? $"BARRACKS   |   INTEL {run.Intel}   |   {Sightline.Heat.Label(run.HeatLevel)}"
            : $"BARRACKS   |   INTEL {run.Intel}";
        Cfg.Text(sub, new Vector2(x + w / 2 - (int)Cfg.Measure(sub, 13, 1f).X / 2, y + 70), 13, 1f,
                 run.HeatLevel > 0 ? Pal.Foe : bRecruit ? Pal.Good : Pal.TxtDim);
        if (run.HeatLevel > 0)
        {
            var names = new System.Collections.Generic.List<string>();
            foreach (var mod in Sightline.Heat.Active(run.HeatLevel)) names.Add(mod.Name);
            string modLine = string.Join("  -  ", names);
            Cfg.Text(modLine, new Vector2(x + w / 2 - (int)Cfg.Measure(modLine, 12, 1f).X / 2, y + 86), 12, 1f, Pal.TxtDim);
        }

        LoadoutBtn = new Rectangle(x + w - 148, y + 24, 118, 30);
        bool lh = Raylib.CheckCollisionPointRec(Mouse(), LoadoutBtn);
        Raylib.DrawRectangleRounded(LoadoutBtn, 0.3f, 6, lh ? Pal.RGBA(24, 34, 46) : Pal.RGBA(14, 20, 28));
        Raylib.DrawRectangleLinesEx(LoadoutBtn, 1.4f, lh ? Pal.Accent : Pal.PanelBd);
        CenterText("LOADOUT [A]", LoadoutBtn, 13, Pal.Txt);
        if (!wasEvent) { DebriefBtn = new Rectangle(x + 30, y + 24, 118, 30); bool dh = Raylib.CheckCollisionPointRec(Mouse(), DebriefBtn); Raylib.DrawRectangleRounded(DebriefBtn, 0.3f, 6, dh ? Pal.RGBA(24, 34, 46) : Pal.RGBA(14, 20, 28)); Raylib.DrawRectangleLinesEx(DebriefBtn, 1.4f, dh ? Pal.Accent : Pal.PanelBd); CenterText("DEBRIEF", DebriefBtn, 13, Pal.Txt); }

        // DEPLOY-PICKER header: how many soldiers field next mission vs the cap (which GROWS
        // as the campaign deepens: 4 -> 5 (m3) -> 6 (m5)). Click a row's pill to deploy/bench.
        int ry = y + 100;
        int deployed = run.Deployed.Count, cap = run.NextDeployCap;
        bool atCap = deployed >= cap;
        string deployHdr = $"DEPLOY  {deployed}/{cap}";
        Color hdrCol = atCap ? Pal.Accent : Pal.Suspect;
        Cfg.Text(deployHdr, new Vector2(x + 30, ry), 15, 1f, hdrCol);
        string capNote = atCap ? "(squad at capacity - bench a soldier to swap)" : "(cap grows over the campaign - field up to it)";
        Cfg.Text(capNote, new Vector2(x + 30 + (int)Cfg.Measure(deployHdr, 15, 1f).X + 12, ry + 2), 12, 1f, Pal.TxtDim);
        ry += 22;
        foreach (var u in squad)
        {
            DrawSquadRow(g, u, x + 30, ry, w - 60);
            ry += rowPitch;
        }

        ry += 6;
        if (met != null)      // what the choice came to
        {
            int c = met.IndexOf(" -- "); string head = met[7..c] + ":", came = met[(c + 4)..]; float hw = Cfg.Measure(head, 15, 1f).X + 10;
            Cfg.Text(head, new Vector2(x + 30, ry + 2), 15, 1f, Pal.Suspect); Cfg.Text(OneLine(char.ToUpperInvariant(came[0]) + came[1..], 15, (int)(w - 60 - hw)), new Vector2(x + 30 + hw, ry + 2), 15, 1f, Pal.Txt);
            ry += metH;
        }
        if (fellH > 0) { DrawFallen(run, x + 30, ry, w - 60); ry += fellH; }
        int opsY = ry;

        // next operation: pick a node on the branching campaign map (3.3).
        int mapTop = y + contentH;
        if (hasMap)
        {
            string pick = $"{(Acts.Tag(run.Act) is { } act ? act + " MAP" : "CAMPAIGN MAP")}  >  {(run.NextNodes().Any(n => Game.Asks("node" + n.Id)) ? "ENTER, OR CLICK IT AGAIN, TO GO" : run.EventAt >= 0 ? "NOW ITS MISSION: CLICK IT" : "SELECT NEXT OPERATION" + (run.NextNodes().Count is > 1 and < 4 and var ways ? " [1]-[" + ways + "]" : ""))}";
            Cfg.Text(pick, new Vector2(x + w / 2 - (int)Cfg.Measure(pick, 15, 1f).X / 2, opsY + 1), 15, 1f, Pal.Accent);
            DrawCampaignMap(run, new Rectangle(x + 24, mapTop + 26, w - 48, mapH));
            DrawOperations(run, new Rectangle(x + 30, opsY + 24, w - 60, opsH - 12));
            // W12: node-kind legend, one quiet centred row under the map (shape + colour redundant,
            // so the map's coding reads without hovering every node — and survives SIGHTLINE_CB=1).
            // FUL-12: S/START and */BATTLE join it — they were the only two glyphs on the map the
            // legend refused to name (the commonest node reading as "unexplained asterisk").
            // P1: the legend draws the map's REAL markers (a filled disc carrying the same
            // DrawNodeIcon geometry), not stand-in letters — so the key and the territory match.
            (NodeKind k, string lbl)[] legend =
            {
                (NodeKind.Start, "START"), (NodeKind.Combat, "BATTLE"), (NodeKind.Supply, "SUPPLY"),
                (NodeKind.Elite, "ELITE"), (NodeKind.Event, run.EventsOnTheWay ? "EVENT, THEN BATTLE" : "EVENT"), (NodeKind.Boss, "BOSS"),
            };
            bool Two(NodeKind k) => k == NodeKind.Event && run.EventsOnTheWay;
            const float legR = 7f;
            float lw = 0f;
            foreach (var it in legend) lw += legR * 2 + 6 + (Two(it.k) ? legR : 0f) + Cfg.Measure(it.lbl, 12, 1f).X + 20;
            float lx = x + w / 2f - (lw - 20) / 2f;
            int ly = mapTop + 26 + mapH + 5;
            foreach (var it in legend)
            {
                var lc = new Vector2(lx + legR, ly + 7);
                Raylib.DrawCircleV(lc, legR, NodeColor(it.k));
                DrawNodeIcon(it.k, lc.X, lc.Y, legR, Pal.RGBA(8, 12, 18));
                if (Two(it.k)) { DrawThenBattle(lc, legR, NodeColor(NodeKind.Combat)); lx += legR; }
                lx += legR * 2 + 6;
                Cfg.Text(it.lbl, new Vector2((int)lx, ly + 1), 12, 1f, Pal.TxtDim);
                lx += Cfg.Measure(it.lbl, 12, 1f).X + 20;
            }
            // C3: the OBJECTIVE-CLASS key, on its own row under the node-kind key. Two taxonomies
            // that answer different questions ("what node is this" vs "what ends this mission")
            // must not share a row — mixing them is how a legend stops being read. FUL-12's rule
            // still binds: a mark the map draws and the key does not name is an unexplained glyph,
            // so both marks are drawn here with the exact DrawClassMark geometry the nodes use.
            (Objective o, string lbl)[] classKey =
            {
                (Objective.Eliminate, "PITCHED - win the fight"),
                (Objective.Evac,      "TASKED - do the task"),
            };
            float cw2 = 0f;
            foreach (var it in classKey) cw2 += 12 + 6 + Cfg.Measure(it.lbl, 12, 1f).X + 22;
            float cx2 = x + w / 2f - (cw2 - 22) / 2f;
            int cy2 = ly + 19;
            foreach (var it in classKey)
            {
                DrawClassMark(cx2 + 5f, cy2 + 7f, 4.6f, it.o);
                cx2 += 12 + 6;
                Cfg.Text(it.lbl, new Vector2((int)cx2, cy2 + 1), 12, 1f, Pal.TxtDim);
                cx2 += Cfg.Measure(it.lbl, 12, 1f).X + 22;
            }
        }
        else  // fallback: legacy deployment cards (only if the map is unavailable)
        {
            string pick = $"SELECT DEPLOYMENT  >  MISSION {run.Mission + 1}";
            Cfg.Text(pick, new Vector2(x + w / 2 - (int)Cfg.Measure(pick, 15, 1f).X / 2, mapTop + 4), 15, 1f, Pal.Accent);
            int cw = (w - 60 - 32) / 3, ch = 118, cy = mapTop + 28, gap = 16;
            for (int i = 0; i < run.Offers.Count && i < 3; i++)
            {
                MissionCards[i] = new Rectangle(x + 30 + i * (cw + gap), cy, cw, ch);
                DrawDeployCard(MissionCards[i], run.Offers[i], run.Mission + 1);
            }
        }
        DrawRehabHover(g); DrawFallenHover(run);
        if (hasMap) DrawOpTip(run, new Rectangle(x + 24, opsY + 24, w - 48, mapH));
    }

    static Color NodeColor(NodeKind k) => k switch
    {
        NodeKind.Start => Pal.TxtDim,
        NodeKind.Elite => Pal.Elite,
        NodeKind.Supply => Pal.Good,
        NodeKind.Boss => Pal.Foe,
        NodeKind.Event => Pal.Suspect,    // W4: amber "?" — the interactive choice beat
        _ => Pal.Friend,
    };


    /// Draw the branching campaign DAG inside `region`: columns left-to-right (one per
    /// mission), edges as lines, the current position ringed, the reachable next nodes
    /// glowing + clickable (rects cached in NodeBtns), everything else dimmed.
    // ── PROGRAM RESONANCE P1 — a THEATRE OF OPERATIONS, not a debug graph ────────────────
    // Three complaints, three fixes, all in Raylib primitives (zero committed bytes):
    //   1. flat circles with single letters -> ring markers carrying DRAWN geometry, in the
    //      same vocabulary as the codex's enemy glyphs (a ring plus one interior primitive).
    //      Shape alone identifies the kind, so the map still reads under SIGHTLINE_CB=1.
    //   2. 1px grey lines -> a dark casing + a coloured core, and a direction chevron on the
    //      routes you can actually take.
    //   3. an empty white field -> faint contour bands + per-region column tinting, so C1's
    //      region names sit on ground that looks like ground.

    /// A stable 0..1 hash. The terrain must be identical every frame and must round-trip with
    /// the map, so it is derived from MapSeed by pure arithmetic — no Random allocation, no RNG
    /// draws (which would desync the seeded campaign), and nothing time-varying.
    static float MapHash(int a, int b)
    {
        int h = a * 374761393 + b * 668265263;
        h = (h ^ (h >> 13)) * 1274126177;
        return ((h ^ (h >> 16)) & 0x7fffffff) / 2147483647f;
    }

    /// Ground under the route graph: alternating region bands, hairline column dividers and a
    /// few seeded contour lines. Everything here is <= alpha 22, so it never competes with the
    /// nodes; it exists so the six named regions read as six PLACES.
    static void DrawMapTerrain(Rectangle f, int seed, int cols)
    {
        float colW = f.Width / cols;
        for (int c = 0; c < cols; c += 2)
            Raylib.DrawRectangle((int)(f.X + c * colW), (int)f.Y,
                                 (int)MathF.Ceiling(colW), (int)f.Height, Pal.RGBA(150, 175, 200, 9));
        for (int c = 1; c < cols; c++)
            Raylib.DrawRectangle((int)(f.X + c * colW), (int)f.Y, 1, (int)f.Height, Pal.RGBA(150, 175, 200, 12));

        const int segs = 30;
        for (int b = 0; b < 4; b++)
        {
            float ph   = MapHash(seed, b) * MathF.Tau;
            float amp  = (3f + MapHash(seed, b + 40) * 6f) * (f.Height / 200f);
            float freq = 1.2f + MapHash(seed, b + 80) * 1.5f;
            float baseY = f.Y + f.Height * (0.13f + 0.25f * b);
            var prev = new Vector2(f.X, baseY + MathF.Sin(ph) * amp);
            for (int i = 1; i <= segs; i++)
            {
                float u = i / (float)segs;
                var pt = new Vector2(f.X + u * f.Width,
                                     baseY + MathF.Sin(ph + u * freq * MathF.Tau) * amp);
                Raylib.DrawLineEx(prev, pt, 1f, Pal.RGBA(120, 152, 180, 26));
                prev = pt;
            }
        }
    }

    /// The interior mark of a campaign-map node. Drawn dark on the node's bright fill, sized
    /// off the node radius so it tracks the sized-to-fit map.
    static void DrawNodeIcon(NodeKind k, float cx, float cy, float rad, Color c)
    {
        float u = rad * 0.58f;                 // half-extent of the mark
        float t = MathF.Max(1.5f, rad * 0.17f);  // stroke weight
        var C = new Vector2(cx, cy);
        switch (k)
        {
            case NodeKind.Start:   // a launch chevron — "the file opens here"
                Raylib.DrawLineEx(new Vector2(cx - u * 0.55f, cy - u), new Vector2(cx + u * 0.65f, cy), t, c);
                Raylib.DrawLineEx(new Vector2(cx - u * 0.55f, cy + u), new Vector2(cx + u * 0.65f, cy), t, c);
                break;
            case NodeKind.Supply:  // a depot cross
                Raylib.DrawLineEx(new Vector2(cx - u, cy), new Vector2(cx + u, cy), t, c);
                Raylib.DrawLineEx(new Vector2(cx, cy - u), new Vector2(cx, cy + u), t, c);
                break;
            case NodeKind.Elite:   // a warning delta with a centre pip
                Raylib.DrawPolyLinesEx(new Vector2(cx, cy + u * 0.18f), 3, u * 1.15f, -90f, t, c);
                Raylib.DrawCircleV(new Vector2(cx, cy + u * 0.34f), MathF.Max(1f, t * 0.6f), c);
                break;
            case NodeKind.Event:   // a fork — the stem of a route splitting into a choice
                Raylib.DrawLineEx(new Vector2(cx, cy + u), new Vector2(cx, cy), t, c);
                Raylib.DrawLineEx(new Vector2(cx, cy), new Vector2(cx - u, cy - u), t, c);
                Raylib.DrawLineEx(new Vector2(cx, cy), new Vector2(cx + u, cy - u), t, c);
                break;
            case NodeKind.Boss:    // a solid diamond inside a ring tick — the heaviest mark on the map
                Raylib.DrawPoly(C, 4, u * 0.88f, 0f, c);
                Raylib.DrawPolyLinesEx(C, 4, u * 1.38f, 0f, MathF.Max(1f, t * 0.7f), c);
                break;
            default:               // BATTLE: a crosshair (one circle, four ticks)
                Raylib.DrawCircleLinesV(C, u * 0.52f, c);
                Raylib.DrawLineEx(new Vector2(cx - u, cy), new Vector2(cx - u * 0.66f, cy), t, c);
                Raylib.DrawLineEx(new Vector2(cx + u * 0.66f, cy), new Vector2(cx + u, cy), t, c);
                Raylib.DrawLineEx(new Vector2(cx, cy - u), new Vector2(cx, cy - u * 0.66f), t, c);
                Raylib.DrawLineEx(new Vector2(cx, cy + u * 0.66f), new Vector2(cx, cy + u), t, c);
                break;
        }
    }

    /// An event with a mission behind it wears the mark of a battle at its shoulder.
    static void DrawThenBattle(Vector2 at, float rad, Color fill)
    {
        var p = at + new Vector2(rad * 1.15f, rad * 0.55f); float r = rad * 0.72f;
        Raylib.DrawCircleV(p, r + 1.6f, Pal.RGBA(9, 13, 19)); Raylib.DrawCircleV(p, r, fill); DrawNodeIcon(NodeKind.Combat, p.X, p.Y, r, Pal.RGBA(8, 12, 18));
    }

    static void DrawCampaignMap(Run run, Rectangle region)
    {
        NodeBtns.Clear();
        int cols = Run.MaxMissions;
        var cur = run.CurrentNode;
        var reachable = new System.Collections.Generic.HashSet<int>();
        foreach (var to in run.NextNodes()) reachable.Add(to.Id);

        // RESONANCE C1 — REGION NAMES. The strategic layer used to read as a debug graph: six
        // unlabelled columns of one-letter glyphs. Each column is one operation, and each
        // operation now has a named, biome-true place derived from MapSeed (Voice.RegionName —
        // a pure hash, zero RNG draws, so it round-trips on load with the rest of the map).
        // The names take a 14px strip off the TOP of the region; the node field keeps the rest.
        const float hdrH = 14f;
        var field = new Rectangle(region.X, region.Y + hdrH, region.Width, region.Height - hdrH);
        float colW = region.Width / cols;
        for (int c = 0; c < cols; c++)
        {
            string rn = Voice.RegionName(c + 1, run.MapSeed);
            int rfs = FitSize(rn, 11, 8, (int)colW - 6);
            float rw = Cfg.Measure(rn, rfs, 1f).X;
            // the column you are standing in (and the ones you have cleared) read brighter
            bool past = cur != null && c <= cur.Col;
            Cfg.Text(rn, new Vector2((int)(region.X + (c + 0.5f) * colW - rw / 2f), (int)region.Y),
                     rfs, 1f, past ? Pal.TxtDim : Pal.Mix(Pal.TxtDim, Pal.Panel, 0.45f));
        }

        Vector2 Center(MissionNode n)
        {
            float cx = field.X + (n.Col + 0.5f) * (field.Width / cols);
            float cy = field.Y + (n.Row + 0.5f) * (field.Height / Math.Max(1, n.RowCount));
            return new Vector2(cx, cy);
        }

        // P1: ground first — region bands + seeded contours, all at <= alpha 22.
        DrawMapTerrain(field, run.MapSeed, cols);

        // P1: routes are a DARK CASING plus a coloured core, so a stroke reads as a road cut
        // through the terrain rather than a 1px hairline lost in it. The route you can take
        // also gets a direction chevron at its midpoint.
        // Yours are drawn last: ways cross at their middle, where the chevron is.
        foreach (var a in run.Map.OrderBy(a => a.Id == cur?.Id ? 1 : 0))
            foreach (var nid in a.Next)
            {
                var b = run.Map[nid];
                bool live = cur != null && a.Id == cur.Id && reachable.Contains(nid);        // outgoing from the current node
                Vector2 pa = Center(a), pb = Center(b);
                Raylib.DrawLineEx(pa, pb, live ? 5.4f : 3.6f, Pal.RGBA(9, 13, 19));
                Raylib.DrawLineEx(pa, pb, live ? 2.6f : 1.5f, live ? Pal.Accent : Pal.RGBA(66, 78, 92));
                if (live)
                {
                    Vector2 d = Vector2.Normalize(pb - pa);
                    Vector2 m = (pa + pb) * 0.5f;
                    var perp = new Vector2(-d.Y, d.X);
                    Raylib.DrawLineEx(m + d * 3.5f, m - d * 2.5f + perp * 4f, 1.8f, Pal.Accent);
                    Raylib.DrawLineEx(m + d * 3.5f, m - d * 2.5f - perp * 4f, 1.8f, Pal.Accent);
                }
            }

        var mouse = Mouse(); _opAt = -1;
        // W12: node size follows the region — the sized-to-fit map (150..250px tall) affords
        // bigger markers than the old fixed 124px strip did (base 10px radius grows to 12px
        // once the region clears 200px; BOSS keeps its +3 emphasis).
        float baseRad = region.Height >= 200 ? 12f : 10f;
        // W9: labels only exist on the 1-2 reachable nodes, so remembering ONE previously
        // drawn label rect is enough to dodge every possible overprint at RowCount <= 3.
        Rectangle prevLabel = default;
        bool hasPrevLabel = false;
        foreach (var n in run.Map)
        {
            Vector2 p = Center(n);
            bool isCur = cur != null && n.Id == cur.Id;
            bool canPick = reachable.Contains(n.Id);
            float rad = n.Kind == NodeKind.Boss ? baseRad + 3f : baseRad;
            // an event that has been answered is the battle behind it now
            bool then = n.Kind == NodeKind.Event && !n.NoFight; var kind = then && run.EventAt == n.Id ? NodeKind.Combat : n.Kind; then &= kind == NodeKind.Event;
            Color Lit(Color c) => n.Visited || isCur || canPick ? c : Pal.Mix(c, Pal.Panel, 0.7f);
            Color col = NodeColor(kind);

            // dim nodes that are neither visited, current, nor a current choice
            Color fill = Lit(col);
            if (canPick)
            {
                bool hov = Raylib.CheckCollisionPointRec(mouse, new Rectangle(p.X - rad - 4, p.Y - rad - 4, rad * 2 + 8, rad * 2 + 8));
                if (hov) _opAt = n.Id;
                Raylib.DrawCircleV(p, rad + (hov ? 6f : 4f), Raylib.Fade(Pal.Accent, hov ? 0.45f : 0.25f));  // glow
                NodeBtns.Add((n.Id, new Rectangle(p.X - rad - 4, p.Y - rad - 4, rad * 2 + 8, rad * 2 + 8)));
            }
            Raylib.DrawCircleV(p, rad + 1.6f, Pal.RGBA(9, 13, 19));     // P1: a dark seat, so the
            Raylib.DrawCircleV(p, rad, fill);                            // marker sits ON the terrain
            Raylib.DrawCircleLinesV(p, rad, isCur ? Pal.Txt : Pal.RGBA(10, 14, 20));
            if (isCur)                                                   // "you are here": ring + brackets
            {
                Raylib.DrawCircleLinesV(p, rad + 4, Pal.Accent);
                DrawCornerBrackets(new Rectangle(p.X - rad - 7, p.Y - rad - 7, rad * 2 + 14, rad * 2 + 14),
                                   Raylib.Fade(Pal.Accent, 0.85f), 5f);
            }

            // P1: drawn geometry replaces the single letter (see DrawNodeIcon).
            DrawNodeIcon(kind, p.X, p.Y, rad, Pal.RGBA(8, 12, 18));
            if (then) DrawThenBattle(p, rad, Lit(NodeColor(NodeKind.Combat)));

            if (canPick)  // label the choices with their objective (one clean line, readable size)
            {
                // W9: the inline label is the OBJECTIVE NAME ONLY — the old 3-line stack
                // (objective + intel + enemy hint at 9px) guaranteed overprint at the 41px row
                // pitch. Intel + hint live in the hover tooltip, which already duplicates them.
                // W4: an Event node is a "?" choice beat, not a fight — label it EVENT.
                bool asks = Game.Asks("node" + n.Id);        // clicked once
                if (asks) Raylib.DrawRing(p, rad + 5f, rad + 8f, 0, 360, 40, Pal.Good);
                string lbl = asks ? "GO?" : n.NoFight ? "EVENT" : ObjName(Game.PlaysAs(n.Card.Objective, n.Mission, run));
                const string first = "EVENT > "; bool both = then && !asks; if (both) lbl = first + lbl;
                int lw = (int)Cfg.Measure(lbl, 12, 1f).X;
                // C3: an EVENT node is not a fight and carries no class mark; every other choice
                // does. The mark takes a fixed 12px gutter to the LEFT of the name, so the label
                // block widens by 12px and the W9 collision nudge still owns the vertical.
                bool marked = !n.NoFight;
                const float markGutter = 12f;
                float blockW = lw + (marked ? markGutter : 0f);
                var lr = new Rectangle(p.X - blockW / 2f, p.Y + rad + (asks ? 10 : 3), blockW, 12);   // default: below, clear of the ring
                // "EVENT > DECAPITATE" is longer than its column: it gives way to the left, for the next column's marks are drawn over it
                if (both) lr.X = Math.Min(lr.X, p.X + field.Width / cols - baseRad - 6f - blockW);
                // collision nudge: if it would overprint the previously drawn label, flip above.
                if (hasPrevLabel && Raylib.CheckCollisionRecs(lr, prevLabel))
                    lr.Y = p.Y - rad - (asks ? 22 : 15);
                if (both) Raylib.DrawRectangleRec(new Rectangle(lr.X - 3f, lr.Y - 1f, blockW + 6f, TextRow(12) + 1f), Raylib.Fade(Pal.RGBA(9, 13, 19), 0.88f));      // the way here runs under it, in its own colour
                if (marked) DrawClassMark(lr.X + 4.5f, lr.Y + 6f, 4.2f, n.Card.Objective);
                Cfg.Text(lbl, new Vector2((int)(lr.X + (marked ? markGutter : 0f)), (int)lr.Y), 12, 1f,
                         asks ? Pal.Good : n.NoFight ? Pal.Suspect : Pal.Txt);
                if (both) Cfg.Text(first, new Vector2((int)(lr.X + markGutter), (int)lr.Y), 12, 1f, Pal.Suspect);
                prevLabel = lr; hasPrevLabel = true;
            }
        }

    }

    static int _opAt = -1;      // the operation under the pointer, on its card or on the map
    /// The next operations side by side: what it is, what it pays, who is there, what the task costs, what comes on top and where. The pointer brings up the rest.
    static void DrawOperations(Run run, Rectangle region)
    {
        var ops = run.NextNodes(); float k = MathF.Max(1f, Cfg.UiScale), gap = 12, cw = MathF.Min(420f, (region.Width - gap * (ops.Count - 1)) / ops.Count); int fit = (int)((region.Height - 30 * k + 2) / (16 * k));
        bool two = ops.Count == 1 && OpRows(run, ops[0]).Count > fit; if (two) cw = region.Width;       // an event and the fallen over it: the one way on has the whole width, and says it in two columns
        float x = region.X + (region.Width - cw * ops.Count - gap * (ops.Count - 1)) / 2;
        foreach (var n in ops)
        {
            var r = new Rectangle(x, region.Y, cw, region.Height); x += cw + gap; NodeBtns.Add((n.Id, r));
            if (Raylib.CheckCollisionPointRec(Mouse(), r)) _opAt = n.Id;
            bool asks = Game.Asks("node" + n.Id), hot = _opAt == n.Id; var kind = n.Kind == NodeKind.Event && run.EventAt == n.Id ? NodeKind.Combat : n.Kind; var ink = NodeColor(kind);
            Raylib.DrawRectangleRounded(r, 0.07f, 6, hot ? Pal.RGBA(24, 34, 46) : Pal.RGBA(13, 19, 27));
            Raylib.DrawRectangleLinesEx(r, asks || hot ? 2f : 1.2f, asks ? Pal.Good : hot ? ink : Pal.PanelBd);
            var dot = new Vector2(r.X + 18, r.Y + 7 + 9 * k); Raylib.DrawCircleV(dot, 9f, ink); DrawNodeIcon(kind, dot.X, dot.Y, 9f, Pal.RGBA(8, 12, 18));
            string pay = asks ? "CLICK AGAIN TO GO" : n.NoFight ? "NO FIGHT" : $"+{n.Intel} INTEL"; float pw = Cfg.Measure(pay, 13, 1f).X;
            string name = n.NoFight ? "EVENT" : ObjName(Game.PlaysAs(n.Card.Objective, n.Mission, run)); int fs = FitSize(name, 17, 12, (int)(cw - 34 - pw - 20));
            Cfg.Text(name, new Vector2(r.X + 34, r.Y + 7 + (17 - fs) * 0.5f * k), fs, 1f, Pal.Txt); Cfg.Text(pay, new Vector2(r.X + cw - pw - 10, r.Y + 9), 13, 1f, asks ? Pal.Good : Pal.Accent);
            int i = 0; float wide = two ? cw / 2 : cw;
            foreach (var (say, c) in OpRows(run, n).Take(two ? 2 * fit : fit)) { Cfg.Text(OneLine(say, 12, (int)wide - 22), new Vector2(r.X + 12 + i / fit * wide, r.Y + 30 * k + i % fit * 16 * k), 12, 1f, c); i++; }
        }
    }
    /// What the card of an operation says under its name, the most telling first.
    public static List<(string say, Color c)> OpRows(Run run, MissionNode n)
    {
        if (n.NoFight) return new() { ("A situation, and you choose", Pal.Suspect), ("No clear intel: that is for battles", Pal.TxtDim) };
        var l = new List<(string, Color)>(); var c = n.Card; bool ahead = n.Kind == NodeKind.Event && run.EventAt != n.Id;
        l.Add(($"{(c.EnemyDelta > 0 ? "Heavy" : c.EnemyDelta < 0 ? "Light" : "Standard")} force: {Voice.FactionEpithet(n.Faction).ToLowerInvariant().Replace("the ", "").ToUpperInvariant()}", c.EnemyDelta > 0 ? Pal.Foe : Pal.Txt));
        if (Run.CostStep(n) is >= 0 and var step) l.Add(($"The task: {TaskCosts[step]}", step > 1 ? Pal.Suspect : Pal.Txt));
        var met = n.Answers.Select(Answers.Name).ToList(); if (n.Kind == NodeKind.Boss) met.Insert(0, $"BOSS {Run.FinaleBossName(n.Faction).ToUpperInvariant()}"); else if (Bosses.MidLine(run, n) is { } mid) met.Insert(0, mid[..mid.IndexOf(": ")]);
        if (met.Count > 0) l.Add((string.Join(", ", met), Pal.Foe));
        if (ahead) l.Add(("On the way: a situation, you choose", Pal.Suspect));
        else if (c.Reward != RewardKind.None) l.Add(($"After the win: {(c.Reward == RewardKind.Heal && Run.SupplyGift ? "full squad heal" : c.RewardText)}", Pal.Good));
        if (Game.GroundNote(run, n) is { } ground) l.Add((ground, Pal.TxtDim));
        return l;
    }

    /// Who fell on this run, the last one first: the glyph they wore and the name. The pointer brings up what they were to the squad.
    static void DrawFallen(Run run, int x, int y, int w)
    {
        const string head = "THE FALLEN"; Cfg.Text(head, new Vector2(x, y + 4), 12, 1f, Pal.Foe); float at = x + Cfg.Measure(head, 12, 1f).X + 18; _fallen.Clear();
        for (int i = run.Memorial.Count - 1; i >= 0; i--)
        {
            var f = run.Memorial[i]; string name = Bare(f.Name); float nw = Cfg.Measure(name, 14, 1f).X + 38; var r = new Rectangle(at, y, nw, 22); bool last = f.Mission == run.Mission, hot = Raylib.CheckCollisionPointRec(Mouse(), r);
            if (at + nw > x + w - (i > 0 ? 40 : 0)) { Cfg.Text($"+{i + 1}", new Vector2(at, y + 3), 13, 1f, Pal.TxtDim); _fallen.Add((default, new Rectangle(at, y, 34, 22))); break; }
            Renderer.DrawCodexGlyph(f.Cls, new Vector2(at + 11, y + 11), Raylib.Fade(Pal.Foe, hot || last ? 0.95f : 0.55f), 0.85f);
            Cfg.Text(name, new Vector2(at + 24, y + 2), 14, 1f, hot || last ? Pal.Txt : Pal.TxtDim); _fallen.Add((f, r)); at += nw;
        }
    }
    static readonly List<(FallenRec f, Rectangle r)> _fallen = new();
    static void DrawFallenHover(Run run)
    {
        foreach (var (f, r) in _fallen) if (Raylib.CheckCollisionPointRec(Mouse(), r))
            if (f.Name != null) DrawHoverCard(f.Name, $"{FallenLine(run, f)}\nFell on mission {f.Mission}.", r.X, r.Y + r.Height + 4, Pal.Foe, 380);
            else DrawHoverCard("BEFORE THEM", string.Join(", ", run.Memorial.Take(run.Memorial.Count - _fallen.Count + 1).Reverse().Select(o => $"{Bare(o.Name)} (mission {o.Mission})")), r.X - 200, r.Y + r.Height + 4, Pal.Foe, 380);
    }
    /// What somebody who fell had been: class, rank, kills, and who they had stood beside.
    public static string FallenLine(Run run, FallenRec f)
    {
        string me = Bare(f.Name), line = $"{f.Cls}, {f.Rank}, {(f.Kills == 1 ? "1 kill" : $"{f.Kills} kills")}.";
        var near = run.BondTally.Where(b => b.Value >= Run.BondThreshold && b.Key.Split('|').Contains(me)).OrderByDescending(b => b.Value).Select(b => b.Key.Split('|').First(n => n != me)).ToList();
        return near.Count == 0 ? line : $"{line} Bonded with {(near.Count == 1 ? near[0] : string.Join(", ", near.SkipLast(1)) + " and " + near[^1])}.";
    }

    static void DrawOpTip(Run run, Rectangle region)
    {
        // hover tooltip: the chosen op's flavour (mod / objective / force / reward / enemy hint).
        // THE FORK PAYS: every string is composed by the PURE NodeHoverCard below, so FORKTEST can
        // assert what the fork SAYS on 50 seeds' worth of nodes without a window — and so the
        // EVENT node's lie (it used to print its sentinel card's "EVENT - ELIMINATE / Standard
        // force  +0 intel") cannot come back unnoticed.
        var mouse = Mouse(); var hovered = run.NextNodes().Find(n => n.Id == _opAt);
        if (hovered != null)
        {
            var c = hovered.Card;
            var hov = NodeHoverCard(hovered, run);
            string l1 = hov.Title, lc = hov.Class, l2 = hov.Body, l3 = hov.Reward, l4 = hov.Hint;
            int tw = Math.Max((int)Cfg.Measure(l1, 13, 1f).X,
                     Math.Max((int)Cfg.Measure(l2, 12, 1f).X,
                     Math.Max(lc != null ? (int)Cfg.Measure(lc, 12, 1f).X + 14 : 0,
                     Math.Max(l3 != null ? (int)Cfg.Measure(l3, 12, 1f).X : 0,
                     Math.Max(hov.Else != null ? (int)Cfg.Measure(hov.Else, 12, 1f).X : 0,
                              (int)Cfg.Measure(l4, 12, 1f).X))))) + 20;
            var pods = hov.Pods ?? Array.Empty<string>();
            if (hov.Ground != null) pods = pods.Prepend(hov.Ground).ToArray();
            pods = pods.SelectMany(p => WrapText(p, 12, (int)region.Width - 20)).ToArray();
            foreach (var p in pods) tw = Math.Max(tw, (int)Cfg.Measure(p, 12, 1f).X + 20);
            // the line over the map that asks for the second click lies under this card
            string again = Game.Asks("node" + hovered.Id) ? "CLICK IT AGAIN TO GO" : null; if (again != null) tw = Math.Max(tw, (int)Cfg.Measure(again, 13, 1f).X + 20);
            int th = (again != null ? 18 : 0) + (l3 != null ? 76 : 60) + (hov.Else != null ? 16 : 0) + (lc != null ? 16 : 0) + pods.Length * 16;   // extra row for the hint / class
            // over the cards and the map and not on them: the other choices, their labels and the way there stay readable while they are compared
            float tx = Math.Max(region.X, Math.Min(mouse.X + 14, region.X + region.Width - tw)), ty = Math.Max(4, region.Y - th - 3);
            var tip = new Rectangle(tx, ty, tw, th);
            Raylib.DrawRectangleRounded(tip, 0.12f, 6, Pal.RGBA(12, 18, 26));
            Raylib.DrawRectangleLinesEx(tip, 1.2f, NodeColor(hovered.Kind));
            Cfg.Text(l1, new Vector2((int)tx + 10, (int)ty + 8), 13, 1f, NodeColor(hovered.Kind));
            int row = (int)ty + 26;
            if (lc != null)
            {
                DrawClassMark(tx + 15f, row + 6f, 4.2f, c.Objective);
                Cfg.Text(lc, new Vector2((int)tx + 24, row), 12, 1f, ObjClassColor(c.Objective));
                row += 16;
            }
            Cfg.Text(l2, new Vector2((int)tx + 10, row), 12, 1f, Pal.Txt);
            if (l3 != null) Cfg.Text(l3, new Vector2((int)tx + 10, row + 16), 12, 1f, Pal.Accent);
            if (hov.Else != null) { row += 16; Cfg.Text(hov.Else, new Vector2((int)tx + 10, row + 16), 12, 1f, Pal.Accent); }
            int hintY = l3 != null ? row + 32 : row + 16;
            Cfg.Text(l4, new Vector2((int)tx + 10, hintY), 12, 1f, hov.IsEvent ? Pal.Suspect : Pal.Foe);
            foreach (var p in pods) Cfg.Text(p, new Vector2((int)tx + 10, hintY += 16), 12, 1f, Pal.Suspect);
            if (again != null) Cfg.Text(again, new Vector2((int)tx + 10, hintY + 17), 13, 1f, Pal.Good);
        }
    }

    // ── THE FORK PAYS — the campaign-map node hover, AS DATA ─────────────────────────────
    /// Everything the fork says about one node, composed with no draw call, no mouse read and no
    /// clock read. Two reasons it is a pure function and not inline strings:
    ///
    ///  1. THE EVENT NODE'S HOVER LIED, and nothing could see it. Run.CardForNode gives an Event
    ///     node a SENTINEL card (Objective = Eliminate, ModName "EVENT") whose only job is to keep
    ///     generic `node.Card` reads null-safe — and the tooltip printed it verbatim, so the one
    ///     node on the map that has no fight at all advertised "EVENT - ELIMINATE / Standard force
    ///     +0 intel". A pixel test cannot catch that; an assertion over these strings can.
    ///  2. The PITCHED premium has to be PRINTED or it is not a decision (DESIGN.md 3.A: the
    ///     player must be able to make the choice informed). The premium's arithmetic lives in
    ///     Run.ClassPremium and is quoted here from the same call the payout uses.
    public struct NodeHover
    {
        public string Title;    // "ELITE  -  ELIMINATE" / "EVENT  -  UNKNOWN SIGNAL"
        public string Class;    // the PITCHED / TASKED line; null on an Event node (it has no class)
        public string Body;     // resistance + payout (+ the class premium), or the Event no-fight line
        public string Reward;   // "+ Full squad heal", or null when the node pays no card reward
        public string Else;     // what a SUPPLY node gives instead when nobody needs its heal, or null
        public string Hint;     // Run.EnemyHint, or the Event's no-contact line
        public string[] Pods;   // the answer pods it holds, by name and what to do about them
        public string Ground;   // open ground and how big, or a tower and how many floors; and the biome
        public bool IsEvent;
    }

    /// The last node: who waits there, what it does and what has to go first. The shop before it is the last chance to buy against it.
    static string BossNodeLine(Run run, MissionNode n) => n.Kind != NodeKind.Boss ? null
        : $"{Run.FinaleBossName(n.Faction).ToUpperInvariant()}: {Run.FinaleKitClause(n.Faction)}" + (Game.FinaleWarded ? ". Warded: two relays have to be cut before anything hurts it" : "");

    /// What a task of each Run.TaskCost step is like beside the others: soldiers lost and turns, as SIGHTLINE_FORKTELE counted it.
    public static readonly string[] TaskCosts = { "safest, shortest", "safe, short", "riskier, longer", "riskiest, longest" };

    /// Pure. `run` is only asked for its act, its seed and its MapRule: whether the mission is a tower, and what a battle pays.
    public static NodeHover NodeHoverCard(MissionNode n, Run run = null)
    {
        if (n.NoFight)
        {
            // Name the unknown signal, say there is no fight — and price the column, so "+0 intel"
            // reads as the TRADE it is rather than as a missing number.
            int fightPays = Run.BaseIntel(n.Mission);
            return new NodeHover
            {
                Title   = "EVENT  -  UNKNOWN SIGNAL",
                Class   = null,
                Body    = run is { MapRule: > 4 } && Run.ForkPricesOn ? $"No fight - so no clear intel  (a battle here pays +{fightPays + Run.TaskPays[0]} to +{fightPays + Run.TaskPays[^1]})"
                                : $"No fight - so no clear intel  (a battle here pays +{fightPays})",
                Reward  = "+ Rewards come from the choice you make",
                Hint    = "NO CONTACT - A SITUATION, NOT A BATTLE",
                IsEvent = true,
            };
        }
        var c = n.Card;
        int prem = Run.ClassPremium(n.Kind, c.Objective);
        string force = c.EnemyDelta > 0 ? "Heavy resistance" : (c.EnemyDelta < 0 ? "Light resistance" : "Standard force");
        string task = ObjName(Game.PlaysAs(c.Objective, n.Mission, run));
        bool met = n.Kind == NodeKind.Event && run?.EventAt == n.Id, ahead = n.Kind == NodeKind.Event && !met;      // the situation before this mission: answered, or still to come
        return new NodeHover
        {
            Title   = ahead ? $"EVENT, THEN {task}" : met ? $"THE MISSION  -  {task}" : $"{c.ModName}  -  {task}",
            // C3: the CLASS is the headline property of a node, so it sits directly under the
            // name — above resistance, payout and reward.
            Class   = ObjClassLine(c.Objective, Game.ClearingEnds(c.Objective, n.Mission)),
            // Run.MapRule 5: the pay goes by what the task costs, so the card says both
            Body    = Run.CostStep(n) is >= 0 and var step ? $"{force}   +{n.Intel} intel  ({n.TaskPay:+0;-0} {task}: {TaskCosts[step]})"
                    : prem > 0 ? $"{force}   +{n.Intel} intel  (+{prem} PITCHED)"
                               : $"{force}   +{n.Intel} intel",
            Reward  = ahead ? $"+ On the way: a situation, and you choose. That is why it pays {n.Intel} and not {n.Intel - Run.EventDiscount}"
                    : met && run.EventPay != 0 ? $"The event: {Math.Abs(run.EventPay)} intel {(run.EventPay > 0 ? "more" : "less")} than that"
                    : c.Reward == RewardKind.None ? null : c.Reward == RewardKind.Heal && Run.SupplyGift ? "+ After the win: full squad heal (a wound stays)" : "+ " + c.RewardText,
            Else    = c.Reward == RewardKind.Heal && Run.SupplyGift ? "  If nobody needs it: a free re-roll in the shop" : null,
            Hint    = Run.EnemyHint(n),
            Ground  = Game.GroundNote(run, n),
            Pods    = new[] { Bosses.MidLine(run, n), BossNodeLine(run, n) }.Where(s => s != null).Concat(n.Answers.Select(k => $"{Answers.Name(k)}: {Answers.Advice(k)}")).ToArray(),
            IsEvent = false,
        };
    }

    /// The same card flattened to the ordered lines the tooltip paints, top to bottom. This is the
    /// shape FORKTEST asserts against.
    public static List<string> NodeHoverLines(Run run, MissionNode n)
    {
        var h = NodeHoverCard(n, run);
        var lines = new List<string> { h.Title };
        if (h.Class != null) lines.Add(h.Class);
        lines.Add(h.Body);
        if (h.Reward != null) lines.Add(h.Reward);
        if (h.Else != null) lines.Add(h.Else);
        lines.Add(h.Hint);
        if (h.Ground != null) lines.Add(h.Ground);
        if (h.Pods != null) lines.AddRange(h.Pods);
        return lines;
    }

    // ── P1 — REQUISITION / ARMORY ICONS ──────────────────────────────────────────────────
    // A weapon mod, a consumable and a counter-prep used to be visually identical cards. The
    // fix is TRANSCRIBED GEOMETRY, not art: every mark below is circles and lines in the same
    // vocabulary as DrawActionIcon and the codex glyphs, so nothing is committed to the repo
    // and nothing fights the existing language. Shape is the whole signal — colour is only
    // inherited from the card's enabled/disabled state, so SIGHTLINE_CB=1 is a no-op here.

    /// Which mark a slate row wears. Item ids come from Game's shop table (0..4 fixed block,
    /// then the weapon mods, then the dynamic COUNTER-PREP slot).
    static string ShopIconId(int item)
    {
        if (Game.IsModItem(item) || Upgrades.Of(Game.GearOf(item))?.Kind == UpKind.Mod) return "mod";
        if (item == Game.PrepItem) return "prep";
        if (item >= Game.UtilBase) return Game.GearOf(item) == UpId.Frag ? "frag" : "util";
        if (Game.GearOf(item) == UpId.UtilityRig) return "util";
        return item switch { 0 => "med", 1 => "surge", 2 => "train", 3 => "frag", 4 => "armor", _ => "mod" };
    }

    static void DrawShopIcon(string id, float cx, float cy, Color c)
    {
        switch (id)
        {
            case "med":     // aid cross in a ring
                Raylib.DrawCircleLinesV(new Vector2(cx, cy), 9f, c);
                Raylib.DrawLineEx(new Vector2(cx - 4.5f, cy), new Vector2(cx + 4.5f, cy), 2.2f, c);
                Raylib.DrawLineEx(new Vector2(cx, cy - 4.5f), new Vector2(cx, cy + 4.5f), 2.2f, c);
                break;
            case "surge":    // an ampoule: a body with a plunger, and an up-tick (a boost)
                Raylib.DrawRectangleLinesEx(new Rectangle(cx - 3.5f, cy - 4f, 7f, 11f), 1.6f, c);
                Raylib.DrawLineEx(new Vector2(cx, cy - 9f), new Vector2(cx, cy - 4f), 2f, c);
                Raylib.DrawLineEx(new Vector2(cx - 3.5f, cy - 6.5f), new Vector2(cx + 3.5f, cy - 6.5f), 1.6f, c);
                break;
            case "train":   // a rank chevron pair
                Raylib.DrawLineEx(new Vector2(cx - 7f, cy + 1f), new Vector2(cx, cy - 5f), 2f, c);
                Raylib.DrawLineEx(new Vector2(cx + 7f, cy + 1f), new Vector2(cx, cy - 5f), 2f, c);
                Raylib.DrawLineEx(new Vector2(cx - 7f, cy + 7f), new Vector2(cx, cy + 1f), 2f, c);
                Raylib.DrawLineEx(new Vector2(cx + 7f, cy + 7f), new Vector2(cx, cy + 1f), 2f, c);
                break;
            case "frag":    // the action bar's grenade, verbatim vocabulary: body + fuse + cap
                Raylib.DrawCircleLines((int)cx, (int)(cy + 2f), 6f, c);
                Raylib.DrawLineEx(new Vector2(cx, cy - 4f), new Vector2(cx, cy - 8f), 1.8f, c);
                Raylib.DrawLineEx(new Vector2(cx - 2.5f, cy - 8f), new Vector2(cx + 2.5f, cy - 8f), 1.6f, c);
                break;
            case "util":    // the action bar's canister
                DrawActionIcon("item", cx, cy, c);
                break;
            case "armor":   // a plated shield
                DrawShieldOutline(cx, cy, 8f, 2f, c);
                Raylib.DrawLineEx(new Vector2(cx - 4f, cy - 1f), new Vector2(cx + 4f, cy - 1f), 1.4f, c);
                break;
            case "prep":    // a shield with a counter-slash: a prepared, situational block
                DrawShieldOutline(cx, cy, 8f, 2f, c);
                Raylib.DrawLineEx(new Vector2(cx - 5f, cy + 4f), new Vector2(cx + 5f, cy - 5f), 1.8f, c);
                break;
            default:        // "mod": a crosshair — the weapon-upgrade family
                Raylib.DrawCircleLinesV(new Vector2(cx, cy), 5.5f, c);
                Raylib.DrawLineEx(new Vector2(cx - 9f, cy), new Vector2(cx - 6.5f, cy), 2f, c);
                Raylib.DrawLineEx(new Vector2(cx + 6.5f, cy), new Vector2(cx + 9f, cy), 2f, c);
                Raylib.DrawLineEx(new Vector2(cx, cy - 9f), new Vector2(cx, cy - 6.5f), 2f, c);
                Raylib.DrawLineEx(new Vector2(cx, cy + 6.5f), new Vector2(cx, cy + 9f), 2f, c);
                break;
        }
    }

    /// A five-sided shield outline (flat top, tapered point). Its own helper because both the
    /// armor and counter-prep marks use it.
    static void DrawShieldOutline(float cx, float cy, float r, float t, Color c)
    {
        var tl = new Vector2(cx - r * 0.78f, cy - r * 0.8f);
        var tr = new Vector2(cx + r * 0.78f, cy - r * 0.8f);
        var ml = new Vector2(cx - r * 0.78f, cy + r * 0.15f);
        var mr = new Vector2(cx + r * 0.78f, cy + r * 0.15f);
        var bt = new Vector2(cx, cy + r * 0.95f);
        Raylib.DrawLineEx(tl, tr, t, c);
        Raylib.DrawLineEx(tl, ml, t, c);
        Raylib.DrawLineEx(tr, mr, t, c);
        Raylib.DrawLineEx(ml, bt, t, c);
        Raylib.DrawLineEx(mr, bt, t, c);
    }

    /// A weapon-kind silhouette for the ARMORY rows: a receiver bar plus the one feature that
    /// tells the family apart (barrel length, scope, drum, wide muzzle, stubby body).
    static void DrawWeaponIcon(WeaponKind k, float cx, float cy, Color c)
    {
        switch (k)
        {
            case WeaponKind.Shotgun:   // short body, wide muzzle
                Raylib.DrawLineEx(new Vector2(cx - 8f, cy), new Vector2(cx + 5f, cy), 2.6f, c);
                Raylib.DrawLineEx(new Vector2(cx + 5f, cy - 3.5f), new Vector2(cx + 5f, cy + 3.5f), 2f, c);
                Raylib.DrawLineEx(new Vector2(cx - 8f, cy), new Vector2(cx - 10f, cy + 4f), 2f, c);
                break;
            case WeaponKind.Sniper:    // long barrel + a scope ring above the receiver
                Raylib.DrawLineEx(new Vector2(cx - 10f, cy + 1f), new Vector2(cx + 10f, cy + 1f), 2.2f, c);
                Raylib.DrawCircleLinesV(new Vector2(cx + 1f, cy - 4f), 3.2f, c);
                Raylib.DrawLineEx(new Vector2(cx - 10f, cy + 1f), new Vector2(cx - 12f, cy + 5f), 2f, c);
                break;
            case WeaponKind.Lmg:       // receiver + a belt drum under it
                Raylib.DrawLineEx(new Vector2(cx - 9f, cy - 2f), new Vector2(cx + 10f, cy - 2f), 2.6f, c);
                Raylib.DrawCircleLinesV(new Vector2(cx - 1f, cy + 4f), 4.2f, c);
                Raylib.DrawLineEx(new Vector2(cx + 6f, cy - 2f), new Vector2(cx + 6f, cy + 3f), 1.6f, c);
                break;
            case WeaponKind.Smg:       // stubby body + a short angled magazine
                Raylib.DrawLineEx(new Vector2(cx - 6f, cy - 1f), new Vector2(cx + 7f, cy - 1f), 2.6f, c);
                Raylib.DrawLineEx(new Vector2(cx - 1f, cy - 1f), new Vector2(cx - 3f, cy + 6f), 2.2f, c);
                Raylib.DrawLineEx(new Vector2(cx - 6f, cy - 1f), new Vector2(cx - 8f, cy + 2f), 2f, c);
                break;
            default:                   // RIFLE: receiver + straight magazine + stock
                Raylib.DrawLineEx(new Vector2(cx - 9f, cy - 1f), new Vector2(cx + 10f, cy - 1f), 2.4f, c);
                Raylib.DrawLineEx(new Vector2(cx + 1f, cy - 1f), new Vector2(cx + 1f, cy + 6f), 2.2f, c);
                Raylib.DrawLineEx(new Vector2(cx - 9f, cy - 1f), new Vector2(cx - 11f, cy + 3f), 2f, c);
                break;
        }
    }

    static void DrawSupport(Game g, int slot, int item, int k, int n, int x, int top, int w, int h)
    {
        if (k == 0) Cfg.Text(g.SupportTaken ? "FOR THE NEXT MISSION: CHOSEN" : "FOR THE NEXT MISSION: ONE OF THESE", new Vector2(x, top), 13, 1f, Pal.Accent);
        if (k == 0 && g.NextGround() is { } ground) { int left = w - (int)Cfg.Measure("FOR THE NEXT MISSION: ONE OF THESE", 13, 1f).X - 20, gs = FitSize(ground, 13, 10, left); Cfg.Text(ground, new Vector2(x + w - Cfg.Measure(ground, gs, 1f).X, top), gs, 1f, Pal.Suspect); }
        const int gap = 10; float cw = (w - (n - 1) * gap) / (float)n; var r = new Rectangle(x + k * (cw + gap), top + TextRow(16), cw, h); ShopBtns[slot] = r;
        bool can = g.CanBuy(item), mine = g.SupportBought(item), hover = can && Raylib.CheckCollisionPointRec(Mouse(), r);
        Raylib.DrawRectangleRounded(r, 0.1f, 6, hover ? Pal.RGBA(24, 34, 46) : Pal.RGBA(14, 20, 28));
        Raylib.DrawRectangleLinesEx(r, 1.5f, mine ? Pal.Good : can ? hover ? Pal.Accent : Pal.PanelBd : Pal.RGBA(40, 46, 54));
        string tag = mine ? "BOUGHT" : g.CostTag(item); int tagW = (int)Cfg.Measure(tag, 14, 1f).X, nameW = (int)cw - 24 - tagW - 10; string name = item == Game.PrepItem ? "COUNTER-PREP" : g.ShopNameAt(item);
        int fs = FitSize(name, 16, 12, nameW); Cfg.Text(Clip(name, fs, nameW), new Vector2(r.X + 12, r.Y + 9), fs, 1f, can || mine ? Pal.Txt : Pal.TxtDim);
        Cfg.Text(tag, new Vector2(r.X + cw - tagW - 12, r.Y + 10), 14, 1f, mine || !g.SupportTaken && g.RunState.Intel >= g.ShopCostAt(item) ? Pal.Good : g.SupportTaken ? Pal.TxtDim : Pal.Foe);
        var says = WrapText(g.ShopDescAt(item) + (item == Game.PrepItem && !g.SupportTaken && g.ShopEffect(item) is var at && at.Contains("wasted") ? at.StartsWith("for ") ? $" For {at[4..].Split(", wasted")[0]} only." : " Wasted against anybody else." : ""), 12, (int)cw - 24);
        for (int i = 0; i < Math.Min(4, says.Count); i++) Cfg.Text(i == 3 && says.Count > 4 ? Clip(string.Join(" ", says.Skip(3)), 12, (int)cw - 24) : says[i], new Vector2(r.X + 12, r.Y + 32 + i * TextRow(13)), 12, 1f, can || mine ? Pal.TxtDim : Pal.RGBA(90, 100, 112));
    }

    static void DrawRequisition(Game g)
    {
        var run = g.RunState;
        Raylib.DrawRectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH, Raylib.Fade(Pal.RGBA(5, 8, 11), 0.85f));

        // ROTATING OFFER: only the items in this barracks' slate are shown (a smaller, prioritised
        // set), so the player chooses among ~5 rather than buying the one obvious item out of ~10.
        // ShopBtns are indexed by SLOT; the underlying item id is offer[slot].
        var offer = g.ShopSlots();
        // support for one mission has a strip of its own under the slate: one of it, and the others close
        var strip = Enumerable.Range(0, offer.Count).Where(s => g.IsSupport(offer[s])).ToList(); var slate = Enumerable.Range(0, offer.Count).Except(strip).ToList();
        int items = slate.Count, supH = 34 + 4 * TextRow(13) + 8, stripH = strip.Count > 0 ? TextRow(16) + supH + 8 : 0;
        // W5: the row grows with the user text scale — the card packs FIVE stacked rows (title,
        // two wrapped desc lines, the effect line, the BUY column) into 78px, which is already the
        // tightest surface in the game at 100%. TextRow() converts an authored row pitch into a
        // scaled one so those five rows keep their spacing instead of overprinting each other.
        int ih = 78 + TextRow(20) - 20 + TextRow(13), gap = 10;      // two rows for what it does here
        int squadH = 40;
        // Lay the slate out as a 2-COLUMN grid so every row keeps a comfortable, legible height and
        // the whole card still clears ScreenH (the slate is ~5-6 items).
        int chrome = 104 + squadH + 60 + stripH;
        const int cols = 2;
        int rowsPerCol = (items + cols - 1) / cols;
        int shopH = chrome + rowsPerCol * (ih + gap);
        // The armory sub-screen is a single shorter column, so size the card to the active view —
        // otherwise the taller shop card clips off the top/bottom of the screen.
        bool board = g.ArmorySoldier == null;
        int armoryH = board ? LoadoutH(run) : 104 + 28 + Run.RosterMax * 52 + 64;
        // P1: the slate card widens 760 -> 808 to pay for the 24px icon gutter added to every
        // row, so the TEXT column keeps exactly the width it had (366 - 28 - 24 == 342 - 28).
        // Verified against the pre-P1 shot: no desc/effect line reflows or clips.
        int w = g.ArmoryMode ? board ? LoadoutW : ArmoryPanelW() : 808, h = g.ArmoryMode ? armoryH : shopH;
        int x = Cfg.ScreenW / 2 - w / 2, y = Cfg.ScreenH / 2 - h / 2;
        y -= (int)((1f - Util.EaseOutQuad(PanelAnim("requisition", 0.15f))) * 16f);  // slide-down entrance
        var card = new Rectangle(x, y, w, h);
        Raylib.DrawRectangleRounded(card, 0.04f, 8, Pal.Panel);
        Raylib.DrawRectangleLinesEx(card, 1.5f, Pal.PanelBd);

        string title = g.ArmoryMode ? "LOADOUT" : "REQUISITION";
        Cfg.TitleText(title, new Vector2(x + w / 2 - (int)Cfg.TitleMeasure(title, 36, 1f).X / 2, y + 24), 36, 1f, Pal.Accent);
        if (run.LastFailed && run.Report.Count > 0)      // the first screen after a lost mission says so (Game.EnterBarracks puts the line on top)
        {
            string lost = $"MISSION {run.Mission} FAILED  -  {run.Report[0]}";
            Cfg.Text(lost, new Vector2(x + w / 2 - (int)Cfg.Measure(lost, 13, 1f).X / 2, y + 7), 13, 1f, Pal.Foe);
        }
        // W9: the salvage bank shares the header — where the slate re-roll below spends it
        string intel = $"INTEL AVAILABLE: {run.Intel}" + (Game.RerollForIntel ? "" : $"   |   SALVAGE: {g.BarracksSalvage}");
        Cfg.Text(intel, new Vector2(x + w / 2 - (int)Cfg.Measure(intel, 16, 1f).X / 2, y + 66), 16, 1f, Pal.Good);

        // ARMORY toggle (top-right of the card): swap to the re-arm sub-screen and back.
        ArmoryToggle = new Rectangle(x + w - 132, y + 24, 108, 30);
        bool ath = Raylib.CheckCollisionPointRec(Mouse(), ArmoryToggle);
        Raylib.DrawRectangleRounded(ArmoryToggle, 0.3f, 6, g.ArmoryMode ? Pal.Accent : (ath ? Pal.RGBA(24, 34, 46) : Pal.RGBA(14, 20, 28)));
        Raylib.DrawRectangleLinesEx(ArmoryToggle, 1.4f, g.ArmoryMode ? Pal.Accent : Pal.PanelBd);
        CenterText(g.ArmoryMode ? "< SHOP" : "LOADOUT [A]", ArmoryToggle, 13, g.ArmoryMode ? Pal.RGBA(3, 18, 26) : Pal.Txt);

        if (g.ArmoryMode && board) { DrawLoadout(g, x, y, w, h); return; }
        if (g.ArmoryMode) { DrawArmory(g, x, y, w, h); return; }

        // squad HP strip so the player can judge whether a heal/stim is worth it
        DrawSquadHpStrip(run.Squad, x + 30, y + 96, w - 60);

        int gridTop = y + 104 + squadH;
        int colGap = 16;
        int colW = (w - 60 - colGap) / 2;
        for (int k = 0; k < strip.Count; k++) if (strip[k] < ShopBtns.Length) DrawSupport(g, strip[k], offer[strip[k]], k, strip.Count, x + 30, gridTop + rowsPerCol * (ih + gap), w - 60, supH);
        for (int at = 0; at < items && slate[at] < ShopBtns.Length; at++)
        {
            int slot = slate[at], i = offer[slot];   // underlying item id for this slate slot
            int col = at / rowsPerCol, rowInCol = at % rowsPerCol;
            var r = new Rectangle(x + 30 + col * (colW + colGap), gridTop + rowInCol * (ih + gap), colW, ih);
            ShopBtns[slot] = i == Game.Bought ? default : r;
            if (i == Game.Bought)
            {
                Raylib.DrawRectangleLinesEx(r, 1f, Pal.RGBA(40, 46, 54));
                CenterText("BOUGHT", r, 14, Pal.RGBA(70, 80, 92));
                continue;
            }
            bool can = g.CanBuy(i);
            bool hover = can && Raylib.CheckCollisionPointRec(Mouse(), r);
            Raylib.DrawRectangleRounded(r, 0.1f, 6, hover ? Pal.RGBA(24, 34, 46) : Pal.RGBA(14, 20, 28));
            Raylib.DrawRectangleLinesEx(r, 1.5f, can ? (hover ? Pal.Accent : Pal.PanelBd) : Pal.RGBA(40, 46, 54));
            Color txt = can ? Pal.Txt : Pal.TxtDim;
            // V1 defect fix: the card title was drawn with no width limit, so a long name ran
            // straight into its right-aligned price — "COUNTER-PREP: SYNDICATE" + "12 INTEL"
            // rendered as "SYNDICATE2 INTEL". Reserve the measured price column, then shrink the
            // title (18 -> 14) to fit; Clip is only the last-resort backstop.
            // P1: a 26px icon gutter on the left of every card. The text column shifts with it
            // (the title/desc/effect all measure against the reduced width) so nothing reflows
            // into the price column at any text scale.
            const int icoGut = 24;
            DrawShopIcon(ShopIconId(i), r.X + 14 + 10, r.Y + 22, can ? (hover ? Pal.Accent : Pal.Txt) : Pal.TxtDim);
            int textX = (int)r.X + 14 + icoGut;
            int icost = g.ShopCostAt(i);
            string cost = g.CostTag(i);
            int costW = (int)Cfg.Measure(cost, 16, 1f).X;
            int titleMaxW = (int)r.Width - 28 - icoGut - costW - 12;
            string sname = g.ShopNameAt(i);
            int snameFs = FitSize(sname, 18, 14, titleMaxW);
            Cfg.Text(Clip(sname, snameFs, titleMaxW), new Vector2(textX, (int)r.Y + 10 + (18 - snameFs) / 2), snameFs, 1f, txt);
            // W11: the desc WRAPS to (max) two 11px lines inside the card — several descs (FRAG
            // CACHE, BALLISTIC PLATING, the prep rows) measured wider than the card and ran under
            // the neighbouring column. Two lines cover every current desc; Clip is the backstop.
            // R2 FIX 3: shrink one step rather than ellipsize. At 120% these bodies wrapped to a
            // third row and the Clip backstop below ate the tail mid-word.
            int descW = (int)r.Width - 28 - icoGut;
            int descFs = FitWrap(g.ShopDescAt(i), CardBodySize, CardBodyMinSize, descW, CardBodyRows);
            var descLines = WrapText(g.ShopDescAt(i), descFs, descW);
            if (descLines.Count > CardBodyRows)
            {
                descLines[1] = Clip(descLines[1] + " " + string.Join(" ", descLines.GetRange(2, descLines.Count - 2)), descFs, descW);
                descLines.RemoveRange(2, descLines.Count - 2);
            }
            for (int li = 0; li < descLines.Count; li++)
                Cfg.Text(descLines[li], new Vector2(textX, (int)r.Y + 32 + li * TextRow(13)), descFs, 1f, Pal.TxtDim);
            // W5: the effect line and the BUY / "- unavailable -" column share the card's last row,
            // and the effect line was drawn with NO width limit — at 100% "counters SYNDICATE for
            // one mission" already stopped a couple of px short of "[ BUY ]", and any text scale
            // pushed it straight through. Reserve the measured right column and clip to what's left.
            string rightLbl = can ? "[ BUY ]" : run.Intel < icost ? "TOO DEAR" : "";      // otherwise the effect line says why
            int rightW = (int)Cfg.Measure(rightLbl, 12, 1f).X + 22;
            int effMaxW = (int)r.Width - 28 - icoGut - rightW;
            int effY = (int)r.Y + 32 + 2 * TextRow(13) + 1;
            // two rows, and one partner fewer by name rather than a name cut off
            var eff = WrapText(g.ShopEffect(i), 12, effMaxW);
            if (eff.Count > 2) eff = WrapText(g.ShopEffect(i, 1), 12, effMaxW);
            for (int li = 0; li < Math.Min(2, eff.Count); li++)
                Cfg.Text(Clip(li == 1 && eff.Count > 2 ? string.Join(" ", eff.Skip(1)) : eff[li], 12, effMaxW), new Vector2(textX, effY + li * TextRow(13)), 12, 1f, can ? Pal.Accent : Pal.TxtDim);
            Color cc = run.Intel >= icost && (i != 0 || can || !g.AnyPatient) ? Pal.Good : Pal.Foe;
            Cfg.Text(cost, new Vector2((int)(r.X + r.Width - costW - 14), (int)r.Y + 12), 16, 1f, cc);
            Cfg.Text(rightLbl, new Vector2((int)(r.X + r.Width - (int)Cfg.Measure(rightLbl, 12, 1f).X - 14), effY), 12, 1f, can ? Pal.Accent : Pal.TxtDim);
        }

        ShopProceed = new Rectangle(x + w / 2 - 130, y + h - 60, 260, 44);
        ProceedPlate(g);

        // ---- W9: paid slate RE-ROLL (salvage sink; Game refuses the click when broke) ----
        // R2 FIX 3: the button was a fixed 178px and its label overran the chrome at 120%.
        // Size it to the measured label (right edge pinned; it grows leftward) and never let it
        // reach PROCEED — 24px of padding keeps the label inside its own frame at every scale.
        string rrLbl = g.RerollIsFree ? "RE-ROLL SLATE (FREE)" : $"RE-ROLL SLATE ({g.RerollCost} {(Game.RerollForIntel ? "INTEL" : "SALVAGE")})";
        int rrW = Math.Max(178, (int)MathF.Ceiling(Cfg.Measure(rrLbl, 12, 1f).X) + 24);
        rrW = Math.Min(rrW, (int)(x + w - 30 - (ShopProceed.X + ShopProceed.Width + 12)));
        ShopReroll = new Rectangle(x + w - 30 - rrW, y + h - 56, rrW, 36);
        bool srCan = g.CanReroll;
        bool srHov = srCan && Raylib.CheckCollisionPointRec(Mouse(), ShopReroll);
        Raylib.DrawRectangleRounded(ShopReroll, 0.3f, 8, srHov ? Pal.RGBA(30, 44, 34) : Pal.RGBA(14, 20, 28));
        Raylib.DrawRectangleLinesEx(ShopReroll, 1.4f, srCan ? (srHov ? Pal.VipGold : g.RerollIsFree ? Pal.Good : Pal.PanelBd) : Pal.RGBA(40, 46, 54));
        CenterText(rrLbl, ShopReroll, FitSize(rrLbl, 12, 9, rrW - 12), srCan ? (srHov ? Pal.VipGold : g.RerollIsFree ? Pal.Good : Pal.Txt) : Pal.TxtDim);
    }

    // ── THE FIT — the ARMORY weapon row's two strings stop sharing a band ──────────────────────
    //
    // The blurb started at a LITERAL r.X+48 with no width budget; the price/EQUIPPED tag was
    // right-aligned through Cfg.Measure, i.e. it SCALED while the blurb's start did not. At 100%
    // that left ~20 px of slack, which is inside the noise of a font change; at 110% the '[' of
    // "[ 7 INTEL ]" touched the 'p' of "clip"; at 120% the two strings were painted into the same
    // pixels and neither read. The repair is vertical, not a truncation: the tag moves up onto the
    // NAME's band — where the longest weapon name leaves ~240 px of clear air — so the blurb owns
    // the row's full width and the two can no longer converge at any text size. The card also
    // widens 560 -> 600 so the longest blurb (SNIPER, 49 chars = 423 px at 120%) keeps a real
    // margin rather than the 15 px the old width would have left it.
    public const int ArmoryCardW = 600, ArmoryRowH = 56, ArmoryTextX = 48, ArmoryPadR = 14;
    public const int ArmoryNameFs = 17, ArmoryBlurbFs = 12, ArmoryTagFs = 13, ArmoryBlurbY = 31;
    /// The tag's y INSIDE the row. Pre-fix it was 20 — squarely inside the 12 px blurb's band at
    /// every scale above 100%. SIGHTLINE_OLDFIT=1 puts it back so the gate can fail on it.
    public static int ArmoryTagY => OldFit ? 20 : 10;
    public static int ArmoryPanelW() => OldFit ? 560 : ArmoryCardW;
    public static int ArmoryRowW() => ArmoryPanelW() - 60;
    /// The blurb's real budget: the row, less its left text inset and its right padding.
    public static int ArmoryBlurbWidth() => ArmoryRowW() - ArmoryTextX - ArmoryPadR;

    /// The ARMORY sub-screen of REQUISITION: re-arm a soldier with a different weapon their class
    /// can carry (Weapon.ArmoryOptions). The soldier was picked on the loadout board. A flat
    /// Intel cost; the choice persists on the soldier across the run.
    static void DrawArmory(Game g, int x, int y, int w, int h)
    {
        var run = g.RunState;
        ArmoryWeaponBtns.Clear();
        var mouse = Mouse();

        string sub = $"ARMORY  -  re-arm a soldier ({Game.ArmoryCost} INTEL each)";
        Cfg.Text(sub, new Vector2(x + 30, y + 92), 14, 1f, Pal.TxtDim);

        int iy = y + 118;
        var u = g.ArmorySoldier;
        Cfg.Text($"RE-ARM  {u.Name} ({u.Cls})", new Vector2(x + 30, iy), 14, 1f, Pal.Accent);
        iy += 24;
        var opts = Weapon.ArmoryOptions(u.Cls);
        foreach (var k in opts)
        {
            var r = new Rectangle(x + 30, iy, w - 60, ArmoryRowH);
            ArmoryWeaponBtns.Add(r);
            bool current = u.Weapon != null && u.Weapon.Kind == k;
            bool can = g.CanRearm(u, k);
            bool hov = can && Raylib.CheckCollisionPointRec(mouse, r);
            Color bg = current ? Pal.RGBA(20, 40, 30) : (hov ? Pal.RGBA(24, 34, 46) : Pal.RGBA(14, 20, 28));
            Raylib.DrawRectangleRounded(r, 0.1f, 6, bg);
            Raylib.DrawRectangleLinesEx(r, 1.4f, current ? Pal.Good : (can ? (hov ? Pal.Accent : Pal.PanelBd) : Pal.RGBA(40, 46, 54)));
            var probe = Weapon.Make(k);
            Color wic = current ? Pal.Good : (can ? (hov ? Pal.Accent : Pal.Txt) : Pal.TxtDim);
            DrawWeaponIcon(k, r.X + 28, r.Y + 28, wic);   // P1: the family reads before the name
            Cfg.Text(probe.Name, new Vector2((int)r.X + ArmoryTextX, (int)r.Y + 8), ArmoryNameFs, 1f, current ? Pal.Good : (can ? Pal.Txt : Pal.TxtDim));
            Cfg.Text(Weapon.KindBlurb(k), new Vector2((int)r.X + ArmoryTextX, (int)r.Y + ArmoryBlurbY), ArmoryBlurbFs, 1f, Pal.TxtDim);
            // THE FIT: the right-hand tag shares the NAME's band, not the BLURB's. See ArmoryTagY.
            string tag = current ? "EQUIPPED" : (can ? $"[ {Game.ArmoryCost} INTEL ]" : "- need intel -");
            int tagFs = current || can ? ArmoryTagFs : ArmoryBlurbFs;
            Color tagCol = current ? Pal.Good : (can ? Pal.Accent : Pal.Foe);
            Cfg.Text(tag, new Vector2((int)(r.X + r.Width - (int)Cfg.Measure(tag, tagFs, 1f).X - ArmoryPadR),
                                      (int)r.Y + ArmoryTagY), tagFs, 1f, tagCol);
            iy += 64;
        }
        Cfg.Text("[Esc] back to soldier list", new Vector2(x + 30, iy + 4), 12, 1f, Pal.TxtDim);

        ShopProceed = new Rectangle(x + w / 2 - 130, y + h - 60, 260, 44);
        ProceedPlate(g);
    }

    /// As much of a line as fits, cut between words.
    static string OneLine(string s, int size, int wide)
    {
        if (Cfg.Measure(s, size, 1f).X <= wide) return s;
        while (s.LastIndexOf(' ') is > 0 and var k && Cfg.Measure(s + "...", size, 1f).X > wide) s = s[..k].TrimEnd(',', '.', ' ');
        return s + "...";
    }

    static string ObjName(Objective o) => o switch
    {
        Objective.Hack => "HACK", Objective.Evac => "EXTRACT", Objective.Escort => "ESCORT VIP",
        Objective.Sabotage => "SABOTAGE", Objective.Rescue => "RESCUE", Objective.Defend => "DEFEND",
        Objective.Decapitate => "DECAPITATE", Objective.Steal => "STEAL", _ => "ELIMINATE",
    };

    // ── C3 THE TWO GAMES — the objective CLASS, said out loud ────────────────────────────────
    // Measured on mid-run campaign nodes: an objective that ends only when bodies fall wins 38.5%
    // (n=247); the six that end on a task win 81.5% (n=1243). That 43-point spread is the single
    // largest predictor of how hard a node is — larger than the gap between two adjacent heat
    // rungs — and until this wave NOTHING on the campaign map said which one a node was. The map
    // named the objective (ELIMINATE / EXTRACT / SABOTAGE ...), which tells a player who has
    // already learned the difference; to everyone else the fork was two interchangeable circles.
    // docs/DESIGN.md §3.A: a decision is interesting only if the player can make it INFORMED —
    // a fork whose dominant term is unreadable is a false choice wearing a decision's costume.
    //
    // Two words, used identically everywhere the player picks a node:
    //   PITCHED — the field must be cleared; the fight IS the objective.
    //   TASKED  — the objective ends it, and the force can be left standing.
    // The second half of the TASKED line is deliberate and is the honest part: the flywheel's
    // optimal policy already declines most of those fights (a won EXTRACT kills 3.3% of the force
    // it deploys against), so hiding it only taxed players who had not worked it out.
    static string ObjClassTag(Objective o) => Run.IsKillObjective(o) ? "PITCHED" : "TASKED";
    public static string ObjClassLineForTest(Objective o, bool clearEnds = false) => ObjClassLine(o, clearEnds);
    static string ObjClassLine(Objective o, bool clearEnds) => Run.IsKillObjective(o)
        ? o == Objective.Decapitate ? "PITCHED - it ends when the target is dead" : "PITCHED - it ends when the field is clear"
        : clearEnds ? "TASKED - do the task, or clear the field"
        : "TASKED - it ends when the task is done";
    static Color ObjClassColor(Objective o) => Run.IsKillObjective(o) ? Pal.Foe : Pal.Good;

    /// The class MARK: crossed blades for PITCHED, an empty tile-square for TASKED. Shape carries
    /// it (docs/DESIGN.md §3.H — never hue alone), so the mark survives SIGHTLINE_CB=1 and the
    /// squint test; the colour is redundant reinforcement.
    ///
    /// THE SHAPES ARE CHOSEN AGAINST DrawNodeIcon, NOT IN A VACUUM. The first pass used a filled
    /// diamond and a hollow ring; a screenshot killed both. BOSS is already "a solid diamond
    /// inside a ring tick" and the boss node is ALWAYS Decapitate — i.e. always PITCHED — so a
    /// diamond class mark would have read as a duplicate of the node glyph on the one node where
    /// the two are guaranteed to co-occur. BATTLE's crosshair already carries a hollow circle, so
    /// the ring collided too. Diagonal strokes (X) and an orthogonal outline (square) are the two
    /// silhouettes the node vocabulary — chevron, cross, delta, fork, diamond, crosshair — does
    /// not use, and they differ from each other at a glance as well as from everything else.
    /// C3 DRAW-SIDE OBSERVATION of the class mark. `Cfg.CaptureText` sees strings and nothing else,
    /// so the geometry half of this feature would otherwise be untestable and a revert of
    /// DrawClassMark's call sites would leave CLASSTEST green. Null in normal play (one null check
    /// per mark, no allocation); the harness assigns a list and reads back exactly what was
    /// painted. Same shape as Cfg.CaptureText and the BriefCardDraws counter BRIEFTEST reads.
    public static System.Collections.Generic.List<(Objective obj, float x, float y)> CaptureClassMarks;

    static void DrawClassMark(float cx, float cy, float r, Objective o, float alpha = 1f)
    {
        CaptureClassMarks?.Add((o, cx, cy));
        Color c = Raylib.Fade(ObjClassColor(o), alpha);
        float t = MathF.Max(1.6f, r * 0.38f);
        if (Run.IsKillObjective(o))
        {   // PITCHED — crossed blades
            Raylib.DrawLineEx(new Vector2(cx - r, cy - r), new Vector2(cx + r, cy + r), t, c);
            Raylib.DrawLineEx(new Vector2(cx - r, cy + r), new Vector2(cx + r, cy - r), t, c);
        }
        else
        {   // TASKED — an empty tile: the objective is a PLACE you reach, not a body you drop
            Raylib.DrawRectangleLinesEx(new Rectangle(cx - r, cy - r, r * 2, r * 2), t * 0.85f, c);
        }
    }

    static void DrawDeployCard(Rectangle r, MissionCard c, int mission)
    {
        bool hover = Raylib.CheckCollisionPointRec(Mouse(), r);
        Color tint = c.ModName == "RECON" ? Pal.Good : (c.ModName == "ONSLAUGHT" ? Pal.Foe : Pal.Friend);
        Raylib.DrawRectangleRounded(r, 0.1f, 6, hover ? Pal.RGBA(24, 34, 46) : Pal.RGBA(14, 20, 28));
        Raylib.DrawRectangleLinesEx(r, 1.5f, hover ? tint : Pal.PanelBd);
        Raylib.DrawRectangle((int)r.X, (int)r.Y, 4, (int)r.Height, tint);

        Cfg.Text(c.ModName, new Vector2((int)r.X + 12, (int)r.Y + 10), 17, 1f, tint);
        Cfg.Text(ObjName(Codex.Shown(c.Objective)), new Vector2((int)r.X + 12, (int)r.Y + 34), 13, 1f, Pal.Txt);
        // C3: the class tag rides on the same row as the objective name, right-aligned, so the
        // legacy card fork says the same thing the campaign-map fork does. This card only appears
        // when the map is unavailable, but the two surfaces must never disagree about a node.
        {
            string tag = ObjClassTag(c.Objective);
            float tagW = Cfg.Measure(tag, 12, 1f).X;
            DrawClassMark(r.X + r.Width - 16 - tagW - 9, r.Y + 40, 4.2f, c.Objective);
            Cfg.Text(tag, new Vector2((int)(r.X + r.Width - 12 - tagW), (int)r.Y + 34), 12, 1f, ObjClassColor(c.Objective));
        }
        // THE FORK PAYS: the payout and, when the card is PITCHED, the class premium inside it —
        // the same Run.ClassPremium call Game.EnterBarracks pays out through Run.OfferIntel, so
        // the card and the bank can never disagree. Shrink-to-fit rather than clip: this row is the
        // one the player compares between the three cards.
        string force = c.EnemyDelta > 0 ? "Heavy resistance" : (c.EnemyDelta < 0 ? "Light resistance" : "Standard force");
        int prem = Run.ClassPremium(Run.OfferKind(c), c.Objective);
        string pay = prem > 0 ? $"{force}   +{Run.OfferIntel(c, mission)} intel  (+{prem} PITCHED)"
                              : $"{force}   +{Run.OfferIntel(c, mission)} intel";
        Cfg.Text(pay, new Vector2((int)r.X + 12, (int)r.Y + 56), 12, 1f, Pal.TxtDim);
        if (c.Reward != RewardKind.None)
            Cfg.Text("+ " + c.RewardText, new Vector2((int)r.X + 12, (int)r.Y + 74), 12, 1f, Pal.Accent);
        Cfg.Text("DEPLOY", new Vector2((int)(r.X + r.Width / 2 - (int)Cfg.Measure("DEPLOY", 12, 1f).X / 2), (int)(r.Y + r.Height - 22)), 12, 1f, hover ? tint : Pal.TxtDim);
    }

    /// Up to `most` rows of small print, centred; never wider than the card.
    static void FootNote(string text, int cx, int y, int w, int most = 2)
    {
        var rows = WrapText(text, 12, w); if (rows.Count > most) { rows[most - 1] = Clip(rows[most - 1] + " " + rows[most], 12, w); rows.RemoveRange(most, rows.Count - most); }
        for (int i = 0; i < rows.Count; i++) Cfg.Text(rows[i], new Vector2(cx - (int)Cfg.Measure(rows[i], 12, 1f).X / 2, y + (rows.Count < most ? (most - rows.Count) * 15 - 1 : 0) + i * 15), 12, 1f, Pal.TxtDim);
    }

    /// A soldier's stat line + current perks + derived strengths (for decision screens).
    static void DrawDossier(Unit u, int x, int y, int w, Run run = null)
    {
        if (Specialist.Standing(run, u) is { } line)
            Cfg.Text(line, new Vector2(x + w - (int)Cfg.Measure(line, 13, 1f).X, y + 65), 13, 1f, Pal.Friend);
        // installed weapon upgrades read right next to the weapon name (e.g. "Rifle [SCP MAG]")
        string wpn = u.Weapon.Name + (u.WeaponMods.Count > 0
            ? " [" + string.Join(" ", u.WeaponMods.ConvertAll(WeaponModDef.Code)) + "]" : "");
        string stats = $"HP {u.Hp}/{u.MaxHp}    AIM {u.Aim}    MOVE {u.Mobility}    {wpn}    FRAG {Upgrades.Grenades(u)}/mission    {(u.HasSignature ? u.AbilityName : "")}";
        if (Cfg.Measure(stats, 13, 1f).X > w) stats = stats.Replace("    ", "  ");
        Cfg.Text(stats, new Vector2(x, y), FitSize(stats, 13, 12, (int)w), 1f, Pal.Txt);
        string perks = u.Perks.Count == 0 ? "Perks: none yet"
            : "Perks: " + string.Join(", ", u.Perks.ConvertAll(PerkDef.Name));
        if (u.IsSpecialized) perks += "    [" + SpecDef.Name(u.Spec) + "]";   // W2: show the chosen fork
        Cfg.Text(perks, new Vector2(x, y + 22), 13, 1f, Pal.Good);

        // earned traits + bonds (3.2): what makes this veteran distinct
        string traits = u.Traits.Count == 0 ? "Traits: none yet"
            : "Traits: " + string.Join(", ", u.Traits.ConvertAll(TraitDef.Name));
        if (u.Bonds.Count > 0) traits += "    Bonds: " + string.Join(", ", u.Bonds);

        // SCARS (W5): the cost side of identity, in a distinct rust-red next to the gold traits.
        if (u.Scars.Count > 0)
        {
            float tw = Cfg.Measure(traits + "    ", 12, 1f).X;
            string scars = "Scars: " + string.Join(", ", u.Scars.ConvertAll(ScarDef.Name));
            if (u.VendettaFaction != Faction.None && u.HasScar(Scar.Vendetta))
                scars += $" (vs {Run.FactionName(u.VendettaFaction)})";
            if (tw + Cfg.Measure(scars, 12, 1f).X > w)      // no room for all three: how many bonds goes after the perks, and the scars, which bite, keep their names
            {
                string many = $"Bonds: {u.Bonds.Count}"; float px = Cfg.Measure(perks + "    ", 13, 1f).X;
                if (u.Bonds.Count > 0 && px + Cfg.Measure(many, 12, 1f).X <= w) Cfg.Text(many, new Vector2(x + px, y + 22), 12, 1f, Pal.VipGold);
                traits = traits[..(traits.IndexOf("    Bonds: ") is > 0 and var cut ? cut : traits.Length)];
                tw = Cfg.Measure(traits + "    ", 12, 1f).X;
                if (tw + Cfg.Measure(scars, 12, 1f).X > w) scars = "Scars: " + string.Join(", ", u.Scars.ConvertAll(ScarDef.Name));
                scars = Clip(scars, 12, (int)(w - tw));
            }
            Cfg.Text(scars, new Vector2(x + tw, y + 44), 12, 1f, Pal.Mix(Pal.FoeDk, Pal.Foe, 0.6f));
        }
        Cfg.Text(traits, new Vector2(x, y + 44), 12, 1f, u.Traits.Count == 0 && u.Bonds.Count == 0 ? Pal.TxtDim : Pal.VipGold);

        if (u.Wound > 0)
            Cfg.Text($"{Wounds.Badge(u)}:  {Wounds.Effect(u)}", new Vector2(x, y + 66), 12, 1f, Pal.Foe);
        else if (!string.IsNullOrEmpty(u.CustomTag))
            Cfg.Text("Tag: " + u.CustomTag, new Vector2(x, y + 66), 12, 1f, Pal.Friend);
        else
        {
            var sp = Specialties(u);
            if (sp.Count > 0)
                Cfg.Text("Strengths: " + string.Join("  ", sp), new Vector2(x, y + 66), 12, 1f, Pal.Accent);
        }
    }

    /// Derived strength tags from class/weapon/stats/perks, so the player knows what
    /// each soldier is good at (in-round play and build planning).
    public static System.Collections.Generic.List<string> Specialties(Unit u)
    {
        var t = new System.Collections.Generic.List<string>();
        if (Specialist.Level(u) > 0) t.Add(Specialist.Label(u));
        if (u.HasPerk(Perk.Reflexes) || u.HasPerk(Perk.Guardian)) t.Add("OVERWATCH");
        if (u.HasPerk(Perk.Deadeye) || u.Aim >= 72) t.Add("GOOD AIM");
        if (u.HasPerk(Perk.LockOn)) t.Add("FLANKER");
        if ((u.Weapon != null && (u.Weapon.Kind == WeaponKind.Shotgun || u.Weapon.Kind == WeaponKind.Smg)) || u.HasPerk(Perk.CloseQuarters)) t.Add("CLOSE");
        if ((u.Weapon != null && u.Weapon.Kind == WeaponKind.Sniper) || u.HasPerk(Perk.Marksman)) t.Add("FAR");
        if (u.HasPerk(Perk.Tank) || u.HasPerk(Perk.Hardened) || u.MaxHp >= 11) t.Add("TOUGH");
        if (u.HasPerk(Perk.Sprinter) || u.Mobility >= 8) t.Add("FAST");
        if (u.Cls == "CORPSMAN") t.Insert(0, "MEDIC");   // the support role leads its tag list
        if (t.Count == 0)   // class-role fallback so every soldier reads with a strength
            t.Add(u.Cls switch
            {
                "GUNNER" => u.HasSignature ? "SUPPRESS" : "HEAVY",
                "ASSAULT" => "ASSAULT",
                "RANGER" => "CLOSE",
                "SHARPSHOOTER" => "GOOD AIM",
                "CORPSMAN" => "MEDIC",
                _ => "SOLDIER",
            });
        return t;
    }

    /// What the words on a soldier's card in the roster mean, a line each.
    public static string ChipSays(Unit u)
    {
        var l = new System.Collections.Generic.List<string>(); if (u.Downed) return Game.DownCard(u); if (u.IsVip) return "";
        if (u.OnOverwatch) l.Add("WATCH: fires at hostiles who move in sight, in their turn."); else if (u.Hunkered) l.Add("HUNKER: keeps down and is harder to hit until your next turn.");
        if (string.IsNullOrEmpty(u.CustomTag))
            foreach (var s in Specialties(u))
                if (s switch
                {
                    "GOOD AIM" => $"hits more often than most. Aim {u.Aim}.", "CLOSE" => "best from close by.", "FAR" => "best from far off.",
                    "TOUGH" => $"harder to kill than most. {u.MaxHp} HP at full health.", "FAST" => $"walks further than most. {u.Mobility} tiles an action.", "FLANKER" => "best from the side, past the cover.",
                    "OVERWATCH" => "best when they come to you.", "MEDIC" => "mends the others.", "HEAVY" or "SUPPRESS" => "a machine gun. It breaks cover and pins hostiles down.", _ => null,
                } is { } says) l.Add($"{s}: {says}");
        return string.Join("\n", l);
    }

    /// Compact HP-per-soldier row used on the shop screen.
    static void DrawSquadHpStrip(System.Collections.Generic.List<Unit> squad, int x, int y, int w)
    {
        if (squad.Count == 0) return;
        int cw = w / squad.Count;
        for (int i = 0; i < squad.Count; i++)
        {
            var u = squad[i];
            int cx = x + i * cw;
            int barW = cw - 14;
            Cfg.Text(u.Name, new Vector2(cx, y), 12, 1f, Pal.Txt);
            // HP readout right-aligned over the bar's right edge so the name line carries the value
            // and the bar below it is a clean, slightly taller gauge (no stray third text line).
            string hpTxt = $"{u.Hp}/{u.MaxHp}";
            int hpW = (int)Cfg.Measure(hpTxt, 12, 1f).X;
            Cfg.Text(hpTxt, new Vector2(cx + barW - hpW, y + 1), 12, 1f, Pal.TxtDim);
            var bar = new Rectangle(cx, y + 16, barW, 9);
            Raylib.DrawRectangleRounded(bar, 0.5f, 4, Pal.RGBA(10, 15, 21));
            float frac = u.MaxHp > 0 ? u.Hp / (float)u.MaxHp : 0;
            if (frac > 0)
            {
                Color hc = frac > 0.5f ? Pal.Life : (frac > 0.25f ? Pal.Accent : Pal.Foe);
                Raylib.DrawRectangleRounded(new Rectangle(bar.X, bar.Y, bar.Width * frac, bar.Height), 0.5f, 4, hc);
            }
            if (u.Wound > 0) Cfg.Text((u.Benched ? new[] { "WOUNDED, RESTS", "WOUND, RESTS" } : new[] { "WOUNDED, DEPLOYS", "WOUND, DEPLOYS" }).FirstOrDefault(s => Cfg.Measure(s, 12, 1f).X <= cw - 4) ?? "WOUNDED", new Vector2(cx, y + 27), 12, 1f, u.Benched ? Pal.TxtDim : Pal.Foe);
        }
    }

    // ---- WORKS WITH: the line on every upgrade card that has a partner in the squad (Synergy.WorksWith) ----
    public const int WorksFs = 12, WorksRow = 15, WorksRows = 2;
    /// Drawn upwards from `bottom`: the last row sits just above it.
    static void DrawWorksWith(string text, float x, float w, float bottom, bool centre, Color? ink = null)
    {
        if (text == null) return;
        var rows = WrapText(text, WorksFs, (int)w);
        if (rows.Count > WorksRows) { rows[WorksRows - 1] = Clip(rows[WorksRows - 1] + " " + rows[WorksRows], WorksFs, (int)w); rows.RemoveRange(WorksRows, rows.Count - WorksRows); }
        for (int i = 0; i < rows.Count; i++)
            Cfg.Text(rows[i], new Vector2(centre ? (int)(x + w / 2 - Cfg.Measure(rows[i], WorksFs, 1f).X / 2) : (int)x, (int)bottom - (rows.Count - i) * WorksRow), WorksFs, 1f, ink ?? (text.StartsWith(Synergy.NoUse) ? Pal.Foe : Pal.VipGold));
    }

    /// SPECIALISTS: how far this card takes the soldier along a line; the piece that makes one is green.
    static void DrawLineRow(string text, float x, float w, float bottom, bool centre)
    {
        string t = Clip(text, WorksFs, (int)w);
        Cfg.Text(t, new Vector2(centre ? (int)(x + w / 2 - Cfg.Measure(t, WorksFs, 1f).X / 2) : (int)x, (int)bottom - WorksRow), WorksFs, 1f, Specialist.Rises(text) ? Pal.Good : Pal.Friend);
    }

    static Color CardInk => Pal.Mix(Pal.TxtDim, Pal.Txt, 0.6f);      // what a card does is read first
    const int PerkBodyTop = 72, PerkBodyRow = 18, PerkFootUp = 38;
    /// How high a perk card has to be for its description to end above the lines at its foot.
    public static int PerkCardNeeds(Perk p, Unit u, Run run, int w, bool most = false)
        => PerkBodyTop + WrapText(PerkDef.Desc(p), 14, w - 28).Count * PerkBodyRow + 6 + PerkFootUp + (most || Specialist.Card(run, UpIds.Of(p), u) != null ? WorksRow : 0)
         + Math.Min(WorksRows, most ? WorksRows : Synergy.WorksWith(run, UpIds.Of(p), u) is { } works ? WrapText(works, WorksFs, w - 20).Count : 1) * WorksRow;

    static void DrawPerkCard(Rectangle r, Perk p, Unit u, Run run, bool chosen, int key)
    {
        bool hover = Raylib.CheckCollisionPointRec(Mouse(), r);
        Raylib.DrawRectangleRounded(r, 0.08f, 8, chosen ? Pal.RGBA(20, 36, 32) : hover ? Pal.RGBA(24, 34, 46) : Pal.RGBA(14, 20, 28));
        Raylib.DrawRectangleLinesEx(r, chosen ? 2.5f : 1.5f, chosen ? Pal.Good : hover ? Pal.Accent : Pal.PanelBd);
        Raylib.DrawRectangle((int)r.X, (int)r.Y, 4, (int)r.Height, chosen ? Pal.Good : hover ? Pal.Accent : Pal.Friend);

        string name = PerkDef.Name(p);
        Cfg.Text(name, new Vector2((int)(r.X + r.Width / 2 - (int)Cfg.Measure(name, 22, 1f).X / 2), (int)r.Y + 24), 22, 1f, hover ? Pal.Accent : Pal.Txt);
        // W12: the concrete BEFORE > AFTER stat line for THIS soldier (null when a perk has no
        // clean numeric read — the prose below still carries it), so a pick is a visible delta.
        string delta = u != null ? PerkDeltaLine(u, p) : null;
        if (delta != null)
        {
            int dfs = FitSize(delta, 13, 12, (int)r.Width - 16);
            Cfg.Text(delta, new Vector2((int)(r.X + r.Width / 2 - (int)Cfg.Measure(delta, dfs, 1f).X / 2), (int)r.Y + 50), dfs, 1f, Pal.Good);
        }
        // description, word-wrapped to the card width so a long perk text never spills into the
        // neighbouring card (each line centred, stacked under the name).
        string desc = PerkDef.Desc(p);
        var dlines = WrapText(desc, 14, (int)r.Width - 28);
        for (int li = 0; li < dlines.Count; li++)
            Cfg.Text(dlines[li],
                new Vector2((int)(r.X + r.Width / 2 - (int)Cfg.Measure(dlines[li], 14, 1f).X / 2), (int)r.Y + PerkBodyTop + li * PerkBodyRow),
                14, 1f, CardInk);

        // what the card has in common with the soldier: the reason to take it over the other two
        Tag shared = u != null && Run.RankTrack ? Tags.Of(p) & Run.OwnedTags(u) : Tag.None;
        string works = u != null ? Synergy.WorksWith(run, UpIds.Of(p), u) : null;
        string line = Specialist.Card(run, UpIds.Of(p), u);
        if (line != null) DrawLineRow(line, r.X + 10, r.Width - 20, r.Y + r.Height - PerkFootUp, true);
        if (works != null) DrawWorksWith(works, r.X + 10, r.Width - 20, r.Y + r.Height - PerkFootUp - (line != null ? WorksRow : 0), true);
        else if (line == null && shared != Tag.None)
        {
            string fits = Clip("FITS: " + shared.ToString().ToUpperInvariant(), 12, (int)r.Width - 20);
            Cfg.Text(fits, new Vector2((int)(r.X + r.Width / 2 - (int)Cfg.Measure(fits, 12, 1f).X / 2), (int)(r.Y + r.Height - 54)), 12, 1f, Pal.VipGold);
        }
        DrawPromoTake(r, chosen, key, hover);
    }

    /// W12: a soldier-specific before > after stat readout for a perk offer. Returns null for
    /// perks whose benefit has no clean numeric framing (pure-behaviour perks like SKIRMISHER).
    /// Only OFFERED perks (PerkDef.All) get an arm — the retired crit cluster (Deadeye /
    /// Opportunist / PointBlank / Vanguard) is no longer read by ComputeOdds, so it must never
    /// show an authoritative-looking number if some future change re-offers it.
    /// C5 THE HARD EDGES: every number below now comes from the CONSTANT the resolver reads, not
    /// from a literal typed next to it. They agreed when this line was written and nothing bound
    /// them: a wave retuning `Unit.PerkAim` to 12 would have left fourteen cards promising +15,
    /// which is the displayed-hit%-was-not-the-hit-probability class of defect one layer up.
    /// TRUTHTEST's perk-card leg then MEASURES the painted line against the resolver, so the
    /// binding is asserted rather than merely intended.
    static string PerkDeltaLine(Unit u, Perk p) => p switch
    {
        Perk.Tank => $"HP {u.MaxHp} > {u.MaxHp + Unit.TankHp}",
        Perk.Sprinter => $"MOVE {u.Mobility} > {u.Mobility + Unit.SprinterMob}",
        Perk.LockOn => $"AIM {u.Aim} > {u.Aim + Unit.PerkAim} vs flanked",   // review fix: fires on FLANKED, not merely exposed
        Perk.CloseQuarters => $"AIM {u.Aim} > {u.Aim + Unit.PerkAim} inside {Unit.CloseRange} tiles",
        Perk.Marksman => $"AIM {u.Aim} > {u.Aim + Unit.PerkAim} at {Unit.LongRange}+ tiles",
        Perk.Siegebreaker => $"AIM {u.Aim} > {u.Aim + Unit.SiegebreakerAim} vs hunkered",
        Perk.Bandolier => $"GRENADES {Upgrades.Grenades(u)} > {Upgrades.Grenades(u) + 1} / mission",
        Perk.Executioner => $"CRIT +{Unit.ExecutionerCrit} vs sub-half-HP",
        Perk.GiantSlayer => $"CRIT +{Unit.FirstStrikeCrit} vs full-HP",
        Perk.Vantage => $"CRIT +{Unit.VantageCrit} from high ground",
        Perk.Breaker => $"CRIT +{Unit.BreakerCrit} vs suppressed/pinned",
        Perk.Hardened => $"DMG TAKEN -{Unit.HardenedFlat}  (crits -{Unit.HardenedFlat + Unit.HardenedCrit})",
        Perk.Bulwark => $"DMG TAKEN -{Unit.BulwarkFlat} at half HP or above",
        Perk.CoolHeaded => $"ENEMY AIM -{Unit.CoolHeadedEvade} against you",
        _ => null,
    };

    /// Harness seam: the perk card's delta line, so TRUTHTEST can compare the PAINTED string
    /// against a MEASUREMENT rather than re-deriving it. (The test reads the painted string; this
    /// exists so a missing line can be told apart from a perk that has none by design.)
    public static string PerkDeltaLineForTest(Unit u, Perk p) => PerkDeltaLine(u, p);

    const int SpecCardW = (PromoW - 40 - PromoGap) / 2;
    static string SpecCardText(Up row, Unit u = null) => row.Kind == UpKind.Verb ? $"{char.ToUpperInvariant(row.Text[0])}{row.Text[1..]}. Every {row.Cd} turns." : row.Text + (row.Id == UpId.Sentinel && Run.ForkFrees(u, Spec.Sentinel) ? ". It takes the place of the GUARDIAN you have: pick another perk for it" : "");
    /// How high a fork's or an ability's card has to be for its words to end above the lines at its foot.
    public static int SpecCardNeeds(Up row, Unit u = null, int fs = 13) => 60 + WrapCount(row.Flavour, 12, SpecCardW - 24) * 16 + WrapCount(SpecCardText(row, u), fs, SpecCardW - 24) * (fs + 4) + 34 + (WorksRows + 1) * WorksRow;

    static void DrawSpecCard(Rectangle r, UpId id, Unit u, Run run, bool chosen, int key, int fs)
    {
        var row = Upgrades.Of(id);
        bool hover = Raylib.CheckCollisionPointRec(Mouse(), r);
        Raylib.DrawRectangleRounded(r, 0.08f, 8, chosen ? Pal.RGBA(20, 36, 32) : hover ? Pal.RGBA(24, 34, 46) : Pal.RGBA(14, 20, 28));
        Raylib.DrawRectangleLinesEx(r, chosen ? 2.5f : 1.5f, chosen ? Pal.Good : hover ? Pal.Accent : Pal.PanelBd);
        Raylib.DrawRectangle((int)r.X, (int)r.Y, 4, (int)r.Height, chosen ? Pal.Good : hover ? Pal.Accent : Pal.Friend);

        string name = row.Name;
        Cfg.Text(name, new Vector2((int)(r.X + r.Width / 2 - (int)Cfg.Measure(name, 22, 1f).X / 2), (int)r.Y + 18), 22, 1f, hover ? Pal.Accent : Pal.Txt);
        // flavour line (italic-feel via dim accent), then the mechanical description word-wrapped.
        string fant = row.Flavour;
        var flines = WrapText(fant, 12, (int)r.Width - 24);
        int fy = (int)r.Y + 50;
        for (int li = 0; li < flines.Count; li++)
            Cfg.Text(flines[li],
                new Vector2((int)(r.X + r.Width / 2 - (int)Cfg.Measure(flines[li], 12, 1f).X / 2), fy + li * 16),
                12, 1f, hover ? Pal.Accent : Pal.VipGold);

        string desc = SpecCardText(row, u);
        var dlines = WrapText(desc, fs, (int)r.Width - 24);
        int dy0 = fy + flines.Count * 16 + 10;
        for (int li = 0; li < dlines.Count; li++)
            Cfg.Text(dlines[li],
                new Vector2((int)(r.X + r.Width / 2 - (int)Cfg.Measure(dlines[li], fs, 1f).X / 2), dy0 + li * (fs + 4)),
                fs, 1f, CardInk);

        string line = Specialist.Card(run, id, u);
        if (line != null) DrawLineRow(line, r.X + 12, r.Width - 24, r.Y + r.Height - 32, true);
        DrawWorksWith(Synergy.WorksWith(run, id, u), r.X + 12, r.Width - 24, r.Y + r.Height - 32 - (line != null ? WorksRow : 0), true);
        DrawPromoTake(r, chosen, key, hover);
    }

    /// "12 to LIEUTENANT (perk)": the next rank that hands something out, and what.
    static string NextRankLine(Unit u)
    {
        int r = Run.NextGiftRank(u);
        return $"{Math.Max(0, Xp.Need[r] - u.Xp)} to {Run.RankShort[r]}" + (Run.RankTrack && Run.RankGift(r, u.Cls) is { } gift ? $" ({gift switch { "signature" => "ability", "fork" => "speciality", "capstone" => "top ability", _ => gift }})" : "");
    }

    static readonly System.Collections.Generic.List<(Unit u, Rectangle r)> _squadRows = new();
    static bool RehabPaid(Game g, Unit u) => ScarDef.Sold(u) != null && g.BarracksSalvage >= MetaProg.ScarRehabCost;

    /// What the short words in a soldier's row mean: the count, the perks, the scars.
    public static string RowSays(Run run, Unit u, bool rehab)
    {
        var l = new System.Collections.Generic.List<string>();
        if (Specialist.Standing(run, u) is { } line) l.Add($"{line}: {Specialist.Meaning(run, u)}");
        foreach (var p in u.Perks) l.Add($"{PerkDef.Name(p)}: {PerkDef.Desc(p)}.");
        if (u.IsSpecialized) l.Add($"{SpecDef.Name(u.Spec)}: {SpecDef.Desc(u.Spec)}.");
        foreach (var s in u.Scars) l.Add($"Scar {ScarDef.Name(s)}: {ScarDef.Desc(s)}.{(s == ScarDef.Sold(u) ? $" REHAB takes it off for {MetaProg.ScarRehabCost} salvage{(rehab ? "" : ", more than you have")}." : "")}");
        return string.Join("\n", l);
    }

    /// What a soldier's row and its REHAB chip mean, said where the pointer is. Drawn after the rows, over them.
    static void DrawRehabHover(Game g)
    {
        var m = Mouse();
        foreach (var (u, r) in _squadRows)
            if (Raylib.CheckCollisionPointRec(m, r) && RowSays(g.RunState, u, RehabPaid(g, u)) is { Length: > 0 } says)
                DrawHoverCard($"{u.Name}, {u.RankName}", says, r.X + 40, r.Y + r.Height + 4, Pal.Friend, 460);
        foreach (var (u, r) in RehabBtns)
            if (Raylib.CheckCollisionPointRec(m, r))
                DrawHoverCard("REHAB", $"Takes {ScarDef.Name(ScarDef.Sold(u).Value)} off {u.Name} for {MetaProg.ScarRehabCost} salvage. {ScarDef.Rehab(ScarDef.Sold(u).Value)}", r.X, r.Y + r.Height + 6, Pal.VipGold);
    }

    static void DrawSquadRow(Game g, Unit u, int x, int y, int w)
    {
        // benched soldiers read as "on the bench": dimmer plate + a grey accent stripe.
        bool benched = u.Benched;
        Raylib.DrawRectangleRounded(new Rectangle(x, y, w, 40), 0.2f, 6, benched ? Pal.RGBA(11, 15, 20) : Pal.RGBA(13, 19, 27));
        Raylib.DrawRectangle(x, y, 3, 40, benched ? Pal.TxtDim : Pal.Friend);

        // ---- left block: class silhouette + name + rank/class (+wound) ----
        // W12: the board's class glyph (Renderer.DrawCodexGlyph) leads every row, so a soldier
        // reads by SHAPE before text — same silhouette the battlefield draws, never a new icon.
        Renderer.DrawCodexGlyph(u.Cls, new Vector2(x + 21, y + 20), benched ? Raylib.Fade(Pal.Friend, 0.45f) : Pal.Friend, 0.95f);
        Cfg.Text(u.Name, new Vector2(x + 40, y + 5), 18, 1f, benched ? Pal.TxtDim : Pal.Txt);
        if (u.Wound > 0 && Wounds.Stay)      // before the bench is decided this matters more than a new verb or the line
            Cfg.Text(Wounds.Badge(u), new Vector2(x + 40 + (int)Cfg.Measure(u.Name, 18, 1f).X + 12, y + 9), 12, 1f, Pal.Foe);
        else if (u.XpLast == null && g.RunState is { Mission: > 0 }) Cfg.Text("JUST JOINED", new Vector2(x + 40 + (int)Cfg.Measure(u.Name, 18, 1f).X + 12, y + 9), 12, 1f, Pal.VipGold);
        // the verb a soldier just learned is the one promotion with no screen of its own
        else if (Run.RankTrack && u.HasSignature && u.XpLast != null && u.Xp - u.XpLast.Sum() < Xp.Need[Run.SignatureRank])
            Cfg.Text($"NEW: {u.AbilityName} [5]", new Vector2(x + 40 + (int)Cfg.Measure(u.Name, 18, 1f).X + 12, y + 9), 12, 1f, Pal.VipGold);
        else if (Specialist.Standing(g.RunState, u) is { } standing)
        {
            int sx = x + 40 + (int)Cfg.Measure(u.Name, 18, 1f).X + 12, room = x + w - 524 - 8 - sx;       // three lines level at the top reach the health lane
            Cfg.Text(Cfg.Measure(standing, 12, 1f).X <= room ? standing : Clip(standing.Replace("SPECIALIST", "SPEC."), 12, room), new Vector2(sx, y + 9), 12, 1f, benched ? Pal.TxtDim : Pal.Friend);
        }
        // class is always on the row so benching is an informed choice; WOUND is flagged in red.
        string rankLine = $"{u.RankName} - {u.Cls}";
        if (u.Wound > 0 && !Wounds.Stay) rankLine += $"  WOUNDED({u.Wound})";
        // the count of perks ends short of the health lane beside it: a long class under a long rank gives the rank in short
        else if (u.Perks.Count > 0 && Cfg.Measure($"{rankLine}{u.Perks.Count} perks", 12, 1f).X > w - 524 - 40 - 8 - 12) rankLine = $"{Run.RankShort[Math.Clamp(u.Rank, 0, Run.RankShort.Length - 1)]} - {u.Cls}";
        Cfg.Text(rankLine, new Vector2(x + 40, y + 23), 12, 1f, u.Wound > 0 ? Pal.Foe : (benched ? Pal.TxtDim : Pal.Accent));
        // how many perks trails the rank line on the same baseline; which ones is under the pointer (RowSays)
        if (u.Perks.Count > 0)
        {
            int rlw = (int)Cfg.Measure(rankLine, 12, 1f).X;
            string codes = $"{u.Perks.Count} perk{(u.Perks.Count == 1 ? "" : "s")}";
            // W9: 9px -> 11px floor. Budget re-fit: the left block runs from x+40 (past the W12
            // glyph) to the HP lane at x+w-400 (w=640 rows), so the codes get what remains.
            codes = Clip(codes, 12, Math.Max(0, w - 516 - 56 - 10 - rlw));
            Cfg.Text(codes, new Vector2(x + 40 + rlw + 8, y + 24), 12, 1f, benched ? Pal.RGBA(60, 92, 70) : Pal.Good);
        }

        // ---- three clean stat lanes on the right (HP | KILLS | STATUS+PILL) ----
        // lane anchors are defined relative to the pill on the far right so they can't drift into it.
        const int pillW = 76, statusW = 64; int killsW = 252, hpW = 100;
        int pillX   = x + w - pillW - 8;
        int statusX = pillX - statusW - 8;
        int killsX  = statusX - killsW - 8;
        int hpX     = killsX - hpW - 8;

        // HP lane: a labeled bar with the n/n readout on a second line so it never sits on the bar.
        var bar = new Rectangle(hpX, y + 9, hpW, 11);
        Raylib.DrawRectangleRounded(bar, 0.5f, 6, Pal.RGBA(10, 15, 21));
        float frac = u.MaxHp > 0 ? u.Hp / (float)u.MaxHp : 0;
        if (frac > 0)
        {
            Color hc = frac > 0.5f ? Pal.Life : (frac > 0.25f ? Pal.Accent : Pal.Foe);
            if (benched) hc = Raylib.Fade(hc, 0.45f);
            Raylib.DrawRectangleRounded(new Rectangle(bar.X, bar.Y, bar.Width * frac, bar.Height), 0.5f, 6, hc);
        }
        Cfg.Text($"{u.Hp}/{u.MaxHp} HP", new Vector2(hpX, y + 23), 12, 1f, Pal.TxtDim);

        // XP lane: what the mission paid and how far the next rank is, over WHERE it came from.
        string prog = u.Rank >= Run.Ranks.Length - 1 ? "MAX RANK" : NextRankLine(u);
        bool paid = u.XpLast != null && g.RunState?.EventMet != true;        // an event pays none: what the mission before it paid has been read
        string got = !paid ? $"{u.Xp} XP" : $"+{u.XpLast.Sum()} XP";
        Cfg.Text(got, new Vector2(killsX, y + 6), 13, 1f, paid ? Pal.Good : Pal.Txt);
        int progX = killsX + (int)Cfg.Measure(got, 13, 1f).X + 12, progW = statusX - 8 - progX;
        if (!FitsWidth(prog, 12, progW) && prog.IndexOf(" (") is > 0 and var what) prog = prog[..what];       // what the rank brings goes before the count does
        Cfg.Text(Clip(prog, 12, progW), new Vector2(progX, y + 7), 12, 1f, Pal.Txt);
        // four sources run on under the status word, which stands on the upper line; the REHAB chip fills both
        Cfg.Text(Clip(u.XpLast == null ? "new to the squad" : paid ? Xp.Sources(u) : "", 12, (int)((RehabPaid(g, u) ? statusX - 10 : x + w - 90) - killsX)), new Vector2(killsX, y + 23), 12, 1f, Pal.TxtDim);

        _squadRows.Add((u, new Rectangle(x, y, hpX - x - 8, 40)));

        // STATUS lane: DEPLOYED green / BENCHED grey, next to the pill.
        // W9: a SCARRED soldier's lane shows the REHAB chip instead (buy one scar off for salvage) —
        // the deploy/bench pill on the right already carries the deploy state as its action verb. Only when it can be paid: a price nobody can pay is a riddle.
        if (RehabPaid(g, u))
        {
            var rr = new Rectangle(statusX - 4, y + 9, statusW + 6, 22);
            Raylib.DrawRectangleRounded(rr, 0.3f, 6, Raylib.Fade(Pal.VipGold, 0.16f));
            Raylib.DrawRectangleLinesEx(rr, 1f, Pal.VipGold);
            string rTag = $"REHAB {MetaProg.ScarRehabCost}";
            Cfg.Text(rTag,
                new Vector2(rr.X + rr.Width / 2 - Cfg.Measure(rTag, 12, 1f).X / 2, rr.Y + 5),
                11, 1f, Pal.VipGold);
            RehabBtns.Add((u, rr));
        }
        else
        {
            string stTag = benched ? "BENCHED" : "DEPLOYED";
            Color stCol  = benched ? Pal.TxtDim : Pal.Good;
            Cfg.Text(stTag, new Vector2(statusX, y + 7), 12, 1f, stCol);
        }

        // DEPLOY/BENCH toggle — now on EVERY soldier (Game.ToggleBench enforces >=1 deployed and
        // the deploy cap). The verb is the ACTION the click performs: a deployed soldier shows
        // "BENCH", a benched one shows "DEPLOY". Registered in BenchBtns for hit-testing.
        string pillLabel = benched ? "DEPLOY" : "BENCH";
        Color pillBg = benched ? Raylib.Fade(Pal.Good, 0.22f) : Pal.RGBA(20, 28, 40);
        Color pillFg = benched ? Pal.Good : Pal.Suspect;
        Color pillBd = benched ? Pal.Good : Pal.Suspect;
        var benchR = new Rectangle(x + w - 84, y + 9, 76, 22);
        Raylib.DrawRectangleRounded(benchR, 0.3f, 6, pillBg);
        Raylib.DrawRectangleLinesEx(benchR, 1f, pillBd);
        Cfg.Text(pillLabel,
            new Vector2(benchR.X + benchR.Width / 2 - Cfg.Measure(pillLabel, 12, 1f).X / 2,
                        benchR.Y + 5), 12, 1f, pillFg);
        BenchBtns.Add((u, benchR));
    }

    public static Rectangle OverlayBtn;
    public static Rectangle OverlayBtn2;   // intro CONTINUE-run button (when a save exists)
    public static Rectangle OverlayBtn3;   // intro LAST STAND (endless) button (PROGRAM HORIZON W2)
    public static Rectangle OverlayBtn4;   // intro WAR ROOM (cross-run meta) button (PROGRAM HORIZON W3)
    public static Rectangle OverlayBtn5;   // intro CODEX (field manual) button (PROGRAM HORIZON W6)
    public static Rectangle OverlayBtn6;   // intro SKIRMISH (one custom fight) button (PROGRAM HORIZON W4)
    public static Rectangle OverlayBtn7;   // intro DAILY (seeded challenge) button (PROGRAM HORIZON W4)
    public static Rectangle OverlayBtn8;   // intro TRAINING OP (scripted drill) button (RESONANCE T1)
    public static Rectangle OverlayBtn9;   // intro AUDIO CHECK (cue/mix audition) button (RESONANCE A3)
    // W5 THE DOORS: the end card's THIRD button — WAR ROOM. It gets its own rect rather than
    // reusing OverlayBtn3 (the intro's LAST STAND): the two screens publish into the same statics,
    // and a stale end-card rect surviving one frame into the intro would turn a click on the door
    // the player just used into an accidental LAST STAND. Zeroed by Game when the card is left.
    public static Rectangle EndWarRoomBtn;
    public static Rectangle EndDraftBtn;      // only after an early loss (src/Game.Again.cs)
    /// W5 THE DOORS: the main menu's QUIT TO DESKTOP plate. Key [Q] — verified free against both
    /// registries and `grep KeyboardKey.Q` before binding.
    public static Rectangle IntroQuitBtn;
    public static Rectangle IntroSettingsBtn;   // SETTINGS EVERYWHERE: the intro's settings door
    /// The pause / settings card's own rect (DrawPause publishes it every frame it draws). Review
    /// round 1: the armed QUIT sentence is fitted against this in SETTINGSTEST.
    public static Rectangle PauseCard;

    // SKIRMISH setup (W4): objective cycler + heat dial + START/BACK, published by DrawSkirmishSetup.
    public static Rectangle SkirmObjPrev, SkirmObjNext, SkirmHeatMinus, SkirmHeatPlus, SkirmStart, SkirmBack;
    // THE MODES GET THE BESTIARY: the FACTION cycler's < > buttons.
    public static Rectangle SkirmFacPrev, SkirmFacNext;

    // WAR ROOM (W3): the BACK button + per-unlock BUY buttons, published by DrawWarRoom for hit-testing.
    public static Rectangle WarRoomBack;
    public static readonly System.Collections.Generic.List<(MetaUnlock unlock, Rectangle rect)> WarRoomBuyBtns = new();

    /// The title's acts, as drawn this frame: a tab each, the locked one too (Game.ActAct refuses it).
    public static readonly System.Collections.Generic.List<(int Act, Rectangle Rect)> ActTabs = new();

    /// The ACT row over the DIFFICULTY card: which act the next run is, and what opens the one after it.
    /// Shape carries the state, not colour: the chosen tab has a bar under it, a locked one a padlock.
    static void DrawActRow(Game g)
    {
        ActTabs.Clear();
        if (!Acts.Door) return;
        const int w = 320, y = 88, tabH = 28; int x = Cfg.ScreenW - w - 40;
        int open = 1; while (Acts.Known(open + 1) && g.ActIsOpen(open + 1)) open++;
        var next = Acts.NextAfter(open);
        int tabs = open + (next != null ? 1 : 0), tabW = Math.Min(96, (w - 8 * (tabs - 1)) / tabs);
        string line = open == 1 && next != null ? next.Locked : g.NewAct > 0 && g.NewAct != g.PendingAct ? $"{Acts.Of(g.NewAct).Name} IS NEW: click it, or press Up" : Acts.Of(g.PendingAct).Card;
        for (int n = 1; n <= tabs; n++)
        {
            var r = new Rectangle(x + (n - 1) * (tabW + 8), y, tabW, tabH);
            bool on = n == g.PendingAct, locked = n > open, hover = Raylib.CheckCollisionPointRec(Mouse(), r);
            Raylib.DrawRectangleRounded(r, 0.3f, 6, hover && !locked ? Pal.RGBA(24, 34, 46) : Raylib.Fade(Pal.Panel, locked ? 0.5f : 1f));
            Raylib.DrawRectangleLinesEx(r, 1.4f, Raylib.Fade(on || hover && !locked ? Pal.Accent : Pal.PanelBd, locked ? 0.5f : 1f));
            if (on) Raylib.DrawRectangleRec(new Rectangle(r.X, r.Y + tabH - 3, r.Width, 3), Pal.Accent);
            if (n == g.NewAct) CenterText("NEW", new Rectangle(r.X, r.Y - 17, r.Width, 14), 12, Pal.Good);
            CenterText(Acts.Of(n).Name, locked ? new Rectangle(r.X + 8, r.Y, r.Width - 8, r.Height) : r, 14, on ? Pal.Accent : locked ? Pal.TxtDim : Pal.Txt);
            if (locked)
            {
                Raylib.DrawRectangle((int)r.X + 8, y + 13, 10, 8, Pal.TxtDim);
                Raylib.DrawRectangleLinesEx(new Rectangle(r.X + 10, y + 7, 6, 7), 1.5f, Pal.TxtDim);
                if (hover) line = next.Locked;
            }
            ActTabs.Add((n, r));
        }
        if (open > 1)
        {
            const string keys = "Up / Down"; float kw = Cfg.Measure(keys, 12, 1f).X;
            if (tabs * (tabW + 8) + kw <= w) Cfg.Text(keys, new Vector2(x + w - kw, y + 8), 12, 1f, Pal.TxtDim);
        }
        Cfg.Text(line, new Vector2(x, y + tabH + 8), 12, 1f, line.Contains(" IS NEW") ? Pal.Good : Pal.RGBA(164, 178, 198));
    }

    /// Intro Heat/Ascension selector: a side panel with a HEAT dial (+/- buttons, arrows/A-D),
    /// the unlocked ceiling, and the live list of modifiers active at the dialled level. Heat
    /// raises difficulty for a bigger intel payout; the cap rises when you WIN at it. Only
    /// affects a fresh DEPLOY (CONTINUE keeps the saved run's heat).
    static void DrawHeatSelector(Game g)
    {
        int level = Sightline.Heat.Clamp(g.PendingHeat);
        int unlocked = Sightline.Heat.Clamp(g.UnlockedHeat);

        // W5 ON-RAMP: the dial now runs RECRUIT - 0 - 8, so this card is the DIFFICULTY picker,
        // not just a heat dial. RECRUIT (rung -1) is always selectable (it is an on-ramp, not a
        // reward); the ceiling above 0 is still the earned unlock.
        bool recruit = Sightline.Heat.IsRecruit(level);
        int w = HeatCardW, x = Cfg.ScreenW - w - HeatCardGap, y = 150;
        // ── C1 (review A4): the rung list is WRAPPED and the card grows to fit it ────────────
        // This panel used to draw every rung's Desc as ONE unwrapped 12px line and neither clip
        // nor wrap it — a long row simply kept painting off the card. Worse, it was invisible
        // from the copy alone: `Cfg.Scaled` multiplies any size <= UiFontMax by `Cfg.UiScale`
        // (settings offer 0.90/1.00/1.10/1.20) while THIS GEOMETRY DOES NOT SCALE, so a row that
        // fitted at 100% could still run off the border at 120%. C1's first pass held the copy to
        // a measured 38-character budget, which fixed 100% and left 110/120% broken — a character
        // budget cannot express a scale. The fix is structural instead: wrap through WrapText
        // (which measures via Cfg.Measure, so it is scale-correct) and size the card by the LINE
        // COUNT, with the row step on the house `TextRow` scaler so the lines cannot overlap
        // either. At UiScale 1.0 every number below is arithmetically identical to the old
        // `132 + rows * 26 + 30`, so the shipped 100% layout is unchanged.
        // `Heat.DescBudget` survives as a COPY-QUALITY budget (one line at 100%), not as the
        // thing that keeps ink inside the border.
        const int DescCol = 40;                       // body column inset, from the card's left
        // 270px of usable body width. The right inset is 10px, not the 18px of the left bullet
        // column, DELIBERATELY: at ~7.07 px/char (12px NotoMono, monospace) 270px is 38.2 chars,
        // which is exactly `Heat.DescBudget`. At 262 the two 38-character rows wrapped at 100% and
        // orphaned one word each — measured on a heat-8 screenshot, not reasoned about.
        int descW = w - DescCol - 10;
        int step = TextRow(13);                       // one text row, scaled like the rest of the UI
        var rungRows = new System.Collections.Generic.List<(string bullet, string head, string body)>();
        if (recruit)
            foreach (var rl in RecruitLines) rungRows.Add(("+", rl.head, rl.body));
        else if (level > 0)
        {
            int ri0 = 1;
            foreach (var mod in Sightline.Heat.Active(level)) { rungRows.Add((ri0 + ".", mod.Name, mod.Desc)); ri0++; }
        }
        var rungWrap = new System.Collections.Generic.List<System.Collections.Generic.List<string>>();
        int bodyRows = 0;
        foreach (var r in rungRows) { var ls = WrapText(r.body, 12, descW); rungWrap.Add(ls); bodyRows += ls.Count; }
        int assist = g.AssistPreview;
        // Empty list (heat 0) still reserves the two rows the "No modifiers active." line sat in.
        int listH = rungRows.Count == 0 ? step * 2 : (rungRows.Count + bodyRows) * step;
        int h = 132 + listH + 30;
        var card = new Rectangle(x, y, w, h);
        HeatCard = card;
        PanelShadow(card, 1f, 0.06f);
        Raylib.DrawRectangleRounded(card, 0.06f, 8, Pal.Panel);
        Raylib.DrawRectangleLinesEx(card, 1.5f,
            level > 0 ? Raylib.Fade(Pal.Foe, 0.7f) : recruit ? Raylib.Fade(Pal.Good, 0.7f) : Pal.PanelBd);

        // W12 (owner-legibility): the panel's informational text sits ONE CONTRAST STEP above
        // TxtDim — this card is a decision surface on a dark backdrop, not passive chrome.
        Color heatTxt2 = Pal.RGBA(164, 178, 198);
        Color heatCol = level > 0 ? Pal.Foe : recruit ? Pal.Good : heatTxt2;
        Cfg.Text("DIFFICULTY", new Vector2(x + 18, y + 14), 14, 1f, Pal.Accent);

        // big level readout + the -/+ stepper. RECRUIT reads as a WORD, never as "-1": a negative
        // number would read as a penalty, and the rung is a named setting, not a deficit.
        // (The old "HEAT" caption that used to sit at x+18,y+48 is gone: the minus stepper is drawn
        //  over that exact rect, so it was never visible — it only surfaced at RECRUIT, where the
        //  stepper is disabled and 40% opaque, as a word bleeding through a button.)
        if (recruit || level == 0)
        {
            // THE FRONT DOOR: rung 0 is a NAMED setting too. A bare "0" at 40px on a fresh profile
            // read as "nothing here"; the skirmish card already called the rung STANDARD, and the
            // two pickers now agree. Same 26px word path RECRUIT has used since W5.
            string word = recruit ? "RECRUIT" : "STANDARD";
            Cfg.Text(word, new Vector2(x + w / 2 - (int)Cfg.Measure(word, 26, 1f).X / 2, y + 48), 26, 1f, heatCol);
        }
        else
        {
            string val = level.ToString();
            Cfg.Text(val, new Vector2(x + w / 2 - (int)Cfg.Measure(val, 40, 1f).X / 2, y + 40), 40, 1f, heatCol);
        }

        HeatMinus = new Rectangle(x + 18, y + 50, 34, 34);
        HeatPlus = new Rectangle(x + w - 52, y + 50, 34, 34);
        DrawStepper(HeatMinus, "-", level > Sightline.Heat.Min);
        DrawStepper(HeatPlus, "+", level < unlocked);
        // THE FRONT DOOR: at the earned ceiling "MAX UNLOCKED: n" repeats what the disabled [+]
        // already shows, and on a fresh profile it is a bare zero. The useful fact there is HOW the
        // next rung is earned — Game.UnlockHeatOnWin's rule (win AT the cap; RECRUIT never raises
        // it) was written nowhere a player could read it. Below the ceiling the earned number stays.
        Cfg.Text(HeatUnlockRule(level, unlocked) ?? $"MAX UNLOCKED: {unlocked}", new Vector2(x + 18, y + 92), 12, 1f, heatTxt2);
        // W5 THE ON-RAMP (audit newplayer-4): NAME the rung the minus stepper leads to. RECRUIT
        // was always selectable and always unlabelled, so nothing at level 0 hinted that anything
        // existed below it — the on-ramp was reachable only by pressing an unmarked button. It
        // rides the MAX UNLOCKED line (right-aligned) rather than under the stepper, where it
        // would have collided with that line's ascenders.
        if (level == 0)
        {
            const string below = "< RECRUIT";
            float bw2 = Cfg.Measure(below, 12, 1f).X;
            Cfg.Text(below, new Vector2(x + w - 18 - bw2, y + 92), 12, 1f, Raylib.Fade(Pal.Good, 0.9f));
        }
        // W11 HONEST LOSSES: the adaptive assist (repeated losses ease hostile stats at heat 0)
        // was invisible — surface it as a FIELD SUPPORT chip so the player knows help is active
        // and that a win (or dialling heat up) stands it down. Review fix: the chip REPLACES the
        // hint row — assist only exists at heat 0, where the hint is the static "standard
        // difficulty" — so the card's footprint is unchanged and it can't creep over the intro
        // briefing bullets to its left (the +26px growth used to clip the second rule's tail).
        if (assist > 0)
        {
            string fsLbl = "FIELD SUPPORT";       // with the words beside it, inside the card at 120% too
            float fw = Cfg.Measure(fsLbl, 12, 1f).X + 18;
            var chip = new Rectangle(x + 18, y + 106, fw, 20);
            Raylib.DrawRectangleRounded(chip, 0.4f, 6, Raylib.Fade(Pal.Good, 0.15f));
            Raylib.DrawRectangleLinesEx(chip, 1f, Raylib.Fade(Pal.Good, 0.6f));
            CenterText(fsLbl, chip, 12, Pal.Good);
            string gives = $"foes -{assist} HP, aim"; int gs = FitSize(gives, 12, 11, (int)(w - 36 - fw - 8));
            Cfg.Text(gives, new Vector2(x + 18 + fw + 8, y + 110), gs, 1f, heatTxt2);
            if (Raylib.CheckCollisionPointRec(Mouse(), new Rectangle(chip.X, chip.Y, w - 36, chip.Height))) _supportHover = (assist, chip);
        }
        else
        {
            // W5: on a profile that has never finished a run, level 0's copy no longer frames
            // itself as the floor. "the designed fight" is true and stays true for a returning
            // player; for a first-timer it was actively steering them past the on-ramp.
            // THE FRONT DOOR: "standard difficulty - " moved up into the 26px word. It was also
            // what ran this row 25 px past the card's edge at 120% text size (C6's finding 2, left
            // open for two waves); every card line is now measured against the card edge.
            string hint = level > 0 ? $"+{Sightline.Heat.IntelBonus(level)} intel / mission"
                        : recruit ? "same campaign, wider margin"
                        : g.FirstTimeProfile ? "[<] for a gentler first run"
                        : "the designed fight";
            Cfg.Text(hint, new Vector2(x + 18, y + 110), 12, 1f, level > 0 ? Pal.Good : heatTxt2);
        }

        // active modifiers (cumulative rungs 1..level) — wrapped, one row per line (see above)
        int my = y + 132;
        if (rungRows.Count == 0)
            Cfg.Text("No modifiers active.", new Vector2(x + 18, my), 12, 1f, heatTxt2);
        else
            for (int ri = 0; ri < rungRows.Count; ri++)
            {
                Cfg.Text(rungRows[ri].bullet, new Vector2(x + 18, my), 12, 1f, recruit ? Pal.Good : Pal.Foe);
                Cfg.Text(rungRows[ri].head, new Vector2(x + DescCol, my), 12, 1f, Pal.Txt);
                my += step;
                foreach (var line in rungWrap[ri])
                { Cfg.Text(line, new Vector2(x + DescCol, my), 12, 1f, heatTxt2); my += step; }
            }

        Cfg.Text(recruit ? "[>] for HEAT 0 - the standard fight" : "[<] [>] to adjust",
                 new Vector2(x + 18, y + h - 20), 12, 1f, heatTxt2);
    }

    /// W5 ON-RAMP — the RECRUIT rung's player-facing breakdown. Written to be read next to HEAT 0's
    /// "standard difficulty - the designed fight": the two must be tellable apart at a glance, and
    /// the copy must be honest about what it does rather than apologetic about who it is for. Every
    /// line names a real, verifiable mechanic (Heat.RecruitMod, Game.DownedTimerTurnsNow,
    /// Game.TryReinforcements) — no vague "easier".
    // Body lines are held to ~37 characters: the card is 320px wide and the body column starts at
    // x+40, so anything longer paints past the panel border (measured — the first draft clipped).
    static (string head, string body)[] RecruitLines => new[]
    {
        ("LIGHTER OPPOSITION", Sightline.Heat.On ? $"To mission {Sightline.Heat.EasedTo}: one fewer hostile, each -1 HP and aim" : "One fewer hostile; each -1 HP and aim"),
        ("LONGER LAST LIGHT",  "A downed soldier holds 5 turns, not 3"),
        ("EARLY CHECKPOINT",   "The checkpoint is open from mission 1"),
        ("A SLOWER LIFT",      $"The last target's lift takes {Game.LiftFor(Sightline.Heat.Min)} rounds, not {Game.LiftFor(0)}"),
    }[..(Game.Relight ? 4 : 3)];

    static void DrawStepper(Rectangle r, string sym, bool enabled)
    {
        bool hover = enabled && Raylib.CheckCollisionPointRec(Mouse(), r);
        Raylib.DrawRectangleRounded(r, 0.3f, 6, Raylib.Fade(hover ? Pal.RGBA(40, 30, 20) : Pal.Panel, enabled ? 1f : 0.4f));
        Raylib.DrawRectangleLinesEx(r, 1.5f, Raylib.Fade(enabled ? (hover ? Pal.Accent : Pal.PanelBd) : Pal.PanelBd, enabled ? 1f : 0.35f));
        CenterText(sym, r, 22, Raylib.Fade(enabled ? Pal.Txt : Pal.TxtDim, enabled ? 1f : 0.5f));
    }

    static void DrawOverlayButton(Rectangle r, string label, Color baseCol, string keyHint, float anim = 1f, string second = null)
    {
        if (keyHint == null && _introDrawing) IntroNullHintDraws++;
        float a = Util.EaseOutQuad(Util.Clamp(anim, 0f, 1f));
        // entrance: fade + a few px of upward slide so it lands rather than pops
        float dy = (1f - a) * 12f;
        var rr = new Rectangle(r.X, r.Y + dy, r.Width, r.Height);
        bool hover = a > 0.7f && Raylib.CheckCollisionPointRec(Mouse(), r);  // hit-test stays on the resting rect
        Color hi = Pal.RGBA(92, 200, 251);
        // a soft halo when hovered (premium affordance)
        if (hover) Raylib.DrawRectangleRounded(new Rectangle(rr.X - 3, rr.Y - 3, rr.Width + 6, rr.Height + 6), 0.3f, 8, Raylib.Fade(hi, 0.25f));
        Raylib.DrawRectangleRounded(rr, 0.3f, 8, Raylib.Fade(hover ? hi : baseCol, a));
        var lz = Cfg.Measure(label, 18, 1f);
        string kh = keyHint != null ? "[" + keyHint + "]" : null;
        float ly = (int)(rr.Y + rr.Height / 2 - 9);
        if (!string.IsNullOrEmpty(second))
        {
            // two lines share the plate's middle by their measured heights, so neither text size makes them touch
            var sz = Cfg.Measure(second, 12, 1f);
            ly = (int)(rr.Y + (rr.Height - lz.Y - sz.Y) / 2);
            float sy = (int)(ly + lz.Y);
            Cfg.Text(second, new Vector2((int)LabelX(rr, sz, sy, kh, out _, out _), sy), 12, 1f, Raylib.Fade(Pal.RGBA(3, 18, 26), a));
        }
        var lat = new Vector2((int)LabelX(rr, lz, ly, kh, out var kz, out var kat), ly);
        Plate(label, r, lat, lz);
        Cfg.Text(label, lat, 18, 1f, Raylib.Fade(Pal.RGBA(3, 18, 26), a));
        if (kh != null)
        {
            Plate(kh, r, kat, kz);
            Cfg.Text(kh, kat, 12, 1f, Raylib.Fade(Pal.RGBA(3, 18, 26), a));
        }
    }

    /// THE FRONT DOOR: the chip's inset from the plate's right edge (measured, 6px — the old fixed
    /// `rr.Width - 30` bled "[Esc]" past narrow plates), the clear air demanded between a label and
    /// its chip, and the label's floor from the plate's left edge when it has to slide.
    const float ChipInset = 6f, ChipGap = 3f, LabelInset = 5f;
    /// Where a label sits beside its key chip, for both plate helpers. Centred on the plate —
    /// unless its rows cross the chip's row AND its right edge would reach the chip (a 120% label
    /// on a 172px plate: [K] and [U] were painted INTO "FIELD MANUAL" and "AUDIO CHECK", C6's
    /// finding 2), in which case it slides LEFT until it clears the chip by ChipGap, never past
    /// LabelInset. At 100% every label this tree ships lands exactly where it did.
    static float LabelX(Rectangle rr, Vector2 lz, float ly, string kh, out Vector2 kz, out Vector2 kat)
    {
        float lx = rr.X + rr.Width / 2 - lz.X / 2;
        kz = Vector2.Zero; kat = Vector2.Zero;
        if (kh == null) return lx;
        kz = Cfg.Measure(kh, 12, 1f);
        kat = new Vector2((int)(rr.X + rr.Width - kz.X - ChipInset), (int)(rr.Y + rr.Height - 16));
        bool rowsCross = ly + lz.Y > kat.Y && ly < kat.Y + kz.Y;
        if (rowsCross && lx + lz.X + ChipGap > kat.X) lx = MathF.Max(rr.X + LabelInset, kat.X - ChipGap - lz.X);
        return lx;
    }

    /// W12: the NEUTRAL-OUTLINE sibling of DrawOverlayButton — a dark plate + hairline border +
    /// plain-text label, for secondary/utility actions (the intro's 2x2 mode grid, BACK buttons).
    /// Same entrance behaviour + resting-rect hit-test as DrawOverlayButton; hover brightens the
    /// border/label to Friend instead of swapping the fill, so filled = primary stays unambiguous.
    static void DrawGhostButton(Rectangle r, string label, string keyHint, float anim = 1f)
    {
        if (keyHint == null && _introDrawing) IntroNullHintDraws++;
        float a = Util.EaseOutQuad(Util.Clamp(anim, 0f, 1f));
        float dy = (1f - a) * 12f;
        var rr = new Rectangle(r.X, r.Y + dy, r.Width, r.Height);
        bool hover = a > 0.7f && Raylib.CheckCollisionPointRec(Mouse(), r);
        Raylib.DrawRectangleRounded(rr, 0.3f, 8, Raylib.Fade(Pal.RGBA(13, 19, 27), 0.88f * a));
        Raylib.DrawRectangleLinesEx(rr, 1.4f, Raylib.Fade(hover ? Pal.Friend : Pal.PanelBd, a));
        var lz = Cfg.Measure(label, 16, 1f);
        string kh = keyHint != null ? "[" + keyHint + "]" : null;
        float ly = (int)(rr.Y + rr.Height / 2 - 8);
        var lat = new Vector2((int)LabelX(rr, lz, ly, kh, out var kz, out var kat), ly);
        Plate(label, r, lat, lz);
        Cfg.Text(label, lat, 16, 1f, Raylib.Fade(hover ? Pal.Friend : Pal.Txt, a));
        if (kh != null)
        {
            Plate(kh, r, kat, kz);
            Cfg.Text(kh, kat, 12, 1f, Raylib.Fade(Pal.TxtDim, 0.8f * a));
        }
    }

    // ---------------- helpers ----------------
    // Soft drop-shadow so a floating panel reads as hovering above the board terrain.
    static void PanelShadow(Rectangle r, float alpha = 1f, float round = 0.16f)
    {
        Raylib.DrawRectangleRounded(new Rectangle(r.X + 3, r.Y + 6, r.Width, r.Height), round, 6,
                                    Raylib.Fade(Pal.RGBA(0, 0, 0), 0.42f * alpha));
    }

    public static void DrawButtonRect(Rectangle r, string label, string key, bool enabled, bool selected, Color accent)
    {
        bool hover = enabled && Raylib.CheckCollisionPointRec(Mouse(), r);
        Color bg = selected ? Pal.RGBA(40, 34, 12) : (hover ? Pal.RGBA(22, 32, 44) : Pal.Panel);
        Raylib.DrawRectangleRounded(r, 0.22f, 6, Raylib.Fade(bg, enabled ? 1f : Faint(0.4f)));
        Color bd = selected ? Pal.Accent : (hover ? accent : Pal.PanelBd);
        Raylib.DrawRectangleLinesEx(r, 1.5f, Raylib.Fade(bd, enabled ? 1f : Faint(0.35f)));

        Color tc = selected ? Pal.Accent : (enabled ? Pal.Txt : Pal.TxtDim);
        int fs = 16;
        int lw = (int)Cfg.Measure(label, fs, 1f).X;
        int kw = string.IsNullOrEmpty(key) ? 0 : (int)Cfg.Measure(key, 12, 1f).X + 8;
        int startX = (int)(r.X + r.Width / 2 - (lw + kw) / 2);
        int ty = (int)(r.Y + r.Height / 2 - fs / 2);
        // C5: the label AND its key badge share one plate — report the whole run, so a label
        // that fits alone but is shoved out by the badge still reads as a violation.
        Plate(label, r, new Vector2(startX, ty), new Vector2(lw + kw, Cfg.Measure(label, fs, 1f).Y));
        Cfg.Text(label, new Vector2(startX, ty), fs, 1f, Raylib.Fade(tc, enabled ? 1f : Faint(0.5f)));
        if (!string.IsNullOrEmpty(key))
        {
            int keyX = startX + lw + 8;
            var kr = new Rectangle(keyX, r.Y + r.Height / 2 - 8, (int)Cfg.Measure(key, 12, 1f).X + 6, 16);
            Raylib.DrawRectangleLinesEx(kr, 1f, Raylib.Fade(tc, 0.4f));
            Cfg.Text(key, new Vector2(keyX + 3, (int)(r.Y + r.Height / 2 - 6)), 12, 1f, Raylib.Fade(tc, 0.7f));
        }
    }

    static void CenterText(string text, Rectangle r, int fs, Color c)
    {
        int w = (int)Cfg.Measure(text, fs, 1f).X;
        var at = new Vector2((int)(r.X + r.Width / 2 - w / 2), (int)(r.Y + r.Height / 2 - fs / 2));
        Plate(text, r, at, Cfg.Measure(text, fs, 1f));
        Cfg.Text(text, at, fs, 1f, c);
    }
}
