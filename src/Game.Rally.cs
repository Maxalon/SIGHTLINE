using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE LAST ONES COME TOGETHER. With a handful of hostiles on the board the squad met them two at a time and shot each pair in its own turn:
// one mission in five passed without a hostile getting off more than one shot. So once the squad is known and no more than RallyAt hostiles stand,
// whoever still sleeps is told where, and comes. They know what the one who calls knows: a soldier it sees or saw, or where the shot was. Nobody is added.
// THE CALL IS A TURN BEFORE THE COMING: it is made as the hostiles' turn ends, the banner says it, and they hear it and move only in their next turn.
// Whoever called may be dead by then: the call has gone out. SIGHTLINE_RALLYWARN=0: they are told and act in one turn, and the banner comes after it.
// Not in a tower: few missions there are empty, and who comes down when is settled in Game.LastLook.cs. In a DEFEND those on the board come, and the waves
// besides: so there the banner does not say "the rest".
// Nor does it fetch the group that waits at the EVAC (src/Game.WayOut.cs): the banner says so.
// Whoever is called then walks until it sees somebody (CallComes; SIGHTLINE_CALLCOMES=0: it may dig in on the way).
// SIGHTLINE_RALLY=0; at,from prices it.
public partial class Game
{
    public static int RallyAt = 5, RallyFrom = 3;
    public static bool RallyWarns = true;
    /// Whoever is called walks until it sees somebody. Without it a pod known to be coming dug in behind the first good wall, 10 to 25 tiles off, and stayed there.
    public static bool CallComes = true;
    readonly HashSet<int> _summoned = new();
    internal bool Summoned(Unit e) => CallComes && _summoned.Contains(e.PodId);

    readonly List<(Unit who, int x, int y)> _called = new();       // what the call said, until it is heard

    List<Unit> Sleepers => Enemies.Where(e => e.Alive && !e.Active && e.PodId >= 0 && !HoldsTheExit(e)).ToList();

    /// Where the squad is known to have been, if the others are to be told now; empty when they are not. `turn`: whose noise still counts.
    List<(Unit who, int x, int y)> CallSays(int turn)
    {
        var where = new List<(Unit who, int x, int y)>();
        if (RallyAt <= 0 || !AiFog || Mode != GameMode.Campaign || Atlas.Tall || SquadConcealed || _run.Mission < RallyFrom || _run.Mission >= Run.MaxMissions || Enemies.Count(e => e.Alive) > RallyAt) return where;
        if (!Sleepers.Any(e => !RallyWarns || e.Mobility > 0)) return where;
        var told = Enemies.Where(e => e.Alive && e.Active).Select(e => Mind(e.PodId)).OrderByDescending(m => m.Contact).FirstOrDefault(m => m.Seen.Count > 0);
        if (told != null) where.AddRange(told.Seen.Where(s => !s.Key.Downed).Select(s => (s.Key, s.Value.ghost.X, s.Value.ghost.Y)));
        if (where.Count == 0 && _loud.by is { Alive: true } by && _loud.turn == turn && !_loud.quiet) where.Add((by, _loud.x, _loud.y));
        return where;
    }

    /// The hostiles' turn begins: whoever was called hears it now.
    void Rally()
    {
        if (!RallyWarns) { _called.Clear(); _called.AddRange(CallSays(_turnCount)); }
        if (_called.Count == 0) return;
        var idle = Sleepers;
        foreach (int pod in idle.Select(e => e.PodId).Distinct()) foreach (var (who, x, y) in _called) Learn(pod, who, x, y);
        foreach (var e in idle) { e.Alert = AlertLevel.Alert; _summoned.Add(e.PodId); }
        _called.Clear(); if (idle.Count == 0) return;
        AiTele.Add("rally");
        _rallied = !RallyWarns;
    }
    bool _rallied;
    /// The top bar's word for the turn between the call and the coming: a banner is gone before the turn is planned. Not how many nor from where: nobody knows.
    public (string say, bool now)? RallyHud => _called.Count > 0 && Phase == Phase.PlayerTurn ? ((Objective == Objective.Defend ? "WHOEVER IS HERE COMES" : WayOutHeld ? "ALL BUT THE EVAC GUARD COME" : "WHOEVER IS LEFT COMES") + " AS THIS TURN ENDS", true) : null;
    /// As the squad's turn begins: that they come, not from where, nor how many.
    void SayRally()
    {
        if (RallyWarns && _called.Count == 0) { _called.AddRange(CallSays(_turnCount - 1)); _rallied = _called.Count > 0; }
        if (!_rallied) return;
        bool more = RallyWarns && Objective == Objective.Defend, held = WayOutHeld;     // waves come too: these are not all. Nor are they where a group waits at the EVAC
        _rallied = false; ShowBanner(more ? "WHOEVER IS STILL HERE IS COMING" : held ? "ALL BUT THE EVAC GUARD ARE COMING" : "WHOEVER IS LEFT IS COMING", true, Audio.CueFor(Audio.GameEvent.Contact)); BannerSub = more ? "they set out when this turn ends, and any wave comes besides" : RallyWarns ? "they hear where you were, and set out when this turn ends" : "the last hostiles were told where you were";
        Stats.Log(_turnCount, (int)Team.Enemy, more ? "Whoever is still here sets out when this turn ends" : held && RallyWarns ? "All but the EVAC guard set out when this turn ends" : RallyWarns ? "Whoever is left sets out when this turn ends" : "The last hostiles are coming");
        BannerMax = BannerTimer = 4f;       // two lines to read, once a mission
    }
}
