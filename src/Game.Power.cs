using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE POWER INDEX (docs/POWER-CURVE.md §1). SIGHTLINE_POWERTEST=1 on top of a SIGHTLINE_BALANCE batch keeps a copy of
// the squad as it stands before every mission, and when the campaigns are done sends each copy, healed, against the
// same eight hostiles on the same 18x11 boards. Index = hostile HP removed per player turn, mission 1 = 100.
// Mission 1 is one squad and three fights, so the index of two batches cannot be compared: compare hp/turn.
// A measurement: the campaigns it rides on are not touched.
public static class PowerProbe
{
    public static bool On;
    public const int Boards = 3, TurnCap = 15;
    /// SIGHTLINE_POWERHP=n: that much more HP on each of the eight. At 0 a grown squad clears them as fast as it can walk to them.
    public static int Tougher;
    static readonly List<(int slot, int mission, Run run)> _snaps = new();
    public static void Snap(Run run, int mission) { if (On && !_playing) _snaps.Add((Stats.Slot, mission, SaveGame.Copy(run))); }
    static bool _playing;

    public static string Report(string policy)
    {
        _playing = true;
        // the first try at a mission only: a second one is a smaller squad on the same rank
        var rows = _snaps.GroupBy(s => (s.slot, s.mission)).Select(g => g.First())
            .Select(s => { var r = Enumerable.Range(0, Boards).Select(b => Game.PowerRun(s.run, policy, b)).ToList();
                           return (s.slot, s.mission, n: s.run.Squad.Count(u => !u.Benched), rank: s.run.Squad.Average(u => u.Rank), line: s.run.Squad.Where(u => !u.Benched && !u.IsVip).Select(u => Specialist.Of(u, s.run.Doctrines).Count).DefaultIfEmpty(0).Average(),
                                   tempo: r.Average(x => x.removed / (double)x.turns), turns: r.Average(x => x.turns), cleared: r.Count(x => x.cleared) / (double)Boards); }).ToList();
        // the instrument itself: every squad hurts somebody, and the same squad plays the same fight twice
        bool sound = rows.Count > 0 && rows.All(r => r.tempo > 0) && Game.PowerRun(_snaps[0].run, policy, 0) == Game.PowerRun(_snaps[0].run, policy, 0);
        _playing = false; _snaps.Clear();
        double one = rows.Where(r => r.mission == 1).Select(r => r.tempo).DefaultIfEmpty(1).Average();
        var o = new List<string> { "POWERTEST mission runs squad rank line index se turns cleared hp/turn" };
        foreach (var m in rows.GroupBy(r => r.mission).OrderBy(m => m.Key))
        {
            double mean = m.Average(r => r.tempo), sd = Math.Sqrt(m.Sum(r => (r.tempo - mean) * (r.tempo - mean)) / Math.Max(1, m.Count() - 1));
            o.Add(FormattableString.Invariant($"POWERTEST {m.Key} {m.Count()} {m.Average(r => r.n):0.0} {m.Average(r => r.rank):0.0} {m.Average(r => r.line):0.0} {100 * mean / one:0} {100 * sd / Math.Sqrt(m.Count()) / one:0.0} {m.Average(r => r.turns):0.00} {m.Average(r => r.cleared):0.00} {mean:0.00}"));
        }
        // the gate of §1: the squads that reached mission 9, then and at mission 2
        var late = rows.Where(r => r.mission == 9).ToDictionary(r => r.slot); var early = rows.Where(r => r.mission == 2 && late.ContainsKey(r.slot)).ToList();
        if (early.Count > 0) o.Add(FormattableString.Invariant($"POWERTEST gate: {early.Count} squads, turns at mission 2 {early.Average(r => r.turns):0.00}, at mission 9 {early.Average(r => late[r.slot].turns):0.00}"));
        o.Add("POWERTEST: " + (sound ? "PASS" : "FAIL a squad did nothing, or a fight did not repeat"));
        return string.Join("\n", o);
    }
}

public partial class Game
{
    /// One squad against the fixed force. Rolls are seeded by the board, so every squad meets the same dice stream.
    public static (int removed, int turns, bool cleared) PowerRun(Run squad, string policy, int board)
    {
        bool curve = BoardCurve, stats = Stats.Enabled; BoardCurve = false; Stats.Enabled = false;
        try
        {
            Util.Reseed(91000 + board);
            var g = new Game { NoPersist = true, AutoPlay = true, SmartPlay = true, ForcedObjective = Sightline.Objective.Eliminate };
            g.SeedSloppy(1); g.SetPolicy(policy); g.ResetModeState();
            var run = g._run = SaveGame.Copy(squad);
            run.MapSeed = 7001 + board; run.HeatLevel = run.StartHeat = 0; run.LossStreak = 0; run.PrepFaction = Faction.None;
            if (run.CurrentNode is { } at) { at.Card = Run.StandardCard(2); at.Faction = Faction.None; at.Kind = NodeKind.Combat; }
            foreach (var u in run.Squad) { u.Hp = u.MaxHp; u.Wound = 0; }
            g.SetupMission(2);
            var seats = g.Enemies.Select(e => (e.X, e.Y)).ToList();
            for (int x = Cfg.GridW - 1; x >= 0 && seats.Count < 8; x--) for (int y = 0; y < Cfg.GridH && seats.Count < 8; y += 2)
                if (g.Grid.IsFloor(x, y) && !seats.Contains((x, y)) && !g.Players.Any(p => Util.ChebyDist(p.X, p.Y, x, y) < 7)) seats.Add((x, y));
            g.Enemies.Clear();
            for (int i = 0; i < 8 && i < seats.Count; i++)
            {
                bool big = i % 4 == 3;
                var e = Mission.Hostile("POST", big ? "BRUISER" : "GRUNT", big ? WeaponKind.Lmg : WeaponKind.Rifle, (big ? 10 : 7) + PowerProbe.Tougher, 60, big ? 5 : 6, seats[i].X, seats[i].Y);
                e.PodId = i / 2; e.Alert = AlertLevel.Alert; g.Enemies.Add(e);
            }
            g.RefreshCombatRoster();
            var eight = g.Enemies.ToList(); int all = eight.Sum(e => e.Hp), turns = 1;
            for (int f = 0; f < AutoFrameCap && g.Phase is Phase.PlayerTurn or Phase.EnemyTurn; f++)
            {
                g.Update(1f / 60f);
                if (g.Phase is Phase.PlayerTurn or Phase.EnemyTurn) turns = g._turnCount;
                if (turns > PowerProbe.TurnCap || eight.All(e => !e.Alive)) break;
            }
            return (all - eight.Sum(e => e.Alive ? Math.Max(0, e.Hp) : 0), Math.Min(turns, PowerProbe.TurnCap), eight.All(e => !e.Alive));
        }
        finally { BoardCurve = curve; Stats.Enabled = stats; }
    }
}
