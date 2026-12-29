using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Sightline;

// THE DOOR, tested (docs/ACTS.md section 4). SAVETEST runs SaveGame.ActFileSelfTest, METATEST runs Game.ActsSelfTest.
public static partial class SaveGame
{
    /// What an act does to the run's file: act 1's is as it was, act 2's is stamped so that an older build refuses it, and
    /// neither a newer file nor an act nobody knows is played as something else. The caller keeps the player's own save.
    static string ActFileSelfTest()
    {
        string bak = FilePath + ".bak"; string bakWas = File.Exists(bak) ? File.ReadAllText(bak) : null; bool door = Acts.Door;
        try
        {
            Run Make(int act) { var r = new Run { Act = act }; r.Start(); r.MapSeed = 424242; return r; }
            string text = Text(Make(1));
            if (text.Contains("\"Act\"") || !text.Contains("\"SchemaVersion\": 2")) return "act1FileChanged";
            if (FromText(text).Act != 1) return "act1Act";
            text = Text(Make(2));
            if (!text.Contains("\"Act\": 2") || !text.Contains("\"SchemaVersion\": 3")) return "act2NotStamped";
            if (FromText(text).Act != 2) return "act2Act";
            Save(Make(2));
            if (!Exists || ResumeAct != 2 || Load().Act != 2) return "act2SaveLoad";
            Acts.Door = false; if (Load().Act != 2) return "act2LostWithoutTheDoor"; Acts.Door = door;
            foreach (var (what, file) in new[] { ("act 9", text.Replace("\"Act\": 2", "\"Act\": 9")), ("act -1", text.Replace("\"Act\": 2", "\"Act\": -1")), ("schema 4", text.Replace("\"SchemaVersion\": 3", "\"SchemaVersion\": 4")) })
            {
                RetiredSaveNotice = null; File.WriteAllText(FilePath, file); InvalidateExistsCache();
                if (Exists || ResumeAct != 0) return "stillOffered:" + what;
                if (RetiredSaveNotice == null || !File.Exists(bak) || File.ReadAllText(bak) != file) return "refusedWithoutAWord:" + what;
            }
            return null;
        }
        catch (Exception e) { return "actFileException:" + e.GetType().Name; }
        finally
        {
            Acts.Door = door; RetiredSaveNotice = null; Delete();
            try { if (bakWas != null) WriteAtomic(bak, bakWas); else if (File.Exists(bak)) File.Delete(bak); } catch { }
        }
    }
}

