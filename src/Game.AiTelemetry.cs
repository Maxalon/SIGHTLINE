using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Sightline;

// How the enemy planner BEHAVES, as opposed to whether it wins. Harness-only, off by default,
// read-only: no Util.Rng draw and no state a rule reads.
//   SIGHTLINE_AITELE=1  counters, printed as "AITELE <key> <value>" lines after the batch report
//   SIGHTLINE_AILOG=1   one line per enemy act and per turn, for reading a fight
public static class AiTele
{
    public static readonly bool On = Environment.GetEnvironmentVariable("SIGHTLINE_AITELE") == "1";
    public static readonly bool Log = Environment.GetEnvironmentVariable("SIGHTLINE_AILOG") == "1";
    /// SIGHTLINE_AITURNS=1: one TTELE line per player turn: which floors, who has a target, how far to go.
    public static readonly bool Turns = Environment.GetEnvironmentVariable("SIGHTLINE_AITURNS") == "1";
    static readonly SortedDictionary<string, double> C = new(StringComparer.Ordinal);
    public static void Add(string k, double v = 1) { C.TryGetValue(k, out var o); C[k] = o + v; }
    public static void Max(string k, double v) { C.TryGetValue(k, out var o); C[k] = Math.Max(o, v); }
    public static void Dump() { if (On) foreach (var kv in C) Console.WriteLine($"AITELE {kv.Key} {kv.Value:0.###}"); }
}

public partial class Game
{
    readonly HashSet<Unit> _teleEngaged = new();   // hostiles that took at least one act this mission
    int _teleTurn = -1;

    internal int TurnNumber => _turnCount;

    /// The planner, timed when the telemetry asks for it.
    EnemyPlan PlanEnemy(Unit e)
    {
        long t0 = AiTele.On ? Stopwatch.GetTimestamp() : 0;
        var plan = PlanKnown(e);
        if (AiTele.On)
        {
            double ms = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
            string b = Grid.W >= 40 ? "40+" : Grid.W >= 30 ? "30-39" : "18";
            AiTele.Add($"cost.{b}.n"); AiTele.Add($"cost.{b}.ms", ms); AiTele.Max($"cost.{b}.max", ms);
        }
        if (BotFog)
        {
            FogObserve();
            var (x, y) = plan.Path.Count > 0 ? plan.Path[^1] : (e.X, e.Y);
            if (plan.ShootTarget != null) FogMuzzleFlash(e, x, y);
        }
        if (AiTele.On || AiTele.Log) TeleAct(e, plan);
        return plan;
    }

    void TeleMissionWon()
    {
        if (!AiTele.On || Mode != GameMode.Campaign) return;
        string k = Run.IsKillObjective(Objective) ? "win.kill" : "win.task";
        if (Enemies.Count == 0) return;
        AiTele.Add(k + ".n"); AiTele.Add(k + ".engaged", _teleEngaged.Count(e => Enemies.Contains(e)) / (double)Enemies.Count);
        AiTele.Add(k + ".killed", Enemies.Count(e => !e.Alive) / (double)Enemies.Count);
    }

