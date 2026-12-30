using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// Part of SIGHTLINE_BOSSTEST: the stand of the mid-boss in missions 8 and 9 (src/Game.MidStand.cs). The guard waits, is told, steps out in sight and is no body more (red with MIDGUARD=0);
    /// the ward stops the blow at half and everything after it until the next turn (red with MIDWARD=0). On RECRUIT, before mission 8 and in act 2 there is none of it.
    static string MidStandTest(Action<string> fail)
    {
        int stands = 0, stepped = 0, two = 0, hidden = 0, answered = 0, loads = 0, pending = 0, warded = 0, nearer = 0, longer = 0;
        void Is(bool ok, string s) { if (!ok) fail(s); }
        var kinds = new[] { Objective.Eliminate, Objective.Rescue, Objective.Hack, Objective.Decapitate, Objective.Sabotage };
        Game Open(int seed, int m, int heat) { var g = StageBoard(5300 + seed, m, kinds[seed % kinds.Length], heat, elite: m < 9); g._anims.Clear(); g.Phase = Phase.PlayerTurn; g.SquadConcealed = false; return g; }
        BoardCurve = true;
        foreach (var (m, heat, act2) in new[] { (9, -1, false), (7, 0, false), (9, 0, true) })
        {
            Storeys.Act2 = act2; var g = Open(1, m, heat); var b = g.Enemies.Find(Bosses.Is); string at = $"stand off, m{m} heat {heat} act {(act2 ? 2 : 1)}";
            if (b == null) { fail($"{at}: no mid-boss"); continue; }
            Is(!b.Stands && g.HeldBack == 0 && g.StandBrief == null, $"{at}: {g.HeldBack} wait, the briefing says \"{g.StandBrief}\"");
        }
        Storeys.Act2 = false;
        for (int seed = 0; seed < 20; seed++)
        {
            int m = 9 - seed / 5 % 2, heat = seed % 3 * 2; string at = $"stand {seed}, m{m} heat {heat}";
            int was = MidGuard; MidGuard = 0; var whole = Open(seed, m, heat); MidGuard = was; var g = Open(seed, m, heat); var b = g.Enemies.Find(Bosses.Is); if (b == null) { fail($"{at}: no mid-boss"); continue; }
            int own = whole.Enemies.Count(e => e.PodId == whole.Enemies.Find(Bosses.Is).PodId && !Bosses.Is(e) && e.Answer == AnswerKind.None), wait = Math.Min(2, own);
            Is(g.HeldBack == wait && g.Enemies.Count + wait == whole.Enemies.Count, $"{at}: {g.Enemies.Count} on the board and {g.HeldBack} waiting, {whole.Enemies.Count} in all, {own} in its group");
            int told = g.GuardNow; Is(g.BriefLines?.Any(l => l.StartsWith(StandHead) && l.Contains("ward") && l.Contains($"{told} of its guard") == told > 0) == true, $"{at}: the briefing does not tell it");
            Is(told == 0 || g.StandBrief.Contains("beside it") && g.StandBrief.EndsWith("for the guard"), $"{at}: where they come from and what the shots are for: \"{g.StandBrief}\"");
            Is(g.BodyLine(b)?.Contains("until your next turn") == true && g.BodyLine(b).Contains($"{told} of its guard") == told > 0, $"{at}: its card says \"{g.BodyLine(b)}\"");
            if (seed % 2 == 0) for (int k = g.Players.Count(p => !p.IsVip); k < 6; k++)       // a full squad of six
            { var to = Enumerable.Range(0, g.Grid.W * g.Grid.H).Select(q => (x: q % g.Grid.W, y: q / g.Grid.W)).First(q => g.Grid.IsFloor(q.x, q.y) && g.UnitAt(q.x, q.y) == null); var r = Mission.MakeRecruit(g.Players.Select(p => p.Name).ToHashSet(), 9); (r.X, r.Y) = to; r.SyncPos(); g.Players.Add(r); }
            g.ActivatePod(b.PodId); g._anims.Clear();
            var men = g.Players.Where(p => !p.IsVip).ToList(); int mark = Bosses.Mark(b), n = Math.Min(wait, men.Count / GuardPer);
            var see = Enumerable.Range(0, g.Grid.AW * g.Grid.H).Select(k => (x: k % g.Grid.AW, y: k / g.Grid.AW)).Where(q => g.Grid.IsFloor(q.x, q.y) && g.UnitAt(q.x, q.y) == null && Util.TileDist(q.x, q.y, b.X, b.Y) is > 3 and < 7 && g.Grid.CanSee(q.x, q.y, b.X, b.Y)).ToList();
            bool far = seed % 4 == 3, theirs = seed % 7 == 6; if (see.Count == 0) continue;
            if (!far) { (men[0].X, men[0].Y) = see[0]; men[0].SyncPos(); }
            b.HasFired = seed % 2 == 1; if (seed % 5 == 4) b.Pinned = 1; if (theirs) g.Phase = Phase.EnemyTurn;       // fired or not, held down or not, hit by a watch
            void Hit() { var s = new ShotAnim(men[0], b, new ShotResult { Hit = true, Damage = 99 }); g._anims.Insert(0, s); s.OnStart(g); for (int k = 0; k < 300 && !s.Update(g, 0.05f); k++) { } g._anims.Remove(s); }
            var there = g.Enemies.ToList(); Hit(); string said = g.BannerSub ?? ""; bool back = g._anims.Any(a => a is ShotAnim { Retort: true });
            Is(b.Alive && b.Hp == mark && g.Warded(b), $"{at}: a hit for 99 leaves {b.Hp}, not {mark}{(g.Warded(b) ? "" : ", and no ward")}"); if (!g.Warded(b)) continue; stands++;
            Is(said.Contains("ward") && said.Contains("guard") == n > 0 && said.Contains("shoots back") == back, $"{at}: {n} step out, {(back ? "it shoots back" : "it does not")}, the banner says \"{said}\""); if (back) answered++;
            Is(!(back && (b.Pinned > 0 || theirs)), $"{at}: it shoots back pinned or in its own turn");
            Is(g.BannerMax == ArrivalStands && g.BannerTimer > ArrivalStands - 0.1f, $"{at}: its banner stands for {g.BannerMax} s");
            Hit(); g.EnvDamage(b, 99, "BURN", Pal.Foe); Is(b.Hp == mark && !g.CanTarget(men[0], b), $"{at}: behind its ward it is down to {b.Hp}");
            g.Settle(); var guard = g.Enemies.Except(there).ToList(); stepped += guard.Count; if (n == 2) two++;
            Is(guard.Count == n && g.HeldBack == 0, $"{at}: {guard.Count} stepped out, not {n}; {g.HeldBack} still wait");
            var walk = g.Grid.CostMap(b.X, b.Y, null, out _, 99999); float Near(Unit u) => men.Min(p => Util.TileDist(p.X, p.Y, u.X, u.Y));
            foreach (var e in guard)
            {
                Is(walk[e.X, e.Y] <= GuardWalk, $"{at}: {e.Cls} steps out {walk[e.X, e.Y]} steps from it, behind a wall"); if (Near(e) < Near(b)) nearer++;
                Is(g.ItsGuard(e) && Stats.CombatLog.Any(l => l.Text == $"{e.Name} steps out: {b.Name}'s guard"), $"{at}: nothing says that {e.Cls} is its guard");
                Is(g.Grid.IsFloor(e.X, e.Y) && g.Players.Concat(g.Enemies).Count(u => u.Alive && (u.X, u.Y) == (e.X, e.Y)) == 1 && e.Active && e.PodId == b.PodId && !e.IsHvtGuard, $"{at}: {e.Cls} stands wrong at {e.X},{e.Y}");
                Is(g._unmet.Contains(e) == !g.SquadSeesTile(e.X, e.Y) && !(theirs && e.ActionsLeft > 0), $"{at}: {e.Cls} may act before the squad has seen it");
            }
            var unseen = guard.Where(e => !g.SquadSeesTile(e.X, e.Y)).ToList(); hidden += unseen.Count;
            if (!theirs) { g.EndPlayerTurn(); Is(!unseen.Any(g._aiUnits.Contains) && guard.Except(unseen).All(e => g._aiUnits.Contains(e) || e.Routed > 0) && g._aiUnits.Contains(b), $"{at}: the wrong ones act: {g._aiUnits.Count(guard.Contains)} of {guard.Count}, {unseen.Count} unseen, the boss {(g._aiUnits.Contains(b) ? "too" : "not")}"); g._anims.Clear(); g._aiUnits.Clear(); }
            Is(said.Contains(theirs && n > 0 ? "through your next turn" : "until your next turn") && g.BodyLine(b).Contains(theirs && n > 0 ? "through your next turn" : "until your next turn"), $"{at}: hit in {(theirs ? "their" : "the squad's")} turn, the banner says \"{said}\", the card \"{g.BodyLine(b)}\"");
            Is(!g.BodyLine(b).Contains("kill it before it shoots") && !g.BodyLine(b).Contains("burst it down"), $"{at}: nothing hurts it, and its card says \"{g.BodyLine(b)}\"");
            g._turnCount++; g.ShowBanner("PLAYER TURN", false); g.WardFalls(); Is(guard.All(e => g.ItsGuard(e) == theirs), $"{at}: its guard is marked {(theirs ? "no longer" : "still")}");
            if (theirs && n > 0)
            {
                longer++; g.EnvDamage(b, 5, "BURN", Pal.Foe); Is(g.Warded(b) && b.Hp == mark, $"{at}: hit in their turn, its ward is gone before anybody can aim at it");
                Is(g.BannerSub == $"{b.Name}'s ward holds through this turn", $"{at}: still behind its ward, the turn says \"{g.BannerSub}\"");
                g._turnCount++; g.ShowBanner("PLAYER TURN", false); g.WardFalls();
            }
            Is(!g.Warded(b), $"{at}: the ward outlives the round");
            Is(g.BannerSub == $"{b.Name}'s ward is down: it can be hurt again", $"{at}: the squad's turn begins and nothing says that the ward is down");
            int hp = b.Hp; g.EnvDamage(b, 5, "BURN", Pal.Foe); Is(b.Hp < hp, $"{at}: nothing hurts it afterwards");
        }
        // saved at every turn and loaded into another game: the guard waiting, the ward up
        for (int seed = 0; seed < 3; seed++)
        {
            string at = $"stand twin {seed}"; var c = new TwinCase { Name = at, Obj = Objective.Eliminate, Mission = 9, W = 40, H = 24, Seed = 540 + seed, Tough = 60, Policy = "search" };
            var g = new Game().TwinStart(c); if (g.HeldBack == 0) { fail($"{at}: no guard waits"); continue; }
            void Stage(Game q)
            {
                if (q.Phase != Phase.PlayerTurn || q.Enemies.Find(Bosses.Is) is not { Alive: true } b) return;
                if (q._turnCount == 3) { q.EnvDamage(b, 99, "BURN", Pal.Foe); q.Settle(); }
                q._anims.Clear(); foreach (var u in q.Enemies) u.SyncPos();
            }
            var snaps = new List<byte[]>(); var hashes = new List<ulong>(); int fr = 0;
            while (snaps.Count < 8 && g.RunToCheckpoint(ref fr)) { g.MarkWritten(); Stage(g); snaps.Add(g.CaptureMission()); hashes.Add(g.RulesHash()); }
            for (int i = 0; i < Math.Min(5, snaps.Count); i++)
            {
                Cfg.SetBoard(26, 16); Util.Reseed(77 + i); int f2 = 0;
                var h = new Game { NoPersist = true, AutoPlay = true }; h.SetPolicy(c.Policy); h.StartMission(2); h.RunToCheckpoint(ref f2); h.ForcedObjective = c.Obj;
                if (DecodeMission(DecOf(snaps[i])) is not { } snap) { fail($"{at}: the save of turn {i} does not read back"); break; }
                h.RestoreMission(snap, 2); loads++; if (h.HeldBack > 0) pending++; if (h.Enemies.Any(h.MidWarded)) warded++;
                for (int k = i; k < snaps.Count; k++)
                {
                    if (k > i) { if (!h.RunToCheckpoint(ref f2)) { fail($"{at}: loaded at {i} it ended early, at {k}"); break; } h.MarkWritten(); Stage(h); h.CaptureMission(); }
                    if (h.RulesHash() != hashes[k]) { fail($"{at}: loaded at {i} it differs at {k}"); break; }
                }
            }
        }
        if (nearer * 4 > stepped) fail($"{nearer} of {stepped} of its guard step out nearer to the squad than it is");
        if (stands < 12 || longer == 0 || stepped < 8 || two == 0 || hidden == 0 || answered < 4 || pending == 0 || warded == 0) fail($"vacuous: {stands} stands, {stepped} guards ({two} pairs, {hidden} out of sight), {answered} answers, loaded {pending} with a guard waiting and {warded} behind a ward");
        return $"{stands} mid-bosses make their stand, {stepped} of their guard step out, {hidden} of them out of sight and idle, {nearer} nearer to the squad, {loads} loads";
    }
}
