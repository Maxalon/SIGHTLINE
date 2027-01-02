using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

// The PROMOTIONS screen (Game.Promotions.cs): the squad in a row, one soldier's file, their choices, and the cards of the one on the table.
// The frame is as high as the most this visit has to say, so nothing moves from one soldier to the next.
public static partial class Hud
{
    public static readonly List<(Rectangle r, int who)> PromoChips = new(), PromoWhoBtns = new();
    public static readonly List<(Rectangle r, Run.Choice c)> PromoTabs = new();
    public static readonly List<Rectangle> PromoCards = new();
    public static Rectangle PromoTagBtn, PromoGoBtn, PromoRestBtn;
    /// A new visit: what was drawn for the one before it, maybe with a bigger squad, takes no click.
    public static void ForgetPromotions() { PromoChips.Clear(); PromoTabs.Clear(); PromoWhoBtns.Clear(); PromoCards.Clear(); PromoTagBtn = PromoGoBtn = PromoRestBtn = default; }

    const int PromoW = 1000, PromoGap = 20, PromoChipH = 50, PromoFile = 118, PromoTabH = 32, PromoFoot = 48;
    const int PromoCardsAt = 88 + PromoChipH + 10 + PromoFile + 10 + PromoTabH, PromoPerkW = (PromoW - 40 - 2 * PromoGap) / 3;
    static (float scale, int h) _promoCardH;
    /// The longest card there is, all it says under all it does.
    public static int PromoCardH
    {
        get
        {
            if (_promoCardH.scale != Cfg.UiScale) _promoCardH = (Cfg.UiScale, Math.Max(PerkDef.All.Max(p => PerkCardNeeds(p, null, null, PromoPerkW, true)), Upgrades.All.Where(r => r.Kind is UpKind.Verb or UpKind.Spec).Max(r => SpecCardNeeds(r))));
            return _promoCardH.h;
        }
    }
    /// The longest of this visit's cards. A card that is dealt again later may stretch the frame; nothing makes it shrink.
    static int PromoCardsH(Promotions p)
    {
        if (p.CardsH.scale != Cfg.UiScale) p.CardsH = (Cfg.UiScale, 140);
        foreach (var c in p.All) foreach (var id in c.Cards)
            p.CardsH.h = Math.Max(p.CardsH.h, c.Spec != null ? SpecCardNeeds(Upgrades.Of(id), p.Seen.Squad[c.Who]) : PerkCardNeeds((Perk)(id - UpIds.PerkBase), null, null, PromoPerkW, true));
        foreach (var id in p.Elsewhere) p.CardsH.h = Math.Max(p.CardsH.h, PerkCardNeeds((Perk)(id - UpIds.PerkBase), null, null, PromoPerkW, true));
        return p.CardsH.h = Math.Min(p.CardsH.h, PromoCardH);
    }
    /// Between the choices and the cards: a word about this choice, or who the bonus perk is for.
    static int PromoBand(bool bonus) => bonus ? 70 : 46;
    public static int PromoHeight(bool bonus) => PromoHeight(bonus, PromoCardH);
    static int PromoHeight(bool bonus, int cards) => PromoCardsAt + PromoBand(bonus) + cards + 8 + PromoFoot + 46 + 14;

