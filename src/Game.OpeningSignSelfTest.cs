using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_SMALLLIFTTEST: on 18x11 nobody is out of a RESCUE before the lift lands, and the screen says so (src/Game.Freed.cs). Red with SIGHTLINE_SMALLLIFT=0.
    public static string SmallLiftSelfTest()
    {
        var fails = new List<string>(); void Is(bool ok, string what) { if (!ok && fails.Count < 14) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile, lift0 = SmallLift; bool vis0 = Vision.Enabled; int ran = 0;
        try
        {
            Vision.Enabled = false;
            Game Freed(int w, int h, int seed)
            {
                var g = FixStage(w, h, Objective.Rescue, seed, w > 18 ? 4 : 2); var p = g.Players.First(u => !u.IsVip); g.Selected = p;
                Is(g.LiftIn == 0 && (w > 18 || SmallLift == 0 || g.FreesWord.Contains("LIFT 2 TURNS LATER")), $"{w}x{h}: caged, in {g.LiftIn}, '{g.FreesWord}'");
                p.X = g.Vip.X - 1; p.Y = g.Vip.Y; p.SyncPos(); g.TryFreeCaptive(); Is(w > 18 || SmallLift == 0 || g.BannerSub?.Contains("their lift lands in 2 turns") == true, $"{w}x{h}: the banner says '{g.BannerSub}'"); Is(!g.CaptiveLocked && g.Vip.ActionsLeft == 2, $"{w}x{h}: not free, or without actions"); g._anims.Clear(); return g;
            }
            bool Won(Game g) { g._anims.Clear(); g.CheckEnd(); return g.Phase != Phase.PlayerTurn || g.Ending != null; }
            for (int seed = 60; seed < 66; seed++)
            {
                var g = Freed(18, 11, seed); if (g.AliveEnemies().Count == 0) continue; ran++;
                Is(g.LiftIn == 2 && g.CaptiveHud.Contains("LIFT LANDS IN 2 TURNS"), $"{seed}: freed, lift in {g.LiftIn}, '{g.CaptiveHud}'");
                FixIntoZone(g, g.Vip); Is(!Won(g) && g.AwaitsLift && g.EvacNote == "LIFT LANDS IN 2 TURNS", $"{seed}: out in the turn of the cage, '{g.EvacNote}'");
                g._turnCount++; Is(!Won(g) && g.EvacNote == "LIFT LANDS IN 1 TURN", $"{seed}: out a turn later, '{g.EvacNote}'");
                g._turnCount++; Is(!g.AwaitsLift && g.EvacNote == "LIFT IS HERE" && Won(g), $"{seed}: the lift is there and nobody is out, '{g.EvacNote}'");
                // whoever waits there is out when the turn begins, without an order
                g = Freed(18, 11, seed); FixIntoZone(g, g.Vip); g.Vip.Hp = g.Vip.MaxHp = 999; foreach (var e in g.Enemies) e.Alert = AlertLevel.Unaware; g._turnCount++; g.Phase = Phase.EnemyTurn; g.StartPlayerTurn();
                for (int i = 0; i < 3000 && g.Ending == null && (g._anims.Count > 0 || i < 200); i++) g.Update(0.02f);
                Is(g.Ending != null || g.Phase is not (Phase.PlayerTurn or Phase.EnemyTurn), $"{seed}: the turn begins (turn {g._turnCount}, lift in {g.LiftIn}) and the captive still stands there: {g.Phase}, {g._anims.Count} moves, in the zone {g.EvacZone.Contains((g.Vip.X, g.Vip.Y))}, alive {g.Vip.Alive}");
                // nobody left to fight: no wait
                g = Freed(18, 11, seed); foreach (var e in g.Enemies) { e.Alive = false; e.Hp = 0; } FixIntoZone(g, g.Vip); Is(g.LiftIn == 0 && Won(g), $"{seed}: a cleared field waits for the lift");
                // without the rule the captive is out at once, or the stage shows nothing
                SmallLift = 0; g = Freed(18, 11, seed); FixIntoZone(g, g.Vip); Is(Won(g), $"{seed}: also held without the rule"); SmallLift = lift0;
            }
            Is(ran > 2, $"vacuous: {ran} stages");
            { var g = Freed(40, 24, 61); Is(g.LiftIn == 0 && !g.FreesWord.Contains("LIFT"), $"big board: lift in {g.LiftIn}, '{g.FreesWord}'"); }
        }
        catch (Exception ex) { fails.Add("threw " + ex); }
        finally { SmallLift = lift0; Vision.Enabled = vis0; Cfg.SetBoard(w0, h0, t0); Util.Reseed(0); }
        return fails.Count == 0 ? $"SMALLLIFTTEST: PASS ({ran} stages)" : "SMALLLIFTTEST: FAIL " + string.Join("; ", fails);
    }

    /// SIGHTLINE_HEARDTEST: who was heard on the way in (src/Game.Heard.cs): true of the landing, never of somebody who lives from not being expected, never to the tile, and no dice. Red with SIGHTLINE_HEARD=0.
    public static string HeardSelfTest()
    {
        var fails = new List<string>(); void Is(bool ok, string what) { if (!ok && fails.Count < 14) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool vis0 = Vision.Enabled, on0 = RumourOn; int told = 0, silent = 0, off = 0;
        var tasks = new[] { Objective.Eliminate, Objective.Hack, Objective.Steal, Objective.Rescue, Objective.Decapitate, Objective.Sabotage, Objective.Defend };
        try
        {
            Vision.Enabled = true;
            for (int i = 0; i < 42; i++)
            {
                int m = 3 + i % 7; string at = $"{tasks[i % tasks.Length]} m{m} seed {900 + i}";
                var g = FixStage(40, 24, tasks[i % tasks.Length], 900 + i, m); double dice = Util.Rng.NextDouble();
                RumourOn = false; var plain = FixStage(40, 24, tasks[i % tasks.Length], 900 + i, m); RumourOn = on0;
                Is(plain.Heard == null && Util.Rng.NextDouble() == dice, $"{at}: the sign draws dice, or stands with the rule off");
                if (g.Heard is not { } c) { silent++; continue; }
                told++; var pod = g.Enemies.Where(e => e.PodId == g._heardPod).ToList(); var job = g.Job(g._heardPod);
                Is(pod.Count == g._heardMen && pod.All(e => Util.TileDist(c.x, c.y, Atlas.X(e.X), e.Y) <= HeardWide), $"{at}: {g.HeardWho} is not in the circle");
                Is(!pod.Any(e => e.Answer != AnswerKind.None || Bosses.Is(e) || e == g.Hvt) && job != Mission.PodRole.Reaction && !g.HoldsTheExit(pod[0]), $"{at}: it tells of somebody who may not be told of ({job})");
                Is(!g.Enemies.Any(e => e.Alive && g.SquadSeesTile(e.X, e.Y)), $"{at}: a hostile is in sight at the landing");
                Is(g.BriefKept.Any(l => l.StartsWith("HEARD ON THE WAY IN")), $"{at}: the briefing does not say it");
                if (pod.Any(e => (Atlas.X(e.X), e.Y) != (c.x, c.y))) off++;
                Is(g.HeardWhen == "SOMEWHERE IN HERE", $"{at}: '{g.HeardWhen}'"); g._turnCount = 2; Is(g.HeardWhen == "HEARD 1 TURN AGO" && g.Heard is { } d && (d.x, d.y) == (c.x, c.y), $"{at}: turn 2 '{g.HeardWhen}', or the circle moves");
                g._turnCount = HeardFor + 1; Is(g.Heard == null, $"{at}: it stands after turn {HeardFor}"); int lines = Stats.CombatLog.Count(l => l.Text.Contains("heard on the way in")); g.HeardFades(); Is(Stats.CombatLog.Count(l => l.Text.Contains("heard on the way in")) == lines + 1, $"{at}: the circle goes without a word"); g._turnCount = 1;
                g.Listen(true); Is(g.Heard == null, $"{at}: beside a scout flight"); g.Listen(false); Is(g.Heard is { } b && (b.x, b.y) == (c.x, c.y), $"{at}: another circle the second time");
                var s = g.Players.First(p => p.Alive && !p.IsVip); var q = pod[0]; foreach (var (x, y) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) }) if (q.X + x is > 0 and var qx && q.Y + y is > 0 and var qy && qx < 39 && qy < 23) { s.X = q.X + x; s.Y = q.Y + y; s.SyncPos(); break; }
                Vision.Refresh(g.Grid, g.Players); g.HeardSeen(); Is(!Vision.Shows(q) || g.Heard == null, $"{at}: one of them is seen and the circle stays");
            }
            Is(told > 12 && silent > 4 && off > told / 2, $"{told} told, {silent} silent, {off} not in the middle");
            { var g = FixStage(18, 11, Objective.Eliminate, 900, 1); Is(g.Heard == null, "on the small board"); }
        }
        catch (Exception ex) { fails.Add("threw " + ex); }
        finally { RumourOn = on0; Vision.Enabled = vis0; Cfg.SetBoard(w0, h0, t0); Util.Reseed(0); }
        return fails.Count == 0 ? $"HEARDTEST: PASS ({told} told, {silent} silent)" : "HEARDTEST: FAIL " + string.Join("; ", fails);
    }
}
