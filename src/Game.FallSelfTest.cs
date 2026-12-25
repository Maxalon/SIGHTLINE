using System;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// Part of SIGHTLINE_TOWERTEST: a fall of more than one floor in the towers of missions 3 to 9 (docs/TOWER.md section 2). Where there is such
    /// an edge it is marked, said and priced beforehand, and it kills both sides, the target and whoever is carried; one floor does not;
    /// a wall blown out makes a new one; SIGHTLINE_TOWERFALL=0 has none of it.
    static string FallTests(Action<string> fail)
    {
        bool on = Storeys.FallKills, curve = BoardCurve; int boards = 0, with = 0, edges = 0, over = 0, blown = 0, one = 0;
        try
        {
            BoardCurve = true; Storeys.Act2 = true;
            foreach (var obj in new[] { Objective.Eliminate, Objective.Decapitate, Objective.Rescue })
                for (int floors = 4; floors <= 6; floors++) for (int seed = 0; seed < 8; seed++)
                {
                    string at = $"fall {obj} seed{seed} x{floors}"; Storeys.Tower = floors; Game Stage() => StageBoard(seed * 53 + floors, 5, obj, 0);
                    var g = Stage(); boards++; if (g.RoofFight) { fail($"{at}: the finale"); continue; }
                    // every edge that goes down more than one floor is marked, whatever stands below it
                    foreach (var s in g.MainSite.Floors.Skip(2)) foreach (var (x, y) in s.Tiles.Where(t => g.Grid.IsFloor(t.x, t.y))) foreach (var (dx, dy) in Around)
                    {
                        if (g.Grid.InBounds(x + dx, y + dy) || g.Grid.Across(x, y, dx, dy) is not { x: >= 0 } t || Edges.BlocksMove(g.Grid.RimEdge(x, y, t.x, t.y))) continue;
                        if (g.Grid.LevelAt(x, y) - g.Grid.LevelAt(t.x, t.y) > Heights.Max && !g.AtLedge(x, y)) fail($"{at}: an open edge at ({x},{y}) on floor {g.Grid.FloorAt(x)} that nothing marks");
                    }
                    var all = g.Ledges().ToList(); edges += all.Count;
                    if (all.Count > 0) { with++; if (g.FallBrief == null) fail($"{at}: the briefing does not say it"); }
                    if (all.Count == 0)
                    {
                        // the wall of the floor under the roof, blown out from the inside
                        var s = g.MainSite.Floors.ElementAt(floors - 2);
                        foreach (var (x, y) in s.Tiles.Where(t => g.Grid.IsFloor(t.x, t.y)))
                        {
                            var d = Around.FirstOrDefault(d => !g.Grid.InBounds(x + d.dx, y + d.dy) && g.Grid.Across(x, y, d.dx, d.dy) is { x: >= 0 } t && g.Grid.IsFloor(t.x, t.y) && g.Grid.LevelAt(x, y) - g.Grid.LevelAt(t.x, t.y) > Heights.Max && Edges.BlocksMove(g.Grid.RimEdge(x, y, t.x, t.y)));
                            if (d == (0, 0)) continue;
                            g.BlowOpen(x, y); if (!g.AtLedge(x, y) || !g.Ledges().Any()) fail($"{at}: the wall at ({x},{y}) is gone and nothing marks the edge"); else blown++;
                            break;
                        }
                        continue;
                    }
                    Unit Over(Game q, Unit by, Unit who)
                    {
                        var l = q.Ledges().First(l => q.Grid.IsFloor(l.x - l.dx, l.y - l.dy)); (who.X, who.Y) = (l.x, l.y); who.SyncPos(); (by.X, by.Y) = (l.x - l.dx, l.y - l.dy); by.SyncPos();
                        q.Grid.Push(l.x, l.y, l.dx, l.dy, out int fall); if ((q.LedgeWord(who, fall) != null) != Storeys.FallKills) fail($"{at}: the aim of the shove does not say what it does");
                        if (Storeys.FallKills && !(q.LedgeWorth(q.Enemies[0], l.x, l.y, false, q.Players) < 0)) fail($"{at}: a hostile does not mind the edge");
                        q.Enqueue(new ShoveAnim(by, who, l.dx, l.dy), by.Team); q.Settle(); return who;
                    }
                    var a = Stage(); var mate = a.Players[1]; var man = a.Players[0]; mate.Hp = 0; mate.Downed = mate.WasDownedThisMission = true; mate.DownedTurns = 3; man.Carrying = mate; mate.CarriedBy = man;
                    Over(a, a.Enemies[0], man); if (man.Alive || man.Downed) fail($"{at}: a soldier over the edge is {(man.Downed ? "down" : "alive")}"); else over++;
                    if (mate.Alive) fail($"{at}: whoever was carried over the edge lives");
                    var b = Stage(); var foe = b.HasHvt ? b.Hvt : b.Enemies[0]; if (Over(b, b.Players[0], foe).Alive) fail($"{at}: {(b.HasHvt ? "the target" : "a hostile")} survives the edge"); else over++;
                    if (b.HasHvt) { b.CheckEnd(); if (b.Phase is Phase.PlayerTurn or Phase.EnemyTurn or Phase.Lose && b.Hvt.Alive) fail($"{at}: the target fell and the mission is not won"); }
                    Storeys.FallKills = false;
                    try { var c = Stage(); if (c.Ledges().Any() || c.FallBrief != null) fail($"{at}: edges without the rule"); else { var l = all.First(l => c.Grid.IsFloor(l.x - l.dx, l.y - l.dy)); var p = c.Players[0]; (p.X, p.Y) = (l.x, l.y); p.SyncPos(); c.Enqueue(new ShoveAnim(c.Enemies[0], p, l.dx, l.dy), Team.Enemy); c.Settle(); if (!p.Alive) fail($"{at}: SIGHTLINE_TOWERFALL=0 still kills"); } }
                    finally { Storeys.FallKills = true; }
                    // one floor, off the balcony: the old fall
                    var e = Stage(); var m = e.Players[0]; int hp = m.Hp = 9; var low = e.MainSite.Floors.ElementAt(1);
                    foreach (var (x, y) in low.Tiles) foreach (var (dx, dy) in Around)
                        if (one <= over && m.Hp == hp && e.Grid.IsFloor(x, y) && !e.Grid.InBounds(x + dx, y + dy) && e.Grid.Push(x, y, dx, dy, out int f1) && f1 > 0)
                        { (m.X, m.Y) = (x, y); m.SyncPos(); e.Enqueue(new ShoveAnim(e.Enemies[0], m, dx, dy), Team.Enemy); e.Settle(); if (!m.Alive || m.Hp < hp - Heights.Max) fail($"{at}: one floor took {hp - m.Hp}"); one++; }
                }
        }
        finally { Storeys.FallKills = on; BoardCurve = curve; }
        if (over == 0 || blown == 0 || one == 0) fail($"vacuous: {over} over an edge, {blown} walls blown out, {one} falls of one floor");
        return $"falls: {with} of {boards} towers with a deadly edge, {edges} edges, {over} over one, {blown} walls blown out, {one} falls of one floor";
    }
}
