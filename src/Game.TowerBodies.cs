using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Sightline;

// TWO BODIES FOR FLOORS, in play (docs/TOWER.md §9): PORTER the DOORMAN keeps a live wire on one way between two
// floors, HOOK the ROPER comes in by a window and takes a soldier down with him. What the player is shown of it is
// at the end of this file and in src/View3D.TowerBodies.cs; what the bots make of it is in src/Game.BotTower.cs.
public partial class Game
{
    public const int WireDmg = 3, RopeDmg = 2;
    /// How far from the end of his way the doorman may stand.
    public const int WireReach = 5;
    /// From how near the end he can rig it.
    const int RigReach = 2;
    /// How far the roper gets along the outside, how many floors up or down, and how many turns he then needs.
    public const int RopeReach = 2;
    const int RopeSwing = 9, RopeFloors = 2, RopeRest = 2;

    // ── DOORMAN ──
    /// The ways a doorman has given up, by the tile they arrive on: none is wired twice.
    readonly HashSet<(int x, int y)> _cutWires = new();
    /// The live wires the player has seen and not seen gone.
    readonly HashSet<(int x, int y, int ox, int oy)> _wiresKnown = new();

    public IEnumerable<(int x, int y, int ox, int oy)> TowerWays => MainSite is { Tower: true } t ? t.Floors.Skip(1).SelectMany(s => s.Doors) : Enumerable.Empty<(int, int, int, int)>();

    /// Does this doorman's wire hold right now? It needs him on his feet, and by it.
    public bool WireLive(Unit e)
    {
        if (e.Cls != "DOORMAN" || e.Wire is not { } w || !Able(e)) return false;
        int f = Grid.FloorAt(e.X);
        return Grid.FloorAt(w.x) == f && Util.TileDist(e.X, e.Y, w.x, w.y) <= WireReach || Grid.FloorAt(w.ox) == f && Util.TileDist(e.X, e.Y, w.ox, w.oy) <= WireReach;
    }
    static bool OnWay((int x, int y, int ox, int oy) w, int ax, int ay, int bx, int by) =>
        (w.x, w.y) == (ax, ay) && (w.ox, w.oy) == (bx, by) || (w.x, w.y) == (bx, by) && (w.ox, w.oy) == (ax, ay);
    /// The doorman whose live wire is on this step, or null.
    public Unit WireOn(int ax, int ay, int bx, int by)
    {
        if (!Atlas.Tall || Atlas.Floor(ax) == Atlas.Floor(bx)) return null;
        foreach (var e in Enemies) if (e.Cls == "DOORMAN" && e.Wire is { } w && OnWay(w, ax, ay, bx, by) && WireLive(e)) return e;
        return null;
    }
    /// Is it on the squad's picture? A walk is planned round what is known, and stopped by what is not (IssueMove).
    bool WireShown(int ax, int ay, int bx, int by) => _wiresKnown.Any(w => OnWay(w, ax, ay, bx, by));

    /// What the squad can see of the wires: either end in sight settles it, one way or the other.
    public void NoteWires()
    {
        if (!Atlas.Tall) return;
        foreach (var w in TowerWays)
        {
            if (Vision.Enabled && Vision.At(w.x, w.y) != Vision.Visible && Vision.At(w.ox, w.oy) != Vision.Visible) continue;
            if (WireOn(w.x, w.y, w.ox, w.oy) != null) _wiresKnown.Add(w); else _wiresKnown.Remove(w);
        }
    }
    bool _metWire, _metRope;
    /// The first wire and the first rope of a mission are named, with what to do about them. True when the banner was taken.
    bool MeetTowerBody()
    {
        if (!Atlas.Tall) return false;
        if (!_metWire && _wiresKnown.Count > 0)
        {
            _metWire = true; ShowBanner("LIVE WIRE", true, Audio.CueFor(Audio.GameEvent.Contact));
            BannerSub = $"on a way between floors: -{WireDmg} for each soldier who passes. Go round, or put down the PORTER who tends it";
            return true;
        }
        if (!_metRope && Phase == Phase.PlayerTurn && Ropes().Any(r => RopeShown(r.x, r.y)))
        {
            _metRope = true; ShowBanner("A ROPE AT THE WINDOW", true, Audio.CueFor(Audio.GameEvent.Reinforce));
            BannerSub = $"he comes in there next turn and takes a soldier within {RopeReach} tiles down with him: step back, or watch the window";
            return true;
        }
        return false;
    }
    public IReadOnlyCollection<(int x, int y, int ox, int oy)> WiresKnown => _wiresKnown;

