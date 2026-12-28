using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// SIGHTLINE_WATCHLOG=1 (with SIGHTLINE_AITELE=1): who does the killing, the watch or the aimed shot, and what the hostiles know when they
// walk into one. It reads the board and its own counters; it draws nothing and changes nothing. One mission:
//   WTELE  one entry a soldier: name:class:pieces of the WATCH line:watches set, then for aimed / watch / added shots (VOLLEY)
//          shots,hits,crits,HP taken,kills,sum of the chance to hit,sum of the chance to crit,shots at a target in cover
//   WMOVE  shots and kills of the watch by what the target knew when it set out: U unaware, B awake and blind, K knew where somebody was,
//          S had the watcher in sight; +r it had been told that turn (Game.Rally.cs), +l the last ones had
//          left their posts to look for the squad (Game.LastLook.cs)
//   WFOE   what an awake hostile did while a watch was up: what it knew, whether it knew of a watched tile (w), what it did, and whether its way crossed one (x)
public partial class Game
{
    readonly Dictionary<Unit, int[]> _wt = new();
    readonly SortedDictionary<string, int> _wtMove = new(StringComparer.Ordinal), _wtFoe = new(StringComparer.Ordinal);
    readonly Dictionary<Unit, string> _wtKnew = new(); readonly HashSet<Unit> _wtSlept = new(); string _wtPlan; readonly HashSet<Unit> _wtSaw = new();
    bool WtOn => WatchLog && Mode == GameMode.Campaign;
    const int WtShots = 8;

    void WtBegin() { _wt.Clear(); _wtMove.Clear(); _wtFoe.Clear(); _wtKnew.Clear(); _wtSlept.Clear(); _wtSaw.Clear(); _wtPlan = null; }
    int[] WtOf(Unit u) { if (!_wt.TryGetValue(u, out var a)) _wt[u] = a = new int[1 + 3 * WtShots]; return a; }
    void WtTurn() { if (!WtOn) return; _wtKnew.Clear(); _wtSlept.Clear(); foreach (var e in Enemies) if (e.Alive && !e.Active) _wtSlept.Add(e); }
    /// Before the damage is taken off.
    internal void WtShot(ShotAnim s)
    {
        if (!WtOn || s.A.Team != Team.Player || s.D.Team != Team.Enemy) return;
        int k = 1 + WtShots * (s.Volley ? 2 : s.Reaction ? 1 : 0), dmg = s.Res.Hit ? Math.Min(s.Res.Damage, s.D.Hp) : 0; bool kill = s.Res.Hit && s.Res.Damage >= s.D.Hp; var a = WtOf(s.A);
        a[k]++; if (s.Res.Hit) a[k + 1]++; if (s.Res.Crit) a[k + 2]++; a[k + 3] += dmg; if (kill) a[k + 4]++;
        a[k + 5] += s.Res.Rolled > 0 ? s.Res.Rolled : s.Res.Odds.HitChance; a[k + 6] += s.Res.Odds.CritChance; if (s.Res.Odds.CoverLevel > 0) a[k + 7]++;
        if (!s.Reaction || s.Volley) return;
        string knew = _wtKnew.GetValueOrDefault(s.D) ?? (s.D.Active ? "B" : "U"); if (knew == "K" && _wtSaw.Contains(s.A)) knew = "S";
        void Add(string key) => _wtMove[key] = _wtMove.GetValueOrDefault(key) + 1;
        Add(knew); if (kill) Add(knew + "kill"); if (_rallied && _wtSlept.Contains(s.D) && s.D.Active) { Add(knew + "+r"); if (kill) Add(knew + "+rkill"); }
        if (_looking) { Add(knew + "+l"); if (kill) Add(knew + "+lkill"); }
    }
    /// A hostile has its plan and has not moved yet.
    void WtPlanned(Unit e)
    {
        _wtPlan = null; if (!WtOn) return;
        _wtSaw.Clear(); var m = AiFog ? Mind(e.PodId) : null; if (m != null) _wtSaw.UnionWith(m.InSight);
        string knew = m == null || m.Seen.Count > 0 || m.InSight.Count > 0 ? "K" : "B"; _wtKnew[e] = knew;
        var up = Players.Where(w => w.Alive && !w.Downed && w.OnOverwatch && !w.ReactedThisTurn && w.Ammo > 0).ToList(); if (up.Count == 0) return;
        bool Watched((int x, int y) t) => up.Any(w => WatchCovers(w, t.x, t.y));
        _wtPlan = knew + (PlayerOverwatchTiles.Count > 0 ? "w" : "") + (_aiPlan.Path.Count == 0 ? " stays " : _aiPlan.Path.Any(Watched) ? " x " : " moves ");
    }
    void WtActed(string act) { if (_wtPlan == null) return; string k = (_wtPlan + act).Replace(' ', '.'); _wtFoe[k] = _wtFoe.GetValueOrDefault(k) + 1; _wtPlan = null; }
    string WatchLine(Stats.MissionRec m)
    {
        if (!WtOn) return "";
        string key = $"slot {Stats.Slot} m {m.Mission}";
        return $"\nWTELE {key} obj {m.Objective} win {(m.Win ? 1 : 0)} squad " + string.Join(" ", _wt.Select(p => $"{p.Key.Name.Replace(' ', '_')}:{p.Key.Cls}:{WatchPieces(p.Key)}:{string.Join(",", p.Value)}"))
            + $"\nWMOVE {key} " + string.Join(" ", _wtMove.Select(p => $"{p.Key}={p.Value}")) + $"\nWFOE {key} " + string.Join(" ", _wtFoe.Select(p => $"{p.Key}={p.Value}"));
    }
    int WatchPieces(Unit u) => u.Ups.Concat(_run?.Doctrines ?? new()).Count(id => Upgrades.Works(id) && Upgrades.Of(id) is { Kind: not UpKind.Utility } r && (r.Tags & Tag.Watch) != 0);
}
