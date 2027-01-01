using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// A named way for pieces to work together: some MAKE a state or an opening, others PAY for it. The pieces come
/// from ranks, gear and doctrine, and from different soldiers unless `Own`.
/// `Sig`: the classes whose first ability is a maker.
public sealed record Syn(string Key, string Name, string Line, UpId[] Make, UpId[] Pay, string Sig = null, bool Own = false);

/// One piece the squad has: who carries it (null = the doctrine) and what it is called.
public readonly record struct Piece(UpId Id, Unit Who, string Name)
{
    public string Label => Who == null ? Name : $"{Who.Name}'S {Name}";
}

/// THE SYNERGIES. One table read by the offer cards (what works with what the squad owns), by the offers
/// themselves (which lean towards a started one), by the focused bot and by the telemetry.
/// The rules live in Game.Synergies.cs and Combat; nothing here changes a fight.
public static class Synergy
{
    public static bool Lead = true;       // SIGHTLINE_LEAD=0: offers no longer lean towards a started synergy
    public const int LeadPercent = 60;    // how often an offer that could hold a partner is made to hold one

    public static readonly Syn[] All =
    {
        new("WILDFIRE", "WILDFIRE", "set them alight, then let it spread",
            new[] { UpId.IncRounds, UpId.Incendiary }, new[] { UpId.Pyre, UpId.Wildfire, UpId.Pyromaniacs }),
        new("PACK", "WOLF PACK", "mark one, everybody shoots it, mark the next",
            new[] { UpId.Tracer }, new[] { UpId.PackHunt, UpId.Relay, UpId.Headhunter }, Sig: "SHARPSHOOTER"),
        new("KILLBOX", "KILL BOX", "pin them, and their cover is gone",
            new[] { UpId.LeadStorm }, new[] { UpId.KillBox, UpId.Breaker }, Sig: "GUNNER"),
        new("ANVIL", "HAMMER AND ANVIL", "make them run through your overwatch",
            new[] { UpId.Flush, UpId.KillLane, UpId.FinalFire, UpId.Sentinel, UpId.Guardian, UpId.Reflexes, UpId.Brace }, new[] { UpId.Volley, UpId.Fervor, UpId.Reclaimer }),
        new("GHOST", "GHOST", "kill from ambush, vanish, kill again",
            new[] { UpId.Shadow, UpId.Phantom, UpId.Suppressor }, new[] { UpId.Vanish, UpId.GiantSlayer }, Own: true),
    };

    /// Pieces that fit only one partner of the other side.
    static bool Fits(UpId make, UpId pay) => pay != UpId.Reclaimer || make is UpId.KillLane or UpId.Sentinel or UpId.Guardian or UpId.Reflexes;

    /// Any piece of this wave switched on? With all of them off every offer is dealt as it was before them.
    public static bool Live { get { for (var i = UpId.IncRounds; i <= UpId.Volley; i++) if (Upgrades.Works(i)) return true; return false; } }

    /// Everything the squad owns that could be a piece.
    public static List<Piece> Owned(Run run, Unit only = null)
    {
        var l = new List<Piece>();
        if (run == null) return l;
        foreach (var u in run.Squad)
        {
            if (u.IsVip || !u.Alive || (only != null && u != only)) continue;
            foreach (var id in u.Ups) if (Upgrades.Works(id)) l.Add(new(id, u, Upgrades.Of(id).Name));
            for (int s = 0; s < 2; s++) if (Gear.Worn(u, s == 0 ? GearSlot.UtilA : GearSlot.UtilB) is var g && g != UpId.None) l.Add(new(g, u, Upgrades.Of(g).Name));
            if (u.Ability != AbilityKind.None) foreach (var y in All) if (y.Sig == u.Cls) l.Add(new(UpId.None, u, u.AbilityName));
        }
        foreach (var id in run.Doctrines) if (Upgrades.Works(id)) l.Add(new(id, null, Upgrades.Of(id).Name));
        return l;
    }

