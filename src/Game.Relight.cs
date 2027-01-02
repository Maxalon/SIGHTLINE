using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE LIFT AND THE BURNING RELAY: what stage 2 of the finale threatens. SIGHTLINE_RELIGHT=0 restores the ward that
// came back for one round by itself, and a boss that waited to be killed.
//
//   The moment the ward is down the boss calls its lift. It is here in LiftRounds rounds, and then the run is lost.
//   Each time the ward comes back, a cut relay burns again: the one cut first, then the other. While it burns the ward
//   holds, and from the squad's next turn on a round that ends with it burning counts LiftBurn times. Cutting it ends both.
//
// So the squad knows from the first round which relay is next and at how many HP, and decides: who waits there, and
// when to push the boss over the mark. Nothing here adds a body or a point of HP, and the count ends every finale.
public partial class Game
{
    public static bool Relight = true;
    public static int LiftRounds = 5, LiftBurn = 2, CallFrom = 3, LiftRecruit = 3;

    int _firstCut = -1;      // which relay the squad cut first
    int _lit = -1;           // the relay that burns, -1 none
    bool _litNew;            // it lit this round: a warning, it cannot be cut yet and costs nothing yet
    int _lift = -1;          // rounds the squad still has, the running one included; -1: no lift is coming
    (int x, int y) _call = (-1, -1);      // where the lift is heading: the boss's tile as the round began
    public int RelaysRecut;  // relays cut a second time

    public bool RelayLit => _lit >= 0;
    public bool LitWarning => _litNew;
    public int LitRelay => _lit;
    public bool LiftOn => _lift >= 0;
    public int LiftLeft => Math.Max(0, _lift);
    /// How many rounds the count loses if this turn ends as it stands.
    public int LiftCost => RelayLit && !_litNew && _litGrace == 0 ? LiftBurn : 1;
    int _litGrace;               // the finale on the roof: rounds that still count once, because the way to the relay is a floor or two longer
    public bool ItLeft => _lift == 0;
    /// The relay that burns the next time the ward comes back, -1 when none will, and the HP that brings it back.
    public int NextRelay => Relight && StagedFinale && !RelayStage && !RelayLit && _wardBacks < WardBack && _firstCut >= 0 ? (_firstCut + _wardBacks) % SabotageSites.Count : -1;
    public int NextMark => Hvt == null || _wardBacks >= WardBack ? 0 : Math.Max(1, Hvt.MaxHp * (WardBack - _wardBacks) / (WardBack + 1));
    public string RelayName(int i) => i < 0 || SabotageSites.Count < 2 ? "RELAY" : RoofFight ? $"{FloorWord(Grid.FloorAt(SabotageSites[i].x))} RELAY" : SabotageSites[i].y <= SabotageSites[1 - i].y ? "NORTH RELAY" : "SOUTH RELAY";

    void ClearRelight() { _firstCut = _lit = _lift = -1; _litNew = false; _litGrace = 0; _call = (-1, -1); RelaysRecut = 0; }

    /// RECRUIT has three rounds more: a first squad does not know yet that somebody has to wait at the relay.
    public static int LiftFor(int heat) => LiftRounds + (Heat.IsRecruit(heat) ? LiftRecruit : 0);

    int LiftHere => LiftFor(_run?.HeatLevel ?? 0) + (RoofFight ? RoofLift : 0);
    void StartLift() { if (Relight) { _lift = LiftHere; HearCall(); } }

    /// With CallFrom rounds left the lift homes in on the boss, and that gives its place away at the start of every round:
    /// nobody runs out of rounds against a target they cannot find. The tile is marked, the boss itself is not drawn.
    void HearCall()
    {
        if (_lift > CallFrom) { _call = (-1, -1); return; }
        _call = Hvt is { Alive: true } ? (Hvt.X, Hvt.Y) : (-1, -1);
        if (BotFog && Hvt is { Alive: true }) _seenFoes[Hvt] = (Hvt.Ghost(), _turnCount);
    }
    public (int x, int y)? CallTile => LiftOn && _call.x >= 0 && Hvt is { Alive: true } && !Vision.Shows(Hvt) ? _call : null;

    /// The clock runs, the target is out of sight and its place is not given away yet: where the squad saw it last, never where it is.
    public (int x, int y, int ago)? LostTarget => LiftOn && CallTile == null && Hvt is { Alive: true } && !Vision.Shows(Hvt) ? View3D.SightingOf(Hvt) : null;
    /// The same in words, for the line under the objective; empty while it is in sight.
    public string TargetWhere => !LiftOn || Hvt is not { Alive: true } || Vision.Shows(Hvt) ? "" : CallTile != null ? " Its lift gives its place away: it is marked."
        : LostTarget != null ? " It is marked where you saw it last." : $" Nobody knows where it is. With {CallFrom} rounds left its lift gives its place away.";

