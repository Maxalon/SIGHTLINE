using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// RTELE: one line per replayed finale (src/Game.Replay.cs) with SIGHTLINE_AITELE=1: what the two stages cost and who causes it, on
// act 1's board and on the roof alike (docs/TOWER.md section 14). It reads the board and counts; it draws nothing and changes nothing.
public partial class Game
{
    sealed class FinaleCount
    {
        public readonly Dictionary<Unit, char> Role = new();          // B the boss, R its retinue, G who else was there, H held back
        public readonly SortedDictionary<string, int> N = new(StringComparer.Ordinal);
        public readonly HashSet<Unit> Now = new();
        public void Add(string k, int v = 1) => N[k] = N.GetValueOrDefault(k) + v;
        public bool Snapped; public string Kit; public readonly List<char> Ways = new() { '9' };      // `random`: what it did at each step
    }
    FinaleCount _rt; string _rtLast;      // the line of a first try that failed: the second one is on the board when it is printed
    static string Of(bool first) => first ? "1" : "2";

    void RtBegin()
    {
        if (_rt != null) return;
        if (!AiTele.On || !_relays) return;
        _rt = new() { Kit = Combat.MissionFaction.ToString() }; foreach (var e in Enemies) _rt.Role[e] = e == Hvt ? 'B' : e.PodId == 0 ? 'R' : 'G';
    }
    void RtShot(Unit a, Unit d, bool hit, int dmg)
    {
        if (_rt == null || a == null || d == null) return;
        string s = Of(RelayStage);
        if (a.Team != Team.Enemy) { if (d == Hvt && hit) _rt.Add("own.boss" + s, dmg); if (d != Hvt) _rt.Add("own.other" + s); return; }
        char r = _rt.Role.GetValueOrDefault(a, 'H'); _rt.Now.Add(a);
        _rt.Add($"sh{s}.{r}"); if (hit) _rt.Add($"dm{s}.{r}", Math.Min(dmg, Math.Max(0, d.Hp)));
    }
    /// The hostiles are about to act.
    void RtFoeTurn()
    {
        if (_rt == null) return;
        string s = Of(RelayStage); _rt.Now.Clear(); _rt.Add("t" + s);
        var up = Players.Where(p => p.Alive && !p.Downed && !p.IsVip).ToList();
        if (!RelayStage && !_rt.Snapped)
        {
            _rt.Snapped = true; _rt.Add("men2", up.Count); _rt.Add("hp2", up.Sum(p => p.Hp)); _rt.Add("max2", Players.Sum(p => p.IsVip ? 0 : p.MaxHp));
            _rt.Add("foes2", Enemies.Count(e => e.Alive && e != Hvt) + HeldBack);
        }
        _rt.Add("awake" + s, Enemies.Count(e => e.Alive && e.Active && !Warded(e)));
        _rt.Add("meet" + s, Enemies.Count(e => e.Alive && e.Active && !Warded(e) && up.Any(p => CanTarget(e, p))));
        if (RoofFight && !RelayStage) { char w = (char)('0' + (int)WayNow); if (_rt.Ways[^1] != w) _rt.Ways.Add(w); }
        if (_shell && !_rt.N.ContainsKey("glive") && _rt.N.ContainsKey("guard")) _rt.Add("glive", Enemies.Count(e => e.Alive && e.IsHvtGuard));
        if (_shell) { _rt.Add("shellturns"); if (RelayLit && !_litNew) _rt.Add("burnturns"); }
        if (!RelayStage && Hvt is { Alive: true }) { _rt.Add("bossturns"); if (up.Any(p => CanTarget(p, Hvt))) _rt.Add("bossinview"); if (RoofFight) _rt.Add("upthere", up.Count(p => Grid.FloorAt(p.X) == Atlas.Top)); }
        if (LiftOn && LiftCost > 1) _rt.Add("dear");                   // this round counts double
    }
    void RtOwnTurn() { if (_rt == null) return; _rt.Add("fire" + Of(RelayStage), _rt.Now.Count); if (_rt.Now.Count == 0) _rt.Add("quiet" + Of(RelayStage)); }
    void RtAct(Unit e, string act) { if (_rt != null && act == "grenade") _rt.Now.Add(e); if (_rt != null && RelayStage) _rt.Add($"act1.{_rt.Role.GetValueOrDefault(e, 'H')}.{act}"); if (_rt != null && !RelayStage) _rt.Add($"act.{_rt.Role.GetValueOrDefault(e, 'H')}.{act}"); }
    void RtKeep() { if (_rt != null) _rtLast ??= RtLine(); }
    void RtNote(string k, int v = 1) => _rt?.Add(k, v);
    void RtDown(Unit d) { if (_rt != null && d.Team == Team.Player && !d.IsVip) { _rt.Add("down" + Of(RelayStage)); _rt.Add("downat" + Grid.FloorAt(d.X)); } }
    string RtLine() => _rt == null ? "" : $"\nRTELE kit {_rt.Kit} first {(_firstCut < 0 ? -1 : Grid.FloorAt(SabotageSites[_firstCut].x))} ways {string.Concat(_rt.Ways)} hvt {(Hvt is { Alive: true } b ? b.Hp : 0)} backs {_wardBacks} lift {_lift} fell {_wardFell} left {Enemies.Count(e => e.Alive && e != Hvt) + HeldBack} up {Players.Count(p => p.Alive && !p.Downed && !p.IsVip)} hp {Players.Where(p => p.Alive && !p.IsVip).Sum(p => Math.Max(0, p.Hp))} "
        + string.Join(" ", _rt.N.Select(q => $"{q.Key} {q.Value}"));
}
