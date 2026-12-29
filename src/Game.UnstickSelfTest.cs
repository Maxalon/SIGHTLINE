using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_UNSTICKTEST — the states in which a mission used to stand still (src/Game.Unstick.cs), each staged on an open
    /// 42x26 board and played with its rule on and off: on it must resolve, off it must not, or the stage proves nothing.
    public static string UnstickSelfTest()
    {
        var fails = new List<string>();
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool room0 = LeashRoom, hold0 = HoldSearch, bot0 = BotUnstick, look0 = KeepLooking, medic0 = LoneMedic, cross0 = BotCross, flee0 = BotFlee, lift0 = BotLift, trail0 = BotTrail, cork0 = BotCork, stay0 = BotStay, vis0 = Vision.Enabled;
        Game Open(Objective obj)
        {
            var g = FixStage(42, 26, obj, 77, 4);
            g.Grid = new Grid(); g.Enemies.RemoveRange(1, g.Enemies.Count - 1); g.SquadConcealed = false; g.CaptiveLocked = false; if (g.Vip != null) g.Vip.Mobility = 6;      // freed
            g.EvacZone.Clear(); for (int y = 0; y < 4; y++) { g.EvacZone.Add((40, y)); g.EvacZone.Add((41, y)); }
            var foe = g.Enemies[0]; foe.X = 1; foe.Y = 25; foe.Alert = AlertLevel.Alert; foe.Statuses.Clear(); foe.SyncPos();
            int i = 0; foreach (var p in g.Players) { p.X = 2 + 2 * i++; p.Y = 12; p.ActionsLeft = 2; p.SyncPos(); }
            return g;
        }
        static void Put(Unit u, int x, int y) { u.X = x; u.Y = y; u.SyncPos(); }
        static void Drain(Game g) { for (int i = 0; i < 4000 && g._anims.Count > 0; i++) { var a = g._anims[0]; a.OnStart(g); for (int k = 0; k < 300 && !a.Update(g, 0.05f); k++) { } if (g._anims.Count > 0 && g._anims[0] == a) g._anims.RemoveAt(0); } }
        static void Crate(Game g, int x, int y) => g.Grid.Tiles[x, y] = TileType.HighCover;
        void Both(string what, Action<bool> set, bool lever, Func<bool> resolves)
        {
            set(lever); if (!resolves()) fails.Add($"{what}: still stands");
            set(false); if (resolves()) fails.Add($"{what}: resolves without the rule, so the stage is vacuous");
            set(lever);
        }
        try
        {
            Vision.Enabled = false;
            // A: a soldier in a dead end, the captive in its only way out
            Both("the captive in the doorway", v => LeashRoom = v, room0, () =>
            {
                var g = Open(Objective.Rescue); var s = g.Players.First(p => !p.IsVip);
                Put(s, 20, 10); Put(g.Vip, 19, 10);
                for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if ((dx, dy) != (0, 0) && (dx, dy) != (-1, 0)) Crate(g, 20 + dx, 10 + dy);
                if (g.WayOut(s)) fails.Add("A: the soldier is not shut in");
                g.LeashVip(); Drain(g);
                return g.WayOut(s);
            });
            // the same with a hostile in the gap of a wall further on: he must get out to shoot it
            Both("the captive in the doorway, a hostile in the next one", v => LeashRoom = v, room0, () =>
            {
                var g = Open(Objective.Rescue); var s = g.Players.First(p => !p.IsVip); g.Players.RemoveAll(p => p != s && !p.IsVip);
                Put(s, 20, 10); Put(g.Vip, 19, 10); for (int y = 0; y < g.Grid.H; y++) if (y != 20) Crate(g, 30, y); Put(g.Enemies[0], 30, 20);
                for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if ((dx, dy) != (0, 0) && (dx, dy) != (-1, 0)) Crate(g, 20 + dx, 10 + dy);
                g.LeashVip(); Drain(g);
                return g.WayOutMap(s, null, out _, foes: false) != null;
            });
            // the front soldier in the corner of the zone, his squad on every tile round him: the captive has nobody to walk to
            Both("the spearhead walled in by its squad", v => LeashRoom = v, room0, () =>
            {
                var g = Open(Objective.Rescue); var sq = g.Players.Where(p => !p.IsVip).ToList(); int k = 0;
                Crate(g, 39, 0); Crate(g, 39, 1); foreach (var t in new[] { (40, 0), (41, 0), (41, 1), (40, 1) }) if (k < sq.Count) Put(sq[k++], t.Item1, t.Item2);
                while (k < sq.Count) { Put(sq[k], 10 + k, 20); k++; }
                Put(g.Vip, 20, 12); int was = g.DistToEvac(20, 12); g.LeashVip(); Drain(g);
                return g.DistToEvac(g.Vip.X, g.Vip.Y) < was;
            });
            // the captive sent ahead by hand stays there; without the order it comes back to the squad, also while a soldier is a few tiles ahead, and follows again once they have gone on (Game.Leash.cs)
            {
                (int x, int y) Leash(bool order, int ahead)
                {
                    var g = Open(Objective.Rescue); g.Enemies[0].Alert = AlertLevel.Unaware; Put(g.Vip, 20, 12); g._turnCount = 3; g.Phase = Phase.PlayerTurn; g.Selected = g.Vip; g.Vip.ActionsLeft = 2; g.RecomputeMoveCost();
                    if (order) { g.BoardAct(24, 12); Drain(g); if ((g.Vip.X, g.Vip.Y) != (24, 12)) fails.Add($"the order did not move the captive: {g.Vip.X},{g.Vip.Y}"); } else Put(g.Vip, 24, 12);
                    if (ahead > 30) { Put(g.Players.First(p => !p.IsVip), 26, 12); g.LeashVip(); Drain(g); g.Vip.ActionsLeft = 2; }      // it goes past, then on
                    if (ahead > 0) Put(g.Players.First(p => !p.IsVip), ahead, 12);
                    g.LeashVip(); Drain(g); return (g.Vip.X, g.Vip.Y);
                }
                if (Leash(true, 0) != (24, 12)) fails.Add("the captive undid the player's order");
                if (Leash(false, 0).x >= 24) fails.Add("without an order the captive no longer comes to the squad");
                if (LeashHold && Leash(true, 30) != (24, 12)) fails.Add("the captive undid the order for a soldier a few tiles ahead");
                if (Leash(true, 37).x <= 24) fails.Add("the captive does not follow a soldier who has passed it and gone on");
            }
            // B: the squad in the front of the zone, the back of it free, somebody on watch far away; then the same watcher near
            bool Slips(int wx, int wy)
            {
                var g = Open(Objective.Rescue); var sq = g.Players.Where(p => !p.IsVip).ToList(); int k = 0;
                foreach (var t in new[] { (40, 0), (40, 1), (40, 2), (40, 3), (41, 3) }) if (k < sq.Count) Put(sq[k++], t.Item1, t.Item2);
                if (sq.Count < 5) { Crate(g, 41, 4); Crate(g, 40, 4); }      // the side door, with one soldier short
                Put(g.Vip, 39, 1);
                var foe = g.Enemies[0]; Put(foe, wx, wy); foe.OnOverwatch = true; foe.Ammo = 4;
                g.LeashVip(); Drain(g);
                return g.EvacZone.Contains((g.Vip.X, g.Vip.Y));
            }
            Both("a watcher at the other end of the board", v => LeashRoom = v, room0, () => Slips(1, 25));
            if (Slips(36, 1)) fails.Add("B: the captive slipped into the zone under a hostile's watch");
            // C: a hold that a soldier contests from behind a wall of crates, hostiles on the ground in front of it
            Both("the defender nobody looks for", v => HoldSearch = v, hold0, () =>
            {
                var g = Open(Objective.Eliminate); g.Objective = Objective.Defend;
                var site = new Mission.Site { Main = true, X = 10, Y = 8, W = 9, H = 9, Seat = (14, 12) };
                g.Sites.Clear(); g.Sites.Add(site); g.HoldZone.Clear();
                for (int x = 12; x <= 17; x++) for (int y = 10; y <= 14; y++) g.HoldZone.Add((x, y));
                for (int y = 8; y <= 16; y++) Crate(g, 16, y);
                g.HoldZone.RemoveWhere(t => t.x == 16);
                var s = g.Players.First(p => !p.IsVip); foreach (var p in g.Players) if (p != s) Put(p, 41, 25 - g.Players.IndexOf(p));
                Put(s, 17, 12); s.Ammo = 0;
                var foe = g.Enemies[0]; foe.Cls = "GRUNT"; foe.Mobility = 6; foe.Ammo = 4; Put(foe, 13, 12); g.ResetEnemyKnowledge();
                for (int t = 0; t < 6; t++)
                {
                    g._turnCount++; foe.BeginTurn(); g.EnemyThink(); g.PlanEnemySquad(); var plan = g.PlanEnemy(foe);
                    if (plan.Path.Count > 0) Put(foe, plan.Path[^1].x, plan.Path[^1].y);
                    if (g.EnemySeesTile(foe, s.X, s.Y)) return true;
                }
                return false;
            });
            // F: hostiles who know of nobody on his feet. `gap`: the way through the wall between them and the place they look at
            (Game g, Unit foe, Unit s) Hunt(int fx, int fy, int gap)
            {
                var g = Open(Objective.Eliminate); g.ResetEnemyKnowledge(); var s = g.Players.First(p => !p.IsVip); g.Players.RemoveAll(p => p != s); s.Ammo = 0;
                for (int y = 0; y < g.Grid.H; y++) if (y != gap) Crate(g, 23, y);
                var foe = g.Enemies[0]; foe.Cls = "GRUNT"; foe.Mobility = 6; foe.Ammo = 4; foe.Answer = AnswerKind.None; foe.PodId = 3; Put(foe, fx, fy); Put(s, 38, 12);
                return (g, foe, s);
            }
            static void Turn(Game g, Unit foe)
            {
                g._turnCount++; foe.BeginTurn(); g.EnemyThink(); if (!foe.Active) return;
                g.PlanEnemySquad(); var plan = g.PlanEnemy(foe); if (plan.Path.Count > 0) Put(foe, plan.Path[^1].x, plan.Path[^1].y);
            }
            Both("the corner nobody looks round", v => KeepLooking = v, look0, () =>
            {
                var (g, foe, s) = Hunt(22, 12, 22); g.Learn(3, s, 26, 12); g.Mind(3).Seen.Clear();
                for (int t = 0; t < 8; t++) { Turn(g, foe); if (g.PodSeesTile(3, 26, 12) || g.EnemySeesTile(foe, s.X, s.Y)) return true; }
                return false;
            });
            Both("the pod beside a soldier who lies there", v => KeepLooking = v, look0, () =>
            {
                var (g, foe, s) = Hunt(22, 12, 22); var down = FixStage(42, 26, Objective.Eliminate, 78, 4).Players.First(p => !p.IsVip); Cfg.SetBoard(42, 26, Cfg.Tile);
                g.Players.Add(down); Put(down, 18, 12); down.Hp = 0; down.Downed = down.Stabilized = true; g._garrison.Add(3);
                for (int t = 0; t < 10; t++) { Turn(g, foe); if (!foe.Active || g.EnemySeesTile(foe, s.X, s.Y)) return true; }
                return false;
            });
            Both("a place its own side stands in the way of", v => KeepLooking = v, look0, () =>
            {
                var (g, foe, s) = Hunt(22, 12, 22); var mate = foe.Ghost(); mate.PodId = 9; mate.Alert = AlertLevel.Unaware; Put(mate, 23, 22); g.Enemies.Add(mate);
                g.Learn(3, s, 26, 12); g.Mind(3).Seen.Clear();
                for (int t = 0; t < 10; t++) { Turn(g, foe); if (g.Mind(3).Goal is { } at && at != (26, 12)) return true; }
                return false;
            });
            Both("the last one, a medic with a scratch", v => LoneMedic = v, medic0, () =>
            {
                var (g, foe, s) = Hunt(26, 12, 22); foe.Cls = "MEDIC"; foe.Hp = foe.MaxHp - 1; Put(s, 30, 12); g._turnCount++; foe.BeginTurn(); g.EnemyThink(); g.PlanEnemySquad();
                return g.PlanEnemy(foe) is { ShootTarget: not null, HealTarget: null };
            });
            // D: the bots' own doorway, and the march that paces
            Both("the squad in the entrance of the zone", v => BotUnstick = v, bot0, () =>
            {
                var g = Open(Objective.Evac); g.EvacZone.RemoveAll(t => t.y > 1); Crate(g, 40, 2); Crate(g, 41, 2);
                var sq = g.Players.Where(p => !p.IsVip).ToList(); Put(sq[0], 40, 0); Put(sq[1], 40, 1); Put(sq[2], 38, 0);
                if (g.WayOut(sq[2])) fails.Add("D: the entrance is not shut");
                foreach (var u in sq.Take(2)) { g.Selected = u; g.RecomputeMoveCost(); g.MakeRoom(u); Drain(g); }
                return g.WayOut(sq[2]);
            });
            Both("a zone with one tile left, not the one it was sent to", v => BotUnstick = v, bot0, () =>
            {
                var g = Open(Objective.Evac); g.EvacZone.RemoveAll(t => t.y > 1);
                var sq = g.Players.Where(p => !p.IsVip).ToList(); Put(sq[0], 40, 0); Put(sq[1], 41, 0); Put(sq[2], 41, 1); Put(sq[3], 39, 0);
                Util.Reseed(5); g.Selected = sq[3]; g.RecomputeMoveCost();
                var near = new List<(int x, int y)>(); for (int x = 0; x < g.Grid.AW; x++) for (int y = 0; y < g.Grid.H; y++) if (g.MoveCost[x, y] > 0 && g.MoveCost[x, y] <= sq[3].MoveBudget) near.Add((x, y));
                if (g.CloseUpBehind(sq[3], 40, 0, near) != true) return false;
                Drain(g); return (sq[3].X, sq[3].Y) == (40, 1);
            });
            Both("a lone scout who steps back up the hill after every look", v => BotUnstick = v, bot0, () =>
            {
                var g = Open(Objective.Eliminate); var s = g.Players[0]; g.Players.RemoveAll(p => p != s); g.Enemies.Clear(); g.BotFog = true; g._turnCount = 20;
                Put(s, 20, 12); for (int y = 10; y < 15; y++) g.Grid.Height[18, y] = 1; s.ActionsLeft = 1; g.Selected = s; g.RecomputeMoveCost();
                return !g.SmartReposition(s);
            });
            Both("a scout at a crack in the ground", v => BotCross = v, cross0, () =>
            {
                var g = Open(Objective.Eliminate); var s = g.Players[0]; g.Players.RemoveAll(p => p != s); g.Enemies.Clear(); g.BotFog = true;
                for (int y = 0; y < g.Grid.H; y++) for (int x = 21; x <= 22; x++) { g.Grid.Ground[x, y] = GroundKind.Vent; g.Grid.AnyVent = true; }
                Vision.Enabled = true; Vision.Reset(g.Grid); Put(s, 20, 12); s.ActionsLeft = 2; g.Selected = s; Vision.Refresh(g.Grid, g.Players); g._scoutGoal = (35, 12); g.RecomputeMoveCost();
                bool went = g.ScoutStep(s); Drain(g); Vision.Enabled = false; return went && s.X > 22;
            });
            // late, all ground seen before: the far side was seen last, the near side long ago
            (Game g, Unit s) Late()
            {
                var g = Open(Objective.Eliminate); var s = g.Players[0]; g.Players.RemoveAll(p => p != s); g.Enemies.Clear(); g.BotFog = true; g._turnCount = 40;
                Vision.Enabled = true; Vision.Reset(g.Grid); Put(s, 21, 12); s.ActionsLeft = 2; g.Selected = s; Vision.Stamp = 40; Vision.Refresh(g.Grid, g.Players);
                for (int x = 0; x < g.Grid.AW; x++) for (int y = 0; y < g.Grid.H; y++) if (Vision.At(x, y) == Vision.Unseen) { Vision.Tile[x, y] = Vision.Remembered; Vision.SeenAt[x, y] = x < 21 ? 10 : 30; }
                g.RecomputeMoveCost(); return (g, s);
            }
            Both("a hunter drawn to the far side for ever", v => BotTrail = v, trail0, () =>
            {
                var (g, s) = Late(); bool went = g.ScoutStep(s); Drain(g); Vision.Enabled = false; return went && s.X < 21;
            });
            Both("a hunter who turns his back on the one who just slipped away", v => BotTrail = v, trail0, () =>
            {
                var (g, s) = Late(); Vision.SeenAt[41, 25] = 1; var foe = FixStage(42, 26, Objective.Eliminate, 79, 4).Enemies[0]; Cfg.SetBoard(42, 26, Cfg.Tile);
                foe.Alert = AlertLevel.Alert; Put(foe, 14, 12); g._seenFoes[foe] = (foe.Ghost(), 39); Put(foe, 0, 0); g.Enemies.Add(foe); g._scoutGoal = (41, 25); g.FogObserve();
                bool went = g.ScoutStep(s); Drain(g); Vision.Enabled = false; return went && s.X < 21 && g._scoutGoal is { } at && Util.TileDist(at.x, at.y, 14, 12) <= TrailRadius;
            });
            Both("a soldier who flees to and fro under a BOMBARD", v => BotFlee = v, flee0, () =>
            {
                var g = Open(Objective.Sabotage); g.EvacOpen = true; var s = g.Players[0]; Put(s, 20, 12); var gun = g.Enemies.First(); g.Enemies.RemoveAll(e => e != gun);
                gun.Cls = "BOMBARD"; Put(gun, 10, 12); gun.ChargeTurns = 1; (gun.ChargeX, gun.ChargeY) = (20, 12);
                var zone = g.EvacZone.First(); int before = g.GoalMap(zone.x, zone.y)[20, 12]; g.Dawdling(s, zone.x, zone.y); g._turnCount += 3;
                s.ActionsLeft = 2; g.Selected = s; g.RecomputeMoveCost(); if (!g.InSiegeZone(20, 12)) fails.Add("E: no strike zone to flee from");
                g.SmartFleeSiege(s); Drain(g); return g.GoalMap(zone.x, zone.y)[s.X, s.Y] <= before - s.Mobility;
            });
            Both("a soldier who lies in the only way through", v => BotLift = v, lift0, () =>
            {
                var g = Open(Objective.Sabotage); g.Enemies.Clear(); var s = g.Players[0]; var down = g.Players[1]; g.Players.RemoveAll(p => p != s && p != down);
                for (int y = 0; y < g.Grid.H; y++) if (y != 12) Crate(g, 23, y);
                Put(s, 18, 12); Put(down, 23, 12); down.Hp = 0; down.Downed = down.Stabilized = true; Util.Reseed(5);
                for (int t = 0; t < 4 && s.X <= 23; t++) { s.ActionsLeft = 2; g.Selected = s; for (int k = 0; k < 2 && s.ActionsLeft > 0; k++) { g.RecomputeMoveCost(); g.TryMoveTowardTile(s, 35, 12); Drain(g); } }
                return s.X > 23 && s.Carrying == down;
            });
            // a passage two tiles long: where he lifts the first tile's body, the place to lay it is the next tile of the same passage
            Both("a body laid down again in the way it was taken from", v => BotCork = v, cork0, () =>
            {
                var g = Open(Objective.Sabotage); g.Enemies.Clear(); var s = g.Players[0]; var down = g.Players[1]; g.Players.RemoveAll(p => p != s && p != down); g.BotSearch = false;
                for (int y = 0; y < g.Grid.H; y++) if (y != 12) for (int x = 21; x <= 24; x++) Crate(g, x, y);
                g.SabotageSites.Clear(); g.SabotageBlown.Clear(); g.SabotageSites.Add((35, 12)); g.EvacOpen = false; Put(s, 21, 12); Put(down, 22, 12); down.Hp = 0; down.Downed = down.Stabilized = true; Util.Reseed(5);
                for (int t = 0; t < 4 && !(s.X > 24 && s.Carrying == null); t++) { g._turnCount++; s.ActionsLeft = 2; for (int k = 0; k < 4 && s.ActionsLeft > 0; k++) { g.Phase = Phase.PlayerTurn; g.AutoPlay = true; g.SmartStep(); g.AutoPlay = false; Drain(g); } }      // the bots' rule for where a body goes
                return s.X > 24;
            });
            // a corridor between two walls: one site behind the right wall, whose door is at the bottom, one behind the left, whose door is at the top
            Both("two charge sites, each on the way to the other", v => BotStay = v, stay0, () =>
            {
                var g = Open(Objective.Sabotage); g.Enemies.Clear(); var s = g.Players[0]; g.Players.RemoveAll(p => p != s); g.BotSearch = false;
                for (int y = 0; y < g.Grid.H; y++) { if (y != g.Grid.H - 1) Crate(g, 20, y); if (y != 0) Crate(g, 16, y); }
                g.SabotageSites.Clear(); g.SabotageBlown.Clear(); g.SabotageSites.Add((22, 3)); g.SabotageSites.Add((14, 20)); g.EvacOpen = false; Put(s, 18, 3); Util.Reseed(5);
                for (int t = 0; t < 14 && g.SabotageBlown.Count == 0; t++) { g._turnCount++; s.ActionsLeft = 2; for (int k = 0; k < 4 && s.ActionsLeft > 0; k++) { g.Phase = Phase.PlayerTurn; g.SmartStep(); Drain(g); } }
                return g.SabotageBlown.Count > 0;
            });
            bool Past(bool wayRound)
            {
                var g = Open(Objective.Eliminate); g.Enemies.Clear(); var s = g.Players[0]; var down = g.Players[1]; g.Players.RemoveAll(p => p != s && p != down); g.BotFog = true;
                for (int y = 0; y < g.Grid.H; y++) if (y != 12 && !(wayRound && y == 24)) Crate(g, 23, y);
                Vision.Enabled = true; Vision.Reset(g.Grid); Put(s, 22, 12); Put(down, 23, 12); down.Hp = 0; down.Downed = down.Stabilized = true; Vision.Refresh(g.Grid, g.Players); Util.Reseed(5);
                for (int t = 0; t < 5 && s.X <= 23; t++)
                {
                    g._turnCount++; s.ActionsLeft = 2;
                    for (int k = 0; k < 4 && s.ActionsLeft > 0; k++) { g.Selected = s; g._scoutGoal = (35, 12); g.RecomputeMoveCost(); if (!g.BotTend(s) && s.ActionsLeft > 0 && !g.ScoutStep(s)) break; Drain(g); }
                }
                Vision.Enabled = false; return s.X > 23 && (!wayRound || down is { X: 23, Y: 12 });
            }
            Both("a scout behind somebody who lies in the only way", v => BotCork = v, cork0, () => Past(false));
            Both("a scout behind somebody who lies in the shortest way", v => BotCork = v, cork0, () => Past(true));
            Both("a march that comes no closer", v => BotUnstick = v, bot0, () =>
            {
                var g = Open(Objective.Evac); var s = g.Players[0]; bool early = g.Dawdling(s, 40, 0);
                g._turnCount += 2; early |= g.Dawdling(s, 40, 0); Put(s, s.X + 1, s.Y); g._turnCount += 2; early |= g.Dawdling(s, 40, 0);
                if (early) fails.Add("E: called dawdling while it came closer");
                g._turnCount += 3; return g.Dawdling(s, 40, 0);
            });
        }
        finally { Cfg.SetBoard(w0, h0, t0); LeashRoom = room0; HoldSearch = hold0; BotUnstick = bot0; KeepLooking = look0; LoneMedic = medic0; BotCross = cross0; BotFlee = flee0; BotLift = lift0; BotTrail = trail0; BotCork = cork0; BotStay = stay0; Vision.Enabled = vis0; Combat.EndMission(null); Util.Reseed(0); }
        return fails.Count == 0 ? "UNSTICKTEST: PASS (captive in a doorway, the same with a hostile in the next, a walled-in spearhead, watcher near and far, a hidden defender, a corner, a soldier lying there, a place shut off by their own, a last medic, two late hunters, the squad in the entrance, the last free tile, a scout who turns back, a scout at a crack, a soldier under a BOMBARD, a body in the doorway, the same with a doorway behind it, a scout behind the fallen with a way round and without, two charge sites each on the way to the other, a pacing march; each stands still without its rule)"
                                : "UNSTICKTEST: FAIL " + string.Join(" | ", fails);
    }
}
