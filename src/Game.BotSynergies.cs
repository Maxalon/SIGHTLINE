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
        _afterHit.Clear(); _afterKill.Clear();
        if (!BotSynergy || !VerbSearch || !Synergy.Live) return;
        bool pack = HasBoon(UpIds.PackHunt), box = HasBoon(UpIds.KillBox), fire = HasBoon(UpIds.Wildfire);
        _pricingAfter = true;
        try
        {
            foreach (var u in squad)
            {
                bool tracer = u.HasUp(UpId.Tracer), storm = u.HasUp(UpId.LeadStorm), rounds = u.HasUp(UpId.IncRounds);
                bool ghost = u.HasUp(UpId.Vanish) && (u.Shadowed > 0 || u.FiredFromConcealment);
                if (!pack && !box && !fire && !tracer && !storm && !rounds && !ghost && !Players.Any(p => p.HasUp(UpId.Relay))) continue;
                var mates = squad.Where(p => p != u && p.CanAct).ToList();
                List<float> before = null; float fire0 = 0;
                foreach (var e in Enemies.ToList())
                {
                    if (!e.Alive || !RealFoe(e) || (!e.Active && e != Hvt) || Util.TileDist(u.X, u.Y, e.X, e.Y) > u.Weapon.MaxRange + 2 * u.Mobility) continue;
                    bool burning = e.HasStatus(StatusKind.Burning), known = _hands.TryGetValue(e, out var who) && who.Contains(u);
                    bool marks = tracer && !e.Marked, pins = e.Pinned == 0 && (storm || (box && (known ? who.Count > 1 : who?.Count > 0))), joins = (pack || box) && !known;
                    float v = 0;
                    if (rounds && !burning) v += 0.8f * HitValue(e, Unit.BurnDamage) * MathF.Min(2f, RoundBurn(_run));
                    if ((marks || pins || joins || (rounds && !burning && mates.Any(m => m.HasUp(UpId.Pyre)))) && mates.Count > 0)
                    {
                        before ??= mates.Select(p => FollowShot(p, out _)).ToList();
                        int pin = e.Pinned; bool mark = e.Marked;
                        if (marks) e.Marked = true;
                        if (pins) e.Pinned = 1;
                        if (rounds && !burning) e.AddStatus(StatusKind.Burning, 1);
                        if (joins) XpTouch(u, e);
                        v += Discounted(mates.Select((p, i) => FollowShot(p, out _) - before[i]).ToList());
                        if (joins) UnTouch(u, e);
                        if (rounds && !burning) e.Statuses.RemoveAll(s => s.Kind == StatusKind.Burning);
                        e.Marked = mark; e.Pinned = pin;
                    }
                    if (pins)
                    {
                        if (fire0 == 0) fire0 = SquadFire();
                        e.Pinned = 1; v += WExposure * MathF.Max(0, fire0 - SquadFire()); e.Pinned = 0;
                    }
                    if (v > 0) _afterHit[(u, e)] = v;

                    float k = 0;
                    if (fire && (burning || rounds)) k += FireTakes(e).Where(o => o.Active).Sum(o => HitValue(o, FireDamage) + (o.HasStatus(StatusKind.Burning) ? 0 : 0.7f * HitValue(o, Unit.BurnDamage)));
                    if ((e.Marked || marks) && Enemies.Any(o => o != e && o.Alive && o.Active) && Players.Any(p => p.Alive && !p.Downed && p.HasUp(UpId.Relay)))
                        k += 0.6f + (pack ? 0.6f : 0f);
                    if (ghost) k += 1f + 0.7f * WExposure * Incoming(u, u.X, u.Y, true, false, e);
                    if (k > 0) _afterKill[(u, e)] = k;
                }
            }
        }
        finally { _pricingAfter = false; }
    }

    float SquadFire() => Players.Where(p => p.Alive && !p.Downed).Sum(p => Incoming(p, p.X, p.Y, p.FiredThisTurn && !p.MovedAfterFire, p.Hunkered, null));
    void UnTouch(Unit u, Unit e) { if (_hands.TryGetValue(e, out var who) && who.Remove(u) && who.Count == 0) _hands.Remove(e); }

    /// A watch from (x,y). A squad with nothing for it prices it flat, as it always was; one built for it asks what the
    /// reaction would do.
    float WatchWorth(Unit u, int x, int y)
    {
        const float flat = 1.6f;
        if (!BotSynergy || !VerbSearch || !Synergy.Live) return flat;
        bool volley = HasBoon(UpIds.Volley), brace = VerbMerge && u.HasUp(UpId.Brace);
        bool react = u.ReactedThisTurn; int ox = u.X, oy = u.Y;
        u.ReactedThisTurn = true; int aim = Upgrades.Sum(u, Stat.ReactAim);
        if (!volley && !brace && aim == 0 && !Combat.HasRunBoon(Boon.Fervor)) { u.ReactedThisTurn = react; return flat; }
        u.X = x; u.Y = y;
        float v = WatchLane(u, x, y, 1, -10 + aim);
        if (brace) v += 0.6f;
        if (volley && v > 0)
        {
            float best = 0;
            foreach (var p in Players)
            {
                if (p == u || !p.Alive || p.Downed || p.IsVip || p.Ammo <= 0) continue;
                bool was = p.ReactedThisTurn; p.ReactedThisTurn = true;
                best = MathF.Max(best, 0.8f * WatchLane(p, p.X, p.Y, 1, 0));
                p.ReactedThisTurn = was;
            }
            v += best;
        }
        u.X = ox; u.Y = oy; u.ReactedThisTurn = react;
        return MathF.Max(flat, v);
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
            float a = MathF.Min(make, 2.5f), b = MathF.Min(pay, 3f);
            sum += a * b + 0.15f * (a + b);
        }
        return sum;
    }
    const float SynWeight = 2.5f;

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
