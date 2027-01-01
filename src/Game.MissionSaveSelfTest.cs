using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Sightline;

// SIGHTLINE_MISSIONSAVETEST (every field accounted for, the file, the menu, quit and CONTINUE) and
// SIGHTLINE_TWINTEST (a loaded mission plays on exactly as the one that was never left).
public partial class Game
{
    /// Frames until the board has settled at a fresh turn of `phase`, or false when the mission ended.
    bool RunToCheckpoint(ref int frames, int cap = 60000, bool orders = false, bool look = false)
    {
        for (int end = frames + cap; frames < end; frames++)
        {
            if (Phase != Phase.PlayerTurn && Phase != Phase.EnemyTurn) return false;
            if ((_checkpointDue || orders && DeedDue) && _anims.Count == 0 && HitStop <= 0) return true;
            Update(1f / 60f); if (look) View3D.Observe(this);
        }
        return false;
    }
    ulong RulesHash() => MissionCodec.Hash(CaptureMission(rules: true));
    List<string> RulesTrace() { var t = new List<string>(); CaptureMission(true, t); return t; }

    static MissionCodec.Dec DecOf(byte[] b) => new(b, 0, b.Length);

    sealed class TwinCase
    {
        public string Name, Policy = "greedy"; public Objective Obj; public int Mission = 4, W = 18, H = 11, Seed = 1, Tough = 4;
        public int Taught;                         // 1, 2: everybody has their class's first or second verb, and the capstone
        public bool Orders; public int Cap = 80;   // a snapshot after every order, not only every turn
        public Action<Game, int> Stage;            // at a settled checkpoint, before it is recorded (turn)
    }

    /// The states a snapshot was taken in, so the test can say what it covered.
    static IEnumerable<string> TwinSee(Game g, int[,] cover0)
    {
        var l = new List<string>(); void S(string k, bool b) { if (b) l.Add(k); }
        var gr = g.Grid; var all = g.Players.Concat(g.Enemies).ToList();
        S("aboard", g.Aboard.Count > 0);
        S("downed", g.Players.Any(p => p.Alive && p.Downed));
        S("smoke", gr.Smoke.Cast<int>().Any(v => v > 0)); S("fire", gr.Fire.Cast<int>().Any(v => v > 0));
        S("broken-cover", !cover0.Cast<int>().SequenceEqual(gr.CoverHp.Cast<int>()));
        S("doors", gr.EdgeV.Cast<EdgeKind>().Concat(gr.EdgeH.Cast<EdgeKind>()).Any(e => e == EdgeKind.Door));
        S("reinforced", g._pressureWaves > 0 || g.WithdrawalSpawned > 0 || g._waveIndex > 0);
        S("wave-due", g.Objective == Objective.Defend && g.DefendWaveTurn(g._turnCount));
        S("patrol", g._beats.Count > 0); S("way-out-held", g.WayOutHeld);
        S("hunting", g.Enemies.Any(e => e.Alive && g.EnemyIsSearching(e)));
        S("concealed", g.SquadConcealed);
        S("captive-freed", g.Vip != null && !g.CaptiveLocked);
        S("loot-carried", g.Carrier != null); S("evac-open", g.EvacOpen);
        S("finale-1", g.RelayStage); S("finale-2", g.StagedFinale && !g.RelayStage); S("lift", g.LiftOn && g._firstCut >= 0); S("relay-lights", g.LitWarning); S("relay-burns", g.RelayLit && !g.LitWarning); S("lift-heading", g._call.x >= 0);
        S("hold", g.HeldRounds > 0); S("hack", g.HackProgress > 0); S("charges", g.SabotageBlown.Count > 0);
        S("overwatch", all.Any(u => u.OnOverwatch)); S("status", all.Any(u => u.Statuses.Count > 0));
        S("siege", g.Enemies.Any(e => e.ChargeTurns > 0));
        S("enemy-phase", g.Phase == Phase.EnemyTurn); S("carrying", g.Players.Any(p => p.Carrying is { } b && b.CarriedBy == p && g.Players.Contains(b))); S("dead", g.Players.Any(p => !p.Alive));
        S("scanned", Vision.Enabled);
        S("verb-cd", g.Players.Any(p => p.Alive && p.VerbCd > 0)); S("one-shot", g.Players.Any(p => p.OneShot)); S("two-shots", g.Players.Any(p => p.OnOverwatch && p.ExtraReacts > 0)); S("dug-in", g.Players.Any(p => p.Alive && p.DugIn)); S("scanned-foe", g.Enemies.Any(e => e.Alive && e.Scanned > 0)); S("cap-used", g.Players.Any(p => p.Alive && p.CapUsed)); S("fury", g.Players.Any(p => p.Alive && p.Fury > 0)); S("shadowed", g.Players.Any(p => p.Alive && p.Shadowed > 0));
        S("mid-turn", g.Phase == Phase.PlayerTurn && g.Players.Any(p => p.Alive && !p.IsVip && p.ActionsLeft < 2) && g.Players.Any(p => p.CanAct));
        return l;
    }

