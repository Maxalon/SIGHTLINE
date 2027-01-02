using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Raylib_cs;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_REPORTTEST=1: the debrief can be taken in, and nothing is lost on the way to it.
    /// (a) every kind of line that the run writes is on the card or under the pointer, and the card fits with the longest day there is, at every text size.
    /// (b) a won mission says how it ended, when, and what was not needed; the save has it. (c) a soldier lost has how and when beside the name, and "as the mission ended" when nobody had a turn to notice.
    /// (f) the barracks: a card for every way on, who fell on this run, what the event came to, on the screen at every text size with six soldiers.
    /// (d) with nobody lost the card says so; a lost mission says why. (e) the short words of the barracks row, the pressure and the
    /// target of an older save are explained or renamed. SIGHTLINE_REPORTDIR=<folder of barracks saves> puts all of them through (a).
    public static string ReportSelfTest()
    {
        var fails = new List<string>(); void Must(bool ok, string what) { if (!ok) fails.Add(what); }
        float ui0 = Cfg.UiScale; bool end0 = EndMoments, scan0 = Vision.Enabled; var (w0, h0, t0) = (Cfg.GridW, Cfg.GridH, Cfg.Tile); var pin0 = Hud.MousePin; float high = 0; int cuts = 0, days = 0;
        string Said(Run r) { Raylib.BeginDrawing(); Hud.DrawReport(r); Raylib.EndDrawing(); return (string.Join("\n", Hud.ReportSaid) + "\n" + string.Join("\n", Hud.ReportMen.Select(m => Hud.ManCard(r, m.m)))).Replace('\n', ' '); }
        void Fits(Run r, string at)
        {
            foreach (float ui in Display.UiScaleLevels)
            {
                Cfg.UiScale = ui; Said(r); days++; high = Math.Max(high, Hud.ReportH); cuts = Math.Max(cuts, Hud.ReportCuts);
                Must(Hud.ReportH <= Cfg.ScreenH - 8, $"(a) {at} at {ui:P0}: {Hud.ReportH:0} high"); Must(Hud.ReportBtn.Y + Hud.ReportBtn.Height <= Cfg.ScreenH - 8 && Hud.ReportBtn.Y > 0, $"(a) {at} at {ui:P0}: CONTINUE is off the screen");
            }
            Cfg.UiScale = ui0;
        }
        try
        {
            Hud.MousePin = new(5, 5); EndMoments = false; Vision.Enabled = false; Util.Reseed(63);
            // ── (a) ──
            var run = new Run(); run.Start(); run.Mission = 7; run.Squad.Clear(); run.Report.Clear(); run.PendingPerks.Clear(); run.PendingSpecs.Clear();
            foreach (var (n, cls) in new[] { ("VEGA", "RANGER"), ("HAWK", "SHARPSHOOTER"), ("NOX", "ASSAULT"), ("BISHOP", "GUNNER"), ("KRESS", "CORPSMAN"), ("IBIS", "ASSAULT") }) run.Squad.Add(new Unit { Name = n, Cls = cls, Team = Team.Player, Hp = 8, MaxHp = 9, Rank = 3, Alive = true });
            Unit U(string n) => run.Squad.Find(u => u.Name == n); U("HAWK").Wound = 3; U("KRESS").Wound = 1; U("HAWK").Benched = true;
            foreach (var u in run.Squad.Take(4)) run.PendingPerks.Add(new PerkOffer { Unit = u }); run.Intel = 71;
            var lines = new (string line, string[] on)[]
            {
                ("FIELD CLEARED: no hostile was left in the enemy's turn 9. With nobody left the charges are not needed (1 of 3 set)", new[] { "FIELD CLEARED", "in the enemy's turn 9", "1 of 3" }),
                ("KIA  ROOK \"SAINT\"  (shot by REAVER in the enemy's turn 9, as the mission ended)", new[] { "ROOK \"SAINT\"", "Shot by REAVER", "as the mission ended" }), ("KIA  MICA  (bled out in turn 6)", new[] { "MICA", "Bled out" }),
                ("LOST WITH ROOK:  SCOPE, PLATING, SMOKE", new[] { "SCOPE, PLATING, SMOKE" }),
                ("Recovered 56 intel  (+13 HEAT 3)(+4 STAKES)  (total 71)", new[] { "+68 INTEL", "+13 HEAT 3", "+4 STAKES", "71" }), ("BONUS: SWIFT cleared  (+12 intel)", new[] { "SWIFT", "12" }), ("Bonus missed: GHOST (hidden thru turn 2)", new[] { "GHOST" }),
                ("HAWK went down and is WOUNDED (needs 2 missions of rest)", new[] { "HAWK went down: 2 missions" }), ("KRESS is WOUNDED (needs 1 mission of rest)", new[] { "KRESS: 1 mission" }),
                ("VEGA promoted to SERGEANT  (choose a perk)  (+3 Aim)", new[] { "SERGEANT", "+3 Aim", "1 TO CHOOSE" }), ("NOX promoted to CAPTAIN  (learned CERTAIN SHOT)", new[] { "CAPTAIN", "CERTAIN SHOT" }), ("BISHOP promoted to CORPORAL  (now carries SMOKE [6])", new[] { "CORPORAL", "SMOKE", "Button [6]" }),
                ("VEGA is now known as \"REAPER\"", new[] { "\"REAPER\"" }), ("VEGA earned VENGEFUL  (a kill after a squadmate fell)", new[] { "VENGEFUL", TraitDef.Desc(Trait.Vengeful) }), ("NOX bears a scar: VENDETTA  (hunts the one who did it)", new[] { "scar VENDETTA", "hunts the one who did it" }),
                ("VEGA & HAWK forged a BOND  (+10 aim when adjacent)", new[] { "VEGA with HAWK" }), ("BISHOP patched up  (+5 HP)", new[] { "+5 HP" }), ("NOX fully recovered from wounds", new[] { "Fit again: NOX" }),
                ("HAWK rests next mission (wounded) -- swap in the barracks", new[] { "HAWK (wounded) rests" }), ("IBIS takes a place in the squad", new[] { "IBIS comes along" }), ("IBIS joins the roster  (ASSAULT, 60 XP)", new[] { "NEW, ASSAULT" }),
                ("SHATTERED COMMAND: the next boss starts hurt", new[] { "SHATTERED COMMAND" }), ("HEAT 4 UNLOCKED", new[] { "HEAT 4 UNLOCKED" }),
            };
            run.Report.AddRange(lines.Select(l => l.line)); string all = Said(run);
            foreach (var (line, on) in lines) foreach (var word in on) Must(all.Contains(word), $"(a) '{line}' and nowhere '{word}'");
            Must(Hud.ReportSaid.IndexOf("ROOK \"SAINT\"") is > 0 and < 5, "(a) the first of the dead is not among the first things said"); Fits(run, "every kind of line");
            foreach (var u in run.Squad) run.Report.AddRange(new[] { $"{u.Name} is now known as \"NOMAD\"", $"{u.Name} promoted to CAPTAIN  (learned CERTAIN SHOT)", $"{u.Name} earned KILLER INSTINCT  (a multi-kill turn)", $"{u.Name} earned IRON WILL  (came back from the edge)", $"{u.Name} earned COLD BLOOD  (a cold kill)", $"{u.Name} bears a scar: BURN-SCARRED  (fears fire)" });
            run.BoonOffer.Add(Boon.Fortified); Fits(run, "the longest day");
            if (Environment.GetEnvironmentVariable("SIGHTLINE_REPORTDIR") is { Length: > 0 } dir) foreach (var f in Directory.GetFiles(dir, "*.json")) Fits(SaveGame.FromText(File.ReadAllText(f)), Path.GetFileName(f));

            // ── (b), (c) ──
            Game New(Objective o) { var g = new Game { NoPersist = true }; g.StartMission(2); g.BriefLines = null; g._anims.Clear(); g.Objective = o; g.Secondary = SecondaryKind.None; g._turnCount = 5; return g; }
            static string Kia(Run r) => r.Report.Find(l => l.StartsWith("KIA")) ?? "no line"; static string Saved(Run r) { r.AtBarracks = true; return SaveGame.Copy(r).Report.FirstOrDefault(); }
            void Fell(Game g, Unit u) { u.Hp = 0; u.WasDownedThisMission = true; g.KillUnit(u); }
            foreach (bool enemys in new[] { false, true })
            {
                var g = New(Objective.Eliminate); g.Phase = enemys ? Phase.EnemyTurn : Phase.PlayerTurn; var lost = g.Players[1];
                Fell(g, lost); foreach (var e in g.Enemies.ToList()) Fell(g, e); g.EnterBarracks(); var r = g._run; string when = enemys ? "in the enemy's turn 5" : "in turn 5";
                Must(r.Report[0].StartsWith("FIELD CLEARED") && r.Report[0].EndsWith(when), $"(b) the report begins with '{r.Report[0]}'"); Must(Saved(r) == r.Report[0], "(b) the save forgot why it ended");
                Must(Kia(r).StartsWith($"KIA  {lost.Name}") && Kia(r).EndsWith($"{when}, as the mission ended)"), $"(c) '{Kia(r)}'"); Must(Hud.ReadReport(r).Dead is [{ } dead] && dead.who == lost.FullName && dead.how.Contains(when), "(c) the card does not know how they fell");
            }
            { var g = New(Objective.Eliminate); Fell(g, g.Players[1]); g._turnCount++; foreach (var e in g.Enemies.ToList()) Fell(g, e); g.EnterBarracks(); Must(Kia(g._run).EndsWith("in turn 5)"), $"(c) lost a turn before the end: '{Kia(g._run)}'"); }
            { var g = New(Objective.Defend); var (ill, hit) = (g.Players[0], g.Players[1]); ill.Wound = 2; g.EnterBarracks(); ill.Wound = 2; string s = Said(g._run); Must(!s.Contains("NOBODY IS WOUNDED") && s.Contains(ill.Name + ": ") && !s.Contains(hit.Name + ": "), $"(d) {ill.Name} went in wounded, and the card says: {s}"); }
            { var g = New(Objective.Defend); g.EnterBarracks(); Must(g._run.Report[0].StartsWith("GROUND HELD"), $"(b) held: '{g._run.Report[0]}'"); Must(Said(g._run).Contains("NOBODY WAS KILLED"), "(d) nobody lost, and nobody says so"); }
            foreach (var o in Enum.GetValues<Objective>()) { var g = New(o); if (o == Objective.Decapitate) (g.Hvt = g.Enemies[0]).Alive = false; string why = g.WhyOver(); Must(EndHeads.Any(why.StartsWith) && !why.StartsWith("FIELD"), $"(b) {o}: '{why}'"); }
            { var g = New(Objective.Hack); g.HackProgress = HackRequired; foreach (var e in g.Enemies.ToList()) Fell(g, e); string why = g.WhyOver(); Must(!g.TaskExtractRules && g.TaskDone && why.StartsWith("TASK DONE"), $"(b) the hack is through and nobody is left: '{why}'"); }
            { var g = New(Objective.Eliminate); foreach (var e in g.Enemies.ToList()) Fell(g, e); int up = g._run.Squad.Count(u => u.Alive); g._cacheGain = 7; g.EnterBarracks(); string paid = g._run.Report.Find(l => l.StartsWith("Recovered")) ?? "no line"; Must(up > 0 && paid.Contains($"(+{up} ALIVE)") && paid.Contains("(+7 ON THE FIELD)") && Said(g._run).Contains($"+{up} ALIVE"), $"(b) what the living brought is not said: '{paid}', {Said(g._run)}"); }
            { var g = New(Objective.Decapitate); g.Hvt = g.Enemies[0]; g.Hvt.Name = TargetMark + "REAVER"; Fell(g, g.Hvt); g.EnterBarracks(); Must(g._run.Report[0].StartsWith("TARGET KILLED: REAVER"), $"(b) the target: '{g._run.Report[0]}'"); }
            foreach (var old in new[] { "HVT-REAVER", "TARGET REAVER", "REAVER" }) Must(Bare(old) == "REAVER", $"(b) {old} is called {Bare(old)}");
            // ── (e) ──
            {
                var u = run.Squad[0]; u.Perks.Add(Perk.Guardian); u.Scars.Add(Scar.Vendetta); u.Scars.Add(Scar.BurnScarred); string row = Hud.RowSays(run, u, false);
                foreach (var word in new[] { "SPECIALIST", PerkDef.Name(Perk.Guardian), PerkDef.Desc(Perk.Guardian), ScarDef.Desc(Scar.Vendetta), "more than you have" }) Must(row.Contains(word), $"(e) the row's card says nothing of '{word}': {row}"); Must(!Hud.RowSays(run, u, true).Contains("more than you have"), "(e) REHAB can be paid, and the card says it cannot");
                var g = New(Objective.Hack); g.Pressure = 2; Must(g.PressureCard.Contains($"Now: +{2 * PressureAimPerRung} aim"), $"(e) '{g.PressureCard}'"); g._turnCount = PressureGrace + 1; g.Pressure = 0; g.UpdatePressure(); Must(g.BannerText == "PRESSURE RISING" && g.BannerSub?.Contains($"+{Combat.PressureAim} better") == true, $"(e) pressure rises: '{g.BannerText}', '{g.BannerSub}'"); Combat.PressureAim = 0;
                var old = New(Objective.Decapitate); old.Hvt = old.Enemies[0]; old.Hvt.Name = "HVT-REAVER"; old.ApplyMission(new()); Must(old.Hvt.Name == "TARGET REAVER", $"(e) a mission saved with the old word comes back as {old.Hvt.Name}");
            }
            {
                // the clock's word stands under ENEMY TURN, which comes in the same frame, and under PLAYER TURN when that was gone at once
                var g = New(Objective.Hack); g._turnCount = PressureGrace + 1; g.Pressure = 0; g.EndPlayerTurn(); string bites = $"+{PressureAimPerRung} better"; Must(g.Pressure == 1 && g.BannerText == "ENEMY TURN" && g.BannerSub?.Contains(bites) == true, $"(e) the clock goes up and the banner says '{g.BannerText}', '{g.BannerSub}'");
                g.StartPlayerTurn(); Must(g.BannerText == "PLAYER TURN" && g.BannerSub?.Contains(bites) == true, $"(e) their turn was over at once: '{g.BannerSub}'"); g._pressureSays = null; g.StartPlayerTurn(); Must(g.BannerSub == null, "(e) the clock is told twice"); Combat.PressureAim = 0;
            }
            // ── (f) the barracks ──
            run.Memorial.Clear(); run.Memorial.Add(new FallenRec { Name = "ROOK \"SAINT\"", Cls = "GUNNER", Rank = "SERGEANT", Kills = 7, Mission = 7 }); run.BondTally[Run.BondKey("ROOK", "VEGA")] = Run.BondThreshold; run.BondTally[Run.BondKey("MICA", "ROOK")] = 1;
            Must(Said(run).Contains("GUNNER, SERGEANT, 7 kills. Bonded with VEGA. Shot by REAVER"), "(f) the debrief does not say who was lost");
            foreach (int dead in new[] { 0, 1, 16 }) foreach (bool met in new[] { false, true }) foreach (float ui in Display.UiScaleLevels)
            {
                Cfg.UiScale = ui; string at = $"(f) {dead} fallen{(met ? ", an event" : "")} at {ui:P0}"; var g = New(Objective.Eliminate); var r = g._run; foreach (var e in g.Enemies.ToList()) Fell(g, e); g.EnterBarracks();
                while (r.Squad.Count < Run.RosterMax) r.Squad.Add(Mission.MakeRecruit(r.TakenCallsigns())); r.PendingPerks.Clear(); r.PendingSpecs.Clear(); r.BoonOffer.Clear(); r.HeatLevel = 4; g._reportOpen = false; g._shopDone = true;
                for (int i = 0; i < dead; i++) r.Memorial.Add(new FallenRec { Name = "LOST" + i, Cls = "RANGER", Rank = "CORPORAL", Kills = i, Mission = 1 }); if (met) { r.EventAt = r.NextNodes()[0].Id; r.Report.Insert(0, "EVENT: ABANDONED CACHE -- NOX installed SCOPE"); }
                var ops = r.NextNodes(); foreach (var n in ops) if (n.Answers.Length == 0) n.Answers = new[] { AnswerKind.Aid }; var ink = new List<(string s, Rectangle r)>(); Hud.AnimPin = 1f; for (int i = 0; i < 2; i++) { ink.Clear(); Cfg.InkProbe = (t, p, box, _, alpha) => { if (alpha > 0.1f) ink.Add((t, new Rectangle(p, box))); }; Raylib.BeginDrawing(); g.DrawHudLayer(); Cfg.InkProbe = null; Raylib.EndDrawing(); } Hud.AnimPin = -1f;
                foreach (var n in ops) { Must(Hud.NodeBtns.Count(b => b.Id == n.Id) == 2, $"{at}: no card to click for mission {n.Mission}"); Must(ink.Any(t => t.s == $"+{n.Intel} INTEL") && ink.Any(t => t.s == Hud.OpRows(r, n)[0].say), $"{at}: a card does not say what it pays and who is there"); }
                foreach (var (id, b) in Hud.NodeBtns) Must(b.Y > 0 && b.Y + b.Height < Cfg.ScreenH - 8, $"{at}: a way on is off the screen"); var cards = Hud.NodeBtns.TakeLast(ops.Count).ToList(); foreach (var (id, b) in cards) foreach (var t in ink) Must(!Raylib.CheckCollisionRecs(t.r, b) || t.r.X >= b.X && t.r.X + t.r.Width <= b.X + b.Width && t.r.Y + t.r.Height <= b.Y + b.Height, $"{at}: '{t.s}' runs over the edge of a card");
                if (dead > 0) Must(ink.Any(t => t.s == "LOST" + (dead - 1)), $"{at}: the last one who fell is not there"); Must(ink.Any(t => t.s.StartsWith("+") && !t.s.Contains(' ')) == dead > 9, $"{at}: no word of those who do not fit"); if (met) Must(ink.Any(t => t.s == "NOX installed SCOPE"), $"{at}: the event left no word");
                float low = ink.Max(t => t.s == "DEBRIEF" || t.s.StartsWith("MISSION ") || t.s.StartsWith("TASKED") ? t.r.Y + t.r.Height : 0); Must(low > 0 && low <= Cfg.ScreenH - 16, $"{at}: the last line ends at {low:0}");
            }
            Cfg.UiScale = ui0;
            // ── (d) ──
            run.Report.Clear(); run.LastFailed = true; run.Report.Add("CAPTIVE LOST: no pay, no XP. One more lost ends the run"); all = Said(run); Must(all.Contains("FAILED") && all.Contains("One more lost ends the run"), "(d) a lost mission does not say what it costs"); Fits(run, "lost");
        }
        catch (Exception e) { fails.Add(e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("Sightline"))); }
        finally { Cfg.InkProbe = null; Hud.AnimPin = -1f; Cfg.UiScale = ui0; EndMoments = end0; Vision.Enabled = scan0; Cfg.SetBoard(w0, h0, t0); Hud.MousePin = pin0; Util.Reseed(0); }
        return fails.Count == 0 ? $"REPORTTEST: PASS ({days} cards, the highest {high:0} px, tightened {cuts} times at most)" : "REPORTTEST: FAIL " + string.Join(" | ", fails.Take(12));
    }
}
