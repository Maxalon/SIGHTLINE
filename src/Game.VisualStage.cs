using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_STAGE=<a,b,...> (screenshots only): put a big board into the states that need looking at.
    ///   place      the squad walks to the main place, scanning on the way      goal   to the first objective
    ///   foes       the nearest pod, awake, a few tiles from the squad          smoke / fire   clouds on both
    ///   held contested taken      the DEFEND zone                              failing stage2 wardback shelled   the finale's ward
    ///   lost       the captive dies: the barracks after a mission that failed
    ///   hunt       a pod that has lost the squad and is after its last known position
    ///   search     that pod, awake and in sight, with the wrong idea        empty  the first soldier has no shot
    ///   patrol noise   the nearest pod, unaware, walking its beat or after a sound
    ///   hover aim  points at a hostile in sight that cannot / can be shot                    carry  the drive in hand
    ///   roof       the first soldier at the edge of a roof, one below it, one behind it, a hostile down in the open
    ///   lookup     the first soldier on the ground, that hostile at the edge      climb  points at a tile up there
    ///   up         the first soldier on the balcony of a floor, one under it, a hostile up there and one outside
    ///   inside     the squad on the ground of that building, that hostile over it    street  outside, a hostile on the balcony
    ///   stair ladder   points at a tile upstairs from the foot of either    floor0 floor1   holds the picture on that floor
    ///   at<n> foe<n>   a tower: the squad on that floor, the next pod on that floor    text   prints the board    clean   no briefing over it
    ///   way<n>     a tower: the squad by the stair up from that floor, pointing at its foot
    ///   peek<n>    a tower: the first soldier at the edge of a hole in that floor, a pod in sight on the floor below
    ///   chase<n>   a tower: the squad on that floor, a pod that knows it at the foot of the stair below, and the enemy turn begins
    ///   ledge ledgeboss   the finale's roof: a grapple aimed at a hostile, or at the boss, at a gap of the parapet    ledgerest   ledgeboss with nothing aimed
    ///   body       the first soldier has the second on the shoulder                freed  the captive is out of the cage    follow  it comes after the squad by itself
    ///   boss bossalone   the named boss in sight, awake and under the pointer; bossalone: the rest of its pod has just been shot
    ///   bosshalf bossback   as boss, a few HP above its hold; bossback: at frame 720 somebody hits it, and it shoots back; bossshell: a WARDEN does; bosswatch: hit in its own side's turn
    ///   stood      the second soldier went down and was patched up
    ///   leave      an EVAC: one aboard, one in the zone, the others far from it
    ///   allin      an EVAC: everybody in the zone, nobody aboard: CALL EVAC is offered
    ///   midtip fintip   the map, the pointer on a node with a mid-boss, or on the last one    finshop   the shop before that one    scan   that card    bought   the shop after a purchase
    ///   noroom     a bonus perk nobody but two can take                  told   the barracks after an event
    ///   frag kill hit      from frame 720 (film it with SIGHTLINE_SHOTSEQ): one at the nearest hostile in sight, or a shot that drops or wounds it
    ///   dowalk domiss docrit dowatched doreload dohunker doheal dodown dofoes dobreak doshotgun dosniper dolmg dosmg   after foes, from frame 720: that one thing (film it)
    ///   dobusy dofury dodead dosmoke doflash doselect doscan dofall dowave   the same: two blasts and six shots four times over with 12 in sight; twelve quick crits; three soldiers die one after the other; ...
    ///   hidefrag   from frame 720: a frag from hiding at a sleeping pod    waits   after follow: the captive told to stay    pass passto   a RESCUE: WHOLE SQUAD pointed past the cage, or at it
    ///   clump      after foes: one of them has a frag, the pointer on a tile beside two of the squad    cook   a frag aimed at one beside a barrel
    ///   lastone    after foes: the last hostile is nearly down and somebody is at half HP    turn<n>   that turn of the mission    nobanner   no banner, no briefing    ghost   that bonus
    ///   mates      as aim, no longer hidden, at a pod that has not fired      rest   the last hostiles are called
    ///   fragpays   after mates: a frag in hand instead       stays goes   one soldier is left out of WHOLE SQUAD; goes: and it is picked (from frame 720)
    ///   setback    as roof, with the soldier standing back from the edge: no shot, and the card says why
    ///   hunkerask  from frame 720: [3] has been pressed once
    ///   arrowon, downbar, letgo  from frame 720: an arrow out of the picture where a hostile stands; somebody down under the bar; the player lets go of the picture
    ///   toofar     SIGHTLINE_TOWER=4: beside a stair, a wall between
    ///   wayon      SIGHTLINE_TOWER=4: one of the squad on the foot of a ladder, the pointer on them
    ///   inbound    homeward, the whole board in view
    ///   arrival    from frame 720 (SIGHTLINE_NEWCONTACT=1, film it): the squad marches and comes upon the mid-boss
    ///   packed     the nearest pod right among the squad, everybody with something to wear    pointed   the same, the pointer on one of them
    ///   underlog underbar   after foes, from frame 720: one of them lies under the log or the action bar, and the second soldier is picked
    ///   pickoff    from frame 720: the second soldier, off the picture, is picked      shotoff darkshot   from frame 720: a hostile off the picture shoots; darkshot: one nobody sees    darkleft: two of them, the one they hit has walked on and is locked on    contact   the march has stopped for one off the picture
    ///   waitfor    from frame 720: WHOLE SQUAD held back by one without actions    toward   a STEAL: the pointer beside the drive, both actions away
    ///   cannot cannotset   from frame 720: WHOLE SQUAD pointed somewhere, one soldier ringed by fire and one bleeding; cannotset: and ordered there
    ///   usedup     a sharpshooter's bar with everything spent       drillend   the TRAINING OP won with one soldier dead
    ///   homeward cleared   a STEAL with the drive in hand and everybody shot: the one who comes after it lands; cleared: and is shot (from frame 720)
    ///   look<n>    a tower, from frame 720: the one nearest to the bar is picked, and the player looks at that floor by the switch
    ///   fallen     after told: a full squad, and eight who fell on this run
    public void DebugStage(string spec)
    {
        foreach (var s in spec.Split(',', StringSplitOptions.RemoveEmptyEntries)) StageOne(s.Trim());
        Selected = Players.FirstOrDefault(p => p.Alive && !p.Downed && !p.IsVip) ?? Selected;
        RecomputeMoveCost();
        if (_stageArm != null) { Selected = _stageArm; RecomputeMoveCost(); Arming = TargetVerbs.First(v => v.Id == _stageVerb); }
        View3D.FrameOnSquad(Grid, Players.Where(p => p.Alive && !p.IsVip).ToList());
        StagePoint();
    }
    /// The pointer on the staged target. The camera is still on its way when the stage is set, so a shot asks again before every frame.
    public void StagePoint() { if (_stageLate != null && ++_stageFrame == 720) { _stageLate(); _stageLate = null; } else if (_stageLate == null && Inp.Feed != null && ++_stageFrame > 724) Inp.Feed = null; if (_stageNode is { } id && Hud.NodeBtns.FirstOrDefault(b => b.Id == id).Rect is { Width: > 0 } nr) Hud.MousePin = new(nr.X + nr.Width / 2, nr.Y + nr.Height / 2); if (_stageTile is { } t) Hud.MousePin = View3D.ToScreen(View3D.TileWorld(t.x, t.y, View3D.AltPublic(Grid.LevelAt(t.x, t.y))), Cam3D); if (_stageHover != null) Hud.MousePin = View3D.MarkerAt(Grid, _stageHover, Cam3D).Plate; }
    int? _stageNode;      // the pointer on that node of the map
    string _stageVerb = "grapple";
    Action _stageLate; int _stageFrame;
    Unit _stageHover, _stageArm; (int x, int y)? _stageTile;

    public void DebugLearn(int pod, Unit p, int x, int y) => Learn(pod, p, x, y);
    List<Unit> StageSquad => Players.Where(p => p.Alive && !p.IsVip).ToList();
    void StagePut(Unit u, int x, int y) { u.X = x; u.Y = y; u.SyncPos(); }

    void StageWalk((int x, int y) to, int stop)
    {
        var squad = StageSquad;
        var map = Grid.CostMap(squad[0].X, squad[0].Y, null, out var from, 99999);
        var end = StageNear(to, stop, squad.Count, map);
        if (end.Count == 0) return;
        foreach (var (x, y) in Grid.ReconstructPath(from, squad[0].X, squad[0].Y, end[0].x, end[0].y))
        { StagePut(squad[0], x, y); View3D.Observe(this); }
        for (int i = 0; i < squad.Count && i < end.Count; i++) StagePut(squad[i], end[i].x, end[i].y);
        View3D.Observe(this);
    }

    /// Free floor the squad can reach, nearest to `at` but at least `stop` tiles off it.
    List<(int x, int y)> StageNear((int x, int y) at, int stop, int n, int[,] map)
    {
        var l = new List<(int x, int y)>();
        for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++)
            if (map[x, y] >= 0 && Grid.IsFloor(x, y) && Util.ChebyDist(x, y, at.x, at.y) >= stop && UnitAt(x, y) == null) l.Add((x, y));
        return l.OrderBy(t => Util.TileDist(t.x, t.y, at.x, at.y)).ThenBy(t => t.x * 100 + t.y).Take(n).ToList();
    }

    void StageOne(string s)
    {
        var squad = StageSquad;
        if (squad.Count == 0) return;
        var c = (squad[0].X, squad[0].Y);
        var map = Grid.CostMap(c.X, c.Y, null, out _, 99999);
        List<Unit> Pod() => Enemies.Where(e => e.Alive && e != Hvt).GroupBy(e => e.PodId)
            .OrderBy(g => g.Min(e => Util.TileDist(e.X, e.Y, c.X, c.Y))).First().ToList();
        switch (s)
        {
            case "place": if (MainSite != null) StageWalk(MainSite.Seat, 1); break;
            case "goal": { var b = View3D.Toward(this); StageWalk(((int)b.X, (int)b.Y), 2); break; }
            case "foes":
            {
                var pod = Pod();
                var at = StageNear(c, 5, 60, map).Where(t => Grid.HasLineOfSight(c.X, c.Y, t.x, t.y)).ToList();
                for (int i = 0; i < pod.Count && i * 3 < at.Count; i++) { StagePut(pod[i], at[i * 3].x, at[i * 3].y); pod[i].Alert = AlertLevel.Alert; }
                break;
            }
            case "smoke":
                Grid.AddSmoke(squad[^1].X, squad[^1].Y, SmokeAnim.Radius, SmokeAnim.Turns);
                if (Enemies.FirstOrDefault(e => e.Alive && e.Active) is { } f) Grid.AddSmoke(f.X, f.Y, SmokeAnim.Radius, SmokeAnim.Turns);
                break;
            case "fire":
                if (StageNear(c, 3, 1, map) is { Count: > 0 } l) Grid.AddFire(l[0].x, l[0].y, 1, Grid.FireTurns);
                break;
            case "held": case "contested": case "taken":
            {
                if (!HoldLive) break;
                var zone = HoldZone.OrderBy(t => Util.TileDist(t.x, t.y, MainSite.Seat.x, MainSite.Seat.y)).ToList();
                foreach (var p in squad) if (InHold(p.X, p.Y) && s == "taken")
                { var o = StageNear(MainSite.Seat, 3, 60, map).First(t => !InHold(t.x, t.y)); StagePut(p, o.x, o.y); }
                if (s != "taken" && !InHold(c.X, c.Y)) StagePut(squad[0], zone[0].x, zone[0].y);
                if (s != "held")
                    foreach (var e in Pod().Take(2))
                    { var t = zone.First(q => UnitAt(q.x, q.y) == null); StagePut(e, t.x, t.y); e.Alert = AlertLevel.Alert; }
                HeldRounds = 2; GroundLeft = s == "taken" ? 1 : 2;
                break;
            }
            case "lastwave": HeldRounds = HoldNeed - 1; _turnCount = 7; BriefLines = null; MaybeWaveTelegraph(); break;      // after held: the round that wins it, and a wave lands with it
            case "lost":       // the captive dies with the first soldier down: MISSION FAILED, the run goes on
                squad[0].Downed = true; squad[0].DownedTurns = 3; CaptiveLocked = false;
                if (Vip != null) { Vip.Hp = 0; Vip.Alive = false; }
                CheckEnd(); break;
            case "alone":      // the squad is down and the freed captive is left: RESCUE
                CaptiveLocked = false; BriefLines = null; if (Vip != null) (Vip.ActionsLeft, Vip.Mobility) = (2, 6); foreach (var p in squad) { p.Hp = 0; p.Downed = true; p.DownedTurns = 3; }
                _stageLate = () => { SelectUnit(Vip); SayAlone(); }; break;
            case "failing": case "stage2": case "wardback": case "burning": case "lastround": case "recut": case "shelled": case "called": case "gotaway": case "onemore":
                for (int i = 0; i < SabotageSites.Count; i++) SabotageBlown.Add(i);
                RelayCut();
                if (s is not ("failing" or "stage2" or "called" or "gotaway" or "onemore") && Hvt != null)      // one at the relay that burns first, the rest at the boss
                {
                    SquadConcealed = false;
                    var post = StageNear(SabotageSites[Math.Max(0, _firstCut)], 1, 30, map)[^1]; if (s == "wardback") post = StageNear(SabotageSites[Math.Max(0, _firstCut)], 4, 1, map)[0]; StagePut(squad[0], post.x, post.y);
                    foreach (var p in squad.Skip(1)) { var t = StageNear((Hvt.X, Hvt.Y), 4, 60, map).First(q => UnitAt(q.x, q.y) == null && Grid.CanSee(q.x, q.y, Hvt.X, Hvt.Y)); StagePut(p, t.x, t.y); }
                    View3D.Observe(this); View3D.FrameOnSquad(Grid, squad.ToList());
                }
                if (s != "failing") WardFalls();
                if (s is "wardback" or "burning" or "lastround" or "recut" or "shelled") EnvDamage(Hvt, 99, "HIT", Pal.Foe);
                if (s is "burning" or "lastround" or "recut") WardFalls();                       // the player's next turn
                if (s == "lastround") { SabotageBlown.Add(LitRelay); RelayCut(); _lift = 2; WardFalls(); }
                if (s == "recut") { int lit = LitRelay; SabotageBlown.Add(lit); RelayCut(lit); }
                if (s == "shelled" && Hvt != null) { GuardSteps(Hvt); WardFalls(); SabotageBlown.Add(LitRelay); RelayCut(LitRelay); EnvDamage(Hvt, 99, "HIT", Pal.Foe); TickSiegeStrikes(); WardFalls(); var at = StageNear(SabotageSites[LitRelay], 1, 9, map)[0]; StagePut(squad[0], at.x, at.y); View3D.Observe(this); View3D.FrameOnSquad(Grid, squad.ToList()); }
                if (s == "called") { _lift = CallFrom; HearCall(); }
                if (s == "onemore") { squad[1].Hp = 2; squad[2].Hp = 0; KillUnit(squad[2]); _lift = 1; WardFalls(); CheckEnd(); }
                if (s == "gotaway") { _lift = 1; WardFalls(); _run.CheckpointUsed = true; CheckEnd(); }
                break;
            case "glimpsed":    // before stage2: the first soldier has had the target in sight and is back with the others
                if (Hvt != null)
                {
                    var (hx, hy) = (squad[0].X, squad[0].Y); var t = StageNear((Hvt.X, Hvt.Y), 4, 60, map).First(q => UnitAt(q.x, q.y) == null && Grid.CanSee(q.x, q.y, Hvt.X, Hvt.Y)); StagePut(squad[0], t.x, t.y); View3D.Observe(this); View3D.TrackSightings(Enemies);
                    StagePut(squad[0], hx, hy); Vision.Stamp += 2; View3D.Observe(this); View3D.TrackSightings(Enemies); Console.WriteLine($"STAGE glimpsed {View3D.SightingOf(Hvt)}");
                }
                break;
            case "hunt":
            {
                foreach (var e in Pod()) { e.Alert = AlertLevel.Alert; Learn(e.PodId, squad[^1], squad[^1].X, squad[^1].Y); }
                View3D.Observe(this);
                var end = StageNear(c, 7, 200, map).Where(t => !Enemies.Any(e => e.Alive && Grid.HasLineOfSight(e.X, e.Y, t.x, t.y))).ToList();
                foreach (var p in squad) if (end.Count > 0) { var t = StageNear(end[0], 0, 1, map)[0]; StagePut(p, t.x, t.y); }
                break;
            }
            case "allin":
                Objective = Objective.Evac; if (!ExtractionLive) { Console.WriteLine("STAGE no extraction here"); break; }
                foreach (var (u, t) in squad.Zip(EvacZone.Where(t => UnitAt(t.x, t.y) == null).ToList())) StagePut(u, t.x, t.y);
                break;
            case "leave":
            {
                Objective = Objective.Evac; if (!ExtractionLive) { Console.WriteLine("STAGE no extraction here"); break; }
                var zone = EvacZone.Where(t => UnitAt(t.x, t.y) == null).ToList(); StagePut(squad[0], zone[0].x, zone[0].y); StagePut(squad[1], zone[1].x, zone[1].y);
                Selected = squad[1]; DoBoard(); BriefLines = null; BriefTimer = 0f; View3D.Observe(this); (squad[0], squad[1]) = (squad[1], squad[0]); break;
            }
            case "midtip": case "fintip": case "finshop": case "lateshop":
            {
                var to = _run.Map.Where(n => s == "lateshop" ? n.Mission == 9 : s != "midtip" ? n.Kind == NodeKind.Boss : Bosses.MidLine(_run, n) != null).OrderBy(n => n.Mission).First(); var from = _run.Map.First(n => n.Next.Contains(to.Id));
                _run.MapPos = from.Id; _run.Mission = from.Mission; _run.CurrentCard = from.Card; _run.DebriefSurvivors(); _run.PendingPerks.Clear(); _run.PendingSpecs.Clear(); _run.BoonOffer.Clear();
                _shopDone = s is not ("finshop" or "lateshop"); if (!_shopDone) { _run.Intel = 40; _run.Squad[0].Wound = 1; _run.Squad[1].Wound = 2; _run.Squad[1].Benched = true; RefreshShopOffer(); } Phase = Phase.Barracks; _stageNode = to.Id; break;
            }
            case "supplytip": case "gift": case "giftshop":      // the SUPPLY node under the pointer; what it gives a squad with nothing to heal, on the debrief and in the shop
            {
                var to = _run.Map.Where(n => n.Kind == NodeKind.Supply).OrderBy(n => n.Mission).First(n => _run.Map.Any(p => p.Next.Contains(n.Id))); var at = s == "supplytip" ? _run.Map.First(n => n.Next.Contains(to.Id)) : to;
                _run.MapPos = at.Id; _run.Mission = at.Mission; _run.CurrentCard = at.Card; foreach (var u in _run.Squad) (u.Wound, u.Hp) = (0, u.MaxHp); _run.LastFailed = false;
                _run.DebriefSurvivors(at == to); _run.PendingPerks.Clear(); _run.PendingSpecs.Clear(); _run.BoonOffer.Clear(); _run.Intel = 40; _run.Report.Insert(0, $"Recovered {at.Intel + 4} intel  (total 40)");
                OpenBarracks(); _shopDone = s == "supplytip"; _reportOpen = s == "gift"; if (s == "supplytip") _stageNode = to.Id; break;
            }
            case "bought":
            {
                DebugShop(); _run.Intel = 60; int it = ShopSlots().First(i => GearOf(i) != UpId.None && _run.Squad.Any(q => Gear.Takes(q, GearSlot.ModA, GearOf(i))));
                BuyFor(it, _run.Squad.First(q => Gear.Takes(q, GearSlot.ModA, GearOf(it))), GearSlot.ModA); ArmoryMode = false; break;
            }
            case "noroom":
                DebugBonusPerk(); foreach (var p in PerkDef.All.Take(Run.TalentCap)) squad[1].Perks.Add(p);
                foreach (var p in PerkDef.All.Take(Run.TalentCap - 1)) _run.Squad[2].Perks.Add(p);
                _run.PendingPerks.Add(new PerkOffer { Unit = _run.Squad[2], A = Perk.Tank, B = Perk.LockOn }); break;
            case "scan": DebugSynergyOffer("spec"); _run.PendingSpecs[0].VA = UpId.ScanPulse; break;
            case "told": DebugEvent(); _run.MapPos = _eventNode.Id; _eventNode.Kind = NodeKind.Event; _run.Report.Add("AN OLD LINE of the mission before"); ResolveEvent(0); _run.PendingPerks.Clear(); break;
            case "arrival":     // with SIGHTLINE_NEWCONTACT=1 and SIGHTLINE_SHOTSEQ: from frame 720 the squad marches and comes upon the mid-boss
            {
                if (Enemies.FirstOrDefault(e => e.Alive && Bosses.Is(e) && !e.IsBoss) is not { } b) { Console.WriteLine($"STAGE {s}: not here"); break; }
                foreach (var e in Enemies) if (e != b) e.Alive = false; b.Alert = AlertLevel.Unaware; _midMet = false; BriefLines = null; BannerTimer = 0f; _answersMet.UnionWith(AnswersHere);
                StagePut(b, Grid.W - 1, Grid.H - 1); View3D.Observe(this); var off = StageNear(c, 6, 400, map).FirstOrDefault(t => Vision.At(t.x, t.y) == Vision.Unseen); if (off != default) StagePut(b, off.x, off.y);
                _stageLate = () => { View3D.Zoom = MathF.Max(View3D.Zoom, 2.6f); SquadPicked = true; MarchClick(b.X, b.Y); RequestEndTurn(); }; break;
            }
            case "terms": case "terms4":        // the words of a fight: doctrines (two, or four), a bounty in sight, one hostile that flees and one that wavers
            {
                foreach (var d in new[] { Boon.Fortified, Boon.Scavenger, Boon.Terror, Boon.Reclaimer }.Take(s == "terms" ? 2 : 4)) if (!_run.ActiveBoons.Contains(d)) _run.ActiveBoons.Add(d);
                SquadConcealed = false; var foes = Enemies.Where(e => e.Alive && !Bosses.Is(e)).Take(3).ToList(); var home = (squad[0].X, squad[0].Y);
                foreach (var e in foes) { var t = StageNear(home, 6, 90, map).FirstOrDefault(q => UnitAt(q.x, q.y) == null && Grid.CanSee(q.x, q.y, home.X, home.Y) && Util.TileDist(q.x, q.y, home.X, home.Y) > 3); if (t != default) StagePut(e, t.x, t.y); e.Alert = AlertLevel.Alert; }
                (Secondary, SecondaryFailed, BountyTarget) = (SecondaryKind.Bounty, false, foes[0]); foes[1].Routed = 2; View3D.Observe(this); View3D.FrameOnSquad(Grid, squad.ToList());
                BriefLines = null; BriefTimer = 0f; _stageHover = foes[1]; break;
            }
            case "stood": squad[1].WasDownedThisMission = true; squad[1].Hp = 5; break;
            case "porter": case "boss": case "bossalone": case "bosshalf": case "bossback": case "bossshell": case "bosswatch":
            {
                if (Enemies.FirstOrDefault(e => e.Alive && (s == "porter" ? e.Cls == "DOORMAN" : Bosses.Is(e))) is not { } b) { Console.WriteLine($"STAGE {s}: not here"); break; }
                SquadConcealed = false; ActivatePod(b.PodId);
                foreach (var p in squad) { var t = StageNear((b.X, b.Y), 5, 90, map).FirstOrDefault(q => UnitAt(q.x, q.y) == null && Grid.CanSee(q.x, q.y, b.X, b.Y)); if (t != default) StagePut(p, t.x, t.y); }
                View3D.Observe(this); View3D.FrameOnSquad(Grid, squad.ToList());
                if (s == "bossalone") foreach (var m in Enemies.Where(e => e.PodId == b.PodId && e != b).ToList()) { m.Hp = 0; KillUnit(m); }
                if (s == "bossshell") { b.Name = "WARDEN"; b.HasShieldArc = b.RagesTwice = false; b.HasSiege = true; }
                if (s is "bosshalf" or "bossback" or "bossshell" or "bosswatch") b.Hp = Bosses.Mark(b) + 7;
                if (s is "bossback" or "bossshell") { b.Aim = 200; _stageLate = () => Enqueue(new ShotAnim(squad[0], b, new ShotResult { Hit = true, Damage = 12, Odds = Combat.ComputeOdds(Grid, squad[0], b) }), Team.Player); }
                if (s == "bosswatch") _stageLate = () => { EndPlayerTurn(); Enqueue(new ShotAnim(squad[0], b, new ShotResult { Hit = true, Damage = 12, Odds = Combat.ComputeOdds(Grid, squad[0], b) }, reaction: true), Team.Player); };
                BriefLines = null; BriefTimer = 0f; _stageHover = b; break;
            }
            case "endkill": case "endboss": case "endwipe": case "endover":        // from frame 720 the blow that ends it: the last hostile, the boss, the last soldier (endover: with no second try left)
            {
                if (s == "endover") { _run.CheckpointUsed = true; s = "endwipe"; }
                View3D.Observe(this); SquadConcealed = false; BriefLines = null; BriefTimer = 0f; BannerTimer = 0f;
                var foe = s == "endboss" ? Hvt ?? Enemies.Find(e => e.Alive && Bosses.Is(e)) : Enemies.Where(e => e.Alive && Vision.Shows(e)).OrderBy(e => Util.TileDist(e.X, e.Y, c.X, c.Y)).FirstOrDefault();
                if (foe == null) { Console.WriteLine($"STAGE {s}: nobody"); break; }
                var gun = squad.OrderBy(p => Util.TileDist(p.X, p.Y, foe.X, foe.Y)).First();
                _stageLate = () =>
                {
                    foreach (var u in s == "endkill" || s == "endboss" && Objective != Objective.Decapitate ? Enemies.Where(e => e.Alive && e != foe).ToList() : s == "endwipe" ? squad.Where(p => p != gun).ToList() : new()) { for (int i = 0; i < 3 && u.Alive; i++) { u.Hp = 0; u.WasDownedThisMission = true; KillUnit(u); } }
                    Fx.Particles.Clear(); Fx.Texts.Clear(); Scorches.Clear(); HitStop = 0f; DeathFlash = 0f;
                    var (a, d) = s == "endwipe" ? (foe, gun) : (gun, foe); d.WasDownedThisMission = true; d.Hp = 1; Pressure = 0;
                    Enqueue(new ShotAnim(a, d, new ShotResult { Hit = true, Damage = 9, Odds = Combat.ComputeOdds(Grid, a, d) }), a.Team);
                };
                break;
            }
            case "dobusy": case "dofury": case "dodead": case "dosmoke": case "doflash": case "doselect": case "doscan": case "dofall": case "dowave": case "doturn": case "dowatch": case "dofoefrag": case "dodarkfrag":      // after foes, from frame 720, as dowalk
            {
                View3D.Observe(this); BriefLines = null; SquadConcealed = false; var gun = squad[0]; var near = StageNear(c, 4, 400, map).Where(t => Grid.HasLineOfSight(c.X, c.Y, t.x, t.y)).ToList();
                var foe = Enemies.Where(e => e.Alive && Vision.Shows(e)).OrderBy(e => Util.TileDist(e.X, e.Y, c.X, c.Y)).FirstOrDefault(); if (foe == null) { Console.WriteLine("STAGE nobody in sight"); break; }
                void Shoot(Unit by, Unit at, bool hit, bool crit, int dmg, bool quick = false) => Enqueue(new ShotAnim(by, at, new ShotResult { Hit = hit, Crit = crit, Damage = dmg, Odds = Combat.ComputeOdds(Grid, by, at) }) { Quick = quick }, by.Team);
                if (s is "dobusy" or "dofury")
                {
                    while (Enemies.Count(e => e.Alive) < 12) Enemies.Add(foe.Ghost()); int i = 0;
                    foreach (var e in Enemies.Where(e => e.Alive).Take(12)) { if (i * 2 < near.Count) StagePut(e, near[i * 2].x, near[i * 2].y); i++; e.Alert = AlertLevel.Alert; e.Hp = e.MaxHp = 99; }
                    foreach (var p in squad) p.Hp = p.MaxHp = 99; View3D.Observe(this);
                }
                var foes = Enemies.Where(e => e.Alive).ToList(); int drop = -1; (int x, int y, int dx, int dy) lip = default;
                if (s == "dofall")
                    for (int k = 0; k < Grid.W * Grid.H * 4; k++) { int x = k / 4 % Grid.W, y = k / 4 / Grid.W; var (dx, dy) = (k % 4) switch { 0 => (1, 0), 1 => (-1, 0), 2 => (0, 1), _ => (0, -1) }; if (Grid.IsFloor(x, y) && Grid.InBounds(x - dx, y - dy) && Grid.IsFloor(x - dx, y - dy) && Grid.Push(x, y, dx, dy, out int down) && down > drop && down > 0) { drop = down; lip = (x, y, dx, dy); } }
                if (s == "dofall") { if (drop < 0) { Console.WriteLine("STAGE nowhere to fall"); break; } StagePut(foe, lip.x, lip.y); StagePut(gun, lip.x - lip.dx, lip.y - lip.dy); View3D.Observe(this); }
                _stageLate = s switch
                {
                    // two blasts and six shots, four times over
                    "dobusy" => () => { for (int r = 0; r < 4; r++) for (int i = 0; i < 8; i++) { var at = foes[(r * 5 + i * 3) % foes.Count]; if (i % 4 == 1) Enqueue(new GrenadeAnim(squad[i % squad.Count], at.X, at.Y), Team.Player); else if (i % 2 == 0) Shoot(squad[i % squad.Count], at, i != 4, i == 2, 1); else Shoot(at, squad[i % squad.Count], i != 7, false, 1); } },
                    "dofury" => () => { for (int i = 0; i < 12; i++) Shoot(gun, foes[i % foes.Count], true, true, 1, true); },
                    "dodead" => () => { foreach (var d in squad.Skip(1).Take(3)) { d.Downed = true; d.Hp = 0; d.WasDownedThisMission = true; } foreach (var d in squad.Skip(1).Take(3)) Shoot(foe, d, true, false, 1); },
                    "dowatch" => () => { Selected = gun; Fx.Show(gun, Hands.Watch); gun.OnOverwatch = true; }, "dofoefrag" => () => Enqueue(new GrenadeAnim(foe, gun.X, gun.Y), Team.Enemy),
                    "dodarkfrag" => () => { var t = StageNear((foe.X, foe.Y), 2, 200, map).First(q => Vision.At(q.x, q.y) != Vision.Visible); StagePut(foe, t.x, t.y); View3D.Observe(this); Enqueue(new GrenadeAnim(foe, gun.X, gun.Y), Team.Enemy); },
                    "dosmoke" => () => Enqueue(new SmokeAnim(gun, foe.X, foe.Y), Team.Player), "doflash" => () => Enqueue(new FlashAnim(gun, foe.X, foe.Y), Team.Player),
                    "doselect" => () => SelectUnit(squad[1]), "doscan" => () => { gun.Ups.Add(UpId.ScanPulse); gun.ResetVerbs(); Selected = gun; IssueScan(gun); },
                    "dofall" => () => Enqueue(new ShoveAnim(gun, foe, lip.dx, lip.dy), Team.Player),
                    "dowave" => () => { int i = 0; foreach (var t in near.Where((_, k) => k % 7 == 3).Take(3)) { var e = foe.Ghost(); StagePut(e, t.x, t.y); Enemies.Add(e); Fx.Burst(e.Pos, Pal.Foe, 14, 160f, 0.5f, 3f, true); Fx.Show(e, Hands.Arrive); i++; } RefreshCombatRoster(); ShowBanner($"{i} HOSTILES INBOUND - EXTRACTION SIDE", true, Audio.CueFor(Audio.GameEvent.Reinforce)); },
                    _ => StartPlayerTurn,
                };
                break;
            }
            case "slips":       // from frame 720 a hostile in sight steps behind something: its mark has to lie where it went
            {
                var foe = Enemies.Where(e => e.Alive).OrderByDescending(Bosses.Is).First(); foe.Alert = AlertLevel.Alert; foreach (var e in Enemies) if (e != foe) e.Alive = false; View3D.Observe(this);
                var from = StageNear(c, 4, 200, map).SelectMany(t => StageNear(t, 1, 8, map).Where(q => Util.ChebyDist(t.x, t.y, q.x, q.y) == 1 && Grid.CanSee(t.x, t.y, q.x, q.y) && Vision.At(t.x, t.y) == Vision.Visible && Vision.At(q.x, q.y) != Vision.Visible).Select(q => (t, q))).FirstOrDefault();
                if (from == default) { Console.WriteLine("STAGE slips: no such tile"); break; }
                StagePut(foe, from.t.x, from.t.y); View3D.Observe(this); SquadConcealed = false; BriefLines = null; BriefTimer = 0f; _stageLate = () => EnqueuePath(foe, new List<(int x, int y)> { from.q }, Team.Enemy); break;
            }
            case "frag": case "kill": case "hit":
            {
                View3D.Observe(this);
                if (Enemies.Where(e => e.Alive && Vision.Shows(e)).OrderBy(e => Util.TileDist(e.X, e.Y, c.X, c.Y)).FirstOrDefault() is not { } foe) { Console.WriteLine("STAGE nobody in sight"); break; }
                int dmg = s == "kill" ? foe.Hp : 1;
                _stageLate = s == "frag" ? () => Enqueue(new GrenadeAnim(squad[0], foe.X, foe.Y), Team.Player)
                    : () => Enqueue(new ShotAnim(squad[0], foe, new ShotResult { Hit = true, Damage = dmg, Odds = Combat.ComputeOdds(Grid, squad[0], foe) }), Team.Player);
                break;
            }
            case "dowalk": case "domiss": case "docrit": case "dowatched": case "doreload": case "dohunker": case "doheal": case "dodown": case "dofoes": case "doshotgun": case "dosniper": case "dolmg": case "dosmg": case "dobreak":      // after foes, from frame 720: that one thing happens (film it)
            {
                View3D.Observe(this); BriefLines = null; SquadConcealed = false; var gun = squad[0];
                if (Enemies.Where(e => e.Alive && Vision.Shows(e)).OrderBy(e => Util.TileDist(e.X, e.Y, c.X, c.Y)).FirstOrDefault() is not { } foe) { Console.WriteLine("STAGE nobody in sight"); break; }
                void Shot(Unit by, Unit at, bool hit, bool crit, int dmg) => Enqueue(new ShotAnim(by, at, new ShotResult { Hit = hit, Crit = crit, Damage = dmg, Odds = Combat.ComputeOdds(Grid, by, at) }), by.Team);
                if (s is "doshotgun" or "dosniper" or "dolmg" or "dosmg") gun.Weapon = Weapon.Make(s == "doshotgun" ? WeaponKind.Shotgun : s == "dosniper" ? WeaponKind.Sniper : s == "dolmg" ? WeaponKind.Lmg : WeaponKind.Smg);
                if (s == "dobreak") for (int dx = -1; dx <= 1; dx++) if (UnitAt(foe.X + dx, foe.Y + 1) == null && Grid.InBounds(foe.X + dx, foe.Y + 1)) { Grid.Tiles[foe.X + dx, foe.Y + 1] = TileType.LowCover; Grid.SetCoverHp(foe.X + dx, foe.Y + 1); }
                _stageLate = s switch
                {
                    "dowalk" or "dowatched" => () => { foreach (var e in Enemies) e.OnOverwatch = s == "dowatched" && e == foe; Selected = gun; RecomputeMoveCost(); var t = StageNear((gun.X, gun.Y), 0, 400, MoveCost).Where(q => MoveCost[q.x, q.y] is > 6 and <= 12).OrderBy(q => s == "dowatched" ? Util.TileDist(q.x, q.y, foe.X, foe.Y) : 0).First(); IssueMove(t.x, t.y); },
                    "domiss" => () => Shot(gun, foe, false, false, 0), "docrit" => () => Shot(gun, foe, true, true, Math.Max(1, foe.Hp - 1)),
                    "doreload" => () => { Selected = gun; gun.Ammo = 0; DoReload(); }, "dohunker" => () => { Selected = gun; DoHunker(); },
                    "doheal" => () => { squad[1].Hp = 1; Enqueue(new HealAnim(gun, squad[1]), Team.Player); }, "dodown" => () => Shot(foe, gun, true, false, gun.Hp), "dobreak" => () => Enqueue(new GrenadeAnim(gun, foe.X, foe.Y), Team.Player),
                    "dofoes" => EndPlayerTurn, _ => () => Shot(gun, foe, true, false, 1),
                };
                break;
            }
            case "hidefrag":   // the squad hidden, a sleeping pod in a cluster near it, and from frame 720 the first soldier's frag
            {
                var pod = Pod(); if (StageNear(c, 5, 60, map).FirstOrDefault(t => Grid.HasLineOfSight(c.X, c.Y, t.x, t.y)) is var at && at == default) break;
                var by = StageNear(at, 0, pod.Count, map); for (int i = 0; i < by.Count; i++) StagePut(pod[i], by[i].x, by[i].y);
                View3D.Observe(this); SquadConcealed = true; squad[0].Grenades = 1; BriefLines = null; _stageTile = at; _stageArm = squad[0]; _stageVerb = "grenade";
                _stageLate = () => { Selected = squad[0]; Arming = null; _stageTile = null; IssueGrenade(at.x, at.y); }; break;
            }
            case "waitfor":    // from frame 720: WHOLE SQUAD sent on, the rearmost without an action left, and END TURN pressed
                foreach (var e in Enemies.Skip(1)) e.Alive = false; BriefLines = null; SquadConcealed = false; StageWalk((c.X + 8, c.Y), 0); StagePut(squad[^1], c.X, c.Y); View3D.Observe(this);
                _stageLate = () => { squad[^1].ActionsLeft = 0; PickSquad(); var t = StageNear((c.X + 24, c.Y), 0, 1, Grid.CostMap(c.X, c.Y, null, out _, 99999))[0]; MarchClick(t.x, t.y); _walkEnd = -9; RequestEndTurn(); }; break;
            case "cannot": case "cannotset":       // from frame 720: WHOLE SQUAD picked and the pointer some turns off, one soldier in a ring of fire, one bleeding; cannotset: and the order is given
                foreach (var e in Enemies) if (e != (Hvt ?? Enemies[0])) e.Alive = false; BriefLines = null; SquadConcealed = false; squad[2].AddStatus(StatusKind.Bleed, 9);
                for (int x = squad[1].X - 1; x <= squad[1].X + 1; x++) for (int y = squad[1].Y - 1; y <= squad[1].Y + 1; y++) if (Grid.InBounds(x, y) && Grid.IsFloor(x, y) && UnitAt(x, y) == null) Grid.Fire[x, y] = 9;
                View3D.Observe(this); _stageLate = () => { PickSquad(); var t = StageNear((c.X + 10, c.Y), 0, 4, Grid.CostMap(c.X, c.Y, null, out _, 99999)).First(t => PlanMarch(MarchSquad, t, null, true).No == null); if (s == "cannotset") MarchClick(t.x, t.y); else _stageTile = t; }; break;
            case "toward":     // a STEAL: the pointer beside the drive, both actions away
            {
                foreach (var e in Enemies.Skip(1)) e.Alive = false; BriefLines = null; SquadConcealed = false; StageWalk(LootTile, 3); Selected = squad[0]; map = Grid.CostMap(LootTile.x, LootTile.y, null, out _, 99999);
                var off = StageNear(LootTile, 4, 300, map).First(t => map[t.x, t.y] > squad[0].MoveBudget + 3 && map[t.x, t.y] < 2 * squad[0].MoveBudget); StagePut(squad[0], off.x, off.y); View3D.Observe(this);
                map = Grid.CostMap(off.x, off.y, null, out _, 99999); _stageTile = StageNear(LootTile, 1, 8, map).Where(t => Util.ChebyDist(t.x, t.y, LootTile.x, LootTile.y) == 1).MinBy(t => map[t.x, t.y]); break;
            }
            case "ring":       // from frame 720: INTEL on ground nobody has scanned, known higher ground before it, and the pointer on its ring
                BriefLines = null; foreach (var e in Enemies.Skip(1)) e.Alive = false; _stageLate = () =>
                {
                    Vector2 At(int x, int y) => View3D.ToScreen(View3D.TileWorld(x, y, 0f), Cam3D); (CachePresent, CacheTurnsLeft) = (true, 5); PickSquad(); var hud = (x0: 330, x1: 950, y0: 130, y1: 550);
                    var t = StageNear(c, 1, 900, map).Where(t => Vision.At(t.x, t.y) == Vision.Unseen && At(t.x, t.y) is var p && p.X > hud.x0 && p.X < hud.x1 && p.Y > hud.y0 && p.Y < hud.y1).OrderBy(t => View3D.PickTile(Grid, At(t.x, t.y), Cam3D, out int x, out int y) && (x, y) != t ? 0 : 1).FirstOrDefault();
                    (CacheX, CacheY) = t; Hud.MousePin = At(t.x, t.y);
                }; break;
            case "usedup":     // a sharpshooter whose capstone is spent and whose second verb is on its way back
            { var u = squad[0]; u.Cls = "SHARPSHOOTER"; u.Ups.Add(UpId.Pierce); u.Ups.Add(UpId.CertainShot); (u.CapUsed, u.VerbCd, u.AbilityCd) = (true, 2, 1); BriefLines = null; break; }
            case "drillend": BeginTraining(); _anims.Clear(); Players[1].Kills = 2; Players[0].Kills = 1; Players[0].WasDownedThisMission = true; Players[0].Hp = 0; KillUnit(Players[0]); EndTraining(true); break;
            case "waits": BriefLines = null; VipOrdered(Vip.X, Vip.Y); break;      // after follow: the captive told to stay
            case "pass": case "passto":     // a RESCUE: the squad by the cage, the pointer on a tile past it, or on one beside it
            {
                foreach (var e in Enemies) { e.Alive = false; e.Hp = 0; }
                StageWalk((Vip.X, Vip.Y), 4); BriefLines = null; SquadConcealed = true; map = Grid.CostMap(squad[0].X, squad[0].Y, null, out _, 99999);
                var past = StageNear((Vip.X, Vip.Y), s == "pass" ? 4 : 1, 300, map); _stageTile = s == "pass" ? past.Where(t => Util.ChebyDist(t.x, t.y, Vip.X, Vip.Y) <= 5 && Vision.Tile[t.x, t.y] >= Vision.Remembered).DefaultIfEmpty(past[0]).MaxBy(t => map[t.x, t.y]) : past[0]; PickSquad(); break;
            }
            case "hover":
                if (Enemies.Where(e => e.Alive && Vision.Shows(e)).OrderBy(e => CanTarget(squad[0], e)).FirstOrDefault() is { } h) _stageHover = h;
                break;
            case "search":     // in sight, but with only an old idea of where the squad is
                foreach (var e in Pod())
                {
                    e.Alert = AlertLevel.Alert;
                    var t = StageNear(c, 4, 1, map)[0]; Learn(e.PodId, squad[^1], t.x, t.y); Mind(e.PodId).InSight.Clear();
                }
                break;
            case "captive":    // beside the captive, whose floor has been cleared: the way out is next
                if (Vip == null) break;
                foreach (var e in Enemies) if (Grid.FloorAt(e.X) == Grid.FloorAt(Vip.X)) { e.Alive = false; e.Hp = 0; }
                StageWalk((Vip.X, Vip.Y), 1); break;
            case "empty": squad[0].Ammo = 0; break;
            case "three":      // three actions in hand, and the pointer where two of them go
                squad[0].ActionsLeft = 3; map = Grid.CostMap(squad[0].X, squad[0].Y, null, out _, 99999);
                _stageTile = StageNear((squad[0].X, squad[0].Y), 1, 300, map).First(t => map[t.x, t.y] > squad[0].MoveBudget + 1 && map[t.x, t.y] < 2 * squad[0].MoveBudget); break;
            case "dazed": squad[0].AddStatus(StatusKind.Disoriented, 1); break;      // with SIGHTLINE_MOUSEPARK on the OVERWATCH button
            case "strike": case "strikeask": case "strikeaway":       // shells on the way to the first soldier; END TURN has been pressed; and seen from the floor below or above
                var gun1 = Enemies.Find(e => e.Alive && !Vision.Shows(e)) ?? Enemies.First(e => e.Alive); gun1.HasSiege = true; CallStrike(gun1, squad[0].X, squad[0].Y); BriefLines = null;
                if (s == "strikeask") _stageLate = () => { _lastSig = TurnSig; EndTurnArmed = true; }; if (s == "strikeaway") View3D.FloorPin = Math.Max(0, Grid.FloorAt(squad[0].X) - 1); break;
            case "wounded": { var w = squad[^1]; w.Hp = 0; w.Downed = w.Stabilized = true; w.DownedTurns = 9; w.ActionsLeft = 0; break; }      // to be carried
            case "packed": case "pointed":
            {
                var pod = Enemies.Where(e => e.Alive).Take(5).ToList(); SquadConcealed = false; BriefLines = null; foreach (var e in Enemies) if (!pod.Contains(e)) e.Alive = false;
                var at = StageNear(c, 0, 60, map).Where(t => Grid.LevelAt(t.x, t.y) == Grid.LevelAt(c.X, c.Y)).ToList(); int[] place = { 0, 5, 9, 14, 1, 3, 7, 11, 12 }; int k = 0;
                foreach (var u in squad.Take(4).Concat(pod)) { u.X = 0; u.Y = 0; } foreach (var u in squad.Take(4).Concat(pod)) if (k < place.Length && place[k] < at.Count) { StagePut(u, at[place[k]].x, at[place[k]].y); k++; }
                foreach (var e in pod) { e.Alert = AlertLevel.Alert; e.Hp = Math.Max(3, e.MaxHp - 2); }
                pod[0].Marked = true; pod[0].Routed = 1; pod[1].Marked = true; pod[1].AddStatus(StatusKind.Burning, 2); pod[2 % pod.Count].Hunkered = true; pod[2 % pod.Count].AddStatus(StatusKind.Bleed, 2); if (pod.Count > 3) { pod[3].OnOverwatch = true; pod[3].Suppress = 1; }
                squad[1].Shadowed = 2; squad[2 % squad.Count].OnOverwatch = true;
                View3D.Observe(this); RefreshContacts(); if (s == "pointed") _stageHover = pod[0]; break;
            }
            case "underlog": case "underbar": case "pickoff": case "shotoff": case "darkshot": case "darkleft": case "contact": case "noteburns": case "notewire":
            {
                var foe = Enemies.Where(e => e.Alive).OrderBy(e => Util.TileDist(e.X, e.Y, c.X, c.Y)).First(); BriefLines = null; SquadConcealed = false;
                foreach (var e in Enemies) if (e != foe) e.Alive = false;
                if (s is "darkshot" or "darkleft")
                {
                    var gun = Weapon.Make(WeaponKind.Sniper); var at = squad[0];
                    var far = Enumerable.Range(0, Grid.W * Grid.H).Select(k => (x: k % Grid.W, y: k / Grid.W)).Where(t => Grid.IsFloor(t.x, t.y) && UnitAt(t.x, t.y) == null && Util.TileDist(t.x, t.y, at.X, at.Y) is > 12 and <= 20 && Grid.CanSee(t.x, t.y, at.X, at.Y) && !SquadSeesTile(t.x, t.y))
                        .OrderByDescending(t => Util.TileDist(t.x, t.y, at.X, at.Y)).ToList();
                    if (far.Count > 0) { foe.Weapon = gun; StagePut(foe, far[0].x, far[0].y); } else Console.WriteLine("STAGE darkshot: no place out of their sight");
                }
                View3D.Observe(this); for (int i = 0; i < 6; i++) Stats.Log(1, 0, $"{squad[i % squad.Count].Name} > {foe.Name}  GRAZE 1  (6{i}%)", "GRAZE");
                _stageLate = () =>
                {
                    var (who, at) = s switch { "underlog" => (foe, new Vector2(1090, 600)), "underbar" => (foe, new Vector2(700, 715)), "pickoff" => (squad[1], new Vector2(-150, 420)), "shotoff" or "contact" => (foe, new Vector2(1480, 420)), _ => (squad[0], new Vector2(420, 400)) };
                    View3D.Zoom = MathF.Max(View3D.Zoom, 2f); for (int i = 0; i < 3; i++) View3D.DragPan(Grid, at - View3D.MarkerAt(Grid, who, Cam3D).Plate, View3D.PixelsPerUnit(Cam3D));
                    if (s == "darkleft")
                    {
                        var hit = squad[0]; var mate = Mission.Hostile("MATE", "GRUNT", WeaponKind.Rifle, 9, 60, 6, hit.X, hit.Y); Stats.ClearLog();
                        View3D.NoteShot(foe, hit, Turn); foreach (var t in Enumerable.Range(0, Grid.W * Grid.H).Select(k => (x: k % Grid.W, y: k / Grid.W)).Where(t => Util.TileDist(t.x, t.y, hit.X, hit.Y) is > 10 and < 15 && !SquadSeesTile(t.x, t.y)).OrderBy(t => Vector2.Dot(new Vector2(t.x - hit.X, t.y - hit.Y), new Vector2(foe.X - hit.X, foe.Y - hit.Y))).Take(1)) (mate.X, mate.Y) = t;
                        View3D.NoteShot(mate, hit, Turn);
                        var way = Enumerable.Range(0, Grid.W * Grid.H).Select(k => (x: k % Grid.W, y: k / Grid.W)).Where(t => Grid.IsFloor(t.x, t.y) && UnitAt(t.x, t.y) == null && Util.ChebyDist(t.x, t.y, hit.X, hit.Y) == 3 && Grid.CanSee(foe.X, foe.Y, t.x, t.y)).ToList();
                        if (way.Count > 0) StagePut(hit, way[0].x, way[0].y); foe.Cls = "SNIPER"; foe.Answer = AnswerKind.Nest; (foe.LockOn, foe.LockHp) = (hit, foe.Hp); foe.Alert = AlertLevel.Alert;
                        SquadConcealed = true; BreakConcealment(target: hit, seenBy: foe); Stats.Log(Turn, (int)Team.Enemy, "Whoever is still here sets out when this turn ends"); View3D.Observe(this);
                    }
                    else if (s.EndsWith("shot") || s == "shotoff") { Enqueue(new WaitAnim(0.5f), Team.Enemy); Enqueue(new ShotAnim(foe, squad[0], new ShotResult { Hit = true, Damage = 1, Odds = Combat.ComputeOdds(Grid, foe, squad[0]) }), Team.Enemy); }
                    else if (s == "contact") { (_noteFoe, _noteBy) = (foe, Selected); Note("MARCH STOPPED: NEW CONTACT, UNAWARE OF YOU", true); foe.Alert = AlertLevel.Unaware; }
                    else if (s == "noteburns") { var who2 = squad[1]; who2.Hp = Math.Min(who2.Hp, who2.MaxHp - 2); who2.AddStatus(StatusKind.Burning, 3); Grid.Fire[who2.X, who2.Y] = 3; (squad[0].Cls, squad[0].Rank, squad[0].AbilityCd) = ("CORPSMAN", 5, 0); PauseMarch(AilNews(who2) + ". MARCH ON WALKS ON"); Selected = _noteBy = who2; }
                    else if (s == "notewire") Tell($"LIVE WIRE ON THE STAIR TO FLOOR 2: THE MARCH GOES ROUND BY ANOTHER STAIR, 14 TILES MORE. THE FIRST THROUGH IT LOSES {WireDmg} HP");
                    else { Selected = squad[0]; SelectUnit(squad[1]); }
                };
                break;
            }
            case "arrowon": case "downbar": case "letgo":
            {
                BriefLines = null; SquadConcealed = false; var foe = Enemies.First(e => e.Alive); foreach (var e in Enemies) if (e != foe) e.Alive = false; var far = StageNear(c, 16, 1, map); if (far.Count > 0) StagePut(foe, far[0].x, far[0].y);
                void To(Unit u, Vector2 at) { for (int i = 0; i < 3; i++) View3D.DragPan(Grid, at - View3D.MarkerAt(Grid, u, Cam3D).Plate, View3D.PixelsPerUnit(Cam3D)); }
                if (s != "arrowon") foreach (var p in squad) { var t = StageNear((20, 11 + 2 * squad.IndexOf(p)), 0, 1, Grid.CostMap(squad[0].X, squad[0].Y, null, out _, 99999)); if (t.Count > 0) StagePut(p, t[0].x, t[0].y); }
                if (s == "downbar") { (squad[1].Downed, squad[1].Hp) = (true, 0); }
                _stageLate = () =>
                {
                    View3D.Zoom = 2.4f;
                    if (s == "downbar") { Selected = squad[^1]; To(squad[1], new(620, 700)); SelectUnit(squad[0]); }
                    else if (s == "letgo") { Selected = squad[0]; To(squad[0], new(620, 684)); Inp.Feed = new() { Dt = 1f / 60f, Time = Inp.GetTime(), Mouse = new(620, 400) }; Inp.Feed.Held.Add(Raylib_cs.MouseButton.Middle); }
                    else
                    {
                        Selected = squad[0]; To(squad[0], new(-160, 420));
                        var on = Enumerable.Range(0, Grid.W * Grid.H).Select(i => (x: i % Grid.W, y: i / Grid.W)).Where(t => Grid.IsFloor(t.x, t.y)).OrderBy(t => Vector2.Distance(View3D.ToScreen(View3D.TileWorld(t.x, t.y, 0f), Cam3D), new(238, 380))).First();
                        StagePut(foe, on.x, on.y); foe.Alert = AlertLevel.Alert; Vision.Contacts.Add(foe); View3D.Observe(this);
                    }
                };
                break;
            }
            case "toofar":     // SIGHTLINE_TOWER=4: beside a stair with a wall between, somebody awake in sight, the pointer on the stair
            {
                if (Sites.FirstOrDefault(q => q.Upper != null) is not { } b) { Console.WriteLine("STAGE no floor here"); break; }
                BriefLines = null; SquadConcealed = false; Selected = squad[0]; var steps = Enumerable.Range(b.X, b.W).SelectMany(x => Enumerable.Range(b.Y, b.H).Select(y => (x, y))).Where(t => Grid.IsFloor(t.x, t.y) && Grid.LevelAt(t.x, t.y) > 0).ToList();
                foreach (var t in Enumerable.Range(0, Grid.W * Grid.H).Select(i => (x: i % Grid.W, y: i / Grid.W)).Where(t => Grid.IsFloor(t.x, t.y) && Grid.LevelAt(t.x, t.y) == 0 && UnitAt(t.x, t.y) == null && steps.Any(p => Util.ChebyDist(p.x, p.y, t.x, t.y) <= 3)))
                {
                    var way = Grid.CostMap(t.x, t.y, null, out _, 99999); if (steps.Find(p => Util.ChebyDist(p.x, p.y, t.x, t.y) <= 3 && way[p.x, p.y] > squad[0].MoveBudget * 2) is not { x: > 0 } to) continue;
                    StagePut(squad[0], t.x, t.y); View3D.Observe(this); if (Vision.At(to.x, to.y) == Vision.Unseen) StagePut(squad[1], b.Foot.x, b.Foot.y); View3D.Observe(this); var foe = Enemies.First(e => e.Alive); var at = StageNear(t, 5, 1, way); if (at.Count > 0) StagePut(foe, at[0].x, at[0].y); foe.Alert = AlertLevel.Alert; View3D.Observe(this); RefreshContacts();
                    _stageTile = to; _stageLate = () => { RecomputeMoveCost(); BoardAct(to.x, to.y); }; Console.WriteLine($"STAGE toofar {t} to {to}: {way[to.x, to.y]}"); break;
                }
                break;
            }
            case "wayon":      // SIGHTLINE_TOWER=4: one of the squad stands on the foot of a ladder, the pointer on them
            {
                if (Sites.FirstOrDefault(q => q.Upper != null) is not { } b) { Console.WriteLine("STAGE no floor here"); break; }
                BriefLines = null; var foot = b.Ladders[0]; foreach (var p in squad) StagePut(p, foot.x - foot.dx * (1 + squad.IndexOf(p)), foot.y - foot.dy * (1 + squad.IndexOf(p)));
                StagePut(squad[1], foot.x, foot.y); Selected = squad[0]; View3D.Observe(this); _stageTile = (foot.x, foot.y); break;
            }
            case "cork": case "below":      // SIGHTLINE_TOWER=4: the last action of somebody on a stair head, a shot to be had there, and the others below; or only that they are below, for the pointer
            {
                if (TowerWays.Where(q => Grid.FloorAt(q.ox) == 0).ToList() is not { Count: > 0 } ways) { Console.WriteLine("STAGE no floor here"); break; }
                BriefLines = null; SquadConcealed = false; var w = ways[0]; var by = Enemies.First(e => e.Alive && !e.IsBoss); foreach (var e in Enemies) if (e != by) e.Alive = false;
                foreach (var (p, t) in squad.Skip(1).Zip(StageNear((w.ox, w.oy), 0, 60, map).Where(t => Grid.FloorAt(t.x) == 0))) StagePut(p, t.x, t.y); StagePut(squad[0], w.x, w.y); squad[0].ActionsLeft = 1;
                foreach (var t in StageNear((w.x, w.y), 3, 60, map).Where(t => Grid.FloorAt(t.x) == Grid.FloorAt(w.x))) { StagePut(by, t.x, t.y); if (Grid.CanSee(w.x, w.y, t.x, t.y)) break; }
                by.Alert = AlertLevel.Alert; Selected = squad[0]; View3D.Observe(this); if (s == "cork") _stageHover = by; else { StagePut(by, Grid.W - 1, Grid.H - 1); by.Alert = AlertLevel.Unaware; } break;
            }
            case "patch":      // PATCH pressed once, one badly hurt beside the medic and one a little
            {
                var doc = squad.FirstOrDefault(p => p.Cls == "CORPSMAN") ?? squad[0]; doc.Cls = "CORPSMAN"; doc.Rank = Math.Max(1, doc.Rank); doc.AbilityCd = 0; BriefLines = null; int hurt = 0;
                foreach (var (p, t) in squad.Where(p => p != doc).Zip(StageNear((doc.X, doc.Y), 1, 20, map))) { StagePut(p, t.x, t.y); p.Hp = hurt++ switch { 0 => p.MaxHp - 1, 1 => 3, _ => p.MaxHp }; }
                Selected = doc; View3D.Observe(this); View3D.Zoom = 2f; _stageLate = () => DoAction("ability"); break;
            }
            case "surgeempty":   // SURGE in hand over a mate whose gun is empty
            {
                var doc = squad[0]; doc.Cls = "CORPSMAN"; doc.Ups.Add(UpId.Surge); doc.ResetVerbs(); BriefLines = null; var t = StageNear((doc.X, doc.Y), 1, 1, map)[0]; StagePut(squad[1], t.x, t.y); (squad[1].Ammo, squad[1].ActionsLeft) = (0, 0);
                View3D.Observe(this); View3D.Zoom = 2f; (_stageArm, _stageVerb, _stageHover) = (doc, "surge", squad[1]); break;
            }
            case "ownflag": case "ownflagfar":     // from frame 720: the pointer on the flag of the objective, which the first soldier can go to now, or not
            {
                var at = WorkSites.OrderBy(t => Atlas.Floor(t.x)).First(); foreach (var e in Enemies.Skip(1)) e.Alive = false; StageWalk(at, s == "ownflag" ? 4 : 13); BriefLines = null;
                _stageLate = () => { SelectUnit(squad[0]); RecomputeMoveCost(); if (View3D.FlagSpot(at.x, at.y) is { } m) Hud.MousePin = m; }; break;
            }
            case "lastcall": BriefLines = null; SquadConcealed = false; _stageLate = () => { foreach (var e in Enemies.Skip(3)) e.Alive = false; foreach (var e in Enemies) e.Alert = AlertLevel.Unaware; _loud = (squad[0], squad[0].X, squad[0].Y, _turnCount - 1, -1, false); SayRally(); }; break;
            case "scoutold": Vision.Reset(Grid); Vision.Stamp = Turn; View3D.Scout = true; View3D.TrackSightings(Enemies); _turnCount += 3; BriefLines = null; _stageLate = () => { View3D.Zoom = 1f; }; break;      // a scout flight three turns ago
            case "tags":       // the words on the board beside a marker
                squad[0].OnOverwatch = true; squad[1].Pinned = 1; BriefLines = null; View3D.Observe(this); break;
            case "mates":      // the first shot at a pod that has not fired: the card says who may answer
                SquadConcealed = false;
                foreach (var e in Enemies.Where(e => !e.IsBoss && e.Weapon.MaxRange > 5).GroupBy(e => e.PodId).OrderByDescending(p => p.Count()).First().Take(2)) foreach (var (x, y) in StageNear(c, 4, 60, map)) { StagePut(e, x, y); e.Alert = AlertLevel.Alert; if (CanTarget(squad[0], e) && CanTarget(e, squad[0])) break; }
                View3D.Observe(this); RefreshContacts();
                _stageHover = Enemies.Where(e => e.Alive).OrderByDescending(e => MateAnswers(squad[0], e)).First(); break;
            case "matekill": _stageHover.Hp = 4; break;      // after mates: a shot that can kill, so the card says what it costs
            case "fragpays":   // after mates: the same with a frag in hand that can kill
                _stageHover.Hp = 4; squad[0].Grenades = 1; BriefLines = null; _stageTile = (_stageHover.X, _stageHover.Y); _stageArm = squad[0]; _stageVerb = "grenade"; break;
            case "lance":     // a PIERCE in hand, the pointer on the second of three on its line, each behind one wall more; nobody sees the third
            {
                var u = squad[0]; u.Cls = "SHARPSHOOTER"; u.Weapon = Weapon.Make(WeaponKind.Sniper); u.Ammo = 3; u.Ups.Add(UpId.Pierce); u.ResetVerbs(); BriefLines = null; SquadConcealed = false; int x0 = Grid.W / 2 - 6, y0 = Grid.H / 2;
                for (int x = x0 - 2; x <= x0 + 13; x++) for (int y = y0 - 4; y <= y0 + 4; y++) { Grid.Tiles[x, y] = TileType.Floor; Grid.Height[x, y] = 0; Grid.Barrel[x, y] = false; Grid.EdgeV[x, y] = Grid.EdgeH[x, y] = EdgeKind.None; }
                for (int y = y0 - 2; y <= y0 + 2; y++) Grid.SetEdgeV(x0 + 4, y, EdgeKind.High);
                for (int y = 0; y < Grid.H; y++) { Grid.Tiles[x0 + 8, y] = Grid.Tiles[x0 + 9, y] = TileType.Floor; Grid.SetEdgeV(x0 + 9, y, EdgeKind.High); }
                StagePut(u, x0, y0); int n = 0; foreach (var m in squad.Skip(1).Take(3)) StagePut(m, x0 + 1 + 3 * n, y0 + (n++ % 2 == 0 ? -3 : 3));
                var foes = Enemies.Where(e => e.Alive).Take(3).ToList(); foreach (var e in Enemies) if (!foes.Contains(e)) e.Alive = false; n = 0; foreach (var e in foes) { StagePut(e, x0 + new[] { 2, 6, 11 }[n++], y0); e.Alert = AlertLevel.Alert; }
                View3D.Observe(this); foreach (var e in foes.Take(2)) e.Scanned = 2; RefreshContacts(); (_stageArm, _stageVerb, _stageHover) = (u, "pierce", foes[1]); break;
            }
            case "stays": case "goes":     // one was left out of WHOLE SQUAD, seen before and after it is picked again
                BriefLines = null; _stay.Add(squad[1]); _stageLate = () => { if (s == "goes") PickSquad(); }; break;
            case "rest":       // the real call: one pod knows the squad, another sleeps, and few stand
                SquadConcealed = false; BriefLines = null; foreach (var e in Enemies.OrderBy(e => e.PodId).Skip(RallyAt)) { e.Alive = false; e.Hp = 0; }
                var caller = Enemies.First(e => e.Alive && e.PodId >= 0); if (Enemies.Last(e => e.Alive) is var sleeper && sleeper != caller) (sleeper.PodId, sleeper.Alert) = (60, AlertLevel.Unaware); foreach (var e in Enemies.Where(e => e.PodId == caller.PodId)) e.Alert = AlertLevel.Alert; Learn(caller.PodId, squad[0], c.X, c.Y);
                _stageLate = () => { _called.Clear(); SayRally(); }; break;
            case "aim":
                if (Enemies.FirstOrDefault(e => e.Alive && Vision.Shows(e) && CanTarget(squad[0], e)) is { } a) _stageHover = a;
                break;
            case "patrol": case "noise":
                foreach (var e in Pod())
                {
                    e.Alert = AlertLevel.Unaware;
                    var b = _beats[e.PodId] = new Beat(); b.Points.Add((e.X, e.Y));
                    if (s == "noise") b.Noise = c;
                }
                break;
            case "peak":     // the first soldier on the highest ground there is
            {
                var top = (from tx in Enumerable.Range(0, Grid.W) from ty in Enumerable.Range(0, Grid.H)
                    where Grid.IsFloor(tx, ty) && map[tx, ty] >= 0 && UnitAt(tx, ty) == null orderby -Grid.Height[tx, ty] select (tx, ty)).First();
                StageWalk(top, 0); View3D.FrameOnSquad(Grid, new() { squad[0] }); Console.WriteLine($"STAGE peak level {Grid.Height[top.tx, top.ty]}");
                break;
            }
            case "roof": case "lookup": case "climb": case "setback":
            {
                if (!Grid.Levels) break;
                var site = Sites.FirstOrDefault(q => q.Roof); if (site == null) break;
                int x0 = site.Tiles.Min(t => t.x), x1 = site.Tiles.Max(t => t.x), y0 = site.Tiles.Min(t => t.y), y1 = site.Tiles.Max(t => t.y), mx = (x0 + x1) / 2;
                (int x, int y) Free(int x, int y, int h) => (from a in Enumerable.Range(0, Grid.W) from b in Enumerable.Range(0, Grid.H)
                    where Grid.IsFloor(a, b) && Grid.Height[a, b] == h && Grid.Ways[a, b] == WayUp.None && UnitAt(a, b) == null && map[a, b] >= 0
                    orderby Util.TileDist(a, b, x, y) select (a, b)).First();
                StageWalk((mx, y1 + 2), 0); foreach (var (x, y) in new[] { (x1 + 2, y1), (x1 + 2, y0 - 1), (mx, y0 - 2), (x0 - 2, y0), (x0 - 2, y1 + 1) }) { var w = Free(x, y, 0); StagePut(squad[^1], w.x, w.y); View3D.Observe(this); }
                var pod = Pod(); foreach (var e in pod) e.Alert = AlertLevel.Alert;
                if (s == "climb") { var t = Free(mx, y1, 2); _stageTile = t; var q = Free(mx, y1 + 3, 0); StagePut(squad[0], q.x, q.y); View3D.Observe(this); break; }
                var top = Free(mx, y1, 2); if (s == "setback") top = Free(mx, (y0 + y1) / 2, 2);
                Unit up = s != "lookup" ? squad[0] : pod[0], down = s != "lookup" ? pod[0] : squad[0];
                StagePut(up, top.x, top.y);
                var d = Free(mx + 1, y1 + 4, 0); StagePut(down, d.x, d.y);
                var bk = Free(mx, y0 - 1, 0); StagePut(squad[1], bk.x, bk.y);
                if (squad.Count > 2) { var b2 = Free(x1 - 1, y0, 2); StagePut(squad[2], b2.x, b2.y); }
                if (pod.Count > 1) { var b3 = Free(x0 + 1, y0 - 2, 0); StagePut(pod[1], b3.x, b3.y); }
                View3D.Observe(this); _stageHover = pod[0];
                break;
            }
            case "up": case "inside": case "stair": case "street": case "ladder":
            {
                if (Sites.FirstOrDefault(q => q.Upper != null) is not { } b) { Console.WriteLine("STAGE no floor here"); break; }
                var u = b.Upper; var used = new HashSet<(int, int)>();
                (int x, int y) Near(IEnumerable<(int x, int y)> of, (int x, int y) at)
                {
                    var t = of.Where(q => Grid.IsFloor(q.x, q.y) && !b.OnStair(q.x, q.y) && UnitAt(q.x, q.y) == null).OrderBy(q => Util.TileDist(q.x, q.y, at.x, at.y)).ThenBy(q => q.x * 100 + q.y).First();
                    return t;
                }
                var street = from tx in Enumerable.Range(1, Grid.W - 2) from ty in Enumerable.Range(1, Grid.H - 2) where SiteAt(tx, ty) == null && Grid.Height[tx, ty] == 0 select (tx, ty);
                var l0 = b.Ladders[0]; var land = b.Over(l0.x + l0.dx, l0.y + l0.dy); var head = (b.High.x + b.Dir.x, b.High.y + b.Dir.y);
                StageWalk(b.Foot, 0); View3D.Observe(this);
                if (s != "street") { StagePut(squad[0], b.Over(head.Item1, head.Item2).x, head.Item2); View3D.Observe(this); }
                var pod = Pod(); foreach (var e in pod) e.Alert = AlertLevel.Alert;
                var far = Near(u.Tiles, (u.X + (b.Seat.x < b.X + b.W / 2 ? b.W : 0), b.Y));
                var foot = (l0.x - l0.dx * 3, l0.y - l0.dy * 3);
                if (s == "up")
                {
                    var at = Near(u.Tiles, land); StagePut(squad[0], at.x, at.y); StagePut(squad[1], b.Foot.x, b.Foot.y);
                    if (squad.Count > 2) { var o = Near(street, foot); StagePut(squad[2], o.x, o.y); }
                    StagePut(pod[0], far.x, far.y); if (pod.Count > 1) { var o = Near(street, (l0.x - l0.dx * 5, l0.y - l0.dy * 5 + 2)); StagePut(pod[1], o.x, o.y); }
                }
                else
                {
                    var spots = s == "ladder" || s == "street" ? street : b.Tiles; var at = s == "ladder" ? (l0.x - l0.dx, l0.y - l0.dy) : s == "street" ? foot : b.Foot;
                    foreach (var p in squad) { var o = Near(spots, at); StagePut(p, o.x, o.y); }
                    if (s == "inside") StagePut(pod[0], far.x, far.y);
                    if (s == "street") { var w = Near(u.Tiles, land); StagePut(pod[0], w.x, w.y); }
                    if (s is "stair" or "ladder") _stageTile = Near(u.Tiles.Where(q => Util.ChebyDist(q.x, q.y, squad[0].X, squad[0].Y) >= 2 && q != land), s == "stair" ? (u.Doors[0].x, u.Doors[0].y) : land);
                }
                View3D.Observe(this);
                break;
            }
            case "ledge": case "ledgeboss": case "ledgerest":       // the finale's roof, or the floor of an ordinary tower that has such an edge: an assault beside a hostile that stands at a gap, another soldier at the next one
            {
                if (!Ledges().Any()) { Console.WriteLine("STAGE no ledge here"); break; }
                int lf = RoofFight ? Atlas.Top : Ledges().Max(l => Grid.FloorAt(l.x)); StageOne("at" + lf); SquadConcealed = false;
                var who = squad.FirstOrDefault(p => p.Ability == AbilityKind.Grapple) ?? squad[0]; who.AbilityCd = 0;
                var foe = s == "ledge" ? Enemies.Where(e => e.Alive && e != Hvt).OrderBy(e => Math.Abs(Grid.FloorAt(e.X) - lf)).First() : Hvt;
                if (foe == Hvt) { for (int i = 0; i < SabotageSites.Count; i++) SabotageBlown.Add(i); RelayCut(); _failing = false; _wardFell = 1; StartLift(); }
                bool Open(int x, int y) => Grid.IsFloor(x, y) && (UnitAt(x, y) is not { } o || o == who || o == foe);
                var at = Ledges(lf).ToList(); var l1 = at.OrderBy(l => l.dx == 0).ThenBy(l => s == "ledge" ? l.dx : -l.dx).First(l => Open(l.x, l.y) && Open(l.x - l.dx, l.y - l.dy)); var l2 = at.LastOrDefault(l => (l.x, l.y) != (l1.x, l1.y) && Open(l.x, l.y));
                StagePut(foe, l1.x, l1.y); StagePut(who, l1.x - l1.dx, l1.y - l1.dy); if (l2 != default) StagePut(squad.First(p => p != who), l2.x, l2.y); foe.Alert = AlertLevel.Alert;
                View3D.Observe(this); Selected = who; BriefLines = null; if (s != "ledgerest") (_stageHover, _stageArm) = (foe, who); break;
            }
            case "clean": BriefLines = null; break;
            case "hunkerask": _stageLate = AskHunker; break;      // from frame 720: [3] pressed once
            case "text": Console.WriteLine(BoardText()); break;
            case "clump":      // after foes: the nearest one in sight has a frag, and the pointer is on a tile between two of the squad
            {
                View3D.Observe(this); if (Enemies.FirstOrDefault(e => e.Alive && Vision.Shows(e)) is not { } e) break;
                foreach (var o in Enemies.Where(o => o != e && o.Active).ToList()) { o.Alive = false; o.Hp = 0; }
                e.Grenades = 1; var far = StageNear(c, 6, 1, map)[0]; StagePut(e, far.x, far.y); View3D.Observe(this);
                RecomputeMoveCost(); var t = StageNear((squad[1].X, squad[1].Y), 1, 8, map).OrderByDescending(q => q.y).First(); var by = StageNear(t, 1, 1, map)[0]; StagePut(squad[2], by.x, by.y); BriefLines = null; _stageTile = t; Console.WriteLine($"STAGE {ClumpWord(squad[0], t.x, t.y) ?? "no clump"}"); break;
            }
            case "cook":       // after foes: a frag in hand, a hostile under the pointer and a barrel beside it; with "cook,cook" a second barrel
            {
                View3D.Observe(this); if (Enemies.FirstOrDefault(e => e.Alive && Vision.Shows(e)) is not { } e) break;
                foreach (var t in StageNear((e.X, e.Y), 1, 9, map).Where(t => !Grid.IsBarrel(t.x, t.y)).Take(1)) Grid.Barrel[t.x, t.y] = true;
                squad[0].Grenades = 1; BriefLines = null; _stageTile = (e.X, e.Y); _stageArm = squad[0]; _stageVerb = "grenade"; break;
            }
            case "fragwall":   // after foes and cook: low and high cover round the hostile, to see which of it the frag breaks
                if (_stageTile is { } hub) { int n = 0; foreach (var t in StageNear(hub, 1, 9, map).Concat(StageNear(hub, 2, 9, map)).Where(t => UnitAt(t.x, t.y) == null && !Grid.IsBarrel(t.x, t.y)).Take(5)) { bool high = n++ % 2 == 1; Grid.Tiles[t.x, t.y] = high ? TileType.HighCover : TileType.LowCover; Grid.SetCoverHp(t.x, t.y); } } break;
            case "lastone":    // after foes: one hostile left with a wound to die of, one of the squad at half HP, a corpsman beside them
                foreach (var e in Enemies.Where(e => e.Alive).OrderByDescending(e => Vision.Shows(e) && CanTarget(squad[0], e)).Skip(1).ToList()) { e.Alive = false; e.Hp = 0; }
                squad[1].Hp = squad[1].MaxHp / 2; squad[2].Cls = "CORPSMAN"; squad[2].Rank = 3; foreach (var e in Enemies.Where(e => e.Alive)) { e.Hp = 2; e.HvtGuarded = false; var n = StageNear((squad[0].X, squad[0].Y), 4, 1, map)[0]; StagePut(e, n.x, n.y); } View3D.Observe(this); BriefLines = null; break;
            case ['t', 'u', 'r', 'n', _]: _turnCount = s[^1] - '0'; MaybeWaveTelegraph(); break;
            case "tip": BriefLines = null; _tipCooldown = 0f; CalloutText = null; UpdateFieldTips(0f); break;     // with SIGHTLINE_TIP=<bit>
            case "demo": Secondary = SecondaryKind.Demolition; DemoProgress = 1; BriefLines = null; break;
            case "wire": case "wirestair": { int fl = Atlas.Top - 2; bool stair = s == "wirestair"; var hi = MainSite.Floors.ElementAt(fl).High; _wiresKnown.Add(TowerWays.First(w => Grid.FloorAt(w.ox) == fl && ((w.ox, w.oy) == (hi.x, hi.y)) == stair)); BriefLines = null; break; }
            case "rests":        // the debrief of one who is not hurt and stays home
            { DebugShop(); var q = _run.Squad; foreach (var u in q) u.Benched = false; q[1].Benched = q[2].Benched = true; q[2].Wound = 2; _run.Report.RemoveAll(l => l.Contains(" rests ") || l.Contains(" takes ")); _run.Report.Add($"{q[1].Name} rests next mission -- swap in the barracks"); _run.Report.Add($"{q[2].Name} rests next mission (wounded) -- swap in the barracks"); _run.Report.Add($"{q[3].Name} takes a place in the squad"); _reportOpen = true; Phase = Phase.Barracks; break; }
            case "ghost": Secondary = SecondaryKind.Ghost; SecondaryFailed = false; break;
            case "nobanner": BannerTimer = 0f; BriefLines = null; break;
            case ['l', 'o', 'o', 'k', >= '0' and <= '9']: { int to = s[^1] - '0'; _stageLate = () => { View3D.CheckFloors(this); SelectUnit(StageSquad.MaxBy(u => View3D.MarkerAt(Grid, u, Cam3D).Plate.Y)); View3D.CheckFloors(this); ChangeFloor(to - View3D.Floor); }; break; }
            case "fallen":
                while (_run.Squad.Count < Run.RosterMax) _run.Squad.Add(Mission.MakeRecruit(_run.TakenCallsigns()));
                for (int i = 0; i < 8; i++) _run.Memorial.Add(new FallenRec { Name = new[] { "ROOK", "SABLE", "WREN", "HOLT", "EMBER", "TALON", "IVY", "MARSH" }[i], Cls = i % 2 == 0 ? "GUNNER" : "RANGER", Rank = "CORPORAL", Kills = i, Mission = 1 + i / 4 });
                _run.EventAt = _run.NextNodes()[0].Id; break;
            case ['f', 'l', 'o', 'o', 'r', _]: View3D.FloorPin = s[^1] - '0'; break;
            case ['p', 'e', 'e', 'k', _]:
            {
                StageOne("at" + s[^1]); int n9 = s[^1] - '0';
                if (MainSite is not { Tower: true } b || n9 < 1 || b.Floors.ElementAtOrDefault(n9) is not { } u) break;
                var under = b.Floors.ElementAt(n9 - 1).Tiles.Where(q => Grid.IsFloor(q.x, q.y)).ToList();
                List<(int x, int y)> Sees((int x, int y) q) => under.Where(t => Grid.CanSee(q.x, q.y, t.x, t.y) && Util.TileDist(q.x, q.y, t.x, t.y) <= Vision.BaseSight).ToList();
                var rim = u.Tiles.Where(q => Grid.IsFloor(q.x, q.y) && q.y < u.Y + Mission.TowerD && UnitAt(q.x, q.y) == null).OrderByDescending(q => Sees(q).Count).ThenBy(q => q.x * 100 + q.y).First();
                StagePut(squad[0], rim.x, rim.y); var at = Sees(rim).OrderBy(t => Util.TileDist(t.x, t.y, rim.x, rim.y)).ToList(); var pod = Pod();
                for (int i = 0; i < pod.Count && at.Count > 0; i++) { var t = at[Math.Min(at.Count - 1, i * at.Count / pod.Count + 2)]; at.Remove(t); StagePut(pod[i], t.x, t.y); pod[i].Alert = AlertLevel.Alert; }
                View3D.Observe(this); break;
            }
            case ['c', 'h', 'a', 's', 'e', _]:
            {
                StageOne("at" + s[^1]); int n9 = s[^1] - '0'; BriefLines = null;
                if (MainSite is not { Tower: true } b || n9 < 1 || b.Floors.ElementAtOrDefault(n9 - 1) is not { } low) break;
                var by = Grid.CostMap(low.Foot.x, low.Foot.y, null, out _, 99999); var pod = Pod();
                var spots = low.Tiles.Where(q => Grid.IsFloor(q.x, q.y) && by[q.x, q.y] >= 0 && UnitAt(q.x, q.y) == null).OrderBy(q => by[q.x, q.y]).ThenBy(q => q.x * 100 + q.y).ToList();
                for (int i = 0; i < pod.Count; i++) { StagePut(pod[i], spots[i].x, spots[i].y); pod[i].Alert = AlertLevel.Alert; }
                SquadConcealed = false; foreach (var p in squad) Learn(pod[0].PodId, p, p.X, p.Y);
                View3D.Observe(this); Selected = squad[0]; RecomputeMoveCost(); View3D.CheckFloors(this); EndPlayerTurn(); break;
            }
            case ['w', 'a', 'y', _]:
            {
                if (MainSite is not { Tower: true } b || b.Floors.ElementAtOrDefault(s[^1] - '0') is not { Upper: not null } u) { Console.WriteLine("STAGE no stair here"); break; }
                StageOne("at" + s[^1]);
                var by = Grid.CostMap(u.Foot.x, u.Foot.y, null, out _, 99999);
                var spots = u.Tiles.Where(q => Grid.IsFloor(q.x, q.y) && by[q.x, q.y] >= 6).OrderBy(q => by[q.x, q.y]).ThenBy(q => q.x * 100 + q.y).ToList();
                for (int i = 0; i < squad.Count; i++) StagePut(squad[i], spots[i * 2].x, spots[i * 2].y);
                View3D.Observe(this); _stageTile = u.Foot;
                break;
            }
            case ['a', 't', _] or ['f', 'o', 'e', _]:       // a tower: the squad where the stair arrives on that floor, or the next pod there, by its seat
            {
                if (MainSite is not { Tower: true } b) { Console.WriteLine("STAGE no tower here"); break; }
                var u = b.Floors.ElementAtOrDefault(s[^1] - '0') ?? b.Floors.Last();
                var used9 = new HashSet<(int x, int y)>();
                if (s[0] == 'a')
                {
                    foreach (var q in b.Floors) { StageWalk(q == b ? q.Foot : (q.Doors[0].x, q.Doors[0].y), 0); if (q == u) break; }
                    var reach = Grid.CostMap(squad[0].X, squad[0].Y, null, out _, 99999); used9.Clear();
                    foreach (var p in squad)
                    {
                        var o = u.Tiles.Where(t => Grid.IsFloor(t.x, t.y) && reach[t.x, t.y] >= 0 && !u.OnStair(t.x, t.y) && UnitAt(t.x, t.y) == null && !used9.Contains(t) && Util.ChebyDist(t.x, t.y, u.Doors[0].x, u.Doors[0].y) >= 2)
                            .OrderBy(t => reach[t.x, t.y]).ThenBy(t => t.x * 100 + t.y).ElementAtOrDefault(4 + used9.Count * 3); used9.Add(o); StagePut(p, o.x, o.y);
                    }
                }
                else
                {
                    var pod = Enemies.Where(e => e.Alive && e.Alert != AlertLevel.Alert).GroupBy(e => e.PodId).FirstOrDefault()?.ToList(); if (pod == null) break;
                    var spots = u.Tiles.Where(t => Grid.IsFloor(t.x, t.y) && UnitAt(t.x, t.y) == null && Util.ChebyDist(t.x, t.y, squad[0].X, squad[0].Y) >= 4)
                        .OrderBy(t => Grid.FloorAt(t.x) == Grid.FloorAt(squad[0].X) || squad.Any(p => Grid.CanSee(p.X, p.Y, t.x, t.y)) ? 0 : 1).ThenBy(t => Util.TileDist(t.x, t.y, squad[0].X, squad[0].Y)).ThenBy(t => t.x * 100 + t.y).Where((_, i) => i % 5 == 0).ToList();
                    for (int i = 0; i < pod.Count && i < spots.Count; i++) { pod[i].Alert = AlertLevel.Alert; StagePut(pod[i], spots[i].x, spots[i].y); }
                }
                View3D.Observe(this); break;
            }
            case "carry": if (HasLoot) Carrier = squad[0]; break;
            case "homeward": case "inbound": case "cleared":     // a STEAL: the drive in hand and everybody shot, then the last one comes; and then that one falls as well
                Carrier = squad[0]; SquadConcealed = false; BriefLines = null; foreach (var e in Enemies) { e.Alive = false; e.Hp = 0; }
                _stageLate = () => { MaybeWithdrawalTrickle(); if (s == "inbound") View3D.ResetCamera(); if (s == "cleared") { foreach (var e in Enemies) { e.Alive = false; e.Hp = 0; } _anims.Clear(); CheckEnd(); } }; break;
            case "body": { var b = squad[1]; b.Hp = 0; b.Downed = b.Stabilized = true; b.DownedTurns = 9; b.CarriedBy = squad[0]; squad[0].Carrying = b; StagePut(b, squad[0].X, squad[0].Y); break; }
            case "freed": CaptiveLocked = false; if (Vip != null) { Vip.Mobility = 6; Vip.BeginTurn(); } break;
            case "follow":     // a RESCUE: the captive freed and behind, the squad on the way out, one awake in front of them; then the turn begins and it comes by itself
            {
                CaptiveLocked = false; SquadConcealed = false; Vip.Mobility = 6; Vip.BeginTurn(); var z = EvacZone.First(); Grid.CostMap(Vip.X, Vip.Y, null, out var cf, 99999); var way = Grid.ReconstructPath(cf, Vip.X, Vip.Y, z.x, z.y);
                for (int i = 0; i < squad.Count; i++) StagePut(squad[i], way[11 - i].x, way[11 - i].y);
                var near = Enemies.First(e => e.Alive); foreach (var e in Enemies) if (e != near) e.Alive = false; StagePut(near, way[14].x, way[14].y); near.Alert = AlertLevel.Alert; near.OnOverwatch = false;
                Vision.Refresh(Grid, Players); RefreshContacts(); LeashVip(); break;
            }
        }
    }
}
