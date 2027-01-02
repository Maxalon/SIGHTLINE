using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// The legs of TUTTEST about src/Game.Lessons.cs: driven as the player drives it, by what stands on the board and by the clock.
public partial class Game
{
    static void LessonLegs(List<string> fails)
    {
        const float Dt = 1f / 30f;
        bool scan = Vision.Enabled; Vision.Enabled = true;      // as the player has it: what nobody sees is no use to a lesson
        try { Legs(); } finally { Vision.Enabled = scan; }
        void Legs() {
        void Must(bool ok, string why) { if (!ok) fails.Add(why); }
        void See(Game g) { Vision.Reset(g.Grid); Vision.Refresh(g.Grid, g.Players); g.RefreshContacts(); }
        Game Strip() { var g = new Game { NoPersist = true }; g.StartMission(1); g.OpenLessons(0); g._teaching = true; g._tutPending = false; g.BriefLines = null; foreach (var p in g.Players) p.ActionsLeft = 2; foreach (var e in g.Enemies) e.Alive = false; See(g); return g; }
        void Read(Game g, float s) { for (float t = 0; t < s; t += Dt) { g.UpdateTutorial(Dt); g.UpdateTraining(Dt); } }
        void Until(Game g, string code) { for (float t = 0; t < 60f && Up(g) != code; t += Dt) { g.UpdateTutorial(Dt); g.UpdateTraining(Dt); } }
        string Up(Game g) => g.Mode == GameMode.Training ? g.TrainStep < 0 ? "-" : TrainLessons[g.TrainStep].Code : g.TutStep < 0 ? "-" : TutLessons[g.TutStep].Code;
        // one hostile in the open, four tiles in front of the first soldier, and nobody else in the picture
        void Meet(Game g)
        {
            var p = g.Players[0]; var e = g.Enemies[0];
            for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) g.Grid.Tiles[x, y] = TileType.Floor;
            for (int i = 0; i < g.Players.Count; i++) { g.Players[i].X = 2; g.Players[i].Y = 2 + i; g.Players[i].SyncPos(); g.Players[i].ActionsLeft = 2; }
            foreach (var o in g.Enemies) { o.X = g.Grid.W - 1; o.Y = g.Grid.H - 1; o.Alive = false; }
            e.Alive = true; e.X = 6; e.Y = 2; e.SyncPos(); e.Alert = AlertLevel.Alert; See(g);
        }

        // ---- the report: moved and fired under the first card, unread. Neither is ticked off, and FIRE is what comes, with FIRE on the bar
        {
            var g = Strip(); g.UpdateTutorial(Dt); Must(Up(g) == "MOVE", "first card: " + Up(g));
            Must(g.VerbStagingActive && !g.VerbRevealed("shoot") && g.VerbRevealed("overwatch") && g.VerbRevealed("stabilize"), "the bar before contact");
            g._tutMoved = true; Read(g, 1f); Must(Up(g) == "MOVE" && !g.Knows(TutStepMove), "MOVE over after a second");
            g.SquadConcealed = false; Meet(g); g._tutShot = true;
            g.UpdateTutorial(Dt); Must(Up(g) == "FIRE", "a hostile in sight and a shot: " + Up(g));
            Must(g.VerbRevealed("shoot") && g.VerbRevealed("grenade") && !g.VerbStagingActive, "FIRE withheld with a shot");
            Must(!g.TutorialText.Contains("Click a hostile") && g.TutorialText.Contains("FLANKED") && g.TutorialText.Contains($"{SnapAim} aim"), "a shot fired unread: " + g.TutorialText);
            string said = g.TutorialText; Until(g, "MOVE"); Must(g.Knows(TutStepFire) && said.Split(' ').Length < 60, "FIRE never over");
            Must(Up(g) == "MOVE", "the card put aside did not come back: " + Up(g)); Read(g, 60f); Must(Up(g) != "OVERWATCH", "OVERWATCH while somebody has a shot");
            foreach (var e in g.Enemies) e.Alive = false;
            Read(g, 60f); Must(g.Knows(TutStepMove) && Up(g) == "OVERWATCH", "nobody to shoot at: " + Up(g)); Must(g.VerbRevealed("shoot"), "the bar shrank again");
            Must(g.LessonVerb == "overwatch", "the bright verb: " + g.LessonVerb);
        }
        // ---- FIRE came when the last action was gone: it is still there in the next turn, when it can be done
        {
            var g = Strip(); g.SquadConcealed = false; Meet(g); g.UpdateTutorial(Dt); Must(Up(g) == "FIRE", "no FIRE to begin with: " + Up(g)); foreach (var p in g.Players) p.ActionsLeft = 0; Read(g, 60f);
            g._turnCount++; foreach (var p in g.Players) p.ActionsLeft = 2; Read(g, 1f); Must(Up(g) == "FIRE" && !g.Knows(TutStepFire), "FIRE is over before anybody could: " + Up(g)); g._turnCount++; Read(g, 1f); Must(g.Knows(TutStepFire), "FIRE stays for ever");
        }
        // ---- in a fight one tip a turn, and none under a strike, but for what cannot wait
        {
            var g = Strip(); g._teaching = false; g.SquadConcealed = false; Meet(g); g.Selected = g.Players[0]; g._tutOver = true; var two = g.Enemies[1]; (two.Alive, two.X, two.Y, two.Alert) = (true, 6, 3, AlertLevel.Alert); two.SyncPos(); See(g); var first = g.NextTip(_ => false); Must(first != null && first.Prio > TipUrgent && g.AwakeInSight, "tips: vacuous, " + first?.Code);
            g._tipTurn = g._turnCount; Must(g.NextTip(_ => false) == null, "a second tip in the same turn of a fight: " + g.NextTip(_ => false)?.Code); g.Players[1].Ammo = 0; Must(g.NextTip(_ => false)?.Code == "RELOAD", "what cannot wait has to"); Must(g.TipHead(g.NextTip(_ => false)).EndsWith(": " + g.Players[1].Name), "a tip about somebody who is not selected names them: " + g.TipHead(g.NextTip(_ => false))); g.Players[1].Ammo = 1; g._turnCount++; Must(g.NextTip(_ => false) == first, "no tip in the next turn");
            var gun = g.Enemies[0]; g.CallStrike(gun, g.Players[0].X, g.Players[0].Y, SiegeFuse); Must(g.StrikeAsks != null, "tips: no strike"); Must(g.NextTip(_ => false) == null, "a tip while shells are about to fall: " + g.NextTip(_ => false)?.Code);
        }
        // ---- HUNKER is the answer when there is no other: not with a second shot worth taking, not with cover in reach
        {
            var hunker = FieldTips.First(t => t.Code == "HUNKER"); var g = Strip(); g._teaching = false; g.SquadConcealed = false; Meet(g); var p = g.Selected = g.Players[0]; p.FiredThisTurn = true; p.ActionsLeft = 1; g.RecomputeMoveCost();
            Must(g.AnyShot(40, p, again: true) && !g.AnyShot(40, p), "HUNKER: vacuous"); Must(!hunker.When(g), "HUNKER beside a good second shot");
            p.Ammo = 0; Must(hunker.When(g), "HUNKER never comes"); g.Grid.Tiles[2, 6] = TileType.HighCover; g.RecomputeMoveCost(); Must(!hunker.When(g), "HUNKER with cover in reach");
        }
        // ---- a card lies on nobody and nothing it need not lie on, moves once at most, and does not tell of a hostile nobody has seen
        {
            var g = Strip(); Meet(g); g._turnCount = 40; g.CachePresent = false; View3D.Observe(g); var e = g.Enemies[0]; var on = View3D.MarkerAt(g.Grid, e, g.Cam3D).Bounds; var off = new Raylib_cs.Rectangle(-900, -900, 5, 5);
            Must(Hud.TipGoesHigh(g, "a", on, off, false), "card: on the hostile"); Must(Hud.TipGoesHigh(g, "a", off, on, false), "card: moved while the picture did"); Must(!Hud.TipGoesHigh(g, "a", off, on, true), "card: stays on the hostile"); Must(!Hud.TipGoesHigh(g, "a", on, off, true), "card: moved twice");
            g.CachePresent = true; (g.CacheX, g.CacheY) = (9, 9); Vision.Tile[9, 9] = Vision.Visible; Must(View3D.Wanted(g).Any(b => b.what == "INTEL"), "card: no INTEL"); Must(Hud.TipGoesHigh(g, "b", View3D.PlaceBox(g, 9, 9), off, false), "card: on the INTEL"); g.CachePresent = false;
            Vision.Reset(g.Grid); Vision.Contacts.Clear(); Must(!Vision.Shows(e), "card: the hostile is seen"); foreach (var p in g.Players) p.Alive = false; Must(!Hud.TipGoesHigh(g, "c", on, off, true), "card: gives away a hostile nobody has seen");
        }
        // ---- nothing that was not read counts, whatever ends: a turn ended at once teaches nothing
        {
            var g = Strip(); g.UpdateTutorial(Dt);
            for (int i = 0; i < 4; i++) { g.DebugEndTurnTutorial(); g.UpdateTutorial(Dt); }
            Must(Up(g) == "MOVE" && g._lessonsKnown == 0, "learned by ending turns unread: " + g._lessonsKnown);
            Read(g, 60f); Must(g.Knows(TutStepMove), "read, turns up, still there"); Must(g.Knows(TutStepConceal), "HIDING not told to a squad that hides");
            Must(g.OnboardingActive, "over before FIRE"); g.CloseTutorial(true); Must(g.TutStep == -1 && !g.OnboardingActive, "open after the mission");
        }
        // ---- found before HIDING was read: the last card says it
        {
            var g = Strip(); g.SquadConcealed = false; g._lessonsKnown = 1 << TutStepMove | 1 << TutStepOverwatch | 1 << TutStepFire; g.UpdateTutorial(Dt);
            Must(Up(g) == "DONE" && g.TutorialText.Contains("AMBUSH"), "the last card: " + g.TutorialText); Read(g, 60f); Must(g.TutStep == -1 && !g._teaching, "the last card stays");
        }
        // ---- mission 2 is taught what mission 1 did not come to, and its bar is whole
        {
            var g = new Game { NoPersist = true }; g.StartMission(2); g.ShowTutorialStep(TutStepOverwatch); Must(!g.VerbStagingActive && g.VerbRevealed("hunker"), "mission 2 hides verbs");
        }
        // ---- the drill, as somebody plays it who does each thing when told to
        {
            var g = new Game { NoPersist = true }; g.BeginTraining(); foreach (var p in g.Players) p.ActionsLeft = 2; See(g);
            void Next(string code) { Until(g, code); Must(Up(g) == code, $"drill: {Up(g)}, not {code}"); }
            Must(Up(g) == "MOVE" && !g.VerbRevealed("shoot"), "drill opens"); g._tutMoved = true; Next("COVER");
            var a = g.Players[0]; a.X = 5; a.Y = 4; a.SyncPos(); See(g); Next("FLANK");
            Must(g.TutorialText == null && !g.VerbRevealed("shoot"), "drill: the bar is whole with nobody in sight");
            a.X = 12; a.Y = 1; a.SyncPos(); a.ActionsLeft = 2; See(g); Must(g.AnySoldierHasFlankingShot(), "drill: (12,1) is no flank"); Next("FIRE"); Must(g.VerbRevealed("shoot"), "drill: FIRE withheld");
            g._tutShot = true; g.SquadConcealed = false; Next("GRENADE"); g._tutGrenade = true; Next("ABILITY"); g._tutAbility = true;
            Read(g, 60f); Must(Up(g) != "OVERWATCH", "drill: a trap with two hostiles to shoot at");
            foreach (var p in g.Players) p.FiredThisTurn = true; Next("OVERWATCH"); g._tutOver = true; Next("CLEAR"); Read(g, 60f); Must(Up(g) == "-", "drill: the last card stays");
            // as it goes in a fight: one of them has fired and has an action left; and with one target left the last card does not wait for the rest
            g = new Game { NoPersist = true }; g.BeginTraining(); g.SquadConcealed = false; g._lessonsKnown = 63; g.TrainStep = -1; foreach (var p in g.Players) { p.ActionsLeft = 1; p.FiredThisTurn = false; }
            a = g.Players[0]; a.X = 12; a.Y = 1; a.SyncPos(); See(g); Must(g.AnyShot(40), "drill: stage"); Read(g, 1f); Must(Up(g) == "-", "drill: no watch while a shot is there: " + Up(g));
            a.FiredThisTurn = true; Read(g, 1f); Must(Up(g) == "OVERWATCH", "drill: fired, an action left, and no word of the watch: " + Up(g));
            g._lessonsKnown = 127; g._lessonsKnown &= ~(1 << 5); g.TrainStep = -1; foreach (var p in g.Players) p.AbilityCd = 3; foreach (var e in g.Enemies.Skip(1)) e.Alive = false; Next("CLEAR");
            g = new Game { NoPersist = true }; g.BeginTraining(); See(g); g.ToggleShowAllVerbs(); Must(!g.VerbStagingActive && g.OnboardingActive && g.VerbRevealed("hunker"), "SHOW ALL"); g.ToggleShowAllVerbs(); Must(g.VerbStagingActive, "SHOW ALL off");
            var u = g.Players[0]; u.Cls = "SHARPSHOOTER"; u.Rank = 1; g.ArmVerb("mark"); Must(!g._tutAbility, "drill: an ability counts when it is armed");
        }
        // ---- what is said of a second shot is what a second shot is
        Must(new[] { TutLessons[TutStepFire], TrainLessons[3] }.All(l => l.Text(new Game { NoPersist = true }).Contains("RUSHED")) && Hud.VerbHelp("shoot").Contains($"{SnapAim} aim") && !Hud.VerbHelp("shoot").Contains("one shot"), "one shot a turn is still said");
        // ---- words nobody has explained, and why a mission ended
        {
            string first = Voice.FactionBriefLine(Faction.None); Must(!first.Contains("pod") && !first.Contains("rule"), "mission 1's briefing: " + first);
            var r = new Run(); r.Start(); r.Report.Clear(); r.Report.Add("FIELD CLEARED: no hostile is left"); r.Report.Add($"KIA  {r.Squad[0].Name}"); var rows = Hud.ReportRows(r);
            Must(rows[0].StartsWith("FIELD CLEARED"), "the debrief begins with " + rows[0]); r.Report.RemoveAt(1); Must(Hud.ReportRows(r)[0].StartsWith("FIELD CLEARED"), "nobody lost: the debrief begins with " + Hud.ReportRows(r)[0]);
            foreach (var u in r.Squad) u.Ups.Clear(); Must(!Specialist.Begun(r), "SPECIALIST before anybody has a piece"); r.Squad[1].Ups.Add(UpId.Brace); Must(!Specialist.On || Specialist.Begun(r), "SPECIALIST never explained");
            r.Report.Clear(); var s = r.Squad.First(u => u.Cls == "ASSAULT"); s.Rank = Gear.UtilRank; r.TakeRank(s); Must(r.Report.Any(l => l.Contains("now carries FLASH [6]")), "the item arrives unannounced: " + string.Join(" / ", r.Report));
        }
        // ---- a tip stands as long as it takes to read, and the march's comes in the first turn
        foreach (var t in FieldTips) Must(t.Text.Split(' ').Length <= 60, $"tip {t.Code}: {t.Text.Split(' ').Length} words");
        {
            bool curve = BoardCurve; var (w, h) = (Cfg.GridW, Cfg.GridH);
            try
            {
                BoardCurve = true; var g = new Game { NoPersist = true }; g.StartMission(4); g.Selected = g.Players[0];
                Must(BigBoard && FieldTips.First(t => t.Code == "MARCH").When(g), $"MARCH does not come in turn {g._turnCount}"); Must(!g.TipsAllowed || g.BriefLines == null, "a tip over the briefing");
                Must(ClearingEnds(Objective.Sabotage, 4) && !ClearingEnds(Objective.Sabotage, 2) && !ClearingEnds(Objective.Rescue, 4) && Hud.ObjClassLineForTest(Objective.Sabotage, true) == "TASKED - do the task, or clear the field", "what the map says ends a sabotage");
            }
            finally { BoardCurve = curve; Cfg.SetBoard(w, h); }
        }
        }
    }
}
