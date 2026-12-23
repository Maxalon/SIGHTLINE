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

    public static Tag Of(Perk p) => p switch
    {
        Perk.LockOn => Tag.Flank, Perk.Hardened => Tag.Armor, Perk.Reflexes => Tag.Watch,
        Perk.Bandolier => Tag.Blast, Perk.CloseQuarters => Tag.Close, Perk.Marksman => Tag.Long,
        Perk.Tank => Tag.Armor, Perk.Sprinter => Tag.Move | Tag.Flank, Perk.Adrenal => Tag.Kill,
        Perk.Executioner => Tag.Kill, Perk.Guardian => Tag.Watch, Perk.CoolHeaded => Tag.Armor,
        Perk.GiantSlayer => Tag.Stealth | Tag.Mark, Perk.Bulwark => Tag.Armor,
        Perk.Skirmisher => Tag.Move, Perk.Gunslinger => Tag.Kill | Tag.Mark, Perk.Vantage => Tag.High | Tag.Long,
        Perk.Breaker => Tag.Pin, Perk.Siegebreaker => Tag.Blast,
        _ => Tag.None,
    };
    public static Tag Of(Spec s) => s switch
    {
        Spec.Breacher => Tag.Close | Tag.Blast, Spec.Juggernaut => Tag.Armor | Tag.Close,
        Spec.Phantom => Tag.Stealth | Tag.Flank, Spec.Pathfinder => Tag.Move,
        Spec.Sentinel => Tag.Watch, Spec.Headhunter => Tag.Mark | Tag.Kill,
        Spec.AreaDenial => Tag.Pin, Spec.Bulwark => Tag.Armor | Tag.Still,
        Spec.FieldSurgeon => Tag.Heal, Spec.CombatMedic => Tag.Heal | Tag.Move,
        _ => Tag.None,
    };
    public static Tag Of(WeaponMod m) => m switch
    {
        WeaponMod.Scope => Tag.Long, WeaponMod.ExtendedMag => Tag.Watch | Tag.Kill, WeaponMod.HollowPoint => Tag.Kill,
        WeaponMod.Stabilizer => Tag.Long, WeaponMod.Bipod => Tag.Still, WeaponMod.Suppressor => Tag.Stealth,
        _ => Tag.None,
    };
    public static Tag Of(Boon b) => b switch
    {
        Boon.Marksmen => Tag.Long, Boon.Fervor => Tag.Watch, Boon.Executioners => Tag.Kill, Boon.Fortified => Tag.Armor,
        Boon.Grenadier => Tag.Blast | Tag.Kill, Boon.Scavenger => Tag.Kill | Tag.Heal, Boon.Adrenaline => Tag.Kill,
        Boon.Venom => Tag.Bleed, Boon.Ghost => Tag.Stealth, Boon.RapidDeploy => Tag.None,
        Boon.ShockDoctrine => Tag.Watch, Boon.Terror => Tag.Kill, Boon.FieldDrills => Tag.Move,
        Boon.Pyromaniacs => Tag.Burn, Boon.FieldStores => Tag.Blast, Boon.Reclaimer => Tag.Watch | Tag.Kill,
        _ => Tag.None,
    };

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
