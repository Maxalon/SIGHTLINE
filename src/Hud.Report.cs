using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// The debrief: how the mission ended, on a card before the shop, and its first lines over the campaign map.
/// The lines are Run.Report's, which is written once; what has changed since is put right here.
public static partial class Hud
{
    public static Rectangle ReportBtn, DebriefBtn;
    static bool Lost(string s) => s.StartsWith("KIA") || s.StartsWith("LOST WITH");
    static bool Hurt(string s) => s.Contains(" WOUNDED ") || s.Contains("recovered from the field");

    /// Run.Report as it is true now: a wound that was treated, a perk that was picked and intel that was spent are no longer news.
    public static List<string> ReportLines(Run run)
    {
        var l = new List<string>();
        int given = run.Report.Count(s => s.EndsWith(Run.BonusSays)) - run.PendingPerks.Count(p => p.Bonus);      // the first ones
        foreach (var line in run.Report)
        {
            if (line.EndsWith(Run.BonusSays) && given-- > 0) continue;
            var u = run.Squad.Find(p => line.StartsWith(p.Name + " ")); string s = line;
            if (u != null)
            {
                if (u.Wound == 0 && s.Contains(" is WOUNDED (")) continue;
                if (s.Contains(" earns a bonus perk (") && !run.PendingPerks.Exists(p => p.Bonus && p.Unit == u)) continue;      // it was given, perhaps to somebody else
                if (u.Benched ? s.EndsWith(" takes a place in the squad") : s.Contains(" rests next mission")) continue;
                if (u.Wound == 0 && s.Contains("gravely wounded (")) s = s[..s.IndexOf(" (")] + ", treated since";
                if (u.Wound == 0) s = s.Replace(" (wounded)", "");
                if (!run.PendingPerks.Exists(p => p.Unit == u)) s = s.Replace("  (choose a perk)", "");
                if (!run.PendingSpecs.Exists(p => p.Unit == u)) { if (s.Contains("(choose a fork)") || s.Contains("(choose one)")) continue; }
            }
            if (s.StartsWith("Recovered ") && s.IndexOf("  (total ") is > 0 and var at && s != $"{s[..at]}  (total {run.Intel})") s = s[..at];
            l.Add(s);
        }
        return l;
    }

    /// The card's rows: everything that concerns the squad as a whole, and all the good news of one soldier in one sentence.
    public static List<string> ReportRows(Run run)
    {
        var rows = new List<string>(); var about = new List<(string who, List<string> what)>();
        foreach (var s in ReportLines(run))
        {
            var u = Lost(s) || Hurt(s) || s.Contains(" rests next mission") || s.Contains(" the squad") || s.Contains(" the place of ") ? null : run.Squad.Find(p => s.StartsWith(p.Name + " ") && !s.StartsWith(p.Name + " & "));
            if (u == null) { rows.Add(s); continue; }
            string what = s[(u.Name.Length + 1)..].Replace("  (", " ("); if (what.StartsWith("is now")) what = what[3..];
            var own = about.Find(a => a.who == u.Name); if (own.what == null) about.Add(own = (u.Name, new()));
            own.what.Add(what);
        }
        rows = rows.OrderBy(s => Lost(s) ? 0 : Hurt(s) ? 1 : s.StartsWith("FIELD CLEARED") || s.StartsWith("BONUS", StringComparison.OrdinalIgnoreCase) ? 2 : 3).ToList();
        if (!rows.Exists(Lost)) rows.Insert(0, "Nobody was lost");
        rows.AddRange(about.Select(a => $"{a.who}: {string.Join(", ", a.what)}"));
        return rows;
    }

    /// How the mission ended, on a card of its own before the shop, the losses first. It grows with what there is to say.
    static void DrawReport(Run run)
    {
        Raylib.DrawRectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH, Raylib.Fade(Pal.RGBA(5, 8, 11), 0.85f));
        const int w = 720, room = 780 - 186;
        var rows = new List<(string s, Color c, int x)>();
        foreach (var s in ReportRows(run))
        {
            Color c = Lost(s) ? Pal.Foe : Hurt(s) ? Pal.Suspect : s.StartsWith("BONUS:") || s == "Nobody was lost" ? Pal.Good : s.StartsWith("Bonus missed") ? Pal.TxtDim : Pal.Txt;
            int n = 0; foreach (var t in WrapText(s.StartsWith("KIA  ") ? "KILLED: " + s[5..] : s, 14, w - 96)) rows.Add((t, c, n++ == 0 ? 36 : 56));
        }
        int rowH = Math.Clamp(room / Math.Max(1, rows.Count), 17, TextRow(20)), most = room / rowH;
        if (rows.Count > most) { int more = rows.Count - most + 1; rows.RemoveRange(most - 1, more); rows.Add(($"and {more} more", Pal.TxtDim, 36)); }
        int h = 104 + rows.Count * rowH + 82, x = Cfg.ScreenW / 2 - w / 2, y = Cfg.ScreenH / 2 - h / 2;
        var card = new Rectangle(x, y, w, h); Color ink = run.LastFailed ? Pal.Foe : Pal.Good;
        Raylib.DrawRectangleRounded(card, 0.04f, 8, Pal.Panel);
        Raylib.DrawRectangleLinesEx(card, 1.5f, Pal.PanelBd);
        string title = $"MISSION {run.Mission} {(run.LastFailed ? "FAILED" : "COMPLETE")}";
        Cfg.TitleText(title, new Vector2(x + w / 2 - (int)Cfg.TitleMeasure(title, 38, 1f).X / 2, y + 26), 38, 1f, ink);
        int ry = y + 88;
        foreach (var (s, c, dx) in rows) { Cfg.Text(s, new Vector2(x + dx, ry), 14, 1f, c); ry += rowH; }
        ReportBtn = new Rectangle(Cfg.ScreenW / 2 - 110, y + h - 64, 220, 44);
        DrawOverlayButton(ReportBtn, "CONTINUE", Pal.Friend, "Enter");
    }
}
