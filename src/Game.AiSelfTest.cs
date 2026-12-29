using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// Self-tests of the reference player and of the opponent's field sense. Each leg stages real
// boards through SetupMission and is red with its own lever off (the restore flag is named in the
// failure text). Dispatched from Program.AiSenseTests.
public partial class Game
{
    static Game StageMission(string policy, int mission, int seed, Objective obj, bool curve = true)
    {
        BoardCurve = curve;
        Util.Reseed(seed);
        var g = new Game { NoPersist = true, AutoPlay = true, SmartPlay = true, ForcedObjective = obj };
        g.SeedSloppy(seed);
        g.SetPolicy(policy);
        g.StartMission(mission);
        return g;
    }

    /// Everything about the fight a repeat must reproduce.
    int BoardHash()
    {
        int h = 17;
        foreach (var u in Players.Concat(Enemies)) h = unchecked(h * 31 + u.X * 7919 + u.Y * 613 + u.Hp * 37 + u.Ammo * 5 + (u.Alive ? 1 : 0));
        return unchecked(h * 31 + _turnCount);
    }

    void RunFrames(int turns, Action<Game> each = null, int cap = 60000)
    {
        int stop = _turnCount + turns, m = _run.Mission;
        for (int i = 0; i < cap && Phase != Phase.Win && Phase != Phase.Lose && _run.Mission == m && _turnCount < stop; i++)
        { Update(1f / 60f); each?.Invoke(this); }
    }

    /// SIGHTLINE_REFBOTTEST — the reference player is deterministic, plays by the fog, and never
    /// leaves its view of the opposition installed.
    public static string RefBotSelfTest()
    {
        var fails = new List<string>();
        bool savedCurve = BoardCurve, savedVision = Vision.Enabled;
        try
        {
            // (A) identical seeds replay identically, turn by turn, under both arms of the search
            foreach (var policy in new[] { "search", "search-omni" })
            {
                List<int> Trace()
                {
                    var g = StageMission(policy, 4, 50011, Objective.Hack);
                    var t = new List<int>();
                    for (int i = 0; i < 6 && g.Phase != Phase.Lose; i++) { g.RunFrames(1); t.Add(g.BoardHash()); }
                    return t;
                }
                var a = Trace(); var b = Trace();
                if (a.Count < 3 || a.Distinct().Count() < 3) fails.Add($"A:{policy} trace is vacuous ({a.Count} turns)");
                if (!a.SequenceEqual(b)) fails.Add($"A:{policy} replayed the same seed differently");
            }

            // (B) HIDDEN HOSTILES DO NOT STEER IT. The same mission twice, with the hostiles at the
            // bottom of the far edge and then at the top. Until somebody is seen the honest
            // player must walk the identical path; the omniscient one must not, or the leg shows nothing.
            List<string> Walk(string policy, int seed, bool moved)
            {
                var g = StageMission(policy, 4, seed, Objective.Eliminate);
                foreach (var e in g.Enemies) e.Alert = AlertLevel.Unaware;
                {
                    int n = 0;
                    foreach (var e in g.Enemies)
                        for (int k = 0; k < g.Grid.W * g.Grid.H; k++)
                        {
                            int x = g.Grid.W - 1 - (n + k) % 7, y = (n * 5 + k / 7) % 5;   // the far edge, top or bottom
                            if (!moved) y = g.Grid.H - 1 - y;
                            if (!g.Grid.IsFloor(x, y) || g.IsOccupiedByOther(x, y, e)) continue;
                            e.X = x; e.Y = y; e.SyncPos(); n++; break;
                        }
                }
                // A hidden body in reach still blocks its tile, and the game's own move range shows that
                // hole to a player too. That is a rule of the board, not this leg's subject: skip it.
                if (g.Enemies.Any(e => g.Players.Any(p => Util.ChebyDist(p.X, p.Y, e.X, e.Y) <= 14))) return new List<string>();
                // every settled position reached by a decision made before first contact
                var trace = new List<string>(); bool done = false;
                g.RunFrames(3, q =>
                {
                    if (q._seenFoes.Count > 0) done = true;   // everything after this may differ honestly
                    if (done || q._anims.Count > 0) return;
                    string at = string.Join(" ", q.Players.Select(p => $"{p.X},{p.Y}"));
                    if (trace.Count == 0 || trace[^1] != at) trace.Add(at);
                });
                return trace;
            }
            bool Same(List<string> a, List<string> b) { int n = Math.Min(a.Count, b.Count); return a.Take(n).SequenceEqual(b.Take(n)); }
            int compared = 0, honestSame = 0, omniDiffers = 0;
            for (int seed = 60000; seed < 60040; seed++)
            {
                var a = Walk("search", seed, false); var b = Walk("search", seed, true);
                if (Math.Min(a.Count, b.Count) < 2) continue;
                compared++;
                if (Same(a, b)) honestSame++;
                if (!Same(Walk("search-omni", seed, false), Walk("search-omni", seed, true))) omniDiffers++;
            }
            if (compared < 3) fails.Add($"B:only {compared} boards had a decision before contact");
            if (honestSame != compared) fails.Add($"B:hidden hostiles changed the honest player's path on {compared - honestSame}/{compared} boards (SIGHTLINE_BOTFOG)");
            if (omniDiffers == 0) fails.Add("B:control: the omniscient player did not react either");

            // (C) the view never leaks: outside a decision the lists are the real ones, inside it no
            // hidden hostile is present under its own identity.
            {
                var g = StageMission("search", 4, 50013, Objective.Hack);
                var real = g.Enemies; int checks = 0, ghosts = 0;
                g.RunFrames(10, q =>
                {
                    checks++;
                    if (!ReferenceEquals(q.Enemies, real) || q._trueEnemies != null) { if (!fails.Contains("C:view left installed")) fails.Add("C:view left installed"); }
                    ghosts = Math.Max(ghosts, q._seenFoes.Count(kv => kv.Key.Alive && !Vision.Shows(kv.Key)));
                });
                if (checks < 50) fails.Add("C:vacuous");
                if (ghosts == 0) fails.Add("C:no hostile was ever remembered, so the memory is untested");
            }
        }
        finally { BoardCurve = savedCurve; Vision.Enabled = savedVision; Util.Reseed(0); }
        return fails.Count == 0 ? "REFBOTTEST: PASS" : "REFBOTTEST: FAIL " + string.Join(" | ", fails);
    }

