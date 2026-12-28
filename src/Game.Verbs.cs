using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

// The rookie bar's rules (docs/POWER-CURVE.md section 2): one attack a turn, carrying the wounded, traverse.
public partial class Game
{
    /// A throw costs one action and is the turn's attack. SIGHTLINE_THROWCOST=0: it ends the turn.
    public static bool ThrowIsAction = true;
    /// TEND lifts a downed soldier and carries them. SIGHTLINE_CARRY=0: STABILIZE in place, and DRAG.
    public static bool Carry = true;
    /// A Ranger's path crosses low cover. SIGHTLINE_TRAVERSE=0: VAULT, for everybody.
    public static bool Traverse = true;
    /// SHOVE is half of GRAPPLE, FOCUS half of OVERWATCH, BRACE a talent; no BEACON, no EXTRACT.
    /// SIGHTLINE_VERBMERGE=0 gives the five buttons back.
    public static bool VerbMerge = true;

    /// Verbs that were folded into another one, unless their restore flag is set.
    public static bool VerbCut(string id) => id switch
    {
        "shove" or "focusow" or "brace" or "beacon" or "extract" => VerbMerge,
        "drag" => Carry, "vault" => Traverse, _ => false,
    };

    /// Smoke and a barricade are shelter, not an attack: they cost the action and leave the shot.
    public static bool IsAttack(ItemKind k) => k is ItemKind.Flash or ItemKind.Incendiary;

    /// No shot left: hands full, or the soldier threw this turn. Only the squad's own turn asks: a watch set after a
    /// throw still fires.
    public bool AttackSpent(Unit u)
        => u != null && (u.Carrying != null || (u.OneShot && u.FiredThisTurn && u.Team == Team.Player && Phase == Phase.PlayerTurn) || (u.ThrewThisTurn && !u.RunGun && u.Team == Team.Player && Phase == Phase.PlayerTurn));

    bool MayThrow(Unit u, bool attack) => u != null && u.CanAct && (!attack || (u.Carrying == null && (!ThrowIsAction || !(u.FiredThisTurn || u.ThrewThisTurn))));
    public bool CanThrowFrag(Unit u) => u != null && u.Grenades > 0 && MayThrow(u, true);
    public bool CanUseItem(Unit u, int slot) => u != null && u.UtilityIn(slot) is var k && k != ItemKind.None && k != ItemKind.Frag && u.ChargeIn(slot) > 0 && MayThrow(u, IsAttack(k));
    public bool CanUseItem(Unit u) => u != null && u.Item != ItemKind.None && u.ItemCharge > 0 && MayThrow(u, IsAttack(u.Item));

    void SpendThrow(Unit u, bool attack)
    {
        if (!ThrowIsAction) { u.ActionsLeft = 0; return; }
        u.ActionsLeft = Math.Max(0, u.ActionsLeft - 1);
        if (!attack) return;
        u.ThrewThisTurn = u.FiredThisTurn = true;
        u.MovedAfterFire = false;   // exposed until they move, as after a shot
    }

    /// TRAVERSE: a Ranger's path hops low cover for one tile's cost on top; with FIELD DRILLS everybody's does.
    public static bool CanTraverse(Unit u) => Traverse && u != null && u.Team == Team.Player && !u.IsVip && u.Carrying == null
        && (u.Cls == "RANGER" || Combat.HasRunBoon(Boon.FieldDrills));

    bool IsHop(int x0, int y0, int x1, int y1) => Util.ChebyDist(x0, y0, x1, y1) > 1
        || (Atlas.Floor(x0) == Atlas.Floor(x1) && (x0 == x1 || y0 == y1) && Grid.AnyEdges && Edges.Enabled && Grid.EdgeBetween(x0, y0, x1, y1) == EdgeKind.Low);

    // ── TEND ─────────────────────────────────────────────────────────────────────────────
    /// Why the grey TEND button does nothing for `u`.
    public string WhyNoTend(Unit u) => u.Carrying != null ? "NO FREE TILE BESIDE THEM"
        : u.ActionsLeft <= 0 ? "NO ACTIONS LEFT" : u.IsVip ? "A SOLDIER HAS TO DO THAT" : "STAND BESIDE WHOEVER IS DOWN";

