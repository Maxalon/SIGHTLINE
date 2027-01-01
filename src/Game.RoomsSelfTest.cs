using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    static readonly Objective[] RoomTestObjectives =
    {
        Objective.Eliminate, Objective.Decapitate, Objective.Defend, Objective.Hack, Objective.Sabotage,
        Objective.Evac, Objective.Rescue, Objective.Escort,
    };

    /// A real mission through the real SetupMission, on the campaign's own board size for it.
    internal static Game StageBoard(int seed, int mission, Objective obj, int heat = 0, bool elite = false)
    {
        Util.Reseed(91000 + seed);
        var g = new Game { NoPersist = true, ForcedObjective = obj };
        g._run = new Run(); g._run.Start(); g._run.HeatLevel = heat; if (elite) { g._run.CurrentNode.Kind = NodeKind.Elite; g._run.CurrentCard = new() { Objective = obj, ModName = "ELITE", EnemyDelta = 2, StatDelta = 1, RewardText = "-" }; }
        g.SetupMission(mission);
        return g;
    }

    /// SIGHTLINE_ROOMTEST — over a thousand generated boards, every objective, every big size: the places
    /// are there, nothing in them is sealed, and nobody has only one way in.
    public static string RoomSelfTest(int seeds = 18)
    {
        var fails = new List<string>();
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve;
        int boards = 0, two = 0, three = 0, want3 = 0, walls = 0, doors = 0, opened0 = Mission.RoomsOpened, seatless = 0;
        var sizes = new HashSet<(int, int)>(); int worstRepeat = 0;
        string Map(Game g) => Environment.GetEnvironmentVariable("SIGHTLINE_AILOG") == "1" ? "\n" + g.BoardText() : "";
        void Fail(string s) { if (fails.Count < 12) fails.Add(s); }
        try
        {
            BoardCurve = true;
            for (int seed = 0; seed < seeds; seed++)
                foreach (var obj in RoomTestObjectives)
                    for (int m = 3; m <= Run.MaxMissions; m++)
                    {
                        var g = StageBoard(seed * 100 + m, m, obj, seed % 3 * 4);
                        boards++; sizes.Add((g.Grid.W, g.Grid.H));
                        string at = $"seed{seed} m{m} {g.Objective} {g.Grid.W}x{g.Grid.H}";
                        if (g.Sites.Count >= 2) two++; else if (Map(g) is { Length: > 0 } map) Console.WriteLine(at + map);
                        if (g.Grid.W >= 36 || g.FinaleHunt) { want3++; if (g.Sites.Count >= 3) three++; }
                        if (g.Sites.Count == 0) { Fail($"{at}: no places on the board"); continue; }
                        foreach (var k in g.Grid.EdgeV) { if (k == EdgeKind.High) walls++; else if (k == EdgeKind.Door) doors++; }
                        foreach (var k in g.Grid.EdgeH) { if (k == EdgeKind.High) walls++; else if (k == EdgeKind.Door) doors++; }

                        var p0 = g.Players.First(p => !p.IsVip);
                        var cost = g.Grid.CostMap(p0.X, p0.Y, null, out _, 99999);
                        foreach (var t in g.MustReach()) if (cost[t.x, t.y] < 0) Fail($"{at}: {t} cannot be reached" + Map(g));
                        foreach (var s in g.Sites)
                        {
                            foreach (var t in s.Tiles) if (g.Grid.IsFloor(t.x, t.y) && cost[t.x, t.y] < 0) { Fail($"{at}: sealed floor in the {s.Name} at {t}"); break; }
                            if (!g.Grid.IsFloor(s.Seat.x, s.Seat.y)) Fail($"{at}: the {s.Name}'s seat is not floor");
                            if (g.Enemies.Any(e => (e.X, e.Y) == s.Seat && g.Vip != null && g.CaptiveLocked)) Fail($"{at}: a hostile stands on the seat");
                            // two ways in: close any one threshold and the seat is still reachable
                            foreach (var d in s.Doors)
                            {
                                var er = g.Grid.EdgeRefBetween(d.x, d.y, d.ox, d.oy).Value; var was = g.Grid.KindOf(er);
                                void Set(EdgeKind k) { if (er.Vertical) g.Grid.SetEdgeV(er.X, er.Y, k); else g.Grid.SetEdgeH(er.X, er.Y, k); }
                                Set(EdgeKind.High);
                                var shut = g.Grid.CostMap(p0.X, p0.Y, null, out _, 99999); Set(was);
                                if (shut[s.Seat.x, s.Seat.y] < 0) { Fail($"{at}: the {s.Name} has one way in ({d.x},{d.y})" + Map(g)); break; }
                            }
                        }
                        if (Mission.RoomObjectives)
                        {
                            bool inside = g.Objective switch
                            {
                                Objective.Hack => g.SiteAt(g.Terminal.x, g.Terminal.y) == g.MainSite,
                                Objective.Steal => g.SiteAt(g.LootTile.x, g.LootTile.y) == g.MainSite,
                                Objective.Rescue => g.SiteAt(g.Vip.X, g.Vip.Y) == g.MainSite,
                                Objective.Sabotage => g.SabotageSites.All(t => g.SiteAt(t.x, t.y) != null),
                                _ => true,
                            };
                            if (!inside) seatless++;
                        }
                    }
            // a run does not repeat a place, and 18x11 has none
            for (int seed = 0; seed < 60; seed++)
            {
                var seen = new Dictionary<string, int>();
                for (int m = 3; m <= Run.MaxMissions; m++)
                    foreach (var s in Mission.PlanRooms(seed * 7919 + 13, m, Objective.Hack, 40, 24, Sightline.Biome.IndexFor(m, seed * 7919 + 13), Mission.DeployFrontal, false))
                        if (s.Main) { string k = s.Name + s.Arena; seen[k] = seen.GetValueOrDefault(k) + 1; worstRepeat = Math.Max(worstRepeat, seen[k]); }
            }
            foreach (int m in new[] { 1, 2 })
                if (StageBoard(m, m, Objective.Eliminate) is var small && (small.Sites.Count > 0 || small.Grid.W != Mission.RefW)) Fail($"mission {m} is not the plain 18x11 board");
        }
        catch (Exception e) { Fail($"threw: {e}"); }
        finally { BoardCurve = curve0; Cfg.SetBoard(w0, h0, t0); Mission.PendingRooms = null; }
        int opened = Mission.RoomsOpened - opened0;
        if (two < boards) Fail($"{boards - two} of {boards} boards have fewer than two places");
        if (three * 100 < want3 * 98) Fail($"only {three} of {want3} larger boards have three places");
        if (opened * 100 > boards) Fail($"{opened} sites had to be opened up");
        if (seatless > boards / 100) Fail($"{seatless} objectives stand outside the rooms");
        if (worstRepeat > 1) Fail($"a place repeats {worstRepeat} times within a run");
        return (fails.Count == 0 ? "ROOMTEST: PASS" : "ROOMTEST: FAIL")
            + $" ({boards} boards, {sizes.Count} sizes, {two} with 2+ places, {three}/{want3} with 3; {walls / Math.Max(1, boards)} walls and {doors / (float)Math.Max(1, boards):0.0} doors a board; "
            + $"{opened} opened up, {seatless} objectives outside)" + (fails.Count > 0 ? "\n  " + string.Join("\n  ", fails) : "");
    }

    /// SIGHTLINE_GARRISONTEST — the same bodies, with jobs: guards sit inside the places and stay there,
    /// patrols walk from one to the next, a reaction pod comes to a fight guards ignore.
    public static string GarrisonSelfTest()
    {
        var fails = new List<string>();
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, lever = Mission.Garrisons, vis0 = Vision.Enabled;
        int boards = 0, bodies = 0, alone = 0, waits = 0, adrift = 0, sameForce = 0, held = 0, holdable = 0, guards = 0, inside = 0, covered = 0, stacked = 0, close = 0;
        double depthWas = 0, depth = 0; int deep = 0; var byPods = new double[3]; var nPods = new int[3]; int captives = 0, tipped = 0, lit = 0; int patrols = 0, link = 0, strayed = 0, reacts = 0, came = 0, walkedOff = 0;
        try
        {
            BoardCurve = true;
            void Walk(Game g) { g._patrolled = false; g.PatrolStep(); while (g._anims.Count > 0) { var a = (MoveStepAnim)g._anims[0]; g._anims.RemoveAt(0); a.Unit.X = a.Tx; a.Unit.Y = a.Ty; a.Unit.SyncPos(); } g.PatrolStep(); }
            string Force(Game g, Unit walks = null, int from = 0) => string.Join(",", g.Enemies.Concat(g._reserve).Select(e => e.Cls + e.MaxHp + "/" + (e == walks ? from : e.PodId)).OrderBy(s => s, StringComparer.Ordinal));
            // where the way out is held one body may walk alone, and it is one of the old ones: put back into its pod, the force is the old force to the letter
            bool Same(Game was, Game g, int m)
            {
                if (Force(g) == Force(was)) return true;
                var pods = was.Enemies.Select(e => e.PodId).ToHashSet(); var fresh = g.Enemies.Where(e => !pods.Contains(e.PodId)).ToList();
                if (fresh.Count != 1 || !Mission.HoldsWayOut(g.Objective, m) || g.Job(fresh[0].PodId) != Mission.PodRole.Patrol || !g.Enemies.Any(g.HoldsTheExit)) return false;
                alone++; return pods.Any(p => Force(g, fresh[0], p) == Force(was));
            }
            for (int seed = 0; seed < 90; seed++)       // cover 0.909 +- 0.003 on these; 30 seeds failed one time in two
                foreach (var obj in RoomTestObjectives)
                    for (int m = 3; m <= Run.MaxMissions; m += 2)
                    {
                        int k = 5000 + seed * 100 + m;
                        Mission.Garrisons = false; var old = StageBoard(k, m, obj, seed % 3 * 4);
                        Mission.Garrisons = lever; var g = StageBoard(k, m, obj, seed % 3 * 4);
                        boards++; if (Same(old, g, m)) sameForce++; if (g.Enemies.Count + g._reserve.Count == old.Enemies.Count + old._reserve.Count) bodies++;
                        double Span(Game q) => (q.Enemies.Max(e => Atlas.X(e.X)) - q.Enemies.Min(e => Atlas.X(e.X))) / (double)q.Grid.W;
                        if (Mission.AppliedDeploy != Mission.DeployEnvelop) { deep++; depthWas += Span(old); depth += Span(g); int pods = g.Enemies.Select(e => e.PodId).Distinct().Count(); if (pods >= 2) { byPods[Math.Min(pods, 4) - 2] += Span(g); nPods[Math.Min(pods, 4) - 2]++; } }
                        if (g.Enemies.Select(e => (e.X, e.Y)).Distinct().Count() != g.Enemies.Count) stacked++;
                        bool ring = Mission.AppliedDeploy == Mission.DeployEnvelop;
                        if (!ring && obj != Objective.Defend) { holdable++; if (g.Enemies.Any(e => g.SiteAt(e.X, e.Y) == g.MainSite && g.Job(e.PodId) == Mission.PodRole.Guard)) held++; }
                        foreach (var e in g.Enemies.Where(e => g.Job(e.PodId) == Mission.PodRole.Guard))
                        {
                            // whoever waits at the way out has no place to sit in: the EVAC is open ground, and its post is round the zone, not on it
                            if (g.HoldsTheExit(e)) { waits++; var zone = g.EvacZone.Concat(g.PendingEvac).ToList(); if (zone.Contains((e.X, e.Y)) || zone.Min(t => Util.TileDist(t.x, t.y, e.X, e.Y)) > 9) adrift++; }
                            else { guards++; if (g.SiteAt(e.X, e.Y) is { } s) { inside++; if ((g.Grid.FloorAt(e.X) > 0 ? s.Upper : s).Doors.Any(d => g.Grid.GetCover(e.X, e.Y, d.x, d.y).Level > 0)) covered++; } }
                            if (g.Players.Any(p => !p.IsVip && Util.TileDist(p.X, p.Y, e.X, e.Y) < 7)) close++;
                        }
                        if (g.CaptiveLocked && g.GarrisonLive && g.Players.All(p => p.IsVip || Util.TileDist(p.X, p.Y, g.Vip.X, g.Vip.Y) > 14))
                        {
                            // the prisoner neither alarms the guards nor shows the squad their room
                            captives++; Vision.Enabled = true;
                            HashSet<Unit> Shown() { Vision.Refresh(g.Grid, g.Players); g.RefreshContacts(); return g.Enemies.Where(Vision.Shows).ToHashSet(); }
                            var all = Shown();
                            var cap = g.Vip; g.Players.Remove(cap); Vision.Reset(g.Grid); var soldiers = Shown(); g.Players.Add(cap);
                            if (!all.SetEquals(soldiers)) lit++;         // the picture is the soldiers' own, captive or not
                            Vision.Contacts.Clear(); Vision.Enabled = vis0;
                            if (g.Enemies.Any(e => g.SiteAt(e.X, e.Y) == g.MainSite && g.ClosestSightedDist(e) >= 0)) tipped++;
                        }
                        g.NoteGarrison(); g.SquadConcealed = true; g.PlanBeats();
                        var posts = g._posts.ToDictionary(q => q.Key, q => q.Value);
                        var touched = new Dictionary<int, HashSet<string>>();
                        for (int t = 0; t < 14; t++)
                        {
                            Walk(g);
                            foreach (var e in g.Enemies.Where(e => g.Job(e.PodId) == Mission.PodRole.Patrol))
                                foreach (var s in g.Sites) if (s.Tiles.Any(q => Util.ChebyDist(q.x, q.y, e.X, e.Y) <= 3))
                                { if (!touched.TryGetValue(e.PodId, out var set)) touched[e.PodId] = set = new(); set.Add(s.X + "," + s.Y); }
                            foreach (var e in g.Enemies) if (e.Alert == AlertLevel.Suspicious) e.Alert = AlertLevel.Unaware;
                        }
                        foreach (var pod in g._jobs.Where(j => j.Value.Role == Mission.PodRole.Patrol)) { patrols++; if (touched.TryGetValue(pod.Key, out var set) && set.Count >= 2) link++; }
                        foreach (var (e, q) in posts) if ((e.X, e.Y) != q) strayed++;
                        // a fight in earshot of the reaction pod only
                        var far = g._jobs.Where(j => j.Value.Role == Mission.PodRole.Reaction).Select(j => (int?)j.Key).FirstOrDefault();
                        if (far is { } rp && g.Enemies.FirstOrDefault(e => e.PodId == rp && e.Mobility > 0) is { } lead)
                        {
                            var m0 = g.Grid.CostMap(lead.X, lead.Y, null, out _, 99999);
                            var at = Enumerable.Range(0, g.Grid.W * g.Grid.H).Select(q => (x: q % g.Grid.W, y: q / g.Grid.W))
                                .Where(q => m0[q.x, q.y] >= 24 && Util.TileDist(q.x, q.y, lead.X, lead.Y) is > HearShot and <= ReactHear).OrderBy(q => Util.Hash3(q.x, q.y, k)).FirstOrDefault();
                            if (at == default) continue;
                            reacts++; g.PatrolHear(at.x, at.y); Walk(g); Walk(g);
                            if (g.Grid.CostMap(lead.X, lead.Y, null, out _, 99999)[at.x, at.y] <= m0[at.x, at.y] - 8) came++;
                            foreach (var (e, q) in posts) if ((e.X, e.Y) != q) walkedOff++;
                        }
                    }
        }
        catch (Exception e) { fails.Add($"threw: {e}"); }
        finally { Vision.Enabled = vis0; Mission.Garrisons = lever; BoardCurve = curve0; Cfg.SetBoard(w0, h0, t0); Mission.PendingRooms = null; }
        if (sameForce != boards) fails.Add($"the force changed on {boards - sameForce} of {boards} boards");
        if (bodies != boards) fails.Add($"{boards - bodies} of {boards} boards have more or fewer bodies");
        if (adrift > 0) fails.Add($"{adrift} of {waits} who wait at the way out are not round it");
        if (stacked > 0) fails.Add($"{stacked} boards seat two hostiles on one tile");
        if (held < holdable * 0.95) fails.Add($"the main place is held on {held} of {holdable} boards (SIGHTLINE_GARRISON)");
        if (inside < guards || covered < guards * 0.9) fails.Add($"{inside} of {guards} guards are inside a place, {covered} in cover against a door");
        if (close > 0) fails.Add($"{close} guards stand within 7 tiles of the landing");
        if (patrols < 30 || link < patrols * 0.8) fails.Add($"{link} of {patrols} patrols connect two places");
        // By the number of pods, which is what the depth rests on. One mean over all boards (0.42 when garrisons were new, limit 0.36) sank to 0.363 while no
        // board of 2, 3 or 4 pods got shallower: the force curve had made boards of two pods 41% of them, not 15%. Now 0.264, 0.432 and 0.503, each +- 0.005 to 0.01.
        double[] least = { 0.24, 0.39, 0.45 };
        for (int i = 0; i < 3; i++) if (nPods[i] < 100 || byPods[i] < nPods[i] * least[i]) fails.Add($"{i + 2} pods{(i == 2 ? " or more" : "")} stand in {byPods[i] / Math.Max(1, nPods[i]):0.000} of the board's depth, not {least[i]:0.00} ({nPods[i]} boards)");
        if (captives < 10 || tipped + lit > 0) fails.Add($"{captives} captives: {tipped} alarm their guards from afar, {lit} show the squad what no soldier sees");
        if (strayed + walkedOff > 0) fails.Add($"{strayed + walkedOff} guards left their posts for nothing");
        if (reacts < 20 || came < reacts * 0.8) fails.Add($"{came} of {reacts} reaction pods came to the fight");
        return (fails.Count == 0 ? "GARRISONTEST: PASS" : "GARRISONTEST: FAIL " + string.Join(" | ", fails))
            + $" ({boards} boards, the same bodies on {bodies}, one walks alone on {alone}, {waits} wait at a way out, held {held}/{holdable}, {guards} guards, {covered} in cover, patrols {link}/{patrols}, reactions {came}/{reacts}, captives {captives}, depth {depthWas / Math.Max(1, deep):0.00} -> {depth / Math.Max(1, deep):0.00} of the board, by pods {string.Join(" ", byPods.Select((d, i) => $"{i + 2}: {d / Math.Max(1, nPods[i]):0.000}"))})";
    }

    /// SIGHTLINE_HOLDTEST — DEFEND's ground: a zone on every big board, each of the four counts, the win, the
    /// loss, hostiles who walk into an empty zone, and waves that do not shrink when the board is crowded.
    public static string HoldSelfTest()
    {
        var fails = new List<string>();
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve;
        int boards = 0, zones = 0, reach = 0, took = 0, tried = 0;
        try
        {
            BoardCurve = true;
            for (int seed = 0; seed < 40; seed++)
            {
                int m = 3 + seed % 8; var g = StageBoard(7000 + seed, m, Objective.Defend, seed % 3 * 4); boards++;
                if (g.HoldLive) zones++; else continue;
                var lead = g.Players.First(p => !p.IsVip); var walk = g.Grid.CostMap(lead.X, lead.Y, null, out _, 99999);
                if (g.HoldZone.Count >= 9 && g.HoldZone.All(t => walk[t.x, t.y] >= 0 && g.MainSite.RegionAt(t.x, t.y) == g.MainSite.RegionAt(g.MainSite.Seat.x, g.MainSite.Seat.y))) reach++;
                // the counts, on a cleared zone with one of each to place
                var a = g.HoldZone.OrderBy(t => t.x * 100 + t.y).First(); var b = g.HoldZone.OrderBy(t => t.x * 100 + t.y).Last();
                foreach (var u in g.Players.Concat(g.Enemies).Where(u => g.InHold(u.X, u.Y))) (u.X, u.Y) = (0, 0);
                var foe = g.Enemies.First(); foe.Alert = AlertLevel.Alert;
                g.CountHold(); if (g.HeldRounds != 0 || g.GroundLeft != GroundMax) fails.Add($"seed {seed}: an empty zone was counted");
                (lead.X, lead.Y) = a; g.CountHold(); if (g.HeldRounds != 1) fails.Add($"seed {seed}: a held round was not counted");
                (foe.X, foe.Y) = b; g.CountHold(); if (g.HeldRounds != 1 || g.GroundLeft != GroundMax) fails.Add($"seed {seed}: a contested round moved the count");
                lead.Downed = true; g.CountHold(); if (g.GroundLeft != GroundMax - 1) fails.Add($"seed {seed}: a downed soldier held the ground");
                lead.Downed = false;
                // the last round is counted after a wave that lands with it has acted: the line says so, and so does the banner
                g.HeldRounds = HoldNeed - 1; g._turnCount = 7; g.MaybeWaveTelegraph(); if (g.WaveHud?.say.Contains("LAST ROUND: THE WAVE") != true || g.BannerSub?.Contains("before the last round counts") != true) fails.Add($"seed {seed}: last round with a wave: '{g.WaveHud?.say}', '{g.BannerSub}'");
                g._turnCount = 6; if (g.WaveHud?.say.Contains("LAST ROUND: HOLD") != true) fails.Add($"seed {seed}: last round without one: '{g.WaveHud?.say}'");
                g.HeldRounds = HoldNeed; g._anims.Clear(); if (!g.CheckHoldEnd() || g.Phase == Phase.Lose) fails.Add($"seed {seed}: a full hold did not win");
            }
            // hostiles take a zone nobody stands in; the squad is parked out of sight
            for (int seed = 0; seed < 16; seed++)
            {
                var g = StageBoard(7100 + seed, 5, Objective.Defend, 0); if (!g.HoldLive || g.Enemies.All(e => e.Mobility <= 0)) continue;      // turrets wait for a wave
                g.SquadConcealed = false; g.ResetEnemyKnowledge(); if (!g.HideSquad(1, seed % 2 * (g.Grid.H - 1))) continue;
                foreach (var e in g.Enemies) { e.Alert = AlertLevel.Alert; g._garrison.Add(e.PodId); }
                tried++;
                for (int t = 0; t < 9 && g.HoldNow() != HoldState.Taken; t++)
                {
                    g._turnCount++; g.EnemyThink(); g.PlanEnemySquad();
                    foreach (var e in g.Enemies.Where(e => e.Alive)) { var p = g.PlanEnemy(e); if (p.Path.Count > 0) { (e.X, e.Y) = p.Path[^1]; e.SyncPos(); } }
                }
                if (g.HoldNow() == HoldState.Taken) took++;
            }
            // the crowd limit owes, it does not cancel
            var c = StageBoard(7200, 9, Objective.Defend, 8);
            if (c.HoldLive)
            {
                while (c.Enemies.Count(e => e.Alive) < HoldCrowd) c.SpawnReinforcements(4, HoldCrowd, "WAVE");
                c._turnCount = 3; c.SpawnDefendWave(); int owed = c._waveOwed;
                foreach (var e in c.Enemies.Take(12)) e.Hp = 0;
                foreach (var e in c.Enemies.Take(12)) e.Alive = false;
                int n0 = c.Enemies.Count; c._turnCount = 5; c.SpawnDefendWave();
                if (owed < 2 || c.Enemies.Count - n0 != 2 * owed) fails.Add($"a crowded board owed {owed} and the next wave brought {c.Enemies.Count - n0}");
            }
        }
        catch (Exception e) { fails.Add($"threw: {e}"); }
        finally { BoardCurve = curve0; Cfg.SetBoard(w0, h0, t0); Mission.PendingRooms = null; Util.Reseed(0); }
        if (zones < boards) fails.Add($"{zones} of {boards} boards have a zone (SIGHTLINE_HOLDGROUND)");
        if (reach < zones) fails.Add($"{reach} of {zones} zones are whole and reachable");
        if (tried < 10 || took < tried * 0.9) fails.Add($"hostiles took {took} of {tried} empty zones");
        return (fails.Count == 0 ? "HOLDTEST: PASS" : "HOLDTEST: FAIL " + string.Join(" | ", fails.Distinct().Take(8)))
            + $" ({boards} boards, {zones} zones, empty zones taken {took}/{tried})";
    }

    /// SIGHTLINE_FINALETEST — two stages on every finale board: reachable relays away from the boss, a boss
    /// nothing hurts and that does nothing until both are cut, and one that is awake and killable after.
    public static string FinaleSelfTest()
    {
        var fails = new List<string>();
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, lever = FinaleStages; int boards = 0, staged = 0, cuts = 0, near = 0;
        try
        {
            BoardCurve = true;
            for (int seed = 0; seed < 40; seed++)
            {
                int heat = seed % 3 * 4;
                string Force(Game q) => string.Join(",", q.Enemies.Concat(q._reserve).Select(e => e.Cls + e.MaxHp).OrderBy(s => s));
                FinaleStages = false; string was = Force(StageBoard(8000 + seed, Run.MaxMissions, Objective.Decapitate, heat));
                FinaleStages = lever; var g = StageBoard(8000 + seed, Run.MaxMissions, Objective.Decapitate, heat); boards++;
                string at = $"seed {seed}";
                if (!g.RelayStage) continue; staged++;
                if (Force(g) != was) fails.Add($"{at}: the stages changed the force");
                var lead = g.Players.First(p => !p.IsVip); var boss = g.Hvt; int hp = boss.Hp;
                var walk = g.Grid.CostMap(lead.X, lead.Y, null, out _, 99999);
                if (g.SabotageSites.Count != 2 || g.SabotageSites.Any(t => g.MainSite.Contains(t.x, t.y) || walk[t.x, t.y] < 0)) fails.Add($"{at}: a relay is unreachable or in the boss's place");
                if (g.SabotageSites.Any(t => Util.TileDist(t.x, t.y, boss.X, boss.Y) < 7)) near++;
                if (!g.MainSite.Contains(boss.X, boss.Y)) fails.Add($"{at}: the boss is not in the main place");
                // every road to its hit points, with a soldier standing next to it
                var spot = g.MainSite.Tiles.FirstOrDefault(t => g.UnitAt(t.x, t.y) == null && Util.ChebyDist(t.x, t.y, boss.X, boss.Y) == 1);
                lead.Ammo = 4; (lead.X, lead.Y) = spot;
                if (g.CanTarget(lead, boss)) fails.Add($"{at}: the warded boss can be shot");
                g.EnvDamage(boss, 5, "BURN", Pal.Foe); g.DetonateBarrel(boss.X, boss.Y);
                var frag = new GrenadeAnim(lead, boss.X, boss.Y); frag.OnStart(g); for (int k = 0; k < 200 && !frag.Update(g, 0.05f); k++) { }
                if (boss.Hp != hp || !boss.Alive) fails.Add($"{at}: the warded boss lost {hp - boss.Hp}");
                foreach (var p in g.Players) { p.Alive = true; p.Downed = false; p.Hp = p.MaxHp; }
                g._anims.Clear(); if (g.PressureTurn != 0) fails.Add($"{at}: the pressure clock runs in stage 1");
                foreach (var t in g.SabotageSites.ToList())
                {
                    if (!g.RelayStage) { fails.Add($"{at}: one relay was enough"); break; }
                    (lead.X, lead.Y) = t; lead.ActionsLeft = 2; g.Selected = lead; if (!g.CanHack(lead)) { fails.Add($"{at}: a relay cannot be cut"); break; }
                    g.DoHack(); g._anims.Clear(); cuts++;
                }
                if (g.Warded(boss) != g.WardFailing) fails.Add($"{at}: the ward did not last the round");
                g.WardFalls(); g._anims.Clear();
                if (g.RelayStage || !boss.Active) fails.Add($"{at}: the ward did not fall or the boss sleeps on");
                g.EnvDamage(boss, 1, "BURN", Pal.Foe); if (boss.Hp >= hp && boss.Alive) fails.Add($"{at}: the boss cannot be hurt in stage 2");
            }
        }
        catch (Exception e) { fails.Add($"threw: {e}"); }
        finally { FinaleStages = lever; BoardCurve = curve0; Cfg.SetBoard(w0, h0, t0); Mission.PendingRooms = null; Util.Reseed(0); }
        if (staged < boards) fails.Add($"{staged} of {boards} finales have two stages (SIGHTLINE_FINALESTAGES)");
        if (near > boards * 0.1) fails.Add($"{near} boards put a relay within 7 tiles of the boss");
        return (fails.Count == 0 ? "FINALETEST: PASS" : "FINALETEST: FAIL " + string.Join(" | ", fails.Distinct().Take(8))) + $" ({boards} finales, {staged} staged, {cuts} relays cut, {near} close)";
    }
}