    void TeleAct(Unit e, EnemyPlan p)
    {
        if (_teleTurn != _turnCount * 100 + _run.Mission)
        {
            _teleTurn = _turnCount * 100 + _run.Mission;
            if (_turnCount <= 1) _teleEngaged.Clear();
            if (AiTele.Log)
                Console.WriteLine($"-- m{_run.Mission} {Objective} t{_turnCount} {Grid.W}x{Grid.H} obj {TeleGoal()} | squad "
                    + string.Join(" ", Players.Where(q => q.Alive).Select(q => $"{q.Cls[..Math.Min(4, q.Cls.Length)]}@{q.X},{q.Y}:{q.Hp}{(q.Downed ? "DOWN" : "")}"))
                    + $" | dormant {Enemies.Count(q => q.Alive && !q.Active)}");
        }
        _teleEngaged.Add(e);
        var ps = AlivePlayers().Where(q => !q.Downed && !(q.IsVip && CaptiveLocked)).ToList(); if (ps.Count == 0) return;
        bool Los(Unit s, Unit q) => Util.TileDist(s.X, s.Y, q.X, q.Y) <= 12 && Grid.HasLineOfSight(s.X, s.Y, q.X, q.Y);
        bool teamSees = Enemies.Any(s => s.Alive && s.Active && ps.Any(q => Los(s, q)));
        var (dx, dy) = p.Path.Count > 0 ? p.Path[^1] : (e.X, e.Y);
        int nd = ps.Min(q => Util.ChebyDist(e.X, e.Y, q.X, q.Y)), nd2 = ps.Min(q => Util.ChebyDist(dx, dy, q.X, q.Y));
        if (AiTele.Log)
            Console.WriteLine($"   {e.Cls}#{Enemies.IndexOf(e)} {e.Hp}/{e.MaxHp} {e.X},{e.Y}->{dx},{dy} near {nd}->{nd2} "
                + $"{(p.ShootTarget != null ? $"SHOOT {p.ShootTarget.Cls}" : p.Hunker ? "hunker" : p.Overwatch ? "watch" : "-")}{(teamSees ? "" : " BLIND")}{TeleKnow(e)}");
        if (!AiTele.On) return;
        AiTele.Add("act.n");
        if (!teamSees) { AiTele.Add("act.blind"); if (nd2 < nd) AiTele.Add("act.blind.closes"); }
        if (p.ShootTarget != null) AiTele.Add("act.shoots");
        if (p.ShootTarget == null && nd > 8 && !Ai.HoldsDistance(e))
        {
            AiTele.Add("far.n"); if (p.Path.Count == 0) AiTele.Add("far.frozen");
        }
        (int guns, int open) Exp(int x, int y)
        {
            int g = 0, o = 0;
            foreach (var q in ps)
            {
                if (Util.TileDist(q.X, q.Y, x, y) > q.Weapon.MaxRange || !Grid.HasLineOfSight(q.X, q.Y, x, y)) continue;
                g++; if (Grid.GetCover(x, y, q.X, q.Y).Level == 0) o++;
            }
            return (g, o);
        }
        var (g0, o0) = Exp(dx, dy);
        AiTele.Add("dest.openguns", o0); if (o0 >= 2) AiTele.Add("dest.open2+");
        int near = Enemies.Count(q => q != e && q.Alive && q.Active && Util.ChebyDist(q.X, q.Y, dx, dy) <= 1);
        if (near >= 2) AiTele.Add("dest.clump");
        if (p.ShootTarget == null || p.MoveActions > 1) return;
        int Hit(int x, int y)
        {
            var q = p.ShootTarget;
            if (Util.TileDist(x, y, q.X, q.Y) > e.Weapon.MaxRange || !Grid.HasLineOfSight(x, y, q.X, q.Y)) return -1;
            int ox = e.X, oy = e.Y; e.X = x; e.Y = y; int h = Combat.ComputeOdds(Grid, e, q).HitChance; e.X = ox; e.Y = oy; return h;
        }
        int h0 = Hit(dx, dy); bool dom = false;
        var cm = Grid.CostMap(e.X, e.Y, (x, y) => IsOccupiedByOther(x, y, e), out _, e.MoveBudget);
        for (int x = 0; x < Grid.AW && !dom; x++) for (int y = 0; y < Grid.H && !dom; y++)
        {
            if (cm[x, y] < 0 || Grid.IsFire(x, y) || Grid.IsVent(x, y)) continue;
            var (g, o) = Exp(x, y); dom = o < o0 && g <= g0 && Hit(x, y) >= h0;
        }
        AiTele.Add("shot.moves"); if (dom) AiTele.Add("shot.dominated");
    }

