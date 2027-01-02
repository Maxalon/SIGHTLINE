using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// The word for the end of a fight, over a board without its HUD (Game.EndMoment.cs), and the sheet a campaign ends on.
public static partial class Hud
{
    static void DrawEnding(Game g, Game.EndMoment e)
    {
        int W = Cfg.ScreenW, H = Cfg.ScreenH; var ink = e.Won ? Pal.Good : Pal.Foe;
        // the HUD's two bands go dark and stay: the picture is no longer something to give orders in
        float bar = Util.EaseOutQuad(Util.Clamp(e.T / 0.4f, 0f, 1f));
        Raylib.DrawRectangle(0, 0, W, (int)Cfg.HudTopInset, Pal.RGBA(4, 6, 9)); Raylib.DrawRectangleRec(new(0, H - Cfg.HudBotInset * bar, W, Cfg.HudBotInset * bar), Pal.RGBA(4, 6, 9));

        float a = Util.Clamp((e.T - e.WordAt) / 0.3f, 0f, 1f);
        if (a > 0f)
        {
            int size = e.Kind == Game.EndKind.Finale ? 60 : e.Kind is Game.EndKind.Boss or Game.EndKind.Over ? 50 : 42;
            var m = Cfg.Measure(e.Word, size, 3f); while (m.X > W - 160 && size > 24) m = Cfg.Measure(e.Word, size -= 2, 3f);
            var s = e.Sub == null ? Vector2.Zero : Cfg.Measure(e.Sub, 20, 1f);
            float h = m.Y + (e.Sub == null ? 0f : s.Y + 10f) + 36f, y = H * (e.Fell.Length > 0 ? 0.48f : 0.70f) - h * 0.5f;
            // a dark band that opens from the middle, so the word stands on any board
            float open = Util.EaseOutQuad(a), half = W * 0.5f * open;
            Raylib.DrawRectangleGradientH((int)(W * 0.5f - half), (int)y, (int)half, (int)h, Pal.RGBA(4, 6, 9, 0), Pal.RGBA(4, 6, 9, 225));
            Raylib.DrawRectangleGradientH(W / 2, (int)y, (int)half, (int)h, Pal.RGBA(4, 6, 9, 225), Pal.RGBA(4, 6, 9, 0));
            foreach (float ly in new[] { y, y + h - 2f })
            {
                Raylib.DrawRectangleGradientH((int)(W * 0.5f - half * 0.7f), (int)ly, (int)(half * 0.7f), 2, Raylib.Fade(ink, 0f), Raylib.Fade(ink, 0.8f));
                Raylib.DrawRectangleGradientH(W / 2, (int)ly, (int)(half * 0.7f), 2, Raylib.Fade(ink, 0.8f), Raylib.Fade(ink, 0f));
            }
            Cfg.Text(e.Word, new Vector2(MathF.Round((W - m.X) * 0.5f), y + 17f), size, 3f, Raylib.Fade(ink, a));
            if (e.Sub != null) Cfg.Text(e.Sub, new Vector2(MathF.Round((W - s.X) * 0.5f), y + 25f + m.Y), 20, 1f, Raylib.Fade(Pal.Txt, Util.Clamp((e.T - e.WordAt - 0.35f) / 0.3f, 0f, 1f)));
        }
        if (a > 0f && e.Fell.Length > 0) DrawTheFell(e.Fell, H * 0.48f + 88f, e.T - e.WordAt - 0.7f);
        if (e.T > 0.6f) { const string go = "ANY KEY GOES ON"; var gm = Cfg.Measure(go, 13, 1f); Cfg.Text(go, new Vector2(MathF.Round((W - gm.X) * 0.5f), H - 34f), 13, 1f, Raylib.Fade(Pal.TxtDim, 0.8f)); }

        float left = e.Length - e.T;
        if (e.Kind == Game.EndKind.Over && Display.Enabled && Display.PostFX) SignalLost(1f - Util.Clamp(left / 0.7f, 0f, 1f));
        else if (left < 0.4f) Raylib.DrawRectangle(0, 0, W, H, Raylib.Fade(Pal.RGBA(4, 6, 9), 1f - MathF.Max(0f, left) / 0.4f));
    }

