using System;
using System.Numerics;

namespace Sightline;

/// What an upgrade is ABOUT. One vocabulary for ranks, gear and doctrine, so that sources combine:
/// two upgrades that share a tag want the same soldier to do the same thing.
[Flags]
public enum Tag
{
    None = 0,
    Flank = 1, Close = 2, Long = 4, High = 8, Watch = 16, Kill = 32, Pin = 64, Mark = 128,
    Burn = 256, Bleed = 512, Blast = 1024, Armor = 2048, Move = 4096, Still = 8192, Stealth = 16384, Heal = 32768,
}

/// Tags per upgrade and per class kit.
public static class Tags
{
    public const int Count = 16;

    public static Tag Of(UpId id) => Upgrades.Of(id)?.Tags ?? Tag.None;
    public static Tag Of(Perk p) => Of(UpIds.Of(p));
    public static Tag Of(Spec s) => Of(UpIds.Of(s));
    public static Tag Of(WeaponMod m) => Of(UpIds.Of(m));
    public static Tag Of(Boon b) => Of(UpIds.Of(b));

    /// What the class kit itself already does (its gun and its signature verb).
    public static Tag OfClass(string cls) => cls switch
    {
        "ASSAULT" => Tag.Close | Tag.Move,
        "RANGER" => Tag.Flank | Tag.Move | Tag.Close,
        "SHARPSHOOTER" => Tag.Long | Tag.Mark | Tag.High,
        "GUNNER" => Tag.Pin | Tag.Watch | Tag.Armor,
        "CORPSMAN" => Tag.Heal | Tag.Armor,
        _ => Tag.None,
    };

    public static int CountOf(Tag t) => BitOperations.PopCount((uint)t);
}
