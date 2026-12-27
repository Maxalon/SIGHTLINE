using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE SEARCH LEARNS THE SIGNATURE VERBS (MARK, GRAPPLE, PIN, SLIPSTREAM, PATCH).
//
// The one-step search prices a soldier's own shot, watch, hunker, reload and move. A verb whose value
// is somebody else's better shot, or an enemy's worse one, read as inert to it. Here each verb gets a
// score in the search's own units (WExposure per expected HP lost, SearchShotValue per shot):
//
//   setup verbs (MARK, GRAPPLE, PIN)  the board is changed as the verb would change it, the best shot
//                                     of every soldier still to act is priced before and after, and the
//                                     board is put back. A two-ply search, restricted to setups.
//   PIN                               also the incoming fire it takes off the squad.
//   PATCH                             the hit points given back, dearer the closer to death.
//   SLIPSTREAM                        a dash for one action that no watcher answers. For that to be
//                                     worth something, an ordinary walk is charged for the lanes it crosses.
//
// Spending a cooldown has a price: a verb is used only when it beats the plain options by its HOLD.
// SIGHTLINE_BOTVERBS=0 restores the old search exactly. Greedy and sloppy never come here.
public partial class Game
{
    public static bool BotVerbs = true;
    bool VerbSearch => BotSearch && BotVerbs;

    /// What keeping the verb ready is worth: a quarter of its average gain (over 20 campaigns at heat 0,
    /// counting only the turns on which it beat every plain option; docs/measurements/power-2026-12).
    static float HoldValue(AbilityKind k) => k switch
    {
        AbilityKind.Mark => 0.2f, AbilityKind.Pin => 0.35f, AbilityKind.Slipstream => 0.55f,
        AbilityKind.Heal => 0.6f, AbilityKind.Grapple => 0.75f, _ => 0f,
    };

    /// Is the search the one deciding right now? (The early exits of SearchStep, asked beforehand.)
    bool SearchEngaged()
    {
        if (_turnCount > 16 || (Objective == Objective.Rescue && !CaptiveLocked && _turnCount > 12)) return false;
        return Enemies.Any(e => e.Alive && e.Active && Players.Any(p => p.CanAct && !p.IsVip
            && Util.TileDist(e.X, e.Y, p.X, p.Y) <= e.Weapon.MaxRange + e.Mobility + 2));
    }

    // ── second ply: the follow-up of the soldiers still to act ─────────────────────────────────
    bool SearchCanShoot(Unit u, Unit e) =>
        e.Alive && (e.Active || e == Hvt) && Util.TileDist(u.X, u.Y, e.X, e.Y) <= u.Weapon.MaxRange
        && Grid.CanSee(u.X, u.Y, e.X, e.Y);

    /// The best shot `u` has from where it stands, 0 without one.
    float FollowShot(Unit u, out Unit at)
    {
        float best = 0; at = null;
        if (!u.CanAct || u.Ammo <= 0 || AttackSpent(u)) return 0;
        foreach (var e in Enemies)
            if (SearchCanShoot(u, e))
            {
                float v = SearchShotValue(u, u.X, u.Y, e, u.FiredThisTurn && !u.RunGun);
                if (v > best) { best = v; at = e; }
            }
        return best;
    }

    /// Follow-ups of the soldiers of `mates`, best first and discounted: the second and third shot into
    /// one setup often find the target already down.
    static float Discounted(List<float> gains)
    {
        gains.Sort((a, b) => b.CompareTo(a));
        float s = 0, w = 1f; foreach (var g in gains) { s += MathF.Max(0, g) * w; w *= 0.7f; }
        return s;
    }

    float HitValue(Unit e, int dmg)
    {
        float threat = 0.7f + PriorityWeight(e) / 30f + (e == Hvt ? (Objective == Objective.Decapitate ? 2.5f : 0.3f) : 0);
        int d = Math.Min(Math.Max(1, dmg), e.Hp);
        return (d * 0.6f + (float)d / Math.Max(1, e.Hp) * 3f + (d >= e.Hp ? WKill : 0)) * threat;
    }

    // ── overwatch lanes, for ordinary walks ────────────────────────────────────────────────────
    List<Unit> KnownWatchers(Unit u) => Combat.IgnoresOverwatch(u) ? new List<Unit>()
        : Enemies.Where(e => e.Alive && e.OnOverwatch && !e.ReactedThisTurn && e.Ammo > 0).ToList();

