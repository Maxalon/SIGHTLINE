using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_CALLCOMESTEST: "WHOEVER IS LEFT IS COMING" is true (src/Game.Rally.cs). The first pod is gone, the squad was heard and stands still: the others
    /// are in sight and within 12 tiles in ten turns. The same boards run without the rule, where one call in four was never answered. Red with SIGHTLINE_CALLCOMES=0.
    public static string CallComesSelfTest()
    {
        var fails = new List<string>(); void Is(bool ok, string what) { if (!ok) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, vis0 = Vision.Enabled, comes0 = CallComes; int held0 = Mission.WayHeld;
        var stay = new int[2]; var called = new int[2]; int marks = 0;
        try
        {
            BoardCurve = true; Vision.Enabled = false; Mission.WayHeld = 0;     // a group that waits at the EVAC is not called (SIGHTLINE_WAYHELDTEST), and with two pods nobody else is left
            foreach (int on in new[] { 1, 0 }) foreach (var o in new[] { Objective.Hack, Objective.Steal, Objective.Rescue, Objective.Sabotage }) for (int m = 4; m <= 6; m++) for (int s = 0; s < 8; s++)
            {
                CallComes = on == 1 && comes0; Util.Reseed(9000 + s * 10 + m); var g = StageBoard(5200 + s * 10 + m, m, o); if (Atlas.Tall) continue;
                g.BriefLines = null; g.CachePresent = false; var man = g.Players.First(p => !p.IsVip);
                var pods = g.Enemies.Where(e => e.PodId >= 0).GroupBy(e => e.PodId).OrderBy(q => q.Min(e => Util.TileDist(e.X, e.Y, man.X, man.Y))).ToList(); if (pods.Count < 2) continue;
                foreach (var e in pods[0]) { e.Alive = false; e.Hp = 0; } foreach (var e in g.Enemies) if (e.Alive) e.Alert = AlertLevel.Unaware;
                g.SquadConcealed = false; g.Phase = Phase.PlayerTurn; g._loud = (man, man.X, man.Y, g._turnCount, -1, false);
                var them = g.Enemies.Where(e => e.Alive && e.Mobility > 0).ToList(); if (them.Count == 0) continue; bool heard = false, came = false;
                for (int t = 0; t < 10 && !came; t++)
                {
                    foreach (var p in g.Players) p.Hp = p.MaxHp = 9000;
                    g.EndPlayerTurn(); for (int i = 0; i < 6000 && g.Phase != Phase.PlayerTurn; i++) g.Update(1f / 20f);
                    if (g.Phase != Phase.PlayerTurn) break; heard |= g._called.Count > 0; if (!heard) break;
                    if (on == 1 && g._summoned.Any(k => g._minds.TryGetValue(k, out var q) && q.Contact)) marks++;
                    came = them.Any(e => g.Players.Any(p => g.Grid.HasLineOfSight(e.X, e.Y, p.X, p.Y) && Util.TileDist(e.X, e.Y, p.X, p.Y) <= 12));
                }
                if (heard) { called[on]++; if (!came) stay[on]++; }
            }
            Is(called[1] > 40 && called[0] > 40, $"vacuous: {called[1]} and {called[0]} calls"); Is(stay[0] > 5, $"the old rule leaves only {stay[0]} behind: nothing is shown");
            Is(stay[1] * 3 <= stay[0], $"called and never there: {stay[1]} of {called[1]}, and {stay[0]} of {called[0]} without the rule"); Is(marks == 0, $"{marks} turns a pod in contact was still walking to the call");
        }
        finally { CallComes = comes0; Mission.WayHeld = held0; BoardCurve = curve0; Vision.Enabled = vis0; Cfg.SetBoard(w0, h0, t0); }
        return fails.Count == 0 ? $"CALLCOMESTEST: PASS ({called[1]} calls, {stay[1]} never answered; {stay[0]} of {called[0]} without the rule)" : "CALLCOMESTEST: FAIL (" + string.Join("; ", fails) + ")";
    }
}
