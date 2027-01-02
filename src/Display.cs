using System;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Raylib_cs;

namespace Sightline;

/// Presents the fixed-layout 1280x800 game scaled + letterboxed to the actual window,
/// so it stays readable on big / high-DPI / 4K displays (window size + fullscreen).
/// At exactly 1280x800 windowed it draws directly (keeping MSAA crispness); scaling
/// only kicks in once the window is enlarged. Disabled in the headless harness so the
/// smoke-test path carries no render-target or shader state (NOT because shots are
/// byte-identical - they are not; see the note on the Display class below).
///
/// Phase 5.2 adds an optional post-FX shader pass (bloom + vignette + biome colour
/// grading + chromatic aberration). The pass is always OFF when Display is disabled
/// (headless harness), which keeps the shot path free of shader state. NOTE (RESONANCE):
/// this comment used to claim plain SIGHTLINE_SHOT screenshots are byte-identical - they
/// are NOT. Two identical shot runs differ in ~30% of pixels (58 Raylib.GetTime() reads in
/// the renderer/HUD plus a clock-seeded Util.Rng). Never gate on a screenshot hash;
/// SIGHTLINE_PAIRTEST byte-identity is the real determinism gate.
/// Enable for verification with SIGHTLINE_POSTFX=1 (forces Display.Init(true) even
/// during shot mode and sets a strong demo bloom so the effect is clearly visible).
public static partial class Display
{
    public static bool Enabled;
    static RenderTexture2D _target;

    // ---- post-FX shader (Phase 5.2) ----
    // PostFX is enabled by default whenever Display is enabled (i.e. live game).
    // It is always OFF when Display is disabled, so the headless smoke-test path carries no
    // shader state. Toggle via the pause menu or set Display.PostFX = false.
    public static bool PostFX = true;
    static Shader _fx;
    static bool   _fxReady;

    // P1 two-pass half-res bloom + the film-grain tile. All of it lives behind `Enabled`, so
    // the headless harness (Display.Init(false)) allocates none of it and carries no shader state.
    static RenderTexture2D _bloomA, _bloomB;
    static Shader _bright, _blur;
    static bool   _bloomReady;
    static Texture2D _noise;
    static bool   _noiseReady;
    static int _locBloomTex, _locNoiseTex;
    static int _brLocTexel, _blLocDir;
    // Half-res bloom buffer size, and the blur radius expressed in HALF-RES texels. 1.6 puts the
    // outer gaussian tap at ~5.2 half-res texels = ~10.3 full-res px, roughly double the reach of
    // the old 5px single-pass ring.
    static int BloomW => Cfg.ScreenW / 2;
    static int BloomH => Cfg.ScreenH / 2;
    const float BlurRadius = 1.6f;

    // Uniforms fed each frame from Game via Display.SetPostFxParams(...)
    static int _locResolution, _locBloom, _locChroma, _locGrade, _locTime, _locBright, _locGamma;

    // Current values written by Game every Update (or in POSTFX demo mode).
    public static float BloomIntensity;          // 0 = none, 1 = strong
    public static float ChromaIntensity;         // 0 = none, 1 = max
    public static Vector3 GradeTint = Vector3.One; // per-biome multiplicative tint (r,g,b 0..1+)
    public static float FxTime;                  // accumulated time (for subtle animated effects)

    // Call from Game.Update; safe no-op when Display is disabled.
    public static void SetPostFxParams(float bloom, float chroma, Vector3 grade)
    {
        BloomIntensity = bloom;
        ChromaIntensity = chroma;
        GradeTint = grade;
    }

