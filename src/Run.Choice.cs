using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Sightline;

/// WHAT THE CAMPAIGN MAP OFFERS, counted. SIGHTLINE_MAPCHOICE=<seeds> prints it: every map of that many seeds,
/// every step of 40 random roads through each. No window, no draw from Util.Rng.
public static class MapChoice
{
    public sealed class Tally
    {
        readonly Dictionary<string, (double Sum, double N)> _d = new();
        public readonly List<string> Order = new();
        public void Add(string key, double v, double n = 1)
        {
            if (!_d.TryGetValue(key, out var t)) Order.Add(key);
            _d[key] = (t.Sum + v, t.N + n);
        }
        public void Add(string key, bool yes) => Add(key, yes ? 1 : 0);
        public double this[string key] => _d.TryGetValue(key, out var t) && t.N > 0 ? t.Sum / t.N : 0;
    }

    /// What the player reads under a node.
    static string Shown(MissionNode n, Run r) => n.NoFight ? "EVENT" : Game.PlaysAs(n.Card.Objective, n.Mission, r).ToString();
    static bool Pitched(MissionNode n) => !n.NoFight && Run.IsKillObjective(n.Card.Objective);

    public static Tally Measure(int seeds, int act, int roads = 40)
    {
        var t = new Tally(); var buildings = new HashSet<string>(); int last = Run.MaxMissions - 1;
        for (int i = 0; i < seeds; i++)
        {
            int seed = (int)(Util.Hash3(i, 0x3A9, act) & 0x7ffffffe) + 1;
            var run = new Run { Act = act, MapSeed = seed }; run.GenerateMap(seed);
            var by = run.Map.GroupBy(n => n.Col).OrderBy(g => g.Key).Select(g => g.ToList()).ToList();
            // the easiest and the hardest road: the least and the most of something from START to BOSS, both left out
            double Best(Func<MissionNode, double> cost)
            {
                var c = new double[run.Map.Count];
                foreach (var n in Enumerable.Reverse(run.Map)) c[n.Id] = (n.Col > 0 && n.Col < last ? cost(n) : 0) + (n.Next.Count > 0 ? n.Next.Min(x => c[x]) : 0);
                return c[0];
            }
            static double One(bool b) => b ? 1 : 0;
            t.Add("dodger: fewest ELITEs on a road", Best(n => One(n.Kind == NodeKind.Elite)));
            t.Add("dodger: fewest PITCHED on a road", Best(n => One(Pitched(n))));
            t.Add("dodger: fewest ELITE or PITCHED", Best(n => One(n.Kind == NodeKind.Elite || Pitched(n))));
            t.Add("dodger: maps with a road of none", Best(n => One(n.Kind == NodeKind.Elite || Pitched(n))) == 0);
            t.Add("dodger: fewest fights on a road", Best(n => One(!n.NoFight)));
            t.Add("map: ELITE nodes", run.Map.Count(n => n.Kind == NodeKind.Elite));
            t.Add("map: PITCHED nodes, start and boss left out", run.Map.Count(n => n.Col > 0 && n.Col < last && Pitched(n)));
            foreach (var n in run.Map.Where(n => n.Col > 0 && n.Col < last && !n.NoFight)) foreach (var o in Enum.GetValues<Objective>()) { t.Add("node mix " + o, n.Card.Objective == o); if (n.Col == 1) t.Add("mission 2 mix " + o, n.Card.Objective == o); }

            var rng = new Random(seed ^ 0x5151);
            for (int w = 0; w < roads; w++)
            {
                var at = run.Map[0]; var road = new List<MissionNode> { at }; int forced = 0, forced5 = 0;
                while (at.Next.Count > 0)
                {
                    run.MapPos = at.Id; var next = run.NextNodes(); int step = at.Col + 1;
                    if (step < last)            // the way to the boss is one by design
                    {
                        for (int k = 1; k <= 3; k++) { t.Add($"steps with {k} to choose from", next.Count == k); t.Add($"step {step} with {k}", next.Count == k); }
                        if (next.Count == 1) { forced++; if (step <= 5) forced5++; }
                        bool obj = next.Select(n => Shown(n, run)).Distinct().Count() > 1, kind = next.Select(n => n.Kind).Distinct().Count() > 1;
                        t.Add("steps with a choice of task or kind", next.Count > 1 && (obj || kind));
                        if (next.Count > 1)
                        {
                            t.Add("offers: two alike in task", next.Select(n => Shown(n, run)).Distinct().Count() < next.Count);
                            t.Add("offers: all the same task", !obj);
                            t.Add("offers: kinds differ", kind);
                            t.Add("offers: factions differ", next.Select(n => n.Faction).Distinct().Count() > 1);
                            t.Add("offers: pay differs by 6 or more", next.Max(n => n.Intel) - next.Min(n => n.Intel) >= 6);
                            // two of one kind: what they cost and what they pay have to differ, and the same way
                            var twos = next.SelectMany(a => next.Where(b => b.Id > a.Id && a.Kind == b.Kind && !a.NoFight).Select(b => (a, b))).ToList();
                            t.Add("offers: two of a kind, a class and a pay", twos.Any(p => Pitched(p.a) == Pitched(p.b) && p.a.Intel == p.b.Intel));
                            foreach (var (a, b) in twos)
                            {
                                int d = (Run.TaskCost(a.Card.Objective, a.Mission, act) - Run.TaskCost(b.Card.Objective, b.Mission, act)) * (a.Intel - b.Intel);
                                t.Add("two of a kind: the dearer task pays more", d > 0);
                            }
                            t.Add("offers: PITCHED against TASKED", next.Any(Pitched) && next.Any(n => !n.NoFight && !Pitched(n)));
                        }
                    }
                    at = next[rng.Next(next.Count)]; road.Add(at);
                }
                t.Add("roads: 3 or more of the first 5 steps forced", forced5 >= 3);
                t.Add("roads: forced steps of 8", forced);
                var fights = road.Where(n => !n.NoFight).ToList(); var names = fights.Select(n => Shown(n, run)).ToList();
                bool twice = false, thrice = false;
                for (int k = 1; k < names.Count; k++) { t.Add("fights with the task of the fight before", names[k] == names[k - 1]); twice |= names[k] == names[k - 1]; }
                for (int k = 0; k + 6 <= names.Count; k++) thrice |= names.Skip(k).Take(6).GroupBy(x => x).Any(g => g.Count() >= 3);
                t.Add("roads: a task twice running", twice);
                t.Add("roads: a task three times in some six", thrice);
                t.Add("roads: a task three times in the first six", names.Take(6).GroupBy(x => x).Any(g => g.Count() >= 3));
                t.Add("roads: DEFEND three times in the first six", names.Take(6).Count(x => x == "Defend") >= 3);
                t.Add("roads: DEFENDs", names.Count(x => x == "Defend"));
                t.Add("roads: different tasks", names.Distinct().Count());
                t.Add("roads: fights", fights.Count);
                t.Add("roads: ELITEs", fights.Count(n => n.Kind == NodeKind.Elite));
                t.Add("roads: SUPPLYs", fights.Count(n => n.Kind == NodeKind.Supply));
                t.Add("roads: PITCHED, start and boss left out", fights.Count(n => n.Col > 0 && n.Col < last && Pitched(n)));
                t.Add("roads: intel for clearing", fights.Sum(n => n.Intel)); t.Add("fights: intel each", fights.Sum(n => n.Intel), fights.Count);
                if (!Acts.Of(act).Towers) continue;
                string[] prev = null; int pairs = 0; bool firstSame = false; static IEnumerable<string> Middle(string[] b) => b.Skip(1).SkipLast(1).Where(x => !Mission.IsVault(x));
                foreach (var n in fights.Where(n => n.Col < last))
                {
                    var b = Mission.TowerFloorNames(seed, n.Mission, n.Card.Objective, act, run.MapRule); if (b == null) continue;
                    buildings.Add(string.Join(">", b));
                    if (prev != null)
                    {
                        bool same = b.SequenceEqual(prev); if (++pairs == 1) firstSame = same;
                        t.Add("towers: same building as the last", same); t.Add("towers: the room under the roof of the last", Mission.IsVault(b[^2]) && b[^2] == prev[^2]);
                        if (Middle(b).Any() && Middle(prev).Any()) t.Add("towers: shares an ordinary floor with the last", Middle(b).Intersect(Middle(prev)).Any());
                    }
                    prev = b;
                }
                t.Add("towers: the first two the same", firstSame);
            }
        }
        if (Acts.Of(act).Towers) t.Add("towers: different buildings, the roof finale left out", buildings.Count);
        return t;
    }

