using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// SIGHTLINE_PACETEST — C1, the 10-mission run.
///
/// Every difficulty number in this game was tuned on a six-mission run (depth 1..6). A ten-mission
/// run walks the SAME curve in finer steps (`Run.Pace`), so the gates that pin the depth model by
/// mission number still run on the tuned six-mission scale (`Run.OnTunedScale`), and THIS gate is
/// the bridge between the two:
///
/// (A) `Pace` is 1,2,2,3,3,4,4,5,5,6 at ten missions and the identity at six.
/// (B) THE BRIDGE: mission m of a 10-mission run seats exactly the force that mission Pace(m) of a
///     6-mission run seats — at heat 0 for every m, and at heats 4/8 wherever neither side is in the
///     m1-2 heat grace (which is keyed on the real mission number on purpose: the first two
///     missions are the short opener whatever the run length).
/// (C) The finale is the LAST mission: mission 10 seats the six-mission finale's force; mission 6
///     of a ten-mission run is an ordinary depth-4 fight.
/// (D) A save written by a six-mission build (no RunLength) is refused, never loaded into the
///     ten-column map its MapSeed would now regenerate; a ten-mission save round-trips.
/// (E) C2: the board curve — the opener is 18x11, later missions sit in their type's size range,
///     and the curve is a seam the self-tests can switch off.
public partial class Game
{
    public static string PaceSelfTest()
    {
        var fails = new List<string>();
        var detail = new System.Text.StringBuilder();
        int mm0 = Run.MaxMissions;
        using var plain = new PlainForce();     // the pace under the campaign's shape; SPECIALISTTEST measures the shape
        try
        {
            // ── (A) the table ─────────────────────────────────────────────────────────────────
            Run.MaxMissions = 10;
            var want10 = new[] { 1, 2, 2, 3, 3, 4, 4, 5, 5, 6 };
            var got10 = Enumerable.Range(1, 10).Select(Run.Pace).ToArray();
            if (!got10.SequenceEqual(want10)) fails.Add($"(A) Pace at 10 is {string.Join(",", got10)}");
            Run.MaxMissions = 6;
            for (int m = 1; m <= 6; m++) if (Run.Pace(m) != m) fails.Add($"(A) Pace at 6 is not the identity at m{m}");
            detail.Append($"pace {string.Join(",", got10)}; ");

            // ── (B)+(C) the bridge, measured on the force the BOARD seats ──────────────────────
            int Seat(int runLen, int mission, int heat)
            {
                Run.MaxMissions = runLen;
                Util.Reseed(9000 + heat);
                return SeatedForceForSelfTest(mission, heat);
            }
            int pairs = 0;
            foreach (int heat in new[] { 0, 4, 8 })
                for (int m = 1; m <= 10; m++)
                {
                    Run.MaxMissions = 10;
                    int p = Run.Pace(m);
                    if (heat > 0 && (m <= 2 || p <= 2)) continue;   // the m1-2 grace is real-mission keyed
                    int ten = Seat(10, m, heat);
                    int cadre = Mission.CadreAt(heat, m, false);    // ELITE CADRE's specialist goes by the real mission, and a six-mission run has none (src/Mission.Cadre.cs)
                    int six = Seat(6, p, heat);
                    pairs++;
                    if (ten != six + cadre) fails.Add($"(B) h{heat} m{m}: a ten-mission run seats {ten}, the six-mission run's m{p} seats {six} and {cadre} of the cadre");
                }
            detail.Append($"{pairs} bridged cells; ");
            int fin10 = Seat(10, 10, 0), fin6 = Seat(6, 6, 0), mid10 = Seat(10, 6, 0), d4 = Seat(6, 4, 0);
            if (fin10 != fin6) fails.Add($"(C) mission 10's finale seats {fin10}, the six-mission finale seats {fin6}");
            if (mid10 != d4) fails.Add($"(C) mission 6 of ten seats {mid10}, not the depth-4 fight's {d4} — it is being built as a finale");
            detail.Append($"finale {fin10}; ");

            // ── (D) the save guard ────────────────────────────────────────────────────────────
            Run.MaxMissions = 10;
            var stash = SaveGame.StashForSelfTest(SaveGame.SavePathPublic);
            try
            {
                var r = new Run(); r.Start(); r.Mission = 3;
                SaveGame.Save(r);
                if (SaveGame.Load() == null) fails.Add("(D) a ten-mission save did not round-trip");
                SaveGame.Save(r);
                var json = System.IO.File.ReadAllText(SaveGame.SavePathPublic);
                var legacy = System.Text.RegularExpressions.Regex.Replace(json, "\"RunLength\"\\s*:\\s*\\d+\\s*,?", "");
                if (legacy == json) fails.Add("(D) could not strip RunLength — the leg tested nothing");
                System.IO.File.WriteAllText(SaveGame.SavePathPublic, legacy);
                if (SaveGame.Load() != null) fails.Add("(D) a six-mission (legacy) save loaded into the ten-mission map");
            }
            finally { SaveGame.RestoreForSelfTest(stash); }

            // ── (E) C2: THE BOARD CURVE ───────────────────────────────────────────────────────
            Run.MaxMissions = 10;
            int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool bc0 = BoardCurve;
            try
            {
                foreach (var o in new[] { Objective.Eliminate, Objective.Hack, Objective.Evac, Objective.Rescue })
                    for (int m = 1; m <= 10; m++)
                    {
                        var (bw, bh) = Run.BoardFor(m, o, 4242);
                        var (lo, hi) = Run.BoardRange(o);
                        if (m <= Run.SmallMissions) { if (bw != 18 || bh != 11) fails.Add($"(E) m{m} {o} is {bw}x{bh}, the opener is 18x11"); }
                        else if (bw < lo || bw > hi) fails.Add($"(E) m{m} {o} is {bw} wide, outside its type's {lo}-{hi}");
                        if (Run.BoardFor(m, o, 4242) != (bw, bh)) fails.Add($"(E) m{m} {o}: the board is not deterministic");
                    }
                if (Run.BoardRange(Objective.Steal) != Run.BoardRange(Objective.Evac) || Run.BoardRange(Objective.Escort) != Run.BoardRange(Objective.Rescue))
                    fails.Add("(E) a remapped pair (EVAC/STEAL, ESCORT/RESCUE) does not share a range");
                // the seam: under the curve a campaign mission takes its board and a fresh Grid;
                // with the curve off (every self-test) the staged board is left alone
                Cfg.SetBoard(18, 11, 64);
                BoardCurve = true;
                var g = new Game { NoPersist = true, ForcedObjective = Objective.Hack };
                g._run = new Run(); g._run.Start();
                g.SetupMission(5);
                var want = Run.BoardFor(5, Objective.Hack, g._run.MapSeed);
                if ((Cfg.GridW, Cfg.GridH) != want || g.Grid.W != want.w || g.Grid.H != want.h)
                    fails.Add($"(E) mission 5 under the curve built {g.Grid.W}x{g.Grid.H}, want {want.w}x{want.h}");
                g.SetupMission(2);
                if (g.Grid.W != 18 || g.Grid.H != 11) fails.Add($"(E) mission 2 under the curve is {g.Grid.W}x{g.Grid.H}, the opener is 18x11");
                detail.Append($"m5 {want.w}x{want.h}; ");
                BoardCurve = false;
                Cfg.SetBoard(24, 15);
                var g2 = new Game { NoPersist = true, ForcedObjective = Objective.Hack };
                g2._run = new Run(); g2._run.Start();
                g2.SetupMission(5);
                if (g2.Grid.W != 24 || g2.Grid.H != 15) fails.Add($"(E) with the curve off the staged 24x15 became {g2.Grid.W}x{g2.Grid.H}");
            }
            finally { BoardCurve = bc0; Cfg.SetBoard(w0, h0, t0); }
        }
        catch (Exception e) { fails.Add($"threw: {e.GetType().Name}: {e.Message}"); }
        finally { Run.MaxMissions = mm0; }

        return fails.Count == 0
            ? "PACETEST: PASS (a ten-mission run walks the tuned 1..6 depth curve as 1,2,2,3,3,4,4,5,5,6 and a six-mission "
              + "run maps to itself; every mission of the ten seats exactly the force its paced depth seats on the six, at "
              + "heat 0 everywhere and at heats 4/8 outside the m1-2 grace, with ELITE CADRE's one specialist on top in missions 5 to 8; the finale is mission 10 and mission 6 is an "
              + "ordinary fight; a six-mission save is refused and a ten-mission save round-trips; C2: missions 1-2 are "
              + "18x11 and 3-10 sit inside their type's range, deterministically, the seam builds that board with a fresh "
              + "Grid, and with the curve off a staged board is left alone) [" + detail + "]"
            : "PACETEST: FAIL (" + string.Join(" | ", fails.Distinct()) + ") [" + detail + "]";
    }
}