    /// A squad's own soldiers once more, one after the other: the glyph they wore on the board, the name, what they had become.
    static void DrawTheFell(Unit[] fell, float y, float t)
    {
        const float cw = 186f; float x = (Cfg.ScreenW - cw * fell.Length) * 0.5f, k = MathF.Max(1f, Cfg.UiScale);
        for (int i = 0; i < fell.Length; i++)
        {
            var u = fell[i]; float a = Util.Clamp((t - i * 0.22f) / 0.5f, 0f, 1f), cx = x + cw * (i + 0.5f); if (a <= 0f) return;
            void Mid(string s, float dy, int size, Color c) { int fs = FitSize(s, size, 10, (int)cw - 8); Cfg.Text(s, new Vector2(MathF.Round(cx - Cfg.Measure(s, fs, 1f).X * 0.5f), y + dy), fs, 1f, Raylib.Fade(c, a)); }
            Renderer.DrawCodexGlyph(u.Cls, new Vector2(cx, y + 14f), Raylib.Fade(Pal.Foe, 0.8f * a), 2f);
            Mid(u.Name, 46f, 18, Pal.Txt); Mid($"{u.RankName} {u.Cls}", 46f + 23f * k, 12, Pal.TxtDim); Mid(u.Kills == 1 ? "1 kill" : $"{u.Kills} kills", 46f + 40f * k, 12, Pal.TxtDim);
        }
    }

    // ── THE SHEET OF A CAMPAIGN, won or lost: how it ended, the way through the map with the fallen where they fell, who came home. The numbers are one line.
    static (int seed, string[] names) _wayNames = (0, null);
    static float _endAir;        // what the last frame left empty: the parts stand that much further apart
    static string Bare(string name) => name.Split(" \"")[0];

