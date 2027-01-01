using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// A DEFEND HAS TWO EDGES. Every wave landed on the east edge, so a squad that had found the place that looks over it shot each one as it set foot on the board.
// Now every second wave comes over another edge, north or south, the same one for the whole mission. Same hostiles, same turns. Said in the briefing, on the top bar for the
// whole turn before the one it lands on, and with the marks on the edge in that turn. They land no nearer than WaveClear tiles to a soldier while that edge has such a place.
// SIGHTLINE_WAVEEDGE=0: all from the east.
public partial class Game
{
    public static bool WaveEdge = true;
    const int WaveClear = 6;

    /// The edge the wave of this turn lands on: 0 east, 2 north, 3 south (the numbers of SpawnReinforcements).
    int WaveRim(int turn) => !WaveEdge || _run == null || Objective != Objective.Defend || turn < 5 || (turn - 1) / 2 % 2 == 1 ? 0 : 2 + (int)(Util.Hash3(_run.MapSeed, _run.Mission, 0x0ED6E) & 1);
    string EdgesSay => WaveRim(5) is > 0 and var r ? $"east and the {RimName(r).ToLowerInvariant()} edge in turn," : "east edge";
    static string RimName(int rim) => rim switch { 1 => "WEST", 2 => "NORTH", 3 => "SOUTH", _ => "EAST" };
    bool OnRim(int rim, int x, int y) => rim switch { 1 => x == 0, 2 => y == 0, 3 => y == Grid.H - 1, _ => x == Grid.W - 1 };
    /// Where along the edge they set foot: away from the squad, where somebody looks if there is such a place (a wave nobody sees has no shot either), in an order the dice have settled.
    List<int> ClearOfSquad(List<int> lane, int rim)
    {
        int Off(int t) => Players.Where(p => p.Alive && !p.IsVip).Select(p => rim is 2 or 3 ? Util.ChebyDist(p.X, p.Y, t, rim == 2 ? 0 : Grid.H - 1) : 99).DefaultIfEmpty(99).Min();
        bool Seen(int t) => SquadSeesTile(t, rim == 2 ? 1 : Grid.H - 2);
        return lane.OrderByDescending(t => Math.Min(WaveClear, Off(t))).ThenBy(t => Seen(t) ? 0 : 1).ToList();
    }
}
