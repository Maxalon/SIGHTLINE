using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// DEFEND on a big board holds GROUND.
//
// The zone is the middle of the main place. It is counted once a round, when the hostiles have moved:
//   soldiers in it, no hostile      the hold advances
//   both                            contested, nothing moves
//   hostiles in it, no soldier      a piece of the ground is lost, and three lost pieces lose the mission
//   nobody                          nothing moves
// Waves come every other round until it is decided. What the crowd limit keeps off the board is owed to
// the next wave, so a higher heat never sends fewer.
public partial class Game
{
    public const int HoldNeed = 5, GroundMax = 3;
    const int HoldWaveLast = 15, HoldCrowd = 16;

    public readonly HashSet<(int x, int y)> HoldZone = new();
    public int HeldRounds, GroundLeft = GroundMax;
    int _waveOwed;
    public enum HoldState { Empty, Held, Contested, Taken }

    public bool HoldLive => HoldZone.Count > 0;
    public bool HoldLost => HoldLive && GroundLeft <= 0;
    public bool InHold(int x, int y) => HoldZone.Contains((x, y));

    /// The objective's hover text where a zone or a stage has changed the rule; null for the codex line.
    public string ZoneRule =>
        HoldLive ? $"Keep a soldier in the zone. A round with no hostile in it counts; {HoldNeed} win. A round with only hostiles in it costs ground; {GroundMax} lose. " + WaveRule
        : RelayStage ? "Cut both relays with the CUT action. The target cannot be hurt until the round after the second one" + (RoofFight && RoofWardFires ? ", and it shoots at whoever comes up to the roof before that." : ".")
        : LiftOn ? RelayLit ? $"Cut the {RelayName(LitRelay)}. Until then nothing hurts the target, and each round takes {LiftBurn} off its lift." 
            : $"Kill it before its lift is here: {Rounds(LiftLeft)}, this one included." + (NextRelay >= 0 ? $" At {NextMark} HP the {RelayName(NextRelay)} burns and its ward is back until you cut it: post somebody there.{NextAnswer}" : "") + LastTry
        : StagedFinale && WardBack > 0 ? "Kill it." + WardBackLine
        : Objective == Objective.Defend ? $"Hold out for {DefendTurns} turns. Their turn after turn {DefendTurns} counts too: somebody has to live through it. " + WaveRule
        : TaskRule ?? HuntRule;

    /// Held once more and it is won.
    bool LastHoldRound => HoldLive && HeldRounds == HoldNeed - 1;
    // ── the next wave ──
    string WaveRule => $"Waves come in from the {EdgesSay} as turns {string.Join(", ", Enumerable.Range(1, HoldLive ? HoldWaveLast : DefendTurns).Where(DefendWaveTurn).Take(3))}{(HoldLive ? " and so on" : "")} end{(WaveTakesPosition(3) ? $". The first {(FirstWave == 1 ? "only takes" : FirstWave + " only take")} positions, the rest act" : ", and act")} at once.";
    /// The second line of the top bar on DEFEND, for as long as it is true: the banner of a wave is gone after a moment. Null on any other mission.
    public (string say, bool now)? WaveHud
    {
        get
        {
            if (Objective != Objective.Defend || Mode == GameMode.Endless) return null;
            // the round is counted when they have moved, a wave that lands as the turn ends included
            if (DefendWaveTurn(_turnCount)) return (LastHoldRound ? "LAST ROUND: THE WAVE STILL ACTS" : "WAVE LANDS AS THIS TURN ENDS" + (WaveEdge ? $", {RimName(WaveRim(_turnCount))} EDGE" : ""), true);
            if (!HoldLive && _turnCount >= DefendTurns) return ("LAST ROUND: LIVE THROUGH THEIR TURN", true);
            if (LastHoldRound) return ("LAST ROUND: HOLD THROUGH THEIR TURN", true);
            for (int t = _turnCount + 1; t <= _turnCount + 4; t++) if (DefendWaveTurn(t)) return ($"NEXT WAVE AS TURN {t} ENDS{(WaveEdge ? $", {RimName(WaveRim(t))} EDGE" : "")}", false);
            return ("NO MORE WAVES", false);
        }
    }

