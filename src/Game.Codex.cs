using System;
using System.Collections.Generic;
using System.Linq;
using Raylib_cs;

namespace Sightline;

// PROGRAM HORIZON — Wave 6: CODEX / FIELD MANUAL screen state + input.
//
// The CODEX is a read-only reference screen reached off the intro (button / key K) or the pause menu.
// It surfaces the game's whole vocabulary (bestiary, classes, perks, boons, contracts, specs, traits,
// scars, weapon mods, statuses, objectives) so a new player can learn the systems. Entirely
// presentation/data — it reads only the existing Def strings + Renderer.DrawCodexGlyph, and writes no
// run/save/meta state. The prior phase is remembered so BACK returns to wherever the player opened it
// (Intro or the paused mission).
public partial class Game
{
    /// The assembled categories, cached on entry so the per-frame draw never rebuilds them.
    public List<CodexCategory> CodexCats;
    public int CodexTab;        // selected category index
    public float CodexScroll;   // vertical scroll offset (px) into the current category's list
    Phase _codexPrior;          // phase to return to on BACK (Intro, or PlayerTurn/EnemyTurn if paused)
    bool _codexFromPause;       // FUL-2: the codex was opened over the pause menu — restore the pause on exit

    /// Enter the CODEX: assemble entries + remember where we came from, then switch phase.
    public void BeginCodex()
    {
        _codexPrior = Phase;
        _codexFromPause = Paused;
        EnsureMetaLoaded();
        Codex.Towers = Acts.Of(Act).Towers || Array.Exists(Acts.All, a => a.Towers && ActIsOpen(a.Number));
        CodexCats = Codex.Build();
        CodexTab = 0;
        CodexScroll = 0f;
        Phase = Phase.Codex;
        Paused = false;   // if opened from the pause menu, the pause overlay steps aside for the codex
        Audio.Play("select");
    }

    /// Leave the CODEX, returning to the phase it was opened from (Intro by default).
    void ExitCodex()
    {
        // SETTINGS EVERYWHERE: every phase the settings card can open from is a phase the manual
        // returns to (the BARRACKS' [K] and its card both come back to the barracks); anything
        // else still lands on the intro.
        Phase = SettingsCardPhase(_codexPrior) ? _codexPrior : Phase.Intro;
        // FUL-2: reading the manual mid-fight must not un-pause the fight. Without this, opening
        // the codex from pause during the ENEMY turn resumed the queued shots the moment the
        // codex closed the pause overlay — soldiers died while the player read the rules.
        // The same rule puts the SETTINGS card back on the intro / barracks it was opened from.
        if (_codexFromPause && SettingsCardPhase(Phase)) Paused = true;
        _codexFromPause = false;
        Audio.Play("select");
    }

    /// CODEX input: tab clicks (mouse) + up/down arrow tab cycling, wheel/arrow scroll, and BACK (Esc /
    /// button). No gameplay state is touched; scroll is clamped to the drawn list height published by Hud.
    void HandleCodexInput()
    {
        if (CodexCats == null || CodexCats.Count == 0) { ExitCodex(); return; }

        // BACK: Esc, K (toggle out), or the BACK button.
        bool back = Inp.IsKeyPressed(KeyboardKey.Escape) || Inp.IsKeyPressed(KeyboardKey.K)
                    || (Inp.IsMouseButtonPressed(MouseButton.Left) &&
                        Raylib.CheckCollisionPointRec(Inp.GetMousePosition(), Hud.CodexBack));
        if (back) { ExitCodex(); return; }

        int prevTab = CodexTab;

        // tab selection: click a tab, or Up/Down (and W/S) to cycle categories.
        if (Inp.IsMouseButtonPressed(MouseButton.Left))
        {
            var m = Inp.GetMousePosition();
            for (int i = 0; i < Hud.CodexTabBtns.Count; i++)
                if (Raylib.CheckCollisionPointRec(m, Hud.CodexTabBtns[i])) { CodexTab = i; break; }
        }
        if (Inp.IsKeyPressed(KeyboardKey.Up) || Inp.IsKeyPressed(KeyboardKey.W))
            CodexTab = (CodexTab - 1 + CodexCats.Count) % CodexCats.Count;
        if (Inp.IsKeyPressed(KeyboardKey.Down) || Inp.IsKeyPressed(KeyboardKey.S))
            CodexTab = (CodexTab + 1) % CodexCats.Count;
        CodexTab = Math.Clamp(CodexTab, 0, CodexCats.Count - 1);
        if (CodexTab != prevTab) { CodexScroll = 0f; Audio.Play("select"); }

        // scroll: wheel + Left/Right (and A/D) nudge. Clamp to the content the Hud measured last frame.
        float wheel = Inp.GetMouseWheelMove();
        if (wheel != 0f) CodexScroll -= wheel * 48f;
        if (Inp.IsKeyDown(KeyboardKey.Right) || Inp.IsKeyDown(KeyboardKey.D)) CodexScroll += 8f;
        if (Inp.IsKeyDown(KeyboardKey.Left)  || Inp.IsKeyDown(KeyboardKey.A)) CodexScroll -= 8f;
        CodexScroll = Math.Clamp(CodexScroll, 0f, MathF.Max(0f, Hud.CodexScrollMax));
    }

