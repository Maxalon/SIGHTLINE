using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_ARRIVALTEST: (A) a mid-boss is announced once a mission, when the squad first sees it and not before, and in words that hold on RECRUIT; its card has the answer first.
    /// (B) the flag of an objective on another floor is a click on that place, and a floor the player has chosen stays when the banner is over. (C) a step that opens the captive's cage
    /// says so. (D) the first card of a mission is short and the kept one whole. (E) the route goes when the mission does.
    public static string ArrivalSelfTest()
    {
        var fails = new List<string>(); void Is(bool ok, string what) { if (!ok) fails.Add(what); }
        var (w0, h0, t0) = (Cfg.GridW, Cfg.GridH, Cfg.Tile); bool curve0 = BoardCurve, vis0 = Vision.Enabled, act0 = Storeys.Act2; int tower0 = Storeys.Tower;
        int met = 0, rows = 0, most = 0, flags = 0, cages = 0, behind = 0, caged = 0, walked = 0, gave = 0, worked = 0, blind = 0; Game g = null;
        try
        {
            BoardCurve = true; Vision.Enabled = true; Storeys.Tower = 0;
            // ── (A) ──
            foreach (int heat in new[] { -1, 0 }) foreach (int kit in new[] { 0, 1, 2, 3 }) foreach (bool awake in new[] { true, false })
            {
                g = StageBoard(7600 + kit, 6, Objective.Steal, heat); g.BriefLines = null; g.Phase = Phase.PlayerTurn; g._answersMet.UnionWith(g.AnswersHere);
                foreach (var e in g.Enemies) { if (e.Cls == "ELITE") e.Cls = "GRUNT"; e.Alert = AlertLevel.Unaware; g._seenArchetypes.Add(e.Cls); } g._seenArchetypes.Add("ELITE");
                var b = g.Enemies[0]; (b.Cls, b.Name, b.HasSiege, b.HasShieldArc, b.RagesTwice) = ("ELITE", "WARDEN", kit == 1, kit == 2, kit == 3); b.Alert = awake ? AlertLevel.Alert : AlertLevel.Unaware;
                string at = $"A:heat {heat}, kit {kit}, awake {awake}"; void See(bool yes) { foreach (var e in g.Enemies) e.Scanned = 0; for (int x = 0; x < g.Grid.AW; x++) for (int y = 0; y < g.Grid.H; y++) Vision.Tile[x, y] = Vision.Unseen; if (yes) Vision.Tile[b.X, b.Y] = Vision.Visible; }
                g.BannerText = ""; g.BannerTimer = 0f; See(false); Is(!g.MeetMidBoss() && g.BannerText == "" && !g._midMet && g.Arriving == null, $"{at}: told of one nobody has seen");
                See(true); g.MarchWatch(); Is(g.MeetMidBoss() && g.BannerText == "MID-BOSS: WARDEN" && g.Arriving == b && g.Announced == b, $"{at}: '{g.BannerText}'"); met++;
                string says = g.BannerSub ?? ""; Is(says == Bosses.Meets(b) && says.Length is > 10 and < 80 && !says.Contains("strike"), $"{at}: it says '{says}'");
                See(false); Is(g.Arriving == null, $"{at}: pointed at behind the fog"); See(true); Is(!g.MeetMidBoss(), $"{at}: told twice");
                string card = g.BodyLine(b) ?? ""; Is(card.StartsWith(kit == 0 && Bosses.Holds(b) ? "Pin or daze it" : says[..1].ToUpperInvariant() + says[1..]) || card.StartsWith("Pin or daze"), $"{at}: its card opens '{card}'");
                Is(card.Length < 330, $"{at}: a card of {card.Length} letters"); if (heat < 0) Is(!card.Contains("calls a strike"), $"{at}: RECRUIT has no strike at half, and the card says '{card}'");
                // another banner before it can be read: once more. After that: no
                g.ShowBanner("SOMETHING ELSE", true, null); Is(!g._midMet && g.MeetMidBoss(), $"{at}: cut off at once and never told again"); g.BannerTimer = 0.5f; g.ShowBanner("SOMETHING ELSE", true, null); Is(g._midMet, $"{at}: read, and told again");
                // on a march: the banner has its name, the note only how things stand, the log the name again; with auto-cam the picture goes there and comes back
                (b.Cls, b.Name) = ("ELITE", "WARDEN"); b.Alert = awake ? AlertLevel.Alert : AlertLevel.Unaware; g.Phase = Phase.PlayerTurn; g.BriefLines = null; g.Selected = g.Players[0]; See(false); g.BannerText = ""; g.BannerTimer = 0f; g._midMet = false; g.Remember(); See(false); foreach (var p in g.Players) g._orders[p] = new MarchOrder { Goal = (p.X, p.Y), Slot = (p.X, p.Y) };
                See(true); Is(g.MeetMidBoss() && g._orders.Count == 0, $"{at}: the march goes on"); Is(g.MarchNote?.StartsWith("MARCH STOPPED: ") == true && !g.MarchNote.Contains("WARDEN") && !g.MarchNote.Contains("BOSS") && g.MarchNote.Contains("UNAWARE") == !awake, $"{at}: the note says '{g.MarchNote}' under the banner");
                Is(Stats.CombatLog.Count > 0 && Stats.CombatLog[^1].Text == "March stopped: new contact: WARDEN", $"{at}: the log says '{Stats.CombatLog.LastOrDefault().Text}'"); Is(g.Announced == b && g.LookAt(g.Players[0]) == b, $"{at}: auto-cam does not go there"); g.BannerTimer = 0f; Is(g.LookAt(g.Players[0]) == g.Players[0], $"{at}: auto-cam does not come back");
                g.SetupMission(6); Is(!g._midMet, $"{at}: the next mission has none");
            }

            // ── (B) ──
            Storeys.Act2 = true; Storeys.Tower = 5;
            for (int seed = 0; seed < 9; seed++)
            {
                g = StageBoard(7700 + seed, 6, seed < 3 ? Objective.Steal : seed < 6 ? Objective.Hack : Objective.Sabotage); g.BriefLines = null; g.CachePresent = false; g.Phase = Phase.PlayerTurn; foreach (var e in g.Enemies) e.Alert = AlertLevel.Unaware; View3D.ForgetFloors();
                if (!g.Players.Any(p => p.CanAct)) continue; g.SelectUnit(g.Players.First(p => p.CanAct)); View3D.CheckFloors(g); int home = View3D.Floor;
                foreach (var (x, y) in View3D.Wanted(g).Select(b => (b.x, b.y)).Where(b => Atlas.Floor(b.x) > 0).Take(1))
                {
                    flags++; int up = Atlas.Floor(x); View3D.StageFlag(new(600, 380, 80, 40), x, y);
                    Is(g.FlagPointed(new(640, 400)) == (x, y) && g.FlagPointed(new(640, 480)) == null, $"B:seed {seed}: the flag is not there");
                    g.SquadPicked = true; var plan = g.OrderFor(x, y, out var goal, out _); Is(plan != null && plan.No != "NOBODY CAN STAND THERE" && Atlas.Floor(goal.x) == up && Util.ChebyDist(goal.x, goal.y, x, y) <= 1 && g.Grid.IsFloor(goal.x, goal.y), $"B:seed {seed}: the squad is sent to {goal} for ({x},{y}): '{plan?.No}'"); g.SquadPicked = false;
                    // a banner has the picture, the player looks elsewhere, the banner ends
                    var foe = g.Enemies[0]; foe.Alive = true; int other = up == 1 ? 2 : 1; var spot = Enumerable.Range(0, g.Grid.AW * g.Grid.H).Select(i => (x: i % g.Grid.AW, y: i / g.Grid.AW)).First(t => g.Grid.FloorAt(t.x) == other && g.Grid.IsFloor(t.x, t.y)); (foe.X, foe.Y) = spot; foe.SyncPos(); foe.Scanned = 9; Vision.Tile[spot.x, spot.y] = Vision.Visible;
                    g.ShowBanner("NEW CONTACT", true, null); (g._announced, g._announcedPicks) = (foe, g._picks); View3D.CheckFloors(g); Is(View3D.Floor == other, $"B:seed {seed}: vacuous, announced on {other} and the picture is on {View3D.Floor}");
                    View3D.LookAt(up); View3D.KeepFloor(g); g.BannerTimer = 0f; View3D.CheckFloors(g); View3D.CheckFloors(g); Is(View3D.Floor == up, $"B:seed {seed}: floor {up} was asked for, and after the banner it is {View3D.Floor}");
                    g.SelectUnit(g.Players.Last(p => p.CanAct)); View3D.CheckFloors(g); Is(View3D.Floor == home || Atlas.Floor(g.Selected.X) != home, $"B:seed {seed}: somebody was asked for, and the picture stays on {View3D.Floor}");
                }
                // ground the soldier in hand can go to behind the flag of another floor: the click is for the ground; for the whole squad it is still the flag
                { var me = g.Selected; View3D.LookAt(Atlas.Floor(me.X)); View3D.KeepFloor(g); g.RecomputeMoveCost(); g.SquadPicked = false; var near = Enumerable.Range(0, g.Grid.AW * g.Grid.H).Select(i => (x: i % g.Grid.AW, y: i / g.Grid.AW)).Where(t => Atlas.Floor(t.x) == View3D.Floor && g.OfUse(t.x, t.y)).Select(t => (t, at: View3D.ToScreen(View3D.Foot(g.Grid, t.x, t.y), g.Cam3D))).Where(q => g.PointsAtBoard(q.at) && !Hud.Cards.Exists(c => Raylib_cs.Raylib.CheckCollisionPointRec(q.at, c)) && View3D.PickTile(g.Grid, q.at, g.Cam3D, out int px, out int py) && (px, py) == q.t).ToList();
                  if (near.Count > 0) { behind++; var at0 = near[near.Count / 2].at; View3D.StageFlag(new(at0.X - 40, at0.Y - 20, 80, 40), 1, 1); Is(g.FlagPointed(at0) == null, $"B:seed {seed}: the flag of another floor takes the click for the ground at {near[near.Count / 2].t}"); g.SquadPicked = true; Is(g.FlagPointed(at0) == (1, 1), $"B:seed {seed}: the squad is not sent to the flag"); g.SquadPicked = false; } }
                View3D.StageFlag(null, 0, 0);
                // brackets do not reach under the section picture
                var s = View3D.FloorChip; Is(s.Width > 0 && !View3D.BracketsAt(new(s.X - 12, s.Y + s.Height / 2)) && !View3D.BracketsAt(new(s.X + s.Width / 2, s.Y + s.Height + 12)) && View3D.BracketsAt(new(s.X - 60, s.Y + s.Height / 2)), $"B:seed {seed}: brackets by the section at {s.X},{s.Y}, {s.Width}x{s.Height}");
            }
            // a flag on the soldier's own floor: pointer and click mean the same place, the objective when it can be gone to, else the ground behind it; beside it, how to do the work
            for (int k = 0; k < 18; k++)
            {
                Storeys.Act2 = k % 2 == 1; Storeys.Tower = k % 2 == 1 ? 5 : 0; g = StageBoard(7800 + k, 6, k % 3 == 0 ? Objective.Steal : k % 3 == 1 ? Objective.Hack : Objective.Sabotage); g.BriefLines = null; g.CalloutText = null; g.BannerTimer = 0; g.CachePresent = false; g.Phase = Phase.PlayerTurn; foreach (var e in g.Enemies) e.Alive = false;
                View3D.ForgetFloors(); var u = g.Players.First(p => !p.IsVip); g.SelectUnit(u); View3D.CheckFloors(g); var site = g.WorkSites.FirstOrDefault((-1, -1)); if (site.Item1 < 0) continue;
                foreach (string how in new[] { "near", "far", "beside" })
                {
                    var want = Enumerable.Range(0, g.Grid.AW * g.Grid.H).Select(i => (x: i % g.Grid.AW, y: i / g.Grid.AW)).Where(t => Atlas.Floor(t.x) == Atlas.Floor(site.Item1) && t != site && g.Grid.IsFloor(t.x, t.y) && g.UnitAt(t.x, t.y) == null
                        && (how == "beside" ? g.Grid.Near(t.x, t.y, site.Item1, site.Item2, 1) : how == "near" ? Util.ChebyDist(t.x, t.y, site.Item1, site.Item2) is 2 or 3 : Util.ChebyDist(t.x, t.y, site.Item1, site.Item2) > 12)).ToList(); if (want.Count == 0) continue;
                    (u.X, u.Y) = want[want.Count / 2]; u.SyncPos(); u.ActionsLeft = 2; g.SelectUnit(u); g.RecomputeMoveCost(); View3D.LookAt(Atlas.Floor(u.X)); View3D.KeepFloor(g); View3D.FrameOnSquad(g.Grid, new() { u });
                    var back = Enumerable.Range(0, g.Grid.AW * g.Grid.H).Select(i => (x: i % g.Grid.AW, y: i / g.Grid.AW)).Where(t => t != site && Atlas.Floor(t.x) == View3D.Floor && g.OfUse(t.x, t.y)).Select(t => (t, at: View3D.ToScreen(View3D.Foot(g.Grid, t.x, t.y), g.Cam3D)))
                        .FirstOrDefault(q => g.PointsAtBoard(q.at) && q.at.X is > 300 and < 900 && q.at.Y is > 160 and < 560 && !Hud.Cards.Exists(c => Raylib_cs.Raylib.CheckCollisionPointRec(q.at, c)) && View3D.PickUnit(g.Grid, View3D.AllUnitsPublic(g), q.at, g.Cam3D) == null && View3D.PickTile(g.Grid, q.at, g.Cam3D, out int px, out int py) && (px, py) == q.t);
                    if (back.at == default) continue; View3D.StageFlag(new(back.at.X - 40, back.at.Y - 20, 80, 40), site.Item1, site.Item2);
                    bool can = g.OfUse(site.Item1, site.Item2), work = g.WorkerAt(site.Item1, site.Item2) == u; var goal = can ? site : back.t; string at = $"B:own flag {k} {how}";
                    var feed = Inp.Feed; var pin = Hud.MousePin; Inp.Feed = new() { Mouse = back.at, Time = 500 + k, Dt = 0.01f }; Hud.MousePin = back.at; g.LastRefusal = null; g.UpdateHoverAndAim();
                    Is(g.FlagTakes(back.at, site) == (can || work), $"{at}: the flag {(can || work ? "gives way" : "takes the click for a place nobody can go to")}"); if (!work) Is((g.HoverX, g.HoverY) == goal, $"{at}: the pointer shows {(g.HoverX, g.HoverY)}, not {goal}");
                    Inp.Feed.Clicked.Add(Raylib_cs.MouseButton.Left); int acts = u.ActionsLeft; g.Update(0.01f); for (int i = 0; i < 900 && g._anims.Count > 0; i++) { Inp.Feed = new() { Mouse = new(640, 5), Time = 500 + k, Dt = 0.05f }; g.Update(0.05f); }
                    if (work) { worked++; Is(u.ActionsLeft == acts && g.LastRefusal?.StartsWith("PRESS [H] TO") == true, $"{at}: beside it a click walks or says '{g.LastRefusal}'"); }
                    else { if (can) walked++; else gave++; Is((u.X, u.Y) == goal, $"{at}: pointed at {goal}, walked to {(u.X, u.Y)}: '{g.LastRefusal}'"); }
                    Inp.Feed = feed; Hud.MousePin = pin; g.Phase = Phase.PlayerTurn; View3D.StageFlag(null, 0, 0);
                }
            }
            Is(walked > 3 && gave > 3 && worked > 3, $"B:own flags vacuous: {walked} walked to, {gave} gave way, {worked} beside");
            // the thing itself on another floor, seen through an open hall or past the edge: a click on it is for it, as on its flag, and not for what lies behind it. Ground of the floor in view, somebody who stands there, and what nobody has seen do not get that
            int bodies = 0, boxes = 0;
            for (int seed = 0; seed < 24 && bodies < 8; seed++)
            {
                Storeys.Act2 = true; Storeys.Tower = 5; g = StageBoard(7700 + seed, 6, Objective.Hack); g.BriefLines = null; g.CachePresent = false; g.CalloutText = null; g.BannerTimer = 0; g.Phase = Phase.PlayerTurn; foreach (var e in g.Enemies) e.Alive = false; if (!g.HasTerminal) continue;
                View3D.ForgetFloors(); var u = g.Players.First(p => !p.IsVip); g.SelectUnit(u); View3D.CheckFloors(g); View3D.StageFlag(null, 0, 0); string at = $"B:body seed {seed}";
                foreach (var t in Enumerable.Range(0, g.Grid.AW * g.Grid.H).Select(i => (x: i % g.Grid.AW, y: i / g.Grid.AW)).Where(t => g.Grid.FloorAt(t.x) is > 0 and < 4 && g.Grid.IsFloor(t.x, t.y) && g.UnitAt(t.x, t.y) == null).ToList())
                {
                    Vision.Tile[t.x, t.y] = Vision.Visible; g.Terminal = t; View3D.LookAt(Atlas.Floor(t.x) + 1); View3D.KeepFloor(g); if (View3D.BodyBox(g, t.x, t.y) is not { } box) continue; boxes++;
                    var m = new System.Numerics.Vector2(box.X + box.Width / 2, box.Y + box.Height / 2); if (!g.PointsAtBoard(m) || m.X is < 300 or > 900 || m.Y is < 160 or > 560 || Hud.Cards.Exists(c => Raylib_cs.Raylib.CheckCollisionPointRec(m, c)) || View3D.PickUnit(g.Grid, View3D.AllUnitsPublic(g), m, g.Cam3D) != null) continue;
                    bool behindIt = View3D.PickTile(g.Grid, m, g.Cam3D, out int px, out int py); if (behindIt && ((px, py) == t || Atlas.Floor(px) == View3D.Floor && g.OfUse(px, py))) continue;
                    bodies++; Is(g.FlagPointed(m) == t, $"{at}: pointed at the terminal on {t} and it is {(behindIt ? (px, py) : "nothing")}"); Is(g.FlagPointed(new(box.X - 30, m.Y)) != t, $"{at}: beside it is it as well");
                    var feed = Inp.Feed; var pin = Hud.MousePin; var stood = (u.X, u.Y); Inp.Feed = new() { Mouse = m, Time = 700 + seed, Dt = 0.01f }; Hud.MousePin = m; Inp.Feed.Clicked.Add(Raylib_cs.MouseButton.Left); g.Update(0.01f); Is((u.X, u.Y) == stood && g._anims.Count == 0 && g._orders.Count == 0 && View3D.Floor == Atlas.Floor(t.x), $"{at}: the click sends {u.Name} off, or the picture stays on {View3D.Floor} and not {Atlas.Floor(t.x)}"); Inp.Feed = feed; Hud.MousePin = pin;
                    View3D.LookAt(Atlas.Floor(t.x) + 1); View3D.KeepFloor(g); g.Objective = Objective.Sabotage; g.SabotageSites.Clear(); g.SabotageSites.Add(t); g.SabotageBlown.Clear(); g.SabotageBlown.Add(0); Is(g.FlagPointed(m) == t, $"{at}: one that is cut is seen through"); g.SabotageSites.Clear(); g.SabotageBlown.Clear(); g.Objective = Objective.Hack;
                    g.SquadPicked = true; Is(g.FlagPointed(m) == t, $"{at}: the squad is not sent to it"); g.SquadPicked = false;
                    Vision.Tile[t.x, t.y] = Vision.Unseen; Is(g.FlagPointed(m) != t, $"{at}: nobody has seen it, and it takes a click"); break;
                }
            }
            Is(bodies > 3, $"B:bodies vacuous: {bodies} of {boxes}");
            // a captive on another floor has a flag that takes a click, on their own floor their marker is enough
            for (int seed = 0; seed < 5; seed++)
            {
                g = StageBoard(7750 + seed, 6, Objective.Rescue); if (g.Vip == null || !g.CaptiveLocked || Atlas.Floor(g.Vip.X) == 0) continue; g.BriefLines = null; g.Phase = Phase.PlayerTurn; g.SelectUnit(g.Players.First(p => !p.IsVip)); caged++;
                { var v = g.Vip; bool seen = false, squad = g.Players.Any(p => p != v && g.Grid.CanSee(p.X, p.Y, v.X, v.Y) && Util.TileDist(p.X, p.Y, v.X, v.Y) <= 20); v.NoScan = false; seen = g.SquadSeesTile(v.X, v.Y); v.NoScan = true; if (!squad) { blind++; Is(seen && !g.SquadSeesTile(v.X, v.Y), $"B:seed {seed}: what only the captive in the cage sees counts as seen by the squad"); } }
                View3D.ForgetFloors(); foreach (int fl in new[] { 0, Atlas.Floor(g.Vip.X) }) { View3D.CheckFloors(g); View3D.LookAt(fl); View3D.KeepFloor(g); Is(View3D.HasFlag(g, g.Vip.X, g.Vip.Y) == (fl != Atlas.Floor(g.Vip.X)), $"B:seed {seed}: seen from floor {fl} the captive on {Atlas.Floor(g.Vip.X)} has {(View3D.HasFlag(g, g.Vip.X, g.Vip.Y) ? "a" : "no")} flag"); }
                g.SquadPicked = true; var plan = g.OrderFor(g.Vip.X, g.Vip.Y, out var goal, out _); Is(plan != null && Atlas.Floor(goal.x) == Atlas.Floor(g.Vip.X), $"B:seed {seed}: the squad sent to the captive goes to {goal}: '{plan?.No}'"); g.SquadPicked = false;
            }
            Is(blind > 0, "B:nobody alone in a cage");
            Storeys.Tower = 0; Storeys.Act2 = act0; View3D.ForgetFloors();

            // ── (C) ──
            for (int seed = 0; seed < 8; seed++)
            {
                g = StageBoard(7800 + seed, 6, Objective.Rescue); g.BriefLines = null; g.Phase = Phase.PlayerTurn; if (!g.CaptiveLocked) continue; var v = g.Vip; var u = g.Players.First(p => !p.IsVip);
                var by = Enumerable.Range(0, g.Grid.W * g.Grid.H).Select(i => (x: i % g.Grid.W, y: i / g.Grid.W)).Where(t => g.Grid.IsFloor(t.x, t.y) && g.UnitAt(t.x, t.y) == null).ToList(); var near = by.Where(t => g.Grid.Near(t.x, t.y, v.X, v.Y, 1)).ToList(); if (near.Count == 0) continue; var n = near[0]; var off = by.First(t => Util.ChebyDist(t.x, t.y, v.X, v.Y) > 3);
                g.SelectUnit(u); g.RecomputeMoveCost(); g.PathPreview = new() { n }; Is(g.WalkFrees && View3D.LevelLine(g, n.x, n.y)?.Contains(g.FreesWord) == true, $"C:seed {seed}: beside them it says '{View3D.LevelLine(g, n.x, n.y)}'"); g.PathPreview = new() { off }; Is(!g.WalkFrees, $"C:seed {seed}: far off it frees them"); g.PathPreview = new() { n };
                Is(g.FreesWord.EndsWith("LOUD") == g.AssetLoud, "C:loud or not"); (u.X, u.Y) = n; u.SyncPos(); g.PathPreview = new(); g.LastRefusal = null; g.BoardAct(v.X, v.Y); Is(g.Selected == u && g.LastRefusal == g.CageWord, $"C:seed {seed}: a click on the cage picks {g.Selected?.Name}, '{g.LastRefusal}'"); g.TryFreeCaptive(); Is(!g.CaptiveLocked, $"C:seed {seed}: it promised, and the cage is shut"); g.PathPreview = new() { n }; Is(!g.WalkFrees, "C:they are free already"); cages++;
            }

            // ── (D) ──
            foreach (int tower in new[] { 0, 5 }) for (int seed = 0; seed < 12; seed++) foreach (var obj in new[] { Objective.Defend, Objective.Rescue, Objective.Hack })
            {
                Storeys.Tower = tower; Storeys.Act2 = tower > 0; g = StageBoard(7900 + seed, 7 + seed % 3, obj); if (g.BriefLines == null) continue; var was = g.BriefLines; int n = was.Length; rows += g.BriefKept.Length - n; most = Math.Max(most, n);
                var who = g.AnswersHere.Select(Answers.Name).ToList(); if (g.Enemies.FirstOrDefault(Bosses.OwnCard) is { } b) who.Add(b.Name);
                foreach (var w in who) { Is(g.BriefLines.Any(l => l.Contains(w)), $"D:{obj} seed {seed}: nobody names {w}"); Is(g.BriefKept.Any(l => l.Contains(w)), $"D:{obj} seed {seed}: the kept card lost {w}"); }
                Is(!g.BriefLines.Any(l => l.StartsWith("HARDENED")) && n <= 9, $"D:{obj} seed {seed}: a card of {n} lines"); Is(g.BriefAgain() && g.BriefLines == g.BriefKept, "D:a click on the objective line has less than all of it"); string first = g.BriefKept[2], nobodys = Voice.FactionBriefLine(Faction.None);
                Is(was[0] == first && !was.Contains(g.BriefKept[0]) && !was.Contains(nobodys) && !was.Any(l => l.StartsWith(Voice.PrepIdle)), $"D:{obj} seed {seed}: the card opens with '{was[0]}'");
            }
            Is(rows > 40, $"D:vacuous, {rows} lines fewer");

            // ── (F) ── the picture marks from where they come: as much as the banner says, no tile, and only in that turn
            int whence = 0;
            foreach (int tower in new[] { 0, 5 }) for (int seed = 0; seed < 8; seed++)
            {
                Storeys.Tower = tower; Storeys.Act2 = tower > 0; g = StageBoard(8100 + seed, 6, Objective.Rescue); if (g.Vip == null) continue; g.BriefLines = null; g.Phase = Phase.PlayerTurn; g._turnCount = 4; string at = $"F:seed {seed} x{tower}";
                Is(g.WhenceRim.Count == 0 && g.WhenceFloors.Count == 0, $"{at}: marked before anybody comes"); g.CaptiveLocked = false; foreach (var e in g.Enemies) e.Alive = false; int had = g.Enemies.Count; g.BannerText = "";
                g.MaybeWithdrawalTrickle(); var came = g.Enemies.Skip(had).ToList(); if (came.Count == 0) continue; whence++; var rim = g.WhenceRim.ToList(); var on = g.WhenceFloors.ToList();
                if (tower > 0) Is(rim.Count == 0 && on.OrderBy(f => f).SequenceEqual(came.Select(e => Atlas.Floor(e.X)).Distinct().OrderBy(f => f)) && on.All(f => g.BannerText.Contains(View3D.FloorName(f))), $"{at}: marks floors {string.Join(",", on)}, the banner says '{g.BannerText}'");
                else
                {
                    bool east = g.ExitEast; Is(rim.Count > 8 && rim.All(t => east ? t.x >= g.Grid.W / 2 : t.x < g.Grid.W / 2), $"{at}: {rim.Count} marks, not on the side of the exit");
                    Is(came.All(e => rim.Any(t => Util.ChebyDist(t.x, t.y, e.X, e.Y) <= 2)), $"{at}: somebody came where nothing is marked");
                    foreach (var (x, y, _, _) in rim) g.Grid.Tiles[x, y] = TileType.HighCover; g.WithdrawalSpawned = 0; g._turnCount = 4; g.MaybeWithdrawalTrickle(); Is(g.WhenceRim.SequenceEqual(rim), $"{at}: the marks tell what stands on the edge");
                }
                g.Phase = Phase.EnemyTurn; Is(g.WhenceRim.Count + g.WhenceFloors.Count == 0, $"{at}: still marked in their turn"); g.Phase = Phase.PlayerTurn; g._turnCount = 5; Is(g.WhenceRim.Count + g.WhenceFloors.Count == 0, $"{at}: still marked a turn later");
            }
            Is(whence >= 10, $"F:vacuous, {whence}");
            Storeys.Tower = 0; Storeys.Act2 = act0; g = StageBoard(8200, 5, Objective.Defend); g.Phase = Phase.PlayerTurn; g._turnCount = 3; g.MaybeWaveTelegraph(); Is(g.WhenceRim.Count > 5 && g.WhenceRim.All(t => t.x == g.Grid.W - 1), "F:a wave from the east edge, and the edge is not marked");
            { int had = g.Enemies.Count; g.SpawnReinforcements(2, 99, "WAVE"); g._turnCount = 4; Is(g.Enemies.Count > had, "F:vacuous, no wave landed"); Is(g.WhenceRim.Count == 0, "F:the wave has landed, and the edge still says that one is coming"); g._turnCount = 3; g.MaybeWaveTelegraph(); }
            g.SetupMission(6); Is(g.WhenceRim.Count == 0, "F:the marks outlive the mission");

            // ── (E) ──
            Storeys.Tower = 0; Storeys.Act2 = act0; g = StageBoard(7401, 6, Objective.Hack); g.BriefLines = null; g.Phase = Phase.PlayerTurn; foreach (var e in g.Enemies) e.Alert = AlertLevel.Unaware;
            g._plan = new MarchPlan(); Is(g.MarchDrawn != null, "E:vacuous"); g.Ending = new EndMoment { Then = () => { } }; Is(g.MarchDrawn == null, "E:a route over the end of the mission");
            // PageUp where there is only the ground (the monkey found it)
            BoardCurve = false; Cfg.SetBoard(18, 11, Cfg.HomeTile); g = new Game { NoPersist = true }; g.StartMission(1); g.SelectUnit(g.Players[0]); Is(g.Grid.Slab == null, "B:vacuous, a flat board has floors"); g.ChangeFloor(1); Is(View3D.Floor == 0, "B:a floor on a flat board");
            Is(met == 16 && flags >= 3 && cages >= 3 && behind >= 3 && caged >= 3, $"vacuous: {met} arrivals, {flags} flags, {cages} cages, {behind} flags over ground, {caged} captives upstairs");
        }
        catch (Exception e) { fails.Add(e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("Sightline"))); }
        finally { View3D.StageFlag(null, 0, 0); View3D.ForgetFloors(); BoardCurve = curve0; Vision.Enabled = vis0; Storeys.Act2 = act0; Storeys.Tower = tower0; Cfg.SetBoard(w0, h0, t0); }
        return fails.Count == 0 ? $"ARRIVALTEST: PASS ({met} arrivals, each once and none in the fog; {flags} flags of other floors; {cages} cages said and opened; first cards of {most} lines at most)"
            : $"ARRIVALTEST: FAIL {fails.Count}: " + string.Join(" | ", fails.Take(10));
    }
}