    /// Who [E] would lift: a downed soldier next to `u`, one still bleeding first.
    public Unit TendTarget(Unit u)
    {
        if (u == null || u.Team != Team.Player || u.IsVip || u.Downed || !u.CanAct || u.Carrying != null) return null;
        Unit best = null;
        foreach (var p in Players)
        {
            if (p == u || !p.Alive || !p.Downed || p.CarriedBy != null || !Grid.Near(u.X, u.Y, p.X, p.Y, 1)) continue;
            if (best == null || (best.Stabilized && !p.Stabilized)) best = p;
        }
        return best;
    }

    /// Somebody is on their way over this tile: a hostile who shoots and then walks on had their walk ordered before the shot felled the bearer.
    bool Awaited(int x, int y) => _anims.Any(a => a is MoveStepAnim m && m.Unit is { Alive: true } && (m.Tx, m.Ty) == (x, y));

    /// Where a body can be laid down: a free tile beside `u`, the zone first, then cover, never into fire.
    /// A player's soldier looks harder (`LayWorth`); for the bots it is the rule their win rates were measured with.
    (int x, int y)? LayTile(Unit u, Unit body, int reach = 1)
    {
        (int, int)? best = null; int bestV = int.MinValue;
        for (int x = u.X - reach; x <= u.X + reach; x++)
            for (int y = u.Y - reach; y <= u.Y + reach; y++)
            {
                if ((x, y) == (u.X, u.Y) || !Grid.InBounds(x, y) || !Grid.IsFloor(x, y) || !Grid.Near(u.X, u.Y, x, y, reach) || IsOccupiedByOther(x, y, body) || Awaited(x, y)) continue;
                int v = (EvacZone.Contains((x, y)) ? 100 : 0) - (Grid.IsFire(x, y) ? 1000 : 0) - 10 * Util.ChebyDist(x, y, u.X, u.Y);
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    if (Grid.InBounds(x + dx, y + dy) && Grid.IsCover(x + dx, y + dy)) v += 2;
                if (!AutoPlay) v = LayWorth(u, x, y);
                if (v > bestV) { bestV = v; best = (x, y); }
            }
        return best;
    }

    /// Not where people have to pass, not where something burns or is about to land, not on the other side of a wall; then out of the hostiles'
    /// sight and behind cover. By what the player can see: the tile is marked on the board (`LayMark`).
    int LayWorth(Unit u, int x, int y)
    {
        int v = (EvacZone.Contains((x, y)) ? 500 : 0) - 10 * Util.ChebyDist(x, y, u.X, u.Y) - LayTrouble(x, y) switch { null => 0, "IN THE WAY" => 200, "FIRE" => 1000, _ => 300 };
        bool Shut(int ax, int ay, int bx, int by) => !Grid.InBounds(bx, by) || !Grid.IsFloor(bx, by) || Grid.EdgeStopsMove(ax, ay, bx, by);
        if (Grid.FloorAt(x) == Grid.FloorAt(u.X) && Util.ChebyDist(x, y, u.X, u.Y) == 1
            && (Shut(u.X, u.Y, x, u.Y) || Shut(x, u.Y, x, y)) && (Shut(u.X, u.Y, u.X, y) || Shut(u.X, y, x, y))) v -= 600;
        foreach (var e in Enemies) if (e.Alive && e.Active && Vision.Shows(e) && Grid.CanSee(e.X, e.Y, x, y)) v -= 8;
        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            if (Grid.InBounds(x + dx, y + dy)) v += Grid.SideCover(x, y, x + dx, y + dy, Edges.CoverLevel(Grid.EdgeBetween(x, y, x + dx, y + dy)));
        return v;
    }

    /// What is wrong with a tile for somebody who cannot get up from it. Null: nothing.
    string LayTrouble(int x, int y)
    {
        if (Grid.IsFire(x, y)) return "FIRE";
        if (Grid.IsVent(x, y)) return "A HOT VENT";
        foreach (var e in Enemies) if (e.Alive && e.HasSiege && e.ChargeTurns > 0 && Util.ChebyDist(e.ChargeX, e.ChargeY, x, y) <= SiegeRadius) return "ARTILLERY";
        return Neck(Grid, x, y) ? "IN THE WAY" : null;
    }

