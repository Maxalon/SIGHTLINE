using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// Part of MARCHTEST, by six soldiers. (p) One of them cannot go: the others do, and the order says who stays and why; SIGHTLINE_MARCHPART=0 fails.
    /// (q) One order over several floors: nobody is more than a landing ahead of half the squad, and it takes no more turns; SIGHTLINE_MARCHLANDING=0 fails.
    /// (r) A task in reach of one, and MARCH ON: they can still do it afterwards; SIGHTLINE_MARCHLEAVES=0 fails.
    /// (s) Whoever is set aside at a task and blocks the ladder is named at the first MARCH ON, not turns later; SIGHTLINE_MARCHATONCE=0 fails.
    /// Many seeds: SIGHTLINE_MARCHSEEDS=<n> and SIGHTLINE_MARCHLEG=<p|q|r|s>, from SIGHTLINE_MARCHFROM on.
    static (List<string> bad, string sum) MarchPartTest(int wide, Action<Game> Alone, Func<Game, (int x, int y), bool> Send, Action<Game, Action<Game>> Settle, Action<Game> Look)
    {
        var bad = new List<string>(); string sum = ""; int.TryParse(Environment.GetEnvironmentVariable("SIGHTLINE_MARCHFROM"), out int from); string pick = Environment.GetEnvironmentVariable("SIGHTLINE_MARCHLEG"); bool Leg(string l) => pick == null || pick == l;
        Game Six(int seed, int floors, Objective obj)
        {
            Storeys.Tower = floors; var g = StageBoard(7700 + seed, 9, obj); while (g._run.Squad.Count < 6) g._run.Squad.Add(Mission.MakeRecruit());
            foreach (var u in g._run.Squad) (u.Benched, u.Wound) = (false, 0); g.SetupMission(9); g.CachePresent = false; Look(g); Alone(g); Settle(g, null); return g;
        }
        static void Press(Game g) { g._walkEnd = g._armedAt = -9; g.RequestEndTurn(); }
        List<(int x, int y)> Tiles(Game g, int f) => Enumerable.Range(0, g.Grid.AW * g.Grid.H).Select(n => (x: n % g.Grid.AW, y: n / g.Grid.AW)).Where(t => g.Grid.InBounds(t.x, t.y) && g.Grid.FloorAt(t.x) == f && g.Grid.IsFloor(t.x, t.y) && !g.Neck(g.Grid, t.x, t.y)).ToList();
        void Put(Game g, Unit u, (int x, int y) t) { (u.X, u.Y) = t; u.SyncPos(); }
        // a way off: some turns to go for all of them
        (int x, int y) Goal(Game g, Random r, int floor, int min, int max)
        {
            var c = g.Known().CostMap(g.MarchSquad[0].X, g.MarchSquad[0].Y, null, out _, 99999); var d = g.Dangers(g.Known());
            var l = Tiles(g, floor).Where(t => c[t.x, t.y] >= min && c[t.x, t.y] <= max && d[t.x, t.y] == 0 && g.UnitAt(t.x, t.y) == null).ToList(); return l.Count == 0 ? (-1, -1) : l[r.Next(l.Count)];
        }

        if (Leg("p"))
        {
            int cases = 0, none = 0, refused = 0, clean = 0, there = 0, turns = 0, presses = 0, stayed = 0, after = 0; List<double> ms = new(), free = new(); string log = "", faults = ""; void Wrong(string t) => faults += "\n     " + t;
            static string Told(MarchPlan p) => p.No + "|" + string.Join(";", p.Legs.Select(l => $"{l.U.Name}>{l.Slot} {string.Join(" ", l.Path)}"));
            for (int seed = from; seed < from + (wide > 0 ? wide : 7); seed++) foreach (int floors in new[] { 6, 0 })
            {
                var r = new Random(seed); var g = Six(seed, floors, Objective.Eliminate); var sq = g.MarchSquad; if (sq.Count != 6) { bad.Add($"(p) seed{seed}: {sq.Count} soldiers"); continue; }
                if (floors > 0) { var up = Tiles(g, 1); var at = up[r.Next(up.Count)]; foreach (var (u, t) in sq.Take(2 + seed % 2).Zip(up.OrderBy(t => Util.TileDist(t.x, t.y, at.x, at.y)))) Put(g, u, t); Look(g); }      // two or three of them are a floor further on
                var to = floors > 0 ? Goal(g, r, 2, 1, 9999) : Goal(g, r, 0, 45, 90); if (to.x < 0) continue; int kind = seed % 4; var who = sq[r.Next(6)]; Unit gun = null;
                var pace = System.Diagnostics.Stopwatch.StartNew(); var before = g.PlanMarch(sq, to, null, true); free.Add(pace.Elapsed.TotalMilliseconds); if (before.No != null || before.Stay.Count > 0) continue;
                bool part = MarchPart; MarchPart = false; if (Told(g.PlanMarch(sq, to, null, true)) != Told(before)) Wrong($"{seed}x{floors}: nobody is hindered and the plan is another one"); MarchPart = part;
                void Fire(Unit u) { for (int x = u.X - 1; x <= u.X + 1; x++) for (int y = u.Y - 1; y <= u.Y + 1; y++) if (g.Grid.InBounds(x, y) && g.Grid.FloorAt(x) == g.Grid.FloorAt(u.X) && g.UnitAt(x, y) == null) g.Grid.Fire[x, y] = 3; }
                switch (kind)
                {
                    case 0: gun = g.Enemies[^1]; g.CallStrike(gun, who.X, who.Y, SiegeFuse); break;
                    case 1: Fire(who); break;
                    case 2: who.AddStatus(StatusKind.Bleed, 9); break;
                    case 3: Fire(who); Fire(sq[(sq.IndexOf(who) + 1) % 6]); break;
                }
                Look(g); var k = g.Known(); var danger = g.Dangers(k, goal: to); var all = new HashSet<Unit>(sq); if (danger[to.x, to.y] != 0) continue;
                g.SquadPicked = true; var can = sq.Where(u => !u.HasStatus(StatusKind.Bleed) && ((u.X, u.Y) == to || g.Leg(u, to, null, k, danger, all) != null)).ToList(); if (can.Count == 6) { none++; }
                var clock = System.Diagnostics.Stopwatch.StartNew(); var p = g.PlanMarch(sq, to, null, true); ms.Add(clock.Elapsed.TotalMilliseconds);
                if (can.Count == 0) continue; cases++;
                string Here() => $"{seed}x{floors} kind{kind} {who.Name}: {can.Count} could, '{p.No}' {p.Legs.Count} go";
                if (p.No != null) { refused++; log += $"\n     refused {Here()}"; continue; }
                clean++; stayed += p.Stay.Count;
                // whoever is not among those who go is named, with the reason, and is none who could
                foreach (var u in sq) if (p.Legs.Any(l => l.U == u) == p.Stay.Any(q => q.u == u)) Wrong($"{Here()}: {u.Name} neither goes nor stays, or both");
                foreach (var (u, why) in p.Stay) if (string.IsNullOrEmpty(why) || can.Contains(u) && !why.Contains("IN THE WAY")) Wrong($"{Here()}: {u.Name} could go and stays, '{why}'");
                (g.HoverX, g.HoverY, g.HoverValid) = (to.x, to.y, true); g._planKey = default; g.MarchHover(); string line = g.MarchLine(to.x, to.y);
                if (p.Stay.Count > 0 && (line?.Contains(" STAY") != true || p.Stay.Count < 4 && p.Stay.Any(q => !line.Contains(q.u.Name)) || p.Stay.Any(q => !line.Contains(q.why.Split(' ')[0] is var w && w.StartsWith("BLEED") ? "BLEED" : w) || !g.Stays(q.u) || g.Goes(q.u)))) Wrong($"{Here()}: before the click it says '{line}'");
                g.SquadPicked = true; g.MarchClick(to.x, to.y); if (g._orders.Count != p.Legs.Count || p.Stay.Count > 0 && (g.MarchNote?.Contains(" STAY") != true || g.MarchCount != $"{p.Legs.Count}/6" || p.Stay.Any(q => !g.Stays(q.u)))) Wrong($"{Here()}: ordered {g._orders.Count}, the button '{g.MarchCount}', the note '{g.MarchNote}'");
                var stay = p.Stay.Select(q => q.u).ToList(); var was = sq.ToDictionary(u => u, u => (u.X, u.Y)); int hp = sq.Sum(u => u.Hp), begun = g._turnCount; bool hot = false;
                void Watch(Game h) { if (h._anims.Count > 0 || h.Phase != Phase.PlayerTurn || h._turnCount != begun) return; var d = h.Dangers(h.Known()); hot |= sq.Any(u => (u.X, u.Y) != was[u] && d[u.X, u.Y] != 0); }
                Press(g); Settle(g, Watch); presses++;
                if (stay.Any(u => (u.X, u.Y) != was[u])) Wrong($"{Here()}: somebody who was to stay has moved"); if (sq.All(u => (u.X, u.Y) == was[u]) && (g._turnCount == begun || g._orders.Count == 0)) Wrong($"{Here()}: nobody has moved, '{g.MarchNote}'");
                if (g._turnCount == begun && g._orders.Count > 0) { Settle(g, Watch); /* the question outlives the next frames */ if (stay.Count > 0 && !g.EndTurnArmed && g.MarchNote?.Contains("MARCH ON") != true) Wrong($"{Here()}: the turn waits and does not ask, '{g.MarchNote}'"); if (g.UnderStrike.Count > 0) Wrong($"{Here()}: {g.UnderStrike.Count} are left under the strike, '{g.MarchNote}'"); presses++; Press(g); Settle(g, Watch); }
                if (hot || kind == 0 && sq.Sum(u => u.Hp) < hp) Wrong($"{Here()}: somebody stopped on a danger, {hp} HP > {sq.Sum(u => u.Hp)}, '{g.MarchNote}'");
                // the way is free again: whoever stayed comes after without another click
                if (gun != null) gun.ChargeTurns = 0; g.Grid.ClearHazards(); foreach (var u in sq) u.Statuses.Clear(); Look(g); if (stay.Count > 0 && g._orders.Count == 0 && g.MarchNote?.Contains("MARCH STOPPED") != true) { Wrong($"{Here()}: the march is over after a turn, '{g.MarchNote}'"); continue; }
                for (int guard = 0; guard < 30 && g.Phase == Phase.PlayerTurn; guard++) { if (g._orders.Count == 0) { if (g.MarchNote?.Contains("IS THERE") == true) break; presses += 2; if (!Send(g, to)) break; } int t = g._turnCount; presses++; Press(g); Settle(g, Watch); if (guard == 1) after += stay.Count(u => (u.X, u.Y) != was[u]); if (g._turnCount == t && g.Phase == Phase.PlayerTurn && !g.MarchWaits && g._orders.Count > 0) { presses++; g.EndPlayerTurn(); Settle(g, Watch); } }
                turns += g._turnCount - begun; if (sq.All(u => g.Grid.FloorAt(u.X) == g.Grid.FloorAt(to.x) && Util.TileDist(u.X, u.Y, to.x, to.y) < 9)) there++; else log += $"\n     not all there {Here()}, to {to}: '{g.MarchNote}' {string.Join(" ", sq.Select(u => $"{u.Name} {u.X},{u.Y}"))}";
            }
            sum += $"; (p) {cases} squads with somebody hindered ({none} not really): {refused} refused, {clean} go and {stayed} soldiers stay, {after} of them come after, {there} squads all there in {turns} turns and {presses} presses; to plan {ms.Average():0} ms, {ms.Max():0} at most (nobody hindered {free.Average():0}, {free.Max():0}){(wide > 0 ? log : "")}";
            if (faults != "") bad.Add($"(p) wrong:{faults}"); if (there * 10 < clean * 9) bad.Add($"(p) {there} of {clean} squads all there;{log}");
            if (cases < 8) bad.Add($"(p) vacuous: {cases}"); if (refused > 0) bad.Add($"(p) {refused} of {cases}: nobody goes because one cannot;{log}");
        }

        if (Leg("q"))
        {
            int climbs = 0, turns = 0, ahead = 0, most = 0, lost = 0, words = 0, endAhead = 0, presses = 0, lone = 0; string log = "";
            for (int seed = from; seed < from + (wide > 0 ? wide : 6); seed++)
            {
                var r = new Random(seed); var g = Six(seed, 6, Objective.Eliminate); var sq = g.MarchSquad; int up = 3 + seed % 2; var to = Goal(g, r, up, 1, 9999); if (to.x < 0) continue;
                int Gap() => sq.Max(u => g.Grid.FloorAt(u.X)) - sq.Min(u => g.Grid.FloorAt(u.X)); int worst = 0, begun = g._turnCount, last = begun, seen = 0; string words1 = ""; bool bare = false;
                void Watch(Game h) { if (h._anims.Count == 0 && h.Phase == Phase.PlayerTurn && Gap() is var d) { if (d > 1) seen++; worst = Math.Max(worst, d); int top = sq.Max(u => g.Grid.FloorAt(u.X)); if (sq.Count(u => g.Grid.FloorAt(u.X) >= top - 1) < 4) bare = true; } if (h._turnCount != last) { last = h._turnCount; if (Gap() > 1) endAhead++; } }
                if (!Send(g, to)) { words++; log += $" {seed}:'{g._marchNote}'"; continue; }
                climbs++; int guard = 0;
                for (; guard < 40 && g.Phase == Phase.PlayerTurn && sq.Any(u => g.Grid.FloorAt(u.X) != up); guard++)
                {
                    if (g._orders.Count == 0 && !Send(g, to)) { words1 += $" '{g._marchNote}'"; break; }
                    int t = g._turnCount; g._marchNote = null; presses++; Press(g); Settle(g, Watch);
                    if (g._marchNote is { } n && (n.Contains("WAY") || n.Contains("BLOCK")) && !n.Contains("LONGER")) { words++; words1 += $" '{n}'"; }
                    if (g._turnCount == t && g.Phase == Phase.PlayerTurn && !g.MarchWaits) { presses++; g.EndPlayerTurn(); Settle(g, Watch); }
                }
                int n1 = g._turnCount - begun; turns += n1; if (sq.Any(u => g.Grid.FloorAt(u.X) != up)) lost++; if (worst > 1) ahead++; if (bare) lone++; most = Math.Max(most, worst); log += $" {seed}:{n1}{(worst > 1 ? "/" + worst : "")}{words1}";
            }
            sum += $"; (q) {climbs} climbs of several floors in {turns} turns and {presses} presses: {ahead} with somebody more than a landing ahead, {most} at worst, {lone} with half of the squad left further behind, {endAhead} turns ended so, {lost} not all there, {words} words of the way{(wide > 0 ? log : "")}";
            if (climbs < 5) bad.Add($"(q) vacuous: {climbs}"); if (lone > 0) bad.Add($"(q) {lone} of {climbs}: somebody runs two floors ahead of half the squad;{log}"); if (lost > 0) bad.Add($"(q) {lost} of {climbs} not all there;{log}");
        }

        if (Leg("r"))
        {
            int told = 0, shut = 0, later = 0; string log = "";
            for (int seed = wide > 0 ? from : 7; seed < (wide > 0 ? from + wide : 10); seed++) /* 7 and 9 fail without the change */ foreach (var (obj, floors) in new[] { (Objective.Steal, 5), (Objective.Hack, 5), (Objective.Sabotage, 5), (Objective.Hack, 0), (Objective.Sabotage, 0), (Objective.Steal, 0) })
            {
                var r = new Random(seed); var g = Six(seed, floors, obj); var sq = g.MarchSquad; var goals = g.WorkSites.ToList(); if (goals.Count == 0) continue; var (gx, gy) = goals[r.Next(goals.Count)]; int f = g.Grid.FloorAt(gx);
                // they stand together a turn or so before it, on its floor
                var c = g.Grid.CostMap(gx, gy, null, out _, 200, toward: true); var near = Tiles(g, f).Concat(f > 0 ? Tiles(g, f - 1) : new()).Where(t => c[t.x, t.y] is var d && d >= (seed % 4 < 2 ? 14 : 34) && d <= (seed % 4 < 2 ? 40 : 90)).ToList(); if (near.Count < 8) continue;
                var at = near[r.Next(near.Count)]; foreach (var (u, t) in sq.Zip(near.OrderBy(t => Util.TileDist(t.x, t.y, at.x, at.y)))) Put(g, u, t); Look(g); Settle(g, null);
                // sent past it or to it
                var beyond = Tiles(g, f).Where(t => c[t.x, t.y] is >= 0 and < 30 && Util.TileDist(t.x, t.y, at.x, at.y) > 6).ToList(); if (beyond.Count == 0) continue; var to = seed % 2 == 0 ? beyond.OrderBy(t => c[t.x, t.y]).First() : beyond[r.Next(beyond.Count)];
                if (!Send(g, to)) continue;
                bool Can(Unit u) { if (u.ActionsLeft < 1) return false; if (g.WorkSites.Any(s => g.Grid.Near(u.X, u.Y, s.x, s.y, 1))) return true; if (u.ActionsLeft < 2) return false; g.Selected = u; g.RecomputeMoveCost(); return g.WorkSites.Any(s => Tiles0(s).Any(t => g.MoveCost[t.x, t.y] is > 0 and var m && m <= u.MoveBudget)); }
                IEnumerable<(int x, int y)> Tiles0((int x, int y) s) { for (int x = s.x - 1; x <= s.x + 1; x++) for (int y = s.y - 1; y <= s.y + 1; y++) if (g.Grid.InBounds(x, y) && g.Grid.Near(x, y, s.x, s.y, 1)) yield return (x, y); }
                for (int guard = 0; guard < 8 && g.Phase == Phase.PlayerTurn && g._orders.Count > 0; guard++)
                {
                    int t = g._turnCount; Press(g); Settle(g, null); Settle(g, null);
                    if (g._marchNote?.Contains("IN REACH OF") != true || g._marchNote.Contains("INTEL") || g._aside is not { } who) { if (g._turnCount == t && !g.MarchWaits) { g.EndPlayerTurn(); Settle(g, null); } continue; }
                    told++; bool atStart = g.MarchWaits; string note = g._marchNote, stood = string.Join(" ", sq.Select(u => $"{u.Name[..2]}{u.X},{u.Y}:{u.ActionsLeft}")); if (!Can(who)) { shut++; log += $"\n     {seed} {obj}x{floors} at once: {note} {(atStart ? "waits" : "")} [{stood}]"; break; }
                    if (atStart) { later++; g.Selected = who; int turn = g._turnCount; Press(g); Settle(g, null); if (g._turnCount == turn && !Can(who)) { shut++; log += $"\n     {seed} {obj}x{floors} after MARCH ON: {note}, sites {string.Join(" ", g.WorkSites)} [{stood}] > [{string.Join(" ", sq.Select(u => $"{u.Name[..2]}{u.X},{u.Y}:{u.ActionsLeft}"))}] '{g._marchNote}'"; } if (g._turnCount != turn) { shut++; log += $"\n     {seed} {obj}x{floors}: the turn ended over it"; } }
                    break;
                }
            }
            sum += $"; (r) {told} told of a task in reach, {later} of them before anybody walked: {shut} could no longer do it{(wide > 0 ? log : "")}";
            if (told < 8) bad.Add($"(r) vacuous: {told}"); if (shut > 0) bad.Add($"(r) {shut} of {told} were told of a task in reach and could not do it after MARCH ON;{log}");
        }
        if (Leg("s"))
        {
            int cases = 0, late = 0, never = 0, twice = 0; string log = "";
            for (int seed = from; seed < from + (wide > 0 ? wide : 16); seed++)
            {
                var g = Six(seed, 4 + seed % 2, Objective.Hack); var sq = g.MarchSquad; if (sq.Count != 6) continue; var r = new Random(seed); int up = 1 + seed % 2; var to = Goal(g, r, up, 1, 9999); if (to.x < 0) continue;
                // where the first one's way leaves the floor under it: one of them stands there, the others behind on the way
                g.SquadPicked = true; var way = g.Leg(sq[0], to, null, g.Known(), g.Dangers(g.Known(), goal: to), new HashSet<Unit>(g.Players)); g.SquadPicked = false; if (way == null) continue;
                int at = Enumerable.Range(0, way.Path.Count - 1).LastOrDefault(i => g.Grid.FloorAt(way.Path[i].x) != g.Grid.FloorAt(way.Path[i + 1].x), -1); if (at < 0) continue; var foot = way.Path[at]; int f = g.Grid.FloorAt(foot.x); var by = sq[3];
                var c = g.Grid.CostMap(foot.x, foot.y, null, out _, 200, toward: true); var back = Tiles(g, f).Where(t => t != foot && c[t.x, t.y] is > 8 and < 40 && g.UnitAt(t.x, t.y) == null).OrderBy(t => c[t.x, t.y]).Take(5).ToList(); if (back.Count < 5) continue;
                Put(g, by, foot); foreach (var (u, t) in sq.Where(u => u != by).Zip(back)) Put(g, u, t); Look(g); Settle(g, null);
                (int x, int y) old = g.Terminal; g.Terminal = (-1, -1); bool sent = Send(g, to); if (!sent || !g._orders.ContainsKey(by)) continue;
                g.Terminal = Tiles(g, f).Where(t => t != foot && g.Grid.Near(foot.x, foot.y, t.x, t.y, 1) && g.UnitAt(t.x, t.y) == null).DefaultIfEmpty((-1, -1)).First(); if (g.Terminal.x < 0) continue;
                // with them gone, would the others go the same way? else nobody is in the way
                var none = new HashSet<Unit>(g.Players); var but = new HashSet<Unit>(g.Players.Where(p => p != by)); g.SquadPicked = true; bool blocks = sq.Any(u => u != by && g.Leg(u, to, null, g.Known(), g.Dangers(g.Known()), none) is { } a && (g.Leg(u, to, null, g.Known(), g.Dangers(g.Known()), but) is not { } b || b.Cost > a.Cost + Detour)); g.SquadPicked = false; if (!blocks) continue;
                int begun = g._turnCount, presses = 0, said = -1, more = 0; string notes = "";
                for (; presses < 14 && g._turnCount < begun + 6 && g.Phase == Phase.PlayerTurn && g._orders.Count > 0;)
                {
                    int t = g._turnCount; Press(g); Settle(g, null); presses++; notes += $" | t{g._turnCount - begun} {g.MarchNote}"; if (g.MarchNote?.Contains($"{by.Name} IS IN THE WAY OF") == true || g.MarchNote?.Contains($"{by.Name}, WHO IS IN THE WAY OF") == true) { if (said < 0) said = t - begun; else if (t - begun == said) more++; if (said >= 0 && t - begun > said) break; }
                    else if (g._turnCount == t && !g.MarchWaits) { g.EndPlayerTurn(); Settle(g, null); }
                }
                if (by.X != foot.x || by.Y != foot.y) continue; cases++; if (said < 0) never++; else if (said > 0) late++; if (more > 1) twice++; log += $"\n     {seed}: said {said}, {by.Name} at {foot}{notes}";
            }
            sum += $"; (s) {cases} times whoever is at a task blocks the way up: said {late} times a turn or more late, {never} never{(wide > 0 ? log : "")}";
            if (cases < 4) bad.Add($"(s) vacuous: {cases}"); if (late + never + twice > 0) bad.Add($"(s) {late} of {cases} late, {never} never, {twice} asked again and again;{log}");
        }
        return (bad, sum);
    }
}
