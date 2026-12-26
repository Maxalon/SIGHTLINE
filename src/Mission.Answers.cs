using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// One pod of a mission from the third on fights by a rule of its own.
public enum AnswerKind { None, Wall, Battery, Pack, Aid, Nest }

// ENEMY ANSWERS. An answer pod takes the place of a pod the force already has, body for body: the force has
// been rolled, and this only decides who those bodies are. Each one asks for a different order, angle or tool:
//   SHIELD WALL    the shield covers whoever stands by it, from the side it faces.   go round, go above, or blast
//   GUN BATTERY    shells what its spotter sees, those who stood still first.        keep moving, take the spotter
//   HOUND PACK     a soldier hit alone loses an action.                              stay together, let them come
//   AID STATION    nobody dies while the medic sees them, once each.                 medic first, or fire
//   SNIPER NEST    locks on, and the next shot does not miss.                        break the line, or hit it
// Which one a node holds is a hash of the map and printed on its card, so the route is the counter-pick.
// The rules are in src/Game.Answers.cs. SIGHTLINE_ANSWERS=0 restores the pods as they were rolled;
// SIGHTLINE_STATBUMP=1 the uncapped growth of a hostile's HP and aim with the mission number.
public static class Answers
{
    public static bool On = true;
    public static bool StatBump;            // SIGHTLINE_STATBUMP=1
    public const int From = 3, TwoFrom = 7, BumpCap = 2;
    /// SIGHTLINE_ANSWER=wall|battery|pack|aid|nest: every campaign mission holds this one (tests, pictures, duels).
    public static AnswerKind Forced;
    /// What Game.SetupMission asks the next Build for.
    public static AnswerKind[] Pending = Array.Empty<AnswerKind>();
    public static readonly AnswerKind[] Kinds = { AnswerKind.Wall, AnswerKind.Battery, AnswerKind.Pack, AnswerKind.Aid, AnswerKind.Nest };

    /// The part of the bump that comes from the mission number.
    public static int Growth(int pace) => StatBump ? pace - 1 : Math.Min(BumpCap, pace - 1);

    public static string Name(AnswerKind k) => k switch
    {
        AnswerKind.Wall => "SHIELD WALL", AnswerKind.Battery => "GUN BATTERY", AnswerKind.Pack => "HOUND PACK",
        AnswerKind.Aid => "AID STATION", AnswerKind.Nest => "SNIPER NEST", _ => "",
    };
    /// What it does and what to do about it, in one breath.
    public static string Advice(AnswerKind k) => k switch
    {
        AnswerKind.Wall => "its shield covers the others from the front: go round it",
        AnswerKind.Battery => "shells whoever its spotter sees: keep moving, kill the spotter",
        AnswerKind.Pack => "a soldier hit alone loses an action: stay within 2 tiles of a mate",
        AnswerKind.Aid => "nobody dies while its medic sees them: medic first",
        AnswerKind.Nest => "its sniper locks on, then cannot miss: break the line or hit it",
        _ => "",
    };

    /// The kinds a node holds. Draw-free: a hash of the map deals the order, and column and row step through it so
    /// that neighbours differ and a road hardly ever leads from a kind to the same kind: with a `step` of 2 a column it does where the
    /// way goes two rows up, with 3 where it goes two rows down, which is the rarer one on the maps of Run.MapRule 1.
    public static AnswerKind[] For(int seed, MissionNode n, int step)
    {
        if (!On || n == null) return Array.Empty<AnswerKind>();
        if (n.Mission < From || n.Mission >= Run.MaxMissions || n.Kind is not (NodeKind.Combat or NodeKind.Elite)) return Array.Empty<AnswerKind>();
        var deck = Kinds.OrderBy(k => Util.Hash3(seed, (int)k, 4099)).ToArray();
        int at = (n.Col * step + n.Row) % deck.Length;
        return n.Mission < TwoFrom ? new[] { deck[at] } : new[] { deck[at], deck[(at + 1) % deck.Length] };
    }

    /// How close the pod is seated round its shield or its medic; 99 = like any other pod.
    public static int Reach(AnswerKind k) => k switch { AnswerKind.Wall => Game.WallReach, AnswerKind.Aid => Game.AidReach - 1, _ => 99 };

