using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE FINALE ON THE ROOF, the fight (docs/TOWER.md section 11; the board is src/Mission.Roof.cs). SIGHTLINE_ROOFFINALE=0: act 1's.
//
//   Act 1's ward, relays, burning relay and lift, with the relays one and two floors under the boss. New here:
//   - a fall of more than one floor kills, whoever it is; while the ward can still come back it catches the boss at the edge;
//   - the boss stays on the roof;
//   - part of the force is held back and comes up behind the squad once the ward is down, by the stair and by the ladder.
public partial class Game
{
    /// This mission is the finale in a tower.
    public bool RoofFight => _relays && Atlas.Tall && MainSite is { Tower: true };

    /// Rounds the lift takes longer than in act 1: a floor lies between a relay and the boss.
    public static int RoofLift = 2;
    /// Rounds a relay burns before it counts double, over act 1's. Whoever waits at one never needs it: it pays for the way down.
    public static int RoofGrace = 1;

    /// The ward keeps the boss from harm and not from shooting: whoever comes up to the roof before both relays are cut is under its gun.
    public static bool RoofWardFires = true;
    /// Does it sit its turn out behind the ward? Act 1's does.
    bool WardIdles(Unit e) => RelayStage && e == Hvt && !(RoofWardFires && RoofFight);

    // ── the edge ──
    /// Is a fall of this many levels deadly here? One floor is two levels, and nobody falls further by a normal shove. The same in every
    /// tower and for both sides; SIGHTLINE_TOWERFALL=0: in the finale only.
    public bool Deadly(int fall) => fall > Heights.Max && EdgeKills;
    bool EdgeKills => Storeys.FallKills ? Atlas.Tall && MainSite is { Tower: true } : RoofFight;

    static readonly (int dx, int dy)[] Around = { (1, 0), (-1, 0), (0, 1), (0, -1) };
    /// Which way over the edge lies at this tile, if a shove from the other side goes down more than one floor. (0,0): none. Asked of the
    /// board as it stands: a wall that was blown out leaves an edge.
    public (int dx, int dy) Ledge(int x, int y)
    {
        if (!EdgeKills || !Storeys.FallKills && Grid.FloorAt(x) != Atlas.Top || Grid.FloorAt(x) < 2 || !Grid.IsFloor(x, y)) return (0, 0);
        foreach (var (dx, dy) in Around) if (!Grid.InBounds(x + dx, y + dy) && Grid.Push(x, y, dx, dy, out int fall) && Deadly(fall)) return (dx, dy);
        return (0, 0);
    }
    public bool AtLedge(int x, int y) => Ledge(x, y) != (0, 0);

    /// The tiles with a ledge, on one floor or on all of them.
    public IEnumerable<(int x, int y, int dx, int dy)> Ledges(int floor = -1)
    {
        if (!EdgeKills) yield break;
        foreach (var s in MainSite.Floors)
            if (s != MainSite && (floor < 0 || Grid.FloorAt(s.X) == floor))
                foreach (var (x, y) in s.Tiles) if (Ledge(x, y) is var d && d != (0, 0)) yield return (x, y, d.dx, d.dy);
    }

    /// What a shove over the edge does to this unit, for the words beside the aim. Null: it is no deadly one.
    public string LedgeWord(Unit u, int fall) => !Deadly(fall) ? null : Bosses.Holds(u) ? $"IT HOLDS AT {Bosses.Mark(u)} HP" : u == Hvt && Warded(u) ? "THE WARD HOLDS IT" : u == Hvt && _wardBacks < WardBack ? $"WARD CATCHES IT AT {NextMark} HP" : "THE FALL KILLS";

    /// The ward will not let the boss go while it can come back: it stays where it is, down to the next mark.
    public bool WardCatches(Unit u, int fall) => Deadly(fall) && (Bosses.Holds(u) || u == Hvt && (Warded(u) || _wardBacks < WardBack));

    Unit _falling;           // over the edge: the one blow nobody lies bleeding after
    public void FallToDeath(Unit u)
    {
        _falling = u; RtNote(u.Team == Team.Player ? "edge.squad" : u == Hvt ? WardCatches(u, 99) ? "edge.caught" : "edge.boss" : "edge.foe"); Stats.RecordAction(u.Team == Team.Player ? "LEDGE_LOST" : "LEDGE_KILL");
        var body = Storeys.FallKills ? u.Carrying : null;
        try { EnvDamage(u, Math.Max(1, u.Hp), "FALL", Pal.RGBA(255, 210, 150)); } finally { _falling = null; }
        if (body is { Alive: true } && !u.Alive) FallToDeath(body);        // whoever was on their back fell as far
    }

