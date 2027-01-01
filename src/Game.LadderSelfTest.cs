using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_LADDERTEST — a lost captive or lost ground costs the mission and not the run (red with FAILFORWARD=0),
    /// the finale's boss calls a lift and its relays burn again (red with RELIGHT=0), the heat cards say what the rungs do in
    /// each mode, the drive is chased by one (red with STEALPURSUIT=4) and the contracts do what they say
    /// (red with CONTRACTS=old).
    public static string LadderSelfTest()
    {
        var fails = new List<string>(); int pulled = 0, wards = 0, burns = 0; string wardGuard = "";
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve;
        void Is(bool ok, string s) { if (!ok) fails.Add(s); }
        try
        {
            BoardCurve = true;
            // ---- a mission lost, the run alive ----
            Game Live(int seed, int m, Objective o) { var g = StageBoard(seed, m, o); g._run.Mission = m; g.Phase = Phase.PlayerTurn; g._anims.Clear(); return g; }
            foreach (var o in new[] { Objective.Rescue, Objective.Defend })
                for (int seed = 0; seed < 4; seed++)
                {
                    int m = 3 + seed; string at = $"{o} m{m}"; var g = Live(300 + seed, m, o);
                    var men = g.Players.Where(p => !p.IsVip).ToList(); var bleeds = men[0]; var walks = men[1];
                    bleeds.Downed = true; bleeds.DownedTurns = 3; walks.Hp = Math.Max(1, walks.MaxHp - 1);
                    int intel = g._run.Intel, xp = walks.Xp;
                    if (o == Objective.Rescue) { g.CaptiveLocked = false; g.Vip.Alive = false; } else g.GroundLeft = 0;
                    g.CheckEnd();
                    if (g.Phase != Phase.Barracks) { fails.Add($"{at}: went to {g.Phase}"); continue; }
                    pulled++;
                    Is(g._run.LastFailed, $"{at}: not marked as lost");
                    Is(g._run.Mission == m && !g._run.CheckpointUsed, $"{at}: the emergency squad was spent");
                    Is(!g._run.Squad.Contains(bleeds) && g._run.Squad.Contains(walks), $"{at}: the wrong soldiers came home");
                    Is(g._run.Intel == intel && walks.Xp == xp && g._run.BoonOffer.Count == 0, $"{at}: it paid");
                    g._run.AtBarracks = true;      // EnterBarracks sets it where it writes the save, which a test never does
                    var back = SaveGame.Copy(g._run); Is(back.LastFailed && back.MissionsLost == 1 && back.LostAt.SequenceEqual(new[] { m }) && back.Report.Count > 0 && back.Report[0] == g._run.Report[0], $"{at}: the save forgot the lost mission");
                    // once a run: the next one ends it, with the emergency squad still unspent for a captive's death
                    var again = Live(300 + seed, m, o); again._run.MissionsLost = 1; again.BeginBriefing(m);
                    Is(again.BriefLines?.Any(l => l.StartsWith("LAST CHANCE")) == true, $"{at}: the briefing does not warn");
                    if (o == Objective.Rescue) { again.CaptiveLocked = false; again.Vip.Alive = false; } else { again._run.CheckpointUsed = true; again.GroundLeft = 0; }
                    again.CheckEnd(); Is(again.Phase == Phase.Lose, $"{at}: a second lost mission went to {again.Phase}");
                }
            foreach (bool last in new[] { true, false })
            {
                var g = Live(320, last ? Run.MaxMissions : 5, Objective.Rescue); g.CaptiveLocked = false; g.Vip.Alive = false;
                if (!last) { g._run.CheckpointUsed = true; foreach (var p in g.Players) if (!p.IsVip) p.Downed = true; }
                bool can = g.CanPullOut; Is(!can, last ? "the last mission can be lost and survived" : "a squad with nobody standing pulled out");
            }

            // ---- the ward that came back by itself, what RELIGHT=0 restores ----
            bool relit = Relight; Relight = false;
            for (int seed = 0; seed < 6; seed++)
            {
                var g = StageBoard(8000 + seed, Run.MaxMissions, Objective.Decapitate, 4); if (!g.RelayStage) continue;
                for (int i = 0; i < g.SabotageSites.Count; i++) g.SabotageBlown.Add(i);
                g.RelayCut(); g.WardFalls(); g._anims.Clear(); var b = g.Hvt; int last = b.Hp;
                for (int k = 1; k <= 2; k++)
                {
                    g.EnvDamage(b, 99, "BURN", Pal.Foe);
                    if (!b.Alive || !g.Warded(b) || !g.WardIsBack) { fails.Add($"ward {seed}: one blow took it past mark {k}"); break; }
                    Is(Stats.CombatLog.Exists(l => l.Text.StartsWith("The ward stopped")), $"ward {seed}: nothing says what it stopped");
                    Is(b.Hp < last && b.Hp > 0, $"ward {seed}: the blow did nothing"); last = b.Hp; wards++;
                    g.EnvDamage(b, 99, "BURN", Pal.Foe); Is(b.Hp == last, $"ward {seed}: it was hurt through the ward");
                    g.WardFalls(); Is(!g.Warded(b), $"ward {seed}: it outlived the round");
                }
                g.EnvDamage(b, 99, "BURN", Pal.Foe); Is(!b.Alive && !g.LiftOn, $"ward {seed}: it came back too often");
            }

            Relight = relit;

            // ---- the lift and the burning relay ----
            for (int seed = 0; seed < 8; seed++)
            {
                int heat = seed % 4 == 3 ? -1 : seed % 4 * 4, first = seed % 2; string at = $"lift {seed}";
                var g = StageBoard(8000 + seed, Run.MaxMissions, Objective.Decapitate, heat); if (!g.RelayStage) continue;
                var lead = g.Players.First(p => !p.IsVip); var b = g.Hvt; g.SquadConcealed = false;
                void Cut(int i) { (lead.X, lead.Y) = g.SabotageSites[i]; lead.ActionsLeft = 2; g.Selected = lead; g.DoHack(); g._anims.Clear(); }
                bool Shut(string when) { int hp = b.Hp; g.EnvDamage(b, 5, "BURN", Pal.Foe); bool shut = b.Hp == hp && g.Warded(b); Is(shut, $"{at}: it can be hurt {when}"); return shut; }
                Is(!g.LiftOn && g.NextRelay < 0, $"{at}: the lift was called before the ward fell");
                Cut(first); Cut(1 - first); g.WardFalls();
                int n = LiftRounds + (heat < 0 ? 3 : 0); Is(g.LiftLeft == n, $"{at}: heat {heat} has {g.LiftLeft} rounds, not {n}");
                for (int k = 0; k < 2; k++)
                {
                    int want = k == 0 ? first : 1 - first, mark = g.NextMark;
                    Is(g.NextRelay == want, $"{at}: relay {g.NextRelay} is announced, {want} was cut {(k == 0 ? "first" : "second")}");
                    g.EnvDamage(b, 99, "BURN", Pal.Foe); burns++;
                    Is(b.Hp == mark && g.LitRelay == want && g.LitWarning && g.RelayStage == false, $"{at}: at {b.Hp} HP relay {g.LitRelay} burns, announced were {mark} HP and {want}");
                    (lead.X, lead.Y) = g.SabotageSites[want]; lead.ActionsLeft = 2; Is(!g.CanHack(lead), $"{at}: it can be cut in the round it lights"); Shut("as the relay lights");
                    g.WardFalls(); Is(g.LiftLeft == n - 1, $"{at}: the warning round cost {n - g.LiftLeft}"); Shut("on the next turn"); n = g.LiftLeft;
                    if (k == 0) { g.WardFalls(); Is(g.LiftLeft == n - LiftBurn, $"{at}: a round under the fire cost {n - g.LiftLeft}"); Shut("while nobody cuts it"); n = g.LiftLeft; g._lift = n = Math.Max(n, 4); }
                    int cut = g.RelaysRecut; Cut(want); Is(g.RelaysRecut == cut + 1 && !g.RelayLit && !g.Warded(b), $"{at}: cutting it did not open the target");
                }
                Is(g.NextRelay < 0, $"{at}: a third relay is announced"); g.EnvDamage(b, 99, "BURN", Pal.Foe); Is(!b.Alive, $"{at}: it cannot be killed");
            }
            foreach (bool burning in new[] { false, true })
            {
                var g = StageBoard(8001, Run.MaxMissions, Objective.Decapitate, 0); g._run.CheckpointUsed = true; g.Phase = Phase.PlayerTurn; g.SquadConcealed = false;
                for (int i = 0; i < 2; i++) g.SabotageBlown.Add(i); g.RelayCut(); g.WardFalls(); if (burning) g.EnvDamage(g.Hvt, 99, "BURN", Pal.Foe);
                int turns = 0; g._anims.Clear();
                foreach (var e in g.Enemies) Vision.At(e.X, e.Y);
                while (!g.ItLeft && turns < 40)
                {
                    g.CheckEnd(); if (g.Phase == Phase.Lose) break;
                    bool told = g._call == (g.Hvt.X, g.Hvt.Y); Is(told == g.LiftLeft <= CallFrom, $"lift: with {g.LiftLeft} rounds left its place is {(told ? "" : "not ")}known");
                    turns++; g.WardFalls(); g._anims.Clear();
                }
                g.CheckEnd(); int most = burning ? 1 + (LiftRounds - 1 + LiftBurn - 1) / LiftBurn : LiftRounds;
                Is(turns == most, $"lift: {(burning ? "under the fire" : "untouched")} it takes {turns} rounds, not {most}");
                Is(g.Phase == Phase.Lose && g.LoseTitle == "IT GOT AWAY", $"lift: gone, and the run is at {g.Phase}");
            }

            wardGuard = WardGuardTest(fails.Add);

            // ---- the second try after an escape: a lost mission, not a wipe ----
            for (int k = 0; k < 6; k++)      // 0-2: an escape; 3: a wipe; 4: it gets away from a squad that is all bleeding; 5: heat 7, no second try
            {
                string at = $"retry {k}"; Util.Reseed(8100 + k);
                var g = new Game { NoPersist = true, ForcedObjective = Objective.Decapitate }; var run = g._run = new Run(); run.Start(); run.HeatLevel = k == 5 ? 7 : 0; run.Mission = Run.MaxMissions;
                while (run.Squad.Count < Run.RosterMax) run.Squad.Add(Mission.MakeRecruit(run.TakenCallsigns(), 9));
                var all = run.Squad.ToList(); all[5].Benched = true; g.SetupMission(Run.MaxMissions); g._anims.Clear();
                var hurt = all[0]; var fit = all[1]; var bled = all[2]; var dead = all[3]; int fallen = run.Fallen.Count;
                hurt.Hp = 1; hurt.Ammo = 0; hurt.Grenades = 0; hurt.Suppress = 2; hurt.AbilityCd = 3; hurt.ActionsLeft = 0; hurt.Statuses.Add(new Status { Kind = StatusKind.Burning, Turns = 2 });
                bled.Hp = 0; g.KillUnit(bled); hurt.Carrying = bled; bled.CarriedBy = hurt;
                dead.WasDownedThisMission = true; dead.Hp = 0; g.KillUnit(dead);
                Is(bled.Downed && !dead.Alive, $"{at}: the stage is wrong");
                if (k == 4) foreach (var p in g.Players.Where(p => p.Alive && !p.Downed).ToList()) { p.Carrying = null; p.Hp = 0; g.KillUnit(p); }
                if (k == 3) foreach (var p in g.Players.Where(p => p.Alive).ToList()) { p.Carrying = p.CarriedBy = null; p.WasDownedThisMission = true; p.Downed = false; p.Hp = 0; g.KillUnit(p); }
                else g._lift = 0;
                g._anims.Clear(); g.CheckEnd();
                if (k == 5) { Is(g.Phase == Phase.Lose && run.Squad.Contains(fit), $"{at}: heat 7 has a second try ({g.Phase})"); continue; }
                Is(g.Phase == Phase.PlayerTurn && run.CheckpointUsed && !g.LiftOn && g._turnCount == 1, $"{at}: no new start ({g.Phase})");
                Is(run.Deployed.Count == Run.DeployCapFor(Run.MaxMissions) && run.Squad.Count == Run.RosterMax && run.Squad.Select(u => u.Name).Distinct().Count() == run.Squad.Count, $"{at}: {run.Deployed.Count} of {run.Squad.Count} deployed");
                if (k >= 3) { Is(!run.Squad.Any(all.Contains), $"{at}: a wipe keeps {run.Squad.Count(all.Contains)} soldiers"); Is(run.Fallen.Count == fallen + 5, $"{at}: {run.Fallen.Count - fallen} fallen, not 5"); continue; }
                Is(new[] { hurt, fit, all[4], all[5] }.All(run.Squad.Contains), $"{at}: kept {string.Join(",", all.Select(u => run.Squad.Contains(u) ? 1 : 0))}");
                Is(run.Squad.Contains(all[5]) && !all[5].Benched, $"{at}: the bench does not get the try");
                Is(!run.Squad.Contains(bled) && !bled.Alive && !run.Squad.Contains(dead) && run.Fallen.Count == fallen + 2 && run.Memorial.Any(m => m.Name == bled.FullName), $"{at}: the bleeding were not left behind ({run.Fallen.Count - fallen} fallen)");
                int patched = Math.Min(hurt.MaxHp, 1 + (int)MathF.Ceiling(hurt.MaxHp * 0.55f));
                Is(hurt.Hp == patched && patched < hurt.MaxHp && hurt.Wound == 2, $"{at}: one HP became {hurt.Hp} of {hurt.MaxHp}, wound {hurt.Wound}");
                foreach (var u in g.Players)
                    Is(u.Alive && !u.Downed && u.Hp > 0 && u.ActionsLeft == 2 && u.Ammo == u.Weapon.Clip && u.Grenades > 0 && u.AbilityCd == 0 && u.Suppress == 0 && u.Statuses.Count == 0 && u.Carrying == null && u.CarriedBy == null
                       && g.Grid.CostMap(u.X, u.Y, null, out _, 9999)[g.SabotageSites[0].x, g.SabotageSites[0].y] < 9999 && g.Players.Count(o => (o.X, o.Y) == (u.X, u.Y)) == 1, $"{at}: {u.Name} starts broken: {u.Hp} HP, {u.ActionsLeft} actions, {u.Ammo} rounds, {u.Statuses.Count} statuses at {u.X},{u.Y}");
                Is(g.BannerText.StartsWith("IT GOT AWAY - ONE MORE TRY") && g.BannerSub.Contains("4 soldiers") && g.BannerSub.Contains("1 left behind") && g.LiftLines[0].Contains("last try"), $"{at}: the banner says \"{g.BannerText}\", \"{g.BannerSub}\"");
                g._lift = 0; g.CheckEnd(); Is(g.Phase == Phase.Lose && g.LoseTitle == "IT GOT AWAY", $"{at}: a third try ({g.Phase})");
            }

            // ---- the cards ----
            for (int h = 1; h <= Heat.Max; h++)
            {
                var m = Heat.Mods[h - 1]; string d = m.Desc;
                void Said(bool does, string word) => Is(does == d.Contains(word, StringComparison.OrdinalIgnoreCase), $"rung {h} {m.Name}: \"{d}\" and '{word}' ({does})");
                Said(m.EnemyDelta > 0, m.EnemyDelta > 1 ? "enemies" : "+1 enemy"); Said(m.StatDelta > 0, "HP and aim"); Said(m.DmgDelta > 0, "hit for");
                Said(m.Late > 0, "HP from mission 7"); Said(m.Answer > 0, "shoot back"); Said(m.Sight > 0, "spot you"); Said(m.AiTier > 0, "focus fire"); Said(m.Pursuit > 0, "captives"); Said(m.Cadre > 0, "specialist");
                Said(m.Frags > 0, "grenades"); Said(m.HarshAttrition, "wounds"); Said(m.Exposed, "ambush"); Said(m.NoReinforcements, "replacement"); Said(m.FewRecruits, "half the recruits"); Said(m.LastSquad, "emergency");
                Is(d.Length <= 2 * Heat.DescBudget, $"rung {h} {m.Name}: {d.Length} characters are more than two lines");
                Is(m.AiTier == 0 || m.AiTier > Heat.AiTier(h - 1), $"rung {h}: a tier the rung below already has");
            }
            for (int h = 0; h <= Heat.Max; h++)
            {
                var g = new Game { NoPersist = true }; g._run = new Run(); g._run.Start(); g._run.HeatLevel = h;
                Is(g.SightRange == BaseSightRange + Heat.Sight(h) && g.AlertRange == BaseAlertRange + Heat.Sight(h), $"heat {h}: they see {g.SightRange}");
            }

            // what a rung says is on the board of mission 8, where nothing is eased in any more
            for (int h = 0; h <= Heat.Max; h++)
            {
                var cool = StageBoard(4100, 8, Objective.Eliminate, 0); var hot = StageBoard(4100, 8, Objective.Eliminate, h); int bodies = Heat.EnemyDelta(h) + Heat.Cadre(h);
                Is(hot.Enemies.Count - cool.Enemies.Count == bodies, $"heat {h}: {hot.Enemies.Count} on the board, {cool.Enemies.Count} at heat 0, the rungs say +{bodies}");
                foreach (var e in hot.Enemies)
                {
                    var w = Weapon.Make(e.Weapon.Kind); w.TrimBaseDamage(Sightline.Mission.HostileDamageTrim);
                    if (e.Weapon.DmgMax != w.DmgMax + Heat.DmgDelta(h)) { fails.Add($"heat {h}: {e.Cls} hits for {e.Weapon.DmgMax}"); break; }
                }
                // the same bodies, with and without what the heat adds late
                int Hp(bool late) { Mission.CurveMission = 8; Mission.CurveLate = late ? Heat.Late(h) : 0; Util.Reseed(9); return Mission.MakeWaveHostile(8, 0, 0, false, 0).MaxHp; }
                Is(Hp(true) - Hp(false) == Heat.Late(h), $"heat {h}: {Hp(true) - Hp(false)} HP more from mission 7, the rungs say {Heat.Late(h)}");
                var o = StageBoard(4200, 8, Objective.Rescue, h); var st = StageBoard(4200, 8, Objective.Steal, h);
                Is(o.WithdrawalCap == 4 + 2 * Heat.Pursuit(h) && st.WithdrawalCap == StealPursuit && StealPursuit < 4, $"heat {h}: {o.WithdrawalCap} chase a captive and {st.WithdrawalCap} the drive");
            }

            // ELITE CADRE: one specialist more in missions 5 to 8, whatever the trims took, on no ELITE card; the briefing names it once it is opened again
            Is(Heat.Cadre(3) == 0 && Heat.Cadre(4) == 1 && Heat.Cadre(8) == 1, $"ELITE CADRE: {Heat.Cadre(3)}, {Heat.Cadre(4)} and {Heat.Cadre(8)} specialists at heat 3, 4 and 8");
            foreach (var obj in new[] { Objective.Eliminate, Objective.Sabotage, Objective.Defend, Objective.Rescue })
                for (int m = 4; m <= 9; m++) foreach (bool elite in new[] { false, true })
                {
                    string at = $"cadre, mission {m} {obj}{(elite ? " ELITE" : "")}"; int want = !elite && m is >= 5 and <= 8 ? 1 : 0;
                    int three = StageBoard(4500 + m, m, obj, 3, elite).Enemies.Count; var four = StageBoard(4500 + m, m, obj, 4, elite); string cls = Mission.CadreClass(m);
                    Is(four.Enemies.Count - three == want && Mission.CurveCadre == want, $"{at}: {three} at heat 3, {four.Enemies.Count} at heat 4, not {want} more");
                    if (want > 0) Is(four.Enemies[^1].Cls == cls, $"{at}: the last is a {four.Enemies[^1].Cls}, not a {cls}");
                    if (four.BriefKept == null) continue;
                    Is(four.BriefKept.Any(l => l.StartsWith("ELITE CADRE")) == want > 0 && (want == 0 || four.BriefKept.Any(l => l.Contains(four.Enemies[^1].Name))), $"{at}: the briefing says {string.Join(" / ", four.BriefKept)}");
                    Is(four.BriefLines.Length <= 9 && !four.BriefLines.Any(l => l.StartsWith("ELITE CADRE")), $"{at}: a card of {four.BriefLines.Length} lines");
                }

            // ---- the cards of the other modes: only what is real there ----
            string[] camp = { "mission 5", "specialist", "mission 7", "captives", "grenades", "wounds", "recruit", "emergency", "Intel" };
            foreach (var mode in new[] { GameMode.Skirmish, GameMode.Endless })
                for (int h = -1; h <= Heat.Max; h++)
                {
                    string all = Heat.Together(h, mode) + string.Concat(Heat.Active(h).Select(m => " " + Heat.Card(m, mode)));
                    Is(!camp.Any(w => all.Contains(w, StringComparison.OrdinalIgnoreCase)), $"{mode} heat {h} promises \"{all}\"");
                    if (h > 0) Is(Heat.Card(Heat.Mods[h - 1], GameMode.Campaign) == Heat.Mods[h - 1].Desc, $"heat {h}: the campaign card changed");
                    if (h == 0 || mode == GameMode.Endless) continue;
                    Game Fight(int at) { Util.Reseed(4400); var q = new Game { NoPersist = true }; q.BeginSkirmish(Objective.Eliminate, at); return q; }
                    var cold = Fight(0); var hot = Fight(h); string says = Heat.Together(h, mode); int more = hot.Enemies.Count - cold.Enemies.Count;
                    Is(more == Heat.EnemyDelta(h) && (h < 0 || says.Contains(more == 1 ? "+1 enemy" : $"+{more} enemies") == more > 0), $"skirmish heat {h}: {more} more hostiles, the line says \"{says}\"");
                    Is(h < 0 || hot.SquadConcealed == !says.Contains("no ambush", StringComparison.OrdinalIgnoreCase), $"skirmish heat {h}: concealed {hot.SquadConcealed}, the line says \"{says}\"");
                }

            foreach (int m in new[] { Heat.EasedTo, Heat.EasedTo + 1 })
            {
                var std0 = StageBoard(4300, m, Objective.Eliminate, 0); int plain = std0.Enemies.Count; int less = plain - StageBoard(4300, m, Objective.Eliminate, -1).Enemies.Count;
                Is(less == (m <= Heat.EasedTo ? 1 : 0), $"RECRUIT mission {m}: {less} fewer hostiles");
            }

            // ---- the contracts ----
            int Joins(Contract c, int dead)
            {
                Util.Reseed(78); var r = new Game { NoPersist = true, ForcedContract = c }; r.StartMission(1); var run = r._run;
                for (int i = 0; i < dead; i++) { run.Fallen.Add(run.Squad[^1].Name); run.Squad.RemoveAt(run.Squad.Count - 1); }
                for (int m = 2; m <= 7; m++) { run.Mission = m; run.DebriefSurvivors(); }
                return run.Squad.Count;
            }
            {
                Util.Reseed(79); var sp = new Game { NoPersist = true, ForcedContract = Contract.Spearhead }; sp.StartMission(1);
                int keen = sp.Players.Count(p => p.ActionsLeft == 3), rest = sp.Players.Count(p => !p.IsVip) - keen;
                Is(keen == 3 && rest == 1 && !sp.SquadConcealed, $"SPEARHEAD: {keen} soldiers with a third action, {rest} without, concealed {sp.SquadConcealed}");
            }
            for (int dead = 0; dead < 3; dead++)
                Is(Joins(Contract.IronVeterans, dead) == Math.Min(Run.RosterMax, 7 - dead), $"IRON VETERANS: {Joins(Contract.IronVeterans, dead)} soldiers with {dead} fallen");
            Game With(Contract c) { Util.Reseed(77); var g = new Game { NoPersist = true, ForcedContract = c }; g.StartMission(1); return g; }
            var std = With(Contract.None); var sup = With(Contract.SupplyLine); var ord = With(Contract.StandingOrders); var ipl = With(Contract.IssuedPlating);
            Is(sup._run.Intel == std._run.Intel + ContractDef.LoanIntel, $"SUPPLY LINE gave {sup._run.Intel - std._run.Intel}");
            Is(ord._run.ActiveBoons.Count == std._run.ActiveBoons.Count + 1, "STANDING ORDERS gave no doctrine");
            Is(ipl._run.Squad.Zip(std._run.Squad).All(p => p.First.Armor == p.Second.Armor + ContractDef.PlateArmor && p.First.Mobility == p.Second.Mobility - ContractDef.PlateSlow), "ISSUED PLATING is not as described");
            int Paid(Game g) { int i = g._run.Intel; g.EnterBarracks(); return g._run.Intel - i; }
            int ps = Paid(std), pl = Paid(sup); Is(ps - pl == ContractDef.LoanBack, $"SUPPLY LINE took {ps - pl} after a mission");
            ord.EnterBarracks(); Is(std._run.BoonOffer.Count > 0 && ord._run.BoonOffer.Count == 0, "STANDING ORDERS still offers a doctrine after mission 1");
        }
        catch (Exception e) { fails.Add($"threw: {e}"); }
        finally { BoardCurve = curve0; Cfg.SetBoard(w0, h0, t0); Mission.PendingRooms = null; Combat.EndRun(); Util.Reseed(0); }
        return (fails.Count == 0 ? "LADDERTEST: PASS" : "LADDERTEST: FAIL " + string.Join(" | ", fails.Distinct().Take(10))) + $" ({pulled} missions lost, {wards} wards back, {burns} relays burned, {wardGuard})";
    }
}