    static (string name, string cls, WeaponKind gun, int hp, int aim, int mob) Body(string cls, int bump) => cls switch
    {
        "SHIELD" => ("AEGIS", cls, WeaponKind.Rifle, 10 + bump * 2, 56 + bump, 4),
        "BOMBARD" => ("SIEGE", cls, WeaponKind.Smg, 7 + bump, 48 + bump, 4),
        "SPOTTER" => ("BEACON", cls, WeaponKind.Smg, 5 + bump, 48 + bump, 6),
        "HOUND" => ("FERAL", cls, WeaponKind.Smg, 4 + bump, 56 + bump, 9),
        "MEDIC" => ("ORDERLY", cls, WeaponKind.Smg, 6 + bump, 52 + bump, 6),
        "BRUISER" => ("OGRE", cls, WeaponKind.Lmg, 9 + bump, 56 + bump, 5),
        "SNIPER" => ("VIPER", cls, WeaponKind.Sniper, 4 + bump, 62 + bump, 5),
        _ => ("RAIDER", "GRUNT", WeaponKind.Rifle, 5 + bump, 60 + bump, 6),
    };
    static string[] Roster(AnswerKind k) => k switch
    {
        AnswerKind.Wall => new[] { "SHIELD" }, AnswerKind.Battery => new[] { "BOMBARD", "SPOTTER" }, AnswerKind.Aid => new[] { "BRUISER", "MEDIC" },
        AnswerKind.Nest => new[] { "SNIPER" }, _ => new[] { "HOUND", "HOUND", "HOUND", "HOUND" },
    };

    /// Recast pods of the rolled force. Same bodies, same tiles, same pod numbers, no draw.
    public static void Compose(List<Unit> force, int bump, int dmgDelta, bool decapitate)
    {
        var kinds = Pending; Pending = Array.Empty<AnswerKind>();
        if (!On || kinds.Length == 0) return;
        var used = new HashSet<int>();
        int hvtPod = decapitate ? Mission.HvtPick(force)?.PodId ?? -1 : -1;
        foreach (var kind in kinds)
        {
            var pod = force.Where(e => e.PodId >= 0 && !used.Contains(e.PodId)).GroupBy(e => e.PodId)
                .Select(p => (p.Key, body: p.Where(e => e.Cls != "ELITE" && !e.IsBoss).ToList(), led: p.Any(e => e.Cls == "ELITE" || e.IsBoss)))
                .Where(p => p.body.Count >= 2)
                .OrderBy(p => p.Key == hvtPod ? 1 : 0).ThenBy(p => p.led ? 1 : 0).ThenByDescending(p => p.body.Count).ThenBy(p => p.Key).FirstOrDefault();
            if (pod.body == null || pod.Key == hvtPod) return;
            used.Add(pod.Key);
            // one artillery piece to a mission
            if (kind == AnswerKind.Battery)
                foreach (var o in force.Where(e => e.Cls == "BOMBARD" && !pod.body.Contains(e)).ToList()) Swap(force, o, "GRUNT", AnswerKind.None, bump, dmgDelta);
            var cast = Roster(kind);
            for (int i = 0; i < pod.body.Count; i++) Swap(force, pod.body[i], i < cast.Length ? cast[i] : "GRUNT", kind, bump, dmgDelta);
        }
    }

    static void Swap(List<Unit> force, Unit was, string cls, AnswerKind kind, int bump, int dmgDelta)
    {
        var b = Body(cls, bump);
        var e = Mission.Hostile(b.name, b.cls, b.gun, b.hp, b.aim, b.mob, was.X, was.Y);
        e.Aim = Math.Min(88, e.Aim); e.Grenades = cls == "BRUISER" ? 1 : 0;
        if (cls == "SHIELD") e.ShieldDx = -1;
        e.Weapon.DmgMin += dmgDelta; e.Weapon.DmgMax += dmgDelta;
        e.Alert = was.Alert; e.PodId = was.PodId; e.Answer = kind;
        force[force.IndexOf(was)] = e;
        Stats.RecordSpawn(was.Cls, Combat.MissionFaction != Faction.None, -1);
        Stats.RecordSpawn(e.Cls, Combat.MissionFaction != Faction.None);
    }
}
