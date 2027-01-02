using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_LANDINGTEST: nobody is shut in where the squad lands nor sent far round, at most three pieces of cover are missing for it, and nothing else on the board is different. Red with SIGHTLINE_LANDING=0.
    /// SIGHTLINE_LANDSEEDS=<n>: more boards.
    public static string LandingSelfTest()
    {
        if (!int.TryParse(Environment.GetEnvironmentVariable("SIGHTLINE_LANDSEEDS"), out int n)) n = 16;
        var (w0, h0, t0, c0, o0) = (Cfg.GridW, Cfg.GridH, Cfg.Tile, BoardCurve, OpenLandings); var bad = new List<string>(); int boards = 0, touched = 0, pieces = 0; var far = new int[2]; var all = new int[2]; var worst = new int[2];
        try
        {
            BoardCurve = true;
            for (int seed = 0; seed < n; seed++) for (int m = 3; m <= 9; m++)
            {
                var obj = new[] { Objective.Hack, Objective.Steal, Objective.Rescue, Objective.Sabotage, Objective.Eliminate }[(seed + m) % 5]; var tiles = new TileType[2][,]; string[] who = new string[2]; int gone = 0;
                for (int k = 0; k < 2; k++)
                {
                    OpenLandings = k == 1 && o0; var g = StageBoard(seed, m, obj); if (Atlas.Tall) break; tiles[k] = g.Grid.Tiles; if (k == 1) gone = LandingOpened;
                    who[k] = string.Join(" ", g.Players.Concat(g.Enemies).Select(u => $"{u.Cls}{u.X},{u.Y},{u.Hp}")) + Util.Rng.Next();
                    var w = g.LandingWays().Select(q => (q.real - q.open) / 2).DefaultIfEmpty(0).ToList(); if (w.Max() >= 10) far[k]++; if (w.Min() >= 6) all[k]++; worst[k] = Math.Max(worst[k], w.Max());
                }
                if (tiles[1] == null) continue; boards++; if (gone > 0) touched++; pieces += gone; int other = 0;
                for (int x = 0; x < tiles[0].GetLength(0); x++) for (int y = 0; y < tiles[0].GetLength(1); y++) if (tiles[0][x, y] != tiles[1][x, y]) { other++; if (tiles[1][x, y] != TileType.Floor) bad.Add($"seed {seed} m{m}: new cover at {x},{y}"); }
                if (other != gone || gone > LandingPieces) bad.Add($"seed {seed} m{m}: {gone} pieces left out, {other} tiles differ"); if (who[0] != who[1]) bad.Add($"seed {seed} m{m}: somebody stands elsewhere, or a die was drawn");
            }
            if (far[0] < boards / 20) bad.Add($"without the rule only {far[0]} of {boards} boards send somebody ten tiles round: the test shows nothing");
            if (all[1] > 0) bad.Add($"{all[1]} boards where the whole squad goes six tiles round"); if (far[1] * 5 > far[0]) bad.Add($"ten tiles round for somebody on {far[1]} boards, {far[0]} without the rule");
        }
        finally { (BoardCurve, OpenLandings) = (c0, o0); Cfg.SetBoard(w0, h0, t0); }
        string sum = $"{boards} boards: ten tiles round or shut in for somebody {far[0]} > {far[1]}, six for everybody {all[0]} > {all[1]}, worst {worst[0]} > {worst[1]}; {touched} boards with cover left out, {pieces} pieces";
        return bad.Count == 0 ? $"LANDINGTEST: PASS ({sum})" : $"LANDINGTEST: FAIL ({string.Join("; ", bad.Take(6))}; {sum})";
    }
}
