using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Sightline;

// A BODY FOR FLOORS, in play (docs/TOWER.md §9): PORTER the DOORMAN keeps a live wire on one way between two floors. What the player is shown of it is
// at the end of this file and in src/View3D.TowerBodies.cs; what the bots make of it is in src/Game.BotTower.cs.
public partial class Game
{
    public const int WireDmg = 3;
    /// How far from the end of his way the doorman may stand.
    public const int WireReach = 5;
    /// From how near the end he can rig it.
    const int RigReach = 2;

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
        bool news = false;
        foreach (var w in TowerWays)
        {
            if (Vision.Enabled && Vision.At(w.x, w.y) != Vision.Visible && Vision.At(w.ox, w.oy) != Vision.Visible) continue;
            news |= WireOn(w.x, w.y, w.ox, w.oy) != null ? _wiresKnown.Add(w) : _wiresKnown.Remove(w);
        }
        _wireNews |= news && FogOfMove;
    }
    /// The squad has watched the doorman die: his wires are dead with him, whichever floor their ends are on.
    void WiresFall(Unit e) { if (e.Cls == "DOORMAN" && _wiresKnown.RemoveWhere(w => WireOn(w.x, w.y, w.ox, w.oy) == null) > 0) _wireNews |= FogOfMove; }
    /// The move range on show is out of date. NoteWires is called while a frame is drawn, and the range must not change under
    /// a path that is being drawn: the next update makes it afresh (UpdateHoverAndAim).
    bool _wireNews;
    void WireNews() { if (!_wireNews) return; _wireNews = false; RecomputeMoveCost(); }
    bool _metWire;
    /// The first wire of a mission is named, with what to do about it. True when the banner was taken.
    bool MeetWire()
    {
        if (!Atlas.Tall) return false;
        if (!_metWire && _wiresKnown.Count > 0)
        {
            _metWire = true; bool old = _oldNews; _oldNews |= MarchWire; ShowBanner("LIVE WIRE", true, Audio.CueFor(Audio.GameEvent.Contact)); _oldNews = old;
            BannerSub = $"-{WireDmg} for the first soldier who passes, then it is burnt out";
            return true;
        }
        return false;
    }
    public IReadOnlyCollection<(int x, int y, int ox, int oy)> WiresKnown => _wiresKnown;
    /// Harness only: `e` is a doorman whose wire lies on the last way up.
    internal (int x, int y, int ox, int oy) DebugWire(Unit e) { int fl = Atlas.Top - 2; var w = TowerWays.First(w => Grid.FloorAt(w.ox) == fl); (e.Cls, e.Wire, e.Alert) = ("DOORMAN", w, AlertLevel.Alert); return w; }

    /// A soldier has stepped from one floor to the next. Called once the step is made, before anything else happens to it.
    public void CrossWire(Unit u, int fromX, int fromY)
    {
        if (u.Team != Team.Player || !Atlas.Tall || !u.Alive || u.Downed || u.IsVip || Atlas.Floor(fromX) == Atlas.Floor(u.X)) return;
        BodyTele("cross");
        if (WireOn(fromX, fromY, u.X, u.Y) is not { } by) return;
        BodyTele("wire.hit"); _wireHits++;
        Audio.Play("crit", panX: Util.Clamp(u.Pos.X / Cfg.ScreenW, 0f, 1f));
        Fx.Impact(u.Pos, Pal.Foe, 22f, 0.9f, 0.18f);
        Stats.Log(_turnCount, (int)Team.Player, $"{u.Name} through a live wire", u.Hp > 1 ? $"HIT {Math.Min(WireDmg, u.Hp - 1)}" : "");
        if (u.Hp > 1) EnvDamage(u, Math.Min(WireDmg, u.Hp - 1), "LIVE WIRE", Pal.Foe);
        // it burns out on him: whoever comes after walks free, and that way is given up
        _cutWires.Add((by.Wire.Value.x, by.Wire.Value.y)); by.Wire = null; if (_wiresKnown.RemoveWhere(w => OnWay(w, fromX, fromY, u.X, u.Y)) > 0) _wireNews |= FogOfMove;
        Fx.PopText(u.Pos + new Vector2(0, -52), "BURNT OUT", Pal.TxtDim, 16f);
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
    List<(int x, int y)> WayTo(int x, int y) => Grid.ReconstructPath(ThroughWire(x, y) ? _wireFrom : GoesRound(x, y) ? _coolFrom : _cameFrom, Selected.X, Selected.Y, x, y);

    /// SIGHTLINE_COOLWAY=0: a walk takes the shortest way, through a fire or a vent, where another one costs as many actions.
    public static bool CoolWay = true;
    int[,] _coolCost; (int, int)[,] _coolFrom;
    bool Hot(int x, int y) => Vision.At(x, y) != Vision.Unseen && (Grid.IsFire(x, y) || Grid.IsVent(x, y));
    /// The ways round what burns, for the soldier in hand: reckoned only where the shortest one leads through it. Who bleeds pays for every tile and goes the shortest.
    bool GoesRound(int x, int y)
    {
        if (!CoolWay || AutoPlay || NoPersist && !_coolTest || AnyWire || _walking || MoveCost == null || Selected.HasStatus(StatusKind.Bleed) || MoveCost[x, y] <= 0 || Hot(x, y)) return false;
        if (!Grid.ReconstructPath(_cameFrom, Selected.X, Selected.Y, x, y).Any(t => Hot(t.x, t.y))) return false;
        _coolCost = Grid.CostMap(Selected.X, Selected.Y, (a, b) => KnownOccupied(a, b, Selected) || Hot(a, b), out _coolFrom, Selected.MoveBudget * 2, CanTraverse(Selected));
        return _coolCost[x, y] > 0 && (_coolCost[x, y] <= Selected.MoveBudget) == (MoveCost[x, y] <= Selected.MoveBudget);
    }
    bool _coolTest;          // the self-test, which has no profile either

    /// The doorman's pod has somebody in sight: he is a gun like the others, and the wire can wait.
    public bool PorterFights(Unit e) => Storeys.PorterShoots && AiFog && Mind(e.PodId).InSight.Any(p => p.Alive && !p.Downed);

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
        if (e.Wire is { } now && (now == best || ways.Contains(now) && Walk(now) <= Walk(best) + 8)) return WatchTheOther(e, up);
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

    /// His wire holds one way, his gun the others: a place by the wire from which he sees where they arrive, and the watch there.
    /// Null when he has somebody to shoot at, or there is no such place in one move.
    EnemyPlan WatchTheOther(Unit e, bool up)
    {
        if (!WireLive(e) || e.Ammo <= 0 || SeenPlayers().Any(p => !p.Downed && CanTarget(e, p))) return null;
        var w = e.Wire.Value; int mine = Grid.FloorAt(e.X); var end = Grid.FloorAt(w.x) == mine ? (w.x, w.y) : (w.ox, w.oy);
        var ends = TowerWays.Where(o => o != w && Grid.FloorAt(up ? o.ox : o.x) == mine).Select(o => up ? (x: o.ox, y: o.oy) : (x: o.x, y: o.y)).ToList();
        var cost = Grid.CostMap(e.X, e.Y, (x, y) => IsOccupiedByOther(x, y, e), out var from, e.MoveBudget);
        (int x, int y) at = (-1, -1); float bs = 0;
        for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++)
        {
            if (cost[x, y] < 0 || Grid.FloorAt(x) != mine || Grid.IsFire(x, y) || Util.TileDist(x, y, end.Item1, end.Item2) > WireReach || TowerWays.Any(o => (o.x, o.y) == (x, y) || (o.ox, o.oy) == (x, y))) continue;
            float s = 0;
            foreach (var o in ends) if (Util.TileDist(x, y, o.x, o.y) <= e.Weapon.MaxRange && Grid.CanSee(x, y, o.x, o.y)) s += 10 + Grid.GetCover(x, y, o.x, o.y).Level * 3 - Util.TileDist(x, y, o.x, o.y) * 0.2f;
            if (s > 0) s -= cost[x, y] * 0.05f;
            if (s > bs) { bs = s; at = (x, y); }
        }
        if (at.x < 0) return null;
        BodyTele("watch.other"); _otherWatched++;
        return new EnemyPlan { Path = at == (e.X, e.Y) ? new() : Grid.ReconstructPath(from, e.X, e.Y, at.x, at.y), MoveActions = at == (e.X, e.Y) ? 0 : 1, Overwatch = true };
    }

    /// What he does once he stands where he wanted to. True: the turn is spent.
    bool TowerAct(Unit e, EnemyPlan p)
    {
        if (e.ActionsLeft <= 0 || !Able(e)) return false;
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
        return false;
    }

    // ── telling the player ──
    /// One line for the hover card: what this one does, now.
    public string BodyLine(Unit e)
    {
        if (e == null || !e.Alive) return null;
        if (Bosses.Line(e, BossOpens, MidWarded(e)) is { } boss) return StandLine(e) + GuardLine(e) + WardLine(e) + (WardMark(e) != null && NextAnswer is { Length: > 0 } next ? next.TrimStart() + " " : "") + boss;
        if (e.Cls == "DOORMAN")
            return WireLive(e) ? $"WIRE LIVE, as long as he stands within {WireReach} tiles of it. With nobody in sight he watches the other way"
                : e.Wire == null ? "NO WIRE is live now" : "WIRE DEAD while he is held down or too far from it";
        return null;
    }

    // ── counting ──
    int _wireHits, _wireMoves, _otherWatched;
    static void BodyTele(string what) { if (AiTele.On) AiTele.Add("body." + what); }
    /// Added to the ANSTELE line of a mission.
    string BodyLineOfMission()
    {
        Unit At(string cls) => Enemies.Find(e => e.Cls == cls);
        string One(Unit e) => e == null ? "-" : !e.Alive ? "dead" : e.Active ? "awake" : "asleep";
        return $" door {One(At("DOORMAN"))} hits {_wireHits} moved {_wireMoves} other {_otherWatched} {_wireCase} hp1 {SquadHp()}";
    }
    void ResetTowerBodies() { _cutWires.Clear(); _wireCase = "case -"; _wiresKnown.Clear(); _metWire = _wireNews = false; _wireHits = _wireMoves = _otherWatched = 0; _wireCost = _roundCost = null; _wireFrom = null; }
}
