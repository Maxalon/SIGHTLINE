using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// FTELE: one line per finished campaign mission about the fight itself: how much of the force ever takes part, how many
// pods shoot in the same turn, what it costs the squad and where soldiers go down (docs/TOWER.md §10).
// SIGHTLINE_AITELE=1. It reads the board and its own counters; it draws nothing and changes nothing.
public partial class Game
{
    sealed class Fight
    {
        public int Turns, Contact, Shots, Hits, Frags, HpFoe, HpOwn, PodTurns, One, Two, Three, Acts, Act_Shoot, Blind, SquadFloors, Links, LinksThrough;
        public int PActs, PShoot, PWatch, PRig, PSaw, PDug;
        public readonly HashSet<Unit> Fought = new(), Woke = new();
        public readonly Dictionary<Unit, int> Hp = new();
        public readonly HashSet<int> Now = new();
        public readonly List<string> Downs = new(), Woken = new();
        public readonly HashSet<int> PodsWoke = new();
        public readonly SortedDictionary<string, int> Did = new(StringComparer.Ordinal);      // what a hostile did, by how many floors the nearest soldier is off and whether its pod sees one
        public readonly Dictionary<int, string> First = new();
        public bool Seen, FoeTurn;
        public int LastDanger, MostPods, Back, AwakeTurns, Alone;      // the last turn a hostile fired, threw or hurt somebody; most pods awake at once; actions kills gave back; turns with anybody awake
        public readonly ClimbCount Climb = new();
        public int Loud, Asset, NewShots, NewHits, NewDowns, NewCame;      // the turn the squad was no longer hidden, the turn the asset was reached; what hostiles do in the very turn they land
        public readonly HashSet<Unit> New = new();
        public readonly int[] Leash = new int[7];                  // the captive's own walks (Game.Leash.cs): stayed, walked, and ended in sight of the awake, nearest to a hostile, beside cover, in a zone in sight, nearest and nearer than before
        public readonly System.Text.StringBuilder Look = new();     // a letter for each turn of the squad: q nobody in sight, s asleep only, a awake; upper case when somebody then shot, threw or hurt
        public char Best = 'q'; public int Stood;
        public readonly System.Text.StringBuilder Walk = new();     // extraction missions, as the squad's turn ends: hostiles up/awake/tiles from the nearest awake to a soldier/zone from who has the asset/zone from the last soldier
        public readonly List<(Unit U, int Turn, int Off, int Zone)> Chase = new();      // who came after the asset: when, how far from the nearest soldier, how far from the zone
        public readonly Dictionary<Unit, (int Shots, int Died, int First)> ChaseDid = new();
    }
    Fight _ft = new();
    bool FightOn => AiTele.On && Mode == GameMode.Campaign;

