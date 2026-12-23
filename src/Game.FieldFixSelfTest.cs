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
}