    // ── the backlash ──
    /// Every relay the squad cuts strikes back at those it fed: whoever is on its floor and whoever is on the roof loses an action, is dazed and
    /// drops their watch. SIGHTLINE_ROOFSHOCK=0: a cut relay does nothing to them. 1: its floor only, 2: the roof only, 3: both; +4: not the boss.
    public static int RoofShock = 3;
    void Backlash(int relay)
    {
        if (!RoofFight || (RoofShock & 3) == 0 || relay < 0) return;
        int at = Grid.FloorAt(SabotageSites[relay].x), hit = 0; var ink = Pal.RGBA(225, 205, 95);
        foreach (var e in Enemies)
        {
            int f = e.Alive ? Grid.FloorAt(e.X) : -1; if (!((RoofShock & 1) != 0 && f == at || (RoofShock & 2) != 0 && f == Atlas.Top) || e == Hvt && (RoofShock & 4) != 0) continue;
            e.AddStatus(StatusKind.Stun, 1); e.AddStatus(StatusKind.Disoriented, FlashAnim.DisorientTurns);
            e.OnOverwatch = e.OwFocused = e.OwBrace = false; hit++;
            if (Vision.Shows(e)) { e.Flash = 1f; Fx.PopText(e.Pos + new System.Numerics.Vector2(0, -28), "SHOCKED", ink, 18f); }
        }
        RtNote("shock", hit);
        // no number: the squad does not know who is up there
        if (RelayStage && SabotageBlown.Count < SabotageSites.Count) { ShowBanner("RELAY CUT - HOSTILES SHOCKED", false, Audio.CueFor(Audio.GameEvent.Objective)); BannerSub = ShockWord; }
    }
    bool Shocks => RoofFight && (RoofShock & 3) != 0;
    /// Who a cut relay hits, and what it does to them.
    static string ShockWho => (RoofShock & 3) switch { 1 => "on its floor", 2 => "on the roof", _ => "on its floor and on the roof" } + ((RoofShock & 4) != 0 ? ", not the target" : "");
    const string ShockWhat = "one action less, worse aim, no overwatch";
    static string ShockWord => $"whoever is {ShockWho}: {ShockWhat} on their next turn";
    /// For the button that cuts it. Empty in act 1.
    public string ShockHint => Shocks ? $" Hostiles {ShockWho} are shocked: {ShockWhat} on their next turn." : "";
    public static string ShockCodex => (RoofShock & 3) == 0 ? "" : $" Each relay you cut there shocks the hostiles {ShockWho}: {ShockWhat} on their next turn.";
    string ShockBrief => $"EACH CUT SHOCKS — every hostile {ShockWho}: {ShockWhat} for a turn. Cut, then move close";

    // ── the ones held back ──
    List<Unit> _reserve = new();
    public int HeldBack => _reserve.Count;
    int _reserveIn = -1;     // player turns until they are here, -1: nobody is coming

    /// At most this many of the force stand at the two relays, whatever the heat. The others are held back too and come up RoofWave at a time,
    /// RoofNext rounds apart. SIGHTLINE_ROOFPOSTS=0: only two are ever held back and the relays get all the rest.
    public static int RoofPosts = 2, RoofNext = 3;
    const int RoofWave = 2;

    void TakeReserve()
    {
        _reserve = new(Mission.PendingReserve); Mission.PendingReserve.Clear(); _reserveIn = -1;
        foreach (var e in _reserve) (e.X, e.Y) = (-1, -1);
    }

    /// As the player's turn begins. The ward is down: they are called. A round later they are in the building.
    void ReserveTurn()
    {
        if (!RoofFight || _reserve.Count == 0 || _wardFell == 0) return;
        if (_reserveIn < 0) { _reserveIn = 1; return; }              // the round the ward falls
        if (--_reserveIn > 0) return;
        ReserveArrives();
    }