    /// Expected HP a walk to (x,y) costs in reaction fire: each watcher fires once, at the first tile it sees.
    float LaneRisk(Unit u, List<Unit> watchers, (int, int)[,] from, int x, int y)
    {
        if (watchers.Count == 0 || (x, y) == (u.X, u.Y)) return 0;
        int ox = u.X, oy = u.Y; float sum = 0;
        var path = Grid.ReconstructPath(from, ox, oy, x, y);
        foreach (var w in watchers)
            foreach (var (tx, ty) in path)
            {
                if (Util.TileDist(w.X, w.Y, tx, ty) > w.Weapon.MaxRange || !Grid.HasLineOfSight(w.X, w.Y, tx, ty)) continue;
                if (w.OwFocused && !InOwCone(w, tx, ty)) continue;
                u.X = tx; u.Y = ty;
                var o = Combat.ComputeOdds(Grid, w, u);
                o.HitChance = Util.Clamp(o.HitChance - 10 + (w.OwFocused ? Combat.FocusOwAim : 0), 1, 95);
                sum += Combat.ExpectedDamage(u, o) * (w.OwBrace ? 0.6f : 1f);
                u.X = ox; u.Y = oy;
                break;
            }
        return sum;
    }

    // ── the verbs ──────────────────────────────────────────────────────────────────────────────
    /// Score `u`'s signature verb and hand every candidate to `consider(value, kind, x, y, target)`:
    /// kind 6 = use it here on target, 7 = slipstream to (x,y), 1 = walk to (x,y) to use it next.
    void SearchVerbs(Unit u, List<Unit> squad, List<(int x, int y, int n, float inc, float g)> tiles, float duck,
                     Action<float, int, int, int, Unit> consider)
    {
        if (u.Ability == AbilityKind.None || u.AbilityCd > 0 || u.ActionsLeft < 1) return;
        float hold = HoldValue(u.Ability);
        var here = tiles.Find(t => t.x == u.X && t.y == u.Y);
        bool real(Unit t) => _trueEnemies == null || _trueEnemies.Contains(t);   // never aim at a last-seen ghost
        var mates = squad.Where(p => p != u && p.CanAct).ToList();
        int ox = u.X, oy = u.Y;

        // what `u` itself does with the action it has left after a verb that costs one
        float Rest(float stay, bool canDuck)
        {
            float best = stay;
            if (u.ActionsLeft < 2) return best;
            if (canDuck) best = MathF.Max(best, duck);
            float s = FollowShot(u, out var at);
            if (at != null) best = MathF.Max(best, s - WExposure * Incoming(u, u.X, u.Y, true, false, null) + here.g);
            return best;
        }

        switch (u.Ability)
        {
            case AbilityKind.Mark:
            {
                if (!CanAbility(u)) return;
                var before = mates.Select(p => FollowShot(p, out _)).ToList();
                foreach (var e in Enemies.ToList())
                {
                    if (!MarkTargetOk(u, e) || !real(e) || (!e.Active && e != Hvt)) continue;
                    bool hh = e.MarkedByHeadhunter;
                    e.Marked = true; e.MarkedByHeadhunter = u.HasSpec(Spec.Headhunter);
                    var gains = mates.Select((p, i) => FollowShot(p, out _) - before[i]).ToList();
                    float v = Discounted(gains) + Rest(here.inc + here.g, true);
                    if (BotSynergy && HasBoon(UpIds.PackHunt) && mates.Count > 0) v += mates.Max(p => KillOdds(p, e) * (GoAgain(u, e) + GoAgain(p, e)));
                    e.Marked = false; e.MarkedByHeadhunter = hh;
                    consider(v - hold, 6, ox, oy, e);
                }
                return;
            }
            case AbilityKind.Grapple:
            {
                if (u.ShovedThisTurn) return;
                int reach = GrappleReachFor(u);
                var before = mates.Select(p => FollowShot(p, out _)).ToList();
                foreach (var e in Enemies.ToList())
                {
                    if (!e.Alive || !real(e) || (!e.Active && e != Hvt) || (e.IsVip && CaptiveLocked)) continue;
                    foreach (var t in tiles)
                    {
                        int cd = Util.ChebyDist(t.x, t.y, e.X, e.Y);
                        if (cd == 0 || cd > reach || t.n > u.ActionsLeft - 1) continue;
                        bool stay = (t.x, t.y) == (ox, oy);
                        if (stay && !GrappleTargetOk(u, e) || !GrappleReaches(t.x, t.y, e.X, e.Y, reach)) continue;
                        int ex = e.X, ey = e.Y, hp = e.Hp; bool ow = e.OnOverwatch, hk = e.Hunkered;
                        var (gx, gy) = GrappleDir(t.x, t.y, ex, ey); var (nx, ny) = Grid.Beside(ex, ey, gx, gy);
                        bool slides = Grid.Push(ex, ey, gx, gy, out int fall) && (nx, ny) != (t.x, t.y)
                                      && !Players.Any(p => p != u && p.Alive && p.X == nx && p.Y == ny)
                                      && !Enemies.Any(o => o != e && o.Alive && o.X == nx && o.Y == ny);
                        int dmg = (slides ? 0 : Combat.ShoveCollisionDamage) + (u.HasSpec(Spec.Breacher) ? Combat.ShoveCollisionDamage : 0);
                        float v = dmg > 0 ? HitValue(e, dmg) : 0;
                        if (slides && fall > 0) v += HitValue(e, Deadly(fall) && !WardCatches(e, fall) ? hp : Math.Min(fall, hp - 1));
                        if (ow) v += 1.6f;                                    // the mirror of what holding a watch is worth
                        if (slides && Grid.IsFire(nx, ny)) v += HitValue(e, Unit.BurnDamage);
                        u.X = t.x; u.Y = t.y;
                        if (slides) { e.X = nx; e.Y = ny; }
                        e.OnOverwatch = false; e.Hunkered = false; e.Hp = Math.Max(1, hp - dmg);
                        if (dmg < hp)
                            v += Discounted(mates.Select((p, i) => FollowShot(p, out _) - before[i]).ToList());
                        float end = -WExposure * Incoming(u, t.x, t.y, false, false, dmg >= hp ? e : null) + t.g;
                        v += stay ? Rest(end, true) : end - 0.4f * t.n;
                        u.X = ox; u.Y = oy; e.X = ex; e.Y = ey; e.OnOverwatch = ow; e.Hunkered = hk; e.Hp = hp;
                        consider(v - hold, stay ? 6 : 1, t.x, t.y, e);
                    }
                }
                return;
            }
            case AbilityKind.Pin:
            {
                if (!CanAbility(u)) return;
                int radius = 1 + Upgrades.Sum(u, Stat.PinRadius);
                var body = Players.Where(p => p.Alive && !p.Downed && p != u).ToList();
                float Fire() => body.Sum(p => Incoming(p, p.X, p.Y, p.FiredThisTurn && !p.MovedAfterFire, p.Hunkered, null));
                float fire0 = Fire();
                var before = mates.Select(p => FollowShot(p, out _)).ToList();
                foreach (var e in Enemies.ToList())
                {
                    if (!PinTargetOk(u, e) || !real(e) || (!e.Active && e != Hvt)) continue;
                    var hit = Enemies.Where(o => o.Alive && Grid.Near(o.X, o.Y, e.X, e.Y, radius)).Select(o => (o, was: o.Pinned)).ToList();
                    foreach (var (o, _) in hit) o.Pinned = Math.Max(1, o.Pinned);
                    float v = WExposure * (fire0 - Fire())
                              + Discounted(mates.Select((p, i) => FollowShot(p, out _) - before[i]).ToList())
                              - WExposure * Incoming(u, ox, oy, false, false, null) + here.g + 1.6f;   // it ends the turn on overwatch
                    foreach (var (o, was) in hit) o.Pinned = was;
                    consider(v - hold, 6, ox, oy, e);
                }
                return;
            }
            case AbilityKind.Slipstream:
            {
                if (!CanAbility(u)) return;
                int left = u.ActionsLeft - (1 + Upgrades.Sum(u, Stat.SlipCost));
                bool amb = u.FiredFromConcealment;
                foreach (var t in tiles)
                {
                    if ((t.x, t.y) == (ox, oy)) continue;
                    float v = t.inc + t.g;
                    if (left >= 1 && u.Ammo > 0)
                    {
                        u.X = t.x; u.Y = t.y; if (u.HasSpec(Spec.Phantom)) u.FiredFromConcealment = true;
                        float s = FollowShot(u, out _);
                        u.X = ox; u.Y = oy; u.FiredFromConcealment = amb;
                        if (s > 0) v = MathF.Max(v, s - WExposure * Incoming(u, t.x, t.y, true, false, null) + t.g);
                    }
                    consider(v - 0.3f - hold, 7, t.x, t.y, null);
                }
                return;
            }
            case AbilityKind.Heal:
            {
                foreach (var t in tiles)
                {
                    if (t.n > u.ActionsLeft - 1) continue;
                    bool stay = (t.x, t.y) == (ox, oy);
                    u.X = t.x; u.Y = t.y; var p = MostWoundedAdjacentAlly(u); u.X = ox; u.Y = oy;
                    if (p == null) continue;
                    float v, h = hold;
                    if (p.Downed) { v = 14f; h = 0; }          // a soldier back is a soldier kept
                    else
                    {
                        int amount = Math.Min(Unit.PatchHeal + Upgrades.Sum(u, Stat.PatchHeal), p.MaxHp - p.Hp);
                        float before = Incoming(p, p.X, p.Y, p.FiredThisTurn && !p.MovedAfterFire, p.Hunkered, null);
                        int hp = p.Hp; p.Hp += amount;
                        float after = Incoming(p, p.X, p.Y, p.FiredThisTurn && !p.MovedAfterFire, p.Hunkered, null);
                        p.Hp = hp;
                        v = 0.8f * amount * (1f + (float)(p.MaxHp - hp) / Math.Max(1, p.MaxHp)) + WExposure * MathF.Max(0, before - after);
                        if (u.HasSpec(Spec.FieldSurgeon) && (p.Wound > 0 && !p.Eased || p.Statuses.Count > 0)) v += 2f;
                    }
                    v += stay ? Rest(t.inc + t.g, true) : t.inc + t.g - 0.4f * t.n;
                    consider(v - h, stay ? 6 : 1, t.x, t.y, null);
                }
                return;
            }
        }
    }