    static List<TwinCase> TwinCases()
    {
        var l = new List<TwinCase>();
        foreach (Objective o in Enum.GetValues<Objective>())
        {
            for (int s = 0; s < 2; s++)
            {
                l.Add(new TwinCase { Name = $"{o} 18x11 #{s}", Obj = o, Mission = 4 + s, Seed = 100 + (int)o + 20 * s });
                l.Add(new TwinCase { Name = $"{o} 40x24 #{s}", Obj = o, Mission = 5 + s, W = 40, H = 24, Seed = 200 + (int)o + 20 * s, Tough = 8 });
            }
        }
        for (int i = 0; i < 4; i++)
            l.Add(new TwinCase { Name = "finale " + i, Obj = Objective.Decapitate, Mission = Run.MaxMissions, W = 34, H = 21, Seed = 300 + i, Tough = 60 });
        // the ward down on turn 2, a relay burning from turn 3, the boss on the way to its lift
        for (int i = 0; i < 3; i++)
            l.Add(new TwinCase { Name = "relay burns " + i, Obj = Objective.Decapitate, Mission = Run.MaxMissions, W = 34, H = 21, Seed = 320 + i, Tough = 60, Stage = (g, turn) =>
            {
                if (turn == 2 && g.RelayStage) { for (int k = 0; k < g.SabotageSites.Count; k++) g.SabotageBlown.Add(k); g.RelayCut(); g.WardFalls(); }
                if (turn == 3 && !g.RelayLit && g.LiftOn && g.Hvt is { Alive: true }) g.EnvDamage(g.Hvt, 99, "BURN", Pal.Foe);
                g._anims.Clear(); foreach (var u in g.Enemies) u.SyncPos();
            } });
        l.Add(new TwinCase { Name = "Steal 48x30", Obj = Objective.Steal, Mission = 7, W = 48, H = 30, Seed = 400, Tough = 20 });
        l.Add(new TwinCase { Name = "Hack 48x30", Obj = Objective.Hack, Mission = 8, W = 48, H = 30, Seed = 401, Tough = 20 });
        foreach (Objective o in new[] { Objective.Eliminate, Objective.Rescue, Objective.Sabotage })
            l.Add(new TwinCase { Name = o + " search 40x24", Policy = "search", Obj = o, Mission = 6, W = 40, H = 24, Seed = 500 + (int)o, Tough = 10 });
        foreach (Objective o in Enum.GetValues<Objective>())
            l.Add(new TwinCase { Name = $"{o} orders 40x24", Obj = o, Mission = 6, W = 40, H = 24, Seed = 700 + (int)o, Tough = 8, Orders = true, Cap = 160 });
        // second verbs and capstones, in the hands of the player that uses them
        for (int i = 0; i < 2; i++) foreach (Objective o in new[] { Objective.Eliminate, Objective.Hack, Objective.Rescue })
            l.Add(new TwinCase { Name = $"{o} taught {i}", Policy = "search", Obj = o, Mission = 6, W = 40, H = 24, Seed = 800 + (int)o + 20 * i, Tough = 10, Orders = true, Cap = 160, Taught = i + 1 });
        // things a bot rarely has on the board as a turn begins
        l.Add(new TwinCase { Name = "burning", Obj = Objective.Eliminate, Mission = 5, W = 40, H = 24, Seed = 600, Tough = 12, Stage = (g, turn) =>
        {
            if (turn != 3) return;
            var p = g.Players.First(u => u.Alive); int n = 0;
            for (int x = Math.Max(0, p.X - 4); x < Math.Min(g.Grid.W, p.X + 5); x++)
                for (int y = Math.Max(0, p.Y - 3); y < Math.Min(g.Grid.H, p.Y + 4); y++)
                {
                    if (g.Grid.CoverHp[x, y] > 1) g.Grid.CoverHp[x, y]--;
                    if (!g.Grid.IsFloor(x, y) || (x, y) == (p.X, p.Y)) continue;
                    if (++n % 7 == 0) g.Grid.Fire[x, y] = 3; else if (n % 5 == 0) g.Grid.Smoke[x, y] = 3;
                }
            var hurt = g.Players.Last(u => u.Alive && !u.IsVip && u != p);
            hurt.Hp = 1; hurt.Downed = hurt.WasDownedThisMission = true; hurt.DownedTurns = 3; hurt.ActionsLeft = 0;
        } });
        for (int i = 0; i < 3; i++) l.Add(new TwinCase { Name = "stances " + i, Obj = Objective.Eliminate, Mission = 5, W = 40, H = 24, Seed = 620 + i, Tough = 12, Taught = 1 + i % 2, Stage = (g, turn) =>
        {
            if (turn < 2 || turn > 5) return;
            var up = g.Players.Where(u => u.Alive && !u.Downed && !u.IsVip).ToList(); if (up.Count == 0) return;
            up[0].Shadowed = 2; up[^1].Fury = 2; up[^1].OneShot = true; up[^1].FiredThisTurn = true;
            if (up.Count > 2) { up[1].DugIn = true; up[1].ExtraReacts = 3; up[1].OnOverwatch = true; }
            foreach (var e in g.Enemies.Where(e => e.Alive).Take(3)) e.Scanned = 2;
        } });
        return l;
    }

