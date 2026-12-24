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
    static float VerbHold(UpId id) => id switch { UpId.Breach => 0.5f, UpId.RunAndGun => 0.6f, UpId.Shadow => 0.4f, UpId.DigIn => 0f, _ => 0.5f };

    /// One use: a good moment early on, any fair one later.
    float CapHold => MathF.Max(0.5f, 3.5f - 0.5f * _turnCount);

    /// Worth its price only while the others still have their shots.
    static bool IsSetupVerb(UpId id) => id is UpId.Breach or UpId.Flush or UpId.ScanPulse;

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
        // a ranger about to send somebody running: a soldier without a good shot covers the run first
        if (!u.OnOverwatch && u.Ammo > 0 && !u.HasStatus(StatusKind.Disoriented) && !AttackSpent(u))
            foreach (var r in squad)
            {
                if (r == u || !VerbReady(r, UpId.Flush) || r.Ammo <= 0) continue;
                float best = 0;
                foreach (var e in Enemies.ToList())
                {
                    if (!RealFoe(e) || !FlushOk(r, e)) continue;
                    int ex = e.X, ey = e.Y;
                    foreach (var (x, y) in FleePath(r.X, r.Y, e, seen: true)) { e.X = x; e.Y = y; if (CanTarget(u, e)) best = MathF.Max(best, SearchShotValue(u, u.X, u.Y, e, false)); }
                    e.X = ex; e.Y = ey;
                }
                if (best > 0) consider(0.65f * best + tiles.Find(t => t.x == u.X && t.y == u.Y).inc, 3, u.X, u.Y, null);
            }
    }

    void PriceClassVerb(UpId id, Unit u, List<Unit> squad, List<(int x, int y, int n, float inc, float g)> tiles, float duck, Action<float, int, int, int, Unit> consider)
    {
        float hold = Upgrades.Of(id).Kind == UpKind.Capstone ? (id switch { UpId.Fury => 0.4f, UpId.Scythe or UpId.MassTriage => 0.6f, _ => 1f }) * CapHold : VerbHold(id);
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
                    var hit = Enemies.Where(e => e.Alive && e.Active && Grid.Near(sx, sy, e.X, e.Y, BreachRadius)).Select(e => (e, ow: e.OnOverwatch, hk: e.Hunkered, daz: e.HasStatus(StatusKind.Disoriented))).ToList();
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
            case UpId.Flush:
            {
                if (u.Ammo <= 0 || AttackSpent(u)) return;
                float fire0 = Fire(); var before = mates.Select(p => FollowShot(p, out _)).ToList();
                foreach (var t in tiles)
                {
                    if (t.n > u.ActionsLeft - 1 || t.n > 1) continue;
                    bool stay = (t.x, t.y) == (u.X, u.Y); int ox = u.X, oy = u.Y;
                    foreach (var e in Enemies.ToList())
                    {
                        if (!RealFoe(e) || Util.TileDist(t.x, t.y, e.X, e.Y) > FlushRange) continue;
                        u.X = t.x; u.Y = t.y;
                        var way = FlushOk(u, e) ? FleePath(t.x, t.y, e, seen: true) : null;
                        if (way == null || way.Count == 0) { u.X = ox; u.Y = oy; continue; }
                        // reaction fire on the way, then what the rest can do about it where it stops
                        float v = 0; int ex = e.X, ey = e.Y; bool ow = e.OnOverwatch, hk = e.Hunkered;
                        foreach (var w in RunWatchers(e, way).ToList())
                        {
                            float s = 0;
                            foreach (var (x, y) in way) { e.X = x; e.Y = y; if (CanTarget(w, e)) s = MathF.Max(s, SearchShotValue(w, w.X, w.Y, e, false)); }
                            e.X = ex; e.Y = ey; v += 0.8f * s;
                        }
                        (e.X, e.Y) = way[^1]; e.OnOverwatch = e.Hunkered = false;
                        v += (ow ? 1.6f : 0) + WExposure * (fire0 - Fire()) + Discounted(mates.Select((p, i) => FollowShot(p, out _) - before[i]).ToList());
                        float end = -WExposure * Incoming(u, t.x, t.y, true, false, null) + t.g;
                        if (stay && u.ActionsLeft >= 2)
                        {
                            bool fired = u.FiredThisTurn; u.FiredThisTurn = true; u.Ammo--;
                            v += FollowShot(u, out _); u.FiredThisTurn = fired; u.Ammo++;
                        }
                        e.X = ex; e.Y = ey; e.OnOverwatch = ow; e.Hunkered = hk; u.X = ox; u.Y = oy;
                        if (stay && u.ActionsLeft >= 2) end = MathF.Max(end, duck);
                        consider(v + end - hold - 0.4f * t.n, stay ? KVerb2 : 1, stay ? ex : t.x, stay ? ey : t.y, null);
                    }
                }
                return;
            }
            case UpId.Shadow:
            {
                if (u.Shadowed > 0 || ShadowSpoilers(u).Any()) return;
                float amb = 0, best = float.NegativeInfinity;
                u.Shadowed = 2;
                if (u.ActionsLeft >= 2) amb = FollowShot(u, out _);
                foreach (var t in tiles)
                    if (t.n <= u.ActionsLeft - 1 && t.n <= 1) best = MathF.Max(best, -WExposure * Incoming(u, t.x, t.y, false, false, null) + t.g - 0.4f * t.n);
                u.Shadowed = 0;
                if (amb > 0) best = MathF.Max(best, amb - WExposure * Incoming(u, u.X, u.Y, true, false, null) + here.g);
                // the ambush that comes with it is next turn's
                if (Enemies.Any(e => e.Alive && e.Active && Util.TileDist(e.X, e.Y, u.X, u.Y) <= u.Weapon.MaxRange + u.Mobility)) best += 1.6f;
                consider(best - hold, KVerb2, u.X, u.Y, null);
                return;
            }
            case UpId.Pierce:
            {
                if (u.Ammo <= 0 || AttackSpent(u)) return;
                foreach (var t in tiles)
                {
                    if (t.n > u.ActionsLeft - 1 || t.n > 1) continue;
                    bool stay = (t.x, t.y) == (u.X, u.Y); int ox = u.X, oy = u.Y; float best = 0; Unit at = null;
                    u.X = t.x; u.Y = t.y; u.Piercing = true;
                    foreach (var e in Enemies)
                    {
                        if (!RealFoe(e) || !e.Active && e != Hvt || !PierceOk(u, e)) continue;
                        float v = OnLine(u, e.X, e.Y).Where(o => o.Active).Sum(o => SearchShotValue(u, t.x, t.y, o, u.FiredThisTurn));
                        if (v > best) { best = v; at = e; }
                    }
                    u.Piercing = false; u.X = ox; u.Y = oy;
                    if (at == null) continue;
                    float end = -WExposure * Incoming(u, t.x, t.y, true, false, null) + t.g;
                    if (u.ActionsLeft - t.n >= 2) end = MathF.Max(end, duck);
                    consider(best + end - hold - 0.3f * t.n, stay ? KVerb2 : 1, stay ? at.X : t.x, stay ? at.Y : t.y, null);
                }
                return;
            }
            case UpId.KillLane:
            {
                if (!WatchFree(u)) return;
                foreach (var t in tiles)
                {
                    if (t.n > u.ActionsLeft - 1 || t.n > 1) continue;
                    bool stay = (t.x, t.y) == (u.X, u.Y); int ox = u.X, oy = u.Y; u.X = t.x; u.Y = t.y;
                    float best = 0; Unit at = null;
                    foreach (var e in Enemies)
                        if (e.Alive && e.Active && WatchLane(u, e.X, e.Y, 2, 0) is var v && v > best) { best = v; at = e; }
                    u.X = ox; u.Y = oy;
                    if (at != null) consider(best + t.inc + t.g - hold - 0.4f * t.n, stay ? KVerb2 : 1, stay ? at.X : t.x, stay ? at.Y : t.y, null);
                }
                return;
            }
            case UpId.Sweep:
            {
                if (u.Ammo < SweepRounds || AttackSpent(u)) return;
                foreach (var t in tiles)
                {
                    if (t.n > u.ActionsLeft - 1 || t.n > 1) continue;
                    bool stay = (t.x, t.y) == (u.X, u.Y); int ox = u.X, oy = u.Y; float best = 0; Unit at = null;
                    u.X = t.x; u.Y = t.y;
                    foreach (var e in Enemies)
                    {
                        if (!RealFoe(e) || !e.Alive || !e.Active || Util.TileDist(t.x, t.y, e.X, e.Y) > SweepReach) continue;
                        float v = InSweep(u, Atlas.Dx(t.x, e.X), e.Y - t.y).Where(o => o.Active).Take(SweepShots).Sum(o => SearchShotValue(u, t.x, t.y, o, u.FiredThisTurn, SweepAim));
                        if (v > best) { best = v; at = e; }
                    }
                    u.X = ox; u.Y = oy;
                    float end = -WExposure * Incoming(u, t.x, t.y, true, false, null) + t.g;
                    if (u.ActionsLeft - t.n >= 2) end = MathF.Max(end, duck);
                    if (at != null) consider(best + end - hold - 0.3f * t.n, stay ? KVerb2 : 1, stay ? at.X : t.x, stay ? at.Y : t.y, null);
                }
                return;
            }
            case UpId.DigIn:
            {
                if (u.DugIn || !WatchFree(u)) return;
                if (u.ActionsLeft >= 2 && FollowShot(u, out _) > 0) return;       // shoot first, dig after
                float fire0 = Fire(); int ox = u.X, oy = u.Y;
                foreach (var t in tiles)
                {
                    if (t.n > u.ActionsLeft - 1 || t.n > 1) continue;
                    bool stay = (t.x, t.y) == (ox, oy);
                    u.X = t.x; u.Y = t.y; u.DugIn = true;
                    float v = WExposure * (fire0 - Fire()) - WExposure * Incoming(u, t.x, t.y, stay && u.FiredThisTurn && !u.MovedAfterFire, false, null) + t.g;
                    if (Enemies.Any(e => e.Alive && e.Active && Util.TileDist(t.x, t.y, e.X, e.Y) <= u.Weapon.MaxRange + e.Mobility)) v += 1.6f;
                    u.X = ox; u.Y = oy; u.DugIn = false;
                    consider(v - hold - 0.4f * t.n, stay ? KVerb2 : 1, t.x, t.y, null);
                }
                return;
            }
            case UpId.Surge:
            {
                foreach (var t in tiles)
                {
                    if (t.n > u.ActionsLeft - 1 || t.n > 1) continue;
                    bool stay = (t.x, t.y) == (u.X, u.Y); int ox = u.X, oy = u.Y;
                    foreach (var p in Players)
                    {
                        u.X = t.x; u.Y = t.y; bool ok = SurgeOk(u, p); u.X = ox; u.Y = oy;
                        if (!ok || p.Ammo <= 0) continue;
                        // one more full-aim shot from where they stand. Somebody who has not acted yet has first claim on their own two
                        var was = (p.ActionsLeft, p.FiredThisTurn, p.ThrewThisTurn, p.OneShot);
                        p.ActionsLeft = 1; p.FiredThisTurn = p.ThrewThisTurn = p.OneShot = false;
                        float s = FollowShot(p, out _) * (was.ActionsLeft >= 2 ? 0.6f : 0.9f);
                        (p.ActionsLeft, p.FiredThisTurn, p.ThrewThisTurn, p.OneShot) = was;
                        if (s <= 0) continue;
                        float end = t.inc + t.g; if (stay) end = RestValue(u, t.inc, t.g, duck);
                        consider(s + end - hold - 0.4f * t.n, stay ? KVerb2 : 1, stay ? p.X : t.x, stay ? p.Y : t.y, null);
                    }
                }
                return;
            }
            case UpId.ScanPulse:
            {
                var near = Enemies.Where(e => e.Alive && e.Active && Util.TileDist(u.X, u.Y, e.X, e.Y) <= ScanReach && e.Scanned == 0).ToList();
                if (near.Count == 0) return;
                var before = mates.Select(p => FollowShot(p, out _)).ToList();
                foreach (var e in near) e.Scanned = 2;
                float v = 1.5f + 1.6f * near.Count(e => e.OnOverwatch) + 1.6f * Discounted(        // it lasts into the next turn
                    mates.Select((p, i) => FollowShot(p, out _) - before[i]).ToList()) + RestValue(u, here.inc, here.g, duck);
                foreach (var e in near) e.Scanned = 0;
                consider(v - hold, KVerb2, u.X, u.Y, null);
                return;
            }
            case UpId.Fury:
            {
                if (u.Ammo <= 0 || AttackSpent(u)) return;
                // the odds that each kill hands over the next shot, from here or from a step away
                foreach (var t in tiles)
                {
                    if (t.n > u.ActionsLeft - 1) continue;
                    int ox = u.X, oy = u.Y; u.X = t.x; u.Y = t.y;
                    var hits = Enemies.Where(e => SearchCanShoot(u, e)).Select(e => (v: SearchShotValue(u, u.X, u.Y, e, u.FiredThisTurn), k: KillChance(u, e))).OrderByDescending(h => h.k).ToList();
                    u.X = ox; u.Y = oy;
                    if (hits.Count == 0) continue;
                    float p = 1, extra = 0;
                    for (int i = 0; i < Math.Min(3, u.Ammo); i++) { if (i >= hits.Count) break; p *= hits[i].k; extra += p * (i + 1 < hits.Count && i + 1 < u.Ammo ? hits[i + 1].v : 1.6f); }
                    float end = -WExposure * Incoming(u, t.x, t.y, true, false, null) + t.g;
                    if (u.ActionsLeft - t.n >= 2) end = MathF.Max(end, duck);
                    consider(hits.Max(h => h.v) + end + extra - hold - 0.3f * t.n, KCap, u.X, u.Y, null);
                }
                return;
            }
            case UpId.Scythe:
            {
                if (u.ActionsLeft < 2 || u.Ammo <= 0 || AttackSpent(u) || !Enemies.Any(e => e.Alive && e.Active && Util.TileDist(u.X, u.Y, e.X, e.Y) <= 2 * u.MoveBudget + 3)) return;
                (int, int)[,] from; using (Truth()) Grid.CostMap(u.X, u.Y, (x, y) => IsOccupiedByOther(x, y, u), out from, u.MoveBudget * 2, CanTraverse(u));
                var lanes = KnownWatchers(u);
                foreach (var t in tiles)
                {
                    if (t.n < 1 || t.n > 2 || !Enemies.Any(e => e.Alive && e.Active && Util.TileDist(t.x, t.y, e.X, e.Y) <= u.MoveBudget + 3)) continue;
                    var way = Grid.ReconstructPath(from, u.X, u.Y, t.x, t.y);
                    var shots = RunShots(u, way); if (shots.Count == 0 || shots.All(s => !s.e.Active)) continue;
                    int ox = u.X, oy = u.Y; float v = 0; Unit sure = null;
                    foreach (var (e, at) in shots)
                    {
                        if (!e.Active) { v -= WWake; continue; }
                        (u.X, u.Y) = way[at]; v += SearchShotValue(u, u.X, u.Y, e, u.FiredThisTurn); if (e.Hp <= u.Weapon.DmgMin) sure = e; u.X = ox; u.Y = oy;
                    }
                    consider(v - WExposure * Incoming(u, t.x, t.y, true, false, sure) + t.g - WExposure * LaneRisk(u, lanes, from, t.x, t.y) - hold, KCap, t.x, t.y, null);
                }
                return;
            }
            case UpId.CertainShot:
            {
                float end = -WExposure * Incoming(u, u.X, u.Y, true, false, null) + here.g;
                foreach (var e in Enemies)
                    if (e.Active && RealFoe(e) && Vision.Shows(e) && CertainOk(u, e))
                    {
                        int d = CertainDamage(u, e);
                        consider(HitValue(e, d) + (d >= e.Hp ? -WExposure * Incoming(u, u.X, u.Y, true, false, e) + here.g : end) - hold, KCap, e.X, e.Y, null);
                    }
                return;
            }
            case UpId.FinalFire:
            {
                if (!FinalFireOk(u)) return;
                if (u.ActionsLeft >= 2 && FollowShot(u, out _) > 0) return;       // shoot first: it reloads
                int was = u.Ammo;
                foreach (var t in tiles)
                {
                    if (t.n > u.ActionsLeft - 1 || t.n > 1) continue;
                    bool stay = (t.x, t.y) == (u.X, u.Y); int ox = u.X, oy = u.Y;
                    u.X = t.x; u.Y = t.y; u.Ammo = u.Weapon.Clip;
                    float v = WatchLane(u, u.X, u.Y, u.Weapon.Clip, -10, again: 2);
                    u.X = ox; u.Y = oy; u.Ammo = was;
                    if (v <= 0) continue;
                    float inc = stay && u.FiredThisTurn && !u.MovedAfterFire ? -WExposure * Incoming(u, ox, oy, true, false, null) : t.inc;
                    consider(v + (was == 0 ? 5f : 1.2f * (u.Weapon.Clip - was) / u.Weapon.Clip) + inc + t.g - hold - 0.4f * t.n, stay ? KCap : 1, t.x, t.y, null);
                }
                return;
            }
            case UpId.MassTriage:
            {
                foreach (var t in tiles)
                {
                    if (t.n > u.ActionsLeft - 1 || t.n > 1) continue;
                    bool stay = (t.x, t.y) == (u.X, u.Y); int ox = u.X, oy = u.Y; float v = 0;
                    u.X = t.x; u.Y = t.y;
                    foreach (var p in TriageFor(u)) v += p.Downed ? 12f : Math.Min(TriageHeal, p.MaxHp - p.Hp) * (0.7f + 1.5f * (1 - p.Hp / (float)p.MaxHp));
                    u.X = ox; u.Y = oy;
                    if (v > 0) consider(v + (stay ? RestValue(u, t.inc, t.g, duck) : t.inc + t.g) - hold - 0.4f * t.n, stay ? KCap : 1, t.x, t.y, null);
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

    float KillChance(Unit u, Unit e)
    {
        var o = SmartOdds(u, u.X, u.Y, e);
        float pk = e.Hp <= o.DmgMinEff ? 1f : e.Hp <= o.DmgMaxEff ? 0.55f : e.Hp <= o.DmgMaxEff * 1.5f ? 0.25f * o.CritChance / 100f + 0.05f : 0f;
        return pk * o.HitChance / 100f;
    }

    /// What a watch from where `u` stands is worth: up to `shots` hostiles that are likely to move in it.
    float WatchLane(Unit u, int tx, int ty, int shots, int mod, int again = 0)
    {
        int dx = Atlas.Dx(u.X, tx), dy = ty - u.Y;
        if (BotWatch > 0 && VerbSearch) return WatchValue(u, u.X, u.Y, dx, dy, shots, mod, again);
        var v = new List<float>();
        foreach (var e in Enemies)
        {
            if (!e.Alive || !e.Active || e.Pinned > 0 || (dx != 0 || dy != 0) && !InConeDir(u.X, u.Y, dx, dy, e.X, e.Y)) continue;
            float d = Util.TileDist(u.X, u.Y, e.X, e.Y); if (d > u.Weapon.MaxRange + e.Mobility) continue;
            bool seen = d <= u.Weapon.MaxRange && Grid.CanSee(u.X, u.Y, e.X, e.Y);
            float s = SearchShotValue(u, u.X, u.Y, e, false, mod) * (seen ? 0.45f : 0.25f);      // it may stay put, or come another way
            for (int k = 0; k <= again; k++) { v.Add(s); s *= 0.75f; }                           // and be shot at again on its next tile
        }
        v.Sort((a, b) => b.CompareTo(a));
        return v.Take(Math.Min(shots, u.Ammo)).Sum();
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
        for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++)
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