    /// The tile [E] would lay the body on, and what is wrong with it if there is no better one.
    public (int x, int y, string trouble)? LayMark => !AutoPlay && IsPlayerInteractive() && Selected is { } u && CanSetDown(u) && LayTile(u, u.Carrying) is { } t ? (t.x, t.y, LayTrouble(t.x, t.y)) : null;

    public bool CanSetDown(Unit u) => u?.Carrying != null && u.Alive && !u.Downed && Phase == Phase.PlayerTurn && LayTile(u, u.Carrying) != null;

    /// [E]: lift the wounded (one action, the bleeding stops), or set down whoever is being carried (free).
    void DoTend()
    {
        using var _t = Truth();
        var u = Selected;
        if (CanSetDown(u)) { SetDown(u); return; }
        var t = TendTarget(u);
        if (t == null) return;
        u.ActionsLeft -= 1;
        if (!t.Stabilized) XpAct(u);
        t.Stabilized = true;
        u.Carrying = t; t.CarriedBy = u;
        SyncCarried(u);
        u.OnOverwatch = u.OwFocused = u.OwBrace = u.Hunkered = false;
        Stats.RecordAction("TEND");
        Fx.PopText(u.Pos + new Vector2(0, -30), "GOT YOU", Pal.Good, 20f);
        Fx.Burst(u.Pos, Pal.Good, 12, 120f, 0.45f, 3f);
        Audio.Cue(Audio.GameEvent.Mend, panX: Util.Clamp(u.Pos.X / (float)Cfg.ScreenW, 0f, 1f));
        Bark(Voice.Beat.Stabilize, u, t);
        ClearModes(); RecomputeMoveCost();
    }

    /// The end of a carry, however it comes. The body needs its own tile unless the carrier's is free now.
    void SetDown(Unit u, bool falling = false)
    {
        var b = u.Carrying; if (b == null) return;
        var at = falling && !u.Alive ? (u.X, u.Y) : LayTile(u, b) ?? LayTile(u, b, 3) ?? (u.X, u.Y);
        u.Carrying = null; b.CarriedBy = null;
        (b.X, b.Y) = at; b.SyncPos();
        if (falling) return;
        Fx.PopText(b.Pos + new Vector2(0, -30), "SET DOWN", Pal.Good, 16f);
        Audio.Play("move");
        ClearModes(); RecomputeMoveCost();
    }

    /// A mission is over: whoever came home on a shoulder or had boarded is in `Players` again, and stands where the bearer or the last one aboard stood.
    /// Each gets a tile of their own, the nearest free one; the end screen draws them on the board.
    void OwnTiles()
    {
        var taken = AliveEnemies().Select(e => (e.X, e.Y)).ToHashSet();
        foreach (var p in Players.Where(p => p.Alive && !taken.Add((p.X, p.Y))).ToList())
            for (int x0 = p.X, y0 = p.Y, r = 1; r < Math.Max(Grid.W, Grid.H); r++)
            {
                var free = Enumerable.Range(0, (2 * r + 1) * (2 * r + 1)).Select(i => (x: x0 - r + i % (2 * r + 1), y: y0 - r + i / (2 * r + 1)))
                    .Where(t => Grid.InBounds(t.x, t.y) && Grid.IsFloor(t.x, t.y) && Grid.Near(x0, y0, t.x, t.y, r) && !taken.Contains(t)
                             && !Players.Any(o => o != p && o.Alive && (o.X, o.Y) == t)).ToList();
                if (free.Count == 0) continue;
                (p.X, p.Y) = free.OrderBy(t => Util.TileDist(x0, y0, t.x, t.y)).First(); taken.Add((p.X, p.Y)); p.SyncPos(); break;
            }
    }

    static void SyncCarried(Unit u)
    {
        if (u.Carrying is not { } b) return;
        b.X = u.X; b.Y = u.Y; b.Pos = u.Pos;
    }
}
