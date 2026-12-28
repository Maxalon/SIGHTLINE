using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_BOSSTEST: what a boss is made of (src/Bosses.cs) and that a soldier who went down comes home wounded (src/Wounds.cs).
    /// Red with any of SIGHTLINE_BOSSNERVE=0, SIGHTLINE_BOSSFLOOR=0 and SIGHTLINE_DOWNSTAYS=0.
    public static string BossSelfTest()
    {
        var fails = new List<string>();
        void Is(bool ok, string what) { if (!ok) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, vis0 = Vision.Enabled; int down0 = Combat.ArmorCap;
        Game g = null;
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
                Is(says.Contains("never breaks") && says.Contains($"at least {Bosses.Floor}"), "E:the card says '" + says + "'"); Is(g.BodyLine(Man("GRUNT", 9, 5, Team.Enemy, 6)) == null, "E:a grunt's card");
            }
            // (F) the mid-boss the map and the briefing name is the one on the board, and none is there unnamed
            {
                int named = 0;
                for (int seed = 0; seed < 4; seed++)
                {
                    Util.Reseed(700 + seed); var gm = new Game { NoPersist = true }; gm._run = new Run(); gm._run.Start();
                    foreach (var n in gm._run.Map.Where(n => n.Kind is not (NodeKind.Event or NodeKind.Boss)).ToList())
                    {
                        string says = Bosses.MidLine(gm._run, n); gm._run.MapPos = n.Id; gm._run.CurrentCard = n.Card; gm._run.Mission = n.Mission; gm.SetupMission(n.Mission);
                        var on = gm.Enemies.FirstOrDefault(e => Bosses.Is(e) && !e.IsBoss); if (on != null) named++;
                        Is((on == null) == (says == null) && (on == null || says.Contains(on.Name) && Bosses.MidLine(gm.Enemies).Contains(on.Name)), $"F:mission {n.Mission} {n.Kind} says '{says}', on the board {on?.Name ?? "none"}");
                    }
                }
                Is(named > 3, "F:vacuous");
            }
        }
        catch (Exception e) { fails.Add(e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault()); }
        finally { BoardCurve = curve0; Vision.Enabled = vis0; Combat.ArmorCap = down0; Combat.PrepFaction = Combat.MissionFaction = Faction.None; Cfg.SetBoard(w0, h0, t0); }
        return fails.Count == 0 ? "BOSSTEST: PASS (a boss stays when its pod breaks, armor has a floor against its gun and frags and the shown damage is the rolled one; whoever went down comes home wounded however they were stood up; the map and the briefing name the mid-boss that is there)"
            : "BOSSTEST: FAIL " + string.Join(" | ", fails.Take(8));
    }
}
