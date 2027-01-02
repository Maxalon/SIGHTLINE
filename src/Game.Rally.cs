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
// From the call on whoever is awake is told at the start of every hostile turn where the squad stands (HuntLast; SIGHTLINE_HUNTLAST=0: they know what the call said and what they see).
// The mid-boss never stays behind without that either: awake at the call, wounded, or with the squad lost from sight, it comes like the others and goes on looking (MidComes; SIGHTLINE_MIDCOMES=0).
public partial class Game
{
    public static int RallyAt = 5, RallyFrom = 3;
    public static bool RallyWarns = true;
    /// Whoever is called walks until it sees somebody. Without it a pod known to be coming dug in behind the first good wall, 10 to 25 tiles off, and stayed there.
    public static bool CallComes = true;
    readonly HashSet<int> _summoned = new();
    /// The call reaches those who sleep. Whoever was awake at it, or has met the squad since and lost it, may wait behind a wall while it remembers a soldier (the wounded for good), or finds the place
    /// empty and goes to sleep again after four turns: so the banner says who comes, and that others may stay. SIGHTLINE_CALLALL=1, off as it shipped (it cut the quiet stretches by a third, its bar was half):
    /// once the call is out nobody but the EVAC guard digs in or stands down for good: they go to where they last knew somebody, then to the ground the mission is about, then look in a widening ring, as reinforcements do. Nobody is told more.
    public static bool CallAll;
    bool _callOut;                  // the call has been heard on this board
    /// The one of them with a name and a banner stood wounded behind a wall for twelve turns while the squad walked an empty board.
    public static bool MidComes = true;
    /// THE LAST ONES HUNT. In three of four empty turns after the first fight one or two hostiles were awake, nine to seventeen tiles off, and had lost the squad. With this, from the call on they are told where the squad is, every turn, and nobody awake stays behind.
    public static bool HuntLast = true;
    /// Not in a DEFEND, which has its waves, and not on RECRUIT: a squad that is learning lost 5.5 points of its runs to it (docs/measurements/walks92/).
    bool Hunts => HuntLast && Objective != Objective.Defend && !HoldLive && !Sightline.Heat.IsRecruit(HeatLevel);
    static bool MidBossIs(Unit e) => Bosses.Is(e) && !e.IsBoss;
    internal bool CallKeeps(Unit e) => _callOut && (CallAll && !HoldsTheExit(e) || MidComes && MidBossIs(e) && !HoldsTheExit(e) && !KeepsPost(e) || Hunts && e.Active && !KeepsPost(e));
    internal bool Summoned(Unit e) => CallComes && (_summoned.Contains(e.PodId) || CallKeeps(e));

    readonly List<(Unit who, int x, int y)> _called = new();       // what the call said, until it is heard

    List<Unit> Sleepers => Enemies.Where(e => e.Alive && !e.Active && e.PodId >= 0 && !HoldsTheExit(e) && !KeepsPost(e)).ToList();

    /// Where the squad is known to have been, if the others are to be told now; empty when they are not. `turn`: whose noise still counts.
    List<(Unit who, int x, int y)> CallSays(int turn)
    {
        var where = new List<(Unit who, int x, int y)>();
        if (RallyAt <= 0 || !AiFog || Mode != GameMode.Campaign || Atlas.Tall || SquadConcealed || _run.Mission < RallyFrom || _run.Mission >= Run.MaxMissions || Enemies.Count(e => e.Alive) > RallyAt) return where;
        if (!Sleepers.Any(e => !RallyWarns || e.Mobility > 0) && !(Hunts && !_callOut && Enemies.Any(e => e.Alive && e.Active && e.Mobility > 0 && !KeepsPost(e)))) return where;
        var told = Enemies.Where(e => e.Alive && e.Active).Select(e => Mind(e.PodId)).OrderByDescending(m => m.Contact).FirstOrDefault(m => m.Seen.Count > 0);
        if (told != null) where.AddRange(told.Seen.Where(s => !s.Key.Downed).Select(s => (s.Key, s.Value.ghost.X, s.Value.ghost.Y)));
        if (where.Count == 0 && _loud.by is { Alive: true } by && _loud.turn == turn && !_loud.quiet) where.Add((by, _loud.x, _loud.y));
        return where;
    }

