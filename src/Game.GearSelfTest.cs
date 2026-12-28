using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Sightline;

public static partial class SaveGame
{
    // Written by 13d8dbab, the build before gear slots: one soldier with three mods, two frag
    // caches and two platings, in the barracks after mission 4. Never regenerate.
    const string PreGearSave = @"{""SchemaVersion"":2,""RunLength"":10,""Mission"":4,""Intel"":31,""Squad"":[{""Name"":""VEGA"",""Cls"":""ASSAULT"",""CustomTag"":null,""Nickname"":null,""Hp"":12,""MaxHp"":14,""Aim"":70,""Mobility"":7,""Weapon"":0,""Kills"":0,""Rank"":5,""BonusGrenades"":2,""Wound"":0,""Armor"":2,""Benched"":false,""Perks"":[],""WeaponMods"":[],""Ups"":[200,201,204],""Traits"":[],""Bonds"":[],""Spec"":0,""Scars"":[],""VendettaFaction"":0,""NearDeathCount"":0,""Xp"":120,""XpLast"":null},{""Name"":""KRESS"",""Cls"":""RANGER"",""CustomTag"":null,""Nickname"":null,""Hp"":7,""MaxHp"":7,""Aim"":70,""Mobility"":8,""Weapon"":1,""Kills"":0,""Rank"":0,""BonusGrenades"":0,""Wound"":0,""Armor"":0,""Benched"":false,""Perks"":[],""WeaponMods"":[],""Ups"":[202,203],""Traits"":[],""Bonds"":[],""Spec"":0,""Scars"":[],""VendettaFaction"":0,""NearDeathCount"":0,""Xp"":0,""XpLast"":null},{""Name"":""NOX"",""Cls"":""SHARPSHOOTER"",""CustomTag"":null,""Nickname"":null,""Hp"":6,""MaxHp"":6,""Aim"":72,""Mobility"":6,""Weapon"":2,""Kills"":0,""Rank"":0,""BonusGrenades"":0,""Wound"":0,""Armor"":0,""Benched"":false,""Perks"":[],""WeaponMods"":[],""Ups"":[],""Traits"":[],""Bonds"":[],""Spec"":0,""Scars"":[],""VendettaFaction"":0,""NearDeathCount"":0,""Xp"":0,""XpLast"":null},{""Name"":""BISHOP"",""Cls"":""GUNNER"",""CustomTag"":null,""Nickname"":null,""Hp"":10,""MaxHp"":10,""Aim"":62,""Mobility"":6,""Weapon"":3,""Kills"":0,""Rank"":0,""BonusGrenades"":0,""Wound"":0,""Armor"":0,""Benched"":false,""Perks"":[],""WeaponMods"":[],""Ups"":[],""Traits"":[],""Bonds"":[],""Spec"":0,""Scars"":[],""VendettaFaction"":0,""NearDeathCount"":0,""Xp"":0,""XpLast"":null}],""Fallen"":[],""BondTally"":{},""Card"":{""Objective"":0,""ModName"":""STANDARD"",""EnemyDelta"":0,""StatDelta"":0,""Reward"":0,""RewardText"":""-""},""MapSeed"":2046535729,""MapPos"":0,""HeatLevel"":0,""ActiveBoons"":[],""Doctrines"":[],""PrepFaction"":0,""CheckpointUsed"":false,""Contract"":0,""PendingSalvageReward"":0,""StartHeatEnc"":2,""Barracks"":{""Report"":[""old report line""],""Perks"":[],""Specs"":[],""Boons"":[1,15,7]}}";
    static Run ReadRun(string json) => FromDto(JsonSerializer.Deserialize(json, SaveJson.Default.RunDto));
    /// Through the file format and back, without the file.
    internal static Run Recode(Run r) => ReadRun(JsonSerializer.Serialize(ToDto(r), SaveJson.Default.RunDto));
    internal static Run PreGearRun() => ReadRun(PreGearSave);
}

