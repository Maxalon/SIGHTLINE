using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// An order's effect, played when its turn in the queue comes.
public sealed class VerbAnim : Anim
{
    readonly Action<Game> _act; readonly float _dur; float _t;
    public VerbAnim(Action<Game> act, float dur = 0.35f) { _act = act; _dur = dur; }
    public override void OnStart(Game g) => _act(g);
    public override bool Update(Game g, float dt) => (_t += dt) >= _dur;
}

// SECOND VERBS (SERGEANT, one of two) AND CAPSTONES (CAPTAIN, one use a mission). The words are rows of
// Upgrades.All, the buttons and previews are the rows below, the bots' prices are in Game.BotClassVerbs.cs.
public partial class Game
{
    public static TargetVerb VerbOf(UpId id) => id == UpId.None ? null : Array.Find(TargetVerbs, v => v.Up == id);

    /// [7] and [8].
    void ArmUp(UpId id) { if (VerbOf(id) is { } v) ArmVerb(v.Id); }

    /// Owned, working, charged and in hand. What each verb asks on top is in its row.
    public bool VerbReady(Unit u, UpId id) => u != null && u.HasUp(id) && u.CanAct && u.Carrying == null
        && (Upgrades.Of(id).Kind == UpKind.Capstone ? !u.CapUsed : u.VerbCd <= 0);

    void SpendVerb(Unit u, UpId id, int actions)
    {
        var row = Upgrades.Of(id);
        if (row.Kind == UpKind.Capstone) u.CapUsed = true; else u.VerbCd = row.Cd;
        u.ActionsLeft = Math.Max(0, u.ActionsLeft - actions);
        Stats.RecordAction(row.Name); Stats.RecordVerbUse(u, row.Name);
        RecomputeMoveCost();
    }

    static float PanOf(Vector2 at) => Util.Clamp(at.X / Cfg.ScreenW, 0f, 1f);
    IEnumerable<Unit> SeenFoes => Enemies.Where(e => e.Alive && Vision.Shows(e) && !(e == Vip && CaptiveLocked));

    void LearnVerb(SpecOffer off, int which)
    {
        if (AutoPlay) which = BuildVerbSlot(off);
        if (which < 0) { _run.PendingSpecs.RemoveAt(0); return; }
        _run.Take(off, which == 0 ? off.VA : off.VB);
        Audio.Play("select");
    }

