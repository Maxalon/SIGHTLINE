using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_XPTEST: who is paid, for what, and once. Red: SIGHTLINE_XP=kills.
    public static string XpSelfTest()
    {
        var fails = new List<string>(); bool track = Run.RankTrack;
        try
        {
            Game Stage(Objective o, int m = 4) => StageMission("greedy", m, 88000 + m, o);
            // (A) everyone with a hand in a kill is paid, nobody else, and never past the cap
            {
                var g = Stage(Objective.Eliminate);
                var men = g.Players.Where(p => !p.IsVip).ToList();
                var foes = g.Enemies.Where(e => e.Cls != "ELITE").ToList();
                g.XpTouch(men[0], foes[0]); g.XpTouch(men[1], foes[0]); g.XpTouch(men[0], foes[0]);
                foes[0].Hp = 0; g.KillUnit(foes[0]);
                if (g._xpFight.GetValueOrDefault(men[0]) != 1 || g._xpFight.GetValueOrDefault(men[1]) != 1 || g._xpFight.ContainsKey(men[2])) fails.Add("A:shared kill");
                g.XpTouch(men[2], foes[1]); g._hands.Clear();   // what StartPlayerTurn does
                foes[1].Hp = 0; g.KillUnit(foes[1]);
                if (g._xpFight.ContainsKey(men[2])) fails.Add("A:last round's hand still counts");
                foes[2].Cls = "ELITE"; g.XpTouch(men[2], foes[2]); foes[2].Hp = 0; g.KillUnit(foes[2]);
                if (g._xpFight.GetValueOrDefault(men[2]) != Xp.EliteKill) fails.Add("A:elite");
                for (int i = 0; i < 9; i++) { var e = new Unit { Team = Team.Enemy, Cls = "GRUNT" }; g.XpTouch(men[0], e); g.XpFoeDown(e); g.XpAct(men[0]); }
                if (g._xpFight[men[0]] != Xp.FightCap || g._xpActs[men[0]] != Xp.ActCap) fails.Add("A:cap");
            }
            // (B) the real verbs report themselves: a mark, a shot, a hack
            {
                var g = Stage(Objective.Hack);
                var men = g.Players.Where(p => !p.IsVip).ToList(); var u = men[0]; var e = g.Enemies[0];
                g.Phase = Phase.PlayerTurn; g.SquadConcealed = false; u.Cls = "SHARPSHOOTER"; u.BeginTurn(); u.AbilityCd = 0;
                e.X = u.X + 1; e.Y = u.Y;
                g.IssueMark(u, e);
                if (!g._hands.TryGetValue(e, out var h) || !h.Contains(u)) fails.Add("B:a mark is not a hand in the kill");
                e.Hp = e.MaxHp = 30; g._hands.Clear();
                var odds = Combat.ComputeOdds(g.Grid, u, e);
                var shot = new ShotAnim(u, e, new ShotResult { Hit = true, Damage = 2, Odds = odds }); g.Enqueue(shot, Team.Player);
                for (int i = 0; i < 300 && g._anims.Count > 0; i++) g.Update(1f / 30f);
                if (!g._hands.TryGetValue(e, out h) || !h.Contains(u)) fails.Add("B:a hit is not a hand in the kill");
                g._anims.Clear(); g.Phase = Phase.PlayerTurn; u.Alive = true; u.BeginTurn();
                u.X = g.Terminal.x; u.Y = g.Terminal.y; g.Selected = u; g.HackedThisTurn = false;
                g.DoHack();
                if (g._xpActs.GetValueOrDefault(u) != Xp.Act) fails.Add("B:a hack step is unpaid");
            }
            // (C) the debrief pays the deployed, the bench and nobody twice, and says where it came from
            {
                var g = Stage(Objective.Eliminate, 1);
                var bench = Mission.MakeRecruit(g._run.TakenCallsigns()); bench.Benched = true; g._run.Squad.Add(bench);
                g._run.CurrentNode.Kind = NodeKind.Elite; g.Secondary = SecondaryKind.NoLosses;
                var men = g.Players.Where(p => !p.IsVip).ToList();
                g.XpAct(men[1]); g._xpFight[men[2]] = 3;
                foreach (var e in g.Enemies) { e.Hp = 0; e.Alive = false; }
                g.EnterBarracks();
                int all = Xp.Mission + Xp.Bonus + Xp.EliteNode;
                if (men[0].Xp != all || men[1].Xp != all + Xp.Act || men[2].Xp != all + 3 || bench.Xp != Xp.Bench)
                    fails.Add($"C:paid {men[0].Xp}/{men[1].Xp}/{men[2].Xp}/bench {bench.Xp}");
                if (men.Any(u => u.XpLast == null || u.XpLast.Sum() != u.Xp)) fails.Add("C:the sources do not add up to the pay");
                if (Xp.Sources(men[2]) != "mission 15  bonus 8  fight 3" || Xp.Sources(bench) != "bench 8") fails.Add("C:sources read '" + Xp.Sources(men[2]) + "'");
                if (men.Any(u => u.Rank < 1) || bench.Rank != 0) fails.Add("C:one cleared mission is a rank for whoever was there");
            }
            // (D) a replacement joins at half the best, ranks at once, and no pick of its backlog is wasted
            // (on the old track, where a backlog is several perk offers dealt at once)
            {
                Run.RankTrack = false;
                var run = new Run { Mission = 6 }; run.Squad.Clear();
                foreach (int x in new[] { 118, 60 }) run.Squad.Add(new Unit { Name = "S" + x, Cls = "GUNNER", Team = Team.Player, Alive = true, Hp = 9, MaxHp = 9, Xp = x, Rank = x > 100 ? 5 : 3, Weapon = Weapon.Make(WeaponKind.Lmg) });
                run.DebriefSurvivors();
                var rec = run.Squad.Find(u => !u.Name.StartsWith("S1") && !u.Name.StartsWith("S6"));
                if (rec == null || rec.Xp != 59 || rec.Rank != 3) fails.Add($"D:recruit {rec?.Xp} xp rank {rec?.Rank}");
                var g = Stage(Objective.Eliminate); g._run = run;
                int guard = 0;
                while (run.PendingPerks.Count > 0 && guard++ < 40)
                {
                    var o = run.PendingPerks[0];
                    if (o.Unit.Perks.Contains(o.A) || o.Unit.Perks.Contains(o.B)) fails.Add($"D:{o.Unit.Name} is offered what it already has");
                    int n = o.Unit.Perks.Count; g.ChoosePerk(0);
                    if (o.Unit.Perks.Count != n + 1) fails.Add("D:a pick was lost");
                }
                run.Squad.Clear(); if (run.BestXp(5) != 5 * Xp.Mission) fails.Add("D:nobody left to measure by");
            }
        }
        catch (Exception ex) { fails.Add("threw " + ex); }
        finally { Run.RankTrack = track; }
        return fails.Count == 0 ? "XPTEST: PASS" : "XPTEST: FAIL " + string.Join(" | ", fails.Distinct().Take(12));
    }

    /// Harness hook (screenshot only): SIGHTLINE_DEBRIEFSHOT=<mission>[:shop|pick|loss|report|long], or file:<a save made in the barracks>. The squad as it stands
    /// after winning that mission, through the real pay, debrief and picks.
    public void DebugDebrief(string spec)
    {
        if (spec.StartsWith("file:")) { _run = SaveGame.FromText(System.IO.File.ReadAllText(spec[5..])); _run.AtBarracks = false; OpenBarracks(); _reportOpen = true; return; }
        var part = (spec ?? "").Split(':'); int.TryParse(part[0], out int m); m = Math.Clamp(m, 1, Run.MaxMissions - 1);
        var r = new Random(7);
        void Resolve()
        {
            for (int i = 0; i < 80 && _run.PendingPerks.Count > 0; i++) ChoosePerk(0);
            for (int i = 0; i < 80 && _run.PendingSpecs.Count > 0; i++) ChooseSpec(i % 2);
        }
        void Work()
        {
            foreach (var u in _run.Squad.Where(u => !u.Benched))
            { int k = r.Next(4); u.Kills += k; _xpFight[u] = Math.Min(Xp.FightCap, k + r.Next(2)); if (r.Next(3) == 0) XpAct(u); }
        }
        for (int k = 1; k < m; k++) { _run.Mission = k; Work(); PayMissionXp(); _run.DebriefSurvivors(); Resolve(); }
        SetupMission(m);
        Work(); Secondary = SecondaryKind.NoLosses;
        if (Players.Count > 0) Players[0].Hp = 2;
        bool loss = part.Length > 1 && part[1] == "loss";      // ":loss" = somebody fell with their gear on
        if (loss)
        {
            var u = Players[1];
            Gear.Put(u, GearSlot.ModA, UpId.Scope); Gear.Put(u, GearSlot.Rig, UpId.Plating); Gear.Put(u, GearSlot.UtilA, UpId.Smoke);
            u.WasDownedThisMission = true; u.Hp = 0; KillUnit(u);
        }
        foreach (var e in Enemies) { e.Hp = 0; e.Alive = false; }
        EnterBarracks();
        _shopDone = part.Length < 2 || part[1] != "shop";
        if (part.Length < 2 || loss) { Resolve(); _run.BoonOffer.Clear(); }
        if (part.Length > 1 && part[1] is "report" or "long")       // ":report" = the card before the shop on the best of days; ":long" = the same day over the map
        {
            foreach (var (u, i) in _run.Squad.Take(6).Select((u, i) => (u, i)))
                _run.Report.AddRange(new[] { $"{u.Name} is now known as \"NOMAD\"", $"{u.Name} earned KILLER INSTINCT  (a multi-kill turn)", $"{u.Name} earned VENGEFUL  (a kill after a squadmate fell)", $"{u.Name} promoted to CAPTAIN  (learned CERTAIN SHOT)" });
            _run.Squad[0].Scars.Add(Scar.BurnScarred); _run.Squad[1].Scars.AddRange(new[] { Scar.Vendetta, Scar.ShellShocked }); _run.Squad[2].Scars.Add(Scar.Vendetta);      // two REHAB chips to point at, and a scar nobody is asked to pay for
            _reportOpen = part[1] == "report"; if (!_reportOpen) { Resolve(); _run.BoonOffer.Clear(); }
        }
    }
}
