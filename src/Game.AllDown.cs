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

    /// Part of DOWNTEST.
    static void AllDownLegs(List<string> fails)
    {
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
