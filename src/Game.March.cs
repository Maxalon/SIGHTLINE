using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

public partial class Grid
{
    /// Set on `AsKnown` boards only: tiles nobody has scanned. Their height is anybody's guess, so there may be a way up.
    public bool[,] Unsure;

    /// The board as the squad knows it: what nobody has scanned is flat, open floor, and an unseen wall is no wall. A route planned on
    /// it can be wrong, and then the player learns it from the scan like everything else. A tower shows its outline and its `ways` up.
    public Grid AsKnown(HashSet<(int x, int y)> ways)
    {
        if (!Vision.Enabled) return this;
        var g = (Grid)MemberwiseClone();
        g.Tiles = (TileType[,])Tiles.Clone(); g.Height = (int[,])Height.Clone(); g.Barrel = (bool[,])Barrel.Clone(); g.Ground = (GroundKind[,])Ground.Clone();
        g.Fire = (int[,])Fire.Clone(); g.Smoke = (int[,])Smoke.Clone(); g.EdgeV = (EdgeKind[,])EdgeV.Clone(); g.EdgeH = (EdgeKind[,])EdgeH.Clone(); g.Ways = (WayUp[,])Ways.Clone(); g.Unsure = new bool[AW, H];
        for (int x = 0; x < AW; x++) for (int y = 0; y < H; y++)
        {
            if (Vision.At(x, y) != Vision.Unseen || ways.Contains((x, y))) continue;
            g.Tiles[x, y] = TileType.Floor; g.Height[x, y] = 0; g.Barrel[x, y] = false; g.Ground[x, y] = GroundKind.None; g.Fire[x, y] = g.Smoke[x, y] = 0;
            g.Ways[x, y] = WayUp.None; g.Unsure[x, y] = true;
        }
        for (int x = 0; x <= AW; x++) for (int y = 0; y < H; y++) if (Vision.FaceVAt(x, y, 0) == Vision.Unseen && Vision.FaceVAt(x, y, 1) == Vision.Unseen) g.EdgeV[x, y] = EdgeKind.None;
        for (int x = 0; x < AW; x++) for (int y = 0; y <= H; y++) if (Vision.FaceHAt(x, y, 0) == Vision.Unseen && Vision.FaceHAt(x, y, 1) == Vision.Unseen) g.EdgeH[x, y] = EdgeKind.None;
        return g;
    }
}

/// ════════════════════ THE MARCH ════════════════════
/// An order that goes on over turns (docs/TOWER.md section 18). A click beyond this turn's reach sends one soldier there; with WHOLE SQUAD
/// picked, a click sends everybody. They walk what this turn allows, and END TURN then reads MARCH ON: it walks the next stretch and ends
/// the turn, unless something has happened.
///
/// It is nothing but clicks saved. Every stretch is one IssueMove of one action, so it costs what walking by hand costs, and it is planned
/// on `Grid.AsKnown` and on hostiles the picture shows. `News` is the list of what stops it; all of it is on the player's screen already.
/// Bots never march. Orders are not saved: after loading a mission there are none.
public partial class Game
{
    public sealed class MarchOrder
    {
        public (int x, int y) Goal, Slot;                   // what was clicked, and this soldier's own tile there
        public (int x, int y, int ox, int oy)? Via;         // CLIMB: this way up and no other
        public bool Squad;
        public int Acts;                                    // actions left after its last stretch
        public int Left; public (int x, int y) LeftTo = (-1, -1);   // the way it still had to go after that, and to where
        public bool Moved;
    }
    public sealed class MarchLeg
    {
        public Unit U; public (int x, int y) Slot;
        public List<(int x, int y)> Path = new(); public List<int> Cum = new();     // the way, and what it has cost at each tile
        public List<int> Ends = new();                                              // where in it each turn ends; the last is the slot
        public int Cost => Cum.Count == 0 ? 0 : Cum[^1];
    }
    public sealed class MarchPlan
    {
        public List<MarchLeg> Legs = new(); public bool Squad; public string No; public int ClimbTo = -1;
        public int Turns => Legs.Count == 0 ? 0 : Legs.Max(l => l.Ends.Count);
    }

    readonly Dictionary<Unit, MarchOrder> _orders = new();
    bool _walking, _ending;                                 // stretches are being walked now; END TURN asked for them
    double _walkSince, _walkEnd = -9; int _walkedTurn = -1, _tickTurn = -1;
    public bool SquadPicked;               // the next click on the board is an order to everybody
    string _marchNote; int _noteTurn = -1, _noteActs; bool _noteBad;
    MarchPlan _plan, _standing; (int, int, int, long) _planKey; long _standKey;

    void ResetMarch() { _orders.Clear(); _walking = _ending = SquadPicked = false; _walkedTurn = _tickTurn = _noteTurn = -1; _walkEnd = _armedAt = -9; _aside = null; _asideOrder = null; _marchNote = null; _noteFoe = _noteBy = null; _plan = _standing = null; _planKey = default; _standKey = 0; _mkFoes.Clear(); _mkHp.Clear(); _mkHeard.Clear(); _mkNear.Clear(); _sides.Clear(); _oldNews = false; _glimpse = null; }

    public bool MarchOpen => !AutoPlay && Mode != GameMode.Training && Phase == Phase.PlayerTurn;
    public bool OnMarch(Unit u) => _orders.ContainsKey(u);
    public bool Walking => _walking;
    /// END TURN would walk the next stretch first.
    public bool MarchWaits => !_walking && (AsideWaits || _walkedTurn != _turnCount && _orders.Any(o => o.Key.CanAct && (o.Key.X, o.Key.Y) != o.Value.Slot));

    /// Whom the march has let go because something is in reach of them; the others go on. Past a pickup MARCH ON takes them along again
    /// (`_asideOrder` is what they were doing), at a task of the mission they are the player's.
    Unit _aside; MarchOrder _asideOrder; int _asideActs; double _armedAt = -9;
    bool AsideWaits => _asideOrder != null && _aside is { CanAct: true } u && u.ActionsLeft == _asideOrder.Acts;
    public string MarchNote => _marchNote == null || _noteTurn != _turnCount ? null
        : _noteBad && EndTurnArmed ? $"{NoteNow}.  {Idle} CAN STILL ACT: ONE MORE PRESS ENDS THE TURN" : NoteNow;
    /// The walk goes on to its end, so whoever was seen halfway may be out of sight again when it stops: IN SIGHT would then stand beside 0 CONTACTS.
    string NoteNow => _glimpse != null && _anims.Count == 0 && !AwakeInSight && _noteFoe is { } e && !Spotted(e) ? _glimpse : _marchNote;
    string _glimpse;
    int Idle => AlivePlayers().Count(p => p.CanAct && !OnMarch(p));
    public bool MarchNoteBad => _noteBad;
    Unit _noteFoe, _noteBy;
    /// The hostile it stopped for: an arrow at the edge points at them (`DrawBeacons`), and auto-cam shows them, until something
    /// is done or somebody else is chosen.
    public Unit MarchFoe => MarchNote != null && _noteBad && _orders.Count == 0 && Selected == _noteBy && _noteFoe is { Alive: true } e && Vision.Shows(e) ? e : null;
    void Note(string s, bool bad) { _marchNote = s; _glimpse = null; _noteBad = bad; _noteActs = -1; _noteTurn = Phase == Phase.EnemyTurn ? _turnCount + 1 : _turnCount; }

