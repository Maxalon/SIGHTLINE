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
        Stats.RecordAction(row.Name);
        RecomputeMoveCost();
    }

    static float PanOf(Vector2 at) => Util.Clamp(at.X / Cfg.ScreenW, 0f, 1f);
    IEnumerable<Unit> SeenFoes => Enemies.Where(e => e.Alive && Vision.Shows(e) && !(e == Vip && CaptiveLocked));

    void LearnVerb(SpecOffer off, int which)
    {
        if (AutoPlay) which = BuildVerbSlot(off);
        _run.PendingSpecs.RemoveAt(0);
        if (which < 0) return;
        var id = which == 0 ? off.VA : off.VB;
        off.Unit.Ups.Add(id);
        _run.Report.Add($"{off.Unit.Name} learned {Upgrades.Of(id).Name}");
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
            Marks = (g, u, x, y) => g.SeenFoes.Where(e => Util.ChebyDist(e.X, e.Y, x, y) <= BreachRadius).Select(e => (e, "DAZED")),
            Hint = (g, u) => $"BREACH: click cover or a walled tile within {BreachReach}. The outlined cover goes; foes in the square are dazed.",
        },
        new()
        {
            Id = "rungun", Up = UpId.RunAndGun, Slot = "verb2", At = Aimed.Self, Ink = () => Pal.Accent,
            Can = (g, u) => g.VerbReady(u, UpId.RunAndGun) && !g._refundedThisTurn.Contains(u),
            Ok = (g, u, x, y) => g.VerbReady(u, UpId.RunAndGun) && !g._refundedThisTurn.Contains(u),
            Do = (g, u, x, y) => g.IssueRunAndGun(u),
            Marks = (g, u, x, y) => new[] { (u, $"{u.ActionsLeft} > {Math.Min(3, u.ActionsLeft + 1)} ACTIONS") },
            Hint = (g, u) => "RUN & GUN: [7] again or click for one more action. One shot this turn.",
        },
    };

    // ══════════════════ ASSAULT ══════════════════
    public const int BreachReach = 4, BreachRadius = 1;

    /// The walls round a tile a charge can take down. Doors and the map's rim are left alone.
    IEnumerable<Grid.EdgeRef> WallsOf(int x, int y)
    {
        if (!Edges.Enabled || !Edges.Destructible || !Grid.AnyEdges) yield break;
        foreach (var e in new[] { new Grid.EdgeRef(true, x, y), new Grid.EdgeRef(true, x + 1, y), new Grid.EdgeRef(false, x, y), new Grid.EdgeRef(false, x, y + 1) })
            if ((e.Vertical ? e.X > 0 && e.X < Grid.W : e.Y > 0 && e.Y < Grid.H) && Edges.BlocksMove(Grid.KindOf(e))) yield return e;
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
        int d = Util.ChebyDist(ux, uy, x, y);
        return d <= BreachReach && (d <= 1 || Grid.HasLineOfSight(ux, uy, x, y) || WallsOf(x, y).Any(e =>
        {
            var (nx, ny) = e.Vertical ? (e.X == x ? x - 1 : x + 1, y) : (x, e.Y == y ? y - 1 : y + 1);
            return Grid.HasLineOfSight(ux, uy, nx, ny);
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
        using var _t = Truth();
        if (!BreachOk(u, x, y)) return;
        if (SquadConcealed) BreakConcealment();     // loud, and no shot: nobody gets the ambush bonus
        SpendVerb(u, UpId.Breach, 1);
        EnemyHear(u, x, y);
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
            if (!e.Alive || Util.ChebyDist(e.X, e.Y, x, y) > BreachRadius || (e == Vip && CaptiveLocked)) continue;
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
        u.ActionsLeft = Math.Min(3, u.ActionsLeft + 1); u.OneShot = true;
        SpendVerb(u, UpId.RunAndGun, 0);
        Fx.PopText(u.Pos + new Vector2(0, -34), "RUN & GUN", Pal.Accent, 20f);
        Fx.Shockwave(u.Pos, Pal.Accent, 26f, 8f, 3f, 0.8f, 0.3f);      // drawn inward: wound up
        Fx.Dust(u.Pos, 8);
        Audio.Play("v_rungun", panX: PanOf(u.Pos));
    }
}