    static TargetVerb[] ClassVerbs() => new TargetVerb[]
    {
        new()
        {
            Id = "breach", Up = UpId.Breach, Slot = "verb2", At = Aimed.Ground, Ink = () => Pal.Accent,
            Can = (g, u) => g.VerbReady(u, UpId.Breach),
            Ok = (g, u, x, y) => g.BreachOk(u, x, y),
            Do = (g, u, x, y) => g.IssueBreach(u, x, y),
            Radius = (g, u) => BreachRadius,
            Tiles = (g, u, x, y) => g.Grid.IsCover(x, y) ? new[] { (x, y) } : Array.Empty<(int, int)>(),
            Walls = (g, u, x, y) => g.WallsOf(x, y),
            Marks = (g, u, x, y) => g.SeenFoes.Where(e => g.Grid.Near(x, y, e.X, e.Y, BreachRadius)).Select(e => (e, "DAZED")),
            Hint = (g, u) => $"BREACH: click cover or a walled tile. What is outlined goes; foes in the square are dazed.",
        },
        new()
        {
            Id = "rungun", Up = UpId.RunAndGun, Slot = "verb2", At = Aimed.Self, Ink = () => Pal.Accent,
            Once = u => !u.FiredThisTurn,      // after a shot, with an action left, it would cost the second shot: then it asks
            Can = (g, u) => g.VerbReady(u, UpId.RunAndGun) && !g._refundedThisTurn.Contains(u),
            Ok = (g, u, x, y) => g.VerbReady(u, UpId.RunAndGun) && !g._refundedThisTurn.Contains(u),
            Do = (g, u, x, y) => g.IssueRunAndGun(u),
            Marks = (g, u, x, y) => new[] { (u, $"{u.ActionsLeft} > {Math.Min(3, u.ActionsLeft + 1)} ACTIONS" + (u.FiredThisTurn ? ", NO SHOT" : u.Ammo <= 0 ? ", GUN EMPTY" : "")) },
            Hint = (g, u) => u.FiredThisTurn ? $"RUN & GUN: [7] again or click for one more action, but {u.Name} has fired: NO MORE SHOTS." : "RUN & GUN: [7] again or click for one more action. One shot this turn.",
        },
        new()
        {
            Id = "flush", Up = UpId.Flush, Slot = "verb2", At = Aimed.Foe, Range = FlushRange, Line = true, Ink = () => Pal.Accent,
            Can = (g, u) => g.VerbReady(u, UpId.Flush) && u.Ammo > 0 && !g.AttackSpent(u),
            Ok = (g, u, x, y) => g.SeenUnitAt(x, y) is { } e && g.FlushOk(u, e),
            Do = (g, u, x, y) => { if (g.SeenUnitAt(x, y) is { } e) g.IssueFlush(u, e); },
            Path = (g, u, x, y) => g.TgtUnit is { } e ? g.FleePath(u.X, u.Y, e, seen: true) : new(),
            Marks = (g, u, x, y) => g.SeenUnitAt(x, y) is { } e ? g.FlushMarks(u, e) : Array.Empty<(Unit, string)>(),
            Hint = (g, u) => "FLUSH: click a foe. It runs along the line, and soldiers on overwatch fire as it goes.",
        },
        new()
        {
            Id = "shadow", Up = UpId.Shadow, Slot = "verb2", At = Aimed.Self, Ink = () => Pal.Friend,
            Can = (g, u) => g.VerbReady(u, UpId.Shadow) && u.Shadowed == 0 && !g.ShadowSpoilers(u).Any(),
            Ok = (g, u, x, y) => g.VerbReady(u, UpId.Shadow) && u.Shadowed == 0 && !g.ShadowSpoilers(u).Any(),
            Do = (g, u, x, y) => g.IssueShadow(u),
            Radius = (g, u) => 3, Covers = (g, u, x, y) => Util.TileDist(u.X, u.Y, x, y) <= 3 && g.Grid.CanSee(x, y, u.X, u.Y),
            Marks = (g, u, x, y) => new[] { (u, "UNSEEN, 2 TURNS") }.Concat(g.SeenFoes.Where(e => e.Active && g.EnemySeesTile(e, u.X, u.Y)).Select(e => (e, "LOSES YOU"))),
            Hint = (g, u) => "SHADOW: [7] again or click. Unseen for 2 turns, unless you attack or a foe gets within 3.",
        },
        new()
        {
            Id = "pierce", Up = UpId.Pierce, Slot = "verb2", At = Aimed.Foe, Ink = () => Pal.VipGold,
            Can = (g, u) => g.VerbReady(u, UpId.Pierce) && u.Ammo > 0 && !g.AttackSpent(u),
            Ok = (g, u, x, y) => g.SeenUnitAt(x, y) is { } e && g.PierceOk(u, e),
            Do = (g, u, x, y) => { if (g.SeenUnitAt(x, y) is { } e) g.IssuePierce(u, e); },
            Through = (g, u) => g.LineEnd(u, g.TgtX, g.TgtY), Stops = (g, u) => g.WallEnd(u, g.TgtX, g.TgtY) is { } w && w <= g.HillEnd(u, g.TgtX, g.TgtY),
            Marks = (g, u, x, y) => g.OnLine(u, x, y).Where(Vision.Shows).Select(e => { var o = g.PierceOdds(u, e); return (e, $"{o.HitChance}%, {Against(o.DmgMinEff, o.DmgMaxEff, e, kept: g.KeptInSight(e))}"); }).Concat(g.PastTheWall(u, x, y).Select(e => (e, "SECOND WALL: MISSED"))),
            Hint = (g, u) => WallStop > 0 ? "PIERCE: click a foe. It hits everybody on the line, cover or not, through one wall." : "PIERCE: click a foe. The round goes through everything on the line. Cover does not count.",
        },
        new()
        {
            Id = "killlane", Up = UpId.KillLane, Slot = "verb2", At = Aimed.Lane, Ink = () => Pal.VipGold,
            Can = (g, u) => g.VerbReady(u, UpId.KillLane) && g.WatchFree(u),
            Ok = (g, u, x, y) => (x, y) != (u.X, u.Y),
            Do = (g, u, x, y) => g.IssueKillLane(u, Atlas.Dx(u.X, x), y - u.Y),
            Marks = (g, u, x, y) => new[] { (u, u.Ammo > 1 ? "2 SHOTS" : "1 SHOT: RELOAD FIRST") },
            Hint = (g, u) => $"KILL LANE: click the way to watch. Fires at the first two moves in it. Ends the turn.",
        },
        new()
        {
            Id = "sweep", Up = UpId.Sweep, Slot = "verb2", At = Aimed.Lane, Ink = () => Pal.VipGold, Reach = SweepReach,
            Can = (g, u) => g.VerbReady(u, UpId.Sweep) && u.Ammo >= SweepRounds && !g.AttackSpent(u),
            Ok = (g, u, x, y) => (x, y) != (u.X, u.Y) && g.InSweep(u, Atlas.Dx(u.X, x), y - u.Y).Any(Vision.Shows),
            Do = (g, u, x, y) => g.IssueSweep(u, Atlas.Dx(u.X, x), y - u.Y),
            Marks = (g, u, x, y) => g.InSweep(u, Atlas.Dx(u.X, x), y - u.Y).Where(Vision.Shows).Take(SweepShots).Select(e => (e, $"{g.SweepHit(u, e)}%")),
            Hint = (g, u) => $"SWEEP: click the way to fire. One shot at each of the nearest {SweepShots} foes in the cone.",
        },
        new()
        {
            Id = "digin", Up = UpId.DigIn, Slot = "verb2", At = Aimed.Self, Ink = () => Pal.Good,
            Can = (g, u) => g.VerbReady(u, UpId.DigIn) && !u.DugIn && g.WatchFree(u),
            Ok = (g, u, x, y) => g.VerbReady(u, UpId.DigIn) && !u.DugIn && g.WatchFree(u),
            Do = (g, u, x, y) => g.IssueDigIn(u),
            Radius = (g, u) => 1,
            Marks = (g, u, x, y) => new[] { (u, "-2 DAMAGE") }.Concat(g.Players.Where(p => p != u && p.Alive && !p.Downed && g.Grid.Near(u.X, u.Y, p.X, p.Y, 1)).Select(p => (p, "COVERED"))),
            Hint = (g, u) => "DIG IN: [7] again or click. Ends the turn watching; the green square is low cover.",
        },
        new()
        {
            Id = "surge", Up = UpId.Surge, Slot = "verb2", At = Aimed.Ally, Line = true, Ink = () => Pal.Good,
            Can = (g, u) => g.VerbReady(u, UpId.Surge),
            Ok = (g, u, x, y) => g.UnitAt(x, y) is { } p && g.SurgeOk(u, p),
            Do = (g, u, x, y) => { if (g.UnitAt(x, y) is { } p) g.IssueSurge(u, p); },
            Marks = (g, u, x, y) => g.TgtUnit is { } p ? new[] { (p, $"{p.ActionsLeft} > {Math.Min(3, p.ActionsLeft + 1)} ACTIONS" + (p.Ammo <= 0 ? ", GUN EMPTY" : "")) } : Array.Empty<(Unit, string)>(),
            Hint = (g, u) => "SURGE: click a squadmate beside you. One more action for them, and another attack.",
        },
        new()
        {
            Id = "scan", Up = UpId.ScanPulse, Slot = "verb2", At = Aimed.Self, Range = ScanReach, Ink = () => Pal.Friend,
            Can = (g, u) => g.VerbReady(u, UpId.ScanPulse),
            Ok = (g, u, x, y) => g.VerbReady(u, UpId.ScanPulse),
            Do = (g, u, x, y) => g.IssueScan(u),
            Marks = (g, u, x, y) => g.SeenFoes.Where(e => Util.TileDist(u.X, u.Y, e.X, e.Y) <= ScanReach).Select(e => (e, e.OnOverwatch ? "WATCH BROKEN" : $"+{Combat.ScanAim} AIM")),
            Hint = (g, u) => $"SCAN PULSE: [7] again or click. Hostiles in the ring show for 2 turns. Loud: patrols come.",
        },
        new()
        {
            Id = "fury", Up = UpId.Fury, Slot = "capstone", At = Aimed.Self, Ink = () => Pal.Accent,
            Can = (g, u) => g.VerbReady(u, UpId.Fury) && u.Ammo > 0,
            Ok = (g, u, x, y) => g.VerbReady(u, UpId.Fury) && u.Ammo > 0,
            Do = (g, u, x, y) => g.IssueFury(u),
            Marks = (g, u, x, y) => new[] { (u, "KILLS PAY BACK") }.Concat(g.SeenFoes.Where(e => g.CanTarget(u, e) && Combat.ComputeOdds(g.Grid, u, e).DmgMinEff is var d && g.Takes(e, d) >= e.Hp).Select(e => (e, "ONE HIT"))),
            Hint = (g, u) => "FURY: [8] again or click. Each of the next 3 kills this turn gives the action back.",
        },
        new()
        {
            Id = "scythe", Up = UpId.Scythe, Slot = "capstone", At = Aimed.Tile, Ink = () => Pal.Accent,
            Can = (g, u) => g.VerbReady(u, UpId.Scythe) && u.ActionsLeft >= 2 && u.Ammo > 0 && !g.AttackSpent(u),
            Ok = (g, u, x, y) => g.VerbReady(u, UpId.Scythe) && u.ActionsLeft >= 2 && u.Ammo > 0 && !g.AttackSpent(u) && g.ScythePath(u, x, y) is { Count: > 0 } way && g.RunShots(u, way).Count > 0,
            Do = (g, u, x, y) => g.IssueScythe(u, x, y),
            Path = (g, u, x, y) => g.ScythePath(u, x, y),
            Marks = (g, u, x, y) => { var way = g.ScythePath(u, x, y); return g.RunShots(u, way).Select(s => (s.e, $"{g.OddsFrom(u, way[s.at], s.e).HitChance}%")).ToList(); },
            Hint = (g, u) => "SCYTHE: click where the dash ends. Fires at the first 3 foes it passes within 2 tiles.",
        },
        new()
        {
            Id = "certain", Up = UpId.CertainShot, Slot = "capstone", At = Aimed.Foe, Line = true, Ink = () => Pal.VipGold,
            Can = (g, u) => g.VerbReady(u, UpId.CertainShot) && u.ActionsLeft >= 2 && u.Ammo > 0 && !g.AttackSpent(u),
            Ok = (g, u, x, y) => g.SeenUnitAt(x, y) is { } e && g.CertainOk(u, e),
            Do = (g, u, x, y) => { if (g.SeenUnitAt(x, y) is { } e) g.IssueCertain(u, e); },
            Marks = (g, u, x, y) => g.SeenUnitAt(x, y) is { } e ? new[] { (e, g.CertainDamage(u, e) is var d && g.Takes(e, d) is var t && t >= e.Hp ? Against(d, d, e) : Against(t, t, e) + (t < d ? ", THEN IT HOLDS" : "")) } : Array.Empty<(Unit, string)>(),
            Hint = (g, u) => WallStop > 0 ? "CERTAIN SHOT: click a foe in view, past one wall at most. Hits and crits. Ends the turn." : "CERTAIN SHOT: click any foe you can see. It hits and it crits. Ends the turn.",
        },
        new()
        {
            Id = "finalfire", Up = UpId.FinalFire, Slot = "capstone", At = Aimed.Self, Ink = () => Pal.VipGold,
            Can = (g, u) => g.FinalFireOk(u),
            Ok = (g, u, x, y) => g.FinalFireOk(u),
            Do = (g, u, x, y) => g.IssueFinalFire(u),
            Marks = (g, u, x, y) => new[] { (u, $"{u.Weapon.Clip} SHOTS, ALL ROUND") }.Concat(g.SeenFoes.Where(e => Util.TileDist(u.X, u.Y, e.X, e.Y) <= u.Weapon.MaxRange && g.Grid.CanSee(u.X, u.Y, e.X, e.Y)).Select(e => (e, "IF IT MOVES"))),
            Hint = (g, u) => $"FINAL FIRE: [8] again or click. Reloads, shoots movers within {u.Weapon.MaxRange:0.#} tiles. Ends the turn.",
        },
        new()
        {
            Id = "triage", Up = UpId.MassTriage, Slot = "capstone", At = Aimed.Self, Range = TriageReach, Ink = () => Pal.Good,
            Can = (g, u) => g.VerbReady(u, UpId.MassTriage) && g.TriageFor(u).Any(),
            Ok = (g, u, x, y) => g.VerbReady(u, UpId.MassTriage) && g.TriageFor(u).Any(),
            Do = (g, u, x, y) => g.IssueTriage(u),
            Marks = (g, u, x, y) => g.TriageFor(u).Select(p => (p, p.Downed ? "STANDS UP" : $"+{Math.Min(TriageHeal, p.MaxHp - p.Hp)} HP")),
            Hint = (g, u) => $"MASS TRIAGE: [8] again or click. Everyone in the ring heals {TriageHeal}; the downed stand up.",
        },
    };

