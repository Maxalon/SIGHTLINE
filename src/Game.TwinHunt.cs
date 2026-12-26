using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE BROAD HALF OF "A LOADED MISSION PLAYS ON AS THE ONE THAT WAS NEVER LEFT". TWINTEST and TOWERTEST load picked
// missions; this one deals them from a number: both acts, every objective, the campaign's own board sizes and towers, both bots, with and
// without the scan layer, saved every turn or after every order.
//   SIGHTLINE_TWINHUNT=<n>   n dealt missions from SIGHTLINE_TWINBASE on (0). One line for each that differs, with the first field
//                            and the first draw that do. SIGHTLINE_TWINTOWER=1: towers only. SIGHTLINE_TWINRUN=1: whole campaigns.
//   SIGHTLINE_TWINLIVE=<n>   n missions as a player has them: save.json and mission.sav, continued by a second process.
public partial class Game
{
    public sealed record TwinDeal(int Seed, int Act, int Mission, Objective Obj, string Policy, bool Scan, bool Orders, int Tough, int Heat, bool Campaign)
    {
        public override string ToString() => $"seed {Seed}: act {Act} m{Mission} {Obj} {Policy}{(Scan ? " scan" : "")}{(Orders ? " orders" : "")} heat {Heat}{(Campaign ? " and on" : "")}";
    }

    static TwinDeal DealTwin(int seed, bool towers = false)
    {
        int R(int salt, int n) => (int)(Util.Hash3(seed, 0x7A1, salt) % (uint)n);
        var all = Enum.GetValues<Objective>(); int act = towers ? 2 : 1 + R(1, 2), m = 1 + R(2, Run.MaxMissions);
        if (act == 2 && m < Mission.TowerFrom && R(3, 2) == 0) m = Mission.TowerFrom + R(4, Run.MaxMissions - Mission.TowerFrom);
        return new(seed, act, m, m == Run.MaxMissions ? Objective.Decapitate : all[R(5, all.Length)], R(6, 3) == 0 ? "search" : "greedy", R(7, 2) == 0, R(8, 5) == 0, R(9, 4) * 4, R(10, 2) * R(11, Sightline.Heat.Max + 1), false);
    }

    static Game StageTwin(TwinDeal d)
    {
        Storeys.Act2 = d.Act == 2; Vision.Enabled = d.Scan; BoardCurve = true; Util.Reseed(50000 + d.Seed);
        var g = new Game { NoPersist = true, AutoPlay = true, ForcedObjective = d.Campaign ? null : d.Obj, PendingHeat = d.Heat };
        g.SetPolicy(d.Policy); g.StartMission(d.Mission);
        foreach (var u in g.Players) { u.MaxHp += d.Tough; u.Hp += d.Tough; }
        return g;
    }

    /// What CONTINUE does: a new Game, another board under it, the snapshot on top.
    static Game LoadTwin(TwinDeal d, byte[] snap)
    {
        Util.Reseed(77 + d.Seed);
        var h = new Game { NoPersist = true, AutoPlay = true }; h.SetPolicy(d.Policy); h.StartMission(2); h.ForcedObjective = d.Campaign ? null : d.Obj;
        h.RestoreMission(DecodeMission(DecOf(snap)), d.Mission); return h;
    }

    /// To the next settled checkpoint; a campaign goes through the barracks to the one in the next mission.
    bool TwinStep(TwinDeal d, ref int fr)
    {
        while (true)
        {
            if (RunToCheckpoint(ref fr, orders: d.Orders)) return true;
            if (!d.Campaign || Phase is Phase.Win or Phase.Lose) return false;
            for (int i = 0; i < 60000 && Phase is not (Phase.PlayerTurn or Phase.Win or Phase.Lose); i++) Update(1f / 60f);
            if (Phase != Phase.PlayerTurn) return false;
        }
    }

