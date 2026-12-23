using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// EXPERIENCE. A rank is earned by being on the mission and doing its job; kills are a small part of it.
/// Every number is in docs/POWER-CURVE.md section 5. `SIGHTLINE_XP=kills` restores rank by kills alone.
public static class Xp
{
    public static bool ByKills;

    /// What each rank costs in total (index = Run.Ranks).
    public static readonly int[] Need = { 0, 10, 25, 55, 90, 115, 160, 215 };

    public const int Mission = 15, Bench = 8;          // cleared, deployed and alive / sat it out
    public const int Bonus = 3, EliteNode = 5;         // to every deployed soldier
    public const int Act = 2, ActCap = 4;              // a hack step, charge, grab, free, or an ally back up
    public const int Kill = 1, EliteKill = 2, FightCap = 4;   // to every soldier who had a hand in it
    public const int PerOldKill = 4;                   // what a "+1 kill credit" of a contract or an event is worth
    public const int Wave = 8;                         // LAST STAND has no missions: a cleared wave is half of one

    /// The four places a mission's XP comes from (indices of Unit.XpLast).
    public static readonly string[] Source = { "mission", "bonus", "objective", "fight" };

    static int[] Track => ByKills ? Run.KillReq : Need;
    public static int Of(Unit u) => ByKills ? u.Kills : u.Xp;
    public static bool RankDue(Unit u) => u.Rank < Run.Ranks.Length - 1 && Of(u) >= Track[u.Rank + 1];
    public static int ToNext(Unit u) => u.Rank >= Run.Ranks.Length - 1 ? 0 : Math.Max(0, Track[u.Rank + 1] - Of(u));

    /// Enough on the books for `rank`, whichever way ranks are counted (harness and tests).
    public static void Bank(Unit u, int rank)
    {
        u.Kills = Math.Max(u.Kills, Run.KillReq[rank]);
        u.Xp = Math.Max(u.Xp, Need[rank]);
    }

    /// "mission 15  bonus 3  fight 4": only what was earned.
    public static string Sources(Unit u, string sep = "  ")
    {
        if (u.XpLast == null) return "";
        var parts = new List<string>();
        for (int i = 0; i < u.XpLast.Length && i < Source.Length; i++)
            if (u.XpLast[i] > 0) parts.Add($"{(i == 0 && u.XpLast[0] == Bench ? "bench" : Source[i])} {u.XpLast[i]}");
        return string.Join(sep, parts);
    }
}

public partial class Game
{
    // This mission's ledger. Paid into Unit.Xp once, on the way into the debrief.
    readonly Dictionary<Unit, int> _xpActs = new(), _xpFight = new();
    readonly Dictionary<Unit, HashSet<Unit>> _hands = new();   // hostile -> who hurt, marked, pinned or moved it this round
    bool XpDoubled => _run != null && _run.Contract == Contract.LivingLegends;

    void ClearXpLedger() { _xpActs.Clear(); _xpFight.Clear(); _hands.Clear(); }

    /// `by` had a hand in whatever happens to `foe` until the squad's next turn.
    public void XpTouch(Unit by, Unit foe)
    {
        if (by == null || foe == null || by.Team != Team.Player || by.IsVip || foe.Team != Team.Enemy) return;
        if (!_hands.TryGetValue(foe, out var who)) _hands[foe] = who = new HashSet<Unit>();
        who.Add(by);
    }

    void XpFoeDown(Unit foe)
    {
        if (!_hands.Remove(foe, out var who)) return;
        int k = XpDoubled ? 2 : 1, pts = k * (foe.Cls == "ELITE" ? Xp.EliteKill : Xp.Kill);
        foreach (var u in who)
            if (u.Alive) _xpFight[u] = Math.Min(k * Xp.FightCap, _xpFight.GetValueOrDefault(u) + pts);
    }

    /// `u` did a piece of the mission's work.
    void XpAct(Unit u)
    {
        if (u == null || u.IsVip || u.Team != Team.Player) return;
        _xpActs[u] = Math.Min(Xp.ActCap, _xpActs.GetValueOrDefault(u) + Xp.Act);
    }

    /// Pay the mission that was just won. Runs once, before the debrief turns XP into ranks, and before
    /// the barracks are saved, so a CONTINUE finds it paid.
    void PayMissionXp()
    {
        int extra = (Secondary != SecondaryKind.None && SecondaryAchieved() ? Xp.Bonus : 0)
                  + (_run.CurrentNode?.Kind == NodeKind.Elite ? Xp.EliteNode : 0);
        foreach (var u in _run.Squad)
        {
            if (u.IsVip) continue;
            if (!u.Benched) u.Missions++;
            u.XpLast = null;
            if (Xp.ByKills) continue;
            u.XpLast = u.Benched ? new[] { Xp.Bench, 0, 0, 0 }
                : new[] { Xp.Mission, extra + (_run.Contract == Contract.IronVeterans ? Xp.PerOldKill : 0), _xpActs.GetValueOrDefault(u), _xpFight.GetValueOrDefault(u) };
            u.Xp += u.XpLast.Sum();
        }
        ClearXpLedger();
    }

    /// LAST STAND: a cleared wave pays everyone standing. Ranks still cash in every third wave.
    void PayWaveXp()
    {
        if (!Xp.ByKills)
            foreach (var u in _run.Squad)
                if (u.Alive && !u.IsVip)
                {
                    u.XpLast = new[] { Xp.Wave, 0, _xpActs.GetValueOrDefault(u), _xpFight.GetValueOrDefault(u) };
                    u.Xp += u.XpLast.Sum();
                }
        ClearXpLedger();
    }
}
