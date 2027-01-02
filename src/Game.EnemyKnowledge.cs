using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Sightline;

// HONEST ENEMY FOG — a hostile acts on what its side has seen, heard or been told.
// SIGHTLINE_AIFOG=0 restores the planner that read every soldier's true position.
//
// The rules mirror the player's own scan (Vision):
//   * a hostile sees 9 tiles, one more per level it looks down, and anything it could shoot at;
//   * members of one pod share what they see; other pods learn it only through an EVENT — a gunshot
//     in earshot, a loud objective, or a contact report from a pod within RadioRange;
//   * a soldier out of sight is remembered where it was last seen. The pod goes there, searches
//     around it for SearchTurns, then stands down to dormant (reinforcements keep roaming).
//
// The planner itself is unchanged. PlanEnemy installs a VIEW of the squad for the length of one plan:
// seen soldiers are the real units, remembered ones are clones at the old position, and with nothing
// known there is one unarmed clone at the point the pod is going to look at. A position nobody has seen
// is therefore not in anything the planner can read.
public partial class Game
{
    public static bool AiFog = true;

    public const int HearShot = 14, RadioRange = 12, SearchTurns = 4;
    const int BeliefTtl = 5, SearchRadius = 7;

    sealed class PodMind
    {
        public readonly Dictionary<Unit, (Unit ghost, int turn)> Seen = new();
        public readonly HashSet<Unit> InSight = new();
        public (int x, int y)? Goal, LastKnown;
        public int LostTurn = -1, Searched;
        public int GoalNear = int.MaxValue, GoalTurn;    // KEEPLOOKING: how near anybody came to Goal, and when
        public bool Contact => KeepLooking ? InSight.Any(p => !p.Downed) : InSight.Count > 0;
    }
    readonly Dictionary<int, PodMind> _minds = new();
    readonly HashSet<Unit> _beliefs = new();     // every clone the planner may be handed
    readonly HashSet<int> _garrison = new();     // pods that were here, dormant, before the alarm
    PodMind Mind(int pod) { if (!_minds.TryGetValue(pod, out var m)) _minds[pod] = m = new PodMind(); return m; }

    void ResetEnemyKnowledge() { _minds.Clear(); _beliefs.Clear(); _garrison.Clear(); _loud.turn = -1; _landing = null; }
    (int x, int y)? _landing;                    // where the squad came down: reinforcements are sent there
    void NoteGarrison() { if (_landing == null) NoteLanding(); foreach (var e in Enemies) if (e.Alive && !e.Active && e.PodId >= 0) _garrison.Add(e.PodId); }

    void NoteLanding() { if (Players.FirstOrDefault(p => p.Alive && !p.IsVip) is { } lead) _landing = (lead.X, lead.Y); }

    bool EnemySeesTile(Unit e, int x, int y)
    {
        int drop = Grid.LevelAt(e.X, e.Y) - Grid.LevelAt(x, y);
        float d = Util.TileDist(e.X, e.Y, x, y);
        if (d <= Vision.BaseSight + Math.Max(0, drop) && Grid.HasLineOfSight(e.X, e.Y, x, y)) return true;
        return d <= e.Weapon.MaxRange && Grid.CanSee(e.X, e.Y, x, y);   // what it can shoot, it can see
    }
    // SHADOW: only somebody this close makes the soldier out. Hounds smell, drones look from above.
    public static int ShadowSight(Unit e) => e.Cls is "HOUND" or "DRONE" ? 5 : 3;
    public static bool HiddenFrom(Unit p, Unit e) => p.Shadowed > 0 && Util.TileDist(p.X, p.Y, e.X, e.Y) > ShadowSight(e);
    void Unshadow(Unit u, string why = null)
    {
        if (u.Shadowed == 0) return;
        u.Shadowed = 0; if (why == null) return;
        Fx.PopText(u.Pos + new Vector2(0, -34), why, Pal.Foe, 18f); Stats.Log(_turnCount, (int)Team.Enemy, $"{u.Name} is spotted: SHADOW is over");
    }
    bool PodSeesTile(int pod, int x, int y)
    {
        foreach (var e in Enemies) if (e.Alive && e.Active && e.PodId == pod && EnemySeesTile(e, x, y)) return true;
        return false;
    }