    // ══════════════════ what is known ══════════════════
    /// Every way up of a tower carries its arrow from the first turn, scanned or not.
    Grid Known()
    {
        var ways = new HashSet<(int x, int y)>();
        if (Atlas.Tall) foreach (var main in Sites) foreach (var s in main.Floors)
        {
            if (s.Upper == null) continue;
            ways.Add(s.Foot); ways.Add(s.Low); ways.Add(s.High); foreach (var l in s.Ladders) ways.Add((l.x, l.y));
        }
        return Grid.AsKnown(ways);
    }
    bool Spotted(Unit e) => e.Alive && (Vision.Enabled ? Vision.Shows(e) : SquadSeesTile(e.X, e.Y));
    /// Somebody awake is in sight: every step is a decision, and nobody marches.
    bool AwakeInSight => Enemies.Any(e => e.Active && Spotted(e));

    const byte Fire = 1, Vent = 2, Shells = 3, Lane = 4, Sleeper = 5;
    static string DangerName(int d) => d switch { Fire => "FIRE", Vent => "A HOT VENT", Shells => "ARTILLERY", Lane => "A WATCHED LANE", _ => "TOO NEAR A HOSTILE" };
    /// Known danger, tile by tile: a march goes round it or does not go.
    byte[,] Dangers(Grid k)
    {
        var d = new byte[k.AW, k.H];
        for (int x = 0; x < k.AW; x++) for (int y = 0; y < k.H; y++) d[x, y] = k.IsFire(x, y) ? Fire : k.IsVent(x, y) ? Vent : (byte)0;
        void Near(int ex, int ey)
        {
            int r = AlertRange + 1;
            for (int x = ex - r; x <= ex + r; x++) for (int y = ey - r; y <= ey + r; y++)
                if (k.InBounds(x, y) && k.FloorAt(x) == k.FloorAt(ex) && d[x, y] == 0 && Util.TileDist(x, y, ex, ey) <= r && k.HasLineOfSight(ex, ey, x, y)) d[x, y] = Sleeper;
        }
        foreach (var e in Enemies)
        {
            if (!e.Alive) continue;
            if (e.HasSiege && e.ChargeTurns > 0)            // drawn on the board whoever sees the gun (Renderer.DrawSiegeZones)
                for (int x = e.ChargeX - SiegeRadius; x <= e.ChargeX + SiegeRadius; x++) for (int y = e.ChargeY - SiegeRadius; y <= e.ChargeY + SiegeRadius; y++) if (k.InBounds(x, y)) d[x, y] = Shells;
            if (!Spotted(e)) continue;
            if (!e.Active) Near(e.X, e.Y);
            else if (e.OnOverwatch && e.Ammo > 0) for (int x = 0; x < k.AW; x++) for (int y = 0; y < k.H; y++) if (k.InBounds(x, y) && WatchCovers(e, x, y)) d[x, y] = Lane;
        }
        foreach (var (x, y) in View3D.LastSeen()) Near(x, y);
        return d;
    }

    /// Who stands there for good, as far as the picture says. Those who march make room.
    bool Standing(int x, int y, HashSet<Unit> moving)
    {
        foreach (var p in Players) if (p.Alive && p.CarriedBy == null && p.X == x && p.Y == y && !moving.Contains(p)) return true;
        foreach (var e in Enemies) if (e.Alive && e.X == x && e.Y == y && Vision.Shows(e)) return true;
        return false;
    }

    /// The way up whose foot is on this tile, and where it arrives. The foot is what carries the arrow and the number of the next floor.
    public (int x, int y, int ox, int oy)? WayUpAt(int x, int y)
    {
        if (Grid.Slab == null || !Atlas.Tall && Vision.At(x, y) == Vision.Unseen) return null;
        foreach (var main in Sites) foreach (var s in main.Floors)
        {
            if (s.Upper == null) continue;
            var o = (x, y) == s.Low ? s.High : s.Ladders.Any(l => (l.x, l.y) == (x, y)) ? (x, y) : (x: -1, y: -1);
            if (o.x >= 0) foreach (var d in s.Upper.Doors) if ((d.ox, d.oy) == o) return d;
        }
        return null;
    }

    // ══════════════════ the route ══════════════════
    /// A ladder up the front is in everybody's view; the stair is worth three tiles.
    const int LadderShy = 6;
    /// A way this much longer (twelve tiles, about a turn) is another way: the player is asked, not taken along it.
    const int Detour = 24;
    static bool IsLadder(Grid k, int ax, int ay, int bx, int by) => (k.FloorAt(ax) < k.FloorAt(bx) ? k.WayAt(ax, ay) : k.WayAt(bx, by)) >= WayUp.LadderE;

    MarchLeg Leg(Unit u, (int x, int y) slot, (int x, int y, int ox, int oy)? via, Grid k, byte[,] danger, HashSet<Unit> moving)
    {
        var leg = new MarchLeg { U = u, Slot = slot };
        if ((u.X, u.Y) == slot) return leg;
        int Toll(int ax, int ay, int bx, int by)
        {
            if (WireShown(ax, ay, bx, by)) return -1;
            if (via is { } v && Math.Min(k.FloorAt(ax), k.FloorAt(bx)) == k.FloorAt(v.ox) && !OnWay(v, ax, ay, bx, by)) return -1;
            return IsLadder(k, ax, ay, bx, by) ? LadderShy : 0;
        }
        var cost = k.CostMap(u.X, u.Y, (x, y) => danger != null && danger[x, y] != 0 || Standing(x, y, moving), out var from, 99999, CanTraverse(u), toll: Toll);
        if (cost[slot.x, slot.y] <= 0) return null;
        leg.Path = k.ReconstructPath(from, u.X, u.Y, slot.x, slot.y);
        int shy = 0; var at = (x: u.X, y: u.Y);
        foreach (var t in leg.Path) { if (k.FloorAt(at.x) != k.FloorAt(t.x) && IsLadder(k, at.x, at.y, t.x, t.y)) shy += LadderShy; leg.Cum.Add(cost[t.x, t.y] - shy); at = t; }
        return leg;
    }

    /// Every tile that has to be free for this walk: a diagonal step needs the two beside it as well (`Grid.CostMap`). What stops a leg
    /// is on one of these, not always on the path.
    static IEnumerable<(int x, int y)> Crossed(MarchLeg l)
    {
        var at = (x: l.U.X, y: l.U.Y);
        foreach (var t in l.Path)
        {
            if (t.x != at.x && t.y != at.y) { yield return (t.x, at.y); yield return (at.x, t.y); }
            yield return t; at = t;
        }
    }

