using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Sightline;

/// SPECIALISTS. A soldier whose upgrades pull the same way is worth more than the sum of them: from `Need[0]`
/// upgrades that share a tag on, every shot does more damage.
public static class Mastery
{
    public static int[] Need = Array.Empty<int>();
    public static int Damage = 1, Armor = 0;
    public static bool Doctrines;

    // one nibble a tag, so a whole kit adds up in as many additions as it has pieces
    static readonly ulong[] _spread = Enumerable.Range(0, 512).Select(i => Spread(Upgrades.Of((UpId)i) is { Kind: not UpKind.Utility } r ? r.Tags : Tag.None)).ToArray();
    static ulong Spread(Tag t) { ulong s = 0; for (int i = 0; i < Tags.Count; i++) if (((int)t & (1 << i)) != 0) s |= 1UL << (4 * i); return s; }

    public static (Tag Line, int Count) Of(Unit u, IEnumerable<UpId> doctrines)
    {
        ulong s = 0; Tag own = Tag.None;
        foreach (var id in u.Ups) if (Upgrades.Works(id)) { s += _spread[(int)id]; if (Doctrines) own |= Upgrades.Of(id)?.Tags ?? 0; }
        if (Doctrines) foreach (var id in doctrines) if (Upgrades.Works(id)) s += _spread[(int)id] & (Spread(own) * 15);
        int best = 0, at = 0;
        for (int i = 0; i < Tags.Count; i++) { int n = (int)(s >> (4 * i)) & 15; if (n > best) { best = n; at = i; } }
        return ((Tag)(1 << at), best);
    }
    public static int Level(Unit u, IEnumerable<UpId> doctrines)
    {
        if (Need.Length == 0 || u.Team != Team.Player || u.IsVip) return 0;
        int n = Of(u, doctrines).Count, l = 0;
        foreach (int k in Need) if (n >= k) l++;
        return l;
    }
    static IEnumerable<UpId> Live { get { foreach (var b in Combat.RunBoons) yield return UpIds.Of(b); } }
    public static int Level(Unit u) => Need.Length == 0 ? 0 : Level(u, Live);
}
