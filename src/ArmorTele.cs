using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// SIGHTLINE_ARMORTELE=1 (with SIGHTLINE_LINETELE=1): what armor keeps off the squad. It reads the game and changes nothing. One line a mission:
///   HITS   one entry a source (gun, bossgun, blast, strike, barrel): n:raw:dealt:to1:floor, where to1 = hits armor brought down to 1 and floor = hits that stopped at a boss' least
///   by     HP kept off, shared among the pieces in force by what each would have taken off alone; `over` is what the pieces had above the limit and lost
///   off    how many hits met 0, 1, 2, 3, 4 and more armor · hp: HP of the squad as it began · burn: HP lost to fire and the like · heal: HP given back by a kill (SCAVENGER) · guard: the squad's hits on a boss with a guard beside it, n:raw:dealt:to1
public static class ArmorTele
{
    public static bool On;
    static readonly SortedDictionary<string, int[]> _src = new(StringComparer.Ordinal); static readonly SortedDictionary<string, float> _by = new(StringComparer.Ordinal);
    static readonly int[] _off = new int[5], _guard = new int[4]; static int _hp, _burn, _heal, _men;
    public static void Begin(IEnumerable<Unit> field) { if (On) foreach (var u in field) if (!u.IsVip) { _hp += u.MaxHp; _men++; } }
    public static void Burn(Unit u, int dmg) { if (On && u.Team == Team.Player) _burn += Math.Min(dmg, Math.Max(0, u.Hp)); }
    public static void Heal(int n) { if (On) _heal += n; }
    /// A hit on a soldier: what it was before armor and what it is after it.
    public static void Hit(string src, Unit a, Unit d, int raw, int dealt, bool crit = false)
    {
        if (!On || d.IsVip) return;
        if (d.Team != Team.Player) { if (d.HvtGuarded) { _guard[0]++; _guard[1] += raw; _guard[2] += dealt; if (dealt <= 1 && raw > 1) _guard[3]++; } return; }
        if (!_src.TryGetValue(src, out var s)) _src[src] = s = new int[5];
        s[0]++; s[1] += raw; s[2] += dealt; if (dealt <= 1 && raw > 1) s[3]++; if (Bosses.Is(a) && dealt == Bosses.Floor && dealt < raw) s[4]++;
        var parts = new List<(string, int)> { ("worn", d.Armor), ("line", Specialist.Armor * Specialist.Level(d)), ("dug", d.DugIn ? Combat.DugArmor : 0),
            ("prep", Combat.PrepFaction == Faction.Legion && Combat.MissionFaction == Faction.Legion ? Combat.PrepLegionArmor : 0) };
        int flat = d.Armor + Specialist.Armor * Specialist.Level(d);
        foreach (var id in d.Ups) { int n = Upgrades.One(id, Stat.Armor, d), c = crit ? Upgrades.One(id, Stat.CritArmor, d) : 0; flat += n; if (n + c > 0) parts.Add((Upgrades.Of(id).Kind == UpKind.Rig ? "RIG" + Upgrades.Of(id).Code : Upgrades.Of(id).Code, n + c)); }
        int all = parts.Sum(p => p.Item2), kept = Math.Max(0, raw - dealt);
        _off[Math.Min(4, Math.Min(flat, Combat.ArmorCap) + (crit && d.HasUp(UpId.Hardened) ? 1 : 0))]++;
        if (all > 0) foreach (var (k, n) in parts) if (n > 0) _by[k] = _by.GetValueOrDefault(k) + kept * n / (float)all;
        _by["over"] = _by.GetValueOrDefault("over") + Math.Max(0, flat - Combat.ArmorCap);
    }
    public static void Flush(string key)
    {
        if (!On) return;
        Console.WriteLine($"ARMTELE {key} men {_men} hp {_hp} burn {_burn} heal {_heal} guard {string.Join(":", _guard)} off {string.Join(":", _off)} hits {(_src.Count == 0 ? "-" : string.Join(",", _src.Select(s => $"{s.Key}:{string.Join(":", s.Value)}")))} by {(_by.Count == 0 ? "-" : string.Join(",", _by.Select(s => $"{s.Key}:{s.Value:0.#}")))}");
        _src.Clear(); _by.Clear(); Array.Clear(_off); Array.Clear(_guard); _hp = _burn = _heal = _men = 0;
    }
}