    /// A tile nobody should stop on while others still have to pass: a way between floors, a doorway, a passage one tile wide.
    bool Neck(Grid k, int x, int y)
    {
        if (k.WayAt(x, y) != WayUp.None) return true;
        foreach (var main in Sites) foreach (var s in main.Floors) foreach (var d in s.Doors) if ((d.x, d.y) == (x, y) || (d.ox, d.oy) == (x, y)) return true;
        bool Open(int dx, int dy) => k.IsFloor(x + dx, y + dy) && !k.EdgeStopsMove(x, y, x + dx, y + dy);
        bool n = Open(0, -1), s2 = Open(0, 1), e = Open(1, 0), w = Open(-1, 0);
        return n && s2 && !e && !w || e && w && !n && !s2;
    }

    /// The last tile of one action from path index `i` on (-1 = where it stands): as far as the budget goes, but a squad does not
    /// stop in a neck if that costs three tiles at most.
    int StopAt(Grid k, MarchLeg l, int i, int budget, bool squad, Func<int, bool> may = null)
    {
        int spent = i < 0 ? 0 : l.Cum[i], far = i, best = i;
        for (int j = i + 1; j < l.Path.Count; j++)
        {
            if (l.Cum[j] - spent > budget) break;
            if (may != null && !may(j)) continue;
            far = j; if (j == l.Path.Count - 1 || !squad || !Neck(k, l.Path[j].x, l.Path[j].y)) best = j;
        }
        return far > i && (best == i || l.Cum[far] - l.Cum[best] > 6) ? far : best;
    }

    /// SIGHTLINE_MARCHFLOW=0: at a stair the squad keeps together action by action, as it does in the open. Those who were up then stood
    /// still where the others had to come through, and a climb of one turn took two to four.
    public static bool MarchFlow = true;
    /// Does this walk take a way between two levels before the turn is over?
    static bool ClimbsNow(Grid k, MarchLeg l)
    {
        for (int i = 0; i < l.Path.Count && l.Cum[i] <= l.U.MoveBudget * l.U.ActionsLeft; i++) if (k.WayAt(l.Path[i].x, l.Path[i].y) != WayUp.None) return true;
        return false;
    }

    /// SIGHTLINE_MARCHPOINT=0: whoever stands nearest walks in front, also into ground nobody has scanned, and that was often the sharpshooter.
    public static bool MarchPoint = true;
    /// Who walks in front there: those made for close range, as long as they are fit for it. The rest stay a step behind them.
    static bool Pointman(Unit u) => u.Cls is "ASSAULT" or "RANGER" && !Unarmed(u) && u.Wound == 0 && u.Hp * 2 > u.MaxHp;
    /// Does this walk come upon ground nobody has scanned, this turn or the next?
    static bool IntoTheDark(MarchLeg l)
    {
        for (int i = 0; i < l.Path.Count && l.Cum[i] <= l.U.MoveBudget * (l.U.ActionsLeft + 2); i++) if (Vision.At(l.Path[i].x, l.Path[i].y) == Vision.Unseen) return true;
        return false;
    }

    void MarkTurns(Grid k, MarchLeg l, bool squad)
    {
        l.Ends.Clear(); int at = -1, acts = l.U.ActionsLeft;
        for (int guard = 0; at < l.Path.Count - 1 && guard < 60; guard++)
        {
            for (; acts > 0 && at < l.Path.Count - 1; acts--) at = Math.Max(at, StopAt(k, l, at, l.U.MoveBudget, squad));
            l.Ends.Add(at); acts = 2;
        }
    }

    /// Where `n` soldiers end up when a tile is named: that tile and good ones by it, on its floor, cover first and no doorways.
    List<(int x, int y)> Places(Grid k, (int x, int y) goal, int n, bool climb, byte[,] danger, HashSet<Unit> moving, Func<int, int, float> own = null)
    {
        var near = k.CostMap(goal.x, goal.y, (x, y) => danger[x, y] != 0, out _, 20, toll: (_, _, _, _) => -1); bool zone = EvacZone.Contains(goal);
        var l = new List<((int x, int y) t, float v)>();
        for (int x = 0; x < k.AW; x++) for (int y = 0; y < k.H; y++)
        {
            if (near[x, y] < 0 || !k.IsFloor(x, y) || danger[x, y] != 0 || Standing(x, y, moving)) continue;
            bool it = (x, y) == goal && !climb;
            if (!it && Neck(k, x, y)) continue;
            float v = near[x, y] - (it ? 100f : 0f) + (zone && !EvacZone.Contains((x, y)) ? 40f : 0f) + (own?.Invoke(x, y) ?? 0f);
            for (int i = 0; i < 4 && !it; i++)
            {
                int nx = x + (i == 0 ? 1 : i == 1 ? -1 : 0), ny = y + (i == 2 ? 1 : i == 3 ? -1 : 0), c = Edges.CoverLevel(k.EdgeBetween(x, y, nx, ny));
                if (k.InBounds(nx, ny)) c = k.SideCover(x, y, nx, ny, c);
                v -= c * 0.8f;
            }
            l.Add(((x, y), v));
        }
        return l.OrderBy(t => t.v).Take(n).Select(t => t.t).OrderByDescending(t => near[t.x, t.y]).ToList();
    }

    /// The captive, and whoever has a body on the shoulder: they walk behind the guns.
    static bool Unarmed(Unit u) => u.IsVip || u.Carrying != null;

