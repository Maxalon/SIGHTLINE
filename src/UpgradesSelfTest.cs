using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Sightline;

public static partial class SaveGame
{
    // Written by the build before the upgrade table (a8cb4e5a, schema 1), byte for byte, with the odds that
    // build computed from it. Never regenerate either: they are the proof that old campaigns keep their soldiers.
    const string OldSave = @"{""SchemaVersion"":1,""RunLength"":10,""Mission"":5,""Intel"":31,""Squad"":[{""Name"":""ASH"",""Cls"":""SHARPSHOOTER"",""CustomTag"":null,""Nickname"":null,""Hp"":9,""MaxHp"":9,""Aim"":66,""Mobility"":7,""Weapon"":2,""Kills"":9,""Rank"":4,""BonusGrenades"":0,""Wound"":0,""Armor"":1,""Benched"":false,""Perks"":[5,11,10],""WeaponMods"":[4,0],""Traits"":[],""Bonds"":[],""Spec"":5,""Scars"":[],""VendettaFaction"":0,""NearDeathCount"":0},{""Name"":""BRAM"",""Cls"":""GUNNER"",""CustomTag"":null,""Nickname"":null,""Hp"":9,""MaxHp"":9,""Aim"":66,""Mobility"":7,""Weapon"":3,""Kills"":5,""Rank"":3,""BonusGrenades"":0,""Wound"":0,""Armor"":0,""Benched"":false,""Perks"":[16,21,1],""WeaponMods"":[2],""Traits"":[],""Bonds"":[],""Spec"":8,""Scars"":[],""VendettaFaction"":0,""NearDeathCount"":0},{""Name"":""CORA"",""Cls"":""RANGER"",""CustomTag"":null,""Nickname"":null,""Hp"":9,""MaxHp"":9,""Aim"":66,""Mobility"":7,""Weapon"":1,""Kills"":3,""Rank"":2,""BonusGrenades"":0,""Wound"":0,""Armor"":2,""Benched"":false,""Perks"":[0,12,20,15],""WeaponMods"":[],""Traits"":[],""Bonds"":[],""Spec"":3,""Scars"":[],""VendettaFaction"":0,""NearDeathCount"":0},{""Name"":""DOV"",""Cls"":""ASSAULT"",""CustomTag"":null,""Nickname"":null,""Hp"":9,""MaxHp"":9,""Aim"":66,""Mobility"":7,""Weapon"":4,""Kills"":0,""Rank"":0,""BonusGrenades"":0,""Wound"":0,""Armor"":0,""Benched"":false,""Perks"":[],""WeaponMods"":[],""Traits"":[],""Bonds"":[],""Spec"":0,""Scars"":[],""VendettaFaction"":0,""NearDeathCount"":0}],""Fallen"":[],""BondTally"":{},""Card"":{""Objective"":4,""ModName"":""STANDARD"",""EnemyDelta"":0,""StatDelta"":0,""Reward"":0,""RewardText"":""-""},""MapSeed"":777001,""MapPos"":8,""HeatLevel"":3,""ActiveBoons"":[0,2,3],""PrepFaction"":0,""CheckpointUsed"":false,""Contract"":0,""PendingSalvageReward"":0,""StartHeatEnc"":5,""Barracks"":null}";
    const string OldOdds = "ASH:87/32/5-7<67/28/1-3 95/77/5-7<59/28/1-3 95/72/5-7<60/28/1-3 cr6 clip3; BRAM:75/58/4-7<67/28/1-1 82/78/4-7<59/28/1-1 95/68/4-7<60/28/1-1 cr1 clip5; CORA:82/48/4-7<59/28/1-2 46/53/4-7<51/28/1-2 69/73/4-7<52/28/1-2 cr5 clip2; DOV:74/28/2-4<67/28/2-4 74/48/2-4<59/28/2-4 91/38/2-4<60/28/2-4 cr7 clip4;";