    static void DrawCampaignEnd(Game g, bool win)
    {
        float t = (float)Now(); int W = Cfg.ScreenW, H = Cfg.ScreenH; var run = g.RunState; var accent = win ? Pal.Good : Pal.Foe;
        float titleIn = PanelAnim("endTitle", 0.6f), subIn = PanelAnim("endSub", 0.4f, 0.25f), wayIn = PanelAnim("endWay", 1.1f, 0.5f), homeIn = PanelAnim("endRoster", 0.45f, 1.1f), lastIn = PanelAnim("endEpilogue", 0.5f, 1.3f);
        void Mid(string s, float y, int size, Color c, float a) => Cfg.Text(s, new Vector2(MathF.Round(W / 2f - Cfg.Measure(s, size, 1f).X / 2f), MathF.Round(y)), size, 1f, Raylib.Fade(c, a));
        if (win) DrawCardConfetti(t);

        // the title, and in one sentence how it came to that
        string title = win ? "VICTORY" : string.IsNullOrEmpty(g.LoseTitle) ? "RUN OVER" : g.LoseTitle;
        const int tfs = 76; var tm = Cfg.TitleMeasure(title, tfs, 4f); float ty = 30f - (1f - Util.EaseOutBack(Util.Clamp(titleIn, 0f, 1f))) * 24f, tx = W / 2f - tm.X / 2f;
        for (int i = 1; i <= 3; i++) Cfg.TitleText(title, new Vector2(tx, ty - i), tfs, 4f, Raylib.Fade(accent, (0.10f + 0.05f * MathF.Sin(t * 2.2f)) * titleIn));
        Cfg.TitleText(title, new Vector2(tx, ty), tfs, 4f, Raylib.Fade(win ? Pal.Txt : Pal.Foe, titleIn));
        DrawCornerBrackets(new Rectangle(tx - 24, ty + 6, tm.X + 48, tfs - 8), Raylib.Fade(accent, 0.5f * titleIn), 18f);

        if (_wayNames.names == null || _wayNames.seed != run.MapSeed || _wayNames.names.Length != Run.MaxMissions)
            _wayNames = (run.MapSeed, Enumerable.Range(1, Run.MaxMissions).Select(m => Voice.RegionName(m, run.MapSeed)).ToArray());
        int at = Util.Clamp(run.Mission, 1, Run.MaxMissions); string place = _wayNames.names[at - 1], act = Acts.Tag(g.Act) is { } tag ? tag + "  ·  " : "";
        float y = 122f;
        string head = !win ? string.IsNullOrEmpty(g.LoseReason) ? $"The squad fell at {place}." : g.LoseReason
            : g.LastBlowBy != null && g.LastBlowOn != null ? $"{g.LastBlowBy} struck down the {g.LastBlowOn} at {place}" : $"The {Run.FinaleBossName(run.Map is { Count: > 0 } map ? map[^1].Faction : Faction.None).ToUpperInvariant()} fell at {place}";
        foreach (var ln in WrapText(act + head, 20, W - 160)) { Mid(ln, y, 20, Pal.Txt, subIn); y += TextRow(20) + 5; }

        if (!win && TopKiller(g) is var (cls, n) && cls != null)
        {
            string tip = Codex.TipFor(cls);
            foreach (var ln in WrapText($"CAUSE OF DEATH: {Codex.CalledClass(cls)} x{n}{(string.IsNullOrEmpty(tip) ? "" : " — " + tip)}", 14, W - 200)) { Mid(ln, y, 14, Pal.Accent, subIn); y += TextRow(14) + 5; }
        }
        if (!win && Game.LostBy(run) is { } by2) { Mid(by2, y, 14, Pal.Accent, subIn); y += TextRow(14) + 5; }
        if (g.EndActOpened > 0)
        {
            var opened = Acts.Of(g.EndActOpened);
            Mid($"{opened.Name} IS OPEN", y, 22, Pal.Good, subIn); y += TextRow(22) + 4;
            Mid(opened.Line, y, 14, Pal.Txt, subIn); y += TextRow(14) + 5;
        }

        // the way: every mission a stop, lit as far as the squad got, and under it whoever stayed there
        y += 14f + _endAir;
        const float x0 = 62f; float step = (W - 2 * x0) / Run.MaxMissions, cy = y + 25f; int reached = win ? Run.MaxMissions : at;
        var fell = run.Memorial.GroupBy(f => f.Mission).ToDictionary(f => f.Key, f => f.ToList());
        float X(int m) => x0 + (m - 0.5f) * step;
        for (int m = 1; m < Run.MaxMissions; m++) Raylib.DrawLineEx(new(X(m) + 27, cy), new(X(m + 1) - 27, cy), 2f, Raylib.Fade(m < reached ? accent : Pal.TxtDim, (m < reached ? 0.7f : 0.18f) * On(m)));
        float On(int m) => Util.Clamp(wayIn * (Run.MaxMissions + 2) - m, 0f, 1f);
        int rows = 0; float nameY = cy + 34f, fallY = nameY + 2 * (TextRow(13) + 2) + 8f;
        for (int m = 1; m <= Run.MaxMissions; m++)
        {
            float a = On(m); bool been = m <= reached, end = m == reached && !win, lost = been && !end && run.LostAt.Contains(m); float cx = X(m);
            var kind = run.Map?.FirstOrDefault(q => q.Mission == m && q.Visited)?.Kind ?? (m == Run.MaxMissions ? NodeKind.Boss : NodeKind.Combat);
            var ink = end || lost ? Pal.Foe : been ? Pal.Good : Pal.TxtDim;
            Raylib.DrawCircleV(new(cx, cy), 24f, Raylib.Fade(Pal.Panel, 0.95f * a)); Raylib.DrawRing(new(cx, cy), 22f, 24f, 0, 360, 32, Raylib.Fade(ink, (been ? 0.9f : 0.25f) * a));
            if (been) DrawNodeIcon(kind, cx, cy, 19f, Raylib.Fade(ink, a));
            if (end) Raylib.DrawRing(new(cx, cy), 27.5f, 29f, 0, 360, 32, Raylib.Fade(Pal.Foe, (0.5f + 0.4f * MathF.Sin(t * 3f)) * a));
            if (lost) Small("LOST", cx, cy - 27f - TextRow(13), 13, Pal.Foe, a);
            if (!been) continue;
            int r = 0; foreach (var word in _wayNames.names[m - 1].Split(' ')) Small(word, cx, nameY + r++ * (TextRow(13) + 2), 13, end ? Pal.Txt : Pal.TxtDim, a);
            if (!fell.TryGetValue(m, out var dead)) continue;
            int show = dead.Count > 4 ? 3 : dead.Count; for (int i = 0; i < show; i++) Small(Bare(dead[i].Name), cx, fallY + i * (TextRow(15) + 3), 15, Pal.Foe, a);
            if (show < dead.Count) Small($"and {dead.Count - show} more", cx, fallY + show * (TextRow(15) + 3), 14, Pal.Foe, a);
            rows = Math.Max(rows, show < dead.Count ? show + 1 : show);
        }
        void Small(string s, float cx, float sy, int size, Color c, float a) { while (Cfg.Measure(s, size, 1f).X > step - 6 && size > 10) size--; Cfg.Text(s, new Vector2(MathF.Round(cx - Cfg.Measure(s, size, 1f).X / 2f), MathF.Round(sy)), size, 1f, Raylib.Fade(c, a)); }
        y = rows == 0 ? fallY + 6f : fallY + rows * (TextRow(15) + 3) + 12f;

        y += _endAir;
        // who came home; with nobody left, those who are remembered
        var home = (g.EndHome ?? run.Squad ?? new()).Where(u => u is { IsVip: false, Alive: true }).ToList(); var best = home.Where(u => u.Kills > 0).MaxBy(u => u.Kills);
        var cards = home.Count > 0 ? home.Select(u => (u.Name, u.Cls, Run.RankShort[Util.Clamp(u.Rank, 0, Run.RankShort.Length - 1)], u.Kills, u == best)).ToList()
            : run.Memorial.OrderByDescending(f => f.Mission).ThenByDescending(f => f.Kills).Select(f => (Bare(f.Name), f.Cls, Short(f.Rank), f.Kills, false)).ToList();
        static string Short(string rank) => Array.IndexOf(Run.Ranks, rank) is >= 0 and var i && i < Run.RankShort.Length ? Run.RankShort[i] : rank;
        string label = home.Count > 0 ? home.Count == 1 ? "ONE CAME HOME" : $"{home.Count} CAME HOME" : run.Memorial.Count > 8 ? $"NOBODY CAME HOME, {run.Memorial.Count} FELL" : "NOBODY CAME HOME"; var tone = home.Count > 0 ? Pal.Good : Pal.Foe;
        if (home.Count > 0 && run.Memorial.Count == 0) label += ", NOBODY FELL";
        Cfg.Text(label, new Vector2(x0, y), 18, 1f, Raylib.Fade(tone, homeIn));
        if (g.EndReserve > 0) { string res = $"{g.EndReserve} join the reserve: call them back at the next draft"; Cfg.Text(res, new Vector2(W - x0 - Cfg.Measure(res, 14, 1f).X, y + 3), 14, 1f, Raylib.Fade(Pal.TxtDim, homeIn)); }
        y += TextRow(18) + 10;
        int per = Math.Clamp(cards.Count, 4, 8), cardH = 26 + TextRow(19) + 2 * (TextRow(14) + 5); const float gap = 10f; float cw = (W - 2 * x0 - (per - 1) * gap) / per;
        for (int i = 0; i < Math.Min(per, cards.Count); i++)
        {
            var (name, soldier, rank, kills, top) = cards[i]; var r = new Rectangle(x0 + i * (cw + gap), y, cw, cardH); var ink = top ? Pal.VipGold : home.Count > 0 ? Pal.Friend : Pal.Foe;
            Raylib.DrawRectangleRec(r, Raylib.Fade(Pal.Panel, 0.92f * homeIn)); Raylib.DrawRectangleRec(new(r.X, r.Y, 3f, r.Height), Raylib.Fade(ink, 0.8f * homeIn));
            if (homeIn > 0.5f) Renderer.DrawCodexGlyph(soldier, new Vector2(r.X + 24, r.Y + 11 + TextRow(19) * 0.5f), Raylib.Fade(ink, homeIn), 1.15f);
            void Line(string s, float dx, float ly, int size, Color c) { while (Cfg.Measure(s, size, 1f).X > cw - dx - 5 && size > 9) size--; Cfg.Text(s, new Vector2(r.X + dx, ly), size, 1f, Raylib.Fade(c, homeIn)); }
            Line(name, 46, r.Y + 10, 19, top ? Pal.VipGold : Pal.Txt); Line($"{rank} {soldier}", 14, r.Y + 17 + TextRow(19), 14, Pal.TxtDim);
            Line($"{kills} kill{(kills == 1 ? "" : "s")}{(top && home.Count > 1 ? ", the most" : "")}", 14, r.Y + 22 + TextRow(19) + TextRow(14), 14, top ? Pal.VipGold : Pal.TxtDim);
        }
        y += cardH + 14 + _endAir;

        // two lines of what is told about it, then the numbers and what they opened
        int all = (run.Squad?.Sum(u => u.Alive ? u.Kills : 0) ?? 0) + run.Memorial.Sum(f => f.Kills), heat = run.HeatLevel;
        var told = BuildEpilogue(g, run, win, run.Mission, best, all, home.Count);
        string news = g.EndHeatUnlocked > 0 ? $"HEAT {g.EndHeatUnlocked} IS OPEN{(g.Act > 1 ? $" IN {Acts.Tag(g.Act)}" : "")}" : "";
        if (!win && Game.SupportAfter(run) is { } help) news += (news.Length > 0 ? "   ·   " : "") + "FIELD SUPPORT for the next run: " + help;
        string sums = string.Join("   ·   ", new[] { win && run.MissionsLost == 0 ? $"{Run.MaxMissions} missions" : $"{Math.Max(0, (win ? Run.MaxMissions : at - 1) - run.MissionsLost)} of {Run.MaxMissions} missions won", $"{all} kills", Sightline.Heat.IsRecruit(heat) ? "RECRUIT" : heat > 0 ? $"HEAT {heat}" : "STANDARD" });
        // what the run was paid and for what, what the bank buys with it, what makes the next one easier
        var last = new List<(string Says, Color Ink)>(); void Say(string says, Color ink) { if (!string.IsNullOrEmpty(says)) last.Add((says, ink)); }
        Say(news, Pal.VipGold); Say(win ? null : g.EarlyHint, Pal.Accent); Say(g.SalvageSays ?? (!win && run.Mission <= 1 ? "no salvage: it comes with every mission won" : null), Pal.VipGold); Say(g.EndReach?.Says, g.EndReach?.Now == true ? Pal.Good : Pal.TxtDim);
        const int btnH = 46; float by = H - 26 - btnH, tail = TextRow(14) + 4 + last.Count * (TextRow(14) + 5);
        if (told is { Count: >= 5 })
            foreach (var ln in new[] { told[run.Memorial.Count > 0 ? 2 : 1], told[4] }) { if (y + TextRow(16) > by - 14 - tail) break; Mid(ln, y, 16, Pal.Txt, 0.9f * lastIn); y += TextRow(16) + 6; }
        _endAir = Util.Clamp(_endAir + (by - 24f - tail - y) / 4f, 0f, 44f);
        float sy = by - 12 - tail;
        Mid(sums, sy, 14, Pal.TxtDim, lastIn); sy += TextRow(14) + 5;
        foreach (var (says, ink) in last) { Mid(says, sy, FitSize(says, 14, 10, W - 80), ink, lastIn); sy += TextRow(14) + 5; }
        EndDoors(g, win, (int)by, PanelAnim("endBtn", 0.3f, 0.85f));
    }

