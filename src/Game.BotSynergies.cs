using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// WHAT THE PIECES OF Synergy.All ARE WORTH TO THE BOTS. PYRE, PACK HUNT and KILL BOX change the odds, so the search
// prices them already. This file prices what a hit or a kill LEAVES BEHIND (a mark, a pin, a fire, a hidden killer),
// what a watch is worth to a squad built for it, and what a card adds to a build (the `focus` policy only).
// Everything is priced by changing the board as the rule would, asking the same questions again, and putting it back.
public partial class Game
{
    public static bool BotSynergy = true;      // SIGHTLINE_BOTSYNERGY=0: the bots before Synergy.cs

    readonly Dictionary<(Unit, Unit), float> _afterHit = new(), _afterKill = new();
    bool _pricingAfter;

    /// Added to a shot's price: what its hit and its kill leave behind.
    float LeftBehind(Unit u, Unit e, float hit, float kill) => _pricingAfter || _afterHit.Count + _afterKill.Count == 0 ? 0
        : hit * _afterHit.GetValueOrDefault((u, e)) + kill * _afterKill.GetValueOrDefault((u, e));

    /// Once a step, for every soldier and hostile; empty when nobody has a piece that leaves something.
    void PriceLeftBehind(List<Unit> squad)
    {
        _afterHit.Clear(); _afterKill.Clear(); _boxWorth.Clear(); _goAgain.Clear();
        if (!BotSynergy || !VerbSearch || !Synergy.Live) return;
        bool pack = HasBoon(UpIds.PackHunt), box = HasBoon(UpIds.KillBox), fire = HasBoon(UpIds.Wildfire);
        _pricingAfter = true;
        try
        {
            foreach (var u in squad)
            {
                bool tracer = u.HasUp(UpId.Tracer), storm = u.HasUp(UpId.LeadStorm), rounds = u.HasUp(UpId.IncRounds);
                bool ghost = u.HasUp(UpId.Vanish);
                if (!pack && !box && !fire && !tracer && !storm && !rounds && !ghost && !Players.Any(p => p.HasUp(UpId.Relay))) continue;
                var mates = squad.Where(p => p != u && p.CanAct).ToList();
                List<float> before = null; float fire0 = 0;
                foreach (var e in Enemies.ToList())
                {
                    if (!e.Alive || !RealFoe(e) || (!e.Active && e != Hvt) || Util.TileDist(u.X, u.Y, e.X, e.Y) > u.Weapon.MaxRange + 2 * u.Mobility) continue;
                    bool burning = e.HasStatus(StatusKind.Burning), known = _hands.TryGetValue(e, out var who) && who.Contains(u);
                    bool marks = tracer && !e.Marked, pins = e.Pinned == 0 && storm;
                    float v = 0;
                    if (rounds && !burning) v += 0.8f * HitValue(e, Unit.BurnDamage) * MathF.Min(2f, RoundBurn(_run));
                    if ((marks || pins || (rounds && !burning && mates.Any(m => m.HasUp(UpId.Pyre)))) && mates.Count > 0)
                    {
                        before ??= mates.Select(p => FollowShot(p, out _)).ToList();
                        int pin = e.Pinned; bool mark = e.Marked;
                        if (marks) e.Marked = true;
                        if (pins) e.Pinned = 1;
                        if (rounds && !burning) e.AddStatus(StatusKind.Burning, 1);
                        v += Discounted(mates.Select((p, i) => FollowShot(p, out _) - before[i]).ToList());
                        if (rounds && !burning) e.Statuses.RemoveAll(s => s.Kind == StatusKind.Burning);
                        e.Marked = mark; e.Pinned = pin;
                    }
                    if (pins)
                    {
                        if (fire0 == 0) fire0 = SquadFire();
                        var all = PinTakes(e, StormReach).Append(e).ToList(); foreach (var o in all) o.Pinned = 1;
                        v += WExposure * MathF.Max(0, fire0 - SquadFire()); foreach (var o in all) o.Pinned = 0;
                    }
                    if (fire && rounds && !burning)
                    {
                        if (fire0 == 0) fire0 = SquadFire();
                        e.AddStatus(StatusKind.Burning, 1); v += WExposure * MathF.Max(0, fire0 - SquadFire()); e.Statuses.RemoveAll(s => s.Kind == StatusKind.Burning);
                    }
                    if (pack && (e.Marked || marks || PackMarks(e)) && !known) v += mates.Count == 0 ? 0 : mates.Max(p => KillOdds(p, e)) * GoAgain(u, e);      // a mate may finish it
                    if (v > 0) _afterHit[(u, e)] = v;

                    float k = 0;
                    if (fire && (burning || rounds)) k += FireTakes(e).Where(o => o.Active).Sum(o => HitValue(o, FireDamage) + (o.HasStatus(StatusKind.Burning) ? 0 : 0.7f * HitValue(o, Unit.BurnDamage)));
                    if ((e.Marked || marks) && Enemies.Any(o => o != e && o.Alive && o.Active) && Players.Any(p => p.Alive && !p.Downed && p.HasUp(UpId.Relay)))
                        k += 0.6f + (pack ? 0.6f : 0f);
                    if (ghost) k += (u.Shadowed > 0 || u.FiredFromConcealment ? 1f : 0.4f) * (1f + 0.7f * WExposure * Incoming(u, u.X, u.Y, true, false, e));
                    if (pack && (e.Marked || marks)) k += GoAgain(u, e) + (who == null ? 0 : who.Where(p => p != u).Sum(p => GoAgain(p, e)));
                    if (box) k += BoxWorth(e, squad);
                    if (k > 0) _afterKill[(u, e)] = k;
                }
            }
        }
        finally { _pricingAfter = false; }
    }