    static void DrawPromotions(Game g, Promotions p)
    {
        PromoChips.Clear(); PromoTabs.Clear(); PromoWhoBtns.Clear(); PromoCards.Clear();
        Raylib.DrawRectangle(0, 0, Cfg.ScreenW, Cfg.ScreenH, Raylib.Fade(Pal.RGBA(5, 8, 11), 0.88f));
        int w = PromoW, ch = PromoCardsH(p), h = PromoHeight(p.AnyBonus, ch), x = Cfg.ScreenW / 2 - w / 2, y = Cfg.ScreenH / 2 - h / 2, cx = x + w / 2;
        y -= (int)((1f - Util.EaseOutQuad(PanelAnim("promotions", 0.15f))) * 16f);
        var card = new Rectangle(x, y, w, h); var mouse = Mouse(); bool Hot(Rectangle r) => Raylib.CheckCollisionPointRec(mouse, r);
        Raylib.DrawRectangleRounded(card, 0.03f, 8, Pal.Panel);
        Raylib.DrawRectangleLinesEx(card, 1.5f, Pal.PanelBd);

        string title = p.All.All(c => c.Bonus) ? "FIELD TRAINING" : p.Relief ? "THE EMERGENCY SQUAD" : "PROMOTIONS";
        Cfg.TitleText(title, new Vector2(cx - (int)Cfg.TitleMeasure(title, 34, 1f).X / 2, y + 16), 34, 1f, Pal.Accent);
        string sub = p.Relief && p.Open == 0 ? (p.Says == null ? "What the recruits have learned stands here already." : p.Says + ".") + " The mission starts again, and there is no squad after this one. Change what you like, then they go in." : $"{p.All.Count - p.Open} of {p.All.Count} chosen.  You can change every choice until you take {(p.All.Count == 1 ? "it" : "them all")}.";
        int subFs = FitSize(sub, 14, 10, w - 40); Cfg.Text(sub, new Vector2(cx - (int)Cfg.Measure(sub, subFs, 1f).X / 2, y + 60), subFs, 1f, p.Relief && p.Open == 0 ? Pal.Txt : Pal.TxtDim);

        // ── the squad ──
        var squad = p.Seen.Squad; int n = squad.Count, cw = Math.Min(188, (w - 40 - 8 * (n - 1)) / n), rx = cx - (cw * n + 8 * (n - 1)) / 2, ry = y + 88;
        for (int i = 0; i < n; i++)
        {
            var u = squad[i]; var r = new Rectangle(rx + i * (cw + 8), ry, cw, PromoChipH); PromoChips.Add((r, i));
            int all = p.Of(i).Count(), open = p.Of(i).Count(c => c.Taken == UpId.None); bool here = i == p.Who, hot = Hot(r);
            Color ink = open > 0 ? Pal.VipGold : all > 0 ? Pal.Good : Pal.TxtDim;
            Raylib.DrawRectangleRounded(r, 0.14f, 6, here ? Pal.RGBA(26, 38, 52) : hot ? Pal.RGBA(24, 34, 46) : Pal.RGBA(14, 20, 28));
            Raylib.DrawRectangleLinesEx(r, here ? 2f : 1.2f, here ? Pal.Accent : hot ? Pal.Friend : Pal.PanelBd);
            Renderer.DrawCodexGlyph(u.Cls, new Vector2(r.X + 20, r.Y + 25), all > 0 ? Pal.Friend : Raylib.Fade(Pal.Friend, 0.45f), 0.85f);
            Cfg.Text(Clip(u.Name, 14, cw - 44), new Vector2(r.X + 38, r.Y + 8), 14, 1f, all > 0 || here ? Pal.Txt : Pal.TxtDim);
            PromoMark(new Vector2(r.X + 45, r.Y + 35), open, all, ink);
            Cfg.Text(Clip(open > 1 ? $"{open} OPEN" : open == 1 ? "OPEN" : all > 0 ? "DONE" : "NOTHING", 12, cw - 62), new Vector2(r.X + 56, r.Y + 28), 12, 1f, ink);
        }

        // ── the soldier ──
        var who = p.Soldier; int fy = ry + PromoChipH + 10; var file = new Rectangle(x + 20, fy, w - 40, PromoFile);
        Raylib.DrawRectangleRounded(file, 0.07f, 6, Pal.RGBA(13, 19, 27));
        Raylib.DrawRectangleLinesEx(file, 1f, Pal.PanelBd);
        PromoTagBtn = new Rectangle(file.X + file.Width - 106, fy + 6, 98, 22);
        Raylib.DrawRectangleRounded(PromoTagBtn, 0.3f, 6, Hot(PromoTagBtn) ? Pal.RGBA(24, 34, 46) : Pal.RGBA(14, 20, 28));
        Raylib.DrawRectangleLinesEx(PromoTagBtn, 1.2f, Hot(PromoTagBtn) ? Pal.Accent : Pal.PanelBd);
        CenterText("EDIT TAG", PromoTagBtn, 12, Hot(PromoTagBtn) ? Pal.Accent : Pal.TxtDim);
        string id = $"{who.FullName}  -  {who.RankName} ({who.Xp} XP)  -  {who.Cls}";
        Cfg.Text(Clip(id, 15, w - 180), new Vector2(x + 34, fy + 8), 15, 1f, Pal.Txt);
        DrawDossier(who, x + 34, fy + 31, w - 68, p.Seen);

        // ── what this soldier has to choose ──
        int ty = fy + PromoFile + 10; var own = p.Of(p.Who).ToList(); int band = PromoBand(p.AnyBonus), cy = y + PromoCardsAt + band;
        if (own.Count > 0)
        {
            int tw = Math.Min(300, (w - 40 - 8 * (own.Count - 1)) / own.Count), tx = cx - (tw * own.Count + 8 * (own.Count - 1)) / 2;
            for (int i = 0; i < own.Count; i++)
            {
                var c = own[i]; var r = new Rectangle(tx + i * (tw + 8), ty, tw, PromoTabH); PromoTabs.Add((r, c)); bool here = c.Key == p.Now?.Key, done = c.Taken != UpId.None;
                Raylib.DrawRectangleRounded(r, 0.2f, 6, here ? Pal.RGBA(26, 38, 52) : Hot(r) ? Pal.RGBA(24, 34, 46) : Pal.RGBA(14, 20, 28));
                Raylib.DrawRectangleLinesEx(r, here ? 2f : 1.2f, here ? Pal.Accent : Hot(r) ? Pal.Friend : Pal.PanelBd);
                PromoMark(new Vector2(r.X + 16, r.Y + PromoTabH / 2), done ? 0 : 1, 1, done ? Pal.Good : Pal.VipGold);
                string say = done ? $"{c.Kind}: {Upgrades.Of(c.Taken).Name}" : c.Kind; if (Cfg.Measure(say, 13, 1f).X > tw - 38 && done) say = Upgrades.Of(c.Taken).Name;
                Cfg.Text(Clip(say, 13, tw - 38), new Vector2(r.X + 30, r.Y + 9), 13, 1f, done ? Pal.Good : here ? Pal.Txt : Pal.TxtDim);
            }
        }

        string foot = Specialist.On ? Specialist.Short : ""; bool told = false;
        if (p.Now is not { } now)
        {
            string none = $"{who.Name} has nothing to choose this time.", next = who.Rank < Run.Ranks.Length - 1 ? $"XP: {NextRankLine(who)}" : "";
            Cfg.Text(none, new Vector2(cx - (int)Cfg.Measure(none, 16, 1f).X / 2, cy + 90), 16, 1f, Pal.TxtDim);
            Cfg.Text(next, new Vector2(cx - (int)Cfg.Measure(next, 13, 1f).X / 2, cy + 118), 13, 1f, Pal.TxtDim);
        }
        else
        {
            // a card that changes the class ability is no use to somebody who does not know what that does
            string about = now.Perk != null ? $"One of these {(now.Cards.Length == 3 ? "three" : "two")}, for the rest of the run." + (p.BonusAfter is { } later ? $" {Upgrades.Of(later).Name}, the bonus perk, comes after it and is not in the counts below. Taken here, it frees that choice." : "")
                : now.Spec.IsVerb ? "One new button in the fight, [7], for the rest of the run."
                : who.HasSignature && new[] { now.Spec.A, now.Spec.B }.Any(f => SpecDef.Desc(f).Contains(who.AbilityName.Split('.')[0])) ? $"{who.AbilityName}: {who.AbilityDesc}." : "One way to go, for the rest of the run.";
            if (now.Bonus && Run.BonusPerkPick) DrawPromoWho(p, now, x + 20, cy - band + 8, w - 40);
            else { var rows = WrapText(about, 12, w - 40); for (int i = 0; i < rows.Count; i++) Cfg.Text(rows[i], new Vector2(cx - (int)Cfg.Measure(rows[i], 12, 1f).X / 2, cy - band / 2 - rows.Count * 8 + i * 16 + 1), 12, 1f, Pal.TxtDim); }
            int cards = now.Cards.Length, each = now.Spec != null ? SpecCardW : PromoPerkW, left = cx - (each * cards + PromoGap * (cards - 1)) / 2;
            int fs = 17; if (now.Spec != null) while (fs > 13 && now.Cards.Any(id => SpecCardNeeds(Upgrades.Of(id), who, fs) > ch)) fs--;      // a fork of few words says them larger
            for (int i = 0; i < cards; i++)
            {
                var r = new Rectangle(left + i * (each + PromoGap), cy, each, ch); PromoCards.Add(r); bool chosen = now.Taken == now.Cards[i];
                if (now.Spec != null) DrawSpecCard(r, now.Cards[i], who, p.Seen, chosen, i + 1, fs); else DrawPerkCard(r, (Perk)(now.Cards[i] - UpIds.PerkBase), who, p.Seen, chosen, i + 1);
                // the pointer on a card: what the things it works with do
                if (Hot(r) && now.Perk != null && Synergy.PartnerTexts(p.Seen, now.Cards[i], who) is { Length: > 0 } says) (foot, told) = (says, true);
            }
        }
        // all of it once more before it counts
        if (p.Open == 0 && p.All.Count > 1 && !told)
            foot = string.Join("     ", p.All.GroupBy(c => c.Who).OrderBy(q => q.Key).Select(q => $"{squad[q.Key].Name}: {string.Join(", ", q.Select(c => Upgrades.Of(c.Taken).Name))}"));
        FootNote(foot, cx, cy + ch + 8, w - 40, 3);

        bool ready = p.Open == 0; var onward = ready ? null : p.NextOpen(); PromoGoBtn = new Rectangle(cx - 130, y + h - 58, 260, 44);
        if (ready) DrawOverlayButton(PromoGoBtn, p.Relief ? "SEND THEM IN" : p.All.Count == 1 ? "TAKE IT" : "TAKE ALL", Pal.Good, "Enter");
        else
        {   // quiet until it counts: a pick goes on to the next one by itself
            bool hot = onward != null && Hot(PromoGoBtn); Raylib.DrawRectangleRounded(PromoGoBtn, 0.3f, 8, hot ? Pal.RGBA(24, 34, 46) : Pal.RGBA(14, 20, 28));
            Raylib.DrawRectangleLinesEx(PromoGoBtn, 1.2f, hot ? Pal.Accent : Pal.PanelBd);
            CenterText(Clip(onward == null ? "CHOOSE A CARD" : onward.Who == p.Who ? $"NEXT: {onward.Kind}" : $"NEXT: {squad[onward.Who].Name}", 14, 240), PromoGoBtn, 14, hot ? Pal.Accent : Pal.TxtDim);
        }
        PromoRestBtn = p.OffersRest ? new Rectangle(x + w - 24 - 250, y + h - 52, 250, 32) : default;
        if (p.OffersRest)
        {
            bool over = Hot(PromoRestBtn); Raylib.DrawRectangleRounded(PromoRestBtn, 0.3f, 8, over ? Pal.RGBA(24, 34, 46) : Pal.RGBA(14, 20, 28)); Raylib.DrawRectangleLinesEx(PromoRestBtn, 1.2f, over ? Pal.Accent : Pal.PanelBd);
            string rest = $"[4] SUGGEST {(p.Open == p.All.Count ? "ALL" : "THE OTHER")} {p.Open}"; CenterText(rest, PromoRestBtn, FitSize(rest, 13, 10, 234), over ? Pal.Accent : Pal.Txt);
        }
        Cfg.Text("[1] [2] [3] choose", new Vector2(x + 24, y + h - 50), 12, 1f, Pal.TxtDim); Cfg.Text("[Tab] look at the next", new Vector2(x + 24, y + h - 32), 12, 1f, Pal.TxtDim);
    }

