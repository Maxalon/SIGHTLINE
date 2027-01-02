using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_CALLCOMESTEST: "THE SLEEPERS ARE COMING" is true (src/Game.Rally.cs). The first pod is gone, the squad was heard and stands still: the others
    /// are in sight and within 12 tiles in ten turns. The same boards run without the rule, where one call in four was never answered. Red with SIGHTLINE_CALLCOMES=0.
    public static string CallComesSelfTest()
    {
        var fails = new List<string>(); void Is(bool ok, string what) { if (!ok) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, vis0 = Vision.Enabled, comes0 = CallComes, all0 = CallAll; int held0 = Mission.WayHeld;
        bool mid0 = MidComes, hunt0 = HuntLast; var hunted = new int[2]; var lost = new int[2]; var bosses = new int[2]; var hides = new int[2]; var stay = new int[2]; var rings = new int[2]; var called = new int[2]; int marks = 0, looked = 0;
        try
        {
            BoardCurve = true; Vision.Enabled = false; HuntLast = false; Mission.WayHeld = 0;     // a group that waits at the EVAC is not called (SIGHTLINE_WAYHELDTEST), and with two pods nobody else is left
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

            // ── the mid-boss never stays behind: awake at the call, shot down to half, it has lost the squad, and the squad goes elsewhere. SIGHTLINE_MIDCOMES=0 fails ──
            foreach (int on in new[] { 1, 0 }) for (int s = 0; s < 30; s++)
            {
                CallComes = comes0; MidComes = on == 1 && mid0; Util.Reseed(9300 + s); var g = StageBoard(5600 + s, 5 + s % 3, (s % 4) switch { 0 => Objective.Hack, 1 => Objective.Steal, 2 => Objective.Rescue, _ => Objective.Sabotage }, 6, true); if (Atlas.Tall) continue;
                var boss = g.Enemies.FirstOrDefault(MidBossIs); var other = g.Enemies.FirstOrDefault(e => e != boss && e.PodId != boss?.PodId && e.PodId >= 0 && e.Mobility > 0); if (boss == null || other == null || boss.Mobility == 0) continue;
                g.BriefLines = null; g.CachePresent = false; foreach (var e in g.Enemies) if (e != boss && e != other) { e.Alive = false; e.Hp = 0; } other.Alert = AlertLevel.Unaware; boss.Alert = AlertLevel.Alert; boss.Hp = boss.MaxHp / 2; boss.Stands = false;
                var man = g.Players.First(p => !p.IsVip); if (Util.TileDist(boss.X, boss.Y, man.X, man.Y) < 14) continue; g.SquadConcealed = false; g.Phase = Phase.PlayerTurn; g._loud = (man, man.X, man.Y, g._turnCount, -1, false); bool heard = false, came = false;
                for (int t = 0; t < 12 && !came; t++)
                {
                    foreach (var p in g.Players) p.Hp = p.MaxHp = 9000; other.Hp = other.MaxHp = 9000;
                    g.EndPlayerTurn(); for (int i = 0; i < 6000 && g.Phase != Phase.PlayerTurn; i++) g.Update(1f / 20f);
                    if (g.Phase != Phase.PlayerTurn) break; heard |= g._called.Count > 0; if (!heard) break;
                    came = g.Players.Any(p => Util.TileDist(boss.X, boss.Y, p.X, p.Y) <= 12 && g.Grid.HasLineOfSight(boss.X, boss.Y, p.X, p.Y));
                }
                if (heard) { bosses[on]++; if (!came) hides[on]++; }
            }
            // ── the last ones hunt: awake, wounded or not, and they have lost the squad; from the call on they are told where it is. Who waits at the EVAC asleep or stands in SHADOW is left out of it. SIGHTLINE_HUNTLAST=0 fails ──
            MidComes = mid0;
            foreach (int on in new[] { 1, 0 }) for (int s = 0; s < 30; s++)
            {
                HuntLast = on == 1 && hunt0; Util.Reseed(9400 + s); var g = StageBoard(5700 + s, 4 + s % 3, (s % 4) switch { 0 => Objective.Hack, 1 => Objective.Steal, 2 => Objective.Rescue, _ => Objective.Sabotage }); if (Atlas.Tall) continue;
                var man = g.Players.First(p => !p.IsVip); var e = g.Enemies.Where(q => q.PodId >= 0 && q.Mobility > 0 && !MidBossIs(q) && !g.HoldsTheExit(q) && Util.TileDist(q.X, q.Y, man.X, man.Y) >= 14).FirstOrDefault(); if (e == null) continue;
                g.BriefLines = null; g.CachePresent = false; foreach (var q in g.Enemies) if (q != e) { q.Alive = false; q.Hp = 0; } e.Alert = AlertLevel.Alert; if (s % 2 == 0) e.Hp = 1;
                g.SquadConcealed = false; g.Phase = Phase.PlayerTurn; g._loud = (man, man.X, man.Y, g._turnCount, -1, false); bool came = false;
                for (int t = 0; t < 10 && !came; t++)
                {
                    foreach (var p in g.Players) p.Hp = p.MaxHp = 9000;
                    g.EndPlayerTurn(); for (int i = 0; i < 6000 && g.Phase != Phase.PlayerTurn; i++) g.Update(1f / 20f);
                    if (g.Phase != Phase.PlayerTurn) break; came = g.Players.Any(p => Util.TileDist(e.X, e.Y, p.X, p.Y) <= 12 && g.Grid.HasLineOfSight(e.X, e.Y, p.X, p.Y));
                    if (t == 0 && on == 1 && !came && g.BannerSub?.StartsWith("few are left") != true) Is(false, $"hunt {s}: the banner does not say why: '{g.BannerSub}'");
                    if (t == 0 && on == 1 && !came && (g.RallyHud == null || !g.BannerText.Contains("LAST ONES ARE COMING"))) Is(false, $"hunt {s}: the banner says '{g.BannerText}', the top bar '{g.RallyHud?.say}'");
                    if (t > 0 && g.Suspicions().Any(q => !q.noise)) rings[on]++;       // "they will search here", where nobody will
                }
                hunted[on]++; if (!came) lost[on]++;
            }
            HuntLast = false; Is(rings[0] > 0 && rings[1] == 0, $"the ring THEY WILL SEARCH HERE stands on {rings[1]} turns though they are told where the squad is, {rings[0]} without the rule");
            Is(hunted[0] >= 12 && lost[0] >= 4, $"vacuous: without the rule {lost[0]} of {hunted[0]} stay away"); Is(lost[1] * 4 <= lost[0], $"the last one hunts: {lost[1]} of {hunted[1]} are not there in ten turns, {lost[0]} of {hunted[0]} without the rule");
            Is(bosses[0] >= 6 && hides[0] >= 2, $"vacuous: without the rule {hides[0]} of {bosses[0]} mid-bosses stay behind"); Is(hides[1] * 3 <= hides[0], $"{hides[1]} of {bosses[1]} mid-bosses awake at the call never come, {hides[0]} of {bosses[0]} without the rule");

            // ── SIGHTLINE_CALLALL=1, the call holds: the squad has left the place they were told of. They find it empty and go on looking, and where they look does not depend on where the squad is ──
            CallComes = comes0; CallAll = true; var ways = new string[2]; int slept = 0, boards = 0;
            foreach (var o in new[] { Objective.Hack, Objective.Steal, Objective.Rescue, Objective.Sabotage }) for (int s = 0; s < 4; s++)
            {
                bool ok = true;
                for (int k = 0; k < 2 && ok; k++)
                {
                    Util.Reseed(9000 + s); var g = StageBoard(5300 + s, 5, o); if (Atlas.Tall) { ok = false; break; }
                    g.BriefLines = null; g.CachePresent = false; var them = g.Enemies.Where(e => e.PodId >= 0 && e.Mobility > 0).GroupBy(e => e.PodId).First().ToList(); foreach (var e in g.Enemies) if (!them.Contains(e)) { e.Alive = false; e.Hp = 0; } else e.Alert = AlertLevel.Unaware;
                    var men = g.Players.Where(p => !p.IsVip).ToList(); var man = men[0]; g.SquadConcealed = false; g.Phase = Phase.PlayerTurn; g._loud = (man, man.X, man.Y, g._turnCount, -1, false); g._called.AddRange(g.CallSays(g._turnCount)); ok = g._called.Count > 0; if (!ok) break;
                    // the squad is gone, to one of two corners; they walk as fast as they plan, until they see it
                    var far = Enumerable.Range(0, g.Grid.W * g.Grid.H).Select(i => (x: i % g.Grid.W, y: i / g.Grid.W)).Where(t => g.Grid.IsFloor(t.x, t.y)).OrderByDescending(t => (k == 0 ? t.y : -t.y) * 100 + t.x).Take(men.Count).ToList();
                    for (int i = 0; i < men.Count; i++) { (men[i].X, men[i].Y) = far[i]; men[i].SyncPos(); }
                    g.NoteGarrison(); g.Rally(); ways[k] = "";
                    for (int t = 0; t < 7; t++) { g._turnCount++; foreach (var p in men) p.Shadowed = 99; g.EnemyThink(); if (them.All(e => !e.Active) || g._minds[them[0].PodId].Contact) break; var at = g.WithKnown(them[0], () => { var p = g.Players.Last(q => !q.IsVip); return (p.X, p.Y); }); ways[k] += $"{at} "; foreach (var e in them) { (e.X, e.Y) = at; e.SyncPos(); } }
                    if (them.All(e => !e.Active)) slept++;
                }
                if (ok) { boards++; int n = Math.Min(ways[0].Length, ways[1].Length); Is(n > 0 && ways[0][..n] == ways[1][..n], $"{o} {s}: where they look depends on where the squad stands: {ways[0]}/ {ways[1]}"); }
            }
            // a wounded one that remembers a soldier and sees nobody comes as well
            int hid = 0, hurt = 0;
            for (int s = 0; s < 24; s++)
            {
                Util.Reseed(9100 + s); var g = StageBoard(5400 + s, 5, Objective.Steal); if (Atlas.Tall) continue; g.BriefLines = null; g.Phase = Phase.PlayerTurn; g.SquadConcealed = false; g._callOut = true;
                var e = g.Enemies.FirstOrDefault(q => q.PodId >= 0 && q.Mobility > 0 && q.Cls is "GRUNT" or "BRUISER" or "SHIELD" or "SCOUT" or "HUNTER"); if (e == null) continue; foreach (var q in g.Enemies) if (q != e) { q.Alive = false; q.Hp = 0; }
                e.Alert = AlertLevel.Alert; e.Hp = 1; e.MaxHp = 12; var man = g.Players.First(p => !p.IsVip); g.Learn(e.PodId, man, man.X, man.Y); int d0 = Ai.WayTo(g, man.X, man.Y)[e.X, e.Y]; if (d0 < 24) continue; e.BeginTurn(); var plan = g.PlanKnown(e); hurt++;
                var to = plan.Path.Count > 0 ? plan.Path[^1] : (x: e.X, y: e.Y); if (Ai.WayTo(g, man.X, man.Y)[to.x, to.y] >= d0 - 4) hid++;
            }
            Is(hurt > 5 && hid == 0, $"{hid} of {hurt} wounded ones hide from a memory");
            Is(boards > 6, $"vacuous: {boards} boards"); Is(slept == 0, $"called, and asleep again in seven turns on {slept} of {2 * boards} boards"); looked = boards;
        }
        finally { CallComes = comes0; CallAll = all0; MidComes = mid0; HuntLast = hunt0; Mission.WayHeld = held0; BoardCurve = curve0; Vision.Enabled = vis0; Cfg.SetBoard(w0, h0, t0); }
        return fails.Count == 0 ? $"CALLCOMESTEST: PASS ({called[1]} calls, {stay[1]} never answered; {stay[0]} of {called[0]} without the rule; {looked} boards where they go on looking; mid-bosses that stay behind {hides[0]} of {bosses[0]} > {hides[1]} of {bosses[1]}; last ones that do not {lost[0]} of {hunted[0]} > {lost[1]} of {hunted[1]})" : "CALLCOMESTEST: FAIL (" + string.Join("; ", fails) + ")";
    }
}