    /// A soldier has stepped from one floor to the next. Called once the step is made, before anything else happens to it.
    public void CrossWire(Unit u, int fromX, int fromY)
    {
        if (u.Team != Team.Player || !Atlas.Tall || !u.Alive || u.Downed || u.IsVip || Atlas.Floor(fromX) == Atlas.Floor(u.X)) return;
        BodyTele("cross");
        if (WireOn(fromX, fromY, u.X, u.Y) is not { } by) return;
        BodyTele("wire.hit"); _wireHits++;
        Audio.Play("crit", panX: Util.Clamp(u.Pos.X / Cfg.ScreenW, 0f, 1f));
        Fx.Impact(u.Pos, Pal.Foe, 22f, 0.9f, 0.18f);
        if (u.Hp > 1) EnvDamage(u, Math.Min(WireDmg, u.Hp - 1), "LIVE WIRE", Pal.Foe);
        EnemyHear(u, u.X, u.Y);
    }

    /// The walk ends in front of a wire the picture did not show.
    bool StoppedByWire(List<(int x, int y)> path, int x, int y)
    {
        if (!FogOfMove || !Atlas.Tall) return false;
        for (int i = 0; i < path.Count; (x, y) = path[i], i++)
        {
            if (WireOn(x, y, path[i].x, path[i].y) == null || WireShown(x, y, path[i].x, path[i].y)) continue;
            var w = TowerWays.First(w => OnWay(w, x, y, path[i].x, path[i].y)); _wiresKnown.Add(w);
            path.RemoveRange(i, path.Count - i);
            return true;
        }
        return false;
    }

