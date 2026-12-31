using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE REFERENCE PLAYER — a balance policy that plays closer to a careful human than "greedy".
//
// Two independent halves, both headless-only and both unreachable unless a caller asks for them:
//
//   BotSearch  a one-step expected-value search over (soldier x reachable tile x action). It prices
//              every tile by the damage the known enemies are expected to do to a soldier standing
//              there, which "greedy" does not do at all.
//   BotFog     FOG HONESTY. While it is on, every autopilot decision runs against a VIEW of the
//              enemy list: the hostiles the scan layer shows, plus ghosts at the positions where
//              hostiles were last seen. Hidden hostiles are not in the list, so no autopilot
//              routine, old or new, can read them.
//
// Batch: SIGHTLINE_BALANCE_POLICY=search (honest) or search-omni (reads every hostile). Autoplay:
// SIGHTLINE_BOT=search|search-omni. Gate: SIGHTLINE_REFBOTTEST.
public partial class Game
{
    /// Every policy name a batch accepts.
    public static readonly string[] BotPolicies = { "greedy", "sloppy", "dumb", "search", "search-omni" };

    public bool BotSearch, BotFog;
    /// The name this run is filed under in Stats; null keeps the pre-existing greedy/sloppy tag.
    public string PolicyTag;
    string PolicyName => PolicyTag ?? (SmartPlay && SmartSloppy ? "sloppy" : "greedy");

    /// Configure this game to play one named policy. Call before StartMission.
    public void SetPolicy(string name)
    {
        PolicyTag = name;
        SmartPlay = name != "dumb";
        SmartSloppy = name == "sloppy";
        BotSearch = name is "search" or "search-omni";
        BotFog = name == "search";
        // The scan layer is off in every harness path. The honest player needs it, and its state is
        // static, so the leg sets it explicitly in both directions.
        Vision.Enabled = BotFog || HarnessDiscovery;
    }
    /// SIGHTLINE_BOTCLEAR=1: whoever is awake and near comes before the task, as a newcomer plays it.
    public static bool BotClear;
    /// What SIGHTLINE_DISCOVERY asked for, so a policy leg can put the layer back.
    public static bool HarnessDiscovery;
    /// SIGHTLINE_BOTFOG=0: the honest player sees everything. The red arm of REFBOTTEST leg (B).
    public static bool BotFogHonest = true;

    // ══════════════════ the view: what the squad knows about the opposition ══════════════════
    readonly Dictionary<Unit, (Unit ghost, int turn)> _seenFoes = new();
    const int GhostTtlActive = 5, GhostTtlDormant = 14;   // turns a last-seen position is believed
    List<Unit> _trueEnemies; Unit _trueHvt;               // non-null only while a view is installed
    List<Unit> _viewEnemies; Unit _viewHvt;

    /// Called from SetupMission: last-seen positions never carry to another board.
    void ResetFogMemory() { ResetEnemyKnowledge(); ResetPatrols(); _seenFoes.Clear(); _wasAt.Clear(); _closest.Clear(); _cutGoal.Clear(); ResetCamp(); _scoutGoal = null; _trail = null; _cork = null; _vipSentOn = _vipStays = false; _vipWaits = 0; _vipSaw.Clear(); ResetLastLook(); }

    /// Refresh the scan and the last-seen memory from what the squad can see right now.
    void FogObserve()
    {
        if (!BotFog) return;
        Vision.Stamp = _turnCount;
        Vision.Refresh(Grid, Players);
        RefreshContacts();
        foreach (var e in Enemies)
        {
            if (!e.Alive) { _seenFoes.Remove(e); continue; }   // a kill is always announced
            if (Vision.Shows(e)) { _seenFoes[e] = (e.Ghost(), _turnCount); continue; }
            if (!_seenFoes.TryGetValue(e, out var m)) continue;
            // forget a position the squad is looking at and finds empty, and one that is too old
            if (_turnCount - m.turn > (m.ghost.Active ? GhostTtlActive : GhostTtlDormant)
                || Vision.At(m.ghost.X, m.ghost.Y) == Vision.Visible || CoveredBySquad(m.ghost))
            { _seenFoes.Remove(e); LoseTrack(m.ghost, m.turn); }
        }
    }

    // the RefreshContacts rule applied to a remembered position: were it still there, we would see it
    bool CoveredBySquad(Unit g)
    {
        foreach (var p in Players)
            if (p.Alive && Util.TileDist(p.X, p.Y, g.X, g.Y) <= p.Weapon.MaxRange
                && Grid.CanSee(p.X, p.Y, g.X, g.Y)) return true;
        return false;
    }

