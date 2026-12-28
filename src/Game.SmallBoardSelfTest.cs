using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_SMALLBOARDTEST: act 1's second mission (src/Game.SmallBoard.cs). Freeing the captive gives the squad away and wakes whoever it sees, an ESCORT is
    /// a RESCUE and the map says so, and the first wave of a DEFEND takes positions and has no turn. So is an EVAC. Red with SIGHTLINE_SMALLASSET=0, SIGHTLINE_SMALLEVAC=0 and with SIGHTLINE_FIRSTWAVE=0.
    public static string SmallBoardSelfTest()
    {
        var fails = new List<string>(); void Is(bool ok, string what) { if (!ok) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, small0 = SmallAsset, evac0 = SmallEvac, vis0 = Vision.Enabled; int first0 = FirstWave, woke = 0, waves = 0, moved = 0;
        Game Stage(Objective o, int seed)
        {
            Cfg.SetBoard(18, 11, Cfg.HomeTile); Util.Reseed(seed);
            var g = new Game { NoPersist = true, ForcedObjective = o }; g._run = new Run(); g._run.Start(); g._run.HeatLevel = 0; g._run.Mission = 2; g.SetupMission(2);
            g.Phase = Phase.PlayerTurn; g._anims.Clear(); return g;
        }
        try
        {
            BoardCurve = false; Vision.Enabled = false;
            foreach (bool on in new[] { true, false }) for (int seed = 0; seed < 12; seed++)
            {
                SmallAsset = on && small0; string at = $"{(on ? "on" : "off")} seed {seed}";
                var g = Stage(seed % 2 == 0 ? Objective.Rescue : Objective.Escort, 4000 + seed);
                if (seed % 2 == 1) { Is(g.Objective == (on ? Objective.Rescue : Objective.Escort), $"{at}: an ESCORT is played as {g.Objective}"); if (g.Objective != Objective.Rescue) continue; }
                Is(g.CaptiveLocked && g.Vip.X >= 6, $"{at}: the captive does not wait mid-board"); Is(g.AssetLoud == on, $"{at}: loud {g.AssetLoud}");
                var p = g.Players.First(u => !u.IsVip); var by = (from dx in new[] { -1, 0, 1 } from dy in new[] { -1, 0, 1 } where (dx, dy) != (0, 0) select (x: g.Vip.X + dx, y: g.Vip.Y + dy)).First(t => g.Grid.IsFloor(t.x, t.y) && !g.IsOccupiedByOther(t.x, t.y, p) && g.Grid.Near(t.x, t.y, g.Vip.X, g.Vip.Y, 1));
                (p.X, p.Y) = by; p.SyncPos(); var seen = g.Enemies.Where(e => g.ClosestSightedDist(e) >= 0).ToList();
                g.CheckPodActivation(); Is(!g.CaptiveLocked, $"{at}: nobody freed it"); Is(g.SquadConcealed == !on, $"{at}: hidden {g.SquadConcealed} after the cage opened"); Is(seen.All(e => e.Active == on), $"{at}: {seen.Count(e => e.Active)} of {seen.Count} in sight are awake");
                if (on) { woke += seen.Count; Is(g.BannerText == "CAPTIVE FREED" && g.BannerSub?.Contains("loud") == true, $"{at}: the banner says '{g.BannerText}', '{g.BannerSub}'"); }
            }
            SmallAsset = small0; Is(woke > 0, "vacuous: nobody was in sight of a captive");
            // the map names what will be played
            { var run = new Run(); run.Start(); BoardCurve = true; Is(PlaysAs(Objective.Escort, 2, run) == Objective.Rescue, $"the map calls an ESCORT of mission 2 {PlaysAs(Objective.Escort, 2, run)}"); 
              foreach (bool on in new[] { true, false }) { SmallEvac = on && evac0; var want = on ? Objective.Rescue : Objective.Evac; BoardCurve = true; var map = PlaysAs(Objective.Evac, 2, run); BoardCurve = false; var got = Stage(Objective.Evac, 1).Objective; Is(map == want && got == want, $"an EVAC of mission 2, {on}: the map says {map}, played is {got}"); }
              SmallEvac = evac0; }
            foreach (int first in new[] { first0, 0 }) for (int seed = 0; seed < 6; seed++) foreach (int turn in new[] { 3, 5 })
            {
                FirstWave = first; bool holds = turn == 3 && first > 0; string at = $"DEFEND first {first} seed {seed} turn {turn}";
                var g = Stage(Objective.Defend, 5000 + seed); g._turnCount = turn; g.SquadConcealed = false; g.MaybeWaveTelegraph(); int had = g.Enemies.Count; g.EndPlayerTurn();
                var wave = g.Enemies.Skip(had).ToList(); Is(wave.Count > 0 && wave.All(e => e.Active), $"{at}: {wave.Count} came, {wave.Count(e => e.Active)} awake");
                Is(wave.All(e => g._aiUnits.Contains(e) == !holds), $"{at}: {wave.Count(g._aiUnits.Contains)} of {wave.Count} have a turn"); Is(g.BannerSub == null || !holds, $"{at}: {g.BannerSub}");
                if (holds) { waves++; if (g._anims.OfType<MoveStepAnim>().Any(m => wave.Contains(m.Unit))) moved++; }
                Is(g.WaveRule.Contains("takes positions") == first > 0, $"{at}: '{g.WaveRule}'");
            }
            Is(first0 > 0 && waves > 0 && moved > 0, $"of {waves} first waves {moved} took positions");
        }
        finally { SmallAsset = small0; SmallEvac = evac0; FirstWave = first0; BoardCurve = curve0; Vision.Enabled = vis0; Cfg.SetBoard(w0, h0, t0); Util.Reseed(0); }
        return fails.Count == 0 ? $"SMALLBOARDTEST: PASS (freeing the captive woke {woke} hostiles in sight and none with the flag off; an ESCORT and an EVAC are a RESCUE; {moved} of {waves} first waves moved, none had a turn)" : "SMALLBOARDTEST: FAIL " + string.Join(" | ", fails.Take(12));
    }
}
