using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// WHAT THE BOTS MAKE OF THE TWO BODIES OF A TOWER (src/Game.TowerBodies.cs). Every way of playing against them pays the same
// true price: a wire costs 3 hit points when it is passed and steps when it is not, a rope costs the action spent on it or
// the soldier it takes.
//   ignore   does not know there is such a thing
//   usual    the obvious reply every time: always round the wire, always away from the rope
//   watch    (rope only) always stays and watches the window
//   random   one of the replies, by a hash of the mission and the way or the turn
//   plan     weighs them (the default)
public partial class Game
{
    public enum BotWay { Plan, Ignore, Usual, Watch, Random }
    public static BotWay BotDoor = BotWay.Plan, BotRope = BotWay.Plan;
    /// What a live wire is worth in half tiles of walking, for a bot that weighs it; for one that never passes.
    const int TollPlan = 20, TollNever = 400;

    int BotToll(int ax, int ay, int bx, int by)
    {
        if (BotDoor == BotWay.Ignore || WireOn(ax, ay, bx, by) == null) return 0;
        return BotDoor switch
        {
            BotWay.Usual or BotWay.Watch => TollNever,
            BotWay.Random => (Util.Hash3(_run?.MapSeed ?? 0, Math.Max(ax, bx) * 40 + Math.Min(ay, by), _run?.Mission ?? 0) & 1) == 0 ? 0 : TollNever,
            _ => TollPlan,
        };
    }
    /// For a flood that is about where to go: null where there is no wire, and then nothing is changed.
    Func<int, int, int, int, int> RouteToll => AutoPlay && AnyWire && BotDoor != BotWay.Ignore ? BotToll : null;
    int WireKey { get { int k = 0; if (Atlas.Tall) foreach (var e in Enemies) if (WireLive(e)) k = k * 31 + e.Wire.Value.x * 40 + e.Wire.Value.y + 1; return k; } }