public partial class Game
{
    /// SIGHTLINE_GEARTEST — slots, recipients, the stores, loss and the save. Red with SIGHTLINE_GEARSLOTS=0.
    public static string GearSelfTest()
    {
        var fails = new List<string>();
        void Is(bool ok, string what) { if (!ok) fails.Add(what); }
        var boons = Combat.RunBoons;
        Game Shop(int intel = 60)
        {
            Util.Reseed(11);
            var g = new Game { NoPersist = true };
            g._run = new Run(); g._run.Start(); g._run.Mission = 3; g._run.Intel = intel; g.Phase = Phase.Barracks; g._shopDone = false;
            g.RefreshShopOffer();
            return g;
        }
        static List<UpId> Everything(Run r) => r.Squad.SelectMany(Gear.WornBy).Concat(r.Stores).OrderBy(i => i).ToList();
        int Row(UpId id) => Enumerable.Range(0, ShopRows).First(i => GearOf(i) == id);
        string Look(Run r) => string.Join("|", r.Squad.Select(u => $"{u.Name} {u.Hp}/{u.MaxHp} a{u.Armor} g{u.BonusGrenades} {string.Join(",", u.Ups)} {u.UtilGear[0]},{u.UtilGear[1]}")) + $"|{r.Intel}|{string.Join(",", r.Stores)}";
        try
        {
            Combat.RunBoons = new HashSet<Boon>();
            // (A) what a soldier has, by rank
            {
                var u = new Unit { Team = Team.Player, Cls = "RANGER", Alive = true, Name = "R", MaxHp = 8, Hp = 8, Weapon = Weapon.Make(WeaponKind.Rifle) };
                Is(u.UtilityIn(0) == ItemKind.Frag && u.UtilityIn(1) == ItemKind.None, "A:a rookie's pockets");
                Is(!Gear.Takes(u, GearSlot.UtilB, UpId.Flash) && Gear.Takes(u, GearSlot.UtilA, UpId.Smoke) && !Gear.Takes(u, GearSlot.UtilA, UpId.Frag), "A:rookie takes");
                u.Rank = 2; Is(u.UtilityIn(1) == ItemKind.Smoke, "A:rank 2 issue");
                Is(!Gear.Takes(u, GearSlot.UtilB, UpId.Smoke) && Gear.Takes(u, GearSlot.UtilB, UpId.Frag), "A:rank 2 takes");
                Gear.Put(u, GearSlot.ModA, UpId.Scope);
                Is(!Gear.Takes(u, GearSlot.ModB, UpId.Bipod) && !Gear.Takes(u, GearSlot.ModA, UpId.Scope), "A:second mod before rank 4");
                u.Rank = 4; Is(Gear.Takes(u, GearSlot.ModB, UpId.Bipod) && !Gear.Takes(u, GearSlot.ModB, UpId.Scope), "A:second mod at rank 4");
            }
            // (A2) what was bought leaves its place empty; the others stay where they were
            {
                var g = Shop(200); var before = g.ShopSlots(); int k = before.FindIndex(i => GearOf(i) != UpId.None && i != before[^1]);
                if (k >= 0) { var id = GearOf(before[k]); var (who, slot) = g._run.Squad.SelectMany(q => Enum.GetValues<GearSlot>().Select(s => (q, s))).First(p => Gear.Takes(p.q, p.s, id)); g.BuyFor(before[k], who, slot); }
                var after = g.ShopSlots(); Is(k >= 0 && after.Count == before.Count && after[k] == Bought && !after.Where((v, i) => i != k && v != before[i]).Any(), $"A2:{string.Join(",", before)} became {string.Join(",", after)}");
                g.RefreshShopOffer(); Is(!g.ShopSlots().Contains(Bought), "A2:a new slate has holes");
            }
            // (B) a purchase goes to the soldier it was bought for, once, and what it replaces is kept
            {
                var g = Shop(); var u = g._run.Squad[2];
                g._shopOfferCache.Add(Row(UpId.Scope)); g._shopOfferCache.Add(Row(UpId.Bipod));
                g.StartPurchase(Row(UpId.Scope));
                Is(g.ArmoryMode && g.Hand?.Id == UpId.Scope && g._run.Intel == 60, "B:buying does not ask who");
                g.PutDown(u, GearSlot.ModA);
                Is(u.HasMod(WeaponMod.Scope) && g._run.Intel == 46 && g._run.Squad.Count(q => q.HasMod(WeaponMod.Scope)) == 1 && !g.ArmoryMode, "B:the scope is not where it was put");
                g.BuyFor(Row(UpId.Bipod), u, GearSlot.ModA);
                Is(u.HasMod(WeaponMod.Bipod) && !u.HasMod(WeaponMod.Scope) && g._run.Stores.SequenceEqual(new[] { UpId.Scope }), "B:the replaced mod");
                g._run.Intel = 3; g._shopOfferCache.Add(Row(UpId.Plating));
                Is(!g.BuyFor(Row(UpId.Plating), u, GearSlot.Rig) && g._run.Intel == 3 && Gear.At(u, GearSlot.Rig) == UpId.None, "B:bought without the intel");
                // treatment and training go to somebody too
                g._run.Intel = 40; var hurt = g._run.Squad[1]; hurt.Hp = 1; g._run.Squad[3].Hp = 2;
                g.BuyFor(0, g._run.Squad[3]); Is(g._run.Squad[3].Hp == g._run.Squad[3].MaxHp && hurt.Hp == 1, "B:the medkit chose for itself");
                g.BuyFor(2, hurt); Is(g._run.PendingPerks.Any(o => o.Unit == hurt), "B:training chose for itself");
            }
            // (C) any amount of moving about makes, loses and heals nothing
            {
                var g = Shop(); var r = new Random(5); var run = g._run; int moved = 0;
                foreach (var u in run.Squad) u.Rank = r.Next(6);
                run.Squad[0].Hp = 2;
                foreach (var id in new[] { UpId.Scope, UpId.Scope, UpId.Bipod, UpId.HollowPoint, UpId.StimRig, UpId.StimRig, UpId.Plating, UpId.UtilityRig, UpId.Frag, UpId.Smoke, UpId.Smoke, UpId.Flash }) run.Stores.Add(id);
                var had = Everything(run); var hp = run.Squad.Select(u => u.Hp).ToArray();
                for (int i = 0; i < 4000 && fails.Count == 0; i++)
                {
                    var u = run.Squad[r.Next(run.Squad.Count)]; var s = Gear.All[r.Next(5)];
                    if (g.Hand == null) { if (r.Next(2) == 0 && run.Stores.Count > 0) g.TakeFromStores(r.Next(run.Stores.Count)); else g.PickUp(u, s); }
                    else if (r.Next(6) == 0) g.PutInStores();
                    else if (g.PutDown(u, s)) moved++;
                    else if (r.Next(8) == 0) g.LoadoutBack();
                    Is(Everything(run).SequenceEqual(had), $"C:step {i} changed what there is");
                    foreach (var (q, k) in run.Squad.Select((q, k) => (q, k)))
                    {
                        Is(q.Hp - Upgrades.Sum(q, Stat.MaxHp) == hp[k] && q.Hp <= q.MaxHp && q.Hp > 0, $"C:step {i} moved HP");
                        Is(q.Ups.Count(x => Upgrades.Of(x).Kind == UpKind.Rig) <= 1 && q.WeaponMods.Count <= (q.Rank >= 4 ? 2 : 1) && (q.Rank >= 2 || q.UtilGear[1] == UpId.None), $"C:step {i} over the slots");
                    }
                }
                Is(moved > 300, $"C:only {moved} moves");
                var hurt = new Unit { Team = Team.Player, Alive = true, Name = "H", MaxHp = 8, Hp = 8, Weapon = Weapon.Make(WeaponKind.Rifle) };
                Gear.Put(hurt, GearSlot.Rig, UpId.StimRig); hurt.Hp = 3;
                Is(!Gear.CanTakeOff(hurt, GearSlot.Rig) && !Gear.Takes(hurt, GearSlot.Rig, UpId.Plating), "C:a stim rig came off somebody it kept alive");
            }
            // (D) the pockets on the field: [4] and [6] arm what is in them, the rig counts for both
            {
                var g = Shop(); var u = g._run.Squad[0]; u.Rank = 3; u.Cls = "GUNNER";
                Gear.Put(u, GearSlot.UtilA, UpId.Smoke); Gear.Put(u, GearSlot.UtilB, UpId.Frag); Gear.Put(u, GearSlot.Rig, UpId.UtilityRig);
                int armor = Upgrades.Sum(u, Stat.Armor); var v = g._run.Squad[1]; Gear.Put(v, GearSlot.Rig, UpId.Plating);
                Is(Upgrades.Sum(v, Stat.Armor) == armor + 1, "D:plating");
                g.SetupMission(3); u.BeginTurn(); g.Phase = Phase.PlayerTurn; g.Selected = u; g._anims.Clear();
                Is(u.Grenades == 2 && u.ChargeIn(0) == 2, $"D:charges {u.Grenades} {u.ChargeIn(0)}");
                g.DoAction("grenade"); Is(g.Armed("item") && u.Item == ItemKind.Smoke, "D:[4] is not the smoke");
                g.DoAction("item"); Is(g.Armed("grenade"), "D:[6] is not the frag");
                g.DoAction("grenade"); g.IssueItem(u.X, u.Y); Is(u.ChargeIn(0) == 1 && u.Grenades == 2, "D:the wrong pocket paid");
                Gear.Put(u, GearSlot.UtilA, UpId.None); Is(Upgrades.Grenades(u) == 4, "D:two frags and a rig");
            }
            {
                var g = Shop(); var u = g._run.Squad[0]; u.Rank = 1;        // the free issue lies in the slot: the shop does not call that free
                bool issue = Gear.Worn(u, GearSlot.UtilA) != UpId.None && Gear.At(u, GearSlot.UtilA) == UpId.None; var id = Gear.Worn(u, GearSlot.UtilA) == UpId.Smoke ? UpId.Flash : UpId.Smoke;
                Is(issue && !Gear.RoomFor(new[] { u }, id).Contains("slot free"), "D:the shop says " + Gear.RoomFor(new[] { u }, id));
            }
            // (E) gear goes with the dead, and the debrief says so; a soldier who leaves alive hands it in
            {
                var g = Shop(); g._run.CurrentCard = new MissionCard { Objective = Objective.Eliminate, ModName = "STANDARD", Reward = RewardKind.None };
                g.SetupMission(3); var u = g.Players.First(p => !p.IsVip); var keep = g.Players.Last(p => !p.IsVip);
                Gear.Put(u, GearSlot.ModA, UpId.Scope); Gear.Put(u, GearSlot.UtilA, UpId.Smoke); Gear.Put(keep, GearSlot.Rig, UpId.Plating); g._run.Stores.Add(UpId.Bipod);
                u.WasDownedThisMission = true; u.Hp = 0; g.KillUnit(u);
                g.EnterBarracks();
                Is(Everything(g._run).SequenceEqual(new[] { UpId.Bipod, UpId.Plating }), "E:left " + string.Join(",", Everything(g._run)));
                Is(g._run.Report.Take(5).Any(l => l.StartsWith("LOST WITH " + u.Name) && l.Contains("SCOPE") && l.Contains("SMOKE")), "E:the debrief is silent");
                Gear.HandIn(g._run, keep); Is(g._run.Stores.Count == 2 && Gear.WornBy(keep).Count == 0, "E:handing in");
            }
            // (F) the save: gear and stores come back; a quit in the barracks replays the visit whole; an old save keeps all it had
            {
                var g = Shop(); var run = g._run; var u = run.Squad[0]; u.Rank = 4;
                foreach (var (s, id) in new[] { (GearSlot.ModA, UpId.Scope), (GearSlot.ModB, UpId.Bipod), (GearSlot.UtilA, UpId.Flash), (GearSlot.UtilB, UpId.Frag), (GearSlot.Rig, UpId.StimRig) }) Gear.Put(u, s, id);
                run.Stores.AddRange(new[] { UpId.Smoke, UpId.Smoke }); run.AtBarracks = true;
                string at = Look(run); var saved = SaveGame.Recode(run);
                Is(Look(saved) == at, "F:reloaded as " + Look(saved));
                g._shopOfferCache.Add(Row(UpId.Plating)); g.BuyFor(Row(UpId.Plating), run.Squad[1], GearSlot.Rig);
                Is(Look(SaveGame.Recode(saved)) == at && Look(run) != at, "F:a second reload differs");
                var old = SaveGame.PreGearRun(); var a = old.Squad[0];
                Is(a.WeaponMods.Count == 3 && a.Armor == 2 && a.BonusGrenades == 2 && a.MaxHp == 14 && a.Hp == 12 && Upgrades.Grenades(a) == 3 && a.UtilityIn(1) == ItemKind.Flash && old.AtBarracks && old.BoonOffer.Count == 3, "F:the old save lost something");
                Is(old.Squad[1].WeaponMods.Count == 2 && Gear.Open(old.Squad[1], GearSlot.ModB), "F:a rookie's second mod");
                Is(Look(SaveGame.Recode(old)) == Look(old), "F:the old save, saved again");
            }
            // (G) every barracks sells a utility, and every row that asks for a soldier has somebody to give it to
            for (int seed = 0; seed < 40; seed++)
            {
                var g = Shop(200); g._run.MapSeed = seed * 977; g.RefreshShopOffer();
                Is(g.ShopOffer().Count(i => i >= UtilBase) == 1 && g.ShopOffer().Distinct().Count() == g.ShopOffer().Count, $"G:slate {seed}");
                foreach (int i in g.ShopOffer()) if (AsksWho(i) && g.CanBuy(i)) Is(g.Crew.Any(u => g.ShopTakes(i, u)), $"G:{g.ShopNameAt(i)} for nobody");
            }
        }
        catch (Exception e) { fails.Add(e.GetType().Name + " " + e.Message + e.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("GearSelfTest"))); }
        finally { Combat.RunBoons = boons; Combat.EndRun(); }
        return "GEARTEST: " + (fails.Count == 0 ? "PASS" : "FAIL " + string.Join(" | ", fails.Take(8)));
    }
}