    /// Who goes, by which way, and how long it takes. `No` says why nobody does.
    MarchPlan PlanMarch(List<Unit> who, (int x, int y) goal, (int x, int y, int ox, int oy)? via, bool squad)
    {
        var p = new MarchPlan { Squad = squad, ClimbTo = via != null ? Grid.FloorAt(goal.x) : -1 };
        MarchPlan No(string s) { p.Legs.Clear(); p.No = s; return p; }
        if (AwakeInSight) return No("HOSTILE IN SIGHT");
        if (squad && Players.Find(q => q.Alive && q.Downed && q.CarriedBy == null) is { } hurt) return No($"{hurt.Name} IS DOWN AND NOBODY CARRIES THEM");
        if (who.Find(u => u.HasStatus(StatusKind.Bleed)) is { } b) return No($"{b.Name} BLEEDS WITH EVERY STEP");
        var k = Known(); var danger = Dangers(k); var moving = new HashSet<Unit>(who); moving.UnionWith(_orders.Keys);
        if (danger[goal.x, goal.y] is > 0 and var bad) return No(DangerName(bad));
        var to = k.CostMap(goal.x, goal.y, null, out _, 99999, toward: true);
        Func<int, int, float> own = null;
        if (!squad && via != null) { var u = who[0]; var mine = k.CostMap(u.X, u.Y, (x, y) => danger[x, y] != 0 || Standing(x, y, moving), out _, 99999, CanTraverse(u)); own = (x, y) => mine[x, y] < 0 ? 500f : (mine[x, y] + u.MoveBudget - 1) / u.MoveBudget * 50f; }
        var spots = Places(k, goal, who.Count, via != null, danger, moving, own);
        Unit Blocker(MarchLeg l) { var on = Crossed(l).ToHashSet(); return Players.FirstOrDefault(q => q != l.U && !moving.Contains(q) && q.Alive && q.CarriedBy == null && on.Contains((q.X, q.Y))); }
        if (spots.Count < who.Count) return No("NO ROOM THERE");
        int Far(Unit u) => to[u.X, u.Y] < 0 ? 99999 : to[u.X, u.Y];
        foreach (var (u, slot) in who.OrderBy(u => Unarmed(u) ? 1 : 0).ThenBy(u => MarchPoint && squad && via == null && Grid.FloorAt(u.X) == Grid.FloorAt(goal.x) && Vision.At(goal.x, goal.y) == Vision.Unseen && !Pointman(u) ? 1 : 0).ThenBy(Far).Zip(spots))        // the first to arrive goes furthest in
        {
            var l = Leg(u, slot, via, k, danger, moving);
            if (l == null)
            {
                if (Leg(u, slot, via, k, null, moving) is { } open) return No(DangerName(Crossed(open).Select(t => danger[t.x, t.y]).First(d => d != 0)) + " ON THE WAY");
                var all = new HashSet<Unit>(Players);
                if (Leg(u, slot, via, k, danger, all) is { } but) return No($"{Blocker(but).Name} IS IN THE WAY");
                return No(_wiresKnown.Count > 0 ? "NO WAY BUT A LIVE WIRE" : !Atlas.Tall && k.FloorAt(goal.x) > k.FloorAt(u.X) ? "NO WAY UP SCANNED YET" : "NO DOOR OR CLIMB LEADS THERE");
            }
            // one of ours stands in a narrow place: say so instead of offering the way round the whole board
            var past = new HashSet<Unit>(Players);
            if (l.Path.Count > 0 && Leg(u, slot, via, k, danger, past) is { Path.Count: > 0 } near && l.Cost > near.Cost + Detour
                && Blocker(near) is { } blocks) return No($"{blocks.Name} IS IN THE WAY");
            MarkTurns(k, l, squad); p.Legs.Add(l);
        }
        return p;
    }

    // ══════════════════ giving it ══════════════════
    List<Unit> MarchSquad => Players.Where(p => p.Alive && !p.Downed && p.CarriedBy == null && !(p == Vip && CaptiveLocked) && p.Mobility > 0).ToList();

    /// The chip under the roster, or [I]: the next click is for everybody. Again, or a soldier, or Esc: for one again.
    public void PickSquad()
    {
        if (!MarchOpen || _walking) return;
        ClearModes();
        if (SquadPicked) { SquadPicked = false; return; }
        if (AwakeInSight) { Note("ONE BY ONE: HOSTILE IN SIGHT", true); return; }
        SquadPicked = true; EndTurnArmed = false; Audio.Play("select");
    }

    /// The order a click on this tile would give, or null when it is an ordinary click.
    MarchPlan OrderFor(int x, int y, out (int x, int y) goal, out (int x, int y, int ox, int oy)? via)
    {
        goal = (x, y); via = null;
        if (!MarchOpen || _walking || AimMode || Arming != null || !Grid.InBounds(x, y) || SeenUnitAt(x, y) is { } on && !(SquadPicked && on.Team == Team.Player)) return null;
        var u = Selected; if (!SquadPicked && (u == null || u.Downed)) return null;
        bool quiet = !AwakeInSight;
        var who = SquadPicked ? MarchSquad : new() { u };
        // an arrow means "climb it"; whoever is up there already makes room, and nobody comes down for it
        if (quiet && WayUpAt(x, y) is { } w && who.Any(p => Grid.FloorAt(p.X) <= Grid.FloorAt(w.ox))) { via = w; goal = (w.x, w.y); who = who.Where(p => Grid.FloorAt(p.X) <= Grid.FloorAt(w.x)).ToList(); }
        if (via == null && Vision.At(x, y) != Vision.Unseen && !Grid.IsFloor(x, y)) return SquadPicked ? new MarchPlan { Squad = true, No = "NOBODY CAN STAND THERE" } : null;
        if (SquadPicked) return PlanMarch(who, goal, via, true);
        if (via == null)
        {
            if (!quiet || (x, y) == (u.X, u.Y)) return null;
            if (u.CanAct && MoveCost != null && MoveCost[x, y] is >= 0 and var c && (c <= u.MoveBudget || u.ActionsLeft >= 2)) return null;
        }
        return PlanMarch(new() { u }, goal, via, false);
    }

    long BoardKey()
    {
        long h = 17; void Mix(long v) => h = unchecked(h * 31 + v);
        foreach (var p in Players) { Mix(p.X); Mix(p.Y); Mix(p.ActionsLeft); Mix(p.Alive && !p.Downed ? 1 : 0); }
        foreach (var e in Enemies) if (Vision.Shows(e)) { Mix(e.X); Mix(e.Y); Mix((int)e.Alert); Mix(e.Alive ? 1 : 0); }
        Mix(_turnCount); Mix(_orders.Count); Mix(_wiresKnown.Count);
        return h;
    }

    /// The route under the pointer.
    void MarchHover()
    {
        if (!MarchOpen || !HoverValid || _walking || !KbCursor && Hud.Cards.Any(c => Raylib.CheckCollisionPointRec(Hud.Mouse(), c))) { _plan = null; _planKey = default; return; }
        var key = (HoverX, HoverY, SquadPicked ? -1 : Players.IndexOf(Selected), BoardKey() * 2 + (AimMode || Arming != null ? 1 : 0));
        if (key != _planKey) { _planKey = key; _plan = OrderFor(HoverX, HoverY, out _, out _); }
        if (_plan != null || SquadPicked) PathPreview.Clear();
    }
    /// What is drawn: the order under the pointer, else those that stand.
    public MarchPlan MarchDrawn => Phase != Phase.PlayerTurn ? null : _plan is { No: null } ? _plan : Standing();
    public MarchPlan MarchPointed => _plan;
    MarchPlan Standing()
    {
        if (_orders.Count == 0 || _walking) return null;
        long key = BoardKey(); if (key == _standKey) return _standing;
        _standKey = key; var k = Known(); var danger = Dangers(k); var moving = new HashSet<Unit>(_orders.Keys);
        _standing = new MarchPlan { Squad = _orders.Values.Any(o => o.Squad) };
        foreach (var (u, o) in _orders) if (Leg(u, o.Slot, o.Via, k, danger, moving) is { } l) { MarkTurns(k, l, o.Squad); _standing.Legs.Add(l); }
        return _standing;
    }