    /// SAVETEST: a save from before the upgrade table loads into the same odds.
    static string OldSaveSelfTest()
    {
        File.WriteAllText(FilePath, OldSave); InvalidateExistsCache();
        var run = Load();
        if (run == null) return "oldSaveRefused";
        var boons = Combat.RunBoons;
        using var plain = new PlainForce(specialists: false);     // the string was measured before four of a line meant anything and before armor had a limit
        try
        {
            string Odds(Run r)
            {
                Combat.BeginMission(r.ActiveBoons, Faction.None, Faction.None);
                var sb = new StringBuilder();
                foreach (var u in r.Squad)
                {
                    sb.Append(u.Name).Append(':');
                    foreach (var (dx, hp, h) in new[] { (3, 10, 0), (9, 4, 0), (8, 10, 2) })
                    {
                        var g = new Grid(); g.Height[2, 5] = h; u.X = 2; u.Y = 5;
                        var d = new Unit { Team = Team.Enemy, Cls = "GRUNT", X = 2 + dx, Y = 5, Hp = hp, MaxHp = 10, Aim = 60, Weapon = Weapon.Make(WeaponKind.Rifle), Alive = true, Suppress = 20 };
                        u.ReactedThisTurn = h > 0;
                        var o = Combat.ComputeOdds(g, u, d); d.Suppress = 0; var b = Combat.ComputeOdds(g, d, u);
                        sb.Append($"{o.HitChance}/{o.CritChance}/{o.DmgMin}-{o.DmgMax}<{b.HitChance}/{b.CritChance}/{b.DmgMinEff}-{b.DmgMaxEff} ");
                    }
                    sb.Append($"cr{Combat.HardenedReduce(u, 8, true, false)} clip{u.Weapon.Clip}; ");
                }
                return sb.ToString().Trim();
            }
            if (Odds(run) != OldOdds) return "oldSaveOdds:" + Odds(run);
            Save(run);
            var again = Load();
            if (again == null || Odds(again) != OldOdds) return "oldSaveResaved";
            return null;
        }
        finally { Combat.EndRun(); Combat.RunBoons = boons; }
    }
}

