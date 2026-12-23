using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// THE RANK TRACK (docs/POWER-CURVE.md section 3): what each rank hands out.
///
///   SQUADDIE   the class's signature verb        CORPORAL   the specialization fork
///   LIEUTENANT, MAJOR, COLONEL   a perk, one of three
///
/// SERGEANT (second verb) and CAPTAIN (capstone) hand out nothing until those exist, and no screen
/// promises them. `SIGHTLINE_RANKTRACK=0` restores a perk on every rank and the verb from the start.
public partial class Run
{
    public static bool RankTrack = true;
    public const int SignatureRank = 1;
    /// Perks a soldier can hold: three from ranks and one from an elite node or a card.
    public const int TalentCap = 4;

    /// Counts the offers still on the table too, but for `held`.
    bool TalentsFull(Unit u, PerkOffer held = null) => RankTrack && u.Perks.Count + PendingPerks.Count(o => o.Unit == u && o != held) >= TalentCap;

    /// What reaching `rank` gives, in a word for the player; null = nothing.
    public static string RankGift(int rank) =>
        !RankTrack ? "perk" : rank switch { SignatureRank => "signature", Unit.SpecRank => "fork", 4 or 6 or 7 => "perk", _ => null };

    /// The next rank that gives something (the last rank if none does).
    public static int NextGiftRank(Unit u)
    {
        for (int r = u.Rank + 1; r < Ranks.Length; r++) if (RankGift(r) != null) return r;
        return Ranks.Length - 1;
    }

    /// Hand `u` the rank it just reached. The fork is queued by PromoteEligible, as it always was.
    void TakeRank(Unit u)
    {
        string line = $"{u.Name} promoted to {Ranks[u.Rank]}";
        switch (RankGift(u.Rank))
        {
            case "signature": line += $"  (learned {u.AbilityName})"; break;
            case "perk":
                var offer = MakeTalentOffer(u);
                if (offer != null) { PendingPerks.Add(offer); line += "  (choose a perk)"; }
                else line += $"  ({ApplyStatBoost(u, u.Rank)})";
                break;
        }
        Report.Add(line);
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
        foreach (var id in u.Ups) t |= Tags.Of(id);
        return t;
    }

    /// One of three: two from the class line, and one from anywhere that shares a tag with what the
    /// soldier already is. Null = nothing left to teach (or the soldier is full).
    PerkOffer MakeTalentOffer(Unit u)
    {
        var avail = PerkDef.All.Where(p => !u.Perks.Contains(p)).ToList();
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
        return new PerkOffer { Unit = u, A = Draw(line), B = Draw(line), C = related, HasC = true };
    }
}