    // The fragment shader: bloom (3-tap radial blur sampled from the render texture),
    // a soft vignette, per-biome multiplicative colour grading, and chromatic aberration.
    // Written for GLSL 3.30 (core) — compatible with Raylib's OpenGL 3.3 / Mesa llvmpipe.
    // Raylib provides: texture0 (the frame), fragTexCoord (0..1), colDiffuse (tint, always White here).
    const string FsSrc = @"#version 330 core
in vec2 fragTexCoord;
in vec4 fragColor;
out vec4 finalColor;
uniform sampler2D texture0;
uniform vec2  uResolution;   // render-target size (pixels)
uniform float uBloom;        // 0..1 event-reactive bloom strength (spikes on hits/kills)
uniform float uChroma;       // 0..1 chromatic aberration strength (impact-reactive)
uniform vec3  uGrade;        // per-biome colour multiply (default 1,1,1)
uniform float uTime;         // accumulated time (for very slow drift; optional)
uniform float uBright;       // user brightness (0.7..1.3, 1.0 = neutral) — true in-shader scale
uniform float uGamma;        // user gamma (0.8..1.3, 1.0 = neutral) — midtone lift/sink

// Rec.709 luminance.
float luma(vec3 c) { return dot(c, vec3(0.2126, 0.7152, 0.0722)); }

// PROGRAM RESONANCE P1 — the bloom is no longer computed here.
// It is pre-built by a TWO-PASS, HALF-RES chain (see FsBrightSrc / FsBlurSrc + BuildBloom):
//   pass 1  bright-extract + 4-tap box downsample   1280x800 -> 640x400
//   pass 2  separable gaussian, horizontal          640x400
//   pass 3  separable gaussian, vertical            640x400
// That is ~5.6M texel fetches against the old single-pass 12-tap-at-full-res 12.3M, and it
// buys a MUCH wider, smoother halo than a 5px radial ring could ever reach. The composite
// just reads the finished glow. The bright-pass KNEE IS UNCHANGED at 0.36 (V3 raised its
// cover-rim and lip alphas assuming that knee; moving it would blow those rims out), and the
// threshold is still applied PER TAP before the box average, so a 1px rim still crosses it.
uniform sampler2D uBloomTex;   // half-res, pre-blurred bright pass
uniform sampler2D uNoiseTex;   // 256x256 GenImageWhiteNoise, repeat-wrapped, for film grain

// ACES (Narkowicz fit). Applied ONLY over the highlight band — see the note at the call site.
vec3 acesFilm(vec3 x) {
    return clamp((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14), 0.0, 1.0);
}

void main() {
    vec2 uv = fragTexCoord;
    vec2 dir = uv - 0.5;
    float edge = length(dir) * 1.4142;   // 0 at centre, ~1.0 at the corner

    // --- chromatic aberration (impact-reactive, edges only) ---
    // Displace R/B channels outward, scaled by distance from centre so the centre of
    // the board stays crisp and only the framed edges fringe on a hit. Stays at 0 when
    // uChroma is 0 (no recent impact) so it never reads as ""broken"".
    float caStr = uChroma * 0.0085 * edge * edge;
    vec2 caOff = normalize(dir + vec2(0.0001)) * caStr;
    float r = texture(texture0, uv + caOff).r;
    float g = texture(texture0, uv).g;
    float b = texture(texture0, uv - caOff).b;
    vec3 base = vec3(r, g, b);

    // --- bloom (always-on soft glow + event spike) ---
    // A constant gentle glow makes emissive accents (objective rings, unit under-glows)
    // halo softly at all times — this is the ""shippable indie"" payoff. Combat events
    // (uBloom) push it brighter for a punchy hit/kill flash that then decays.
    vec3 glow = texture(uBloomTex, uv).rgb;
    // HORIZON W5 — keep the resting halo restrained (not a baseline wash) but RAISE the
    // reactive ceiling so a KILL/crit (Game.AddBloom spikes uBloom, then decays) visibly
    // FLOODS the screen with light before settling. Reactive, not always-on.
    // P1: the gaussian conserves energy across a ~10px full-res radius instead of concentrating
    // it in a 5px ring, so the PEAK off a small source is lower — the amounts are scaled up to
    // land the resting halo where W5 tuned it. Knee untouched, so what blooms is unchanged.
    float bloomAmt = 1.45 + uBloom * 2.60;    // restrained baseline halo + a big reactive spike
    vec3 withBloom = base + glow * bloomAmt;
    // on the spike only: what would burn out to white is pulled back to its own colour, so an orange blast is orange
    // and the marker in it can still be read
    float hottest = max(withBloom.r, max(withBloom.g, withBloom.b));
    withBloom = mix(withBloom, withBloom / max(hottest, 1.0), 0.80 * clamp(uBloom * 2.5, 0.0, 1.0));

    // --- colour grade: saturation + contrast + per-biome tint ---
    // 1) biome tint (uGrade is near 1.0); amplify its deviation from neutral so missions
    //    feel like distinct places (cool steel / warm arid / icy tundra ...).
    //    W6: grade amp 2.2 -> 2.6 (biome tint reads a touch harder on-device); still
    //    readability-clamped by the 0.35 blend below + the final clamp/gamma, and OFF in the
    //    plain SIGHTLINE_SHOT harness so it never affects headless byte-stability.
    vec3 tint = vec3(1.0) + (uGrade - vec3(1.0)) * 2.6;
    vec3 graded = withBloom * tint;
    // 2) saturation lift — the geometric palette pops a little more.
    float lum = luma(graded);
    graded = mix(vec3(lum), graded, 1.22);
    // 3) gentle S-curve contrast around mid-grey: deepen shadows, keep highlights.
    graded = clamp(graded, 0.0, 1.0);
    graded = graded * graded * (3.0 - 2.0 * graded);   // smoothstep contrast
    graded = mix(withBloom * tint, graded, 0.35);       // blend so it stays subtle
    graded = clamp(graded, 0.0, 2.0);

    // --- user brightness / gamma (accessibility, W9) ---
    // A TRUE post-grade correction, applied before the vignette so the frame border keeps
    // its shape at every setting. Replaces the old translucent white/black overlay quad,
    // which desaturated ('washed') the whole frame when brightening — turning brightness
    // UP used to make the game LESS readable. uBright scales linearly; uGamma lifts or
    // sinks the midtones without clipping blacks/whites. Neutral (1.0 / 1.0) is a no-op.
    // Both uniforms are uploaded EVERY frame (an unset uniform reads 0 -> 1/0 -> black frame).
    graded = pow(clamp(graded * uBright, 0.0, 1.0), vec3(1.0 / uGamma));

    // --- ACES-ish filmic shoulder (P1) ---
    // Applied ONLY over the highlight band. A FULL-RANGE ACES is wrong for this game: the
    // Narkowicz fit expects scene-linear input, and against our already display-referred frame
    // it maps the board median (0.26) to 0.39 and white to 0.80 — i.e. it washes the dark board
    // out AND dims the UI, undoing V2's re-grade. Weighted to the highlights it does the one
    // job we actually want from a tonemap: the blown bloom core stops clipping to a flat white
    // disc and gets gradation back, while everything at or below 0.70 luma is bit-identical.
    vec3 tm = acesFilm(graded);
    graded = mix(clamp(graded, 0.0, 1.0), tm, smoothstep(0.85, 1.60, luma(graded)) * 0.75);

    // --- vignette: a clear frame around the busy board ---
    // Two-stage: a wide gentle darken across the outer frame + a sharper corner cinch.
    // Centre (edge<~0.45) is untouched; corners lose ~16-20% so the eye is drawn inward.
    float v1 = smoothstep(0.55, 1.05, edge);        // wide outer falloff
    float v2 = smoothstep(0.80, 1.25, edge);        // tight corner cinch
    float vig = 1.0 - v1 * 0.13 - v2 * 0.10;        // ~0.13 frame + extra ~0.10 at corners
    graded *= vig;

    // --- tactical-display framing: a faint horizontal scan + film grain (P1) ---
    // Both are deliberately at the edge of perception. The scan is a 3px-period cosine at
    // <=0.03 amplitude — enough to read as a CRT/tac-display surface, not enough to fight the
    // board. The grain is a repeat-wrapped white-noise tile scrolled by uTime (which is fed by
    // Display.AdvanceTime(dt) — no wall-clock read anywhere in the FX path) and is FADED OUT
    // in the darks, so the black board floor and the letterbox stay clean instead of speckling.
    float scan = 1.0 - 0.028 * (0.5 + 0.5 * cos(uv.y * uResolution.y * 2.0943951));
    graded *= scan;

    vec2 gUv = uv * (uResolution / 256.0) + vec2(fract(uTime * 11.0), fract(uTime * 7.0));
    float grain = texture(uNoiseTex, gUv).r - 0.5;
    graded += vec3(grain) * 0.025 * (0.25 + 0.75 * smoothstep(0.0, 0.30, luma(graded)));

    // Slight gamma to keep the output natural (not washed out).
    graded = pow(clamp(graded, 0.0, 1.0), vec3(0.96));

    finalColor = vec4(graded, 1.0);
}
";

    // ── P1 BLOOM CHAIN — pass 1: bright extract + 4-tap box downsample (full -> half res) ──
    // The threshold is applied PER TAP and only then averaged, so a 1px-wide bright rim still
    // crosses the knee. Averaging first would have quietly killed V3's thin cover rims.
    const string FsBrightSrc = @"#version 330 core
in vec2 fragTexCoord;
in vec4 fragColor;
out vec4 finalColor;
uniform sampler2D texture0;
uniform vec2 uTexel;          // 1.0 / full-resolution, in UV units

float luma(vec3 c) { return dot(c, vec3(0.2126, 0.7152, 0.0722)); }

vec3 tap(vec2 uv) {
    vec3 s = texture(texture0, uv).rgb;
    // Knee at 0.36 — IDENTICAL to the pre-P1 single-pass bloom. V3 raised its cover-rim and
    // lip alphas against this exact value; do not move it without re-checking V3's captures.
    float b = smoothstep(0.36, 0.85, luma(s));
    return s * b * b;
}

void main() {
    vec2 uv = fragTexCoord;
    vec3 s = tap(uv + vec2(-uTexel.x, -uTexel.y))
           + tap(uv + vec2( uTexel.x, -uTexel.y))
           + tap(uv + vec2(-uTexel.x,  uTexel.y))
           + tap(uv + vec2( uTexel.x,  uTexel.y));
    finalColor = vec4(s * 0.25, 1.0);
}
";

    // ── P1 BLOOM CHAIN — passes 2 & 3: separable gaussian at half res ──
    // The classic 5-fetch linear-sampled kernel (equivalent to a 9-tap gaussian). Run once
    // horizontally and once vertically; uDir already carries the radius.
    const string FsBlurSrc = @"#version 330 core
in vec2 fragTexCoord;
in vec4 fragColor;
out vec4 finalColor;
uniform sampler2D texture0;
uniform vec2 uDir;            // per-pass blur axis, in UV units (radius baked in)

void main() {
    vec2 uv = fragTexCoord;
    vec3 c = texture(texture0, uv).rgb * 0.2270270270;
    c += (texture(texture0, uv + uDir * 1.3846153846).rgb
        + texture(texture0, uv - uDir * 1.3846153846).rgb) * 0.3162162162;
    c += (texture(texture0, uv + uDir * 3.2307692308).rgb
        + texture(texture0, uv - uDir * 3.2307692308).rgb) * 0.0702702703;
    finalColor = vec4(c, 1.0);
}
";

    // ---- window / size settings ----
    public static readonly (int w, int h)[] Sizes =
        { (1280, 800), (1600, 1000), (1920, 1200), (2560, 1600), (3200, 2000) };
    public static int SizeIdx;
    public static bool Fullscreen;

