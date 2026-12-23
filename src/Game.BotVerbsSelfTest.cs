using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_BOTVERBTEST — the search prices the signature verbs without touching the board, uses
    /// each of them, and the build policies are different players. Red: SIGHTLINE_BOTVERBS=0.
    public static string BotVerbsSelfTest()
    {
        var fails = new List<string>();
        bool curve = BoardCurve, vis = Vision.Enabled, verbs = BotVerbs; string bo = BuildOverride;
        try
        {
            // (A) scoring is a read. Every soldier's verb is priced at every decision of real missions
            // and the full unit state, statuses and marks included, must come back untouched.
            int priced = 0, dirty = 0; var used = new Dictionary<AbilityKind, int>();
            string State(Game g) => string.Join(";", g.Players.Concat(g.Enemies).Select(u =>
                $"{u.X},{u.Y},{u.Hp},{u.Ammo},{u.ActionsLeft},{u.AbilityCd},{u.Pinned},{u.Marked},{u.MarkedByHeadhunter},{u.OnOverwatch},{u.Hunkered},{u.FiredFromConcealment},{u.FiredThisTurn},{u.MovedAfterFire}"));
            string[] classes = { "ASSAULT", "RANGER", "SHARPSHOOTER", "GUNNER", "CORPSMAN" };
            // twenty missions, then on until every verb was seen: MARK is a rare pick (about 1 mission in 15 with rooms)
            for (int s = 0; s < 60 && (s < 20 || classes.Any(c => !used.ContainsKey(Unit.AbilityKindFor(c)))); s++)
            {
                var g = StageMission("search", 4, 71000 + s, Objective.Eliminate);
                var men = g.Players.Where(p => !p.IsVip).ToList();
                men[s % men.Count].Cls = "CORPSMAN";            // the founding squad has none
                foreach (var p in men) p.Hp = Math.Max(1, p.MaxHp - 3);
                var cds = new Dictionary<Unit, int>();
                g.RunFrames(9, q =>
                {
                    foreach (var p in q.Players)
                    {
                        if (cds.TryGetValue(p, out int was) && p.AbilityCd > was) used[p.Ability] = used.GetValueOrDefault(p.Ability) + 1;
                        cds[p] = p.AbilityCd;
                    }
                    if (q._anims.Count > 0 || q.Phase != Phase.PlayerTurn || !q.SearchEngaged()) return;
                    var squad = q.Players.Where(p => p.CanAct && !p.IsVip).ToList();
                    foreach (var u in squad)
                    {
                        string before = State(q);
                        var cm = q.Grid.CostMap(u.X, u.Y, (x, y) => q.IsOccupiedByOther(x, y, u), out _, u.MoveBudget);
                        var tiles = new List<(int, int, int, float, float)>();
                        for (int x = 0; x < q.Grid.W; x++) for (int y = 0; y < q.Grid.H; y++)
                            if (cm[x, y] >= 0) tiles.Add((x, y, cm[x, y] == 0 ? 0 : 1, 0f, 0f));
                        q.SearchVerbs(u, squad, tiles, 0f, (_, _, _, _, _) => priced++);
                        if (State(q) != before) dirty++;
                    }
                });
            }
            if (priced < 200) fails.Add($"A:only {priced} candidates were priced");
            if (dirty > 0) fails.Add($"A:pricing changed the board {dirty} times");
            // (B) each verb is really used
            foreach (var c in classes)
                if (used.GetValueOrDefault(Unit.AbilityKindFor(c)) == 0) fails.Add($"B:{Unit.AbilityKindFor(c)} was never used");

            // (C) greedy does not come here
            {
                List<int> Trace(bool on)
                {
                    BotVerbs = on;
                    var g = StageMission("greedy", 4, 71100, Objective.Eliminate); var t = new List<int>();
                    for (int i = 0; i < 6; i++) { g.RunFrames(1); t.Add(g.BoardHash()); }
                    return t;
                }
                if (!Trace(true).SequenceEqual(Trace(false))) fails.Add("C:the flag changed the greedy player");
                BotVerbs = verbs;
            }

            // (D) the build policies: focus takes the shared tag, none declines, random is neither, and none
            // of the three draws from the gameplay stream
            {
                var g = StageMission("search", 4, 71200, Objective.Eliminate);
                var u = g._run.Squad.First(p => p.Cls == "GUNNER" || !p.IsVip);
                u.Cls = "GUNNER"; u.Perks.Clear(); u.Perks.Add(Perk.Reflexes); u.Perks.Add(Perk.Guardian);
                Perk Take(string policy, Perk a, Perk b)
                {
                    BuildOverride = policy; int n = u.Perks.Count;
                    g._run.PendingPerks.Clear(); g._run.PendingPerks.Add(new PerkOffer { Unit = u, A = a, B = b });
                    g.ChoosePerk(0);
                    if (u.Perks.Count == n) return (Perk)(-1);
                    var got = u.Perks[^1]; u.Perks.RemoveAt(u.Perks.Count - 1); return got;
                }
                Util.Reseed(5); int next = Util.RandInt(0, 1 << 20); Util.Reseed(5);
                var focus = Take("focus", Perk.Siegebreaker, Perk.Hardened);
                if (focus != Perk.Hardened) fails.Add($"D:focus took {focus}");
                if ((int)Take("none", Perk.Siegebreaker, Perk.Hardened) != -1) fails.Add("D:none took a perk");
                var rnd = Enumerable.Range(0, 40).Select(_ => Take("random", Perk.Siegebreaker, Perk.Breaker)).Distinct().Count();
                if (rnd != 2) fails.Add("D:random always takes the same slot");
                if (Util.RandInt(0, 1 << 20) != next) fails.Add("D:a build policy drew from the gameplay stream");
            }
        }
        finally { BoardCurve = curve; Vision.Enabled = vis; BotVerbs = verbs; BuildOverride = bo; Util.Reseed(0); }
        return fails.Count == 0 ? "BOTVERBTEST: PASS" : "BOTVERBTEST: FAIL " + string.Join(" | ", fails);
    }
}