    /// The line at the pointer (View3D.LevelLine).
    public string MarchLine(int x, int y)
    {
        if (_plan == null || (x, y) != (HoverX, HoverY)) return null;
        string who = _plan.Squad ? "SQUAD: " : "", what = _plan.ClimbTo >= 0 ? $"CLIMB TO {View3D.FloorName(_plan.ClimbTo)}" : (Grid.FloorAt(x) > 0 ? View3D.FloorName(Grid.FloorAt(x)) + "  " : "") + "MARCH";
        return _plan.No != null ? $"{who}NO MARCH, {_plan.No}" : $"{who}{what}, {_plan.Turns} {(_plan.Turns == 1 ? "TURN" : "TURNS")}";
    }

    /// A click on the board. True: it was about a march.
    bool MarchClick(int x, int y)
    {
        var p = OrderFor(x, y, out var goal, out var via);
        if (p == null)                                      // a click on a wall is no order to one soldier either
        {
            if (SquadPicked && !_walking) Note("NO MARCH: " + (SeenUnitAt(x, y) is { Team: Team.Enemy } ? "A HOSTILE STANDS THERE" : "NOBODY CAN STAND THERE"), true);
            return SquadPicked;
        }
        if (Inp.GetTime() < _noShotUntil) { _noShotUntil = 0; return true; }
        if (p.No != null) { Note("NO MARCH: " + p.No, true); return true; }
        _aside = null; _asideOrder = null;
        if (!p.Squad) _orders.Remove(p.Legs[0].U); else _orders.Clear();
        foreach (var l in p.Legs) _orders[l.U] = new MarchOrder { Goal = goal, Slot = l.Slot, Via = via, Squad = p.Squad, Acts = l.U.ActionsLeft };
        SquadPicked = false; Remember();
        // nobody moves yet: a click just past the outline may have been meant as a move, and until MARCH ON it costs nothing to take it back
        _walkedTurn = -1; _walkEnd = -9; Note(p.Legs.Any(l => l.U.CanAct) ? "MARCH SET: MARCH ON WALKS IT, ESC CALLS IT OFF" : "MARCH SET FOR NEXT TURN, ESC CALLS IT OFF", false);
        Audio.Play("select");
        return true;
    }

    /// END TURN: walk first, if there is something to walk. True: the turn does not end yet.
    bool MarchOn()
    {
        if (Inp.GetTime() < _walkEnd + 1.0) return true;             // meant as HALT, and the march had just stopped by itself
        if (!MarchWaits) return false;
        if (_asideOrder != null) { if (AsideWaits) _orders[_aside] = _asideOrder; _aside = null; _asideOrder = null; }
        if (_aside is not { CanAct: true }) { _aside = null; _marchNote = null; }        // what is in reach at a task still is
        _walking = _ending = true; _walkedTurn = _turnCount; _walkSince = Inp.GetTime();
        return true;
    }

    /// The key that marched on a moment ago ends the turn once the march has stopped. With actions left it says so in the march's own line,
    /// and a second press on the heels of the first is the same press.
    bool MarchStoppedTooQuick => MarchNote != null && _noteBad && Inp.GetTime() < _armedAt + 0.8;

    /// Esc, a right click, or HALT.
    public bool CancelMarch()
    {
        if (_orders.Count == 0 && !SquadPicked) return false;
        bool any = _orders.Count > 0; ClearModes(); Drop();
        if (any) Note("MARCH CALLED OFF", false);
        return true;
    }
    void Drop() { if (_walking) _walkEnd = Inp.GetTime(); _orders.Clear(); _walking = _ending = SquadPicked = false; _standing = null; _standKey = 0; _aside = null; _asideOrder = null; }

    /// Something to know before going on, not a danger: the orders stand, and END TURN still reads MARCH ON.
    void PauseMarch(string why)
    {
        _walking = _ending = false; _walkEnd = Inp.GetTime(); _walkedTurn = -1; _standKey = 0;
        Note(why, true); _noteBy = Selected; LogMarch("March paused: ", why);
    }
    void LogMarch(string what, string why) => Stats.Log(_turnCount, (int)Team.Player, what + Players.Aggregate(why.ToLowerInvariant(), (t, u) => t.Replace(u.Name.ToLowerInvariant(), u.Name)));

    /// `u` has something in reach: they leave the march and are the one in hand, and the others close up as far as this turn allows.
    void SetAside(Unit u, string what)
    {
        bool pickup = what == "INTEL"; var o = _orders[u]; _orders.Remove(u);
        (_aside, _asideOrder, _asideActs) = (u, pickup ? o : null, u.ActionsLeft); Selected = u; _standKey = 0;
        string why = $"{what} IN REACH OF {u.Name}" + (pickup ? ". MARCH ON LEAVES IT" : "");
        if (_orders.Count > 0 && _orders.Keys.All(Unarmed)) { _orders.Clear(); _walking = _ending = false; _asideOrder = null; }     // nobody unarmed goes on alone
        Note(why, true); _noteBy = u; LogMarch("March: ", why);
    }

    void StopMarch(string why)
    {
        if (_orders.Count == 0) return;
        SeeFoes();                                          // a glimpse on the way is told once
        if (_orders.Values.Any(o => o.Squad) && Selected is { } s && Unarmed(s)) Selected = Foremost();
        Drop(); Note("MARCH STOPPED: " + why, true); _noteBy = Selected;
        if (_noteFoe is { } foe && Phase == Phase.PlayerTurn) _glimpse = $"MARCH STOPPED: {foe.Name} WAS SEEN ON THE WAY{(Atlas.Tall ? ", " + View3D.FloorName(Grid.FloorAt(foe.X)) : "")}, OUT OF SIGHT AGAIN";
        LogMarch("March stopped: ", why);
    }

    // ══════════════════ what stops it ══════════════════
    readonly Dictionary<Unit, (int x, int y, AlertLevel a)> _mkFoes = new(); readonly Dictionary<Unit, int> _mkHp = new();
    readonly HashSet<int> _mkHeard = new(); readonly HashSet<(int, int)> _mkNear = new(); bool _mkHidden;

    /// Whoever has been seen, where and how: seeing them again there is no news.
    void SeeFoes() { foreach (var e in Enemies) if (Spotted(e)) _mkFoes[e] = (e.X, e.Y, e.Alert); }

    /// What the player knew when the order was given is no news.
    void Remember()
    {
        Vision.Refresh(Grid, Players); RefreshContacts();
        SeeFoes();
        _mkHp.Clear(); foreach (var p in Players) if (p.Alive) _mkHp[p] = p.Hp;
        _mkHeard.Clear(); _mkHeard.UnionWith(_heard); _mkHidden = SquadConcealed;
        _mkNear.Clear(); foreach (var (x, y, _, _) in InReach()) _mkNear.Add((x, y));
    }

