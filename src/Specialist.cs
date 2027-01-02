using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// SPECIALISTS. Every upgrade belongs to one or two LINES (its tags: KILL, ARMOR, WATCH...). A soldier with four of
/// one line is a specialist: +2 damage a shot and 1 less damage a hit. With seven, twice that
/// (six was there after mission 5, and the last two barracks had nothing left to plan). Perks, forks, abilities, mods
/// and rigs count, the two utility pockets do not. The squad's doctrines count too, but as no more than half of it: one for
/// each piece of the line that is the soldier's own. Before, five KILL doctrines made a MASTER of whoever had one KILL perk.
/// `SIGHTLINE_SPECIALIST=0` turns the rule off, `=4,7:2:1` is the shipped rule spelled out (needs:damage:armor[:damage of a MASTER]), `=4,6:2:1` the one before it; `SIGHTLINE_LINEHALF=0` counts every doctrine.
public static class Specialist
{
    public static bool On = true;
    public static int[] Need = { 4, 7 };
    public static int Damage = 2, Armor = 1, MasterDamage = 4;     // MasterDamage: all a MASTER adds to a hit
    public static int Adds(int level) => level >= 2 ? MasterDamage : level * Damage;
    public static bool Half = true;
    public static readonly string[] Title = { "", "SPECIALIST", "MASTER" };

    // one nibble a tag, so a whole kit adds up in as many additions as it has pieces (the bots price thousands of shots a turn)
    static readonly ulong[] _spread = Enumerable.Range(0, 512).Select(i => Upgrades.Of((UpId)i) is { Kind: not UpKind.Utility } r ? Spread(r.Tags) : 0).ToArray();
    internal static void Recount(UpId id) => _spread[(int)id] = Upgrades.Of(id) is { Kind: not UpKind.Utility } r ? Spread(r.Tags) : 0;
    static ulong Spread(Tag t) { ulong s = 0; for (int i = 0; i < Tags.Count; i++) if (((int)t & (1 << i)) != 0) s |= 1UL << (4 * i); return s; }

    /// How many of each line the soldier has, a nibble a tag.
    static ulong Count(Unit u, IEnumerable<UpId> doctrines)
    {
        ulong s = 0;
        foreach (var id in u.Ups) if (Upgrades.Works(id)) s += _spread[(int)id];
        ulong squad = 0, most = 0;
        foreach (var id in doctrines) if (Upgrades.Works(id)) squad += _spread[(int)id];
        if (squad == 0) return s;
        for (int i = 0; i < 4 * Tags.Count; i += 4) if ((s >> i & 15) is var own && own != 0) most |= Math.Min(squad >> i & 15, Half ? own : 15) << i;
        return s + most;
    }
    static (Tag Line, int Count) Best(ulong s, Tag among = (Tag)~0)
    {
        int best = 0, at = 0;
        for (int i = 0; i < Tags.Count; i++) if (((int)among & (1 << i)) != 0 && (int)(s >> (4 * i) & 15) is var n && n > best) { best = n; at = i; }
        return (best == 0 ? Tag.None : (Tag)(1 << at), best);
    }
    public static (Tag Line, int Count) Of(Unit u, IEnumerable<UpId> doctrines) => Best(Count(u, doctrines));
    /// All the lines as long as that one: on a tie `Of` names the first of the enum (telemetry).
    public static IEnumerable<Tag> Longest(Unit u, IEnumerable<UpId> doctrines)
    {
        ulong s = Count(u, doctrines); int n = Best(s).Count;
        return Enumerable.Range(0, n == 0 ? 0 : Tags.Count).Where(i => (int)(s >> (4 * i) & 15) == n).Select(i => (Tag)(1 << i));
    }
    public static int LevelAt(int count) { int l = 0; foreach (int k in Need) if (count >= k) l++; return l; }

    static IEnumerable<UpId> InForce { get { foreach (var b in Combat.RunBoons) yield return UpIds.Of(b); } }
    /// In a fight: 0, 1 (specialist) or 2 (master).
    public static int Level(Unit u) => !On || u.Team != Team.Player || u.IsVip || u.Ups.Count == 0 ? 0 : LevelAt(Of(u, InForce).Count);
    public static string Label(Unit u) { int l = LevelAt(Of(u, InForce).Count); return $"{Lead(u, InForce, l)} {Title[l]}"; }
    /// The line that pays. Two as long as each other pay once and are both named: with the first of the enum alone the title changed its line for no gain.
    static string Lead(Unit u, IEnumerable<UpId> doctrines, int level) => level == 0 ? Name(Of(u, doctrines).Line) : string.Join("/", Longest(u, doctrines).Select(Name));