    // ══════════════════ planner censuses on real boards ══════════════════
    /// Stage real mid-run boards, put the squad `gap` columns short of the hostiles, wake everybody
    /// and hand each hostile's plan to `read`.
    static int PlanCensus(int boards, bool near, Action<Game, Unit, EnemyPlan> read)
    {
        int n = 0;
        for (int s = 0; s < boards; s++)
        {
            var g = StageMission("greedy", 4, 70000 + s, Objective.Eliminate);
            foreach (var e in g.Enemies) { e.Alert = AlertLevel.Alert; e.ActionsLeft = 2; }
            if (near)   // the squad spread out in the middle of the board, under the hostiles' guns
            {
                int i = 0; var lead = g.Enemies.First(e => e.Alive);
                foreach (var p in g.Players)
                {
                    int wx = Math.Max(1, lead.X - 7 + i % 2), wy = Math.Clamp(lead.Y - 6 + 4 * i, 0, g.Grid.H - 1); i++;
                    var spot = Enumerable.Range(0, g.Grid.W * g.Grid.H).Select(k => (x: k % g.Grid.W, y: k / g.Grid.W))
                        .Where(t => g.Grid.IsFloor(t.x, t.y) && !g.IsOccupiedByOther(t.x, t.y, p))
                        .OrderBy(t => Util.TileDist(t.x, t.y, wx, wy)).First();
                    p.X = spot.x; p.Y = spot.y; p.SyncPos();
                }
            }
            g.SquadConcealed = false;
            g.PlanEnemySquad();
            foreach (var e in g.Enemies) if (e.Alive) { Util.Reseed(9000 + n++); read(g, e, Ai.Plan(g, e)); }
        }
        return n;
    }

