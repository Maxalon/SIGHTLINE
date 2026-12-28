using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_RANKTEST: a rookie has no dead button, each rank gives what the track says, and a
    /// rank that gives nothing says nothing. Red: SIGHTLINE_RANKTRACK=0.
    public static string RankTrackSelfTest()
    {
        var fails = new List<string>(); int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile;
        try
        {
            string[] classes = { "ASSAULT", "RANGER", "SHARPSHOOTER", "GUNNER", "CORPSMAN" };
            Unit Mk(string cls, int xp, int rank = 0) => new Unit { Name = "T" + cls[0] + cls[1] + xp, Cls = cls, Team = Team.Player, Alive = true, Hp = 9, MaxHp = 9, Aim = 60, Mobility = 6, Xp = xp, Rank = rank, Weapon = Weapon.Make(WeaponKind.Rifle) };

            // (A) mission 1 as a player starts it: no signature on the bar, in the hand or on the hotkey
            var g = new Game { NoPersist = true }; g.StartMission(1);
            while (g._anims.Count > 0) g._anims.Clear();
            g.Phase = Phase.PlayerTurn;
            foreach (var cls in classes)
            {
                var u = g.Players.First(p => !p.IsVip); u.Cls = cls; u.BeginTurn(); g.Selected = u; u.Rank = 0;
                g.TutStep = -1; g._tutPending = false;
                if (u.Ability != AbilityKind.None || g.CanAbility(u)) fails.Add($"A:a rookie {cls} has {u.Ability}");
                if (Hud.ProbeActionBar(g).Any(b => b.Id == "ability")) fails.Add($"A:a rookie {cls} sees the button");
                int acts = u.ActionsLeft; g.DoAbility();
                if (u.ActionsLeft != acts || g.Arming != null || u.Slipstreaming) fails.Add($"A:[5] does something for a rookie {cls}");
                u.Rank = 1;
                if (u.Ability != Unit.AbilityKindFor(cls) || !Hud.ProbeActionBar(g).Any(b => b.Id == "ability")) fails.Add($"A:a SQUADDIE {cls} has no signature");
                u.Rank = 0;
            }
            // (B) outside a campaign's first mission nobody is a rookie
            {
                var s = new Game { NoPersist = true }; s.StartMission(3);
                if (s.Players.Any(p => !p.IsVip && !p.HasSignature)) fails.Add("B:mission 3 with rookies");
                var e = new Game { NoPersist = true }; e.BeginEndless();
                if (e.Players.Any(p => !p.IsVip && !p.HasSignature)) fails.Add("B:LAST STAND with rookies");
                var t = new Game { NoPersist = true }; t.BeginTraining();
                if (t.Players.Any(p => !p.IsVip && !p.HasSignature)) fails.Add("B:the drill teaches a verb its recruits lack");
            }
            // (C) the whole track, rank by rank
            foreach (var cls in classes)
            {
                var run = new Run { Mission = 5 }; run.Squad.Clear();
                var u = Mk(cls, 0); run.Squad.Add(u);
                for (int r = 1; r < Run.Ranks.Length; r++)
                {
                    u.Xp = Xp.Need[r]; run.Report.Clear(); run.PendingPerks.Clear(); run.PendingSpecs.Clear();
                    run.PromoteEligible(u);
                    if (u.Rank != r) { fails.Add($"C:{cls} rank {u.Rank} at {u.Xp} xp"); break; }
                    string gift = Run.RankGift(r, cls);
                    if ((run.PendingPerks.Count == 1) != (gift == "perk") || (run.PendingSpecs.Count == 1) != (gift is "fork" or "second ability") || run.PendingSpecs.Any(o => o.IsVerb) != (gift == "second ability")) fails.Add($"C:{cls} at {Run.Ranks[r]}: {run.PendingPerks.Count} perks, {run.PendingSpecs.Count} forks");
                    if (gift == null && (run.Report.Count != 1 || run.Report[0].Contains('('))) fails.Add($"C:{Run.Ranks[r]} promises something: {string.Join("/", run.Report)}");
                    if (gift == "signature" && !run.Report[0].Contains(u.AbilityName)) fails.Add("C:the new verb is not named");
                    if (gift == "perk")
                    {
                        var o = run.PendingPerks[0]; var hand = new[] { o.A, o.B, o.C };
                        if (!o.HasC || hand.Distinct().Count() != 3 || hand.Any(u.Perks.Contains)) fails.Add($"C:{cls} hand {string.Join("/", hand)}");
                        // or it is the partner that Synergy.LeadPick puts in its place
                        if ((Tags.Of(o.C) & Run.OwnedTags(u)) == 0 && Synergy.Partners(Synergy.Owned(run), UpIds.Of(o.C), u).Count == 0) fails.Add($"C:{cls}: {o.C} shares nothing");
                        Run.ApplyPerk(u, o.C);
                    }
                    if (gift == "fork") u.Spec = run.PendingSpecs[0].A;
                    if (gift == "second ability") u.Ups.Add(run.PendingSpecs[0].VB);
                    if (gift == "capstone" && (u.Capstone == UpId.None || !run.Report[0].Contains(Upgrades.Of(u.Capstone).Name))) fails.Add($"C:{cls} has no capstone at {Run.Ranks[r]}");
                    if (u.Verb2 != UpId.None && r < Run.VerbRank || u.Capstone != UpId.None && r < Run.CapstoneRank) fails.Add($"C:{cls} is ahead of the track at {Run.Ranks[r]}");
                }
                if (u.Perks.Count != 3) fails.Add($"C:{cls} ends with {u.Perks.Count} perks");
                // the cap: one more from a bonus, then the soldier is out of every offer
                run.PendingPerks.Clear();
                run.TryQueueBonusPerk("t");
                if (run.PendingPerks.Count != 1 || run.TryQueueBonusPerk("t")) fails.Add("C:two bonus perks for one free place");
                if (run.PendingPerks.Count > 0 && !run.BonusPerkCandidates(run.PendingPerks[0]).Contains(u)) fails.Add("C:the picker hides the soldier who holds the offer");
                run.PendingPerks.Clear();
                if (!run.BonusPerkCandidates().Contains(u)) fails.Add("C:no room for the bonus perk");
                Run.ApplyPerk(u, PerkDef.All.First(p => !u.Perks.Contains(p)));
                if (run.BonusPerkCandidates().Contains(u) || run.TryQueueBonusPerk("t")) fails.Add("C:a fifth perk was offered");
            }
            // (C2) GUARDIAN is no card for a SENTINEL, and putting another in its place takes no draw
            {
                int swapped = 0;
                for (int seed = 0; seed < 60; seed++)
                {
                    (string, int) Deal(bool on)
                    {
                        Run.NoDeadPerk = on; Util.Reseed(900 + seed);
                        var run = new Run { Mission = 5 }; run.Squad.Clear(); var u = Mk("SNIPER", 3); u.Name = "S" + seed; u.Spec = Spec.Sentinel; run.Squad.Add(u);
                        run.TryQueueBonusPerk("t"); var o = run.PendingPerks[0]; var o2 = Run.MakePerkOffer(u);
                        return ($"{o.A},{o.B},{(o.HasC ? o.C : null)},{o2.A},{o2.B},{(o2.HasC ? o2.C : null)}", Util.Rng.Next());
                    }
                    var was = Deal(false); var now = Deal(true);
                    if (was.Item2 != now.Item2) { fails.Add("C2:the swap moves the dice"); break; }
                    if (now.Item1.Split(',').Contains("Guardian")) { fails.Add("C2:GUARDIAN offered to a SENTINEL"); break; }
                    if (was.Item1.Split(',').Contains("Guardian")) swapped++; else if (was.Item1 != now.Item1) { fails.Add("C2:another card changed"); break; }
                }
                Run.NoDeadPerk = true; if (swapped == 0) fails.Add("C2:vacuous, never dealt");
                var r = new Run { Mission = 5 }; r.Squad.Clear(); var full = Mk("GUNNER", 3); full.Name = "FULL"; foreach (var p in PerkDef.All.Take(Run.TalentCap)) full.Perks.Add(p); var free = Mk("GUNNER", 3); free.Name = "FREE"; r.Squad.Add(full); r.Squad.Add(free);
                r.TryQueueBonusPerk("t"); if (r.NoRoomLine(r.PendingPerks[0]) is not { } line || !line.Contains("FULL") || line.Contains("FREE")) fails.Add("C2:nobody says who has no room");
            }
            // (C3) a GUARDIAN who becomes a SENTINEL has it built in: the perk is given back as a pick of another, without a draw
            {
                Run.NoDeadPerk = true;
                foreach (int pick in new[] { 0, 1 }) for (int seed = 0; seed < 30; seed++)
                {
                    var ga = new Game { NoPersist = true }; ga._run = new Run { Mission = 5 }; ga._run.Squad.Clear(); var u = Mk("SHARPSHOOTER", 0, 2); u.Name = "S" + seed; u.Perks.Clear(); u.Perks.Add(Perk.LockOn); u.Perks.Add(Perk.Guardian); ga._run.Squad.Add(u);
                    ga._run.PendingSpecs.Add(new SpecOffer { Unit = u, A = Spec.Sentinel, B = Spec.Headhunter }); string card = Specialist.Card(ga._run, UpId.Sentinel, u); if (card != null && !card.Contains("1/")) fails.Add($"C3:the card counts GUARDIAN and SENTINEL: {card}"); Util.Reseed(700 + seed); int next = Util.Rng.Next(); Util.Reseed(700 + seed);
                    ga.ChooseSpec(pick); var got = ga._run.PendingPerks; bool freed = pick == 0;
                    if (Util.Rng.Next() != next) { fails.Add("C3:the fork moves the dice"); break; }
                    if (u.Perks.Contains(Perk.Guardian) == freed || !u.Perks.Contains(Perk.LockOn) || got.Count != (freed ? 1 : 0)) { fails.Add($"C3:fork {pick}: GUARDIAN {u.Perks.Contains(Perk.Guardian)}, {got.Count} picks"); break; }
                    if (freed && (got[0].Unit != u || got[0].Bonus || got[0].A == got[0].B || new[] { got[0].A, got[0].B }.Any(p => p == Perk.Guardian || u.Perks.Contains(p)))) { fails.Add($"C3:dealt {got[0].A}/{got[0].B}"); break; }
                    if (freed) { ga.ChoosePerk(1); if (u.Perks.Count != 2 || ga._run.PendingPerks.Count != 0) { fails.Add($"C3:ends with {u.Perks.Count} perks"); break; } }
                }
            }
            // (D) the barracks name the next rank that gives something
            foreach (int r in new[] { 0, 1, 2, 3, 4, 5, 6 })
                if (Run.RankGift(Run.NextGiftRank(Mk("GUNNER", 0, r)), "GUNNER") == null) fails.Add($"D:from {Run.Ranks[r]} the next rank is an empty one");
            // (E) a recruit with a backlog picks the fork first, then a perk
            {
                var run = new Run { Mission = 9 }; run.Squad.Clear(); run.Squad.Add(Mk("GUNNER", 190, 6)); run.Squad.Add(Mk("ASSAULT", 60, 3)); run.Squad.Add(Mk("RANGER", 60, 3));
                run.Squad[0].Spec = Spec.AreaDenial; run.Squad[1].Spec = Spec.Breacher; run.Squad[2].Spec = SpecDef.OptionsFor("RANGER")[0];
                var before = run.Squad.ToList();
                run.DebriefSurvivors();
                var rec = run.Squad.Find(u => !before.Contains(u));   // by name, a recruit called T... was missed
                if (rec == null || rec.Rank != 4 || run.PendingPerks.Count != 1 || run.PendingSpecs.Count(o => o.Unit == rec && !o.IsVerb) != 1 || run.PendingSpecs.Count(o => o.Unit == rec && o.IsVerb) != (Upgrades.ForClass(UpKind.Verb, rec.Cls).Length == 2 ? 1 : 0) || run.PendingSpecs.Find(o => o.Unit == rec).IsVerb || !run.ForkFirst) fails.Add($"E:recruit rank {rec?.Rank}, {run.PendingPerks.Count} perks, {run.PendingSpecs.Count} forks");
            }
        }
        catch (Exception ex) { fails.Add("threw " + ex); }
        finally { Cfg.SetBoard(w0, h0, t0); Combat.EndMission(null); }
        return fails.Count == 0 ? "RANKTEST: PASS" : "RANKTEST: FAIL " + string.Join(" | ", fails.Distinct().Take(12));
    }
}
