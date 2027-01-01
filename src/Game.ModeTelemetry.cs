using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// MODETELE: one line per finished DEFEND or DECAPITATE of a campaign, with SIGHTLINE_AITELE=1. It reads the board and its own counters; it draws nothing and changes nothing.
//   foe    one entry a turn of the hostiles: awake as it began : shots, frags and the like : HP the squad lost in it
//   hurt   soldiers who lost any HP; hp = all of it
//   waves  turn/edge/number/how many of them died without ever firing, for each wave that landed (edge 0 east, 1 west, 2 north, 3 south)
//   hvt    DECAPITATE: how the target slept and ended. from = tiles from the nearest soldier as the mission began; woke = turn and by what (A shot, blast or blundered into in the
//          squad's turn, a the same in the hostiles', S saw the squad, L heard the guns, R called, - never); wokefar = tiles off then; steps = tiles between its post and where it
//          ended; end = turn; endphase = own (the squad's turn) or foe; gone = tiles from its post to the nearest soldier then; guards = of its bodyguards still alive
public partial class Game
{
    sealed class ModeCount
    {
        public readonly List<string> Foe = new(); public int Awake, Shots, Lost, Hp, HvtFrom = -1, HvtWokeFar = -1, HvtEnd = -1, HvtSteps, HvtGone; public string HvtWoke = "-", HvtPhase = "-"; public bool InFoe;
        public readonly Dictionary<Unit, int> Was = new(); public readonly HashSet<Unit> Hurt = new(), Fired = new(); public (int x, int y) Post; public int HvtGuards;
        public readonly List<(int Turn, int Rim, List<Unit> Who)> Waves = new();
    }
    ModeCount _md;
    bool MdOn => _md != null;

    int MdFar(int x, int y) => Players.Where(p => p.Alive && !p.Downed && !p.IsVip).Select(p => (int)MathF.Round(Atlas.Ear(p.X, p.Y, x, y))).DefaultIfEmpty(-1).Min();
    void MdBegin()
    {
        _md = null; if (!AiTele.On || Mode != GameMode.Campaign || Objective is not (Objective.Defend or Objective.Decapitate)) return;
        _md = new(); MdCount();
        if (Hvt != null) { _md.Post = (Hvt.X, Hvt.Y); _md.HvtFrom = MdFar(Hvt.X, Hvt.Y); }
    }
    void MdCount()
    {
        foreach (var (p, hp) in _md.Was) { int d = Math.Max(0, hp - (p.Alive && !p.Downed ? p.Hp : 0)); if (d > 0) { _md.Hurt.Add(p); _md.Hp += d; if (_md.InFoe) _md.Lost += d; } }
        _md.Was.Clear(); foreach (var p in Players) if (p.Alive && !p.Downed && !p.IsVip) _md.Was[p] = p.Hp;
    }
    void MdFoeTurn() { if (!MdOn || _md.InFoe) return; MdCount(); MdDead(); _md.InFoe = true; _md.Shots = _md.Lost = 0; _md.Awake = Enemies.Count(e => e.Alive && e.Active); }
    void MdOwnTurn() { if (!MdOn || !_md.InFoe) return; MdCount(); MdDead(); _md.InFoe = false; _md.Foe.Add($"{_md.Awake}:{_md.Shots}:{_md.Lost}"); }
    void MdShot(Unit a) { if (MdOn && a is { Team: Team.Enemy }) { _md.Shots++; _md.Fired.Add(a); } }
    void MdWave(int rim, int from) { if (MdOn && Enemies.Count > from) _md.Waves.Add((_turnCount, rim, Enemies.Skip(from).ToList())); }
    void MdWoke(int pod, char how) { if (MdOn && Hvt is { Alive: true } h && h.PodId == pod && _md.HvtWoke == "-") { _md.HvtWoke = $"{_turnCount}/{(how == 'A' && Phase == Phase.EnemyTurn ? 'a' : how)}{(h.Hp < h.MaxHp ? "!" : "")}"; _md.HvtWokeFar = MdFar(h.X, h.Y); } }
    void MdDead()
    {
        if (Hvt is not { Alive: false } h || _md.HvtEnd >= 0) return;
        _md.HvtEnd = _turnCount; _md.HvtPhase = _md.InFoe ? "foe" : "own"; _md.HvtSteps = (int)MathF.Round(Atlas.Ear(h.X, h.Y, _md.Post.x, _md.Post.y)); _md.HvtGone = MdFar(_md.Post.x, _md.Post.y); _md.HvtGuards = _hvtGuards.Count(g => g.Alive);
    }
    string ModeLine(Stats.MissionRec m)
    {
        if (!MdOn) return "";
        MdCount(); MdDead(); if (_md.InFoe) _md.Foe.Add($"{_md.Awake}:{_md.Shots}:{_md.Lost}");
        return $"\nMODETELE slot {Stats.Slot} pol {m.Policy} heat {m.Heat} m {m.Mission} obj {m.Objective} win {(m.Win ? 1 : 0)} turns {m.Turns} board {Grid.W}x{Grid.H} tower {(Atlas.Tall ? 1 : 0)} hold {(HoldLive ? 1 : 0)} held {HeldRounds} start {m.SquadStart} alive {m.SquadSurvived} force {m.EnemiesStart} added {m.EnemiesAdded} left {Enemies.Count(e => e.Alive)} "
            + $"hurt {_md.Hurt.Count} hp {_md.Hp} foe {(_md.Foe.Count == 0 ? "-" : string.Join(",", _md.Foe))} waves {(_md.Waves.Count == 0 ? "-" : string.Join(",", _md.Waves.Select(w => $"{w.Turn}/{w.Rim}/{w.Who.Count}/{w.Who.Count(e => !e.Alive && !_md.Fired.Contains(e))}")))} "
            + $"from {_md.HvtFrom} woke {_md.HvtWoke} wokefar {_md.HvtWokeFar} end {_md.HvtEnd} endphase {_md.HvtPhase} steps {_md.HvtSteps} gone {_md.HvtGone} guards {_md.HvtGuards}";
    }
}