    /// SIGHTLINE_AIGUNSTEST — hostiles stop standing in the open to guns other than the nearest.
    public static string AiGunsSelfTest()
    {
        bool curve = BoardCurve, vis = Vision.Enabled, lever = Ai.AllGuns; var fails = new List<string>();
        try
        {
            int Open(bool on)
            {
                Ai.AllGuns = on; int open = 0;
                PlanCensus(960, true, (g, e, p) =>      // 0.70 of the control; on blocks of 120 boards the share is 0.63 to 0.76, and two of eight failed
                {
                    if (Ai.AcceptsFire(e)) return;   // rushers trade safety for reach on purpose
                    var (x, y) = p.Path.Count > 0 ? p.Path[^1] : (e.X, e.Y);
                    var near = g.Players.OrderBy(q => Util.ChebyDist(e.X, e.Y, q.X, q.Y)).First();
                    open += g.Players.Count(q => q != near && Util.TileDist(q.X, q.Y, x, y) <= q.Weapon.MaxRange
                        && g.Grid.HasLineOfSight(q.X, q.Y, x, y) && g.Grid.GetCover(x, y, q.X, q.Y).Level == 0);
                });
                return open;
            }
            int was = Open(false), now = Open(lever);
            if (was < 40) fails.Add($"vacuous: only {was} open guns in the control");
            if (now > was * 0.75) fails.Add($"open guns {was} -> {now}, want at least a quarter fewer (SIGHTLINE_AIGUNS)");
        }
        finally { BoardCurve = curve; Vision.Enabled = vis; Ai.AllGuns = lever; Util.Reseed(0); }
        return fails.Count == 0 ? "AIGUNSTEST: PASS" : "AIGUNSTEST: FAIL " + string.Join(" | ", fails);
    }

    /// SIGHTLINE_AIMARCHTEST — an alerted hostile far from the squad closes along the real path, and
    /// the classes that hold their distance do not start to.
    public static string AiMarchSelfTest()
    {
        bool curve = BoardCurve, vis = Vision.Enabled, lever = Ai.March; var fails = new List<string>();
        try
        {
            (int n, int still, double closed, string held) Far(bool on)
            {
                Ai.March = on; int n = 0, still = 0; double closed = 0; var held = new System.Text.StringBuilder();
                // 400 boards: guards hold their distance or start nearer, and missions 3 to 6 field fewer, so few acts are far ones.
                // A gun that calls a strike from where it stands is acting, not standing still: a WARDEN opens so (Bosses.Opening).
                // At 100 the share that stands still was 7 of 69 on one set of maps; over 800 it is 7% on the old maps and the new.
                PlanCensus(400, false, (g, e, p) =>
                {
                    var (x, y) = p.Path.Count > 0 ? p.Path[^1] : (e.X, e.Y);
                    if (Ai.HoldsDistance(e)) { held.Append($"{x},{y};"); return; }
                    if (p.ShootTarget != null || p.SiegeCharge != null || g.Players.Min(q => Util.ChebyDist(e.X, e.Y, q.X, q.Y)) <= 8) return;
                    int D(int tx, int ty) => g.Players.Min(q => { var m = g.Grid.CostMap(q.X, q.Y, null, out _, 99999); return m[tx, ty] < 0 ? 9999 : m[tx, ty]; });
                    n++; if (p.Path.Count == 0) still++;
                    closed += (D(e.X, e.Y) - D(x, y)) / (double)(e.MoveBudget * 2);
                });
                return (n, still, closed / Math.Max(1, n), held.ToString());
            }
            var was = Far(false); var now = Far(lever);
            if (was.n < 60) fails.Add($"vacuous: {was.n} far acts");
            if (now.still > now.n * 0.10) fails.Add($"{now.still}/{now.n} far hostiles stood still (was {was.still}/{was.n}) (SIGHTLINE_AIMARCH)");
            if (now.closed < was.closed + 0.15) fails.Add($"budget spent closing {was.closed:0.00} -> {now.closed:0.00}, want +0.15");
            if (was.held != now.held || was.held.Length == 0) fails.Add("a class that holds its distance changed its plan");
            // ── stunned: one action, so one move or one shot, never a sprint and never a shot after a move ──
            int stunned = 0, shots = 0, moves = 0;
            foreach (bool near in new[] { true, false })
                PlanCensus(60, near, (g, e, p) =>
                {
                    e.ActionsLeft = 1; var q = Ai.Plan(g, e); e.ActionsLeft = 2; stunned++;
                    if (q.MoveActions > 1) { fails.Add($"a stunned {e.Cls} sprints (SIGHTLINE_AISTUN)"); return; }
                    if (q.MoveActions > 0) { moves++; if (q.ShootTarget != null || q.HealTarget != null || q.RelockTile != null || q.Brace || q.ShoveTarget != null || q.Overwatch) fails.Add($"a stunned {e.Cls} moves and means to act (SIGHTLINE_AISTUN)"); }
                    else if (q.ShootTarget != null) shots++;
                });
            if (stunned < 200 || shots < 10 || moves < 30) fails.Add($"vacuous: {stunned} stunned, {shots} shots, {moves} moves");
            if (fails.Count > 6) fails.RemoveRange(6, fails.Count - 6);
        }
        finally { BoardCurve = curve; Vision.Enabled = vis; Ai.March = lever; Util.Reseed(0); }
        return fails.Count == 0 ? "AIMARCHTEST: PASS" : "AIMARCHTEST: FAIL " + string.Join(" | ", fails);
    }