    public static string Report(int seeds)
    {
        var acts = Acts.All.Select(a => a.Number).ToArray(); var all = acts.Select(a => Measure(seeds, a)).ToArray();
        var sb = new StringBuilder($"MAPCHOICE: {seeds} maps an act, 40 random roads each\n");
        foreach (var k in all.SelectMany(t => t.Order).Distinct()) sb.AppendLine($"  {k,-52} " + string.Join("  ", all.Select(t => t.Order.Contains(k) ? $"{t[k],8:0.000}" : "       -")));
        return sb.ToString();
    }

    /// SIGHTLINE_MAPCHOICETEST. Red under SIGHTLINE_MAPRULE=0.
    public static string SelfTest()
    {
        const int Seeds = 400; var fails = new List<string>(); void Must(bool ok, string what) { if (!ok) fails.Add(what); }
        // ── the map: the old one with more ways and other tasks, no more and no fewer of anything that is hard or that pays ──
        int extra = 0, retold = 0, mets = 0;
        for (int i = 0; i < Seeds; i++)
        {
            int seed = 1000 + i * 7919; var was = new Run { MapRule = 0 }; was.GenerateMap(seed); var now = new Run(); now.GenerateMap(seed);
            Must(was.Map.Count == now.Map.Count, $"seed {seed}: another number of nodes"); if (was.Map.Count != now.Map.Count) break;
            foreach (var (a, b) in was.Map.Zip(now.Map))
            {
                if (b.Kind == NodeKind.Event && !b.NoFight) { Must((a.Col, a.Row, a.Kind) == (b.Col, b.Row, b.Kind) && b.Faction != Faction.None && b.Card is { EnemyDelta: 0, StatDelta: 0, Reward: RewardKind.None } && b.TaskPay != null, $"seed {seed} node {a.Id}: an event without its mission"); mets++; }
                else Must((a.Col, a.Row, a.Kind, a.Faction, a.Card.ModName, a.Card.EnemyDelta, a.Card.StatDelta, a.Card.Reward) == (b.Col, b.Row, b.Kind, b.Faction, b.Card.ModName, b.Card.EnemyDelta, b.Card.StatDelta, b.Card.Reward), $"seed {seed} node {a.Id}: not the node it was");
                Must(b.Next.Take(a.Next.Count).SequenceEqual(a.Next), $"seed {seed} node {a.Id}: an old way is gone");
                Must(b.Next.Distinct().Count() == b.Next.Count && b.Next.All(x => now.Map[x].Col == b.Col + 1), $"seed {seed} node {a.Id}: a way that leads nowhere");
                Must(b.Intel == (b.NoFight ? 0 : Run.NodeIntel(b)), $"seed {seed} node {a.Id}: the pay is not the pay of its task");
                Must(b.Next.Skip(a.Next.Count).All(x => now.Map[x].Kind != NodeKind.Event), $"seed {seed} node {a.Id}: a new way leads to an event");
                extra += b.Next.Count - a.Next.Count; if (a.Card.Objective != b.Card.Objective) retold++;
            }
        }
        Must(extra > 0 && retold > 0, "the new rule changes nothing"); Must(Run.NewMapRule < 6 || mets > 300, $"{mets} events with a mission behind them");
        // ── what a road through it is like ──
        int rule = Run.NewMapRule; var said = new List<string>();
        foreach (int act in Acts.All.Select(a => a.Number))
        {
            Tally was, now; try { Run.NewMapRule = 0; was = Measure(Seeds, act, 10); } finally { Run.NewMapRule = rule; }
            now = Measure(Seeds, act, 10); string at = $"act {act}: ";
            void Under(string key, double top) => Must(now[key] <= top, $"{at}{key} {now[key]:0.000}, not under {top}");
            void Level(string key, double by) => Must(Math.Abs(now[key] - was[key]) <= by, $"{at}{key} {was[key]:0.000} before, {now[key]:0.000} now");
            Under("steps with 1 to choose from", 0.05); Under("offers: all the same task", 0.01); Under("offers: two alike in task", 0.03);
            Under("roads: a task twice running", 0.05); Under("roads: a task three times in the first six", 0.10);
            Under("dodger: maps with a road of none", 0);
            Level("dodger: fewest ELITE or PITCHED", 0.15);
            // rule 6: an event is on the way to a mission, so a road has a mission in every column and the tasks are dealt to more of them
            double more = rule > 5 ? now["roads: fights"] / was["roads: fights"] : 1; const string onMap = "map: PITCHED nodes, start and boss left out", onRoad = "roads: PITCHED, start and boss left out";
            Must(Math.Abs(now[onMap] / more - was[onMap]) <= 0.4, $"{at}{onMap} {was[onMap]:0.000} before, {now[onMap]:0.000} now"); Must(Math.Abs(now[onRoad] / more - was[onRoad]) <= 0.25, $"{at}{onRoad} {was[onRoad]:0.000} before, {now[onRoad]:0.000} now");
            Level("roads: ELITEs", 0.1); Level("roads: SUPPLYs", 0.1); Level("roads: DEFENDs", 0.2); if (rule > 5) Must(now["roads: fights"] == Run.MaxMissions, $"{at}{now["roads: fights"]:0.000} missions on a road"); else { Level("roads: fights", 0.3); Level("fights: intel each", 0.3); }
            // rule 5: what is on offer from one node differs in what it costs and pays, and a road pays what it did by rule 4
            Under("offers: two of a kind, a class and a pay", 0.03);
            Must(now["two of a kind: the dearer task pays more"] >= 0.95, $"{at}the dearer of two of a kind pays more in {now["two of a kind: the dearer task pays more"]:P0} only");
            if (rule > 4)
            {
                // the card names the task that is played, on boards of the size a campaign has: it is that one it is paid for
                bool curve = Game.BoardCurve; int stolen = 0; Game.BoardCurve = true;
                try
                {
                    for (int seed = 1; seed <= 100; seed++)
                    {
                        var run = new Run { Act = act, MapSeed = seed }; run.GenerateMap(seed);
                        foreach (var n in run.Map.Where(n => n.TaskPay != null))
                        {
                            var played = Game.PlaysAs(n.Card.Objective, n.Mission, run); if (played == Objective.Steal) stolen++;
                            Must(Run.TaskCost(played, n.Mission, act) == Run.CostStep(n), $"{at}seed {seed} mission {n.Mission}: a {played} paid by step {Run.CostStep(n)}");
                        }
                    }
                }
                finally { Game.BoardCurve = curve; }
                Must(stolen > 20, $"{at}vacuous, {stolen} STEALs");
                Tally four; try { Run.NewMapRule = 4; four = Measure(Seeds, act, 10); } finally { Run.NewMapRule = rule; }
                const string road = "roads: intel for clearing"; Must(Math.Abs(now[road] / four[road] - 1) <= (rule > 5 ? 0.05 : 0.03), $"{at}a road pays {now[road]:0}, by rule 4 {four[road]:0}");
                said.Add($"a kind, a class and a pay {four["offers: two of a kind, a class and a pay"]:P0} to {now["offers: two of a kind, a class and a pay"]:P0}, a road pays {four[road]:0} and {now[road]:0}");
            }
            bool gone = Acts.Of(act).Towers;
            Must(gone ? now["node mix Sabotage"] == 0 : now["node mix Sabotage"] is > 0.08 and < 0.15, $"{at}{now["node mix Sabotage"]:P0} of the nodes are a SABOTAGE");
            Must(!gone || now["node mix Hack"] > was["node mix Hack"] + 0.05 && Math.Abs(now["node mix Rescue"] - was["node mix Rescue"]) < 0.03, at + "HACK did not get its places, or RESCUE did");
            if (Acts.Of(act).Towers)
            {
                Under("towers: same building as the last", 0.001); Under("towers: the room under the roof of the last", 0.001); Under("towers: shares an ordinary floor with the last", 0.45);
                Must(now["towers: different buildings, the roof finale left out"] >= 45, at + "too few buildings");
            }
            said.Add($"act {act} forced {was["steps with 1 to choose from"]:P0} to {now["steps with 1 to choose from"]:P0}, a task twice running {was["roads: a task twice running"]:P0} to {now["roads: a task twice running"]:P0}");
        }
        // ── the second try of a mission is another building ──
        for (int i = 0; i < Seeds; i++) for (int m = 1; m < Run.MaxMissions; m++)
        {
            var o = m == 1 ? Objective.Eliminate : Objective.Hack; if (Mission.TowerFloors(m, o, i * 31 + 1, 2) is 0 or 3 && m > 1) continue;     // a task on three floors is always the strongroom
            Must(!Mission.TowerFloorNames(i * 31 + 1, m, o, 2, Run.NewMapRule).SequenceEqual(Mission.TowerFloorNames(i * 31 + 1, m, o, 2, Run.NewMapRule, true)), $"seed {i * 31 + 1} mission {m}: the second try is in the same building");
        }
        fails.AddRange(SaveGame.MapRuleFails());
        return fails.Count == 0 ? $"MAPCHOICETEST: PASS ({string.Join("; ", said)})" : $"MAPCHOICETEST: FAIL ({fails.Count})\n  " + string.Join("\n  ", fails.Take(12));
    }
}