    // ---- harness: open the CODEX for a screenshot (SIGHTLINE_CODEX=1) ----
    /// Assemble + show the CODEX (defaults to the ENEMIES bestiary so the shot includes silhouettes).
    public void DebugCodex()
    {
        BeginCodex();
        // W11: select ENEMIES by NAME — tab 0 is now FIELD CRAFT, so a fixed index would frame
        // the rules tab instead of the bestiary silhouettes this hook exists to verify.
        // SIGHTLINE_CODEXTAB=<i> overrides (e.g. 0 frames FIELD CRAFT); shot-mode only like the hook.
        CodexTab = Math.Max(0, CodexCats.FindIndex(c => c.Name == "ENEMIES"));
        if (int.TryParse(Environment.GetEnvironmentVariable("SIGHTLINE_CODEXTAB"), out int tabEnv))
            CodexTab = Math.Clamp(tabEnv, 0, CodexCats.Count - 1);
        if (int.TryParse(Environment.GetEnvironmentVariable("SIGHTLINE_CODEXSCROLL"), out int down)) CodexScroll = Hud.CodexScrollMax = down;
        _codexPrior = Phase.Intro;
    }

    /// CODEXTEST (SIGHTLINE_CODEXTEST): content-completeness — every documented enum has Name+Desc and
    /// the bestiary covers every archetype. Also assemble the categories to prove Build() doesn't throw.
    public string CodexSelfTest()
    {
        string r = Codex.SelfTest();
        try
        {
            var cats = Codex.Build();
            if (cats == null || cats.Count == 0) return "CODEXTEST: FAIL\n  Build() produced no categories";
            foreach (var c in cats)
                if (c.Entries == null || c.Entries.Count == 0)
                    return "CODEXTEST: FAIL\n  category " + c.Name + " has no entries";
            // one word for those who stand together, wherever it is read: a group
            var read = cats.SelectMany(c => c.Entries.Select(e => $"{e.Title}. {e.Code}. {e.Desc}")).Concat(ShopDesc).Concat(Upgrades.All.Select(u => u.Text)).Concat(Enum.GetValues<Faction>().Select(Voice.FactionDossier));
            if (read.FirstOrDefault(t => t != null && System.Text.RegularExpressions.Regex.IsMatch(t, @"\bpods?\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) is { } pod) return "CODEXTEST: FAIL\n  the code's word for a group: " + pod;
            foreach (string who in new[] { "MARSHAL", "BREAKER", "BULWARK", "WARDEN", "WARLORD", "SPYMASTER", "SIEGELORD" }) if (!Codex.BlurbFor("ELITE").Contains(who)) return "CODEXTEST: FAIL\n  the manual does not name " + who;
        }
        catch (Exception ex) { return "CODEXTEST: FAIL\n  Build() threw: " + ex.Message; }
        return r;
    }
}
