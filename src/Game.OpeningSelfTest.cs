using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// Part of TOWERTEST: act 2's first two missions (docs/TOWER.md section 12). Three floors, act 1's force, nobody shut in,
    /// something on every floor for the charges, and SIGHTLINE_ACT2OPENING=0 is act 1's small board.
    static string OpeningTests(Action<string> fail)
    {
        var was = (Storeys.Act2, Storeys.Tower, Storeys.Opening, BoardCurve); int boards = 0, pods = 0, up = 0, pursuit = 0; var decks = new HashSet<string>();
        try
        {
            (Storeys.Act2, Storeys.Tower, BoardCurve) = (true, 0, true);
            for (int m = 1; m < Mission.TowerFrom; m++) for (int seed = 0; seed < 10; seed++) foreach (var obj in RoomTestObjectives)
            {
                string at = $"opening m{m} seed{seed} {obj}"; Game Stage() => StageBoard(seed * 100 + m, m, obj, seed % 3 * 4);
                Storeys.Opening = false; var small = Stage(); if (Atlas.Tall || (Cfg.GridW, Cfg.GridH) != (18, 11)) fail($"{at}: SIGHTLINE_ACT2OPENING=0 is not act 1's board"); int force = small.Enemies.Count;
                Storeys.Act2 = false; Storeys.Opening = true; var one = Stage(); if (Atlas.Tall || one.Enemies.Count != force) fail($"{at}: act 1 changed"); Storeys.Act2 = true;
                var g = Stage(); var gr = g.Grid; if (g.Objective == Objective.Defend) { if (Atlas.Tall) fail($"{at}: a tower to hold"); continue; }
                if (g.MainSite is not { Tower: true } t || t.Floors.Count() != Mission.OpeningFloors) { fail($"{at}: no building of three floors"); continue; }
                boards++; var all = t.Floors.ToList(); foreach (var f in all) decks.Add(f.Name);
                if (g.Enemies.Count != force) fail($"{at}: {g.Enemies.Count} hostiles, act 1 has {force}");
                var p0 = g.Players.First(p => !p.IsVip); if (Mission.TowerTrouble(gr, t, p0.X, p0.Y, out _) is { } bad) fail($"{at}: somebody is shut in on the {bad.Name}");
                var to = gr.CostMap(p0.X, p0.Y, null, out _, 99999); foreach (var q in g.MustReach()) if (to[q.x, q.y] < 0) fail($"{at}: {q} cannot be reached");
                if (g.HasSabotage && g.SabotageSites.Select(q => gr.FloorAt(q.x)).Distinct().Count() != 3) fail($"{at}: two charges on one floor");
                if (g.HasTerminal && gr.FloorAt(g.Terminal.x) != 1 || g.HasLoot && gr.FloorAt(g.LootTile.x) != 1 || g.HasHvt && gr.FloorAt(g.Hvt.X) != 1) fail($"{at}: the task is not on floor 1");
                if (g.Objective is Objective.Rescue or Objective.Steal)
                {
                    g.CaptiveLocked = false; g.Carrier = p0; pursuit++;
                    if (g.WithdrawalLive) fail($"{at}: act 1 sends nobody after the captive here");
                    int real = g._run.Mission; g._run.Mission = Mission.TowerFrom; if (!g.WithdrawalLive) fail($"{at}: vacuous, nobody would come at mission {Mission.TowerFrom} either"); g._run.Mission = real;
                }
                pods++; if (g.Enemies.Any(e => gr.FloorAt(e.X) > 0)) up++;
                foreach (var e in g.Enemies) if (!gr.IsFloor(e.X, e.Y)) fail($"{at}: {e.Cls} stands in something");
            }
            if (pursuit == 0) fail("vacuous: no captive in the opening"); if (up < pods) fail($"in {pods - up} of {pods} opening missions nobody is upstairs"); if (decks.Count < 5) fail($"only {decks.Count} decks in the opening");
        }
        finally { (Storeys.Act2, Storeys.Tower, Storeys.Opening, BoardCurve) = was; }
        return $"opening: {boards} buildings of three floors, {decks.Count} decks";
    }

    /// Part of TOWERTEST: THE LAST ONES COME LOOKING (src/Game.LastLook.cs). The squad stands still in the lobby's corner with one pod
    /// left at the top. With the rule the pod finds it; without, it stands where it stood. They are told nothing, the player hears a
    /// floor and never a tile, and a save made while they look plays on the same.
    static string LastLookTests(Action<string> fail)
    {
        var was = (LastLook, EarlyLook, Storeys.Tower, Storeys.Act2, BoardCurve); int found = 0, cases = 0, loads = 0, sumTurns = 0;
        try
        {
            Storeys.Act2 = false; BoardCurve = false;
            // a pod that cannot walk stays, and is heard where it stands
            { var g = Stage(5, Objective.Eliminate, 3, true); if (g.Enemies.Any(e => e.Alive && e.Mobility > 0)) fail("look: no pod of turrets"); for (int k = 0; k < 6 && Turn(g); k++) ; if (g.HeardOn.Count != 1 || g.Enemies.Any(e => e.Alive && g.Grid.FloorAt(e.X) != 3)) fail("look: turrets are not heard, or walked"); }
            Game Stage(int floors, Objective obj, int seed, bool rule)
            {
                LastLook = rule; Storeys.Tower = floors;
                var g = new Game().TwinStart(new TwinCase { Obj = obj, Mission = 5, W = Mission.TowerBoardW, H = Mission.TowerBoardH, Seed = 700 + seed, Tough = 90 });
                g.AutoPlay = false; g.StageLastPod();
                return g;
            }
            bool Turn(Game g) { if (g.Phase != Phase.PlayerTurn) return false; g.EndPlayerTurn(); for (int i = 0; i < 20000; i++) { g.Update(1f / 60f); if (g.Phase == Phase.PlayerTurn && g._anims.Count == 0) return true; if (g.Phase is not (Phase.PlayerTurn or Phase.EnemyTurn)) return false; } return false; }
            foreach (var (floors, obj, seed, early) in new[] { (3, Objective.Eliminate, 1, true), (3, Objective.Hack, 6, true), (4, Objective.Eliminate, 2, true), (5, Objective.Eliminate, 7, true), (6, Objective.Eliminate, 4, true), (5, Objective.Decapitate, 5, true), (4, Objective.Hack, 6, true),
                (5, Objective.Eliminate, 7, false), (4, Objective.Hack, 6, false) })
            {
                string at = $"look {obj} x{floors}{(early ? "" : " old")}"; EarlyLook = early; bool soon = early && floors >= 4, rule = obj == Objective.Eliminate; int wait = soon ? 1 : QuietTurns; cases++;
                var g = Stage(floors, obj, seed, true); if (g.MainSite is not { Tower: true }) { fail($"{at}: no tower"); continue; }
                if (g.Enemies.Count(e => e.Alive) * 2 > g.Enemies.Count) { fail($"{at}: more than half the force is one pod"); continue; }
                var left = g.Enemies.Where(e => e.Alive).ToList(); var home = left.Select(e => (e.X, e.Y)).ToList(); byte[] save = null; ulong hash = 0; int met = -1, set = -1; bool heard = false;
                for (int k = 0; k < 40 && met < 0 && Turn(g); k++)
                {
                    if (g._looking && set < 0) { set = k; if (g._quiet < wait) fail($"{at}: they set out after {g._quiet} quiet turns"); }
                    if (!g.HeardOn.All(f => g.Enemies.Any(e => e.Alive && g.Grid.FloorAt(e.X) == f))) fail($"{at}: steps on a floor with nobody on it");
                    if (g._looking && g._quiet >= wait && g.HeardOn.Count == 0) fail($"{at}: they walk and nobody hears them");
                    if (g._quiet == 0 && g.HeardOn.Count > 0) fail($"{at}: steps while somebody is in sight");
                    if (g._looking && k == set + 1) { g.MarkWritten(); save = g.CaptureMission(); hash = g.RulesHash(); }
                    if (left.Any(e => e.Alive && e.Active) || set >= 0 && left.Any(e => e.Alive && g.SquadSeesTile(e.X, e.Y))) met = k;
                    if (g.HeardOn.Contains(g.Grid.FloorAt(home[0].X))) heard = true;
                }
                if (obj == Objective.Hack && g._looking) fail($"{at}: they come looking where the task is not to kill");
                if (obj == Objective.Decapitate) { if (set < 0) fail($"{at}: nobody set out"); if (!heard) fail($"{at}: the target's floor is silent"); if (met >= 0 || !left.Select(e => (e.X, e.Y)).SequenceEqual(home)) fail($"{at}: the target left its post"); }
                if (rule) { if (set < 0) fail($"{at}: nobody set out"); if (met < 0) fail($"{at}: in 40 turns they did not find a squad that stood still"); else { found++; sumTurns += met - set; } }
                if (save != null && DecodeMission(DecOf(save)) is { } snap)
                {
                    Cfg.SetBoard(26, 16); int f2 = 0; var h = new Game { NoPersist = true, AutoPlay = true }; h.StartMission(2); h.RunToCheckpoint(ref f2); h.ForcedObjective = obj;
                    h.RestoreMission(snap, 2); loads++;
                    if (h.RulesHash() != hash || !h._looking || !h.HeardOn.SequenceEqual(snapHeard(h))) fail($"{at}: the save forgot that they look");
                }
                if (!rule) continue;
                g = Stage(floors, obj, seed, false); left = g.Enemies.Where(e => e.Alive).ToList(); home = left.Select(e => (e.X, e.Y)).ToList();
                for (int k = 0; k < 12 && Turn(g); k++) ; if (g._looking || g.HeardOn.Count > 0) fail($"{at}: SIGHTLINE_LASTLOOK=0 does nothing");
            }
            // the whole force, unhurt: hidden, nobody comes; known, everybody does who may walk, but the pod of the target
            EarlyLook = true;
            foreach (var obj in new[] { Objective.Eliminate, Objective.Decapitate })
            {
                LastLook = true; Storeys.Tower = 5; var g = new Game().TwinStart(new TwinCase { Obj = obj, Mission = 5, W = Mission.TowerBoardW, H = Mission.TowerBoardH, Seed = 731, Tough = 90 }); g.AutoPlay = false;
                if (!g.SquadConcealed) fail($"look {obj}: vacuous, nobody is hidden");
                for (int k = 0; k < 3 && g.SquadConcealed && Turn(g); k++) if (g._looking && g.SquadConcealed) fail($"look {obj}: they come for a squad nobody knows of");
                g.SquadConcealed = false; int low = g.Enemies.OrderBy(e => g.Grid.FloorAt(e.X)).First().PodId; foreach (var e in g.Enemies) if (e.PodId == low) { e.Hp = 0; e.Alive = false; }     // whoever walks the lobby is dealt with
                for (int k = 0; k < 12 && !g._looking && Turn(g); k++) ;
                if (!g._looking) { fail($"look {obj}: the whole force stays where it is"); continue; }
                foreach (var (pod, b) in g._beats) if (b.Holds != (g.HasHvt && g.Hvt.PodId == pod)) fail($"look {obj}: pod {pod} {(b.Holds ? "stays" : "leaves its target")}");
                // they hold the building, not the lobby, until few are left and it stays quiet: set by hand, so that no fight decides it
                bool Lobby() => g._beats.Values.Any(b => !b.Holds && b.Points.Any(q => g.Grid.FloorAt(q.x) == 0));
                g = new Game().TwinStart(new TwinCase { Obj = obj, Mission = 5, W = Mission.TowerBoardW, H = Mission.TowerBoardH, Seed = 731, Tough = 90 }); g.AutoPlay = false; g.SquadConcealed = false;
                foreach (var e in g.Enemies) (e.X, e.Y) = g.MainSite.Floors.Last().Seat;      // out of everybody's sight
                g._quiet = 9; g.CountQuiet(); if (!g._looking || g._toStreet || Lobby()) fail($"look {obj}: a whole force comes down to the lobby");
                int keep = g.HasHvt ? g.Hvt.PodId : -1, walker = g.Enemies.First(e => e.PodId != keep).PodId;
                foreach (var e in g.Enemies.Where(e => e.PodId != walker).Concat(g.Enemies.Where(e => e.PodId == walker).Skip(1)).Where(e => !(g.HasHvt && e == g.Hvt)).ToList())
                    if (g.Enemies.Count(o => o.Alive) * 2 > g.Enemies.Count) { e.Hp = 0; e.Alive = false; }
                g._quiet = 0; g.CountQuiet(); if (g._toStreet) fail($"look {obj}: the lobby is not left alone for {QuietTurns} turns");
                g._quiet = QuietTurns; g.CountQuiet(); if (!g._toStreet || !Lobby()) fail($"look {obj}: the last ones do not come down to the lobby");
                // the banner promises no more than that: some stay where they are, and nobody has told the others where the squad is
                bool stay = g.Enemies.Any(e => e.Alive && (e.Mobility <= 0 || g.HasHvt && e.PodId == g.Hvt.PodId)); string sub = g.BannerSub ?? "", want = stay ? "Not all of them come" : "do not know where you are";
                if (g.BannerText != "THE LAST ONES COME LOOKING" || !sub.StartsWith("somebody is on ") || !sub.Contains(want) || !sub.EndsWith("do not only wait") || g.BannerTimer < 3f) fail($"look {obj}: the last ones come, and the banner says '{g.BannerText}' / '{sub}', {g.BannerTimer:0.0} s");
            }
            if (loads < 4) fail($"vacuous: {loads} saves of a search");
        }
        finally { (LastLook, EarlyLook, Storeys.Tower, Storeys.Act2, BoardCurve) = was; }
        return $"last look: {found} of {cases} searches found a squad that stood still, after {sumTurns / Math.Max(1.0, found):0.0} turns, {loads} saves";
        static List<int> snapHeard(Game h) => h.Enemies.Where(e => e.Alive).Select(e => h.Grid.FloorAt(e.X)).Distinct().OrderBy(f => f).ToList();
    }

    /// Part of TOWERTEST: nobody is walked past for ever (LookAround). A squad that stands still where it landed, in a corner of the street,
    /// in a room or on the roof is met by the last pod; with the old round some of the same squads never are.
    static string LookAroundTests(Action<string> fail)
    {
        var was = (LastLook, EarlyLook, LookAround, Storeys.Tower, Storeys.Act2, BoardCurve); var missed = new int[2]; int cases = 0, inView = 0, longest = 0;
        try
        {
            Storeys.Act2 = false; BoardCurve = false; LastLook = EarlyLook = true;
            for (int seed = 0; seed < 36; seed++) foreach (int floors in new[] { 3, 4, 5, 6 })
            {
                int kind = seed % 6;            // 0: where they landed, 1: the street, 2 to 5: a floor of the building
                for (int rule = 1; rule >= 0; rule--)
                {
                    LookAround = rule == 1; Storeys.Tower = floors;
                    var g = new Game().TwinStart(new TwinCase { Obj = Objective.Eliminate, Mission = 3 + seed % 7, W = Mission.TowerBoardW, H = Mission.TowerBoardH, Seed = 1700 + seed, Tough = 90 });
                    if (g.MainSite is not { Tower: true }) { fail($"look around: no tower on seed {seed}"); break; }
                    g.AutoPlay = false; g.NoteLanding(); g.SquadConcealed = false; int keep = g.Enemies.OrderByDescending(e => g.Grid.FloorAt(e.X)).First().PodId;
                    foreach (var e in g.Enemies) if (e.PodId != keep) { e.Hp = 0; e.Alive = false; }
                    var left = g.Enemies.Where(e => e.Alive).ToList(); if (left.Count * 2 > g.Enemies.Count || left.All(e => e.Mobility == 0)) break;
                    if (kind > 0)
                    {
                        var all = g.MainSite.Floors.ToList(); int f = Math.Min(kind - 2, floors - 1);
                        var tiles = (kind == 1 ? Enumerable.Range(0, g.Grid.W).SelectMany(x => Enumerable.Range(0, g.Grid.H).Select(y => (x, y))) : all[f].Tiles).Where(t => g.Grid.IsFloor(t.x, t.y) && !left.Any(e => (e.X, e.Y) == t)).OrderBy(t => t).ToList();
                        var at = tiles[(int)(Util.Hash3(seed, floors, 0x7B1) % (uint)tiles.Count)]; var d = g.Grid.CostMap(at.x, at.y, null, out _, 99999);
                        var near = tiles.Where(t => d[t.x, t.y] >= 0).OrderBy(t => d[t.x, t.y]).ToList(); int k = 0;
                        if (near.Count < g.Players.Count) break;
                        foreach (var p in g.Players) { (p.X, p.Y) = near[k++]; p.SyncPos(); }
                    }
                    int met = -1;
                    for (int t = 0; t < 100 && met < 0 && g.Phase == Phase.PlayerTurn; t++)
                    {
                        if (left.Any(e => e.Alive && (e.Active || g.SquadSeesTile(e.X, e.Y)))) { met = t; break; }
                        g.EndPlayerTurn(); for (int i = 0; i < 20000 && !(g.Phase == Phase.PlayerTurn && g._anims.Count == 0); i++) g.Update(1f / 60f);
                    }
                    if (rule == 1) { cases++; if (met == 0) { inView++; break; } longest = Math.Max(longest, met); }
                    if (met >= 0) continue;
                    missed[rule]++; if (rule == 1) fail($"look around: seed {seed} x{floors}, a squad on floor {g.Grid.FloorAt(g.Players[0].X)} at {(g.Players[0].X, g.Players[0].Y)} is not found in 100 turns");
                }
            }
            if (missed[0] == 0) fail("look around: vacuous, the old round finds everybody too");
        }
        finally { (LastLook, EarlyLook, LookAround, Storeys.Tower, Storeys.Act2, BoardCurve) = was; }
        return $"look around: {cases} squads that stood still, {inView} saw the pod at once, {missed[1]} never found (the old round: {missed[0]}), {longest} turns at most";
    }
}
