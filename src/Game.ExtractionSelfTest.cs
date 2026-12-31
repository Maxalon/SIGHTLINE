using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// SIGHTLINE_EXTRACTIONTEST — B1, the owner's extraction rule (`docs/DESIGN.md` §6.6).
///
/// It stages real campaign missions through `SetupMission` and reads the PHASE the game lands in,
/// not a helper's return value, because the defect B1 fixes is a mission that ends too EARLY:
///
/// (A) 18x11 is untouched: no extraction mission there runs the new rules.
/// (B) EVAC on a big board: the whole squad in the zone does NOT end the mission (the old rule did,
///     and the control arm proves it still would). BOARD takes a soldier off the field.
/// (C) CALL EVAC: the boarded and the in-zone get out, a soldier outside the zone is LEFT BEHIND and
///     dies, and the mission is won with the survivors on the roster.
/// (D) Boarding everyone ends the mission on its own.
/// (E) ESCORT: no CALL EVAC while the asset is on the ground outside the zone; a dead asset that
///     never got out still loses the run.
/// (F) `ExtractionModel = false` restores the pre-B1 rule on the same big board.
/// (G)-(J) B2: HACK/SABOTAGE hide their evac until the task is done, a cleared field wins, no
///     respawns on a big board, and 18x11 still ends on the task.
/// (K)-(N) B3: ESCORT is RESCUE on a big board, and the withdrawal is opposed once the asset is reached.
/// (O)-(R) B4: STEAL — grab, pass, drop, and the loot gates the CALL.
///
/// WHAT IT CANNOT SEE: whether the withdrawal is TENSE. That needs B3's reinforcements and a
/// measured big-board round.
public partial class Game
{
    public static string ExtractionSelfTest()
    {
        var fails = new List<string>();
        var detail = new System.Text.StringBuilder();
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile;
        bool m0 = ExtractionModel, wv0 = WithdrawalWaves, st0 = StealOnEvac; int clear0 = FieldClear, cleared = 0;

        Game Stage(int w, int h, Objective obj, int seed = 4242)
        {
            Cfg.SetBoard(w, h, w > Mission.RefW ? 32 : 64);
            Util.Reseed(seed);
            var g = new Game { NoPersist = true, ForcedObjective = obj };
            g._run = new Run(); g._run.Start(); g._run.HeatLevel = 0;
            g._run.Mission = 2;
            g.SetupMission(2);
            g.Phase = Phase.PlayerTurn;
            g._anims.Clear();
            return g;
        }
        // seat every living soldier (and the asset, if asked) on distinct zone tiles
        void IntoZone(Game g, IEnumerable<Unit> who)
        {
            var free = new Queue<(int x, int y)>(g.EvacZone);
            foreach (var u in who)
            {
                if (free.Count == 0) break;
                var t = free.Dequeue(); u.X = t.x; u.Y = t.y; u.SyncPos();
            }
        }
        List<Unit> Soldiers(Game g) => g.Players.Where(p => p.Alive && !p.IsVip).ToList();

        try
        {
            ExtractionModel = true;

            // ── (A) 18x11 keeps today's rules ─────────────────────────────────────────────────
            foreach (var o in new[] { Objective.Evac, Objective.Escort, Objective.Rescue })
            {
                var g = Stage(18, 11, o);
                if (g.ExtractionLive) fails.Add($"(A) 18x11 {o}: the extraction rules are live on the tutorial board");
            }

            StealOnEvac = false;   // (B)-(F) price B1's rule on plain EVAC; B4's remap is legs (O)-(R)
            // ── (B) the whole squad in the zone does not end a big-board EVAC ─────────────────
            {
                var g = Stage(36, 22, Objective.Evac);
                if (!g.ExtractionLive) fails.Add("(B) 36x22 EVAC: the extraction rules are not live");
                if (g.EvacZone.Count < Soldiers(g).Count) fails.Add($"(B) zone of {g.EvacZone.Count} cannot seat {Soldiers(g).Count}");
                if (g.CanCallEvac || g.WhyNoCall() != "SOMEBODY HAS TO BOARD FIRST") fails.Add($"(B) nobody near the zone: CALL EVAC {g.CanCallEvac}, '{g.WhyNoCall()}'");
                IntoZone(g, Soldiers(g));
                if (!g.CanCallEvac) fails.Add($"(B) everybody stands in the zone and CALL EVAC is off: '{g.WhyNoCall()}'");
                foreach (var p in g.Players) p.ActionsLeft = 0; if (g.CanCallEvac || g.WhyNoCall()?.Contains("ACTION") != true) fails.Add($"(B) nobody can board and the call is free: '{g.WhyNoCall()}'"); foreach (var p in g.Players) p.ActionsLeft = 2;
                g.CheckEnd();
                if (g.Phase != Phase.PlayerTurn) fails.Add($"(B) the squad standing in the zone ended the mission ({g.Phase}) — only BOARD/CALL may");
                var first = Soldiers(g)[0];
                g.Selected = first;
                if (!g.CanBoard(first)) fails.Add("(B) a soldier in the zone with actions cannot BOARD");
                g.DoBoard();
                if (g.Players.Contains(first) || !g.Aboard.Contains(first)) fails.Add("(B) BOARD did not take the soldier off the field");
                if (g.Phase != Phase.PlayerTurn) fails.Add($"(B) one soldier boarding ended the mission ({g.Phase})");

                // ── (C) CALL EVAC leaves the soldier outside the zone behind ──────────────────
                var outside = Soldiers(g).Last();
                (int x, int y) far = (2, g.Grid.H / 2);
                outside.X = far.x; outside.Y = far.y; outside.SyncPos();
                var mustKeep = Soldiers(g).Where(p => p != outside).Concat(g.Aboard).ToList();
                int squadBefore = mustKeep.Count + 1;
                if (!g.CanCallEvac) fails.Add("(C) CALL EVAC unavailable with a soldier aboard");
                if (!g.LeftIfCalled.SequenceEqual(new[] { outside })) fails.Add("(C) the button counts others than the one it leaves behind");
                g.AskCallEvac(); if (!outside.Alive || !g.CallArmed) fails.Add("(C) one press of CALL EVAC leaves somebody to die unasked");
                g.ClearModes(); if (g.CallArmed) fails.Add("(C) the question outlives a change of mind"); g.AskCallEvac();
                g.AskCallEvac();
                if (outside.Alive) fails.Add("(C) the soldier outside the zone survived the CALL — it must be left behind");
                if (g.LeftBehindLastMission != 1) fails.Add($"(C) left-behind count {g.LeftBehindLastMission}, want 1");
                if (g.Phase == Phase.PlayerTurn || g.Phase == Phase.Lose) fails.Add($"(C) CALL EVAC did not win the mission ({g.Phase})");
                int kept = mustKeep.Count(k => g._run.Squad.Contains(k));
                if (kept != mustKeep.Count) fails.Add($"(C) only {kept} of the {mustKeep.Count} boarded/in-zone soldiers are on the roster after the CALL");
                if (g._run.Squad.Contains(outside)) fails.Add("(C) the abandoned soldier is still on the roster");
                detail.Append($"EVAC call: {squadBefore} -> {kept} kept, 1 left behind; ");
            }

            {   // (B) and the call with nobody aboard takes everybody
                var g = Stage(36, 22, Objective.Evac, 778); IntoZone(g, Soldiers(g)); var all = Soldiers(g); g.DoCallEvac();
                if (g.Phase == Phase.PlayerTurn || g.LeftBehindLastMission != 0 || all.Any(k => !g._run.Squad.Contains(k))) fails.Add($"(B) the call from the zone: {g.Phase}, {g.LeftBehindLastMission} left behind");
            }

            // ── (D) boarding everyone ends the mission on its own ─────────────────────────────
            {
                var g = Stage(36, 22, Objective.Evac, 777);
                IntoZone(g, Soldiers(g));
                var all = Soldiers(g); int n = all.Count; var cards = g._run.Squad.ToList();
                foreach (var s in Enumerable.Reverse(all).ToList()) { g.Selected = s; g.DoBoard(); }   // the last card first: the order of boarding is not the order of the roster
                if (g.Phase == Phase.PlayerTurn) fails.Add("(D) every soldier aboard and the mission did not end");
                int keptD = all.Count(k => g._run.Squad.Contains(k));
                if (keptD != n) fails.Add($"(D) {n} boarded, only {keptD} of them on the roster after");
                if (n < 2 || !g._run.Squad.Where(cards.Contains).SequenceEqual(cards.Where(g._run.Squad.Contains))) fails.Add($"(D) boarding changed the order of the cards: {string.Join(",", cards.Select(u => u.Name))} is now {string.Join(",", g._run.Squad.Select(u => u.Name))}");
                detail.Append($"all-aboard ends it ({n} kept); ");
            }

            // ── (E) ESCORT: the asset gates the CALL; a lost asset loses the mission ───────────────
            {
                var g = Stage(36, 22, Objective.Escort, 909);
                if (g.Vip == null) fails.Add("(E) ESCORT staged no asset");
                else
                {
                    IntoZone(g, Soldiers(g));
                    g.Vip.X = 2; g.Vip.Y = g.Grid.H / 2; g.Vip.SyncPos();
                    var s0 = Soldiers(g)[0]; g.Selected = s0; g.DoBoard();
                    if (g.CanCallEvac || g.WhyNoCall()?.Contains("CAPTIVE") != true) fails.Add("(E) CALL EVAC offered with the asset still on the ground outside the zone");
                    g.CheckEnd();
                    if (g.Phase != Phase.PlayerTurn) fails.Add($"(E) the mission ended with the asset on the ground ({g.Phase})");
                    g.Vip.Hp = 0; g.Vip.Alive = false;
                    g.CheckEnd();
                    // it loses the mission, and the run too under the rule before src/Game.Failed.cs
                    if (g.Phase != (FailForward ? Phase.Barracks : Phase.Lose) || FailForward && !g._run.LastFailed) fails.Add($"(E) a dead asset that never got out did not lose the mission ({g.Phase})");
                }
            }

            StealOnEvac = true;
            // ── (G) B2: a big-board HACK hides its evac until the task is done ───────────────
            {
                var g = Stage(36, 22, Objective.Hack, 515);
                if (!g.TaskExtractRules) fails.Add("(G) 36x22 HACK: the task-extraction rules are not live");
                if (g.EvacZone.Count != 0) fails.Add("(G) the evac is visible before the task is done");
                if (g.PendingEvac.Count < Soldiers(g).Count) fails.Add($"(G) the reserved evac seats {g.PendingEvac.Count}, the squad is {Soldiers(g).Count}");
                int blocked = g.PendingEvac.Count(t => !g.Grid.IsFloor(t.x, t.y));
                if (blocked > 0) fails.Add($"(G) {blocked} reserved evac tiles are not floor — Build did not keep the block clear");
                int near = g.PendingEvac.Min(t => Util.ChebyDist(t.x, t.y, g.Terminal.x, g.Terminal.y));
                if (near < g.Grid.W / 3) fails.Add($"(G) the evac opens {near} tiles from the terminal — not a withdrawal");
                if (g.WayOutHud != null || g.ZoneRule?.Contains("opens the way out") != true) fails.Add($"(G) before the hack nothing says that it opens the way out ('{g.WayOutHud}', '{g.ZoneRule}')");
                g.HackProgress = HackRequired;
                g.CheckEnd();
                if (g.WayOutHud?.StartsWith("GET TO THE EVAC") != true || g.ZoneRule?.Contains("get out") != true) fails.Add($"(G) after the hack nothing says to get out ('{g.WayOutHud}', '{g.ZoneRule}')");
                if (g.Phase != Phase.PlayerTurn) fails.Add($"(G) finishing the hack ended the mission ({g.Phase}) — it must open the evac");
                if (!g.EvacOpen || !new HashSet<(int, int)>(g.EvacZone).SetEquals(g.PendingEvac)) fails.Add("(G) finishing the hack did not open the reserved evac");
                IntoZone(g, Soldiers(g));
                foreach (var s0 in Soldiers(g)) { g.Selected = s0; g.DoBoard(); }
                if (g.Phase == Phase.PlayerTurn || g.Phase == Phase.Lose) fails.Add($"(G) the whole squad aboard after the hack did not win ({g.Phase})");
                detail.Append($"HACK evac opens {near} tiles from the terminal; ");
            }

            // ── (H) B2: GUNS BLAZING — a cleared field wins a task mission, task or no task ─────
            {
                var g = Stage(36, 22, Objective.Sabotage, 616);
                if (g.SabotageBlown.Count != 0) fails.Add("(H) staged with charges already blown");
                foreach (var e in g.Enemies) { e.Hp = 0; e.Alive = false; }
                g.CheckEnd();
                if (g.Phase == Phase.PlayerTurn || g.Phase == Phase.Lose) fails.Add($"(H) every hostile dead did not end a big-board SABOTAGE ({g.Phase})");
                if (!g._run.Report.Exists(s => s.StartsWith("FIELD CLEARED") && s.EndsWith($"(0 of {g.ChargesAsked} set)"))) fails.Add("(H) won with the charges unset and the report does not say why");
            }

            // ── (I) B2: no respawns on a big-board task mission; 18x11 keeps the clock's waves ──
            {
                var g = Stage(36, 22, Objective.Hack, 717);
                if (g.ClockMayReinforce) fails.Add("(I) the pressure clock may still reinforce a big-board HACK");
                var g0 = Stage(18, 11, Objective.Hack, 717);
                if (!g0.ClockMayReinforce) fails.Add("(I) 18x11 HACK lost the clock's reinforcement arm");
            }

            // ── (J) 18x11 HACK still ends on the task ────────────────────────────────────────
            {
                var g = Stage(18, 11, Objective.Hack, 818);
                g.HackProgress = HackRequired;
                g.CheckEnd();
                if (g.Phase == Phase.PlayerTurn) fails.Add("(J) 18x11 HACK no longer ends when the hack completes");
            }

            // ── (K) B3: a big-board ESCORT is a RESCUE — the asset is reached, not brought ─────
            {
                var g = Stage(36, 22, Objective.Escort, 1001);
                if (g.Objective != Objective.Rescue) fails.Add($"(K) 36x22 ESCORT staged as {g.Objective}, want RESCUE");
                if (g.Vip == null || !g.CaptiveLocked) fails.Add("(K) the asset is not waiting mid-board to be reached");
                else
                {
                    int toSquad = Soldiers(g).Min(p => Util.ChebyDist(p.X, p.Y, g.Vip.X, g.Vip.Y));
                    if (toSquad < 6) fails.Add($"(K) the asset starts {toSquad} tiles from the squad — it is being brought, not reached");
                    detail.Append($"asset {toSquad} tiles out; ");
                }
                if (Codex.ObjectiveName(Objective.Escort) != "RESCUE") fails.Add($"(K) a big-board ESCORT reads '{Codex.ObjectiveName(Objective.Escort)}'");
                var g0 = Stage(18, 11, Objective.Escort, 1001);
                if (g0.Objective != (SmallAsset ? Objective.Rescue : Objective.Escort)) fails.Add($"(K) 18x11 ESCORT staged as {g0.Objective}");
                if (Codex.ObjectiveName(Objective.Escort) != "ESCORT") fails.Add("(K) 18x11 ESCORT no longer reads ESCORT");
            }

            // ── (L) B3: the withdrawal — nothing while caged, then 1-2 a turn on the extraction side ─
            foreach (int heat in new[] { 0, 4 })
            {
                var g = Stage(36, 22, Objective.Rescue, 1100 + heat);
                g._run.HeatLevel = heat;
                int before = g.Enemies.Count;
                g.MaybeWithdrawalTrickle();
                if (g.Enemies.Count != before) fails.Add($"(L) h{heat}: hostiles arrived while the asset was still caged");
                g.CaptiveLocked = false;
                g.MaybeWithdrawalTrickle();
                var fresh = g.Enemies.Skip(before).ToList();
                int want = heat >= 4 ? 2 : 1;
                if (fresh.Count != want) fails.Add($"(L) h{heat}: {fresh.Count} hostiles arrived once the asset was reached, want {want}");
                bool east = g.EvacZone.Average(t => t.x) >= g.Grid.W / 2.0;
                foreach (var e in fresh)
                {
                    bool rim = e.X == 0 || e.Y == 0 || e.X == g.Grid.W - 1 || e.Y == g.Grid.H - 1;
                    if (!rim) fails.Add($"(L) h{heat}: a withdrawal hostile landed off the board edge at ({e.X},{e.Y})");
                    if (east ? e.X < g.Grid.W / 2 : e.X >= g.Grid.W / 2) fails.Add($"(L) h{heat}: a withdrawal hostile landed in the far half at x {e.X}");
                    int dz = g.EvacZone.Min(t => Util.ChebyDist(t.x, t.y, e.X, e.Y));
                    if (dz < WithdrawalStandoff) fails.Add($"(L) h{heat}: a withdrawal hostile landed {dz} tiles from the exit — the exit is not a spawn point");
                }
                // the ceiling: keep calling until it stops, and it must stop exactly at the cap
                for (int k = 0; k < 20; k++) g.MaybeWithdrawalTrickle();
                if (g.WithdrawalSpawned != g.WithdrawalCap) fails.Add($"(L) h{heat}: {g.WithdrawalSpawned} withdrawal arrivals, the cap is {g.WithdrawalCap}");
                // ── (M) the clock does not double up, and the beacon cannot shortcut the exit ─────
                if (g.ClockMayReinforce) fails.Add("(M) the pressure clock may still reinforce a big-board RESCUE");
                if (g.HasBeaconAction) fails.Add("(M) the forward beacon is offered on a big-board extraction");
                detail.Append($"h{heat} withdrawal +{fresh.Count}; ");
            }

            // ── (N) the withdrawal flag turns the trickle off ────────────────────────────────
            {
                WithdrawalWaves = false;
                var g = Stage(36, 22, Objective.Rescue, 1200);
                g.CaptiveLocked = false;
                int before = g.Enemies.Count;
                g.MaybeWithdrawalTrickle();
                if (g.Enemies.Count != before) fails.Add("(N) SIGHTLINE_WITHDRAWAL=0 still fields the trickle");
                WithdrawalWaves = true;
            }

            // ── (O) B4: a big-board EVAC plays and reads as STEAL; the drive waits mid-board ────
            {
                var g = Stage(36, 22, Objective.Evac, 1301);
                if (g.Objective != Objective.Steal) fails.Add($"(O) 36x22 EVAC staged as {g.Objective}, want STEAL");
                if (!g.LootOnGround) fails.Add("(O) the loot is not on the ground at the start");
                if (!g.Grid.IsFloor(g.LootTile.x, g.LootTile.y)) fails.Add("(O) the loot sits on a tile nobody can stand on");
                int toSquad = Soldiers(g).Min(p => Util.ChebyDist(p.X, p.Y, g.LootTile.x, g.LootTile.y));
                if (toSquad < 6) fails.Add($"(O) the loot starts {toSquad} tiles from the squad");
                if (Codex.ObjectiveName(Objective.Evac) != "STEAL") fails.Add($"(O) a big-board EVAC reads '{Codex.ObjectiveName(Objective.Evac)}'");
                var g0 = Stage(18, 11, Objective.Evac, 1301);
                if (g0.Objective != (SmallEvac ? Objective.Rescue : Objective.Evac)) fails.Add($"(O) 18x11 EVAC staged as {g0.Objective}");
                Cfg.SetBoard(36, 22, 32);   // Cfg is GLOBAL: the control above just made `g` read as a small board
                detail.Append($"drive {toSquad} tiles out; ");

                // ── (P) GRAB — through the shared objective verb ───────────────────────────────
                var a = Soldiers(g)[0]; var b = Soldiers(g)[1];
                a.X = g.LootTile.x - 1; a.Y = g.LootTile.y; a.SyncPos();
                b.X = g.LootTile.x - 2; b.Y = g.LootTile.y; b.SyncPos();
                g.Selected = a;
                if (!g.HasHackAction || !g.CanHack(a) || g.LootVerbLabel(a) != "GRAB") fails.Add("(P) a soldier beside the loot is not offered GRAB");
                g.DoHack();
                if (g.Carrier != a || g.LootOnGround) fails.Add("(P) GRAB did not hand the loot to the soldier");
                if (!g.WithdrawalLive) fails.Add("(P) lifting the loot did not start the withdrawal");

                // ── (Q) PASS, then a carrier going down DROPS it ──────────────────────────────
                a.ActionsLeft = 2;
                if (g.LootVerbLabel(a) != "PASS" || !g.CanPass(a)) fails.Add("(Q) the carrier beside a squadmate is not offered PASS");
                g.Selected = a; g.DoHack();
                if (g.Carrier != b) fails.Add("(Q) PASS did not move the loot to the adjacent soldier");
                var dropAt = (b.X, b.Y);
                g.KillUnit(b);
                if (!g.LootOnGround || g.LootTile != dropAt) fails.Add($"(Q) the carrier went down and the loot did not drop where they fell (onGround {g.LootOnGround}, at {g.LootTile})");

                // ── (R) the CALL needs the loot; leaving without it loses ──────────────────────
                a.ActionsLeft = 2;
                IntoZone(g, new[] { a });
                g.Selected = a; g.DoBoard();
                if (g.CanCallEvac) fails.Add("(R) CALL EVAC offered with the loot still on the ground");
                foreach (var s0 in Soldiers(g).Where(p => !p.Downed)) { IntoZone(g, new[] { s0 }); s0.ActionsLeft = 2; g.Selected = s0; g.DoBoard(); }
                foreach (var d in g.Players.Where(p => p.Alive).ToList()) { d.Hp = 0; d.Alive = false; }
                g._anims.Clear();          // the drop leg's death beats are still queued; CheckEnd waits on them
                g.CheckEnd();
                if (g.Phase != (FailForward ? Phase.Barracks : Phase.Lose) || FailForward && !g._run.LastFailed) fails.Add($"(R) the squad left without the loot and the mission was not lost ({g.Phase})");
            }
            {
                var g = Stage(36, 22, Objective.Evac, 1302);
                var c = Soldiers(g)[0];
                c.X = g.LootTile.x; c.Y = g.LootTile.y + 1; c.SyncPos();
                g.Selected = c; g.DoHack();
                var mate = Soldiers(g)[1];
                IntoZone(g, new[] { mate, c });
                g.Selected = mate; g.DoBoard();
                if (!g.CanCallEvac) fails.Add("(R) the carrier is in the zone and one soldier is aboard, but CALL EVAC is refused");
                g.DoCallEvac();
                if (!g.LootAboard || g.Phase == Phase.PlayerTurn || g.Phase == Phase.Lose) fails.Add($"(R) calling with the carrier in the zone did not get the loot out ({g.Phase})");
            }

            // ── (S) a cleared field ends a STEAL, once the drive is in hand and whoever comes after it has come ──
            foreach (var (o, mode) in new[] { (Objective.Evac, clear0), (Objective.Evac, 0), (Objective.Rescue, clear0), (Objective.Rescue, 2) })
            {
                FieldClear = mode; bool ends = o == Objective.Rescue ? mode > 1 : mode > 0; string at = $"(S) {o} at {mode}";
                var g = Stage(36, 22, o, 1303); g._run.HeatLevel = 0; var c = Soldiers(g)[0]; var body = Soldiers(g)[1];
                void Wipe() { foreach (var e in g.Enemies) { e.Hp = 0; e.Alive = false; } g._anims.Clear(); g.CheckEnd(); }
                Wipe(); if (g.Phase != Phase.PlayerTurn) fails.Add($"{at}: it ended before the asset was reached");
                if (o == Objective.Evac) { g.Carrier = c; } else g.CaptiveLocked = false;
                Wipe(); if (g.Phase != Phase.PlayerTurn) fails.Add($"{at}: it ended before anybody came after the asset");
                for (int k = 0; k < 20; k++) g.MaybeWithdrawalTrickle();
                g._anims.Clear(); g.CheckEnd(); if (g.Phase != Phase.PlayerTurn) fails.Add($"{at}: it ended with {g.AliveEnemies().Count} of them on the board");
                if (g.BannerSub?.Contains("clear the field") != ends) fails.Add($"{at}: the banner says '{g.BannerSub}'");
                if (o == Objective.Evac) { g.Carrier = null; Wipe(); if (g.Phase != Phase.PlayerTurn) fails.Add($"{at}: it ended with the drive on the ground"); g.Carrier = c; }
                Wipe(); if ((g.Phase == Phase.Barracks) != ends) fails.Add($"{at}: the field is cleared and the phase is {g.Phase}");
                if (ends && !g._run.Report[0].StartsWith("FIELD CLEARED")) fails.Add($"{at}: the debrief says '{g._run.Report[0]}'");
                if (ends) cleared++;
            }
            FieldClear = clear0; if (cleared < 2) fails.Add($"(S) a cleared field ended {cleared} missions of two");
            detail.Append($"cleared fields {cleared}; ");

            // ── (F) the flag restores the pre-B1 rule on the same big board ──────────────────
            {
                StealOnEvac = false;
                ExtractionModel = false;
                var g = Stage(36, 22, Objective.Evac);
                if (g.ExtractionLive) fails.Add("(F) SIGHTLINE_EXTRACTION=0 left the rules live");
                IntoZone(g, Soldiers(g));
                g.CheckEnd();
                if (g.Phase == Phase.PlayerTurn) fails.Add("(F) the control: the old rule should end EVAC with the squad in the zone, and did not — (B) proves nothing without it");
                var gh = Stage(36, 22, Objective.Hack);
                if (gh.TaskExtractRules || gh.PendingEvac.Count > 0) fails.Add("(F) the flag left B2's hidden evac in place");
                StealOnEvac = true;
                var gs = Stage(36, 22, Objective.Evac);
                if (gs.Objective != Objective.Evac) fails.Add("(F) SIGHTLINE_EXTRACTION=0 left B4's EVAC->STEAL remap in place");
                var ge = Stage(36, 22, Objective.Escort);
                if (ge.Objective != Objective.Escort) fails.Add("(F) the flag left B3's ESCORT->RESCUE remap in place");
                ExtractionModel = true;
            }
        }
        catch (Exception e) { fails.Add($"threw: {e.GetType().Name}: {e.Message}"); }
        finally { ExtractionModel = m0; WithdrawalWaves = wv0; StealOnEvac = st0; FieldClear = clear0; Cfg.SetBoard(w0, h0, t0); }

        return fails.Count == 0
            ? "EXTRACTIONTEST: PASS (18x11 keeps today's rules; on a big board the squad standing in the zone does not end "
              + "an EVAC (the flag-off control does), BOARD takes a soldier off the field, CALL EVAC wins with the boarded and "
              + "the in-zone and leaves the soldier outside behind dead and off the roster, boarding everyone ends the mission "
              + "on its own, ESCORT will not call the bird with the asset on the ground, and a lost asset loses the mission; B2: a "
              + "big-board HACK hides a clear evac far from the terminal and opens it on completion instead of ending, a cleared "
              + "field wins a SABOTAGE outright, the clock fields no respawns there, and 18x11 HACK still ends on the task; B3: a "
              + "big-board ESCORT plays and reads as RESCUE with the asset well out from the squad, nothing arrives while it is "
              + "caged, then 1 (2 from heat 4) per turn on the board edge of the extraction's half but never within "
              + "6 tiles of the exit, up to 4 + heat/2 a mission, with no clock waves and no "
              + "forward beacon, and SIGHTLINE_WITHDRAWAL=0 turns the trickle off; B4: a big-board EVAC plays and reads as "
              + "STEAL with the drive on reachable floor mid-board, GRAB through the objective verb starts the withdrawal, PASS "
              + "hands it on, a carrier going down drops it where they fell, the CALL is refused without it, leaving without "
              + "it loses the mission, and calling with the carrier in the zone gets it out) [" + detail + "]"
            : "EXTRACTIONTEST: FAIL (" + string.Join(" | ", fails.Distinct()) + ") [" + detail + "]";
    }
}