    // ---- words ----
    public static string Name(Tag t) => t.ToString().ToUpperInvariant();
    static string Worth(int level) => $"+{Adds(level)} damage a shot, {level * Armor} less from every hit taken";
    /// Under every offer, so that the count on the card means something. The fine print is in the manual (`Rule`), and a card that is no step says so itself.
    public static string Short => $"{Need[0]} upgrades of one kind, such as KILL: SPECIALIST, +{Damage} damage, {Armor} less from every hit." + (Need.Length > 1 ? $" {Need[1]}: MASTER, {(MasterDamage == 2 * Damage ? "twice that" : $"+{MasterDamage}, and {2 * Armor} less")}." : "");
    /// Nobody has a piece of anything yet: then the count means nothing, and the first doctrine is chosen for what it does.
    public static bool Begun(Run run) => On && run.Squad.Any(u => u.Alive && !u.IsVip && u.Ups.Count > 0);
    public static string Rule => $"Every upgrade belongs to a line, such as KILL, ARMOR or WATCH. A soldier with {Need[0]} of one line is a SPECIALIST: {Worth(1)}."
        + (Need.Length > 1 ? $" With {Need[1]}, a MASTER: {Worth(2)}." : "") + " Only the best line counts, a second one adds nothing. Perks, the fork, abilities, mods and the rig count. Doctrines count for everyone who has something of their line" + (Half ? ", but make up at most half of it: the other half has to be the soldier's own." : ".");
    static int Next(int n) { foreach (int k in Need) if (n < k) return k; return Need[^1]; }

    /// "KILL 3/4", "KILL SPECIALIST 5/6", "KILL MASTER"; null = nothing of any line yet.
    public static string Standing(Run run, Unit u)
    {
        if (!On || run == null || u == null || u.IsVip) return null;
        var (_, n) = Of(u, run.Doctrines);
        if (n == 0) return null;
        int l = LevelAt(n);
        return Lead(u, run.Doctrines, l) + (l > 0 ? " " + Title[l] : "") + (n < Need[^1] ? $" {n}/{Next(n)}" : "");
    }

    /// What that count is worth, for somebody who points at it.
    public static string Meaning(Run run, Unit u)
    {
        var (_, n) = Of(u, run.Doctrines); int l = LevelAt(n), k = Next(n);
        string next = n < Need[^1] ? $"{n} upgrades of one kind. With {k} a {Title[LevelAt(k)]}: {Worth(LevelAt(k))}." : "";
        return (l > 0 ? $"{Worth(l)}. " : "") + next;
    }

    /// Green, and only then: the text names a level the soldier did not have.
    public static bool Rises(string card) => card != null && Title.Skip(1).Any(t => card.Contains(": " + t));

    /// What a count is worth to somebody who stood at `was` and would stand at `now`, on this line. Only the best line pays, so a second line
    /// is counted up to where it would overtake the first level, not to the title they already have.
    static string Step(ulong was, ulong now, Tag t, int n)
    {
        int l0 = LevelAt(Best(was).Count), l1 = LevelAt(Best(now).Count);
        if (l1 > l0) return $"{Name(t)} {Need[l1 - 1]}/{Need[l1 - 1]}: {Title[l1]}";      // a piece of their own brings a waiting doctrine with it, so it can add two
        if (l0 >= Need.Length) return Name(Best(was).Line) + Full;      // it said "BLAST: already at the top" of a KILL MASTER with one piece of BLAST
        return $"{Name(t)} {n}/{Need[l0]}" + (l0 > 0 && Best(now, ~t) is var (other, most) && n <= most ? $", {Name(other)} leads" : "");
    }

    /// The line on an upgrade card: where it takes the soldier it is for.
    public static string Card(Run run, UpId id, Unit u)
    {
        if (!On || run == null || u == null || u.IsVip || _spread[(int)id] == 0 || u.Ups.Contains(id)) return null;
        ulong before = Count(u, run.Doctrines), after; int gone = id == UpId.Sentinel && Run.ForkFrees(u, Spec.Sentinel) ? u.Ups.IndexOf(UpId.Guardian) : -1;      // its place is taken
        if (gone >= 0) u.Ups[gone] = id; else u.Ups.Add(id);
        try { after = Count(u, run.Doctrines); } finally { if (gone >= 0) u.Ups[gone] = UpId.Guardian; else u.Ups.RemoveAt(u.Ups.Count - 1); }
        var (t, n) = Best(after, Tags.Of(id));
        if (t == Tag.None) return null;
        int i = System.Numerics.BitOperations.TrailingZeroCount((int)t) * 4; string say = Step(before, after, t, n);
        bool two = n - (int)(before >> i & 15) > 1 && !Idle(say);      // the count jumps because a doctrine that waited for a piece of their own now counts
        return two ? say + " (+1 doctrine)" : say;
    }