    Unit Belief(Unit p, int x, int y)
    {
        var g = p.Ghost(); g.Shadowed = 0; g.X = x; g.Y = y; _beliefs.Add(g); return g;
    }
    void Learn(int pod, Unit p, int x, int y)
    {
        var m = Mind(pod);
        if (m.Seen.TryGetValue(p, out var old)) _beliefs.Remove(old.ghost);
        m.Seen[p] = (Belief(p, x, y), _turnCount);
        m.LastKnown = (x, y); m.Goal = null; m.LostTurn = -1; m.Searched = 0;
    }

    /// Every alerted pod looks at the board as it stands. Called when a soldier or a hostile has
    /// moved, so a soldier glimpsed crossing a gap is remembered where it was glimpsed.
    void EnemyObserve()
    {
        if (!AiFog) return;
        if (_landing == null) NoteLanding();
        foreach (int pod in Enemies.Where(e => e.Alive && e.Active).Select(e => e.PodId).Distinct().ToList())
        {
            var m = Mind(pod); m.InSight.Clear();
            foreach (var gone in m.Seen.Keys.Where(p => !Players.Contains(p)).ToList()) m.Seen.Remove(gone);   // aboard the evac
            foreach (var p in Players)
            {
                if (!p.Alive) { m.Seen.Remove(p); continue; }
                if (KeepLooking && p.Downed)          // in sight, but nobody to fight: the others are what they look for
                {
                    if (m.Seen.Remove(p, out var fell)) _beliefs.Remove(fell.ghost);
                    if (!SquadConcealed && PodSeesTile(pod, p.X, p.Y)) m.InSight.Add(p);
                    continue;
                }
                if (!SquadConcealed && !(p == Vip && CaptiveLocked) && (p.Shadowed > 0 ? Enemies.Any(e => e.Alive && e.Active && e.PodId == pod && !HiddenFrom(p, e) && EnemySeesTile(e, p.X, p.Y)) : PodSeesTile(pod, p.X, p.Y)))
                { Unshadow(p, "SPOTTED"); Learn(pod, p, p.X, p.Y); m.InSight.Add(p); }
                else if (m.Seen.TryGetValue(p, out var b) && (_turnCount - b.turn > BeliefTtl || PodSeesTile(pod, b.ghost.X, b.ghost.Y)))
                { m.Seen.Remove(p); _beliefs.Remove(b.ghost); }   // too old, or the place is empty
            }
            if (m.Contact) _summoned.Remove(pod);     // it has come (src/Game.Rally.cs)
        }
    }

    /// A loud event at (x,y): every alerted pod in earshot knows where it came from. `by` is the
    /// soldier who made it. `only` narrows a suppressed shot to the pod it was fired at.
    void EnemyHear(Unit by, int x, int y, int only = int.MinValue, int target = int.MinValue)
    {
        if (by != null) Unshadow(by);
        if (only == int.MinValue) PatrolHear(x, y);
        if (!AiFog || by == null) return;
        _loud = (by, x, y, _turnCount, only != int.MinValue ? only : target, only != int.MinValue);
        foreach (int pod in Enemies.Where(e => e.Alive && e.Active && (only == int.MinValue ? Atlas.Ear(e.X, e.Y, x, y) <= HearShot : e.PodId == only))
                     .Select(e => e.PodId).Distinct().ToList())
            Learn(pod, by, x, y);
    }

    /// A boss that is shot at knows where from, however far off and however many floors down. The bang alone does not say it: a boss hit from the street three
    /// floors below was out of earshot and out of its own sight, and went looking around its own room. SIGHTLINE_SHOTTELLS=0.
    public static bool ShotTells = true;
    internal void ShotAt(Unit by, Unit at)
    {
        if (!AiFog || by.Team != Team.Player || at.Team != Team.Enemy || !at.Alive || !at.Active || by.Shadowed > 0 || Mind(at.PodId).InSight.Contains(by)) return;
        if (Mind(at.PodId).Seen.TryGetValue(by, out var b) && (b.ghost.X, b.ghost.Y, b.turn) == (by.X, by.Y, _turnCount)) return;
        AiTele.Add(Bosses.Is(at) ? "know.shotat.boss" : "know.shotat");
        if (ShotTells && Bosses.Is(at)) Learn(at.PodId, by, by.X, by.Y);
    }

