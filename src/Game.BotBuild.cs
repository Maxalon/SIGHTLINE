using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE BOT'S BUILD POLICY: what the headless player picks and buys.
//
//   legacy   the value-biased dice the greedy and sloppy policies have always used.
//   focus    the option that shares the most tags with what the soldier (or squad) already has.
//   random   uniform over the legal options.
//   none     takes no pick and buys nothing.
//
// focus minus random is the health metric of the whole upgrade system: when it is near zero, builds
// do not matter. The three new policies draw nothing from Util.Rng, so their legs stay paired.
// `search` plays focus by default; SIGHTLINE_BOTBUILD=<name> sets one policy for every leg.
public partial class Game
{
    public static readonly string[] BuildPolicies = { "legacy", "focus", "random", "none" };
    /// SIGHTLINE_BOTBUILD; null = each playing policy's own default.
    public static string BuildOverride;
    string BuildPolicy => BuildOverride ?? (VerbSearch ? "focus" : "legacy");

    Dice _buildRng; int _buildRngKey;
    int BuildRoll(int n)
    {
        int key = _run?.MapSeed ?? 0;
        if (_buildRng == null || _buildRngKey != key) { _buildRng = new Dice(unchecked(key * 31 + 17)); _buildRngKey = key; }
        return _buildRng.Next(n);
    }

    /// How often each tag already occurs in this soldier's kit (class, gun, perks, fork, mods) and in the doctrine.
    float[] TagWeights(Unit u)
    {
        var w = new float[Tags.Count];
        void Add(Tag t, float v) { for (int i = 0; i < Tags.Count; i++) if (((int)t & (1 << i)) != 0) w[i] += v; }
        if (u != null)
        {
            Add(Tags.OfClass(u.Cls), 1f);
            if (u.Weapon != null) Add(u.Weapon.Kind switch
            {
                WeaponKind.Shotgun or WeaponKind.Smg => Tag.Close, WeaponKind.Sniper => Tag.Long,
                WeaponKind.Lmg => Tag.Watch, _ => Tag.None }, 0.5f);
            foreach (var p in u.Perks) Add(Tags.Of(p), 1f);
            foreach (var m in u.WeaponMods) Add(Tags.Of(m), 1f);
            Add(Tags.Of(u.Spec), 1f);
            foreach (var id in new[] { u.Verb2, u.Capstone }) if (Upgrades.Works(id)) Add(Tags.Of(id), 1f);
        }
        if (_run != null) foreach (var b in _run.ActiveBoons) Add(Tags.Of(b), 0.75f);
        return w;
    }

    static float SharedTags(float[] w, Tag t)
    {
        if (t == Tag.None) return 0;
        float s = 0; for (int i = 0; i < Tags.Count; i++) if (((int)t & (1 << i)) != 0) s += MathF.Min(w[i], 4f);
        return s / MathF.Sqrt(Tags.CountOf(t));   // an upgrade with two tags is not twice as focused
    }
    public static float TagWeight = 1.5f;       // SIGHTLINE_TAGWEIGHT; 0 = the same bot, taking the best single piece and no thought of the rest

    /// SIGHTLINE_BOTLINES: what the focused bot gives for a step along a soldier's longest line (Specialist.cs).
    public static float LineWeight = 2f;
    /// It counts lines OR weighs shared tags: the tag weights pull it to whatever the soldier happens to have one of, which cost it the line.
    static float TagW => Specialist.On && LineWeight > 0 ? 0f : TagWeight;
    static float LineWorth(int n) => n + 3f * Specialist.LevelAt(n);
    /// What `id` adds to the lines of `who`; a doctrine (null) adds to everybody's.
    float LineGain(UpId id, Unit who)
    {
        if (LineWeight == 0 || !Specialist.On || BuildPolicy != "focus" || id == UpId.None) return 0;
        float sum = 0;
        if (who == null)
        {
            var with = _run.Doctrines.Append(id).ToList();
            foreach (var u in Crew) sum += LineWorth(Specialist.Of(u, with).Count) - LineWorth(Specialist.Of(u, _run.Doctrines).Count);
            return LineWeight * sum;
        }
        int at = who.Ups.IndexOf(id);                       // a piece already worn is worth what taking it off would cost
        if (at >= 0) who.Ups.RemoveAt(at);
        float without = LineWorth(Specialist.Of(who, _run.Doctrines).Count);
        who.Ups.Insert(at >= 0 ? at : who.Ups.Count, id);
        sum = LineWorth(Specialist.Of(who, _run.Doctrines).Count) - without;
        if (at < 0) who.Ups.RemoveAt(who.Ups.Count - 1);
        return LineWeight * sum;
    }