    // MTELE — one line per finished campaign mission, for reading a round per policy and per objective.
    // Outcome-neutral: it reads the board and the counters below, draws nothing and changes nothing.
    int _mtShots, _mtShotsCover, _mtShotsHigh, _mtIn, _mtInCover, _mtUp, _mtInUp, _mtBody, _mtBodyUp, _mtFoe, _mtFoeUp, _mtBodyFl, _mtFoeFl, _mtFl, _mtShotsFl, _mtBetween;
    internal void TeleShot(Unit a, Unit d)
    {
        if (!AiTele.On || Mode != GameMode.Campaign || a == null || d == null) return;
        int lv = Grid.GetCover(d.X, d.Y, a.X, a.Y).Level;
        if (Grid.FloorAt(a.X) > 0) _mtShotsFl++; if (Grid.FloorAt(a.X) != Grid.FloorAt(d.X)) _mtBetween++;
        if (Grid.LevelAt(a.X, a.Y) > Grid.LevelAt(d.X, d.Y)) { if (a.Team == Team.Player) _mtUp++; else _mtInUp++; }
        if (a.Team == Team.Player && d.Answer == AnswerKind.Wall && !d.HasShieldArc) { AnswerTele("wall.shots"); var sh = Enemies.Find(s => s.PodId == d.PodId && s.HasShieldArc); AnswerTele("wall." + (sh is not { Alive: true } ? "noshield" : !Grid.Near(sh.X, sh.Y, d.X, d.Y, WallReach) ? "far" : !Combat.ShieldedFrom(sh, a.X, a.Y) ? "round" : Grid.LevelAt(a.X, a.Y) > Grid.LevelAt(d.X, d.Y) ? "above" : Able(sh) ? "covered" : "held") + (d.Active ? "" : ".asleep")); if (WallFor(Grid, d, a.X, a.Y) != null) AnswerUsed(AnswerKind.Wall); }
        if (a.Team == Team.Player) { _mtShots++; if (lv > 0) _mtShotsCover++; if (lv > 1) _mtShotsHigh++; }
        else { _mtIn++; if (lv > 0) _mtInCover++; }
    }
    /// Who ends a turn up high: every standing body on each side, once a turn.
    void TeleHigh()
    {
        if (AiTele.Log && _relays)
            Console.WriteLine($"== t{_turnCount} squad {string.Join(" ", Players.Where(p => p.Alive).Select(p => $"{p.Cls[..4]}@{p.X},{p.Y}:{p.Hp}{(p.Downed ? "DOWN" : "")}{(p.Hunkered ? "h" : "")}{(p.OnOverwatch ? "w" : "")}"))} | "
                + $"foes {string.Join(" ", Enemies.Where(e => e.Alive).Select(e => $"{e.Cls}@{e.X},{e.Y}:{e.Hp}{(e.Active ? "" : "z")}{(Warded(e) ? "*" : "")}"))} | sites {string.Join(" ", SabotageSites.Select((s, i) => $"{s.x},{s.y}{(SabotageBlown.Contains(i) ? "cut" : "")}"))}"
                + (RelayLit ? $" lit {_lit}" : "") + (LiftOn ? $" lift {_lift}" : ""));
        if (!AiTele.On) return;
        foreach (var p in Players) if (p.Alive && !p.Downed && !p.IsVip) { _mtBody++; if (Grid.FloorAt(p.X) > 0) _mtBodyFl++; if (Grid.LevelAt(p.X, p.Y) > 0) _mtBodyUp++; }
        foreach (var e in Enemies) if (e.Alive && e.Active) { _mtFoe++; if (Grid.FloorAt(e.X) > 0) _mtFoeFl++; if (Grid.LevelAt(e.X, e.Y) > 0) _mtFoeUp++; }
    }
    void TeleMissionBegin()
    {
        if (!AiTele.On) return;
        RtBegin(); WtBegin(); KtBegin(); MdBegin(); WkBegin(); RxBegin();
        _mtShots = _mtShotsCover = _mtShotsHigh = _mtIn = _mtInCover = _mtUp = _mtInUp = _mtBody = _mtBodyUp = _mtFoe = _mtFoeUp = _mtBodyFl = _mtFoeFl = _mtShotsFl = _mtBetween = 0; _mtFl = MainSite?.Upper == null ? 0 : MainSite.GoalUp ? 2 : 1; _teleEngaged.Clear(); _ft = new(); _ftHvt = 0; FtCount(false); ClimbOpen();
        int force = Enemies.Count, walls = 0, windows = 0, doors = 0;
        foreach (var k in Grid.EdgeV) { if (k == EdgeKind.High) walls++; else if (k == EdgeKind.Low) windows++; else if (k == EdgeKind.Door) doors++; }
        foreach (var k in Grid.EdgeH) { if (k == EdgeKind.High) walls++; else if (k == EdgeKind.Low) windows++; else if (k == EdgeKind.Door) doors++; }
        string board = $"{Grid.W}x{Grid.H} walls {walls} low {windows} doors {doors}";
        Stats.OnMissionEnd = Mode != GameMode.Campaign ? null : m => Console.WriteLine(
            $"MTELE slot {Stats.Slot} pol {m.Policy} heat {m.Heat} m {m.Mission} obj {m.Objective} win {(m.Win ? 1 : 0)} turns {m.Turns} force {force} added {m.EnemiesAdded} "
            + $"all {Enemies.Count} engaged {_teleEngaged.Count(e => Enemies.Contains(e))} killed {Enemies.Count(e => !e.Alive)} pturns {m.PlayerTurns} armed {m.ArmedTurns} "
            + $"choices {m.MeaningfulChoiceSum} pos {m.PosChoiceSum} shots {_mtShots} cover {_mtShotsCover} high {_mtShotsHigh} in {_mtIn} incover {_mtInCover} up {_mtUp} inup {_mtInUp} bodies {_mtBody} bodiesup {_mtBodyUp} foes {_mtFoe} foesup {_mtFoeUp} bodiesfl {_mtBodyFl} foesfl {_mtFoeFl} floor {_mtFl} tower {(MainSite is { Tower: true } t ? t.Floors.Count() : 0)} shotsfl {_mtShotsFl} between {_mtBetween} top {(MainSite is { Roof: true } ? 1 : 0)} "
            + $"start {m.SquadStart} alive {m.SquadSurvived} board {board} cause {m.LossCause.Replace(' ', '_')}{(Answers.On ? "\n" + AnswerLineOfMission(m) : "")}{FightLine(m)}{WatchLine(m)}{KillLine(m)}{ModeLine(m)}{WalkLine(m)}{RxLine(m)}");
    }