    // ── P17 SHIPS AS v1.0.0 — THE FIRST-LAUNCH WINDOW FIT ────────────────────────────────────
    // THE DEFECT. `Sizes[0]` is 1280x800 and the launch never asked the monitor whether that
    // fits. On a 1366x768 laptop — a size millions of machines still are — the window is 32 px
    // taller than the screen, so the ACTION BAR (Cfg.BarY..ScreenH, the row carrying every verb
    // the player needs) is under the bottom edge on the FIRST frame of the FIRST launch. That is
    // the worst class of bug this project can ship: it is not degraded, it is unplayable, and it
    // happens before the player has any settings screen they know how to reach.
    //
    // THE FIX IS A SHRINK AND ONLY A SHRINK. Display already renders the game into a virtual
    // 1280x800 render target and letterbox-scales it to whatever the window actually is (see
    // Scaled/Scale/Offset below and UpdateMouse), so a SMALLER window costs nothing but pixels —
    // every layout constant, every hit-test and every self-test still works in 1280x800 space.
    // So the fit never enlarges: on any monitor where the authored size fits, first launch is
    // byte-for-byte what it always was. It only shrinks, and only when it must.
    //
    // WHY IT CANNOT REACH THE HARNESS: `AllowLaunchFit` defaults to FALSE. The single caller that
    // turns it on is the real game launch in Program.RealMain, and even there only when neither
    // SIGHTLINE_SHOT nor SIGHTLINE_AUTOPLAY is set. Every headless hook — the screenshot path,
    // the autoplay smoke test, PAIRTEST's byte-identity gate, the balance flywheel, and every
    // *TEST that calls Display.Init(true) for a real render target — leaves it false and gets
    // exactly Cfg.ScreenW x Cfg.ScreenH from InitWindow, as before. The window size in this
    // sandbox is therefore not a function of anything that varies.

    /// Vertical allowance for the window manager's title bar plus a desktop panel/taskbar. A
    /// window exactly as tall as the monitor is still clipped once a WM adds decoration, which is
    /// the 1366x768 case one notch worse. Not measurable from inside raylib (GLFW exposes no
    /// work-area on every backend), so it is a stated, conservative constant.
    public const int LaunchChromeH = 64;

    /// OFF by default; the real launch turns it on. See the block comment above.
    public static bool AllowLaunchFit;

    /// The chosen window size when it is NOT one of `Sizes` (0 = unset, use Sizes[SizeIdx]).
    /// Persisted, so the fit is decided once on first launch and not re-derived every boot.
    public static int WinW, WinH;

    /// The floor a persisted window size has to clear. ONE pair of constants for the WRITER
    /// (FitLaunchSize) and the READER (Load), because a writer that can emit a value its own
    /// reader rejects is a bug waiting for a small screen: the first launch would open fitted and
    /// the second would snap back to the 1280x800 that did not fit, which is worse than never
    /// having fitted at all. Found in review of this wave's own diff.
    public const int LaunchMinW = 320, LaunchMinH = 240;

    /// PURE. Given a monitor of `monW` x `monH`, the window size a FIRST launch should use.
    /// This is the function SIGHTLINE_SHIPTEST asserts — a live window is not needed to know
    /// whether the answer fits, and a test that needed one could not run in this sandbox.
    ///
    ///   • a monitor query that failed (raylib returns 0 before/without a monitor) or is absurdly
    ///     small returns the AUTHORED size — never guess a window off a number we do not trust;
    ///   • if 1280x800 fits inside (monW, monH - LaunchChromeH), return it unchanged;
    ///   • otherwise scale 1280x800 down by the tighter of the two ratios, preserving 16:10 so
    ///     the letterbox is empty and nothing is cropped, and round DOWN to even pixels.
    public static (int w, int h) FitLaunchSize(int monW, int monH)
    {
        // A query that failed (raylib returns 0 when there is no monitor) or a screen smaller than
        // any window worth opening: use the AUTHORED size rather than guess off a number we do not
        // trust. The 512x400 bar is not arbitrary — it is exactly the point below which the result
        // could stop clearing LaunchMinW/H, the floor Load() enforces on the way back in.
        if (monW < 512 || monH < 400) return (Cfg.ScreenW, Cfg.ScreenH);
        int usableW = monW, usableH = monH - LaunchChromeH;
        if (Cfg.ScreenW <= usableW && Cfg.ScreenH <= usableH) return (Cfg.ScreenW, Cfg.ScreenH);
        float s = MathF.Min(usableW / (float)Cfg.ScreenW, usableH / (float)Cfg.ScreenH);
        int w = (int)MathF.Floor(Cfg.ScreenW * s), h = (int)MathF.Floor(Cfg.ScreenH * s);
        w -= w & 1; h -= h & 1;                                             // even pixels: no half-pixel blit
        return (w, h);
    }

    /// Run once, on the launch that finds no display.json. Writes the decision so the second
    /// launch does not re-derive it (and so moving to a bigger monitor does not silently undo a
    /// size the player has since got used to — the settings ladder is how you change it).
    static void FitFirstLaunchWindow(bool firstLaunch)
    {
        if (!AllowLaunchFit || !firstLaunch || Fullscreen) return;
        int mon = Raylib.GetCurrentMonitor();
        var (w, h) = FitLaunchSize(Raylib.GetMonitorWidth(mon), Raylib.GetMonitorHeight(mon));
        if (w == Cfg.ScreenW && h == Cfg.ScreenH) return;   // it fits: change nothing, write nothing
        WinW = w; WinH = h;
        Save();
    }

    // accessibility (3.13): a screen brightness post-pass + a colorblind palette toggle
    public static readonly float[] BrightLevels = { 0.70f, 0.85f, 1.00f, 1.15f, 1.30f };
    public static int BrightIdx = 2;   // 1.00 = neutral (no overlay)
    public static float Brightness => BrightLevels[Math.Clamp(BrightIdx, 0, BrightLevels.Length - 1)];
    public static string BrightLabel => $"{(int)(Brightness * 100)}%";

    // accessibility (W9): a TRUE gamma correction, applied in-shader (uGamma). Neutral = 1.00.
    // Gamma defaults to 1.0f by construction (GammaIdx 2) — the shader divides by uGamma, so a
    // 0 value would black the frame; keep the default neutral and always upload it (see
    // UploadFxUniforms). With PostFX off gamma has no effect (no quad can approximate it).
    public static readonly float[] GammaLevels = { 0.80f, 0.90f, 1.00f, 1.15f, 1.30f };
    public static int GammaIdx = 2;    // 1.00 = neutral
    public static float Gamma => GammaLevels[Math.Clamp(GammaIdx, 0, GammaLevels.Length - 1)];
    public static string GammaLabel => $"{Gamma:0.00}";

    public static string SizeLabel => Fullscreen ? "FULLSCREEN"
        : WinW > 0 && WinH > 0 ? $"{WinW} x {WinH}"          // P17: a fitted size is not on the ladder
        : $"{Sizes[SizeIdx].w} x {Sizes[SizeIdx].h}";

    public static void CycleBrightness()
    {
        BrightIdx = (BrightIdx + 1) % BrightLevels.Length;
        Save();
    }

    public static void CycleGamma()
    {
        GammaIdx = (GammaIdx + 1) % GammaLevels.Length;
        Save();
    }

    public static void ToggleColorblind()
    {
        Pal.SetColorblind(!Pal.Colorblind);
        Save();
    }