    /// The ward comes back: called with `_wardBacks` still counting the ones before this.
    void LightRelay()
    {
        int i = NextRelay; if (i < 0) return;
        _lit = i; _litNew = true; _litGrace = RoofFight ? RoofGrace : 0; SabotageBlown.Remove(i);
        ShowBanner($"THE WARD IS BACK - THE {RelayName(i)} BURNS", true, Audio.CueFor(Audio.GameEvent.Contact));
        BannerSub = "cut it next turn to hurt the target again";
        var at = Util.TileCenter(SabotageSites[i].x, SabotageSites[i].y);
        Fx.Burst(at, Pal.Foe, 24, 240f, 0.6f, 4.5f, true);
    }

    /// The player's turn begins: the lift is a round nearer, or LiftBurn rounds if a relay burned through the last one.
    void LiftTurn()
    {
        if (_lift <= 0) return;
        _lift = Math.Max(0, _lift - LiftCost); if (RelayLit && !_litNew && _litGrace > 0) _litGrace--; _litNew = false;
        if (_lift == 0) return;                                     // CheckEnd reads it
        HearCall();
        if (RelayLit)
        {
            ShowBanner($"CUT THE {RelayName(_lit)}", true, Audio.CueFor(Audio.GameEvent.Reinforce));
            BannerSub = $"its lift: {Rounds(_lift)} - {(_litGrace > 0 ? "from the next round on" : "each round")} it burns counts {(LiftBurn == 2 ? "twice" : LiftBurn + " times")}";
        }
        else if (_lift <= 2) { ShowBanner(_lift == 1 ? "LAST ROUND" : "ITS LIFT IS CLOSE", true, Audio.CueFor(Audio.GameEvent.Reinforce)); BannerSub = _lift == 1 ? "kill it now, or it is gone" : "2 rounds left"; }
    }
    static string Rounds(int n) => n == 1 ? "1 round" : n + " rounds";

    void DarkRelay()
    {
        string name = RelayName(_lit);
        SabotageBlown.Add(_lit); _lit = -1; _litNew = false; _shell = false; RelaysRecut++;
        ShowBanner($"THE {name} IS CUT", false, Audio.CueFor(Audio.GameEvent.Contact)); BannerSub = "the ward is down: it can be hurt" + (Shocks ? ", and whoever is up there is shocked" : "");
    }

    // ── it got away ──

    /// The lift took the target and the run's one second try is left. Nobody was beaten, so it is a lost mission by the
    /// rules of Game.Failed.cs, without the barracks: the bleeding are left behind, the rest go through the usual debrief
    /// (wounds, field medicine, no pay, no XP) with the bench, recruits take the empty seats, and the finale starts again.
    /// With nobody on their feet it is a wipe, by the wipe's rules.
    bool TryAgain()
    {
        if (!SecondTryLeft) return false;
        if (Holds(false, () => TryAgain(), "AGAIN")) return true;
        foreach (var p in Players) p.Carrying = p.CarriedBy = null;
        var bleeding = Players.Where(p => p.Alive && p.Downed && !p.IsVip).ToList();
        foreach (var p in bleeding) LeaveBehind(p);
        if (!SomebodyStands) return TryReinforcements();
        RtKeep(); _run.CheckpointUsed = true;
        _run.LastMissionFaction = Combat.MissionFaction;
        Combat.EndMission(_run.ActiveBoons);
        var bench = _run.Squad.Where(u => u.Benched && u.Alive).ToList();
        _run.Squad = Players.Where(p => p.Alive && !p.IsVip).ToList();
        foreach (var b in bench) if (!_run.Squad.Contains(b)) _run.Squad.Add(b);
        Stats.EndVerbMission(Players);
        Stats.EndMission(false, _turnCount, _run.Squad.Count, Enemies.Count(e => !e.Alive), Stats.MissionRedeployed);
        int bestXp = _run.BestXp(_run.Mission - 1), kept = _run.Squad.Count; var stayed = _run.Squad.ToList();
        PayNothing();
        _run.DebriefSurvivors(atOnce: true);
        FillSeats(_run.Deployed.Count, _run.TakenCallsigns(), bestXp);
        if (Relief && !(ReliefAsks && !AutoPlay)) foreach (var u in _run.Squad.Except(stayed)) Train(u);      // and the one the debrief sent: no barracks comes after this mission
        ThenGo(() => OnceMore(kept, bleeding)); return true;
    }

