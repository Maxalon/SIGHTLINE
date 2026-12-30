using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_BOSSTEST: what a boss is made of (src/Bosses.cs) and that a soldier who went down comes home wounded (src/Wounds.cs).
    /// Red with any of SIGHTLINE_BOSSNERVE=0, SIGHTLINE_BOSSFLOOR=0, SIGHTLINE_DOWNSTAYS=0, SIGHTLINE_BOSSHOLD=0, SIGHTLINE_BOSSOPENS=0, SIGHTLINE_SHOTTELLS=0, SIGHTLINE_FLOORMARCH=0, SIGHTLINE_MIDGUARD=0, SIGHTLINE_GUARDCLOSE=0, SIGHTLINE_MIDWARDLONG=0 and SIGHTLINE_MIDWARD=0.
    public static string BossSelfTest()
    {
        var fails = new List<string>();
        void Is(bool ok, string what) { if (!ok) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, vis0 = Vision.Enabled, act0 = Storeys.Act2; int tower0 = Storeys.Tower; int down0 = Combat.ArmorCap;
        Game g = null; string stand = "";
        Unit Man(string cls, int x, int y, Team team, int hp, WeaponKind w = WeaponKind.Rifle)
        {
            var u = new Unit { Name = cls[..3] + (g.Players.Count + g.Enemies.Count), Cls = cls, Team = team, X = x, Y = y, Hp = hp, MaxHp = hp, Aim = 75, Mobility = 6, Weapon = Weapon.Make(w), PodId = team == Team.Enemy ? 1 : -1, Alert = AlertLevel.Alert };
            u.Ammo = u.Weapon.Clip; u.SyncPos(); u.BeginTurn(); (team == Team.Enemy ? g.Enemies : g.Players).Add(u); return u;
        }
        void Scene()
        {
            Vision.Enabled = false; Util.Reseed(3434);
            g = new Game { NoPersist = true }; g.StartMission(3);
            g._anims.Clear(); g.Players.Clear(); g.Enemies.Clear(); g.EvacZone.Clear(); g.Objective = Objective.Eliminate; g.Vip = null; g.TutStep = -1; g._tutPending = false; g.SquadConcealed = false; g.CachePresent = false;
            for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) { g.Grid.Tiles[x, y] = TileType.Floor; g.Grid.CoverHp[x, y] = 0; g.Grid.Height[x, y] = 0; g.Grid.Barrel[x, y] = false; g.Grid.Fire[x, y] = 0; g.Grid.Smoke[x, y] = 0; }
            g.Grid.ClearGround(); g.Grid.ClearLevels(); g.Grid.ClearEdges(); g.Phase = Phase.PlayerTurn; Combat.AllUnits = new Both(g);
        }
        void Play() { for (int i = 0; i < 4000 && g._anims.Count > 0; i++) { var a = g._anims[0]; if (!a.Started) { a.Started = true; a.OnStart(g); } if (a.Update(g, 1f / 60f) && g._anims.Count > 0 && g._anims[0] == a) g._anims.RemoveAt(0); } g._anims.Clear(); }
        try
        {
            BoardCurve = false; Cfg.SetBoard(18, 11, Cfg.HomeTile);
            // (A) the pod breaks, its boss does not, and nobody is told that the next kill would do it
            foreach (string lead in new[] { "ELITE", "GRUNT" })
            {
                Scene(); Man("ASSAULT", 3, 5, Team.Player, 9); var boss = Man(lead, 10, 5, Team.Enemy, 30, WeaponKind.Lmg); var a = Man("GRUNT", 11, 5, Team.Enemy, 6); var b = Man("GRUNT", 11, 6, Team.Enemy, 6);
                g.DebugPodOrig(1, 3); bool elite = lead == "ELITE";
                g.KillUnit(a); a.Hp = 0;
                Is(g.PodWavering(boss) == !elite && g.PodWavering(b), $"A:{lead} wavers {g.PodWavering(boss)}, its mate {g.PodWavering(b)}");
                g.KillUnit(b); b.Hp = 0;
                Is(boss.Routed > 0 == !elite, $"A:{lead} alone, broken for {boss.Routed}");
                Scene(); Man("ASSAULT", 3, 5, Team.Player, 9); boss = Man(lead, 10, 5, Team.Enemy, 30, WeaponKind.Lmg); a = Man("GRUNT", 11, 5, Team.Enemy, 6); b = Man("GRUNT", 11, 6, Team.Enemy, 6);
                g.DebugPodOrig(1, 4); g.KillUnit(a); Is(b.Routed > 0 && boss.Routed > 0 == !elite, $"A:{lead} with a mate left, {boss.Routed} and {b.Routed}");
            }
            // (B) everything a soldier can wear, against the gun and the frag of a boss and of a bruiser with the same gun; the shown numbers are the rolled ones
            foreach (string cls in new[] { "ELITE", "BRUISER" })
            {
                Scene(); var foe = Man(cls, 8, 5, Team.Enemy, 30, WeaponKind.Lmg); var s = Man("GUNNER", 5, 5, Team.Player, 40); s.Armor = 3; s.Hp = 39; foe.Aim = 200;
                Combat.PrepFaction = Combat.MissionFaction = Faction.Legion;
                int want = cls == "ELITE" ? 3 : 1, lo = 99, hi = 0; double sum = 0; var odds = Combat.ComputeOdds(g.Grid, foe, s); const int N = 6000;
                for (int i = 0; i < N; i++) { var r = Combat.Resolve(g.Grid, foe, s); int took = r.Hit ? r.Damage : 0; sum += took; if (r.Hit && !r.Crit) { lo = Math.Min(lo, took); hi = Math.Max(hi, took); } }
                Is(lo == want && odds.DmgMinEff == want && odds.GrazeFloor == want && odds.DmgMaxEff == hi, $"B:{cls} rolls {lo}-{hi}, shows {odds.DmgMinEff}-{odds.DmgMaxEff} and {odds.GrazeFloor} on a graze");
                float exp = Combat.ExpectedDamage(s, odds); Is(Math.Abs(exp - sum / N) < 0.12, $"B:{cls} expects {exp:0.00}, rolls {sum / N:0.00}");
                foe.Weapon.DmgMin = 2; foe.Weapon.DmgMax = 3; foe.Aim = 80; s.Armor = 0; odds = Combat.ComputeOdds(g.Grid, foe, s); int gz = 99; lo = 99; sum = 0;      // a trimmed gun: the roll itself is under the floor
                for (int i = 0; i < N; i++) { var r = Combat.Resolve(g.Grid, foe, s); if (r.Hit) { sum += r.Damage; if (r.Graze) gz = Math.Min(gz, r.Damage); else lo = Math.Min(lo, r.Damage); } }
                int low = cls == "ELITE" ? 3 : odds.DmgMinEff, brush = cls == "ELITE" ? 2 : low; exp = Combat.ExpectedDamage(s, odds);
                Is(lo == low && gz == brush && odds.DmgMinEff == low && odds.GrazeFloor == brush && Math.Abs(exp - sum / N) < 0.12, $"B:{cls} with a low gun hits for {lo}, grazes for {gz}, shows {odds.DmgMinEff} and {odds.GrazeFloor}, expects {exp:0.00} of {sum / N:0.00}");
                foe.Weapon = Weapon.Make(WeaponKind.Lmg); foe.Aim = 200; s.Armor = 3;
                s.Hunkered = true; Is(Combat.ComputeOdds(g.Grid, foe, s).DmgMinEff == want, $"B:{cls} on a hunkered soldier");
                s.Hunkered = false; int least = 99; for (int i = 0; i < 12; i++) { s.Hp = 39; g.Enqueue(new GrenadeAnim(foe, 5, 5), Team.Enemy); Play(); least = Math.Min(least, 39 - s.Hp); }
                Is(least == want, $"B:{cls} frag does {least} at least");
                Combat.PrepFaction = Combat.MissionFaction = Faction.None;
                s.Hp = s.MaxHp = 3; for (int i = 0; i < 60; i++) Is(Combat.Resolve(g.Grid, foe, s).Damage < 3, $"B:{cls} drops a soldier from full HP in one shot");
            }
            // (C) stood up by PATCH, by a FIELD SURGEON, by MASS TRIAGE, or never down; all of them patched to full before the mission ends
            foreach (var (how, wound) in new[] { ("patch", 3), ("surgeon", 1), ("triage", 3), ("fit", 0), ("before", 3) })
            {
                Scene(); var doc = Man("CORPSMAN", 5, 5, Team.Player, 9); var hurt = Man("RANGER", 6, 5, Team.Player, 9); doc.Rank = 7; doc.ActionsLeft = 2; g.Selected = doc;
                if (how == "surgeon") doc.Spec = Spec.FieldSurgeon;
                if (how == "triage") doc.Ups.Add(UpId.MassTriage);
                if (how == "before") { doc.Spec = Spec.FieldSurgeon; hurt.Wound = 1; hurt.Hp = 4; g.RecomputeMoveCost(); g.DoAbility(); Play(); doc.Spec = Spec.None; doc.AbilityCd = 0; doc.ActionsLeft = 2; g.Selected = doc; }   // a surgeon saw to the old wound, then the soldier went down
                if (how != "fit") g.EnterDowned(hurt);
                g.RecomputeMoveCost(); if (how == "triage") g.IssueTriage(doc); else if (how != "fit") g.DoAbility(); Play();
                Is(!hurt.Downed && hurt.Hp > 0, $"C:{how} did not stand them up");
                if (how == "surgeon") { hurt.Hp--; doc.AbilityCd = 0; doc.ActionsLeft = 2; g.Selected = doc; g.DoAbility(); Play(); }      // a second patch takes nothing more
                hurt.Hp = hurt.MaxHp; g._run.Squad = g.Players.ToList(); g._run.DebriefSurvivors();
                Is(hurt.Wound == wound, $"C:{how} comes home with a wound of {hurt.Wound}, not {wound}");
                Is(wound == 0 || g._run.Report.Any(l => l.StartsWith(hurt.Name) && l.Contains("went down")), $"C:{how}, and the debrief does not say why");
            }
            // (D) a wound brought along: the surgeon's patch is a mission of rest, once a mission
            {
                Scene(); var doc = Man("CORPSMAN", 5, 5, Team.Player, 9); var hurt = Man("RANGER", 6, 5, Team.Player, 9); doc.Rank = 7; doc.Spec = Spec.FieldSurgeon; hurt.Wound = 3;
                for (int i = 0; i < 2; i++) { hurt.Hp = 2; doc.AbilityCd = 0; doc.ActionsLeft = 2; g.Selected = doc; g.DoAbility(); Play(); }
                Is(hurt.Wound == 1 && hurt.Hp > 2, $"D:a wound of 3 is {hurt.Wound} after two patches");
            }
            // (E) the card says it
            {
                Scene(); var boss = Man("ELITE", 8, 5, Team.Enemy, 30, WeaponKind.Lmg); string says = g.BodyLine(boss) ?? "";
                Is(says.Contains("Never flees") && says.Contains($"below {Bosses.Floor}"), "E:the card says '" + says + "'"); Is(g.BodyLine(Man("GRUNT", 9, 5, Team.Enemy, 6)) == null, "E:a grunt's card");
            }
            // (F) the mid-boss the map and the briefing name is the one on the board, and none is there unnamed
            {
                int named = 0, stood = 0;
                for (int seed = 0; seed < 4; seed++)
                {
                    BoardCurve = seed % 2 == 1; Cfg.SetBoard(18, 11, Cfg.HomeTile); Util.Reseed(700 + seed); var gm = new Game { NoPersist = true }; gm._run = new Run(); gm._run.Start();
                    foreach (var n in gm._run.Map.Where(n => n.Kind is not (NodeKind.Event or NodeKind.Boss)).ToList())
                    {
                        string says = Bosses.MidLine(gm._run, n); gm._run.MapPos = n.Id; gm._run.CurrentCard = n.Card; gm._run.Mission = n.Mission; gm.SetupMission(n.Mission);
                        var on = gm.Enemies.FirstOrDefault(e => Bosses.Is(e) && !e.IsBoss); if (on != null) named++;
                        Is((on == null) == (says == null) && (on == null || says.Contains(on.Name) && Bosses.MidLine(gm.Enemies).Contains(on.Name)), $"F:mission {n.Mission} {n.Kind} says '{says}', on the board {on?.Name ?? "none"}");
                        if (on != null) { Is(on.Stands == says.Contains("a ward covers it"), $"F:mission {n.Mission} says '{says}', and on the board it {(on.Stands ? "makes a stand" : "makes none")}"); if (on.Stands) stood++; }
                    }
                }
                Is(named > 3 && stood > 1, "F:vacuous");
            }
            // (F) a mid-boss that has not fired yet holds at half, rages there and shoots back; the finale's boss and everybody else do not
            {
                Unit boss = null, man = null;
                void Duel(string cls = "ELITE", int hp = 31) { Scene(); man = Man("GUNNER", 5, 5, Team.Player, 9); boss = Man(cls, 8, 5, Team.Enemy, 31, WeaponKind.Lmg); boss.Hp = hp; boss.Aim = 200; boss.Ammo = 1; }
                void Hit(int dmg) { g.Enqueue(new ShotAnim(man, boss, new ShotResult { Hit = true, Damage = dmg }), Team.Player); Play(); }
                Duel(); Hit(28); Is(boss.Hp == 15 && boss.Enraged && boss.Aim == 215, $"F:28 of 31 leaves {boss.Hp}, enraged {boss.Enraged}, aim {boss.Aim}");
                Is(man.Hp < 9 && boss.Ammo == 0, $"F:it does not shoot back, {man.Hp} HP, {boss.Ammo} rounds"); man.Hp = 9;
                Hit(9); Is(boss.Hp == 6 && man.Hp == 9 && boss.Aim == 215, $"F:the second hit leaves {boss.Hp}, the soldier has {man.Hp}"); Hit(9); Is(!boss.Alive, "F:it holds for ever");
                Duel(); Hit(15); Is(boss.Hp == 16 && !boss.Enraged && man.Hp == 9, $"F:above half it answers already, {boss.Hp}"); Hit(1); Is(boss.Hp == 15 && boss.Enraged && man.Hp < 9, "F:a hit to exactly half is no trigger");
                Duel(); g.EnvDamage(boss, 99, "FALL", Pal.Foe); Play(); Is(boss.Hp == 15 && man.Hp < 9, $"F:a blow without a shooter leaves {boss.Hp}, the soldier in sight has {man.Hp}");
                Duel(); boss.HasFired = true; Hit(28); Is(boss.Hp == 3 && man.Hp == 9, $"F:it has fired, and holds at {boss.Hp}");
                Duel(); g.Enqueue(new ShotAnim(boss, man, new ShotResult()), Team.Enemy); Play(); Is(boss.HasFired && !Bosses.Holds(boss), "F:its own shot does not end the hold");
                Duel(); boss.Pinned = 1; Hit(28); Is(boss.Hp == 15 && man.Hp == 9, $"F:pinned, {boss.Hp} and {man.Hp}");
                Duel(); g.Phase = Phase.EnemyTurn; Hit(28); Is(boss.Hp == 15 && man.Hp == 9, $"F:in its own turn, {boss.Hp} and {man.Hp}");
                Duel("BRUISER"); Hit(28); Is(boss.Hp == 3 && man.Hp == 9, $"F:a bruiser holds at {boss.Hp}");
                Duel(); boss.IsBoss = true; Hit(28); Is(boss.Hp == 3 && man.Hp == 9 && !g.BodyLine(boss).Contains("shoots back"), $"F:the boss of the finale holds at {boss.Hp}");
                // it answers as what it is: a strike on whoever did it, which they get their whole next turn to leave; a shield turned to them
                Duel(); boss.HasSiege = true; boss.Aim = 0; Hit(28); Is(boss.ChargeTurns == 2 && (boss.ChargeX, boss.ChargeY) == (5, 5) && g.InSiegeZone(5, 5), $"F:a WARDEN that holds aims {boss.ChargeTurns} at {boss.ChargeX},{boss.ChargeY}"); Is(g.BodyLine(boss).Contains("as your next turn ends"), "F:the card does not say when it lands");
                man.Hp = 9; g.TickSiegeStrikes(); Play(); Is(man.Hp == 9 && boss.ChargeTurns == 1, "F:its strike lands before they had a turn"); Is(g.BodyLine(boss).Contains("as this turn ends"), "F:the card does not say that it lands now"); g.TickSiegeStrikes(); Play(); Is(man.Hp < 9 && boss.ChargeTurns == 0, "F:its strike never lands");
                Duel(); boss.HasSiege = true; boss.Pinned = 1; Hit(28); Is(boss.ChargeTurns == 0, "F:it calls a strike while pinned");
                Duel(); boss.HasShieldArc = true; boss.ShieldDx = 1; boss.ShieldDy = 0; Hit(28); Is(boss.ShieldDx == -1, "F:a BULWARK that holds keeps its back to them");
                Duel(); boss.HasSiege = true; Is(g.BodyLine(boss).Contains("calls a strike") && Bosses.Opening(boss), "F:the WARDEN's card, or its opening"); boss.ChargeX = 4; Is(!Bosses.Opening(boss), "F:every strike of it is an opening"); boss.ChargeX = 0; boss.IsBoss = true; Is(!Bosses.Opening(boss), "F:the finale's boss opens so too");
                Duel(); int heat = g._run.HeatLevel; g._run.HeatLevel = Heat.Recruit; boss.HasSiege = true; Is(!g.BodyLine(boss).Contains("strike"), "F:the card promises a strike on RECRUIT"); Hit(28); Is(boss.ChargeTurns == 0 && !g.BossOpens, "F:it calls a strike on RECRUIT"); g._run.HeatLevel = heat;
                // what is shown is what it takes: the damage row, the frag's word, CERTAIN SHOT's
                foreach (int hp in new[] { 31, 22, 18, 16 })
                {
                    Duel("ELITE", hp); boss.Aim = 0; man.Aim = 200; var odds = Combat.ComputeOdds(g.Grid, man, boss); string row = Bosses.HoldText(boss, odds); int lo = 99, hi = 0, crit = 0;
                    for (int i = 0; i < 300; i++) { boss.Hp = hp; boss.Enraged = false; var r = Combat.Resolve(g.Grid, man, boss); if (!r.Hit) continue; int took = Bosses.Takes(boss, r.Damage); if (r.Crit) crit = Math.Max(crit, took); else { lo = Math.Min(lo, took); hi = Math.Max(hi, took); } }
                    string want = Math.Max(hi, crit) < hp - 15 ? null : (lo == hi ? $"{lo}" : $"{lo}-{hi}") + ", holds at 15";
                    Is(row == want || want == null && row != null && row.StartsWith($"{lo}-{hi},"), $"F:at {hp} HP the row says '{row}', the shots '{want}'");
                }
                Duel("ELITE", 18); Is(FragWord(boss) == "3 OF 18 HP", $"F:the frag says '{FragWord(boss)}'");
                Duel(); string card = g.BodyLine(boss); Is(card.Contains("at 15 HP") && card.Contains("hit stops there") && card.Contains("shoots back"), $"F:the card says '{card}'"); boss.Enraged = true; Is(!g.BodyLine(boss).Contains("shoots back"), "F:the card promises a second hold");
            }
            // (G) towers: shot by a long gun from another floor and from farther than its own gun reaches, a boss shoots, or comes nearer on foot; it does not
            //     look around its own room and it does not dig in behind the first wall
            {
                BoardCurve = true; Storeys.Act2 = true; int turns = 0, lost = 0, fires = 0, towers = 0; string first = "";
                for (int floors = 4; floors <= 6; floors++) for (int seed = 0; seed < 14; seed++)
                {
                    Storeys.Tower = floors; g = StageBoard(seed * 100 + 9 + floors * 5000, 7 + seed % 3, seed % 2 == 0 ? Objective.Hack : Objective.Sabotage); var gr = g.Grid;
                    if (g.MainSite is not { Tower: true } house || g.Enemies.Find(e => gr.FloorAt(e.X) > 0 && !Ai.HoldsDistance(e)) is not { } b) continue;
                    var man = g.Players.First(p => !p.IsVip); g.Players.RemoveAll(p => p != man && !p.IsVip); foreach (var e in g.Enemies) if (e != b) { e.Alive = false; e.Hp = 0; }
                    b.Cls = "ELITE"; b.Weapon = Weapon.Make(WeaponKind.Lmg); b.Ammo = b.Weapon.Clip; b.Hp = b.MaxHp = 400; b.Mobility = 6; b.Grenades = 0; b.HasSiege = b.RagesTwice = false; b.Alert = AlertLevel.Alert;
                    man.Weapon = Weapon.Make(WeaponKind.Sniper); man.Ammo = 99; man.Hp = man.MaxHp = 400; g.SquadConcealed = false; Combat.AllUnits = new Both(g);
                    var spots = (from t in house.Floors.ElementAt(seed % (floors - 1) + 1).Tiles where gr.IsFloor(t.x, t.y) from x in Enumerable.Range(0, gr.W) from y in Enumerable.Range(0, gr.H)
                                 where Util.TileDist(x, y, t.x, t.y) is > 13 and <= 20 && gr.IsFloor(x, y) && gr.CanSee(x, y, t.x, t.y) select (x, y, t)).ToList();
                    if (spots.Count == 0) continue;
                    var s = spots[seed * 7919 % spots.Count]; (b.X, b.Y) = s.t; (man.X, man.Y) = (s.x, s.y); b.SyncPos(); man.SyncPos(); towers++;
                    for (int t = 0; t < 4; t++)
                    {
                        g._turnCount++; bool open = g.CanTarget(man, b); if (t == 0) Is(open, "G:nobody shoots"); if (open) { g.EnemyHear(man, man.X, man.Y); g.ShotAt(man, b); }
                        g.EnemyThink(); b.BeginTurn(); g.PlanEnemySquad(); var plan = g.PlanEnemy(b); var way = Ai.WayTo(g, man.X, man.Y); int far = way[b.X, b.Y];
                        if (plan.Path.Count > 0) { (b.X, b.Y) = plan.Path[^1]; b.SyncPos(); b.ActionsLeft = 2 - plan.MoveActions; }
                        g.SpotOnArrival(b, plan); turns++;
                        if (plan.ShootTarget == man) fires++; else if (!plan.Declined && way[b.X, b.Y] >= far) { lost++; if (first == "") first = $"x{floors} seed{seed} t{t}: {b.X},{b.Y}, {far} half tiles of way left"; }
                    }
                }
                Is(towers >= 12 && fires >= towers, $"G:{fires} shots in {turns} turns of {towers} towers"); Is(lost == 0, $"G:{lost} of {turns} turns lead nowhere, {first}");
            }
            Storeys.Act2 = act0; Storeys.Tower = tower0; stand = MidStandTest(fails.Add);        // (H)
        }
        catch (Exception e) { fails.Add(e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault()); }
        finally { BoardCurve = curve0; Vision.Enabled = vis0; Storeys.Act2 = act0; Storeys.Tower = tower0; Combat.ArmorCap = down0; Combat.PrepFaction = Combat.MissionFaction = Faction.None; Cfg.SetBoard(w0, h0, t0); }
        return fails.Count == 0 ? $"BOSSTEST: PASS ({stand}; a boss stays when its pod breaks, armor has a floor against its gun and frags and the shown damage is the rolled one; a mid-boss holds at half until it has fired, rages and shoots back, and comes for whoever shoots it from the street; whoever went down comes home wounded however they were stood up; the map and the briefing name the mid-boss that is there)"
            : "BOSSTEST: FAIL " + string.Join(" | ", fails.Take(8));
    }
}