    /// The reach of a soldier who goes round every wire he can, and the price of the other tiles through one.
    int[,] _wireCost; (int, int)[,] _wireFrom;
    int WireToll(int ax, int ay, int bx, int by) => FogOfMove ? WireShown(ax, ay, bx, by) ? -1 : 0 : WireOn(ax, ay, bx, by) != null ? -1 : 0;
    bool AnyWire => Atlas.Tall && (FogOfMove ? _wiresKnown.Count > 0 : Enemies.Any(e => e.Cls == "DOORMAN" && WireLive(e)));
    /// The move range: a tile that can be had without the wire is had without it, the others through it.
    void MoveRound(Func<int, int, bool> blocked)
    {
        _wireCost = null; _wireFrom = null;
        if (!AnyWire || Selected.IsVip || AutoPlay && BotDoor == BotWay.Ignore) return;
        var round = Grid.CostMap(Selected.X, Selected.Y, blocked, out var from, Selected.MoveBudget * 2, CanTraverse(Selected), toll: WireToll);
        (_wireCost, _wireFrom) = (MoveCost, _cameFrom); MoveCost = (int[,])MoveCost.Clone(); _cameFrom = from;
        for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++) if (round[x, y] >= 0) MoveCost[x, y] = round[x, y];
        _roundCost = round;
    }
    int[,] _roundCost;
    /// Does the way to this tile lead through a wire?
    public bool ThroughWire(int x, int y) => _wireCost != null && _roundCost[x, y] < 0 && _wireCost[x, y] > 0;
    List<(int x, int y)> WayTo(int x, int y) => Grid.ReconstructPath(ThroughWire(x, y) ? _wireFrom : _cameFrom, Selected.X, Selected.Y, x, y);

    /// His own plan, on what his pod knows: which way the squad would take from where it was last seen or heard, and
    /// over to it. Null: he keeps his wire and fights from beside it.
    EnemyPlan DoorPlan(Unit e)
    {
        if (e.Routed > 0 || !Able(e) || MainSite is not { Tower: true }) return null;
        var known = Players.Where(p => p.Alive && !p.Downed && !p.IsVip && (!AiFog || !_beliefs.Contains(p) || Mind(e.PodId).Seen.Values.Any(s => s.ghost == p))).ToList();
        if (known.Count == 0) return null;
        int mine = Grid.FloorAt(e.X);
        // somebody is on his floor or over it: then it is the way on from here, else the way in
        bool up = known.Any(p => Grid.FloorAt(p.X) >= mine) && TowerWays.Any(w => Grid.FloorAt(w.ox) == mine);
        var ways = TowerWays.Where(w => Grid.FloorAt(up ? w.ox : w.x) == mine && ((w.x, w.y, w.ox, w.oy) == e.Wire || !_cutWires.Contains((w.x, w.y)))).ToList();
        if (ways.Count == 0) return null;
        var walks = known.Select(p => Grid.CostMap(p.X, p.Y, null, out _, 99999)).ToList();
        int Walk((int x, int y, int ox, int oy) w) => walks.Min(m => m[w.ox, w.oy] < 0 ? 9999 : m[w.ox, w.oy]);
        var best = ways.OrderBy(Walk).ThenBy(w => w.x * 100 + w.y).First();
        if (e.Wire is { } now && (now == best || ways.Contains(now) && Walk(now) <= Walk(best) + 8)) return null;
        var (gx, gy) = up ? (best.ox, best.oy) : (best.x, best.y);
        bool Near(int x, int y) => Util.TileDist(x, y, gx, gy) <= RigReach && Grid.FloorAt(x) == mine && Grid.CanSee(x, y, gx, gy);
        if (Near(e.X, e.Y)) return new EnemyPlan { Rig = best };
        var cost = Grid.CostMap(e.X, e.Y, (x, y) => IsOccupiedByOther(x, y, e), out var from, e.MoveBudget * 2);
        var to = Grid.CostMap(gx, gy, null, out _, 99999, toward: true);
        var threat = known.OrderBy(p => Util.TileDist(p.X, p.Y, gx, gy)).First();
        (int x, int y) at = (-1, -1); float bs = float.NegativeInfinity; int bc = 0;
        for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++)
        {
            int c = cost[x, y]; if (c <= 0 || to[x, y] < 0 || Grid.IsFire(x, y) || Grid.FloorAt(x) != mine || (x, y) == (gx, gy)) continue;
            bool there = c <= e.MoveBudget && Near(x, y);
            float s = (there ? 100f : 0f) - to[x, y] + Grid.GetCover(x, y, threat.X, threat.Y).Level * 3f;
            if (s > bs) { bs = s; at = (x, y); bc = c; }
        }
        if (at.x < 0) return null;
        bool rig = bs > 50f;
        // too far for this turn: with somebody in his sights he shoots first
        if (!rig && SeenPlayers().Any(p => !p.Downed && CanTarget(e, p))) return null;
        return new EnemyPlan { Path = Grid.ReconstructPath(from, e.X, e.Y, at.x, at.y), MoveActions = bc <= e.MoveBudget ? 1 : 2, Rig = rig ? best : null, Hunker = !rig };
    }

    // ── ROPER ──
    /// The tiles of a floor with an opening to the outside, and which way it looks.
    IEnumerable<(int x, int y, int dx, int dy)> Openings(Mission.Site s)
    {
        foreach (var (x, y) in s.Tiles)
        {
            if (!Grid.InBounds(x, y) || !Grid.IsFloor(x, y)) continue;
            for (int i = 0; i < 4; i++)
            {
                int dx = i == 0 ? 1 : i == 1 ? -1 : 0, dy = i == 2 ? 1 : i == 3 ? -1 : 0;
                if (s.Contains(x + dx, y + dy) || Edges.BlocksSight(Grid.EdgeBetween(x, y, x + dx, y + dy)) || !Outside(s, x + dx, y + dy, dx, dy)) continue;
                yield return (x, y, dx, dy); break;
            }
        }
    }
    /// Off the edge of the building there, not in a hole of it.
    static bool Outside(Mission.Site s, int x, int y, int dx, int dy)
    {
        for (; x >= s.X && y >= s.Y && x < s.X + s.W && y < s.Y + s.H; x += dx, y += dy) if (s.Contains(x, y)) return false;
        return true;
    }
    bool RopeHolds(Unit e) => e.Cls == "ROPER" && e.Rope != null && Able(e);
    /// The ropes that hang, for the picture and the bots: who, where it comes in, and from which side.
    public IEnumerable<(Unit e, int x, int y, int dx, int dy)> Ropes()
    {
        foreach (var e in Enemies) if (RopeHolds(e)) yield return (e, e.Rope.Value.x, e.Rope.Value.y, e.Rope.Value.dx, e.Rope.Value.dy);
    }
    /// Is this rope on the squad's picture? It hangs outside the window: whoever sees the window sees it.
    public bool RopeShown(int x, int y) => !Vision.Enabled || Vision.At(x, y) == Vision.Visible;
    public bool InRopeReach(int x, int y, int rx, int ry) => Grid.FloorAt(x) == Grid.FloorAt(rx) && Grid.Near(rx, ry, x, y, RopeReach) && Grid.CanSee(rx, ry, x, y);

    static bool Takeable(Unit p) => p.Alive && !p.Downed && !p.IsVip && p.CarriedBy == null && p.Carrying == null;

    /// In by the rope that hangs, or out to a window and hang one, or null: the ordinary fight.
    EnemyPlan RopePlan(Unit e)
    {
        if (e.Rope is { } r)
        {
            if (!Able(e)) { e.Rope = null; return null; }
            bool free = !IsOccupiedByOther(r.x, r.y, e);
            return new EnemyPlan { Path = free ? new() { (r.x, r.y) } : new(), MoveActions = free ? 1 : 0, Drop = (r.x, r.y), Overwatch = true };
        }
        BodyTele("rope.turn"); if (!Able(e) || _turnCount < e.RopeNext || e.Mobility <= 0 || MainSite is not { Tower: true } house) { BodyTele("rope.no.held"); return null; }
        var floors = house.Floors.ToList(); int mine = Grid.FloorAt(e.X); if (mine >= floors.Count) return null;
        // only somebody he knows of; with nobody in mind, the place where the pod last had somebody
        var known = Players.Where(p => p.Alive && !p.Downed && !p.IsVip && (!AiFog || !_beliefs.Contains(p) || Mind(e.PodId).Seen.Values.Any(s => s.ghost == p))).ToList();
        if (known.Count == 0 && AiFog && Mind(e.PodId) is { LastKnown: { } last, Searched: <= 2 } && Players.Count > 0) { var guess = Belief(Players[0], last.x, last.y); _beliefs.Remove(guess); known.Add(guess); }
        bool sees = SeenPlayers().Any(p => !p.Downed && CanTarget(e, p));
        if (known.Count == 0) { BodyTele("rope.no.known"); return null; }
        // the window he hangs from
        var cost = Grid.CostMap(e.X, e.Y, (x, y) => IsOccupiedByOther(x, y, e), out var from, e.MoveBudget * 2);
        var perches = Openings(floors[mine]).Where(t => cost[t.x, t.y] >= 0 && !Grid.IsFire(t.x, t.y)).ToList();
        if (perches.Count == 0) { BodyTele("rope.no.perch"); return null; }
        (int x, int y, int dx, int dy) way = default, perch = default; float bs = float.NegativeInfinity;
        for (int f = Math.Max(1, mine - RopeFloors); f <= Math.Min(floors.Count - 1, mine + RopeFloors); f++)
        {
            var there = known.Where(p => Grid.FloorAt(p.X) == f).ToList(); if (there.Count == 0) continue;
            foreach (var o in Openings(floors[f]))
            {
                var by = there.Where(p => InRopeReach(p.X, p.Y, o.x, o.y)).ToList();
                if (by.Count == 0 || Grid.IsFire(o.x, o.y)) continue;
                float s = 0;
                foreach (var p in by)
                {
                    int mates = there.Count(q => q != p && Util.ChebyDist(p.X, p.Y, q.X, q.Y) <= 3);
                    s = MathF.Max(s, (InRopeReach(p.X, p.Y, o.x, o.y) ? 10f : 4f) - mates * 2f);
                }
                if (f == mine && sees && s < 8f) continue;           // in the same room he shoots, unless somebody stands alone at a window
                if (IsOccupiedByOther(o.x, o.y, e)) s -= 1f;
                s += (Util.Hash3(o.x, o.y, _turnCount) & 255) / 512f;
                if (s <= bs) continue;
                var h = perches.Where(t => Util.TileDist(Atlas.X(t.x), t.y, Atlas.X(o.x), o.y) <= RopeSwing).OrderBy(t => cost[t.x, t.y] > e.MoveBudget ? 1 : 0)
                    .ThenBy(t => there.Count(p => Grid.CanSee(p.X, p.Y, t.x, t.y))).ThenBy(t => cost[t.x, t.y]).ThenBy(t => t.x * 100 + t.y).Select(t => ((int, int, int, int)?)t).FirstOrDefault();
                if (h is { } hp) { bs = s; way = o; perch = hp; }
            }
        }
        if (float.IsNegativeInfinity(bs)) { BodyTele(known.All(p => Grid.FloorAt(p.X) == 0) ? "rope.no.ground" : known.All(p => Math.Abs(Grid.FloorAt(p.X) - mine) > RopeFloors) ? "rope.no.far" : sees ? "rope.no.fights" : "rope.no.window"); return null; }
        int c = cost[perch.x, perch.y]; bool now = c <= e.MoveBudget;
        return new EnemyPlan { Path = c == 0 ? new() : Grid.ReconstructPath(from, e.X, e.Y, perch.x, perch.y), MoveActions = c == 0 ? 0 : now ? 1 : 2, Hang = now ? way : null, Hunker = !now };
    }

    /// What the two do once they stand where they wanted to. True: the turn is spent.
    bool TowerAct(Unit e, EnemyPlan p)
    {
        if (e.ActionsLeft <= 0 || !Able(e)) { if (p.Drop != null) { e.Rope = null; e.RopeNext = _turnCount + RopeRest; } return false; }      // stopped at the sill
        if (p.Rig is { } w)
        {
            var (gx, gy) = Grid.FloorAt(w.x) == Grid.FloorAt(e.X) ? (w.x, w.y) : (w.ox, w.oy);
            if (Util.TileDist(e.X, e.Y, gx, gy) > RigReach) return false;
            if (e.Wire is { } old) _cutWires.Add((old.x, old.y));
            e.Wire = w; e.ActionsLeft = 0; BodyTele("wire.moved"); _wireMoves++;
            if (Vision.Shows(e)) { Fx.PopText(e.Pos + new Vector2(0, -30), "WIRE LIVE", Pal.Foe, 16f); Audio.Cue(Audio.GameEvent.OverwatchSet, foe: true); }
            NoteWires(); Enqueue(new WaitAnim(0.25f), Team.Enemy);
            return true;
        }
        if (p.Hang is { } h)
        {
            e.Rope = h; e.RopeHp = e.Hp; e.ActionsLeft = 0; BodyTele("rope.hung"); _ropesHung++;
            if (RopeShown(h.x, h.y))
            {
                Fx.PopText(Util.TileCenter(h.x, h.y) + new Vector2(0, -30), "ROPE", Pal.Foe, 20f); Audio.Cue(Audio.GameEvent.Reinforce, foe: true);
            }
            Enqueue(new WaitAnim(0.25f), Team.Enemy);
            return true;
        }
        if (p.Drop is { } d)
        {
            e.Rope = null; e.RopeNext = _turnCount + RopeRest;
            BodyTele("rope.in"); _ropesIn++;
            if ((e.X, e.Y) != d && !IsOccupiedByOther(d.x, d.y, e)) return false;          // he never got there
            int Mates(Unit q) => Players.Count(o => o != q && Takeable(o) && Grid.FloorAt(o.X) == Grid.FloorAt(q.X) && Util.ChebyDist(o.X, o.Y, q.X, q.Y) <= 2);
            var t = Players.Where(q => Takeable(q) && InRopeReach(q.X, q.Y, d.x, d.y)).OrderBy(q => (q.X, q.Y) == d ? 0 : 1).ThenBy(Mates).ThenBy(q => q.Hp).ThenBy(q => Players.IndexOf(q)).FirstOrDefault();
            if (e.Hp < e.RopeHp) { BodyTele("rope.shaken"); if (Vision.Shows(e)) Fx.PopText(e.Pos + new Vector2(0, -30), "LOST HIS GRIP", Pal.Suspect, 18f); return false; }      // hit since he hung it: he takes nobody
            if (t == null || Landing(d.x, d.y, out var a, out var b) == false) return false;
            e.ActionsLeft = 0; BodyTele("rope.took"); _ropesTook++;
            Enqueue(new RopeAnim(e, t, a, b), Team.Enemy);
            return true;
        }
        return false;
    }

    /// Two free tiles side by side on the floor below, as near under the window as there are.
    bool Landing(int x, int y, out (int x, int y) a, out (int x, int y) b)
    {
        a = b = (-1, -1); int f = Grid.FloorAt(x) - 1; if (f < 0) return false;
        int shift = Grid.Pages().First(p => p.floor == f).shift, cx = Atlas.X(x) + shift;
        bool Free((int x, int y) t) => Grid.InBounds(t.x, t.y) && Grid.FloorAt(t.x) == f && Grid.IsFloor(t.x, t.y) && !Grid.IsFire(t.x, t.y) && !IsOccupiedByOther(t.x, t.y, null);
        var spots = new List<(int x, int y)>();
        for (int dx = -4; dx <= 4; dx++) for (int dy = -4; dy <= 4; dy++) if (Free((cx + dx, y + dy))) spots.Add((cx + dx, y + dy));
        foreach (var t in spots.OrderBy(t => Util.TileDist(t.x, t.y, cx, y)).ThenBy(t => t.x * 100 + t.y))
            foreach (var o in spots.Where(o => o != t && Grid.Near(t.x, t.y, o.x, o.y, 1) && Grid.CanSee(t.x, t.y, o.x, o.y)).OrderBy(o => Util.TileDist(o.x, o.y, cx, y)).ThenBy(o => o.x * 100 + o.y))
            { a = t; b = o; return true; }
        return false;
    }

    // ── telling the player ──
    /// One line for the hover card: what this one does, now.
    public string BodyLine(Unit e)
    {
        if (e == null || !e.Alive) return null;
        if (e.Cls == "DOORMAN")
            return WireLive(e) ? $"his wire is live: -{WireDmg} for each soldier who passes that way between floors. Down, pinned or dazed, or {WireReach + 1} tiles away from it, it is dead"
                : e.Wire == null ? "no wire of his is live" : "his wire is dead while he is held down or away from it";
        if (e.Cls == "ROPER")
            return RopeHolds(e) ? $"comes in by the marked window next turn and takes a soldier within {RopeReach} tiles of it one floor down (-{RopeDmg}). Down, pinned or dazed he does not"
                : "hangs a rope outside a window near a soldier, and comes in there the turn after";
        return null;
    }

    // ── counting ──
    int _wireHits, _wireMoves, _ropesHung, _ropesIn, _ropesTook;
    static void BodyTele(string what) { if (AiTele.On) AiTele.Add("body." + what); }
    /// Added to the ANSTELE line of a mission.
    string BodyLineOfMission()
    {
        Unit At(string cls) => Enemies.Find(e => e.Cls == cls);
        string One(Unit e) => e == null ? "-" : !e.Alive ? "dead" : e.Active ? "awake" : "asleep";
        return $" door {One(At("DOORMAN"))} hits {_wireHits} moved {_wireMoves} rope {One(At("ROPER"))} hung {_ropesHung} in {_ropesIn} took {_ropesTook}";
    }
    void ResetTowerBodies() { _cutWires.Clear(); _ropeCases.Clear(); _wiresKnown.Clear(); _metWire = _metRope = false; _wireHits = _wireMoves = _ropesHung = _ropesIn = _ropesTook = 0; _wireCost = _roundCost = null; _wireFrom = null; }
}

