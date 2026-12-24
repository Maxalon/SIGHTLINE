using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// SPECIALISTS. Every upgrade belongs to one or two LINES (its tags: KILL, ARMOR, WATCH...). A soldier with four of
/// one line is a specialist: +2 damage a shot and 1 less damage a hit. With six, twice that. Perks, forks, abilities, mods
/// and rigs count, the two utility pockets do not; a doctrine counts for every soldier who has an upgrade of its line.
/// `SIGHTLINE_SPECIALIST=0` turns the rule off, `=4,6:2:1` is the shipped rule spelled out (needs:damage:armor).
public static class Specialist
{
    public static bool On = true;
    public static int[] Need = { 4, 6 };
    public static int Damage = 2, Armor = 1;
    public static readonly string[] Title = { "", "SPECIALIST", "MASTER" };

    // one nibble a tag, so a whole kit adds up in as many additions as it has pieces (the bots price thousands of shots a turn)
    static readonly ulong[] _spread = Enumerable.Range(0, 512).Select(i => Upgrades.Of((UpId)i) is { Kind: not UpKind.Utility } r ? Spread(r.Tags) : 0).ToArray();
    static ulong Spread(Tag t) { ulong s = 0; for (int i = 0; i < Tags.Count; i++) if (((int)t & (1 << i)) != 0) s |= 1UL << (4 * i); return s; }

    /// How many of each line the soldier has, a nibble a tag.
    static ulong Count(Unit u, IEnumerable<UpId> doctrines)
    {
        ulong s = 0;
        foreach (var id in u.Ups) if (Upgrades.Works(id)) s += _spread[(int)id];
        ulong own = 0;
        for (int i = 0; i < Tags.Count; i++) if ((s >> (4 * i) & 15) != 0) own |= 15UL << (4 * i);
        foreach (var id in doctrines) if (Upgrades.Works(id)) s += _spread[(int)id] & own;
        return s;
    }
    static (Tag Line, int Count) Best(ulong s, Tag among = (Tag)~0)
    {
        int best = 0, at = 0;
        for (int i = 0; i < Tags.Count; i++) if (((int)among & (1 << i)) != 0 && (int)(s >> (4 * i) & 15) is var n && n > best) { best = n; at = i; }
        return (best == 0 ? Tag.None : (Tag)(1 << at), best);
    }
    public static (Tag Line, int Count) Of(Unit u, IEnumerable<UpId> doctrines) => Best(Count(u, doctrines));
    public static int LevelAt(int count) { int l = 0; foreach (int k in Need) if (count >= k) l++; return l; }

    static IEnumerable<UpId> InForce { get { foreach (var b in Combat.RunBoons) yield return UpIds.Of(b); } }
    /// In a fight: 0, 1 (specialist) or 2 (master).
    public static int Level(Unit u) => !On || u.Team != Team.Player || u.IsVip || u.Ups.Count == 0 ? 0 : LevelAt(Of(u, InForce).Count);
    public static string Label(Unit u) { var (t, n) = Of(u, InForce); return $"{Name(t)} {Title[LevelAt(n)]}"; }

    // ---- words ----
    public static string Name(Tag t) => t.ToString().ToUpperInvariant();
    static string Worth(int level) => $"+{level * Damage} damage, -{level * Armor} taken";
    /// Under every offer, so that the count on the card means something.
    public static string Short => $"{Need[0]} of one line make a SPECIALIST: {Worth(1)} a hit" + (Need.Length > 1 ? $"; {Need[1]} twice that" : "");
    public static string Rule => $"Every upgrade belongs to a line, such as KILL, ARMOR or WATCH. A soldier with {Need[0]} of one line is a SPECIALIST: {Worth(1)} a hit."
        + (Need.Length > 1 ? $" With {Need[1]}, a MASTER: {Worth(2)}." : "") + " Perks, the fork, abilities, mods and the rig count; a doctrine counts for everyone who has something of its line.";
    static int Next(int n) { foreach (int k in Need) if (n < k) return k; return Need[^1]; }

    /// "KILL 3/4", "KILL SPECIALIST 5/6", "KILL MASTER"; null = nothing of any line yet.
    public static string Standing(Run run, Unit u)
    {
        if (!On || run == null || u == null || u.IsVip) return null;
        var (t, n) = Of(u, run.Doctrines);
        if (n == 0) return null;
        int l = LevelAt(n);
        return Name(t) + (l > 0 ? " " + Title[l] : "") + (n < Need[^1] ? $" {n}/{Next(n)}" : "");
    }

    /// The line on an upgrade card: where it takes the soldier it is for.
    public static string Card(Run run, UpId id, Unit u)
    {
        if (!On || run == null || u == null || u.IsVip || _spread[(int)id] == 0 || u.Ups.Contains(id)) return null;
        u.Ups.Add(id); ulong after; try { after = Count(u, run.Doctrines); } finally { u.Ups.RemoveAt(u.Ups.Count - 1); }
        var (t, n) = Best(after, Tags.Of(id));
        if (t == Tag.None) return null;
        return Array.IndexOf(Need, n) is var l && l >= 0 ? $"{Name(t)} {n}/{n}: {Title[l + 1]}" : n > Need[^1] ? $"{Name(t)} {n}" : $"{Name(t)} {n}/{Next(n)}";
    }

    /// The line on a doctrine card: whose line it is another piece of.
    public static string DoctrineCard(Run run, UpId id)
    {
        if (!On || run == null || run.Doctrines.Contains(id) || _spread[(int)id] == 0) return null;
        var with = run.Doctrines.Append(id).ToList(); var gains = new List<(Unit U, Tag T, int N)>();
        foreach (var u in run.Squad)
            if (!u.IsVip && u.Alive && Best(Count(u, with), Tags.Of(id)) is { Count: > 1 } b) gains.Add((u, b.Line, b.Count));
        if (gains.Count == 0) return "NOBODY HAS THIS LINE YET: " + string.Join(", ", Enumerable.Range(0, Tags.Count).Select(i => (Tag)(1 << i)).Where(t => (Tags.Of(id) & t) != 0).Select(Name));
        var top = gains.OrderByDescending(g => Need.Contains(g.N)).ThenByDescending(g => g.N).First();
        string first = $"{top.U.Name} {Name(top.T)} {top.N}/{(Need.Contains(top.N) ? top.N : Next(top.N))}" + (Need.Contains(top.N) ? $": {Title[LevelAt(top.N)]}" : "");
        return first + (gains.Count > 1 ? $", and {gains.Count - 1} more" : "");
    }

    /// What everybody is, before a pick; the same again after it says who has just become something.
    public static Dictionary<Unit, int> Levels(Run run) => run.Squad.Where(u => !u.IsVip).ToDictionary(u => u, u => LevelAt(Of(u, run.Doctrines).Count));
    public static IEnumerable<string> News(Run run, Dictionary<Unit, int> before)
    {
        if (!On) yield break;
        foreach (var u in run.Squad)
            if (!u.IsVip && before.TryGetValue(u, out int was) && Of(u, run.Doctrines) is var (t, n) && LevelAt(n) > was)
                yield return $"{u.Name} is now a {Name(t)} {Title[LevelAt(n)]}  ({Worth(LevelAt(n))})";
    }
}