    /// Move the whole squad to floor tiles near (wx,wy) that no alerted hostile can see. False if it cannot.
    bool HideSquad(int wx, int wy)
    {
        var spots = Enumerable.Range(0, Grid.W * Grid.H).Select(k => (x: k % Grid.W, y: k / Grid.W))
            .Where(t => Grid.IsFloor(t.x, t.y) && UnitAt(t.x, t.y) == null && !Enemies.Any(e => e.Alive && EnemySeesTile(e, t.x, t.y)))
            .OrderBy(t => Util.TileDist(t.x, t.y, wx, wy)).Take(Players.Count).ToList();
        if (spots.Count < Players.Count || Util.TileDist(spots[^1].x, spots[^1].y, wx, wy) > 8) return false;
        for (int i = 0; i < Players.Count; i++) { Players[i].X = spots[i].x; Players[i].Y = spots[i].y; Players[i].SyncPos(); }
        return true;
    }

    /// SIGHTLINE_AIFOGTEST — hostiles cannot read a soldier nobody has seen, they go to where one was
    /// last seen, and they give up after searching.
    public static string AiFogSelfTest()
    {
        bool curve = BoardCurve, vis = Vision.Enabled; var fails = new List<string>();
        try
        {
            int boards = 0, moved = 0, chased = 0, chases = 0;
            for (int s = 0; s < 120; s++)      // 20 chases were too few: about one hostile in seven has something better to do
            {
                var g = StageMission("greedy", 4, 81000 + s, Objective.Eliminate);
                g.SquadConcealed = false;
                foreach (var e in g.Enemies) { e.Alert = AlertLevel.Alert; g._garrison.Add(e.PodId); }
                // (A) the squad hidden at the top, then at the bottom: every plan must be the same
                string Plans()
                {
                    g.ResetEnemyKnowledge(); g._landing = (1, 1); g.PlanEnemySquad(); var sb = new System.Text.StringBuilder();
                    foreach (var e in g.Enemies) { Util.Reseed(7); var p = g.PlanEnemy(e); sb.Append(string.Join(",", p.Path)).Append(p.Overwatch).Append(p.Hunker).Append(';'); }
                    return sb.ToString();
                }
                if (!g.HideSquad(2, 0)) continue;
                string top = Plans();
                if (!g.HideSquad(2, g.Grid.H - 1)) continue;
                string bottom = Plans();
                boards++; if (top != bottom) moved++;
                // (B) one soldier was seen at the top before the squad went to the bottom
                var hunter = g.Enemies.FirstOrDefault(e => !Ai.HoldsDistance(e) && e.Mobility > 0); if (hunter == null) continue;
                g.ResetEnemyKnowledge();
                int kx = Math.Max(1, hunter.X - 12), ky = hunter.Y < g.Grid.H / 2 ? 1 : g.Grid.H - 2;
                (kx, ky) = Enumerable.Range(0, g.Grid.W * g.Grid.H).Select(k => (x: k % g.Grid.W, y: k / g.Grid.W))
                    .Where(t => g.Grid.IsFloor(t.x, t.y)).OrderBy(t => Util.TileDist(t.x, t.y, kx, ky)).First();
                if (g.EnemySeesTile(hunter, kx, ky)) continue;
                g._garrison.Add(hunter.PodId);
                g.Learn(hunter.PodId, g.Players[0], kx, ky);
                Util.Reseed(7); var hp = g.PlanEnemy(hunter);
                var m = g.Grid.CostMap(kx, ky, null, out _, 99999); if (m[hunter.X, hunter.Y] < 0) continue;
                chases++; if (hp.Path.Count > 0 && m[hp.Path[^1].x, hp.Path[^1].y] < m[hunter.X, hunter.Y]) chased++;
                // (C) nobody is found: the pod stands down, and not before it has searched
                if (s >= 6) continue;
                int pod = hunter.PodId, t0 = g._turnCount, down = -1;
                for (int t = 0; t < 14 && down < 0; t++) { g._turnCount++; g.EnemyThink(); if (!hunter.Active) down = t; }
                g._turnCount = t0;
                if (down < SearchTurns || down > BeliefTtl + SearchTurns + 1) fails.Add($"C: board {s} pod {pod} stood down after {down} turns");
            }
            if (boards < 10 || chases < 10) fails.Add($"vacuous: {boards} boards, {chases} chases");
            if (moved > 0) fails.Add($"A: {moved}/{boards} boards planned differently for a squad nobody could see (SIGHTLINE_AIFOG)");
            if (chased < chases * 0.8) fails.Add($"B: {chased}/{chases} hostiles went toward the last known position");
        }
        finally { BoardCurve = curve; Vision.Enabled = vis; Util.Reseed(0); }
        return fails.Count == 0 ? "AIFOGTEST: PASS" : "AIFOGTEST: FAIL " + string.Join(" | ", fails.Take(6));
    }