    // ---- W5 ON-RAMP: comfort controls (animation pacing + UI text size) ------------------
    // ANIMATION SPEED. A roguelike campaign replays the same ~0.5 s telegraph beat hundreds of
    // times; a playback multiplier is the single most-asked-for comfort control in the genre.
    // The value is a pure dt MULTIPLIER applied at exactly ONE place (Game.Update's
    // `a.Update(this, t * AnimSpeed)`): the queue's state machine is untouched, no activation is
    // skipped, and OnStart still fires only when an anim becomes ACTIVE. Anything that drained
    // the queue faster by other means would resurrect the movement-jitter bug.
    // Game.AnimSpeed pins 1x under AutoPlay/NoPersist, so the harness and the flywheel never see it.
    public static readonly float[] AnimSpeedLevels = { 1.00f, 1.50f, 2.00f, 3.00f };
    public static int AnimSpeedIdx;   // 0 = 1x (the shipped pacing)
    public static float AnimSpeed => AnimSpeedLevels[Math.Clamp(AnimSpeedIdx, 0, AnimSpeedLevels.Length - 1)];
    public static string AnimSpeedLabel => AnimSpeed == 1f ? "1x" : $"{AnimSpeed:0.##}x";
    public static void CycleAnimSpeed()
    {
        AnimSpeedIdx = (AnimSpeedIdx + 1) % AnimSpeedLevels.Length;
        Save();
    }

    // UI TEXT SIZE. Applied inside Cfg.Text/Cfg.Measure (and the title pair), which every draw
    // site in the game already routes through — so a label's MEASURE and its DRAW scale together
    // by construction. That symmetry is the whole safety argument: several call sites measure via
    // a wrap/clip/centre helper and paint separately, and a scale applied to only one of the two
    // wraps at one size and paints at another. The atlas choice still routes on the UNSCALED size
    // so body text keeps coming off the crisp 20px UI bake.
    // Never applied headless: Display.Init(false) skips Load(), so Cfg.UiScale stays 1.0 and every
    // screenshot / self-test / balance run measures the shipped layout.
    public static readonly float[] UiScaleLevels = { 0.90f, 1.00f, 1.10f, 1.20f };
    public static int UiScaleIdx = 1;   // 1.00 = the authored layout
    public static float UiScale => UiScaleLevels[Math.Clamp(UiScaleIdx, 0, UiScaleLevels.Length - 1)];
    public static string UiScaleLabel => $"{(int)MathF.Round(UiScale * 100f)}%";
    public static void CycleUiScale()
    {
        UiScaleIdx = (UiScaleIdx + 1) % UiScaleLevels.Length;
        ApplyUiScale();
        Save();
    }
    /// Push the chosen scale into Cfg (the one place text size is resolved).
    public static void ApplyUiScale() => Cfg.UiScale = UiScale;

    // auto-cam: optional character-focus camera that follows the selected/acting unit
    public static bool AutoCam;
    /// REDUCE FLASH: light that comes and goes over much of the picture is taken down; nothing that says something goes with it.
    public static bool ReduceFlash;
    public static void ToggleReduceFlash() { ReduceFlash = !ReduceFlash; Save(); }
    /// What a flash is multiplied with: 1, or `less` with REDUCE FLASH.
    public static float Calm(float less) => ReduceFlash ? less : 1f;
    public static void ToggleAutoCam() { AutoCam = !AutoCam; Save(); }

    // onboarding tutorial (3.12): a one-time "seen" flag so it only shows on the first run
    public static bool TutorialSeen;
    public static void MarkTutorialSeen() { if (!TutorialSeen) { TutorialSeen = true; Save(); } }

    // FUL-12: one-shot BRACE field-tip flag (same lifecycle as TutorialSeen — the callout fires
    // once per profile, the first time a live fight makes the reaction verb relevant).
    // T1: superseded by the TipsSeen bitmask below (bit 0 IS the brace tip). The field is kept as
    // the on-disk migration bridge in BOTH directions: Load folds an old profile's true into bit 0,
    // and Save keeps writing it from bit 0 so a downgrade doesn't re-show a tip the player has read.
    public static bool BraceTipSeen;

    // ── PROGRAM RESONANCE T1 — just-in-time field tips ──────────────────────────────────────
    // One bit per tip in Game.FieldTips (index == bit). A bitmask rather than a bool-per-tip so
    // the DTO grows by ONE field for the whole table; absent in an old display.json = 0 = unseen.
    // Cap is 32 tips — TipCount asserts against it in TUTTEST so a 33rd tip can't silently no-op.
    public const int MaxTips = 32;
    public static int TipsSeen;
    public static bool TipSeen(int i) => i >= 0 && i < MaxTips && (TipsSeen & (1 << i)) != 0;
    public static void MarkTipSeen(int i)
    {
        if (i < 0 || i >= MaxTips || TipSeen(i)) return;
        TipsSeen |= 1 << i;
        if (i == 0) BraceTipSeen = true;   // keep the legacy field in step for the downgrade bridge
        Save();
    }

    // T1: the TRAINING OP has been completed (or explicitly declined) at least once. Drives the
    // first-launch offer only — the drill itself stays reachable from the intro forever.
    public static bool TrainingSeen;
    public static void MarkTrainingSeen() { if (!TrainingSeen) { TrainingSeen = true; Save(); } }

    // T1: the permanent SHOW ALL escape. Verb staging (training op + mission 1) never locks a
    // returning player out of a verb they already know — one toggle, remembered per profile.
    public static bool ShowAllVerbs;
    public static void ToggleShowAllVerbs() { ShowAllVerbs = !ShowAllVerbs; Save(); }

    // ---- RESONANCE A2: per-category audio mix (persisted here alongside the other settings) ----
    // The whole game shipped with exactly one hard-coded SetMasterVolume(0.6f) and a binary
    // mute, so the owner could not rebalance music against SFX without a rebuild. These four
    // faders are read by Audio (master at the device, the rest per-cue / per-stream).
    // Defaults reproduce the old behaviour exactly: master 0.60, everything else unity.
    public static float VolMaster = 0.60f;
    public static float VolSfx    = 1.00f;
    public static float VolMusic  = 1.00f;
    public static float VolUi     = 1.00f;
    public static readonly string[] VolNames = { "MASTER", "SFX", "MUSIC", "UI" };

    public static float Vol(int bus) => bus switch { 0 => VolMaster, 1 => VolSfx, 2 => VolMusic, _ => VolUi };

    /// Live-set one fader (no disk write — a slider drag calls this every frame).
    public static void SetVol(int bus, float v)
    {
        v = Math.Clamp(v, 0f, 1f);
        switch (bus)
        {
            case 0: VolMaster = v; Audio.ApplyMasterVolume(); break;
            case 1: VolSfx = v; break;
            case 2: VolMusic = v; break;
            default: VolUi = v; break;
        }
    }
    /// Persist the faders — call once when the drag ends, not per frame.
    public static void CommitVol() => Save();

