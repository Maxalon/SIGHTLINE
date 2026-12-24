using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_LADDERTEST — a lost captive or lost ground costs the mission and not the run (red with FAILFORWARD=0),
    /// the finale's ward comes back (red with WARDBACK=0), the heat cards say what the rungs do, and the three
    /// contracts that were gifts give and take what they say.
    public static string LadderSelfTest()
    {
        var fails = new List<string>(); int pulled = 0, wards = 0;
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
                    var back = SaveGame.Copy(g._run); Is(back.LastFailed && back.MissionsLost == 1 && back.Report.Count > 0 && back.Report[0] == g._run.Report[0], $"{at}: the save forgot the lost mission");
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

            // ---- the ward comes back ----
            for (int seed = 0; seed < 6; seed++)
            {
                var g = StageBoard(8000 + seed, Run.MaxMissions, Objective.Decapitate, 4); if (!g.RelayStage) continue;
                for (int i = 0; i < g.SabotageSites.Count; i++) g.SabotageBlown.Add(i);
                g.RelayCut(); g.WardFalls(); g._anims.Clear(); var b = g.Hvt; int last = b.Hp;
                for (int k = 1; k <= 2; k++)
                {
                    g.EnvDamage(b, 99, "BURN", Pal.Foe);
                    if (!b.Alive || !g.Warded(b) || !g.WardIsBack) { fails.Add($"ward {seed}: one blow took it past mark {k}"); break; }
                    Is(b.Hp < last && b.Hp > 0, $"ward {seed}: the blow did nothing"); last = b.Hp; wards++;
                    g.EnvDamage(b, 99, "BURN", Pal.Foe); Is(b.Hp == last, $"ward {seed}: it was hurt through the ward");
                    g.WardFalls(); Is(!g.Warded(b), $"ward {seed}: it outlived the round");
                }
                g.EnvDamage(b, 99, "BURN", Pal.Foe); Is(!b.Alive, $"ward {seed}: it came back too often");
            }

            // ---- the cards ----
            for (int h = 1; h <= Heat.Max; h++)
            {
                var m = Heat.Mods[h - 1]; string d = m.Desc;
                void Said(bool does, string word) => Is(does == d.Contains(word, StringComparison.OrdinalIgnoreCase), $"rung {h} {m.Name}: \"{d}\" and '{word}' ({does})");
                Said(m.EnemyDelta > 0, m.EnemyDelta > 1 ? "enemies" : "+1 enemy"); Said(m.StatDelta > 0, "HP and aim"); Said(m.DmgDelta > 0, "hit for");
                Said(m.Late > 0, "from mission 7"); Said(m.Sight > 0, "spot you"); Said(m.AiTier > 0, "focus fire"); Said(m.Pursuit > 0, "in pairs");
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
                var cool = StageBoard(4100, 8, Objective.Eliminate, 0); var hot = StageBoard(4100, 8, Objective.Eliminate, h); int bodies = Heat.EnemyDelta(h);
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
                Is(o.WithdrawalCap == 4 + 2 * Heat.Pursuit(h) && st.WithdrawalCap == 4, $"heat {h}: {o.WithdrawalCap} chase a captive and {st.WithdrawalCap} the drive");
            }

            foreach (int m in new[] { Heat.EasedTo, Heat.EasedTo + 1 })
            {
                var std0 = StageBoard(4300, m, Objective.Eliminate, 0); int plain = std0.Enemies.Count; int less = plain - StageBoard(4300, m, Objective.Eliminate, -1).Enemies.Count;
                Is(less == (m <= Heat.EasedTo ? 1 : 0), $"RECRUIT mission {m}: {less} fewer hostiles");
            }

            // ---- the contracts ----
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
        return (fails.Count == 0 ? "LADDERTEST: PASS" : "LADDERTEST: FAIL " + string.Join(" | ", fails.Distinct().Take(10))) + $" ({pulled} missions lost, {wards} wards back)";
    }
}