    /// One half by the stair, the other by the ladder, from the floor the squad started on or from
    /// under its lowest soldier, whichever is lower: they have the whole climb before them. Nobody sees where. The banner names the floor.
    void ReserveArrives()
    {
        var at = TowerArrivals(Mission.RoofStart(Atlas.Top + 1));
        // the squad sees the whole floor: from the floor under it, and so on down to the street
        if (at.Count == 0) { _reserveIn = 1; return; }
        int floor = Grid.FloorAt(at[0].x); var s = MainSite.Floors.ElementAt(floor); var mean = floor == Atlas.Top ? s : MainSite.Floors.ElementAt(Math.Min(floor, Atlas.Top - 1));
        var stair = mean.Foot; var rung = mean.Ladders[0]; int pod = _nextWavePod++, i = 0;
        foreach (var e in _reserve.Take(RoofPosts > 0 ? RoofWave : _reserve.Count).ToList())
        {
            var to = (i++ & 1) == 0 ? (x: stair.x, y: stair.y) : (x: rung.x, y: rung.y);
            var spot = at.Where(t => !IsOccupiedByOther(t.x, t.y, null)).OrderBy(t => Util.TileDist(Atlas.X(t.x), t.y, Atlas.X(to.x), to.y)).ThenBy(t => t.x * 100 + t.y).FirstOrDefault((-1, -1));
            if (spot.Item1 < 0) break;
            _reserve.Remove(e);
            (e.X, e.Y) = spot; e.PodId = pod; e.Alert = AlertLevel.Alert; e.SyncPos(); e.BeginTurn(); e.OnOverwatch = false; Enemies.Add(e);
            if (Players.Where(p => p.Alive && !p.Downed).OrderBy(p => Math.Abs(Grid.FloorAt(p.X) - floor)).ThenBy(p => Util.TileDist(p.X, p.Y, e.X, e.Y)).FirstOrDefault() is { } by) Learn(pod, by, by.X, by.Y);
        }
        int came = i; RtNote("came", _turnCount); _podOrig[pod] = came; _reserveIn = _reserve.Count == 0 ? -1 : RoofPosts > 0 ? RoofNext : 1;
        RefreshCombatRoster(); RefreshContacts();
        string from = floor == 0 ? "the street" : $"floor {floor}";
        if (RelayLit) BannerSub = $"{came} more coming up from {from}. {BannerSub}";        // the relay is what the round is about
        else
        {
            ShowBanner($"{came} MORE COMING UP FROM {from.ToUpperInvariant()}", true, Audio.CueFor(Audio.GameEvent.Reinforce));
            BannerSub = "by the stair and by the ladder" + (_reserve.Count > 0 ? $", {_reserve.Count} more in {Rounds(_reserveIn)}" : "") + (LiftOn ? $". Its lift is here in {Rounds(LiftLeft)}" : "");
        }
        if (AutoPlay) Console.WriteLine($"RESERVE: +{came} on floor {floor}, turn {_turnCount}");
    }

    // ── the second try ──
    /// The first try is lost. What is left of the guard falls back to the roof, SecondGuard of them at most: the second try has the relays to
    /// itself and nobody behind it. SIGHTLINE_ROOFSECOND=0: the whole force again.
    void FallBack() { if (RoofFight && Storeys.GuardFellBack) _run.FinaleGuard = 1 + Math.Min(Mission.SecondGuard, Enemies.Count(e => e.Alive && e != Hvt) + HeldBack); }

    /// The second try in one sentence. Null on any other fight.
    string GuardLeft => !RoofFight || !Storeys.GuardFellBack || _run is not { FinaleGuard: > 0 } r ? null
        : r.FinaleGuard == 1 ? "Its guard is dead: it is alone on the roof" : r.FinaleGuard == 2 ? "1 of its guard is left, on the roof with it" : $"{r.FinaleGuard - 1} of its guard are left, on the roof with it";

    // ── words ──
    static string FloorWord(int f) => f == 0 ? "GROUND FLOOR" : f == Atlas.Top ? "ROOF" : $"FLOOR {f}";

