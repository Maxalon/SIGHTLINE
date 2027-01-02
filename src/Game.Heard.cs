using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// HEARD ON THE WAY IN. On a big board a squad landed, saw nobody, and walked: the first turns held no question until somebody was met. Now it
// has heard one group from the air, and the board shows a circle it stood somewhere inside, how many they are, and whether they walk.
//
// What the sign knows and does not say, so that it stays a rumour and not a scan:
//   * the circle is HeardWide tiles to every side and never centred on them: where in it they stand is anybody's guess, by a hash of the board, no dice;
//   * it says where they WERE. They walk on, the circle does not, and from the second turn it says how old it is;
//   * it is one group, a patrol before those who hold a place (that somebody is at the task can be guessed), the nearest first, and the briefing says that there may be others. Nobody is told of who lives from not being expected: answer pods, a boss or
//     mid-boss, the target and its guard, whoever waits to come to a fight, whoever holds the EVAC (the briefing has those). Nothing is told where nobody is left to tell of;
//   * nothing if a hostile is in sight at the landing, or a SCOUT FLIGHT was paid for: it gives every hostile, to the tile, with its kind.
// It goes as soon as one of them is seen, and after HeardFor turns. This is the one sign about a hostile that does not ask Vision.Shows: it is said on purpose, once, of the landing.
// Big boards of the campaign, not in a tower: there the first group is in the lobby in front of the squad. Presentation only: no rule and no bot reads it.
// SIGHTLINE_HEARD=0: nobody is heard. Test: SIGHTLINE_HEARDTEST. Picture: the sign is drawn in src/View3D.Heard.cs.
public partial class Game
{
    public static bool RumourOn = true;
    public const int HeardWide = 6, HeardFor = 3;

    int _heardPod = -1, _heardMen, _heardX, _heardY; bool _heardWalks, _heardOut;

    void Listen(bool scouted)
    {
        _heardPod = -1; _heardMen = _heardX = _heardY = 0; _heardWalks = _heardOut = false;
        if (!RumourOn || scouted || !Vision.Enabled || !BigBoard || Atlas.Tall || Mode != GameMode.Campaign || Enemies.Any(e => e.Alive && SquadSeesTile(e.X, e.Y))) return;
        bool Secret(Unit e) => e.Answer != AnswerKind.None || Bosses.Is(e) || e == Hvt || e.Alert != AlertLevel.Unaware;
        bool Walks(int pod) => Job(pod) == Mission.PodRole.Patrol;
        float Way(IEnumerable<Unit> pod) => pod.Min(e => Players.Where(p => p.Alive && !p.IsVip).Select(p => Util.TileDist(p.X, p.Y, e.X, e.Y)).DefaultIfEmpty(999f).Min());
        foreach (var pod in Enemies.Where(e => e.Alive && e.PodId >= 0).GroupBy(e => e.PodId).OrderBy(p => Walks(p.Key) ? 0 : 1).ThenBy(Way).ThenBy(p => p.Key))
        {
            if (pod.Any(Secret) || Job(pod.Key) == Mission.PodRole.Reaction || HoldsTheExit(pod.First())) continue;
            float cx = pod.Average(e => (float)Atlas.X(e.X)), cy = pod.Average(e => (float)e.Y);
            bool Holds(int x, int y) => pod.All(e => Util.TileDist(x, y, Atlas.X(e.X), e.Y) <= HeardWide - 0.5f);
            var may = new List<(int x, int y)>();
            for (int x = 1; x < Grid.W - 1; x++) for (int y = 1; y < Grid.H - 1; y++) if (Holds(x, y)) may.Add((x, y));
            if (may.Count < 12) continue;              // too far apart for the circle: it would point at them
            uint h = Util.Hash3((int)(cx * 16f), (int)(cy * 16f), _run.MapSeed * 31 + _run.Mission);
            (_heardX, _heardY) = may[(int)(h % (uint)may.Count)];
            _heardPod = pod.Key; _heardMen = pod.Count(); _heardWalks = Walks(pod.Key); return;
        }
    }

    /// The circle, while it stands.
    public (int x, int y, int ago)? Heard => _heardPod >= 0 && !_heardOut && _turnCount <= HeardFor ? (_heardX, _heardY, _turnCount - 1) : null;
    /// One of them was seen: what was heard is known now, and does not come back when they walk out of sight.
    public void HeardSeen() { if (_heardPod >= 0 && !_heardOut && Enemies.Any(e => e.PodId == _heardPod && Vision.Shows(e))) _heardOut = true; }

    /// As the turn begins in which the circle is gone, unseen to the last: it went from the board without a word.
    void HeardFades() { if (_heardPod >= 0 && !_heardOut && _turnCount == HeardFor + 1) Stats.Log(_turnCount, (int)Team.Enemy, $"The {HeardWho.ToLowerInvariant()} heard on the way in was never seen: the circle is too old to go by"); }

    public string HeardWho => _heardMen == 1 ? _heardWalks ? "LONE PATROL" : "LONE HOSTILE" : $"{(_heardWalks ? "PATROL" : "GROUP")} OF {_heardMen}";
    public string HeardWhen => Heard is { ago: > 0 and var n } ? $"HEARD {n} {(n == 1 ? "TURN" : "TURNS")} AGO" : "SOMEWHERE IN HERE";
    string HeardBrief => Heard == null ? null : $"HEARD ON THE WAY IN — {HeardWho.ToLowerInvariant()}, somewhere in the dashed circle. {(_heardWalks ? "They walk on, and there" : "There")} may be others";
}
