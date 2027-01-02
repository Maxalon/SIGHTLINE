using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Sightline;

/// B1 — THE EXTRACTION MODEL, as the owner specified it (`docs/DESIGN.md` §6.6, 2026-10-01):
///
/// > Soldiers can board the extraction one by one, but the mission doesn't end on its own without
/// > everyone still alive on board. The mission can be ended as soon as one soldier is extracted,
/// > but that would leave any soldier not on board the extraction or in the extraction zone behind.
///
/// * BOARD — a unit standing in the zone with an action left leaves the board. It is safe: it is
///   moved from `Players` to `Aboard`, so no enemy, vision pass or turn-flow rule can see it.
/// * The mission NEVER ends on its own while a living unit is on the ground.
/// * CALL EVAC — once one unit is aboard, or everybody is in the zone (and the asset is secured, on an asset mission) the player
///   may end it: everything in the zone gets out with the boarded, everything else is LEFT BEHIND
///   and dies (a real KIA through `KillUnit`).
///
/// LIVE ON BIG BOARDS ONLY (`BigBoard`), and in the campaign. The 18x11 tutorial band and every gate
/// pinned to it keep today's rules by construction. `SIGHTLINE_EXTRACTION=0` restores them on a big
/// board as well. B1 covers the objectives that already extract (EVAC, ESCORT, RESCUE); B2 adds HACK
/// and SABOTAGE, B3 reshapes ESCORT, B4 adds STEAL.
public partial class Game
{
    // ══ C2 — the board curve's switch and its one seam ═══════════════════════════════════════════
    /// True for the player's campaign, autoplay and the balance batch (set in Program.RealMain);
    /// false in-process so a self-test keeps the board it staged.
    public static bool BoardCurve;
    /// `SIGHTLINE_BOARDCURVE=0` clears it.
    public static bool BoardCurveAllowed = true;
    /// SIGHTLINE_BIGMAP pinned a board: the curve stands down.
    public static bool BigMapPinned;

    /// Size the board for this mission: the campaign's curve, or the home board for every other
    /// mode, and lay an empty one down.
    void ApplyBoardCurve(int mission)
    {
        bool tower = Mode == GameMode.Campaign && Mission.TowerFloors(mission, Objective, _run?.MapSeed ?? 0, Act) > 0;
        if (BoardCurve)
        {
            var (w, h) = tower ? (Mission.TowerBoardW, Mission.TowerBoardH) : Mode == GameMode.Campaign
                ? Run.BoardFor(mission, Objective, _run?.MapSeed ?? 0)
                : (Cfg.HomeW, Cfg.HomeH);
            int tile = (w == Cfg.HomeW && h == Cfg.HomeH) ? Cfg.HomeTile : 0;
            if (w != Cfg.GridW || h != Cfg.GridH) Cfg.SetBoard(w, h, tile);
        }
        // every mission its own, also at the same size: what was reckoned on the last one goes with it (SameBoard).
        // SIGHTLINE_STALEGROUND=1 restores the board that was built over the last one.
        if (Mission.ClearGroundOnBuild || Grid.W != Cfg.GridW || Grid.H != Cfg.GridH) Grid = new Grid();
    }

    /// `SIGHTLINE_EXTRACTION=0` restores the pre-B1 end conditions on a big board.
    public static bool ExtractionModel = true;

    /// The owner's direction calls the 18x11 board the tutorial band. Any board larger than the
    /// reference on either axis plays by the big-board rules.
    public static bool BigBoard => Cfg.GridW > Mission.RefW || Cfg.GridH > Mission.RefH;

    /// Units that have boarded the extraction this mission. Off the board; rejoin `Players` when the
    /// mission ends so the debrief sees them.
    public readonly List<Unit> Aboard = new();

    static bool ExtractObjective(Objective o) => o == Objective.Evac || o == Objective.Escort || o == Objective.Rescue
                                                 || o == Objective.Steal;   // B4
    static bool TaskObjective(Objective o) => o == Objective.Hack || o == Objective.Sabotage;

    /// Harness-only: JUICETEST stages every verb on an 18x11 scene, where the rules are never live.
    public static bool ExtractionForceForTest;

    bool ExtractionArena => ExtractionModel && (BigBoard || ExtractionForceForTest) && Mode == GameMode.Campaign;

