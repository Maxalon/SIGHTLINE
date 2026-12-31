using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_WAYHELDTEST: the second pod waits at the way out (src/Mission.Garrison.cs) and the squad lands nearer to the task.
    /// Red with SIGHTLINE_WAYHELD=0, SIGHTLINE_WAYWALKER=0 and SIGHTLINE_WAYNEAR=0.
    public static string WayHeldSelfTest()
    {
        var fails = new List<string>(); void Is(bool ok, string what) { if (!ok && fails.Count < 12) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, vis0 = Vision.Enabled; int held0 = Mission.WayHeld;
        int boards = 0, held = 0, walkers = 0, far = 0; var sums = new Dictionary<string, (float was, float now)>();
        void Walk(Game g) { g._patrolled = false; g.PatrolStep(); while (g._anims.Count > 0) { var a = g._anims[0]; g._anims.RemoveAt(0); if (a is MoveStepAnim q) { (q.Unit.X, q.Unit.Y) = (q.Tx, q.Ty); q.Unit.SyncPos(); } } g.PatrolStep(); }
        try
        {
            BoardCurve = true; Vision.Enabled = false;
            // ── A: the boards. Nobody is added, the pod stands round the way out, and somebody is still on the ground before the task ──
            foreach (var o in new[] { Objective.Steal, Objective.Rescue, Objective.Hack, Objective.Sabotage }) for (int m = 3; m <= Run.MaxMissions; m++) for (int s = 0; s < 6; s++)
            {
                Mission.WayHeld = 0; var old = StageBoard(6100 + s * 20 + m, m, o); int pods = old.Enemies.Where(e => e.PodId >= 0).Select(e => e.PodId).Distinct().Count(); int most = old.Enemies.GroupBy(e => e.PodId).Max(q => q.Count());
                Mission.WayHeld = held0; var g = StageBoard(6100 + s * 20 + m, m, o); string at = $"{o} m{m} seed {s}";
                Is(old.Enemies.Count == g.Enemies.Count, $"{at}: {g.Enemies.Count} hostiles, not {old.Enemies.Count}"); Is(g.Enemies.Select(e => (e.X, e.Y)).Distinct().Count() == g.Enemies.Count, $"{at}: two on one tile");
                Is(!old.Enemies.Any(old.HoldsTheExit), $"{at}: held with the rule off");
                var there = g.Enemies.Where(g.HoldsTheExit).ToList(); boards++;
                if (m < 4 || m >= Run.MaxMissions || o is Objective.Rescue or Objective.Sabotage || Atlas.Tall || !BigBoard) { Is(there.Count == 0, $"{at}: held where it should not be"); continue; }
                if (pods < 2 || Mission.AppliedDeploy == Mission.DeployEnvelop) continue;
                if (there.Count == 0) continue; held++;
                var exit = g.EvacZone.Concat(g.PendingEvac).ToHashSet();
                foreach (var e in there)
                {
                    Is(!exit.Contains((e.X, e.Y)) && exit.Min(t => Util.TileDist(t.x, t.y, e.X, e.Y)) <= 9, $"{at}: {e.Cls} at {e.X},{e.Y} is not round the way out");
                    Is(g.Players.All(p => p.IsVip || Util.TileDist(p.X, p.Y, e.X, e.Y) >= 12), $"{at}: {e.Cls} stands by the landing");
                    Is(g.DormantDoing(e)?.StartsWith("HOLDS THE WAY OUT") == true, $"{at}: its card does not say it");
                }
                // ── C: the landing. Nearer to the task, and as safe as at the edge: nobody in sight or near, something to stand behind ──
                int Way(Game q) { var man = q.Players.First(p => !p.IsVip); var cost = q.Grid.CostMap(man.X, man.Y, null, out _, 99999); var t = q.HasTerminal ? q.Terminal : q.LootTile; return Enumerable.Range(0, 9).Select(k => (x: t.Item1 + k % 3 - 1, y: t.Item2 + k / 3 - 1)).Where(z => q.Grid.InBounds(z.x, z.y) && cost[z.x, z.y] >= 0).Select(z => cost[z.x, z.y]).DefaultIfEmpty(0).Min(); }
                float Near(Game q) => q.Enemies.Min(e => q.Players.Where(p => !p.IsVip).Min(p => Util.TileDist(p.X, p.Y, e.X, e.Y)));
                bool Seen(Game q) => q.Enemies.Any(e => q.Players.Any(p => !p.IsVip && Util.TileDist(p.X, p.Y, e.X, e.Y) <= q.SightRange && q.Grid.HasLineOfSight(p.X, p.Y, e.X, e.Y)));
                int Cover(Game q) => q.Players.Where(p => !p.IsVip).Sum(p => Enumerable.Range(0, 49).Count(k => q.Grid.InBounds(p.X + k % 7 - 3, p.Y + k / 7 - 3) && q.Grid.Tiles[p.X + k % 7 - 3, p.Y + k / 7 - 3] is TileType.LowCover or TileType.HighCover));
                (string, float)[] R(Game q) => new[] { ("way in", (float)Way(q)), ("nearest", Near(q)), ("under 9", Near(q) < 9 ? 100 : 0), ("in sight", Seen(q) ? 100 : 0), ("cover", Cover(q) / (float)q.Players.Count(p => !p.IsVip)), ("unseated", q.Enemies.Any(e => q.Job(e.PodId) == Mission.PodRole.None) ? 100 : 0) };
                foreach (var (k, v) in R(old)) sums[k] = (sums.GetValueOrDefault(k).was + v, sums.GetValueOrDefault(k).now); foreach (var (k, v) in R(g)) sums[k] = (sums[k].was, sums[k].now + v);
                var lone = g.Enemies.GroupBy(e => e.PodId).Where(q => q.Count() == 1 && !old.Enemies.GroupBy(e => e.PodId).Any(k => k.Key == q.Key)).ToList();
                if (pods == 2 && most > 2) { if (lone.Count == 1) walkers++; Is(lone.All(q => !Bosses.Is(q.First()) && g.Job(q.Key) == Mission.PodRole.Patrol), $"{at}: the one who walks alone is a {lone.FirstOrDefault()?.First().Cls}"); }
                // ── B: neither a noise nor a call fetches them, and the briefing says that they are there ──
                g.BeginBriefing(m); Is(g.BriefLines != null && g.BriefLines.Any(l => l.Contains("waits at the EVAC")), $"{at}: the briefing does not say it");
                var stood = there.ToDictionary(e => e, e => (e.X, e.Y)); var lead = there[0]; g.PlanBeats(); g.PatrolHear(lead.X - 6, lead.Y); g.Phase = Phase.EnemyTurn;
                for (int t = 0; t < 4; t++) Walk(g);
                Is(there.All(e => stood[e] == (e.X, e.Y)), $"{at}: a noise draws them off"); Is(!g.Sleepers.Any(g.HoldsTheExit), $"{at}: they are called"); far++;
                // ── D: the call says whom it does not fetch, for as long as they wait there ──
                string Call() { g.Phase = Phase.PlayerTurn; g._called.Clear(); g._called.Add((g.Players[0], 1, 1)); g._rallied = true; g.SayRally(); return g.BannerText + " | " + g.RallyHud?.say; }
                Is(Call().Split("ALL BUT THE EVAC GUARD").Length == 3, $"{at}: the call says {Call()}"); foreach (var e in there) e.Alert = AlertLevel.Alert;
                Is(!Call().Contains("EVAC"), $"{at}: awake, and the call says {Call()}"); foreach (var e in there) { e.Alert = AlertLevel.Unaware; e.Alive = false; } Is(!Call().Contains("EVAC"), $"{at}: dead, and the call says {Call()}");
            }
            Is(held > boards / 5, $"vacuous: {held} of {boards} boards are held"); Is(walkers >= 5, $"only {walkers} walk alone"); Is(far == held, "leg B"); (float was, float now) C(string k) => sums.GetValueOrDefault(k);
            Is(C("way in").now < C("way in").was * .95f, "the squad does not land nearer to the task"); Is(C("under 9").now == 0 && C("in sight").now == 0, "somebody stands by the landing"); Is(C("cover").now >= C("cover").was, "less cover at the landing");
        }
        finally { Mission.WayHeld = held0; BoardCurve = curve0; Vision.Enabled = vis0; Cfg.SetBoard(w0, h0, t0); }
        return fails.Count == 0 ? $"WAYHELDTEST: PASS ({held} of {boards} boards held, {walkers} walk alone; {string.Join(", ", sums.Select(k => $"{k.Key} {k.Value.was / held:0.0} to {k.Value.now / held:0.0}"))})" : "WAYHELDTEST: FAIL (" + string.Join("; ", fails) + ")";
    }
}
