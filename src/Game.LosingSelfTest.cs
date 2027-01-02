using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// DOWNTEST's part about what a loss says (Game.Losing.cs).
    static void LosingLegs(List<string> fails)
    {
        void Must(bool ok, string why) { if (!ok) fails.Add("losing: " + why); }
        var (w, h) = (Cfg.GridW, Cfg.GridH);
        try
        {
            Game New() { var g = new Game { NoPersist = true }; g.StartMission(2); g._teaching = false; g.SquadConcealed = false; g.BriefLines = null; Stats.ClearLog(); return g; }
            Must(OpenTo(new Unit { Team = Team.Player }, new ShotOdds { Flanked = true }) == "flanked" && OpenTo(new Unit { Team = Team.Player }, new ShotOdds()) == "no cover" && OpenTo(new Unit { Team = Team.Player }, new ShotOdds { CoverLevel = 1 }) == null && OpenTo(new Unit { Team = Team.Enemy }, new ShotOdds()) == null, "what a shot had over their cover");

            // ---- nobody tends them: the log, the banner and the roll of the fallen say so, and no tip but TEND speaks
            var g = New(); var p = g.Players[0]; g._tutOver = true; g.Pressure = 1; Must(g.NextTip(i => i != 29)?.Code == "PRESSURE", "tips: vacuous"); p.DownedOpen = null; g.EnterDowned(p); p.DownedOpen = "flanked";
            Must(g.SomebodyBleeds && g.NextTip(_ => false)?.Code == "TEND" && g.NextTip(i => i != 29) == null, "a tip that can wait while somebody bleeds"); Must(DownCard(p).Contains("TEND"), "the card of one who bleeds: " + DownCard(p));
            p.DownedTurns = 1; g.StartPlayerTurn(); string log = string.Join(" / ", Stats.CombatLog.Select(l => l.Text));
            Must(!p.Alive && log.Contains($"{p.Name} IS DEAD: bled out, nobody had tended them"), "the log of a bleed-out: " + log); Must(g.BannerSub?.Contains($"{p.Name} bled out") == true, "the turn after a bleed-out: " + g.BannerSub);
            Must(g.NextTip(i => i != 29) == null, "a tip in the turn somebody has died"); var f = g._run.Memorial[^1]; Must(f.Bled && f.Open, $"the roll: bled {f.Bled}, open {f.Open}"); string by = LostBy(g._run); Must(by?.Contains("no cover") == true && by.Contains("bled out untended"), "the last sheet: " + by);
            g.StartPlayerTurn(); Must(g.BannerSub?.Contains("bled out") != true, "a death is told twice"); Must(new Run().Memorial.Count == 0 && LostBy(new Run()) == null, "nobody fell");

            // ---- tended, and then nobody is left standing: that is not their fault
            g = New(); foreach (var q in g.Players) { g.EnterDowned(q); q.DownedTurns = 1; } g.Players[0].Stabilized = true; g.StartPlayerTurn(); f = g._run.Memorial.FirstOrDefault(m => m.Name == g.Players[0].FullName); Must(f.Name != null && !f.Bled, "one who was tended counts as left alone");

            // ---- the last sheet's sums
            g = New(); g.EndSalvage = 76; Must(g.SalvageSays == "76 salvage for the WAR ROOM", "salvage: " + g.SalvageSays); g.EndAchievements.Add("FIRST BLOOD"); int a = MetaProg.AchievementSalvage; Must(g.SalvageSays.StartsWith($"{76 + a} ") && g.SalvageSays.Contains($"{a} for the achievement"), "salvage: " + g.SalvageSays);
            g._run.LossStreak = 2; g._run.StartHeat = 0; Must(SupportAfter(g._run)?.Contains("2 HP") == true, "field support: " + SupportAfter(g._run)); g._run.StartHeat = 1; Must(SupportAfter(g._run) == null, "field support above heat 0");
        }
        catch (Exception e) { fails.Add("losing: " + e.GetType().Name + " " + e.StackTrace?.Split('\n')[0]); }
        finally { Cfg.SetBoard(w, h); Stats.ClearLog(); }
    }
}
