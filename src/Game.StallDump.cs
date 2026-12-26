using System;
using System.Linq;
using System.Text;

namespace Sightline;

// WHY DID NOTHING HAPPEN. SIGHTLINE_STALLDUMP=n prints the board at the start of the last n turns before the autopilot's
// mission cap, on any headless campaign (SIGHTLINE_AUTOPLAY, SIGHTLINE_BALANCE, SIGHTLINE_REPLAY). Reads only.
//   A-J soldiers (lower case = down), V the asset, e hostiles, z dormant hostiles, x the evac zone, # high cover, = low cover, o barrel.
public partial class Game
{
    public static int StallDump;
    readonly System.Collections.Generic.Dictionary<Unit, string> _stallDid = new();   // the last branch each hostile took

    void DumpStall()
    {
        if (StallDump <= 0 || _turnCount <= AutoMaxTurns - StallDump) return;
        var s = new StringBuilder();
        s.AppendLine($"STALLDUMP slot {Stats.Slot} m {_run?.Mission} {Objective} turn {_turnCount} board {Grid.W}x{Grid.H} concealed {SquadConcealed} caged {CaptiveLocked} evacopen {EvacOpen} aboard {Aboard.Count} carrier {(Carrier == null ? "-" : Players.IndexOf(Carrier).ToString())}");
        if (HoldLive) s.AppendLine($"  hold {HoldNow()} held {HeldRounds} ground {GroundLeft} seat {MainSite.Seat}");
        for (int i = 0; i < Players.Count; i++)
        {
            var p = Players[i];
            s.AppendLine($"  {(char)('A' + i)} {p.Name} {p.Cls} ({p.X},{p.Y}) L{Grid.LevelAt(p.X, p.Y)} hp {p.Hp}/{p.MaxHp} act {p.ActionsLeft} mob {p.MoveBudget} ammo {p.Ammo} alive {p.Alive} down {p.Downed}{(p.Stabilized ? " stable" : "")} timer {p.DownedTurns} carriedby {(p.CarriedBy == null ? "-" : Players.IndexOf(p.CarriedBy).ToString())} st {string.Join("+", p.Statuses.Select(t => t.Kind))}{(EvacZone.Contains((p.X, p.Y)) ? " INZONE" : "")}{(HoldLive && InHold(p.X, p.Y) ? " INHOLD" : "")}");
        }
        foreach (var e in Enemies.Where(e => e.Alive))
            s.AppendLine($"  e {e.Cls} ({e.X},{e.Y}) L{Grid.LevelAt(e.X, e.Y)} hp {e.Hp}/{e.MaxHp} active {e.Active} shown {Vision.Shows(e)} dist {Players.Where(p => p.Alive).Select(p => Util.ChebyDist(p.X, p.Y, e.X, e.Y)).DefaultIfEmpty(99).Min()} ammo {e.Ammo}{(e.OnOverwatch ? " WATCH" : "")}{(e.Hunkered ? " HUNKER" : "")} {e.Answer} pod {e.PodId} st {string.Join("+", e.Statuses.Select(t => t.Kind))} {(HoldLive && InHold(e.X, e.Y) ? "INHOLD " : "")}knows {(_minds.TryGetValue(e.PodId, out var mind) ? $"{string.Join("", mind.InSight.Select(q => (char)('A' + Players.IndexOf(q))))}/{string.Join("", mind.Seen.Keys.Select(q => (char)('A' + Players.IndexOf(q))))}" : "-")}{(mind != null ? $" goal {mind.Goal?.ToString() ?? "-"} last {mind.LastKnown?.ToString() ?? "-"} searched {mind.Searched}" : "")} did {(_stallDid.TryGetValue(e, out var did) ? did : "-")}");
        for (int y = 0; y < Grid.H; y++)
        {
            s.Append("  ");
            for (int x = 0; x < Grid.AW; x++)
            {
                int i = Players.FindIndex(p => p.Alive && p.X == x && p.Y == y); var e = Enemies.Find(q => q.Alive && q.X == x && q.Y == y);
                s.Append(!Grid.InBounds(x, y) ? ' ' : i >= 0 ? Players[i].IsVip ? 'V' : (char)((Players[i].Downed ? 'a' : 'A') + i) : e != null ? e.Active ? 'e' : 'z'
                    : EvacZone.Contains((x, y)) ? 'x' : Grid.Barrel[x, y] ? 'o' : Grid.At(x, y) == TileType.HighCover ? '#' : Grid.At(x, y) == TileType.LowCover ? '=' : !Grid.IsFloor(x, y) ? '~' : Grid.LevelAt(x, y) is > 0 and var l ? (char)('0' + l) : '.');
                if (Grid.AnyEdges) s.Append(Grid.EdgeStopsMove(x, y, x + 1, y) ? '|' : ' ');
            }
            s.AppendLine();
            if (!Grid.AnyEdges) continue;
            s.Append("  "); for (int x = 0; x < Grid.AW; x++) s.Append(Grid.InBounds(x, y) && Grid.InBounds(x, y + 1) && Grid.EdgeStopsMove(x, y, x, y + 1) ? "- " : "  ");
            s.AppendLine();
        }
        Console.Write(s);
    }
}