    /// What keeping the mission's one frag is worth, on the scale of HoldValue.
    const float FragHold = 1.5f;

    /// A frag from here, or from a tile one move away: kind 8 = throw it at (x,y), 1 = walk to (x,y) first.
    void SearchThrows(Unit u, List<(int x, int y, int n, float inc, float g)> tiles, float duck, Action<float, int, int, int, Unit> consider)
    {
        if (!CanThrowFrag(u)) return;
        var spots = new Dictionary<(int, int), float>();
        foreach (var c in Enemies)
        {
            if (!c.Alive || (!c.Active && c != Hvt)) continue;
            for (int x = c.X - 1; x <= c.X + 1; x++) for (int y = c.Y - 1; y <= c.Y + 1; y++)
            {
                if (!Grid.InBounds(x, y) || spots.ContainsKey((x, y))) continue;
                float v = 0;
                foreach (var e in Enemies)
                    if (e.Alive && !Warded(e) && !(e == Vip && CaptiveLocked) && Grid.Near(x, y, e.X, e.Y, GrenadeAnim.Radius))
                        v += (HitValue(e, Combat.HardenedReduce(e, 3, false, telegraph: false)) + HitValue(e, Combat.HardenedReduce(e, 4, false, telegraph: false)) + HitValue(e, Combat.HardenedReduce(e, 5, false, telegraph: false))) / 3f;
                spots[(x, y)] = v;
            }
        }
        foreach (var t in tiles)
        {
            if (t.n > u.ActionsLeft - 1) continue;
            bool stay = (t.x, t.y) == (u.X, u.Y);
            float best = 0; (int x, int y) at = default;
            foreach (var (s, v) in spots)
            {
                if (v <= best || Util.TileDist(t.x, t.y, s.Item1, s.Item2) > GrenadeRange || !Grid.HasLineOfSight(t.x, t.y, s.Item1, s.Item2)) continue;
                if (Grid.Near(t.x, t.y, s.Item1, s.Item2, GrenadeAnim.Radius)
                    || Players.Any(p => p != u && p.Alive && Grid.Near(p.X, p.Y, s.Item1, s.Item2, GrenadeAnim.Radius))) continue;
                best = v; at = s;
            }
            if (best <= 0) continue;
            float end = -WExposure * Incoming(u, t.x, t.y, true, false, null) + t.g;
            if (u.ActionsLeft - t.n >= 2) end = MathF.Max(end, duck);
            consider(best + end - FragHold - 0.4f * t.n, stay ? 8 : 1, stay ? at.x : t.x, stay ? at.y : t.y, null);
        }
    }

    /// Issue what SearchVerbs chose. False when the rules refuse it, and the greedy routines take the step.
    bool IssueSearchVerb(Unit u, int kind, int x, int y, Unit t)
    {
        int cd = u.AbilityCd;
        if (kind == 7)
        {
            DoAbility();
            if (!u.Slipstreaming) return false;
            RecomputeMoveCost();
            _wasAt[(u, u.X, u.Y)] = _turnCount;
            IssueMove(x, y);
            if (_anims.Count == 0) DoHunker();
            return true;
        }
        switch (u.Ability)
        {
            case AbilityKind.Mark: IssueMark(u, t); break;
            case AbilityKind.Grapple: IssueGrapple(u, t); break;
            case AbilityKind.Pin: IssuePin(u, t); break;
            default: DoAbility(); break;
        }
        return u.AbilityCd != cd;
    }
}
