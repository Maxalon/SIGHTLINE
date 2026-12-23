using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// WHAT A SECOND VERB OR A CAPSTONE IS WORTH TO THE BOTS, in the search's own units (Game.BotVerbs.cs). The
// board is changed as the verb would change it, the follow-ups are priced, the board is put back. Only what
// is in `Enemies` is read, which under the fog is what the squad knows. Nothing here draws a die.
public partial class Game
{
    /// Kinds handed to the search: 9 = the second verb here, 10 = the capstone here, 1 = walk there first.
    const int KVerb2 = 9, KCap = 10;

    /// The gain a verb must show before its cooldown is worth starting.
    static float VerbHold(UpId id) => id switch { UpId.Breach => 0.5f, UpId.RunAndGun => 0.6f, _ => 0.5f };

    /// Worth its price only while the others still have their shots.
    static bool IsSetupVerb(UpId id) => id is UpId.Breach;

    bool RealFoe(Unit t) => _trueEnemies == null || _trueEnemies.Contains(t);

    /// What `u` does with what is left after an order that cost one action.
    float RestValue(Unit u, float inc, float g, float duck)
    {
        float best = inc + g;
        if (u.ActionsLeft < 2) return best;
        best = MathF.Max(best, duck);
        float s = FollowShot(u, out var at);
        if (at != null) best = MathF.Max(best, s - WExposure * Incoming(u, u.X, u.Y, true, false, null) + g);
        return best;
    }

    void PriceClassVerbs(Unit u, List<Unit> squad, List<(int x, int y, int n, float inc, float g)> tiles, float duck, Action<float, int, int, int, Unit> consider)
    {
        foreach (var id in new[] { u.Verb2, u.Capstone })
            if (VerbReady(u, id)) PriceClassVerb(id, u, squad, tiles, duck, consider);
    }

    void PriceClassVerb(UpId id, Unit u, List<Unit> squad, List<(int x, int y, int n, float inc, float g)> tiles, float duck, Action<float, int, int, int, Unit> consider)
    {
        float hold = VerbHold(id);
        var here = tiles.Find(t => t.x == u.X && t.y == u.Y);
        var mates = squad.Where(p => p != u && p.CanAct).ToList();
        var body = Players.Where(p => p.Alive && !p.Downed && p != u).ToList();
        float Fire() => body.Sum(p => Incoming(p, p.X, p.Y, p.FiredThisTurn && !p.MovedAfterFire, p.Hunkered, null));
        switch (id)
        {
            case UpId.Breach:
            {
                var spots = new HashSet<(int x, int y)>();
                foreach (var e in Enemies)
                    if (e.Alive && e.Active && RealFoe(e) && Util.ChebyDist(u.X, u.Y, e.X, e.Y) <= BreachReach + 1 + u.MoveBudget / 2)
                        for (int x = e.X - 1; x <= e.X + 1; x++) for (int y = e.Y - 1; y <= e.Y + 1; y++)
                            if (Grid.IsCover(x, y) || Grid.InBounds(x, y) && WallsOf(x, y).Any()) spots.Add((x, y));
                if (spots.Count == 0) return;
                var before = mates.Select(p => FollowShot(p, out _)).ToList(); float fire0 = Fire();
                foreach (var (sx, sy) in spots)
                {
                    var hit = Enemies.Where(e => e.Alive && e.Active && Util.ChebyDist(e.X, e.Y, sx, sy) <= BreachRadius).Select(e => (e, ow: e.OnOverwatch, hk: e.Hunkered, daz: e.HasStatus(StatusKind.Disoriented))).ToList();
                    if (hit.Count == 0) continue;
                    var undo = SaveTile(sx, sy); BlowOpen(sx, sy);
                    float v = 0;
                    foreach (var (e, ow, _, daz) in hit) { if (ow) v += 1.6f; e.OnOverwatch = false; e.Hunkered = false; if (!daz) e.AddStatus(StatusKind.Disoriented, 1); }
                    v += WExposure * (fire0 - Fire());
                    v += Discounted(mates.Select((p, i) => FollowShot(p, out _) - before[i]).ToList());
                    bool near = BreachFrom(u.X, u.Y, sx, sy);
                    float stay = near ? v + RestValue(u, -WExposure * Incoming(u, u.X, u.Y, false, false, null), here.g, duck) : 0;
                    foreach (var (e, ow, hk, daz) in hit) { e.OnOverwatch = ow; e.Hunkered = hk; if (!daz) e.Statuses.RemoveAll(s => s.Kind == StatusKind.Disoriented); }
                    undo();
                    if (near) { if (BreachOk(u, sx, sy)) consider(stay - hold, KVerb2, sx, sy, null); continue; }
                    foreach (var t in tiles)
                        if (t.n == 1 && u.ActionsLeft >= 2 && BreachFrom(t.x, t.y, sx, sy))
                            consider(v + t.inc + t.g - hold - 0.4f, 1, t.x, t.y, null);
                }
                return;
            }
            case UpId.RunAndGun:
            {
                if (_refundedThisTurn.Contains(u) || u.Ammo <= 0 || u.FiredThisTurn) return;
                float best = float.NegativeInfinity;
                foreach (var t in tiles)
                {
                    if (t.n > u.ActionsLeft) continue;
                    float s = ShotFrom(u, t.x, t.y, out _);
                    if (s <= 0) continue;
                    float end = -WExposure * Incoming(u, t.x, t.y, true, false, null) + t.g;
                    if (u.ActionsLeft - t.n >= 1) end = MathF.Max(end, duck);
                    best = MathF.Max(best, s + end - 0.4f * t.n);
                }
                if (best > float.NegativeInfinity) consider(best - hold, KVerb2, u.X, u.Y, null);
                return;
            }
        }
    }

