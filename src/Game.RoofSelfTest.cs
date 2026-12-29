using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// Part of SIGHTLINE_TOWERTEST: the finale on the roof (docs/TOWER.md section 11). Who gets one; the board with 4, 5 and 6 floors; the
    /// force and what is held back of it; the edge, for both sides and for the boss; the boss's post; and a fight saved and loaded in its middle.
    static string RoofTests(Action<string> fail)
    {
        bool flag = Storeys.RoofFinale, curve = BoardCurve; int boards = 0, ledges = 0, lost = 0, arrivals = 0, seconds = 0, near = 0, far = 0, freed = 0, shocked = 0, waves = 0; string twins = "";
        try
        {
            Storeys.Tower = 0; Storeys.Act2 = true;
            foreach (Objective o in Enum.GetValues<Objective>()) if (Mission.TowerFloors(Run.MaxMissions, o, 7) != (o == Objective.Decapitate ? Mission.RoofFloors : 0)) fail($"mission {Run.MaxMissions} {o} has {Mission.TowerFloors(Run.MaxMissions, o, 7)} floors");
            Storeys.RoofFinale = false; if (Mission.TowerFloors(Run.MaxMissions, Objective.Decapitate, 7) != 0) fail("SIGHTLINE_ROOFFINALE=0 still has a roof");
            Storeys.RoofFinale = true; Storeys.Act2 = false; if (Mission.TowerFloors(Run.MaxMissions, Objective.Decapitate, 7) != 0) fail("act 1's finale is in a tower");
            Storeys.Act2 = true; BoardCurve = true;
            for (int floors = 4; floors <= 6; floors++) for (int seed = 0; seed < 10; seed++)
            {
                string at = $"roof finale seed{seed} x{floors}"; Game Stage() => StageBoard(seed * 37 + floors, Run.MaxMissions, Objective.Decapitate, seed % 3 * 4);
                Storeys.Tower = floors; var g = Stage(); var gr = g.Grid; boards++;
                if (!g.RoofFight || Atlas.Top != floors - 1) { fail($"{at}: not in a tower"); continue; }
                var all = g.MainSite.Floors.ToList(); int n = floors, top = n - 1; var p0 = g.Players.First();
                if (Mission.TowerTrouble(gr, g.MainSite, p0.X, p0.Y, out _) is { } bad) fail($"{at}: somebody is shut in, or out, on the {bad.Name}");
                if (g.Players.Any(p => gr.FloorAt(p.X) != Mission.RoofStart(n) || !gr.IsFloor(p.X, p.Y)) || g.Players.Select(p => (p.X, p.Y)).Distinct().Count() != g.Players.Count) fail($"{at}: the squad does not stand on floor {Mission.RoofStart(n)}");
                if (!g.SabotageSites.Select(s => gr.FloorAt(s.x)).SequenceEqual(Mission.RelayFloors(n))) fail($"{at}: the relays are on floors {string.Join(",", g.SabotageSites.Select(s => gr.FloorAt(s.x)))}");
                if (all[top].Tiles.Count <= all[0].Tiles.Count * 5 / 4) fail($"{at}: a roof of {all[top].Tiles.Count} tiles over a house of {all[0].Tiles.Count}");
                int cover = all[top].Tiles.Count(q => gr.Tiles[q.x, q.y] != TileType.Floor); if (cover < 12) fail($"{at}: {cover} pieces of cover on the roof");
                if (all[top].Doors.Count != 3) fail($"{at}: {all[top].Doors.Count} ways up to the roof");
                if (gr.FloorAt(g.Hvt.X) != top || gr.HeightAt(g.Hvt.X, g.Hvt.Y) != 1) fail($"{at}: the boss is not on its pad, level {gr.HeightAt(g.Hvt.X, g.Hvt.Y)}");
                foreach (var e in g.Enemies) { if (!gr.IsFloor(e.X, e.Y) || g.Enemies.Any(o => o != e && (o.X, o.Y) == (e.X, e.Y))) fail($"{at}: {e.Cls} of pod {e.PodId} stands in something at ({e.X},{e.Y}), {gr.Tiles[e.X, e.Y]}"); if (gr.FloorAt(e.X) <= Mission.RoofStart(n)) fail($"{at}: {e.Cls} waits where the squad starts"); }
                if (!g.Enemies.Any(e => gr.FloorAt(e.X) == top - 1)) fail($"{at}: nobody at the relay under the roof");
                if (g.Enemies.Count(e => gr.FloorAt(e.X) == top) != 3) fail($"{at}: {g.Enemies.Count(e => gr.FloorAt(e.X) == top)} on the roof");
                if (g.HeldBack == 0) fail($"{at}: nobody is held back");
                // both relays have a guard before anybody is held back; the lower one stands by the ladder up; the ward does not stop the boss's gun
                foreach (var s in g.SabotageSites) if (!g.Enemies.Any(e => gr.FloorAt(e.X) == gr.FloorAt(s.x))) fail($"{at}: nobody guards the relay on floor {gr.FloorAt(s.x)}");
                int Way(Game q) { var cm = q.Grid.CostMap(q.SabotageSites[0].x, q.SabotageSites[0].y, null, out _, 99999, toward: true); var up = q.MainSite.Floors.ElementAt(gr.FloorAt(q.SabotageSites[0].x) + 1); return up.Tiles.Where(t => q.Grid.IsFloor(t.x, t.y)).Min(t => cm[t.x, t.y]); }
                near += Way(g); if (g.WardIdles(g.Hvt)) fail($"{at}: the warded boss sits its turn out");
                Storeys.RelayAtLadder = Storeys.BothGuarded = RoofWardFires = false;
                try { var old = Stage(); far += Way(old); if (!old.WardIdles(old.Hvt)) fail($"{at}: SIGHTLINE_ROOFWARD=0 and it still shoots"); if (old.HeldBack < g.HeldBack) fail($"{at}: SIGHTLINE_ROOFGUARD=0 holds back {old.HeldBack}, not {g.HeldBack}"); if (old.HeldBack > g.HeldBack) freed++; }
                finally { Storeys.RelayAtLadder = Storeys.BothGuarded = RoofWardFires = true; }
                // the edge: gaps that fall all the way, and no other way down that far
                var edge = g.Ledges(top).ToList(); ledges += edge.Count; if (edge.Count != 6) fail($"{at}: {edge.Count} gaps in the parapet");
                foreach (var q in edge) if (!gr.Push(q.x, q.y, q.dx, q.dy, out int fall, out int lx, out int ly) || fall <= Heights.Max || gr.FloorAt(lx) != 0) fail($"{at}: the gap at ({q.x},{q.y}) falls {fall} levels");
                Storeys.RoofFinale = false; Storeys.Tower = 0; Storeys.Act2 = false; var flat = Stage(); int force = flat.Enemies.Count + flat.HeldBack; Storeys.RoofFinale = Storeys.Act2 = true; Storeys.Tower = floors;
                g = Stage(); if (!flat.WardIdles(flat.Hvt)) fail($"{at}: act 1's warded boss shoots"); if (force != g.Enemies.Count + g.HeldBack) fail($"{at}: {g.Enemies.Count} hostiles and {g.HeldBack} held back, {force} in act 1's finale");
                if (seed < 3) { RoofBacklash(Stage, at, fail, ref shocked); RoofEdge(Stage, at, fail, ref lost); RoofArrivals(Stage(), at, force, fail, ref arrivals, ref waves); RoofSecond(Stage, at, force, seed, fail, ref seconds); }
            }
            twins = RoofTwins(fail);
        }
        finally { Storeys.RoofFinale = flag; BoardCurve = curve; }
        if (seconds == 0) fail("vacuous: no second try"); if (waves == 0) fail("vacuous: nobody came in two parts"); if (shocked == 0) fail("vacuous: no relay shocked anybody"); if (lost == 0) fail("vacuous: nobody went over the edge"); if (arrivals == 0) fail("vacuous: nobody came up from below");
        if (near >= far || freed == 0) fail($"the lower relay is {near / 2} tiles from the way up over all boards, {far / 2} without the rule; {freed} boards with a guard more");
        return $"{boards} roof finales (lower relay {near / 2 / Math.Max(1, boards)} tiles from the floor above, {far / 2 / Math.Max(1, boards)} before), {ledges} gaps, {lost} over the edge, {arrivals} from below, {seconds} second tries, {shocked} shocked by a relay, {twins}";
    }

    /// The queue run dry, and nothing else of the game with it.
    void Settle() { for (int i = 0; i < 4000 && _anims.Count > 0; i++) { var a = _anims[0]; a.OnStart(this); for (int k = 0; k < 300 && !a.Update(this, 0.05f); k++) { } if (_anims.Count > 0 && _anims[0] == a) _anims.RemoveAt(0); } }

    /// A relay is cut with the real order: whoever is on its floor or on the roof has an action less and is dazed, the others are not. The same
    /// when a burning one is cut again. Not with the switch off, and never on act 1's board.
    static void RoofBacklash(Func<Game> stage, string at, Action<string> fail, ref int shocked)
    {
        int was = RoofShock;
        void Cut(Game g, int relay)
        {
            var (x, y) = g.SabotageSites[relay]; var p = g.Players[0];
            var t = g.MainSite.Floors.First(f => f.Contains(x, y)).Tiles.First(q => g.Grid.Near(q.x, q.y, x, y, 1) && q != (x, y) && g.Grid.IsFloor(q.x, q.y) && g.UnitAt(q.x, q.y) == null);
            (p.X, p.Y) = t; p.SyncPos(); p.BeginTurn(); g.Selected = p; int n = g.SabotageBlown.Count; g.DoHack(); if (g.SabotageBlown.Count != n + 1) fail($"{at}: the relay is not cut");
        }
        void Look(Game g, int relay, bool on, string what, ref int hits)
        {
            int f = g.Grid.FloorAt(g.SabotageSites[relay].x);
            foreach (var e in g.Enemies.Where(e => e.Alive))
            {
                bool due = on && (g.Grid.FloorAt(e.X) == f || g.Grid.FloorAt(e.X) == Atlas.Top); if (e.HasStatus(StatusKind.Stun) != due || e.HasStatus(StatusKind.Disoriented) != due) { fail($"{at}, {what}: {e.Cls} on floor {g.Grid.FloorAt(e.X)} is {(due ? "not " : "")}shocked by the relay on {f}"); return; }
                int full = e.ActionsLeft = 2; g.TickStatuses(e); if (e.ActionsLeft != (due ? full - 1 : full)) fail($"{at}, {what}: {e.Cls} has {e.ActionsLeft} actions"); if (due) hits++;
                if (e.HasStatus(StatusKind.Stun) || e.HasStatus(StatusKind.Disoriented) != due) fail($"{at}, {what}: a shock does not last one turn"); e.Statuses.Clear();
            }
        }
        try
        {
            foreach (int mode in new[] { 3, 0 })
            {
                RoofShock = mode; var g = stage(); bool on = mode != 0;
                if (g.EdgeBrief.Any(l => l.Contains("SHOCKS")) != on || (g.ShockHint != "") != on) fail($"{at}: the briefing and the rule disagree, SIGHTLINE_ROOFSHOCK={mode}");
                Cut(g, 0); Look(g, 0, on, "first cut", ref shocked); Cut(g, 1); Look(g, 1, on, "second cut", ref shocked);
                g.WardFalls(); g.EnvDamage(g.Hvt, 99, "HIT", Pal.Foe); g.WardFalls(); if (!g.RelayLit) { fail($"{at}: no relay burns"); continue; }
                int lit = g.LitRelay; Cut(g, lit); Look(g, lit, on, "cut again", ref shocked);
            }
        }
        finally { RoofShock = was; }
    }

    static void RoofEdge(Func<Game> stage, string at, Action<string> fail, ref int lost)
    {
        void Over(Game g, Unit by, Unit who)
        {
            var q = g.Ledges(Atlas.Top).First(l => g.Grid.IsFloor(l.x - l.dx, l.y - l.dy)); (who.X, who.Y) = (q.x, q.y); who.SyncPos(); (by.X, by.Y) = (q.x - q.dx, q.y - q.dy); by.SyncPos();
            g.Grid.Push(q.x, q.y, q.dx, q.dy, out int fall); if (g.LedgeWord(who, fall) == null) fail($"{at}: nothing says what the shove does");
            g.Enqueue(new ShoveAnim(by, who, q.dx, q.dy), by.Team); g.Settle();
        }
        void Down(Game g) { for (int i = 0; i < g.SabotageSites.Count; i++) g.SabotageBlown.Add(i); g.RelayCut(); g.WardFalls(); g._anims.Clear(); foreach (var e in g.Enemies) e.SyncPos(); }
        var a = stage(); var s = a.Players[0]; Over(a, a.Enemies.First(e => e != a.Hvt), s); if (s.Alive || s.Downed) fail($"{at}: a soldier over the edge is {(s.Downed ? "down" : "alive")}"); else lost++;
        var b = stage(); var f = b.Enemies.First(e => e != b.Hvt); Over(b, b.Players[0], f); if (f.Alive) fail($"{at}: a hostile survives the edge"); else lost++;
        var w = stage(); int hp = w.Hvt.Hp; Over(w, w.Players[0], w.Hvt); if (!w.Hvt.Alive || w.Hvt.Hp != hp || w.Grid.FloorAt(w.Hvt.X) != Atlas.Top) fail($"{at}: the warded boss went over the edge");
        var c = stage(); Down(c); int backs = 0;
        for (int i = 0; i <= WardBack; i++)
        {
            int mark = c.NextMark; Over(c, c.Players[0], c.Hvt);
            if (i == WardBack) { if (c.Hvt.Alive) fail($"{at}: the boss survives the edge with no ward left"); else lost++; break; }
            if (!c.Hvt.Alive || c.Hvt.Hp != mark || !c.Warded(c.Hvt) || !c.RelayLit || c.Grid.FloorAt(c.Hvt.X) != Atlas.Top) { fail($"{at}: the ward does not catch the boss, {c.Hvt.Hp} HP of {mark}"); break; }
            backs++; c.SabotageBlown.Add(c.LitRelay); c.RelayCut();
        }
        // through the skylight it is one floor, and that kills nobody who is not on his last points
        var d = stage(); var t = d.Players[0]; var top = d.MainSite.Floors.Last(); var way = top.Doors[2]; int h0 = t.Hp;
        (t.X, t.Y) = (way.x, way.y); t.SyncPos(); foreach (var (dx, dy) in Around) if (!top.Contains(t.X + dx, t.Y + dy) && d.Grid.Push(t.X, t.Y, dx, dy, out int one))
        { if (d.Deadly(one)) fail($"{at}: the skylight is {one} levels deep"); d.Enqueue(new ShoveAnim(d.Hvt, t, dx, dy), Team.Enemy); d.Settle(); if (!t.Alive || t.Hp < h0 - 2) fail($"{at}: the skylight took {h0 - t.Hp}"); break; }
    }

    /// The second try, after an escape and after a wipe, with nobody, some and all of the guard killed on the first.
    static void RoofSecond(Func<Game> stage, string at, int force, int seed, Action<string> fail, ref int seconds)
    {
        Game Lose(bool wipe, int kills)
        {
            var g = stage(); g._run.CheckpointUsed = false; g._run.FinaleGuard = 0; g.Phase = Phase.PlayerTurn;
            foreach (var e in g._reserve.ToList()) { g._reserve.Remove(e); g.Enemies.Add(e); }
            foreach (var e in g.Enemies.Where(e => e != g.Hvt).Take(kills).ToList()) { e.Hp = 0; e.Alive = false; }
            if (wipe) foreach (var p in g.Players) { p.Hp = 0; p.Alive = false; } else { for (int i = 0; i < g.SabotageSites.Count; i++) g.SabotageBlown.Add(i); g.RelayCut(); g.WardFalls(); g._lift = 0; }
            g._anims.Clear(); g.CheckEnd(); g._anims.Clear(); return g;
        }
        void Look(Game g, string what, int guard)
        {
            if (g.Phase != Phase.PlayerTurn || !g._run.CheckpointUsed || !g.RoofFight || !g.RelayStage) { fail($"{what}: no second try ({g.Phase})"); return; }
            if (g.Enemies.Count != 1 + guard || g.HeldBack != 0) fail($"{what}: {g.Enemies.Count} hostiles and {g.HeldBack} held back, not 1 and {guard}");
            if (g.Enemies.Any(e => g.Grid.FloorAt(e.X) != Atlas.Top)) fail($"{what}: somebody is not on the roof");
            if (g.Hvt.Hp != g.Hvt.MaxHp) fail($"{what}: the boss has {g.Hvt.Hp} of {g.Hvt.MaxHp}");
            if (g.BriefLines == null || !g.BriefLines.Any(l => l.StartsWith("SECOND TRY") && l.Contains(g.GuardLeft))) fail($"{what}: the briefing does not say it");
        }
        if (Heat.LastSquad(stage()._run.HeatLevel)) return;                  // no second try up there
        foreach (bool wipe in new[] { false, true }) foreach (int kills in new[] { 0, force - 2, force - 1 })
        {
            string what = $"{at}, second try after {(wipe ? "a wipe" : "an escape")} with {kills} killed"; int guard = Math.Min(Mission.SecondGuard, force - 1 - kills);
            var g = Lose(wipe, kills); Look(g, what, guard); seconds++;
            if (g.BannerSub?.Contains(g.GuardLeft ?? "?") != true) fail($"{what}: the banner says '{g.BannerSub}'");
            // closed and opened again before the first turn is over; then a file of an older version, which has the whole force
            g._run = SaveGame.Copy(g._run); g.SetupMission(Run.MaxMissions); Look(g, what + ", loaded", guard);
            g._run = SaveGame.FromText(System.Text.RegularExpressions.Regex.Replace(SaveGame.Text(g._run), "\"FinaleGuard\": *\\d+,", "")); g.SetupMission(Run.MaxMissions);
            if (g._run.FinaleGuard != 0 || g.Enemies.Count + g.HeldBack <= 1 + Mission.SecondGuard || g.BriefLines?.Any(l => l.StartsWith("SECOND TRY")) == true) fail($"{what}: an older save has {g.Enemies.Count + g.HeldBack} hostiles");
        }
        Storeys.GuardFellBack = false;
        try { var g = Lose(seed == 1, 1); if (g._run.FinaleGuard != 0 || g.Enemies.Count + g.HeldBack <= 1 + Mission.SecondGuard) fail($"{at}: SIGHTLINE_ROOFSECOND=0 and {g.Enemies.Count + g.HeldBack} hostiles on the second try"); }
        finally { Storeys.GuardFellBack = true; }
    }

    static void RoofArrivals(Game g, string at, int force, Action<string> fail, ref int arrivals, ref int waves)
    {
        int held = g.HeldBack; for (int i = 0; i < g.SabotageSites.Count; i++) g.SabotageBlown.Add(i);
        int posts = g.Enemies.Count(e => g.Grid.FloorAt(e.X) < Atlas.Top); if (posts > RoofPosts) fail($"{at}: {posts} hostiles at the relays");
        if (held > RoofWave && !g.EdgeBrief.Any(l => l.Contains("at a time"))) fail($"{at}: the briefing does not say that {held} come in parts");
        g.RelayCut(); for (int turn = 0; turn < 12 && g.HeldBack > 0; turn++) { int was = g.HeldBack; g._turnCount++; g.WardFalls(); if (was - g.HeldBack > RoofWave) fail($"{at}: {was - g.HeldBack} come at once"); if (was > g.HeldBack && g.HeldBack > 0) waves++; g._anims.Clear(); foreach (var e in g.Enemies) e.SyncPos(); }
        if (g.HeldBack > 0) { fail($"{at}: {g.HeldBack} of {held} never came"); return; }
        if (g.Enemies.Count != force) fail($"{at}: {g.Enemies.Count} hostiles after they came, {force} in act 1's finale");
        int low = g.Players.Min(p => g.Grid.FloorAt(p.X));
        foreach (var e in g.Enemies.TakeLast(held)) { arrivals++; if (g.SquadSeesTile(e.X, e.Y)) fail($"{at}: {e.Cls} appears in sight"); if (g.Grid.FloorAt(e.X) >= Math.Max(1, low) || g.Grid.FloorAt(e.X) > Mission.RoofStart(Atlas.Top + 1)) fail($"{at}: {e.Cls} comes from floor {g.Grid.FloorAt(e.X)}, the squad is on {low}"); }
    }

    /// The fight saved at every turn, with the ward down from turn 3 on, a relay burning and the held back on their way; loaded into another
    /// game and played on: the same rules at every turn.
    static string RoofTwins(Action<string> fail)
    {
        int loads = 0, turns = 0, burning = 0, pending = 0, came = 0;
        for (int seed = 0; seed < 4; seed++)
        {
            int floors = 4 + seed % 3; Storeys.Tower = floors; BoardCurve = false; string at = $"roof twin {seed} x{floors}";
            var c = new TwinCase { Name = at, Obj = Objective.Decapitate, Mission = Run.MaxMissions, W = Mission.TowerBoardW, H = Mission.TowerBoardH, Seed = 960 + seed, Tough = 40, Policy = seed < 2 ? "search" : "greedy" };
            var g = new Game().TwinStart(c); if (!g.RoofFight) { fail($"{at}: not in a tower"); continue; }
            void Stage(Game q)
            {
                if (q.Phase != Phase.PlayerTurn) return;
                if (q._turnCount == 2 && q.RelayStage) { for (int k = 0; k < q.SabotageSites.Count; k++) q.SabotageBlown.Add(k); q.RelayCut(); q.WardFalls(); }
                if (q._turnCount == 3 && !q.RelayLit && q.LiftOn && q.Hvt is { Alive: true }) q.EnvDamage(q.Hvt, 99, "BURN", Pal.Foe);
                q._anims.Clear(); foreach (var u in q.Enemies) u.SyncPos();
            }
            var snaps = new List<byte[]>(); var hashes = new List<ulong>(); int fr = 0;
            while (snaps.Count < 40 && g.RunToCheckpoint(ref fr)) { g.MarkWritten(); Stage(g); if (g.Hvt is { Alive: true } b && g.Grid.FloorAt(b.X) != Atlas.Top) { fail($"{at}: the boss is on floor {g.Grid.FloorAt(b.X)} on turn {g._turnCount}"); break; } snaps.Add(g.CaptureMission()); hashes.Add(g.RulesHash()); }
            if (snaps.Count < 4) { fail($"{at}: only {snaps.Count} turns"); continue; }
            foreach (int i in Enumerable.Range(0, Math.Min(6, snaps.Count)).Append(snaps.Count - 1).Distinct())
            {
                Cfg.SetBoard(26, 16); Util.Reseed(77 + i); int f2 = 0;
                var h = new Game { NoPersist = true, AutoPlay = true }; h.SetPolicy(c.Policy); h.StartMission(2); h.RunToCheckpoint(ref f2); h.ForcedObjective = c.Obj;
                if (DecodeMission(DecOf(snaps[i])) is not { } snap) { fail($"{at}: the save of turn {i} does not read back"); break; }
                bool off = i == 2; if (off) { Storeys.Tower = 0; Storeys.RoofFinale = false; }                  // opened without the switches
                try { h.RestoreMission(snap, 2); } finally { Storeys.Tower = floors; Storeys.RoofFinale = true; }
                loads++; if (h.RelayLit) burning++; if (h.HeldBack > 0 && !h.RelayStage) pending++; if (h.HeldBack == 0) came++;
                if (!h.RoofFight || h.Ledges(Atlas.Top).Count() < 4) { fail($"{at}: loaded without its roof"); break; }
                for (int k = i; k < snaps.Count; k++)
                {
                    if (k > i) { if (!h.RunToCheckpoint(ref f2)) { fail($"{at}: loaded at {i} it ended early, at {k}"); break; } h.MarkWritten(); Stage(h); h.CaptureMission(); }
                    turns++; if (h.RulesHash() != hashes[k]) { fail($"{at}: loaded at {i} it differs at {k}"); break; }
                }
            }
        }
        if (burning == 0 || pending == 0 || came == 0) fail($"vacuous: loaded {burning} times with a burning relay, {pending} with somebody on the way, {came} with them there");
        return $"{loads} loads in the fight ({burning} with a relay burning, {pending} with a reserve on its way), {turns} turns compared";
    }
}
