using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE LAST ONES COME LOOKING. In a tower where killing is the task, nobody may be left to search five floors for one
// hostile who stands at its post and knows nothing. Act 1's boards have no rule for that: their patrols walk the whole
// board and a bot that stalls is helped by the harness (Game.AutoStallCheck), which no player gets.
//
//   WHEN   half the force is dead and QuietTurns player turns in a row began with nobody in sight, on either side
//   THEY   every pod still there and unaware leaves its post and walks the building floor by floor, down to the street and
//          up again: a patrol's beat (Game.Patrol.cs), at full stride. They are not told where the squad is. Whoever guards the
//          target of a DECAPITATE stays with it.
//   SQUAD  hears them: the floor each of them is on as the turn begins, never the tile. In the section and on the banner.
//
// Nobody is removed or added and no clock ends the mission. SIGHTLINE_LASTLOOK=0 restores the standing guards.
public partial class Game
{
    public static bool LastLook = true;
    /// SIGHTLINE_BOTCLIMB=0, bots only: in a tower the scout of before, who never leaves the lower floors.
    public static bool BotClimb = true;
    public const int QuietTurns = 4;

    /// Player turns in a row that began with no hostile in anybody's sight and nobody in a hostile's.
    int _quiet;
    bool _looking;                                  // they have left their posts, for the rest of the mission
    readonly List<int> _heard = new();              // floors with somebody on them the squad does not see, as this turn began

    void ResetLastLook() { _quiet = 0; _looking = false; _heard.Clear(); }
    /// The floors the squad hears somebody on. Empty while anybody is in sight.
    public IReadOnlyList<int> HeardOn => _heard;

    bool LastLookLive => Mode == GameMode.Campaign && Atlas.Tall && MainSite is { Tower: true } && !RoofFight && Objective is Objective.Eliminate or Objective.Decapitate;

    /// To try it, by hand and in TOWERTEST: only the target's pod is left, or the one that stands highest, and the squad is known.
    public void StageLastPod()
    {
        SquadConcealed = false; if (Enemies.Count == 0) return;
        int keep = HasHvt ? Hvt.PodId : Enemies.OrderByDescending(e => Grid.FloorAt(e.X)).First().PodId;
        foreach (var e in Enemies) if (e.PodId != keep) { e.Hp = 0; e.Alive = false; } else if (Mode == GameMode.Campaign && Phase == Phase.PlayerTurn) Console.WriteLine($"LASTPOD: {e.Cls} on floor {Grid.FloorAt(e.X)}, mobility {e.Mobility}");
    }

    /// The start of a player turn.
    void CountQuiet()
    {
        string before = HeardText; _heard.Clear();
        if (!LastLookLive && !AiTele.Turns) return;
        bool contact = Enemies.Any(e => e.Alive && (SquadSeesTile(e.X, e.Y) || e.Active && _minds.TryGetValue(e.PodId, out var m) && m.InSight.Count > 0));
        _quiet = contact ? 0 : _quiet + 1;
        if (AiTele.Turns) Console.WriteLine($"QUIET slot {Stats.Slot} m {_run.Mission} obj {Objective} t {_turnCount} q {_quiet} left {Enemies.Count(e => e.Alive)} pods {Enemies.Where(e => e.Alive).Select(e => e.PodId).Distinct().Count()} of {Enemies.Count} look {(_looking ? 1 : 0)}");
        if (!LastLook || !LastLookLive || _quiet < QuietTurns || !_looking && Enemies.Count(e => e.Alive) * 2 > Enemies.Count) return;
        bool first = !_looking; _looking = true;
        if (first) SendLooking();
        _heard.AddRange(Enemies.Where(e => e.Alive).Select(e => Grid.FloorAt(e.X)).Distinct().OrderBy(f => f));
        string on = HeardText;
        // turrets, and whoever stays with the target, cannot come
        bool walk = Enemies.Any(e => e.Alive && e.Mobility > 0 && _beats.TryGetValue(e.PodId, out var b) && !b.Holds);
        if (first) ShowBanner(walk ? "THE LAST ONES COME LOOKING" : "YOU HEAR THE LAST ONES", true, Audio.CueFor(Audio.GameEvent.Contact));
        if (first) BannerMax = BannerTimer = 2.4f;     // it changes what to do next: time to read it
        BannerSub = $"somebody is on {on}";
        if (on != before) Stats.Log(_turnCount, (int)Team.Player, $"Heard on {on}");
    }
    /// "the ground floor and floor 3".
    string HeardText => string.Join(" and ", _heard.Select(f => f == 0 ? "the ground floor" : f == Atlas.Top ? "the roof" : $"floor {f}"));

    /// The beat of somebody who looks for the squad without knowing anything: from its own floor down to the street, then up to the roof and down again.
    void SendLooking() { PlanBeats(); foreach (var (pod, b) in _beats) LookBeat(pod, b); }
    /// Also for a pod that was fighting when the others set out, once it has lost the squad (PlanBeats).
    void LookBeat(int pod, Beat b)
    {
        if (Enemies.Find(e => e.Alive && e.PodId == pod) is not { } lead || HasHvt && Hvt.Alive && Hvt.PodId == pod) return;
        var seats = MainSite.Floors.Select(s => s.Seat).ToList(); int f = Grid.FloorAt(lead.X);
        b.Points.Clear(); b.Holds = false; b.Noise = null; b.Next = 0;
        for (int i = f; i >= 0; i--) b.Points.Add(seats[i]);
        for (int i = 1; i < seats.Count; i++) b.Points.Add(seats[i]);
        for (int i = seats.Count - 2; i > f; i--) b.Points.Add(seats[i]);
    }

    /// Where the search player looks next in a tower: the nearest floor it has not seen, then the one it saw longest ago. The
    /// street is not the building. Null: no tower, or nothing to look at.
    (int x, int y)? ClimbGoal(Unit lead)
    {
        if (!BotClimb || !Atlas.Tall || MainSite is not { Tower: true }) return null;
        var d = Grid.CostMap(lead.X, lead.Y, null, out _, 99999);
        (int x, int y)? best = null; float bs = float.PositiveInfinity;
        bool heard = _heard.Count > 0;
        foreach (var s in MainSite.Floors) foreach (var (x, y) in s.Tiles)
        {
            if (heard && !_heard.Contains(Grid.FloorAt(x))) continue;       // it is on the player's screen too
            if (d[x, y] <= 0 || Vision.At(x, y) == Vision.Visible) continue;
            float v = Vision.At(x, y) == Vision.Unseen ? d[x, y] : 10000 + Vision.SeenAt[x, y] * 50 + d[x, y];
            if (v < bs) { bs = v; best = (x, y); }
        }
        return best;
    }
}
