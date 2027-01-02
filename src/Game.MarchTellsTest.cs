using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// Part of MARCHTEST: what stops a march is news, and what the note says agrees with the count of hostiles beside it.
    /// For WORDTEST: a march that has just stopped for somebody who is out of sight again.
    internal void DebugGlimpse(Unit foe) { _anims.Clear(); Phase = Phase.PlayerTurn; var p = Players.First(q => q.Alive); _orders[p] = new MarchOrder { Goal = (p.X, p.Y), Slot = (p.X, p.Y), Acts = p.ActionsLeft }; _noteFoe = foe; StopMarch("HOSTILE IN SIGHT"); }

    static List<string> MarchTellsTest(Func<int, int, Objective, Game> Stage, Action<Game> Alone, Func<Game, (int x, int y), bool> Send, Action<Game, (int x, int y)> Send1, Func<int, Game> Bare, Action<Game> Settle, Action<Game> Look)
    {
        var bad = new List<string>();
        // ── a captive is freed and hostiles come after the squad: the first from a side stops the march, the next from there does not
        foreach (int floors in new[] { 0, 4 }) for (int seed = 0; seed < 4; seed++)
        {
            string at = $"(g) inbound, seed{seed} x{floors}"; var g = Stage(seed, floors, Objective.Rescue); if (g.Vip == null) { bad.Add($"{at}: no captive"); continue; }
            Settle(g); Alone(g); g.CaptiveLocked = false; var goal = g.EvacZone[g.EvacZone.Count / 2]; if (!Send(g, goal)) { bad.Add($"{at}: no order, '{g._marchNote}'"); continue; }
            var on = g.MarchSquad.Select(p => g.Grid.FloorAt(p.X)).ToList(); int below = on.Min() - 1, above = on.Max() + 1;
            bool Told(params int[] came) { g._marchNote = null; if (g._orders.Count == 0) Send(g, goal); g._oldNews = g.OldNews(came); g.ShowBanner("HOSTILE INBOUND - TEST", true, null); g._oldNews = false; return g._orders.Count == 0; }
            if (g._sides.Count > 0) bad.Add($"{at}: a side is known before anybody came");
            if (floors == 0) { if (!Told(0)) bad.Add($"{at}: the first did not stop it"); if (Told(0) || Told(0)) bad.Add($"{at}: the second from the same side stopped it"); }
            else
            {
                if (!Told(above) || Told(above) || Told(above + 1)) bad.Add($"{at}: from above, once and only once");
                if (!Told(on.Min()) || !Told(on.Min())) bad.Add($"{at}: on a floor the squad is on, and it went on");
                if (!Told(below, above) || Told(below, above)) bad.Add($"{at}: a new side among the two, once");
            }
            if (g._orders.Count == 0) Send(g, goal); g.ShowBanner("SOMETHING ELSE", true, null); if (g._orders.Count > 0) bad.Add($"{at}: other news no longer stops it");
            g.ResetMarch(); if (g._sides.Count > 0) bad.Add($"{at}: the sides outlive the mission");
        }
        // ── a hostile seen halfway along a walk: the note says so once they are out of sight again, and never where they went since
        {
            var g = Stage(1, 0, Objective.Eliminate); Settle(g); Alone(g); var e = g.Enemies.First(); (e.Hp, e.MaxHp, e.Alive) = (9, 9, true);
            IEnumerable<(int x, int y)> Find(bool seen) => Enumerable.Range(0, g.Grid.W * g.Grid.H).Select(i => (x: i % g.Grid.W, y: i / g.Grid.W)).Where(t => g.Grid.IsFloor(t.x, t.y) && (Vision.At(t.x, t.y) == Vision.Visible) == seen && g.UnitAt(t.x, t.y) == null);
            void Put((int x, int y) t) { (e.X, e.Y) = t; e.SyncPos(); Look(g); }
            var near = Find(true).First(); var dark = Find(false).ToList(); if (!Send(g, g.StageNear((g.Players[0].X, g.Players[0].Y), 6, 30, g.Grid.CostMap(g.Players[0].X, g.Players[0].Y, null, out _, 99999)).First())) bad.Add($"(g) glimpse: no order, '{g._marchNote}'");
            Put(near); if (!Vision.Shows(e)) bad.Add("(g) glimpse: the hostile was to stand in sight");
            g._noteFoe = e; g.StopMarch("HOSTILE IN SIGHT"); e.Alert = AlertLevel.Alert;
            if (g.MarchNote?.Contains("HOSTILE IN SIGHT") != true) bad.Add($"(g) glimpse: in sight, and it says '{g.MarchNote}'");
            foreach (var t in dark) { Put(t); if (!Vision.Shows(e)) break; } string s = g.MarchNote; if (Vision.Shows(e) || s?.Contains("OUT OF SIGHT AGAIN") != true || s.Contains("HOSTILE IN SIGHT")) bad.Add($"(g) glimpse: gone, beside {g.FoeCountHud}, and it says '{s}'");
            {   // another one in sight, asleep: the note is about the one that is gone, and does not deny the other
                var o = g.Enemies.First(q => q != e); (o.Hp, o.MaxHp, o.Alive, o.Alert) = (9, 9, true, AlertLevel.Unaware); (o.X, o.Y) = near; o.SyncPos(); Look(g); s = g.MarchNote;
                if (!Vision.Shows(o) || Vision.Shows(e) || s?.Contains("OUT OF SIGHT AGAIN") != true || !s.Contains("ANOTHER IS IN SIGHT")) bad.Add($"(g) glimpse: gone, another in sight {Vision.Shows(o)}, and it says '{s}'");
                o.Alive = false; Look(g); if (g.MarchNote?.Contains("ANOTHER") != false) bad.Add($"(g) glimpse: nobody else, and it says '{g.MarchNote}'");
            }
            Put(near); g._fellSeen.Clear(); e.Alive = false; if (g.MarchNote == null) bad.Add("(g) glimpse: dead unseen, and the note tells it by going");
            e.Alive = true; g.KillUnit(e); if (g.MarchNote != null) bad.Add($"(g) glimpse: seen to die, and it says '{g.MarchNote}'");
            g.Note("SOMETHING ELSE", false); if (g.MarchNote != "SOMETHING ELSE") bad.Add($"(g) glimpse: an old one covers a new note: '{g.MarchNote}'");
        }
        // ── (l) on raised ground, with one action left: a tile that takes two says so, and not only on which level it is
        {
            var g = Bare(1); g.Grid.Levels = true; for (int x = 0; x < g.Grid.W; x++) for (int i = 0; i < g.Grid.H; i++) g.Grid.Height[x, i] = 1;
            var u = g.MarchSquad[0]; (u.X, u.Y, u.Mobility, u.ActionsLeft) = (3, 5, 6, 1); u.SyncPos(); Look(g); g.Selected = u; g.RecomputeMoveCost(); g._plan = null; g.PathPreview.Clear(); (int x, int y) t = (u.X + u.MoveBudget / 2 + 3, 5);
            if (!(g.MoveCost[t.x, t.y] > u.MoveBudget) || View3D.LevelLine(g, t.x, t.y) != "LEVEL 1  TOO FAR FOR ONE ACTION") bad.Add($"(l) raised ground at {t}, {g.MoveCost[t.x, t.y]} of {u.MoveBudget}: '{View3D.LevelLine(g, t.x, t.y)}'");
        }
        // ── (l) who is in the way: not the first mate on the walk, who can be walked round, but the one who fills the only gap
        {
            var g = Bare(3); int y = 5; for (int i = 0; i < g.Grid.H; i++) if (i != y) g.Grid.Tiles[7, i] = TileType.HighCover;
            var sq = g.MarchSquad; for (int i = 0; i < sq.Count; i++) { (sq[i].X, sq[i].Y) = i switch { 0 => (3, y), 1 => (5, y), 2 => (7, y), _ => (1, 1 + i) }; (sq[i].Name, sq[i].Mobility) = ("MATE" + i, 6); sq[i].SyncPos(); }
            Look(g); g.Selected = sq[0]; g.SquadPicked = false; g.RecomputeMoveCost(); string s = g.MoveRefusal(9, y); if (s != "MATE2 IS IN THE WAY") bad.Add($"(l) a move through a gap MATE2 fills: '{s}'");
            Send1(g, (16, y)); if (g._orders.Count != 1 || g.MarchNote?.Contains("MATE2 HAS TO MAKE WAY") != true) bad.Add($"(l) a march through a gap MATE2 fills: {g._orders.Count} orders, '{g.MarchNote}'");
            // ── the way round them is there and takes both actions, with one left: the mate is the reason, not the distance; on flat ground the line at the pointer says it too
            {
                g.ResetMarch(); g.Grid.Tiles[7, y + 4] = TileType.Floor; sq[0].ActionsLeft = 1; sq[0].Mobility = 7; (sq[0].X, sq[0].Y) = (5, y); (sq[1].X, sq[1].Y) = (1, 1); sq[0].SyncPos(); sq[1].SyncPos(); Look(g); g.RecomputeMoveCost(); g._plan = null; g.PathPreview.Clear();
                s = g.MoveRefusal(9, y); string line = View3D.LevelLine(g, 9, y), far = View3D.LevelLine(g, 5, y + 4); int c = g.MoveCost[9, y];
                if (c <= sq[0].MoveBudget || s != "MATE2 IS IN THE WAY" || line != s) bad.Add($"(l) round MATE2 it costs {c} of {sq[0].MoveBudget}: '{s}', at the pointer '{line}'");
                g.Grid.Tiles[7, y + 4] = TileType.HighCover; sq[0].ActionsLeft = 2; sq[0].Mobility = 6; (sq[0].X, sq[0].Y) = (3, y); (sq[1].X, sq[1].Y) = (5, y); sq[0].SyncPos(); sq[1].SyncPos(); Look(g); g.RecomputeMoveCost();
            }
            // ── a click out of reach with somebody awake in sight: it says that there is no march either
            var e = g.Enemies[^1]; (sq[2].X, sq[2].Y) = (1, 9); sq[2].SyncPos(); g.ResetMarch(); Look(g); g.RecomputeMoveCost(); string calm = g.MoveRefusal(16, y);
            (e.Alive, e.Hp, e.MaxHp, e.Alert, e.X, e.Y) = (true, 9, 9, AlertLevel.Alert, 6, 1); e.SyncPos(); Look(g); s = g.MoveRefusal(16, y);
            if (!g.AwakeInSight || calm != "TOO FAR THIS TURN" || s != "TOO FAR THIS TURN, AND NO MARCH: HOSTILE IN SIGHT") bad.Add($"(l) out of reach: '{calm}', and with a hostile awake in sight ({g.AwakeInSight}) '{s}'");
            // ── right behind the wall, and a turn's walk round it: it says why
            { var was = (sq[0].X, sq[0].Y); bool scan0 = Vision.Enabled; Vision.Enabled = false; int far = g.Grid.H - 2; (sq[0].X, sq[0].Y) = (6, far); g.RecomputeMoveCost(); string near = g.MoveRefusal(8, far), away = g.MoveRefusal(16, far);
              if (near?.StartsWith("TOO FAR THIS TURN: THE WAY LEADS ROUND") != true || away?.StartsWith("TOO FAR THIS TURN") != true || away.Contains("ROUND")) bad.Add($"(l) behind the wall: '{near}', far off '{away}'"); (sq[0].X, sq[0].Y) = was; Vision.Enabled = scan0; g.RecomputeMoveCost(); }
            // ── a contact who is on alert, or becomes so after the note was written, is not called unaware
            foreach (var (was, now, says) in new[] { (AlertLevel.Unaware, AlertLevel.Unaware, "UNAWARE OF YOU"), (AlertLevel.Unaware, AlertLevel.Alert, "THEY KNOW YOU ARE HERE"), (AlertLevel.Suspicious, AlertLevel.Suspicious, "THEY ARE LOOKING") })
            {
                g.ResetMarch(); (e.X, e.Y) = (1, 0); e.Alive = false; Look(g); if (!Send(g, (16, y))) { bad.Add($"(l) contact: no order, '{g._marchNote}'"); break; }
                (e.X, e.Y, e.Alive, e.Alert) = (6, 1, true, was); e.SyncPos(); Look(g); g.MarchWatch(); e.Alert = now; s = g.MarchNote;
                if (g._orders.Count > 0 || s?.Contains(says) != true) bad.Add($"(l) a contact {was}, then {now}: {g._orders.Count} orders, '{s}'");
            }
        }
        // ── (w) the last stretch onto the zone: nobody is left a tile short of it with an action in hand, and the line at the pointer says whom a march will wait for
        {
            var g = Bare(4); var sq = g.MarchSquad; g.EvacZone.Clear(); for (int x = 14; x <= 17; x++) for (int q = 3; q <= 7; q++) g.EvacZone.Add((x, q));
            for (int i = 0; i < sq.Count; i++) { (sq[i].X, sq[i].Y, sq[i].Mobility) = (13 - i * 2, 4 + i % 2, 4); sq[i].SyncPos(); }
            sq[^1].ActionsLeft = 0; (sq[^1].X, sq[^1].Y) = (1, 5); sq[^1].SyncPos(); Look(g);
            (g.HoverX, g.HoverY, g.HoverValid) = (16, 5, true); g.SquadPicked = true; g.Selected = sq[0]; g._plan = g.OrderFor(16, 5, out _, out _); string line = g.MarchLine(16, 5);
            if (line?.Contains($"KEEPS NEAR {sq[^1].Name}") != true) bad.Add($"(w) one without an action far behind: '{line}'");
            if (!Send(g, (16, 5))) bad.Add($"(w) no order: '{g._marchNote}'");
            else
            {
                g._walkEnd = g._armedAt = -9; int turn = g._turnCount; g.RequestEndTurn(); for (int i = 0; i < 3000 && g._turnCount == turn && g.Phase == Phase.PlayerTurn && (i < 2 || g._walking || g._anims.Count > 0); i++) { g.Update(0.05f); Look(g); }
                if (g._turnCount != turn || g.Phase != Phase.PlayerTurn || g.MarchNote?.Contains("MARCH ON ENDS THE TURN") != true) bad.Add($"(w) the turn ended over {string.Join(", ", sq.Select(p => $"{p.Name} {p.X},{p.Y} {p.ActionsLeft}"))}: '{g.MarchNote}'");
            }
            sq[^1].ActionsLeft = 2; g.ResetMarch(); g._plan = g.OrderFor(16, 5, out _, out _); if (g.MarchLine(16, 5)?.Contains("KEEPS NEAR") == true) bad.Add("(w) everybody can act, and it says that it waits");
        }
        // ── one of the squad has no action left: whoever steps out of the way does not run on alone
        int alone = 0, sent = 0, turnLead = 0;
        for (int seed = 0; seed < 14; seed++) for (int spent = 0; spent < 4; spent++)
        {
            var g = Stage(seed, 0, Objective.Defend); if (g.MainSite == null) continue; Settle(g); Alone(g); var sq = g.MarchSquad; var seat = g.MainSite.Seat; if (spent >= sq.Count) continue;
            var way = g.Grid.CostMap(seat.x, seat.y, null, out _, 99999, toward: true); int Lead() { var l = sq.Select(p => way[p.X, p.Y]).OrderBy(c => c).ToList(); return l[1] - l[0]; }
            sq[spent].ActionsLeft = 0; int lead = turnLead = Lead(); if (!Send(g, seat)) continue;
            g._walkEnd = g._armedAt = -9; int turn = g._turnCount; g.RequestEndTurn();
            for (int i = 0; i < 3000 && g._turnCount == turn && g.Phase == Phase.PlayerTurn && (i < 2 || g._walking || g._anims.Count > 0); i++) { g.Update(0.05f); Look(g); if (g._anims.Count == 0 && g.Phase == Phase.PlayerTurn) turnLead = Lead(); }
            sent++; if (turnLead >= 10 && turnLead > lead + 4) alone++;
        }
        if (sent < 30 || alone > 1) bad.Add($"(m) one of them spent: {alone} of {sent} marches leave somebody alone in front");
        return bad;
    }
}