    /// Tasks and pickups somebody who marches can have this turn, and who: the nearest who can get there in one action and, at a task,
    /// has another one for the work. Not what lies on their way. The task they are sent to counts once somebody stands at it.
    IEnumerable<(int x, int y, string what, Unit who)> InReach()
    {
        var want = View3D.Wanted(this).ToList(); if (want.Count == 0 || _orders.Count == 0) yield break;
        var k = Known(); var danger = Dangers(k); var all = new HashSet<Unit>(_orders.Keys);     // what they pass over is taken in passing
        foreach (var (u, o) in _orders) if (Leg(u, o.Slot, o.Via, k, danger, all) is { } l) want.RemoveAll(b => b.what == "INTEL" && l.Path.Contains((b.x, b.y)));
        if (want.Count == 0) yield break;
        var maps = _orders.Keys.Where(u => !u.IsVip && u.Carrying == null && u.CanAct).Select(u => (u, m: k.CostMap(u.X, u.Y, (x, y) => KnownOccupied(x, y, u), out _, u.MoveBudget, CanTraverse(u), toll: (ax, ay, bx, by) => WireShown(ax, ay, bx, by) ? -1 : 0))).ToList();
        foreach (var b in want)
        {
            bool sent = _orders.Values.Any(o => Grid.FloorAt(o.Goal.x) == Grid.FloorAt(b.x) && Util.TileDist(o.Goal.x, o.Goal.y, b.x, b.y) <= 2), pickup = b.what == "INTEL";
            Unit who = null; int best = 99999;
            foreach (var (u, m) in maps)
            {
                int c = 99999;
                if (pickup) { if (m[b.x, b.y] > 0) c = m[b.x, b.y]; }
                else if (Grid.Near(u.X, u.Y, b.x, b.y, 1)) c = 0;
                else if (!sent && u.ActionsLeft > 1)        // the thing itself may stand on a tile nobody walks on
                    for (int x = b.x - 1; x <= b.x + 1; x++) for (int y = b.y - 1; y <= b.y + 1; y++) if (k.InBounds(x, y) && k.FloorAt(x) == k.FloorAt(b.x) && m[x, y] >= 0) c = Math.Min(c, m[x, y]);
                if (c < best) (best, who) = (c, u);
            }
            if (who != null) yield return (b.x, b.y, b.what, who);
        }
    }

    /// The first thing that has happened since `Remember`, all of it public: hostiles the picture shows, the squad's own state, the
    /// floors it hears. Null: nothing.
    string News()
    {
        _noteFoe = null;
        foreach (var a in _anims) if (a is ShotAnim s && (s.A.Team == Team.Player || s.D.Team == Team.Player)) return s.D.Team == Team.Player ? $"{s.D.Name} IS SHOT AT" : "SHOTS FIRED";
        foreach (var p in Players)
        {
            if (!_mkHp.TryGetValue(p, out int hp)) continue;
            if (!p.Alive) return $"{p.Name} IS LOST"; if (p.Downed && hp > 0) return $"{p.Name} IS DOWN"; if (p.Hp < hp) return $"{p.Name} IS HIT";
        }
        foreach (var e in Enemies)
        {
            if (!Spotted(e)) continue;
            _noteFoe = e;
            // in their turn it may have come and gone: the LAST SEEN mark is then all there is to look at
            if (e.Active) return Phase == Phase.EnemyTurn ? $"{e.Name} CAME INTO SIGHT IN THEIR TURN{(Atlas.Tall ? ", " + View3D.FloorName(Grid.FloorAt(e.X)) : "")}" : "HOSTILE IN SIGHT";
            if (!_mkFoes.TryGetValue(e, out var m)) return "NEW CONTACT, UNAWARE OF YOU";
            if (m.a != e.Alert) return "THEY HAVE NOTICED SOMETHING";
            if (m.x != e.X || m.y != e.Y) return "A PATROL IS MOVING";
        }
        _noteFoe = null;
        if (_mkHidden && !SquadConcealed) return "NO LONGER CONCEALED";
        foreach (int f in _heard) if (!_mkHeard.Contains(f)) return $"HEARD ON {(f == 0 ? "THE GROUND FLOOR" : f == Atlas.Top ? "THE ROOF" : $"FLOOR {f}")}";
        return null;
    }

    /// The game has just told the player something (ShowBanner, reinforcements). The routine lines stop nobody.
    void MarchNews(string said) { if (_orders.Count > 0 && !_oldNews && said is not ("PLAYER TURN" or "ENEMY TURN" or "PRESSURE RISING" or "INTEL CACHE SECURED" or "INTEL CACHE WENT DARK")) StopMarch(said); }

    /// Hostiles keep coming after a captive is freed, one lot a turn and always as the player's turn starts, when nobody walks anyway. The first from a side is
    /// news; the next from there only took the orders away every turn. On a floor the squad is on it is news each time, and so is every hostile they see.
    bool OldNews(IEnumerable<int> floors)
    {
        var on = MarchSquad.Select(p => Grid.FloorAt(p.X)).DefaultIfEmpty(0).ToList(); bool fresh = false;
        foreach (int f in floors) { int side = !Atlas.Tall ? 0 : f < on.Min() ? -1 : f > on.Max() ? 1 : 9; if (side == 9 || _sides.Add(side)) fresh = true; }
        return !fresh;
    }
    bool _oldNews; readonly HashSet<int> _sides = new();

    /// Every frame, before anything moves: also in the hostiles' turn, and while somebody walks.
    void MarchWatch()
    {
        if (_orders.Count == 0) return;
        if (Phase is not (Phase.PlayerTurn or Phase.EnemyTurn)) { Drop(); return; }
        if (_walking && !AutoPlay && (Inp.IsMouseButtonPressed(MouseButton.Right)
            || Inp.IsMouseButtonPressed(MouseButton.Left) && Inp.GetTime() > _walkSince + 0.5 && Raylib.CheckCollisionPointRec(Inp.GetMousePosition(), Hud.EndTurnRect))) { CancelMarch(); return; }
        if (News() is { } why) StopMarch(why);
    }

    // ══════════════════ walking ══════════════════
    /// Once a frame in the player's turn with nothing moving. True: a stretch was ordered, or the turn ended.
    bool MarchTick()
    {
        if (_tickTurn != _turnCount)
        {
            _tickTurn = _turnCount; _standKey = 0;
            _aside = null; _asideOrder = null;
            foreach (var (u, o) in _orders) { o.Acts = u.ActionsLeft; o.Moved = false; }
            if (_orders.Count > 0 && Halted()) return false;
        }
        if (Targeting) SquadPicked = false;
        if (_marchNote != null && !_walking)                 // read, and something else done since
        {
            int acts = Players.Sum(p => p.ActionsLeft); if (_noteActs < 0) _noteActs = acts; else if (acts < _noteActs) _marchNote = null;
        }
        if (_aside != null && !_walking && _aside.ActionsLeft != _asideActs) { _aside = null; _asideOrder = null; _walkedTurn = -1; }      // they have done something: whoever waited behind them can go on
        if (_orders.Count == 0) { _walking = false; SeeFoes(); return false; }
        foreach (var u in _orders.Keys.ToList())
            if (!u.Alive || u.Downed || !Players.Contains(u) || u.ActionsLeft != _orders[u].Acts) _orders.Remove(u);      // it was told to do something else
        if (!_walking) return false;
        if (Halted()) return false;
        if (Stretch()) return true;
        return _walking && WalkDone();       // not when it has just paused or stopped
    }

