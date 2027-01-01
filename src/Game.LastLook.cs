using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE LAST ONES COME LOOKING. In a tower where killing is the task, nobody may be left to search five floors for one
// hostile who stands at its post and knows nothing. Act 1's boards have no rule for that: their patrols walk the whole
// board and a bot that stalls is helped by the harness (Game.AutoStallCheck), which no player gets.
//
//   WHEN   three floors: the task is to kill, half the force is dead and QuietTurns player turns in a row began with nobody in
//          sight, on either side. Four floors and more: the squad is known and one turn began so (EarlyLook)
//   THEY   every pod still there and unaware leaves its post and walks the building floor by floor, down to the street and
//          up again: a patrol's beat (Game.Patrol.cs), at full stride. They are not told where the squad is. Whoever guards the
//          target of a DECAPITATE stays with it. Those who come early (EarlyLook) stop on floor 1: they hold the building, not the
//          lobby, until half of them are dead and QuietTurns turns were quiet. Else waiting at the door would be the whole mission.
//   SQUAD  hears them: the floor each of them is on as the turn begins, never the tile. In the section and on the banner.
//
//   AROUND A place is looked at from its middle, so a squad in the corner of the street or of a room was walked past for ever. At the
//          street door they also go to where the squad came in (reinforcements know that too), and from the second round on they
//          look into every corner, floor by floor: CornerBeat. SIGHTLINE_LOOKAROUND=0: the same round for ever.
//
//   ONE    the last one left does not hide. Broken it used to run for two turns, a PORTER then kept his wire and a SNIPER, MEDIC or SPOTTER
//          its distance, and the squad went after them floor by floor. Now it does not run (its aim stays wild while it is broken), and with
//          nobody in sight it goes to where it last saw or heard somebody, whatever its class: LastOne, read by Ai.Plan.
//          SIGHTLINE_LASTCOMES=0: it runs and hides.
//
// Nobody is removed or added and no clock ends the mission. SIGHTLINE_LASTLOOK=0 restores the standing guards.
public partial class Game
{
    public static bool LastLook = true;
    /// SIGHTLINE_BOTCLIMB=0, bots only: in a tower the scout of before, who never leaves the lower floors.
    public static bool BotClimb = true;
    public const int QuietTurns = 4;
    /// SIGHTLINE_LASTCOMES=0: the last hostile of a tower runs when it breaks and keeps to the habits of its class.
    public static bool LastComes = true;
    /// The only hostile left where killing is the task.
    public bool LastOne(Unit e) => LastComes && LastLookLive && e.Alive && e.Mobility > 0 && !Enemies.Any(o => o.Alive && o != e);

    /// From four floors up they do not wait to be the last ones: as soon as the squad is known and one player turn begins with nobody
    /// in sight, everybody who is not fighting comes, with both actions, about a floor a turn. The climb past empty floors was the
    /// dullest part of an act 2 mission (docs/TOWER.md section 16). SIGHTLINE_EARLYLOOK=0: only the last ones, after QuietTurns.
    /// Not where there is a task to reach: there the pod beside it is the fight at the end of the climb, and the tower was only
    /// empty later.
    public static bool EarlyLook = true;
    /// SIGHTLINE_LOOKAROUND=0: they walk from the middle of one floor to the middle of the next for ever (AROUND, above).
    public static bool LookAround = true;
    bool ComeEarly => EarlyLook && Atlas.Top >= 3;

    /// Player turns in a row that began with no hostile in anybody's sight and nobody in a hostile's.
    int _quiet;
    bool _looking;                                  // they have left their posts, for the rest of the mission
    bool _toStreet;                                 // and they come all the way down (ComeEarly only; the others always do)
    readonly List<int> _heard = new();              // floors with somebody on them the squad does not see, as this turn began

