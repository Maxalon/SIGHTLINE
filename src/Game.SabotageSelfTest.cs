using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_SABSHOCKTEST: a SABOTAGE on a big board outside towers (src/Game.WayOut.cs): the board is the old one to the tile, any two charges open the way out, and each shocks
    /// whoever is in its ring and nobody else. Red with SIGHTLINE_SABSHOCK=0 and SIGHTLINE_SABNEED=3.
    public static string SabotageSelfTest()
    {
        var fails = new List<string>(); void Is(bool ok, string what) { if (!ok && fails.Count < 12) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile, tower0 = Storeys.Tower; bool curve0 = BoardCurve, vis0 = Vision.Enabled, act0 = Storeys.Act2; int shock0 = SabShock, bot0 = BotShock;
        int boards = 0, first = 0, shocks = 0, out_ = 0, towers = 0, bot = 0, idle = 0;
        try
        {
            BoardCurve = true; Vision.Enabled = false;
            Game Stage(bool on, int seed, int m) { SabShock = on ? shock0 : 0; return StageBoard(seed, m, Objective.Sabotage); }
            string Where(Game g) => string.Join(" ", g.Enemies.Select(e => $"{e.X},{e.Y},{e.PodId},{e.Cls},{e.MaxHp}")) + "|" + string.Join(" ", g.Players.Select(p => $"{p.X},{p.Y}")) + "|" + string.Join(" ", g.SabotageSites);
            for (int m = 2; m <= Run.MaxMissions; m++) for (int s = 0; s < 14; s++)
            {
                string at = $"m{m} seed {s}"; int seed = 6300 + s * 20 + m;
                var old = Stage(false, seed, m); string was = Where(old); Is(old.ChargesAsked == old.SabotageSites.Count && old.ShockRing(0) == null && !old.Enemies.Any(e => old.ChargeShocks(e, 0)), $"{at}: something of the rule with the rule off");
                // ── A: nobody is added and nobody is moved ──
                var g = Stage(true, seed, m); Is(Where(g) == was, $"{at}: the board is another one"); if (!BigBoard) { Is(!g.SabRule, $"{at}: the rule acts on a small board"); continue; }
                boards++; Is(!g.Enemies.Any(g.HoldsTheExit), $"{at}: somebody waits at the EVAC"); if (g.Enemies.Any(e => Enumerable.Range(0, 3).Any(i => g.ChargeShocks(e, i)))) first++;
                // ── B: two are enough, and the words say so ──
                Is(g.ChargesAsked == 2 && g.SabotageSites.Count == 3, $"{at}: it asks for {g.ChargesAsked} of {g.SabotageSites.Count}");
                g.BeginBriefing(m); string brief = string.Join(" ", g.BriefLines ?? Array.Empty<string>()); Is(brief.Contains("any two of the three machines") && brief.Contains($"within {SabShock} tiles"), $"{at}: the briefing says {brief}");
                // ── C: a charge shocks whoever is in its ring, awake or not, and nobody else ──
                g.Phase = Phase.PlayerTurn; int spare = (s + m) % 3; var set = Enumerable.Range(0, 3).Where(i => i != spare).ToList();
                foreach (int i in set)
                {
                    var (x, y) = g.SabotageSites[i]; var p = g.Players[0]; bool Free((int x, int y) t) => g.Grid.InBounds(t.x, t.y) && g.Grid.IsFloor(t.x, t.y) && !g.Enemies.Any(e => e.Alive && (e.X, e.Y) == t) && !g.Players.Any(q => (q.X, q.Y) == t);
                    var stand = Enumerable.Range(0, 9).Select(k => (x: x + k % 3 - 1, y: y + k / 3 - 1)).Where(t => Free(t) && g.Grid.Near(t.x, t.y, x, y, 1)).ToList(); if (stand.Count == 0) { fails.Add($"{at}: nobody can stand by machine {i}"); break; }
                    (p.X, p.Y) = stand[0]; p.SyncPos(); p.BeginTurn(); g.Selected = p; Is(g.ShockRing(i) == true && g.ShockRing(spare) == false, $"{at}: the rings are {g.ShockRing(i)} and {g.ShockRing(spare)}");
                    // one is put on the edge of the ring, one just outside of it
                    var inside = g.Enemies.FirstOrDefault(e => e.Alive && !e.HasStatus(StatusKind.Stun)); var outside = g.Enemies.LastOrDefault(e => e.Alive && e != inside && !e.HasStatus(StatusKind.Stun));
                    (int, int) Ring(float a, float b) => Enumerable.Range(0, 400).Select(k => (x: x + k % 20 - 10, y: y + k / 20 - 10)).Where(t => Free(t) && Util.TileDist(t.x, t.y, x, y) is var d && d > a && d <= b).DefaultIfEmpty((-1, -1)).First();
                    if (inside == null || outside == null || Ring(SabShock - 1, SabShock) is not (>= 0, _) a1 || Ring(SabShock, SabShock + 1.4f) is not (>= 0, _) a2) continue;
                    (inside.X, inside.Y) = a1; inside.SyncPos(); (outside.X, outside.Y) = a2; outside.SyncPos(); inside.OnOverwatch = outside.OnOverwatch = true; bool sleeps = !inside.Active;
                    g.DoHack(); g._anims.Clear(); Is(g.SabotageBlown.Contains(i), $"{at}: the charge is not set"); shocks++;
                    Is(inside.HasStatus(StatusKind.Stun) && inside.HasStatus(StatusKind.Disoriented) && !inside.OnOverwatch, $"{at}: whoever is in the ring is not shocked"); Is(!sleeps || inside.Alert != AlertLevel.Unaware, $"{at}: it sleeps on");
                    Is(!outside.HasStatus(StatusKind.Stun), $"{at}: whoever is outside of the ring is shocked");
                }
                // ── D: then the way out is open and the spare machine is left alone ──
                if (g.SabotageBlown.Count == 2 && g.Enemies.Any(e => e.Alive))
                {
                    g.CheckEnd(); out_++; Is(g.EvacOpen, $"{at}: two charges, and the way out is shut"); var (x, y) = g.SabotageSites[spare]; var p = g.Players[0];
                    foreach (var t in Enumerable.Range(0, 9).Select(k => (x: x + k % 3 - 1, y: y + k / 3 - 1)).Where(t => g.Grid.InBounds(t.x, t.y) && g.Grid.IsFloor(t.x, t.y) && g.Grid.Near(t.x, t.y, x, y, 1)).Take(1)) (p.X, p.Y) = t;
                    p.BeginTurn(); Is(!g.CanHack(p) && !g.WorkAtHand && g.ShockRing(spare) == null, $"{at}: the third charge is still offered");
                }
            }
            // ── E: a tower is as it was ──
            Storeys.Act2 = true;
            for (int s = 0; s < 6; s++) { Storeys.Tower = 4 + s % 3; string was = Where(Stage(false, 7600 + s, 4 + s)); var g = Stage(true, 7600 + s, 4 + s); towers++; Is(Where(g) == was && g.ChargesAsked == g.SabotageSites.Count && !g.Enemies.Any(g.HoldsTheExit), $"tower {s}: the rule acts in it"); }
            // ── F: the bot sets the charge before it shoots when it sees somebody in the ring, and only then; never in the old mission ──
            for (int s = 0; s < 40; s++) foreach (bool on in new[] { true, false })
            {
                Storeys.Act2 = false; Storeys.Tower = tower0; var g = Stage(on, 8800 + s, 4 + s % 5); if (Atlas.Tall || !BigBoard) continue; g.Phase = Phase.PlayerTurn; var (x, y) = g.SabotageSites[0]; var p = g.Players[0];
                var stand = Enumerable.Range(0, 9).Select(k => (x: x + k % 3 - 1, y: y + k / 3 - 1)).Where(t => g.Grid.InBounds(t.x, t.y) && g.Grid.IsFloor(t.x, t.y) && g.Grid.Near(t.x, t.y, x, y, 1) && !g.Enemies.Any(e => (e.X, e.Y) == t)).ToList(); if (stand.Count == 0) continue;
                (p.X, p.Y) = stand[0]; p.SyncPos(); p.BeginTurn(); var foes = g.Enemies.ToList(); g.Enemies.Clear(); Is(!g.ShockFirst(new() { p }), $"bot {s}: it sets a charge at an empty place"); g.Enemies.AddRange(foes);
                if (!g.Enemies.Any(e => Util.TileDist(e.X, e.Y, x, y) <= shock0)) continue; bool set = g.ShockFirst(new() { p }); Is(set == on, $"bot {s}: ring seen, set {set}, rule {on}"); if (on) bot++; else idle++;
            }
            Is(first * 10 >= boards * 6, $"on only {first} of {boards} boards somebody is in the ring of a machine"); Is(shocks > boards, $"only {shocks} charges were tried"); Is(out_ > boards / 2, $"only {out_} ways out"); Is(bot >= 5 && idle >= 5, $"only {bot} and {idle} boards for the bot");
        }
        finally { SabShock = shock0; BotShock = bot0; Storeys.Act2 = act0; Storeys.Tower = tower0; BoardCurve = curve0; Vision.Enabled = vis0; Cfg.SetBoard(w0, h0, t0); Mission.PendingRooms = null; Atlas.Clear(); }
        return fails.Count == 0 ? $"SABSHOCKTEST: PASS ({boards} boards as they were, somebody in a ring on {first}, {shocks} charges, {out_} ways out, {towers} towers, the bot {bot})" : "SABSHOCKTEST: FAIL (" + string.Join("; ", fails) + ")";
    }
}
