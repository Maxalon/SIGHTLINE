using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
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
        public string Short;                                // cut off before the place clicked, and by what: said again at the end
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
        public (int x, int y, int ox, int oy)? Way;                                 // one way between floors for the squad (`OneWay`)
        public int Over = -1, Clear = -1;                                           // where in it a floor nobody has scanned begins, and where it stands clear of the landing there
    }
    public sealed class MarchPlan
    {
        public List<MarchLeg> Legs = new(); public bool Squad; public string No, But; public int ClimbTo = -1;      // `But`: it goes, and this is the catch
        public (int x, int y) Goal;
        public List<(Unit u, string why)> Stay = new();     // they cannot go, and the others do (`MarchPart`)
        public int Turns => Legs.Count == 0 ? 0 : Legs.Max(l => l.Ends.Count);
    }

    readonly Dictionary<Unit, MarchOrder> _orders = new();
    bool _walking, _ending;                                 // stretches are being walked now; END TURN asked for them
    double _walkSince, _walkEnd = -9; int _walkedTurn = -1, _tickTurn = -1;
    public bool SquadPicked;               // the next click on the board is an order to everybody
    string _marchNote; int _noteTurn = -1, _noteActs; bool _noteBad;
    MarchPlan _plan, _standing; (int, int, int, long) _planKey; long _standKey;

    void ResetMarch() { ForgetWhence(); _orders.Clear(); _behind.Clear(); _atTask.Clear(); _walking = _ending = SquadPicked = false; _walkedTurn = _tickTurn = _noteTurn = -1; _walkEnd = _armedAt = -9; _aside = null; _asideOrder = null; _marchNote = null; _noteFoe = _noteGun = _noteBy = _noteOf = null; _plan = _standing = null; _planKey = default; _standKey = 0; _mkFoes.Clear(); _mkHp.Clear(); _mkHeard.Clear(); _mkNear.Clear(); _sides.Clear(); _oldNews = _kept = false; _glimpse = _contact = null; _darkLandings.Clear(); _squadWay.Clear(); _madeWay.Clear(); _stay.Clear(); _told.Clear(); _calm.Clear(); _mkHurt.Clear(); _ailTold.Clear(); _ailLost.Clear(); _wiresTold.Clear(); _says = null; _paceTurn = -1; _waitTold = -1; }

    public bool MarchOpen => !AutoPlay && Mode != GameMode.Training && Phase == Phase.PlayerTurn;
    public bool OnMarch(Unit u) => _orders.ContainsKey(u);
    public bool Walking => _walking;
    /// END TURN would walk the next stretch first.
    public bool MarchWaits => !_walking && (AsideWaits || _walkedTurn != _turnCount && _orders.Any(o => o.Key.CanAct && (o.Key.X, o.Key.Y) != o.Value.Slot));

    /// Whom the march has let go because something is in reach of them; the others go on. Past a pickup MARCH ON takes them along again
    /// (`_asideOrder` is what they were doing), at a task of the mission they are the player's.
    Unit _aside; MarchOrder _asideOrder; int _asideActs; (int x, int y) _asideFor; string _asideWhat; (int turn, Unit by) _wayTold; double _armedAt = -9;
    bool AsideWaits => _asideOrder != null && _aside is { CanAct: true } u && u.ActionsLeft == _asideOrder.Acts;
    public string MarchNote => EndTurnArmed && Idle > 0 ? $"{(StrikeAsks is { } shells ? shells + ".  " : Noted && _noteBad && NoteNow is { } n ? n + ".  " : "")}{IdleNames} CAN STILL ACT: ONE MORE PRESS ENDS THE TURN" : Noted ? NoteNow : MarchWaits && _behind.Count > 0 ? BehindLine : OldOrders;
    /// An order given to some of the squad in an earlier turn stands on the button as MARCH ON, and who it walked was a surprise: this says who. Not for an order to everybody.
    string OldOrders
    {
        get
        {
            if (!MarchWaits || _orders.Values.Any(o => o.Squad)) return null;
            var go = _orders.Where(o => !o.Value.Moved && o.Key.CanAct && (o.Key.X, o.Key.Y) != o.Value.Slot).Select(o => o.Key.Name).ToList();
            return go.Count == 0 ? null : $"MARCH ON WALKS {And(go)}, ESC CALLS IT OFF";
        }
    }
    bool Noted => _marchNote != null && _noteTurn == _turnCount;
    /// Who, where there is room for it: up to three, and beside another note one.
    string IdleNames { get { var who = AlivePlayers().Where(Idles).Select(p => p.Name).ToList(); return who.Count > (StrikeAsks != null || Noted && _noteBad && NoteNow != null ? 1 : 3) ? $"{who.Count}" : who.Count < 2 ? string.Concat(who) : string.Join(", ", who.SkipLast(1)) + " AND " + who[^1]; } }
    /// The walk goes on to its end, so whoever was seen halfway may be out of sight again when it stops: IN SIGHT would then stand beside 0 CONTACTS.
    /// And whoever slept when they came into sight may have woken since, often from the same step: the note says what they are now.
    /// One who came in the hostiles' turn (`_cameAt`) is named: another one in sight, on the floor named, would be taken for them.
    /// A NEW CONTACT is over when that one is out of sight, also with another one awake still in it: that one is not new.
    /// Once the squad has seen them die there is nothing left to say of them.
    string NoteNow => _noteOf != null && _fellSeen.Contains(_noteOf) ? null
        : _glimpse != null && _anims.Count == 0 && (_cameAt != null || MarchTells && _contact != null || !AwakeInSight) && _noteFoe is { } e && !Spotted(e) ? _glimpse + (Enemies.Any(o => o != e && Spotted(o)) ? ". ANOTHER IS IN SIGHT" : "")
        : _cameAt != null && _marchNote.EndsWith(_cameAt) && _noteFoe is { } came && Spotted(came) ? _marchNote[..^_cameAt.Length] + CameAt(came)
        : _contact != null && _marchNote.EndsWith(_contact) ? _marchNote[..^_contact.Length] + Contact(Enemies.Where(Spotted).Select(f => f.Alert).DefaultIfEmpty(AlertLevel.Unaware).Max()) : _marchNote;
    string _glimpse, _contact, _cameAt;
    /// Whom the note on show says was seen and lost: the mark they left is worth an arrow, awake or not.
    internal Unit SeenAndLost => Noted && _glimpse != null && NoteNow?.StartsWith(_glimpse) == true ? _noteFoe : null;
    /// It walks on after the march has stopped for it: the note names the floor it stands on now.
    string CameAt(Unit e) => Atlas.Tall ? ", " + View3D.FloorName(Grid.FloorAt(e.X)) : "";
    static string Contact(AlertLevel a) => "NEW CONTACT, " + (a == AlertLevel.Alert ? "AND THEY KNOW YOU ARE HERE" : a == AlertLevel.Suspicious ? "AND THEY ARE LOOKING" : "UNAWARE OF YOU");
    int Idle => AlivePlayers().Count(Idles);
    /// END TURN asks about them. Not about a captive that follows by itself: it did so every turn. But it does under a strike, where a hostile in sight sees the captive, and in the zone.
    bool Idles(Unit u) => u.CanAct && !OnMarch(u) && !(u == Vip && Objective is Objective.Rescue or Objective.Escort && !CaptiveLocked && !VipWaits && !EvacZone.Contains((u.X, u.Y)) && !UnderStrike.Contains(u)
        && !Enemies.Any(e => e.Active && Spotted(e) && Grid.HasLineOfSight(e.X, e.Y, u.X, u.Y)));
    public bool MarchNoteBad => _noteBad || EndTurnArmed;
    Unit _noteFoe, _noteGun, _noteBy, _noteOf;              // the last: whom the note on show speaks of
    /// The hostile it stopped for: an arrow at the edge points at them (`DrawBeacons`), until something
    /// is done or somebody else is chosen.
    public Unit MarchFoe => Noted && NoteNow != null && _noteBad && _orders.Count == 0 && Selected == _noteBy && (_noteFoe ?? _noteGun) is { Alive: true } e && Vision.Shows(e) ? e : null;
    void Note(string s, bool bad) { _marchNote = s; _notePicks = _picks; _noteLook = NoteLook; _glimpse = _contact = _cameAt = null; _ailShown = null; _noteOf = null; _noteBad = bad; _noteActs = -1; _noteTurn = Phase == Phase.EnemyTurn ? _turnCount + 1 : _turnCount; }

    // ══════════════════ what is known ══════════════════
    /// Every way up of a tower carries its arrow from the first turn, scanned or not.
    Grid Known()
    {
        _legsKnown.Clear();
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
    bool AwakeInSight => Enemies.Any(e => e.Active && Spotted(e) && !Runs(e));
    /// SIGHTLINE_MARCHROUTED=0: a hostile that is broken and runs forbids a march as long as it is in sight, and stops one again every turn.
    public static bool MarchRouted = true;
    /// Broken, and still running in its next turn (`RoutLine`). One about to rally counts as awake, and so does the last one, who does not run.
    bool Runs(Unit e) => MarchRouted && e.Routed - (BannerNear(e) ? 2 : 1) + (Phase == Phase.EnemyTurn ? 1 : 0) > 0 && !LastOne(e);

    const byte Fire = 1, Vent = 2, Shells = 3, Lane = 4, Sleeper = 5, Cage = 6;
    static string DangerName(int d) => d switch { Fire => "FIRE", Vent => "A HOT VENT", Shells => "ARTILLERY", Lane => "A WATCHED LANE", Cage => "THE CAPTIVE", _ => "TOO NEAR A HOSTILE" };
    /// SIGHTLINE_MARCHFREES=0: a march that passes the caged captive frees it, which is loud, and says nothing. Now it goes round, or stops short of them,
    /// unless it was sent to them: to their tile or one beside it. Then the route says so.
    public static bool MarchPasses = true;
    public string CageWord => "STEP BESIDE THEM TO FREE THEM" + (AssetLoud ? ": LOUD" : "");
    public string FreesWord => "FREES THE CAPTIVE" + (AssetLoud ? ": LOUD" : "") + (LiftRule ? $", LIFT {Turns(SmallLift)} LATER" : "");
    /// The walk under the pointer passes the caged captive or ends beside them, and either opens the cage (`TryFreeCaptive`).
    public bool WalkFrees => CaptiveLocked && Vip is { Alive: true } && Selected is { IsVip: false } && PathPreview.Any(t => Grid.Near(t.x, t.y, Vip.X, Vip.Y, 1));
    bool ToCaptive((int x, int y) goal) => goal == (Vip.X, Vip.Y) || Grid.Near(goal.x, goal.y, Vip.X, Vip.Y, 1);
    /// Known danger, tile by tile: a march goes round it or does not go. `goal`: of the order that is being made, else those that stand count.
    byte[,] Dangers(Grid k, List<(int x, int y)> marks = null, (int x, int y)? goal = null)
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
            if (e.ChargeTurns > 0)            // drawn on the board whoever sees the gun (Renderer.DrawSiegeZones)
                for (int x = e.ChargeX - SiegeRadius; x <= e.ChargeX + SiegeRadius; x++) for (int y = e.ChargeY - SiegeRadius; y <= e.ChargeY + SiegeRadius; y++) if (k.InBounds(x, y)) d[x, y] = Shells;
            if (!Spotted(e)) continue;
            if (!e.Active) Near(e.X, e.Y);
            else if (e.OnOverwatch && e.Ammo > 0) for (int x = 0; x < k.AW; x++) for (int y = 0; y < k.H; y++) if (k.InBounds(x, y) && WatchCovers(e, x, y)) d[x, y] = Lane;
        }
        foreach (var (x, y) in marks ?? View3D.LastSeen()) Near(x, y);
        if (MarchPasses && CaptiveLocked && Vip is { Alive: true } && !(goal is { } g ? ToCaptive(g) : _orders.Values.Any(o => ToCaptive(o.Goal))))
            for (int x = 0; x < k.AW; x++) for (int y = Math.Max(0, Vip.Y - 1); y <= Math.Min(k.H - 1, Vip.Y + 1); y++) if (d[x, y] == 0 && Grid.Near(x, y, Vip.X, Vip.Y, 1)) d[x, y] = Cage;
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

    /// SIGHTLINE_MARCHHIGH=0: whoever is up already is sent back down and up another way when somebody asleep, or one of ours, is in the way on their floor, and
    /// whoever stood beside them is left alone there.
    public static bool MarchHigh = true;
    /// The way to a place. In a march of the whole squad nobody goes lower than where they stand and where they are sent, unless walls leave no other way.
    /// Shells fall when the turn ends: whoever stands under them may walk out over the marked tiles, and never stops on one (`Stretch`).
    bool Shut(byte[,] danger, Unit u, int x, int y) => danger != null && danger[x, y] != 0 && !(MarchPart && danger[x, y] == Shells && danger[u.X, u.Y] == Shells && Grid.Near(u.X, u.Y, x, y, 2 * SiegeRadius));
    MarchLeg Leg(Unit u, (int x, int y) slot, (int x, int y, int ox, int oy)? via, Grid k, byte[,] danger, HashSet<Unit> moving)
    {
        var leg = LegFrom(u, slot, via, k, danger, moving, 0); int low = Math.Min(k.FloorAt(u.X), k.FloorAt(slot.x));
        if (!MarchHigh || !Atlas.Tall || leg == null || !(SquadPicked || _orders.TryGetValue(u, out var o) && o.Squad) || !leg.Path.Any(t => k.FloorAt(t.x) < low)) return leg;
        return LegFrom(u, slot, via, k, danger, moving, low) ?? (LegFrom(u, slot, via, k, null, new HashSet<Unit>(Players), low) != null ? null : leg);
    }
    MarchLeg LegFrom(Unit u, (int x, int y) slot, (int x, int y, int ox, int oy)? via, Grid k, byte[,] danger, HashSet<Unit> moving, int low)
    {
        var leg = new MarchLeg { U = u, Slot = slot };
        if ((u.X, u.Y) == slot) return leg;
        // who stands where is asked for every tile looked at, so it is written down once; and the same way is asked for many times over while one stretch is planned
        if (_stands == null || _stands.GetLength(0) != k.AW || _stands.GetLength(1) != k.H) (_stands, _standsNow) = (new int[k.AW, k.H], 0);
        int mark = ++_standsNow; long key = 17;
        void Stands(Unit p) { if (!k.InBounds(p.X, p.Y)) return; _stands[p.X, p.Y] = mark; key = unchecked(key * 1000003 + p.X * 1024 + p.Y); }
        foreach (var p in Players) if (p.Alive && p.CarriedBy == null && !moving.Contains(p)) Stands(p);
        foreach (var e in Enemies) if (e.Alive && Vision.Shows(e)) Stands(e);
        var asked = (u, (u.X, u.Y), slot, via, low, danger != null, _wiresOff ? ~key : key);
        if (k != _legGrid || danger != null && danger != _legDanger) { _legsKnown.Clear(); _legGrid = k; if (danger != null) _legDanger = danger; }
        if (_legsKnown.TryGetValue(asked, out var known)) { if (known == null) return null; (leg.Path, leg.Cum) = known.Value; return leg; }
        int Toll(int ax, int ay, int bx, int by)
        {
            if (!_wiresOff && WireShown(ax, ay, bx, by) || k.FloorAt(bx) < low) return -1;
            if (via is { } v && Math.Min(k.FloorAt(ax), k.FloorAt(bx)) == k.FloorAt(v.ox) && !OnWay(v, ax, ay, bx, by)) return -1;
            return IsLadder(k, ax, ay, bx, by) ? LadderShy : 0;
        }
        var cost = k.CostMap(u.X, u.Y, (x, y) => _stands[x, y] == mark || Shut(danger, u, x, y), out var from, 99999, CanTraverse(u), toll: Toll, until: slot);
        if (cost[slot.x, slot.y] <= 0) { _legsKnown[asked] = null; return null; }
        leg.Path = k.ReconstructPath(from, u.X, u.Y, slot.x, slot.y);
        int shy = 0; var at = (x: u.X, y: u.Y);
        foreach (var t in leg.Path) { if (k.FloorAt(at.x) != k.FloorAt(t.x) && IsLadder(k, at.x, at.y, t.x, t.y)) shy += LadderShy; leg.Cum.Add(cost[t.x, t.y] - shy); at = t; }
        _legsKnown[asked] = (leg.Path, leg.Cum);
        return leg;
    }
    /// Ways that were found on the board as `Known` last gave it, with these dangers. Nobody changes one that was handed out.
    readonly Dictionary<(Unit u, (int, int) at, (int, int) slot, (int, int, int, int)? via, int low, bool careful, long stands), (List<(int x, int y)> path, List<int> cum)?> _legsKnown = new();
    Grid _legGrid; byte[,] _legDanger; int[,] _stands; int _standsNow;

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

    /// Who of these is in the way of a walk: not the first one on it, who can perhaps be walked round, but the first without whom it `goes`.
    Unit InTheWayOf(MarchLeg l, IEnumerable<Unit> who, Func<Unit, bool> goes)
    {
        var on = Crossed(l).ToList(); var by = who.Where(q => q != l.U && q.Alive && q.CarriedBy == null && on.Contains((q.X, q.Y))).OrderBy(q => on.IndexOf((q.X, q.Y))).ToList();
        return by.Count < 2 ? by.FirstOrDefault() : by.FirstOrDefault(goes) ?? by[0];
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

    /// Does this walk take a way between two levels before the turn is over?
    static bool ClimbsNow(Grid k, MarchLeg l)
    {
        if (MarchTogether && l.Path.Count > 0 && k.FloorAt(l.Path[0].x) != k.FloorAt(l.U.X)) return true;      // already on the foot of it
        bool open = MarchClose && !Atlas.Tall; int acts = open ? Math.Min(1, l.U.ActionsLeft) : l.U.ActionsLeft;       // out in the open a ramp leads up no floor, and a stair two actions off is no queue yet
        for (int i = 0; i < l.Path.Count && l.Cum[i] <= l.U.MoveBudget * acts; i++)
            if (k.WayAt(l.Path[i].x, l.Path[i].y) is not WayUp.None and var way && (!open || way >= WayUp.LadderE || Enumerable.Range(i, Math.Min(4, l.Path.Count - i)).Any(j => k.FloorAt(l.Path[j].x) != k.FloorAt(l.Path[i].x)))) return true;
        return false;
    }

    /// SIGHTLINE_MARCHCLOSE=0: over an open ramp the foremost goes ahead with both actions while the others stand, the last action is spent into
    /// ground nobody has scanned, and whoever carries what the mission is about may walk in front.
    public static bool MarchClose = true;
    /// Ground nobody has scanned, close to this tile and open to it: the last action does not end here. In a tower as near as the march would let a hostile be
    /// (`Dangers`); out on a wide board, where the edge of the scan is everywhere, that cost a turn in four, and three tiles cost one in eight.
    bool BesideTheDark(Grid k, int x, int y)
    {
        int r = Atlas.Tall ? AlertRange + 1 : 3, dark = 0;
        for (int i = x - r; i <= x + r; i++) for (int j = y - r; j <= y + r; j++)
            if (k.InBounds(i, j) && k.FloorAt(i) == k.FloorAt(x) && Vision.At(i, j) == Vision.Unseen && Util.TileDist(x, y, i, j) <= r && k.HasLineOfSight(x, y, i, j) && ++dark >= 3) return true;     // one tile is a corner nobody can look into
        return false;
    }
    /// They walk behind the guns: the captive, whoever has a body on the shoulder, and whoever has the drive.
    bool Trails(Unit u) => Unarmed(u) || MarchClose && u == Carrier;

    /// SIGHTLINE_MARCHPOINT=0: whoever stands nearest walks in front, also into ground nobody has scanned, and that was often the sharpshooter.
    public static bool MarchPoint = true;
    /// Who walks in front there: those made for close range, as long as they are fit for it. The rest stay a step behind them.
    bool Pointman(Unit u) => !(MarchClose && u == Carrier) && u.Cls is "ASSAULT" or "RANGER" && !Unarmed(u) && u.Wound == 0 && u.Hp * 2 > u.MaxHp;
    /// Does this walk come upon ground nobody has scanned, this turn or the next?
    static bool IntoTheDark(MarchLeg l)
    {
        for (int i = 0; i < l.Path.Count && l.Cum[i] <= l.U.MoveBudget * (l.U.ActionsLeft + 2); i++) if (Vision.At(l.Path[i].x, l.Path[i].y) == Vision.Unseen) return true;
        return false;
    }

    // ══════════════════ onto a floor nobody has scanned ══════════════════
    /// SIGHTLINE_MARCHRANK=0: up a stair or a ladder whoever stands nearest goes first, also the sharpshooter, the medic or the captive.
    public static bool MarchRank = true;
    /// SIGHTLINE_MARCHTOGETHER=0: a soldier goes up alone although the others would be there a turn later, and the squad splits up over two ways.
    public static bool MarchTogether = true;
    /// SIGHTLINE_MARCHFOOT=0: the first goes up while the next one still has two actions to walk, and a contact up there stops the march with one of them alone.
    /// Now they wait at the foot until somebody with a gun and an action left is one action from the landing.
    public static bool MarchFoot = true;
    /// SIGHTLINE_MARCHPACKED=0: a squad that stands packed round the foot of a stair, everybody with both actions, spends one turn in three there pushing up and down the
    /// queue, because nobody gets within one action of the landing. Now the first goes up if the next one could be up this turn and has at most two tiles more than one action to
    /// go; and nobody spends the last action on a place in the queue that somebody with two still needs. In movement points.
    public static int MarchPacked = 4;
    /// SIGHTLINE_MARCHWIRE=0: the first wire anybody sees stops the march, also three floors above it. A way round that costs a turn stops it by itself, and so
    /// does a way that is shut (`Stretch`).
    public static bool MarchWire = true;
    /// SIGHTLINE_MARCHCLEAR=0: a soldier ends the turn on a ladder head or in a stair's doorway if that is as far as they get.
    public static bool MarchClear = true;
    /// In this order they go where nobody has looked: those made for close range, the other guns, then the sharpshooter, the medic, the hurt and whoever has the drive, then whoever cannot shoot.
    int Rank(Unit u) => Unarmed(u) ? 3 : Pointman(u) ? 0 : MarchClose && u == Carrier || u.Cls is "SHARPSHOOTER" or "CORPSMAN" || u.Wound > 0 || u.Hp * 2 <= u.MaxHp ? 2 : 1;
    /// Tiles between two landings that still count as the same place.
    const int SameLanding = 8;

    readonly Dictionary<(int x, int y), int> _darkLandings = new();     // and the turn in which each was: the first one up scans it, and the order still holds for the others
    bool DarkLanding(int x, int y)
    {
        if (_darkLandings.TryGetValue((x, y), out int t) && t == _turnCount) return true;
        int all = 0, dark = 0;
        for (int i = x - 3; i <= x + 3; i++) for (int j = y - 3; j <= y + 3; j++) if (Grid.InBounds(i, j) && Grid.FloorAt(i) == Grid.FloorAt(x)) { all++; if (Vision.At(i, j) == Vision.Unseen) dark++; }
        return dark * 2 >= all;
    }
    /// Where others have to pass: the foot and the head of a way between floors, and the doorways of a house.
    bool Gate(Grid k, int x, int y)
    {
        if (k.WayAt(x, y) != WayUp.None) return true;
        foreach (var main in Sites) foreach (var s in main.Floors) foreach (var d in s.Doors) if ((d.x, d.y) == (x, y) || (d.ox, d.oy) == (x, y)) return true;
        return false;
    }
    /// For the card of a shot: it is this soldier's last action, they stand where a stair or a ladder comes up, and somebody below could still have come. Null: nobody is kept waiting.
    public string CorksTheWay(Unit u)
    {
        return u is { Team: Team.Player, ActionsLeft: 1 } ? CorksFrom(u, u.X, u.Y) : null;
    }
    /// The same for a move that is their last: at the pointer, before it is made.
    public string CorksMove(int x, int y) => Selected is { Slipstreaming: false } u && PathPreview.Count > 0 && u.ActionsLeft <= MoveActions(x, y) ? CorksFrom(u, x, y) : null;
    string CorksFrom(Unit u, int x, int y)
    {
        if (!Atlas.Tall) return null;
        foreach (var w in TowerWays)
            if ((w.x, w.y) == (x, y) && Players.Any(p => p != u && p.CanAct && p.CarriedBy == null && Grid.FloorAt(p.X) == Grid.FloorAt(w.ox))) return $"BLOCKS THE {(Grid.WayAt(w.ox, w.oy) >= WayUp.LadderE ? "LADDER" : "STAIR")}";
        return null;
    }
    void FindLanding(Grid k, MarchLeg l)
    {
        l.Over = l.Clear = -1; int f = k.FloorAt(l.U.X);
        for (int i = 0; i < l.Path.Count; i++)
        {
            var (x, y) = l.Path[i];
            if (l.Over < 0 && k.FloorAt(x) != f && DarkLanding(x, y)) l.Over = i;
            if (l.Over >= 0 && (!Gate(k, x, y) || i == l.Path.Count - 1)) { l.Clear = i; return; }
            f = k.FloorAt(x);
        }
    }
    static bool SamePlace(Grid k, (int x, int y) a, (int x, int y) b) => k.FloorAt(a.x) == k.FloorAt(b.x) && Util.TileDist(a.x, a.y, b.x, b.y) <= SameLanding;
    /// SIGHTLINE_MARCHHEAD=0: whoever gets as far as the head of a stair or a ladder with their last action ends the turn there. A contact that stops the march finds them alone up there, and in
    /// the way of everybody else. Now they wait below until the action after it takes them clear of it.
    public static bool MarchHead = true;
    /// Is this where a way comes up, with somebody else of the march still below it?
    bool Head(Grid k, (int x, int y) t, Unit u)
    {
        if (Atlas.Tall) foreach (var w in TowerWays) if ((w.x, w.y) == t && _orders.Any(o => o.Key != u && o.Value.Squad && k.FloorAt(o.Key.X) <= k.FloorAt(w.ox) && k.FloorAt(o.Value.Slot.x) >= k.FloorAt(t.x))) return true;
        return false;
    }
    /// How far along its way `acts` actions take it from index `at`, staying short of index `end`.
    int After(Grid k, MarchLeg l, int at, int acts, int end = int.MaxValue)
    {
        for (; acts > 0; acts--) at = Math.Max(at, StopAt(k, l, at, l.U.MoveBudget, true, i => i < end && MayStop(k, l, i, acts, n => n < end)));
        return at;
    }
    /// Nobody is left standing where the others have to pass: only with another action to get off it again.
    bool MayStop(Grid k, MarchLeg l, int i, int acts, Func<int, bool> may)
    {
        if (!MarchClear || !Gate(k, l.Path[i].x, l.Path[i].y)) return true; if (acts < 2) return false;
        for (int n = i + 1; n < l.Path.Count && l.Cum[n] - l.Cum[i] <= l.U.MoveBudget; n++) if (!Gate(k, l.Path[n].x, l.Path[n].y) && may(n)) return true;
        return false;
    }
    /// `free`: with everybody where they stand now, and not only by the distance.
    bool UpThisTurn(Grid k, byte[,] danger, MarchLeg l, bool free)
    {
        if (l.Clear < 0 || !l.U.CanAct || After(k, l, -1, l.U.ActionsLeft) < l.Clear) return false; if (!free) return true;
        var c = k.CostMap(l.U.X, l.U.Y, (x, y) => KnownOccupied(x, y, l.U) || danger[x, y] != 0, out _, Math.Min(l.Cum[l.Clear] + 2, l.U.MoveBudget * l.U.ActionsLeft), CanTraverse(l.U));
        return Enumerable.Range(l.Clear, l.Path.Count - l.Clear).Any(i => c[l.Path[i].x, l.Path[i].y] > 0);
    }
    bool UpNextTurn(Grid k, MarchLeg l) => l.Clear >= 0 && After(k, l, After(k, l, -1, l.U.ActionsLeft, l.Over), 2) >= l.Clear;

    /// Sent to a place and not up a certain way, each would take the way nearest to them, and one of them comes out alone at the far end of the floor. Onto a
    /// floor nobody has scanned they take the way most of them take, where that is less than a turn longer.
    readonly Dictionary<(int from, int to), ((int x, int y, int ox, int oy) way, (int x, int y) on)> _squadWay = new();
    void OneWay(Grid k, byte[,] danger, HashSet<Unit> moving, List<MarchLeg> legs, bool keep = false)
    {
        if (!MarchTogether) return;
        foreach (var l in legs) FindLanding(k, l);
        foreach (var byFloor in legs.Where(l => l.Over >= 0).GroupBy(l => (k.FloorAt(l.Path[l.Over].x), From: k.FloorAt(l.Over == 0 ? l.U.X : l.Path[l.Over - 1].x))).ToList())
        {
            var floors = (byFloor.Key.From, byFloor.Key.Item1);
            if (!_squadWay.TryGetValue(floors, out var w))      // once the first of them is up the others are not to change their mind
            {
                var one = byFloor.GroupBy(l => l.Path[l.Over]).OrderByDescending(q => q.Count()).ThenBy(q => q.Min(l => l.Cost)).First().First();
                var on1 = one.Path[one.Over]; var off = one.Over == 0 ? (x: one.U.X, y: one.U.Y) : one.Path[one.Over - 1];
                var (lo, hi) = k.FloorAt(off.x) < k.FloorAt(on1.x) ? (off, on1) : (on1, off); w = ((hi.x, hi.y, lo.x, lo.y), on1); if (keep) _squadWay[floors] = w;
            }
            var (way, on) = w;
            foreach (var l in byFloor)
            {
                if (SamePlace(k, l.Path[l.Over], on) || Leg(l.U, l.Slot, way, k, danger, moving) is not { Path.Count: > 0 } same || same.Cost > l.Cost + Detour - 4) continue;
                (l.Path, l.Cum, l.Way) = (same.Path, same.Cum, way); FindLanding(k, l);
            }
        }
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
    List<(int x, int y)> Places(Grid k, (int x, int y) goal, int n, bool climb, byte[,] danger, HashSet<Unit> moving, Func<int, int, float> own = null, bool all = false)
    {
        var near = k.CostMap(goal.x, goal.y, (x, y) => danger[x, y] != 0, out _, 20, toll: (_, _, _, _) => -1); bool zone = EvacZone.Contains(goal);
        var l = new List<((int x, int y) t, float v)>();
        for (int x = 0; x < k.AW; x++) for (int y = 0; y < k.H; y++)
        {
            if (near[x, y] < 0 || !k.IsFloor(x, y) || danger[x, y] != 0 || Standing(x, y, moving)) continue;
            bool it = (x, y) == goal && !climb;
            if (!it && Neck(k, x, y) || it && all && MarchClear && Gate(k, x, y)) continue;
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

    /// In a passage only for now: the order can be given, and the player moves them before it gets there.
    static bool CanStepAside(Unit u) => MarchClose && !u.Downed && u.Mobility > 0 && !u.IsVip;

    /// Who goes, by which way, and how long it takes. `No` says why nobody does. A hostile near the goal or on the way who does not know of the squad, or the
    /// mark where one was last seen, is no reason to walk there one by one: they go as far as is safe, if that is at least two tiles.
    MarchPlan PlanMarch(List<Unit> who, (int x, int y) goal, (int x, int y, int ox, int oy)? via, bool squad)
    {
        var p = PlanTo(who, goal, via, squad); p.Goal = goal; bool Says(int d) => p.No?.StartsWith(DangerName(d)) == true || p.No == null && p.Stay.Any(s => s.why.StartsWith(DangerName(d))); bool cage = Says(Cage); if (!MarchClose || !cage && !Says(Sleeper)) return p;
        var k = Known(); var danger = Dangers(k, goal: goal); var moving = new HashSet<Unit>(who); moving.UnionWith(_orders.Keys);
        if (!squad) moving.UnionWith(Players.Where(CanStepAside));
        var way = who.Select(u => Leg(u, goal, via, k, null, moving)).Where(l => l != null).OrderBy(l => l.Cost).FirstOrDefault(); if (way == null) return p;
        var met = way.Path.Find(t => danger[t.x, t.y] != 0); bool there = Enemies.Any(e => e.Alive && !e.Active && Spotted(e) && Util.TileDist(met.x, met.y, e.X, e.Y) <= AlertRange + 1);      // or only the mark of one that was seen: with nobody in sight "the hostile" is a riddle
        int end = way.Path.FindIndex(t => danger[t.x, t.y] != 0) - 1; while (end >= 0 && (Neck(k, way.Path[end].x, way.Path[end].y) || Standing(way.Path[end].x, way.Path[end].y, moving))) end--;
        if (end < 0 || way.Cum[end] < 4 || k.FloorAt(way.Path[end].x) != k.FloorAt(way.U.X)) return p;
        var near = PlanTo(who, way.Path[end], null, squad); if (near.No != null || near.Legs.All(l => l.Path.Count == 0) || p.No == null && near.Stay.Count > 0) return p;
        near.Goal = way.Path[end]; near.But ??= cage ? "SHORT OF THE CAPTIVE" : there ? "SHORT OF THE HOSTILE" : "SHORT OF WHERE ONE WAS SEEN"; return near;
    }
    /// SIGHTLINE_MARCHPART=0: one soldier without a safe way refuses the march of all, and so does one who stands under a strike.
    public static bool MarchPart = true;
    /// Whoever cannot go stays and is named, with the reason; the others are planned again without them, for now they stand in the way like anybody else.
    MarchPlan PlanTo(List<Unit> who, (int x, int y) goal, (int x, int y, int ox, int oy)? via, bool squad)
    {
        var cannot = new List<(Unit u, string why)>(); var stay = new List<(Unit u, string why)>(); var go = who; string first = null;
        while (true)
        {
            cannot.Clear(); var p = PlanAll(go, goal, via, squad, MarchPart && squad ? cannot : null); first ??= p.No;
            if (cannot.Count == 0) { if (p.No == null) p.Stay = stay; return p; }
            stay.AddRange(cannot); go = go.Where(u => !cannot.Any(c => c.u == u)).ToList();
            if (go.All(Unarmed)) return new MarchPlan { Squad = squad, ClimbTo = p.ClimbTo, No = first };      // nobody unarmed goes on alone
        }
    }
    /// `cannot`: takes down whoever cannot go, instead of refusing at the first.
    MarchPlan PlanAll(List<Unit> who, (int x, int y) goal, (int x, int y, int ox, int oy)? via, bool squad, List<(Unit u, string why)> cannot)
    {
        var p = new MarchPlan { Squad = squad, ClimbTo = via != null ? Grid.FloorAt(goal.x) : -1 };
        MarchPlan No(string s) { p.Legs.Clear(); p.No = s; return p; }
        if (AwakeInSight) return No("HOSTILE IN SIGHT");
        if (squad && Players.Find(q => q.Alive && q.Downed && q.CarriedBy == null) is { } hurt) return No($"{hurt.Name} IS DOWN AND NOBODY CARRIES THEM");
        if (cannot == null && who.Find(u => u.HasStatus(StatusKind.Bleed)) is { } b) return No($"{b.Name} BLEEDS WITH EVERY STEP");
        if (cannot != null && who.Any(u => u.HasStatus(StatusKind.Bleed))) { cannot.AddRange(who.Where(u => u.HasStatus(StatusKind.Bleed)).Select(u => (u, "BLEEDS WITH EVERY STEP"))); return No($"{cannot[0].u.Name} {cannot[0].why}"); }
        var k = Known(); var danger = Dangers(k, goal: goal); var moving = new HashSet<Unit>(who); moving.UnionWith(_orders.Keys);
        if (danger[goal.x, goal.y] is > 0 and var bad) return No(DangerName(bad));
        var to = k.CostMap(goal.x, goal.y, null, out _, 99999, toward: true);
        Func<int, int, float> own = null;
        if (!squad && via != null) { var u = who[0]; var mine = k.CostMap(u.X, u.Y, (x, y) => danger[x, y] != 0 || Standing(x, y, moving), out _, 99999, CanTraverse(u)); own = (x, y) => mine[x, y] < 0 ? 500f : (mine[x, y] + u.MoveBudget - 1) / u.MoveBudget * 50f; }
        var spots = Places(k, goal, who.Count, via != null, danger, moving, own, squad && who.Count > 1);
        Unit Blocker(MarchLeg l) => InTheWayOf(l, Players.Where(q => !moving.Contains(q)), q => Leg(l.U, l.Slot, via, k, danger, new HashSet<Unit>(moving) { q }) is { } free && free.Cost <= l.Cost + Detour);
        int Far(Unit u) => to[u.X, u.Y] < 0 ? 99999 : to[u.X, u.Y];
        if (spots.Count < who.Count) { cannot?.AddRange(spots.Count == 0 ? who.Select(u => (u, "NO ROOM THERE")) : who.OrderBy(Far).Skip(spots.Count).Select(u => (u, "NO ROOM THERE"))); return No("NO ROOM THERE"); }
        // true: noted, and on with the next one
        bool Out(Unit u, string why) { if (cannot == null) return false; cannot.Add((u, why)); p.No ??= why; return true; }
        bool blind = MarchRank && squad && (via != null || Grid.FloorAt(goal.x) != Grid.FloorAt(who[0].X)) && DarkLanding(goal.x, goal.y);
        foreach (var (u, slot) in who.OrderBy(u => blind ? Rank(u) : Trails(u) ? 3 : 0).ThenBy(u => MarchPoint && squad && via == null && Grid.FloorAt(u.X) == Grid.FloorAt(goal.x) && Vision.At(goal.x, goal.y) == Vision.Unseen && !Pointman(u) ? 1 : 0).ThenBy(Far).Zip(spots))        // the first to arrive goes furthest in
        {
            var l = Leg(u, slot, via, k, danger, moving);
            if (l == null)
            {
                // whom only a comrade keeps off the safe way waits for the comrade: asked before the fire or the vent there is a way through
                var all = new HashSet<Unit>(Players);
                if (Leg(u, slot, via, k, danger, all) is { } but)
                {
                    if (squad || !CanStepAside(Blocker(but))) { string why = $"{Blocker(but).Name} IS IN THE WAY"; if (Out(u, why)) continue; return No(why); }
                    p.But = $"BUT {Blocker(but).Name} HAS TO MAKE WAY"; p.Legs.Add(but); continue;
                }
                if (Leg(u, slot, via, k, null, moving) is { } open) { string why = DangerOn(open, danger); if (Out(u, why)) continue; return No(why); }
                string none = _wiresKnown.Count > 0 ? "NO WAY BUT A LIVE WIRE" : !Atlas.Tall && k.FloorAt(goal.x) > k.FloorAt(u.X) ? "NO WAY UP SCANNED YET" : "NO DOOR OR CLIMB LEADS THERE"; if (Out(u, none)) continue; return No(none);
            }
            // one of ours stands in a narrow place: say so instead of offering the way round the whole board
            var past = new HashSet<Unit>(Players);
            if (l.Path.Count > 0 && Leg(u, slot, via, k, danger, past) is { Path.Count: > 0 } near && l.Cost > near.Cost + Detour
                && Blocker(near) is { } blocks)
            {
                if (squad || !CanStepAside(blocks)) { string why = $"{blocks.Name} IS IN THE WAY"; if (Out(u, why)) continue; return No(why); }
                p.But = $"BUT {blocks.Name} HAS TO MAKE WAY"; l = near;
            }
            p.Legs.Add(l);
        }
        if (cannot?.Count > 0) return p;
        if (squad && via == null) OneWay(k, danger, moving, p.Legs);
        foreach (var l in p.Legs) MarkTurns(k, l, squad);
        if (MarchPasses && CaptiveLocked && ToCaptive(goal)) p.But ??= FreesWord;
        return p;
    }

    /// What makes a way unsafe, in words: the first known danger on it.
    static string DangerOn(MarchLeg l, byte[,] danger) => DangerName(Crossed(l).Select(t => danger[t.x, t.y]).First(d => d != 0)) + " ON THE WAY";

    // ══════════════════ whoever cannot go ══════════════════
    /// Left where they stand because they had no safe way when the order was given, or lost it since. Asked again before every walk: once there is a way they come after.
    readonly Dictionary<Unit, (MarchOrder o, string why)> _behind = new();
    void Rejoin()
    {
        if (_behind.Count == 0) return; if (_orders.Count == 0) { _behind.Clear(); return; }
        foreach (var u in _behind.Keys.Where(u => !CanMarch.Contains(u)).ToList()) _behind.Remove(u);
        if (_behind.Count == 0) return; var k = Known(); var danger = Dangers(k);
        foreach (var (u, (o, _)) in _behind.ToList())
        {
            if (u.HasStatus(StatusKind.Bleed)) continue; var moving = new HashSet<Unit>(_orders.Keys) { u }; string why = null;
            foreach (var t in Places(k, o.Goal, 12, o.Via != null, danger, moving, null, true).OrderBy(t => Util.TileDist(t.x, t.y, o.Goal.x, o.Goal.y)))
            {
                if (_orders.Values.Any(q => q.Slot == t) || LegIn(u, t, o.Via, k, danger, moving) is not { } l) continue;
                var past = new HashSet<Unit>(Players); if (LegIn(u, t, o.Via, k, danger, past) is { } near && l.Cost > near.Cost + Detour) { why = InTheWayOf(near, Players.Where(q => !moving.Contains(q)), _ => false) is { } by ? $"{by.Name} IS IN THE WAY" : null; break; }
                o.Slot = t; o.LeftTo = (-1, -1); o.Moved = false; _orders[u] = o; _behind.Remove(u); break;
            }
            if (why != null && _behind.ContainsKey(u)) _behind[u] = (o, why);
        }
    }
    /// The way of a soldier of a squad who is not under orders yet (`Leg` keeps those who are up from going down again).
    MarchLeg LegIn(Unit u, (int x, int y) slot, (int x, int y, int ox, int oy)? via, Grid k, byte[,] danger, HashSet<Unit> moving) { bool was = SquadPicked; SquadPicked = true; try { return Leg(u, slot, via, k, danger, moving); } finally { SquadPicked = was; } }
    static string And(List<string> l) => l.Count == 1 ? l[0] : string.Join(", ", l.SkipLast(1)) + " AND " + l[^1];
    /// "KRESS STAYS: FIRE ON THE WAY", or "KRESS (FIRE) AND NOX (BLEEDING) STAY". Up to three names, else how many: the cards name them.
    static string StayLine(IEnumerable<(Unit u, string why)> stay)
    {
        static string Short(string why) => why.StartsWith("BLEED") ? "BLEEDING" : why.Replace(" ON THE WAY", "").Replace("NO DOOR OR CLIMB LEADS THERE", "NO WAY");
        var all = stay.ToList(); var whys = all.Select(s => s.why).Distinct().ToList();
        if (all.Count > 3) return $"{all.Count} STAY: " + string.Join(", ", whys.Select(Short));
        return whys.Count > 1 ? And(all.Select(s => $"{s.u.Name} ({Short(s.why)})").ToList()) + " STAY" : And(all.Select(s => s.u.Name).ToList()) + (all.Count == 1 ? " STAYS: " + whys[0] : " STAY: " + (whys[0].StartsWith("BLEED") ? "BLEEDING" : whys[0]));
    }
    string BehindLine => StayLine(_behind.Select(b => (b.Key, b.Value.why)));

    // ══════════════════ giving it ══════════════════
    List<Unit> MarchSquad => CanMarch.Where(p => !StaysPut(p)).ToList();
    List<Unit> CanMarch => Players.Where(p => p.Alive && !p.Downed && p.CarriedBy == null && !(p == Vip && CaptiveLocked) && p.Mobility > 0).ToList();

    /// Left out of WHOLE SQUAD: while it is picked, a click on a soldier's card in the roster. It holds until the next one, or the mission is over.
    readonly HashSet<Unit> _stay = new();
    public bool Stays(Unit u) => SquadPicked && StaysPut(u) || _orders.Count > 0 && _behind.ContainsKey(u) || SquadPicked && CannotGo(u);
    /// Under the pointer: no safe way for them, and the others would go.
    bool CannotGo(Unit u) => _plan is { No: null, Squad: true } p && p.Stay.Any(s => s.u == u);
    bool StaysPut(Unit u) => _stay.Contains(u) && CanMarch.Any(p => !_stay.Contains(p));         // whoever was to go has fallen: then it means nobody
    void ToggleStay(Unit u)
    {
        if (!CanMarch.Contains(u)) return;
        if (!_stay.Remove(u)) { if (MarchSquad.Count < 2) { Note("SOMEBODY HAS TO GO", true); return; } _stay.Add(u); }
        Audio.Play("select"); _planKey = default;
    }
    public bool Goes(Unit u) => SquadPicked && MarchSquad.Contains(u) && !CannotGo(u);
    /// On the button, when a march of the squad leaves somebody here: how many of them go.
    public string MarchCount => MarchWaits && _orders.Values.Any(o => o.Squad) && _orders.Count + (AsideWaits ? 1 : 0) is var go && CanMarch.Count is var all && go < all ? $"{go}/{all}" : null;
    /// It holds from one order to the next, as a march is ordered again after every stop: so the chip and the card say it before anybody is picked.
    public bool LeftOut(Unit u) => MarchOpen && !AwakeInSight && CanMarch.Contains(u) && StaysPut(u);
    int Stayers => CanMarch.Count(StaysPut);
    public string StayTag => Stayers is > 0 and var n ? $"ALL BUT {n}" : null;
    public string StayHow => Stayers > 0 ? $"{StayWord[2..]}. CLICK THE CARD TO TAKE {(Stayers == 1 ? "THEM" : "ONE")} ALONG" : null;
    /// For the line at the pointer.
    string StayWord => CanMarch.Where(StaysPut).ToList() is { Count: > 0 } s ? s.Count == 1 ? $", {s[0].Name} STAYS" : $", {s.Count} STAY" : "";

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
        if (who.Count == 0) return null;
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
    public MarchPlan MarchDrawn => Phase != Phase.PlayerTurn || Ending != null ? null : _plan is { No: null } ? _plan : Standing();
    public MarchPlan MarchPointed => _plan;
    MarchPlan Standing()
    {
        if (_orders.Count == 0 || _walking) return null;
        long key = BoardKey(); if (key == _standKey) return _standing;
        _standKey = key; var k = Known(); var danger = Dangers(k); var moving = new HashSet<Unit>(_orders.Keys);
        _standing = new MarchPlan { Squad = _orders.Values.Any(o => o.Squad) };
        foreach (var (u, o) in _orders) if (Leg(u, o.Slot, o.Via, k, danger, moving) is { } l) _standing.Legs.Add(l);
        OneWay(k, danger, moving, _standing.Legs.Where(l => _orders[l.U] is { Squad: true, Via: null }).ToList());
        foreach (var l in _standing.Legs) MarkTurns(k, l, _orders[l.U].Squad);
        return _standing;
    }

    /// The line at the pointer (View3D.LevelLine).
    public string MarchLine(int x, int y)
    {
        if (_plan == null || (x, y) != (HoverX, HoverY)) return null;
        string who = _plan.Squad ? "SQUAD: " : "", what = _plan.ClimbTo >= 0 ? $"CLIMB TO {View3D.FloorName(_plan.ClimbTo)}" : (Grid.FloorAt(x) > 0 ? View3D.FloorName(Grid.FloorAt(x)) + "  " : "") + "MARCH";
        return _plan.No != null ? $"{who}NO MARCH, {_plan.No}" : $"{who}{what}, {(ThisTurn(_plan) ? "THIS TURN" : $"{_plan.Turns} {(_plan.Turns == 1 ? "TURN" : "TURNS")}{(IntoTheDark(_plan) ? " OR MORE" : "")}")}{(_plan.Squad ? StayWord : "")}{(_plan.Stay.Count == 0 ? "" : ", " + StayLine(_plan.Stay))}{(_plan.But == null ? "" : ", " + _plan.But)}{(WaitsFor(_plan) is { } w ? $", KEEPS NEAR {w.Name}, WHO HAS NO ACTION LEFT" : "")}";
    }

    /// SIGHTLINE_MARCHWAIT=0: the turn ends over a soldier a tile short of the zone, and the line at the pointer does not say whom the march will wait for.
    public static bool MarchWaitSays = true;
    /// Somebody has no action left and the pace (three tiles nearer than the last, at most) holds another back for them this turn.
    static Unit WaitsFor(MarchPlan p)
    {
        if (!MarchWaitSays || !p.Squad) return null;
        var spent = p.Legs.Where(l => l.U.ActionsLeft <= 0).OrderByDescending(l => l.Cost).FirstOrDefault();
        return spent != null && p.Legs.Any(l => l.U.CanAct && Math.Max(0, l.Cost - l.U.MoveBudget * l.U.ActionsLeft) < spent.Cost - 6) ? spent.U : null;
    }

    /// The turns are reckoned from the way alone. Where it leads onto ground nobody has scanned the squad goes slower, and waits for each other at a stair: that many, or more.
    static bool IntoTheDark(MarchPlan p) => Vision.Enabled && p.Legs.Any(l => l.Path.Any(t => Vision.At(t.x, t.y) == Vision.Unseen));

    /// SIGHTLINE_CLIMBNOW=0: a soldier sent up a stair or a ladder waits for MARCH ON, even where they can be up there this turn.
    public static bool ClimbNow = true;
    bool ThisTurn(MarchPlan p) => ClimbNow && !p.Squad && p.ClimbTo >= 0 && p.But == null && p.Turns == 1 && p.Legs[0] is { U: { CanAct: true } u, Slot: var to } && u == Selected && MoveCost != null && MoveCost[to.x, to.y] is > 0 and var c && (c <= u.MoveBudget || u.ActionsLeft >= 2);
    /// SIGHTLINE_MARCHOFF=0: with the squad picked a click beside the board does nothing and says nothing.
    public static bool MarchOffSays = true;
    /// A click on the board. True: it was about a march.
    bool MarchClick(int x, int y)
    {
        var p = OrderFor(x, y, out var goal, out var via); if (p != null && p.Goal != goal) (goal, via) = (p.Goal, null);
        if (p == null)                                      // a click on a wall is no order to one soldier either
        {
            if (SquadPicked && !_walking) Note("NO MARCH: " + (SeenUnitAt(x, y) is { Team: Team.Enemy } ? "A HOSTILE STANDS THERE" : "NOBODY CAN STAND THERE"), true);
            return SquadPicked;
        }
        if (Inp.GetTime() < _noShotUntil) { _noShotUntil = 0; return true; }
        if (p.No != null) { Note("NO MARCH: " + p.No, true); return true; }
        // a click on the arrow of a way up is no slip: whoever can be up there with what they have left goes now, and the turn goes on
        if (ThisTurn(p)) { _orders.Remove(p.Legs[0].U); _marchNote = null; IssueMove(p.Legs[0].Slot.x, p.Legs[0].Slot.y); return true; }
        _aside = null; _asideOrder = null;
        if (!p.Squad) _orders.Remove(p.Legs[0].U); else foreach (var u in _orders.Keys.Where(u => !StaysPut(u) || _orders[u].Squad).ToList()) _orders.Remove(u);
        foreach (var l in p.Legs) _orders[l.U] = new MarchOrder { Goal = goal, Slot = l.Slot, Via = via, Squad = p.Squad, Acts = l.U.ActionsLeft, Short = p.But?.StartsWith("SHORT") == true ? p.But : null };
        _behind.Clear(); foreach (var (u, why) in p.Stay) _behind[u] = (new MarchOrder { Goal = goal, Via = via, Squad = true, Acts = u.ActionsLeft }, why);
        SquadPicked = false; _squadWay.Clear(); _madeWay.Clear(); _wiresTold.Clear(); _wiresTold.UnionWith(_wiresKnown); _says = null; Remember();
        // nobody moves yet: a click just past the outline may have been meant as a move, and until MARCH ON it costs nothing to take it back
        _walkedTurn = -1; _walkEnd = -9; string set = (p.But == null || p.But.StartsWith("SHORT") ? "MARCH SET" : $"MARCH SET, {p.But}"); string rest = p.Stay.Count == 0 ? "" : ". " + StayLine(p.Stay); Note((p.Legs.Any(l => l.U.CanAct) ? set + ": MARCH ON WALKS IT, ESC CALLS IT OFF" : set + " FOR NEXT TURN, ESC CALLS IT OFF") + rest, false);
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
        Rejoin(); _walking = _ending = true; _walkedTurn = _turnCount; _walkSince = Inp.GetTime();
        return true;
    }

    /// The key that marched on a moment ago ends the turn once the march has stopped. With actions left it says so in the march's own line,
    /// and a second press on the heels of the first is the same press.
    bool MarchStoppedTooQuick => Noted && _noteBad && Inp.GetTime() < _armedAt + 0.8;

    /// Esc, a right click, or HALT.
    public bool CancelMarch()
    {
        if (_orders.Count == 0 && !SquadPicked) return false;
        bool any = _orders.Count > 0; ClearModes(); Drop();
        if (any) Note("MARCH CALLED OFF", false);
        return true;
    }
    void Drop() { _says = null; if (_walking) _walkEnd = Inp.GetTime(); _orders.Clear(); _behind.Clear(); _walking = _ending = SquadPicked = false; _standing = null; _standKey = 0; _aside = null; _asideOrder = null; }

    /// Something to know before going on, not a danger: the orders stand, and END TURN still reads MARCH ON.
    void PauseMarch(string why)
    {
        _walking = _ending = false; _walkEnd = Inp.GetTime(); _walkedTurn = -1; _standKey = 0;
        Note(why, true); _noteBy = Selected; LogMarch("March paused: ", why);
    }
    /// SIGHTLINE_MARCHTELLS=0: the squad turns round at a live wire, or hardly gets on in a narrow place, and says nothing.
    public static bool MarchTells = true;
    string _says; readonly HashSet<(int x, int y, int ox, int oy)> _wiresTold = new(); bool _wiresOff; int _paceTurn = -1, _paceLeft, _paceMen; Slow _slow;
    /// No reason to stop: it stands while they walk, and is there again when the next turn begins.
    void Tell(string s) { Note(s, false); _says = s; LogMarch("March: ", s); }
    enum Slow { No, Dark, Queue, Foot, File }              // what held them up this turn; the last of these is what is said
    /// A turn in which they hardly got on, and everybody had both actions for it: why.
    void TellPace()
    {
        if (!MarchTells || _paceTurn != _turnCount || _paceMen < 2 || _slow == Slow.No || _says != null || (_paceLeft - _orders.Values.Where(o => o.Squad).Sum(o => o.Left)) / 2 >= SlowTurn * _paceMen) return;
        Tell("A SLOW TURN: " + _slow switch { Slow.File => "ONE BEHIND THE OTHER IN A NARROW PASSAGE", Slow.Foot => "THEY WAIT BELOW TO GO UP TOGETHER", Slow.Queue => "THEY QUEUE AT THE WAY UP", _ => "NO LAST ACTION IS SPENT BESIDE UNSCANNED GROUND" });
    }
    /// SIGHTLINE_MARCHRELOAD=0: who has an action left when the march ends the turn and a gun half empty or worse goes on with it. Now that action, which is lost in any case, is a reload, and the march says so.
    public static bool MarchReload = true;
    void SpareReloads()
    {
        if (!MarchReload) return; var who = _orders.Keys.Where(u => u.CanAct && !u.IsVip && 2 * u.Ammo <= u.Weapon.Clip).ToList(); if (who.Count == 0) return;
        foreach (var u in who)
        {
            u.Ammo = u.Weapon.Clip; u.ActionsLeft--; Stats.RecordAction("RELOAD"); Fx.PopText(u.Pos + new Vector2(0, -30), "RELOAD", Pal.TxtDim, 18f);
        }
        Audio.Cue(Audio.GameEvent.Reload); string said = $"{string.Join(" AND ", who.Select(u => u.Name))} RELOADED WITH THE ACTION LEFT OVER"; if (_says == null) Tell(said); else LogMarch("March: ", said);
    }
    const int SlowTurn = 4;         // tiles a head
    /// One of these would go over a wire that was not known when the order was given: where it is, and by what they go instead.
    void TellWires(Grid k, byte[,] danger, HashSet<Unit> moving, List<MarchLeg> legs)
    {
        if (!MarchTells || _wiresKnown.All(_wiresTold.Contains)) return;
        foreach (var l in legs)
        {
            _wiresOff = true; MarchLeg free; try { free = Leg(l.U, l.Slot, _orders[l.U].Via, k, danger, moving); } finally { _wiresOff = false; }
            if (free == null || free.Cost >= l.Cost) continue; var at = (x: l.U.X, y: l.U.Y);
            foreach (var t in free.Path)
            {
                if (_wiresKnown.Where(w => !_wiresTold.Contains(w) && OnWay(w, at.x, at.y, t.x, t.y)).ToList() is { Count: > 0 } w)
                {
                    int tiles = Math.Max(1, (l.Cost - free.Cost) / 2); string Kind(int ax, int ay, int bx, int by) => IsLadder(k, ax, ay, bx, by) ? "LADDER" : "STAIR"; string other = null; var p = (x: l.U.X, y: l.U.Y);
                    foreach (var q in l.Path) { if (other == null && Math.Min(k.FloorAt(p.x), k.FloorAt(q.x)) == k.FloorAt(w[0].ox) && k.FloorAt(p.x) != k.FloorAt(q.x)) other = Kind(p.x, p.y, q.x, q.y); p = q; }
                    string wired = Kind(at.x, at.y, t.x, t.y); _wiresTold.UnionWith(_wiresKnown);
                    Tell($"LIVE WIRE ON THE {wired} TO {View3D.FloorName(k.FloorAt(w[0].x))}: THE MARCH GOES ROUND{(other == null ? "" : $" BY {(other == wired ? "ANOTHER" : "THE")} {other}")}, {tiles} {(tiles == 1 ? "TILE" : "TILES")} MORE. THE FIRST THROUGH IT LOSES {WireDmg} HP"); return;
                }
                at = t;
            }
        }
    }
    void LogMarch(string what, string why) => Stats.Log(_turnCount, (int)Team.Player, what + Spelled(why));
    /// A line of the march for the log: small letters, but names and the words of the HUD as they are written there.
    string Spelled(string why)
    {
        var words = Players.Concat(Enemies).Select(u => u.Name).Concat(new[] { "MARCH ON", "INTEL", "EVAC" }).Distinct().OrderByDescending(w => w.Length).ToList();
        return Regex.Replace(why.ToLowerInvariant(), $@"\b({string.Join("|", words.Select(w => Regex.Escape(w.ToLowerInvariant())))})\b", m => words.First(w => w.ToLowerInvariant() == m.Value));
    }

    /// `u` has something in reach: they leave the march and are the one in hand, and the others close up as far as this turn allows.
    readonly List<(Unit who, (int x, int y) at, int acts)> _atTask = new();       // this turn: with two charges on one floor there can be two of them
    void SetAside(Unit u, string what, (int x, int y) at)
    {
        if (what != "INTEL") _atTask.Add((u, at, u.ActionsLeft));
        (_asideFor, _asideWhat) = (at, what);
        bool pickup = what == "INTEL"; var o = _orders[u]; _orders.Remove(u);
        (_aside, _asideOrder, _asideActs) = (u, pickup ? o : null, u.ActionsLeft); Selected = u; _standKey = 0;
        string why = $"{what} IN REACH OF {u.Name}" + (pickup ? ". MARCH ON LEAVES IT" : MarchLeaves && _orders.Count > 0 && !_walking ? ". MARCH ON TAKES THE OTHERS" : "");
        if (_orders.Count > 0 && _orders.Keys.All(Unarmed)) { _orders.Clear(); _walking = _ending = false; _asideOrder = null; }     // nobody unarmed goes on alone
        Note(why, true); _noteBy = u; LogMarch("March: ", why);
    }

    /// Would `u` on this tile shut off what the one set aside was just told is in reach? Closing up behind them, two comrades could wall them in.
    bool ShutsOff(Unit u, int tx, int ty)
    {
        if (_aside is { CanAct: true } last && Shuts(last, _asideFor, _asideOrder != null)) return true;
        return MarchLeaves && _atTask.Any(t => t.who != _aside && t.who.CanAct && t.who.ActionsLeft == t.acts && Shuts(t.who, t.at, false));
        bool Shuts(Unit a, (int x, int y) at, bool pickup)
        {
            var (bx, by) = at;
            bool Gets(bool there)
            {
                if (!pickup && Grid.Near(a.X, a.Y, bx, by, 1)) return true;
                var m = Grid.CostMap(a.X, a.Y, (x, y) => there && (x, y) == (tx, ty) || !(there && (x, y) == (u.X, u.Y)) && KnownOccupied(x, y, a), out _, a.MoveBudget, CanTraverse(a), toll: (ax, ay, x, y) => WireShown(ax, ay, x, y) ? -1 : 0);
                if (pickup) return m[bx, by] > 0;
                for (int x = bx - 1; x <= bx + 1; x++) for (int y = by - 1; y <= by + 1; y++) if (Grid.InBounds(x, y) && Grid.FloorAt(x) == Grid.FloorAt(bx) && m[x, y] > 0 && (!MarchLeaves || Grid.Near(x, y, bx, by, 1))) return true;
                return false;
            }
            return !Gets(true) && Gets(false);
        }
    }

    void StopMarch(string why, string log = null)
    {
        if (_orders.Count == 0) return;
        SeeFoes();                                          // a glimpse on the way is told once
        foreach (var e in Enemies) if (e.Active && Spotted(e)) _told[e] = (_turnCount, e.X, e.Y);
        if (_orders.Values.Any(o => o.Squad) && Selected is { } s && Unarmed(s)) Selected = Foremost();
        Drop(); Note("MARCH STOPPED: " + why, true); if ((_ailShown = _ailWho) is { CanAct: true } ill) Selected = ill; _ailWho = null; _noteBy = Selected; _noteOf = _noteFoe; if (why.StartsWith("NEW CONTACT, ")) _contact = why; if (Phase == Phase.EnemyTurn && _noteFoe is { Active: true } came) _cameAt = CameAt(came);
        if (_noteFoe is { } foe && (Phase == Phase.PlayerTurn || _cameAt != null)) _glimpse = $"MARCH STOPPED: {foe.Name} WAS SEEN {(_cameAt != null ? "IN THEIR TURN" : "ON THE WAY")}{CameAt(foe)}, OUT OF SIGHT AGAIN";
        LogMarch("March stopped: ", log ?? (why.StartsWith("NEW CONTACT, ") ? "NEW CONTACT" : why));      // what they know of us changes while the note is up, and the log would contradict it
    }

    // ══════════════════ what stops it ══════════════════
    readonly Dictionary<Unit, (int x, int y, AlertLevel a)> _mkFoes = new(); readonly Dictionary<Unit, int> _mkHp = new();
    readonly HashSet<int> _mkHeard = new(); readonly HashSet<(int, int)> _mkNear = new(); bool _mkHidden; readonly HashSet<Unit> _mkHurt = new(); int _waitTold = -1;

    /// Whoever has been seen, where and how: seeing them again there is no news.
    void SeeFoes() { foreach (var e in Enemies) if (Spotted(e)) _mkFoes[e] = (e.X, e.Y, e.Alert); }

    /// SIGHTLINE_MARCHAILS=0: of somebody who burns the march says IS HURT once and then IS HIT every turn, and of one who burned when the order was given nothing but that. Now it says what it is, what
    /// it costs and who can help, once for each fire, and once more when the next of it brings them down.
    public static bool MarchAils = true;
    readonly Dictionary<Unit, int> _ailTold = new(), _ailLost = new();      // 1: told, 2: and that they go down; HP lost to it since `Remember`
    static bool Falls(Unit u) => u.HasStatus(StatusKind.Burning) && u.Hp <= Unit.BurnDamage;
    Unit _ailWho, _ailShown;      // whom the news is about, and whom the note on show is about: they are in hand when the turn opens
    string AilNews(Unit u)
    {
        bool Due(Unit p) => Ails(p) && _ailTold.GetValueOrDefault(p) < (Falls(p) ? 2 : 1);
        if (!Due(u)) return null;
        // all of them in one breath, whoever is about to go down first
        var all = CanMarch.Where(p => p != u && Due(p) && (p.HasStatus(StatusKind.Burning) || !_mkHurt.Contains(p))).Prepend(u).OrderBy(p => Falls(p) ? 0 : 1).ToList();
        foreach (var p in all) _ailTold[p] = Falls(p) ? 2 : 1;
        _ailWho = all[0]; return AilLine(all[0]) + string.Concat(all.Skip(1).Select(p => $". {p.Name} {(!p.HasStatus(StatusKind.Burning) ? "BLEEDS" : Falls(p) ? "BURNS AND GOES DOWN" : "BURNS")} TOO"));
    }
    /// Somebody who can patch them this turn: from where they stand, or after one walk.
    Unit MedicFor(Unit u)
    {
        bool fresh = Phase == Phase.EnemyTurn;         // theirs is not over, and the next turn opens with all actions
        bool Gets(Unit m)
        {
            int acts = fresh ? 2 : m.ActionsLeft; if (acts < 1 || CanPatch(m, u)) return acts >= 1; if (acts < 2) return false;
            var c = Grid.CostMap(m.X, m.Y, (x, y) => KnownOccupied(x, y, m), out _, m.MoveBudget, CanTraverse(m));
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if (Grid.InBounds(u.X + dx, u.Y + dy) && c[u.X + dx, u.Y + dy] > 0 && Grid.Near(u.X + dx, u.Y + dy, u.X, u.Y, 1)) return true;
            return false;
        }
        return Players.Where(m => m != u && m.Alive && !m.Downed && m.CarriedBy == null && m.Ability == AbilityKind.Heal && m.AbilityCd == 0)
            .OrderBy(m => m.HasSpec(Spec.FieldSurgeon) ? 0 : 1).ThenBy(m => CanPatch(m, u) ? 0 : 1).FirstOrDefault(Gets);
    }
    /// Who, what it does to them, and what can be done about it.
    string AilLine(Unit u)
    {
        bool burns = u.HasStatus(StatusKind.Burning); int turns = u.Statuses.Where(s => s.Kind == (burns ? StatusKind.Burning : StatusKind.Bleed)).Max(s => s.Turns);
        string more = turns == 1 ? "1 TURN MORE" : $"{turns} TURNS MORE", what = !burns ? $"BLEEDS: -{Unit.BleedDamage} HP A TILE, {more}. LET THEM STAND STILL"
            : Falls(u) ? "BURNS AND GOES DOWN AS THE NEXT TURN BEGINS" : $"BURNS: -{Unit.BurnDamage} HP A TURN, {more}";
        string help = u.Hp < u.MaxHp && MedicFor(u) is { } medic ? $". {medic.Name} CAN {(medic.HasSpec(Spec.FieldSurgeon) ? "STOP IT" : "PATCH THEM UP")}" : "";
        return $"{u.Name} {what}{(burns && (Grid.IsFire(u.X, u.Y) || Grid.IsVent(u.X, u.Y)) ? ". GET THEM OFF THE HOT GROUND" : "")}{help}";
    }
    static bool Ails(Unit u) => u.HasStatus(StatusKind.Bleed) || u.HasStatus(StatusKind.Burning);
    /// What the player knew when the order was given is no news.
    void Remember()
    {
        Vision.Refresh(Grid, Players); RefreshContacts();
        SeeFoes(); _calm.Clear();
        _mkHp.Clear(); foreach (var p in Players) if (p.Alive) _mkHp[p] = p.Hp;
        _mkHurt.Clear(); _mkHurt.UnionWith(Players.Where(Ails)); _ailLost.Clear();
        _mkHeard.Clear(); _mkHeard.UnionWith(_heard); _mkHidden = SquadConcealed;
        _mkNear.Clear(); foreach (var (x, y, _, _) in InReach()) _mkNear.Add((x, y));
    }

    /// Tasks and pickups somebody who marches can have this turn, and who: the nearest who can get there in one action and, at a task,
    /// has another one for the work. Not what lies on their way. The task they are sent to counts once somebody stands at it.
    IEnumerable<(int x, int y, string what, Unit who)> InReach()
    {
        var want = View3D.Wanted(this).ToList(); if (HasTerminal && HackedThisTurn) want.RemoveAll(b => (b.x, b.y) == Terminal);      // nothing to do there before the next turn
        if (want.Count == 0 || _orders.Count == 0) yield break;
        var k = Known(); var danger = Dangers(k); var all = new HashSet<Unit>(_orders.Keys);     // what they pass over is taken in passing
        foreach (var (u, o) in _orders) if (Leg(u, o.Slot, o.Via, k, danger, all) is { } l) want.RemoveAll(b => b.what == "INTEL" && l.Path.Contains((b.x, b.y)));
        if (want.Count == 0) yield break;
        var maps = _orders.Keys.Where(u => !u.IsVip && u.Carrying == null && u.CanAct).Select(u => (u, m: (MarchLeaves ? Grid : k).CostMap(u.X, u.Y, (x, y) => KnownOccupied(x, y, u), out _, u.MoveBudget, CanTraverse(u), toll: (ax, ay, bx, by) => WireShown(ax, ay, bx, by) ? -1 : 0))).ToList();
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
                    for (int x = b.x - 1; x <= b.x + 1; x++) for (int y = b.y - 1; y <= b.y + 1; y++) if (k.InBounds(x, y) && k.FloorAt(x) == k.FloorAt(b.x) && m[x, y] >= 0 && (!MarchLeaves || Grid.Near(x, y, b.x, b.y, 1))) c = Math.Min(c, m[x, y]);
                if (c < best) (best, who) = (c, u);
            }
            if (who != null) yield return (b.x, b.y, b.what, who);
        }
    }

    /// The awake it has stopped for this turn, and where they stood. An order given again walks past the same gap without a word, as long as nobody comes to
    /// rest in that one's sight; and whoever watches a lane is news every time.
    readonly Dictionary<Unit, (int turn, int x, int y)> _told = new();
    bool Told(Unit e) => MarchClose && Phase == Phase.PlayerTurn && !e.OnOverwatch && _told.TryGetValue(e, out var t) && t == (_turnCount, e.X, e.Y);
    bool Passing(Unit e) => e.Active && _anims.Count > 0 && Told(e);
    bool InToldSight(Grid k, int x, int y) => _told.Any(t => t.Key.Alive && t.Value.turn == _turnCount && Told(t.Key) && k.CanSee(t.Value.x, t.Value.y, x, y));

    /// The first thing that has happened since `Remember`, all of it public: hostiles the picture shows, the squad's own state, the
    /// floors it hears. Null: nothing.
    string News()
    {
        _noteFoe = _noteGun = null;
        foreach (var a in _anims) if (a is ShotAnim s && (s.A.Team == Team.Player || s.D.Team == Team.Player)) { if (s.A.Team == Team.Enemy) _noteGun = s.A; return s.D.Team == Team.Player ? $"{s.D.Name} IS SHOT AT{(s.A.Team == Team.Player ? "" : Vision.Shows(s.A) ? $" BY {s.A.Name}" : " FROM OUT OF SIGHT")}" : "SHOTS FIRED"; }
        foreach (var p in Players)
        {
            if (!_mkHp.TryGetValue(p, out int hp)) continue;
            if (!p.Alive) return $"{p.Name} IS LOST"; if (p.Downed && hp > 0) return $"{p.Name} IS DOWN"; if (p.Hp >= hp) continue;
            if (!MarchAils || p.Hp + _ailLost.GetValueOrDefault(p) < hp || !Ails(p) && !_ailTold.ContainsKey(p)) return $"{p.Name} IS HIT";
            if (AilNews(p) is { } ails) return ails; _mkHp[p] = p.Hp; _ailLost.Remove(p);         // the same fire as before
        }
        foreach (var e in Enemies)
        {
            if (!Spotted(e) || Passing(e)) continue;
            if (Runs(e) && _mkFoes.ContainsKey(e)) continue;        // it was in sight when the order was given, or has stopped it once. Its shot is news above
            _noteFoe = e;
            // in their turn it may have come and gone: the LAST SEEN mark is then all there is to look at
            if (e.Active) return Phase == Phase.EnemyTurn ? $"{e.Name} CAME INTO SIGHT IN THEIR TURN{CameAt(e)}" : Runs(e) ? $"{e.Name} IN SIGHT, FLEEING" : "HOSTILE IN SIGHT";
            if (!_mkFoes.TryGetValue(e, out var m)) return Contact(e.Alert);
            if (m.a != e.Alert) return "THEY HAVE NOTICED SOMETHING";
            if ((m.x != e.X || m.y != e.Y) && Bothers(e, m.x, m.y) is { } how) return how;
        }
        _noteFoe = null;
        if (_mkHidden && !SquadConcealed) return "NO LONGER CONCEALED";
        foreach (int f in _heard) if (!_mkHeard.Contains(f)) return $"HEARD ON {(f == 0 ? "THE GROUND FLOOR" : f == Atlas.Top ? "THE ROOF" : $"FLOOR {f}")}";
        return null;
    }

    /// SIGHTLINE_MARCHCALM=0: a hostile who knows nothing stops the march again for every step it takes in sight.
    public static bool MarchCalm = true;
    const int ComesNearer = 4;
    readonly HashSet<(Unit e, int x, int y)> _calm = new();     // looked at on this tile, and no news
    /// One who sleeps and has been told of has moved. That is news when it has come this much nearer, or when the way now leads through its
    /// sight and did not before. Null: the march goes on. It never walks up to one (`Dangers`), and one who notices something always stops it.
    string Bothers(Unit e, int tx, int ty)
    {
        if (!MarchCalm || e.Alert != AlertLevel.Unaware) return "A PATROL IS MOVING";
        float Off(int x, int y) => Players.Where(p => p.Alive && p.CarriedBy == null).Min(p => Util.TileDist(p.X, p.Y, x, y));
        if (Off(tx, ty) - Off(e.X, e.Y) >= ComesNearer) return $"{e.Name} COMES NEARER";
        if (_calm.Contains((e, e.X, e.Y))) return null;
        var k = Known(); var danger = Dangers(k); var moving = new HashSet<Unit>(Players); int r = SquadConcealed ? AlertRange + 1 : SightRange;
        bool Sees(int ex, int ey, (int x, int y) t) => Util.TileDist(ex, ey, t.x, t.y) <= r && k.CanSee(ex, ey, t.x, t.y);
        foreach (var (u, o) in _orders)
        {
            if ((u.X, u.Y) == o.Slot) continue; if (Leg(u, o.Slot, o.Via, k, danger, moving) is not { } l) return $"{e.Name} IS NEAR THE WAY";
            var way = l.Path.Where((_, i) => l.Cum[i] <= u.MoveBudget * 4).ToList();        // this turn and the next
            if (way.Any(t => Sees(e.X, e.Y, t)) && !way.Any(t => Sees(tx, ty, t))) return $"{e.Name} IS NEAR THE WAY";
        }
        _calm.Add((e, e.X, e.Y)); return null;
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
        if (News() is { } why) { HaltWalk(); StopMarch(why); }
    }
    /// In the second round of a march everybody has one action left, and whoever goes first spends it: a contact found them in front with nothing left, and the walk went on to its end, towards it. To keep that
    /// action back costs half the pace (nobody can be both in front and behind the others). So the walk ends where the hostile comes into sight, in cover if there is some two steps on, and the last action of whoever
    /// is foremost ends in cover if that costs two tiles at most. SIGHTLINE_MARCHHALTS=0: on to the end of the walk.
    public static bool MarchHalts = true;
    const int HaltCover = 2;
    void HaltWalk()
    {
        if (!MarchHalts || Phase != Phase.PlayerTurn || _noteFoe is not { } foe || _anims.FirstOrDefault(a => a is MoveStepAnim) is not MoveStepAnim { Unit: { Team: Team.Player } u } || !OnMarch(u)) return;
        var steps = _anims.OfType<MoveStepAnim>().Where(a => a.Unit == u).ToList(); int end = -1;
        for (int i = 0; i < steps.Count && (end < 0 || i <= HaltCover); i++)
        {
            int x = steps[i].Tx, y = steps[i].Ty; if (IsOccupiedByOther(x, y, u) || Grid.IsFire(x, y) || Grid.IsVent(x, y) || Neck(Grid, x, y) || Gate(Grid, x, y)) continue;
            bool cover = Grid.GetCover(x, y, foe.X, foe.Y).Level > 0; if (end < 0 || cover) end = i; if (cover) break;
        }
        if (end >= 0) foreach (var a in steps.Skip(end + 1)) _anims.Remove(a);
    }

    // ══════════════════ walking ══════════════════
    /// Once a frame in the player's turn with nothing moving. True: a stretch was ordered, or the turn ended.
    bool MarchTick()
    {
        if (_tickTurn != _turnCount)
        {
            _tickTurn = _turnCount; _standKey = 0; _calm.Clear();
            _aside = null; _asideOrder = null; _atTask.Clear();
            foreach (var (u, o) in _orders) { o.Acts = u.ActionsLeft; o.Moved = false; }
            foreach (var (u, b) in _behind) b.o.Acts = u.ActionsLeft; Rejoin();
            if (_orders.Count > 0 && Halted()) return false;
            if (_says != null && _orders.Count > 0 && !_walking) Note(_says, false); _says = null;
        }
        if (Targeting) SquadPicked = false;
        if (_marchNote != null && !_walking)                 // read, and something else done since
        {
            int acts = Players.Sum(p => p.ActionsLeft); if (_noteActs < 0) _noteActs = acts; else if (acts < _noteActs) _marchNote = null;
        }
        if (_aside != null && !_walking && _aside.ActionsLeft != _asideActs) { _aside = null; _asideOrder = null; _walkedTurn = -1; }      // they have done something: whoever waited behind them can go on
        if (_behind.Count > 0) foreach (var u in _behind.Keys.Where(u => u.ActionsLeft != _behind[u].o.Acts || OnMarch(u)).ToList()) _behind.Remove(u);       // told to do something else, too
        if (_orders.Count == 0) { _walking = false; SeeFoes(); return false; }
        foreach (var u in _orders.Keys.ToList())
            if (!u.Alive || u.Downed || !Players.Contains(u) || u.ActionsLeft != _orders[u].Acts) _orders.Remove(u);      // it was told to do something else
        if (!_walking) return false;
        if (Halted()) return false;
        // they burned when the order was given: once, before anybody walks. Who bleeds stays, and the order has said so
        if (MarchAils && CanMarch.Find(u => u.HasStatus(StatusKind.Burning) && _ailTold.GetValueOrDefault(u) < (Falls(u) ? 2 : 1)) is { } burns) { PauseMarch(AilNews(burns) + ". MARCH ON WALKS ON"); Selected = _noteBy = _ailWho; _ailWho = null; return false; }
        if (Stretch()) return true;
        return _walking && WalkDone();       // not when it has just paused or stopped
    }

    bool Halted()
    {
        Vision.Stamp = _turnCount; Vision.Refresh(Grid, Players); RefreshContacts();
        var why = News();
        foreach (var u in _ailTold.Keys.Where(u => !Ails(u)).ToList()) _ailTold.Remove(u);
        if (why == null && (MarchAils ? CanMarch : _orders.Keys.ToList()).Find(u => Ails(u) && !_mkHurt.Contains(u) && !(MarchAils && _ailTold.ContainsKey(u))) is { } hurt) { why = MarchAils ? AilNews(hurt) : $"{hurt.Name} IS HURT"; }
        if (why != null) { StopMarch(why); return true; }
        foreach (var (x, y, what, who) in InReach().ToList()) if (_orders.ContainsKey(who) && _mkNear.Add((x, y))) { SetAside(who, what, (x, y)); break; }
        if (_aside != null && !_walking && _orders.Count > 0 && Arrived()) _orders.Clear();
        return _orders.Count == 0;
    }

    /// SIGHTLINE_MARCHLONE=0: whoever is held back so that the squad stays together, and stands on the way of the others, runs on with all they have. With one of the squad
    /// out of actions that left somebody alone at the far end. Now they make way only as far as the slowest allows.
    public static bool MarchLone = true;
    /// SIGHTLINE_MARCHMEET=0: two who want past each other in a passage make room only in a turn in which nobody else has moved either.
    public static bool MarchMeet = true;
    /// SIGHTLINE_MARCHLANDING=0: over several floors the foremost runs on with all they have, two floors ahead of the others, and meets whoever is up there while the last still stand below.
    /// Now nobody takes a stair or a ladder that puts them two ahead of half the squad. Two ahead of the very last costs a turn in four: a whole squad does not fit round
    /// one stair, and everybody would wait there for the sixth in the queue. When nobody could move otherwise it does not hold.
    public static bool MarchLanding = true;
    /// SIGHTLINE_MARCHLEAVES=0: a task counts as in reach by a guess at unscanned ground, or from two levels below it, and MARCH ON may walk the others into the way of whoever was
    /// named. Now it is what the outline of their move shows.
    public static bool MarchLeaves = true;
    /// SIGHTLINE_MARCHATONCE=0: that somebody who does not march blocks the way of those who do is said only when nobody can take another step, turns later or never.
    public static bool MarchAtOnce = true;
    /// Ways between floors that are still to go from index `i` of this walk on.
    static int Landings(Grid k, MarchLeg l, int i)
    {
        int n = 0, f = k.FloorAt(i < 0 ? l.U.X : l.Path[i].x); for (int j = i + 1; j < l.Path.Count; j++) if (k.FloorAt(l.Path[j].x) is var on && on != f) { n++; f = on; }
        return n;
    }
    /// SIGHTLINE_MARCHFILE=0: in a passage one tile wide the squad creeps. In single file six of them are five tiles long, so the foremost stood still for the last one, and everybody behind for the
    /// foremost: two to four tiles a turn. Now the three tiles by which the foremost may be ahead are counted from where the file ends. Not on the way to a stair, where they have to come together anyway.
    public static bool MarchFile = true;
    /// How many of them go one behind another: those who come through such a place with their next action, but the first.
    int InFile(Grid k, List<MarchLeg> squad)
    {
        if (!MarchFile) return 0;
        return Math.Max(0, squad.Count(l => Enumerable.Range(0, l.Path.Count).TakeWhile(i => l.Cum[i] <= l.U.MoveBudget).Any(i => Neck(k, l.Path[i].x, l.Path[i].y))) - 1);
    }
    bool _kept;             // somebody waits for the others, or for the action it takes to get off a landing: not the same as no way on
    /// One action of one soldier: whoever has most left (at a stair: whoever is foremost), the foremost of those first, so that the way is free for the next.
    bool Stretch()
    {
        var k = Known(); var danger = Dangers(k); var moving = new HashSet<Unit>(_orders.Keys);
        _kept = false; var legs = new List<MarchLeg>(); var mates = new HashSet<Unit>(Players); Unit slow = null; int more = 0; var lost = new List<(Unit u, string why)>();
        foreach (var (u, o) in _orders)                      // who stands on another's place has it
            if (o.Squad && (u.X, u.Y) != o.Slot && _orders.Values.FirstOrDefault(q => q.Squad && q.Slot == (u.X, u.Y)) is { } q) (o.Slot, q.Slot) = (q.Slot, o.Slot);
        // two who want past each other, or one who has to pass somebody who is there already: they trade places instead
        for (int i = 0; i < _orders.Count; i++)
            foreach (var (u, o) in _orders)
            {
                if (!o.Squad || Leg(u, o.Slot, o.Via, k, danger, moving) is not { } l) continue;
                foreach (var t in MarchClear ? Crossed(l).ToList() : l.Path)      // a corner taken stops them as well: two who stand there for good boxed in whoever came up last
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
                foreach (var t in Places(k, o.Goal, 12, o.Via != null, danger, moving, null, o.Squad && _orders.Count > 1).OrderBy(t => Util.TileDist(t.x, t.y, o.Goal.x, o.Goal.y)))
                    if (!_orders.Any(q => q.Key != u && q.Value.Slot == t) && Leg(u, t, o.Via, k, danger, moving) is { } other) { l = other; o.Slot = t; break; }
            // one of ours stands in a narrow place and will be gone: wait behind them, do not walk round the house or give up
            if (k.IsFloor(o.Slot.x, o.Slot.y) && danger[o.Slot.x, o.Slot.y] == 0 && Leg(u, o.Slot, o.Via, k, danger, mates) is { } queue && (l == null && (u.X, u.Y) != o.Slot || l?.Cost > queue.Cost + Detour)) l = queue;
            if (l == null)
            {
                var open = Leg(u, o.Slot, o.Via, k, null, new HashSet<Unit>(_orders.Keys)); bool hot = open != null && Crossed(open).Any(t => danger[t.x, t.y] != 0);
                if (MarchPart) { lost.Add((u, hot ? DangerOn(open, danger) : _wiresKnown.Count > 0 ? "NO WAY BUT A LIVE WIRE" : "NO WAY ON")); continue; }
                StopMarch(hot ? DangerOn(open, danger) : _wiresKnown.Count > 0 ? "NO WAY BUT A LIVE WIRE" : $"NO WAY ON FOR {u.Name}. SEND THEM ANOTHER WAY");
                return false;
            }
            legs.Add(l);
        }
        if (lost.Count > 0)
        {   // the others go on, if there are any with a gun: said once, before another step
            if (!legs.Any(l => !Unarmed(l.U) && (l.U.X, l.U.Y) != _orders[l.U].Slot)) { StopMarch(lost[0].why == "NO WAY ON" ? $"NO WAY ON FOR {lost[0].u.Name}. SEND THEM ANOTHER WAY" : lost[0].why); return false; }
            foreach (var (u, why) in lost) { if (_orders[u].Squad) _behind[u] = (_orders[u], why); _orders.Remove(u); }
            PauseMarch(StayLine(lost) + ". MARCH ON TAKES THE OTHERS"); return false;
        }
        // they would queue behind somebody who does not march and so never makes room: said before the walk, once a turn for each
        if (MarchAtOnce)
            foreach (var l in legs)
            {
                if (InTheWayOf(l, Players.Where(p => !OnMarch(p) && p.CanAct && !(p == Vip && CaptiveLocked)), _ => false) is not { } by || _wayTold == (_turnCount, by)) continue;
                int i = l.Path.FindIndex(t => t == (by.X, by.Y)); if (i >= 0 && l.Cum[i] > 2 * l.U.MoveBudget) continue;          // next turn is soon enough: they may be gone by then
                _wayTold = (_turnCount, by); bool task = by == _aside && _marchNote != null;
                PauseMarch(task ? $"{_asideWhat} IN REACH OF {by.Name}, WHO IS IN THE WAY OF {l.U.Name}. MOVE {by.Name} FIRST" : $"{by.Name} IS IN THE WAY OF {l.U.Name}. MOVE {by.Name} FIRST"); Selected = _noteBy = by; return false;
            }
        TellWires(k, danger, moving, legs); OneWay(k, danger, moving, legs.Where(l => _orders[l.U] is { Squad: true, Via: null }).ToList(), true);
        foreach (var l in legs)
        {
            var o = _orders[l.U];
            if (o.LeftTo == o.Slot && l.Cost > o.Left + Detour && l.Cost - o.Left > more) (slow, more) = (l.U, l.Cost - o.Left);
            (o.Left, o.LeftTo) = (l.Cost, o.Slot);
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
        bool flow = squad.Any(l => ClimbsNow(k, l));
        if (_paceTurn != _turnCount) { bool fresh = squad.Count > 1 && squad.All(l => l.U.ActionsLeft > 1 && l.Cost > 24); (_paceTurn, _paceMen, _paceLeft, _slow) = (_turnCount, fresh ? squad.Count : 0, squad.Sum(l => l.Cost), Slow.No); }
        void Slower(Slow why) { if (why > _slow) _slow = why; }
        int file = InFile(k, squad); if (file > 1) Slower(Slow.File); if (flow) Slower(Slow.Queue);
        int last = squad.Count == 0 ? 0 : Math.Max(0, squad.Max(l => l.Cost - l.U.MoveBudget * (flow ? l.U.ActionsLeft : Math.Min(1, l.U.ActionsLeft))) - 6 - (flow || squad.Exists(l => Landings(k, l, -1) > 0) ? 0 : 2 * file));
        // and nobody unarmed passes the foremost gun, unless they stand in the way of everybody
        int gun = squad.Where(l => !Trails(l.U)).Select(l => l.Cost).DefaultIfEmpty(0).Min() + 2;
        // into the dark nobody passes the first of those who are made for it. In the queue at a stair the foremost still goes first
        int front = MarchRank ? squad.Select(l => Rank(l.U)).DefaultIfEmpty(9).Min() : 0; if (front > 1) front = 0;      // nobody fit to go first: the next best gun, if there is one
        int point = MarchPoint && !flow && squad.Any(IntoTheDark) ? squad.Where(l => Rank(l.U) == front).Select(l => l.Cost).DefaultIfEmpty(0).Min() + 2 : 0;
        bool Behind(Unit u) => point > 2 && _orders[u].Squad && Rank(u) != front;
        // onto a floor nobody has scanned: who can be up there and off the landing this turn, who next turn
        foreach (var l in squad) { FindLanding(k, l); if (l.Over >= 0) _darkLandings[l.Path[l.Over]] = _turnCount; }
        int rear = MarchLanding && Atlas.Tall ? squad.Select(l => Landings(k, l, -1)).OrderByDescending(n => n).Skip(squad.Count / 2 - 1 is > 0 and var half ? half : 0).DefaultIfEmpty(0).First() - 1 : 0; bool TooHigh(MarchLeg l, int i) => rear > 0 && _orders[l.U].Squad && Landings(k, l, i) < rear;
        var now = squad.Where(l => UpThisTurn(k, danger, l, false) && !TooHigh(l, l.Over)).ToList(); var free = now.Where(l => UpThisTurn(k, danger, l, true)).ToList(); var next = squad.Where(l => now.Contains(l) || UpNextTurn(k, l)).ToList();
        (int x, int y) At(MarchLeg l) => l.Path[l.Over];
        // one gun up there and the others follow as they stand, or every floor costs a turn more; only the unarmed go on waiting for all
        bool Held(MarchLeg l) => Rank(l.U) > 2 || Rank(l.U) > 0 && !Players.Any(p => p.Alive && !p.Downed && Rank(p) <= 1 && SamePlace(k, (p.X, p.Y), At(l)));
        int Turn(MarchLeg l) => MarchRank && free.Contains(l) ? Held(l) ? Rank(l.U) : 0 : 4;
        bool AfterOthers(MarchLeg l) => MarchRank && l.Over >= 0 && _orders[l.U].Squad && Held(l) && free.Any(q => q != l && Rank(q.U) < Rank(l.U) && SamePlace(k, At(q), At(l)));
        // MarchTogether: alone, and a turn later that would be different
        bool Waits(MarchLeg l, int pass)
        {
            if (l.Over < 0 || !_orders[l.U].Squad || pass > 3) return false;
            if (!MarchTogether) return false;
            int There() => Players.Count(p => p != l.U && p.Alive && !p.Downed && p.CarriedBy == null && !Unarmed(p) && SamePlace(k, (p.X, p.Y), At(l)));
            bool Soon(List<MarchLeg> of) => of.Any(q => q != l && !Unarmed(q.U) && SamePlace(k, At(q), At(l)));
            // whoever comes second has to get past the first, who may have no action left to make room with
            var with = now.Where(q => After(k, q, -1, q.U.ActionsLeft) > q.Clear || q.Clear == q.Path.Count - 1).ToList();
            if (MarchFoot) with = with.Where(q => q.U.CanAct && (MarchPacked > 0 && q.U.ActionsLeft > 1 && q.Cum[q.Clear] <= q.U.MoveBudget + MarchPacked || After(k, q, -1, 1) is var one && (one > q.Clear || one >= q.Clear && q.Clear == q.Path.Count - 1))).ToList();
            return There() == 0 && !Soon(with) && Soon(next);
        }
        var lead = now.Where(q => _orders[q.U].Squad).OrderBy(Turn).ThenBy(q => q.Cost).FirstOrDefault();       // who would go up first
        bool atFoot = MarchFoot && lead != null && Waits(lead, 0);
        bool InWay(Unit u) => legs.Any(q => q.U != u && q.Path.Contains((u.X, u.Y)));
        if (MarchRank && flow && MakeWay(k, danger, next)) return true;
        // last of all, whoever is held back and stands where another has to pass moves up out of the way
        // while the first waits at the foot, who can still get up this turn queues before who cannot
        foreach (int pass in new[] { 0, 1, 2, 3, 4 })
        foreach (var l in legs.Where(l => l.U.CanAct && l.Path.Count > 0).OrderByDescending(l => flow ? 0 : l.U.ActionsLeft).ThenBy(l => Trails(l.U)).ThenBy(Turn).ThenBy(l => atFoot && !now.Contains(l)).ThenBy(l => Behind(l.U)).ThenBy(l => l.Cost))
        {
            // the last two: whoever was to go first cannot get past, and nobody else can still get up and off the landing, so one may stand on it until the
            // next turn; and then nobody has moved at all, and the next turn would be the same
            if (pass == 3 && !_orders[l.U].Squad || pass == 4 && (l.Over < 0 || l.U.ActionsLeft < 2 || _orders.Values.Any(q => q.Moved))) continue;
            if (pass < 3 && AfterOthers(l)) continue;        // a better one to go first can still go this turn: not a step until then, or the action it costs is missing on the stair
            var u = l.U; var o = _orders[u]; int hold = o.Squad && (pass != 2 || MarchLone) ? last : 0; bool tail = o.Squad && Trails(u) && gun > 2;
            if (pass == 2 && !InWay(u)) continue;
            if (pass == 1 && (!tail || !squad.Any(q => !Trails(q.U) && q.U.CanAct) || squad.Any(q => !Trails(q.U) && _orders[q.U].Moved))) continue;
            if (pass != 1 && tail) hold = Math.Max(hold, gun);
            if (pass == 0 && Behind(u)) hold = Math.Max(hold, point);
            // whoever may go up goes as far as it takes to stand clear of the landing, or those who were to be up there together are not
            if (MarchTogether && flow && !tail && l.Clear >= 0)
            {
                int room = l.Clear; while (room < l.Path.Count - 1 && (Gate(k, l.Path[room].x, l.Path[room].y) || KnownOccupied(l.Path[room].x, l.Path[room].y, u))) room++;
                hold = Math.Min(hold, l.Cost - l.Cum[Math.Min(room + 2, l.Path.Count - 1)]);        // two tiles on, and the next one has somewhere to stand
            }
            var way = new HashSet<(int, int)>(l.Path); bool ladder = false; var at = (x: u.X, y: u.Y);
            foreach (var t in l.Path) { ladder |= k.FloorAt(at.x) != k.FloorAt(t.x) && IsLadder(k, at.x, at.y, t.x, t.y); at = t; }
            // the real floor under this one action, exactly what the move range shows, minus the danger
            var cost = Grid.CostMap(u.X, u.Y, (x, y) => KnownOccupied(x, y, u) || Shut(danger, u, x, y), out var from, u.MoveBudget, CanTraverse(u),
                                    toll: (ax, ay, bx, by) => WireShown(ax, ay, bx, by) || !ladder && IsLadder(k, ax, ay, bx, by) || (l.Way ?? o.Via) is { } v && Math.Min(k.FloorAt(ax), k.FloorAt(bx)) == k.FloorAt(v.ox) && !OnWay(v, ax, ay, bx, by) ? -1 : 0);
            bool waits = Waits(l, pass);
            // the last action is for what the first one shows: it does not go up to ground nobody has scanned, unless somebody has to get past
            bool keeps = MarchClose && u.ActionsLeft == 1 && pass < 2 && Vision.Enabled && !(flow && Neck(k, u.X, u.Y)), kept = false;
            bool Blind(int i) => keeps && !(l.Over >= 0 && i >= l.Over) && !(MarchWaitSays && EvacZone.Contains(l.Path[i])) && BesideTheDark(k, l.Path[i].x, l.Path[i].y) && (kept = true); if (waits) Slower(Slow.Foot);
            bool high = rear > 0 && !(pass >= 3 && !_orders.Values.Any(q => q.Moved));
            bool flees = MarchPart && danger[u.X, u.Y] == Shells;        // out from under the shells whatever the pace of the others
            bool May(int i) => (l.Cost - l.Cum[i] >= hold || flees && l.Path.Take(i - 2).All(t => danger[t.x, t.y] != 0)) && !(waits && i >= l.Over) && !(high && TooHigh(l, i) && (kept = true));
            // on the ladder head, in the doorway or the passage before it nobody ends up whom somebody who can still get up would have to pass
            bool Needed((int x, int y) t) => MarchClear && o.Squad && pass < 3 && now.Any(q => q != l && q.U.CanAct && q.Path.Contains(t));
            // and the sharpshooter does not walk into the passage before those who are to go first
            bool Before(int i) => MarchRank && flow && l.Over >= 0 && o.Squad && pass < 3 && Rank(u) > 1 && Held(l) && i < l.Over && next.Any(q => Rank(q.U) <= 1 && q.U.CanAct && q.Path.IndexOf(l.Path[i]) is >= 0 and var at && at < q.Over && l.Cum[i] < q.Cum[at]);
            // nor does anybody spend the last action on a place in the queue where somebody with two could still get past and up
            bool Plugs(int i) => MarchPacked > 0 && flow && o.Squad && pass < 3 && u.ActionsLeft == 1 && l.Over >= 0 && i < l.Over && now.Any(q => q != l && q.U.ActionsLeft > 1 && q.Path.Contains(l.Path[i]));
            // and nobody spends their last action on the head of a way that one of the squad has still to come up: somebody in sight up there, and they stand alone and nobody can follow
            bool Strands(int i) => MarchHead && o.Squad && Head(k, l.Path[i], u) && (u.ActionsLeft < 2 || pass < 3 && !MayStop(k, l, i, u.ActionsLeft, n => May(n) && !KnownOccupied(l.Path[n].x, l.Path[n].y, u)));
            bool Off(int i) => Before(i) || Plugs(i) || Strands(i) && (kept = true) ? false : !Needed(l.Path[i]) || MayStop(k, l, i, u.ActionsLeft, n => May(n) && !KnownOccupied(l.Path[n].x, l.Path[n].y, u)) && (u.ActionsLeft > 1 || !Neck(k, l.Path[i].x, l.Path[i].y));
            bool Fits(int i, bool shy) => cost[l.Path[i].x, l.Path[i].y] > 0 && danger[l.Path[i].x, l.Path[i].y] == 0 && May(i) && Off(i) && !ShutsOff(u, l.Path[i].x, l.Path[i].y) && !Blind(i) && !(shy && InToldSight(k, l.Path[i].x, l.Path[i].y));
            int To(bool shy)
            {
                int j = StopAt(k, l, -1, u.MoveBudget, o.Squad, i => Fits(i, shy)); if (!MarchHalts || j < 1 || j == l.Path.Count - 1 || flow || !o.Squad || u.ActionsLeft != 1 || Atlas.Tall || l.Cost > squad.Min(q => q.Cost)) return j;
                var on = l.Path[Math.Min(l.Path.Count - 1, j + 6)]; for (int i = j; i >= Math.Max(0, j - HaltCover); i--) if (k.GetCover(l.Path[i].x, l.Path[i].y, on.x, on.y).Level > 0 && Fits(i, shy) && !Neck(k, l.Path[i].x, l.Path[i].y)) return i;
                return j;
            }
            int j = _told.Count == 0 ? To(false) : To(true); if (j < 0 && _told.Count > 0) j = To(false);
            // under the shells and the way out of them is taken: any tile clear of them will do, the nearest
            if (j < 0 && flees && pass >= 3)
            {
                var clear = Enumerable.Range(0, k.AW * k.H).Select(i => (x: i % k.AW, y: i / k.AW)).Where(t => cost[t.x, t.y] > 0 && danger[t.x, t.y] == 0 && !KnownOccupied(t.x, t.y, u)).OrderBy(t => cost[t.x, t.y] + (Gate(k, t.x, t.y) ? 8 : 0)).FirstOrDefault((-1, -1));
                if (clear.Item1 >= 0) { Selected = u; (MoveCost, _cameFrom, _wireCost, _wireFrom, _roundCost) = (cost, from, null, null, null); IssueMove(clear.Item1, clear.Item2); o.Acts = u.ActionsLeft; o.Moved = true; o.LeftTo = (-1, -1); if (_anims.Count > 0) return true; }
            }
            // the way off the landing was a guess and there is a wall: any other tile clear of it that the move range shows
            if (j < 0 && MarchClear && o.Squad && !waits && pass < 3 && l.Over >= 0 && !Before(l.Over) && cost[At(l).x, At(l).y] > 0 && Enumerable.Range(l.Over, l.Path.Count - l.Over).All(i => cost[l.Path[i].x, l.Path[i].y] <= 0 || Gate(k, l.Path[i].x, l.Path[i].y)))
            {
                (int x, int y) to = (-1, -1);
                for (int x = Math.Max(0, At(l).x - 3); x <= Math.Min(k.AW - 1, At(l).x + 3); x++) for (int y = Math.Max(0, At(l).y - 3); y <= Math.Min(k.H - 1, At(l).y + 3); y++)
                    if (k.FloorAt(x) == k.FloorAt(At(l).x) && cost[x, y] > 0 && !Gate(k, x, y) && !Neck(k, x, y) && !Needed((x, y)) && !KnownOccupied(x, y, u) && !ShutsOff(u, x, y) && (to.x < 0 || cost[x, y] < cost[to.x, to.y])) to = (x, y);
                if (to.x >= 0)
                {
                    Selected = u; (MoveCost, _cameFrom, _wireCost, _wireFrom, _roundCost) = (cost, from, null, null, null);
                    IssueMove(to.x, to.y); o.Acts = u.ActionsLeft; o.Moved = true; o.LeftTo = (-1, -1);
                    if (_anims.Count > 0) return true;
                }
            }
            // to the foot only if the action it costs is not missing on the stair: else where they stand, until the others are near
            if (MarchFoot && waits && j >= 0 && l == lead && After(k, l, j, u.ActionsLeft - 1) < l.Clear) j = -1;
            if (j < 0 && keeps && kept) Slower(Slow.Dark);
            if (j < 0) { _kept |= waits || kept || MarchClear && u.ActionsLeft == 1 && o.Squad; continue; }
            Selected = u; (MoveCost, _cameFrom, _wireCost, _wireFrom, _roundCost) = (cost, from, null, null, null);
            if (u.IsVip && !o.Squad) VipOrdered(l.Path[j].x, l.Path[j].y); else if (u.IsVip) _vipStays = false;
            IssueMove(l.Path[j].x, l.Path[j].y);
            o.Acts = u.ActionsLeft; o.Moved = true; o.Left -= l.Cum[j];
            if (_anims.Count > 0) return true;
        }
        // two who want past each other and cannot, while the others go on: the one with the longer way makes room, or both stand there turn after turn. The other goes first in the next stretch
        if (MarchMeet)
            foreach (var l in squad.Where(l => l.U.CanAct && l.Path.Count > 0 && !_orders[l.U].Moved).OrderBy(l => l.Cost))
            {
                var way = Crossed(l).ToHashSet();
                if (squad.FirstOrDefault(q => q != l && q.U.CanAct && !_orders[q.U].Moved && !_madeWay.Contains(q.U) && way.Contains((q.U.X, q.U.Y)) && Crossed(q).Contains((l.U.X, l.U.Y))) is { } by && StepAside(k, danger, by.U, way, (_, _) => false)) return true;
            }
        // two in a passage, each on the other's way, and nobody has moved: one of them steps out of it
        if (MarchClose && !_kept && !_orders.Values.Any(q => q.Moved))
            foreach (var l in squad.Where(l => l.U.CanAct && l.Path.Count > 0))
            {
                var way = Crossed(l).ToHashSet();
                if (squad.FirstOrDefault(q => q != l && q.U.CanAct && way.Contains((q.U.X, q.U.Y)) && !_madeWay.Contains(q.U)) is { } by && StepAside(k, danger, by.U, way, (_, _) => false)) return true;
            }
        return false;
    }

    readonly HashSet<Unit> _madeWay = new();        // once in a march is enough, or two make way for each other for ever
    /// Somebody made to go first could be up there this turn or the next, and the sharpshooter, the medic or the captive stands before them where there is no way round:
    /// they step aside, one action, and come after.
    bool MakeWay(Grid k, byte[,] danger, List<MarchLeg> next)
    {
        foreach (var l in next.Where(l => Rank(l.U) <= 1 && !Players.Any(p => p.Alive && !p.Downed && Rank(p) <= 1 && SamePlace(k, (p.X, p.Y), l.Path[l.Over]))).OrderBy(l => Rank(l.U)).ThenBy(l => l.Cost))
        {
            var round = k.CostMap(l.U.X, l.U.Y, (x, y) => KnownOccupied(x, y, l.U) || danger[x, y] != 0, out _, l.Cum[l.Clear] + 2, CanTraverse(l.U)); if (Enumerable.Range(l.Clear, l.Path.Count - l.Clear).Any(i => round[l.Path[i].x, l.Path[i].y] > 0)) continue;
            var way = Crossed(new MarchLeg { U = l.U, Path = l.Path.Take(l.Clear + 1).ToList() }).ToHashSet(); var by = way.Select(t => Players.Find(p => p != l.U && p.Alive && p.CarriedBy == null && (p.X, p.Y) == t)).Where(p => p != null).ToList();
            if (by.Count == 0 || by.Any(p => !_orders.TryGetValue(p, out var o) || !o.Squad || Rank(p) < 2 || !p.CanAct || _madeWay.Contains(p))) continue;
            foreach (var u in by.AsEnumerable().Reverse())      // the one nearest the stair has the most room
            {
                if (StepAside(k, danger, u, way, (x, y) => next.Any(q => Rank(q.U) < Rank(u) && q.Path.Contains((x, y))))) return true;
            }
        }
        return false;
    }

    /// One action of `u` off this way, to the nearest tile that is not on it and not where others have to pass.
    bool StepAside(Grid k, byte[,] danger, Unit u, HashSet<(int x, int y)> way, Func<int, int, bool> not)
    {
        var cost = Grid.CostMap(u.X, u.Y, (x, y) => KnownOccupied(x, y, u) || danger[x, y] != 0, out var from, u.MoveBudget, CanTraverse(u), toll: (ax, ay, bx, by) => k.FloorAt(ax) != k.FloorAt(bx) || WireShown(ax, ay, bx, by) ? -1 : 0);
        (int x, int y) to = (-1, -1); float best = 99999;
        for (int x = 0; x < k.AW; x++) for (int y = 0; y < k.H; y++)
        {
            if (cost[x, y] <= 0 || way.Contains((x, y)) || Gate(k, x, y) || Vision.At(x, y) == Vision.Unseen || not(x, y)) continue;
            float v = cost[x, y] + (Neck(k, x, y) ? 3 : 0); if (v < best && !(MarchLeaves && ShutsOff(u, x, y))) (best, to) = (v, (x, y));
        }
        if (to.x < 0) return false;
        Selected = u; (MoveCost, _cameFrom, _wireCost, _wireFrom, _roundCost) = (cost, from, null, null, null); _madeWay.Add(u);
        IssueMove(to.x, to.y); var o = _orders[u]; o.Acts = u.ActionsLeft; o.Moved = true; o.LeftTo = (-1, -1);
        return _anims.Count > 0;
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
            string but = (_orders.Values.Select(o => o.Short).FirstOrDefault(s => s != null) is { } cut ? ", " + cut : "") + (_behind.Count == 0 ? "" : $", {BehindLine}"); Drop(); Note(who + (squad || !who.Contains(" AND ") ? " IS THERE" : " ARE THERE") + but, false);
            if (ending && !Players.Any(p => p.CanAct)) { EndPlayerTurn(); _noteTurn = _turnCount + 1; return true; }
            return false;
        }
        foreach (var u in _orders.Where(o => !o.Value.Squad && (o.Key.X, o.Key.Y) == o.Value.Slot).Select(o => o.Key).ToList()) if (!soon) { string cut = _orders[u].Short; _orders.Remove(u); Note($"{u.Name} IS THERE{(cut == null ? "" : ", " + cut)}", false); }
        // nobody took a step, and nobody on the march is out of actions and will make room next turn: whoever stands in the way has to be sent off
        if (!_kept && !_orders.Any(o => o.Value.Moved || o.Key.ActionsLeft == 0) && _orders.FirstOrDefault(o => (o.Key.X, o.Key.Y) != o.Value.Slot).Key is { } stuck)
        {
            var k = Known(); var way = Leg(stuck, _orders[stuck].Slot, _orders[stuck].Via, k, Dangers(k), new HashSet<Unit>(Players));
            var by = way == null ? null : InTheWayOf(way, Players.Where(p => !OnMarch(p)), p => Leg(stuck, way.Slot, _orders[stuck].Via, k, Dangers(k), new HashSet<Unit>(_orders.Keys) { p }) != null);
            StopMarch(by != null ? $"{by.Name} IS IN THE WAY OF {stuck.Name}. MOVE {by.Name} FIRST" : $"NO WAY ON FOR {stuck.Name}. SEND THEM ANOTHER WAY"); return false;
        }
        if (!ending) return false;
        if (MarchPart && _orders.Keys.FirstOrDefault(u => u.CanAct && UnderStrike.Contains(u)) is { } under && _waitTold != _turnCount)
        {
            _waitTold = _turnCount; PauseMarch($"{under.Name} IS UNDER THE STRIKE AND CANNOT WALK ON. MARCH ON ENDS THE TURN"); Selected = under; return false;
        }
        // some are in the zone and one who can still act is not: they are not left a tile short of it for a turn
        if (MarchWaitSays && squad && _waitTold != _turnCount && _orders.Values.Any(o => EvacZone.Contains(o.Goal)) && _orders.Keys.Any(u => EvacZone.Contains((u.X, u.Y))) && _orders.Keys.FirstOrDefault(u => u.CanAct && !EvacZone.Contains((u.X, u.Y))) is { } shy)
        {
            _waitTold = _turnCount; PauseMarch($"{shy.Name} IS NOT IN THE ZONE YET AND CAN STILL ACT. MARCH ON ENDS THE TURN"); Selected = shy; return false;
        }
        // the one it asks about is picked: with somebody spent the pick moved on by itself a moment later, and took the question with it
        if (!idle) { if (Selected is not { CanAct: true } && AlivePlayers().FirstOrDefault(Idles) is { } left) Selected = left; EndTurnArmed = true; _lastSig = TurnSig; return false; }
        // others were held back for one who had no action left to begin with: the turn is not spent on that without a word. Once a turn; the same key then ends it
        if (squad && _waitTold != _turnCount && _orders.Any(o => o.Key.CanAct && (!o.Value.Moved || MarchWaitSays && _slow != Slow.Dark) && (o.Key.X, o.Key.Y) != o.Value.Slot) && _orders.FirstOrDefault(o => o.Key.ActionsLeft == 0 && !o.Value.Moved && (o.Key.X, o.Key.Y) != o.Value.Slot).Key is { } spent)
        {
            _waitTold = _turnCount; PauseMarch($"THE SQUAD WAITS FOR {spent.Name}, WHO HAS NO ACTION LEFT. MARCH ON ENDS THE TURN"); return false;
        }
        TellPace(); SpareReloads(); EndPlayerTurn(); return true;
    }
}
