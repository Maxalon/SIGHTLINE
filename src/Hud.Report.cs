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
                if (u.Wound == 0 && s.Contains(" benched -- recovering (") && !s.Contains("(full heal)")) continue;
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

    /// The card's rows, what matters first: the lost, the hurt, what the mission paid, what is new of each soldier, and then in one dim row each what
    /// used to be a row for everybody (bonds, who sits out, who was patched up).
    public static List<string> ReportRows(Run run)
    {
        var rows = new List<string>(); var about = new List<(string who, List<string> what)>();
        var pairs = new List<(string a, string b)>(); var rest = new List<string>(); var takes = new List<string>(); var fit = new List<string>(); var healed = new List<(string who, int hp)>(); bool passed = false;
        foreach (var s in ReportLines(run))
        {
            if (s.Contains(" forged a BOND ") && s.IndexOf(" & ") is > 0 and var amp) { pairs.Add((s[..amp], s[(amp + 3)..s.IndexOf(" forged a BOND ")])); continue; }
            var u = run.Squad.Find(p => s.StartsWith(p.Name + " "));
            string did = u == null ? "" : s[(u.Name.Length + 1)..];
            if (did.StartsWith("rests next mission")) { rest.Add(u.Name + (u.Wound > 0 ? " (wounded)" : "")); passed |= u.Wound == 0; continue; }
            if (did.StartsWith("takes a place in the squad")) { takes.Add(u.Name); continue; }
            if (did.StartsWith("patched up") || did.StartsWith("fully resupplied")) { healed.Add((u.Name, int.Parse(did[(did.IndexOf('(') + 2)..did.IndexOf(" HP)")]))); continue; }
            if (did is "fully recovered from wounds" or "recovered from wounds") { fit.Add(u.Name); continue; }
            if (did == "benched -- recovering (full heal)") continue;       // the bench does that every time
            if (did.StartsWith("benched -- recovering (")) { rows.Add($"{u.Name} is still WOUNDED ({Wounds.InWords(u.Wound)})"); continue; }
            if (u == null || Lost(s) || Hurt(s) || s.Contains(" the place of ")) { rows.Add(s); continue; }
            string what = did.Replace("  (", " ("); if (what.StartsWith("is now")) what = what[3..];
            var own = about.Find(a => a.who == u.Name); if (own.what == null) about.Add(own = (u.Name, new()));
            own.what.Add(what);
        }
        rows = rows.OrderBy(s => s.StartsWith("FIELD CLEARED") ? -1 : Lost(s) ? 0 : Hurt(s) ? 1 : s.StartsWith("BONUS", StringComparison.OrdinalIgnoreCase) || s.StartsWith("Recovered ") ? 2 : 3).ToList();
        if (!rows.Exists(Lost)) rows.Insert(rows.Count > 0 && rows[0].StartsWith("FIELD CLEARED") ? 1 : 0, AllBack);      // first why it ended
        rows.AddRange(about.Select(a => $"{a.who}: {string.Join(", ", a.what.OrderBy(w => w.StartsWith("promoted") || w.Contains("(choose ") ? 0 : 1))}"));
        if (fit.Count > 0) rows.Add($"{Fit}{string.Join(", ", fit)}");
        if (rest.Count + takes.Count > 0)
            rows.Add(Next + string.Join(", ", new[] { rest.Count > 0 ? $"{string.Join(" and ", rest)} rest{(rest.Count == 1 ? "s" : "")}{(passed ? $" ({run.NextDeployCap} go: the unhurt first, then rank, then HP)" : "")}" : null, takes.Count > 0 ? $"{string.Join(" and ", takes)} go{(takes.Count == 1 ? "es" : "")}" : null }.Where(t => t != null)) + " (swap in the barracks)");
        if (pairs.Count > 0) rows.Add($"{Bonds}+{Unit.BondAim} aim side by side: {BondWord(run, pairs)}");
        if (healed.Count > 0) rows.Add($"{Healed}{string.Join(", ", healed.GroupBy(h => h.who).Select(h => $"{h.Key} +{h.Sum(v => v.hp)}"))}");
        return rows;
    }
    const string AllBack = "Nobody was lost", Fit = "FIT AGAIN: ", Next = "NEXT MISSION: ", Bonds = "NEW BONDS, ", Healed = "PATCHED UP, HP: ";
    static bool Folded(string s) => s.StartsWith(Fit) || s.StartsWith(Next) || s.StartsWith(Bonds) || s.StartsWith(Healed);

    /// Every pair, each name written as seldom as it can be: "VEGA with HAWK and KRESS; HAWK with NOX".
    static string BondWord(Run run, List<(string a, string b)> pairs)
    {
        var left = pairs.ToList(); var said = new List<string>();
        while (left.Count > 0)
        {
            string who = left.SelectMany(p => new[] { p.a, p.b }).GroupBy(n => n).OrderByDescending(g => g.Count()).First().Key;
            var with = left.Where(p => p.a == who || p.b == who).Select(p => p.a == who ? p.b : p.a).ToList();
            left.RemoveAll(p => p.a == who || p.b == who);
            said.Add($"{who} with {(with.Count == 1 ? with[0] : string.Join(", ", with.Take(with.Count - 1)) + " and " + with[^1])}");
        }
        return string.Join("; ", said);
    }

    /// How the mission ended, on a card of its own before the shop, the losses first. It grows with what there is to say.
    static void DrawReport(Run run)
    {
        Raylib.DrawRectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH, Raylib.Fade(Pal.RGBA(5, 8, 11), 0.85f));
        const int w = 720, room = 780 - 186;
        var rows = new List<(string s, Color c, int x)>();
        foreach (var s in ReportRows(run))
        {
            Color c = Lost(s) ? Pal.Foe : Hurt(s) ? Pal.Suspect : s.StartsWith("FIELD CLEARED") ? Pal.VipGold : s.StartsWith("BONUS:") || s == AllBack ? Pal.Good : s.StartsWith("Bonus missed") || Folded(s) ? Pal.TxtDim : Pal.Txt;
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
