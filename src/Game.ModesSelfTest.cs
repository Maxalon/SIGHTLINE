using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_TARGETPOSTTEST: the target of a DECAPITATE and its group keep to their post (src/Game.TargetPost.cs): woken, shot at and searched for, in eight turns. Red with SIGHTLINE_TARGETSTAYS=0.
    public static string TargetPostSelfTest()
    {
        var fails = new List<string>(); void Is(bool ok, string what) { if (!ok && fails.Count < 12) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile, stays0 = TargetStays; bool curve0 = BoardCurve, vis0 = Vision.Enabled; int boards = 0; var gone = new int[2]; var runs = new int[2];
        int Off(Game g, Unit e) => Util.ChebyDist(e.X, e.Y, g._posts[e].x, g._posts[e].y);
        try
        {
            BoardCurve = true; Vision.Enabled = false;
            for (int m = 2; m <= Run.MaxMissions; m++) for (int s = 0; s < 6; s++)
            {
                TargetStays = 0; var old = StageBoard(7700 + s * 20 + m, m, Objective.Decapitate); var was = old.Enemies.Select(e => (e.X, e.Y, e.PodId, e.Cls, e.MaxHp)).ToList(); Is(!old.TargetPosted, $"m{m} seed {s}: posted with the rule off");
                TargetStays = stays0; var g = StageBoard(7700 + s * 20 + m, m, Objective.Decapitate); string at = $"m{m} seed {s}"; bool here = m < Run.MaxMissions && BigBoard && !Atlas.Tall;
                Is(was.SequenceEqual(g.Enemies.Select(e => (e.X, e.Y, e.PodId, e.Cls, e.MaxHp))), $"{at}: the board is another one"); Is(g.TargetPosted == here, $"{at}: posted {g.TargetPosted}"); if (!here) continue; boards++; Is(Mission.AppliedDeploy != Mission.DeployEnvelop, $"{at}: the squad lands in the middle");
                var group = g.Enemies.Where(g.KeepsPost).ToList(); Is(group.Contains(g.Hvt) && group.All(e => e == g.Hvt || !TargetAlone && e.PodId == g.Hvt.PodId), $"{at}: who stays");
                g.BeginBriefing(m); Is(g.BriefLines != null && g.BriefLines.Any(l => l.Contains(TargetStaysSays)), $"{at}: the briefing does not say it"); Is(g.ZoneRule?.Contains(TargetStaysSays) != false, $"{at}: the objective's card: {g.ZoneRule}");
                Is(!g.Sleepers.Any(g.KeepsPost), $"{at}: the call fetches them"); g.Phase = Phase.PlayerTurn; g._called.Add((g.Players[0], 1, 1)); g._rallied = true; g.SayRally(); Is(g.BannerText.Contains(TargetAlone ? "BUT THE TARGET" : "BUT THE TARGET'S GROUP"), $"{at}: the call says {g.BannerText}"); g._called.Clear();
            }
            foreach (int on in new[] { 1, 0 }) for (int s = 0; s < 14; s++)
            {
                TargetStays = on == 1 ? stays0 : 0; Util.Reseed(8100 + s); var g = StageBoard(7900 + s, 5 + s % 4, Objective.Decapitate); if (Atlas.Tall) continue; string at = $"fight seed {s}";
                g.BriefLines = null; g.CachePresent = false; foreach (var e in g.Enemies) if (e.PodId != g.Hvt.PodId) { e.Alive = false; e.Hp = 0; } var group = g.Enemies.Where(e => e.Alive).ToList(); foreach (var e in group) g._posts[e] = (e.X, e.Y);
                g.SquadConcealed = false; g.Phase = Phase.PlayerTurn; var man = g.Players.First(p => !p.IsVip); g._loud = (man, man.X, man.Y, g._turnCount, g.Hvt.PodId, false); g.ActivatePod(g.Hvt.PodId); int far = 0;
                for (int t = 0; t < 8; t++)
                {
                    foreach (var p in g.Players) p.Hp = p.MaxHp = 9000; if (t % 2 == 0) foreach (var e in group) g.Learn(e.PodId, man, man.X, man.Y);      // it knows where they are
                    for (int i = 0; i < 6000 && g._anims.Count > 0; i++) g.Update(1f / 20f); g.EndPlayerTurn(); for (int i = 0; i < 6000 && g.Phase != Phase.PlayerTurn; i++) g.Update(1f / 20f); if (g.Phase != Phase.PlayerTurn) break;
                    if (group.Any(e => !e.Alive || e.Routed > 0)) break;        // a vent has killed one, and the rest flee
                    far = Math.Max(far, Off(g, g.Hvt));
                    if (on == 1) { Is(Off(g, g.Hvt) <= stays0, $"{at} turn {t}: the target is {Off(g, g.Hvt)} tiles from its post ({g.Hvt.Cls} {g.Hvt.X},{g.Hvt.Y} post {g._posts[g.Hvt]} routed {g.Hvt.Routed} up {group.Count(e => e.Alive)} of {group.Count} hp {g.Hvt.Hp})"); Is(TargetAlone || group.All(e => Off(g, e) <= stays0 + GuardsStray), $"{at} turn {t}: a guard has left"); }
                }
                runs[on]++; if (far > stays0 + 2) gone[on]++;
            }
            {   // pushed out of its ring it may come back, and only that way; whoever flees flees
                TargetStays = stays0; var g = Enumerable.Range(0, 20).Select(k => StageBoard(7901 + k, 6, Objective.Decapitate)).First(q => q.Hvt.X < q.Grid.W); var h = g.Hvt; var (px, py) = g._posts[h]; int d = Atlas.X(px) >= g.Grid.W / 2 ? -1 : 1; h.X = px + 8 * d; Is(g.InPost(h, px + 7 * d, py) && !g.InPost(h, px + 8 * d, py) && !g.InPost(h, px + 9 * d, py) && g.InPost(h, px, py), "the way back");
            }
            Is(boards > 20, $"vacuous: {boards} boards"); Is(runs[0] > 5 && gone[0] * 2 > runs[0], $"without the rule it leaves its post in {gone[0]} of {runs[0]}: nothing is shown");
        }
        finally { TargetStays = stays0; BoardCurve = curve0; Vision.Enabled = vis0; Cfg.SetBoard(w0, h0, t0); Util.Reseed(0); }
        return fails.Count == 0 ? $"TARGETPOSTTEST: PASS ({boards} boards; the target leaves its post in {gone[1]} of {runs[1]} fights, {gone[0]} of {runs[0]} without the rule)" : "TARGETPOSTTEST: FAIL (" + string.Join("; ", fails) + ")";
    }

    /// SIGHTLINE_WAVEEDGETEST: every second wave of a DEFEND lands on another edge, the one that was said, a turn before and in its own turn (src/Game.WaveEdge.cs). Red with SIGHTLINE_WAVEEDGE=0.
    public static string WaveEdgeSelfTest()
    {
        var fails = new List<string>(); void Is(bool ok, string what) { if (!ok && fails.Count < 12) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, vis0 = Vision.Enabled, edge0 = WaveEdge; var came = new SortedDictionary<string, int>();
        try
        {
            BoardCurve = true; Vision.Enabled = false;
            foreach (bool on in new[] { true, false }) foreach (int m in new[] { 2, 5, 8 }) for (int s = 0; s < 8; s++)
            {
                WaveEdge = on && edge0; string side = null;
                foreach (int turn in new[] { 3, 5, 7, 9 })
                {
                    var g = StageBoard(8300 + s * 10 + m, m, Objective.Defend); if (!g.DefendWaveTurn(turn)) continue; string at = $"{(on ? "" : "off ")}m{m} seed {s} turn {turn}"; g._run.MapSeed = 5000 + s;
                    g.Phase = Phase.PlayerTurn; g.SquadConcealed = false; g._turnCount = turn - 1; string before = g.WaveHud?.say ?? ""; g._turnCount = turn; g.MaybeWaveTelegraph();
                    string said = g.BannerText.Replace("WAVE INBOUND - ", "").Replace(" EDGE", ""); bool second = (turn - 1) / 2 % 2 == 0;
                    Is(on && edge0 ? before.EndsWith($", {said} EDGE") : !before.Contains(","), $"{at}: the turn before it says '{before}', then {said}"); Is(!on || second == (said != "EAST"), $"{at}: from the {said}"); if (on && g.LastHoldRound == false) Is(g.WaveHud?.say.EndsWith($", {said} EDGE") == true, $"{at}: the top bar of its own turn says '{g.WaveHud?.say}'"); if (!on) Is(said == "EAST", $"{at}: from the {said}");
                    if (on && second) { Is(said is "NORTH" or "SOUTH" && (side ??= said) == said, $"{at}: {said}, before it was {side}"); Is(g.WaveRule.Contains(said.ToLowerInvariant()), $"{at}: the rule says '{g.WaveRule}'"); }
                    bool On(int x, int y, int deep) => said switch { "NORTH" => y <= deep, "SOUTH" => y >= g.Grid.H - 1 - deep, _ => x >= g.Grid.W - 1 - deep };
                    Is(g.WhenceRim.Count > 3 && g.WhenceRim.All(t => On(t.x, t.y, 0)), $"{at}: the marks are on another edge"); int had = g.Enemies.Count; g.SpawnDefendWave(); var wave = g.Enemies.Skip(had).ToList();
                    Is(wave.Count == 1 + Mission.DepthFor(m) / 2, $"{at}: {wave.Count} came"); foreach (var e in wave) { Is(On(e.X, e.Y, 1), $"{at}: {e.Cls} lands at {e.X},{e.Y}"); if (second && on) Is(g.Players.Where(p => !p.IsVip).Min(p => Util.ChebyDist(p.X, p.Y, e.X, e.Y)) >= WaveClear - 1, $"{at}: {e.Cls} lands beside a soldier"); }
                    came[said] = came.GetValueOrDefault(said) + 1;
                }
            }
            Is(came.Count == 3, $"edges seen: {string.Join(", ", came.Keys)}");
        }
        finally { WaveEdge = edge0; BoardCurve = curve0; Vision.Enabled = vis0; Cfg.SetBoard(w0, h0, t0); Util.Reseed(0); }
        return fails.Count == 0 ? $"WAVEEDGETEST: PASS ({string.Join(", ", came.Select(k => $"{k.Key} {k.Value}"))})" : "WAVEEDGETEST: FAIL (" + string.Join("; ", fails) + ")";
    }
}