    /// Null when every load of mission `d` plays on as the mission did, else the first thing that differs. From `near` saves one turn is
    /// played, from `far` all that is left: whatever is not saved shows in the turn that uses it.
    static string TwinDiffers(TwinDeal d, int near, int far, bool explain, ref int loads, ref int turns, int cap = 60)
    {
        var g = StageTwin(d); var snaps = new List<byte[]>(); var hashes = new List<ulong>(); int fr = 0;
        if (d.Orders) cap *= 2; if (d.Campaign) cap = 400; int run = d.Campaign ? 25 : cap;
        while (snaps.Count < cap && g.TwinStep(d, ref fr)) { g.MarkWritten(); snaps.Add(g.CaptureMission()); hashes.Add(g.RulesHash()); }
        string end = snaps.Count < cap ? g.Phase.ToString() : null; ulong endHash = end != null && g._anims.Count == 0 ? g.RulesHash() : 0;
        int n = snaps.Count; if (n == 0) return null;
        var from = new SortedDictionary<int, bool>();
        for (int i = 0; i < near; i++) from[near >= n ? Math.Min(i, n - 1) : (int)((long)i * n / near)] = false;
        for (int i = 0; i < far; i++) from[(int)(Util.Hash3(d.Seed, 0x7A2, i) % (uint)n)] = true;
        foreach (var (i, all) in from)
        {
            var h = LoadTwin(d, snaps[i]); int f2 = 0; loads++; string bad = null; int k = i;
            if (h.RulesHash() != hashes[i]) bad = "as it was loaded";
            for (k = i + 1; bad == null && k <= Math.Min(cap, i + (all ? run : 1)); k++)
            {
                if (k == cap) break;
                bool on = h.TwinStep(d, ref f2); turns++;
                if (on != k < n) { bad = $"ended {(on ? "late" : "early")}: {h.Phase}"; break; }
                if (!on) { if (h.Phase.ToString() != end || endHash != 0 && h.RulesHash() != endHash) bad = $"another end: {h.Phase}, not {end}"; break; }
                h.MarkWritten(); h.CaptureMission();
                if (h.RulesHash() != hashes[k]) { bad = "another state"; break; }
            }
            if (bad != null) return $"loaded at {i} of {n}, at {k} {bad}" + (explain ? Explain(d, i, k, snaps, h) : "");
        }
        return null;
    }

    static string Explain(TwinDeal d, int i, int k, List<byte[]> snaps, Game h)
    {
        string s = "";
        if (h._anims.Count == 0 && k < snaps.Count)
        {
            var b = h.RulesTrace(); var a = LoadTwin(d, snaps[k]).RulesTrace(); int shown = 0;
            for (int q = 0; q < Math.Min(a.Count, b.Count) && shown < 6; q++) if (a[q] != b[q]) { s += $"\n    {a[q]}  became  {b[q]}"; shown++; }
        }
        // the draws of both from save i on, each with where it was made
        var one = new List<string>(); var two = new List<string>(); int fr = 0;
        var g = StageTwin(d); for (int q = 0; q <= i && g.TwinStep(d, ref fr); q++) { g.MarkWritten(); g.CaptureMission(); g.RulesHash(); }
        try
        {
            Dice.Log = one; for (int q = i; q < k && g.TwinStep(d, ref fr); q++) { g.MarkWritten(); g.CaptureMission(); }
            Dice.Log = null; h = LoadTwin(d, snaps[i]); fr = 0;
            Dice.Log = two; for (int q = i; q < k && h.TwinStep(d, ref fr); q++) { h.MarkWritten(); h.CaptureMission(); }
        }
        finally { Dice.Log = null; }
        int at = 0; while (at < one.Count && at < two.Count && one[at] == two[at]) at++;
        return s + $"\n    draws {one.Count} and {two.Count}, alike up to {at}" + (at < one.Count || at < two.Count ? $"\n      played {one.ElementAtOrDefault(at)}\n      loaded {two.ElementAtOrDefault(at)}" : "");
    }