    /// `settings` false: a self-test that measures pixels (DECALTEST, CONTRASTTEST). A display.json with a fitted window (left by one launch of the game under the same
    /// XDG_CONFIG_HOME on a screen of 800 lines) shrank DECALTEST's window to 1176x736, and the picture with it: its "45.7px out".
    public static void Init(bool enabled, bool settings = true)
    {
        Enabled = enabled;
        if (!enabled) return;
        _target = Raylib.LoadRenderTexture(Cfg.ScreenW, Cfg.ScreenH);
        Raylib.SetTextureFilter(_target.Texture, TextureFilter.Bilinear);
        Raylib.SetWindowState(ConfigFlags.ResizableWindow);   // let the user free-resize too

        // Load the post-FX shader (embedded GLSL; null vertex = use Raylib default).
        _fx = Raylib.LoadShaderFromMemory(null, FsSrc);
        _fxReady = Raylib.IsShaderValid(_fx);
        if (_fxReady)
        {
            _locResolution = Raylib.GetShaderLocation(_fx, "uResolution");
            _locBloom      = Raylib.GetShaderLocation(_fx, "uBloom");
            _locChroma     = Raylib.GetShaderLocation(_fx, "uChroma");
            _locGrade      = Raylib.GetShaderLocation(_fx, "uGrade");
            _locTime       = Raylib.GetShaderLocation(_fx, "uTime");
            _locBright     = Raylib.GetShaderLocation(_fx, "uBright");
            _locGamma      = Raylib.GetShaderLocation(_fx, "uGamma");
            _locBloomTex   = Raylib.GetShaderLocation(_fx, "uBloomTex");
            _locNoiseTex   = Raylib.GetShaderLocation(_fx, "uNoiseTex");
        }

        // P1: the two-pass bloom chain. If either shader fails to compile we simply leave
        // _bloomReady false — the composite then reads an unbound (black) uBloomTex, i.e. the
        // frame renders with no bloom rather than not rendering at all.
        _bright = Raylib.LoadShaderFromMemory(null, FsBrightSrc);
        _blur   = Raylib.LoadShaderFromMemory(null, FsBlurSrc);
        _bloomReady = Raylib.IsShaderValid(_bright) && Raylib.IsShaderValid(_blur);
        if (_bloomReady)
        {
            _brLocTexel = Raylib.GetShaderLocation(_bright, "uTexel");
            _blLocDir   = Raylib.GetShaderLocation(_blur, "uDir");
            _bloomA = Raylib.LoadRenderTexture(BloomW, BloomH);
            _bloomB = Raylib.LoadRenderTexture(BloomW, BloomH);
            Raylib.SetTextureFilter(_bloomA.Texture, TextureFilter.Bilinear);
            Raylib.SetTextureFilter(_bloomB.Texture, TextureFilter.Bilinear);
        }

        // P1: film-grain tile — generated in-engine (GenImageWhiteNoise), so nothing is
        // committed to the repo. Point-filtered + repeat-wrapped: crisp grain, free tiling.
        var noiseImg = Raylib.GenImageWhiteNoise(256, 256, 0.5f);
        _noise = Raylib.LoadTextureFromImage(noiseImg);
        Raylib.UnloadImage(noiseImg);
        _noiseReady = Raylib.IsTextureValid(_noise);
        if (_noiseReady)
        {
            Raylib.SetTextureWrap(_noise, TextureWrap.Repeat);
            Raylib.SetTextureFilter(_noise, TextureFilter.Point);
        }

        if (!settings) return;
        // P17: "was there a settings file before this launch?" is the whole definition of a FIRST
        // launch, and it has to be read BEFORE Load() (which does not report absence) and before
        // FitFirstLaunchWindow, which writes one.
        bool firstLaunch = !File.Exists(FilePath);
        Load();
        FitFirstLaunchWindow(firstLaunch);
        Apply();
    }

    public static void Shutdown()
    {
        if (!Enabled) return;
        if (_fxReady) Raylib.UnloadShader(_fx);
        if (_bloomReady)
        {
            Raylib.UnloadShader(_bright);
            Raylib.UnloadShader(_blur);
            Raylib.UnloadRenderTexture(_bloomA);
            Raylib.UnloadRenderTexture(_bloomB);
        }
        if (_noiseReady) Raylib.UnloadTexture(_noise);
        Raylib.UnloadRenderTexture(_target);
    }

    static bool Scaled => Enabled && (Fullscreen ||
        Raylib.GetScreenWidth() != Cfg.ScreenW || Raylib.GetScreenHeight() != Cfg.ScreenH);

    /// The game is authored in 1280x800 and drawn at the size it is shown at: the target has the window's own pixels, and everything
    /// goes on it in 1280x800 units. Drawing it small and stretching the picture made every line and letter soft on a large screen.
    /// A window under 1280x800 gets the authored frame made smaller. SIGHTLINE_NATIVERES=0: the old way.
    public static float Res { get; private set; } = 1f;
    static readonly bool NativeRes = Environment.GetEnvironmentVariable("SIGHTLINE_NATIVERES") != "0";
    const float ResMax = 3f;            // 3840x2400
    public static float ResFor(float scale) => NativeRes ? Util.Clamp(scale, 1f, ResMax) : 1f;
    /// A graphics card that cannot keep up at the window's own pixels gets fewer: two seconds under 28 pictures a second take a third off
    /// the resolution, down to 1280x800. Until the game is closed; a picture that hangs once (loading, a window being dragged) counts as a short one.
    static float _resCap = ResMax, _slow; static int _slowN;
    static void Pace(float dt)
    {
        if (Res <= 1f || !Raylib.IsWindowFocused()) { _slow = 0f; _slowN = 0; return; }        // a window behind another is drawn slowly on purpose
        _slow += MathF.Min(dt, 0.1f); _slowN++;
        if (_slow < 2f) return;
        if (TooSlow(_slow, _slowN)) { _resCap = LowerRes(Res); Console.WriteLine($"DISPLAY: {_slowN / _slow:0} pictures a second at x{Res:0.00}, now x{_resCap:0.00}"); }
        _slow = 0f; _slowN = 0;
    }
    public static bool TooSlow(float seconds, int pictures) => pictures < 28f * seconds;
    public static float LowerRes(float r) => MathF.Max(1f, r * 0.67f);
    static void FitTarget()
    {
        Pace(Inp.GetFrameTime());
        float r = MathF.Min(ResFor(Scale()), _resCap);
        int w = (int)MathF.Round(Cfg.ScreenW * r), h = (int)MathF.Round(Cfg.ScreenH * r);
        if (w == _target.Texture.Width && h == _target.Texture.Height) return;
        Raylib.UnloadRenderTexture(_target);
        _target = Raylib.LoadRenderTexture(w, h);
        Raylib.SetTextureFilter(_target.Texture, TextureFilter.Bilinear);
        Res = r;
    }
    /// 1280x800 units on the target's own pixels. BeginTextureMode has just set one unit to a pixel.
    static void InUnits()
    {
        Rlgl.SetLineWidth(Res);
        if (Res == 1f) return;
        Rlgl.MatrixMode(MatrixMode.Projection); Rlgl.LoadIdentity(); Rlgl.Ortho(0, Cfg.ScreenW, Cfg.ScreenH, 0, 0, 1);
        Rlgl.MatrixMode(MatrixMode.ModelView); Rlgl.LoadIdentity();
    }
    /// Clip to a box given in 1280x800 units: raylib takes pixels of the target.
    public static void Scissor(float x, float y, float w, float h)
    {
        float r = TargetBound ? Res : 1f;
        Raylib.BeginScissorMode((int)MathF.Round(x * r), (int)MathF.Round(y * r), (int)MathF.Round(w * r), (int)MathF.Round(h * r));
    }
    static Rectangle Whole => new(0, 0, _target.Texture.Width, -_target.Texture.Height);       // flip Y

    static float Scale()
    {
        float ww = Raylib.GetScreenWidth(), wh = Raylib.GetScreenHeight();
        return MathF.Max(0.1f, MathF.Min(ww / Cfg.ScreenW, wh / Cfg.ScreenH));
    }

    static Vector2 Offset()
    {
        float s = Scale();
        return new Vector2(MathF.Floor((Raylib.GetScreenWidth() - Cfg.ScreenW * s) / 2f),      // whole pixels: half a pixel off is a blurred frame
                           MathF.Floor((Raylib.GetScreenHeight() - Cfg.ScreenH * s) / 2f));
    }

    /// Which edges of the window the pointer is pushed against: -1, 0 or 1 each way.
    public static Vector2 AtEdge(Vector2 mouse) => EdgeOf(mouse * Scale() + Offset(), Raylib.GetScreenWidth(), Raylib.GetScreenHeight());
    public static Vector2 EdgeOf(Vector2 p, int w, int h) => new(p.X <= 1f ? -1f : p.X >= w - 2f ? 1f : 0f, p.Y <= 1f ? -1f : p.Y >= h - 2f ? 1f : 0f);

    /// Map the OS cursor into virtual 1280x800 space so all GetMousePosition() callers
    /// work unchanged. Raylib returns (real + offset) * scale.
    public static void UpdateMouse()
    {
        if (!Scaled) { Raylib.SetMouseScale(1f, 1f); Raylib.SetMouseOffset(0, 0); return; }
        float s = Scale(); var o = Offset();
        Raylib.SetMouseScale(1f / s, 1f / s);
        Raylib.SetMouseOffset((int)(-o.X), (int)(-o.Y));
    }