    static string Lines(Tag among) => string.Join(", ", Enumerable.Range(0, Tags.Count).Select(i => (Tag)(1 << i)).Where(t => (among & t) != 0).Select(Name));
    /// The count of pieces and nothing else: what the doctrine itself does, it does all the same (`Helps`).
    public const string NoStep = "NOBODY CLOSER TO SPECIALIST: ";
    /// It adds to the count and changes nothing else.
    static bool Idle(string say) => say.EndsWith(" leads") || say.EndsWith(Full);
    /// The count is full, the card is not worthless: what it does, it does all the same.
    public const string Full = " MASTER: COUNT IS FULL";
    /// Whom a doctrine helps from the next mission on, whatever its line is worth to them. Null: the card says so already.
    public static string Helps(Run run, UpId id)
    {
        if (!On || run == null || DoctrineCard(run, id)?.StartsWith(NoStep) != true) return null;
        var able = run.Squad.Where(u => u.Alive && !u.IsVip && id switch
        {
            UpId.FieldStores => Enumerable.Range(0, 2).Any(s => u.UtilityIn(s) is not (ItemKind.None or ItemKind.Frag)),
            UpId.ShockDoctrine => u.HasUp(UpId.Brace),
            _ => true,
        }).Select(u => u.Name).ToList();
        return id is not (UpId.FieldStores or UpId.ShockDoctrine) ? "STILL HELPS THE WHOLE SQUAD" + (id == UpId.Wildfire ? ", ONCE SOMETHING BURNS" : "")
            : able.Count > 0 ? "STILL HELPS " + string.Join(", ", able.Take(2)) + (able.Count > 2 ? $" +{able.Count - 2}" : "")
            : id == UpId.FieldStores ? "NOBODY CARRIES A UTILITY ITEM BUT FRAGS YET" : "NOBODY HAS BRACE YET";
    }
    /// The line on a doctrine card: whose line it is another piece of.
    public static string DoctrineCard(Run run, UpId id)
    {
        if (!On || run == null || run.Doctrines.Contains(id) || _spread[(int)id] == 0) return null;
        var with = run.Doctrines.Append(id).ToList(); var gains = new List<(Unit U, int N, bool Up, bool Pays, string Say)>(); Tag full = Tag.None;
        foreach (var u in run.Squad)
        {
            if (u.IsVip || !u.Alive) continue;
            ulong was = Count(u, run.Doctrines), now = Count(u, with); Tag more = Tag.None;
            for (int i = 0; i < Tags.Count; i++) if (((int)Tags.Of(id) & (1 << i)) != 0) { int n = (int)(now >> (4 * i) & 15); if (n > (int)(was >> (4 * i) & 15)) more |= (Tag)(1 << i); else if (n > 0) full |= (Tag)(1 << i); }
            if (more != Tag.None && Best(now, more) is var b && Step(was, now, b.Line, b.Count) is var say) gains.Add((u, b.Count, Rises(say), !Idle(say), say));
        }
        if (gains.Count == 0 && full != Tag.None) return $"{NoStep}they need more {Lines(full)} upgrades of their own";
        if (gains.Count == 0) return $"{NoStep}nobody has a {Lines(Tags.Of(id)).Replace(", ", " or ")} upgrade yet";
        var top = gains.OrderByDescending(g => g.Up).ThenByDescending(g => g.Pays).ThenByDescending(g => g.N).First();
        var same = gains.Where(g => top.Pays && g.U != top.U && g.Up == top.Up && g.Pays == top.Pays).Select(g => g.U.Name).ToList();       // said of those for whom it does the same: by name when it is one. A line that gains nobody anything is said of one only
        return $"{top.U.Name} {top.Say}" + (same.Count == 0 ? "" : same.Count == 1 ? $", {same[0]} too" : $", {same.Count} others too");
    }

    /// What everybody is, before a pick; the same again after it says who has just become something.
    public static Dictionary<Unit, int> Levels(Run run) => run.Squad.Where(u => !u.IsVip).ToDictionary(u => u, u => LevelAt(Of(u, run.Doctrines).Count));
    public static IEnumerable<string> News(Run run, Dictionary<Unit, int> before)
    {
        if (!On) yield break;
        foreach (var u in run.Squad)
            if (!u.IsVip && before.TryGetValue(u, out int was) && Of(u, run.Doctrines).Count is var n && LevelAt(n) > was)
                yield return $"{u.Name} is now {(Lead(u, run.Doctrines, LevelAt(n)) is var lead && "AEIOU".Contains(lead[0]) ? "an" : "a")} {lead} {Title[LevelAt(n)]}  ({Worth(LevelAt(n))})";
    }
}