    void OnceMore(int kept, List<Unit> bleeding)
    {
        FallBack();
        Replay.Second(_run, $"escape kept {kept} left {bleeding.Count} killed {Enemies.Count(e => !e.Alive)} of {Enemies.Count + HeldBack} turns {_turnCount} boss {Hvt?.Hp ?? 0}");
        SetupMission(_run.Mission);
        ShowBanner("IT GOT AWAY - ONE MORE TRY", true, Audio.CueFor(Audio.GameEvent.Reinforce));
        BannerSub = GuardLeft is { } left ? $"{kept} still with you{(bleeding.Count > 0 ? $", {bleeding.Count} left behind" : "")}. {left}. Last try"
            : $"{(kept == 1 ? "1 soldier is" : kept + " soldiers are")} still with you" + (bleeding.Count > 0 ? $", {bleeding.Count} left behind" : "") + ". The next time it gets away the run is over";
        BannerMax = BannerTimer = 4f;      // two lines that matter, on a board that is new
    }

    // ── words ──

    /// Nothing is left to try again with, and the player should know before the lift comes.
    string LastTry => SecondTryLeft ? "" : " This is the last try.";

    /// The briefing's lines about stage 2, a step each.
    string[] LiftLines
    {
        get
        {
            var l = new List<string> { $"2. Then it calls a lift. Kill it within {LiftHere} rounds." + LastTry };
            if (WardBack <= 0) return l.ToArray();
            string at = Hvt == null ? "On the way down" : "At " + string.Join(" and at ", Enumerable.Range(0, WardBack).Select(i => Math.Max(1, Hvt.MaxHp * (WardBack - i) / (WardBack + 1)))) + " HP";
            l.Add($"3. {at} a relay burns and the ward is back. Cut that relay to go on. {(RoofFight && RoofGrace > 0 ? "From its second round on" : "While it burns")}, every round counts as {(LiftBurn == 2 ? "two" : LiftBurn.ToString())}.");
            if (AnswerBrief is { } answer) l.Add(answer);
            return l.ToArray();
        }
    }
    /// The objective line of stage 2, null where the old one stands.
    public string LiftText => !LiftOn ? null : (RelayLit ? _litNew ? $"2/2  {RelayName(_lit)} BURNS" : $"2/2  CUT THE {RelayName(_lit)}" : "2/2  KILL IT") + (LiftLeft == 0 ? "  ITS LIFT IS HERE" : LiftLeft == 1 ? "  LAST ROUND" : $"  LIFT IN {LiftLeft}");
    public string RelayNote(int i) => RelayLit && _lit == i ? _litNew ? "BURNS - CUT IT NEXT TURN" : RelayShelled ? "CUT IT AND GET CLEAR" : _litGrace > 0 ? $"CUT IT - LIFT COMES {(LiftBurn == 2 ? "TWICE" : LiftBurn + " TIMES")} AS FAST FROM NEXT ROUND" : $"CUT IT - LIFT COMES {(LiftBurn == 2 ? "TWICE" : LiftBurn + " TIMES")} AS FAST" : i == NextRelay ? $"CUT IT AGAIN ONCE THE BOSS IS AT {NextMark} HP" : null;

    // ── the bots ──

    public static bool BotKeeper = true;

    /// The soldier who gets to this relay first, and in how many turns. Standing soldiers, whether or not they have acted.
    (Unit who, float turns) Runner(int relay)
    {
        var (gx, gy) = SabotageSites[relay]; var d = GoalMap(gx, gy);
        Unit best = null; float bt = float.PositiveInfinity;
        foreach (var p in Players)
        {
            if (!p.Alive || p.Downed || p.IsVip || d[p.X, p.Y] < 0) continue;
            float t = d[p.X, p.Y] / (2f * Math.Max(1, p.MoveBudget));
            if (t < bt) { bt = t; best = p; }
        }
        return (best, bt);
    }

    /// What a squad that has read the briefing does about the relays, before anything else. True when it acted.
    bool RelayOrders()
    {
        if (!StagedFinale || !Relight || RelayStage && !RoofFight) return false;
        bool Walk(Unit who, int relay) { Selected = who; RecomputeMoveCost(); return TryMoveTowardTile(who, SabotageSites[relay].x, SabotageSites[relay].y); }
        if (RelayLit && !_litNew)
        {
            if (Players.FirstOrDefault(CanHack) is { } near) { Selected = near; DoHack(); return true; }
            var (who, _) = Runner(_lit);
            if (who != null && who.CanAct && Walk(who, _lit)) return true;
            if (!RoofFight) return false;
        }
        if (RoofFight) return RoofOrders();
        // one soldier waits within reach of the relay that burns next: only the bot that plans thinks of it. A second one
        // waiting at the other relay while this one burns was tried, and costs more shots than it saves rounds
        int next = RelayLit ? _lit : NextRelay;
        if (!BotSearch || !BotKeeper || next < 0) return false;
        var (keeper, far) = Runner(next);
        return keeper != null && keeper.CanAct && far > 0.5f && (keeper.ActionsLeft >= 2 || RelayLit) && Walk(keeper, next);
    }

    /// How much more the target is worth to a bot that counts the rounds: nothing without a lift, more as it nears.
    float LiftHaste => LiftOn ? 3f / Math.Max(1, _lift) : 0f;
}