    /// Where a turn of a mission goes: written before the bot's first order of the turn.
    void TeleTurn(int armed)
    {
        if (!AiTele.Turns || Mode != GameMode.Campaign) return;
        var squad = Players.Where(p => p.Alive && !p.IsVip).ToList(); if (squad.Count == 0) return;
        string F(IEnumerable<Unit> us) => string.Concat(us.Select(u => Grid.FloorAt(u.X)).OrderBy(f => f)) is { Length: > 0 } t ? t : "-";
        bool task = Objective is Objective.Hack or Objective.Sabotage && !EvacOpen || Objective == Objective.Rescue && CaptiveLocked || Objective == Objective.Steal && LootOnGround || Objective is Objective.Eliminate or Objective.Decapitate;
        var foes = Enemies.Where(e => e.Alive).ToList();
        int near = foes.Count == 0 ? 99 : foes.Min(e => squad.Min(p => (int)Atlas.Ear(p.X, p.Y, e.X, e.Y)));
        // tiles on foot to what the mission wants next, from the soldier nearest to it; and from there to the exit
        var zone = EvacZone.Concat(PendingEvac).ToList();
        (int x, int y)? next = Objective == Objective.Hack && !EvacOpen ? Terminal : Objective == Objective.Rescue && CaptiveLocked && Vip != null ? (Vip.X, Vip.Y) : Objective == Objective.Steal && LootOnGround ? LootTile
            : Objective == Objective.Sabotage && !EvacOpen ? SabotageSites.Where((_, i) => !SabotageBlown.Contains(i)).OrderBy(q => Grid.FloorAt(q.x)).Select(q => ((int, int)?)q).FirstOrDefault()
            : Objective == Objective.Decapitate && Hvt is { Alive: true } ? (Hvt.X, Hvt.Y) : zone.Count > 0 && Objective is not (Objective.Eliminate or Objective.Decapitate) ? zone[0] : null;
        int go = -1, rest = -1;
        if (next is { } w)
        {
            var d = Grid.CostMap(w.x, w.y, null, out _, 99999, toward: true); go = squad.Where(p => d[p.X, p.Y] >= 0).Select(p => d[p.X, p.Y] / 2).DefaultIfEmpty(-1).Min();
            if (zone.Count > 0) rest = Grid.CostMap(w.x, w.y, null, out _, 99999)[zone[0].x, zone[0].y] / 2;
        }
        Console.WriteLine($"TTELE slot {Stats.Slot} m {_run.Mission} obj {Objective} t {_turnCount} tower {(MainSite is { Tower: true } t ? t.Floors.Count() : 0)} armed {armed} hid {(SquadConcealed ? 1 : 0)} task {(task ? 1 : 0)} evac {(EvacOpen ? 1 : 0)} "
            + $"squad {F(squad)} downed {squad.Count(p => p.Downed)} act {F(foes.Where(e => e.Active))} idle {F(foes.Where(e => !e.Active))} near {near} go {go} rest {rest} step {squad.Average(p => p.MoveBudget) / 2:0.0} vip {(Vip is { Alive: true } v && !CaptiveLocked && zone.Count > 0 ? $"{Grid.FloorAt(v.X)}:{Grid.CostMap(zone[0].x, zone[0].y, null, out _, 99999, toward: true)[v.X, v.Y] / 2}" : "-")}");
    }

    string TeleGoal() => Objective switch
    {
        Objective.Hack when !EvacOpen => $"{Terminal.x},{Terminal.y}",
        Objective.Sabotage when !EvacOpen => string.Join("/", SabotageSites.Select(s => $"{s.x},{s.y}")),
        Objective.Rescue when CaptiveLocked && Vip != null => $"{Vip.X},{Vip.Y}",
        Objective.Decapitate when Hvt != null => $"{Hvt.X},{Hvt.Y}",
        _ => EvacZone.Count > 0 ? $"evac {EvacZone.First().x},{EvacZone.First().y}" : "-",
    };
    string TeleKnow(Unit e)
    {
        if (!AiFog) return "";
        var m = Mind(e.PodId);
        return $" [pod {e.PodId} sees {m.InSight.Count} remembers {m.Seen.Count - m.InSight.Count}{(m.Seen.Count == 0 && m.Goal is { } g ? $" looking at {g.x},{g.y}" : "")}]";
    }
}
