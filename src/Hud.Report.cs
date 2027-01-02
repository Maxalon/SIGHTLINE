using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// The debrief: how the mission ended, on a card before the shop; the barracks has a button that brings it back.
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

    /// One soldier's news. Each piece has the word that stands on the card and what the word means, which the pointer brings up.
    public sealed class ManNews
    {
        public Unit U; public string Name, Nick, Rank, Joins; public bool Raw;       // Raw: only shop and bench talk, which is no row of its own
        public readonly List<(string word, string means, char kind)> New = new();     // kind: a ability, i item, t trait, s scar, x anything else
        public readonly List<string> Lines = new();                                    // the lines of Run.Report it was made of, for the list in the barracks
        public int Healed;
    }
    /// What Run.Report says, sorted by what it is. Both the card and the list in the barracks are made of this, so neither can know something the other does not.
    public sealed class Debrief
    {
        public string Why; public readonly List<string> Lost = new(), Hurt = new(), Pay = new(), Rest = new(), Takes = new(), Fit = new(), Other = new();
        public readonly List<(string who, string how, string gear)> Dead = new(); public readonly List<Unit> Down = new(), Wounded = new(); public readonly List<string> Mended = new();
        public readonly List<ManNews> Men = new(); public readonly List<(string a, string b)> Bonds = new(); public bool Passed; public string Short, Gift;
    }

    static readonly string[] BonusHeads = { "BONUS: ", "Bonus missed: ", "Recovered " };
    public static Debrief ReadReport(Run run)
    {
        var d = new Debrief(); var gear = new Dictionary<string, string>();
        foreach (var s in ReportLines(run))
        {
            if (Game.EndHeads.Any(h => s.StartsWith(h)) || run.LastFailed && s.Contains(": no pay, no XP")) { d.Why ??= s; continue; }
            if (Lost(s))
            {
                d.Lost.Add(s);
                if (s.StartsWith("LOST WITH ")) { int c = s.IndexOf(':'); if (c > 0) gear[s[10..c]] = s[(c + 1)..].Trim(); }
                else { string who = s[3..].Trim(); int at = who.IndexOf("  ("); d.Dead.Add((at < 0 ? who : who[..at], at < 0 ? null : who[(at + 3)..].TrimEnd(')'), null)); }
                continue;
            }
            if (BonusHeads.Any(h => s.StartsWith(h))) { d.Pay.Add(s); continue; }
            if (s.Contains(" forged a BOND ") && s.IndexOf(" & ") is > 0 and var amp) { d.Bonds.Add((s[..amp], s[(amp + 3)..s.IndexOf(" forged a BOND ")])); continue; }
            if (s.StartsWith(Run.GiftHead)) { d.Gift = s; continue; }
            if (s.StartsWith("Roster understrength") || s.StartsWith("No reinforcements")) { d.Short = s; d.Other.Add(s); continue; }
            var u = run.Squad.Find(p => s.StartsWith(p.Name + " "));
            if (u == null) { d.Other.Add(s); continue; }
            string did = s[(u.Name.Length + 1)..];
            if (did.StartsWith("rests next mission")) { d.Rest.Add(u.Name + (u.Wound > 0 ? " (wounded)" : "")); d.Passed |= u.Wound == 0; continue; }
            if (did.StartsWith("takes a place in the squad")) { d.Takes.Add(u.Name); continue; }
            if (did is "fully recovered from wounds" or "recovered from wounds") { d.Fit.Add(u.Name); continue; }
            if (did == "benched -- recovering (full heal)") continue;       // the bench does that every time
            if (did.StartsWith("benched -- recovering (")) { d.Hurt.Add($"{u.Name} is still WOUNDED ({Wounds.InWords(u.Wound)})"); d.Wounded.Add(u); continue; }
            if (Hurt(s))
            {
                d.Hurt.Add(s);
                if (u.Wound == 0) d.Mended.Add(u.Name); else if (did.Contains("went down") || did.Contains("recovered from the field")) d.Down.Add(u); else d.Wounded.Add(u);
                continue;
            }
            if (did.StartsWith("takes the place of ")) { d.Other.Add(s); continue; }
            var m = d.Men.Find(a => a.U == u); if (m == null) d.Men.Add(m = new ManNews { U = u, Name = u.Name });
            if (did.StartsWith("patched up") || did.StartsWith("fully resupplied")) { m.Healed += int.Parse(did[(did.IndexOf('(') + 2)..did.IndexOf(" HP)")]); continue; }
            Tell(m, did);
        }
        for (int i = 0; i < d.Dead.Count; i++) if (gear.TryGetValue(d.Dead[i].who.Split(' ')[0], out var worn)) d.Dead[i] = (d.Dead[i].who, d.Dead[i].how, worn);
        d.Wounded.AddRange(run.Squad.Where(u => u.Alive && u.Wound > 0 && !d.Wounded.Contains(u) && !d.Down.Contains(u)));      // went in wounded and came back so
        return d;
    }

    static string Names(IEnumerable<Unit> who) => who.Select(u => u.Name).ToList() is { Count: > 1 } l ? string.Join(", ", l.Take(l.Count - 1)) + " and " + l[^1] : who.First().Name;
    static string Means(string name) => Upgrades.All.FirstOrDefault(r => r.Name == name)?.Text;
    static void Tell(ManNews m, string did)
    {
        m.Lines.Add(did); int at = did.IndexOf("  ("); string paren = at > 0 ? did[(at + 3)..] : "", head = at > 0 ? did[..at] : did; if (paren.EndsWith(')')) paren = paren[..^1];
        void Add(string word, string means, char kind) { if (!m.New.Exists(n => n.word == word)) m.New.Add((word, means, kind)); }
        if (head.StartsWith("promoted to "))
        {
            m.Rank = head[12..];
            foreach (var part in paren.Split(")  ("))
                if (part.StartsWith("learned ")) { string name = part[8..].Split(',')[0]; Add(name, name == m.U.AbilityName ? $"{m.U.AbilityDesc}. Button [5]" : part.IndexOf(", one a mission: ") is > 0 and var c ? "Once a mission: " + part[(c + 17)..] : Means(name), 'a'); }
                else if (part.StartsWith("now carries ")) { string name = part[12..].Replace(" [6]", ""); Add(name, (Means(name) is { } t ? t + ". " : "") + "Button [6]", 'i'); }
                else if (part != "" && !part.StartsWith("choose a ")) Add(part, "with the rank", 'x');
        }
        else if (head.StartsWith("is now known as ")) m.Nick = head[16..].Trim('"');
        else if (head.StartsWith("earned ")) Add(head[7..], Enum.GetValues<Trait>().Where(t => TraitDef.Name(t) == head[7..]).Select(TraitDef.Desc).FirstOrDefault() is { } does ? $"{does}. For {paren}" : paren, 't');
        else if (head.StartsWith("bears a scar: ")) Add(head[14..], paren, 's');
        else if (head is "joins the roster" or "conscripted" or "drafted to fill the ranks") m.Joins = paren.Split(',')[0];
        else if (head.StartsWith("can SPECIALIZE") || head.StartsWith("can learn a SECOND") || head.StartsWith("earns a bonus perk")) { }      // the choices are counted from what is still open
        else if (head.StartsWith("gains ")) Add(head[6..], Means(head[6..]), 'a');
        else if (head.StartsWith("learned ")) Add(head[8..], Means(head[8..]), 'a');
        else if (head.StartsWith("specializes -> ")) Add(head[15..], Means(head[15..]), 'a');
        else if (head.Contains(" SPECIALIST") || head.Contains(" MASTER")) Add(head.Replace("is now a ", "").Replace("is now ", ""), paren == "" ? null : paren, 'a');
        else Add(head, paren == "" ? null : paren, 'x');
    }

    /// How many picks somebody has open.
    static int Open(Run run, Unit u) => run.PendingPerks.Count(o => o.Unit == u && !(o.Bonus && Run.BonusPerkPick)) + run.PendingSpecs.Count(o => o.Unit == u);

    /// All of it as plain lines, what matters first. No screen shows them any more; the self-tests read the report in this form.
    public static List<string> ReportRows(Run run)
    {
        var d = ReadReport(run); var rows = new List<string>();
        if (d.Why != null) rows.Add(d.Why);
        if (d.Lost.Count == 0) rows.Add(AllBack);
        rows.AddRange(d.Lost); rows.AddRange(d.Hurt); rows.AddRange(d.Pay); if (d.Gift != null) rows.Add(d.Gift); rows.AddRange(d.Other);
        foreach (var m in d.Men.Where(m => m.Lines.Count > 0)) rows.Add($"{m.Name}: {string.Join(", ", m.Lines.Select(w => w.Replace("  (", " (")).Select(w => w.StartsWith("is now") ? w[3..] : w).OrderBy(w => w.StartsWith("promoted") || w.Contains("(choose ") ? 0 : 1))}");
        if (d.Fit.Count > 0) rows.Add($"{Fit}{string.Join(", ", d.Fit)}");
        if (NextGo(run, d) is { } go) rows.Add($"{Next}{go} (swap in the barracks)");
        if (d.Bonds.Count > 0) rows.Add($"{NewBonds}+{Unit.BondAim} aim side by side: {BondWord(run, d.Bonds)}");
        if (d.Men.Where(m => m.Healed > 0).ToList() is { Count: > 0 } healed) rows.Add($"{Healed}{string.Join(", ", healed.Select(m => $"{m.Name} +{m.Healed}"))}");
        return rows;
    }
    static string NextGo(Run run, Debrief d) => d.Rest.Count + d.Takes.Count == 0 ? null : string.Join(", ", new[] {
        d.Rest.Count > 0 ? $"{string.Join(" and ", d.Rest)} rest{(d.Rest.Count == 1 ? "s" : "")}{(d.Passed ? $" ({run.NextDeployCap} go: the unhurt first, then rank, then HP)" : "")}" : null,
        d.Takes.Count > 0 ? $"{string.Join(" and ", d.Takes)} come{(d.Takes.Count == 1 ? "s" : "")} along" : null }.Where(t => t != null));
    const string AllBack = "Nobody was lost", Fit = "FIT AGAIN: ", Next = "NEXT MISSION: ", NewBonds = "NEW BONDS, ", Healed = "PATCHED UP, HP: ";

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

    /// The picture of the card, for the pointer and for REPORTTEST: the rows of the soldiers, everything written on it, and how high it came out.
    public static readonly List<(Rectangle r, ManNews m)> ReportMen = new(); public static readonly List<string> ReportSaid = new(); public static float ReportH; public static int ReportCuts;

    /// How the mission ended, on a card of its own before the shop. In the order a player asks: why it is over, what it cost, what it brought, what there is to
    /// choose, and then a row for each soldier with news. A word is on the card, what it means comes up under the pointer.
    public static void DrawReport(Run run)
    {
        Raylib.DrawRectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH, Raylib.Fade(Pal.RGBA(5, 8, 11), 0.85f));
        const int w = 880; var d = ReadReport(run); int x = Cfg.ScreenW / 2 - w / 2, tight = 0;
        while (tight < 3 && ReportBody(run, d, x, 0, w, tight, false) > Cfg.ScreenH - 24) tight++;
        float h = ReportBody(run, d, x, 0, w, tight, false); int y = (int)(Cfg.ScreenH / 2 - h / 2);
        ReportH = h; ReportCuts = tight; ReportMen.Clear(); ReportSaid.Clear();
        var card = new Rectangle(x, y, w, h);
        Raylib.DrawRectangleRounded(card, 0.04f, 8, Pal.Panel);
        Raylib.DrawRectangleLinesEx(card, 1.5f, Pal.PanelBd);
        ReportBody(run, d, x, y, w, tight, true);
        ReportBtn = new Rectangle(Cfg.ScreenW / 2 - 110, y + h - 60, 220, 44);
        DrawOverlayButton(ReportBtn, "CONTINUE", Pal.Friend, "Enter");
        var at = Mouse();
        foreach (var (r, m) in ReportMen) if (Raylib.CheckCollisionPointRec(at, r) && ManCard(run, m) is { Length: > 0 } says) { DrawHoverCard(m.Name + (m.U.RankName is { } rank ? $", {rank}" : ""), says, r.X + 150, r.Y + r.Height + 4, Pal.Accent, 460); break; }
    }

    /// Everything that is new of one soldier, in full.
    public static string ManCard(Run run, ManNews m)
    {
        var l = m.New.Select(n => n.means == null ? n.word : $"{(n.kind == 's' ? "Scar " : "")}{n.word}: {n.means}{(".!)".Contains(n.means[^1]) ? "" : ".")}").ToList();
        if (m.Joins != null) l.Insert(0, $"New in the squad: {m.Joins}, {m.U.Xp} XP.");
        if (Open(run, m.U) is > 0 and var n) l.Add($"{n} to choose, after the shop.");
        if (m.Healed > 0) l.Add($"Patched up: +{m.Healed} HP, now {m.U.Hp}/{m.U.MaxHp}.");
        return string.Join("\n", l);
    }

    /// Measures and draws in the same steps, so the two cannot differ. `tight`: 1 puts a soldier's news on one line, 2 closes the gaps, 3 leaves the bonds to the barracks.
    static float ReportBody(Run run, Debrief d, int x, int y0, int w, int tight, bool draw)
    {
        float k = MathF.Max(1f, Cfg.UiScale), y = y0 + 20; int gap = tight < 2 ? 14 : 7, left = x + 34, right = x + w - 34, lab = new[] { "KILLED", "WOUNDED", "EARNED", "TO CHOOSE", "SQUAD" }.Max(s => (int)Cfg.Measure(s, 12, 1f).X) + 20, col = left + lab, wide = right - col;
        void Say(string s, float sx, float sy, int fs, Color c) { if (!draw) return; ReportSaid.Add(s); Cfg.Text(s, new Vector2((int)sx, (int)sy), fs, 1f, c); }
        void Label(string s, Color c, float dy) => Say(s, left, y + dy, 12, c);
        void Lines(string s, int fs, Color c, int pitch) { foreach (var t in WrapText(s, fs, wide)) { Say(t, col, y, fs, c); y += pitch * k; } }
        void Rule() { y += gap * 0.5f; if (draw) Raylib.DrawRectangle(left, (int)y, right - left, 1, Raylib.Fade(Pal.PanelBd, 0.8f)); y += gap * 0.5f + 1; }

        // ── why it is over ──
        string title = $"MISSION {run.Mission} {(run.LastFailed ? "FAILED" : "COMPLETE")}"; var ink = run.LastFailed ? Pal.Foe : Pal.Good;
        if (draw) { ReportSaid.Add(title); Cfg.TitleText(title, new Vector2(x + w / 2 - (int)Cfg.TitleMeasure(title, 38, 1f).X / 2, y), 38, 1f, ink); }
        y += Cfg.TitleMeasure(title, 38, 1f).Y + 6;
        if (d.Why is { } why)
        {
            int c = why.IndexOf(": "); string head = c > 0 ? why[..c] : null, rest = head == null ? why : char.ToUpperInvariant(why[c + 2]) + why[(c + 3)..];
            foreach (var t in WrapText((head == null ? "" : head + ". ") + rest + (rest.EndsWith('.') ? "" : "."), 15, w - 100)) { Say(t, x + w / 2 - Cfg.Measure(t, 15, 1f).X / 2, y, 15, run.LastFailed ? Pal.Foe : Pal.Txt); y += 20 * k; }
        }
        Rule();

        // ── what it cost ──
        if (d.Dead.Count == 0 && !(run.Report.Count > 0 && run.Report[0].StartsWith("EVENT")))
        {
            string all = d.Down.Count + d.Wounded.Count + d.Mended.Count == 0 ? "NOBODY WAS KILLED, NOBODY IS WOUNDED" : "NOBODY WAS KILLED";
            if (draw) { ReportSaid.Add(all); Cfg.TitleText(all, new Vector2(col, y), 20, 1f, Pal.Good); }
            y += Cfg.TitleMeasure(all, 20, 1f).Y + 4;
        }
        else if (d.Dead.Count > 0)
        {
            Label("KILLED", Pal.Foe, 7 * k);
            foreach (var (who, how, gear) in d.Dead)
            {
                var was = run.Memorial.FindLast(f => f.Name == who); float gx = was.Name == null ? 0 : 30;      // the glyph they wore, and what they had been
                if (draw) { ReportSaid.Add(who); Cfg.TitleText(who, new Vector2(col + gx, y), 24, 1f, Pal.Foe); if (gx > 0) Renderer.DrawCodexGlyph(was.Cls, new Vector2(col + 11, y + Cfg.TitleMeasure(who, 24, 1f).Y * 0.5f), Raylib.Fade(Pal.Foe, 0.85f), 1f); }
                float nx = col + gx + Cfg.TitleMeasure(who, 24, 1f).X + 16; string say = string.Join(". ", new[] { was.Name == null ? null : FallenLine(run, was)[..^1], how == null ? null : char.ToUpperInvariant(how[0]) + how[1..], gear == null ? null : "Lost with them: " + gear }.Where(t => t != null));
                var rows = say == "" ? new() : WrapText(say, 13, (int)(right - nx)); float ty = y + (rows.Count > 1 ? 0 : 7 * k);
                foreach (var t in rows) { Say(t, nx, ty, 13, Pal.Txt); ty += 16 * k; }
                y += MathF.Max(Cfg.TitleMeasure(who, 24, 1f).Y + 2, rows.Count * 16 * k + 4);
            }
        }
        if (d.Down.Count + d.Wounded.Count > 0)
        {
            y += tight < 2 ? 4 : 0; Label("WOUNDED", Pal.Suspect, 3 * k); var all = d.Down.Concat(d.Wounded).Distinct().ToList();
            foreach (var g in all.GroupBy(u => Wounds.Stay ? Wounds.RestsNeeded(u.Wound) : u.Wound).OrderByDescending(g => g.Key))
                Lines($"{(g.All(d.Down.Contains) ? Names(g) + " went down" : string.Join(", ", g.Select(u => u.Name + (d.Down.Contains(u) ? " (went down)" : ""))))}: {g.Key} mission{(g.Key == 1 ? "" : "s")}{(Wounds.Stay ? " of rest" : "")}", 16, Pal.Suspect, 21);
            Lines($"Until then {Wounds.Effect(all[0])}. {(Wounds.Stay ? "Resting takes a place in the squad, treatment in the shop takes intel." : "")}", 12, Pal.TxtDim, 16);
        }
        if (d.Mended.Count > 0) Lines("Treated since: " + string.Join(", ", d.Mended), 13, Pal.TxtDim, 17);

        // ── who is new: another gun for the next mission, and it stood in one of the rows at the bottom. Under the dead: they come first ──
        var came = d.Men.Where(m => m.Joins != null).ToList();
        if (came.Count > 0)
        {
            Rule(); string s = $"{string.Join(" AND ", came.Select(m => $"{m.U.Name}, {m.Joins},"))} {(came.Count == 1 ? "JOINS" : "JOIN")} THE SQUAD: {run.Squad.Count} SOLDIERS, {run.NextDeployCap} CAN GO";
            int fs = FitSize(s, 16, 11, w - 80); Say(s, x + w / 2 - Cfg.Measure(s, fs, 1f).X / 2, y + 2, fs, Pal.VipGold); y += 24 * k;
        }

        // ── what it brought ──
        if (d.Pay.Count > 0)
        {
            Rule(); int sum = 0; var parts = new List<string>(); string missed = null, total = null;
            foreach (var s in d.Pay)
            {
                if (s.StartsWith("Bonus missed: ")) { missed = $"Missed: the bonus for {s[14..]}"; continue; }
                var num = System.Text.RegularExpressions.Regex.Match(s, s.StartsWith("BONUS") ? @"\(\+(\d+) intel\)" : @"^Recovered (\d+)"); int n = num.Success ? int.Parse(num.Groups[1].Value) : 0; sum += n;
                if (s.StartsWith("BONUS")) parts.Add($"{n} for the bonus {s[7..].Split(" cleared  (")[0]}");
                else
                {
                    var notes = System.Text.RegularExpressions.Regex.Matches(s, @"\(([+-]\d+) ([^)]+)\)").Select(m => $"{m.Groups[1].Value} {m.Groups[2].Value}").ToList();
                    parts.Insert(0, $"{n} for the mission{(notes.Count > 0 ? $" ({string.Join(", ", notes)} counted in)" : "")}");
                    if (s.IndexOf("(total ") is > 0 and var t) total = $"You have {s[(t + 7)..].TrimEnd(')')} to spend in the shop.";
                }
            }
            Label("EARNED", Pal.Good, 4 * k); string big = $"+{sum} INTEL"; if (draw) { ReportSaid.Add(big); Cfg.TitleText(big, new Vector2(col, y), 20, 1f, Pal.Good); }
            float px = col + Cfg.TitleMeasure(big, 20, 1f).X + 16, py = y + 4 * k; string say = (parts.Count > 1 || parts.Any(p => p.Contains('(')) ? string.Join(", ", parts) + ". " : "") + total + (missed == null ? "" : $" {missed}.");
            foreach (var t in WrapText(say.Trim(), 13, (int)(right - px))) { Say(t, px, py, 13, Pal.Txt); py += 17 * k; }
            y = MathF.Max(y + Cfg.TitleMeasure(big, 20, 1f).Y, py) + 2;
        }

        if (d.Gift is { } gift) Lines(gift + ".", 15, Pal.Good, 20);

        // ── what there is to choose ──
        int bonus = run.PendingPerks.Count(p => p.Bonus && Run.BonusPerkPick), promos = run.PendingPerks.Count + run.PendingSpecs.Count - bonus;
        var choose = new[] { promos > 0 ? $"{promos} promotion{(promos == 1 ? "" : "s")}" : null, bonus > 0 ? bonus == 1 ? "a bonus perk for anybody" : $"{bonus} bonus perks for anybody" : null, run.BoonOffer.Count > 0 ? "a doctrine for the whole squad" : null }.Where(t => t != null).ToList();
        if (choose.Count > 0)
        {
            Rule(); Label("TO CHOOSE", Pal.VipGold, 3 * k); string list = choose.Count == 1 ? choose[0] : string.Join(", ", choose.Take(choose.Count - 1)) + " and " + choose[^1];
            Lines(char.ToUpperInvariant(list[0]) + list[1..] + ", after the shop.", 15, Pal.VipGold, 20);
        }

        // ── the soldiers ──
        var men = d.Men.Where(m => m.Rank != null || m.Joins != null || m.Nick != null || m.New.Count > 0 || Open(run, m.U) > 0).OrderBy(m => run.Squad.IndexOf(m.U)).ToList();
        if (men.Count > 0)
        {
            Rule(); Label("SQUAD", Pal.TxtDim, 2 * k);
            string NickOf(ManNews m) => m.Nick == null ? "" : $"\"{m.Nick}\""; string RankOf(ManNews m) => m.Rank ?? "";
            string PickOf(ManNews m) => Open(run, m.U) is > 0 and var n ? $"{n} TO CHOOSE" : "";
            float nameW = men.Max(m => Cfg.Measure(m.Name, 15, 1f).X + (m.Nick == null ? 0 : 8 + Cfg.Measure(NickOf(m), 12, 1f).X)) + 18, rankW = men.Max(m => Cfg.Measure(RankOf(m), 13, 1f).X) + 18, pickW = men.Max(m => Cfg.Measure(PickOf(m), 12, 1f).X) + 10;
            float nx = col + nameW + rankW, room = right - pickW - nx;
            foreach (var m in men)
            {
                float top = y; Say(m.Name, col, y, 15, Pal.Txt); if (m.Nick != null) Say(NickOf(m), col + Cfg.Measure(m.Name, 15, 1f).X + 8, y + 2 * k, 12, Pal.VipGold);
                Say(RankOf(m), col + nameW, y + 1 * k, 13, Pal.Good); Say(PickOf(m), right - Cfg.Measure(PickOf(m), 12, 1f).X, y + 2 * k, 12, Pal.VipGold);
                float px = nx; int line = 0, over = 0;
                foreach (var (word, c) in (m.Joins == null ? Array.Empty<(string, Color)>() : new[] { ($"NEW, {m.Joins}", Pal.Friend) }).Concat(m.New.Select(n => (n.kind == 's' ? $"scar {n.word}" : n.word, n.kind switch { 'a' => Pal.Txt, 'i' => Pal.Txt, 't' => Pal.Good, 's' => Pal.Suspect, _ => Pal.TxtDim }))))
                {
                    string s = OneLine(word, 13, (int)room); float ww = Cfg.Measure(s, 13, 1f).X;
                    if (px > nx && px + ww > nx + room - (tight > 0 ? 34 * k : 0)) { if (tight > 0) { over++; continue; } line++; px = nx; }
                    if (over > 0) { over++; continue; }
                    Say(s, px, y + 1 * k + line * 18 * k, 13, c); px += ww + 16;
                }
                if (over > 0) Say($"+{over}", px, y + 1 * k, 13, Pal.TxtDim);
                y += (line + 1) * 18 * k + (tight < 2 ? 5 : 2);
                if (draw) ReportMen.Add((new Rectangle(col - 6, top - 2, right - col + 12, y - top), m));
            }
            Say("Point at a soldier to read what the words mean.", col, y, 12, Pal.TxtDim); y += 16 * k;
        }

        // ── the small print ──
        var small = new List<string>();
        if (d.Fit.Count > 0) small.Add($"Fit again: {string.Join(", ", d.Fit)}.");
        if (NextGo(run, d) is { } go) small.Add($"Next mission: {go}. You can swap them in the barracks.");
        if (d.Bonds.Count > 0 && tight < 3) small.Add($"New bonds, +{Unit.BondAim} aim side by side: {BondWord(run, d.Bonds)}.");
        small.AddRange(d.Other.Select(s => s.StartsWith("Roster understrength") ? $"The squad is {run.Squad.Count} of {Run.RosterMax}: {(Run.RecruitsPerBarracks == 1 ? "one recruit" : $"{Run.RecruitsPerBarracks} recruits")} at most joins after a mission." : s).Where(s => !s.EndsWith(Run.BonusSays)));
        if (small.Count > 0) { Rule(); foreach (var s in small) Lines(s, 12, Pal.TxtDim, 16); }
        return y + 10 + 60 - y0;
    }
}