    /// A pod that has just woken learns what woke it: this turn's loud event, if it was the target or
    /// in earshot.
    (Unit by, int x, int y, int turn, int target, bool quiet) _loud = (null, 0, 0, -1, 0, false);
    void LearnFromNoise(int pod)
    {
        if (!AiFog || _loud.by == null || !_loud.by.Alive || _loud.turn != _turnCount || Mind(pod).Seen.Count > 0) return;
        if (pod == _loud.target || (!_loud.quiet && Enemies.Any(e => e.Alive && e.PodId == pod && Atlas.Ear(e.X, e.Y, _loud.x, _loud.y) <= HearShot)))
            Learn(pod, _loud.by, _loud.x, _loud.y);
    }

    /// Start of the enemy turn: contact reports, then pods that have searched long enough stand down.
    void EnemyThink()
    {
        if (!AiFog) return;
        EnemyObserve();
        foreach (int pod in Enemies.Where(e => e.Alive && e.Active).Select(e => e.PodId).Distinct().ToList())
            if (Mind(pod).LastKnown == null) LearnFromNoise(pod);   // woken by a noise it could not see
        var pods = Enemies.Where(e => e.Alive && e.Active).GroupBy(e => e.PodId).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var (pod, units) in pods.Where(k => Mind(k.Key).Contact).ToList())
            foreach (var (other, them) in pods)
            {
                if (other == pod || Mind(other).Contact
                    || !units.Any(a => them.Any(b => Atlas.Ear(a.X, a.Y, b.X, b.Y) <= RadioRange))) continue;
                bool news = Mind(other).Seen.Count == 0;
                foreach (var p in Mind(pod).InSight.Where(p => !KeepLooking || !p.Downed).ToList()) Learn(other, p, p.X, p.Y);
                if (news && Vision.Shows(units[0])) Fx.PopText(units[0].Pos + new Vector2(0, -44), "CONTACT REPORT", Pal.Suspect, 15f);
                AiTele.Add("know.report");
            }
        foreach (var (pod, units) in pods)
        {
            var m = Mind(pod);
            if (m.Seen.Count > 0 || HoldLive) continue;          // a hold is what they came for: nobody gives up
            if (m.LostTurn < 0) { m.LostTurn = _turnCount; AiTele.Add("know.lost"); }
            if (_turnCount - m.LostTurn < SearchTurns && !GoesDown(units, m.LastKnown) || !_garrison.Contains(pod) || CallKeeps(units[0])) continue;
            foreach (var e in units)
            {
                e.Alert = AlertLevel.Unaware; e.OnOverwatch = false; e.OwFocused = false; e.OwBrace = false;
                if (Vision.Shows(e)) Fx.PopText(e.Pos + new Vector2(0, -30), "LOST THEM", Pal.TxtDim, 15f);
            }
            _minds.Remove(pod); _summoned.Remove(pod); AiTele.Add("know.standdown");
        }
    }

    /// Where a pod with nobody in mind goes to look: first the last known position, then points
    /// around it that nobody in the pod can see. Pods with no last position (reinforcements) start
    /// from the ground the mission is about.
    (int x, int y) SearchGoal(int pod, Unit e)
    {
        if (HoldLive) return UnseenGround(pod, e) ?? MainSite.Seat;
        if (KeepsRoof(e)) return RoofWatch;
        var m = Mind(pod);
        if (m.Goal is { } g0 && !PodSeesTile(pod, g0.x, g0.y) && !NoNearer(m, e, g0)) return g0;
        var around = m.LastKnown ?? MissionGround();
        if (m.Goal == null && m.Searched == 0 && !PodSeesTile(pod, around.x, around.y)) { m.Goal = around; m.GoalNear = int.MaxValue; m.GoalTurn = _turnCount; return around; }
        m.Searched++;
        if (m.Searched == 1 && CallKeeps(e) && MissionGround() is var task && Grid.InBounds(task.x, task.y) && !PodSeesTile(pod, task.x, task.y)) { m.Goal = task; m.GoalNear = int.MaxValue; m.GoalTurn = _turnCount; return task; }
        var reach = Grid.CostMap(e.X, e.Y, null, out _, 99999);
        int r = _garrison.Contains(pod) && !CallKeeps(e) ? SearchRadius : SearchRadius + 4 * m.Searched;
        (int x, int y) best = around; float bs = float.NegativeInfinity;
        for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++)
        {
            if (reach[x, y] < 0 || Util.TileDist(x, y, around.x, around.y) > r || PodSeesTile(pod, x, y)) continue;
            // near ground first, and which of the near spots is settled by a hash, never by the squad
            float s = (Util.Hash3(x * 97 + y, pod * 31 + m.Searched, 0x5EA2) & 1023) / 1023f * 6f - reach[x, y] * 0.25f;
            if (s > bs) { bs = s; best = (x, y); }
        }
        m.Goal = best; m.GoalNear = int.MaxValue; m.GoalTurn = _turnCount; return best;
    }
    (int x, int y) MissionGround()
    {
        if (Vip != null && Vip.Alive && CaptiveLocked) return (Vip.X, Vip.Y);
        if (HoldLive) return MainSite.Seat;
        if (EvacZone.Count > 0) return EvacZone.First();
        if (Objective == Objective.Hack) return Terminal;
        if (SabotageSites.Count > 0) return SabotageSites.First();
        return _landing ?? (Grid.W / 2, Grid.H / 2);
    }

    /// Install what `e`'s pod knows as the squad, run `f`, put the truth back.
    T WithKnown<T>(Unit e, Func<T> f)
    {
        if (!AiFog) return f();
        EnemyObserve();
        var truth = Players; var m = Mind(e.PodId);
        var view = new List<Unit>(); bool anyone = false;
        foreach (var p in truth)
        {
            if (!p.Alive) continue;
            if (p == Vip && CaptiveLocked) { view.Add(p); continue; }              // they put it there
            if (m.InSight.Contains(p)) { view.Add(p); anyone |= !p.Downed; }
            else if (!p.Downed && m.Seen.TryGetValue(p, out var b)) { view.Add(b.ghost); anyone = true; }
        }
        Unit look = null;
        if (!anyone && truth.FirstOrDefault(p => p.Alive && !p.IsVip) is { } any && truth.Any(p => p.Alive && !p.Downed && !p.IsVip))
        {
            var (x, y) = SearchGoal(e.PodId, e);
            look = Belief(any, x, y); look.Ammo = 0; look.Hp = look.MaxHp; look.Downed = false; look.OnOverwatch = false; look.IsVip = false;
            view.Add(look); AiTele.Add("know.search");
        }
        Players = view; WalksUp = KeepLooking && look != null && !HoldLive && !KeepsRoof(e); Presses = WalksUp && _turnCount - m.GoalTurn >= PressAfter;
        try { return f(); }
        finally { Players = truth; WalksUp = Presses = false; if (look != null) _beliefs.Remove(look); }
    }

    /// The soldiers a plan may aim at: never a remembered position.
    public List<Unit> SeenPlayers() => Players.Where(p => p.Alive && !_beliefs.Contains(p)).ToList();

    EnemyPlan PlanKnown(Unit e, HashSet<(int x, int y)> reserved = null) => WithKnown(e, () =>
    {
        if (LockPlan(e) is { } sure && Mind(e.PodId).InSight.Contains(e.LockOn)) return sure;
        if (reserved == null && e.Cls == "DOORMAN" && !PorterFights(e) && !LastOne(e) && DoorPlan(e) is { } own) return own;
        var plan = Ai.Plan(this, e, reserved);
        plan.Searching = AiFog && !Mind(e.PodId).InSight.Any(p => !p.Downed) && !Mind(e.PodId).Seen.Keys.Any(p => !p.Downed);
        if (plan.ShoveTarget != null && _beliefs.Contains(plan.ShoveTarget)) plan.ShoveTarget = null;
        if (AiFog && plan.ShootTarget != null && _beliefs.Contains(plan.ShootTarget))
        {
            // it walked to where the soldier was. Hold the lane; if the soldier is really there,
            // SpotOnArrival turns this into a shot.
            var t = plan.ShootTarget; plan.ShootTarget = null;
            var (x, y) = plan.Path.Count > 0 ? plan.Path[^1] : (e.X, e.Y);
            if (plan.MoveActions < 2 && e.Ammo > 0)
            {
                plan.Overwatch = true;
                if (AiLane) (plan.OwDirX, plan.OwDirY) = Ai.ChooseLane(this, e, x, y, new List<Unit> { t }, t);
            }
            else plan.Hunker = true;
        }
        return plan;
    });

    /// The move is done and the pod looks again: a hostile that finds somebody may use the action it
    /// has left on them, exactly as a soldier may after rounding a corner.
    void SpotOnArrival(Unit e, EnemyPlan p)
    {
        if (!AiFog) return;
        EnemyObserve();
        if (!e.Alive || e.ActionsLeft <= 0 || e.Ammo <= 0 || p.Declined || !(p.Overwatch || p.Hunker) || p.ShootTarget != null || p.SapTile != null
            || p.HealTarget != null || p.RelockTile != null || p.SiegeCharge != null || p.Grenade || p.UseItem || p.ShoveTarget != null || p.Brace || p.Path.Count == 0) return;
        Unit best = null; float bv = 0;
        foreach (var q in Mind(e.PodId).InSight)
        {
            if (!q.Alive || q.Downed || !CanTarget(e, q)) continue;
            float v = Combat.ExpectedDamage(q, Combat.ComputeOdds(Grid, e, q));
            if (v > bv) { bv = v; best = q; }
        }
        if (best == null)
        {
            // still nobody to shoot: hold the lane that fits what it knows now, not before the walk
            if (AiLane && p.Overwatch) WithKnown(e, () =>
            {
                var known = AlivePlayers(); known.RemoveAll(q => q.Downed); if (known.Count == 0) return 0;
                (p.OwDirX, p.OwDirY) = Ai.ChooseLane(this, e, e.X, e.Y, known, known.OrderBy(q => Util.ChebyDist(e.X, e.Y, q.X, q.Y)).First());
                return 0;
            });
            return;
        }
        p.ShootTarget = best; p.Overwatch = p.Hunker = false; AiTele.Add("know.arrivalshot");
    }

    /// A step onto a soldier nobody had seen: the walk ends in front of them.
    List<(int x, int y)> StopShort(Unit e, List<(int x, int y)> path, HashSet<(int x, int y)> claimed = null)
    {
        if (!AiFog) return path;
        int i = path.FindIndex(t => IsOccupiedByOther(t.x, t.y, e) || (claimed != null && claimed.Contains(t)));
        return i < 0 ? path : path.GetRange(0, i);
    }

    /// Where the hostiles in sight believe somebody to be: one entry a pod, with its members the player can
    /// see. Only positions the player was there for (a soldier's own last seen or heard place, a noise). It
    /// ends when the pod has looked there and moved on, since where it goes next is its own business.
    public IEnumerable<(int x, int y, bool noise, List<Unit> who)> Suspicions()
    {
        foreach (var pod in Enemies.Where(e => e.Alive && e.PodId >= 0 && e.Routed <= 0).GroupBy(e => e.PodId))
        {
            var seen = pod.Where(Vision.Shows).ToList();
            if (seen.Count == 0 || Hunted(pod.Key)) continue;
            var hunting = seen.Where(e => e.Active).ToList();
            if (AiFog && hunting.Count > 0 && _minds.TryGetValue(pod.Key, out var m) && !m.Contact && m.LastKnown is { } at
                && (m.Seen.Count > 0 || !HoldLive && m.Searched == 0))
            {
                var go = hunting.Where(e => e.Mobility > 0).ToList(); if (go.Count > 0) yield return (at.x, at.y, false, go);      // a turret stays where it is
            }
            else if (hunting.Count == 0 && PatrolsLive && _beats.TryGetValue(pod.Key, out var b) && b.Noise is { } n)
                yield return (n.x, n.y, true, seen);
        }
    }

    /// Where this alerted pod has a soldier in mind, for the picture's own memory of it.
    public (int x, int y)? PodExpects(int pod) => AiFog && _minds.TryGetValue(pod, out var m) && m.Seen.Count > 0 ? m.LastKnown : null;

    public bool PodInContact(int pod) => _minds.TryGetValue(pod, out var m) && m.Contact;

    /// For the hover card: what this alerted hostile actually knows.
    public bool EnemyIsSearching(Unit e) => AiFog && e.Active && _minds.TryGetValue(e.PodId, out var m) && !m.Contact && !Hunted(e.PodId);
}