    /// The hostiles' turn begins: whoever was called hears it now.
    void Rally()
    {
        if (!RallyWarns) { _called.Clear(); _called.AddRange(CallSays(_turnCount)); }
        if (_called.Count == 0) { Hunt(); return; }
        var idle = Sleepers;
        if (MidComes) foreach (int pod in Enemies.Where(e => e.Alive && e.Active && MidBossIs(e) && !HoldsTheExit(e) && !KeepsPost(e) && Mind(e.PodId).Seen.Count == 0).Select(e => e.PodId).Distinct().ToList()) foreach (var (who, x, y) in _called) Learn(pod, who, x, y);
        foreach (int pod in idle.Select(e => e.PodId).Distinct()) foreach (var (who, x, y) in _called) Learn(pod, who, x, y);
        foreach (var e in idle) { MdWoke(e.PodId, 'R'); e.Alert = AlertLevel.Alert; _summoned.Add(e.PodId); }
        _called.Clear(); _callOut = true; Hunt(); if (idle.Count == 0) return;
        AiTele.Add("rally");
        _rallied = !RallyWarns;
    }
    /// Where everybody on their feet stands as the hostiles' turn begins; not who is in SHADOW.
    void Hunt()
    {
        if (!Hunts || !_callOut) return;
        foreach (int pod in Enemies.Where(e => e.Alive && e.Active && e.PodId >= 0 && !KeepsPost(e)).Select(e => e.PodId).Distinct().ToList())
            foreach (var p in Players) if (p.Alive && !p.Downed && p.Shadowed == 0 && p.CarriedBy == null && !(p == Vip && CaptiveLocked)) Learn(pod, p, p.X, p.Y);
    }
    /// This group is told where the squad is as its turn begins: it searches nowhere.
    public bool Hunted(int pod) => Hunts && _callOut && Enemies.Any(e => e.Alive && e.Active && e.PodId == pod && !KeepsPost(e));
    /// For the briefing: on this board the last ones will come. A DEFEND has its waves and says so.
    bool LastOnesCome => Hunts && RallyAt > 0 && AiFog && Mode == GameMode.Campaign && !Atlas.Tall && _run.Mission >= RallyFrom && _run.Mission < Run.MaxMissions;
    bool _rallied;
    /// The top bar's word for the turn between the call and the coming: a banner is gone before the turn is planned. Not how many nor from where: nobody knows.
    public (string say, bool now)? RallyHud => _called.Count > 0 && Phase == Phase.PlayerTurn ? ((WhoStays is { } but ? $"ALL SLEEPERS BUT THE {but} SET OUT" : Sleepers.Count == 0 ? "THE LAST ONES SET OUT" : "THE SLEEPERS SET OUT") + " AS THIS TURN ENDS", true)
        : Hunts && _callOut && Phase == Phase.PlayerTurn && Enemies.Any(e => e.Alive && e.Active && e.Mobility > 0 && !KeepsPost(e)) ? ("THE LAST ONES KNOW WHERE YOU ARE", false) : null;
    /// Who sleeps and is not called.
    string WhoStays => WayOutHeld ? "EVAC GUARD" : TargetPosted && !Hvt.Active ? TargetAlone ? "TARGET" : "TARGET'S GROUP" : null;
    /// As the squad's turn begins: that they come, not from where, nor how many.
    void SayRally()
    {
        if (RallyWarns && _called.Count == 0) { _called.AddRange(CallSays(_turnCount - 1)); _rallied = _called.Count > 0; }
        if (!_rallied) { TeleCall(false); return; }
        bool more = RallyWarns && Objective == Objective.Defend, held = WhoStays != null;     // waves come too: these are not all. Nor are they where a group waits at the EVAC
        _rallied = false; TeleCall(true); ShowBanner(held ? $"ALL SLEEPERS BUT THE {WhoStays} ARE COMING" : Hunts && Sleepers.Count == 0 ? "THE LAST ONES ARE COMING" : "THE SLEEPERS ARE COMING", true, Audio.CueFor(Audio.GameEvent.Contact)); BannerSub = Hunts ? "few are left: from the end of this turn on everybody awake knows where you are" + (more ? ", and any wave comes besides" : "") : (RallyWarns ? "they go where you were, as this turn ends" : "they were told where you were") + (more ? ", and any wave comes besides" : "") + (CallAll ? "" : ". Some may stay behind");
        Stats.Log(_turnCount, (int)Team.Enemy, held ? $"All sleepers but the {(WayOutHeld ? "EVAC guard" : TargetAlone ? "target" : "target's group")} are coming" : Hunts && Sleepers.Count == 0 ? "The last ones are coming" : "The sleepers are coming");
        BannerMax = BannerTimer = 4f;       // two lines to read, once a mission
    }
}
