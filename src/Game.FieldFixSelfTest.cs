using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Sightline;

/// SIGHTLINE_BOARDTRAPTEST / _FOGLEAKTEST / _FOGMOVETEST / _SPREADTEST / _RESUMETEST: the confirmed
/// field bugs, each staged through the real entry points (SetupMission, DoBoard, CheckEnd, IssueMove,
/// ContinueRun) and read back as the PHASE, the ROSTER, the BOARD or the TEXT the player ends up with.
public partial class Game
{
    /// A campaign mission on a WxH board, at the player's turn with nothing queued.
    static Game FixStage(int w, int h, Objective obj, int seed, int mission)
    {
        Cfg.SetBoard(w, h, w > Mission.RefW ? 32 : 64);
        Util.Reseed(seed);
        var g = new Game { NoPersist = true, ForcedObjective = obj };
        g._run = new Run(); g._run.Start(); g._run.HeatLevel = 0;
        g._run.Mission = mission;
        g.SetupMission(mission);
        g.Phase = Phase.PlayerTurn;
        g._anims.Clear();
        return g;
    }

    static void FixIntoZone(Game g, Unit u)
    {
        var t = g.EvacZone.First(z => !g.Players.Any(p => p != u && p.Alive && p.X == z.x && p.Y == z.y));
        u.X = t.x; u.Y = t.y; u.SyncPos(); u.ActionsLeft = 2; g.Selected = u;
    }

    static void FixKill(Game g, Unit u) { u.Downed = true; g.KillUnit(u); g._anims.Clear(); }

    /// Boarding never costs a soldier: the last able soldier is not let aboard while the task needs
    /// hands, and a squad that dies with someone aboard keeps the someone.
    public static string BoardTrapSelfTest()
    {
        var fails = new List<string>();
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile;
        try
        {
            foreach (var (obj, seed) in new[] { (Objective.Rescue, 77), (Objective.Escort, 77), (Objective.Steal, 79) })
            foreach (int m in new[] { 2, 4 })
            {
                string at = $"{obj} m{m}";
                // (A) board everyone with the task undone: the last one is refused, nothing ends
                var g = FixStage(42, 26, obj, seed, m);
                var squad = g.Players.Where(p => !p.IsVip).ToList();
                foreach (var s in squad) { FixIntoZone(g, s); g.DoBoard(); if (g.Phase != Phase.PlayerTurn || g._run.CheckpointUsed) break; }
                if (g.Phase != Phase.PlayerTurn || g._run.CheckpointUsed || g.Aboard.Count != squad.Count - 1)
                    fails.Add($"(A) {at}: boarding the whole squad gave phase={g.Phase} aboard={g.Aboard.Count}/{squad.Count - 1} checkpoint={g._run.CheckpointUsed}");
                else if (g.BannerText == null || !g.BannerText.StartsWith("THE "))
                    fails.Add($"(A) {at}: the refusal says '{g.BannerText}'");

                // (B) everyone aboard but one, who then falls: the boarded come back
                g = FixStage(42, 26, obj, seed + 1, m);
                squad = g.Players.Where(p => !p.IsVip).ToList();
                var names = squad.Take(squad.Count - 1).Select(u => u.Name).ToList();
                foreach (var s in squad.Take(squad.Count - 1)) { FixIntoZone(g, s); g.DoBoard(); }
                FixKill(g, squad[^1]); g.CheckEnd();
                bool back = squad.Take(squad.Count - 1).All(g._run.Squad.Contains) && names.All(n => g._run.Squad.Count(u => u.Name == n) == 1);
                if (m >= 3)
                {
                    if (g.Phase != Phase.PlayerTurn || !g._run.CheckpointUsed) fails.Add($"(B) {at}: the unused checkpoint was not spent (phase={g.Phase})");
                    if (!back) fails.Add($"(B) {at}: boarded [{string.Join(",", names)}] but the redeployed squad is [{string.Join(",", g._run.Squad.Select(u => u.Name))}]");
                    if (g._run.Squad.Contains(squad[^1])) fails.Add($"(B) {at}: the dead soldier redeployed");
                    if (g._run.Squad.Count != Math.Max(Run.AttritionFloor, Run.DeployCapFor(m))) fails.Add($"(B) {at}: redeployed {g._run.Squad.Count}");
                }
                else
                {
                    if (g.Phase != Phase.Lose) fails.Add($"(B) {at}: no checkpoint this early, phase={g.Phase}");
                    if (!back || g.AlivePlayers().Count(p => !p.IsVip) != names.Count) fails.Add($"(B) {at}: the survivors are not on the books of the loss");
                    if (g.LoseReason.Contains("Every soldier fell")) fails.Add($"(B) {at}: '{g.LoseReason}'");
                }

                // (C) control: a true wipe is what it was
                g = FixStage(42, 26, obj, seed, m);
                var gone = g.Players.Where(p => !p.IsVip).ToList();
                foreach (var s in gone) FixKill(g, s);
                if (obj != Objective.Steal || m >= 3) g.CheckEnd();
                if (m >= 3 && (g.Phase != Phase.PlayerTurn || !g._run.CheckpointUsed || g._run.Squad.Any(gone.Contains)))
                    fails.Add($"(C) {at}: a true wipe no longer redeploys a fresh cadre");
            }

            // (D) nobody who can finish the job is refused: the carrier leaves with the loot, and
            // once the captive is free every soldier may go
            {
                var g = FixStage(42, 26, Objective.Steal, 79, 4);
                var squad = g.Players.ToList();
                g.Carrier = squad[0];
                foreach (var s in squad.Skip(1)) { FixIntoZone(g, s); g.DoBoard(); }
                FixIntoZone(g, squad[0]); g.DoBoard();
                if (g.Phase != Phase.Barracks) fails.Add($"(D) STEAL: the carrier boarding last gave phase={g.Phase}");
                g = FixStage(42, 26, Objective.Rescue, 77, 4);
                g.CaptiveLocked = false;
                squad = g.Players.Where(p => !p.IsVip).ToList();
                foreach (var s in squad) { FixIntoZone(g, s); g.DoBoard(); }
                if (g.Aboard.Count != squad.Count || g.Phase != Phase.PlayerTurn) fails.Add($"(D) RESCUE: with the captive free, {g.Aboard.Count}/{squad.Count} could board (phase={g.Phase})");
            }
        }
        finally { Cfg.SetBoard(w0, h0, t0); }
        return (fails.Count == 0 ? "BOARDTRAPTEST: PASS" : "BOARDTRAPTEST: FAIL\n  " + string.Join("\n  ", fails));
    }

