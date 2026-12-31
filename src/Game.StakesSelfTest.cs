using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_STAKESTEST: what a wound costs and what intel buys (src/Wounds.cs). Red with any of SIGHTLINE_WOUNDSTAY=0, SIGHTLINE_WOUNDHP=0,
    /// SIGHTLINE_TREATSHARE=0, SIGHTLINE_REROLL=salvage and SIGHTLINE_SUPPLYGIFT=0.
    public static string StakesSelfTest()
    {
        var fails = new List<string>();
        void Is(bool ok, string what) { if (!ok) fails.Add(what); }
        string bot = BotTreat, built = BuildOverride;
        Game Shop(int mission, int intel, int heat = 0)
        {
            Util.Reseed(11);
            var g = new Game { NoPersist = true };
            g._run = new Run(); g._run.Start(); g._run.Mission = mission; g._run.HeatLevel = g._run.StartHeat = heat; g._run.Intel = intel; g.Phase = Phase.Barracks; g._shopDone = false;
            while (g._run.Squad.Count < Run.RosterMax) g._run.Squad.Add(Mission.MakeRecruit(g._run.TakenCallsigns(), mission));
            foreach (var u in g._run.Squad) { u.Hp = u.MaxHp; u.Wound = 0; }
            g._run.AutoDeploy(); g.RefreshShopOffer();
            return g;
        }
        try
        {
            BotTreat = "";
            // (A) in the field a wound stays as it is; two missions' worth goes with each mission of rest
            {
                var r = Shop(4, 0)._run; var went = r.Squad[0]; var sat = r.Squad[1];
                foreach (var u in r.Squad) u.Benched = false;
                went.Wound = 2; sat.Wound = Wounds.Down; sat.Benched = true;
                r.DebriefSurvivors();
                Is(went.Wound == 2, $"A:a mission in the field left the wound at {went.Wound}");
                Is(sat.Wound == 1, $"A:one rest left a down at {sat.Wound}");
                sat.Benched = true; went.Benched = false; r.DebriefSurvivors();
                Is(sat.Wound == 0 && went.Wound == 2, "A:the second rest");
                Is(Wounds.RestsNeeded(1) == 1 && Wounds.RestsNeeded(2) == 1 && Wounds.RestsNeeded(3) == 2 && Wounds.RestsNeeded(0) == 0, "A:rests needed");
            }
            // (B) who went down is hurt worse than who came home at a quarter of the HP
            {
                var g = Shop(4, 0); var r = g._run; foreach (var u in r.Squad) u.Benched = false;
                g.Players = r.Squad.ToList(); var down = r.Squad[0]; var low = r.Squad[1]; r.Mission = 4; r.CurrentCard = Run.StandardCard(4);
                down.Downed = true; down.Stabilized = true; down.Hp = 0; low.Hp = 1; g.Phase = Phase.PlayerTurn;
                g.EnterBarracks();
                Is(down.Wound == 3 && low.Wound == 2, $"B:down {down.Wound} low {low.Wound}");
                Is(r.Report.Any(l => l.StartsWith(down.Name) && l.Contains("needs 2 missions of rest")), "B:the debrief does not say how long");
                // the debrief is true when it is read, not only when it was written, and hides nothing
                string All() => string.Join("\n", Hud.ReportRows(r)); r.Report.Add($"{low.Name} promoted to SERGEANT  (choose a perk)"); r.PendingPerks.RemoveAll(p => p.Unit == low);
                Is(All().Contains($"{low.Name} is WOUNDED (") && All().Contains("needs 2 missions of rest"), "B:the card keeps a wound to itself");
                Is(!All().Contains("choose a perk") || r.PendingPerks.Count > 0, "B:the card asks for a perk that is picked"); Is(All().Contains("promoted to SERGEANT"), "B:the card drops a promotion");
                low.Wound = 0; down.Wound = 0; r.Intel -= 1; Is(!All().Contains("WOUNDED (") && !All().Contains("of rest") && !All().Contains("(total "), "B:after treatment and spending the debrief still says: " + All());
                foreach (var u in r.Squad) Is(!Hud.ReportLines(r).Exists(l => l.StartsWith(u.Name + (u.Benched ? " takes a place" : " rests next"))), $"B:{u.Name} sits out in the debrief and not in the squad");
            }
            // (C) the price goes with the wound, the depth and the heat, is shown before it is paid, and is what is paid
            {
                var g = Shop(8, 100); var a = g._run.Squad[0]; var b = g._run.Squad[1]; var c = g._run.Squad[2];
                a.Wound = 1; a.Hp = 3; b.Wound = 3; c.Hp = c.MaxHp - 1;
                int one = g.CostFor(0, a), three = g.CostFor(0, b);
                Is(g.CostFor(0, c) == ShopCost[0] && one > ShopCost[0] && three - ShopCost[0] == 3 * (one - ShopCost[0]), $"C:prices {g.CostFor(0, c)} {one} {three}");
                Is(g.CostTag(0) == $"{ShopCost[0]}-{three} INTEL", "C:the row says " + g.CostTag(0));
                var early = Shop(1, 100); early._run.Squad[0].Wound = 3; var hot = Shop(8, 100, 4); hot._run.Squad[0].Wound = 3;
                Is(early.CostFor(0, early._run.Squad[0]) < three && hot.CostFor(0, hot._run.Squad[0]) > three, "C:depth and heat");
                Is(g.BuyFor(0, b) && g._run.Intel == 100 - three && b.Wound == 0, $"C:paid {100 - g._run.Intel}, the tag said {three}");
                g._run.Intel = one - 1;
                Is(!g.BuyFor(0, a) && a.Wound == 1 && a.Hp == 3 && g._run.Intel == one - 1, "C:treated without the intel");
                Is(g.CanBuy(0), "C:the one who is only chipped can still be paid for"); c.Hp = c.MaxHp; Is(!g.CanBuy(0), "C:nobody can be paid for and the row is lit");
            }
            // (D) whoever is treated goes again, in the place of whoever was called up for them, and nobody else moves
            {
                var g = Shop(1, 100); var r = g._run; var vet = r.Squad[0]; vet.Rank = 4; vet.Wound = 3; r.AutoDeploy();
                Is(vet.Benched && r.Deployed.Count == r.NextDeployCap, "D:staging"); var before = r.Deployed.ToList();
                g.BuyFor(0, vet);
                Is(!vet.Benched && r.Deployed.Count == before.Count && r.Deployed.Intersect(before).Count() == before.Count - 1, "D:treated and left on the bench");
                Is(r.Report.Any(l => l.Contains($"{vet.Name} takes the place of")), "D:nobody is told");
                // a second one treated pushes out the first: the debrief does not go on saying that they are in
                g = Shop(1, 200); r = g._run; var (low, top) = (r.Squad[0], r.Squad[1]); foreach (var u in r.Squad) (u.Rank, u.Wound) = (3, 0); (low.Rank, low.Wound, top.Rank, top.Wound) = (2, 3, 5, 3); r.AutoDeploy(); foreach (var u in r.Squad.Where(u => !u.Benched)) u.Rank = 1;
                g.BuyFor(0, low); Is(!low.Benched && r.Report.Any(l => l.StartsWith($"{low.Name} takes the place of")), "D:staging of two"); foreach (var u in r.Deployed.Where(u => u != low)) u.Rank = 4;
                g.BuyFor(0, top); Is(!top.Benched && low.Benched, "D:the first one stays in"); Is(!r.Report.Any(l => l.StartsWith($"{low.Name} takes ")), "D:out again, and the debrief says that they are in");
            }
            // and all of it is said in their row before it is paid: whose place it is, that another one comes first, that it is the second payment for one place, that it is for nothing
            {
                var g = Shop(1, 300); var r = g._run; while (r.Squad.Count < r.NextDeployCap + 3) r.Squad.Add(Mission.MakeRecruit());
                foreach (var u in r.Squad) (u.Rank, u.Wound, u.Benched) = (4, 0, false); var (low, top, last, least) = (r.Squad[0], r.Squad[1], r.Squad[2], r.Squad[3]); least.Rank = 1;
                (low.Rank, low.Wound, low.Benched, top.Rank, top.Wound, top.Benched, last.Rank, last.Wound, last.Benched) = (2, 3, true, 5, 3, true, 0, 3, true); foreach (var u in r.Deployed.Skip(r.NextDeployCap)) u.Benched = true;
                string Says(Unit u) => g.TreatSays(u)?.say ?? "";
                Is(Says(low) == $"Takes the place of {least.Name}, but {top.Name} comes first once treated", "D:the first row: " + Says(low)); Is(Says(last).StartsWith("Rests all the same"), "D:for nothing: " + Says(last)); Is(g.TreatSays(least) == null, "D:somebody fit: " + Says(least));
                g.BuyFor(0, low); Is(!low.Benched && least.Benched, "D:said and not done"); Is(Says(top) == $"Takes the place of {low.Name}, whom you have just treated" && g.TreatSays(top)?.bad == true, "D:the second row: " + Says(top));
                g.BuyFor(0, top); Is(!top.Benched && low.Benched, "D:the second, said and not done");
                // the debrief says why somebody rests who is not hurt
                r.Report.Clear(); foreach (var u in new[] { low, last }) { u.Benched = true; r.Report.Add($"{u.Name} rests next mission -- swap in the barracks"); } string rows = string.Join("\n", Hud.ReportRows(r));
                Is(rows.Contains($"{low.Name} and {last.Name} (wounded) rest ({r.NextDeployCap} go: the unhurt first, then rank, then HP)"), "D:no reason: " + rows); r.Report.RemoveAt(0); Is(!Hud.ReportRows(r).Exists(l => l.Contains("then rank")), "D:a reason for the wounded");
            }
            // (E) the slate is re-rolled for intel, dearer each time, and starts over at the next barracks
            {
                var g = Shop(5, 30); string slate = string.Join(",", g.ShopOffer()); int first = g.RerollCost;
                g.TryRerollShopSlate(); int second = g.RerollCost;
                Is(g._run.Intel == 30 - first && second > first && string.Join(",", g.ShopOffer()) != slate && g.PendingSalvage == 0, $"E:{g._run.Intel} left, then {second}");
                g._run.Intel = second - 1; g.TryRerollShopSlate(); Is(g._run.Intel == second - 1 && g.RerollCost == second, "E:re-rolled without the intel");
                g.OpenBarracks(); Is(g.RerollCost == first, "E:the next barracks");
            }
            // (H) a SUPPLY heal nobody needs: the first re-roll behind it is free, the node says so before, the debrief after, and a save keeps it
            {
                var g = Shop(5, 0); var r = g._run; string slate = string.Join(",", g.ShopOffer());
                r.DebriefSurvivors(true); g.OpenBarracks(); Is(r.FreeReroll && r.Report.Contains(Run.GiftSays) && Hud.ReportRows(r).Contains(Run.GiftSays), "H:nothing for a healthy squad");
                r.AtBarracks = true; var back = SaveGame.FromText(SaveGame.Text(r)); Is(back.FreeReroll == r.FreeReroll && back.Report.Contains(Run.GiftSays), "H:the save forgot it");
                Is(g.RerollCost == 0 && g.CanReroll, $"H:costs {g.RerollCost}"); g.TryRerollShopSlate();
                Is(r.Intel == 0 && string.Join(",", g.ShopOffer()) != slate && g.RerollCost == RerollFirst, $"H:{r.Intel} left, the next one {g.RerollCost}"); g.TryRerollShopSlate(); Is(g.RerollCost == RerollFirst, "H:free twice");
                r.DebriefSurvivors(); Is(!r.FreeReroll && !r.Report.Contains(Run.GiftSays), "H:a plain mission gives it"); r.AtBarracks = true; Is(!SaveGame.Text(r).Contains("FreeReroll"), "H:written into every save");
                r.Squad[0].Hp = 1; r.DebriefSurvivors(true); Is(!r.FreeReroll && r.Squad[0].Hp == r.Squad[0].MaxHp, "H:healed and given as well");
                foreach (var u in r.Squad) (u.Wound, u.Hp) = (0, u.MaxHp); r.DebriefSurvivors(true); g.SetupMission(6); Is(!r.FreeReroll, "H:kept into the next mission");
                var node = r.Map.First(n => n.Kind == NodeKind.Supply); var says = Hud.NodeHoverLines(r, node); Is(says.Any(l => l.Contains("After the win: full squad heal")) && says.Any(l => l.Contains("If nobody needs it: a free re-roll")), "H:the node does not say it");
                foreach (string build in new[] { "legacy", "focus" })
                {
                    g = Shop(5, 14); r = g._run; BuildOverride = build; r.DebriefSurvivors(true); r.PendingPerks.Clear(); g.OpenBarracks();
                    for (int i = 0; i < 8 && g._shopReroll == 0; i++) { g._shopDone = false; r.Intel = 14; g.AutoShop(); }
                    Is(g._shopReroll > 0, $"H:the {build} bot leaves it"); BuildOverride = built;
                }
            }
            // (G) a wounded soldier has half HP at most, on the barracks screen and on the board, until rested or treated
            {
                var g = Shop(4, 100); var r = g._run; foreach (var u in r.Squad) u.Benched = false;
                var hurt = r.Squad[0]; var fit = r.Squad[1]; hurt.Wound = 1; hurt.Hp = hurt.MaxHp / 2; int half = hurt.MaxHp / 2;
                r.DebriefSurvivors(); Is(hurt.Hp == half && fit.Hp == fit.MaxHp && Wounds.Effect(hurt).Contains("half HP"), $"G:patched up to {hurt.Hp}/{hurt.MaxHp}");
                hurt.Benched = false; g.SetupMission(4); Is(g.Players.Contains(hurt) && hurt.Hp == half, $"G:goes with {hurt.Hp}/{hurt.MaxHp}");
                r.DebriefSurvivors(true); Is(hurt.Hp == hurt.MaxHp && hurt.Wound == 1 && !Wounds.Effect(hurt).Contains("HP"), $"G:a SUPPLY heal left {hurt.Hp}/{hurt.MaxHp}, {Wounds.Effect(hurt)}");
                hurt.Benched = false; r.DebriefSurvivors(); Is(hurt.Hp == half, "G:the cap after the SUPPLY heal");
                hurt.Benched = true; r.DebriefSurvivors(); Is(hurt.Hp == hurt.MaxHp && hurt.Wound == 0, "G:rested");
                hurt.Wound = 3; hurt.Hp = 1; hurt.Benched = true; r.DebriefSurvivors(); Is(hurt.Hp == half && !r.Report.Any(l => l.StartsWith(hurt.Name) && l.Contains("full heal")), "G:half rested");
                r.Intel = 100; g.BuyFor(0, hurt); Is(hurt.Hp == hurt.MaxHp, "G:treated");
                hurt.Wound = 1; hurt.Hp = half; fit.Hp = fit.MaxHp - 2; r.Squad.ForEach(u => { if (u != hurt && u != fit) u.Hp = u.MaxHp; });
                EventCatalog.Apply(r, new EventOutcome { Kind = EventOutcomeKind.HealSoldier, Amount = 3 }); Is(fit.Hp == fit.MaxHp && hurt.Hp == half, "G:an event healed somebody it could not");
            }
            // (F) the bots: a healthy bench is called up instead of paying; without one the best soldier is paid for first
            {
                var g = Shop(1, 100); var r = g._run; g.SetPolicy("search"); r.Squad[0].Wound = 3; r.AutoDeploy();
                Is(g.BotPatient(0) == null, "F:paid with a healthy soldier waiting"); g.BotSeats(); Is(r.Deployed.All(u => u.Wound == 0) && r.Deployed.Count == r.NextDeployCap, "F:the bench");
                g = Shop(8, 100); r = g._run; g.SetPolicy("search"); r.Squad[3].Wound = 1; r.Squad[4].Wound = 1; r.Squad[4].Rank = 5; r.AutoDeploy();
                Is(g.BotPatient(0) == r.Squad[4], "F:who is treated first");
                r.Intel = 0; Is(g.BotPatient(0) == null, "F:treated on credit"); g.BotSeats(); Is(r.Deployed.Count == 6, "F:a place left empty");
            }
        }
        catch (Exception e) { fails.Add(e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault()); }
        finally { BotTreat = bot; BuildOverride = built; }
        return fails.Count == 0 ? "STAKESTEST: PASS (a wound stays, halves HP, rests and is paid for by how bad it is; treated soldiers go; the slate costs intel; the bots know)"
            : "STAKESTEST: FAIL " + string.Join(" | ", fails.Take(6));
    }
}
