using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// Part of MARCHTEST: what stops a march is news, and what the note says agrees with the count of hostiles beside it.
    static List<string> MarchTellsTest(Func<int, int, Objective, Game> Stage, Action<Game> Alone, Func<Game, (int x, int y), bool> Send, Action<Game> Settle, Action<Game> Look)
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
            g.Note("SOMETHING ELSE", false); if (g.MarchNote != "SOMETHING ELSE") bad.Add($"(g) glimpse: an old one covers a new note: '{g.MarchNote}'");
        }
        return bad;
    }
}