    /// Done: a tick. Open: a full dot. Nothing to choose: a dash.
    static void PromoMark(Vector2 at, int open, int all, Color ink)
    {
        if (open > 0) Raylib.DrawCircleV(at, 5f, ink);
        else if (all > 0) { Raylib.DrawLineEx(at + new Vector2(-6, 0), at + new Vector2(-2, 5), 2.4f, ink); Raylib.DrawLineEx(at + new Vector2(-2, 5), at + new Vector2(6, -5), 2.4f, ink); }
        else Raylib.DrawLineEx(at + new Vector2(-5, 0), at + new Vector2(5, 0), 2f, ink);
    }

    /// Who the bonus perk goes to: the names, and why somebody is not among them.
    static void DrawPromoWho(Promotions p, Run.Choice now, int x, int y, int w)
    {
        const string lead = "GIVE IT TO"; int lw = (int)Cfg.Measure(lead, 12, 1f).X + 14, n = p.CanHave.Count;
        if (n > 0)
        {
            int cw = Math.Min(140, (w - lw - 8 * (n - 1)) / n), rx = x + (w - lw - cw * n - 8 * (n - 1)) / 2;
            Cfg.Text(lead, new Vector2(rx, y + 7), 12, 1f, Pal.TxtDim);
            for (int i = 0; i < n; i++)
            {
                var r = new Rectangle(rx + lw + i * (cw + 8), y, cw, 26); PromoWhoBtns.Add((r, p.CanHave[i])); bool sel = p.CanHave[i] == now.Who, hov = Raylib.CheckCollisionPointRec(Mouse(), r);
                Raylib.DrawRectangleRounded(r, 0.3f, 6, sel ? Pal.RGBA(26, 42, 34) : hov ? Pal.RGBA(24, 34, 46) : Pal.RGBA(14, 20, 28));
                Raylib.DrawRectangleLinesEx(r, sel ? 1.8f : 1.2f, sel ? Pal.Good : hov ? Pal.Accent : Pal.PanelBd);
                CenterText(Clip(p.Seen.Squad[p.CanHave[i]].Name, 12, cw - 14), r, 12, sel ? Pal.Good : hov ? Pal.Accent : Pal.Txt);
            }
        }
        if (p.NoRoom == null) return;
        var rows = WrapText(p.NoRoom, 12, w); for (int i = 0; i < Math.Min(2, rows.Count); i++) Cfg.Text(rows[i], new Vector2(x + w / 2 - (int)Cfg.Measure(rows[i], 12, 1f).X / 2, y + 30 + i * 15), 12, 1f, Pal.TxtDim);
    }

    /// The line at the foot of a card.
    static void DrawPromoTake(Rectangle r, bool chosen, int key, bool hover)
    {
        string take = chosen ? "CHOSEN" : $"SELECT [{key}]"; float tw = Cfg.Measure(take, 13, 1f).X; int tx = (int)(r.X + r.Width / 2 - tw / 2) + (chosen ? 9 : 0), ty = (int)(r.Y + r.Height - 28);
        if (chosen) PromoMark(new Vector2(tx - 13, ty + 7), 0, 1, Pal.Good);
        Cfg.Text(take, new Vector2(tx, ty), 13, 1f, chosen ? Pal.Good : hover ? Pal.Accent : Pal.TxtDim);
    }
}