    public static string TwinHunt(int from, int n, bool towers, int near = 12, int far = 3, bool campaign = false, bool explain = true, int most = int.MaxValue)
    {
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, act0 = Storeys.Act2, scan0 = Vision.Enabled;
        int loads = 0, turns = 0, bad = 0, tall = 0; string say = ""; var clock = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            for (int s = from; s < from + n && bad < most; s++)
            {
                var d = DealTwin(s, towers); if (campaign) d = d with { Campaign = true, Mission = 1, Tough = 4 + d.Tough }; string why;
                try { why = TwinDiffers(d, near, far, explain, ref loads, ref turns); } catch (Exception e) { why = "threw " + e; }
                if (Atlas.Tall) tall++;
                if (why == null) continue;
                bad++; say += $"\n  {d}, {why}"; if (explain) Console.WriteLine($"TWIN {d}, {why}");
            }
        }
        finally { Storeys.Act2 = act0; Vision.Enabled = scan0; BoardCurve = curve0; Cfg.SetBoard(w0, h0, t0); Atlas.Clear(); Combat.EndMission(null); }
        return $"TWINHUNT: {(bad == 0 ? "PASS" : "FAIL")} [{n} missions from {from}, {tall} in towers, {loads} loads, {turns} turns compared, {bad} differ, {clock.Elapsed.TotalSeconds:0} s]" + say;
    }

    /// For the self-tests: `n` dealt missions. Each failure goes to `fail`; the line says what was played.
    static string DealtTwins(int from, int n, bool towers, Action<string> fail, bool campaign = false)
    {
        string got = TwinHunt(from, n, towers, 6, 1, campaign, explain: false, most: 4);
        var lines = got.Split('\n'); foreach (var l in lines.Skip(1)) fail("dealt twin " + l.Trim());
        return "dealt twins " + lines[0][lines[0].IndexOf('[')..];
    }

    // ── the player's own way: files, and another process ──

    /// One line for each settled board from this one on: the state a rule can see.
    IEnumerable<string> LivePlay(TwinDeal d, int most)
    {
        int fr = 0;
        for (int k = 0; k < most && RunToCheckpoint(ref fr, orders: d.Orders, look: true); k++) { CheckpointIfDue(); yield return $"{Phase} t{_turnCount} {RulesHash():x16}"; }
    }
    static Game LivePlayer(TwinDeal d) { var g = new Game { AutoPlay = true }; g.SetPolicy(d.Policy); return g; }
    static void LiveLaunch(TwinDeal d) { Vision.Enabled = d.Scan; BoardCurve = true; MissionSave.Enabled = true; }

    /// The second process: CONTINUE what lies in its own config folder.
    public static void TwinChild(string ask)
    {
        var p = ask.Split(' '); var d = DealTwin(int.Parse(p[0])); LiveLaunch(d); Util.ClockPin = 1;
        var h = LivePlayer(d); if (!h.ActIntro("continue")) { Console.WriteLine("LIVE CONTINUE refused"); return; }
        Util.ClockPin = int.Parse(p[1]);        // a squad sent in again after a wipe gets dice from the clock
        Console.WriteLine($"LIVE {h.Phase} t{h._turnCount} {h.RulesHash():x16}");
        foreach (var s in h.LivePlay(d, int.Parse(p[2]))) Console.WriteLine("LIVE " + s);
    }

    /// The campaign's own files written by this process at every checkpoint, some of them continued by a new process: no static of
    /// this one can help it. Null, or what differs. The act is the run's own.
    static string LiveDiffers(int seed, int children, int most, ref int loads, ref int turns)
    {
        var d = DealTwin(seed); LiveLaunch(d); Util.ClockPin = 1000 + seed * 100; SaveGame.Delete();
        var g = LivePlayer(d); Storeys.Act2 = d.Act == 2; g.PendingHeat = d.Heat; g.StartMission(d.Mission); Storeys.Act2 = false;
        var said = new List<string>(); var files = new List<(byte[] Run, byte[] Fight, int Clock)>();
        foreach (var s in g.LivePlay(d, 90))
        {
            said.Add(s); files.Add((System.IO.File.ReadAllBytes(SaveGame.SavePathPublic), System.IO.File.ReadAllBytes(MissionSave.PathPublic), Util.ClockPin));
        }
        for (int c = 0; c < children && files.Count > 0; c++)
        {
            int i = (int)(Util.Hash3(seed, 0x7A3, c) % (uint)files.Count); string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"sightline-twin-{Environment.ProcessId}");
            System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dir, System.IO.Path.GetFileName(SaveGame.ConfigDir)));
            foreach (var (path, b) in new[] { (SaveGame.SavePathPublic, files[i].Run), (MissionSave.PathPublic, files[i].Fight) }) System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, System.IO.Path.GetFileName(SaveGame.ConfigDir), System.IO.Path.GetFileName(path)), b);
            var ask = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath) { RedirectStandardOutput = true, UseShellExecute = false };
            // the test that asked is not asked again: its switch would start this very test in the child, and in the child's child
            foreach (var v in ask.Environment.Keys.Where(v => v.StartsWith("SIGHTLINE_") && (v.EndsWith("TEST") || v.EndsWith("GATE") || v.EndsWith("PROBE") || v.StartsWith("SIGHTLINE_TWIN"))).ToList()) ask.Environment.Remove(v);
            ask.Environment["XDG_CONFIG_HOME"] = dir; ask.Environment["SIGHTLINE_TWINCHILD"] = $"{seed} {files[i].Clock} {most}";
            var got = new List<string>();
            using (var p = System.Diagnostics.Process.Start(ask)) { while (p.StandardOutput.ReadLine() is { } line) if (line.StartsWith("LIVE ")) got.Add(line[5..]); p.WaitForExit(); }
            System.IO.Directory.Delete(dir, true); loads++;
            var want = said.Skip(i).Take(most + 1).ToList(); if (said.Count == 90) got = got.Take(want.Count).ToList(); int k = 0; while (k < want.Count && k < got.Count && want[k] == got[k]) k++;
            turns += k; if (k < want.Count || got.Count > want.Count) return $"live {d}, m{g._run.Mission}, continued at {i} of {said.Count}, at {i + k}: '{want.ElementAtOrDefault(k)}' became '{got.ElementAtOrDefault(k)}'";
        }
        return null;
    }

    public static string TwinLive(int from, int n, int children, int most, Action<string> say = null)
    {
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile, loads = 0, turns = 0, bad = 0; bool curve0 = BoardCurve, act0 = Storeys.Act2, scan0 = Vision.Enabled, en0 = MissionSave.Enabled;
        var stash = new[] { SaveGame.SavePathPublic, SaveGame.MetaPathPublic }.Select(SaveGame.StashForSelfTest).ToList(); string fight = SaveGame.StashAside(MissionSave.PathPublic);
        try { for (int s = from; s < from + n; s++) if (LiveDiffers(s, children, most, ref loads, ref turns) is { } why) { bad++; (say ?? Console.WriteLine)(why); } }
        finally
        {
            foreach (var s in stash) SaveGame.RestoreForSelfTest(s);
            try { if (System.IO.File.Exists(MissionSave.PathPublic)) System.IO.File.Delete(MissionSave.PathPublic); if (fight != null) System.IO.File.Move(fight, MissionSave.PathPublic, true); } catch { }
            SaveGame.InvalidateExistsCachePublic(); Util.ClockPin = 0; Util.Reseed(0);
            Storeys.Act2 = act0; Vision.Enabled = scan0; BoardCurve = curve0; MissionSave.Enabled = en0; Cfg.SetBoard(w0, h0, t0); Atlas.Clear(); Combat.EndMission(null);
        }
        return $"{n} live missions from {from}, {loads} continued in a new process, {turns} turns compared, {bad} differ";
    }
}
