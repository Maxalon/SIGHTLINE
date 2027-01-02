using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_SUPPORTTEST: support for one mission in the late shops, the finale's cache (src/Support.cs), and the keys on the event and the doctrine card.
    /// Red with SIGHTLINE_SUPPORT=0.
    public static string SupportSelfTest()
    {
        var fails = new List<string>(); void Is(bool ok, string what) { if (!ok) fails.Add(what); }
        bool vis0 = Vision.Enabled, scout0 = View3D.Scout; int spare0 = Upgrades.Spare, w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; var feed0 = Inp.Feed; var pin0 = Hud.MousePin;
        Game Shop(int mission, int intel)
        {
            Util.Reseed(11); var g = new Game { NoPersist = true }; g._run = new Run(); g._run.Start(); g._run.Mission = mission; g._run.Intel = intel; g.Phase = Phase.Barracks; g._shopDone = false;
            g._run.MapPos = g._run.Map.First(n => n.Mission == mission).Id; g._run.AutoDeploy(); g.RefreshShopOffer(); return g;
        }
        try
        {
            // ── one of them, in the last two shops, for one mission ──
            Vision.Enabled = true;
            Is(!Shop(SupportFrom - 1, 99).ShopSlots().Any(i => i is ScoutItem or LoadsItem), "A:offered early");
            foreach (int m in new[] { SupportFrom, 9 })
            {
                var g = Shop(m, 99); var s = g.ShopSlots(); Is(s.Count(g.IsSupport) >= 2 && s.Contains(ScoutItem) && s.Contains(LoadsItem), $"A:no support after mission {m}");
                g.TryRerollShopSlate(); Is(g.ShopSlots().Contains(LoadsItem), "A:a re-roll takes the support away");
                int had = g._run.Intel; g.StartPurchase(LoadsItem); Is(g._run.Support == SpareLoads && g._run.Intel == had - SupportCost, $"A:bought for {had - g._run.Intel}");
                Is(!g.CanBuy(LoadsItem) && !g.CanBuy(ScoutItem) && !g.CanBuy(PrepItem), "A:a second one can be bought"); had = g._run.Intel; g.StartPurchase(ScoutItem); Is(g._run.Intel == had && g._run.Support == SpareLoads, "A:a second one was bought");
                Is(g.ShopSlots().Where(i => i >= 0 && !g.IsSupport(i)).Any(g.CanBuy), "A:it closes the slate");
                g = Shop(m, 99); if (g.PrepFactionOffered != Faction.None) { g.StartPurchase(PrepItem); Is(g._run.PrepFaction != Faction.None && !g.CanBuy(LoadsItem), "A:counter-prep and another one"); }
                g = Shop(m, SupportCost - 1); Is(!g.CanBuy(LoadsItem), "A:on credit");
            }
            Vision.Enabled = false; Is(!Shop(8, 99).ShopSlots().Contains(ScoutItem), "A:a scout flight without the scan layer"); Vision.Enabled = true;
            // ── the counter-prep says which of the ways on it is for, and only where the task tells them apart ──
            {
                int named = 0, plain = 0;
                for (int seed = 1; seed < 40; seed++) for (int m = 2; m < 9; m++)
                {
                    Util.Reseed(seed); var g = new Game { NoPersist = true }; g._run = new Run(); g._run.Start(); g._run.Mission = m; g._run.MapPos = g._run.Map.First(n => n.Mission == m).Id; var f = g.PrepFactionOffered; if (f == Faction.None) continue;
                    var next = g._run.NextNodes(); string say = g.ShopEffect(PrepItem); string Task(MissionNode n) => Codex.ObjectiveName(PlaysAs(n.Card.Objective, n.Mission, g._run));
                    if (!say.StartsWith("for ")) { if (say == PrepWasted) plain++; continue; }
                    named++; var half = say[4..].Split(", wasted at "); Is(next.All(n => half[n.Faction == f ? 0 : 1].Split(", ").Contains(Task(n)) && !half[n.Faction == f ? 1 : 0].Split(", ").Contains(Task(n))), $"A:the card says '{say}' of {string.Join(" / ", next.Select(n => Task(n) + " " + n.Faction))}");
                }
                Is(named > 20, $"A:{named} cards name the way, {plain} do not");
            }
            // ── what they do, and that it is over after the mission ──
            foreach (int what in new[] { NoSupport, SpareLoads, Scouted })
            {
                var g = StageBoard(7100, 7, Objective.Eliminate); int plain = g.Players.Where(p => !p.IsVip).Sum(p => p.Grenades + p.ItemCharge);
                g = new Game { NoPersist = true, ForcedObjective = Objective.Eliminate }; Util.Reseed(98100); g._run = new Run(); g._run.Start(); g._run.HeatLevel = 0; g._run.Support = what; g.SetupMission(7);
                var men = g.Players.Where(p => !p.IsVip).ToList(); int more = men.Sum(u => (u.Grenades > 0 ? 1 : 0) + (u.UtilityIn(0) == ItemKind.Frag && u.UtilityIn(1) == ItemKind.Frag ? 1 : 0) + (u.UtilityIn(1) is ItemKind.None or ItemKind.Frag ? 0 : 1));
                int now = men.Sum(p => p.Grenades + p.ItemCharge); Is(now == plain + (what == SpareLoads ? more : 0) && more > 0, $"B:support {what}: {plain} uses, now {now}");
                View3D.TrackSightings(g.Enemies); var dark = g.Enemies.Where(e => e.Alive && !Vision.Shows(e)).ToList(); var marks = View3D.LastSeen();
                Is(dark.Count > 2 && (what == Scouted ? dark.All(e => marks.Contains((e.X, e.Y))) : marks.Count == 0), $"B:support {what}: {marks.Count} marks for {dark.Count} out of sight");
                if (what == Scouted) Is(dark.All(e => View3D.ScoutLabels().Contains((e.Cls == "ELITE" ? "BOSS" : Codex.NameFor(e.Cls)).ToUpperInvariant())), "B:the marks do not say the kind");
                Is(g._run.Support == NoSupport, "B:not spent"); g._run.Mission = 7; g.SetupMission(8); View3D.TrackSightings(g.Enemies); Is(Upgrades.Spare == 0 && (what != Scouted || View3D.LastSeen().Count == 0), $"B:support {what} lasts two missions");
            }
            { var r = new Run(); r.Start(); r.Support = Scouted; var back = SaveGame.FromText(SaveGame.Text(r)); Is(back.Support == Scouted, "B:not in the save"); }
            // ── the last cache ──
            foreach (int m in new[] { 9, Run.MaxMissions })
            {
                var g = StageBoard(7200, m, Objective.Eliminate); g._run.Mission = m; var u = g.Players.First(p => !p.IsVip); int intel = g._run.Intel; int full = Upgrades.Grenades(u);
                u.Ammo = 0; u.Grenades = 0; u.ItemCharge = 0; bool last = m == Run.MaxMissions; g.CachePresent = true; g.CacheTurnsLeft = 1; g.StartPlayerTurn(); Is(g.CachePresent == last, $"C:the cache of mission {m} after its last turn"); u.Ammo = 0; u.Grenades = 0; u.ItemCharge = 0; u.AbilityCd = 3; intel = g._run.Intel; g.CachePresent = true; g.CollectIntelCache(u);
                Is(last ? g._run.Intel == intel && u.Ammo == u.Weapon.Clip && u.Grenades == full && u.AbilityCd == 0 && u.ItemCharge == Upgrades.ItemUses(u, 1) : g._run.Intel > intel && u.Ammo == 0, $"C:the cache of mission {m}");
                if (last) { g.CachePresent = true; g.CollectIntelCache(u); Is(g.CachePresent, "C:opened by somebody who has everything"); u.Ammo--; g.CollectIntelCache(u); Is(!g.CachePresent, "C:shut to somebody a round short"); }
            }
            // ── the ground is said before it is chosen for, and it is the ground that is built ──
            {
                bool curve0 = BoardCurve, act0 = Storeys.Act2; int tower0 = Storeys.Tower; int finales = 0, houses = 0; float ui0 = Cfg.UiScale;
                try
                {
                    BoardCurve = true; Storeys.Tower = 0;
                    foreach (int act in new[] { 1, 2 }) for (int seed = 0; seed < 14; seed++)
                    {
                        Storeys.Act2 = act == 2; Util.Reseed(3300 + seed); var g = new Game { NoPersist = true }; g._run = new Run(); g._run.Start(); g._run.Act = act; g.Phase = Phase.Barracks;
                        foreach (var n in g._run.Map.Where(n => n.Col > 0 && !n.NoFight && n.Card != null && (n.Mission == Run.MaxMissions || n.Id % 5 == seed % 5)).ToList())
                        {
                            string note = GroundNote(g._run, n); var before = g._run.Map.First(k => k.Next.Contains(n.Id)); g._run.MapPos = before.Id; g._run.Mission = before.Mission; string shop = g.NextGround(); g._run.MapPos = n.Id; g._run.Mission = n.Mission;
                            var b = new Game { NoPersist = true, ForcedObjective = n.Card.Objective }; b._run = g._run; b.SetupMission(n.Mission);
                            string built = Atlas.Tall || b.MainSite is { Tower: true } ? $" OF {Atlas.Top + 1} FLOORS" : $" GROUND {b.Grid.W}x{b.Grid.H}"; if (n.Mission == Run.MaxMissions) finales++; if (built.Contains("FLOORS")) houses++;
                            Is(note.Contains(built) && note.Contains(Biome.All[b.BiomeIndex].Name), $"D:act {act}, seed {seed}, mission {n.Mission}: the map says '{note}', and built is{built}, {Biome.All[b.BiomeIndex].Name}");
                            Cfg.UiScale = Display.UiScaleLevels[3]; float over = Cfg.Measure("FOR THE NEXT MISSION: ONE OF THESE", 13, 1f).X + 20 + Cfg.Measure(shop ?? "", 10, 1f).X - 748; Cfg.UiScale = ui0; Is(over <= 0 || before.Mission < SupportFrom, $"D:'{shop}' is {over:0} px too long at the largest text");
                            Is(shop != null && shop.Contains(built.Replace(" GROUND ", " ")) && shop.StartsWith("THE FINALE") == (n.Mission == Run.MaxMissions), $"D:act {act}, seed {seed}, mission {n.Mission}: the shop says '{shop}'");
                        }
                    }
                    Is(finales == 28 && houses > 20, $"D:vacuous, {finales} finales and {houses} houses");
                }
                finally { Cfg.UiScale = ui0; BoardCurve = curve0; Storeys.Act2 = act0; Storeys.Tower = tower0; }
            }
            // ── the keys ──
            {
                double clock = 100; Inp.Feed = new() { Time = clock }; var g = Shop(4, 0); g._shopDone = true; g._run.PendingPerks.Clear(); g._run.PendingSpecs.Clear();
                void Key(KeyboardKey k, double after = 1) { clock += after; Inp.Feed = new() { Time = clock }; Inp.Feed.Pressed.Add(k); g.HandleEventClick(); }
                g._eventNode = g._run.CurrentNode; g._activeEvent = EventCatalog.All.First(e => e.Id == "cache"); for (int i = 0; i < 3; i++) Hud.EventBtns[i] = new Rectangle(100, 100 + 80 * i, 400, 70);
                Key(KeyboardKey.Two); Is(g._activeEvent != null, "E:a card that has just come up takes a key"); Key(KeyboardKey.Two); Is(g._activeEvent == null && g._run.Intel == 25, "E:[2] does not answer an event");
                g._run.BoonOffer.Clear(); g._run.BoonOffer.AddRange(new[] { Boon.Fortified, Boon.Scavenger }); Hud.BoonBtns.Clear(); Hud.BoonBtns.Add((Boon.Fortified, new(200, 300, 200, 150))); Hud.BoonBtns.Add((Boon.Scavenger, new(440, 300, 200, 150)));
                void Doc(KeyboardKey k) { clock += 1; Inp.Feed = new() { Time = clock }; Inp.Feed.Pressed.Add(k); g.HandleBoonClick(); }
                Doc(KeyboardKey.Enter); Doc(KeyboardKey.Enter); Is(g._run.BoonOffer.Count == 2, "E:Enter takes a doctrine nobody picked"); Doc(KeyboardKey.One); Doc(KeyboardKey.Enter); Is(g._run.HasBoon(Boon.Fortified) && g._run.BoonOffer.Count == 0, "E:Enter does not take the picked doctrine");
            }
        }
        finally { Vision.Enabled = vis0; View3D.Scout = scout0; Upgrades.Spare = spare0; Inp.Feed = feed0; Hud.MousePin = pin0; Hud.BoonBtns.Clear(); Cfg.SetBoard(w0, h0, t0); Combat.EndMission(null); }
        return fails.Count == 0 ? "SUPPORTTEST: PASS (late shops sell one of three for the next mission and it is spent there; the last cache is supplies; the keys answer)"
            : "SUPPORTTEST: FAIL " + string.Join(", ", fails.Take(12));
    }
}