    string RoofBrief()
    {
        var f = SabotageSites.Select(s => Grid.FloorAt(s.x)).OrderBy(q => q).ToList();
        return $"THE TOP — relays on floors {f[0]} and {f[1]}, target on the roof. First cut, first to burn{(RoofWardFires ? ". Its ward does not stop its gun: go up when both are cut" : "")}";
    }
    /// The other towers have an edge only where a wall is broken open or two holes lie over one another. Null without one.
    string FallBrief => RoofFight || !Ledges().Any() ? null : "THE EDGE — a shove over a striped edge is more than one floor down and kills, them and you";
    string[] EdgeBrief => (Shocks ? new[] { ShockBrief } : Array.Empty<string>()).Concat(EdgeLines).ToArray();
    string[] EdgeLines => GuardLeft is { } left ? new[] { $"SECOND TRY — {left}. Nobody holds the relays, nobody comes from below", RoofEdgeLine } : HeldBack == 0 ? new[] { RoofEdgeLine } : new[] { RoofEdgeLine, $"BEHIND YOU — {(HeldBack == 1 ? "1 more comes" : HeldBack + " more come")} up from below once the ward is down{(RoofPosts > 0 && HeldBack > RoofWave ? $", {RoofWave} at a time" : "")}" };
    const string RoofEdgeLine = "THE EDGE — a shove through a striped gap in the parapet kills, them and you";

    // ── the boss ──
    /// The boss has its roof and does not leave it: which tiles it may choose from, and where it goes when nobody is up there.
    internal bool KeepsRoof(Unit e) => RoofFight && e == Hvt;
    /// Every map a walk of its is planned on leaves the other floors out: a way down and up again could end down there. Only a shove brings it off.
    internal bool OffRoof(int x) => Grid.FloorAt(x) != Atlas.Top;
    internal bool OnItsRoof(Unit e) => KeepsRoof(e) && Grid.FloorAt(e.X) == Atlas.Top;
    internal int[,] RoofPost(Unit e) => !KeepsRoof(e) || OnItsRoof(e) && KnowsRoof(e.PodId) ? null
        : Grid.CostMap(MainSite.Floors.Last().Seat.x, MainSite.Floors.Last().Seat.y, null, out _, 99999, toward: true);

    /// Does its pod see or remember somebody up there?
    bool KnowsRoof(int pod) => Mind(pod) is var m && (m.InSight.Any(p => Grid.FloorAt(p.X) == Atlas.Top) || m.Seen.Values.Any(q => Grid.FloorAt(q.ghost.X) == Atlas.Top));
    /// With nobody to look at it watches the head of the stair.
    (int x, int y) RoofWatch { get { var d = MainSite.Floors.Last().Doors[0]; return (d.x, d.y); } }

    /// What a tile is worth to a hostile because of the edge: not at a gap itself, and beside a soldier who stands at one.
    internal float LedgeWorth(Unit e, int x, int y, bool canShove, List<Unit> players)
    {
        if (!EdgeKills || !Storeys.FallKills && Grid.FloorAt(x) != Atlas.Top) return 0f;
        float v = AtLedge(x, y) ? -45f : 0f;
        if (canShove) foreach (var p in players) if (Grid.Near(x, y, p.X, p.Y, 1) && Grid.Push(p.X, p.Y, Util.Dir(x, p.X), Math.Sign(p.Y - y), out int fall) && Deadly(fall)) return v + 60f;
        return v;
    }

    // ── the bots ──
    //   plan     one soldier waits at the relay that burns next (what a bot does in act 1)
    //   split    one soldier waits at each relay that will burn
    //   together nobody waits: whoever is nearest goes down when it burns
    //   charge   everybody to the roof first, whatever it costs; then somebody goes down and cuts; nobody waits
    //   blind    one soldier waits at a relay, but at one picked by a hash and not at the one that burns next
    //   random   one of the first three ways of keeping, dealt anew for every relay by a hash
    // All of them shoot and move by the same rules and pay the same prices.
    public enum RoofWay { Plan, Split, Together, Charge, Random, Blind }
    public static RoofWay BotRoof = RoofWay.Plan;

    /// The replays of one saved mission are told apart by this (src/Game.Replay.cs).
    public static int RoofSalt;
    int RoofDeal(int salt) => (int)(Util.Hash3((_run?.MapSeed ?? 0) + RoofSalt * 7907, salt, 0x400F) % 97);
    RoofWay WayNow => BotRoof != RoofWay.Random ? BotRoof : (RoofDeal(_wardBacks + (RelayStage ? 40 : 0)) % 3) switch { 0 => RoofWay.Split, 1 => RoofWay.Together, _ => RoofWay.Plan };

