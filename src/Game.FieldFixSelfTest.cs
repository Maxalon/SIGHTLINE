using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// SIGHTLINE_BOARDTRAPTEST / _FOGLEAKTEST / _FOGMOVETEST / _SPREADTEST / _OLDSAVETEST / _RESUMETEST: the confirmed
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

                // (B) everyone aboard but one, who then falls: the boarded come back. The mission is lost and nothing else
                // (src/Game.Failed.cs); (B0) is the rule before that, which spent the emergency squad or ended the run.
                bool lever = FailForward;
                foreach (bool forward in new[] { true, false })
                {
                if (forward && !lever) continue;
                FailForward = forward;
                try {
                g = FixStage(42, 26, obj, seed + 1, m);
                squad = g.Players.Where(p => !p.IsVip).ToList();
                var names = squad.Take(squad.Count - 1).Select(u => u.Name).ToList();
                foreach (var s in squad.Take(squad.Count - 1)) { FixIntoZone(g, s); g.DoBoard(); }
                FixKill(g, squad[^1]); g.CheckEnd();
                bool back = squad.Take(squad.Count - 1).All(g._run.Squad.Contains) && names.All(n => g._run.Squad.Count(u => u.Name == n) == 1);
                if (forward)
                {
                    if (g.Phase != Phase.Barracks || !g._run.LastFailed || g._run.CheckpointUsed) fails.Add($"(B) {at}: phase={g.Phase} failed={g._run.LastFailed} checkpoint={g._run.CheckpointUsed}");
                    if (!back || g._run.Squad.Contains(squad[^1])) fails.Add($"(B) {at}: boarded [{string.Join(",", names)}] but the squad is [{string.Join(",", g._run.Squad.Select(u => u.Name))}]");
                }
                else if (m >= 3)
                {
                    if (g.Phase != Phase.PlayerTurn || !g._run.CheckpointUsed) fails.Add($"(B0) {at}: the unused checkpoint was not spent (phase={g.Phase})");
                    if (!back) fails.Add($"(B0) {at}: boarded [{string.Join(",", names)}] but the redeployed squad is [{string.Join(",", g._run.Squad.Select(u => u.Name))}]");
                    if (g._run.Squad.Contains(squad[^1])) fails.Add($"(B0) {at}: the dead soldier redeployed");
                    if (g._run.Squad.Count != Math.Max(Run.AttritionFloor, Run.DeployCapFor(m))) fails.Add($"(B0) {at}: redeployed {g._run.Squad.Count}");
                }
                else
                {
                    if (g.Phase != Phase.Lose) fails.Add($"(B0) {at}: no checkpoint this early, phase={g.Phase}");
                    if (!back || g.AlivePlayers().Count(p => !p.IsVip) != names.Count) fails.Add($"(B0) {at}: the survivors are not on the books of the loss");
                    if (g.LoseReason.Contains("Every soldier fell")) fails.Add($"(B0) {at}: '{g.LoseReason}'");
                }
                } finally { FailForward = lever; }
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
            Look(g);     // the farthest hostile of a pod nobody sees a member of: a '!' over a mate in plain sight is no leak
            var foe = g.Enemies.Where(e => !g.Enemies.Any(m => m.PodId == e.PodId && Vision.Shows(m))).OrderByDescending(e => g.Players.Min(p => Util.TileDist(p.X, p.Y, e.X, e.Y))).First();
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

            // (E) the counter counts the picture; only a goal that means "none left" states the strength
            {
                var c = FixStage(42, 26, Objective.Eliminate, 77, 4); Look(c);
                int alive = c.AliveEnemies().Count, shown = c.Enemies.Count(e => e.Alive && Vision.Shows(e));
                if (shown == alive) fails.Add("(E) stage: nothing is hidden");
                if (!c.FoeCountHud.StartsWith($"{shown}  ")) fails.Add($"(E) {shown} of {alive} hostiles are on the picture and the top bar reads '{c.FoeCountHud}'");
                if (c.FoesLeftTag != $"  {alive} LEFT") fails.Add($"(E) ELIMINATE does not say how many are left: '{c.FoesLeftTag}'");
                Vision.Enabled = false;
                if (!c.FoeCountHud.StartsWith($"{alive}  ") || c.FoesLeftTag != "") fails.Add($"(E) with the scan off the counter reads '{c.FoeCountHud}'{c.FoesLeftTag}");
                Vision.Enabled = true;
            }

            // (D) whole enemy turns under the scan layer: every per-unit label is over someone shown
            var labels = new HashSet<string> { "!", "ALERT", "OVERWATCH", "RELOADING", "HUNKERED", "CHARGING STRIKE", "HEARD THE GUNS",
                                               "MEDIC", "FRAG OUT", "BRACED", "PINNED", "ENRAGED", "BREACH", "FLEES", "SHAKEN", "HELD BY BANNER" };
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
                        var at = t.Anchor + new Vector2(0, 30);     // a stacked label belongs to the unit it was asked for over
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

    /// A corridor one tile wide, walled with high cover, entered from its foot at (9,17). The mover
    /// stands outside at (7,15) and cannot see in; `foe` stands inside on (9,foeY).
    static (Game g, Unit u, Unit foe) FixCorridor(int foeY, bool scan)
    {
        Vision.Enabled = false;
        var g = FixStage(36, 22, Objective.Eliminate, 41, 4);
        g.Grid.ClearHazards(); g.Grid.ClearEdges();
        for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++)
        { g.Grid.Tiles[x, y] = TileType.Floor; g.Grid.Height[x, y] = 0; g.Grid.Smoke[x, y] = 0; }
        for (int y = 5; y <= 16; y++) { g.Grid.Tiles[8, y] = TileType.HighCover; g.Grid.Tiles[10, y] = TileType.HighCover; }
        g.Grid.Tiles[9, 4] = TileType.HighCover;
        g.Grid.ResetCoverHp();
        var u = g.Players[0]; u.X = 7; u.Y = 15; u.SyncPos(); u.ActionsLeft = 2; u.Mobility = 7;
        for (int i = 1; i < g.Players.Count; i++) { g.Players[i].X = 0; g.Players[i].Y = i; g.Players[i].SyncPos(); }
        var foe = g.Enemies[0]; foe.X = 9; foe.Y = foeY; foe.SyncPos(); foe.PodId = -1; foe.Alert = AlertLevel.Alert; foe.Hp = foe.MaxHp = 90;
        g.Enemies.RemoveRange(1, g.Enemies.Count - 1);
        g.SquadConcealed = false; g.Selected = u;
        Vision.Enabled = scan; Vision.Reset(g.Grid);
        FixLook(g);
        g.RecomputeMoveCost();
        return (g, u, foe);
    }

    static void FixLook(Game g) { Vision.Refresh(g.Grid, g.Players.Concat(g.Enemies).Where(x => x.Alive).ToList()); g.RefreshContacts(); }

    /// Run the queue dry; returns how many frames two living units shared a tile.
    static int FixPump(Game g)
    {
        int stacked = 0;
        for (int i = 0; i < 3000 && g._anims.Count > 0; i++)
        {
            Raylib_cs.Raylib.PollInputEvents();
            FixLook(g); g.Update(1 / 60f);
            var live = g.Players.Concat(g.Enemies).Where(x => x.Alive).ToList();
            if (live.Select(x => (x.X, x.Y)).Distinct().Count() != live.Count) stacked++;
        }
        return stacked;
    }

    /// The move range does not draw the hostiles you cannot see, and walking into one is a stop, not a stack.
    public static string FogMoveSelfTest()
    {
        var fails = new List<string>();
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile;
        bool v0 = Vision.Enabled;
        int cut = 0, spent = 0;
        try
        {
            // (A) the preview is the same board whether or not something is hiding in it
            var (g, u, foe) = FixCorridor(13, scan: true);
            if (Vision.Shows(foe)) fails.Add("(stage) the hostile in the corridor is visible");
            if (g.MoveCost[9, 13] < 0) fails.Add("(A) a hole in the move range marks the hidden hostile's tile");
            if (g.MoveCost[9, 12] < 0) fails.Add("(A) the tiles behind the hidden hostile are cut off");
            // control: once it is on the picture it blocks, as ever
            Vision.Contacts.Add(foe); g.RecomputeMoveCost();
            if (g.MoveCost[9, 13] >= 0 || g.MoveCost[9, 12] >= 0) fails.Add("(A) a VISIBLE hostile no longer blocks the way");
            Vision.Contacts.Clear(); g.RecomputeMoveCost();

            // (B) walk past it: last free tile, nobody stacked, AP for the distance walked, CONTACT
            int full = g.MoveCost[9, 11], atStop = g.MoveCost[9, 14], budget = u.MoveBudget;
            g.IssueMove(9, 11);
            int st = FixPump(g);
            cut = 2 - u.ActionsLeft; spent = atStop;
            if (st > 0) fails.Add($"(B) two units shared a tile for {st} frames");
            if ((u.X, u.Y) != (9, 14)) fails.Add($"(B) the walk ended on ({u.X},{u.Y}), not on the last free tile (9,14)");
            if (u.ActionsLeft != 2 - (atStop <= budget ? 1 : 2)) fails.Add($"(B) charged {2 - u.ActionsLeft} actions for {atStop} of a {full} move (budget {budget})");
            if (g.BannerText != "CONTACT" || string.IsNullOrEmpty(g.BannerSub)) fails.Add($"(B) the player is told '{g.BannerText}' / '{g.BannerSub}'");
            FixLook(g);
            if (!Vision.Shows(foe)) fails.Add("(B) the hostile that stopped the walk is not on the picture");
            if (g._slipDest != null) fails.Add("(B) a slipstream destination was left behind");

            // (C) a dash cut down to a single move costs a single move
            (g, u, foe) = FixCorridor(16, scan: true);
            u.Mobility = 4; g.RecomputeMoveCost();
            if (g.MoveCost[9, 14] > u.MoveBudget)
            {
                g.IssueMove(9, 14); FixPump(g);
                if (u.ActionsLeft != 1) fails.Add($"(C) a dash stopped inside one move charged {2 - u.ActionsLeft}");
            }
            else fails.Add("(C) stage: the order is not a dash");

            // (D) a silent move stays silent and still ends; an overwatching blocker still gets its shot
            (g, u, foe) = FixCorridor(13, scan: true);
            u.Slipstreaming = true; foe.OnOverwatch = true; foe.Ammo = 3;
            g.IssueMove(9, 11); FixPump(g);
            if (u.Slipstreaming || (u.X, u.Y) != (9, 14)) fails.Add($"(D) slipstream after a cut walk: still on={u.Slipstreaming} at ({u.X},{u.Y})");
            if (!foe.OnOverwatch) fails.Add("(D) the slipstream drew fire");
            (g, u, foe) = FixCorridor(13, scan: true);
            u.Hp = u.MaxHp = 90; foe.OnOverwatch = true; foe.Ammo = 3;
            g.IssueMove(9, 11); st = FixPump(g);
            if (foe.OnOverwatch) fails.Add("(D) the hidden watcher never fired on the walk");
            if (st > 0 || (u.X, u.Y) != (9, 14)) fails.Add($"(D) under overwatch the walk ended at ({u.X},{u.Y}), stacked={st}");

            // (E) blocked on the first step: contact, and nothing spent
            (g, u, foe) = FixCorridor(13, scan: true);
            u.X = 9; u.Y = 14; u.SyncPos(); Vision.Contacts.Clear();
            for (int y = 12; y <= 15; y++) g.Grid.Smoke[9, y] = 3;
            Vision.Reset(g.Grid); FixLook(g); g.RecomputeMoveCost();
            if (!Vision.Shows(foe))
            {
                g.IssueMove(9, 12); st = FixPump(g);
                if (u.ActionsLeft != 2 || (u.X, u.Y) != (9, 14) || g.BannerText != "CONTACT") fails.Add($"(E) actions={u.ActionsLeft} at ({u.X},{u.Y}) banner='{g.BannerText}'");
                FixLook(g); g.RecomputeMoveCost();
                if (g.MoveCost[9, 13] >= 0) fails.Add("(E) the same blocked order is offered again");
            }

            // (F) a vault over cover onto a hidden hostile
            (g, u, foe) = FixCorridor(15, scan: true);
            if (!g.VaultTargetOk(u, 9, 15)) fails.Add("(F) the vault verb refuses the landing and so names the hostile behind the wall");
            g.IssueVault(9, 15); st = FixPump(g);
            if (st > 0 || (u.X, u.Y) != (7, 15) || u.ActionsLeft != 2 || u.VaultsThisTurn != 0) fails.Add($"(F) vault onto a hidden hostile: at ({u.X},{u.Y}) actions={u.ActionsLeft} stacked={st}");
            if (g.BannerText != "CONTACT") fails.Add($"(F) the player is told '{g.BannerText}'");

            // (G) the autopilot and the scan-off game plan on the truth, exactly as before
            foreach (bool scan in new[] { false, true })
            {
                (g, u, foe) = FixCorridor(13, scan);
                g.AutoPlay = scan; g.RecomputeMoveCost();
                if (g.MoveCost[9, 13] >= 0 || g.MoveCost[9, 12] >= 0) fails.Add($"(G) scan={scan} autopilot={scan}: the hostile no longer blocks");
            }
        }
        finally { Vision.Enabled = v0; Vision.Contacts.Clear(); Cfg.SetBoard(w0, h0, t0); }
        return (fails.Count == 0 ? $"FOGMOVETEST: PASS [walk cut at cost {spent}, {cut} action charged]"
                                 : "FOGMOVETEST: FAIL\n  " + string.Join("\n  ", fails));
    }

    /// Barrels and the cache reach the whole mid / far field of a wide board, and the 18x11 board does
    /// not move by one tile.
    public static string SpreadSelfTest()
    {
        var fails = new List<string>(); var detail = new List<string>();
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile;
        bool s0 = Mission.HazardSpread;
        try
        {
            string Sig(Game g) => g.BoardSignature() + $"|{g.CachePresent}:{g.CacheX},{g.CacheY}|" + string.Join(";", g.Enemies.Select(e => $"{e.Cls}{e.X},{e.Y}"));
            foreach (var (w, h) in new[] { (18, 11), (36, 22), (48, 30) })
            {
                var barrels = new List<int>(); var caches = new List<int>(); int same = 0, n = 0;
                foreach (var obj in new[] { Objective.Eliminate, Objective.Hack, Objective.Evac })
                    for (int k = 0; k < 24; k++, n++)
                    {
                        Mission.HazardSpread = false; string off = Sig(FixStage(w, h, obj, 60 + k, 3 + k % 7));
                        Mission.HazardSpread = true; var g = FixStage(w, h, obj, 60 + k, 3 + k % 7);
                        if (Sig(g) == off) same++;
                        for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) if (g.Grid.Barrel[x, y]) barrels.Add(x);
                        if (g.CachePresent) caches.Add(g.CacheX);
                    }
                detail.Add($"{w}x{h}: {barrels.Count} barrels in cols {barrels.Min()}-{barrels.Max()}, {caches.Count} caches in {(caches.Count > 0 ? $"{caches.Min()}-{caches.Max()}" : "-")}");
                if (w == Mission.RefW)
                {
                    if (same != n) fails.Add($"{w}x{h}: {n - same} of {n} boards moved");
                    continue;
                }
                int lo = 6 * w / 18, hi = 16 * w / 18 - 1;
                foreach (var (what, xs) in new[] { ("barrels", barrels), ("caches", caches) })
                {
                    if (xs.Any(x => x < lo || x > hi)) fails.Add($"{w}x{h}: {what} outside cols {lo}-{hi}");
                    // thirds of the band: each holds a real share (a flat draw puts a third in each)
                    for (int t = 0; t < 3; t++)
                    {
                        int a = lo + (hi - lo + 1) * t / 3, b = lo + (hi - lo + 1) * (t + 1) / 3;
                        double share = xs.Count == 0 ? 0 : xs.Count(x => x >= a && x < b) / (double)xs.Count;
                        if (share < 0.12) fails.Add($"{w}x{h}: only {share:P0} of the {what} are in cols {a}-{b - 1}");
                    }
                }
            }
        }
        finally { Mission.HazardSpread = s0; Cfg.SetBoard(w0, h0, t0); }
        return (fails.Count == 0 ? "SPREADTEST: PASS [" + string.Join(" | ", detail) + "]" : "SPREADTEST: FAIL\n  " + string.Join("\n  ", fails) + "\n  [" + string.Join(" | ", detail) + "]");
    }

    /// A campaign saved under another run length cannot continue: the menu says so once, and the file
    /// is kept beside the profile.
    public static string OldSaveSelfTest()
    {
        var fails = new List<string>();
        string sp = SaveGame.SavePathPublic, bak = sp + ".bak";
        var st = SaveGame.StashForSelfTest(sp); var sb = SaveGame.StashForSelfTest(bak);
        try
        {
            string Menu()
            {
                string seen = "";
                var g = new Game { NoPersist = true };
                int keep = Display.UiScaleIdx;
                Cfg.InkProbe = (t, pos, size, fs, sp2) =>
                {
                    seen += t + "\n";
                    if (t.Contains("save.json.bak") && size.X > Cfg.ScreenW - 24) fails.Add($"the notice is {size.X:0}px wide");
                };
                try
                {
                    for (int i = 0; i < Display.UiScaleLevels.Length; i++)
                    { Display.UiScaleIdx = i; Display.ApplyUiScale(); Raylib.BeginDrawing(); g.Draw(); Raylib.EndDrawing(); }
                }
                finally { Cfg.InkProbe = null; Display.UiScaleIdx = keep; Display.ApplyUiScale(); }
                return seen;
            }
            string resume = Acts.Tag(1) is { } act ? "CONTINUE " + act : "CONTINUE RUN";
            var run = new Run(); run.Start(); run.Mission = 3; SaveGame.Save(run);
            string json = System.IO.File.ReadAllText(sp);
            string old = System.Text.RegularExpressions.Regex.Replace(json, "\"RunLength\"\\s*:\\s*\\d+", "\"RunLength\": 0");
            SaveGame.WriteAtomicPublic(sp, old); SaveGame.InvalidateExistsCachePublic();
            string first = Menu();
            if (!first.Contains("6-MISSION CAMPAIGN CANNOT CONTINUE")) fails.Add("(A) an old six-mission save vanished and the menu said nothing");
            if (!System.IO.File.Exists(bak) || System.IO.File.ReadAllText(bak) != old) fails.Add("(A) the old save was not kept");
            if (first.Contains(resume)) fails.Add("(A) CONTINUE is offered for it");
            // said once: starting anything clears it, and the next launch has nothing to report
            var start = new Game { NoPersist = true }; start.StartMission(1);
            if (Menu().Contains("CANNOT CONTINUE")) fails.Add("(B) the notice is still up after a run was started");
            // a current save says nothing
            SaveGame.WriteAtomicPublic(sp, json); SaveGame.InvalidateExistsCachePublic();
            string now = Menu();
            if (now.Contains("CANNOT CONTINUE") || !now.Contains(resume)) fails.Add("(C) a current save is not offered cleanly");
            // a run from a newer version: the same, in its own words
            old = System.Text.RegularExpressions.Regex.Replace(json, "\"SchemaVersion\"\\s*:\\s*\\d+", "\"SchemaVersion\": 99");
            SaveGame.WriteAtomicPublic(sp, old); SaveGame.InvalidateExistsCachePublic();
            string future = Menu();
            if (!future.Contains("NEWER VERSION OF THE GAME") || future.Contains(resume)) fails.Add("(D) a run from a newer version is not refused in words");
            if (System.IO.File.ReadAllText(bak) != old) fails.Add("(D) the newer run was not kept");
        }
        catch (Exception ex) { fails.Add("threw " + ex.GetType().Name + ": " + ex.Message); }
        finally { SaveGame.RestoreForSelfTest(st); SaveGame.RestoreForSelfTest(sb); SaveGame.InvalidateExistsCachePublic(); }
        return fails.Count == 0 ? "OLDSAVETEST: PASS" : "OLDSAVETEST: FAIL\n  " + string.Join("\n  ", fails);
    }

    /// CONTINUE puts the player back where the save says: the same mission, not a re-rolled one.
    public static string ResumeSelfTest()
    {
        var fails = new List<string>(); int boards = 0, bonuses = 0;
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve;
        string sp = SaveGame.SavePathPublic, mp = SaveGame.MetaPathPublic;
        var ss = SaveGame.StashForSelfTest(sp); var sm = SaveGame.StashForSelfTest(mp);
        string Sig(Game g) => string.Join("\n", new[] {
            $"m{g._run.Mission} {g.Objective} {Cfg.GridW}x{Cfg.GridH} bonus {g.Secondary}/{g.BountyTarget?.Name} cache {g.CachePresent}:{g.CacheX},{g.CacheY} prep {Combat.PrepFaction}",
            "board " + g.BoardSignature(),
            "squad " + string.Join(";", g.Players.Select(u => $"{u.Name}@{u.X},{u.Y} {u.Hp}/{u.MaxHp}")),
            "force " + string.Join(";", g.Enemies.Select(u => $"{u.Cls} {u.Name}@{u.X},{u.Y} {u.Hp}/{u.MaxHp} a{u.Aim} p{u.PodId}")) });
        string Diff(string a, string b)
        {
            var x = a.Split('\n'); var y = b.Split('\n');
            for (int i = 0; i < x.Length; i++) if (x[i] != y[i]) return $"'{x[i][..Math.Min(90, x[i].Length)]}' came back '{y[i][..Math.Min(90, y[i].Length)]}'";
            return null;
        }
        try
        {
            BoardCurve = true;
            for (int m = 1; m <= Run.MaxMissions; m++)
            {
                var g = new Game(); g.StartMission(m); boards++;
                if (g.Secondary != SecondaryKind.None) bonuses++;
                string was = Sig(g);
                var c = new Game();
                if (!c.ContinueRun()) { fails.Add($"m{m}: CONTINUE refused"); continue; }
                string d = Diff(was, Sig(c));
                if (d != null) fails.Add($"m{m}: {d}");
                // the fight itself is not on rails: two resumes do not share their dice
                int a1 = Util.RandInt(0, int.MaxValue - 2); new Game().ContinueRun(); int a2 = Util.RandInt(0, int.MaxValue - 2);
                if (a1 == a2) fails.Add($"m{m}: the dice after a resume are fixed too");
            }
            // a counter-prep that was paid for is still there after a CONTINUE
            {
                var g = new Game(); g.StartMission(4);
                g._run.PrepFaction = Faction.Wardens; g.SetupMission(4);
                var c = new Game(); c.ContinueRun();
                if (Combat.PrepFaction != Faction.Wardens) fails.Add("the bought counter-prep is gone after CONTINUE");
                if (c._run.PrepFaction != Faction.None) fails.Add("the counter-prep would carry into the next mission");
            }
            // THE BARRACKS: the won mission is on disk the moment the debrief opens, exactly once
            string Debrief(Game g) => string.Join("\n", new[] {
                $"{g.Phase} m{g._run.Mission}@{g._run.MapPos} intel {g._run.Intel} salvage {g.BarracksSalvage}",
                "squad " + string.Join(";", g._run.Squad.Select(u => $"{u.Name} {u.Hp}/{u.MaxHp} r{u.Rank} k{u.Kills} x{u.Xp}={string.Join("+", u.XpLast ?? new int[0])} w{u.Wound} b{u.Benched} {string.Join("+", u.Perks)}")),
                "perks " + string.Join(";", g._run.PendingPerks.Select(o => $"{o.Unit.Name}:{o.A}/{o.B}/{(o.HasC ? o.C.ToString() : "-")} {o.Bonus} {o.Seed}")),
                "specs " + string.Join(";", g._run.PendingSpecs.Select(o => $"{o.Unit.Name}:{o.A}/{o.B}/{o.VA}/{o.VB}")),
                "boons " + string.Join(",", g._run.BoonOffer) + " shop " + string.Join(",", g.ShopOffer()) + " next " + string.Join(",", g._run.NextNodes().Select(x => x.Id)),
                "killed by " + string.Join(",", g.DeathsByClass.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value}")),
                "report " + string.Join("|", g._run.Report) });
            int offers = 0, forks = 0;
            foreach (int m in new[] { 1, 2, 4, 6, 9 })
            {
                var g = new Game(); g.StartMission(m);
                foreach (var u in g._run.Squad) { u.Kills += 2 * m; u.Xp += 17 * m; }
                g.Players[0].Hp = 1; g.DeathsByClass["GRUNT"] = m; g.DeathsByClass["?"] = 1;
                g._run.CurrentCard.Reward = RewardKind.BonusPerk;
                foreach (var e in g.Enemies) { e.Hp = 0; e.Alive = false; }
                g.EnterBarracks();
                offers += g._run.PendingPerks.Count; forks += g._run.PendingSpecs.Count;
                string was = Debrief(g);
                for (int k = 0; k < 2; k++)   // twice: a second CONTINUE must not pay again either
                {
                    var c = new Game();
                    if (!c.ContinueRun()) { fails.Add($"m{m} won: CONTINUE refused"); break; }
                    string d = Diff(was, Debrief(c));
                    if (d != null) { fails.Add($"m{m} won, window closed in the barracks: {d}"); break; }
                    c.Draw(); c.Update(1f / 60f);
                    // spend and pick, then quit again: nothing of it may be half-kept
                    c._run.Intel = 0; c._shopDone = true;
                    if (c._run.PendingPerks.Count > 0) c.ChoosePerk(0);
                    if (c._run.PendingSpecs.Count > 0) c.ChooseSpec(0);
                    if (c._run.BoonOffer.Count > 0) c._run.ChooseBoon(c._run.BoonOffer[0]);
                }
                // deploying from a resumed barracks moves the save on to the next mission
                var go = new Game(); go.ContinueRun();
                if (go.Phase != Phase.Barracks) continue;
                go._run.PendingPerks.Clear(); go._run.PendingSpecs.Clear(); go._run.BoonOffer.Clear();
                go.SetupMission(m + 1);
                var next = new Game(); next.ContinueRun();
                if (next.Phase == Phase.Barracks || next._run.Mission != m + 1) fails.Add($"m{m}: after deploying, CONTINUE is {next.Phase} at mission {next._run.Mission}");
            }
            if (offers == 0 || forks == 0) fails.Add($"stage: {offers} perk offers and {forks} forks were on the table");
        }
        catch (Exception ex) { fails.Add("threw " + ex.GetType().Name + ": " + ex.Message + ex.StackTrace); }
        finally
        {
            SaveGame.RestoreForSelfTest(ss); SaveGame.RestoreForSelfTest(sm); SaveGame.InvalidateExistsCachePublic();
            BoardCurve = curve0; Cfg.SetBoard(w0, h0, t0); Combat.EndMission(null);
        }
        return fails.Count == 0 ? $"RESUMETEST: PASS [{boards} missions, {bonuses} with a bonus goal, rebuilt identically]"
                                : "RESUMETEST: FAIL\n  " + string.Join("\n  ", fails);
    }
}