    /// A hostile that fires gives its position away even past the scan's reach (the tracer is drawn).
    void FogMuzzleFlash(Unit e, int x, int y)
    {
        if (!BotFog || Vision.Shows(e)) return;
        var g = e.Ghost(); g.X = x; g.Y = y; _seenFoes[e] = (g, _turnCount);
    }

    void FogSmartStep()
    {
        if (_anims.Count > 0 || Phase != Phase.PlayerTurn) return;
        FogObserve();
        _trueEnemies = Enemies; _trueHvt = Hvt;
        _viewEnemies = new List<Unit>(Enemies.Count); _viewHvt = null;
        foreach (var e in Enemies)
        {
            Unit v = !BotFogHonest || Vision.Shows(e) ? e : _seenFoes.TryGetValue(e, out var m) ? m.ghost : null;
            if (v == null) { if (e == Hvt && !e.Alive) _viewHvt = e; continue; }
            if (e.Alive) _viewEnemies.Add(v);
            if (e == Hvt) _viewHvt = v;
        }
        Enemies = _viewEnemies; Hvt = _viewHvt;
        try { SmartStep(); }
        finally { Enemies = _trueEnemies; Hvt = _trueHvt; _trueEnemies = null; _viewEnemies = null; }
    }

    /// The game's own rules must never run on the bot's view. Every verb the autopilot can issue
    /// opens this scope on its first line; it is free when no view is installed.
    readonly ref struct TruthScope
    {
        readonly Game _g;
        public TruthScope(Game g)
        {
            _g = g._trueEnemies != null && !ReferenceEquals(g.Enemies, g._trueEnemies) ? g : null;
            if (_g != null) { _g.Enemies = _g._trueEnemies; _g.Hvt = _g._trueHvt; }
        }
        public void Dispose() { if (_g != null && _g._viewEnemies != null) { _g.Enemies = _g._viewEnemies; _g.Hvt = _g._viewHvt; } }
    }
    TruthScope Truth() => new(this);

    // ══════════════════ scouting: nothing known to fight ══════════════════
    (int x, int y)? _scoutGoal;