    float ShotFrom(Unit u, int x, int y, out Unit at)
    {
        int ox = u.X, oy = u.Y; u.X = x; u.Y = y;
        float v = FollowShot(u, out at);
        u.X = ox; u.Y = oy; return v;
    }

    /// Everything BlowOpen can change on a tile; the result puts it back.
    Action SaveTile(int x, int y)
    {
        var g = Grid; var t = g.Tiles[x, y]; int hp = g.CoverHp[x, y], seed = g.CoverSeed[x, y];
        var walls = WallsOf(x, y).Select(e => (e, k: g.KindOf(e), hp: e.Vertical ? g.EdgeVHp?[e.X, e.Y] ?? 0 : g.EdgeHHp?[e.X, e.Y] ?? 0)).ToList();
        bool hadHp = g.EdgeVHp != null;
        return () =>
        {
            g.Tiles[x, y] = t; g.CoverHp[x, y] = hp; g.CoverSeed[x, y] = seed;
            foreach (var (e, k, h) in walls)
                if (e.Vertical) { g.EdgeV[e.X, e.Y] = k; if (hadHp) g.EdgeVHp[e.X, e.Y] = h; else g.EdgeVHp[e.X, e.Y] = g.MaxEdgeHp(k); }
                else { g.EdgeH[e.X, e.Y] = k; if (hadHp) g.EdgeHHp[e.X, e.Y] = h; else g.EdgeHHp[e.X, e.Y] = g.MaxEdgeHp(k); }
        };
    }

    /// Give the order a price was handed out for. False when the rules refuse it.
    bool IssueClassVerb(Unit u, int kind, int x, int y)
    {
        var v = VerbOf(kind == KCap ? u.Capstone : u.Verb2);
        if (v == null || !v.Can(this, u) || !VerbTakes(v, u, x, y)) return false;
        int cd = u.VerbCd; bool used = u.CapUsed;
        v.Do(this, u, x, y);
        return u.VerbCd != cd || u.CapUsed != used;
    }

    /// Every tile `u` can stand on this turn, priced as the search prices it, and the safest one a move away.
    List<(int x, int y, int n, float inc, float g)> BotTiles(Unit u, out float duck)
    {
        var tiles = new List<(int x, int y, int n, float inc, float g)>(); duck = float.NegativeInfinity;
        for (int x = 0; x < Grid.W; x++) for (int y = 0; y < Grid.H; y++)
        {
            int c = (x, y) == (u.X, u.Y) ? 0 : MoveCost[x, y]; if (c < 0 || c == 0 && (x, y) != (u.X, u.Y)) continue;
            int n = c == 0 ? 0 : c <= u.MoveBudget ? 1 : 2; if (n > u.ActionsLeft) continue;
            float inc = -WExposure * Incoming(u, x, y, false, false, null);
            tiles.Add((x, y, n, inc, 0));
            if (n <= 1 && inc > duck) duck = inc;
        }
        return tiles;
    }

    /// The greedy player's look at its second verb: the same prices, against standing, shooting and watching from here.
    bool GreedyClassVerb(Unit u)
    {
        if (!VerbReady(u, u.Verb2) && !VerbReady(u, u.Capstone)) return false;
        if (!Enemies.Any(e => e.Alive && e.Active && Util.TileDist(e.X, e.Y, u.X, u.Y) <= e.Weapon.MaxRange + e.Mobility + 2)) return false;
        var tiles = BotTiles(u, out float duck);
        float here = -WExposure * Incoming(u, u.X, u.Y, false, false, null), plain = MathF.Max(here + 1.6f, duck);
        float s = FollowShot(u, out _);
        if (s > 0) plain = MathF.Max(plain, s + MathF.Max(-WExposure * Incoming(u, u.X, u.Y, true, false, null), u.ActionsLeft >= 2 ? duck : float.NegativeInfinity));
        float best = plain; (int k, int x, int y) act = default;
        PriceClassVerbs(u, Players.Where(p => p.CanAct && !p.IsVip && p.Carrying == null).ToList(), tiles, duck,
            (v, k, x, y, _) => { if (k is KVerb2 or KCap && v > best) { best = v; act = (k, x, y); } });
        return act.k != 0 && IssueClassVerb(u, act.k, act.x, act.y);
    }
}
