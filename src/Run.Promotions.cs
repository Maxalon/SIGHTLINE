using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// The choices a barracks visit owes the squad, answered together (the PROMOTIONS screen, src/Game.Promotions.cs).
/// What was dealt stays in PendingPerks and PendingSpecs, and what the player has picked so far in a `Picked`. `Promote` gives the one to the other,
/// always in the same order and without a draw: on a `Copy` to show it, on the run itself to take it, so what was seen is what is given.
/// The same answers give the same cards, whatever was clicked in between.
public partial class Run
{
    /// The picks by the offer they answer, and who a bonus perk goes to (an index into Squad).
    public sealed class Picked
    {
        public readonly Dictionary<string, UpId> Card = new();
        public readonly Dictionary<string, int> To = new();
    }

    public sealed class Choice
    {
        public string Key;
        public int Who;                 // index into Squad
        public PerkOffer Perk;          // one of these two
        public SpecOffer Spec;
        public UpId[] Cards;            // the hand as it was when its turn came
        public UpId Taken;              // None: still open
        public bool Bonus => Perk is { Bonus: true };
        public string Kind => Spec != null ? Spec.IsVerb ? "SECOND ABILITY" : "SPECIALIZE" : Bonus ? "BONUS PERK" : "PERK";
    }

    /// Learn the perk: `off` is answered, and what it was dealt into elsewhere is dealt again.
    public void Take(PerkOffer off, Perk p)
    {
        var before = Specialist.Levels(this);
        ApplyPerk(off.Unit, p);
        Report.Add($"{off.Unit.Name} gains {PerkDef.Name(p)}");
        Report.AddRange(Specialist.News(this, before));
        PendingPerks.Remove(off);
        RefreshOffers(off.Unit, p);
    }

    /// Take the fork, or learn the second ability.
    public void Take(SpecOffer off, UpId id)
    {
        var before = Specialist.Levels(this);
        if (off.IsVerb) { PendingSpecs.Remove(off); off.Unit.Ups.Add(id); Report.Add($"{off.Unit.Name} learned {Upgrades.Of(id).Name}"); }
        else
        {
            off.Unit.Spec = id == UpIds.Of(off.A) ? off.A : off.B; OffersAfterFork(off.Unit);
            Report.Add($"{off.Unit.Name} specializes -> {SpecDef.Name(off.Unit.Spec)}");
            PendingSpecs.Remove(off);
        }
        Report.AddRange(Specialist.News(this, before));
    }

    /// Soldiers and offers of its own; the rest is shared and not for changing.
    public Run Copy()
    {
        var r = (Run)MemberwiseClone(); var twin = new Dictionary<Unit, Unit>();
        Unit Of(Unit u) { if (u == null) return null; if (!twin.TryGetValue(u, out var t)) { twin[u] = t = u.Ghost(); t.Ups = new(u.Ups); } return t; }
        r.Squad = Squad.ConvertAll(Of); r.Report = new(Report);
        r.PendingPerks = PendingPerks.ConvertAll(o => new PerkOffer
        {
            Unit = Of(o.Unit), A = o.A, B = o.B, C = o.C, HasC = o.HasC, Bonus = o.Bonus, Seed = o.Seed,
            RolledUnit = Of(o.RolledUnit), RolledA = o.RolledA, RolledB = o.RolledB, RolledC = o.RolledC, RolledHasC = o.RolledHasC,
        });
        r.PendingSpecs = PendingSpecs.ConvertAll(o => new SpecOffer { Unit = Of(o.Unit), A = o.A, B = o.B, VA = o.VA, VB = o.VB });
        return r;
    }

    /// Hand out everything `a` answers and list every choice there is, a soldier's own in the order they build on each other: the fork, the second
    /// ability, the perks of the ranks, and a bonus perk last. An answer whose card is not in the hand (any more) counts as none.
    /// With `until` its soldier stops short of that choice: that is who the cards on the table are for.
    public List<Choice> Promote(Picked a, string until = null)
    {
        var all = new List<Choice>(); int halted = -1;
        PendingPerks.RemoveAll(o => !Squad.Contains(o.Unit)); PendingSpecs.RemoveAll(o => !Squad.Contains(o.Unit));
        var specs = PendingSpecs.ToList(); var perks = PendingPerks.ToList();
        // before anything is learned, so that a bonus hand is one and the same whatever its soldier picks: only a card taken elsewhere is dealt again
        for (int i = 0; i < perks.Count; i++)
            if (perks[i].Bonus && a.To.TryGetValue("p" + i, out int to) && to >= 0 && to < Squad.Count) GiveBonusPerk(perks[i], Squad[to]);

        UpId Answer(Choice c)
        {
            all.Add(c); if (c.Key == until) halted = c.Who;
            return c.Who == halted || !a.Card.TryGetValue(c.Key, out var id) || !c.Cards.Contains(id) ? UpId.None : c.Taken = id;
        }
        void Forks()
        {
            for (int i = 0; i < specs.Count; i++)
            {
                var o = specs[i]; var id = Answer(new Choice { Key = "s" + i, Who = Squad.IndexOf(o.Unit), Spec = o, Cards = o.IsVerb ? new[] { o.VA, o.VB } : new[] { UpIds.Of(o.A), UpIds.Of(o.B) } });
                if (id != UpId.None) Take(o, id);
            }
        }
        void Learn(string key, PerkOffer o)
        {
            var hand = o.HasC ? new[] { o.A, o.B, o.C } : new[] { o.A, o.B };
            var id = Answer(new Choice { Key = key, Who = Squad.IndexOf(o.Unit), Perk = o, Cards = Array.ConvertAll(hand, p => UpIds.Of(p)) });
            if (id != UpId.None) Take(o, hand[Array.FindIndex(hand, p => UpIds.Of(p) == id)]);
        }
        if (RankTrack) Forks();
        for (int i = 0; i < perks.Count; i++) if (!perks[i].Bonus) Learn("p" + i, perks[i]);
        if (!RankTrack) Forks();
        foreach (var o in PendingPerks.Except(perks).ToList()) Learn("g" + Squad.IndexOf(o.Unit), o);      // the fork gave a perk back
        for (int i = 0; i < perks.Count; i++) if (perks[i].Bonus) Learn("p" + i, perks[i]);
        return all;
    }
}