public partial class Game
{
    /// Who may enter act 2, whose heat and record a win counts for, and that an act belongs to its run. Files are the caller's.
    static List<string> ActsSelfTest()
    {
        var fails = new List<string>(); void Must(bool ok, string what) { if (!ok) fails.Add("acts:" + what); }
        string mp = SaveGame.MetaPathPublic, sp = SaveGame.SavePathPublic;
        bool curve = BoardCurve, act2 = Storeys.Act2, door = Acts.Door, snaps = MissionSave.Enabled; int w = Cfg.GridW, h = Cfg.GridH, tile = Cfg.Tile;
        void Profile(string json) { SaveGame.Delete(); if (json == null) File.Delete(mp); else File.WriteAllText(mp, json); }
        Game Title() { var g = new Game { Phase = Phase.Intro }; g.EnsureMetaLoaded(); return g; }
        void Win(Game g) { g._run.Mission = Run.MaxMissions; g._run.AtBarracks = false; g.EnterBarracks(); }
        try
        {
            Storeys.Act2 = false; Acts.Door = true; BoardCurve = true; MissionSave.Enabled = true;
            // ── who may enter ──
            foreach (var (what, json, open) in new[]
            {
                ("a fresh profile", null, false), ("losses only", "{\"SchemaVersion\":2,\"TotalRuns\":7,\"BestMissions\":9}", false),
                ("a win", "{\"SchemaVersion\":2,\"TotalRuns\":7,\"TotalWins\":1,\"MaxHeat\":1}", true), ("a win at RECRUIT", "{\"SchemaVersion\":2,\"TotalRuns\":1,\"TotalWins\":1}", true),
                ("a profile from before the totals", "{\"MaxHeat\":3}", true),
            })
            {
                Profile(json); var g = Title();
                Must(g.ActIsOpen(2) == open, $"{what}: act 2 {(open ? "locked" : "open")}"); Must(g.PendingAct == 1, $"{what}: opens on act {g.PendingAct}");
                g.ActAct(2); Must(g.PendingAct == (open ? 2 : 1), $"{what}: the tab gave act {g.PendingAct}");
                g.ActAct(3); g.ActAct(0); Must(g.PendingAct == (open ? 2 : 1), "an act that is not there was chosen");
                g.StartMission(1); Must(g._run.Act == (open ? 2 : 1) && SaveGame.Load().Act == g._run.Act, $"{what}: the run is act {g._run.Act}");
                Must(Title().PendingAct == g._run.Act, "the title forgot the act last played");
                Must(g.ActIsOpen(2) == Codex_(g, "THE TOWER") && open == Codex_(g, "PORTER"), $"{what}: the manual says {(open ? "too little" : "too much")}");
            }
            // ── a heat and a record for each act ──
            Profile("{\"SchemaVersion\":2,\"TotalRuns\":4,\"TotalWins\":2,\"MaxHeat\":2,\"BestHeatWon\":1,\"BestMissions\":10}");
            {
                var g = Title(); g.PendingHeat = 2; g.ActAct(2); Must((g.PendingHeat, g.UnlockedHeat) == (0, 0), $"act 2 starts at heat {g.PendingHeat} of {g.UnlockedHeat}");
                Must(g.FirstActDial == (2, 2), "SKIRMISH and LAST STAND lost act 1's heat");
                g.ActAct(1); Must((g.PendingHeat, g.UnlockedHeat) == (2, 2), "act 1's dial did not come back"); g.ActAct(2);
                g.StartMission(1); Win(g);
                Must(g.Phase == Phase.Win && g.EndActOpened == 0, "a win in act 2 opened an act"); Must(SaveGame.LoadMetaHeat(2) == 1 && SaveGame.LoadMetaHeat() == 2, $"heat unlocked: act 1 {SaveGame.LoadMetaHeat()}, act 2 {SaveGame.LoadMetaHeat(2)}");
                Must(SaveGame.LoadActRecord(1) == (4, 2, 10, 1) && SaveGame.LoadActRecord(2) == (1, 1, 10, 0), $"records {SaveGame.LoadActRecord(1)} {SaveGame.LoadActRecord(2)}");
                g = Title(); g.StartMission(1); g.LoseRun("t", "t"); Must(g._run.Act == 2 && SaveGame.LoadActRecord(2).Runs == 2 && SaveGame.LoadMetaLossStreak() == 1, "a loss in act 2 was not counted");
            }
            // ── the first win opens it, and its button goes there ──
            Profile(null);
            {
                var g = Title(); g.StartMission(1); Win(g); Must(g.EndActOpened == 2 && g.PendingAct == 1, $"the first win opened {g.EndActOpened}");
                Must(g.NewAct == 2 && Title() is { NewAct: 2, PendingAct: 1 } t && !Hud.IntroCold(t), "after the first win the title does not say that act 2 is new");
                g.ActPrimary(); Must(g.Phase == Phase.Draft && g.PendingAct == 2, "the win card's button does not lead to act 2's draft");
                g.StartMission(1); Must(g._run.Act == 2 && g.EndActOpened == 0, "act 2's draft gave act " + g._run.Act); Must(Title().NewAct == 0, "act 2 is played and still new");
                g.SelectAct(1); g.StartMission(1); Win(g); Must(g.EndActOpened == 0, "act 2 opened twice");
            }
            // ── two runs in one process, and CONTINUE in the middle of a tower ──
            {
                var two = Title(); two.SelectAct(2); two.AutoPlay = true; int m = 3; do two.StartMission(++m); while (!Atlas.Tall && m < 9);
                Must(Atlas.Tall, "no tower in act 2"); int fr = 0;
                for (int k = 0; k < 3 && two.RunToCheckpoint(ref fr); k++) two.CheckpointIfDue();
                ulong was = two.RulesHash(); int turn = two._turnCount;
                var one = new Game { NoPersist = true }; one.StartMission(m); Must(one.Act == 1 && !Atlas.Tall, "act 2 leaked into the next run");
                var back = Title(); back.SelectAct(1); Must(back.ActIntro("continue"), "CONTINUE refused");
                Must(back.Act == 2 && Atlas.Tall && back.PendingAct == 2 && back._turnCount == turn && back.RulesHash() == was, $"CONTINUE came back as act {back.Act} turn {back._turnCount} of {turn}");
                Acts.Door = false; back = Title(); Must(!back.ActIsOpen(2) && back.PendingAct == 1, "SIGHTLINE_ACTDOOR=0 leaves the door open");
                Must(back.ActIntro("continue") && back.Act == 2 && Atlas.Tall, "without the door a saved tower is lost");
                back.StartMission(m); Must(back._run.Act == 1 && !Atlas.Tall, "without the door a new run is act 2"); Acts.Door = true;
                Storeys.Act2 = true; back = Title(); Must(back.PendingAct == 2, "SIGHTLINE_ACT=2 is not on the title"); SaveGame.Save(new Run { Mission = 1, Squad = one._run.Squad });
                Must(back.ActIntro("continue") && back.Act == 1, "SIGHTLINE_ACT=2 turned a saved act 1 run into act 2"); Storeys.Act2 = false;
            }
            // ── the other modes stay act 1 ──
            Profile("{\"TotalWins\":1,\"TotalRuns\":1}");
            foreach (var (what, begin) in new (string, Action<Game>)[] { ("LAST STAND", g => g.BeginEndless()), ("SKIRMISH", g => g.BeginSkirmish(Objective.Hack, 0)), ("DAILY", g => g.BeginDaily()), ("TRAINING", g => g.BeginTraining()) })
            { var g = Title(); g.SelectAct(2); begin(g); Must(g.Act == 1 && !Atlas.Tall, what + " became act 2"); }
        }
        catch (Exception e) { fails.Add("acts:exception " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault()); }
        finally
        {
            SaveGame.Delete(); (Storeys.Act2, Acts.Door, BoardCurve, MissionSave.Enabled) = (act2, door, curve, snaps); Codex.Towers = false;
            Cfg.SetBoard(w, h, tile); Atlas.Clear(); Vision.Enabled = false;
        }
        return fails;
        static bool Codex_(Game g, string title) { g.BeginCodex(); bool has = g.CodexCats.Any(c => c.Entries.Any(e => e.Title == title)); g.CodexCats = null; return has; }
    }
}