    void FtCount(bool foe)
    {
        foreach (var (p, hp) in _ft.Hp) { int d = Math.Max(0, hp - (p.Alive && !p.Downed ? p.Hp : 0)); if (foe && d > 0) _ft.LastDanger = _turnCount; if (foe) _ft.HpFoe += d; else _ft.HpOwn += d; }
        _ft.Hp.Clear(); foreach (var p in Players) if (p.Alive && !p.Downed && !p.IsVip) _ft.Hp[p] = p.Hp;
    }
    void FtWakes()
    {
        foreach (var e in Enemies) if (e.Alive && e.Active && e.PodId >= 0 && _ft.PodsWoke.Add(e.PodId)) _ft.Woken.Add($"{_turnCount}/{Job(e.PodId).ToString()[0]}{Grid.FloorAt(e.X)}");
    }
    /// The squad has given its orders; the hostiles are about to act.
    void FtFoeTurn()
    {
        RtFoeTurn(); MdFoeTurn(); WkFoeTurn(); if (!FightOn) return;
        FtLook(); _ft.Look.Append(_ft.Best);
        if (EvacZone.Count > 0) _ft.Walk.Append(_ft.Walk.Length > 0 ? ";" : "").Append(FtWalk());
        ClimbClose();
        FtCount(false); FtWakes(); _ft.FoeTurn = true; _ft.Turns++; _ft.New.Clear(); _ft.Now.Clear(); _ft.Seen = false;
        int awake = Enemies.Where(e => e.Alive && e.Active).Select(e => e.PodId).Distinct().Count(); _ft.PodTurns += awake; _ft.MostPods = Math.Max(_ft.MostPods, awake); if (awake > 0) _ft.AwakeTurns++; if (awake == 1) _ft.Alone++;
        _ft.SquadFloors += Players.Where(p => p.Alive && !p.Downed && !p.IsVip).Select(p => Grid.FloorAt(p.X)).Distinct().Count();
    }
    void FtOwnTurn()
    {
        RtOwnTurn(); MdOwnTurn(); WkOwnTurn(); if (!FightOn || !_ft.FoeTurn) return;
        FtCount(true); FtWakes(); _ft.FoeTurn = false;
        if (_ft.LastDanger == _turnCount && _ft.Look.Length > 0) _ft.Look[^1] = char.ToUpperInvariant(_ft.Look[^1]);
        _ft.Best = 'q'; _ft.Stood = 0; FtLook();
        if (_ft.Seen) _ft.Contact++;
        if (_ft.Now.Count == 1) _ft.One++; else if (_ft.Now.Count == 2) _ft.Two++; else if (_ft.Now.Count > 2) _ft.Three++;
    }
    /// Who is in sight as the squad's turn begins and as it ends; and whoever was shot in between was in sight as well.
    void FtLook()
    {
        int up = Enemies.Count(e => e.Alive); if (_ft.Stood > up || Enemies.Any(e => e.Active && Spotted(e))) _ft.Best = 'a'; else if (_ft.Best == 'q' && Enemies.Any(Spotted)) _ft.Best = 's';
        _ft.Stood = up;
    }
    bool _ftSaw;
    void FtPlan(Unit e) { if (FightOn && e.Cls == "DOORMAN") _ftSaw = Players.Any(p => p.Alive && !p.Downed && !p.IsVip && CanTarget(e, p)); }
    void FtAct(Unit e, string act)
    {
        RtAct(e, act); if (act == "grenade") { MdShot(e); WkShot(e); } if (!FightOn || !Players.Any(p => p.Alive && !p.Downed)) return;
        _ft.Acts++; if (act is "shoot" or "grenade") { _ft.Act_Shoot++; _ft.LastDanger = _turnCount; } if (act == "grenade") { _ft.Frags++; _ft.Fought.Add(e); _ft.Now.Add(e.PodId); }
        if (AiFog && Mind(e.PodId).InSight.Count > 0) _ft.Seen = true; else _ft.Blind++;
        int off = Players.Where(p => p.Alive && !p.Downed && !p.IsVip).Select(p => Math.Abs(Grid.FloorAt(p.X) - Grid.FloorAt(e.X))).DefaultIfEmpty(0).Min();
        string k = (AiFog && Mind(e.PodId).InSight.Count > 0 ? "s" : AiFog && Mind(e.PodId).Seen.Count > 0 ? "k" : "b") + Math.Min(2, off) + act; _ft.Did[k] = _ft.Did.GetValueOrDefault(k) + 1;
        if (e.Cls != "DOORMAN") return;
        _ft.PActs++; if (_ftSaw) _ft.PSaw++;
        if (act == "shoot") _ft.PShoot++; else if (act == "overwatch") _ft.PWatch++; else if (act == "wire") _ft.PRig++; else if (act is "hunker" or "terminal-hunker") _ft.PDug++;
    }
    internal void FtShot(Unit a, Unit d, bool hit, int dmg)
    {
        RtShot(a, d, hit, dmg); MdShot(a); WkShot(a);
        if (FightOn) { _ft.Climb.Fought.Add(Grid.FloorAt(a.X)); _ft.Climb.Fought.Add(Grid.FloorAt(d.X)); }
        if (!FightOn || a.Team != Team.Enemy) return;
        if (_ft.New.Contains(a)) { _ft.NewShots++; if (hit) _ft.NewHits++; }
        if (_ft.Chase.Any(c => c.U == a)) { var c = _ft.ChaseDid.GetValueOrDefault(a); _ft.ChaseDid[a] = (c.Shots + 1, c.Died, c.First > 0 ? c.First : _turnCount); }
        _ft.Shots++; _ft.LastDanger = _turnCount; if (hit) _ft.Hits++; _ft.Fought.Add(a); _ft.Now.Add(a.PodId); if (!_ft.First.ContainsKey(a.PodId)) _ft.First[a.PodId] = $"{_turnCount}/{Job(a.PodId).ToString()[0]}{Grid.FloorAt(a.X)}";
    }
    void FtLoud() { if (FightOn && _ft.Loud == 0) _ft.Loud = _turnCount; }
    void FtAsset() { if (FightOn && _ft.Asset == 0) _ft.Asset = _turnCount; }
    string FtWalk()
    {
        var men = Players.Where(p => p.Alive && !p.IsVip && !p.Downed).ToList(); var up = AliveEnemies(); var awake = up.Where(e => e.Active).ToList(); if (men.Count == 0) return "-";
        int near = awake.Count == 0 ? -1 : awake.Min(e => men.Min(p => Util.ChebyDist(e.X, e.Y, p.X, p.Y)));
        var has = Carrier ?? (Vip is { Alive: true } && !CaptiveLocked ? Vip : null);
        foreach (var c in _ft.Chase) if (!c.U.Alive && _ft.ChaseDid.GetValueOrDefault(c.U).Died == 0) { var d = _ft.ChaseDid.GetValueOrDefault(c.U); _ft.ChaseDid[c.U] = (d.Shots, _turnCount, d.First); }
        return $"{up.Count}/{awake.Count}/{near}/{(has == null ? -1 : DistToEvac(has.X, has.Y))}/{men.Max(p => DistToEvac(p.X, p.Y))}";
    }
    void FtChase(Unit e) { if (FightOn) _ft.Chase.Add((e, _turnCount, Players.Where(p => p.Alive && !p.Downed && !p.IsVip).Select(p => Util.ChebyDist(e.X, e.Y, p.X, p.Y)).DefaultIfEmpty(-1).Min(), DistToEvac(e.X, e.Y))); }
    string FtChased() => _ft.Chase.Count == 0 ? "-" : string.Join(",", _ft.Chase.Select(c => { var d = _ft.ChaseDid.GetValueOrDefault(c.U); return $"{c.Turn}/{c.Off}/{c.Zone}/{d.Shots}/{d.First}/{(c.U.Alive ? 0 : d.Died > 0 ? d.Died : _turnCount)}"; }));
    void FtCame(Unit e) { if (FightOn) { _ft.New.Add(e); _ft.NewCame++; } }
    void FtBack() { if (FightOn) _ft.Back++; }
    /// A soldier goes down, or dies without that: turn, floor, how many still stand with them on it, how many elsewhere, pods awake, who did it.
    void FtDown(Unit d, string by)
    {
        RtDown(d); if (!FightOn || d.Team != Team.Player || d.IsVip) return;
        if (ActiveAnim switch { ShotAnim s => s.A, GrenadeAnim g => g.Thrower, _ => null } is { } who && _ft.New.Contains(who)) _ft.NewDowns++;
        int f = Grid.FloorAt(d.X); var up = Players.Where(p => p != d && p.Alive && !p.Downed && !p.IsVip).ToList(); var foes = Enemies.Where(e => e.Alive && e.Active).ToList();
        _ft.Downs.Add($"{_turnCount}/{f}/{up.Count(p => Grid.FloorAt(p.X) == f)}/{up.Count}/{foes.Select(e => e.PodId).Distinct().Count()}/{foes.Count}/{by.Replace(' ', '_')}");
    }
    string FightLine(Stats.MissionRec m)
    {
        FtCount(_ft.FoeTurn); FtWakes(); int pods = Enemies.Where(e => e.PodId >= 0).Select(e => e.PodId).Distinct().Count();
        return $"\nFTELE slot {Stats.Slot} pol {m.Policy} heat {m.Heat} m {m.Mission} obj {m.Objective} tower {(MainSite is { Tower: true } t ? t.Floors.Count() : 0)} win {(m.Win ? 1 : 0)} turns {m.Turns} cause {(m.LossCause.Length > 0 ? m.LossCause.Replace(' ', '_') : "-")} "
            + $"squad {m.SquadStart} hp% {m.SquadHpPct} force {m.EnemiesStart} added {m.EnemiesAdded} killed {Enemies.Count(e => !e.Alive)} fought {_ft.Fought.Count} pods {pods} podswoke {_ft.PodsWoke.Count} eturns {_ft.Turns} contact {_ft.Contact} shots {_ft.Shots} hits {_ft.Hits} frags {_ft.Frags} "
            + $"hpfoe {_ft.HpFoe} hpown {_ft.HpOwn} podturns {_ft.PodTurns} one {_ft.One} two {_ft.Two} three {_ft.Three} acts {_ft.Acts} shoots {_ft.Act_Shoot} blind {_ft.Blind} sqfloors {_ft.SquadFloors} links {_ft.Links} thru {_ft.LinksThrough} "
            + $"pacts {_ft.PActs} pshoot {_ft.PShoot} pwatch {_ft.PWatch} prig {_ft.PRig} pdug {_ft.PDug} psaw {_ft.PSaw} porter {Enemies.Count(e => e.Cls == "DOORMAN")} pressure {m.MaxPressure} hvt {(Hvt == null ? "-" : Hvt.Alive ? $"{Hvt.Hp}/{Hvt.MaxHp}" : "dead")} hvtcls {(Hvt == null ? "-" : Hvt.Cls)} woken {(_ft.Woken.Count > 0 ? string.Join(",", _ft.Woken) : "-")} downs {(_ft.Downs.Count > 0 ? string.Join(",", _ft.Downs) : "-")} hvtturn {_ftHvt} kind {_run?.CurrentNode?.Kind} fac {_run?.CurrentNode?.Faction} last {_ft.LastDanger} most {_ft.MostPods} awake {_ft.AwakeTurns} alone {_ft.Alone} back {_ft.Back} never {Enemies.Count(e => e.Alive && !e.Active && !_ft.Woke.Contains(e))} loud {_ft.Loud} asset {_ft.Asset} came {_ft.NewCame} newshots {_ft.NewShots} newhits {_ft.NewHits} newdowns {_ft.NewDowns} leash {string.Join("/", _ft.Leash)} look {(_ft.Look.Length > 0 ? _ft.Look : "-")} board {Grid.W}x{Grid.H} fired {(_ft.First.Count > 0 ? string.Join(",", _ft.First.Values) : "-")} did {(_ft.Did.Count > 0 ? string.Join(",", _ft.Did.Select(q => q.Key + "=" + q.Value)) : "-")}{ClimbLine()} walk {(_ft.Walk.Length > 0 ? _ft.Walk : "-")} chase {FtChased()}{RtLine().Replace("RTELE ", $"RTELE slot {Stats.Slot} m {m.Mission} win {(m.Win ? 1 : 0)} ")}";
    }
    int _ftHvt;     // the first turn on which somebody could shoot the one a DECAPITATE is about
    void FtHvt() { if (FightOn && _ftHvt == 0 && Hvt is { Alive: true } && Players.Any(p => p.Alive && !p.Downed && CanTarget(p, Hvt))) _ftHvt = _turnCount; }
}
