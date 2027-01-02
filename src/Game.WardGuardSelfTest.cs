using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// Part of SIGHTLINE_LADDERTEST: the guard steps out and is no body more (red with WARDGUARD=0), the boss answers (red with WARDANSWER=0) and is no weaker than the mid-boss before it (red with FINALEHP=0).
    static string WardGuardTest(Action<string> fail)
    {
        TraceTest(fail);
        int stepped = 0, backs = 0, frags = 0, strikes = 0, loads = 0, pending = 0, inFlight = 0; bool two = false;
        void Is(bool ok, string s) { if (!ok) fail(s); }
        Game Open(int seed, int heat) { var g = StageBoard(8000 + seed, Run.MaxMissions, Objective.Decapitate, heat); for (int i = 0; i < g.SabotageSites.Count; i++) g.SabotageBlown.Add(i); g.RelayCut(); g.WardFalls(); g._anims.Clear(); g.Phase = Phase.PlayerTurn; g.SquadConcealed = false; return g; }
        for (int seed = 0; seed < 12; seed++)
        {
            int heat = seed % 4 == 3 ? -1 : seed % 4 * 4; string at = $"guard {seed}"; bool recruit = heat < 0;
            int was = WardGuard; WardGuard = 0; int force = StageBoard(8000 + seed, Run.MaxMissions, Objective.Decapitate, heat).Enemies.Count; WardGuard = was;
            var g = Open(seed, heat); var b = g.Hvt;
            if (recruit) { Is(g.HeldBack == 0 && g.Enemies.Count == force && !g.LiftLines.Any(l => l.StartsWith("4. ")) && b.MaxHp < 39, $"{at}: RECRUIT has {g.HeldBack} in the ward and a boss of {b.MaxHp} HP"); g.EnvDamage(b, 99, "BURN", Pal.Foe); Is(g.BannerSub?.Contains("guard") != true && b.ChargeTurns == 0, $"{at}: RECRUIT says \"{g.BannerSub}\""); continue; } int left = seed < 8 ? 6 : seed - 7;                  // the last four: 1 to 4 on their feet
            Is(g.HeldBack == 2 && g.Enemies.Count + 2 == force, $"{at}: {g.Enemies.Count} on the board and {g.HeldBack} in the ward, {force} in all");
            Is(g.LiftLines.Any(l => l.StartsWith("4. ") && l.Contains("guard") && l.Contains("shells")), $"{at}: the briefing does not tell it");
            if (seed is 4 or 6) for (int k = 0; k < 2; k++)       // a full squad of six
            { var to = Enumerable.Range(0, g.Grid.W * g.Grid.H).Select(q => (x: q % g.Grid.W, y: q / g.Grid.W)).First(q => g.Grid.IsFloor(q.x, q.y) && g.UnitAt(q.x, q.y) == null); var r = Mission.MakeRecruit(g.Players.Select(p => p.Name).ToHashSet(), 9); (r.X, r.Y) = to; r.SyncPos(); g.Players.Add(r); }
            var men = g.Players.Where(p => !p.IsVip).ToList(); foreach (var p in men.Skip(left)) p.Downed = true;
            int n = Math.Min(2, men.Count(p => !p.Downed) / GuardPer);
            // someone near it, in sight, whose shot brings the ward back
            var t = Enumerable.Range(0, g.Grid.W * g.Grid.H).Select(k => (x: k % g.Grid.W, y: k / g.Grid.W)).Where(q => g.Grid.IsFloor(q.x, q.y) && g.UnitAt(q.x, q.y) == null && Util.TileDist(q.x, q.y, b.X, b.Y) is > 3 and < 6 && g.Grid.ThrowOpen(b.X, b.Y, q.x, q.y) && !g.Enemies.Any(e => e != b && g.Grid.Near(q.x, q.y, e.X, e.Y, 2))).ToList();
            if (t.Count == 0) continue; (men[0].X, men[0].Y) = t[0]; men[0].SyncPos();
            void Blow() { var shot = new ShotAnim(men[0], b, default); g._anims.Clear(); g._anims.Add(shot); g.EnvDamage(b, 99, "BURN", Pal.Foe); g._anims.Remove(shot); }
            Is(g.ZoneRule.Contains("guard") == n > 0, $"{at}: with {n} to come the rule says \"{g.ZoneRule}\"");
            int nades = b.Grenades; var there = g.Enemies.ToList(); Blow(); string said = g.BannerSub ?? ""; bool back = b.Grenades < nades || g._anims.Any(a => a is ShotAnim { Retort: true });
            Is(said.Contains("guard") == n > 0 && (n != 2 || said.Contains("2 of")), $"{at}: {n} step out, the banner says \"{said}\"");
            Is(back == (said.Contains("shoots back") || said.Contains("frag")), $"{at}: heat {heat}, it {(back ? "answered" : "did nothing")}, the banner says \"{said}\""); if (back) { backs++; if (b.Grenades < nades) frags++; }
            Is(b.ChargeTurns == 0, $"{at}: it shells the first relay"); g.Settle();
            var guard = g.Enemies.Except(there).ToList(); stepped += guard.Count;
            two |= n == 2; Is(guard.Count == n && g.HeldBack == 0 && g.Enemies.Count == force - 2 + n, $"{at}: {guard.Count} stepped out, not {n}; {g.HeldBack} still wait");
            foreach (var e in guard) Is(g.Grid.IsFloor(e.X, e.Y) && g.Players.Concat(g.Enemies).Count(u => u.Alive && (u.X, u.Y) == (e.X, e.Y)) == 1 && e.Active && e.IsHvtGuard && e.PodId == b.PodId, $"{at}: {e.Cls} stands wrong at {e.X},{e.Y}");
            Is(guard.Count(e => Util.ChebyDist(e.X, e.Y, b.X, b.Y) <= Combat.HvtGuardRange) == guard.Count, $"{at}: they do not stand beside it");
            // the second time
            g.WardFalls(); g._anims.Clear(); g.SabotageBlown.Add(g.LitRelay); g.DarkRelay(); g._anims.Clear();
            bool held = seed == 5; if (held) b.Pinned = 1; Blow(); said = g.BannerSub ?? "";
            bool shelled = b.ChargeTurns > 0; Is(shelled == !held, $"{at}: heat {heat}{(held ? ", pinned" : "")}, the second relay is {(shelled ? "" : "not ")}shelled"); Is(shelled == said.Contains("shells the relay"), $"{at}: the banner says \"{said}\"");
            if (!shelled) continue; strikes++;
            var site = g.SabotageSites[g.LitRelay]; Is(g.RelayShelled && (b.ChargeX, b.ChargeY) == site, $"{at}: the strike lies beside the relay");
            var near = men.Skip(1).First(p => !p.Downed || left == 1); near.Downed = false; near.Hp = near.MaxHp; (near.X, near.Y) = site; near.SyncPos(); int hp = near.Hp;
            g.TickSiegeStrikes(); Is(near.Hp == hp, $"{at}: it lands in the round the relay lights"); g.WardFalls();
            Is(g.RelayNote(g.LitRelay)?.Contains("GET CLEAR") == true, $"{at}: the relay says \"{g.RelayNote(g.LitRelay)}\""); g.TickSiegeStrikes(); Is(near.Hp < hp && b.ChargeTurns == 0, $"{at}: it never lands");
        }
        // the blow falls in their turn: the strike lands as soon as the relay can have been cut, not a turn later
        { var g = Open(0, 0); g.Phase = Phase.EnemyTurn; g.EnvDamage(g.Hvt, 99, "BURN", Pal.Foe); g.Settle(); var fresh = g.Enemies.Where(e => e.IsHvtGuard).ToList(); Is(fresh.Count > 0 && fresh.All(e => e.ActionsLeft == 0), $"guard: {fresh.Count} step out in their own turn, {fresh.Count(e => e.ActionsLeft > 0)} act at once"); g.Phase = Phase.PlayerTurn; g.WardFalls(); g.SabotageBlown.Add(g.LitRelay); g.DarkRelay(); g.Phase = Phase.EnemyTurn; g.EnvDamage(g.Hvt, 99, "BURN", Pal.Foe); Is(g.Hvt.ChargeTurns == SiegeFuse, $"guard: hit in their own turn its strike has a fuse of {g.Hvt.ChargeTurns}"); }
        // the rest of a volley: the first shot brings the ward back, the second is already in the air
        {
            var g = Open(0, 0); var b = g.Hvt; int mark = g.NextMark; void Hit() { var s = new ShotAnim(g.Players[0], b, new ShotResult { Hit = true, Damage = 14 }); g._anims.Clear(); g._anims.Add(s); s.OnStart(g); for (int k = 0; k < 300 && !s.Update(g, 0.05f); k++) { } }
            Hit(); Hit(); Is(b.Hp == mark && g.WardIsBack, $"volley: {b.Hp} HP left at the mark of {mark}");
        }
        // its HP against the mid-boss of the mission before
        foreach (int heat in new[] { 0, 2, 4, 8 })
            for (int seed = 0; seed < 6; seed++)
            {
                var last = StageBoard(8000 + seed, Run.MaxMissions, Objective.Decapitate, heat).Hvt; var mid = StageBoard(8000 + seed, Run.MaxMissions - 1, Objective.Eliminate, heat).Enemies.Where(Bosses.Is).ToList();
                Is(mid.Count > 0, $"boss {seed}: no mid-boss at heat {heat}"); foreach (var m in mid) Is(last.MaxHp >= m.MaxHp, $"heat {heat}: {last.Name} has {last.MaxHp} HP, {m.Name} before it {m.MaxHp}");
            }
        // saved at every turn and loaded into another game: the guard on its way, the strike in flight
        bool curve = BoardCurve;
        try
        {
            for (int seed = 0; seed < 3; seed++)
            {
                BoardCurve = true; string at = $"guard twin {seed}"; var c = new TwinCase { Name = at, Obj = Objective.Decapitate, Mission = Run.MaxMissions, W = 40, H = 24, Seed = 970 + seed, Tough = 60, Policy = "search" };
                var g = new Game().TwinStart(c); if (!g.RelayStage || g.HeldBack == 0) { fail($"{at}: no guard waits"); continue; }
                void Stage(Game q)
                {
                    if (q.Phase != Phase.PlayerTurn || q.Hvt is not { Alive: true }) return;
                    if (q._turnCount == 2 && q.RelayStage) { for (int k = 0; k < q.SabotageSites.Count; k++) q.SabotageBlown.Add(k); q.RelayCut(); q.WardFalls(); }
                    if (q._turnCount is 3 or 5) { if (q.RelayLit) { q.SabotageBlown.Add(q.LitRelay); q.DarkRelay(); } if (q.NextRelay >= 0) q.EnvDamage(q.Hvt, 99, "BURN", Pal.Foe); q.Settle(); }
                    q._anims.Clear(); foreach (var u in q.Enemies) u.SyncPos();
                }
                var snaps = new List<byte[]>(); var hashes = new List<ulong>(); int fr = 0;
                while (snaps.Count < 14 && g.RunToCheckpoint(ref fr)) { g.MarkWritten(); Stage(g); snaps.Add(g.CaptureMission()); hashes.Add(g.RulesHash()); }
                for (int i = 0; i < Math.Min(7, snaps.Count); i++)
                {
                    Cfg.SetBoard(26, 16); Util.Reseed(77 + i); int f2 = 0;
                    var h = new Game { NoPersist = true, AutoPlay = true }; h.SetPolicy(c.Policy); h.StartMission(2); h.RunToCheckpoint(ref f2); h.ForcedObjective = c.Obj;
                    if (DecodeMission(DecOf(snaps[i])) is not { } snap) { fail($"{at}: the save of turn {i} does not read back"); break; }
                    h.RestoreMission(snap, 2); loads++; if (h.HeldBack > 0) pending++; if (h.Hvt is { Alive: true, ChargeTurns: > 0 }) inFlight++;
                    for (int k = i; k < snaps.Count; k++)
                    {
                        if (k > i) { if (!h.RunToCheckpoint(ref f2)) { fail($"{at}: loaded at {i} it ended early, at {k}"); break; } h.MarkWritten(); Stage(h); h.CaptureMission(); }
                        if (h.RulesHash() != hashes[k]) { fail($"{at}: loaded at {i} it differs at {k}"); break; }
                    }
                }
            }
        }
        finally { BoardCurve = curve; }
        if (stepped < 8 || !two || backs < 4 || frags == 0 || strikes < 3 || pending == 0 || inFlight == 0) fail($"vacuous: {stepped} guards, {backs} answers, {frags} frags, {strikes} strikes, loaded {pending} with a guard waiting and {inFlight} with a strike in flight");
        return $"{stepped} guards out, {backs} answers with {frags} frags, {strikes} relays shelled, {loads} loads";
    }

    /// The lift's clock runs and the target is out of sight: the mark lies where the squad saw it last, and nowhere while nobody has seen it (red without `LostTarget`).
    static void TraceTest(Action<string> fail)
    {
        bool scan = Vision.Enabled; int told = 0, blind = 0;
        try
        {
            for (int seed = 0; seed < 6; seed++)
            {
                Vision.Enabled = true; var g = StageBoard(8100 + seed, Run.MaxMissions, Objective.Decapitate, 8); var b = g.Hvt; g.Phase = Phase.PlayerTurn; g.BriefLines = null; View3D.Observe(g);
                View3D.Beacon? Mark() { foreach (var q in View3D.Beacons(g)) if (q.Label == "TARGET") return q; return null; }
                void Look() { Vision.Stamp++; View3D.Observe(g); View3D.TrackSightings(g.Enemies); }
                if (Vision.Shows(b)) continue;
                for (int i = 0; i < g.SabotageSites.Count; i++) g.SabotageBlown.Add(i); g.RelayCut(); g.WardFalls(); g._anims.Clear(); Look();
                if (!g.LiftOn || Mark() != null || !g.ZoneRule.Contains("Nobody knows where it is") || g.BannerSub?.Contains("Nobody has it in sight") != true) { fail($"trace {seed}: nobody has seen it, the mark is at {Mark()?.X},{Mark()?.Y}, the rule says \"{g.ZoneRule}\", the banner \"{g.BannerSub}\""); continue; }
                blind++;
                // one of the squad sees it from some way off and goes back; then it walks on, unseen
                var p = g.Players.First(q => q.Alive && !q.IsVip); var home = (p.X, p.Y);
                var spots = Enumerable.Range(0, g.Grid.W * g.Grid.H).Select(i => (x: i % g.Grid.W, y: i / g.Grid.W)).Where(t => g.Grid.IsFloor(t.x, t.y) && g.UnitAt(t.x, t.y) == null).ToList();
                var near = spots.Where(t => Util.TileDist(t.x, t.y, b.X, b.Y) is > 3 and < 7 && g.Grid.CanSee(t.x, t.y, b.X, b.Y)).FirstOrDefault((-1, -1)); if (near.Item1 < 0) continue;
                (p.X, p.Y) = near; p.SyncPos(); Look(); if (!Vision.Shows(b)) continue; if (Mark() is not { } live || (live.X, live.Y) != (b.X, b.Y)) fail($"trace {seed}: in sight and not marked");
                var was = (b.X, b.Y); (p.X, p.Y) = home; p.SyncPos(); var on = spots.Where(t => g.Players.All(q => !g.Grid.CanSee(q.X, q.Y, t.x, t.y)) && Util.TileDist(t.x, t.y, was.X, was.Y) > 4).FirstOrDefault((-1, -1)); if (on.Item1 < 0) continue;
                (b.X, b.Y) = on; b.SyncPos(); Look(); Look(); if (Vision.Shows(b) || Vision.At(was.X, was.Y) == Vision.Visible) continue; told++;
                if (Mark() is not { } mark || (mark.X, mark.Y) != was || !mark.Note.StartsWith("LAST SEEN HERE")) fail($"trace {seed}: seen at {was}, now at {on}, and the mark is at {Mark()?.X},{Mark()?.Y} \"{Mark()?.Note}\"");
                if (!g.ZoneRule.Contains("where you saw it last")) fail($"trace {seed}: the rule says \"{g.ZoneRule}\"");
                g._lift = CallFrom; g.HearCall(); if (Mark() is not { } call || (call.X, call.Y) != on) fail($"trace {seed}: with {CallFrom} rounds left its place is not given away");
            }
            if (told < 2 || blind < 3) fail($"trace: vacuous, {told} seen and lost, {blind} never seen");
        }
        finally { Vision.Enabled = scan; }
    }
}
