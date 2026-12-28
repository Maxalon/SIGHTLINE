using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_BOTWATCHTEST — what a watch is worth to the search player (src/Game.BotWatch.cs): the way a hostile will come,
    /// not the tile it stands on, one lane or all round, and only hostiles the player can know of.
    public static string BotWatchSelfTest()
    {
        var fails = new List<string>(); int checks = 0;
        void Must(bool ok, string what) { checks++; if (!ok) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool vis0 = Vision.Enabled, honest0 = BotFogHonest; float watch0 = BotWatch; int camp0 = BotCamp;
        Game Open(params (int x, int y)[] foes)
        {
            var g = FixStage(42, 26, Objective.Eliminate, 77, 4); g.Grid = new Grid(); g.SquadConcealed = false; g.CachePresent = false; g.BotSearch = true;
            g.Players.RemoveRange(2, g.Players.Count - 2);
            while (g.Enemies.Count > foes.Length) g.Enemies.RemoveAt(g.Enemies.Count - 1);
            for (int i = 0; i < foes.Length; i++)
            {
                var e = g.Enemies[i]; (e.X, e.Y) = foes[i]; e.Weapon = Weapon.Make(WeaponKind.Rifle); e.Mobility = 6; e.Hp = e.MaxHp = 6; e.Alert = AlertLevel.Alert; e.Statuses.Clear(); e.Pinned = 0; e.SyncPos();
            }
            int k = 0; foreach (var p in g.Players) { p.Cls = "RANGER"; p.Ups.Clear(); p.Weapon = Weapon.Make(WeaponKind.Rifle); p.Ammo = p.Weapon.Clip; p.Aim = 75; p.X = 10; p.Y = 12 + 12 * k++; p.ActionsLeft = 2; p.SyncPos(); }
            g.Selected = g.Players[0]; g.RecomputeMoveCost(); return g;
        }
        try
        {
            Vision.Enabled = false; BotWatch = 1f;
            int reach = Weapon.Make(WeaponKind.Rifle).MaxRange;
            // it stands out of reach now and walks into it: that is what a watch is for
            var g = Open((10 + reach + 3, 12)); var u = g.Players[0];
            g.PriceApproaches(); float open = g.BestWatch(u, 10, 12, out int dx, out int dy);
            Must(open > 0, "a hostile that will walk into reach is worth no watch"); Must((dx, dy) == (1, 0), $"one hostile from the east, and the lane looks ({dx},{dy})");
            Must((u.X, u.Y) == (10, 12) && (g.Enemies[0].X, g.Enemies[0].Y) == (10 + reach + 3, 12) && !u.ReactedThisTurn, "pricing moved somebody");
            Must(g.SearchWatch(u) && u.OnOverwatch && u.OwFocused && (u.OwDirX, u.OwDirY) == (1, 0), "the watch that went up is not the one that was priced");
            // the same behind a wall across the way
            g = Open((10 + reach + 3, 12)); u = g.Players[0]; for (int y = 0; y < g.Grid.H; y++) if (y != 25) g.Grid.SetEdgeV(12, y, EdgeKind.High);
            g.PriceApproaches(); Must(g.BestWatch(u, 10, 12, out _, out _) < open * 0.5f, "a watch at a wall is worth as much as one over open ground");
            // nobody there, and nobody who can walk
            g = Open(); g.PriceApproaches(); Must(g.BestWatch(g.Players[0], 10, 12, out _, out _) == 0 && !g.SearchWatch(g.Players[0]), "a watch over nobody has a price");
            g = Open((10 + reach + 3, 12)); g.Enemies[0].Mobility = 0; g.PriceApproaches(); Must(g.BestWatch(g.Players[0], 10, 12, out _, out _) == 0, "one that cannot walk is waited for");
            // from three sides: all round
            g = Open((Math.Min(41, 22 + reach + 2), 12), (Math.Max(0, 20 - reach - 2), 12), (20, 25)); u = g.Players[0]; (u.X, u.Y) = (20, 12); g.Players.RemoveAt(1);
            g.PriceApproaches(); g.BestWatch(u, 20, 12, out dx, out dy); Must((dx, dy) == (0, 0), $"hostiles from three sides, and the watch looks ({dx},{dy}) only");
            // the better shot is worth more, a covered way is worth less
            g = Open((10 + reach + 3, 12)); u = g.Players[0]; g.PriceApproaches(); u.Aim = 45; Must(g.BestWatch(u, 10, 12, out _, out _) < open, "aim does not count");
            u.Aim = 75; var mate = g.Players[1]; mate.X = 12; mate.Y = 13; mate.OnOverwatch = true; mate.OwFocused = false; Must(g.BestWatch(u, 10, 12, out _, out _) < open, "a second watch on the same way is worth as much as the first");
            // the bot that lets them come (src/Game.BotCamp.cs): no shot under its chance, a watch instead; off, it does nothing
            BotCamp = 101; g = Open((18, 12)); u = g.Players[0]; Must(g.CampStep(u) && !g._anims.OfType<ShotAnim>().Any(), "the bot that waits fired");
            BotCamp = 5; g = Open((18, 12)); u = g.Players[0]; Must(g.CampStep(u) && g._anims.OfType<ShotAnim>().Count() == 1, "a sure shot was not taken");
            BotCamp = 101; g = Open((18, 12)); g._campKnown.Add(g.Enemies[0].Name + g.Enemies[0].Cls); g._campLast = g._turnCount - CampPatience - 1; Must(!g.CampStep(g.Players[0]), "it waits for ever");
            BotCamp = 0; g = Open((18, 12)); Must(!g.CampStep(g.Players[0]) && !g.Players[0].OnOverwatch, "off, it still waits");
            // only what the player knows of
            HashSet<Unit> Known(bool honest)
            {
                Vision.Enabled = true; BotFogHonest = honest; g = Open((16, 12), (40, 1)); g.BotFog = true; g.Players.RemoveAt(1); g._seenFoes.Clear(); g._anims.Clear(); Vision.Reset(g.Grid);
                g.FogObserve(); if (Vision.Shows(g.Enemies[1]) || !Vision.Shows(g.Enemies[0])) fails.Add("the fog stage shows the wrong hostiles");
                g._approach.Clear(); var all = g.Enemies.ToList(); g.FogSmartStep(); return g._approach.Keys.ToHashSet();
            }
            int kn = Known(true).Count, kd = Known(false).Count; Must(kn == 1, $"{kn}, {kd}: the price knows of a hostile the scan does not show"); Must(kd == 2, "the fog stage is vacuous");
        }
        finally { BotWatch = watch0; BotCamp = camp0; BotFogHonest = honest0; Vision.Enabled = vis0; Cfg.SetBoard(w0, h0, t0); }
        return fails.Count == 0 ? $"BOTWATCHTEST: PASS [{checks} checks]" : "BOTWATCHTEST: FAIL " + string.Join(" | ", fails);
    }
}