    Game TwinStart(TwinCase c)
    {
        Cfg.SetBoard(c.W, c.H, c.W == 18 ? Cfg.HomeTile : 0);
        Util.Reseed(9000 + c.Seed);
        var g = new Game { NoPersist = true, AutoPlay = true, ForcedObjective = c.Obj };
        g.SetPolicy(c.Policy); g.StartMission(c.Mission);
        foreach (var u in g.Players) { u.MaxHp += c.Tough; u.Hp += c.Tough; }
        if (c.Taught > 0) foreach (var u in g.Players) foreach (var k in new[] { Upgrades.ForClass(UpKind.Verb, u.Cls), Upgrades.ForClass(UpKind.Capstone, u.Cls) }) if (k.Length > 0) u.Ups.Add(k[Math.Min(k.Length, c.Taught) - 1]);
        return g;
    }

    /// Play one mission through, snapshot at every turn; then load some of the snapshots into a fresh
    /// Game that has just been playing something else, play on, and compare the rules at every turn.
    public string TwinSelfTest()
    {
        var fails = new List<string>(); var seen = new SortedDictionary<string, int>();
        int loads = 0, compared = 0, missions = 0, bigLoads = 0; var ends = new SortedDictionary<string, int>();
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, vis0 = Vision.Enabled;
        string only = Environment.GetEnvironmentVariable("SIGHTLINE_TWINONLY"), dealt = "";
        try
        {
            BoardCurve = false;
            foreach (var c in TwinCases())
            {
                if (only != null && !c.Name.Contains(only)) continue;
                var g = TwinStart(c); var cover0 = (int[,])g.Grid.CoverHp.Clone(); missions++;
                var snaps = new List<byte[]>(); var hashes = new List<ulong>(); var marks = new List<string>(); int fr = 0;
                var pick = new List<int>(); var mine = new HashSet<string>();
                while (snaps.Count < c.Cap && g.RunToCheckpoint(ref fr, orders: c.Orders))
                {
                    bool begun = g._checkpointDue; g.MarkWritten();
                    if (begun && g.Phase == Phase.PlayerTurn) c.Stage?.Invoke(g, g._turnCount);
                    snaps.Add(g.CaptureMission()); hashes.Add(g.RulesHash()); marks.Add($"turn {g._turnCount} {g.Phase}");
                    bool news = false;
                    foreach (var s in TwinSee(g, cover0)) if (mine.Add(s)) news = true;
                    if (news) pick.Add(snaps.Count - 1);
                }
                if (snaps.Count < 3) { fails.Add($"{c.Name}: only {snaps.Count} checkpoints"); continue; }
                string end = g.Phase.ToString(); ulong endHash = g._anims.Count == 0 ? g.RulesHash() : 0;
                ends[end] = ends.GetValueOrDefault(end) + 1;
                // where something new was on the board, the middle and the end; at most seven
                pick.AddRange(new[] { snaps.Count / 2, snaps.Count - 1 }); if (c.Orders) pick.AddRange(new[] { snaps.Count / 3, snaps.Count * 2 / 3 });
                var at = pick.Distinct().OrderByDescending(i => i).Take(7).ToList();
                foreach (int i in at)
                {
                    // somebody else's fight, on another board, in the statics and in the Game
                    Cfg.SetBoard(26, 16); Util.Reseed(77 + i);
                    var h = new Game { NoPersist = true, AutoPlay = true };
                    h.SetPolicy(c.Policy); h.StartMission(2); int f2 = 0; h.RunToCheckpoint(ref f2); h._checkpointDue = false; h.RunToCheckpoint(ref f2);
                    h.ForcedObjective = c.Obj;
                    var snap = DecodeMission(DecOf(snaps[i]));
                    if (snap == null) { fails.Add($"{c.Name}: the snapshot of {marks[i]} does not read back"); break; }
                    h.RestoreMission(snap, 2);
                    loads++; if (c.W > 18) bigLoads++;
                    foreach (var s in TwinSee(h, cover0)) seen[s] = seen.GetValueOrDefault(s) + 1;
                    string bad = null;
                    for (int k = i; ; k++)
                    {
                        if (k > i && !(snaps.Count == c.Cap && k == c.Cap) && h.RunToCheckpoint(ref f2, orders: c.Orders) != k < snaps.Count) { bad = $"ended {(k < snaps.Count ? "early" : "late")} at {k}: {h.Phase} turn {h._turnCount}"; break; }
                        if (k >= snaps.Count)
                        {
                            if (snaps.Count < c.Cap && (h.Phase.ToString() != end || endHash != 0 && h.RulesHash() != endHash)) bad = $"the end differs: {h.Phase} against {end}";
                            break;
                        }
                        bool begun = h._checkpointDue; h.MarkWritten();
                        if (begun && k > i && h.Phase == Phase.PlayerTurn) c.Stage?.Invoke(h, h._turnCount);
                        compared++; if (k > i) h.CaptureMission();     // a resumed game goes on saving
                        if (h.RulesHash() == hashes[k]) continue;
                        // which field: both sides again, in words
                        var b = h.RulesTrace(); var o = new Game { NoPersist = true, AutoPlay = true }; o.SetPolicy(c.Policy); o.StartMission(2);
                        o.RestoreMission(DecodeMission(DecOf(snaps[k])), 2); var a = o.RulesTrace();
                        int d = 0; while (d < a.Count && d < b.Count && a[d] == b[d]) d++;
                        bad = $"{marks[k]}: '{(d < a.Count ? a[d] : "-")}' became '{(d < b.Count ? b[d] : "-")}'"; break;
                    }
                    if (bad != null) { fails.Add($"{c.Name}, loaded at {marks[i]}, {bad}"); break; }
                }
            }
            if (loads < 100 && only == null) fails.Add($"vacuous: {loads} loads");
            if (only == null)
                foreach (var want in new[] { "aboard", "downed", "smoke", "fire", "broken-cover", "doors", "reinforced", "wave-due", "patrol", "way-out-held", "hunting", "concealed", "captive-freed",
                                             "loot-carried", "evac-open", "finale-1", "finale-2", "lift", "relay-lights", "relay-burns", "lift-heading", "hold", "hack", "charges", "overwatch", "status", "enemy-phase", "dead", "scanned", "mid-turn", "carrying",
                                             "verb-cd", "one-shot", "shadowed", "two-shots", "dug-in", "scanned-foe", "cap-used", "fury" })
                    if (!seen.ContainsKey(want)) fails.Add("vacuous: no snapshot was loaded with " + want);
            // and missions nobody picked: both acts, every size, every heat, a few whole campaigns, and the files themselves in another process
            if (only == null)
                dealt = DealtTwins(6000, 60, false, fails.Add) + "; whole campaigns: " + DealtTwins(6100, 3, false, fails.Add, campaign: true) + "; " + TwinLive(6200, 6, 2, 6, fails.Add);
        }
        catch (Exception ex) { fails.Add("threw " + ex.GetType().Name + ": " + ex.Message + ex.StackTrace); }
        finally { BoardCurve = curve0; Vision.Enabled = vis0; Cfg.SetBoard(w0, h0, t0); Combat.EndMission(null); }
        string cov = $"{missions} missions ({string.Join(" ", ends.Select(k => k.Key + ":" + k.Value))}), {loads} loads ({bigLoads} on big boards), {compared} turns compared; "
                   + string.Join(" ", seen.Select(k => k.Key + ":" + k.Value)) + "; " + dealt;
        return fails.Count == 0 ? $"TWINTEST: PASS [{cov}]" : "TWINTEST: FAIL\n  " + string.Join("\n  ", fails) + "\n  " + cov;
    }