    /// With no known hostile, walk the squad to the nearest ground it has not looked at recently.
    /// One action per soldier at a time, preferring cover, and hold a watch with the second.
    bool ScoutStep(Unit u)
    {
        if (MoveCost == null || Vision.SeenAt == null) return false;
        var lead = Players.FirstOrDefault(p => p.Alive && !p.Downed && !p.IsVip) ?? u;
        bool climb = BotClimb && Atlas.Tall && MainSite is { Tower: true };
        bool Stale(int x, int y) => climb ? Vision.At(x, y) != Vision.Visible : Vision.At(x, y) == Vision.Unseen || (Vision.At(x, y) != Vision.Visible && _turnCount - Vision.SeenAt[x, y] > 6);
        if (_scoutGoal == null || !Stale(_scoutGoal.Value.x, _scoutGoal.Value.y) || climb && _heard.Count > 0 && !_heard.Contains(Grid.FloorAt(_scoutGoal.Value.x)))
        {
            _scoutGoal = climb ? ClimbGoal(lead) : TrailGoal(lead);
        }
        if (_scoutGoal == null)
        {
            var d = Grid.CostMap(lead.X, lead.Y, null, out _, 99999);
            float best = float.PositiveInfinity;
            for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++)
            {
                if (d[x, y] <= 0 || !Stale(x, y)) continue;
                // hostiles deploy across the board from the squad, so unseen ground on that side first
                float s = d[x, y] - Atlas.X(x) * 0.8f + (Vision.At(x, y) == Vision.Unseen ? 0 : 12);
                if (s < best) { best = s; _scoutGoal = (x, y); }
            }
            if (_scoutGoal == null) return false;
        }
        var goal = _scoutGoal.Value;
        var gm = GoalMap(goal.x, goal.y);
        if (BotCork && gm[u.X, u.Y] > 0 && Players.Any(p => p.Alive && p.Downed && p.CarriedBy == null))
        {
            if (RoundTheFallen(u, goal.x, goal.y) is { } round) gm = round;
            else
            {
                var reach = new List<(int x, int y)>();
                for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++) if (MoveCost[x, y] > 0 && MoveCost[x, y] <= u.MoveBudget * u.ActionsLeft) reach.Add((x, y));
                if (LiftCork(u, goal.x, goal.y, reach)) return true;
            }
        }
        int bx = -1, by = -1; float bs = float.PositiveInfinity, here = gm[u.X, u.Y];
        // ground it will not end a move on lies across the way: over it with both actions, and if that is too far, onto it
        for (int tries = 0; bx < 0 && tries < (BotCross && !SquadConcealed && u.ActionsLeft >= 2 ? 3 : 1); tries++)
        for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++)
        {
            int c = MoveCost[x, y]; if (c <= 0 || c > (tries == 1 ? u.MoveBudget * 2 : u.MoveBudget) || gm[x, y] < 0 || Grid.IsFire(x, y) || Grid.IsVent(x, y) && tries < 2) continue;
            if (gm[x, y] >= here) continue;
            float s = gm[x, y] - Grid.GetCover(x, y, goal.x, goal.y).Level * 2f;
            if (s < bs) { bs = s; bx = x; by = y; }
        }
        if (bx < 0 || u.ActionsLeft < (SquadConcealed || climb && _quiet >= 3 ? 1 : 2)) return false;
        IssueMove(bx, by);
        return _anims.Count > 0;
    }

    // ══════════════════ the one-step search ══════════════════
    const float WExposure = 1.6f, WGoal = 0.35f, WKill = 7f, WWake = 6f, WReturn = 2.5f, WHigh = 1.5f;
    readonly Dictionary<(Unit, int, int), int> _wasAt = new();   // tile -> the turn a soldier left it

    int _goalKey = -1; Grid _goalGrid; int _goalTurn; int[,] _goalMap;
    int[,] GoalMap(int gx, int gy)
    {
        int k = gy * 1000 + gx + WireKey * 100003;
        if (_goalKey != k || _goalMap == null || _goalTurn != _turnCount || !ReferenceEquals(_goalGrid, Grid) || _goalMap.GetLength(0) != Grid.AW)
        { _goalKey = k; _goalGrid = Grid; _goalTurn = _turnCount; _goalMap = Grid.CostMap(gx, gy, null, out _, 99999, toward: true, toll: RouteToll); }
        return _goalMap;
    }

    /// Expected HP `u` loses if it stands on (x,y) through the coming enemy turn, given the foes in
    /// the current list. Each foe is priced from where it stands and from eight points of its move.
    float Incoming(Unit u, int x, int y, bool fired, bool hunk, Unit deadFoe)
    {
        int ox = u.X, oy = u.Y; bool od = u.DugIn; if ((x, y) != (ox, oy)) u.DugIn = false; bool of = u.FiredThisTurn, om = u.MovedAfterFire, oh = u.Hunkered;
        u.X = x; u.Y = y; u.FiredThisTurn = fired; u.MovedAfterFire = false; u.Hunkered = hunk;
        float sum = 0;
        foreach (var e in Enemies)
        {
            if (!e.Alive || !e.Active || e == deadFoe || e.Cls == "MEDIC") continue;
            float unseen = HiddenFrom(u, e) ? 0.2f : 1f;       // it may still walk into them
            float d = Util.TileDist(x, y, e.X, e.Y); float best = 0;
            if (d <= e.Weapon.MaxRange && Grid.HasLineOfSight(e.X, e.Y, x, y))
                best = Combat.ExpectedDamage(u, Combat.ComputeOdds(Grid, e, u));
            int r = Math.Max(1, e.Mobility);
            if (d <= e.Weapon.MaxRange + r) for (int i = 0; i < 8; i++)
            {
                int nx = e.X + (int)MathF.Round(MathF.Cos(i * MathF.PI / 4) * r * 0.8f), ny = e.Y + (int)MathF.Round(MathF.Sin(i * MathF.PI / 4) * r * 0.8f);
                if (!Grid.InBounds(nx, ny) || !Grid.IsFloor(nx, ny) || Util.TileDist(nx, ny, x, y) > e.Weapon.MaxRange || !Grid.HasLineOfSight(nx, ny, x, y)) continue;
                int ex = e.X, ey = e.Y; e.X = nx; e.Y = ny;
                float v = Combat.ExpectedDamage(u, Combat.ComputeOdds(Grid, e, u)) * 0.8f;
                e.X = ex; e.Y = ey; if (v > best) best = v;
            }
            sum += best * unseen;
        }
        u.X = ox; u.Y = oy; u.DugIn = od; u.FiredThisTurn = of; u.MovedAfterFire = om; u.Hunkered = oh;
        // several bodies share the incoming fire; being near death makes each point dearer
        int bodies = Math.Max(1, Players.Count(p => p.Alive && !p.Downed));
        float share = sum * (0.35f + 0.65f / bodies);
        float cost = share * (1f + 0.8f * Math.Max(0, 1f - (float)u.Hp / Math.Max(1, u.MaxHp)));
        if (share >= u.Hp * 0.8f) cost += 6f * Math.Min(1f, share / u.Hp);
        if (InSiegeZone(x, y)) cost += 8;
        cost += AnswerCost(u, x, y);
        if (Grid.IsFire(x, y)) cost += 5;
        if (Grid.IsVent(x, y)) cost += 2;
        if (AtLedge(x, y)) cost += 8;                                // a shove from there is the end
        if (!Combat.IgnoresOverwatch(u) && (x, y) != (ox, oy) && InEnemyBraceLane(x, y)) cost += 3;
        return cost;
    }

    /// What a shot at `e` from (x,y) is worth: damage, progress towards removing the gun, the kill.
    float SearchShotValue(Unit u, int x, int y, Unit e, bool rushed, int mod = 0)
    {
        var o = SmartOdds(u, x, y, e);
        if (mod != 0) o.HitChance = Util.Clamp(o.HitChance + mod, 1, 95);
        if (rushed && !u.HasPerk(Perk.Gunslinger)) o.HitChance = Util.Clamp(o.HitChance + SnapAim, 1, 95);
        float ed = Math.Min(Combat.ExpectedDamage(e, o), e.Hp);
        float pk = e.Hp <= o.DmgMinEff ? 1f : e.Hp <= o.DmgMaxEff ? 0.55f : e.Hp <= o.DmgMaxEff * 1.5f ? 0.25f * o.CritChance / 100f + 0.05f : 0f;
        float threat = 0.7f + PriorityWeight(e) / 30f;
        if (e == Hvt) threat += Objective == Objective.Decapitate ? 2.5f + LiftHaste : 0.3f;
        threat += AnswerThreat(e);
        if (Answers.On && pk > 0 && KeeperOf(e) != null) { ed = Math.Min(ed, e.Hp - 1); pk *= 0.15f; }      // it will be on 1 HP
        return ed * 0.6f * threat + ed / Math.Max(1, e.Hp) * 3f * threat + pk * (o.HitChance / 100f) * WKill * threat
             + LeftBehind(u, e, o.HitChance / 100f, pk * o.HitChance / 100f);
    }

    /// Pick the best (soldier, tile, action) and issue it. False hands the step to the greedy
    /// routines: nothing in contact, or a mission that has run long enough that racing matters more.
    bool SearchStep()
    {
        if (_turnCount > 16 || (Objective == Objective.Rescue && !CaptiveLocked && _turnCount > 12)) return false;
        var foes = Enemies.Where(e => e.Alive && e.Active).ToList(); if (foes.Count == 0) return false;
        var squad = Players.Where(p => p.CanAct && !p.IsVip && p.Carrying == null).ToList(); if (squad.Count == 0) return false;
        if (!foes.Any(e => squad.Any(p => Util.TileDist(e.X, e.Y, p.X, p.Y) <= e.Weapon.MaxRange + e.Mobility + 2))) return false;
        (int x, int y)? goal = null; float wg = WGoal;
        switch (BotClear && (AssetMission || TaskObjective(Objective)) ? Objective.Eliminate : Objective)
        {
            case Objective.Decapitate when RelayStage && !WardFailing:
                goal = ChargeOn ? MainSite.Floors.Last().Seat : RoofFight ? NextCut(squad[0].X, squad[0].Y)
                    : SabotageSites.Where((s, i) => !SabotageBlown.Contains(i)).OrderBy(s => squad.Min(p => Util.TileDist(p.X, p.Y, s.x, s.y))).First(); break;
            case Objective.Eliminate:
            case Objective.Decapitate:
            {
                var t = Objective == Objective.Decapitate && Hvt != null && Hvt.Alive ? Hvt
                      : foes.OrderBy(e => squad.Min(p => Util.TileDist(e.X, e.Y, p.X, p.Y))).First();
                goal = (t.X, t.Y); wg *= Objective == Objective.Decapitate ? 0.6f + LiftHaste : 0.35f; break;
            }
            case Objective.Hack: goal = EvacOpen ? EvacZone.First() : Terminal; break;
            case Objective.Sabotage:
                goal = EvacOpen ? EvacZone.First() : SabotageSites.Where((s, i) => !SabotageBlown.Contains(i))
                    .OrderBy(s => squad.Min(p => Util.TileDist(p.X, p.Y, s.x, s.y))).FirstOrDefault(); break;
            case Objective.Steal: goal = LootOnGround ? LootTile : EvacZone.First(); break;
            case Objective.Rescue: goal = CaptiveLocked ? (Vip.X, Vip.Y) : EvacZone.First(); break;
            case Objective.Defend when HoldLive:
                goal = MainSite.Seat; break;
            case Objective.Evac: case Objective.Escort: goal = EvacZone.First(); break;
        }
        if (ShockFirst(squad)) return true;     // SABOTAGE (src/Game.WayOut.cs)
        int[,] gm = goal != null ? GoalMap(goal.Value.x, goal.Value.y) : null;
        if (gm != null && gm[squad[0].X, squad[0].Y] < 0) gm = null;
        PriceLeftBehind(squad); PriceApproaches();
        float bestV = float.NegativeInfinity; Unit bu = null; (int k, int x, int y, Unit t) act = default;
        float setupV = float.NegativeInfinity; Unit su = null; (int k, int x, int y, Unit t) setup = default;
        foreach (var u in squad)
        {
            if ((Objective == Objective.Hack || HasSabotage) && CanHack(u) && !ChargeOn && !BotClear) { Selected = u; DoHack(); return true; }
            if (CanGrab(u) && !BotClear) { Selected = u; DoGrabOrPass(); return true; }
            int[,] cm;   // the reachable set the game itself shows a player, so the real blockers
            (int, int)[,] from;
            using (Truth()) cm = Grid.CostMap(u.X, u.Y, (x, y) => IsOccupiedByOther(x, y, u), out from, u.MoveBudget * 2, CanTraverse(u));
            var thru = OnlyThroughWire(u, cm);
            // the slipstream dashes for one action, so its whole reach is a candidate even on the last one
            bool slip = VerbSearch && u.Ability == AbilityKind.Slipstream && u.AbilityCd <= 0;
            var watchers = VerbSearch ? KnownWatchers(u) : null;
            float baseV = -WExposure * Incoming(u, u.X, u.Y, u.FiredThisTurn && !u.MovedAfterFire, false, null);
            float ownV = float.NegativeInfinity;
            float duck = float.NegativeInfinity;   // the safest one-move refuge, for shoot-then-duck
            var tiles = new List<(int x, int y, int n, float inc, float g)>();
            for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++)
            {
                int c = cm[x, y]; if (c < 0) continue;
                int n = c == 0 ? 0 : c <= u.MoveBudget ? 1 : 2; if (u.Blitz && n > 0) n--;
                if (n > u.ActionsLeft && !slip) continue;
                float inc = -WExposure * Incoming(u, x, y, false, false, null), g = 0;
                if (gm != null && gm[x, y] >= 0 && !(HoldLive && InHold(u.X, u.Y) && InHold(x, y))) g = wg * Math.Clamp((gm[u.X, u.Y] - gm[x, y]) / 2f, -8f, 14f);
                if (thru != null && thru[x, y]) g -= WExposure * WirePrice;
                if ((x, y) != (u.X, u.Y))
                {
                    foreach (var e in Enemies) if (e.Alive && !e.Active)
                    {
                        float d = Util.TileDist(x, y, e.X, e.Y);
                        if (d <= SightRange && Util.TileDist(u.X, u.Y, e.X, e.Y) > d && Grid.HasLineOfSight(x, y, e.X, e.Y)) { g -= WWake; break; }
                    }
                    // next turn's shots from up there: the high ground is worth holding, not only shooting from
                    if (Grid.Levels && Grid.LevelAt(x, y) > 0 && foes.Any(e => Grid.LevelAt(e.X, e.Y) < Grid.LevelAt(x, y)
                        && Util.TileDist(x, y, e.X, e.Y) <= u.Weapon.MaxRange && Grid.CanSee(x, y, e.X, e.Y))) g += WHigh;
                    // walking back to a tile left in the last three turns is how a soldier paces
                    if (_wasAt.TryGetValue((u, x, y), out int left) && _turnCount - left <= 3) g -= WReturn;
                }
                tiles.Add((x, y, n, inc, g));
                if (n <= 1 && n <= u.ActionsLeft && inc + g > duck) duck = inc + g;
            }
            foreach (var (x, y, n, inc, g) in tiles)
            {
                int left = u.ActionsLeft - n; bool moved = (x, y) != (u.X, u.Y);
                if (left < 0) continue;   // reachable by slipstream only
                float lane = watchers != null && moved ? WExposure * LaneRisk(u, watchers, from, x, y) : 0f;
                void Try(float v, int k, Unit t) { v -= baseV + lane; if (v > ownV) ownV = v; if (v > bestV) { bestV = v; bu = u; act = (k, x, y, t); } }
                if (moved) Try(inc + g - 0.4f * n, 1, null);
                if (left < 1) continue;
                if (u.Ammo > 0 && !AttackSpent(u))
                    foreach (var e in Enemies)
                    {
                        if (!e.Alive || Warded(e) || (!e.Active && e != Hvt) || Util.TileDist(x, y, e.X, e.Y) > u.Weapon.MaxRange) continue;
                        if (!Grid.CanSee(x, y, e.X, e.Y)) continue;
                        float sv = SearchShotValue(u, x, y, e, u.FiredThisTurn && !u.RunGun);
                        float end = -WExposure * Incoming(u, x, y, true, false, sv > 6 && e.Hp <= u.Weapon.DmgMin ? e : null) + g;
                        if (left >= 2) end = Math.Max(end, duck);
                        Try(sv + end - 0.3f * n, moved ? 1 : 2, e);
                    }
                if (u.Ammo > 0 && !u.HasStatus(StatusKind.Disoriented))
                {
                    float ow = foes.Any(e => Util.TileDist(x, y, e.X, e.Y) <= u.Weapon.MaxRange + e.Mobility) ? WatchWorth(u, x, y) : 0f;
                    Try(inc + g + ow - 0.4f * n, moved ? 1 : 3, null);
                }
                Try(-WExposure * Incoming(u, x, y, false, true, null) + g - 0.4f * n, moved ? 1 : 4, null);
                if (!moved && u.Ammo == 0) Try(inc + g + 5f, 5, null);
                else if (!moved && u.Ammo == 1 && u.Weapon.Clip > 2) Try(inc + g + 1.2f, 5, null);
            }
            if (VerbSearch)
            {
                // A setup is worth its gain only while the others still have their shots, so a soldier
                // whose own best act is a setup goes before a mate with a better-looking shot.
                float vv = float.NegativeInfinity; (int k, int x, int y, Unit t) va = default;
                void Weigh(float v, int k, int x, int y, Unit t) { v -= baseV; if (v > vv) { vv = v; va = (k, x, y, t); } }
                SearchVerbs(u, squad, tiles, duck, Weigh);
                if (ThrowIsAction) SearchThrows(u, tiles, duck, Weigh);
                PriceClassVerbs(u, squad, tiles, duck, Weigh);
                if (vv > ownV)
                {
                    if ((va.k == 6 && u.Ability != AbilityKind.Heal || va.k == KVerb2 && IsSetupVerb(u.Verb2)) && vv > setupV) { setupV = vv; su = u; setup = va; }
                    if (vv > bestV) { bestV = vv; bu = u; act = va; }
                }
            }
        }
        if (su != null) { bu = su; act = setup; }
        if (bu == null) return false;
        Selected = bu; RecomputeMoveCost();
        switch (act.k)
        {
            case 1:
                int a0 = bu.ActionsLeft; _wasAt[(bu, bu.X, bu.Y)] = _turnCount;
                IssueMove(act.x, act.y);
                if (_anims.Count == 0 && bu.ActionsLeft == a0) DoHunker();
                return true;
            case 2:
                if (!VerbSearch && PrepAbilityFor(bu, act.t)) return true;
                if (!CanTarget(bu, act.t) || bu.ActionsLeft <= 0) return false;
                if (!(VerbSearch && ThrowIsAction) && CanThrowFrag(bu) && !HasStrongShot(bu) && SmartGrenade(bu, preShot: true)) return true;
                IssueShoot(act.t); return true;
            case 3:
                if (!SearchWatch(bu) && !TryBraceRushers(bu) && !HoldOverwatch(bu)) DoOverwatch();
                if (bu.ActionsLeft > 0) DoHunker();
                return true;
            case 5: DoReload(); return true;
            case 8: { int c = bu.Grenades; IssueGrenade(act.x, act.y); return bu.Grenades != c; }
            case KVerb2: case KCap: return IssueClassVerb(bu, act.k, act.x, act.y);
            case 6: case 7: return IssueSearchVerb(bu, act.k, act.x, act.y, act.t);
            default:
                if (CanThrowFrag(bu) && SmartGrenade(bu)) return true;
                DoHunker(); return true;
        }
    }
}
