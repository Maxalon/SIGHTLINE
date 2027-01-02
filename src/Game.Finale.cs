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
//      The ward comes back WardBack times on the way down, for one round each: no blow takes more than that share,
//      and until the player's next turn nothing hurts the boss, which goes on fighting. SIGHTLINE_WARDBACK=0: never.
//
// The force is the one the finale always had. The relays reuse SABOTAGE's sites, so the verb, its key, its
// noise, its markers and a CUSTODIAN's re-arm all work unchanged. Needs three places, else one stage.
public partial class Game
{
    public static bool FinaleStages = true;
    /// For the map, before the board is built: will the last target have a ward?
    public static bool FinaleWarded => FinaleStages && BoardCurve && Edges.Enabled;
    bool _relays;            // this board has the two stages
    bool _failing;           // both relays are cut and the round is not over
    public bool WardFailing => _failing;
    int _wardFell;           // the turn stage 2 began, 0 while the ward holds
    public bool RelayStage => _relays && _wardFell == 0;
    public bool StagedFinale => _relays;
    public static int WardBack = 2;
    int _wardBacks;          // how often it has come back
    bool _shell;             // it is back, until the player's next turn
    public bool WardIsBack => _shell;
    static string WardBackLine => WardBack > 0 ? $" Its ward comes back {(WardBack == 1 ? "once" : WardBack == 2 ? "twice" : WardBack + " times")} on the way down, for a round." : "";
    public bool Warded(Unit u) => u != null && ((RelayStage || _shell) && u == Hvt || u == _midWard);

    /// A shot on its way when the ward comes back, one more of the same watch, is stopped like any other: it went through, and took the target past the next mark, so that the second relay never burned. SIGHTLINE_WARDTIGHT=0.
    public static bool WardTight = true;
    /// What `dmg` really takes from this unit, and the ward coming back when it reaches the next mark.
    internal int WardHolds(Unit u, int dmg)
    {
        if (WardTight && dmg > 0 && WardStops(u)) { Stats.Log(_turnCount, (int)Team.Enemy, $"The ward stopped all {dmg} damage"); return 0; }
        dmg = HalfHolds(u, dmg);
        if (!_relays || RelayStage || _shell || u != Hvt || _wardBacks >= WardBack || dmg <= 0) return dmg;
        int mark = NextMark;
        if (u.Hp - dmg > mark || u.Hp < mark) return dmg;
        ShowBanner("THE WARD IS BACK", true, Audio.CueFor(Audio.GameEvent.Contact));
        BannerSub = "nothing hurts it until your next turn";
        LightRelay();
        _shell = true; _wardBacks++;
        if (WardAnswers(u) is { } said) BannerSub = $"{said}. {BannerSub}";
        Fx.Burst(u.Pos, Pal.Suspect, 24, 220f, 0.6f, 4f, true);
        int took = u.Hp - mark;
        if (took < dmg) Stats.Log(_turnCount, (int)Team.Enemy, $"The ward stopped {dmg - took} of {dmg} damage");
        return took;
    }

    /// The pressure clock taxes sitting still. Walking to the relays is not that: it starts with stage 2.
    /// In a tower it starts a turn later for every floor there is to climb.
    int PressureTurn => !_relays ? Atlas.Tall ? Math.Max(0, _turnCount - Atlas.Top) : _turnCount : RelayStage ? 0 : _turnCount - _wardFell;

    /// Every damage path that does not go through CanTarget ends here.
    internal bool WardStops(Unit u)
    {
        if (!Warded(u)) return false;
        Fx.PopText(u.Pos + new System.Numerics.Vector2(0, -34), "WARDED", Pal.Suspect, 16f);
        return true;
    }

    void RelayCut(int relay = -1)
    {
        Backlash(relay);
        if (!AutoPlay) Hud.HoldViewUntil = Inp.GetTime() + 1.6;
        if (RelayLit) { DarkRelay(); return; }
        if (_firstCut < 0 && SabotageBlown.Count > 0) _firstCut = SabotageBlown.First();
        if (!RelayStage || SabotageBlown.Count < SabotageSites.Count) return;
        _failing = true;
        ShowBanner("THE WARD IS FAILING", true, Audio.CueFor(Audio.GameEvent.Contact));
        BannerSub = RoofFight ? (Shocks ? "the roof is shocked for a turn. " : "") + "One round until it can be hurt: who goes up, who stays?" : "one round until it comes out: choose your ground";
    }

    /// The round after the second relay, as the player's turn begins.
    void WardFalls()
    {
        if (!RelayLit) _shell = false; MidWardFalls();
        LiftTurn(); ReserveTurn();
        if (!RelayStage || !_failing) return;
        _failing = false; _wardFell = Math.Max(1, _turnCount); StartLift();
        // before the banner: a group that hears the contact put its own over it, and nobody read that the lift is coming
        if (Hvt is { Alive: true })
        {
            Fx.Burst(Hvt.Pos, Pal.Suspect, 30, 260f, 0.7f, 4.5f, true);
            ActivatePod(Hvt.PodId);
            if (Players.Where(p => p.Alive && !p.Downed).OrderBy(p => Util.TileDist(p.X, p.Y, Hvt.X, Hvt.Y)).FirstOrDefault() is { } by) Learn(Hvt.PodId, by, by.X, by.Y);
        }
        ShowBanner($"THE WARD IS DOWN - KILL THE {Run.FinaleBossName(Combat.MissionFaction).ToUpperInvariant()}", true, Audio.CueFor(Audio.GameEvent.Contact));
        BannerSub = LiftOn ? $"its lift is here in {LiftLeft} rounds, and it {(RoofFight ? "holds the roof" : "is coming out")}{(LostTarget != null ? ". Marked where you saw it last" : Hvt is not { Alive: true } || Vision.Shows(Hvt) ? "" : ". Nobody has it in sight")}" : "it knows where you are, and it is coming out";
    }
}