    /// Every field accounted for, the dice, the file and its failures, the menu line, quit and CONTINUE on
    /// the live path, nothing paid twice, and the time one write takes.
    public static string MissionSaveSelfTest()
    {
        var fails = MissionState.Audit(); string note = "";
        if (fails.Count > 0) return "MISSIONSAVETEST: FAIL\n  " + string.Join("\n  ", fails);
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, en0 = MissionSave.Enabled, vis0 = Vision.Enabled;
        string sp = SaveGame.SavePathPublic, ms = MissionSave.PathPublic;
        var stash = new[] { sp, SaveGame.MetaPathPublic }.Select(SaveGame.StashForSelfTest).ToList();
        string msStash = SaveGame.StashAside(ms);
        void Must(bool ok, string what) { if (!ok) fails.Add(what); }
        try
        {
            // THE DICE are System.Random's, draw for draw
            foreach (int seed in new[] { 1, 0, -5, 70126, int.MaxValue, int.MinValue })
            {
                var a = new Random(seed); var b = new Dice(seed); int off = -1;
                for (int i = 0; i < 20000 && off < 0; i++)
                    if (!((i % 5) switch
                    {
                        0 => a.Next() == b.Next(), 1 => a.Next(i + 1) == b.Next(i + 1), 2 => a.Next(-i, i + 3) == b.Next(-i, i + 3),
                        3 => a.NextDouble() == b.NextDouble(), _ => a.Next(int.MinValue, int.MaxValue) == b.Next(int.MinValue, int.MaxValue),
                    })) off = i;
                Must(off < 0, $"dice of seed {seed} leave System.Random at draw {off}");
            }

            MissionSave.Enabled = true; BoardCurve = true;
            // a live game reseeds from the clock on its own: the seed has to be the clock's
            Game Live(int mission, int seed) { Util.ClockPin = 1000 * seed; var g = new Game { AutoPlay = true }; g.SetPolicy("greedy"); g.StartMission(mission); return g; }
            // play the live game until it has WRITTEN the turn it stands in; its hash as written
            ulong Written(Game g, int turn, bool enemy)
            {
                int fr = 0;
                while (g.RunToCheckpoint(ref fr))
                {
                    if (g._turnCount == turn && (g.Phase == Phase.EnemyTurn) == enemy) { g.CheckpointIfDue(); return g.RulesHash(); }
                    g.CheckpointIfDue();
                }
                return 0;
            }
            string Where(Game g) => $"{g.Phase} m{g._run?.Mission} t{g._turnCount}";

            // QUIT AND CONTINUE, on the path the menu takes
            var live = Live(5, 22);
            ulong h1 = Written(live, 1, false); string stage = $"m5 map {live._run.MapSeed} {live.Objective} {h1:x8}";
            Must(File.Exists(ms), "no snapshot at the first turn");
            byte[] run0 = File.ReadAllBytes(sp);
            foreach (var (turn, enemy) in new[] { (1, false), (1, true), (3, false), (3, true) })
            {
                ulong was = turn == 1 && !enemy ? h1 : Written(live, turn, enemy);
                if (was == 0) { fails.Add($"stage: mission over before turn {turn}"); break; }
                Must(SaveGame.ResumeLine == $"MISSION 5, TURN {turn}", $"the menu says '{SaveGame.ResumeLine}' at turn {turn}");
                Must(live.QuitWarning.Contains(enemy ? "this enemy turn" : "right here"), $"the quit card says '{live.QuitWarning}'");
                int next = -1; byte[] file = File.ReadAllBytes(ms);
                for (int k = 0; k < 2; k++)       // and again: a second CONTINUE is the same moment with the same dice
                {
                    var c = new Game();
                    if (!c.ActIntro("continue")) { fails.Add("CONTINUE refused"); break; }
                    Must(c.RulesHash() == was, $"turn {turn}{(enemy ? " enemy" : "")}: CONTINUE {k + 1} came back as {Where(c)}, not as it was written");
                    int roll = Util.RandInt(0, 1 << 20); Must(k == 0 || roll == next, "two resumes rolled different dice"); next = roll;
                    c.Draw(); c.Update(1f / 60f);
                    Must(File.ReadAllBytes(sp).AsSpan().SequenceEqual(run0), "CONTINUE rewrote save.json");
                    Must(File.ReadAllBytes(ms).AsSpan().SequenceEqual(file), "CONTINUE rewrote the snapshot");
                }
                // the resumed statics are the resumed game's: put the live game's own back
                live._run.Support = Scouted; View3D.Scout = false; live.RestoreMission(DecodeMission(MissionSave.Open()), 5); Must(!View3D.Scout, $"turn {turn}: CONTINUE flies the scout flight again"); View3D.Scout = false;
            }
            // AN ORDER GIVEN STAYS GIVEN: every settled order is on disk, with or without an animation, and
            // closing the window mid-shot lets the shot land first
            {
                var o = Live(5, 22); Written(o, 1, false); byte[] fresh = File.ReadAllBytes(ms); int fr = 0;
                Must(o.RunToCheckpoint(ref fr, orders: true) && !o._checkpointDue, "stage: the bot gave no order");
                o.CheckpointIfDue(); ulong acted = o.RulesHash();
                Must(!File.ReadAllBytes(ms).AsSpan().SequenceEqual(fresh), "an order was not written");
                { var c = new Game(); c.ActIntro("continue"); Must(c._turnCount == 1 && c.RulesHash() == acted, "CONTINUE took an order back"); }
                o.RestoreMission(DecodeMission(MissionSave.Open()), 5);
                var u = o.Players.FirstOrDefault(p => p.CanAct && !p.IsVip);
                if (u == null) fails.Add("stage: nobody left to act");
                else { u.Hunkered = !u.Hunkered; u.ActionsLeft--; Must(o.DeedDue, "an order without an animation goes unnoticed"); u.Hunkered = !u.Hunkered; u.ActionsLeft++; Must(!o.DeedDue, "an idle board is written again and again"); }
                while (o._anims.Count == 0 && o.Phase == Phase.PlayerTurn && fr++ < 60000) o.Update(1f / 60f);
                Must(o._anims.Count > 0, "stage: nothing in flight");
                byte[] mid = File.ReadAllBytes(ms); o.BeginAudition(); o.SettleForQuit();       // behind AUDIO CHECK, which holds the fight still
                Must(o._anims.Count == 0 && !File.ReadAllBytes(ms).AsSpan().SequenceEqual(mid), "closing the window mid-order took it back");
                {   // who is still walking when the window closes sees what is on the way, as with the window open
                    bool scan = Vision.Enabled; o = Live(5, 22); o.AutoPlay = false; Vision.Enabled = true; int differs = 0, tried = 0;
                    var w = o.Players.First(p => p.CanAct && !p.IsVip); var from = (w.X, w.Y); o.Selected = w; o.RecomputeMoveCost(); var c = o.MoveCost;
                    var far = new List<(int x, int y)>(); for (int x = 0; x < c.GetLength(0); x++) for (int y = 0; y < c.GetLength(1); y++) if (c[x, y] > w.MoveBudget) far.Add((x, y));
                    ulong Seen(Action<Game> walk, (int x, int y) to)
                    {
                        (w.X, w.Y) = from; w.SyncPos(); w.ActionsLeft = 2; o._anims.Clear(); o.Phase = Phase.PlayerTurn; Vision.Reset(o.Grid); View3D.Observe(o);
                        o.Selected = w; o.RecomputeMoveCost(); o.IssueMove(to.x, to.y); Must(o._anims.Count > 0, "stage: nobody walks"); walk(o); View3D.Observe(o); return MissionCodec.Hash(Vision.Tile.Cast<byte>().Concat(Vision.SeenDist.Cast<byte>()).ToArray());
                    }
                    foreach (var to in far.Where((_, i) => i % 7 == 0).Take(12))
                    {
                        ulong open = Seen(g => { for (int i = 0; i < 3000 && g._anims.Count > 0; i++) { g.Update(1f / 60f); View3D.Observe(g); } }, to), shut = Seen(g => g.SettleForQuit(), to), blind = Seen(g => { for (int i = 0; i < 3000 && g._anims.Count > 0; i++) g.Update(1f / 60f); }, to);
                        if ((w.X, w.Y) == from) continue; tried++; if (open != blind) differs++; Must(open == shut, $"closing the window while {w.Name} walks to {to} forgets what was on the way");
                    }
                    Must(differs > 0, $"stage: none of {tried} walks sees anything on the way"); Vision.Enabled = scan;
                }
                live = Live(5, 22); ulong again = Written(live, 3, true); Must(again != 0, "stage: mission over before turn 3");
            }
            // the turn moves on, the menu with it, until somebody has acted and nothing has been written yet
            live._turnCount++; Must(live.QuitWarning.Contains("restarts from its start"), "the quit card promises a turn that is not on disk"); live._turnCount--;

            // A FILE THAT IS NOT GOOD: the start of the mission, never an exception, never a lost run
            byte[] good = File.ReadAllBytes(ms); int bads = 0;
            ulong runHash = MissionCodec.Hash(run0);
            var at = new MissionSave.Info(5, 3, false);
            var body = good[MissionSave.Head..^MissionSave.Tail];
            var bent = new List<(string, byte[])> { ("missing", null), ("empty", new byte[0]), ("junk", new byte[5000]), ("newer", MissionSave.Pack(body, at, runHash, MissionSave.Version + 1)),
                ("another run's", MissionSave.Pack(body, at, runHash + 1)), ("garbage inside a good envelope", MissionSave.Pack(Enumerable.Range(0, 9000).Select(i => (byte)(i * 7)).ToArray(), at, runHash)),
                ("a short body", MissionSave.Pack(body[..^5], at, runHash)), ("a long body", MissionSave.Pack(body.Concat(new byte[3]).ToArray(), at, runHash)) };
            for (int i = 1; i < 8; i++) bent.Add(($"cut at {i}/8", good[..(good.Length * i / 8)]));
            for (int i = 0; i < 12; i++) { var b = (byte[])good.Clone(); b[(int)((long)b.Length * i / 12)] ^= 0x10; bent.Add(($"bit flipped at {i}/12", b)); }
            { var b = (byte[])good.Clone(); b[8] ^= 1; bent.Add(("another build's", b)); }
            foreach (var (what, bytes) in bent)
            {
                if (bytes == null) File.Delete(ms); else File.WriteAllBytes(ms, bytes);
                SaveGame.InvalidateExistsCachePublic(); bads++;
                var c = new Game();
                bool ok = c.ActIntro("continue");
                Must(ok && c.Phase == Phase.PlayerTurn && c._run.Mission == 5 && c._turnCount == 1 && File.Exists(sp), $"{what}: CONTINUE gave {(ok ? Where(c) : "nothing")}");
            }
            // damage is not offered as a turn on the menu either
            File.WriteAllBytes(ms, good[..(good.Length / 2)]); Must(SaveGame.ResumeLine == "MISSION 5, START", $"half a file, and the menu says '{SaveGame.ResumeLine}'");

            // NOTHING TWICE. A won mission leaves no snapshot to win it from again.
            var won = Live(4, 33); Written(won, 2, false); byte[] before = File.ReadAllBytes(ms);
            foreach (var e in won.Enemies) { e.Hp = 0; e.Alive = false; }
            won.EnterBarracks();
            Must(!File.Exists(ms), "a won mission left its snapshot");
            File.WriteAllBytes(ms, before);                       // even if the file comes back
            { var c = new Game(); c.ActIntro("continue"); Must(c.Phase == Phase.Barracks && c._run.Intel == won._run.Intel, $"the snapshot of a won mission was played again: {Where(c)}"); }
            Must(SaveGame.ResumeLine == "AFTER MISSION 4", $"in the barracks the menu says '{SaveGame.ResumeLine}'");
            // a lost run is gone, and its snapshot with it
            var lost = Live(2, 34); Written(lost, 1, true); lost.LoseRun("RUN OVER", "test");
            Must(!File.Exists(sp) && !File.Exists(ms) && !new Game().ActIntro("continue"), "a lost run can be continued");
            // the emergency redeploy is spent for good
            var wiped = Live(4, 35); Written(wiped, 2, false);
            foreach (var p in wiped.Players) { p.Hp = 0; p.Alive = false; }
            wiped._anims.Clear(); wiped.CheckEnd(); ulong anew = Written(wiped, 1, false);
            { var c = new Game(); c.ActIntro("continue"); Must(wiped._run.CheckpointUsed && c._run.CheckpointUsed && c._turnCount == 1 && c.RulesHash() == anew, "a wipe was undone by CONTINUE"); }

            // OTHER MODES AND THE HARNESS leave the campaign's files alone
            byte[] s1 = File.ReadAllBytes(sp), m1 = File.ReadAllBytes(ms);
            foreach (var (what, begin) in new (string, Action<Game>)[] { ("the harness", g => { g.NoPersist = true; g.StartMission(3); }), ("LAST STAND", g => g.BeginEndless()),
                                                                         ("SKIRMISH", g => g.BeginSkirmish(Objective.Eliminate, 0)), ("TRAINING", g => g.BeginTraining()) })
            {
                var g = new Game { AutoPlay = true, SmartPlay = true }; begin(g); int fr = 0;
                for (int k = 0; k < 3 && g.RunToCheckpoint(ref fr); k++) g.CheckpointIfDue();
                Must(File.ReadAllBytes(sp).AsSpan().SequenceEqual(s1) && File.ReadAllBytes(ms).AsSpan().SequenceEqual(m1), what + " wrote the campaign's save");
            }
            { var g = Live(1, 36); File.Delete(ms); MissionSave.Enabled = false; Written(g, 1, true); Must(!File.Exists(ms), "switched off, and still written"); MissionSave.Enabled = true; }

            // THE COST, on the biggest board, everything scanned
            BoardCurve = false; Cfg.SetBoard(48, 30); Util.Reseed(5); Vision.Enabled = true;
            var big = new Game(); big.StartMission(7);
            Vision.Refresh(big.Grid, big.Players);
            var ms1 = new List<double>(); int size = 0;
            for (int i = 0; i < 25; i++)
            {
                var clock = Stopwatch.StartNew();
                var b = big.CaptureMission(); MissionSave.Write(b, big.CheckpointInfo);
                ms1.Add(clock.Elapsed.TotalMilliseconds); size = b.Length;
            }
            double first = ms1[0]; ms1.Sort();
            Must(ms1[12] < 12, $"a write takes {ms1[12]:0.0} ms");
            Must(MissionSave.Peek() is { Mission: 7, Turn: 1 }, "the 48x30 snapshot does not read back");
            Must(!File.Exists(ms + ".tmp"), "a .tmp was left behind");
            note = $"{MissionState.Fields(typeof(Game)).Length} Game, {MissionState.Fields(typeof(Unit)).Length} Unit and {MissionState.StaticFields().Length} static fields saved, {bads} bad files refused, "
                 + $"48x30: {size / 1024} KB, {ms1[12]:0.0} ms a write, {ms1[^1]:0.0} worst, {first:0.0} first; stage {stage}";
        }
        catch (Exception ex) { fails.Add("threw " + ex.GetType().Name + ": " + ex.Message + ex.StackTrace); }
        finally
        {
            foreach (var s in stash) SaveGame.RestoreForSelfTest(s);
            try { if (File.Exists(ms)) File.Delete(ms); if (msStash != null) File.Move(msStash, ms, true); } catch { }
            SaveGame.InvalidateExistsCachePublic();
            MissionSave.Enabled = en0; BoardCurve = curve0; Vision.Enabled = vis0; Cfg.SetBoard(w0, h0, t0); Combat.EndMission(null); Util.ClockPin = 0; Util.Reseed(0);
        }
        return fails.Count == 0 ? $"MISSIONSAVETEST: PASS [{note}]" : "MISSIONSAVETEST: FAIL\n  " + string.Join("\n  ", fails) + "\n  " + note;
    }
}