    /// SIGHTLINE_PATROLTEST — dormant pods walk a beat that does not depend on the squad, hold the
    /// objective, look into noise, stop when they come into view, and stand still on a small board.
    public static string PatrolSelfTest()
    {
        bool curve = BoardCurve, vis = Vision.Enabled; var fails = new List<string>(); string note = "";
        try
        {
            void Walk(Game g) { g._patrolled = false; g.PatrolStep(); while (g._anims.Count > 0) { var a = (MoveStepAnim)g._anims[0]; g._anims.RemoveAt(0); a.Unit.X = a.Tx; a.Unit.Y = a.Ty; a.Unit.SyncPos(); } g.PatrolStep(); }
            string Where(Game g) => string.Join(";", g.Enemies.Select(e => $"{e.X},{e.Y}"));
            int met = 0, inWay = 0, inWayOk = 0; int boards = 0, walked = 0, differ = 0, holds = 0, looked = 0, looks = 0, sightings = 0, bad = 0, stacked = 0;
            for (int s = 0; s < 40; s++)      // two boards in 40 have no room for a guard; on the first 20 they were a tenth
            {
                (string trail, Game g) Run(bool top, int turns)
                {
                    var g = StageMission("greedy", 5, 90000 + s, Objective.Decapitate);
                    g.ResetEnemyKnowledge(); g.ResetPatrols(); g.NoteGarrison(); g.SquadConcealed = true;   // unseen either way
                    if (!g.HideSquad(1, top ? 0 : g.Grid.H - 1)) return (null, g);
                    var sb = new System.Text.StringBuilder(); for (int t = 0; t < turns; t++) { Walk(g); sb.Append(Where(g)).Append('|'); }
                    return (sb.ToString(), g);
                }
                var a = Run(true, 5); var b = Run(false, 5);
                if (a.trail == null || b.trail == null) continue;
                boards++;
                // a squad standing ON a beat is met, not avoided: that board may differ, and only then
                bool Met(Game g) => g.Enemies.Any(e => e.Alive && e.Alert == AlertLevel.Suspicious);
                if (Met(a.g) || Met(b.g)) met++;
                else if (a.trail != b.trail) differ++;
                if (a.trail.Split('|').Distinct().Count() > 3) walked++;
                if (a.g.Enemies.Where(e => e.Alive).GroupBy(e => (e.X, e.Y)).Any(k => k.Count() > 1)) stacked++;
                if (a.g._beats.Values.Any(q => q.Holds)) holds++;
                // in the way: a concealed soldier on a tile the first walk ends on
                var p0 = Run(true, 0).g; var was0 = p0.Enemies.Select(e => (e.X, e.Y)).ToList(); Walk(p0);
                int mover = Enumerable.Range(0, was0.Count).FirstOrDefault(i => (p0.Enemies[i].X, p0.Enemies[i].Y) != was0[i], -1);
                if (mover >= 0)
                {
                    var at0 = (x: p0.Enemies[mover].X, y: p0.Enemies[mover].Y);
                    var q0 = Run(true, 0).g;
                    if (q0.UnitAt(at0.x, at0.y) == null)
                    {
                        q0.Players[0].X = at0.x; q0.Players[0].Y = at0.y; q0.Players[0].SyncPos(); Walk(q0); inWay++;
                        if (q0.Enemies[mover].Alert == AlertLevel.Suspicious && !q0.Enemies.Any(e => e.Alive && e.X == at0.x && e.Y == at0.y)) inWayOk++;
                    }
                }
                // noise: the pod that hears it ends nearer to it
                var pod = a.g._beats.FirstOrDefault(k => !k.Value.Holds && a.g.Enemies.Any(e => e.PodId == k.Key && !e.Active));
                if (pod.Value != null)
                {
                    var lead = a.g.Enemies.First(e => e.PodId == pod.Key);
                    var m = a.g.Grid.CostMap(lead.X, lead.Y, null, out _, 99999);
                    var at = Enumerable.Range(0, a.g.Grid.W * a.g.Grid.H).Select(k => (x: k % a.g.Grid.W, y: k / a.g.Grid.W))
                        .Where(t => m[t.x, t.y] >= 16 && Util.TileDist(t.x, t.y, lead.X, lead.Y) <= HearShot - 2).OrderBy(t => Util.Hash3(t.x, t.y, s)).FirstOrDefault();
                    if (at != default)
                    {
                        a.g.PatrolHear(at.x, at.y); Walk(a.g); Walk(a.g); looks++;
                        if (a.g.Grid.CostMap(lead.X, lead.Y, null, out _, 99999)[at.x, at.y] <= m[at.x, at.y] - 6) looked++;
                    }
                }
                // sight: unconcealed soldiers in the open; a pod that walks into view stops, suspicious
                var c = StageMission("greedy", 5, 90000 + s, Objective.Decapitate); c.SquadConcealed = false; c.NoteGarrison();
                for (int t = 0; t < 8; t++)
                {
                    foreach (var e in c.Enemies) if (e.Alert == AlertLevel.Suspicious) e.Alert = AlertLevel.Unaware;
                    var before = c.Enemies.Where(e => e.Alive && c.ClosestSightedDist(e) >= 0).ToHashSet();
                    Walk(c);
                    foreach (var e in c.Enemies.Where(e => e.Alive && !before.Contains(e) && c.ClosestSightedDist(e) >= 0)) { sightings++; if (e.Alert != AlertLevel.Suspicious) bad++; }
                }
            }
            if (boards < 8 || looks < 6) fails.Add($"vacuous: {boards} boards, {looks} noises");
            if (walked < boards * 0.9) fails.Add($"A: pods walked on {walked}/{boards} boards (SIGHTLINE_PATROL)");
            if (differ > 0) fails.Add($"B: {differ}/{boards} beats changed with the squad's position");
            note = $" [{boards} boards, {met} with the squad on a beat, {inWayOk}/{inWay} stopped by a soldier on the route]";
            if (met > boards / 3) fails.Add($"B: vacuous, {met}/{boards} boards had the squad on a beat");
            if (Patrols && (inWay < 6 || inWayOk < inWay)) fails.Add($"H: a soldier on the route was met on {inWayOk}/{inWay} boards");
            if (holds < boards * 0.9 && Patrols) fails.Add($"C: a pod held the objective on {holds}/{boards} boards");
            if (looked < looks * 0.7) fails.Add($"D: {looked}/{looks} pods went to a noise");
            if (sightings == 0 || bad > 0) fails.Add($"E: {bad}/{sightings} hostiles walked into view without turning suspicious");
            if (stacked > 0) fails.Add($"F: two hostiles on one tile on {stacked} boards");
            var small = StageMission("greedy", 1, 90100, Objective.Eliminate); string was = Where(small); Walk(small); Walk(small);
            if (Where(small) != was) fails.Add("G: pods patrolled an 18x11 board");
        }
        finally { BoardCurve = curve; Vision.Enabled = vis; Util.Reseed(0); }
        return fails.Count == 0 ? "PATROLTEST: PASS" + note : "PATROLTEST: FAIL " + string.Join(" | ", fails);
    }
}
