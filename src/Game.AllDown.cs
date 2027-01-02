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

    /// SIGHTLINE_LONECAPTIVE=1: the freed captive plays on alone, however far the lift is, when the squad is dead or down. Four turns and more of one unarmed
    /// civilian among the hostiles, and then RUN OVER. Now they go on only while they can still make it: a lift within two turns' walk.
    public static bool LoneCaptive;
    const int LoneTurns = 2;
    /// Asked in the player's turn. True: nobody who can fight stands, nobody is aboard, and no lift is near enough for the captive.
    public bool CaptiveStranded()
    {
        if (LoneCaptive || Objective != Objective.Rescue || Phase != Phase.PlayerTurn || CaptiveLocked || Vip is not { Alive: true } v || Aboard.Count > 0 || Players.Any(p => p.Alive && !p.Downed && !p.IsVip) || AliveEnemies().Count == 0) return false;
        if (v.Downed || LiftIn > LoneTurns || ExtractionArena && !ExtractionLive) return true;
        var m = Grid.CostMap(v.X, v.Y, null, out _, 2 * LoneTurns * v.MoveBudget, CanTraverse(v));
        return !EvacZone.Concat(BeaconZone).Any(t => (t.x, t.y) == (v.X, v.Y) || m[t.x, t.y] > 0 && m[t.x, t.y] <= 2 * LoneTurns * v.MoveBudget);
    }
    /// What the end says of it.
    string StrandedWhy => $"Nobody was left to take the captive to the lift on mission {_run.Mission}.";

    /// Part of DOWNTEST: near the lift they play on, far from it it is over at once.
    static void StrandedLegs(List<string> fails)
    {
        foreach (bool down in new[] { false, true }) foreach (bool near in new[] { true, false })
        {
            var g = new Game { NoPersist = true, ForcedObjective = Objective.Rescue }; g.StartMission(1); g._anims.Clear(); g.BriefLines = null; g.Phase = Phase.PlayerTurn; g.SquadConcealed = false; g.CaptiveLocked = false;
            if (g.Vip == null || g.EvacZone.Count == 0) { fails.Add("j:stage"); continue; }
            var z = g.EvacZone[0]; (int x, int y)? far = null, by = null; var m = g.Grid.CostMap(z.x, z.y, null, out _, 9999);
            for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) if (g.UnitAt(x, y) == null && !g.EvacZone.Contains((x, y))) { if (m[x, y] > 0 && m[x, y] <= g.Vip.MoveBudget) by ??= (x, y); if (m[x, y] > 5 * g.Vip.MoveBudget) far ??= (x, y); }
            if (far == null) { g.Vip.Mobility = 2; for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) if (g.UnitAt(x, y) == null && m[x, y] > 5 * g.Vip.MoveBudget) far ??= (x, y); }
            if ((near ? by : far) is not { } at) { fails.Add($"j:noTile,{near}"); continue; }
            (g.Vip.X, g.Vip.Y) = at; g.Vip.SyncPos(); g.Vip.ActionsLeft = 2;
            foreach (var p in g.Players.Where(p => !p.IsVip).ToList()) { p.Hp = 0; if (down) (p.Downed, p.Alive) = (true, true); else p.Alive = false; }
            g.CheckEnd(); if (near != (g.Phase == Phase.PlayerTurn && g.Ending == null)) fails.Add($"j:{(near ? "aLiftNearByAndItIsOver" : "theCaptivePlaysOnAlone")},down={down}");
        }
    }

    /// Part of DOWNTEST.
    static void AllDownLegs(List<string> fails)
    {
        StrandedLegs(fails);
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
