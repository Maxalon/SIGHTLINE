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
        var was = (LastLook, Storeys.Tower, Storeys.Act2, BoardCurve); int found = 0, cases = 0, loads = 0, sumTurns = 0;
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
            foreach (var (floors, obj, seed) in new[] { (3, Objective.Eliminate, 1), (4, Objective.Eliminate, 2), (5, Objective.Eliminate, 7), (6, Objective.Eliminate, 4), (5, Objective.Decapitate, 5), (4, Objective.Hack, 6) })
            {
                string at = $"look {obj} x{floors}"; bool rule = obj == Objective.Eliminate; cases++;
                var g = Stage(floors, obj, seed, true); if (g.MainSite is not { Tower: true }) { fail($"{at}: no tower"); continue; }
                if (g.Enemies.Count(e => e.Alive) * 2 > g.Enemies.Count) { fail($"{at}: more than half the force is one pod"); continue; }
                var left = g.Enemies.Where(e => e.Alive).ToList(); var home = left.Select(e => (e.X, e.Y)).ToList(); byte[] save = null; ulong hash = 0; int met = -1, set = -1; bool heard = false;
                for (int k = 0; k < 40 && met < 0 && Turn(g); k++)
                {
                    if (g._looking && set < 0) { set = k; if (g._quiet < QuietTurns) fail($"{at}: they set out after {g._quiet} quiet turns"); }
                    if (!g.HeardOn.All(f => g.Enemies.Any(e => e.Alive && g.Grid.FloorAt(e.X) == f))) fail($"{at}: steps on a floor with nobody on it");
                    if (g._looking && g._quiet >= QuietTurns && g.HeardOn.Count == 0) fail($"{at}: they walk and nobody hears them");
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
            if (loads < 4) fail($"vacuous: {loads} saves of a search");
        }
        finally { (LastLook, Storeys.Tower, Storeys.Act2, BoardCurve) = was; }
        return $"last look: {found} of {cases} searches found a squad that stood still, after {sumTurns / Math.Max(1.0, found):0.0} turns, {loads} saves";
        static List<int> snapHeard(Game h) => h.Enemies.Where(e => e.Alive).Select(e => h.Grid.FloorAt(e.X)).Distinct().OrderBy(f => f).ToList();
    }
}
