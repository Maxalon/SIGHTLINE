using System;
using Raylib_cs;

namespace Sightline;

/// HOW OFTEN THE PICTURE MAY FLASH. Nothing lights a large part of the picture more than three times a second, at any ANIM SPEED and with the hostiles
/// hurried: a second flare that comes too soon does not flare, it holds the light that is there, and what it was worth comes when its time is up. A
/// single blow is as bright as ever. The REDUCE FLASH setting (`Display.Calm`) takes the light out of all of it; lines, numbers, rings and words stay.
public partial class Game
{
    public const float FlashGap = 0.35f;                    // from one flare to the next: under three a second
    float _bloomAge = 9f, _bloomDue, _deathAge = 9f;        // since the last flare of each kind, in real time

    /// Phase 5.2 post-FX: bloom spikes on hits/kills/crits. `s` is about the length of the hit-stop that goes with it (0.1 normal, 0.4 kill-cam).
    public void AddBloom(float s)
    {
        if (!AutoPlay && _bloomAge is > 0f and < FlashGap) { _bloomDue = MathF.Max(_bloomDue, s); return; }       // the calls of one frame are one flare
        _bloomAge = 0f; _postFxBloom = MathF.Min(1f, _postFxBloom + s * 2.2f);
    }

    /// The whole picture goes red: one of ours is dead.
    void FlashDeath() { if (_deathAge >= FlashGap * 1.5f || AutoPlay) { DeathFlash = 1f; _deathAge = 0f; } }

    void TickFlashes(float dt)
    {
        _deathAge = MathF.Min(9f, _deathAge + dt); _bloomAge = MathF.Min(9f, _bloomAge + dt);
        if (DeathFlash > 0) DeathFlash = MathF.Max(0, DeathFlash - dt * 1.6f);
        if (_bloomDue > 0f && _bloomAge >= FlashGap) { float s = _bloomDue; _bloomDue = 0f; AddBloom(s); _bloomAge = 1e-4f; }
        else if (_bloomDue <= 0f) _postFxBloom = MathF.Max(0, _postFxBloom - dt * 0.9f);       // while one is waiting the light stands
    }

    /// With REDUCE FLASH the picture does not go red: a frame round it does, and fades.
    void DrawDeathFlash()
    {
        if (DeathFlash <= 0f) return;
        if (!Display.ReduceFlash) { Raylib.DrawRectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH, Raylib.Fade(Pal.Foe, DeathFlash * 0.35f)); return; }
        float a = 0.55f * MathF.Min(1f, MathF.Min((1f - DeathFlash) * 4f, DeathFlash * 1.5f)); int d = 46;       // it comes up in a sixth of a second instead of at once
        Color c = Raylib.Fade(Pal.Foe, a), o = Raylib.Fade(Pal.Foe, 0f);
        Raylib.DrawRectangleGradientV(0, 0, Cfg.ScreenW, d, c, o); Raylib.DrawRectangleGradientV(0, Cfg.ScreenH - d, Cfg.ScreenW, d, o, c);
        Raylib.DrawRectangleGradientH(0, 0, d, Cfg.ScreenH, c, o); Raylib.DrawRectangleGradientH(Cfg.ScreenW - d, 0, d, Cfg.ScreenH, o, c);
    }
}
