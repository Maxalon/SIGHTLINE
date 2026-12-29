using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// The part of TOWERTEST about the DOORMAN and his live wire (docs/TOWER.md §9): one in a tower and none elsewhere, in the
    /// place of somebody; what the wire does and to whom; when it is dead; how a walk goes round it, through it, or stops in
    /// front of it; and that nothing is told about a wire nobody has seen.
    static string TowerWire(Action<string> fail)
    {
        bool on0 = Storeys.Doorman, act0 = Storeys.Act2; int towers = 0, dealt = 0, hurt = 0, round = 0, thru = 0, stopped = 0, moved = 0;
        try
        {
            Storeys.Act2 = false;
            for (int floors = 4; floors <= 6; floors++) for (int seed = 0; seed < 8; seed++) foreach (var obj in RoomTestObjectives)
            {
                if (obj == Objective.Defend) continue;
                string at = $"wire seed{seed} {obj} x{floors}"; int m = 3 + seed % 7;
                Game Stage() => StageBoard(seed * 100 + floors * 7000, m, obj, seed % 3 * 4);
                Storeys.Tower = 0; if (Stage().Enemies.Any(e => e.Cls == "DOORMAN")) fail($"{at}: a doorman without a tower");
                Storeys.Tower = floors; Storeys.Doorman = false; var without = Stage(); var plain = without.Enemies.Select(e => (e.Cls, e.MaxHp, e.PodId, e.X, e.Y)).ToList(); var hvt = without.HasHvt ? without.Hvt.Cls : null;
                if (plain.Any(e => e.Cls == "DOORMAN")) fail($"{at}: SIGHTLINE_DOORMAN=0 does nothing");
                Storeys.Doorman = true; var g = Stage(); var gr = g.Grid; towers++;
                if (g.Enemies.Count != plain.Count) { fail($"{at}: {plain.Count} hostiles became {g.Enemies.Count}"); continue; }
                int other = Enumerable.Range(0, plain.Count).Count(i => { var e = g.Enemies[i]; return (e.Cls, e.MaxHp, e.PodId, e.X, e.Y) != plain[i]; });
                var men = g.Enemies.Where(e => e.Cls == "DOORMAN").ToList(); if (men.Count > 1 || other > men.Count) fail($"{at}: {men.Count} doormen, {other} hostiles are different");
                if (g.HasHvt && g.Hvt.Cls != hvt) fail($"{at}: the target became a {g.Hvt.Cls}");
                if (men.Count == 0) continue;
                dealt++; var d = men[0]; var i0 = g.Enemies.IndexOf(d); if (d.MaxHp != plain[i0].MaxHp || d.PodId != plain[i0].PodId) fail($"{at}: he is not the body he replaced");
                if (d.Wire is not { } w || gr.FloorAt(w.x) != floors - 2 || !g.TowerWays.Contains(w)) { fail($"{at}: no wire on a way to the floor of the task"); continue; }
                if (!g.WireLive(d)) { fail($"{at}: his wire is dead from the start"); continue; }

                // what it does
                var u = g.Players.First(p => !p.IsVip);
                int Cross(Unit p, int hp, bool down = false) { d.Wire = w; p.Hp = hp; (p.X, p.Y) = down ? (w.ox, w.oy) : (w.x, w.y); if (down) g.CrossWire(p, w.x, w.y); else g.CrossWire(p, w.ox, w.oy); return hp - p.Hp; }
                if (Cross(u, 9) != WireDmg || Cross(u, 9, true) != WireDmg) fail($"{at}: passing it does not cost {WireDmg}, up and down"); else hurt++;
                g.CrossWire(u, w.ox, w.oy); if (d.Wire != null || u.Hp != 9 - WireDmg) fail($"{at}: the wire does not burn out on the first who passes");
                if (Cross(u, 2) != 1 || Cross(u, 1) != 0) fail($"{at}: it takes the last hit point");
                if (g.Players.Find(p => p.IsVip) is { } vip) { var was = (vip.X, vip.Y); if (Cross(vip, 5) != 0) fail($"{at}: it hurts the captive"); (vip.X, vip.Y) = was; }
                var free = g.TowerWays.First(o => o != w); (u.X, u.Y) = (free.x, free.y); u.Hp = 9; g.CrossWire(u, free.ox, free.oy); if (u.Hp != 9) fail($"{at}: the other way costs too"); d.Wire = w;
                var (hx, hy) = (d.X, d.Y);
                foreach (var (what, act) in new (string, Action)[] { ("pinned", () => d.Pinned = 1), ("dazed", () => d.AddStatus(StatusKind.Disoriented, 1)), ("dead", () => d.Alive = false), ("gone", () => (d.X, d.Y) = (all0(g).x, all0(g).y)) })
                {
                    act(); if (Cross(u, 9) != 0) fail($"{at}: live while he is {what}");
                    d.Pinned = 0; d.Statuses.Clear(); d.Alive = true; (d.X, d.Y) = (hx, hy);
                }
                if (seed > 2) continue;

                // the walk
                g._anims.Clear(); d.Wire = w; g._cutWires.Clear(); Vision.Enabled = true; Vision.Reset(gr); Vision.Contacts.Clear(); u.Hp = u.MaxHp; (u.X, u.Y) = (w.ox, w.oy); u.SyncPos(); g.Selected = u; g.Phase = Phase.PlayerTurn; u.ActionsLeft = 2;
                foreach (var e in g.Enemies) if (e != d) e.Alive = false; g._wiresKnown.Clear(); g.NoteWires();
                if (g.WiresKnown.Count > 0) fail($"{at}: the squad knows of a wire nobody has seen");
                g.RecomputeMoveCost(); if (g.MoveCost[w.x, w.y] <= 0 || g.ThroughWire(w.x, w.y)) { fail($"{at}: the picture gives away a wire nobody has seen"); continue; }
                var path = g.WayTo(w.x, w.y); int steps = path.Count;
                if (!g.StoppedByWire(path, u.X, u.Y) || path.Count >= steps || path.Any(t => gr.FloorAt(t.x) != gr.FloorAt(w.ox))) fail($"{at}: the walk goes through a wire nobody has seen"); else stopped++;
                if (g.WiresKnown.Count != 1) fail($"{at}: he has stood in front of it and does not know it");
                g.RecomputeMoveCost();
                for (int x = 0; x < gr.AW; x++) for (int y = 0; y < gr.H; y++)
                {
                    if (g.MoveCost[x, y] <= 0) continue;
                    int px = u.X, py = u.Y; bool over = false; foreach (var t in g.WayTo(x, y)) { over |= g.WireOn(px, py, t.x, t.y) != null; (px, py) = t; }
                    if (over != g.ThroughWire(x, y)) { fail($"{at}: ({x},{y}) says {(over ? "nothing of the wire on" : "there is a wire on")} its way"); x = gr.AW; break; }
                    if (over) thru++; else if (gr.FloorAt(x) != gr.FloorAt(u.X)) round++;
                }
                // killed out of sight of either end: the squad knows it only when it has watched
                foreach (bool saw in new[] { false, true })
                {
                    for (int x = 0; x < gr.AW; x++) for (int y = 0; y < gr.H; y++) Vision.Tile[x, y] = Vision.Unseen;
                    d.Alive = true; d.Hp = 5; if (saw) Vision.Contacts.Add(d); g.KillUnit(d); g._anims.Clear();
                    if (g.WiresKnown.Count != (saw ? 0 : 1)) fail($"{at}: he died {(saw ? "in front of them and the sign still hangs" : "unseen and the sign is gone")}");
                    Vision.Contacts.Clear(); g._fellSeen.Clear();
                }
                g._wiresKnown.Add(w); d.Alive = true; d.Hp = d.MaxHp;
                g._wireNews = false; var range = g.MoveCost; d.Alive = false; for (int y = 0; y < gr.H; y++) Vision.Tile[w.x, y] = Vision.Visible;
                g.NoteWires(); if (g.WiresKnown.Count > 0) fail($"{at}: he is dead, his way is in sight, and the sign still hangs");
                if (g.MoveCost != range || !g._wireNews) fail($"{at}: the move range changes under a frame that is being drawn");
                g.WireNews(); if (g.ThroughWire(w.x, w.y) || g.MoveCost == range) fail($"{at}: the move range still has a dead wire in it");
                d.Alive = true; Vision.Enabled = false;

                // over to another way when somebody comes up there, and never back
                foreach (var p in g.Players) (p.X, p.Y) = (free.ox, free.oy);
                bool fog = AiFog; AiFog = false; var gone = new HashSet<(int, int)>();
                try
                {
                    for (int k = 0; k < 6 && d.Wire is { } now; k++)
                    {
                        var to = g.TowerWays.Where(o => gr.FloorAt(o.x) == floors - 2).OrderBy(o => o.x * 100 + o.y).ElementAt(k % 2); foreach (var p in g.Players) (p.X, p.Y) = (to.ox, to.oy);
                        if (g.DoorPlan(d) is not { } plan) continue;
                        if (plan.Path.Count > 0) (d.X, d.Y) = plan.Path[^1];
                        d.ActionsLeft = 1; if (!g.TowerAct(d, plan)) continue;
                        moved++; gone.Add((now.x, now.y)); if (gone.Contains((d.Wire.Value.x, d.Wire.Value.y))) fail($"{at}: he went back to a way he gave up");
                    }
                }
                finally { AiFog = fog; g._anims.Clear(); }
            }
            if (dealt * 10 < towers * 6) fail($"only {dealt} of {towers} towers have a doorman");
            if (hurt == 0 || round == 0 || thru == 0 || stopped == 0 || moved == 0) fail($"vacuous: hurt {hurt}, round {round}, through {thru}, stopped {stopped}, moved {moved}");
        }
        finally { Storeys.Doorman = on0; Storeys.Act2 = act0; Vision.Enabled = false; }
        return $"doorman in {dealt} of {towers}, {round} tiles round his wire and {thru} through it, {stopped} walks stopped, {moved} times over to another way";
        static (int x, int y) all0(Game g) => g.Grid.Pages().Select(p => (p.x0, 0)).First();
    }
}