    /// B2 — HACK / SABOTAGE on a big board: the evac opens when the task is done, the mission ALSO
    /// ends when every hostile is dead, and the pressure clock fields no reinforcements.
    /// Does a cleared field end this objective, with the task undone? (CheckExtractionEnd; the map's card asks before there is a board.)
    public static bool ClearingEnds(Objective o, int mission) => ExtractionModel && BoardCurve && mission > Run.SmallMissions && TaskObjective(o);
    public bool TaskExtractRules => ExtractionArena && TaskObjective(Objective);

    /// B2: the extraction a task mission will open, reserved at setup so Build keeps it clear, and
    /// hidden until the task is done.
    public readonly HashSet<(int x, int y)> PendingEvac = new();
    public bool EvacOpen;

    bool TaskDone => Objective == Objective.Hack ? HackProgress >= HackRequired
                   : Objective == Objective.Sabotage && SabotageSites.Count > 0 && SabotageBlown.Count >= ChargesAsked;

    /// The extraction rules are in force for THIS mission.
    public bool ExtractionLive => ExtractionArena && EvacZone.Count > 0
                                  && (ExtractObjective(Objective) || (TaskObjective(Objective) && EvacOpen));

    /// B2: the 2x4 evac block a task mission will open — on the far (east) edge, in whichever corner
    /// is farther from the objective, so the withdrawal is a real walk. Zero RNG draws.
    void ReserveTaskEvac()
    {
        int sy = Objective == Objective.Sabotage && SabotageSites.Count > 0
            ? (int)Math.Round(SabotageSites.Average(t => t.y))
            : Terminal.y;
        if (MainSite is { Tower: true }) { EvacZone.AddRange(MainSite.Floors.Last().Pad()); return; }
        bool bottom = sy < Grid.H / 2;          // objective in the top half -> extract bottom-right
        for (int k = 0; k < 4; k++)
        {
            int ey = bottom ? Grid.H - 1 - k : k;
            EvacZone.Add((Grid.W - 2, ey));
            EvacZone.Add((Grid.W - 1, ey));
        }
    }

    /// Called right after Build: the reserved block goes into hiding.
    void StashTaskEvac()
    {
        PendingEvac.Clear();
        foreach (var t in EvacZone) PendingEvac.Add(t);
        EvacZone.Clear();
        EvacOpen = false;
    }

    /// Where the way out of a task mission is, in words: "on the roof". Null where the task itself ends the mission.
    public string EvacWhere
    {
        get
        {
            if (!TaskExtractRules || PendingEvac.Count == 0) return null;
            int f = Grid.FloorAt(PendingEvac.First().x);
            return f == 0 ? "on the far side" : f == Atlas.Top ? "on the roof" : $"on floor {f}";
        }
    }
    /// What is still to do at the EVAC, for the sign on it. Null: nothing, or the sign would not know. That standing in it is not enough was said nowhere.
    public string EvacNote
    {
        get
        {
            if (LiftNote is { } lift) return lift;
            if (!ExtractionLive || Phase != Phase.PlayerTurn) return null;
            var here = Players.Where(p => p.Alive && !p.Downed && p.CarriedBy == null && !(p.IsVip && CaptiveLocked) && EvacZone.Contains((p.X, p.Y))).ToList();
            if (CanCallEvac && !LeftIfCalled.Any()) return "ALL IN: CALL EVAC [Z]";
            if (here.Count == 0) return AssetMission && !AssetReached ? null : "GET THERE, THEN BOARD [J]";
            return CanBoard(Selected) ? "BOARD [J]" : here.Find(CanBoard) is { } p ? $"{p.Name} CAN BOARD [J]" : here.Contains(Selected) ? "BOARD [J] NEXT TURN" : $"{here[0].Name} CAN BOARD NEXT TURN";
        }
    }
    /// The walk to (x, y) ends in the zone: what it takes to be out from there. Null: it does not end there.
    public string OutFrom(int x, int y)
    {
        if (Selected is not { Team: Team.Player } u || PathPreview.Count == 0 || !EvacZone.Contains((x, y))) return null;
        if (!ExtractionArena) return u == Vip && VipMission && !CaptiveLocked ? LiftIn > 0 ? $"WAITS THERE: {LiftNote}" : "AND THE CAPTIVE IS OUT" : null;
        return !ExtractionLive ? null : u.ActionsLeft > MoveActions(x, y) ? "THEN BOARD [J]" : "BOARD [J] NEXT TURN";
    }
    /// The top bar of a RESCUE once the cage is open.
    public string CaptiveHud => !ExtractionLive ? LiftIn > 0 ? $"CAPTIVE {(AwaitsLift ? "AT" : "TO")} THE EVAC: {LiftNote}" : "EXTRACT CAPTIVE" : Aboard.Contains(Vip) ? "CAPTIVE ABOARD: GET OUT" : EvacZone.Contains((Vip.X, Vip.Y)) ? "CAPTIVE AT THE EVAC: BOARD" : "CAPTIVE TO THE EVAC";

