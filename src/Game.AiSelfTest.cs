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
}