public static class UpgradesSelfTest
{
    /// SIGHTLINE_UPTEST: the table is whole, the shot's lines add up to the shot, and a row can be switched off.
    public static string Run()
    {
        var fails = new List<string>();
        var boons = Combat.RunBoons; var off = Upgrades.Off.ToList();
        try
        {
            // (A) every old enum member has its row and every row does something or says where it does
            void Rows<T>(UpKind kind, Func<T, UpId> id, T skip, bool hasSkip) where T : struct, Enum
            {
                foreach (var v in Enum.GetValues<T>())
                    if (!(hasSkip && v.Equals(skip)) && Upgrades.Of(id(v))?.Kind != kind) fails.Add($"A:no row for {typeof(T).Name}.{v}");
            }
            Rows<Perk>(UpKind.Talent, UpIds.Of, default, false); Rows<Boon>(UpKind.Doctrine, UpIds.Of, default, false);
            Rows<WeaponMod>(UpKind.Mod, UpIds.Of, default, false); Rows<Spec>(UpKind.Spec, UpIds.Of, Spec.None, true);
            if (Upgrades.All.Select(u => u.Id).Distinct().Count() != Upgrades.All.Length) fails.Add("A:an id is used twice");
            foreach (var u in Upgrades.All)
            {
                if (!Enum.IsDefined(u.Id)) fails.Add($"A:{(int)u.Id} is not in UpId");
                if (string.IsNullOrEmpty(u.Name) || string.IsNullOrEmpty(u.Text)) fails.Add($"A:{u.Id} has no words");
                if (!u.Retired && u.Mods == null && u.On == null && u.Rule == null) fails.Add($"A:{u.Id} does nothing");
                if ((u.On == null) != (u.Hook == Hook.None)) fails.Add($"A:{u.Id} has half a hook");
                if (Upgrades.All.Any(o => o != u && o.Kind == u.Kind && o.Code == u.Code)) fails.Add($"A:{u.Id} shares its code within its kind");
            }

            // (B) whatever the build and the board, the lines are the odds
            var r = new Random(4711); int n = 0, seen = 0;
            for (int i = 0; i < 6000; i++)
            {
                var g = new Grid();
                for (int k = 0; k < 40; k++) g.Tiles[r.Next(g.W), r.Next(g.H)] = r.Next(2) == 0 ? TileType.LowCover : TileType.HighCover;
                for (int k = 0; k < 20; k++) g.Height[r.Next(g.W), r.Next(g.H)] = r.Next(3);
                Unit Mk(Team t)
                {
                    var u = new Unit { Team = t, Cls = "ASSAULT", Aim = 30 + r.Next(50), MaxHp = 10, Hp = 1 + r.Next(10), X = r.Next(g.W), Y = r.Next(g.H), Weapon = Weapon.Make((WeaponKind)r.Next(5)), Alive = true,
                        Hunkered = r.Next(4) == 0, Steady = r.Next(5) == 0, Suppress = r.Next(4) == 0 ? 20 : 0, Pinned = r.Next(4) == 0 ? 1 : 0, Wound = r.Next(3) == 0 ? 1 : 0, Marked = r.Next(3) == 0,
                        MovedThisTurn = r.Next(2) == 0, FiredThisTurn = r.Next(2) == 0, ReactedThisTurn = r.Next(3) == 0, FiredFromConcealment = r.Next(5) == 0, BondAura = r.Next(4) == 0, ConsecutiveMisses = r.Next(4) };
                    foreach (var row in Upgrades.All) if (row.Kind is UpKind.Talent or UpKind.Mod && r.Next(4) == 0) u.Ups.Add(row.Id);
                    u.Spec = (Spec)r.Next(11);
                    foreach (var s in Enum.GetValues<Scar>()) if (r.Next(4) == 0) u.Scars.Add(s);
                    foreach (var s in Enum.GetValues<Trait>()) if (r.Next(4) == 0) u.Traits.Add(s);
                    u.RefreshWeaponMods(); return u;
                }
                var a = Mk(r.Next(3) == 0 ? Team.Enemy : Team.Player); var d = Mk(a.Team == Team.Player ? Team.Enemy : Team.Player);
                if (a.X == d.X && a.Y == d.Y) continue;
                Combat.RunBoons = new HashSet<Boon>(Enum.GetValues<Boon>().Where(_ => r.Next(3) == 0));
                Combat.MissionFaction = (Faction)r.Next(4); Combat.PressureAim = r.Next(3) == 0 ? 6 : 0;
                var lines = new List<ShotLine>(); var o = Combat.ComputeOdds(g, a, d, lines);
                int hit = Util.Clamp(lines.Sum(l => l.Aim), 3, 95), crit = Util.Clamp(lines.Sum(l => l.Crit), 0, 100);
                if (hit != o.HitChance || crit != o.CritChance) { fails.Add($"B:lines {hit}/{crit}, odds {o.HitChance}/{o.CritChance}"); break; }
                if (!o.Equals(Combat.ComputeOdds(g, a, d))) { fails.Add("B:asking for the lines changed the odds"); break; }
                n++; seen += lines.Count;
            }
            if (n < 5000 || seen < n * 4) fails.Add($"B:only {n} shots, {seen} lines");

            // (C) SIGHTLINE_UPOFF: the row stays owned and stops working; a shared code is refused
            Upgrades.ClearOff();
            var u1 = new Unit { Team = Team.Player, Aim = 60, Weapon = Weapon.Make(WeaponKind.Rifle), X = 2, Y = 5 }; u1.Perks.Add(Perk.CloseQuarters);
            var e1 = new Unit { Team = Team.Enemy, X = 4, Y = 5, Hp = 5, MaxHp = 5, Weapon = Weapon.Make(WeaponKind.Rifle) };
            Combat.EndRun(); int with = Combat.ComputeOdds(new Grid(), u1, e1).HitChance;
            if (Upgrades.SetOff("cqb") != null) fails.Add("C:CQB was refused");
            int without = Combat.ComputeOdds(new Grid(), u1, e1).HitChance;
            if (with - without != Unit.PerkAim) fails.Add($"C:off moved the shot by {with - without}");
            if (u1.HasPerk(Perk.CloseQuarters) || !u1.Perks.Contains(Perk.CloseQuarters)) fails.Add("C:off must leave the perk owned");
            // SIGHTLINE_UPIDLE: does nothing, and still counts for its line
            Upgrades.ClearOff(); var line = Specialist.Of(u1, Array.Empty<UpId>());
            if (Upgrades.SetIdle("cqb") != null || Combat.ComputeOdds(new Grid(), u1, e1).HitChance != without || line.Count != 1 || Specialist.Of(u1, Array.Empty<UpId>()) != line) fails.Add("C:an idle row works, or left its line");
            if (Upgrades.SetOff("MRK") == null || Upgrades.SetOff("NOPE") == null) fails.Add("C:a shared or unknown code was accepted");
            if (Upgrades.SetOff("doctrine:MRK") != null || Upgrades.Works(UpId.Marksmen) || !Upgrades.Works(UpId.Marksman)) fails.Add("C:KIND:CODE picked the wrong row");
        }
        finally { Combat.EndRun(); Combat.RunBoons = boons; Upgrades.ClearOff(); Upgrades.SetOff(string.Join(",", off)); }
        return fails.Count == 0 ? "UPTEST: PASS" : "UPTEST: FAIL " + string.Join(" | ", fails.Distinct().Take(12));
    }
}