    /// The top bar once the task is done. Null: not yet.
    public string WayOutHud => !EvacOpen || EvacWhere == null ? null : "GET TO THE EVAC" + (Grid.FloorAt(PendingEvac.First().x) is > 0 and var f ? ": " + View3D.FloorName(f) : "");
    /// The task's hover card, before and after it is done. Null: the codex line says it all.
    string TaskRule => EvacWhere is not { } where ? null
        : EvacOpen ? $"The task is done. Now get out: walk everybody to the EVAC {where} and BOARD. Killing every hostile ends the mission too."
        : (Objective == Objective.Hack ? "Hack the terminal (goes loud)." : SabRule ? $"Plant a charge at {ChargesWord}.{ChargeHint}" : "Plant a charge on all three sites (goes loud).") + $" That opens the way out: an EVAC {where}. Board there. Killing every hostile ends the mission too.";

    void OpenTaskEvac()
    {
        foreach (var t in PendingEvac) EvacZone.Add(t);
        EvacOpen = true;
        ShowBanner(Objective == Objective.Hack ? "DATA SECURED - GET TO THE EVAC" : "CHARGES SET - GET TO THE EVAC",
                   true, Audio.CueFor(Audio.GameEvent.Objective));
        BannerSub = $"it is {EvacWhere}: board there - or clear the field";
        Stats.Log(_turnCount, (int)Team.Player, $"{(Objective == Objective.Hack ? "Data secured" : "Charges set")}: EVAC open {EvacWhere}");
        var zc = Vector2.Zero;
        foreach (var t in EvacZone) zc += Util.TileCenter(t.x, t.y);
        zc /= Math.Max(1, EvacZone.Count);
        Fx.PopText(zc + new Vector2(0, -30), "EVAC", Pal.Good, 24f);
    }

    /// A mission whose win depends on a protected NPC (ESCORT/RESCUE)...
    bool VipMission => Objective == Objective.Escort || Objective == Objective.Rescue;
    /// ...or on getting SOMETHING out (those, plus B4's STEAL).
    bool AssetMission => VipMission || Objective == Objective.Steal;

    /// The asset is out, or standing in the zone and free (so a CALL takes it along).
    bool AssetSecured => !AssetMission
        || (Objective == Objective.Steal ? LootSecured
            : Vip != null && (Aboard.Contains(Vip)
              || (Vip.Alive && !CaptiveLocked && EvacZone.Contains((Vip.X, Vip.Y)))));

    /// The asset has been reached: the captive freed, or the loot in someone's hands.
    bool AssetReached => Objective == Objective.Steal ? (Carrier != null || LootAboard)
                       : Vip != null && Vip.Alive && !CaptiveLocked;

    public bool CanBoard(Unit u) =>
        ExtractionLive && u != null && u.Team == Team.Player && u.Alive && !u.Downed && u.CanAct
        && !(u.IsVip && CaptiveLocked) && EvacZone.Contains((u.X, u.Y)) && Players.Contains(u)
        && !BoardStrands(u);

    /// THE STRANDED TASK. An asset mission (RESCUE / ESCORT / STEAL) whose asset is not out needs hands
    /// on the ground: once the last able soldier has boarded, nobody can free the captive or carry the
    /// drive, and the mission can only be lost. So that one boarding is refused, with the reason
    /// (`BoardRefusal`). Whoever can still finish the job does not count as the last one: the loot's
    /// carrier takes it aboard, and a freed asset walks and boards on its own.
    public bool BoardStrands(Unit u) =>
        AssetMission && !AssetSecured && u != null && !u.IsVip && u != Carrier
        && !(VipMission && AssetReached)
        && !Players.Any(p => p != u && p.Alive && !p.Downed && !p.IsVip);