    /// SIGHTLINE_BOTPLAN=CODE,CODE: a build written down before the run. The focused bot takes the first of these on offer,
    /// whatever else is there, and plays on as usual when none is.
    public static readonly List<UpId> Plan = new();
    /// SIGHTLINE_BOTPLAN=LINE:WATCH: the plan is a line, whatever pieces it has today; which of two goes first is the bot's usual taste.
    public static Tag PlanLine;
    static float Planned(UpId id) => PlanLine != Tag.None ? (Upgrades.Of(id) is { Kind: not UpKind.Utility } r && (r.Tags & PlanLine) != 0 ? 1000f : 0f)
        : Plan.IndexOf(id) is var i && i >= 0 ? 1000f - i : 0f;
    /// SIGHTLINE_BOTFEED=SHARPSHOOTER: a player with a favourite. The best soldier of that class acts first in every turn and gets a mod or a rig before anybody else.
    public static string BotFeed;
    bool Fed(Unit u) => BotFeed != null && u.Cls == BotFeed && !(_run?.Squad ?? Players).Any(o => o != u && o.Cls == BotFeed && o.Alive && (o.Xp > u.Xp || o.Xp == u.Xp && string.CompareOrdinal(o.Name, u.Name) < 0));
    /// SIGHTLINE_BOTRANDOM=doctrine,perk,fork,verb,shop: these decisions by dice, the rest as the policy says.
    public static readonly HashSet<string> ByDice = new(StringComparer.OrdinalIgnoreCase);

    /// Index of the best (focus) or a uniform (random) option; -1 = take nothing.
    int BuildPick(int n, string what, Func<int, float> focus)
    {
        if (n <= 0 || BuildPolicy == "none") return -1;
        if (BuildPolicy == "random" || ByDice.Contains(what)) return BuildRoll(n);
        int best = 0; float bv = float.NegativeInfinity;
        for (int i = 0; i < n; i++) { float v = focus(i); if (v > bv) { bv = v; best = i; } }
        return best;
    }

    float FocusPerk(Unit u, Perk p) => SmartPerkValue(u, p) + TagW * SharedTags(TagWeights(u), Tags.Of(p)) + SynGain(UpIds.Of(p), u) + LineGain(UpIds.Of(p), u) + Planned(UpIds.Of(p));

    public static bool MeasuredPriors = true;
    float FocusBoon(Boon b)
    {
        float sum = 0; int n = 0;
        foreach (var u in _run.Squad) if (!u.IsVip) { sum += SharedTags(TagWeights(u), Tags.Of(b)); n++; }
        // MEASURED: what each is worth as a gift at the start of a run (heat 4, 160 campaigns: RAPID DEPLOY +16 and
        // FORTIFIED +15..19 points, SCAVENGER +9, GRENADIER +6, ADRENALINE +5, EXECUTIONERS +4). SIGHTLINE_BOTPRIOR=0: the older guess.
        float prior = MeasuredPriors ? b switch
        {
            Boon.Fortified or Boon.RapidDeploy => 12f, Boon.Scavenger => 8f, Boon.Grenadier or Boon.Adrenaline => 6f,
            Boon.Marksmen or Boon.Venom or Boon.Executioners => 5f, Boon.FieldDrills or Boon.Terror or Boon.Pyromaniacs => 3f, _ => 4f,
        } : b switch
        {
            Boon.Adrenaline or Boon.RapidDeploy => 8f, Boon.Fortified => 7f, Boon.Scavenger or Boon.Executioners => 6f,
            Boon.Marksmen or Boon.Venom or Boon.Grenadier => 5f, Boon.FieldDrills or Boon.Terror => 3f, _ => 4f,
        };
        return prior + TagW * (n == 0 ? 0 : sum / n) + SynGain(UpIds.Of(b), null) + LineGain(UpIds.Of(b), null) + Planned(UpIds.Of(b));
    }

