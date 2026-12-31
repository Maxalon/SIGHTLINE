using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// Part of MARCHTEST: a squad goes up to a floor nobody has scanned. (i) The assault goes up before the sharpshooter, the medic and the captive, although they
    /// stand nearer; one in twelve is let off: in a passage one tile wide the medic at its head is not always worth a turn. SIGHTLINE_MARCHRANK=0 fails. (j) Nobody is up there alone when the turn ends if the others are a turn behind; SIGHTLINE_MARCHTOGETHER=0 fails.
    /// (m) When the first sets foot up there somebody is one action behind; SIGHTLINE_MARCHFOOT=0 fails.
    /// (k, n) Nobody ends up on the ladder head without an action while others below have some; SIGHTLINE_MARCHCLEAR=0 fails in (n), where the squad stands packed. A march that
    /// stops there because somebody came in sight is counted by itself: it has to stop. One in twelve is let off in (k): the last of five comes up with the tiles behind the head taken. Of 72
    /// seeds in (n) 1 and 6 stopped by a contact; without the rule 17.
    /// (n) A whole squad stands packed round the foot, up in the tower: a turn does not go by with nobody going up; SIGHTLINE_MARCHPACKED=0 fails.
    static (List<string> bad, string sum) MarchStairTest(Action<Game> Alone, Func<Game, (int x, int y), bool> Send, Action<Game, Action<Game>> Settle, Action<Game> Look)
    {
        var bad = new List<string>(); string sum = ""; int.TryParse(Environment.GetEnvironmentVariable("SIGHTLINE_MARCHSEEDS"), out int wide);
        foreach (var (leg, floor, far, cls) in new[]
        {
            // how far from the foot of the stair each of them stands, in movement points
            ("(i)", 0, new[] { 2, 4, 8, 10, 12 }, new[] { "SHARPSHOOTER", "CAPTIVE", "CORPSMAN", "GUNNER", "ASSAULT" }),
            ("(j)", 0, new[] { 6, 26, 30, 32, 34 }, new[] { "ASSAULT", "GUNNER", "SHARPSHOOTER", "RANGER", "CORPSMAN" }),
            ("(k)", 0, new[] { 0, 2, 4, 4, 6 }, new[] { "RANGER", "RANGER", "ASSAULT", "ASSAULT", "ASSAULT" }),       // counted from where the first of them just gets onto the head, and the others are faster
            ("(m)", 0, new[] { 2, 14, 16, 18, 20 }, new[] { "RANGER", "GUNNER", "ASSAULT", "SHARPSHOOTER", "CORPSMAN" }),
            ("(n)", 3, new[] { 2, 4, 6, 6, 8, 8 }, new[] { "SHARPSHOOTER", "GUNNER", "CORPSMAN", "GUNNER", "RANGER", "ASSAULT" }),       // a whole squad packed round the foot, up in the tower
        })
        {
            if (Environment.GetEnvironmentVariable("SIGHTLINE_MARCHLEG") is { } pick && !leg.Contains(pick)) continue;
            int bare = 0, tried = 0, wrong = 0, alone = 0, corks = 0, stops = 0, turns = 0, late = 0, idle = 0; string log = "";
            for (int seed = 0; seed < Math.Max(12, leg is "(n)" or "(k)" ? wide : 0); seed++)
            {
                Storeys.Tower = leg == "(n)" ? 6 : 4; var g = StageBoard(7400 + seed, leg == "(n)" ? 9 : 6, Objective.Steal); while (g._run.Squad.Count < cls.Length) g._run.Squad.Add(Mission.MakeRecruit());
                foreach (var u in g._run.Squad) u.Benched = false; g.SetupMission(leg == "(n)" ? 9 : 6); g.CachePresent = false; Look(g); Alone(g); Settle(g, null); var sq = g.MarchSquad; if (sq.Count < cls.Length) { bad.Add($"{leg} seed{seed}: {sq.Count} soldiers"); continue; }
                var k = g.Known(); var way = g.TowerWays.Where(w => k.FloorAt(w.ox) == floor).OrderBy(w => w.x * 100 + w.y).Skip(seed % 2).First(); var foot = Enumerable.Range(0, k.AW * k.H).Select(n => (x: n % k.AW, y: n / k.AW)).First(t => k.InBounds(t.x, t.y) && g.WayUpAt(t.x, t.y) == way);
                foreach (var p in sq) (p.X, p.Y) = (-9, -9); var to = g.Grid.CostMap(foot.x, foot.y, null, out _, 99999, toward: true);
                int edge = leg == "(k)" ? 24 - g.Grid.CostMap(foot.x, foot.y, null, out _, 99999)[way.x, way.y] : 0;
                for (int i = 0; i < cls.Length; i++)
                {
                    var u = sq[i]; (u.Cls, u.Wound, u.Hp, u.IsVip, u.Mobility) = (cls[i] == "CAPTIVE" ? "GUNNER" : cls[i], 0, u.MaxHp, cls[i] == "CAPTIVE", leg == "(k)" && i > 0 ? 9 : 6); if (u.IsVip) { g.Vip = u; g.CaptiveLocked = false; }
                    (u.X, u.Y) = Enumerable.Range(0, k.AW * g.Grid.H).Select(n => (x: n % k.AW, y: n / k.AW)).Where(t => k.FloorAt(t.x) == floor && to[t.x, t.y] >= far[i] + edge && g.Grid.IsFloor(t.x, t.y) && !g.Neck(g.Grid, t.x, t.y) && !sq.Any(q => (q.X, q.Y) == t)).OrderBy(t => to[t.x, t.y]).First(); u.SyncPos();
                }
                Look(g); if (!g.DarkLanding(way.x, way.y)) continue;        // seen from below already: nothing to go carefully for
                if (leg == "(n)")
                {
                    var up = k.CostMap(way.x, way.y, null, out _, 40); foot = Enumerable.Range(0, k.AW * k.H).Select(n => (x: n % k.AW, y: n / k.AW)).Where(t => k.FloorAt(t.x) == floor + 1 && up[t.x, t.y] >= 8 && k.IsFloor(t.x, t.y)).OrderBy(t => Math.Abs(up[t.x, t.y] - 16)).FirstOrDefault(); if (foot == default) continue;
                }
                if (!Send(g, foot)) { bad.Add($"{leg} seed{seed}: no order, '{g._marchNote}'"); continue; }
                tried++; int first = -1, begun = g._turnCount, last = begun; bool wasAlone = false, cork = false, met = false;
                int Up(Unit u) => g.Grid.FloorAt(u.X);
                // at the end of a turn, as everybody stands before the hostiles move
                void Turn() { var up = sq.Where(u => Up(u) > floor).ToList(); if (up.Count == 1) wasAlone = true; if (up.Any(u => u.ActionsLeft == 0 && g.Gate(g.Grid, u.X, u.Y)) && sq.Any(u => Up(u) == floor && u.ActionsLeft > 0)) { if (g._marchNote?.Contains("NEW CONTACT") == true) met = true; else cork = true; if (wide > 0) log += $"\n     cork {seed} way {way} goal {foot}: {string.Join(" ", sq.Select(u => $"{u.Cls[..3]} {u.X},{u.Y}F{Up(u)}a{u.ActionsLeft}"))} '{g._marchNote}'\n    "; } }
                bool over = false;
                void Watch(Game h)
                {
                    if (first < 0 && sq.FindIndex(u => Up(u) > floor) is >= 0 and var i)
                    {
                        first = i;      // a contact would stop the march now: who can be with them for one action?
                        if (!sq.Any(q => q != sq[i] && q.CanAct && g.Grid.CostMap(q.X, q.Y, null, out _, q.MoveBudget, CanTraverse(q))[way.x, way.y] > 0)) bare++;
                    }
                    if (h.Phase != Phase.PlayerTurn) { if (!over) Turn(); over = true; } else { if (h._turnCount != last && !over) Turn(); if (h._turnCount != last) { last = h._turnCount; over = false; } }
                }
                for (int guard = 0; guard < 10 && g.Phase == Phase.PlayerTurn && sq.Any(u => Up(u) == floor); guard++)
                {
                    if (g._orders.Count == 0 && !Send(g, foot)) break;
                    int t = g._turnCount; int ups = sq.Count(u => Up(u) > floor); g._walkEnd = g._armedAt = -9; g.RequestEndTurn(); Settle(g, Watch); if (g._turnCount == t && g.Phase == Phase.PlayerTurn && !g.MarchWaits && sq.Any(u => Up(u) == floor)) { g.EndPlayerTurn(); Settle(g, Watch); }
                    if (leg == "(n)" && sq.Count(u => Up(u) > floor) == ups) { idle++; log += $" {seed} idle in turn {t - begun}"; }
                }
                if (sq.Any(u => Up(u) == floor)) bad.Add($"{leg} seed{seed}: not all up after {g._turnCount - begun} turns, '{g._marchNote}'");
                int n = g._turnCount - begun; turns += n; late = Math.Max(late, n);
                if (first >= 0 && g.Rank(sq[first]) > 1) wrong++; if (wasAlone) alone++; if (cork) corks++; if (met) stops++;
                log += $" {seed}:{(first < 0 ? "nobody" : cls[first][..3])}{(wasAlone ? " alone" : "")}{(cork ? " cork" : "")} {n}";
            }
            if (wide > 0) Console.WriteLine($"  {leg}{log}");
            sum += $"; {leg} {tried} stairs: {wrong} the wrong one first, {alone} alone, {corks} on the head and {stops} stopped there by a contact, {bare} first up with nobody near, {turns} turns, {late} at most{(leg == "(n)" ? $", {idle} with nobody going up" : "")}";
            if (tried < 6) bad.Add($"{leg} only {tried} stairs tried"); if (leg == "(i)" && wrong > 1) bad.Add($"(i) {wrong} of {tried}: sharpshooter, medic or captive first up;{log}");
            if (leg == "(j)" && alone > 0) bad.Add($"(j) {alone} of {tried}: one of them alone up there;{log}"); if (leg == "(m)" && bare > 0) bad.Add($"(m) {bare} of {tried}: the first is up there and nobody is one action away;{log}");
            if (leg == "(n)" && (idle > 1 || alone > 1)) bad.Add($"(n) {idle} turns of {turns} in which nobody of a squad packed round the foot went up, {alone} alone up there;{log}");
            if (corks > (leg == "(k)" ? 1 : leg == "(n)" ? 0 : 99)) bad.Add($"{leg} {corks} of {tried}: somebody spent on the ladder head;{log}");
        }
        return (bad, sum);
    }
}
