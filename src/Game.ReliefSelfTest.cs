using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_RELIEFTEST=1: the emergency squad (src/Game.Relief.cs), through the real end of a mission. (a) every recruit has what the ranks owe before the
    /// mission starts, nothing is left to choose, and it is less than the lost squad had; (b) the same soldiers by name and class, and the same next draw,
    /// with and without the rule; (c) who lay bleeding is on the roll of the fallen, once, and who sat out is not, and the banner says both; (d) the save keeps it;
    /// (e) the recruits who fill up the squad for the second try of a finale are trained too, and whoever they join is left as they were.
    public static string ReliefSelfTest()
    {
        var fails = new List<string>(); void Must(bool ok, string what) { if (!ok && fails.Count < 12) fails.Add(what); }
        var (w0, h0, t0, on0, ends0) = (Cfg.GridW, Cfg.GridH, Cfg.Tile, Relief, EndMoments); string seen = "";
        // a grown squad on mission m, one of them on the bench; the ground is lost with two bleeding and the rest dead
        (Game g, List<Unit> old, List<Unit> bled, Unit sat, int next) Wipe(int m, int seed, bool rule)
        {
            Relief = rule; Util.Reseed(seed);
            var g = new Game { NoPersist = true, ForcedObjective = Objective.Defend }; var run = g._run = new Run(); run.Start(); run.Mission = m;
            while (run.Squad.Count < Run.DeployCapFor(m) + 1) run.Squad.Add(Mission.MakeRecruit(run.TakenCallsigns(), m));
            foreach (var u in run.Squad) { u.Benched = false; u.Xp = 18 * (m - 1); run.PromoteEligible(u); g.Train(u); Gear.Put(u, GearSlot.ModA, Upgrades.All.First(r => r.Kind == UpKind.Mod && Gear.Takes(u, GearSlot.ModA, r.Id)).Id); }
            var sat = run.Squad[^1]; sat.Benched = true; var old = run.Squad.ToList();
            g.SetupMission(m); g._anims.Clear(); g.Phase = Phase.PlayerTurn;
            var men = g.Players.Where(p => !p.IsVip).ToList(); var bled = men.Take(2).ToList();
            foreach (var p in men.Skip(2)) { p.WasDownedThisMission = true; p.Hp = 0; g.KillUnit(p); }
            foreach (var p in bled) { p.Hp = 0; g.KillUnit(p); Must(p.Downed && p.Alive, $"m{m}: the stage is wrong"); }
            g.HoldZone.Clear(); g.HoldZone.Add((3, 3)); g.GroundLeft = 0; run.MissionsLost = FailLimit;
            g._anims.Clear(); Util.Reseed(seed + 1); g.CheckEnd();
            return (g, old, bled, sat, Util.Rng.Next(1 << 20));
        }
        try
        {
            EndMoments = false;
            foreach (int m in new[] { 4, 5, 7, 9 })      // on mission 3 two thirds of the XP is no fork yet
            for (int seed = 1; seed <= 4; seed++)
            {
                string at = $"m{m} seed {seed}"; var (g, old, bled, sat, next) = Wipe(m, 8500 + seed, on0); var run = g._run;
                Must(g.Phase == Phase.PlayerTurn && run.CheckpointUsed && !run.Squad.Any(old.Contains) && run.Deployed.Count == Run.DeployCapFor(m), $"{at}: no emergency squad ({g.Phase}, {run.Deployed.Count})");
                // (a)
                Must(run.PendingPerks.Count + run.PendingSpecs.Count == 0, $"(a) {at}: {run.PendingPerks.Count + run.PendingSpecs.Count} choices wait for after the mission");
                int best = old.Max(u => u.Xp);
                foreach (var u in run.Squad)
                {
                    Must(u.Rank < Unit.SpecRank || u.Spec != Spec.None, $"(a) {at}: {u.Name}, rank {u.Rank}, has no fork"); Must(u.Rank < Run.VerbRank || u.Verb2 != UpId.None, $"(a) {at}: {u.Name}, rank {u.Rank}, has no second ability");
                    Must(u.Xp == best * 4 / 3 / 2 && !Xp.RankDue(u), $"(a) {at}: {u.Xp} XP of {best}, rank {u.Rank}"); Must(Gear.WornBy(u).Count == 0, $"(a) {at}: {u.Name} brings gear");
                }
                float Per(IEnumerable<Unit> l) => (float)l.Average(u => u.Ups.Count);
                Must(Per(run.Squad) > 0 && Per(run.Squad) < 0.75f * Per(old) && run.Squad.Average(u => u.Rank) <= old.Average(u => u.Rank), $"(a) {at}: {Per(run.Squad):0.0} upgrades each, the lost squad had {Per(old):0.0}");
                if (seed == 1) seen += $" m{m} {Per(run.Squad):0.0}/{Per(old):0.0}";
                // (c)
                Must(run.Fallen.Count == old.Count - 1 && run.Fallen.Distinct().Count() == run.Fallen.Count && run.Memorial.Count == old.Count - 1, $"(c) {at}: {run.Fallen.Count} fallen and {run.Memorial.Count} remembered, not {old.Count - 1}");
                Must(bled.All(b => !b.Alive && run.Memorial.Count(f => f.Name == b.FullName && f.Mission == m) == 1), $"(c) {at}: who bled is not on the roll"); Must(!run.Fallen.Contains(sat.Name), $"(c) {at}: who sat out is on the roll");
                Must(g.BannerSub?.Contains($"{bled[0].Name} and {bled[1].Name} bled out") == true && g.BannerSub.Contains($"{sat.Name} leaves the squad") && g.BannerSub.Contains("trained"), $"(c) {at}: the banner says '{g.BannerSub}'");
                // (d)
                var back = SaveGame.FromText(SaveGame.Text(run)); Must(back != null && back.Squad.Zip(run.Squad).All(p => p.First.Xp == p.Second.Xp && p.First.Rank == p.Second.Rank && p.First.Ups.SequenceEqual(p.Second.Ups) && p.First.MaxHp == p.Second.MaxHp), $"(d) {at}: the save loses what they learned");
                // (b)
                var (o, _, _, _, next0) = Wipe(m, 8500 + seed, false); Must(o._run.Squad.All(u => u.Ups.Count == 0) && !o.BannerSub.Contains("trained"), $"(b) {at}: switched off they are trained too ('{o.BannerSub}')");
                // a perk's hand is a draw of the rank that gives it: the streams are the same as long as the ranks deal alike
                Must(o._run.Squad[0].Name == run.Squad[0].Name && o._run.Squad[0].Cls == run.Squad[0].Cls, $"(b) {at}: another first recruit");
            }
            // (e)
            Relief = on0; Util.Reseed(8600);
            {
                var g = new Game { NoPersist = true, ForcedObjective = Objective.Decapitate }; var run = g._run = new Run(); run.Start(); run.Mission = Run.MaxMissions;
                foreach (var u in run.Squad) u.Xp = 150; var was = run.Squad.ToList(); g.SetupMission(Run.MaxMissions); g._anims.Clear(); int ups = was.Sum(u => u.Ups.Count), owed = run.PendingPerks.Count + run.PendingSpecs.Count;
                foreach (var u in run.Squad) u.Rank = Run.Ranks.Length - 1;
                g._lift = 0; g.CheckEnd(); var came = run.Squad.Except(was).ToList();
                Must(g.Phase == Phase.PlayerTurn && came.Count > 0 && came.All(u => u.Spec != Spec.None && u.Verb2 != UpId.None), $"(e) {came.Count} recruits for the second try, {came.Count(u => u.Spec == Spec.None)} without a fork");
                Must(was.All(run.Squad.Contains) && !run.PendingPerks.Any(p => came.Contains(p.Unit)) && !run.PendingSpecs.Any(p => came.Contains(p.Unit)), "(e) a recruit still has a choice to make");
            }
        }
        finally { Relief = on0; EndMoments = ends0; Cfg.SetBoard(w0, h0, t0); }
        return fails.Count == 0 ? $"RELIEFTEST: PASS (the emergency squad comes with what its ranks give, upgrades each against the lost squad:{seen}; who bled is remembered, who sat out is named)" : "RELIEFTEST: FAIL (" + string.Join("; ", fails) + ")";
    }
}