    /// The projector loses its signal: the picture falls into one line, and the line into a point.
    static void SignalLost(float p)
    {
        if (p <= 0f) return;
        int W = Cfg.ScreenW, H = Cfg.ScreenH; float shut = Util.EaseOutQuad(Util.Clamp(p / 0.55f, 0f, 1f)), gap = H * 0.5f * (1f - shut), wide = W * 0.5f * (1f - Util.Clamp((p - 0.55f) / 0.35f, 0f, 1f));
        Raylib.DrawRectangleRec(new(0, 0, W, H * 0.5f - gap), Pal.RGBA(4, 6, 9)); Raylib.DrawRectangleRec(new(0, H * 0.5f + gap, W, H * 0.5f - gap + 1f), Pal.RGBA(4, 6, 9));
        if (wide > 1f) Raylib.DrawRectangleRec(new(W * 0.5f - wide, H * 0.5f - gap - 1f, wide * 2f, shut >= 1f ? 2f : 1.5f), Raylib.Fade(Pal.RGBA(210, 235, 245), 0.85f));
        if (shut < 1f) Raylib.DrawRectangleRec(new(0, H * 0.5f + gap - 0.5f, W, 1.5f), Raylib.Fade(Pal.RGBA(210, 235, 245), 0.85f));
    }
}
