using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public enum GearSlot { ModA, ModB, UtilA, UtilB, Rig }

/// GEAR: what a soldier carries into a mission. Weapon mods and the rig live in Unit.Ups with everything else
/// that adds a number; the two utilities live in Unit.UtilGear, where None means the free issue (a FRAG in the
/// first slot, the class's own in the second). A piece that is taken off or replaced goes to Run.Stores, the
/// issue goes nowhere, and what a dead soldier wears is lost because the soldier is.
public static class Gear
{
    public static bool Slots = true;                            // SIGHTLINE_GEARSLOTS=0: the auto-installing shop
    public const int UtilRank = 2, ModRank = 4;
    public static readonly GearSlot[] All = { GearSlot.ModA, GearSlot.ModB, GearSlot.UtilA, GearSlot.UtilB, GearSlot.Rig };

    public static UpKind KindOf(GearSlot s) => s <= GearSlot.ModB ? UpKind.Mod : s == GearSlot.Rig ? UpKind.Rig : UpKind.Utility;
    public static bool Is(UpId id) => Upgrades.Of(id)?.Kind is UpKind.Mod or UpKind.Utility or UpKind.Rig;
    public static string SlotName(GearSlot s) => s <= GearSlot.ModB ? "MOD" : s == GearSlot.Rig ? "RIG" : "UTILITY";
    /// The rank that opens the slot, 0 = open from the start.
    public static int RankFor(GearSlot s) => s == GearSlot.ModB ? ModRank : s == GearSlot.UtilB ? UtilRank : 0;

    /// A soldier from an older save may wear more mods than the rank allows; they stay on.
    public static bool Open(Unit u, GearSlot s) => u.Rank >= RankFor(s) || At(u, s) != UpId.None;

    public static UpId At(Unit u, GearSlot s) => s switch
    {
        GearSlot.UtilA => u.UtilGear[0],
        GearSlot.UtilB => u.UtilGear[1],
        GearSlot.Rig => u.Ups.Find(i => Upgrades.Of(i)?.Kind == UpKind.Rig),
        _ => u.Ups.Where(i => Upgrades.Of(i)?.Kind == UpKind.Mod).Skip((int)s).FirstOrDefault(),
    };

    public static ItemKind ItemOf(UpId id) => id switch
    {
        UpId.Frag => ItemKind.Frag, UpId.Smoke => ItemKind.Smoke, UpId.Flash => ItemKind.Flash,
        UpId.Incendiary => ItemKind.Incendiary, UpId.Barricade => ItemKind.Barricade, _ => ItemKind.None,
    };
    static UpId Of(ItemKind k) => Upgrades.All.FirstOrDefault(r => r.Kind == UpKind.Utility && ItemOf(r.Id) == k)?.Id ?? UpId.None;
    /// What the slot holds, the free issue included.
    public static UpId Worn(Unit u, GearSlot s)
        => s == GearSlot.UtilA ? Of(u.UtilityIn(0)) : s == GearSlot.UtilB ? Of(u.UtilityIn(1)) : At(u, s);

    /// Everything bought that a soldier wears. The issue is not gear.
    public static List<UpId> WornBy(Unit u)
    {
        var l = u.Ups.Where(i => Upgrades.Of(i)?.Kind is UpKind.Mod or UpKind.Rig).ToList();
        l.AddRange(u.UtilGear.Where(i => i != UpId.None));
        return l;
    }

    /// STIM RIG: its HP go on and come off whole, so moving it about never heals anybody.
    static int Hp(UpId id) => Upgrades.Of(id)?.Kind == UpKind.Rig ? Upgrades.Flat(id, Stat.MaxHp) : 0;
    public static bool CanTakeOff(Unit u, GearSlot s) => At(u, s) is var id && id != UpId.None && u.Hp > Hp(id);

    public static bool Takes(Unit u, GearSlot s, UpId id)
    {
        if (u == null || u.IsVip || !u.Alive || id == UpId.None || Upgrades.Of(id)?.Kind != KindOf(s) || u.Rank < RankFor(s) || Worn(u, s) == id) return false;
        if (KindOf(s) == UpKind.Mod && (u.Weapon == null || u.HasUp(id))) return false;
        if (s == GearSlot.ModB && At(u, GearSlot.ModA) == UpId.None) return false;      // mods fill from the left
        return At(u, s) == UpId.None || CanTakeOff(u, s);
    }

    /// One line for the shop: how much room the squad has for a piece.
    public static string RoomFor(IEnumerable<Unit> crew, UpId id)
    {
        int n = crew.Count(u => System.Array.Exists(All, s => Worn(u, s) == UpId.None && Takes(u, s, id)));
        int swap = n > 0 ? 0 : crew.Count(u => System.Array.Exists(All, s => At(u, s) == UpId.None && Takes(u, s, id)));
        if (swap > 0) return swap == 1 ? "1 soldier can swap a free item for it" : $"{swap} soldiers can swap a free item for it";
        return n == 0 ? "every slot is taken: it would replace one" : n == 1 ? "1 soldier has the slot free" : $"{n} soldiers have the slot free";
    }

    /// Fit `id`; what was there comes back (None for the issue). The caller decides where it goes.
    public static UpId Put(Unit u, GearSlot s, UpId id)
    {
        var old = At(u, s);
        if (KindOf(s) == UpKind.Utility) u.UtilGear[s == GearSlot.UtilA ? 0 : 1] = id;
        else
        {
            int at = old == UpId.None ? -1 : u.Ups.IndexOf(old);
            if (at < 0) { if (id != UpId.None) u.Ups.Add(id); }
            else if (id == UpId.None) u.Ups.RemoveAt(at);
            else u.Ups[at] = id;
            int hp = Hp(id) - Hp(old);
            u.MaxHp += hp; u.Hp += hp;
            u.RefreshWeaponMods();
        }
        return old;
    }

    /// Everything off and into the stores: a soldier who leaves alive hands the kit in.
    public static void HandIn(Run run, Unit u)
    {
        foreach (var s in new[] { GearSlot.Rig, GearSlot.UtilB, GearSlot.UtilA })
            if (At(u, s) != UpId.None && CanTakeOff(u, s)) run.Stores.Add(Put(u, s, UpId.None));
        while (At(u, GearSlot.ModA) != UpId.None) run.Stores.Add(Put(u, GearSlot.ModA, UpId.None));
    }

    /// Something found in the field: an empty slot if the squad has one, otherwise the stores.
    public static Unit Issue(Run run, UpId id)
    {
        foreach (var u in run.Squad)
            foreach (var s in All)
                if (At(u, s) == UpId.None && Takes(u, s, id)) { Put(u, s, id); return u; }
        run.Stores.Add(id);
        return null;
    }
}