    bool LegacyBuild => BuildPolicy == "legacy";

    /// The autopilot's perk pick under a build policy: the slot, or -1 to decline.
    int BuildPerkSlot(PerkOffer off)
    {
        var hand = off.HasC ? new[] { off.A, off.B, off.C } : new[] { off.A, off.B };
        int at = BuildPick(hand.Length, "perk", i => FocusPerk(off.Unit, hand[i])); LineTele.Offer(_run, "perk", hand.Select(p => UpIds.Of(p)), at); return at;
    }

    int BuildSpecSlot(SpecOffer off)
    {
        var w = TagWeights(off.Unit);
        return BuildPick(2, "fork", i => SharedTags(w, Tags.Of(i == 0 ? off.A : off.B)) + SynGain(UpIds.Of(i == 0 ? off.A : off.B), off.Unit) + LineGain(UpIds.Of(i == 0 ? off.A : off.B), off.Unit) + Planned(UpIds.Of(i == 0 ? off.A : off.B)));
    }

    /// SIGHTLINE_BOTVERB=CODE,CODE: the bots take these second verbs whenever they are offered.
    public static readonly HashSet<string> ForcedVerbs = new(StringComparer.OrdinalIgnoreCase);

    /// The autopilot's second verb: 0, 1, or -1 to decline. Not one draw from Util.Rng or the build dice,
    /// so a leg with the rows switched off is the leg without them.
    int BuildVerbSlot(SpecOffer off)
    {
        if (ForcedVerbs.Contains(Upgrades.Of(off.VA).Code)) return 0;
        if (ForcedVerbs.Contains(Upgrades.Of(off.VB).Code)) return 1;
        if (BuildPolicy == "none") return -1;
        if (BuildPolicy == "focus" && !ByDice.Contains("verb"))
        {
            var w = TagWeights(off.Unit);
            return SharedTags(w, Tags.Of(off.VB)) + SynGain(off.VB, off.Unit) + LineGain(off.VB, off.Unit) + Planned(off.VB) > SharedTags(w, Tags.Of(off.VA)) + SynGain(off.VA, off.Unit) + LineGain(off.VA, off.Unit) + Planned(off.VA) ? 1 : 0;
        }
        int h = _run.MapSeed; foreach (char c in off.Unit.Name) h = unchecked(h * 31 + c);
        return (int)((uint)unchecked(h * 0x5bd1e995) >> 31);
    }

    void AutoBoon()
    {
        if (LegacyBuild) { _run.ChooseBoon(_run.BoonOffer[0]); return; }
        int i = BuildPick(_run.BoonOffer.Count, "doctrine", k => FocusBoon(_run.BoonOffer[k])); LineTele.Offer(_run, "doctrine", _run.BoonOffer.Select(b => UpIds.Of(b)), i);
        if (i < 0) _run.BoonOffer.Clear(); else _run.ChooseBoon(_run.BoonOffer[i]);
    }

    /// The requisition under a build policy: buy while something affordable is wanted.
    void BuildShop()
    {
        var offer = ShopOffer();
        for (int n = 0; WoundRules && n < 6 && BotPatient(0) is { Wound: > 0 }; n++) BotBuy(0);      // who goes comes before what they carry, for every kind of build
        for (int guard = 0; guard < 40; guard++)
        {
            var buyable = offer.Where(i => CanBuy(i) && (!Gear.Slots || BotWants(i))).ToList();
            int k = BuildPick(buyable.Count, "shop", i =>
            {
                int item = buyable[i]; float v = ShopValue(item);
                if (GearOf(item) is var id && id != UpId.None) return BotRecipient(id).gain;
                if (IsModItem(item)) v += TagW * SharedTags(TagWeights(ShopTarget(item)), Tags.Of(ModForItem(item)));
                return v;
            });
            if (k < 0)
            {
                if (!BotRerolls()) break;
                offer = ShopOffer(); continue;
            }
            int before = _run.Intel;
            BotBuy(buyable[k]);
            if (_run.Intel >= before) break;   // never spin on a refused purchase
            if (RerollIsFree && BotRerolls()) offer = ShopOffer();      // the best is bought: a new slate is worth more than what is left of this one
        }
        _shopDone = true;
    }
}
