using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_EVENTWAYTEST: an event is met on the way to a mission (Run.MapRule 6). Red with SIGHTLINE_EVENTFIGHT=0.
    public static string EventWaySelfTest()
    {
        var fails = new List<string>(); void Is(bool ok, string what) { if (!ok) fails.Add(what); }
        float ui0 = Cfg.UiScale; int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile;
        // a barracks with an event among the ways on
        (Game g, MissionNode way, MissionNode at) Before(int seed, int intel, int rule = -1)
        {
            var g = new Game { NoPersist = true }; var r = g._run = new Run(); Util.Reseed(seed); r.Start(); r.MapSeed = seed; if (rule >= 0) r.MapRule = rule; r.GenerateMap(seed);
            if (r.Map.Find(n => n.Kind == NodeKind.Event) is not { } way || r.Map.Find(n => n.Next.Contains(way.Id)) is not { } at) return default;
            r.MapPos = at.Id; r.Mission = at.Mission; r.Intel = intel; r.AtBarracks = true; r.AutoDeploy(); g.Phase = Phase.Barracks; g._shopDone = true; return (g, way, at);
        }
        try
        {
            // ── every road is ten missions ──
            for (int seed = 1; seed <= 200; seed++) { var r = new Run(); r.MapSeed = seed; r.GenerateMap(seed); foreach (var n in r.Map.Where(n => n.Kind == NodeKind.Event)) Is(!n.NoFight && n.Faction != Faction.None && n.Intel == Run.BaseIntel(n.Mission) + n.TaskPay + Run.EventDiscount && n.Intel > 0, $"A:seed {seed}: no mission behind the event, pay {n.Intel}"); }
            // ── the situation, then its own mission ──
            int met = 0, open = 0, priced = 0, loads = 0;
            for (int seed = 1; seed <= 90 && fails.Count == 0; seed++)
            {
                var (g, way, at) = Before(seed, seed % 9); if (g == null) continue; var r = g._run; met++;
                var card = Hud.NodeHoverLines(r, way); Is(card[0].StartsWith("EVENT, THEN ") && card.Any(l => l.Contains($"pays {way.Intel} and not {way.Intel - Run.EventDiscount}")) && card.Any(l => l.Contains($"+{way.Intel} intel")), $"B:the node says {string.Join(" / ", card)}");
                string disk = SaveGame.Text(r); int had = r.Intel;
                g.ChooseNode(way.Id); Is(g._activeEvent != null && r.MapPos == at.Id && r.Mission == at.Mission && r.EventAt == way.Id, $"B:seed {seed}: no situation on the way"); if (g._activeEvent == null) break;
                // the prices are possible here, and a card that takes them from the pay says so
                var ev = g._activeEvent; int fund = had + way.Intel;
                foreach (var c in ev.Choices)
                {
                    int cost = EventCatalog.CostOf(c); if (cost == 0) continue;
                    bool gates = !EventCatalog.PrepDead(r, c) && (!ChoiceHas(c, EventOutcomeKind.CureScar) || r.Squad.Exists(u => u.Scars.Count > 0));
                    priced++; if (g.ChoiceLegal(c)) open++; Is(g.ChoiceLegal(c) == (cost <= fund && gates), $"C:{ev.Id} for {cost} with {had} and {way.Intel} to come");
                    Is(EventCatalog.PreviewOf(r, way, c).Contains("out of the pay") == (cost > had && cost <= fund), $"C:{ev.Id} says '{EventCatalog.PreviewOf(r, way, c)}'"); Is(c.Preview.Contains($"-{cost} intel"), $"C:{ev.Id} does not name its price");
                }
                // closed with the card open, or after the answer: the save is the arrival, and the same event stands there again
                if (met % 6 == 1)
                {
                    var back = SaveGame.FromText(disk); loads++; Is(back.EventAt < 0 && back.EventPay == 0 && back.MapRule == r.MapRule && back.Intel == had && back.NextNodes().Any(n => n.Id == way.Id && !n.NoFight && n.Intel == way.Intel && n.Card.Objective == way.Card.Objective && n.Faction == way.Faction), $"D:seed {seed}: loaded, the way on is another");
                    var h = new Game { NoPersist = true, Phase = Phase.Barracks }; h._run = back; h._shopDone = true; h.ChooseNode(way.Id); Is(h._activeEvent == ev, $"D:seed {seed}: loaded, another event");
                    h.ResolveEvent(ev.Choices.Length - 1); back.PendingPerks.Clear(); h.ChooseNode(way.Id); Is(back.MapPos == way.Id && h.Enemies.Count > 0, $"D:seed {seed}: loaded, it does not play on");
                }
                int pick = Array.FindIndex(ev.Choices, c => g.ChoiceLegal(c) && EventCatalog.CostOf(c) > 0); bool bet = pick < 0 && ev.Id == "profiteer";
                int cost2 = pick < 0 ? 0 : EventCatalog.CostOf(ev.Choices[pick]), owes = Math.Max(0, cost2 - had), stake = EventCatalog.Stake(r, way);
                if (bet) Is(stake == Math.Max(10, way.Intel) && EventCatalog.PreviewOf(r, way, ev.Choices[0]).Contains($"{stake} less"), "C:the bet does not name its stake");
                g.ResolveEvent(pick < 0 ? bet ? 0 : ev.Choices.Length - 1 : pick);
                Is(bet ? Math.Abs(r.EventPay) == stake && r.Intel == had : r.EventPay == -owes && (pick < 0 || r.Intel == had - (cost2 - owes)), $"B:{ev.Id}: the pay moves by {r.EventPay}, {owes} owed, intel {had} to {r.Intel}");
                Is(r.NextNodes() is [{ } only] && only.Id == way.Id && g.Phase == Phase.Barracks && r.MapPos == at.Id && r.EventMet, $"B:seed {seed}: the way on is not the mission");
                card = Hud.NodeHoverLines(r, way); Is(card[0].StartsWith("THE MISSION") && !card.Any(l => l.Contains("a situation")) && card.Any(l => l.StartsWith("The event:")) == (r.EventPay != 0), $"B:after it the node says {string.Join(" / ", card)}");
                r.PendingPerks.Clear(); int fee = r.EventPay; g.ChooseNode(way.Id);
                Is(r.MapPos == way.Id && r.EventAt < 0 && r.Mission == way.Mission && r.CurrentCard == way.Card && g.Enemies.Count > 0 && g._activeEvent == null, $"B:seed {seed}: no mission behind it");
                Is(SaveGame.FromText(SaveGame.Text(r)).EventPay == fee, "D:what the event took is not in the save");
                if (met < 12)
                {
                    had = r.Intel; bool lost = met % 4 == 3; g.EnterBarracks(lost ? "MISSION LOST" : null); int paid = r.Intel - had;
                    Is(r.EventPay == 0 && (lost ? paid == 0 : paid >= Math.Max(0, way.Intel + fee)), $"B:{ev.Id}: paid {paid} of {way.Intel}{fee:+0;-0}"); if (fee != 0 && !lost) Is(r.Report.Any(l => l.Contains("EVENT)")), $"B:{ev.Id}: the debrief does not say what the event took");
                }
            }
            Is(met > 40 && priced > 8 && open > 0 && loads > 5, $"VACUOUS:{met} events, {priced} priced answers, {open} open, {loads} loads");
            // ── every line of the card fits it at 120 % text: what it costs is never cut off ──
            {
                Cfg.UiScale = 1.2f; var (g, way, _) = Before(1, 0); way.Intel = 99; g._run.EventAt = way.Id;
                foreach (var ev in EventCatalog.All) foreach (var c in ev.Choices) { string says = EventCatalog.PreviewOf(g._run, way, c); float wide = Cfg.Measure(says, 10, 1f).X; Is(wide > 0 && wide <= Hud.EventTextW, $"F:{ev.Id} '{says}' is {wide:0} wide"); }
                Cfg.UiScale = ui0;
            }
            // ── the word beside an answer: GAMBLE where something is rolled, and only there ──
            foreach (var ev in EventCatalog.All) foreach (var c in ev.Choices)
            {
                var all = new[] { c.Outcome }.Concat(c.HasSecond ? new[] { c.Outcome2 } : Array.Empty<EventOutcome>()).Concat(c.HasThird ? new[] { c.Outcome3 } : Array.Empty<EventOutcome>()).ToList(); string word = Hud.ChoiceRisk(c).label;
                bool rolls = all.Any(o => o.Kind == EventOutcomeKind.GambleIntel || o.ChancePct is > 0 and < 100), stays = all.Any(o => o.Kind is EventOutcomeKind.AddHeat or EventOutcomeKind.WoundSoldier or EventOutcomeKind.GrantScar or EventOutcomeKind.ReleaseSoldier);
                Is(word == "GAMBLE" == rolls && (word == "LASTING COST") == (stays && !rolls), $"G:{ev.Id} '{c.Label}' is called {word}");
            }
            // ── the dossier names the force of the mission behind it and what it does to them, and it is that force ──
            {
                Cfg.UiScale = 1.2f; var dossier = EventCatalog.All.Single(e => e.Id == "informant").Choices[0]; var forces = new HashSet<Faction>();
                for (int s = 1; s <= 40; s++)
                {
                    var (g, way, _) = Before(s, 0); if (g == null) continue; var r = g._run; way.Intel = 99; r.EventAt = way.Id; string says = EventCatalog.PreviewOf(r, way, dossier); forces.Add(way.Faction);
                    Is(says.Contains($"{Run.FactionName(way.Faction)}: {PrepDoes(way.Faction)}") && says.Contains("-12 intel") && says.Contains("out of the pay") && Cfg.Measure(says, 10, 1f).X <= Hud.EventTextW, $"H:seed {s}: '{says}'");
                    r.Intel = 50; g._activeEvent = dossier.HasSecond ? EventCatalog.All.Single(e => e.Id == "informant") : null; g.ResolveEvent(0); Is(r.PrepFaction == way.Faction, $"H:seed {s}: prepared for {r.PrepFaction}, the mission is {way.Faction}");
                }
                Is(forces.Count == 3, $"VACUOUS:H {forces.Count} forces"); Cfg.UiScale = ui0;
            }
            // ── a choice that raises the heat says what the next rung brings, whole, at every text size ──
            {
                int said = 0;
                foreach (float ui in Display.UiScaleLevels) for (int h = Heat.Min; h <= Heat.Max; h++) foreach (var c in EventCatalog.All.SelectMany(e => e.Choices))
                {
                    Cfg.UiScale = ui; string says = EventCatalog.HeatSays(new Run { HeatLevel = h }, c); Is(says == null == !EventCatalog.RaisesHeat(c), $"J:'{c.Label}' at heat {h}: '{says}'"); if (says == null) continue; said++;
                    Is(h >= Heat.Max || says.Contains($"HEAT {h + 1}") && (h < 0 || says.Contains(Heat.Card(Heat.Mods[h], GameMode.Campaign))), $"J:heat {h}: '{says}'"); var l = Hud.RungLines(says); Is(l.Count <= 2 && string.Join(" ", l) == says && l.TrueForAll(t => Hud.FitsWidth(t, 12, Hud.EventTextW)), $"J:text {ui}, heat {h}: {l.Count} lines: '{says}'");
                }
                Is(said > 20, $"VACUOUS:J {said}"); Cfg.UiScale = ui0;
            }
            // ── a campaign begun before keeps its events ──
            {
                Game g = null; MissionNode way = null, at = null; for (int s = 1; g == null; s++) (g, way, at) = Before(s, 4, 5);
                g._run = SaveGame.FromText(SaveGame.Text(g._run)); var r = g._run; way = r.Map[way.Id]; Is(r.MapRule == 5 && way.NoFight && way.Intel == 0 && Hud.NodeHoverLines(r, way)[0].Contains("UNKNOWN SIGNAL"), "E:an older map has changed");
                g.ChooseNode(way.Id); var ev = g._activeEvent; Is(ev != null && r.MapPos == way.Id && r.EventAt < 0 && r.Mission == way.Mission && ev.Choices.All(c => EventCatalog.PreviewOf(r, way, c) == c.Preview && (EventCatalog.CostOf(c) <= 4 || !g.ChoiceLegal(c))), "E:an event of an older map has changed");
                g.ResolveEvent(ev.Choices.Length - 1); var on = r.NextNodes(); Is(on.Count > 0 && on.All(n => n.Mission == way.Mission + 1), "E:the way on from it"); r.PendingPerks.Clear(); g.ChooseNode(on.First(n => !n.NoFight).Id); Is(g.Enemies.Count > 0, "E:it does not play on");
            }
        }
        finally { Cfg.UiScale = ui0; Cfg.SetBoard(w0, h0, t0); Combat.EndMission(null); }
        return fails.Count == 0 ? "EVENTWAYTEST: PASS (an event has its mission behind it, the node and the card say so and what it costs, prices can be paid out of that mission, saves of both rules play on)"
            : "EVENTWAYTEST: FAIL " + string.Join(", ", fails.Take(12));
    }
}