    bool Halted()
    {
        Vision.Stamp = _turnCount; Vision.Refresh(Grid, Players); RefreshContacts();
        var why = News();
        if (why == null && _orders.Keys.FirstOrDefault(u => u.HasStatus(StatusKind.Bleed) || u.HasStatus(StatusKind.Burning)) is { } hurt) why = $"{hurt.Name} IS HURT";
        if (why != null) { StopMarch(why); return true; }
        foreach (var (x, y, what, who) in InReach().ToList()) if (_orders.ContainsKey(who) && _mkNear.Add((x, y))) { SetAside(who, what); break; }
        if (_aside != null && !_walking && _orders.Count > 0 && Arrived()) _orders.Clear();
        return _orders.Count == 0;
    }

    /// One action of one soldier: whoever has most left (at a stair: whoever is foremost), the foremost of those first, so that the way is free for the next.
    bool Stretch()
    {
        var k = Known(); var danger = Dangers(k); var moving = new HashSet<Unit>(_orders.Keys);
        var legs = new List<MarchLeg>(); var mates = new HashSet<Unit>(Players); Unit slow = null; int more = 0;
        foreach (var (u, o) in _orders)                      // who stands on another's place has it
            if (o.Squad && (u.X, u.Y) != o.Slot && _orders.Values.FirstOrDefault(q => q.Squad && q.Slot == (u.X, u.Y)) is { } q) (o.Slot, q.Slot) = (q.Slot, o.Slot);
        // two who want past each other, or one who has to pass somebody who is there already: they trade places instead
        for (int i = 0; i < _orders.Count; i++)
            foreach (var (u, o) in _orders)
            {
                if (!o.Squad || Leg(u, o.Slot, o.Via, k, danger, moving) is not { } l) continue;
                foreach (var t in l.Path)
                {
                    var v = _orders.Keys.FirstOrDefault(p => p != u && (p.X, p.Y) == t); if (v == null) continue;
                    var ov = _orders[v]; if (!ov.Squad) continue;
                    if (t == ov.Slot || Leg(v, ov.Slot, ov.Via, k, danger, moving)?.Path.Contains((u.X, u.Y)) == true) { (o.Slot, ov.Slot) = (ov.Slot, o.Slot); break; }
                }
            }
        moving = new HashSet<Unit>(_orders.Where(q => (q.Key.X, q.Key.Y) != q.Value.Slot).Select(q => q.Key));       // the others are there and stay
        foreach (var (u, o) in _orders.ToList())
        {
            var l = (u.X, u.Y) == o.Slot || k.IsFloor(o.Slot.x, o.Slot.y) && danger[o.Slot.x, o.Slot.y] == 0 && !Standing(o.Slot.x, o.Slot.y, moving) ? Leg(u, o.Slot, o.Via, k, danger, moving) : null;
            if (l == null && (o.Squad || o.Via != null || !k.IsFloor(o.Slot.x, o.Slot.y)))
                // the place it was given is none, or there is no way to it any more: the next best one there is a way to
                foreach (var t in Places(k, o.Goal, 12, o.Via != null, danger, moving).OrderBy(t => Util.TileDist(t.x, t.y, o.Goal.x, o.Goal.y)))
                    if (!_orders.Any(q => q.Key != u && q.Value.Slot == t) && Leg(u, t, o.Via, k, danger, moving) is { } other) { l = other; o.Slot = t; break; }
            // one of ours stands in a narrow place and will be gone: wait behind them, do not walk round the house or give up
            if (k.IsFloor(o.Slot.x, o.Slot.y) && danger[o.Slot.x, o.Slot.y] == 0 && Leg(u, o.Slot, o.Via, k, danger, mates) is { } queue && (l == null && (u.X, u.Y) != o.Slot || l?.Cost > queue.Cost + Detour)) l = queue;
            if (l == null)
            {
                var open = Leg(u, o.Slot, o.Via, k, null, new HashSet<Unit>(_orders.Keys));
                StopMarch(open != null && Crossed(open).Any(t => danger[t.x, t.y] != 0) ? DangerName(Crossed(open).Select(t => danger[t.x, t.y]).First(d => d != 0)) + " ON THE WAY" : _wiresKnown.Count > 0 ? "NO WAY BUT A LIVE WIRE" : $"NO WAY ON FOR {u.Name}. SEND THEM ANOTHER WAY");
                return false;
            }
            if (o.LeftTo == o.Slot && l.Cost > o.Left + Detour && l.Cost - o.Left > more) (slow, more) = (u, l.Cost - o.Left);
            (o.Left, o.LeftTo) = (l.Cost, o.Slot);
            legs.Add(l);
        }
        if (slow != null)
        {
            int n = Math.Max(1, (more + slow.MoveBudget) / (2 * slow.MoveBudget));
            PauseMarch($"THE WAY IS {n} {(n == 1 ? "TURN" : "TURNS")} LONGER THAN IT LOOKED. MARCH ON TAKES IT, ESC CALLS IT OFF"); return false;
        }
        // the slowest sets the pace: nobody goes more than three tiles nearer than the last can be one action from now, so that a stop
        // finds them together and not one of them alone in front. At a stair, a ladder or a ramp there is a queue: there the foremost goes first
        // with all they have, out of the way of the next, and the three tiles are asked for where the last can be when the turn ends
        var squad = legs.Where(l => _orders[l.U].Squad).ToList();
        bool flow = MarchFlow && squad.Any(l => ClimbsNow(k, l));
        int last = squad.Count == 0 ? 0 : Math.Max(0, squad.Max(l => l.Cost - l.U.MoveBudget * (flow ? l.U.ActionsLeft : Math.Min(1, l.U.ActionsLeft))) - 6);
        // and nobody unarmed passes the foremost gun, unless they stand in the way of everybody
        int gun = squad.Where(l => !Unarmed(l.U)).Select(l => l.Cost).DefaultIfEmpty(0).Min() + 2;
        // into the dark nobody passes the first of those who are made for it. In the queue at a stair the foremost still goes first
        int point = MarchPoint && !flow && squad.Any(IntoTheDark) ? squad.Where(l => Pointman(l.U)).Select(l => l.Cost).DefaultIfEmpty(0).Min() + 2 : 0;
        bool Behind(Unit u) => point > 2 && _orders[u].Squad && !Pointman(u);
        bool InWay(Unit u) => legs.Any(q => q.U != u && q.Path.Contains((u.X, u.Y)));
        // last of all, whoever is held back and stands where another has to pass moves up out of the way
        foreach (int pass in new[] { 0, 1, 2 })
        foreach (var l in legs.Where(l => l.U.CanAct && l.Path.Count > 0).OrderByDescending(l => flow ? 0 : l.U.ActionsLeft).ThenBy(l => Unarmed(l.U)).ThenBy(l => Behind(l.U)).ThenBy(l => l.Cost))
        {
            var u = l.U; var o = _orders[u]; int hold = o.Squad && pass < 2 ? last : 0; bool tail = o.Squad && Unarmed(u) && gun > 2;
            if (pass == 2 && !InWay(u)) continue;
            if (pass == 1 && (!tail || !squad.Any(q => !Unarmed(q.U) && q.U.CanAct) || squad.Any(q => !Unarmed(q.U) && _orders[q.U].Moved))) continue;
            if (pass != 1 && tail) hold = Math.Max(hold, gun);
            if (pass == 0 && Behind(u)) hold = Math.Max(hold, point);
            var way = new HashSet<(int, int)>(l.Path); bool ladder = false; var at = (x: u.X, y: u.Y);
            foreach (var t in l.Path) { ladder |= k.FloorAt(at.x) != k.FloorAt(t.x) && IsLadder(k, at.x, at.y, t.x, t.y); at = t; }
            // the real floor under this one action, exactly what the move range shows, minus the danger
            var cost = Grid.CostMap(u.X, u.Y, (x, y) => KnownOccupied(x, y, u) || danger[x, y] != 0, out var from, u.MoveBudget, CanTraverse(u),
                                    toll: (ax, ay, bx, by) => WireShown(ax, ay, bx, by) || !ladder && IsLadder(k, ax, ay, bx, by) || o.Via is { } v && Math.Min(k.FloorAt(ax), k.FloorAt(bx)) == k.FloorAt(v.ox) && !OnWay(v, ax, ay, bx, by) ? -1 : 0);
            int j = StopAt(k, l, -1, u.MoveBudget, o.Squad, i => cost[l.Path[i].x, l.Path[i].y] > 0 && l.Cost - l.Cum[i] >= hold);
            if (j < 0) continue;
            Selected = u; (MoveCost, _cameFrom, _wireCost, _wireFrom, _roundCost) = (cost, from, null, null, null);
            if (u.IsVip && !o.Squad) _vipSentOn = true;
            IssueMove(l.Path[j].x, l.Path[j].y);
            o.Acts = u.ActionsLeft; o.Moved = true; o.Left -= l.Cum[j];
            if (_anims.Count > 0) return true;
        }
        return false;
    }

