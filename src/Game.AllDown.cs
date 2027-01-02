using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// EVERYBODY IS DOWN. Nobody is left who could tend them, and up to three turns in a row held nothing but END TURN. Such a turn passes by
// itself now, after a moment to read it. The rules are as they were: the hostiles have their turns, the wounded their count, and a fire may still win it.
// The drill has nothing left to teach then and ends at once (CheckTraining). Bots end their own turns.
public partial class Game
{
    const float AllDownPause = 1.4f;
    float _allDownFor;

    /// Somebody lives, and nobody can do anything: no soldier up, no freed captive to walk, nobody aboard a lift to call.
    public bool AllDown => Players.Any(p => p.Alive && p.Downed) && !Players.Any(p => p.Alive && !p.Downed && (!p.IsVip || p.CanAct)) && Aboard.Count == 0;

    /// Once a frame in the player's turn with nothing moving. True: the turn was ended.
    bool PassAllDown(float dt)
    {
        if (AutoPlay || Mode == GameMode.Training || !AllDown) { _allDownFor = 0f; return false; }
        if (_allDownFor == 0f) { ShowBanner("NOBODY IS UP", true, Audio.SilentCue); BannerSub = "the turn passes by itself"; }
        if ((_allDownFor += dt * AnimSpeed) < AllDownPause) return false;
        _allDownFor = 0f; EndPlayerTurn(); return true;
    }

    /// The squad is dead or down and the freed captive walks on. Nothing said that the mission can still be won, or how far it is. Ending it there was tried and taken
    /// out again: by the bots' hands 71 of 122 such captives get out, some from four turns off (docs/measurements/sixth98/).
    public int? AloneTurns()
    {
        if (Objective != Objective.Rescue || CaptiveLocked || Vip is not { Alive: true, Downed: false } v || Aboard.Count > 0 || Players.Any(p => p.Alive && !p.Downed && !p.IsVip) || EvacZone.Count == 0) return null;
        var m = Grid.CostMap(v.X, v.Y, null, out _, 9999, CanTraverse(v)); int far = EvacZone.Select(t => (t.x, t.y) == (v.X, v.Y) ? 0 : m[t.x, t.y] > 0 ? m[t.x, t.y] : 9999).Min();
        return far >= 9999 ? null : Math.Max(LiftIn, (far + 2 * v.MoveBudget - 1) / Math.Max(1, 2 * v.MoveBudget));
    }
    void SayAlone()
    {
        if (AloneTurns() is not { } n) return;
        ShowBanner("THE CAPTIVE IS ALONE", true, Audio.SilentCue); BannerSub = $"the mission can still be won: {(n == 0 ? "they stand at the lift" : $"the lift is {Turns(n).ToLowerInvariant()} away")}"; BannerMax = BannerTimer = 3f;
    }

    /// Part of DOWNTEST: alone, the turn says so and how far it is; with one soldier up it does not.
    static void AloneLegs(List<string> fails)
    {
        foreach (bool one in new[] { false, true })
        {
            var g = new Game { NoPersist = true, ForcedObjective = Objective.Rescue }; g.StartMission(1); g._anims.Clear(); g.BriefLines = null; g.SquadConcealed = false; g.CaptiveLocked = false;
            if (g.Vip == null || g.EvacZone.Count == 0) { fails.Add("j:stage"); continue; }
            foreach (var p in g.Players.Where(p => !p.IsVip).Skip(one ? 1 : 0).ToList()) { p.Hp = 0; p.Alive = false; }
            g.Phase = Phase.EnemyTurn; g.StartPlayerTurn(); g.CheckEnd();
            if (g.Phase != Phase.PlayerTurn) fails.Add($"j:itIsOver,{one}"); if ((g.BannerText == "THE CAPTIVE IS ALONE" && g.BannerSub.Contains("away")) == one) fails.Add($"j:banner,{one}:{g.BannerText}/{g.BannerSub}");
        }
    }

    /// Part of DOWNTEST.
    static void AllDownLegs(List<string> fails)
    {
        AloneLegs(fails);
        // the drill is over with its second recruit, and not with its first
        var g = new Game { NoPersist = true }; g.BeginTraining(); g._anims.Clear(); g.BriefLines = null; g.Phase = Phase.PlayerTurn;
        void Fall(Unit u) { u.Hp = 0; g.KillUnit(u); g._anims.Clear(); }
        Fall(g.Players[0]); g.CheckEnd(); if (g.Phase != Phase.PlayerTurn || !g.Players[0].Downed) fails.Add("i:drillEndedWithOneUp");
        Fall(g.Players[1]); g.CheckEnd(); if (g.Phase != Phase.Lose) fails.Add("i:drillPlaysOnWithBothDown");
        // elsewhere the turns pass without a key, and the count runs as ever
        foreach (bool one in new[] { true, false })
        {
            g = new Game { NoPersist = true, ForcedObjective = Objective.Eliminate }; g.StartMission(1); g._anims.Clear(); g.BriefLines = null; g.Phase = Phase.PlayerTurn; g.SquadConcealed = false;
            foreach (var e in g.Enemies) e.Alert = AlertLevel.Unaware;
            foreach (var p in g.Players.Skip(one ? 1 : 0)) Fall(p);
            int turn = g._turnCount, went = 0; for (int i = 0; i < 60 * 60 && g._turnCount < turn + 2 && g.Phase is Phase.PlayerTurn or Phase.EnemyTurn; i++) { g.Update(1f / 60f); went = g._turnCount - turn; }
            if (one ? went != 0 : went == 0 && g.Phase == Phase.PlayerTurn) fails.Add(one ? "i:turnPassedWithOneUp" : "i:allDownTurnWaitsForAKey");
        }
    }
}
