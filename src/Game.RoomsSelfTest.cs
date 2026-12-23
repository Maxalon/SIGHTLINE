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
    static Game StageBoard(int seed, int mission, Objective obj, int heat = 0)
    {
        Util.Reseed(91000 + seed);
        var g = new Game { NoPersist = true, ForcedObjective = obj };
        g._run = new Run(); g._run.Start(); g._run.HeatLevel = heat;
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
}