    /// Together at the goal, if not each on the tile it was given: nobody walks another turn for that.
    bool Gathered()
    {
        var k = Known(); var goal = _orders.Values.First(o => o.Squad).Goal;
        return (_orders.Values.Any(o => o.Via != null) || _orders.Keys.Any(u => (u.X, u.Y) == goal))
            && _orders.All(o => o.Value.Squad && k.FloorAt(o.Key.X) == k.FloorAt(goal.x) && Util.TileDist(o.Key.X, o.Key.Y, goal.x, goal.y) <= 4 && (!EvacZone.Contains(goal) || EvacZone.Contains((o.Key.X, o.Key.Y))) && ((o.Key.X, o.Key.Y) == goal || !Neck(k, o.Key.X, o.Key.Y)));
    }

    bool Arrived() => _orders.All(o => (o.Key.X, o.Key.Y) == o.Value.Slot) || _orders.Values.Any(o => o.Squad) && Gathered();

    /// Whom the player gets in hand when a march pauses: whoever stands at what the mission wants, else the one nearest the goal who can shoot.
    Unit Foremost()
    {
        var want = View3D.Wanted(this).ToList();
        return _orders.OrderBy(o => Unarmed(o.Key)).ThenBy(o => want.Any(b => Grid.Near(o.Key.X, o.Key.Y, b.x, b.y, 1)) ? 0 : 1).ThenBy(o => Math.Abs(Grid.FloorAt(o.Key.X) - Grid.FloorAt(o.Value.Goal.x)))
                      .ThenBy(o => Util.TileDist(o.Key.X, o.Key.Y, o.Value.Goal.x, o.Value.Goal.y)).First().Key;
    }

    /// Nobody can take another step this turn. True: the turn was ended.
    bool WalkDone()
    {
        bool ending = _ending; _walking = _ending = false; _standKey = 0;
        if (_aside is { CanAct: true } picked) { Selected = picked; _walkEnd = Inp.GetTime(); if (_orders.Count > 0 && Arrived()) _orders.Clear(); return false; }     // the turn is theirs
        if (_orders.Count == 0) return false;               // stopped on the way
        // the picture stays with the foremost, where the new ground is
        Selected = Foremost();
        bool squad = _orders.Values.Any(o => o.Squad), idle = !Players.Any(p => p.CanAct && !OnMarch(p));
        // somebody stands at a task and has no action left for it: that is told when they have
        bool soon = View3D.Wanted(this).Any(b => b.what != "INTEL" && !_mkNear.Contains((b.x, b.y)) && _orders.Keys.Any(u => !u.IsVip && u.Carrying == null && Grid.Near(u.X, u.Y, b.x, b.y, 1)));
        if (Arrived() && !soon)
        {
            string who = squad ? "THE SQUAD" : string.Join(" AND ", _orders.Keys.Select(u => u.Name));
            Drop(); Note(who + (squad || !who.Contains(" AND ") ? " IS THERE" : " ARE THERE"), false);
            if (ending && !Players.Any(p => p.CanAct)) { EndPlayerTurn(); _noteTurn = _turnCount + 1; return true; }
            return false;
        }
        foreach (var u in _orders.Where(o => !o.Value.Squad && (o.Key.X, o.Key.Y) == o.Value.Slot).Select(o => o.Key).ToList()) if (!soon) { _orders.Remove(u); Note($"{u.Name} IS THERE", false); }
        // nobody took a step, and nobody on the march is out of actions and will make room next turn: whoever stands in the way has to be sent off
        if (!_orders.Any(o => o.Value.Moved || o.Key.ActionsLeft == 0) && _orders.FirstOrDefault(o => (o.Key.X, o.Key.Y) != o.Value.Slot).Key is { } stuck)
        {
            var k = Known(); var way = Leg(stuck, _orders[stuck].Slot, _orders[stuck].Via, k, Dangers(k), new HashSet<Unit>(Players));
            var by = Players.FirstOrDefault(p => p != stuck && p.Alive && p.CarriedBy == null && !OnMarch(p) && way != null && Crossed(way).Contains((p.X, p.Y)));
            StopMarch(by != null ? $"{by.Name} IS IN THE WAY OF {stuck.Name}. MOVE {by.Name} FIRST" : $"NO WAY ON FOR {stuck.Name}. SEND THEM ANOTHER WAY"); return false;
        }
        if (!ending) return false;
        if (!idle) { EndTurnArmed = true; _lastSig = TurnSig; return false; }
        EndPlayerTurn(); return true;
    }
}