    /// The fog keeps its mouth shut: nothing that floats over, puffs under or sounds from a hostile the
    /// operator cannot see, and nothing goes missing for one they can.
    public static string FogLeakSelfTest()
    {
        var fails = new List<string>();
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile;
        bool v0 = Vision.Enabled, bc0 = BoardCurve; var spy0 = Audio.Spy;
        int perUnit = 0, leaked = 0;
        var what = new Dictionary<string, int>();
        void Look(Game g) { Vision.Refresh(g.Grid, g.Players.Concat(g.Enemies).ToList()); g.RefreshContacts(); }
        int Seen(Game g) => g.Fx.Particles.Count + g.Fx.Texts.Count + g.Fx.Rings.Count + g.Fx.Lights.Count;
        void Clear(Game g) { g.Fx.Particles.Clear(); g.Fx.Texts.Clear(); g.Fx.Rings.Clear(); g.Fx.Lights.Clear(); }
        try
        {
            Vision.Enabled = true;
            var g = FixStage(42, 26, Objective.Rescue, 77, 4);
            var foe = g.Enemies.OrderByDescending(e => g.Players.Min(p => Util.TileDist(p.X, p.Y, e.X, e.Y))).First();
            Look(g);
            if (Vision.Shows(foe)) fails.Add("(stage) the far hostile is already visible");

            // (A) everything a hidden hostile does at its own tile
            void Beats(Unit e)
            {
                g.Fx.PopText(e.Pos + new Vector2(0, -30), "OVERWATCH", Pal.Accent, 16f);
                g.Fx.PopText(e.Pos + new Vector2(0, -44), "SUPPRESSED SHOT", Pal.TxtDim, 15f);
                g.Fx.PopText(e.Pos + new Vector2(0, -10), "KIA", Pal.Foe, 24f);
                g.Fx.Burst(e.Pos, Pal.Foe, 14, 160f, 0.5f, 3f, true);
                g.Fx.Dust(e.Pos + new Vector2(0, 8f), 3);
            }
            Clear(g); Beats(foe);
            if (Seen(g) > 0) fails.Add($"(A) {g.Fx.Texts.Count} texts and {g.Fx.Particles.Count} particles over an unseen hostile");
            Clear(g); g.SetPodSuspicious(foe.PodId);
            if (g.Fx.Texts.Any(t => t.Text == "!")) fails.Add("(A) a '!' over an unseen pod");
            // its footsteps
            Clear(g); Audio.Spy = new();
            var step = new MoveStepAnim(foe, foe.X, foe.Y); step.OnStart(g);
            if (Audio.Spy.Count > 0 || Seen(g) > 0) fails.Add($"(A) an unseen step made {Audio.Spy.Count} sounds and {Seen(g)} puffs");
            // the first-sighting card
            foe.Alert = AlertLevel.Alert;
            foreach (var e in g.Enemies) if (e != foe && !Vision.Shows(e)) e.Alert = AlertLevel.Unaware;
            Environment.SetEnvironmentVariable("SIGHTLINE_NEWCONTACT", "1");
            g.BannerText = ""; g.BannerTimer = 0f; g.CheckNewContact();
            if (g.BannerText != "") fails.Add($"(A) '{g.BannerText}' for an unseen hostile");

            // (B) control: the same beats on a hostile in plain sight all land
            var p0 = g.Players.First(p => !p.IsVip);
            var spot = Enumerable.Range(0, g.Grid.W * g.Grid.H).Select(i => (x: i % g.Grid.W, y: i / g.Grid.W))
                .Where(t => g.Grid.IsFloor(t.x, t.y) && !g.IsOccupiedByOther(t.x, t.y, null) && Util.ChebyDist(t.x, t.y, p0.X, p0.Y) is >= 3 and <= 5
                            && g.Grid.HasLineOfSight(p0.X, p0.Y, t.x, t.y)).First();
            foe.X = spot.x; foe.Y = spot.y; foe.SyncPos(); Look(g);
            Clear(g); Beats(foe);
            if (g.Fx.Texts.Count != 3 || g.Fx.Particles.Count < 17) fails.Add($"(B) a visible hostile lost feedback: {g.Fx.Texts.Count} texts, {g.Fx.Particles.Count} particles");
            Audio.Spy = new(); step = new MoveStepAnim(foe, foe.X, foe.Y); step.OnStart(g);
            if (Audio.Spy.Count != 1) fails.Add("(B) a visible hostile walks silently");
            g.BannerText = ""; g.BannerTimer = 0f; g.CheckNewContact();
            if (string.IsNullOrEmpty(g.BannerText)) fails.Add("(B) no NEW CONTACT for a visible hostile");
            Environment.SetEnvironmentVariable("SIGHTLINE_NEWCONTACT", null);

            // (C) a place is not a unit: smoke on top of a hidden hostile is drawn whole, and a text
            // over an empty tile or a soldier is never touched
            var far = g.Enemies.First(e => e != foe && !Vision.Shows(e));
            Clear(g);
            var smoke = new SmokeAnim(p0, far.X, far.Y); smoke.OnStart(g); smoke.Update(g, 0.6f);
            int tiles = 0; for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) if (g.Grid.InBounds(far.X + x, far.Y + y)) tiles++;
            if (g.Fx.Particles.Count != tiles * 9) fails.Add($"(C) smoke over a hidden hostile drew {g.Fx.Particles.Count}/{tiles * 9} puffs - the gap is the tell");
            Clear(g); g.Fx.PopText(p0.Pos + new Vector2(0, -30), "RELOAD", Pal.TxtDim, 18f);
            if (g.Fx.Texts.Count != 1) fails.Add("(C) a soldier's own text was hidden");

            // (D) whole enemy turns under the scan layer: every per-unit label is over someone shown
            var labels = new HashSet<string> { "!", "ALERT", "OVERWATCH", "RELOADING", "HUNKERED", "CHARGING STRIKE", "HEARD THE GUNS",
                                               "MEDIC", "FRAG OUT", "BRACED", "PINNED", "ENRAGED", "BREACH", "BROKEN", "HELD BY BANNER" };
            BoardCurve = true;
            for (int run = 0; run < 4; run++)
            {
                Cfg.SetBoard(18, 11, 64); Util.Reseed(300 + run);
                var r = new Game { NoPersist = true, AutoPlay = true, SmartPlay = true };
                r._run = new Run(); r._run.Start(); r._run.Mission = 5; r.SetupMission(5);
                var known = new HashSet<FloatText>();
                for (int fr = 0; fr < 6000 && (r.Phase == Phase.PlayerTurn || r.Phase == Phase.EnemyTurn) && r._run.Mission == 5; fr++)
                {
                    Raylib_cs.Raylib.PollInputEvents();
                    Look(r); r.Update(1 / 30f);
                    foreach (var t in r.Fx.Texts)
                    {
                        if (!known.Add(t) || !labels.Contains(t.Text)) continue;
                        var at = t.Pos + new Vector2(0, 30);
                        var near = r.Players.Concat(r.Enemies).Where(u => u.Alive).OrderBy(u => Vector2.Distance(u.Pos, at)).First();
                        perUnit++;
                        if (!Vision.Shows(near)) { leaked++; what[t.Text] = what.GetValueOrDefault(t.Text) + 1; }
                    }
                }
            }
            if (perUnit == 0) fails.Add("(D) the sweep saw no labels at all");
            if (leaked > 0) fails.Add($"(D) {leaked} of {perUnit} unit labels floated over unseen hostiles: " + string.Join(", ", what.Select(k => $"{k.Value}x {k.Key}")));
        }
        finally
        {
            Environment.SetEnvironmentVariable("SIGHTLINE_NEWCONTACT", null);
            Vision.Enabled = v0; Vision.Contacts.Clear(); BoardCurve = bc0; Audio.Spy = spy0; Cfg.SetBoard(w0, h0, t0);
        }
        return (fails.Count == 0 ? $"FOGLEAKTEST: PASS [{perUnit} unit labels in 4 fought missions, none over an unseen hostile]"
                                 : "FOGLEAKTEST: FAIL\n  " + string.Join("\n  ", fails));
    }
}