    /// What pinning everyone near `e`'s body is worth: the fire it takes off the squad and the shots it opens.
    readonly Dictionary<Unit, float> _boxWorth = new();
    float BoxWorth(Unit e, List<Unit> squad)
    {
        if (_boxWorth.TryGetValue(e, out float v)) return v;
        var near = PinTakes(e, BoxReach).ToList();
        if (near.Count > 0)
        {
            float fire = SquadFire(); var before = squad.Select(p => FollowShot(p, out _)).ToList();
            foreach (var o in near) o.Pinned = 1;
            v = WExposure * MathF.Max(0, fire - SquadFire()) + 0.7f * Discounted(squad.Select((p, i) => FollowShot(p, out _) - before[i]).ToList());
            foreach (var o in near) o.Pinned = 0;
        }
        return _boxWorth[e] = v;
    }

    /// PACK HUNT: what one more action and attack is worth to `p` with `dead` out of the way; 0 when it gets none.
    readonly Dictionary<(Unit, Unit), float> _goAgain = new();
    float GoAgain(Unit p, Unit dead)
    {
        if (!p.Alive || p.Downed || p.IsVip || _refundedThisTurn.Contains(p)) return 0;
        if (_goAgain.TryGetValue((p, dead), out float v)) return v;
        int acts = p.ActionsLeft; bool fired = p.FiredThisTurn, threw = p.ThrewThisTurn, alive = dead.Alive;
        p.ActionsLeft = 1; p.FiredThisTurn = p.ThrewThisTurn = false; dead.Alive = false;
        v = MathF.Max(1f, 0.8f * FollowShot(p, out _));       // a step back into cover, at the least
        p.ActionsLeft = acts; p.FiredThisTurn = fired; p.ThrewThisTurn = threw; dead.Alive = alive;
        return _goAgain[(p, dead)] = v;
    }
    float KillOdds(Unit p, Unit e)
    {
        if (!SearchCanShoot(p, e) || p.Ammo <= 0) return 0;
        var o = SmartOdds(p, p.X, p.Y, e);
        return o.HitChance / 100f * (e.Hp <= o.DmgMinEff ? 1f : e.Hp <= o.DmgMaxEff ? 0.55f : 0.05f);
    }

    float SquadFire() => Players.Where(p => p.Alive && !p.Downed).Sum(p => Incoming(p, p.X, p.Y, p.FiredThisTurn && !p.MovedAfterFire, p.Hunkered, null));
    void UnTouch(Unit u, Unit e) { if (_hands.TryGetValue(e, out var who) && who.Remove(u) && who.Count == 0) _hands.Remove(e); }

