using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_STRIKETEST: what a player is told before it happens (src/Game.Strikes.cs). (A) shells on the way: when they land, who stands under them, and END TURN asks
    /// about it; Escape answers CONFIRM? with no. (B) the finale's boss: the damage row is what the ward lets through, and the card says why. (C) a march that stopped in their turn opens the next on whom it stopped for, by the floor that one stands on now, and a wire far off does
    /// not stop one (SIGHTLINE_MARCHWIRE=0 fails).
    public static string StrikesSelfTest()
    {
        var fails = new List<string>(); void Is(bool ok, string what) { if (!ok) fails.Add(what); }
        var (w0, h0, t0) = (Cfg.GridW, Cfg.GridH, Cfg.Tile); bool curve0 = BoardCurve, vis0 = Vision.Enabled, act0 = Storeys.Act2; int tower0 = Storeys.Tower, marks = 0;
        var feed0 = Inp.Feed; double clock = 100; Game g = null;
        void Frame() { Inp.Feed = new Inp.Frame { Dt = 1f / 60f, Time = clock += 1.0 / 60, Mouse = new System.Numerics.Vector2(640, 400) }; g.Update(1f / 60f); }
        try
        {
            BoardCurve = true; Storeys.Act2 = true; Storeys.Tower = 5; Vision.Enabled = true;
            // ── (A) ──
            g = StageBoard(7401, 6, Objective.Steal); g.BriefLines = null; g.Phase = Phase.PlayerTurn; foreach (var e in g.Enemies) e.HasSiege = false;
            var gun = g.Enemies[0]; var u = g.Players[0]; gun.HasSiege = true; g.EndTurnArmed = false;
            g.CallStrike(gun, u.X, u.Y, SiegeFuse + 1); Is(g.Strikes.Single() is { Now: false } far && g.StrikeWhen(far) == "AS YOUR NEXT TURN ENDS" && g.UnderStrike.Count == 0, "A:a strike of the turn after this one");
            g.CallStrike(gun, u.X, u.Y); var s = g.Strikes.Single(); Is(s.Now && g.StrikeWhen(s) == "AS THIS TURN ENDS", $"A:it lands {g.StrikeWhen(s)}"); g.Phase = Phase.EnemyTurn; Is(g.StrikeWhen(s) == "AS YOUR TURN ENDS", $"A:said in their turn: {g.StrikeWhen(s)}"); g.Phase = Phase.PlayerTurn;
            var under = g.UnderStrike; Is(under.Contains(u) && under.All(p => g.InSiegeZone(p.X, p.Y)) && g.Players.Where(p => p.Alive && g.InSiegeZone(p.X, p.Y)).All(under.Contains), "A:the list is not who stands there");
            foreach (var p in g.Players) if (p != u && under.Contains(p)) { var to = Enumerable.Range(0, g.Grid.W * g.Grid.H).Select(i => (x: i % g.Grid.W, y: i / g.Grid.W)).First(t => g.Grid.IsFloor(t.x, t.y) && !g.InSiegeZone(t.x, t.y) && g.UnitAt(t.x, t.y) == null); (p.X, p.Y) = to; p.SyncPos(); }
            g._walkEnd = -9; g.ResetMarch(); g._lastSig = g.TurnSig; g.RequestEndTurn();
            Is(g.EndTurnArmed && g.AsksOfStrike && g.MarchNote.StartsWith($"{u.Name} IS UNDER THE STRIKE") && g.MarchNote.Contains("CAN STILL ACT"), $"A:END TURN asks '{g.MarchNote}'");
            g.OnEscape(); Is(!g.EndTurnArmed && !g.Paused, $"A:Escape at CONFIRM?: armed {g.EndTurnArmed}, paused {g.Paused}"); g.OnEscape(); Is(g.Paused, "A:the next Escape opens no menu"); g.Paused = false;
            gun.Alive = false; Is(!g.Strikes.Any() && g.UnderStrike.Count == 0, "A:the gun is gone and its strike is told"); g.RequestEndTurn(); Is(g.EndTurnArmed && !g.AsksOfStrike && !g.MarchNote.Contains("STRIKE"), $"A:no strike, and it asks '{g.MarchNote}'"); g.EndTurnArmed = false;

            // ── (B) ──
            for (int seed = 0; seed < 3; seed++)
            {
                g = StageBoard(8000 + seed, Run.MaxMissions, Objective.Decapitate); if (!g.RelayStage) continue; g.Phase = Phase.PlayerTurn; Combat.AllUnits = new Both(g);
                var b = g.Hvt; var man = g.Players[0]; Is(g.WardMark(b) == null, "B:a mark while the ward stands");
                for (int i = 0; i < g.SabotageSites.Count; i++) g.SabotageBlown.Add(i); g.RelayCut(); g.WardFalls(); g._anims.Clear();
                b.HvtGuarded = true; Is(g.BodyLine(b).Contains($"takes {Combat.HvtGuardReduce} off every hit"), $"B:guarded, and the card says '{g.BodyLine(b)}'"); b.HvtGuarded = false; Is(!g.BodyLine(b).Contains("A guard beside"), "B:unguarded, and the card names a guard");
                for (int k = 0; k <= WardBack; k++)
                {
                    int mark = g.NextMark, hp = b.Hp; Is(g.BodyLine(b).Contains($"At {mark} HP its ward") == k < WardBack, $"B:mark {k}: the card says '{g.BodyLine(b)}'"); if (k == WardBack) break;
                    var odds = Combat.ComputeOdds(g.Grid, man, b); odds.DmgMinEff = hp - mark + 1; odds.DmgMaxEff = hp - mark + 4; string row = g.HoldText(b, odds); Is(row == $"{hp - mark}, ward at {mark}", $"B:mark {k}: the row says '{row}' at {hp} HP");
                    odds.DmgMinEff = odds.DmgMaxEff = hp + 9; Is(!g.CanKill(b, odds), $"B:mark {k}: a hit the ward stops is said to kill");
                    (odds.DmgMinEff, odds.DmgMaxEff) = (1, 1); if (hp - mark > 4) Is(g.HoldText(b, odds) == null, "B:a hit that cannot reach the mark");
                    int says = g.Takes(b, 99); g.EnvDamage(b, 99, "HIT", Pal.Foe); Is(hp - b.Hp == says && b.Hp == mark, $"B:mark {k}: promised {says}, took {hp - b.Hp}"); Is(g.WardMark(b) == null, "B:a mark while the ward is back"); marks++;
                    if (g.RelayLit) { g.SabotageBlown.Add(g.LitRelay); g.RelayCut(); } g.WardFalls(); g._anims.Clear();
                }
            }
            Is(marks >= 2 * WardBack, $"B:vacuous, {marks} marks");

            // ── (C) ──
            g = StageBoard(7404, 6, Objective.Steal); g.BriefLines = null; g.CachePresent = false; foreach (var e in g.Enemies) { e.Alive = false; e.Hp = 0; } var foe = g.Enemies[0]; (foe.Alive, foe.Hp, foe.MaxHp, foe.Alert) = (true, 9, 9, AlertLevel.Alert);
            var up = Enumerable.Range(0, g.Grid.AW * g.Grid.H).Select(i => (x: i % g.Grid.AW, y: i / g.Grid.AW)).Where(t => g.Grid.FloorAt(t.x) == 1 && g.Grid.IsFloor(t.x, t.y)).Take(1).Concat(Enumerable.Range(0, g.Grid.AW * g.Grid.H).Select(i => (x: i % g.Grid.AW, y: i / g.Grid.AW)).Where(t => g.Grid.FloorAt(t.x) == 2 && g.Grid.IsFloor(t.x, t.y)).Take(1)).ToList();
            void Order() { g.ResetMarch(); foreach (var p in g.MarchSquad) g._orders[p] = new MarchOrder { Goal = (p.X, p.Y), Slot = (p.X, p.Y), Squad = true, Acts = p.ActionsLeft }; g.Remember(); }
            void Put((int x, int y) t) { (foe.X, foe.Y) = t; foe.SyncPos(); foe.Scanned = 2; Vision.Refresh(g.Grid, g.Players); g.RefreshContacts(); }
            // shown wherever it stands: a mate beside it
            var mate = g.Players[^1]; void Eye((int x, int y) t) { var n = Enumerable.Range(0, g.Grid.AW * g.Grid.H).Select(i => (x: i % g.Grid.AW, y: i / g.Grid.AW)).Where(q => q != t && g.Grid.FloorAt(q.x) == g.Grid.FloorAt(t.x) && g.Grid.IsFloor(q.x, q.y) && g.Grid.CanSee(q.x, q.y, t.x, t.y)).OrderBy(q => Util.TileDist(q.x, q.y, t.x, t.y)).First(); (mate.X, mate.Y) = n; mate.SyncPos(); }
            foe.Alive = false; Eye(up[0]); Order(); foe.Alive = true; g.Phase = Phase.EnemyTurn; Put(up[0]); g.MarchWatch(); Is(Vision.Shows(foe) && g._orders.Count == 0 && g._marchNote?.EndsWith(View3D.FloorName(1)) == true, $"C:stage: shown {Vision.Shows(foe)}, {g._orders.Count} orders, '{g._marchNote}'");
            Eye(up[1]); Put(up[1]); g.Phase = Phase.PlayerTurn; g._noteTurn = g._turnCount; Is(g.MarchNote?.EndsWith(View3D.FloorName(2)) == true, $"C:it stands on floor 2 and the note says '{g.MarchNote}'");
            // the turn opens on it, whoever is in hand, until somebody is asked for
            foreach (var p in g.Players) p.ActionsLeft = 0; g._lastPicked = g.Players[0]; g.Phase = Phase.EnemyTurn; g._noteTurn = g._turnCount + 1; g._noteBy = g.Players[1]; g.StartPlayerTurn(); Is(g.Selected != g.Players[1], "C:vacuous, the one it stopped for opens the turn anyway"); if (g._noteTurn != g._turnCount) g._noteTurn = g._turnCount; Eye(up[1]); Put(up[1]);
            Is(g.MarchFoe == foe && g.FloorFocus() == foe, $"C:the turn opens on {g.FloorFocus()?.Name}, not on {foe.Name}: '{g.MarchNote}', by {g._noteBy?.Name}, in hand {g.Selected?.Name}");
            // whoever was in front has spent both actions: the next one is in hand by itself, and that is nobody asked for
            if (g.Selected is { } first) { first.ActionsLeft = 0; g._anims.Clear(); Eye(up[1]); Put(up[1]); Frame(); Is(g.Selected != first && g.MarchFoe == foe, $"C:{first.Name} is spent, {g.Selected?.Name} in hand, and it points at {g.MarchFoe?.Name}"); g.SelectUnit(g.Players.First(p => p.CanAct && p != g.Selected)); Is(g.FloorFocus() != foe, "C:somebody was asked for, and the picture stays"); }
            // a wire
            foe.Alive = false; g.Phase = Phase.PlayerTurn; g._metWire = false; Order(); g._wiresKnown.Add(g.TowerWays.OrderByDescending(q => g.Grid.FloorAt(q.x)).First()); Is(g.MeetWire() && g._orders.Count > 0 && g.BannerText == "LIVE WIRE" && !g._oldNews, $"C:a wire at the top leaves {g._orders.Count} orders, '{g._marchNote}'");
            g.ShowBanner("SOMETHING ELSE", true, null); Is(g._orders.Count == 0, "C:nothing stops a march any more");
        }
        catch (Exception e) { fails.Add(e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("Sightline"))); }
        finally { Inp.Feed = feed0; BoardCurve = curve0; Vision.Enabled = vis0; Storeys.Act2 = act0; Storeys.Tower = tower0; Cfg.SetBoard(w0, h0, t0); }
        return fails.Count == 0 ? $"STRIKETEST: PASS (a strike says when it lands and END TURN who stands under it; Escape takes CONFIRM? back; {marks} times the ward took what the card had promised; a stopped march points at whom it stopped for)"
            : "STRIKETEST: FAIL " + string.Join(" | ", fails.Take(8));
    }
}