    /// Is `id` a piece of anything?
    public static bool Knows(UpId id) => All.Any(y => Array.IndexOf(y.Make, id) >= 0 || Array.IndexOf(y.Pay, id) >= 0);
    public static bool IsMake(Syn y, Piece p) => p.Id == UpId.None ? p.Who?.Cls == y.Sig : Array.IndexOf(y.Make, p.Id) >= 0;
    public static bool IsPay(Syn y, UpId id) => Array.IndexOf(y.Pay, id) >= 0;

    /// What `id` would work with among `owned`, if `who` took it (null = nobody in particular).
    public static List<Piece> Partners(List<Piece> owned, UpId id, Unit who)
    {
        var l = new List<Piece>();
        foreach (var y in All)
        {
            bool make = Array.IndexOf(y.Make, id) >= 0, pay = IsPay(y, id);
            if (!make && !pay) continue;
            foreach (var p in owned)
            {
                if (y.Own && who != null && p.Who != null && p.Who != who) continue;
                if (p.Id == id && p.Id != UpId.None) continue;
                if (((pay && IsMake(y, p) && Fits(p.Id, id)) || (make && p.Id != UpId.None && IsPay(y, p.Id) && Fits(id, p.Id))) && !l.Contains(p)) l.Add(p);
            }
        }
        return l;
    }

    public const string NoUse = "NO USE HERE: ";
    /// The line on a card: who and what it works with, the doctrine and the soldier's own pieces first.
    public static string WorksWith(Run run, UpId id, Unit who = null, int names = 2)
    {
        if (!Live || !Upgrades.Works(id)) return null;
        if (id == UpId.Adrenal && run.Doctrines.Contains(UpId.Adrenaline) && Upgrades.Works(UpId.Adrenaline)) return NoUse + "ADRENALINE GIVES THE SAME ACTION";     // one refund a turn, whoever pays it (Game.RefundKill)
        var l = Partners(Owned(run), id, who).OrderBy(p => p.Who == null ? 0 : p.Who == who ? 1 : 2).Select(p => p.Who == who && who != null ? p.Name : p.Label).Distinct().ToList();
        return l.Count == 0 ? null : "WORKS WITH " + string.Join(", ", l.Take(names)) + (l.Count > names ? $" +{l.Count - names}" : "");
    }

    /// The same partners, each with what it does.
    public static string PartnerTexts(Run run, UpId id, Unit who)
        => !Live || !Upgrades.Works(id) ? null : string.Join("   ", Partners(Owned(run), id, who).OrderBy(p => p.Who == null ? 0 : p.Who == who ? 1 : 2).Select(p => $"{p.Name}: {Upgrades.Of(p.Id)?.Text ?? p.Who?.AbilityDesc}.").Distinct().Take(2));

    /// The synergies the soldiers who go have both halves of, with the number of pieces.
    public static List<(Syn Syn, int Pieces)> Reached(Run run)
    {
        var owned = Owned(run).Where(p => p.Who is not { Benched: true }).ToList();
        var l = new List<(Syn, int)>();
        foreach (var y in All)
        {
            var pays = owned.Where(p => p.Id != UpId.None && IsPay(y, p.Id)).ToList();
            var pairs = pays.Where(q => owned.Any(m => IsMake(y, m) && Fits(m.Id, q.Id) && (!y.Own || m.Who == q.Who))).ToList();
            if (pairs.Count > 0) l.Add((y, pairs.Select(q => (q.Id, q.Who)).Distinct().Count() + owned.Count(m => IsMake(y, m) && (!y.Own || pairs.Any(q => q.Who == m.Who)))));
        }
        return l;
    }

    /// Swap one of the options for a partner of something the squad has, unless there is one already or the dice say no.
    /// `deck` is what the options were dealt from, `roll` a die of the caller's (n -> 0..n-1).
    public static int LeadPick<T>(IList<T> hand, IEnumerable<T> deck, Func<T, bool> partner, Func<int, int> roll)
    {
        if (!Lead || !Live || hand.Count == 0 || hand.Any(partner)) return -1;
        var from = deck.Where(d => !hand.Contains(d) && partner(d)).ToList();
        if (from.Count == 0 || roll(100) >= LeadPercent) return -1;
        hand[^1] = from[roll(from.Count)];
        return hand.Count - 1;
    }
}
