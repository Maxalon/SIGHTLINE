using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// WHAT THE BOTS MAKE OF A LIVE WIRE (src/Game.TowerBodies.cs). Every way of playing against it pays the same true price:
// 3 hit points when it is passed, steps when it is not.
//   ignore   does not know there is such a thing
//   usual    the obvious reply every time: always round it
//   random   one of the two, by a hash of the mission
//   plan     weighs them (the default)
public partial class Game
{
    public enum BotWay { Plan, Ignore, Usual, Random }
    public static BotWay BotDoor = BotWay.Plan;
    /// What a live wire is worth in half tiles of walking, for a bot that weighs it; for one that never passes.
    const int TollPlan = 20, TollNever = 400;

    int BotToll(int ax, int ay, int bx, int by)
    {
        if (BotDoor == BotWay.Ignore || WireOn(ax, ay, bx, by) == null) return 0;
        return BotDoor switch
        {
            BotWay.Usual => TollNever,
            BotWay.Random => WireRound ? TollNever : 0,
            _ => TollPlan,
        };
    }
    /// The reply of the random player in this mission: round, or through.
    bool WireRound => BotDoor == BotWay.Usual || BotDoor == BotWay.Random && (Util.Hash3(_run?.MapSeed ?? 0, _run?.Mission ?? 0, 7919) & 1) == 1;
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
    float WirePrice => BotDoor == BotWay.Plan ? WireDmg : WireRound ? 400f : 0f;

    // ── the count ──
    string _wireCase = "case -";
    /// Telemetry, once a player turn. The first turn on which a live wire lies on the shortest way of the soldier who is
    /// furthest up is the case of the mission: how much longer the way round is, and what the squad had by then. The random
    /// player's reply is dealt by a hash of the mission, so whatever becomes of it can be laid beside the other reply.
    void TeleWire()
    {
        if (!AiTele.On || !Atlas.Tall || _wireCase != "case -" || MainSite is not { Tower: true } house) return;
        var lead = Players.Where(p => p.Alive && !p.Downed && !p.IsVip).OrderByDescending(p => Grid.FloorAt(p.X)).ThenBy(p => Players.IndexOf(p)).FirstOrDefault();
        if (lead == null || Grid.FloorAt(lead.X) >= Atlas.Top || !Enemies.Any(WireLive)) return;
        var goal = house.Floors.ElementAt(Math.Max(Grid.FloorAt(lead.X) + 1, Atlas.Top - 1)).Seat;
        int plain = Grid.CostMap(lead.X, lead.Y, null, out _, 99999)[goal.x, goal.y];
        int round = Grid.CostMap(lead.X, lead.Y, null, out _, 99999, toll: (a, b, c, d) => WireOn(a, b, c, d) != null ? -1 : 0)[goal.x, goal.y];
        if (plain < 0 || round <= plain) return;
        _wireCase = $"case {(WireRound ? "round" : "pass")} detour {(round - plain) / 2} at {_turnCount} hp0 {SquadHp()} floor0 {Grid.FloorAt(lead.X)}";
    }
    int SquadHp() => Players.Where(p => p.Alive && !p.Downed && !p.IsVip).Sum(p => p.Hp);
}