    /// Why BOARD is refused for a soldier who is standing in the zone and could otherwise go. Null =
    /// not refused.
    public string BoardRefusal(Unit u) => !BoardStrands(u) ? null
        : Objective == Objective.Steal ? "THE DRIVE IS STILL OUT THERE" : "THE CAPTIVE IS STILL CAGED";

    public bool CanCallEvac => ExtractionLive && Phase == Phase.PlayerTurn && WhyNoCall() == null;

    /// With everybody in the zone and somebody able to board, the call is that one boarding and the call: the same turn, a key less.
    bool CallBoardsFirst => !LeftIfCalled.Any() && Players.Any(p => !p.IsVip && CanBoard(p));

    /// Why CALL EVAC is off while the way out is open.
    public string WhyNoCall() => !AssetSecured ? Objective == Objective.Steal ? "THE DRIVE IS NOT IN THE ZONE" : CaptiveLocked ? "THE CAPTIVE IS STILL CAGED" : "THE CAPTIVE IS NOT IN THE ZONE"
        : Aboard.Any(a => !a.IsVip) || CallBoardsFirst ? null : LeftIfCalled.Any() ? "SOMEBODY HAS TO BOARD FIRST" : "NOBODY HERE HAS AN ACTION TO BOARD";

    void DoBoard()
    {
        using var _t = Truth();
        var u = Selected;
        if (!CanBoard(u))
        {
            // refused only because the task would be stranded: say so, a dead key explains nothing
            if (ExtractionLive && u != null && u.CanAct && EvacZone.Contains((u.X, u.Y)) && BoardRefusal(u) is string why)
            {
                ShowBanner(why, true, Audio.CueFor(Audio.GameEvent.ShopNo));
                BannerSub = "the last soldier on the ground can't board yet";
            }
            return;
        }
        Stats.RecordAction("BOARD");
        Fx.Burst(u.Pos, u.IsVip ? Pal.VipGold : Pal.Friend, 18, 240f, 0.5f, 4f, true);
        Fx.PopText(u.Pos + new Vector2(0, -28), "ABOARD", u.IsVip ? Pal.VipGold : Pal.Friend, 22f);
        Fx.AddShake(3f);
        Audio.Play("select");
        u.ActionsLeft = 0;
        Players.Remove(u);
        Aboard.Add(u);
        if (u == Carrier) LootAboard = true;     // B4: the loot leaves with its carrier
        if (u.Carrying is { } body) { Players.Remove(body); Aboard.Add(body); }
        else if (VipMission && !u.IsVip && Vip != null && Vip.Alive && !CaptiveLocked && Players.Contains(Vip)
                 && EvacZone.Contains((Vip.X, Vip.Y)) && Util.ChebyDist(u.X, u.Y, Vip.X, Vip.Y) <= 1)
        {
            Players.Remove(Vip); Aboard.Add(Vip);    // the asset at your elbow gets in with you
            Fx.PopText(Vip.Pos + new Vector2(0, -28), "ABOARD", Pal.VipGold, 22f);
        }
        Selected = Players.FirstOrDefault(p => p.Alive && p.CanAct && !p.IsVip)
                ?? Players.FirstOrDefault(p => p.Alive);
        AimMode = false;
        if (_anims.Count == 0) CheckEnd();
    }

    bool StaysBehind(Unit p) => !EvacZone.Contains((p.X, p.Y)) || p.IsVip && CaptiveLocked;
    /// Whom CALL EVAC would leave to die, were it called now.
    public IEnumerable<Unit> LeftIfCalled => Players.Where(p => p.Alive && StaysBehind(p));

    int _callArmed;             // how many the player has been told would die
    public bool CallArmed => _callArmed > 0 && _callArmed == LeftIfCalled.Count();
    /// The key and the button: a call that leaves somebody to die is asked for twice.
    void AskCallEvac()
    {
        int dies = CanCallEvac ? LeftIfCalled.Count() : 0;
        if (dies > 0 && !CallArmed && !AutoPlay)
        {
            _callArmed = dies; Audio.Play("select");
            if (Selected != null) Fx.PopText(Selected.Pos + new Vector2(0, -34), $"{dies} DIE{(dies == 1 ? "S" : "")}. [Z] AGAIN TO CALL", Pal.Foe, 18f);
            return;
        }
        _callArmed = 0; DoCallEvac();
    }