    /// DECAPITATE before anybody has seen the target: nothing is marked yet, it has to be found. In a tower the briefing names its floor.
    string HuntRule => !HasHvt || Hvt is not { Alive: true } || Vision.Shows(Hvt) ? null
        : $"Find the target{HuntFloor}, then kill it. It is marked once a soldier sees it. Its bodyguards shield it: kill them first.{(TargetPosted ? " " + TargetStaysSays : "")}";
    string HuntFloor => !Atlas.Tall ? "" : Grid.FloorAt(Hvt.X) is var f && f == 0 ? " on the ground floor" : f == Atlas.Top ? " on the roof" : $" on floor {f}";
    /// The same for the top bar.
    public string HuntHud => "FIND THE TARGET" + (Atlas.Tall ? ": " + View3D.FloorName(Grid.FloorAt(Hvt.X)) : "");

    void SetHold()
    {
        HoldZone.Clear(); HeldRounds = 0; GroundLeft = GroundMax; _waveOwed = 0;
        if (Objective != Objective.Defend || MainSite == null) return;
        var (sx, sy) = MainSite.Seat;
        // the seat's own room only, reaching further where the room is narrow: a wall never runs through the zone
        var room = MainSite.Tiles.Where(t => MainSite.RegionAt(t.x, t.y) == MainSite.RegionAt(sx, sy) && Grid.IsFloor(t.x, t.y)).ToList();
        for (int r = 2; r <= 4 && HoldZone.Count < 14; r++)
            foreach (var t in room) if (Util.ChebyDist(t.x, t.y, sx, sy) <= r) HoldZone.Add(t);
    }

    /// What the zone looks like now. A downed soldier holds nothing; a routed or dormant hostile takes nothing.
    public HoldState HoldNow()
    {
        bool ours = Players.Any(p => p.Alive && !p.Downed && !p.IsVip && InHold(p.X, p.Y));
        bool theirs = Enemies.Any(e => e.Alive && e.Active && e.Routed <= 0 && InHold(e.X, e.Y));
        return ours ? theirs ? HoldState.Contested : HoldState.Held : theirs ? HoldState.Taken : HoldState.Empty;
    }

    /// Once a round, as the player's turn begins.
    void CountHold()
    {
        if (!HoldLive) return;
        var (sx, sy) = MainSite.Seat; var at = Util.TileCenter(sx, sy) + new System.Numerics.Vector2(0, -30);
        var now = HoldNow(); Stats.HoldRound(now.ToString()[0]);
        switch (now)
        {
            case HoldState.Held:
                HeldRounds++;
                foreach (var p in Players) if (p.Alive && !p.Downed && InHold(p.X, p.Y)) XpAct(p);
                if (HeldRounds == 1) HackNoise(sx, sy);          // the first count is what tells them
                Fx.AtPlace(() => Fx.PopText(at, $"HELD {HeldRounds}/{HoldNeed}", Pal.Good, 20f));
                break;
            case HoldState.Contested:
                Fx.AtPlace(() => Fx.PopText(at, "CONTESTED", Pal.Suspect, 20f));
                break;
            case HoldState.Taken:
                GroundLeft--;
                Fx.AtPlace(() => Fx.PopText(at, "GROUND LOST", Pal.Foe, 20f));
                ShowBanner($"THEY HOLD THE GROUND - {Math.Max(0, GroundLeft)} OF {GroundMax} LEFT", true, Audio.CueFor(Audio.GameEvent.Reinforce));
                BannerSub = "get a soldier back into the zone";
                break;
        }
    }

    /// The end of a hold. False while it is undecided.
    bool CheckHoldEnd()
    {
        if (HeldRounds >= HoldNeed) { EnterBarracks(); return true; }
        if (!HoldLost) return false;
        if (CanPullOut) PullOut("GROUND LOST");
        else if (!TryReinforcements()) LoseRun("GROUND LOST", $"The position was overrun on mission {_run.Mission}.");
        return true;
    }

    /// The autopilot's part: somebody stands in the zone, and nobody leaves it empty.
    bool SmartHold(Unit u)
    {
        if (!HoldLive || InHold(u.X, u.Y)) return false;
        int inside = Players.Count(p => p.Alive && !p.Downed && !p.IsVip && InHold(p.X, p.Y));
        if (inside >= 2 && Util.ChebyDist(u.X, u.Y, MainSite.Seat.x, MainSite.Seat.y) <= 5) return false;
        if (inside >= 1 && HasStrongShot(u) && TakeBestShot(u)) return true;
        var free = HoldZone.Where(t => UnitAt(t.x, t.y) == null).OrderBy(t => Util.TileDist(u.X, u.Y, t.x, t.y)).ThenBy(t => t.x * 100 + t.y).ToList();
        return free.Count > 0 && TryMoveTowardTile(u, free[0].x, free[0].y);
    }
}