    /// A watch from (x,y). The flat price is what a watch was always worth to them; pieces that make the reaction better,
    /// or bring a second gun to it, raise it by the same share.
    float WatchWorth(Unit u, int x, int y)
    {
        const float flat = 1.6f;
        if (!BotSynergy || !VerbSearch || !Synergy.Live) return flat;
        bool volley = HasBoon(UpIds.Volley) && _volleys < VolleyCap;
        bool react = u.ReactedThisTurn; int ox = u.X, oy = u.Y;
        u.ReactedThisTurn = true; int aim = Upgrades.Sum(u, Stat.ReactAim);
        if (!volley && aim == 0) { u.ReactedThisTurn = react; return flat; }
        u.X = x; u.Y = y;
        float plain = WatchLane(u, x, y, 1, -10), v = WatchLane(u, x, y, 1, -10 + aim);
        if (volley && plain > 0)
        {
            float best = 0;
            foreach (var p in Players)
            {
                if (p == u || !p.Alive || p.Downed || p.IsVip || p.Ammo <= 0) continue;
                bool was = p.ReactedThisTurn; p.ReactedThisTurn = true;
                best = MathF.Max(best, WatchLane(p, p.X, p.Y, 1, 0));
                p.ReactedThisTurn = was;
            }
            v += best;
        }
        u.X = ox; u.Y = oy; u.ReactedThisTurn = react;
        return plain > 0 ? flat * Util.Clamp(v / plain, 1f, 2.5f) : flat;
    }

    // ---- measuring ----
    public static string StartKit = "";      // SIGHTLINE_STARTKIT
    /// Doctrines to the squad, everything else to the first soldier it fits (a class ability to its class). Draws nothing.
    void GiveStartKit()
    {
        foreach (var code in StartKit.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var row = Upgrades.All.First(r => r.Code == code);
            if (row.Kind == UpKind.Doctrine) { _run.Doctrines.Add(row.Id); continue; }
            foreach (var u in _run.Squad)
            {
                if (row.Kind == UpKind.Mod) { if (u.HasUp(row.Id) || Gear.Worn(u, GearSlot.ModA) != UpId.None) continue; Fit(u, GearSlot.ModA, row.Id); break; }
                if (u.HasUp(row.Id) || (row.Classes != null ? row.Classes != u.Cls : !Run.ClassLine(u.Cls).Any(p => UpIds.Of(p) == row.Id))) continue;
                u.Ups.Add(row.Id); break;
            }
        }
    }

    // ---- the build ----
    /// Makers times payoffs, synergy by synergy: a second half is worth more than a second copy of the first.
    static float SynScore(List<Piece> owned)
    {
        float sum = 0;
        foreach (var y in Synergy.All)
        {
            int make = 0, pay = 0;
            if (y.Own)
            {
                foreach (var g in owned.Where(p => p.Who != null).GroupBy(p => p.Who))
                {
                    int m = g.Count(p => Synergy.IsMake(y, p)), q = g.Count(p => Synergy.IsPay(y, p.Id));
                    if (m * q > make * pay || (make * pay == 0 && m + q > make + pay)) { make = m; pay = q; }
                }
            }
            else { make = owned.Count(p => Synergy.IsMake(y, p)); pay = owned.Count(p => Synergy.IsPay(y, p.Id)); }
            float a = Fade(make), b = Fade(pay);
            sum += a * b + 0.1f * (a + b);
        }
        return sum;
    }
    /// The second copy of a half is worth half the first, the third a quarter.
    static float Fade(int n) => 2f - 2f * MathF.Pow(0.5f, n);
    public static float SynWeight = 0.8f;      // SIGHTLINE_SYNWEIGHT: how much the focused build bends towards a synergy

    /// What a piece adds to the squad's synergies in the hands of `who`; 0 for every policy but focus.
    float SynGain(UpId id, Unit who)
    {
        if (!BotSynergy || !Synergy.Live || BuildPolicy != "focus" || id == UpId.None || !Synergy.Knows(id)) return 0;
        var own = Synergy.Owned(_run);
        own.RemoveAll(p => p.Id == id && p.Who == who);
        float without = SynScore(own);
        own.Add(new Piece(id, who, ""));
        return SynWeight * (SynScore(own) - without);
    }
}