    void DoCallEvac()
    {
        using var _t = Truth();
        if (!CanCallEvac) return;
        Stats.RecordAction("CALLEVAC");
        foreach (var p in Players) p.Carrying = p.CarriedBy = null;   // a body leaves, or stays, where its bearer stands
        var ground = Players.Where(p => p.Alive).ToList();
        int left = 0;
        foreach (var p in ground)
        {
            if (!StaysBehind(p))
            {
                Players.Remove(p); Aboard.Add(p);       // in the zone: out with the rest
                if (p == Carrier) LootAboard = true;
            }
            else
            {
                // LEFT BEHIND. Marked down first so KillUnit takes the outright-death branch rather
                // than opening a bleed-out timer on a mission that is over.
                p.LastDotSource = "LEFT BEHIND";
                p.Downed = true;
                KillUnit(p);
                left++;
            }
        }
        // feel: the bird lifts — a burst over every zone tile, one readout, a shake
        var zc = Vector2.Zero;
        foreach (var t in EvacZone) { var c = Util.TileCenter(t.x, t.y); zc += c; Fx.Burst(c, Pal.Good, 6, 200f, 0.6f, 3f, true); }
        zc /= Math.Max(1, EvacZone.Count);
        Fx.PopText(zc + new Vector2(0, -36), $"EXTRACTED x{Aboard.Count}", Pal.Good, 26f);
        Fx.AddShake(5f);
        LeftBehindLastMission = left;
        if (left > 0) ShowBanner(left == 1 ? "1 SOLDIER LEFT BEHIND" : $"{left} SOLDIERS LEFT BEHIND", true);
        FinishExtraction();
    }

    /// How many soldiers the last CALL EVAC abandoned (harness/telemetry read).
    public int LeftBehindLastMission;

    /// Everyone aboard rejoins the roster and the mission is won.
    void FinishExtraction()
    {
        if (Holds(true, FinishExtraction)) return;
        foreach (var a in Aboard) if (!Players.Contains(a)) Players.Add(a);
        Aboard.Clear();
        EnterBarracks();
    }

    /// The run is lost with soldiers aboard: they got out, so they are back on the roster before the
    /// loss is booked (survivor count, stinger, war-room record) and the card says so.
    void LoseWithSurvivors(string title, string left)
    {
        if (Holds(false, () => LoseWithSurvivors(title, left), title)) return;
        int out_ = Aboard.Count(a => !a.IsVip);
        foreach (var a in Aboard) if (!Players.Contains(a)) Players.Add(a);
        Aboard.Clear();
        LoseRun(title, $"{(out_ == 1 ? "1 soldier" : $"{out_} soldiers")} got out, {left} on mission {_run.Mission}.");
    }

    /// CheckEnd's extraction branch. Returns true when it decided the mission (or decided that
    /// nothing may end it yet); false hands control back to the normal checks (a wipe, a lost asset).
    bool CheckExtractionEnd(List<Unit> alivePlayers)
    {
        if (TaskExtractRules)
        {
            if (alivePlayers.Count == 0 && Aboard.Count == 0) return false;          // a true wipe
            // GUNS BLAZING: a cleared field ends a task mission whether or not the task got done
            if (AliveEnemies().Count == 0)
            {
                if (Holds(true, () => CheckExtractionEnd(AlivePlayers()))) return true;
                FinishExtraction();
                return true;
            }
            if (!EvacOpen)
            {
                if (TaskDone && PendingEvac.Count > 0) OpenTaskEvac();
                else return true;               // the task is the only way forward; nothing ends yet
            }
        }
        if (!ExtractionLive) return false;
        // a dead asset that never got out is lost exactly as before — let the objective branch say so
        if (VipMission && (Vip == null || (!Vip.Alive && !Aboard.Contains(Vip)))) return false;
        if (alivePlayers.Count > 0 && ClearedWithAsset) { WinCleared(); return true; }
        if (alivePlayers.Count == 0)
        {
            if (Aboard.Count == 0) return false;               // a true wipe: the normal valve/loss
            if (!AssetSecured)
            {
                // nobody left to finish the job. Spend the checkpoint exactly as a wipe would, and keep
                // whoever is aboard (TryReinforcements); without one the run ends, and says why.
                string title = Objective == Objective.Rescue ? "CAPTIVE ABANDONED" : Objective == Objective.Steal ? FailForward ? "DRIVE ABANDONED" : "LOOT ABANDONED" : "VIP ABANDONED";
                if (CanPullOut) { PullOut(title); return true; }
                if (TryReinforcements()) return true;
                string left = Objective == Objective.Steal ? "the drive still out there" : "the captive left behind";
                LoseWithSurvivors(title, left);
                return true;
            }
            FinishExtraction();                                // everyone alive is aboard
            return true;
        }
        return true;   // someone is still on the ground: only BOARD or CALL EVAC can end this
    }

