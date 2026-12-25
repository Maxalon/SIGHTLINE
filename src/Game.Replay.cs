using System;
using System.IO;
using System.Linq;

namespace Sightline;

// ONE MISSION, MANY TIMES. A whole campaign costs two seconds and says one thing about its last mission. This keeps the
// run as it stands before every mission and plays one of them again, as often as asked, under other levers.
//   SIGHTLINE_SNAPDIR=dir    on a SIGHTLINE_BALANCE batch: write h<heat>-s<slot>-m<mission>.json, first tries only
//   SIGHTLINE_REPLAY=dir:m[-m2][:repeats[:objective]]   on a batch with heat, base and policy: play those instead
// One REPLAY line a mission: won at the first try, turns, who fell. The dice are seeded by slot, mission and repeat.
public static class Replay
{
    public static string SnapDir;
    static string Name(int heat, int slot, int m) => $"h{heat}-s{slot}-m{m}.json";
    public static void Snap(Run run, int mission)
    {
        if (SnapDir == null || run == null || Stats.Slot < 0) return;
        string f = Path.Combine(SnapDir, Name(run.StartHeat, Stats.Slot, mission));
        if (!File.Exists(f)) { Directory.CreateDirectory(SnapDir); File.WriteAllText(f, SaveGame.Text(run)); }
    }

    /// SIGHTLINE_SNAP2=dir: also the run as the second try of a finale starts, one file a second try, and a line on how the first ended.
    /// Played with SIGHTLINE_REPLAY=dir:10 like any other: what is replayed is then the second try.
    public static string SnapSecond;
    public static void Second(Run run, string how)
    {
        if (SnapSecond == null || Stats.Slot < 0 && _slot < 0 || run.Mission != Run.MaxMissions) return;
        int slot = (_slot < 0 ? Stats.Slot : _slot) * 10 + Game.RoofSalt; Directory.CreateDirectory(SnapSecond);
        File.WriteAllText(Path.Combine(SnapSecond, Name(run.StartHeat, slot, run.Mission)), SaveGame.Text(run));
        Console.WriteLine($"SECOND slot {slot} heat {run.StartHeat} {how} squad {string.Join(",", run.Squad.Where(u => !u.Benched).Select(u => $"{u.Rank}/{u.Hp}/{u.MaxHp}/{u.Xp}"))}");
    }
    static int _slot = -1;

    public static void Play(string spec, int heat, int from, int count, string policy)
    {
        SnapDir = null;
        var f = spec.Split(':'); var ms = f[1].Split('-').Select(int.Parse).ToArray(); int reps = f.Length > 2 ? int.Parse(f[2]) : 1;
        Objective? obj = f.Length > 3 ? Enum.Parse<Objective>(f[3], true) : null;
        for (int slot = from; slot < from + count; slot++)
            for (int m = ms[0]; m <= ms[^1]; m++)
            {
                string file = Path.Combine(f[0], Name(heat, slot, m)); if (!File.Exists(file)) continue;
                for (int r = 0; r < reps; r++) { Game.RoofSalt = r; _slot = slot; Console.WriteLine($"REPLAY slot {slot} heat {heat} m {m} rep {r} {Game.ReplayMission(SaveGame.FromText(File.ReadAllText(file)), m, 60000 + slot * 100 + m * 10 + r, policy, obj)}"); }
            }
    }
}

public partial class Game
{
    public static string ReplayMission(Run run, int m, int seed, string policy, Objective? obj)
    {
        Util.Reseed(seed);
        var g = new Game { NoPersist = true, AutoPlay = true, SmartPlay = true, ForcedObjective = obj };
        g.SeedSloppy(1); g.SetPolicy(policy); g.ResetModeState(); g._run = run; g.Players = run.Squad;
        bool spent = run.CheckpointUsed; int lost = run.MissionsLost, turns = 0, f = 0;
        g.SetupMission(m); var o = g.Objective; int men = g.Players.Count(p => !p.IsVip), foes = g.Enemies.Count, fell = 0, turn2 = 0;
        for (; f < AutoFrameCap && g.Phase is Phase.PlayerTurn or Phase.EnemyTurn && run.CheckpointUsed == spent; f++)
        {
            fell = Math.Max(fell, g.Players.Count(p => !p.IsVip && (!p.Alive || p.Downed)));
            turns = Math.Max(turns, g._turnCount); if (turn2 == 0 && g._wardFell > 0) turn2 = g._wardFell;
            g.Update(1f / 60f);
        }
        bool win = g.Phase != Phase.Lose && run.CheckpointUsed == spent && run.MissionsLost == lost && f < AutoFrameCap;
        return $"obj {o} win {(win ? 1 : 0)} turns {turns} stage2 {turn2} men {men} foes {foes} fell {fell} lit {Math.Max(0, g._lift)} cut {g.RelaysRecut} fac {Combat.MissionFaction} {(f >= AutoFrameCap ? "FRAMECAP" : g.Phase)}{g._rtLast ?? g.RtLine()}";
    }
}
