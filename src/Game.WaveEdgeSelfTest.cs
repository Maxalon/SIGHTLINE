using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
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