    // ══ B3 — RESCUE AND ESCORT ARE ONE MISSION; THE WITHDRAWAL IS OPPOSED ═══════════════════════
    /// The owner: "rescue and escort (which in my mind are the same, what's the difference?)". Today
    /// ESCORT starts with the asset in the squad, which fails §6.5's fiction check (why bring it into
    /// a combat zone?). On a big board an ESCORT node plays as RESCUE — the asset is REACHED mid-board
    /// — and is labelled so (`Codex.ObjectiveName`). `Objective` is append-only, so the member stays.
    public static bool EscortIsRescue => ExtractionModel && BigBoard;

    /// What a node of the map will be when it is played: the two remaps above go by the size of ITS board, not of the one that was played last.
    public static Objective PlaysAs(Objective o, int mission, Run run)
    {
        if (o is not (Objective.Escort or Objective.Evac) || !BoardCurve || run == null) return Codex.Shown(o);
        var (w, h) = Mission.TowerFloors(mission, o, run.MapSeed, run.Act) > 0 ? (Mission.TowerBoardW, Mission.TowerBoardH) : Run.BoardFor(mission, o, run.MapSeed);
        if (!ExtractionModel || w <= Mission.RefW && h <= Mission.RefH) return OnSmall(o);
        return o == Objective.Escort ? Objective.Rescue : StealOnEvac ? Objective.Steal : o;
    }

    /// `SIGHTLINE_WITHDRAWAL=0` turns the reinforcement trickle off (the remap stays).
    public static bool WithdrawalWaves = true;

    /// Once the asset is reached, hostiles arrive one or two at a time from the extraction's half of
    /// the board, every player turn, until the squad is out — so the walk out gets harder the longer
    /// it takes. Replaces the pressure clock's reinforcements on these missions.
    public bool WithdrawalLive => WithdrawalWaves && !InOpening && ExtractionLive && AssetMission && AssetReached;

    /// Harness read: hostiles the withdrawal has fielded this mission.
    public int WithdrawalSpawned;

    /// The tiles a withdrawal hostile may arrive on: the board's PERIMETER, on the extraction's side
    /// of the long axis, and never within `WithdrawalStandoff` of the zone — the first cut put them
    /// on the east edge in the zone's own rows, i.e. ON the exit, and the measured batch went from
    /// 7/8 wins to 0/8. The exit is where the squad is going, not where the opposition lives.
    public const int WithdrawalStandoff = 6;

    bool ExitEast => EvacZone.Average(t => t.x) >= Grid.W / 2.0;
    List<(int x, int y)> WithdrawalTiles()
    {
        var list = new List<(int x, int y)>();
        if (EvacZone.Count == 0) return list;
        if (Atlas.Tall && MainSite is { Tower: true }) return Storeys.PadPursuit && WithdrawalSpawned % 2 == 1 && PadArrivals() is { Count: > 0 } ahead ? ahead : TowerArrivals();
        bool east = ExitEast;
        for (int x = 0; x < Grid.W; x++)
            for (int y = 0; y < Grid.H; y++)
            {
                bool rim = x == 0 || y == 0 || x == Grid.W - 1 || y == Grid.H - 1;
                if (!rim || (east ? x < Grid.W / 2 : x >= Grid.W / 2)) continue;
                if (!Grid.IsFloor(x, y) || IsOccupiedByOther(x, y, null)) continue;
                if (EvacZone.Any(t => Util.ChebyDist(t.x, t.y, x, y) < WithdrawalStandoff)) continue;
                list.Add((x, y));
            }
        return list;
    }