    // ══════════════════ ASSAULT ══════════════════
    public const int BreachReach = 4, BreachRadius = 1;

    /// The walls round a tile a charge can take down. Doors and the map's rim are left alone.
    IEnumerable<Grid.EdgeRef> WallsOf(int x, int y)
    {
        if (!Edges.Enabled || !Edges.Destructible || !Grid.AnyEdges) yield break;
        foreach (var e in new[] { new Grid.EdgeRef(true, x, y), new Grid.EdgeRef(true, x + 1, y), new Grid.EdgeRef(false, x, y), new Grid.EdgeRef(false, x, y + 1) })
            if ((e.Vertical ? e.X > 0 && e.X != Grid.W : e.Y > 0 && e.Y < Grid.H) && Edges.BlocksMove(Grid.KindOf(e))) yield return e;
    }

    /// Asks the terrain only, so a refusal can say nothing about who is there.
    bool BreachOk(Unit u, int x, int y)
    {
        if (!VerbReady(u, UpId.Breach) || !Grid.InBounds(x, y)) return false;
        return BreachFrom(u.X, u.Y, x, y) && (Grid.IsCover(x, y) || WallsOf(x, y).Any());
    }

    /// In reach, and the tile or the far side of one of its walls is in view.
    bool BreachFrom(int ux, int uy, int x, int y)
    {
        return Grid.Near(ux, uy, x, y, BreachReach) && (Util.ChebyDist(ux, uy, x, y) <= 1 || Grid.CanSee(ux, uy, x, y) || WallsOf(x, y).Any(e =>
        {
            var (nx, ny) = e.Vertical ? Grid.Beside(x, y, e.X == x ? -1 : 1, 0) : Grid.Beside(x, y, 0, e.Y == y ? -1 : 1);
            return Grid.InBounds(nx, ny) && Grid.CanSee(ux, uy, nx, ny);
        }));
    }

    /// Both levels of the block and of its walls. Returns how many pieces fell.
    int BlowOpen(int x, int y)
    {
        int n = 0;
        foreach (var e in WallsOf(x, y).ToList())
            for (int k = 0; k < 2; k++) if (Grid.DamageEdge(e, 99) == Grid.CoverHit.Destroyed) n++;
        for (int k = 0; k < 2; k++) if (Grid.DamageCover(x, y, 99) == Grid.CoverHit.Destroyed) n++;
        return n;
    }

    void IssueBreach(Unit u, int x, int y)
    {
        using var _t = Truth(); using var _b = Blow();
        if (!BreachOk(u, x, y)) return;
        if (SquadConcealed) BreakConcealment();     // loud, and no shot: nobody gets the ambush bonus
        SpendVerb(u, UpId.Breach, 1);
        EnemyHear(u, x, y); SayLoud(u);
        Enqueue(new VerbAnim(g => g.DoBlast(u, x, y), 0.45f), Team.Player);
    }

