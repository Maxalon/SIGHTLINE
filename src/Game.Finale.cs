using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE FINALE IN TWO STAGES. SIGHTLINE_FINALESTAGES=0 restores the one-stage hunt.
//
//   1  The boss stands warded in the main place: nothing hurts it and it does nothing. Two relays feed
//      the ward, one in each lesser place, and each has to be cut with the charge verb.
//   2  With the second relay the ward falls. The boss and its retinue wake and come out.
//
// The force is the one the finale always had. The relays reuse SABOTAGE's sites, so the verb, its key, its
// noise, its markers and a CUSTODIAN's re-arm all work unchanged. Needs three places, else one stage.
public partial class Game
{
    public static bool FinaleStages = true;
    bool _relays;            // this board has the two stages
    bool _failing;           // both relays are cut and the round is not over
    public bool WardFailing => _failing;
    int _wardFell;           // the turn stage 2 began, 0 while the ward holds
    public bool RelayStage => _relays && _wardFell == 0;
    public bool StagedFinale => _relays;
    public bool Warded(Unit u) => u != null && RelayStage && u == Hvt;

    /// The pressure clock taxes sitting still. Walking to the relays is not that: it starts with stage 2.
    int PressureTurn => !_relays ? _turnCount : RelayStage ? 0 : _turnCount - _wardFell;

    /// Every damage path that does not go through CanTarget ends here.
    internal bool WardStops(Unit u)
    {
        if (!Warded(u)) return false;
        Fx.PopText(u.Pos + new System.Numerics.Vector2(0, -34), "WARDED", Pal.Suspect, 16f);
        return true;
    }

    void RelayCut()
    {
        if (!RelayStage || SabotageBlown.Count < SabotageSites.Count) return;
        _failing = true;
        ShowBanner("THE WARD IS FAILING", true, Audio.CueFor(Audio.GameEvent.Contact));
        BannerSub = "one round until it comes out: choose your ground";
    }

    /// The round after the second relay, as the player's turn begins.
    void WardFalls()
    {
        if (!RelayStage || !_failing) return;
        _failing = false; _wardFell = Math.Max(1, _turnCount);
        ShowBanner($"THE WARD IS DOWN - KILL THE {Run.FinaleBossName(Combat.MissionFaction).ToUpperInvariant()}", true, Audio.CueFor(Audio.GameEvent.Contact));
        BannerSub = "it knows where you are, and it is coming out";
        if (Hvt == null || !Hvt.Alive) return;
        Fx.Burst(Hvt.Pos, Pal.Suspect, 30, 260f, 0.7f, 4.5f, true);
        ActivatePod(Hvt.PodId);
        if (Players.Where(p => p.Alive && !p.Downed).OrderBy(p => Util.TileDist(p.X, p.Y, Hvt.X, Hvt.Y)).FirstOrDefault() is { } by) Learn(Hvt.PodId, by, by.X, by.Y);
    }
}