    /// The per-mission ceiling on withdrawal arrivals: it grows with heat, so the curve stays the
    /// ladder's, not the board's (§6.5: board size is not a difficulty lever).
    public int WithdrawalCap => Objective == Objective.Steal ? StealPursuit : 4 + (Heat.On ? 2 * Pairs : (_run?.HeatLevel ?? 0) / 2);
    /// How many more come at a time, by heat. A freed captive only: with pairs STEAL, the longest mission,
    /// was lost about twice as often as any other on the upper half of the ladder (docs/measurements/ladder-2026-12).
    /// SIGHTLINE_STEALPURSUIT=4 restores what STEAL had before 2026-12-24.
    public static int StealPursuit = 1;
    int Pairs => Objective == Objective.Steal ? 0 : Heat.Pursuit(_run?.HeatLevel ?? 0);

    void MaybeWithdrawalTrickle()
    {
        if (!WithdrawalLive || WithdrawalSpawned >= WithdrawalCap) return;
        int heat = _run?.HeatLevel ?? 0;
        int want = Math.Min(1 + (Heat.On ? Pairs : heat >= 4 ? 1 : 0), WithdrawalCap - WithdrawalSpawned);
        var tiles = WithdrawalTiles();
        int depth = Mission.DepthFor(_run?.Mission ?? 1);
        int got = 0; var came = new SortedSet<int>(); bool tower = Atlas.Tall && MainSite is { Tower: true };
        while (got < want && tiles.Count > 0 && AliveEnemies().Count < 12)
        {
            int i = Util.RandInt(0, tiles.Count - 1);
            var (x, y) = tiles[i]; tiles.RemoveAt(i);
            var e = Mission.MakeWaveHostile(depth, x, y, false, 0);
            e.Alert = AlertLevel.Alert;              // they know where the squad is going
            e.PodId = -1;
            e.SyncPos();
            Stats.RecordSpawn(e.Cls, Combat.MissionFaction != Faction.None);
            Enemies.Add(e);
            Fx.Burst(e.Pos, Pal.Foe, 14, 160f, 0.5f, 3f, true); Fx.Show(e, Hands.Arrive);
            got++; came.Add(Grid.FloorAt(x)); WithdrawalSpawned++; FtChase(e);
            if (tower && got < want) tiles = WithdrawalTiles();       // the other side's turn
        }
        if (got == 0) return;
        RefreshCombatRoster();
        Stats.RecordReinforce(got);
        Audio.Cue(Audio.GameEvent.Reinforce, foe: true);
        string where = Atlas.Tall ? string.Join(" AND ", came.Select(View3D.FloorName)) : "EXTRACTION SIDE";
        _oldNews = OldNews(came);
        SayWhence(_turnCount, came, (x, y) => (ExitEast ? x >= Grid.W / 2 : x < Grid.W / 2) && !EvacZone.Any(t => Util.ChebyDist(t.x, t.y, x, y) < WithdrawalStandoff));
        ShowBanner(got == 1 ? $"HOSTILE INBOUND - {where}" : $"{got} HOSTILES INBOUND - {where}", true,
                   Audio.CueFor(Audio.GameEvent.Reinforce));
        _oldNews = false;
        BannerSub = WithdrawalSpawned >= WithdrawalCap ? ClearEnds(Objective) ? "that's all of them - get out, or clear the field" : "that's all of them - get out" : "the longer the walk, the more of them";
    }

    /// Harness/autopilot: board everyone who can, then call it once nobody on the ground can still
    /// reach the zone on their own (everyone left is in it, or down).
    bool AutoExtractStep()
    {
        if (!ExtractionLive) return false;
        // on an asset mission the escort stays with the asset until it is secured: a squad that
        // boards early leaves the asset to walk the last tiles alone
        if (AssetSecured)
            foreach (var p in Players.ToList())
                if (CanBoard(p) && !Fetching(p)) { Selected = p; DoBoard(); return true; }
        if (CanCallEvac && Players.Where(p => p.Alive).All(p => EvacZone.Contains((p.X, p.Y)) || (p.Downed && p.CarriedBy == null))
            && !Players.Any(Fetching))
        { DoCallEvac(); return true; }
        return false;
    }
}