    /// Advance the shader time uniform (call from the game loop, same dt as Update).
    /// Safe no-op when Display is disabled.
    public static void AdvanceTime(float dt) { if (Enabled) FxTime += dt; }

    /// Run the frame's drawing. When PostFX is active the game always renders to the
    /// render-target first, then the shader blit is applied to the screen.
    /// When PostFX is off the original Scaled / non-Scaled paths are preserved exactly.
    public static void RenderFrame(Action draw) => RenderFrame(draw, null);

    // ── W5 THE FIRST HOUR: the HUD comes OUT of the BLOOM ──────────────────────────────────────
    // The defect (audit visual-2, pinned by SIGHTLINE_CONTRASTTEST): RenderFrame painted the whole
    // frame into `_target` BEFORE BuildBloom, so every button, label and panel was part of the
    // bright-pass — and a saturated UI plate BLOOMED INTO ITS OWN LABEL. Measured on the main
    // menu, glyph-core vs plate-fill: TRAINING OP fell 8.67:1 -> 2.19:1 the moment post-FX was on.
    // That is the on-ramp button for a first-time player, and the same blur was quietly undoing
    // wave V1's two-atlas font work at composite time.
    //
    // THE SPLIT IS ON THE BLOOM SOURCE, NOT ON THE TARGET, and that distinction is load-bearing:
    //   1. `board` — the board, its death-flash, and the overlay screens' animated backdrop
    //      (Hud.DrawBackdropLayer) — renders into `_target`.
    //   2. BuildBloom runs on THAT, so the bright-pass sees only atmosphere. Nothing type-bearing
    //      can flood its own glyphs, and the board's own glow is computed from exactly the same
    //      pixels it always was.
    //   3. `hud` is then drawn into the SAME target, on top, contributing nothing to the glow.
    //   4. one composite, exactly as before.
    //
    // The first version of this wave drew the HUD after the composite, straight onto the
    // backbuffer. It read beautifully and it BROKE ACCESSIBILITY: uBright/uGamma live in the
    // composite shader, so the pause menu's BRIGHTNESS and GAMMA settings applied to the board and
    // not to the chrome — at BRIGHTNESS 70% the board dimmed and the HUD did not, which is a
    // regression for exactly the player those settings exist for. Painting into the target instead
    // keeps brightness, gamma, the biome grade and the vignette uniform across the whole frame,
    // needs no second render texture (and therefore no double-applied source alpha on translucent
    // panels) and no letterbox-blit Camera2D — while still removing the one thing that was
    // actually destroying the type.
    //
    // What the chrome still receives: the composite's grade, and the bloom of whatever the BOARD
    // had behind it — which behind a menu plate is the dark tactical backdrop, i.e. nothing. The
    // audit's smaller secondary finding (chromatic fringing on HUD edges) is NOT addressed by this
    // and is recorded as open in docs/ROADMAP.md.
    /// Off-switch (SIGHTLINE_HUDINFX=1 puts the chrome back INSIDE the bloom source, i.e. the
    /// pre-W5 compositing), so SIGHTLINE_CONTRASTTEST is falsifiable without reverting the tree.
    static readonly bool HudInFx = Environment.GetEnvironmentVariable("SIGHTLINE_HUDINFX") == "1";

    /// P44 — IS ONE OF THIS FILE'S RENDER TARGETS CURRENTLY BOUND?
    ///
    /// `View3D.BakeDecals` binds a framebuffer of its own in the middle of the frame, and raylib's
    /// `EndTextureMode` unbinds to the DEFAULT framebuffer rather than to whatever was bound before
    /// it. Nested naively, the rest of the frame would draw straight to the screen and then be
    /// overwritten by the blit of an empty target — a black frame, with every accessibility setting
    /// stranded on it. The bake reads this flag and re-enters `ActiveTarget` on the way out.
    ///
    /// It tracks `_target` ONLY. The bloom buffers below are begun and ended inside `BuildBloom`,
    /// which nothing re-enters, and marking them here would report a target bound that the board
    /// pass is not drawing into.
    public static bool TargetBound { get; private set; }
    public static RenderTexture2D ActiveTarget => _target;

    static void BeginTarget() { Reenter(); TargetBound = true; }
    static void EndTarget() { Raylib.EndTextureMode(); Rlgl.SetLineWidth(1f); TargetBound = false; }
    /// Bind the target again after something else was bound inside it.
    public static void Reenter() { Raylib.BeginTextureMode(_target); InUnits(); }

    /// Harness only — DECALTEST leg (G) needs a REAL bound target to nest a bake inside, because
    /// the hazard it measures only exists when one is bound.
    public static void SelfTestBeginTarget() => BeginTarget();
    public static void SelfTestEndTarget() => EndTarget();

    public static void RenderFrame(Action board, Action hud)
    {
        if (HudInFx && hud != null) { var b = board; var h = hud; board = () => { b(); h(); }; hud = null; }
        bool applyFx = Enabled && PostFX && _fxReady;
        if (Enabled) FitTarget();

        if (applyFx)
        {
            // Pass 1 — the BLOOM SOURCE. Atmosphere only when the frame is split; when there is
            // no split `board` already IS the whole frame.
            BeginTarget();
            board();
            EndTarget();

            // P1: build the half-res bloom from that frame before compositing.
            BuildBloom();

            // Pass 2 — the chrome, into the same target, after the bright-pass has already run.
            if (hud != null)
            {
                BeginTarget();
                hud();
                EndTarget();
            }

            // Upload uniforms.
            UploadFxUniforms();

            // Blit to screen (scaled + letterboxed if needed, or 1:1).
            Raylib.BeginDrawing();
            Raylib.ClearBackground(Pal.RGBA(0, 0, 0));
            Raylib.BeginShaderMode(_fx);
            // P1 extra samplers, bound AFTER BeginShaderMode on purpose. BeginShaderMode flushes
            // rlgl's batch, and that flush ZEROES the active-texture-slot table — binding these in
            // UploadFxUniforms (before the shader is made current) left uBloomTex reading black.
            BindFxSamplers();
            if (Scaled)
            {
                float s = Scale(); var o = Offset();
                var dst = new Rectangle(o.X, o.Y, MathF.Round(Cfg.ScreenW * s), MathF.Round(Cfg.ScreenH * s));
                Raylib.DrawTexturePro(_target.Texture, Whole, dst, Vector2.Zero, 0f, Color.White);
            }
            else
            {
                var dst = new Rectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH);
                Raylib.DrawTexturePro(_target.Texture, Whole, dst, Vector2.Zero, 0f, Color.White);
            }
            Raylib.EndShaderMode();
            // W9: no brightness quad here — the shader's uBright/uGamma pass IS the
            // brightness/gamma correction when PostFX is active (no more white wash).
            Raylib.EndDrawing();
            return;
        }

        // --- original paths (no post-FX) ---
        // W5-FIX (review): built HERE, not at the top. The shipped path is the post-FX one above,
        // which returns without ever calling `draw` — allocating the combining closure (and its
        // display class) on every frame of it was two managed allocations for nothing.
        Action draw = hud == null ? board : () => { board(); hud(); };
        if (!Scaled)
        {
            Raylib.BeginDrawing();
            draw();
            DrawBrightness();
            Raylib.EndDrawing();
            return;
        }

        BeginTarget();
        draw();
        EndTarget();