    void DoBlast(Unit u, int x, int y)
    {
        using var _t = Truth();
        var at = Util.TileCenter(x, y); var ink = Pal.Accent;
        DemoProgress += BlowOpen(x, y);
        Fx.AtPlace(() =>
        {
            Fx.Flash(at, ink, 52f, 0.18f, 0.7f); Fx.Shockwave(at, ink, 8f, Cfg.Tile * 1.5f, 5f);
            Fx.Burst(at, Pal.RGBA(150, 160, 175), 34, 300f, 0.7f, 5f);
            foreach (var d in new[] { new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1) }) Fx.DirSparks(at, d, ink, 9, 330f, 0.35f);
            Fx.PopText(at + new Vector2(0, -22), "BREACHED", ink, 20f);
        });
        Fx.AddShake(8f); AddHitStop(0.05f);
        Audio.Play("v_breach", panX: PanOf(at));
        var woke = new HashSet<int>();
        foreach (var e in Enemies)
        {
            if (!e.Alive || !Grid.Near(x, y, e.X, e.Y, BreachRadius) || (e == Vip && CaptiveLocked)) continue;
            if (!e.Active) woke.Add(e.PodId);
            e.AddStatus(StatusKind.Disoriented, FlashAnim.DisorientTurns);
            e.OnOverwatch = e.OwFocused = e.OwBrace = e.Hunkered = false; e.Flash = 1f;
            XpTouch(u, e);
            Fx.PopText(e.Pos + new Vector2(0, -28), "DAZED", ink, 18f);
        }
        foreach (int pod in woke) ActivatePod(pod);
        EnemyObserve(); RecomputeMoveCost();
    }

    void IssueRunAndGun(Unit u)
    {
        if (!VerbReady(u, UpId.RunAndGun) || !_refundedThisTurn.Add(u)) return;
        u.ActionsLeft = Math.Min(3, u.ActionsLeft + 1); u.OneShot = true; LineTele.Refund(u, "RNG");
        SpendVerb(u, UpId.RunAndGun, 0);
        Fx.PopText(u.Pos + new Vector2(0, -60), $"RUN & GUN: {u.ActionsLeft} {(u.ActionsLeft == 1 ? "ACTION" : "ACTIONS")}, {(u.FiredThisTurn ? "NO SHOT" : "ONE SHOT")}", Pal.Accent, 20f);
        Fx.Shockwave(u.Pos, Pal.Accent, 26f, 8f, 3f, 0.8f, 0.3f);      // drawn inward: wound up
        Fx.Dust(u.Pos, 8);
        Audio.Play("v_rungun", panX: PanOf(u.Pos));
    }

    // ══════════════════ RANGER ══════════════════
    public const int FlushRange = 6, FlushSteps = 2;

    bool FlushOk(Unit u, Unit e) => VerbReady(u, UpId.Flush) && u.Ammo > 0 && !AttackSpent(u)
        && e.Alive && e.Team == Team.Enemy && e.Active && !e.IsVip && !e.IsBoss && !Warded(e) && e.Pinned <= 0 && e.Mobility > 0
        && Util.TileDist(u.X, u.Y, e.X, e.Y) <= Math.Min(FlushRange, u.Weapon.MaxRange) && Grid.CanSee(u.X, u.Y, e.X, e.Y)
        && FleePath(u.X, u.Y, e, seen: true).Count > 0;

    /// Where `e` runs from fire at (fx,fy): the tile furthest from it in two steps. `seen` leaves out bodies the
    /// operator cannot see, for the preview; the run itself goes by who is there.
    List<(int x, int y)> FleePath(int fx, int fy, Unit e, bool seen)
    {
        var cost = Grid.CostMap(e.X, e.Y, (x, y) => (seen ? SeenUnitAt(x, y) : UnitAt(x, y)) is { } o && o != e, out var from, 6);
        float now = Util.TileDist(fx, fy, e.X, e.Y), best = now + 0.9f; var way = new List<(int x, int y)>();
        for (int wx = Math.Max(0, e.WX - FlushSteps); wx <= Math.Min(Grid.W - 1, e.WX + FlushSteps); wx++)
            for (int y = Math.Max(0, e.Y - FlushSteps); y <= Math.Min(Grid.H - 1, e.Y + FlushSteps); y++)
            for (int x = wx; x >= 0; x = Grid.Slab != null && Grid.Up[x, y] > 0 ? Grid.Up[x, y] : -1)       // the ground, then each floor over it
            {
                if (cost[x, y] <= 0) continue;
                float d = Util.TileDist(fx, fy, x, y) - cost[x, y] * 0.001f;
                if (d <= best) continue;
                var p = Grid.ReconstructPath(from, e.X, e.Y, x, y);
                if (p.Count is > 0 and <= FlushSteps) { best = d; way = p; }
            }
        return way;
    }

    /// Mates whose overwatch covers a tile of the run.
    IEnumerable<Unit> RunWatchers(Unit e, List<(int x, int y)> way)
    {
        int ox = e.X, oy = e.Y;
        foreach (var w in Players)
        {
            if (!w.Alive || !w.OnOverwatch || w.ReactedThisTurn) continue;
            bool sees = false;
            foreach (var (x, y) in way) { e.X = x; e.Y = y; sees |= CanTarget(w, e) && (!w.OwFocused || InOwCone(w, x, y)); }
            e.X = ox; e.Y = oy;
            if (sees) yield return w;
        }
    }
    IEnumerable<(Unit, string)> FlushMarks(Unit u, Unit e)
    {
        yield return (e, "RUNS");
        foreach (var w in RunWatchers(e, FleePath(u.X, u.Y, e, seen: true)).ToList()) yield return (w, "FIRES");
    }

    void IssueFlush(Unit u, Unit e)
    {
        using var _t = Truth(); using var _b = Blow();
        if (!FlushOk(u, e)) return;
        if (SquadConcealed) BreakConcealment();
        u.Ammo--; u.FiredThisTurn = true; u.MovedAfterFire = false;
        SpendVerb(u, UpId.Flush, 1);
        EnemyHear(u, u.X, u.Y);
        Enqueue(new VerbAnim(g => g.DoFlush(u, e), 0.4f), Team.Player);
    }

    void DoFlush(Unit u, Unit e)
    {
        if (!e.Alive) return;
        var dir = Vector2.Normalize(e.Pos - u.Pos + new Vector2(0.001f, 0)); var side = new Vector2(-dir.Y, dir.X);
        u.Facing = MathF.Atan2(dir.Y, dir.X); u.RecoilAnim = 0.8f;
        Fx.Muzzle(u.Pos, dir, Pal.Accent);
        for (int i = -2; i <= 2; i++)       // round it, not into it
        {
            var hit = e.Pos + side * (i * 11f) - dir * 8f;
            Fx.TracerWake(u.Pos + dir * 16f, hit, Raylib.Fade(Pal.Accent, 0.7f), 4, 2.2f, 0.16f); Fx.DirSparks(hit, -dir, Pal.Accent, 4, 170f, 0.7f, 2.2f);
        }
        Fx.AddShake(3f); Audio.Play("v_flush", panX: PanOf(u.Pos));
        e.OnOverwatch = e.OwFocused = e.OwBrace = e.Hunkered = false; e.FlinchAnim = 1f;
        XpTouch(u, e);
        var way = FleePath(u.X, u.Y, e, seen: false);
        Fx.PopText(e.Pos + new Vector2(0, -28), way.Count > 0 ? "FLUSHED" : "BOXED IN", Pal.Accent, 18f);
        if (way.Count > 0) EnqueuePath(e, way, Team.Player);
    }

    /// Hostiles on the picture too close for the ranger to vanish from.
    IEnumerable<Unit> ShadowSpoilers(Unit u) => SeenFoes.Where(e => e.Active && Util.TileDist(u.X, u.Y, e.X, e.Y) <= ShadowSight(e) && EnemySeesTile(e, u.X, u.Y));

    void IssueShadow(Unit u)
    {
        if (!VerbReady(u, UpId.Shadow) || u.Shadowed > 0 || ShadowSpoilers(u).Any()) return;
        SpendVerb(u, UpId.Shadow, 1);
        u.Shadowed = 2;
        Fx.PopText(u.Pos + new Vector2(0, -60), "SHADOW", Pal.Friend, 20f);
        Fx.Shockwave(u.Pos, Pal.Friend, 40f, 4f, 3f, 0.7f, 0.45f);
        Fx.Burst(u.Pos, Pal.Friend, 16, 60f, 0.8f, 2.4f, true);
        Audio.Play("v_shadow", panX: PanOf(u.Pos));
        EnemyObserve();
    }

    // ══════════════════ SHARPSHOOTER ══════════════════
    bool PierceOk(Unit u, Unit e) => VerbReady(u, UpId.Pierce) && u.Ammo > 0 && !AttackSpent(u) && Hostile(e) && !Warded(e)
        && Util.TileDist(u.X, u.Y, e.X, e.Y) <= u.Weapon.MaxRange && GoesThroughTo(u, e) && (!Grid.Levels || OnLine(u, e.X, e.Y).Contains(e));
    bool Hostile(Unit e) => e.Alive && e.Team == Team.Enemy && !(e == Vip && CaptiveLocked);

    /// The level the round is at after `r` tiles: down or up to its target, then on at that level.
    float LineLevel(Unit u, int tx, int ty, float r)
    {
        float a = Grid.LevelAt(u.X, u.Y); return a + (Grid.LevelAt(tx, ty) - a) * MathF.Min(1f, r / MathF.Max(0.5f, Util.TileDist(u.X, u.Y, tx, ty)));
    }
    /// Cover and walls do not stop it, a hill does: ground more than a level over the line. Unseen ground says nothing.
    bool HillStops(Unit u, int tx, int ty, int x, int y, float r)
        => Grid.Levels && Vision.At(x, y) != Vision.Unseen && Grid.HeightAt(x, y) > LineLevel(u, tx, ty, r) + 1f;

    /// How far the line from `u` through (tx,ty) runs before a wall too many, a hill, the board's rim or the weapon's range ends it.
    float LineEnd(Unit u, int tx, int ty) => MathF.Min(VerbReach > 0f ? VerbReach : float.MaxValue, MathF.Min(HillEnd(u, tx, ty), WallEnd(u, tx, ty) ?? float.MaxValue));
    float HillEnd(Unit u, int tx, int ty)
    {
        var d = Vector2.Normalize(new Vector2(Atlas.Dx(u.X, tx), ty - u.Y) + new Vector2(0.0001f, 0)); float r = 0;
        for (; r < u.Weapon.MaxRange; r += 0.5f)
        {
            int x = (int)MathF.Round(u.WX + d.X * (r + 0.5f)), y = (int)MathF.Round(u.Y + d.Y * (r + 0.5f));
            if (x >= Grid.W || !Grid.InBounds(x, y) || HillStops(u, tx, ty, x, y, r + 0.5f)) break;
        }
        return r;
    }

    /// Hostiles within half a tile of that line, nearest first. Walls do not stop the round, the floor of a storey does.
    List<Unit> OnLine(Unit u, int tx, int ty) => InLine(u, tx, ty).Where(e => GoesThroughTo(u, e)).ToList();
    /// The same as if no wall stopped it.
    IEnumerable<Unit> InLine(Unit u, int tx, int ty)
    {
        var d = Vector2.Normalize(new Vector2(Atlas.Dx(u.X, tx), ty - u.Y) + new Vector2(0.0001f, 0));
        float Along(Unit e) => (e.WX - u.WX) * d.X + (e.Y - u.Y) * d.Y;
        float end = Grid.Levels ? HillEnd(u, tx, ty) + 0.5f : 0;
        bool AtLevel(Unit e) => !Grid.Levels || Along(e) <= end && (Grid.FloorAt(e.X) == Grid.FloorAt(u.X) || Grid.CanSee(u.X, u.Y, e.X, e.Y)) && MathF.Abs(Grid.LevelAt(e.X, e.Y) - LineLevel(u, tx, ty, Along(e))) <= 1f;
        return Enemies.Where(e => Hostile(e) && !Warded(e) && Along(e) > 0.5f && Util.TileDist(u.X, u.Y, e.X, e.Y) <= u.Weapon.MaxRange
            && MathF.Abs((e.WX - u.WX) * d.Y - (e.Y - u.Y) * d.X) <= 0.5f && AtLevel(e)).OrderBy(Along);
    }

    ShotOdds PierceOdds(Unit u, Unit e) { u.Piercing = true; try { return RushedOdds(u, Combat.ComputeOdds(Grid, u, e)); } finally { u.Piercing = false; } }
    static ShotOdds RushedOdds(Unit u, ShotOdds o)
    {
        if (u.FiredThisTurn && !u.HasPerk(Perk.Gunslinger)) o.HitChance = Util.Clamp(o.HitChance + SnapAim, 1, 95);
        return o;
    }

    /// The part of every shot-like verb that is the same: the round, the noise, and who it wakes. Returns the aim a rushed shot loses.
    int OpenFire(Unit u, Unit at, int rounds)
    {
        if (SquadConcealed) BreakConcealment(u, at, u.HasMod(WeaponMod.Suppressor));
        int mod = u.FiredThisTurn && !u.HasPerk(Perk.Gunslinger) ? SnapAim : 0;
        u.Ammo = Math.Max(0, u.Ammo - rounds); u.FiredThisTurn = true; u.MovedAfterFire = false;
        return mod;
    }
    void CloseFire(Unit u, IEnumerable<Unit> hit)
    {
        u.FiredFromConcealment = false;
        EnemyHear(u, u.X, u.Y);
        foreach (int pod in hit.Where(e => !e.Active).Select(e => e.PodId).Distinct().ToList()) ActivatePod(pod);
    }

    void IssuePierce(Unit u, Unit e)
    {
        using var _t = Truth(); using var _b = Blow();
        if (!PierceOk(u, e)) { Fx.PopText(u.Pos + new Vector2(0, -60), "GROUND IN THE WAY", Pal.TxtDim, 18f); return; }
        var line = OnLine(u, e.X, e.Y); int tx = e.X, ty = e.Y;
        RxUse('P', u, e, line);
        int mod = OpenFire(u, e, 1);
        u.Piercing = true;
        var shots = line.Select(d => (d, res: Combat.Resolve(Grid, u, d, mod))).ToList();
        u.Piercing = false;
        SpendVerb(u, UpId.Pierce, 1);
        Enqueue(new VerbAnim(g => g.PierceFx(u, tx, ty), 0.16f), Team.Player);
        foreach (var (d, res) in shots) Enqueue(new ShotAnim(u, d, res) { Quick = true }, Team.Player);
        CloseFire(u, line);
    }

    void PierceFx(Unit u, int tx, int ty)
    {
        var d = Vector2.Normalize(new Vector2(Atlas.Dx(u.X, tx), ty - u.Y) + new Vector2(0.0001f, 0)); float len = LineEnd(u, tx, ty) * Cfg.Tile;
        u.Facing = MathF.Atan2(d.Y, d.X); u.RecoilAnim = 1f;
        Fx.Muzzle(u.Pos, d, Pal.VipGold);
        Fx.AtPlace(() =>
        {
            Fx.ImpactStreak(u.Pos + d * len, d, Pal.VipGold, len, 7f, 0.9f, 0.45f);
            Fx.TracerWake(u.Pos + d * 16f, u.Pos + d * len, Pal.VipGold, 14, 3.2f, 0.5f);
            // where it goes through something solid
            int px = u.X, py = u.Y, floor = Grid.FloorAt(u.X);
            for (float r = 0.5f; r < len / Cfg.Tile; r += 0.5f)
            {
                var (x, y) = Grid.Under((int)MathF.Round(u.WX + d.X * r), (int)MathF.Round(u.Y + d.Y * r), floor);
                if ((x, y) == (px, py) || !Grid.InBounds(x, y)) continue;
                if (Grid.IsCover(x, y) || Grid.EdgeBetween(px, py, x, y) != EdgeKind.None) { var at = Util.TileCenter(x, y); Fx.DirSparks(at, d, Pal.VipGold, 9, 260f, 0.5f, 3f); Fx.Burst(at, Pal.RGBA(150, 160, 175), 6, 120f, 0.5f, 3f); }
                (px, py) = (x, y);
            }
        });
        Fx.AddShake(7f); AddHitStop(0.04f);
        Audio.Play("v_pierce", panX: PanOf(u.Pos));
    }

    void IssueKillLane(Unit u, int dx, int dy)
    {
        using var _t = Truth();
        if (!VerbReady(u, UpId.KillLane) || !MayWatch(u) || dx == 0 && dy == 0) return;
        SetWatch(u); u.OwFocused = true; u.OwDirX = dx; u.OwDirY = dy; u.ExtraReacts = 1; u.LaneAim = true;
        SpendVerb(u, UpId.KillLane, u.ActionsLeft);
        u.Facing = MathF.Atan2(dy, dx);
        Fx.PopText(u.Pos + new Vector2(0, -60), "KILL LANE", Pal.VipGold, 20f);
        var d = Vector2.Normalize(new Vector2(dx, dy));
        for (int i = 1; i <= 3; i++) Fx.Shockwave(u.Pos + d * (i * 26f), Pal.VipGold, 4f, 13f, 2.4f, 0.7f, 0.25f + i * 0.08f);
        Audio.Play("v_lane", panX: PanOf(u.Pos));
    }

    // ══════════════════ GUNNER ══════════════════
    public const int SweepReach = 12, SweepShots = 4, SweepRounds = 2, SweepAim = -10;

    /// Hostiles in the cone the gunner can see, nearest first.
    IEnumerable<Unit> InSweep(Unit u, int dx, int dy) => Enemies.Where(e => Hostile(e) && !Warded(e)
        && Util.TileDist(u.X, u.Y, e.X, e.Y) <= Math.Min(SweepReach, u.Weapon.MaxRange) && InConeDir(u.X, u.Y, dx, dy, e.X, e.Y)
        && Grid.CanSee(u.X, u.Y, e.X, e.Y)).OrderBy(e => Util.TileDist(u.X, u.Y, e.X, e.Y));

    int SweepHit(Unit u, Unit e) => Util.Clamp(RushedOdds(u, Combat.ComputeOdds(Grid, u, e)).HitChance + SweepAim, 1, 95);

    void IssueSweep(Unit u, int dx, int dy)
    {
        using var _t = Truth(); using var _b = Blow();
        if (!VerbReady(u, UpId.Sweep) || u.Ammo < SweepRounds || AttackSpent(u)) return;
        var hit = InSweep(u, dx, dy).Take(SweepShots).ToList();
        if (hit.Count == 0) return;
        int mod = OpenFire(u, hit[0], SweepRounds) + SweepAim;
        // left to right, as the barrel travels
        float a0 = MathF.Atan2(dy, dx); float Side(Unit e) { float a = MathF.Atan2(e.Y - u.Y, e.WX - u.WX) - a0; return MathF.Atan2(MathF.Sin(a), MathF.Cos(a)); }
        var shots = hit.OrderBy(Side).Select(d => (d, res: Combat.Resolve(Grid, u, d, mod))).ToList();
        SpendVerb(u, UpId.Sweep, 1);
        Enqueue(new VerbAnim(g => g.SweepFx(u, a0), 0.12f), Team.Player);
        foreach (var (d, res) in shots) Enqueue(new ShotAnim(u, d, res) { Quick = true }, Team.Player);
        CloseFire(u, hit);
    }

    void SweepFx(Unit u, float a0)
    {
        u.Facing = a0; u.RecoilAnim = 1f;
        for (int i = -3; i <= 3; i++)
        {
            float a = a0 + i * 0.24f; var d = new Vector2(MathF.Cos(a), MathF.Sin(a));
            Fx.TracerWake(u.Pos + d * 18f, u.Pos + d * SweepReach * Cfg.Tile * 0.9f, Raylib.Fade(Pal.VipGold, 0.8f), 9, 2.8f, 0.45f + i * 0.03f);
        }
        Fx.PopText(u.Pos + new Vector2(0, -60), "SWEEP", Pal.VipGold, 20f);
        Fx.AddShake(6f); Audio.Play("v_sweep", panX: PanOf(u.Pos));
    }

    void IssueDigIn(Unit u)
    {
        if (!VerbReady(u, UpId.DigIn) || u.DugIn || !MayWatch(u)) return;
        SpendVerb(u, UpId.DigIn, u.ActionsLeft);
        u.DugIn = true; SetWatch(u);
        Fx.PopText(u.Pos + new Vector2(0, -60), "DUG IN", Pal.Good, 20f);
        Fx.Dust(u.Pos, 14); Fx.Shockwave(u.Pos, Pal.Good, 10f, Cfg.Tile * 1.5f, 4f, 0.8f, 0.35f); Fx.AddShake(2.5f);
        Audio.Play("v_digin", panX: PanOf(u.Pos));
    }

    // ══════════════════ CORPSMAN ══════════════════
    public const int ScanReach = 9;

    bool SurgeOk(Unit u, Unit p) => VerbReady(u, UpId.Surge) && p != u && p.Team == Team.Player && p.Alive && !p.Downed && !p.IsVip && p.Carrying == null
        && !_refundedThisTurn.Contains(p) && Grid.Near(u.X, u.Y, p.X, p.Y, 1 + Upgrades.Sum(u, Stat.PatchReach));

    /// Who could have another action if `u` walked there: somebody who has spent one. It was said only once they stood side by side.
    public Unit SurgeFrom(Unit u, int x, int y)
    {
        if (u == null || !VerbReady(u, UpId.Surge) || u.ActionsLeft - MoveActions(x, y) < 1) return null;
        return Players.Where(p => p != u && p.Alive && !p.Downed && !p.IsVip && p.Carrying == null && p.ActionsLeft < 2 && !_refundedThisTurn.Contains(p) && Grid.Near(x, y, p.X, p.Y, 1 + Upgrades.Sum(u, Stat.PatchReach))).OrderBy(p => p.ActionsLeft).FirstOrDefault();
    }

    void IssueSurge(Unit u, Unit p)
    {
        if (!SurgeOk(u, p)) return;
        _refundedThisTurn.Add(p);               // it is their one bonus action of the turn
        SpendVerb(u, UpId.Surge, 1); LineTele.Refund(p, "SUR");
        p.ActionsLeft = Math.Min(3, p.ActionsLeft + 1);
        p.FiredThisTurn = false; p.ThrewThisTurn = false; p.OneShot = false;
        Fx.PopText(p.Pos + new Vector2(0, -60), "+1 ACTION", Pal.Good, 20f);
        Fx.TracerWake(u.Pos, p.Pos, Pal.Good, 6, 3f, 0.4f); Fx.Burst(p.Pos, Pal.Good, 16, 150f, 0.5f, 3f, true); Fx.Shockwave(p.Pos, Pal.Good, 30f, 8f, 3f, 0.8f, 0.3f);
        p.Flash = 0.8f;
        Audio.Play("v_surge", panX: PanOf(p.Pos));
        RecomputeMoveCost();
    }

    void IssueScan(Unit u)
    {
        using var _t = Truth();
        if (!VerbReady(u, UpId.ScanPulse)) return;
        SpendVerb(u, UpId.ScanPulse, 1); GoLoud(u, u.X, u.Y);
        int found = 0;
        foreach (var e in Enemies)
        {
            if (!Hostile(e) || Util.TileDist(u.X, u.Y, e.X, e.Y) > ScanReach) continue;
            if (!Vision.Shows(e)) found++;
            e.Scanned = 2; e.OnOverwatch = e.OwFocused = e.OwBrace = false;
        }
        RefreshContacts();
        Fx.AtPlace(() => { for (int i = 0; i < 3; i++) Fx.Shockwave(u.Pos, Pal.Friend, 10f + i * 60f, ScanReach * Cfg.Tile, 5f - i, 0.8f - i * 0.2f, 0.7f + i * 0.15f); });
        foreach (var e in Enemies) if (e.Alive && e.Scanned > 0) { Fx.Shockwave(e.Pos, Pal.Friend, 34f, 12f, 3f, 0.9f, 0.6f); e.Flash = 0.7f; }
        Fx.PopText(u.Pos + new Vector2(0, -60), found > 0 ? $"SCAN: {found} FOUND" : "SCAN PULSE", Pal.Friend, 20f);
        Audio.Play("v_scan", panX: PanOf(u.Pos));
    }

    /// MayWatch without the pop-up: the bar asks every frame.
    public bool WatchFree(Unit u) => CanWatch(u) && !u.HasStatus(StatusKind.Disoriented);

    // ══════════════════ CAPSTONES ══════════════════
    void IssueFury(Unit u)
    {
        if (!VerbReady(u, UpId.Fury) || u.Ammo <= 0) return;
        u.Fury = 3; _refundedThisTurn.Add(u);       // grants do not add up: no flank refund, no SURGE on top
        SpendVerb(u, UpId.Fury, 0);
        Fx.PopText(u.Pos + new Vector2(0, -60), "FURY", Pal.Accent, 24f);
        Fx.Shockwave(u.Pos, Pal.Accent, 60f, 6f, 5f, 0.9f, 0.4f); Fx.Burst(u.Pos, Pal.Accent, 24, 210f, 0.7f, 3.6f, true);
        u.Flash = 1f; Fx.AddShake(4f);
        Audio.Play("v_fury", panX: PanOf(u.Pos));
    }

    void FuryKill(Unit u)
    {
        LineTele.Refund(u, "FUR"); u.Fury--; u.ActionsLeft = Math.Min(3, u.ActionsLeft + 1);
        u.FiredThisTurn = u.ThrewThisTurn = u.OneShot = false;
        Fx.PopText(u.Pos + new Vector2(0, -60), u.Fury > 0 ? $"AGAIN: {u.Fury} LEFT" : "LAST ONE", Pal.Accent, 20f);
        Fx.Shockwave(u.Pos, Pal.Accent, 40f, 6f, 4f, 0.8f, 0.3f);
    }

    /// The walk to a tile in dash range, as the board shows it; empty when there is none.
    List<(int x, int y)> ScythePath(Unit u, int x, int y)
        => u != Selected || MoveCost == null || _cameFrom == null || !Grid.InBounds(x, y) || MoveCost[x, y] <= 0 || MoveCost[x, y] > u.MoveBudget * 2 ? new() : Grid.ReconstructPath(_cameFrom, u.X, u.Y, x, y);

    const int ScytheReach = 2, ScytheShots = 3;

    /// Who is shot at from which step: every foe on the picture, from the nearest point of the walk that sees it.
    List<(Unit e, int at)> RunShots(Unit u, List<(int x, int y)> way)
    {
        var l = new List<(Unit e, int at)>();
        foreach (var e in Enemies)
        {
            if (!Hostile(e) || Warded(e) || !Vision.Shows(e) || !RealFoe(e)) continue;
            int at = -1; float best = 99;
            for (int i = 0; i < way.Count; i++)
            {
                var (x, y) = way[i]; float d = Util.TileDist(x, y, e.X, e.Y);
                if (d < best && Util.ChebyDist(x, y, e.X, e.Y) <= ScytheReach && Grid.CanSee(x, y, e.X, e.Y)) { best = d; at = i; }
            }
            if (at >= 0) l.Add((e, at));
        }
        return l.OrderBy(s => s.at).Take(Math.Min(ScytheShots, u.Ammo)).ToList();
    }

    ShotOdds OddsFrom(Unit u, (int x, int y) at, Unit e)
    {
        int ox = u.X, oy = u.Y; (u.X, u.Y) = at;
        try { return RushedOdds(u, Combat.ComputeOdds(Grid, u, e)); } finally { u.X = ox; u.Y = oy; }
    }

    void IssueScythe(Unit u, int tx, int ty)
    {
        using var _t = Truth();
        if (!VerbReady(u, UpId.Scythe) || u.ActionsLeft < 2 || u.Ammo <= 0 || AttackSpent(u)) return;
        var way = ScythePath(u, tx, ty); var shots = RunShots(u, way);
        if (way.Count == 0 || shots.Count == 0) return;
        var foe = StoppedShort(way);
        if (way.Count == 0) { MakeContact(foe, "a hostile holds that tile - nothing spent"); return; }
        _walkContact = foe != null ? (u, foe, way[^1].x, way[^1].y) : null;
        if (u.Slipstreaming) _slipDest = way[^1];
        int mod = u.FiredThisTurn && !u.HasPerk(Perk.Gunslinger) ? SnapAim : 0;
        SpendVerb(u, UpId.Scythe, u.ActionsLeft);
        Enqueue(new VerbAnim(g =>
        {
            g.Fx.PopText(u.Pos + new Vector2(0, -60), "SCYTHE", Pal.Accent, 24f); g.Fx.Dust(u.Pos, 14); g.Fx.AddShake(3f);
            Audio.Play("v_scythe", panX: PanOf(u.Pos));
        }, 0.12f), Team.Player);
        int done = 0; (int x, int y) from = (u.X, u.Y);
        void Walk(int to) { if (to <= done) return; EnqueuePath(u, way.GetRange(done, to - done), Team.Player, from); from = way[to - 1]; done = to; }
        foreach (var (e, at) in shots) { if (at >= way.Count) break; Walk(at + 1); Enqueue(new VerbAnim(g => g.ScytheShot(u, e, mod), 0f), Team.Player); }
        Walk(way.Count);
    }

    void ScytheShot(Unit u, Unit e, int mod)
    {
        using var _t = Truth(); using var _b = Blow();
        if (!u.Alive || u.Downed || !e.Alive || u.Ammo <= 0 || !Hostile(e) || Warded(e) || Util.ChebyDist(u.X, u.Y, e.X, e.Y) > ScytheReach || !Grid.CanSee(u.X, u.Y, e.X, e.Y)) return;
        OpenFire(u, e, 1);
        var res = Combat.Resolve(Grid, u, e, mod);
        Fx.TracerWake(u.Pos, e.Pos, Pal.Accent, 8, 4f, 0.5f);
        _anims.Insert(Math.Min(1, _anims.Count), new ShotAnim(u, e, res) { Quick = true });
        CloseFire(u, new[] { e });
    }

    bool CertainOk(Unit u, Unit e) => VerbReady(u, UpId.CertainShot) && u.ActionsLeft >= 2 && u.Ammo > 0 && !AttackSpent(u) && Hostile(e) && !Warded(e) && GoesThroughTo(u, e);

    /// The number on the board is the number it does: the weapon's best hit, as a crit, less armour.
    int CertainDamage(Unit u, Unit e, bool real = false)
    {
        u.Piercing = true; var o = Combat.ComputeOdds(Grid, u, e); u.Piercing = false;
        return Math.Max(1, Combat.HardenedReduce(e, (int)MathF.Ceiling(o.DmgMax * 1.5f) + 1, true, telegraph: real));
    }

    void IssueCertain(Unit u, Unit e)
    {
        using var _t = Truth(); using var _b = Blow();
        if (!CertainOk(u, e)) return;
        RxUse('C', u, e, new[] { e });
        u.Piercing = true; var odds = Combat.ComputeOdds(Grid, u, e); u.Piercing = false;
        odds.HitChance = odds.CritChance = 100;
        var res = new ShotResult { Odds = odds, Hit = true, Crit = true, Damage = CertainDamage(u, e, real: true) };
        OpenFire(u, e, 1);
        SpendVerb(u, UpId.CertainShot, u.ActionsLeft);
        Enqueue(new VerbAnim(g =>
        {
            var d = Vector2.Normalize(e.Pos - u.Pos + new Vector2(0.001f, 0)); float len = Vector2.Distance(u.Pos, e.Pos);
            u.Facing = MathF.Atan2(d.Y, d.X); u.RecoilAnim = 1f;
            g.Fx.PopText(u.Pos + new Vector2(0, -60), "CERTAIN SHOT", Pal.VipGold, 24f);
            g.Fx.AtPlace(() => { g.Fx.ImpactStreak(e.Pos, d, Pal.VipGold, len, 9f, 0.95f, 0.6f); g.Fx.TracerWake(u.Pos + d * 16f, e.Pos, Color.White, 16, 3.4f, 0.6f); g.Fx.Shockwave(e.Pos, Pal.VipGold, 70f, 6f, 5f, 0.95f, 0.45f); });
            g.Fx.AddShake(8f); g.AddHitStop(0.08f);
            Audio.Play("v_certain", panX: PanOf(u.Pos));
        }, 0.25f), Team.Player);
        Enqueue(new ShotAnim(u, e, res) { Quick = true }, Team.Player);
        CloseFire(u, new[] { e });
    }

    bool FinalFireOk(Unit u) => VerbReady(u, UpId.FinalFire) && !u.HasStatus(StatusKind.Disoriented);

    void IssueFinalFire(Unit u)
    {
        using var _t = Truth();
        if (!FinalFireOk(u)) return;
        u.Ammo = Math.Max(u.Ammo, u.Weapon.Clip);
        SetWatch(u); u.OwFocused = false; u.ExtraReacts = u.Ammo - 1;       // each reaction costs its round
        SpendVerb(u, UpId.FinalFire, u.ActionsLeft);
        Fx.PopText(u.Pos + new Vector2(0, -60), "FINAL FIRE", Pal.VipGold, 24f);
        for (int i = 0; i < 8; i++) { float a = i * MathF.PI / 4; var d = new Vector2(MathF.Cos(a), MathF.Sin(a)); Fx.TracerWake(u.Pos + d * 20f, u.Pos + d * 120f, Pal.VipGold, 5, 3f, 0.5f); }
        Fx.Shockwave(u.Pos, Pal.VipGold, 14f, 130f, 5f, 0.9f, 0.5f); Fx.AddShake(4f);
        Audio.Play("v_finalfire", panX: PanOf(u.Pos));
    }

    const int TriageReach = 4, TriageHeal = 3;
    IEnumerable<Unit> TriageFor(Unit u) => Players.Where(p => p.Alive && !p.IsVip && p.Hp < p.MaxHp && Util.TileDist(u.X, u.Y, p.X, p.Y) <= TriageReach && Grid.Near(u.X, u.Y, p.X, p.Y, TriageReach)
        && (p.CarriedBy == null || LayTile(p.CarriedBy, p) != null));

    /// A downed soldier on their feet again. They act next turn.
    void StandUp(Unit p, int hp)
    {
        if (p.CarriedBy is { } bearer) SetDown(bearer);
        p.Downed = false; p.Stabilized = false; p.DownedTurns = 0; p.Hp = Math.Min(p.MaxHp, Math.Max(1, hp)); p.ActionsLeft = 0;
        Stats.RecordDownRevived(); BossTele.Stood(p, "triage");
    }

    void IssueTriage(Unit u)
    {
        using var _t = Truth();
        if (!VerbReady(u, UpId.MassTriage)) return;
        var all = TriageFor(u).ToList(); if (all.Count == 0) return;
        SpendVerb(u, UpId.MassTriage, 1);
        Fx.PopText(u.Pos + new Vector2(0, -78), "MASS TRIAGE", Pal.Good, 24f);
        Fx.Shockwave(u.Pos, Pal.Good, 12f, TriageReach * Cfg.Tile, 6f, 0.9f, 0.6f); Fx.Shockwave(u.Pos, Pal.Good, 4f, TriageReach * Cfg.Tile * 0.7f, 3f, 0.7f, 0.7f);
        foreach (var p in all)
        {
            int was = p.Hp;
            if (p.Downed) { StandUp(p, TriageHeal); Fx.PopText(p.Pos + new Vector2(0, -52), "ON YOUR FEET", Pal.Good, 20f, outcome: true); }
            else { p.Hp = Math.Min(p.MaxHp, p.Hp + TriageHeal); Fx.PopText(p.Pos + new Vector2(0, -52), $"+{p.Hp - was}", Pal.Good, 20f, outcome: true); }
            Fx.TracerWake(u.Pos, p.Pos, Pal.Good, 6, 3f, 0.5f); Fx.Burst(p.Pos, Pal.Good, 14, 130f, 0.5f, 3f, true); p.Flash = 0.7f;
            if (p != u) XpAct(u);
        }
        Audio.Play("v_triage", panX: PanOf(u.Pos));
        RecomputeMoveCost();
    }
}