    /// The relay a bot walks to in stage 1. `random` picks the order; the others take the nearer one first.
    (int x, int y) NextCut(int x, int y)
    {
        var left = SabotageSites.Where((s, i) => !SabotageBlown.Contains(i)).OrderBy(s => RoofFight ? Math.Abs(Grid.FloorAt(s.x) - Grid.FloorAt(x)) : 0).ThenBy(s => Util.TileDist(x, y, s.x, s.y)).ToList();
        return RoofFight && BotRoof == RoofWay.Random && left.Count > 1 ? left[RoofDeal(77) % 2] : left.FirstOrDefault();
    }

    /// CHARGE: has the squad still to get up there? Until nobody fights on the roof, and at most until turn 12.
    bool ChargeOn => RoofFight && BotRoof == RoofWay.Charge && RelayStage && !_failing && _turnCount <= 12
        && !(Players.Any(p => p.Alive && !p.Downed && Grid.FloorAt(p.X) == Atlas.Top) && !Enemies.Any(e => e.Alive && e != Hvt && Grid.FloorAt(e.X) == Atlas.Top));

    bool ChargeStep(Unit u)
    {
        if (HasStrongShot(u) && TakeBestShot(u)) return true;
        var at = MainSite.Floors.Last().Seat;
        if (Grid.FloorAt(u.X) != Atlas.Top && TryMoveTowardTile(u, at.x, at.y)) return true;
        return TakeBestShot(u);
    }

    /// Who waits at which relay, by the way that is being played. The last one standing goes up.
    List<(Unit who, int relay)> Keepers()
    {
        var on = new List<(Unit, int)>(); var way = WayNow;
        var due = new List<int>(); if (RelayLit) due.Add(_lit);             // somebody always goes for the one that burns
        if (_firstCut >= 0 && way is RoofWay.Split or RoofWay.Plan) for (int k = _wardBacks; k < WardBack; k++) due.Add((_firstCut + k) % SabotageSites.Count);
        if (way == RoofWay.Blind && !RelayLit && _firstCut >= 0 && _wardBacks < WardBack) due.Add(RoofDeal(9 + _wardBacks) % SabotageSites.Count);
        if (way == RoofWay.Plan && due.Count > 1) due.RemoveRange(1, due.Count - 1);
        foreach (int relay in due.Distinct())
        {
            var d = GoalMap(SabotageSites[relay].x, SabotageSites[relay].y);
            var who = Players.Where(p => p.Alive && !p.Downed && !p.IsVip && !on.Any(q => q.Item1 == p) && d[p.X, p.Y] >= 0).OrderBy(p => d[p.X, p.Y]).FirstOrDefault();
            if (who == null || Players.Count(p => p.Alive && !p.Downed && !p.IsVip) - on.Count <= 1) break;
            on.Add((who, relay));
        }
        return on;
    }

    /// What a squad that has read the briefing does on this board: the keepers to their relays, the others up to the roof. While a relay
    /// burns, RelayOrders has already sent somebody. True when one of them acted.
    bool RoofOrders()
    {
        if (!RoofFight) return false;
        bool climb = !RelayStage || _failing; var keep = climb ? Keepers() : new();
        foreach (var (who, relay) in keep)
        {
            var at = SabotageSites[relay];
            if (!who.CanAct || who.ActionsLeft < 2 || GoalMap(at.x, at.y)[who.X, who.Y] <= who.MoveBudget) continue;
            Selected = who; RecomputeMoveCost();
            if (TryMoveTowardTile(who, at.x, at.y)) return true;
        }
        Unit runner = RelayLit && !_litNew ? Runner(_lit).who : null; var seat = MainSite.Floors.Last().Seat;
        foreach (var p in Players)
        {
            if (!p.CanAct || p.IsVip || p == runner || p.Carrying != null || keep.Any(k => k.who == p)) continue;
            if (Enemies.Any(e => e.Alive && e.Active && !Warded(e) && CanTarget(p, e))) continue;       // a fight first
            if (!climb && !ChargeOn && CanHack(p)) { Selected = p; RecomputeMoveCost(); DoHack(); return true; }
            var to = climb || ChargeOn ? seat : NextCut(p.X, p.Y);
            if (to == seat ? Grid.FloorAt(p.X) == Atlas.Top : Util.TileDist(p.X, p.Y, to.x, to.y) <= 1 && Grid.FloorAt(p.X) == Grid.FloorAt(to.x)) continue;
            Selected = p; RecomputeMoveCost();
            if (p.Ammo <= 1 && p.ActionsLeft < 2) { DoReload(); return true; }
            if (TryMoveTowardTile(p, to.x, to.y)) return true;
        }
        return false;
    }
}