        Raylib.BeginDrawing();
        Raylib.ClearBackground(Pal.RGBA(0, 0, 0));
        float sc = Scale(); var off = Offset();
        var dr = new Rectangle(off.X, off.Y, MathF.Round(Cfg.ScreenW * sc), MathF.Round(Cfg.ScreenH * sc));
        Raylib.DrawTexturePro(_target.Texture, Whole, dr, Vector2.Zero, 0f, Color.White);
        DrawBrightness();
        Raylib.EndDrawing();
    }

    /// P1: bright-extract + separable-gaussian bloom, both blur passes at half resolution.
    /// EVERY intermediate blit uses a NEGATIVE source height. Both the source and the
    /// destination are bottom-up render textures, so a flipped blit is the one that PRESERVES
    /// raw-texel orientation — which is what lets the composite sample uBloomTex with exactly
    /// the same fragTexCoord it uses for texture0. Drop the flip and the glow lands upside-down.
    static void BuildBloom()
    {
        if (!_bloomReady) return;
        var halfSrc = new Rectangle(0, 0, BloomW, -BloomH);
        var halfDst = new Rectangle(0, 0, BloomW, BloomH);

        // pass 1 — bright extract, downsampled to half res.
        Raylib.SetShaderValue(_bright, _brLocTexel,
            new Vector2(1f / Cfg.ScreenW, 1f / Cfg.ScreenH), ShaderUniformDataType.Vec2);
        Raylib.BeginTextureMode(_bloomA);
        Raylib.ClearBackground(Pal.RGBA(0, 0, 0));
        Raylib.BeginShaderMode(_bright);
        Raylib.DrawTexturePro(_target.Texture, Whole, halfDst, Vector2.Zero, 0f, Color.White);
        Raylib.EndShaderMode();
        Raylib.EndTextureMode();

        // pass 2 — horizontal gaussian.
        Raylib.SetShaderValue(_blur, _blLocDir,
            new Vector2(BlurRadius / BloomW, 0f), ShaderUniformDataType.Vec2);
        Raylib.BeginTextureMode(_bloomB);
        Raylib.ClearBackground(Pal.RGBA(0, 0, 0));
        Raylib.BeginShaderMode(_blur);
        Raylib.DrawTexturePro(_bloomA.Texture, halfSrc, halfDst, Vector2.Zero, 0f, Color.White);
        Raylib.EndShaderMode();
        Raylib.EndTextureMode();

        // pass 3 — vertical gaussian, back into A (which the composite samples).
        Raylib.SetShaderValue(_blur, _blLocDir,
            new Vector2(0f, BlurRadius / BloomH), ShaderUniformDataType.Vec2);
        Raylib.BeginTextureMode(_bloomA);
        Raylib.ClearBackground(Pal.RGBA(0, 0, 0));
        Raylib.BeginShaderMode(_blur);
        Raylib.DrawTexturePro(_bloomB.Texture, halfSrc, halfDst, Vector2.Zero, 0f, Color.White);
        Raylib.EndShaderMode();
        Raylib.EndTextureMode();
    }

    /// Attach the two extra samplers the composite reads. MUST be called while _fx is the
    /// current shader and before the composite draw — see the call site.
    static void BindFxSamplers()
    {
        if (_bloomReady) Raylib.SetShaderValueTexture(_fx, _locBloomTex, _bloomA.Texture);
        if (_noiseReady) Raylib.SetShaderValueTexture(_fx, _locNoiseTex, _noise);
    }

    static void UploadFxUniforms()
    {
        // Resolution uniform — always the render target size (1280x800).
        var res = new Vector2(Cfg.ScreenW, Cfg.ScreenH);
        Raylib.SetShaderValue(_fx, _locResolution, res,      ShaderUniformDataType.Vec2);
        Raylib.SetShaderValue(_fx, _locBloom,      BloomIntensity, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(_fx, _locChroma,     ChromaIntensity, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(_fx, _locGrade,      GradeTint,  ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(_fx, _locTime,       ReduceFlash ? 0f : FxTime,     ShaderUniformDataType.Float);
        // W9: brightness/gamma ride the shader now (a real correction, not a washing quad).
        // BOTH must be uploaded EVERY frame — an uninitialized uniform reads 0, and the
        // shader computes 1/uGamma, so a skipped upload would render a black frame.
        Raylib.SetShaderValue(_fx, _locBright,     Brightness, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(_fx, _locGamma,      Gamma,      ShaderUniformDataType.Float);
    }

    // Brightness FALLBACK (W9): survives only for the !PostFX paths — when the shader is
    // active, brightness/gamma are applied in-shader (uBright/uGamma) instead, because this
    // translucent lighten quad WASHES the frame (raising brightness lowered readability).
    // Neutral (100%) draws nothing, so the headless harness never takes this path.
    static void DrawBrightness()
    {
        float b = Brightness;
        if (b > 0.99f && b < 1.01f) return;
        int w = Raylib.GetScreenWidth(), h = Raylib.GetScreenHeight();
        if (b < 1f) Raylib.DrawRectangle(0, 0, w, h, Raylib.Fade(Pal.RGBA(0, 0, 0), 1f - b));
        else        Raylib.DrawRectangle(0, 0, w, h, Raylib.Fade(Pal.RGBA(255, 255, 255), (b - 1f) * 0.55f));
    }

    public static void ToggleFullscreen()
    {
        if (!Enabled) return;
        Fullscreen = !Fullscreen;
        Apply();
        Save();
    }

    public static void CycleSize()
    {
        if (!Enabled) return;
        if (Fullscreen) Fullscreen = false;                 // leaving fullscreen lands on the current size
        // P17: an explicit pick off the ladder RETIRES the first-launch fit — the player has now
        // said what they want, and a remembered 1126x704 must not keep overriding it.
        else
        {
            int mon = Raylib.GetCurrentMonitor();
            (SizeIdx, WinW, WinH) = NextSize(SizeIdx, Raylib.GetMonitorWidth(mon), Raylib.GetMonitorHeight(mon));
        }
        Apply();
        Save();
    }

    /// PURE. The next size on the ladder that this monitor can show whole: past it lie the action bar and the way back. The first
    /// rung always comes up, made smaller if even that is too large. A monitor that does not answer hides nothing.
    public static (int idx, int w, int h) NextSize(int idx, int monW, int monH)
    {
        for (int i = (idx + 1) % Sizes.Length; i != 0; i = (i + 1) % Sizes.Length)
            if (monW <= 0 || monH <= 0 || Sizes[i].w <= monW && Sizes[i].h <= monH - LaunchChromeH) return (i, 0, 0);
        var fit = FitLaunchSize(monW, monH);
        return fit == Sizes[0] ? (0, 0, 0) : (0, fit.w, fit.h);
    }

    static void Apply()
    {
        if (!Enabled) return;
        if (Fullscreen)
        {
            int mon = Raylib.GetCurrentMonitor();
            Raylib.SetWindowSize(Raylib.GetMonitorWidth(mon), Raylib.GetMonitorHeight(mon));
            if (!Raylib.IsWindowFullscreen()) Raylib.ToggleFullscreen();
        }
        else
        {
            if (Raylib.IsWindowFullscreen()) Raylib.ToggleFullscreen();
            var (w, h) = WinW > 0 && WinH > 0 ? (WinW, WinH) : Sizes[SizeIdx];   // P17 fit wins if set
            Raylib.SetWindowSize(w, h);
            int mon = Raylib.GetCurrentMonitor();
            Raylib.SetWindowPosition((Raylib.GetMonitorWidth(mon) - w) / 2,
                                     (Raylib.GetMonitorHeight(mon) - h) / 2);
        }
    }

    // ---- persistence (alongside the save file, not in the repo) ----
    internal class Dto
    {
        public bool Fullscreen { get; set; }
        public int SizeIdx { get; set; }
        public int BrightIdx { get; set; } = 2;
        public int GammaIdx { get; set; } = 2;   // W9: JSON default keeps old display.json neutral (back-compat)
        public bool Colorblind { get; set; }
        public bool TutorialSeen { get; set; }
        public bool PostFX { get; set; } = true;
        public bool AutoCam { get; set; }
        public bool ReduceFlash { get; set; }    // absent in a file from before 2027 = off
        public bool BraceTipSeen { get; set; }   // FUL-12 (JSON field: absent in old files = false, back-compat)
        public int TipsSeen { get; set; }        // T1 just-in-time tip bitmask (absent = 0 = all unseen)
        public bool TrainingSeen { get; set; }   // T1 training op completed/declined once
        public bool ShowAllVerbs { get; set; }   // T1 permanent staging escape
        // RESONANCE A2 — additive fields; a display.json written before A2 has none of them,
        // so these JSON defaults are what an existing install keeps (== the old behaviour).
        public float VolMaster { get; set; } = 0.60f;
        public float VolSfx { get; set; } = 1.00f;
        public float VolMusic { get; set; } = 1.00f;
        public float VolUi { get; set; } = 1.00f;
        // W5 ON-RAMP — additive again; absent in an older display.json, so these defaults are
        // exactly the pre-W5 behaviour (1x playback, 100% text).
        public int AnimSpeedIdx { get; set; }        // absent = 0 = 1x
        public int UiScaleIdx { get; set; } = 1;     // absent = 1 = 100%
        // P17 SHIPS AS v1.0.0 — the first-launch window fit, additive again. Absent (= 0) in every
        // display.json written before P17, which reads as "no fit was needed", i.e. exactly the
        // pre-P17 behaviour of using Sizes[SizeIdx]. Both must be > 0 for the override to apply,
        // so a half-written or hand-edited file cannot produce a 0-wide window.
        public int WinW { get; set; }
        public int WinH { get; set; }
    }
    // Source-generated serializer (see SaveGame.SaveJson for the why): reflection-based
    // System.Text.Json loses its type metadata under `-p:PublishTrimmed=true`, which silently
    // breaks settings persistence in a trimmed distributable.
    [System.Text.Json.Serialization.JsonSerializable(typeof(Dto))]
    internal partial class DisplayJson : System.Text.Json.Serialization.JsonSerializerContext { }

    /// R1 REVIEW FIX — share SaveGame's guarded config root rather than re-deriving it. The old
    /// body was `Path.Combine(GetFolderPath(ApplicationData), "Sightline")`, which misses the
    /// hazard SaveGame.Dir documents: GetFolderPath uses SpecialFolderOption.None and returns ""
    /// when the resolved directory does not exist yet, so Path.Combine("", "Sightline") yields a
    /// RELATIVE path. Settings then scattered per launch directory (and looked to the player like
    /// a reset) while saves and meta went to the right place. One derivation, one guard.
    static string Dir => SaveGame.ConfigDir;
    static string FilePath => Path.Combine(Dir, "display.json");

    /// C6: routed through SaveGame.WriteAtomic. This was the ONE writer in the player-data
    /// directory that truncated its target in place — and it is the most frequently written file
    /// of the three (every volume drag, every toggle, every one-shot tip). docs/DISTRIBUTION.md §5
    /// has claimed ".tmp then rename, so a crash mid-write cannot tear a save" for the whole
    /// directory since W5; for display.json that sentence was simply false. SIGHTLINE_SHIPTEST
    /// now asserts the mechanism on all three files.
    static void Save()
    {
        try { SaveGame.WriteAtomic(FilePath, JsonSerializer.Serialize(new Dto { Fullscreen = Fullscreen, SizeIdx = SizeIdx, BrightIdx = BrightIdx, GammaIdx = GammaIdx, Colorblind = Pal.Colorblind, TutorialSeen = TutorialSeen, PostFX = PostFX, AutoCam = AutoCam, ReduceFlash = ReduceFlash, BraceTipSeen = (TipsSeen & 1) != 0, TipsSeen = TipsSeen, TrainingSeen = TrainingSeen, ShowAllVerbs = ShowAllVerbs, VolMaster = VolMaster, VolSfx = VolSfx, VolMusic = VolMusic, VolUi = VolUi, AnimSpeedIdx = AnimSpeedIdx, UiScaleIdx = UiScaleIdx, WinW = WinW, WinH = WinH }, DisplayJson.Default.Dto)); }
        catch { }
    }

    /// Harness seam (SIGHTLINE_TUTTEST): the settings-file path plus explicit Save/Load, so the
    /// onboarding self-test can round-trip the seen-flags through REAL JSON (not a field copy) and
    /// then hand the player's file back byte-for-byte. Not used by gameplay code.
    public static string SettingsPathPublic => FilePath;
    public static void SaveForTest() => Save();
    public static void LoadForTest() => Load();

    /// Set once a corrupt display.json has been stashed this session, so a later corrupt read
    /// can never overwrite that evidence with a fresher corpse (mirrors SaveGame's meta rule).
    static bool _settingsEvidenceStashed;

    static void Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            var d = JsonSerializer.Deserialize(File.ReadAllText(FilePath), DisplayJson.Default.Dto);
            if (d != null)
            {
                Fullscreen = d.Fullscreen;
                SizeIdx = Math.Clamp(d.SizeIdx, 0, Sizes.Length - 1);
                BrightIdx = Math.Clamp(d.BrightIdx, 0, BrightLevels.Length - 1);
                GammaIdx = Math.Clamp(d.GammaIdx, 0, GammaLevels.Length - 1);
                Pal.SetColorblind(d.Colorblind);
                TutorialSeen = d.TutorialSeen;
                PostFX = d.PostFX;
                AutoCam = d.AutoCam;
                ReduceFlash = d.ReduceFlash;
                BraceTipSeen = d.BraceTipSeen;
                // T1 migration bridge: an old profile only has the single BraceTipSeen bool — fold
                // it into bit 0 so a player who already read the BRACE tip never sees it again.
                TipsSeen = d.TipsSeen | (d.BraceTipSeen ? 1 : 0);
                BraceTipSeen = (TipsSeen & 1) != 0;
                TrainingSeen = d.TrainingSeen;
                ShowAllVerbs = d.ShowAllVerbs;
                VolMaster = Math.Clamp(d.VolMaster, 0f, 1f);
                VolSfx    = Math.Clamp(d.VolSfx, 0f, 1f);
                VolMusic  = Math.Clamp(d.VolMusic, 0f, 1f);
                VolUi     = Math.Clamp(d.VolUi, 0f, 1f);
                AnimSpeedIdx = Math.Clamp(d.AnimSpeedIdx, 0, AnimSpeedLevels.Length - 1);
                UiScaleIdx   = Math.Clamp(d.UiScaleIdx, 0, UiScaleLevels.Length - 1);
                // P17: a fitted size, clamped to something a window can actually be. Anything
                // under the floor reads as "unset" and falls back to the Sizes ladder rather
                // than opening a window nobody can see.
                WinW = d.WinW >= LaunchMinW && d.WinW <= 16384 ? d.WinW : 0;
                WinH = d.WinH >= LaunchMinH && d.WinH <= 16384 ? d.WinH : 0;
                if (WinW == 0 || WinH == 0) { WinW = 0; WinH = 0; }
                ApplyUiScale();
            }
        }
        catch
        {
            // R2 (LOW-3): PRESERVE THE EVIDENCE. save.json and meta.json both stash an unreadable
            // file as <name>.bak before moving on; display.json alone was silently discarded and
            // then overwritten by the next Save() with defaults. That is the player's whole
            // settings profile (volumes, text scale, brightness, tips-seen) gone with no trace of
            // what went wrong. Copy, don't move: the file is still the live path, and a stale .bak
            // from an older session may be overwritten but one stashed earlier THIS session may
            // not. Recovery I/O must never throw — we are already inside a failure path.
            try
            {
                if (!_settingsEvidenceStashed && File.Exists(FilePath))
                {
                    File.Copy(FilePath, FilePath + ".bak", true);
                    _settingsEvidenceStashed = true;
                }
            }
            catch { }
        }
    }
}
