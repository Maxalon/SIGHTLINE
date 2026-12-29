using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// THE RANK TRACK (docs/POWER-CURVE.md section 3): what each rank hands out.
///
///   SQUADDIE   the class's signature verb        CORPORAL   the specialization fork
///   LIEUTENANT, MAJOR, COLONEL   a perk, one of three
///
///   SERGEANT   a second verb, one of two     CAPTAIN    the class's capstone
///
/// `SIGHTLINE_RANKTRACK=0` restores a perk on every rank and the verb from the start.
public partial class Run
{
    public static bool RankTrack = true;
    public const int SignatureRank = 1, VerbRank = 3, CapstoneRank = 5;
    /// Perks a soldier can hold: three from ranks and one from an elite node or a card.
    public const int TalentCap = 4;

    /// Counts the offers still on the table too, but for `held`.
    bool TalentsFull(Unit u, PerkOffer held = null) => RankTrack && u.Perks.Count + PendingPerks.Count(o => o.Unit == u && o != held) >= TalentCap;

    /// Why a soldier cannot train, for the card that asks who does. Null: they can.
    public string WhyNoTraining(Unit u)
    {
        if (BonusPerkCandidates().Contains(u)) return null;
        int owed = PendingPerks.Count(o => o.Unit == u);
        return !TalentsFull(u) ? "Has learned every perk there is"
            : owed > 0 ? $"{u.Perks.Count} perks and {owed} still to pick: {TalentCap} are the most a soldier can have" : $"Has {TalentCap} perks, the most a soldier can have";
    }

    /// Who is not among the soldiers a bonus perk can go to, and why. Null: everybody is.
    public string NoRoomLine(PerkOffer off)
    {
        var can = BonusPerkCandidates(off); int Owed(Unit u) => PendingPerks.Count(o => o.Unit == u && o != off);
        var full = Squad.Where(u => !u.IsVip && !can.Contains(u)).Select(u => Owed(u) > 0 ? $"{u.Name} ({u.Perks.Count} and {Owed(u)} still to pick)" : u.Name).ToList();
        return full.Count == 0 ? null : $"NO ROOM, {TalentCap} perks are the most: {string.Join(", ", full)}";
    }

    /// What reaching `rank` gives, in a word for the player; null = nothing.
    public static string RankGift(int rank, string cls) =>
        !RankTrack ? "perk" : rank switch
        {
            SignatureRank => "signature", Unit.SpecRank => "fork", 4 or 6 or 7 => "perk",
            VerbRank when Upgrades.ForClass(UpKind.Verb, cls).Length == 2 => "second ability",
            CapstoneRank when Upgrades.ForClass(UpKind.Capstone, cls).Length > 0 => "capstone",
            _ => null,
        };

    /// The next rank that gives something (the last rank if none does).
    public static int NextGiftRank(Unit u)
    {
        for (int r = u.Rank + 1; r < Ranks.Length; r++) if (RankGift(r, u.Cls) != null) return r;
        return Ranks.Length - 1;
    }

    /// Its name and what it does: a rank is all that ever hands one out, so no card says it first.
    public static string CapstoneWord(UpId id) => Upgrades.Of(id) is { } r ? $"{r.Name}, one a mission: {r.Text}" : "";

    /// Hand `u` the rank it just reached. The fork is queued by PromoteEligible, as it always was.
    internal void TakeRank(Unit u)
    {
        string line = $"{u.Name} promoted to {Ranks[u.Rank]}";
        switch (RankGift(u.Rank, u.Cls))
        {
            case "signature": line += $"  (learned {u.AbilityName})"; break;
            case "capstone" when u.Capstone == UpId.None: line += $"  (learned {CapstoneWord(Upgrades.ForClass(UpKind.Capstone, u.Cls)[0])})"; break;
            case "perk":
                var offer = MakeTalentOffer(u);
                if (offer != null) { PendingPerks.Add(offer); line += "  (choose a perk)"; }
                else line += $"  ({ApplyStatBoost(u, u.Rank)})";
                break;
        }
        if (u.Rank == Gear.UtilRank && Unit.ItemKindFor(u.Cls) is var item && item != ItemKind.None) line += $"  (now carries {Unit.ItemNameOf(item)} [6])";
        Report.Add(line);
    }

    /// What SERGEANT and CAPTAIN owe a soldier who does not have it yet (a promotion, a recruit, an older save).
    void OweVerbs(Unit u)
    {
        if (!RankTrack) return;
        if (u.Rank >= VerbRank && u.Verb2 == UpId.None && !PendingSpecs.Any(o => o.Unit == u && o.IsVerb)
            && Upgrades.ForClass(UpKind.Verb, u.Cls) is { Length: 2 } two)
        {
            PendingSpecs.Add(new SpecOffer { Unit = u, VA = two[0], VB = two[1] });
            Report.Add($"{u.Name} can learn a SECOND ABILITY  (choose one)");
        }
        if (u.Rank >= CapstoneRank && u.Capstone == UpId.None && Upgrades.ForClass(UpKind.Capstone, u.Cls) is { Length: > 0 } cap) u.Ups.Add(cap[0]);
    }

    /// A recruit's backlog comes in rank order: the fork (CORPORAL) before the perks that build on it.
    public bool ForkFirst => RankTrack && PendingSpecs.Count > 0;

    /// Soldiers who are not at the start of a campaign have been on a mission before.
    public void Enlist()
    {
        if (!RankTrack) return;
        foreach (var u in Squad)
            if (!u.IsVip && u.Rank < SignatureRank) { Xp.Bank(u, SignatureRank); u.Rank = SignatureRank; }
    }

    /// Every tag the soldier's class, gun and upgrades carry.
    public static Tag OwnedTags(Unit u)
    {
        var t = Tags.OfClass(u.Cls);
        foreach (var id in u.Ups) if ((int)id < 440 || Upgrades.Works(id)) t |= Tags.Of(id);
        return t;
    }

    /// One of three: two from the class line, and one from anywhere that shares a tag with what the
    /// soldier already is. Null = nothing left to teach (or the soldier is full).
    public PerkOffer MakeTalentOffer(Unit u)
    {
        var avail = PerkDef.All.Where(p => !u.Perks.Contains(p) && Upgrades.Offered(UpIds.Of(p))).ToList();
        if (avail.Count < 3 || TalentsFull(u)) return null;
        var hand = new List<Perk>();
        Perk Draw(IEnumerable<Perk> from)
        {
            var pool = from.Where(p => !hand.Contains(p) && avail.Contains(p)).ToList();
            var lively = pool.Where(p => !(IsStatBump(p) && hand.Any(IsStatBump))).ToList();
            if (lively.Count > 0) pool = lively;
            if (pool.Count == 0) pool = avail.Where(p => !hand.Contains(p)).ToList();
            var pick = pool[Util.RandInt(0, pool.Count - 1)]; hand.Add(pick); return pick;
        }
        var line = ClassLine(u.Cls); var own = OwnedTags(u);
        // the related one is drawn first: a short class line would otherwise use up everything it could be
        var related = Draw(avail.Where(p => (Tags.Of(p) & own) != 0));
        var deal = new List<Perk> { Draw(line), Draw(line), related };
        if (Synergy.Live)
        {
            var owned = Synergy.Owned(this);
            Synergy.LeadPick(deal, avail, p => Synergy.Partners(owned, UpIds.Of(p), u).Count > 0, n => Util.RandInt(0, n - 1));
        }
        return Alive(new PerkOffer { Unit = u, A = deal[0], B = deal[1], C = deal[2], HasC = true });
    }
}
