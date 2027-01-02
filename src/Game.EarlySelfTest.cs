using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_EARLYTEST=1: a run that is lost early (src/Game.Again.cs, MetaProg.LossPay, Mission.SoftDrill), on a profile of its own.
    public string EarlySelfTest()
    {
        var fails = new List<string>(); void Must(bool ok, string why) { if (!ok) fails.Add(why); }
        static string Keep(string p) => File.Exists(p) ? File.ReadAllText(p) : null; static void Put(string p, string was) { if (was != null) File.WriteAllText(p, was); else if (File.Exists(p)) File.Delete(p); }
        string metaAt = SaveGame.MetaPathPublic, saveAt = SaveGame.SavePathPublic, meta = Keep(metaAt), save = Keep(saveAt);
        var (gw, gh) = (Cfg.GridW, Cfg.GridH); bool taught = Display.TutorialSeen; string drill = "";
        Game Lost(int mission, int kills, int heat = 0)
        {
            var g = new Game(); g.EnsureMetaLoaded(); g.PendingHeat = heat; g.DraftBoon = Boon.Venom; g.DraftContract = Contract.HighStakes; g.StartMission(1); g._run.Mission = mission;
            for (int i = 0; i < g.Enemies.Count; i++) g.Enemies[i].Alive = i >= kills;
            foreach (var p in g.Players.ToList()) { p.Alive = false; p.Hp = 0; g._run.Memorial.Add(new FallenRec { Name = p.FullName, Cls = p.Cls, Rank = p.RankName, Mission = mission }); }
            g._endPassing = true; g.LoseRun("RUN OVER", "x"); return g;
        }
        int Bank() => SaveGame.LoadSalvage();
        try
        {
            Put(metaAt, null); Put(saveAt, null);
            // ---- what a lost run pays
            int Pay(int won, int heat, int kills) => MetaProg.LossPay(won, heat, kills).Sum(p => p.Salvage);
            Must(Pay(0, 0, 0) == 0 && Pay(0, -1, 3) == 3 && Pay(0, 0, 9) == MetaProg.PerMission && Pay(3, 0, 2) == 14 && Pay(3, -1, 0) == 12 && Pay(3, 4, 0) == 20, "pay: " + string.Join(" ", Pay(0, 0, 0), Pay(0, -1, 3), Pay(0, 0, 9), Pay(3, 0, 2), Pay(3, -1, 0), Pay(3, 4, 0)));
            Must(Pay(9, 0, 99) <= 40, "a run lost in the finale pays nearly as much as a won one: " + Pay(9, 0, 99));

            Must(MetaProg.ListedUnlocks().Where(u => !MetaProg.IsHeatGated(u)).Sum(MetaProg.UnlockCost) == 235 && MetaProg.ListedUnlocks().Min(MetaProg.UnlockCost) == MetaProg.AchievementSalvage, "the five cost something else than 235, or the first is not had for one achievement");

            // ---- the first run, lost in mission 1: something can be bought, and the sheet says for what it was paid and what it buys
            var g = Lost(1, 2); Must(g.Phase == Phase.Lose, "no sheet: " + g.Phase);
            Must(Bank() == 22 && g.EndAchievements.SequenceEqual(new[] { "UNDER FIRE" }), $"first loss: {Bank()} in the bank, {string.Join(",", g.EndAchievements)}");
            Must(g.SalvageSays == "22 SALVAGE: 2 for 2 kills in the last mission, 20 for the achievement UNDER FIRE", "said: " + g.SalvageSays);
            Must(g.EndReach is { Now: true } r1 && r1.Says.Contains("CROSS-TRAINING for 20"), "in reach: " + g.EndReach?.Says);
            g.ActEndWarRoom(); g.TryBuyUnlockForTest(MetaUnlock.CrossTraining); Must(SaveGame.HasUnlock((int)MetaUnlock.CrossTraining) && Bank() == 2, "it cannot be bought");
            g.ExitWarRoom(); Must(g.Phase == Phase.Lose && g.Again != null && g.EndReach is { Now: false } r0 && r0.Says.Contains("33 more for QUARTERMASTER"), $"back from the WAR ROOM: {g.Phase}, {g.EndReach?.Says}"); g.ActEndMainMenu(); g.BeginWarRoom(); g.ExitWarRoom(); Must(g.Phase == Phase.Intro, "the sheet comes back from the title");
            // ---- the second: a first counts once, and what is missing is said
            g = Lost(1, 4); Must(Bank() == 6 && g.EndAchievements.Count == 0, $"second loss: {Bank()}"); Must(g.EndReach is { Now: false } r2 && r2.Says.Contains("29 more for QUARTERMASTER") && r2.Says.EndsWith("first mission 3 pays 20"), "what is missing: " + g.EndReach?.Says);
            g = Lost(1, 0); Must(g.SalvageSays == null && Bank() == 6, "nothing done, and paid: " + g.SalvageSays);
            // ---- mission 3, and mission 6 as THE LONG WAR's own text says
            g = Lost(2, 0); Must(!SaveGame.LoadAchievements().Contains("MISSION3"), "mission 3 in mission 2"); g = Lost(3, 0); Must(SaveGame.LoadAchievements().Contains("MISSION3") && g.SalvageSays.StartsWith("28 SALVAGE: 8 for 2 missions won") && !g.EndReach.Value.Says.Contains("mission 3"), "mission 3: " + g.SalvageSays);
            g = Lost(5, 0); Must(!SaveGame.LoadAchievements().Contains("DEEP"), "THE LONG WAR in mission 5"); Lost(6, 0); Must(SaveGame.LoadAchievements().Contains("DEEP"), "THE LONG WAR does not come in mission 6");
            Must(MetaProg.All.First(a => a.Id == "DEEP").Desc.Contains($"mission {MetaProg.DeepMission}"), "THE LONG WAR says another mission");

            // ---- straight back in: the same classes, doctrine, contract and heat, and four new people
            foreach (int heat in new[] { 0, Sightline.Heat.Recruit })
            {
                Display.TutorialSeen = heat == 0;
                g = Lost(2, 1, heat); var cls = g.Players.Select(p => p.Cls).ToList(); var dead = g.Players.Select(p => p.Name).ToList(); var streak = g._run.LossStreak; var old = g._run;
                Must(g.Again != null && !SaveGame.Exists, "no way back in"); g.ActPrimary();
                Must(g.Phase == Phase.PlayerTurn && g._run != old && g._run.Mission == 1 && g.Again == null, $"back in: {g.Phase}, mission {g._run.Mission}");
                Must(g.Players.Select(p => p.Cls).SequenceEqual(cls), "other classes: " + string.Join(" ", g.Players.Select(p => p.Cls))); Must(!g.Players.Any(p => dead.Contains(p.Name)), "the dead are back"); Must(g.Players.All(p => p.Rank == 0 && p.Kills == 0 && p.Ups.Count == 0 && p.Hp == p.MaxHp), "they bring something along");
                Must(g._run.ActiveBoons.SequenceEqual(new[] { Boon.Venom }) && g._run.Contract == Contract.HighStakes && g._run.StartHeat == heat && g._run.LossStreak == streak && g._run.Intel == 0, $"another run: {string.Join(" ", g._run.ActiveBoons)} {g._run.Contract} heat {g._run.StartHeat}");
                // neither better nor worse than what the draft beside it would offer: the recommended four while the lessons last, recruits after them
                var at = g.Players.ToList(); g.BeginDraft(); Must(g.DraftHasRecommendation == !Display.TutorialSeen, "the recommended four"); foreach (var p in at) { var best = g.DraftPool.Where(q => q.Cls == p.Cls).MaxBy(q => q.Aim); Must(best == null || p.MaxHp == best.MaxHp && p.Aim == best.Aim && p.Mobility == best.Mobility, $"{p.Cls} aims {p.Aim}, in the draft {best?.Aim}"); }
            }
            g = Lost(2, 1); g.ActNewDraft(); Must(g.Phase == Phase.Draft, "NEW DRAFT: " + g.Phase);
            g = Lost(AgainTo + 1, 1); Must(g.Again == null && g.EarlyHint == null, "the short way after mission 3"); g.ActPrimary(); Must(g.Phase == Phase.Draft, "after mission 3: " + g.Phase);
            bool seen = Display.TrainingSeen; try { g = Lost(1, 0); Display.TrainingSeen = false; Must(g.EarlyHint?.Contains("TRAINING OP") == true, "no word of the drill"); Display.TrainingSeen = true; Must(g.EarlyHint?.StartsWith("RECRUIT") == true, "no word of RECRUIT"); g._run.StartHeat = -1; Must(g.EarlyHint == null, "RECRUIT for a recruit"); } finally { Display.TrainingSeen = seen; }

            // ---- what was bought after the first run is seen in the next draft, beside the recommended four, who keep their own guns
            Display.TutorialSeen = false; g = new Game(); static bool Other(Unit u) => u.Weapon.Kind != Weapon.ArmoryOptions(u.Cls)[0];
            for (int i = 0; i < 10; i++) { SaveGame.SaveDraftDeal(0, 0); g.BeginDraft(); Must(g.DraftPool.Count(Other) == 2 && !g.DraftPicked.Any(Other), $"CROSS-TRAINING in the first drafts: {g.DraftPool.Count(Other)} cards, {g.DraftPicked.Count(Other)} of the recommended"); }

            // ---- the drill: nobody goes from unhurt to DOWN in one hostile turn, whatever is rolled, and the word for the hurt
            g = new Game { NoPersist = true }; g.BeginTraining(); g.SquadConcealed = false; var a = g.Players[0]; for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) g.Grid.Tiles[x, y] = TileType.Floor;
            (a.X, a.Y) = (14, 5); a.SyncPos(); a.FiredThisTurn = true; int most = g.Enemies.Sum(e => Combat.MostDamage(a, Combat.ComputeOdds(g.Grid, e, a)));
            Must(g.Enemies.All(e => e.Grenades == 0), "a drone carries a frag"); Must(most < a.MaxHp, $"the drones can take {most} of {a.MaxHp} in a turn");
            g._lessonsKnown = 127; g.TrainStep = -1; int of = g.TrainOf; g.UpdateTraining(0.03f); Must(g.TrainStep != TrainHurt, "HURT for somebody who is not"); a.Hp = a.MaxHp / 2; g.TrainStep = -1; g.UpdateTraining(0.03f);
            Must(g.TrainStep == TrainHurt && g.TrainingText.Contains("TEND") && g.TrainingText.Contains($"{a.Name} has {a.Hp} of {a.MaxHp}") && g.TrainOf == of + 1, "nothing said to somebody who is hurt: " + g.TrainingText);
            int tips = Display.TipsSeen; try { Display.TipsSeen = 0; g.NoPersist = false; a.Downed = true; g.UpdateTraining(0.03f); Must(g.TrainStep == -1 && g.NextTip(Display.TipSeen)?.Code == "TEND", "it stands in front of TEND: " + g.TrainingText); } finally { Display.TipsSeen = tips; }
            // played: the worst habits (into the open beside them, then nothing) for three hostile turns, 60 drills
            int atOnce = 0, downs = 0, turns = 0, worst = 0;
            for (int n = 0; n < 60; n++)
            {
                g = new Game { NoPersist = true }; g.BeginTraining(); g.Players[0].X = 9; g.Players[0].Y = 2 + n % 7; if (g.Grid.Tiles[9, g.Players[0].Y] != TileType.Floor) continue; g.Players[0].SyncPos(); g.BreakConcealment();
                for (int k = 0; k < 3 && g.Phase == Phase.PlayerTurn; k++)
                {
                    var was = g.Players.Select(p => p.Hp).ToArray(); g.EndPlayerTurn(); for (int i = 0; i < 20000 && g.Phase is Phase.PlayerTurn or Phase.EnemyTurn && (i < 2 || g.Phase == Phase.EnemyTurn || g._anims.Count > 0); i++) g.Update(1f / 30f); turns++;
                    for (int i = 0; i < 2; i++) { var p = g.Players[i]; if (was[i] <= 0) continue; worst = Math.Max(worst, was[i] - p.Hp); if (p.Downed || !p.Alive) { downs++; if (was[i] == p.MaxHp) atOnce++; } }
                }
            }
            drill = $"{turns} hostile turns against idlers: {downs} down, {atOnce} of them from unhurt, {worst} HP at most in one turn"; Must(turns > 100 && atOnce == 0, drill);
        }
        catch (Exception e) { fails.Add(e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n')[0]); }
        finally { Display.TutorialSeen = taught; Put(metaAt, meta); Put(saveAt, save); Cfg.SetBoard(gw, gh); }
        return fails.Count == 0 ? "EARLYTEST: PASS (an early loss pays for what was done, buys something and says so; the same classes again with new people; the drill downs nobody in one turn and speaks to whoever is hurt; " + drill + ")" : "EARLYTEST: FAIL " + string.Join(" | ", fails);
    }
}
