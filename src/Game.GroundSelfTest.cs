using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// Part of TOWERTEST: the ground floors of Run.MapRule 2 (docs/TOWER.md section 20). Dealt so that nobody meets the same one soon again, and
    /// on real boards each of them can be entered from two sides, crossed to the stair with any one door shut, and fought in.
    static string GroundTests(Action<string> fail)
    {
        var was = (Storeys.Act2, Storeys.Tower, Storeys.Ground, BoardCurve, Run.NewMapRule); var seen = new Dictionary<string, int>(); var over = new Dictionary<string, int>(); int towers = 0, soon = 0, again = 0, boards = 0, fits = 0; string note = "";
        try
        {
            Storeys.Act2 = true; Storeys.Tower = 0; Storeys.Ground = -1; BoardCurve = true;
            for (int seed = 1; seed <= 300; seed++)
            {
                var last = new List<string>(); string was1 = null;
                for (int m = 1; m < Run.MaxMissions; m++)
                {
                    var o = m % 3 == 0 ? Objective.Hack : Objective.Eliminate; var b = Mission.TowerFloorNames(seed * 131, m, o, 2, Run.NewMapRule);
                    seen[b[0]] = seen.GetValueOrDefault(b[0]) + 1; towers++; if (last.TakeLast(2).Contains(b[0])) soon++; last.Add(b[0]); over[b[1]] = over.GetValueOrDefault(b[1]) + 1; if (b[1] == was1) again++; was1 = b[1];
                    if (Mission.TowerFloorNames(seed * 131, m, o, 2, Run.NewMapRule, true)[0] == b[0]) fail($"ground: seed {seed} m{m}: the second try has the {b[0]} again");
                    if (Mission.TowerFloorNames(seed * 131, m, o, 2, 1)[0] != "LOBBY") fail("ground: an older campaign lost its LOBBY");
                }
                if (Mission.TowerFloorNames(seed * 131, Run.MaxMissions, Objective.Decapitate, 2, Run.NewMapRule)[0] != "LOBBY") fail("ground: the finale lost its LOBBY");
            }
            if (seen.Count != Mission.GroundNames.Length || seen.Values.Max() * 4 > towers || soon > 0) fail($"ground: {seen.Count} plans in {towers} towers, the most common {seen.Values.Max() * 100 / towers}%, {soon} met again within two missions");
            string Say(Dictionary<string, int> of) => string.Join(", ", of.OrderByDescending(p => p.Value).Select(p => $"{p.Key} {p.Value * 100 / towers}%"));
            note = $"{Say(seen)}; over them {Say(over)}, the same as in the last mission {again * 100 / towers}%";

            for (int plan = 0; plan < Mission.GroundNames.Length; plan++) for (int floors = 3; floors <= 6; floors++) for (int seed = 0; seed < 4; seed++) foreach (var obj in new[] { Objective.Eliminate, Objective.Sabotage })
            {
                Storeys.Ground = plan; Storeys.Tower = floors; string at = $"ground {Mission.GroundNames[plan]} x{floors} seed{seed} {obj}"; int shut = Mission.TowersShut;
                var g = StageBoard(seed * 17 + floors * 300 + plan, 3 + seed * 2 % 7, obj, seed % 3 * 4); var gr = g.Grid; var s = g.MainSite; boards++;
                if (s is not { Tower: true } || s.Name != Mission.GroundNames[plan]) { fail($"{at}: stands on the {s?.Name}"); continue; }
                if (Mission.TowersShut > shut) fail($"{at}: not opened up");
                var p0 = g.Players.First(p => !p.IsVip); if (Mission.TowerTrouble(gr, s, p0.X, p0.Y, out _) is { } bad) fail($"{at}: somebody is shut in on the {bad.Name}");
                int cover = s.Tiles.Count(q => !gr.IsFloor(q.x, q.y)); if (cover * 100 < s.Tiles.Count * 5 || cover * 100 > s.Tiles.Count * 22) fail($"{at}: {cover} pieces of cover");
                var sides = s.Doors.Select(d => (d.ox - d.x, d.oy - d.y)).Distinct().Count(); if (s.Doors.Count < 3 || sides < 2) fail($"{at}: {s.Doors.Count} ways in on {sides} sides");
                foreach (var d in s.Doors)
                {
                    var way = gr.CostMap(p0.X, p0.Y, (x, y) => (x, y) == (d.x, d.y), out _, 99999);
                    if (way[s.Low.x, s.Low.y] < 0 || s.Ladders.Any(l => l.y >= s.Y + Mission.TowerD && way[l.x, l.y] < 0)) fail($"{at}: with {(d.x, d.y)} shut there is no way up");
                }
                foreach (var e in g.Enemies.Where(e => gr.FloorAt(e.X) == 0)) foreach (var p in g.Players.Where(p => gr.FloorAt(p.X) == 0)) if (Util.TileDist(p.X, p.Y, e.X, e.Y) <= g.AlertRange) fail($"{at}: {e.Cls} stands {Util.TileDist(p.X, p.Y, e.X, e.Y):0} tiles from the landing");
                fits += s.Doors.Count;
            }
        }
        finally { (Storeys.Act2, Storeys.Tower, Storeys.Ground, BoardCurve, Run.NewMapRule) = was; }
        return $"ground floors: {note}; {boards} boards, {fits / Math.Max(1.0, boards):0.0} ways in";
    }

    /// Part of TOWERTEST: THE LAST ONE COMES (Game.LastOne). One hostile left on a far floor, broken, who last knew of the squad in the lobby: whatever
    /// its class it is nearer turn by turn and meets a squad that stands still. With SIGHTLINE_LASTCOMES=0 it runs, or stays where it is.
    static string LastOneTests(Action<string> fail)
    {
        var was = (LastComes, Storeys.Tower, Storeys.Act2, BoardCurve, Storeys.Ground, Run.NewMapRule); var met = new int[2]; var turns = new int[2]; int cases = 0;
        try
        {
            Storeys.Act2 = false; BoardCurve = false; Storeys.Ground = -1;
            Run.NewMapRule = Math.Min(Run.NewMapRule, 5);      // the stage hangs on the force of the node: by rule 6 mission 5 may be the one behind an event, and there most come without the rule too
            foreach (string cls in new[] { "GRUNT", "DOORMAN", "SNIPER", "MEDIC", "SPOTTER", "PIKEMAN" }) foreach (int floors in new[] { 3, 5 }) for (int seed = 0; seed < 3; seed++) for (int rule = 1; rule >= 0; rule--)
            {
                LastComes = rule == 1 && was.LastComes; Storeys.Tower = floors; string at = $"last one {cls} x{floors} seed{seed}";
                var g = new Game().TwinStart(new TwinCase { Obj = Objective.Eliminate, Mission = 5, W = Mission.TowerBoardW, H = Mission.TowerBoardH, Seed = 2600 + seed * 7 + floors, Tough = 90 }); g.AutoPlay = false; g.SquadConcealed = false;
                var all = g.MainSite.Floors.ToList(); var e = g.Enemies.FirstOrDefault(q => q.Mobility > 0); if (e == null) continue;
                foreach (var o in g.Enemies) if (o != e) { o.Hp = 0; o.Alive = false; }
                e.Cls = cls; e.Answer = AnswerKind.None; e.Hp = e.MaxHp; e.Alert = AlertLevel.Alert; e.Routed = RoutDuration; if (cls != "DOORMAN") e.Wire = null; else { var w = all[^2].Doors[0]; e.Wire = (w.x, w.y, w.ox, w.oy); }
                var free = all[^2].Tiles.Where(t => g.Grid.IsFloor(t.x, t.y) && !g.IsOccupiedByOther(t.x, t.y, e) && !g.SquadSeesTile(t.x, t.y)).OrderBy(t => Util.TileDist(t.x, t.y, all[^2].Seat.x, all[^2].Seat.y)).ThenBy(t => t).First(); (e.X, e.Y) = free; e.SyncPos();
                foreach (var p in g.Players.Where(p => p.Alive && !p.IsVip)) g.Learn(e.PodId, p, p.X, p.Y);
                if (g.LastOne(e) != LastComes) fail($"{at}: is it the last one?"); if (rule == 1) cases++;
                int k = 0; for (; k < 7 && g.Phase == Phase.PlayerTurn && !g.SquadSeesTile(e.X, e.Y); k++) { g.EndPlayerTurn(); for (int i = 0; i < 20000 && !(g.Phase == Phase.PlayerTurn && g._anims.Count == 0); i++) g.Update(1f / 60f); }
                bool here = g.SquadSeesTile(e.X, e.Y); if (here) { met[rule]++; turns[rule] += k; } else if (rule == 1) fail($"{at}: not with the squad after {k} turns, on floor {g.Grid.FloorAt(e.X)}");
            }
            if (met[0] * 2 > cases) fail($"last one: vacuous, {met[0]} of {cases} come without the rule");
        }
        finally { (LastComes, Storeys.Tower, Storeys.Act2, BoardCurve, Storeys.Ground, Run.NewMapRule) = was; }
        return $"last one: {met[1]} of {cases} come to a squad that waits, after {turns[1] / Math.Max(1.0, met[1]):0.0} turns (without the rule {met[0]})";
    }
}
