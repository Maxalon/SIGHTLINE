using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

// The loadout board: a row a soldier, a column a slot, the stores below. Reads Game.Hand and publishes what can be clicked.
public static partial class Hud
{
    public static readonly List<(Rectangle r, Unit u)> LoadoutRows = new(), LoadoutGuns = new();
    public static readonly List<(Rectangle r, Unit u, GearSlot s)> LoadoutCells = new();
    public static readonly List<Rectangle> LoadoutStores = new();
    public static Rectangle LoadoutStoreBox;

    const int LoadoutW = 1100, LoRow = 58, LoName = 176, LoCell = 138, LoGap = 6;
    static int StoreRows(Run run) => Math.Max(1, (run.Stores.Count + 6) / 7);
    static int LoadoutH(Run run) => 164 + run.Squad.Count(u => !u.IsVip) * LoRow + 34 + StoreRows(run) * 36 + 46 + 66;

    static void DrawLoadout(Game g, int x, int y, int w, int h)
    {
        var run = g.RunState; var hand = g.Hand; var mouse = Mouse();
        LoadoutRows.Clear(); LoadoutGuns.Clear(); LoadoutCells.Clear(); LoadoutStores.Clear();
        ArmorySoldierBtns.Clear(); ArmoryWeaponBtns.Clear();
        bool Hot(Rectangle r) => Raylib.CheckCollisionPointRec(mouse, r);
        string what = hand == null ? null : hand.Id != UpId.None ? Upgrades.Of(hand.Id).Name : g.ShopNameAt(hand.Shop);
        string tip = g.LoadoutNote ?? (hand?.Id is { } hid && hid != UpId.None ? Upgrades.Of(hid).Text : null);

        // one line that says what a click does now
        string say = hand == null ? "Click a piece to move it. Moving gear is free; it is lost with the soldier who wears it."
            : hand.Shop >= 0 ? $"{what} ({g.CostTag(hand.Shop)}, you have {run.Intel}): who is it for? {(hand.Id == UpId.None ? "Click a soldier" : "Click a slot")}, or [Esc]."
            : $"{what}: click a slot for it, or [Esc].";
        Cfg.Text(say, new Vector2(x + 30, y + 98), 14, 1f, hand == null ? Pal.TxtDim : Pal.VipGold);

        float cx0 = x + 30 + LoName + LoGap;
        string[] heads = { "WEAPON", "MOD", "MOD", "UTILITY [4]", "UTILITY [6]", "RIG" };
        for (int i = 0; i < heads.Length && hand?.Shop != 0; i++)
            Cfg.Text(heads[i], new Vector2(cx0 + i * (LoCell + LoGap) + 8, y + 128), 12, 1f, Pal.TxtDim);

        float ry = y + 148;
        foreach (var u in run.Squad.Where(u => !u.IsVip))
        {
            var row = new Rectangle(x + 30, ry, w - 60, LoRow - 6);
            LoadoutRows.Add((row, u));
            bool ask = hand is { Shop: >= 0, Id: UpId.None }, fits = ask && g.ShopTakes(hand.Shop, u), paid = run.Intel >= (hand?.Shop >= 0 ? g.CostFor(hand.Shop, u) : 0);
            Raylib.DrawRectangleRounded(row, 0.1f, 6, fits && paid && Hot(row) ? Pal.RGBA(24, 40, 34) : Pal.RGBA(12, 17, 24));
            if (fits && paid) Raylib.DrawRectangleLinesEx(row, 1.5f, Hot(row) ? Pal.Accent : Pal.Good);
            float dim = ask && !fits ? 0.4f : 1f;
            Renderer.DrawCodexGlyph(u.Cls, new Vector2(row.X + 22, row.Y + 26), Raylib.Fade(Pal.Friend, dim), 0.9f);
            string state = u.Wound > 0 && hand?.Shop == 0 && Wounds.Stay ? u.Benched ? "RESTS" : "GOES" : u.Wound > 0 ? "WOUNDED" : u.Benched ? "BENCHED" : null;
            int up = state == null ? 0 : 4;          // the state has a line of its own: beside 10/10 there is no room for it
            Cfg.Text(Clip(u.Name, 15, LoName - 46), new Vector2(row.X + 42, row.Y + 8 - up), 15, 1f, Raylib.Fade(Pal.Txt, dim));
            var tone = Raylib.Fade(u.Wound > 0 ? Pal.Foe : Pal.TxtDim, dim);
            Cfg.Text(Clip($"R{u.Rank}  {u.Hp}/{u.MaxHp}", 12, LoName - 44), new Vector2(row.X + 42, row.Y + 29 - 2 * up), 12, 1f, tone);
            if (state != null) Cfg.Text(Clip(state, 12, LoName - 44), new Vector2(row.X + 42, row.Y + 35), 12, 1f, tone);

            if (hand == null && Hot(new Rectangle(row.X, row.Y, LoName, row.Height)) && Specialist.Standing(run, u) is { } line) tip = $"{u.Name}: {line}";

            if (hand?.Shop == 0)       // treatment: what is wrong, what it costs, what else would mend it
            {
                int cost = g.CostFor(0, u); var does = fits ? g.TreatSays(u) : null;
                string ill = !fits ? "Fit" : u.Wound == 0 ? $"{u.MaxHp - u.Hp} HP short" : Wounds.Stay ? $"Wounded: {Wounds.Effect(u)}, until treated or benched for {Wounds.RestsNeeded(u.Wound)} mission{(Wounds.RestsNeeded(u.Wound) == 1 ? "" : "s")}"
                    : $"Wounded: -{Unit.WoundAim} aim, -{Unit.WoundMob} move for {u.Wound} mission{(u.Wound == 1 ? "" : "s")}";
                string tag = fits ? $"{cost} INTEL" : ""; float tagW = Cfg.Measure(tag, 16, 1f).X;
                Cfg.Text(Clip(ill, 14, (int)(row.X + row.Width - 14 - tagW - 16 - cx0)), new Vector2(cx0 + 8, row.Y + (does == null ? 18 : 7)), 14, 1f, !fits ? Raylib.Fade(Pal.TxtDim, dim) : u.Wound > 0 ? Pal.Foe : Pal.Txt);
                if (does is { } d) Cfg.Text(Clip(d.say, 14, (int)(row.X + row.Width - 14 - tagW - 16 - cx0)), new Vector2(cx0 + 8, row.Y + 28), 14, 1f, d.bad ? Pal.Suspect : Pal.TxtDim);
                Cfg.Text(tag, new Vector2(row.X + row.Width - 14 - tagW, row.Y + 17), 16, 1f, !paid ? Pal.Foe : Pal.Good);
                ry += LoRow; continue;
            }

            if (hand?.Shop == 2 && !fits && run.WhyNoTraining(u) is { } full)
            {
                Cfg.Text(Clip(full, 14, (int)(row.X + row.Width - 14 - cx0)), new Vector2(cx0 + 8, row.Y + 18), 14, 1f, Pal.TxtDim);
                ry += LoRow; continue;
            }

            var gun = new Rectangle(cx0, ry + 4, LoCell, LoRow - 14);
            LoadoutGuns.Add((gun, u));
            Cell(gun, u.Weapon?.Name ?? "-", hand == null ? Pal.Txt : Pal.TxtDim, hand == null && Hot(gun) ? Pal.Accent : Pal.PanelBd);
            if (hand == null && Hot(gun)) tip = $"Re-arm {u.Name} with another weapon ({Game.ArmoryCost} INTEL)";

            foreach (var s in Gear.All)
            {
                var c = new Rectangle(cx0 + ((int)s + 1) * (LoCell + LoGap), ry + 4, LoCell, LoRow - 14);
                LoadoutCells.Add((c, u, s));
                var id = Gear.At(u, s); var worn = Gear.Worn(u, s);
                bool held = hand?.From == u && hand.Slot == s, takes = g.HandTakes(u, s), hot = Hot(c);
                bool open = Gear.Open(u, s);
                string label = !open ? $"RANK {Gear.RankFor(s)}" : worn == UpId.None ? "empty" : Upgrades.Of(worn).Name;
                Color ink = held ? Pal.VipGold : id != UpId.None ? Pal.Accent : Pal.TxtDim;
                if (hand != null && !takes && !held) ink = Raylib.Fade(ink, 0.45f);
                Cell(c, label, ink, held ? Pal.VipGold : takes ? (hot ? Pal.Accent : Pal.Good) : hand == null && hot && id != UpId.None ? Pal.Accent : Raylib.Fade(Pal.PanelBd, open ? 1f : 0.4f), takes && hot);
                if (!hot || g.LoadoutNote != null) continue;
                if (takes) tip = id == UpId.None ? $"{u.Name}: {Upgrades.Of(hand.Id).Text}{(Specialist.Card(run, hand.Id, u) is { } ln ? "  -  " + ln : "")}" : $"Replaces {Upgrades.Of(id).Name}, which goes {(hand.From != null && Gear.Takes(hand.From, hand.Slot, id) ? "to " + hand.From.Name : "to the stores")}";
                else if (hand == null) tip = !open ? $"This slot opens at rank {Gear.RankFor(s)}" : worn == UpId.None ? $"Empty {Gear.SlotName(s).ToLowerInvariant()} slot" : Upgrades.Of(worn).Text + (id == UpId.None ? ". Free issue" : "");
            }
            ry += LoRow;
        }

        // the stores
        ry += 6;
        Cfg.Text("STORES", new Vector2(x + 30, ry), 12, 1f, Pal.Accent);
        ry += 20;
        LoadoutStoreBox = new Rectangle(x + 30, ry, w - 60, StoreRows(run) * 36);
        bool drop = hand?.From != null;
        Raylib.DrawRectangleRounded(LoadoutStoreBox, 0.1f, 6, Pal.RGBA(12, 17, 24));
        if (drop) Raylib.DrawRectangleLinesEx(LoadoutStoreBox, 1.5f, Hot(LoadoutStoreBox) ? Pal.Accent : Pal.Good);
        if (run.Stores.Count == 0)
            Cfg.Text(drop ? "Click here to put it in the stores" : "Empty. What you take off or replace waits here.", new Vector2(x + 42, ry + 11), 12, 1f, Pal.TxtDim);
        for (int i = 0; i < run.Stores.Count; i++)
        {
            var c = new Rectangle(x + 34 + i % 7 * 147, ry + 3 + i / 7 * 36, 143, 30);
            LoadoutStores.Add(c);
            bool held = hand?.Store == i, hot = Hot(c) && !drop && !(hand?.Shop >= 0);
            Cell(c, Upgrades.Of(run.Stores[i]).Name, held ? Pal.VipGold : Pal.Accent, held ? Pal.VipGold : hot ? Pal.Accent : Pal.PanelBd);
            if (hot && hand == null) tip = Upgrades.Of(run.Stores[i]).Text;
        }
        ry += StoreRows(run) * 36 + 12;
        if (tip != null) Cfg.Text(Clip(tip, 14, w - 60), new Vector2(x + 30, ry), 14, 1f, g.LoadoutNote != null ? Pal.Foe : Pal.Txt);

        ShopProceed = new Rectangle(x + w / 2 - 130, y + h - 58, 260, 44);
        ProceedPlate(g);
    }

    /// A slot: up to two short lines, centred.
    static void Cell(Rectangle r, string text, Color ink, Color edge, bool lit = false)
    {
        Raylib.DrawRectangleRounded(r, 0.12f, 6, lit ? Pal.RGBA(24, 40, 34) : Pal.RGBA(16, 23, 32));
        Raylib.DrawRectangleLinesEx(r, 1.4f, edge);
        var lines = WrapText(text, 12, (int)r.Width - 12);
        if (lines.Count > 1 && r.Height < 34) lines = new List<string> { Clip(text, 12, (int)r.Width - 12) };
        int n = Math.Min(2, lines.Count), pitch = TextRow(14);
        for (int i = 0; i < n; i++)
            Cfg.Text(lines[i], new Vector2((int)(r.X + (r.Width - Cfg.Measure(lines[i], 12, 1f).X) / 2), (int)(r.Y + r.Height / 2 - n * pitch / 2f + i * pitch + 1)), 12, 1f, ink);
    }
}