    /// The toll on the way to a tile of the present move range.
    int TollTo(int x, int y)
    {
        if (!ThroughWire(x, y)) return 0;
        int sum = 0, px = Selected.X, py = Selected.Y;
        foreach (var t in WayTo(x, y)) { if (Atlas.Floor(px) != Atlas.Floor(t.x)) sum += BotToll(px, py, t.x, t.y); (px, py) = t; }
        return sum;
    }
    /// The tiles `u` can only have through a wire, given the plain reach `cm`. Null: none.
    bool[,] OnlyThroughWire(Unit u, int[,] cm)
    {
        if (!AnyWire || BotDoor == BotWay.Ignore) return null;
        var round = Grid.CostMap(u.X, u.Y, (x, y) => IsOccupiedByOther(x, y, u), out _, u.MoveBudget * 2, CanTraverse(u), toll: (a, b, c, d) => BotToll(a, b, c, d) > 0 ? -1 : 0);
        var only = new bool[Grid.AW, Grid.H];
        for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++) only[x, y] = cm[x, y] >= 0 && round[x, y] < 0;
        return only;
    }
    /// In hit points: what the search player pays for such a tile.
    static float WirePrice => BotDoor == BotWay.Plan ? WireDmg : 400f;

    // ── the rope ──
    BotWay RopeWay(Unit u) => BotRope != BotWay.Random ? BotRope
        : (Util.Hash3(_run?.MapSeed ?? 0, _turnCount * 16 + Players.IndexOf(u), 0x70BE) % 3) switch { 0 => BotWay.Ignore, 1 => BotWay.Usual, _ => BotWay.Watch };
    bool RopeAt(int x, int y) => Atlas.Tall && Ropes().Any(r => RopeShown(r.x, r.y) && InRopeReach(x, y, r.x, r.y));
    /// In hit points: standing there when he comes in. The fall, and a turn or two on one's own a floor below.
    float RopePrice(Unit u, int x, int y)
    {
        if (!Atlas.Tall || !Takeable(u) || !RopeAt(x, y)) return 0;
        return RopeWay(u) switch { BotWay.Ignore or BotWay.Watch => 0f, BotWay.Usual => 400f, _ => RopeDmg + 2.5f };
    }

    readonly List<(int turn, int reply, int guns, int perch, int squad, int foes)> _ropeCases = new();
    int SquadHp() => Players.Where(p => p.Alive && !p.Downed && !p.IsVip).Sum(p => p.Hp);
    int FoeHp() => Enemies.Where(e => e.Alive).Sum(e => e.Hp);
    /// Telemetry, once a player turn: what the squad would pay at each wire and each rope that concerns it.
    void TeleBodies()
    {
        if (!AiTele.On || !Atlas.Tall) return;
        var lead = Players.Where(Takeable).OrderByDescending(p => Grid.FloorAt(p.X)).ThenBy(p => Players.IndexOf(p)).FirstOrDefault(); if (lead == null) return;
        // what became of the squad in the two turns after a rope: the random player's replies are dealt by a hash, so they compare
        foreach (var c in _ropeCases.Where(c => _turnCount - c.turn == 2)) Console.WriteLine($"ROPECASE reply {(BotWay)c.reply} guns {c.guns} perch {c.perch} lost {c.squad - SquadHp()} dealt {c.foes - FoeHp()}");
        _ropeCases.RemoveAll(c => _turnCount - c.turn >= 2);
        if (AnyWire && MainSite is { Tower: true } house && Grid.FloorAt(lead.X) < Atlas.Top)
        {
            var goal = house.Floors.ElementAt(Math.Max(Grid.FloorAt(lead.X) + 1, Atlas.Top - 1)).Seat;
            if (Enemies.Any(e => WireLive(e) && Math.Abs(Grid.FloorAt(e.Wire.Value.ox) - Grid.FloorAt(lead.X)) <= 1))
            {
                int plain = Grid.CostMap(lead.X, lead.Y, null, out _, 99999)[goal.x, goal.y];
                int round = Grid.CostMap(lead.X, lead.Y, null, out _, 99999, toll: (a, b, c, d) => WireOn(a, b, c, d) != null ? -1 : 0)[goal.x, goal.y];
                int d = round < 0 ? 99 : (round - plain) / 2;
                BodyTele("detour." + (d == 0 ? "0" : d <= 4 ? "1-4" : d <= 9 ? "5-9" : d <= 15 ? "10-15" : d < 99 ? "16+" : "none"));
            }
        }
        foreach (var r in Ropes())
        {
            var by = Players.Where(p => Takeable(p) && InRopeReach(p.X, p.Y, r.x, r.y)).ToList();
            if (by.Count == 0) { BodyTele("at.nobody"); continue; }
            if (by.Count == 1 && BotRope == BotWay.Random) _ropeCases.Add((_turnCount, (int)RopeWay(by[0]), Players.Count(p => Takeable(p) && p.Ammo > 0 && Util.TileDist(p.X, p.Y, r.x, r.y) <= p.Weapon.MaxRange && Grid.CanSee(p.X, p.Y, r.x, r.y)),
                Players.Any(p => Takeable(p) && CanTarget(p, r.e)) ? 1 : 0, SquadHp(), FoeHp()));
            int guns = Players.Count(p => Takeable(p) && p.Ammo > 0 && Util.TileDist(p.X, p.Y, r.x, r.y) <= p.Weapon.MaxRange && Grid.CanSee(p.X, p.Y, r.x, r.y));
            bool shot = Players.Any(p => Takeable(p) && CanTarget(p, r.e));
            BodyTele($"at.{(by.Count == 1 ? "one" : "more")}.{(guns <= 1 ? "1gun" : guns == 2 ? "2guns" : "3guns")}.{(shot ? "perchshot" : "noshot")}");
        }
    }

    /// The greedy player's answer to a rope over this soldier. True when it did something.
    bool BotOnRope(Unit u)
    {
        if (!Atlas.Tall || !Takeable(u) || !RopeAt(u.X, u.Y)) return false;
        var way = RopeWay(u); if (way == BotWay.Ignore) return false;
        var r = Ropes().First(r => RopeShown(r.x, r.y) && InRopeReach(u.X, u.Y, r.x, r.y));
        if (way == BotWay.Plan)
        {
            // hit him where he hangs, if that is likely to end it; else the shot first and then whichever is better
            if (CanTarget(u, r.e) && r.e.Hp <= u.Weapon.DmgMax && Combat.ComputeOdds(Grid, u, r.e).HitChance >= 55) { IssueShoot(r.e); return true; }
            if (u.ActionsLeft >= 2 && TakeBestShot(u)) return true;
            int guns = Players.Count(p => Takeable(p) && p.Ammo > 0 && (p == u || p.OnOverwatch) && Util.TileDist(p.X, p.Y, r.x, r.y) <= p.Weapon.MaxRange && Grid.CanSee(p.X, p.Y, r.x, r.y));
            way = CanWatch(u) && (guns >= 2 || r.e.Hp <= u.Weapon.DmgMax && u.Hp > RopeDmg + 3) ? BotWay.Watch : BotWay.Usual;
        }
        if (way == BotWay.Watch)
        {
            if (!CanWatch(u) || u.HasStatus(StatusKind.Disoriented)) return false;
            BodyTele("bot.watch"); DoOverwatch(); return true;
        }
        if (MoveCost == null) return false;
        var nearest = AliveEnemies().OrderBy(e => Util.TileDist(u.X, u.Y, e.X, e.Y)).FirstOrDefault(); (int, int)? adv = nearest != null ? (nearest.X, nearest.Y) : null;
        int bx = -1, by = -1; float best = float.NegativeInfinity;
        for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++)
        {
            int c = MoveCost[x, y]; if (c <= 0 || RopeAt(x, y)) continue;
            int need = c <= u.MoveBudget ? 1 : 2; if (need > u.ActionsLeft) continue;
            float s = ScoreDestTile(u, x, y, need, nearest, adv);
            if (s > best) { best = s; bx = x; by = y; }
        }
        if (bx < 0) return false;
        BodyTele("bot.leave"); IssueMove(bx, by); return true;
    }
}