    void ResetLastLook() { _quiet = 0; _looking = _toStreet = false; _heard.Clear(); }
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
        bool contact = Enemies.Any(e => e.Alive && (SquadSeesTile(e.X, e.Y) || e.Active && _minds.TryGetValue(e.PodId, out var m) && m.Contact));
        _quiet = contact ? 0 : _quiet + 1;
        if (AiTele.Turns) Console.WriteLine($"QUIET slot {Stats.Slot} m {_run.Mission} obj {Objective} t {_turnCount} q {_quiet} left {Enemies.Count(e => e.Alive)} pods {Enemies.Where(e => e.Alive).Select(e => e.PodId).Distinct().Count()} of {Enemies.Count} look {(_looking ? 1 : 0)}");
        if (!LastLook || !LastLookLive || _quiet < (ComeEarly ? 1 : QuietTurns) || !_looking && (ComeEarly ? SquadConcealed : Enemies.Count(e => e.Alive) * 2 > Enemies.Count)) return;
        bool first = !_looking, few = Enemies.Count(e => e.Alive) * 2 <= Enemies.Count; _looking = true;
        // they hold the building and not the lobby: a squad that waits there for them waits until only the last ones are left
        bool street = !ComeEarly || few && _quiet >= QuietTurns, down = street && !_toStreet && !first; _toStreet |= street;
        if (first || down) SendLooking();
        _heard.AddRange(Enemies.Where(e => e.Alive).Select(e => Grid.FloorAt(e.X)).Distinct().OrderBy(f => f));
        string on = HeardText;
        // turrets, and whoever stays with the target, cannot come
        bool walk = Enemies.Any(e => e.Alive && e.Mobility > 0 && _beats.TryGetValue(e.PodId, out var b) && !b.Holds);
        if (down && ComeEarly) first = walk;                // said again: it is the other half of the rule
        if (first) ShowBanner(!_toStreet ? walk ? "THEY SEARCH THE UPPER FLOORS" : "YOU HEAR THEM" : walk ? "THE LAST ONES COME LOOKING" : "YOU HEAR THE LAST ONES", true, Audio.CueFor(Audio.GameEvent.Contact));
        if (first && walk) TeleCall(true);
        if (first) BannerMax = BannerTimer = _toStreet ? 4f : 2.4f;     // it changes what to do next: time to read it
        // They look for the squad, they are not told where it is: it can take a while, and some of them may never come (SayRally has the same)
        BannerSub = $"somebody is on {on}" + (first && walk && _toStreet ? (Enemies.Any(e => e.Alive && (e.Mobility <= 0 || _beats.TryGetValue(e.PodId, out var b) && b.Holds)) ? ". Not all of them come" : ". They do not know where you are") + ": do not only wait" : "");
        if (on != before) Stats.Log(_turnCount, (int)Team.Player, $"Heard on {on}");
    }
    /// "the ground floor and floors 2 and 3".
    string HeardText
    {
        get
        {
            var say = _heard.Where(f => f > 0 && f < Atlas.Top).Select(f => f.ToString()).ToList();
            if (say.Count > 0) say[0] = (say.Count > 1 ? "floors " : "floor ") + say[0];
            if (_heard.Contains(0)) say.Insert(0, "the ground floor"); if (Atlas.Top > 0 && _heard.Contains(Atlas.Top)) say.Add("the roof");
            return say.Count < 2 ? string.Concat(say) : string.Join(", ", say.Take(say.Count - 1)) + " and " + say[^1];
        }
    }

    /// A pod that was woken by a shot or by its neighbours and has nobody on its floor to look for does not search there first (Game.EnemyThink):
    /// it goes with the others.
    bool GoesDown(List<Unit> pod, (int x, int y)? last) => _looking && ComeEarly && !(HasHvt && pod.Contains(Hvt)) && (last is not { } l || pod.All(e => Grid.FloorAt(e.X) != Grid.FloorAt(l.x)));

    /// Whoever comes early looks into the floors on the way as it crosses them; only the street door and the roof are walked up to.
    bool PassesThrough(Unit lead, Beat b) => _looking && ComeEarly && b.Round == 0 && b.Goal is var goal && Grid.FloorAt(goal.x) is var f && f > LowestLook && f < Atlas.Top && Grid.FloorAt(lead.X) == f;
    int LowestLook => ComeEarly && !_toStreet ? 1 : 0;

    /// The beat of somebody who looks for the squad without knowing anything: from its own floor down to the street, then up to the roof and down again.
    void SendLooking() { PlanBeats(); foreach (var (pod, b) in _beats) LookBeat(pod, b); }
    /// Also for a pod that was fighting when the others set out, once it has lost the squad (PlanBeats).
    void LookBeat(int pod, Beat b)
    {
        if (Enemies.Find(e => e.Alive && e.PodId == pod) is not { } lead || HasHvt && Hvt.Alive && Hvt.PodId == pod) return;
        var seats = MainSite.Floors.Select(s => s.Seat).ToList(); int f = Grid.FloorAt(lead.X);
        b.Points.Clear(); b.Holds = false; b.Noise = null; b.Next = b.Round = 0;
        for (int i = Math.Max(LowestLook, ComeEarly ? f - 1 : f); i >= LowestLook; i--) b.Points.Add(seats[i]);
        if (LookAround && LowestLook == 0 && _landing is { } door) b.Points.Add(door);
        for (int i = LowestLook + 1; i < seats.Count; i++) b.Points.Add(seats[i]);
        for (int i = seats.Count - 2; i > f; i--) b.Points.Add(seats[i]);
    }

    /// A whole round and nobody found: the next one goes to as many places as it takes to see every tile of every floor, the street
    /// included, from the end of the building the pod is at. Worked out from the board alone; where the squad is does not enter.
    void CornerBeat(Unit lead, Beat b)
    {
        var walk = Grid.CostMap(lead.X, lead.Y, (x, y) => Grid.IsFire(x, y) || Grid.IsVent(x, y), out _, 99999); walk[lead.X, lead.Y] = 1;
        var all = MainSite.Floors.ToList(); var floors = Enumerable.Range(LowestLook, all.Count - LowestLook);
        if (Grid.FloorAt(lead.X) * 2 > LowestLook + all.Count - 1) floors = floors.Reverse();
        b.Points.Clear(); b.Next = 0; b.Round++;
        foreach (int f in floors)
        {
            var tiles = (f > 0 ? all[f].Tiles : Enumerable.Range(0, Grid.W).SelectMany(x => Enumerable.Range(0, Grid.H).Select(y => (x, y)))).Where(t => walk[t.x, t.y] > 0).ToList();
            var left = tiles.ToHashSet(); var spots = tiles.Where(t => t.x % 3 == 1 && t.y % 3 == 1).ToList();
            bool Sees((int x, int y) a, (int x, int y) t) => Util.TileDist(a.x, a.y, t.x, t.y) <= Vision.BaseSight && Grid.HasLineOfSight(a.x, a.y, t.x, t.y);
            var views = spots.Select(a => tiles.Where(t => Sees(a, t)).ToList()).ToList(); var on = new List<(int x, int y)>();
            while (left.Count > 0)
            {
                int best = -1, most = 0;
                for (int i = 0; i < spots.Count; i++) if (views[i].Count(left.Contains) is var n && n > most) (best, most) = (i, n);
                if (best < 0) break;                       // what no spot sees is a nook of a tile or two
                on.Add(spots[best]); left.ExceptWith(views[best]);
            }
            // each from the one before, the nearest first
            var at = b.Points.Count > 0 ? b.Points[^1] : (lead.X, lead.Y);
            while (on.Count > 0) { var next = on.OrderBy(q => Util.TileDist(q.x, q.y, at.Item1, at.Item2)).ThenBy(q => q).First(); on.Remove(next); b.Points.Add(next); at = next; }
        }
        if (b.Points.Count == 0) b.Points.Add((lead.X, lead.Y));
    }
    /// One of them stands there, perhaps in the only spot there is: the others need not.
    bool LookedAt(List<Unit> pod, Beat b) => LookAround && _looking && !b.Holds && pod.Any(e => Grid.FloorAt(e.X) == Grid.FloorAt(b.Goal.x) && Util.TileDist(e.X, e.Y, b.Goal.x, b.Goal.y) <= 1);

    /// The way to a place, round a turret in the only passage to a stair: that one never steps aside. Null: nothing to go round, or no way round.
    int[,] PastTurrets(Unit lead, (int x, int y) goal)
    {
        if (!LookAround || !_looking || Enemies.Where(e => e.Alive && e.Mobility <= 0).Select(e => (e.X, e.Y)).ToHashSet() is not { Count: > 0 } still) return null;
        var map = Grid.CostMap(goal.x, goal.y, (x, y) => still.Contains((x, y)), out _, 99999, toward: true);
        return map[lead.X, lead.Y] >= 0 ? map : null;
    }

    /// The place has been looked at: on to the next one, or into the next round.
    void NextPlace(Unit lead, Beat b)
    {
        b.Next = (b.Next + 1) % b.Points.Count;
        if (LookAround && _looking && !b.Holds && b.Next == 0 && MainSite is { Tower: true }) CornerBeat(lead, b);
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