/// Down the rope, both of them.
public class RopeAnim : Anim
{
    readonly Unit _e, _t; readonly (int x, int y) _a, _b; Vector2 _e0, _t0; float _s; const float Dur = 0.34f;
    public RopeAnim(Unit e, Unit t, (int x, int y) a, (int x, int y) b) { _e = e; _t = t; _a = a; _b = b; }
    public override void OnStart(Game g)
    {
        _e0 = _e.Pos; _t0 = _t.Pos;
        if (!_e.Alive || !_t.Alive) return;
        _t.OnOverwatch = false; _t.Hunkered = false; _t.FlinchAnim = MathF.Max(_t.FlinchAnim, 0.8f);
        _e.DrawFloor = _t.DrawFloor = Atlas.Floor(_t.X);
        Audio.Play("hunker"); g.Fx.AddShake(4f);
        g.Fx.PopText(_t.Pos + new Vector2(0, -34), "TAKEN DOWN", Pal.Foe, 22f, outcome: true);
    }
    public override bool Update(Game g, float dt)
    {
        if (!_e.Alive || !_t.Alive) return true;
        _s += dt; float k = Util.Clamp(_s / Dur, 0f, 1f), q = Util.EaseInOutQuad(k);
        _t.Pos = Vector2.Lerp(_t0, Util.TileCenter(_a.x, _a.y), q); _e.Pos = Vector2.Lerp(_e0, Util.TileCenter(_b.x, _b.y), q);
        if (k < 1f) return false;
        (_t.X, _t.Y) = _a; (_e.X, _e.Y) = _b; _t.SyncPos(); _e.SyncPos();
        g.Landed(_t, _e);
        return true;
    }
}
public partial class Game
{
    public void Landed(Unit t, Unit e)
    {
        if (t.Hp > 1) EnvDamage(t, Math.Min(RopeDmg, t.Hp - 1), "FALL", Pal.RGBA(255, 210, 150));
        t.AddStatus(StatusKind.Disoriented, FlashAnim.DisorientTurns);
        OnUnitEnteredTile(t); if (e.Alive) OnUnitEnteredTile(e);
        // and his gun on the one he took, down there
        if (Able(e) && t.Alive && !t.Downed && e.Ammo > 0 && CanTarget(e, t)) { e.Ammo--; Enqueue(new ShotAnim(e, t, Combat.Resolve(Grid, e, t)), Team.Enemy); BodyTele("rope.shot"); }
    }
}
