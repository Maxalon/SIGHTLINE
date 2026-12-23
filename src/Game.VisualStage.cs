using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_STAGE=<a,b,...> (screenshots only): put a big board into the states that need looking at.
    ///   place      the squad walks to the main place, scanning on the way      goal   to the first objective
    ///   foes       the nearest pod, awake, a few tiles from the squad          smoke / fire   clouds on both
    ///   held contested taken      the DEFEND zone                              failing stage2   the finale's ward
    ///   hunt       a pod that has lost the squad and is after its last known position
    ///   search     that pod, awake and in sight, with the wrong idea        empty  the first soldier has no shot
    ///   patrol noise   the nearest pod, unaware, walking its beat or after a sound
    ///   hover aim  points at a hostile in sight that cannot / can be shot                    carry  the drive in hand
    public void DebugStage(string spec)
    {
        foreach (var s in spec.Split(',', StringSplitOptions.RemoveEmptyEntries)) StageOne(s.Trim());
        Selected = Players.FirstOrDefault(p => p.Alive && !p.Downed && !p.IsVip) ?? Selected;
        RecomputeMoveCost();
        View3D.FrameOnSquad(Grid, Players.Where(p => p.Alive && !p.IsVip).ToList());
        if (_stageHover != null) Hud.MousePin = View3D.MarkerAt(Grid, _stageHover, Cam3D).Plate;
    }
    Unit _stageHover;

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
        for (int x = 0; x < Grid.W; x++) for (int y = 0; y < Grid.H; y++)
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
            case "failing": case "stage2":
                for (int i = 0; i < SabotageSites.Count; i++) SabotageBlown.Add(i);
                RelayCut();
                if (s == "stage2") WardFalls();
                break;
            case "hunt":
            {
                foreach (var e in Pod()) { e.Alert = AlertLevel.Alert; Learn(e.PodId, squad[^1], squad[^1].X, squad[^1].Y); }
                View3D.Observe(this);
                var end = StageNear(c, 7, 200, map).Where(t => !Enemies.Any(e => e.Alive && Grid.HasLineOfSight(e.X, e.Y, t.x, t.y))).ToList();
                foreach (var p in squad) if (end.Count > 0) { var t = StageNear(end[0], 0, 1, map)[0]; StagePut(p, t.x, t.y); }
                break;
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
            case "empty": squad[0].Ammo = 0; break;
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
            case "carry": if (HasLoot) Carrier = squad[0]; break;
        }
    }
}
