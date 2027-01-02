using System;
using Raylib_cs;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_ANSWERTEST: the five answer pods, each rule where it acts and where it must not (behind the shield,
    /// from above, upstairs, pinned, in the fog), what the map and the board say about them, and the bump cap.
    public static string AnswersSelfTest()
    {
        var fails = new List<string>(); int legs = 0;
        void Must(bool ok, string what) { legs++; if (!ok) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, vis0 = Vision.Enabled, on0 = Answers.On, bump0 = Answers.StatBump, fog0 = AiFog; var forced0 = Answers.Forced;
        Game g = null; Unit u = null, mate = null;
        Unit Foe(string cls, AnswerKind k, int x, int y, int hp = 9, int pod = 1)
        {
            var e = Mission.Hostile("F" + g.Enemies.Count, cls, cls == "SNIPER" ? WeaponKind.Sniper : WeaponKind.Rifle, hp, 60, 6, x, y);
            e.PodId = pod; e.Answer = k; e.Alert = AlertLevel.Alert; if (cls == "SHIELD") (e.ShieldDx, e.ShieldDy) = (-1, 0);
            e.SyncPos(); e.BeginTurn(); g.Enemies.Add(e); return e;
        }
        Unit Mate(int x, int y)
        {
            var p = new Unit { Name = "P" + g.Players.Count, Cls = "RANGER", Team = Team.Player, X = x, Y = y, Hp = 20, MaxHp = 20, Aim = 70, Mobility = 6, Weapon = Weapon.Make(WeaponKind.Rifle), Rank = 3 };
            p.Ammo = p.Weapon.Clip; p.SyncPos(); p.BeginTurn(); g.Players.Add(p); return p;
        }
        int R = 0; void Scene(bool house = false)
        {
            Vision.Enabled = false; Util.Reseed(4242);
            g = new Game { NoPersist = true }; g.StartMission(3); g.ResetEnemyKnowledge();
            g._anims.Clear(); g.Players.Clear(); g.Enemies.Clear(); g.EvacZone.Clear(); g.Objective = Objective.Eliminate; g.Vip = null; g.Hvt = null; g.TutStep = -1; g._tutPending = false;
            g.SquadConcealed = false; g.CachePresent = false; g._refundedThisTurn.Clear();
            for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) { g.Grid.Tiles[x, y] = TileType.Floor; g.Grid.CoverHp[x, y] = 0; g.Grid.Height[x, y] = 0; g.Grid.Barrel[x, y] = false; g.Grid.Fire[x, y] = 0; g.Grid.Smoke[x, y] = 0; }
            g.Grid.ClearGround(); g.Grid.ClearLevels(); g.Grid.ClearEdges(); Combat.MissionFaction = Faction.None; g._run.Doctrines.Clear(); Combat.RefreshRunBoons(g._run.ActiveBoons);
            if (house) g.Grid = House(out R);      // last: a new mission clears the atlas
            u = Mate(5, 5); g.Selected = u; g.Phase = Phase.PlayerTurn;
            g.RefreshCombatRoster(); Combat.AllUnits = new Both(g); g.RecomputeMoveCost();
        }
        void Play() { for (int i = 0; i < 6000 && g._anims.Count > 0; i++) { var a = g._anims[0]; if (!a.Started) { a.Started = true; a.OnStart(g); } if (a.Update(g, 1f / 60f) && g._anims.Count > 0 && g._anims[0] == a) g._anims.RemoveAt(0); } g._anims.Clear(); }
        void Hit(Unit a, Unit d, int dmg) { ShotResult r; int n = 0; do r = Combat.Resolve(g.Grid, a, d, 60); while (!r.Hit && n++ < 300); r.Damage = dmg; g.Enqueue(new ShotAnim(a, d, r), a.Team); Play(); }
        void Hill(int x0, int x1, int h) { g.Grid.Levels = true; for (int x = x0; x <= x1; x++) for (int y = 0; y < g.Grid.H; y++) g.Grid.Height[x, y] = h; }
        ShotOdds O(Unit a, Unit d) => Combat.ComputeOdds(g.Grid, a, d);
        try
        {
            BoardCurve = false; Cfg.SetBoard(18, 11, Cfg.HomeTile); Answers.On = true; Answers.StatBump = false; AiFog = true;
            // ── SHIELD WALL ──
            Scene(); var s = Foe("SHIELD", AnswerKind.Wall, 10, 5); var m = Foe("GRUNT", AnswerKind.Wall, 11, 6); int hid = O(u, m).HitChance; m.Answer = AnswerKind.None; int bare = O(u, m).HitChance; m.Answer = AnswerKind.Wall;
            Must(O(u, m).CoverLevel == 2 && hid <= bare - 35, $"WALL: {hid} behind it, {bare} without");
            var lines = new List<ShotLine>(); Combat.ComputeOdds(g.Grid, u, m, lines); Must(lines.Any(l => l.Label == "SHIELD WALL"), "WALL: no line on the aim card");
            (u.X, u.Y) = (15, 5); Must(O(u, m).CoverLevel == 0, "WALL: covers from behind"); (u.X, u.Y) = (5, 5);
            (m.X, m.Y) = (13, 5); Must(O(u, m).CoverLevel == 0, "WALL: covers three tiles off"); (m.X, m.Y) = (11, 6);
            s.Pinned = 1; Must(O(u, m).CoverLevel == 0, "WALL: a pinned shield covers"); s.Pinned = 0;
            s.AddStatus(StatusKind.Disoriented, 1); Must(O(u, m).CoverLevel == 0, "WALL: a dazed shield covers"); s.Statuses.Clear();
            m.PodId = 2; Must(O(u, m).CoverLevel == 0, "WALL: covers another pod"); m.PodId = 1;
            s.Alive = false; Must(O(u, m).CoverLevel == 0, "WALL: a dead shield covers"); s.Alive = true;
            Hill(0, 6, 1); Must(O(u, m).CoverLevel < 2, "WALL: covers from above");
            Hill(0, 6, 0); Hill(8, 17, 1); Must(O(u, m).CoverLevel == 2, "WALL: uphill of the shooter it covers nobody");
            Scene(house: true); s = Foe("SHIELD", AnswerKind.Wall, R + 3, 3); m = Foe("GRUNT", AnswerKind.Wall, R + 4, 3); var below = Foe("GRUNT", AnswerKind.Wall, 10, 3); (u.X, u.Y) = (R, 3);
            Must(WallFor(g.Grid, m, u.X, u.Y) == s && WallFor(g.Grid, below, 7, 3) == null, "WALL: upstairs it covers nobody, or the floor below");
            // ── AID STATION ──
            string CardOf(Unit foe) { var says = new List<(string, float)>(); g.Selected = u; g.AimMode = true; g.AimTarget = foe; var pin = Hud.MousePin; Hud.MousePin = View3D.MarkerAt(g.Grid, foe, g.Cam3D).Plate; (g.HoverX, g.HoverY) = (foe.X, foe.Y); g.HoverValid = true; g.HoverLines.Clear(); g.HoverOdds = Combat.ComputeOdds(g.Grid, u, foe, g.HoverLines); g.ShowOdds = true; Cfg.CaptureText = says; Raylib.BeginDrawing(); Hud.DebugDrawTooltip(g); Raylib.EndDrawing(); Cfg.CaptureText = null; Hud.MousePin = pin; g.ShowOdds = g.AimMode = false; g.AimTarget = null; return string.Join("/", says.Select(t => t.Item1)); }
            Scene(); var med = Foe("MEDIC", AnswerKind.Aid, 11, 5); m = Foe("BRUISER", AnswerKind.Aid, 9, 5); m.Hp = 1; Must(CardOf(m) is var aid && aid.Contains(": KEPT ON 1 HP") && !aid.Contains(": DIES"), $"AID: the card of one it saves says '{aid}'"); m.Kept = true; m.AddStatus(StatusKind.Burning, 2); Must(CardOf(m) is var burn && burn.Contains(": DIES") && burn.Contains("DIES OF IT"), $"AID: the card of a saved one on fire says '{burn}'");
            Scene(); med = Foe("MEDIC", AnswerKind.Aid, 11, 5); m = Foe("BRUISER", AnswerKind.Aid, 9, 5); Hit(u, m, 30);
            Must(m.Alive && m.Hp == 1 && m.Kept, "AID: a hit in the medic's sight kills"); Must(Stats.CombatLog.Any(l => l.Text.Contains("kept") && l.Text.Contains("1 HP")), "AID: the log does not say who kept it up"); int kills = u.Kills; Hit(u, m, 30); Must(!m.Alive, "AID: saved twice");
            Scene(); med = Foe("MEDIC", AnswerKind.Aid, 11, 5); m = Foe("BRUISER", AnswerKind.Aid, 9, 5); kills = u.Kills; Hit(u, m, 30); Must(u.Kills == kills, "AID: a saved one counts as a kill"); Hit(u, med, 30); Must(!med.Alive, "AID: the medic saves itself");
            Scene(); med = Foe("MEDIC", AnswerKind.Aid, 11, 5); m = Foe("MEDIC", AnswerKind.Aid, 9, 5); Must(g.KeeperOf(m) == null, "AID: one medic saves another");
            foreach (var (what, act) in new (string, Action)[] { ("pinned", () => med.Pinned = 1), ("dazed", () => med.AddStatus(StatusKind.Disoriented, 1)), ("routed", () => med.Routed = 1), ("far", () => med.X = 14), ("other pod", () => med.PodId = 3),
                ("behind a wall", () => { for (int y = 0; y < g.Grid.H; y++) g.Grid.SetEdgeV(10, y, EdgeKind.High); }), ("in smoke", () => { g.Grid.Smoke[10, 5] = 3; }) })
            { Scene(); med = Foe("MEDIC", AnswerKind.Aid, 11, 5); m = Foe("BRUISER", AnswerKind.Aid, 9, 5); act(); Hit(u, m, 30); Must(!m.Alive, "AID: saves while " + what); }
            Scene(); med = Foe("MEDIC", AnswerKind.Aid, 11, 5); m = Foe("BRUISER", AnswerKind.Aid, 9, 5, 2); m.Hp = 1; m.Kept = true; m.AddStatus(StatusKind.Burning, 2); g.TickStatuses(m); Must(!m.Alive, "AID: fire does not finish a saved one");
            Scene(house: true); (u.X, u.Y) = (R, 3); med = Foe("MEDIC", AnswerKind.Aid, 10, 4); m = Foe("BRUISER", AnswerKind.Aid, R + 4, 4); Must(g.KeeperOf(m) == null, "AID: saves through the floor"); (med.X, med.Y) = (R + 3, 3); Must(g.KeeperOf(m) == med, "AID: not on its own floor upstairs");
            Scene(); Hill(9, 17, 2); med = Foe("MEDIC", AnswerKind.Aid, 11, 5); m = Foe("BRUISER", AnswerKind.Aid, 10, 6); Must(g.KeeperOf(m) == med, "AID: not on a hill");
            // the bot is not fooled by it
            Scene(); med = Foe("MEDIC", AnswerKind.Aid, 11, 5); m = Foe("BRUISER", AnswerKind.Aid, 9, 5, 2); Must(g.AnswerThreat(med) > 0, "AID: the bot sees no worth in the medic"); m.Kept = true; Must(g.AnswerThreat(med) == 0, "AID: worth a medic with nobody to save");
            // ── HOUND PACK ──
            Scene(); mate = Mate(5, 8); var h = Foe("HOUND", AnswerKind.Pack, 9, 5); Hit(h, u, 1); Must(u.HasStatus(StatusKind.Stun), "PACK: a hit on one alone does nothing"); u.BeginTurn(); g.TickStatuses(u); Must(u.ActionsLeft == 1, $"PACK: {u.ActionsLeft} actions left");
            Scene(); mate = Mate(5, 7); h = Foe("HOUND", AnswerKind.Pack, 9, 5); Hit(h, u, 1); Must(!u.HasStatus(StatusKind.Stun), "PACK: a mate two tiles off does not help"); mate.Downed = true; Must(g.Alone(u, 5, 5) == false, "PACK: a downed mate leaves nobody to stand with");
            mate.Downed = true; Mate(5, 10); Must(g.Alone(u, 5, 5), "PACK: a downed mate is company");
            Scene(); h = Foe("HOUND", AnswerKind.Pack, 9, 5); Hit(h, u, 1); Must(!u.HasStatus(StatusKind.Stun), "PACK: punishes the last soldier standing");
            Scene(); mate = Mate(5, 8); h = Foe("HOUND", AnswerKind.None, 9, 5); Hit(h, u, 1); Must(!u.HasStatus(StatusKind.Stun), "PACK: any hound does it");
            Scene(house: true); (u.X, u.Y) = (R + 3, 4); mate = Mate(9, 4); Must(g.Alone(u, u.X, u.Y), "PACK: a mate a floor below is company"); mate.X = R + 4; Must(!g.Alone(u, u.X, u.Y), "PACK: a mate upstairs is none");
            Scene(); mate = Mate(5, 9); h = Foe("HOUND", AnswerKind.Pack, 9, 5); Must(g.AnswerCost(u, 5, 5) > g.AnswerCost(u, 5, 8), "PACK: the bot does not mind being alone");
            // ── SNIPER NEST ──
            Unit sn = null; void Nest() { Scene(); sn = Foe("SNIPER", AnswerKind.Nest, 14, 5, 12); g.EnemyObserve(); g.TakeLock(sn); }
            Nest(); Must(sn.LockOn == u && g.LockHolds(sn, u) , "NEST: takes no lock"); Must(g.LockPlan(sn)?.ShootTarget == u, "NEST: does not use it"); Must(Enumerable.Range(0, 60).All(_ => Combat.Resolve(g.Grid, sn, u, LockAim).Hit), "NEST: a locked shot misses");
            Must(g.PlanKnown(sn).ShootTarget == u && g.PlanKnown(sn).Path.Count == 0, "NEST: the plan is another");
            Hit(u, sn, 1); Must(!g.LockHolds(sn, u) && g.LockPlan(sn) == null, "NEST: a wound does not break it");
            Nest(); sn.Pinned = 1; Must(!g.LockHolds(sn, u), "NEST: a pin does not break it"); Nest(); g.Grid.Smoke[9, 5] = 3; Must(!g.LockHolds(sn, u), "NEST: smoke does not break it");
            Nest(); for (int y = 0; y < 5; y++) g.Grid.SetEdgeV(10, y, EdgeKind.High); u.Y = 2; Must(!g.LockHolds(sn, u), "NEST: leaving its line does not break it"); u.Y = 5; Must(g.LockHolds(sn, u), "NEST: lost for good by a step aside");
            Nest(); u.Downed = true; Must(!g.LockHolds(sn, u), "NEST: holds on a downed soldier");
            Scene(); sn = Foe("SNIPER", AnswerKind.Nest, 14, 5); for (int y = 0; y < g.Grid.H; y++) g.Grid.SetEdgeV(10, y, EdgeKind.High); g.EnemyObserve(); g.TakeLock(sn); Must(sn.LockOn == null, "NEST: locks on through a wall");
            Scene(); sn = Foe("SNIPER", AnswerKind.Nest, 14, 5); u.Shadowed = 2; g.EnemyObserve(); g.TakeLock(sn); Must(sn.LockOn == null, "NEST: locks on to one in the shadows");
            Scene(house: true); (u.X, u.Y) = (R + 1, 4); sn = Foe("SNIPER", AnswerKind.Nest, R + 5, 4); g.EnemyObserve(); g.TakeLock(sn); Must(sn.LockOn == u && g.LockHolds(sn, u), "NEST: takes no lock upstairs"); (u.X, u.Y) = (8, 4); Must(!g.LockHolds(sn, u), "NEST: holds through the floor");
            Scene(); sn = Foe("SNIPER", AnswerKind.Nest, 14, 2); Foe("GRUNT", AnswerKind.Nest, 14, 8); for (int y = 0; y < 5; y++) g.Grid.SetEdgeV(13, y, EdgeKind.High); g.Grid.SetEdgeH(14, 5, EdgeKind.High); for (int x = 13; x < g.Grid.W; x++) g.Grid.SetEdgeH(x, 5, EdgeKind.High); g.EnemyObserve(); Must(g.Mind(1).InSight.Contains(u), "NEST: the scene is wrong"); g.TakeLock(sn); Must(sn.LockOn == null, "NEST: locks on to one that only its mate sees");
            Scene(); mate = Mate(5, 8); sn = Foe("SNIPER", AnswerKind.Nest, 14, 5); g.Grid.Tiles[6, 5] = TileType.LowCover; g.Grid.ResetCoverHp(); g.EnemyObserve(); sn.LockOn = u; sn.LockHp = sn.Hp; Must(g.PlanKnown(sn).ShootTarget == u, "NEST: leaves its lock for an easier shot"); sn.LockOn = null; Must(g.PlanKnown(sn).ShootTarget == mate, "NEST: the easier shot is none");
            Nest(); Must(g.AnswerCost(u, 5, 5) > 0, "NEST: the bot does not mind a lock"); sn.LockOn = null; g.StartPlayerTurn(); Must(sn.LockOn == u, "NEST: no lock at the start of the squad's turn");
            // ── GUN BATTERY ──
            Scene(); var gun = Foe("BOMBARD", AnswerKind.Battery, 15, 2); var spot = Foe("SPOTTER", AnswerKind.Battery, 12, 8); for (int y = 0; y < 5; y++) g.Grid.SetEdgeV(13, y, EdgeKind.High); for (int x = 13; x < g.Grid.W; x++) g.Grid.SetEdgeH(x, 5, EdgeKind.High);
            Must(!g.Grid.CanSee(gun.X, gun.Y, 5, 5) && g.GunSees(gun, u), "BATTERY: the spotter does not see for the gun"); spot.Pinned = 1; Must(!g.GunSees(gun, u), "BATTERY: a pinned spotter still does"); spot.Pinned = 0; spot.Alive = false; Must(!g.GunSees(gun, u), "BATTERY: a dead spotter still does"); gun.Answer = AnswerKind.None; Must(g.GunSees(gun, u), "BATTERY: any other gun needs a spotter");
            Scene(); gun = Foe("BOMBARD", AnswerKind.Battery, 15, 2); mate = Mate(5, 9); mate.MovedThisTurn = true; g.EnemyObserve(); var at = g.WithKnown(gun, () => Ai.BestSiegeForTest(g, gun)); Must((at.x, at.y) == (5, 5), "BATTERY: shells the one who moved"); mate.MovedThisTurn = false; u.MovedThisTurn = true; at = g.WithKnown(gun, () => Ai.BestSiegeForTest(g, gun)); Must((at.x, at.y) == (5, 9), "BATTERY: shells the other who moved");
            Scene(); gun = Foe("BOMBARD", AnswerKind.Battery, 15, 2); Foe("GRUNT", AnswerKind.Battery, 12, 8); for (int y = 0; y < 5; y++) g.Grid.SetEdgeV(13, y, EdgeKind.High); for (int x = 13; x < g.Grid.W; x++) g.Grid.SetEdgeH(x, 5, EdgeKind.High); g.EnemyObserve(); at = g.WithKnown(gun, () => Ai.BestSiegeForTest(g, gun)); Must(at.hits == 0, "BATTERY: shells what only a rifleman sees");
            // ── LOUD ──
            Scene(); g._loud.turn = -1; g.GoLoud(u, 5, 5); Must(g._loud.turn == g._turnCount, "LOUD: nobody hears"); Answers.On = false; g._loud.turn = -1; g.GoLoud(u, 5, 5); Must(g._loud.turn == -1, "LOUD: while off"); Answers.On = true;
            Scene(); g.Grid.Barrel[8, 5] = true; g._loud.turn = -1; g.IssueShootBarrel(8, 5); Must(!u.CanAct || u.FiredThisTurn, "LOUD: the barrel shot is none"); Must(g._loud.turn == g._turnCount, "LOUD: nobody hears a barrel go");
            Scene(); u.Ups.Add(UpId.ScanPulse); g._loud.turn = -1; g.IssueScan(u); Must(g._loud.turn == g._turnCount, "LOUD: nobody hears a scan");
            // ── what the player is told ──
            Scene(); s = Foe("SHIELD", AnswerKind.Wall, 10, 5); m = Foe("GRUNT", AnswerKind.Wall, 11, 6); Must(g.AnswerLine(m).Contains("behind the shield") && g.AnswerLine(s).StartsWith("SHIELD WALL"), "no words on the card"); (u.X, u.Y) = (15, 5); Must(g.AnswerLine(m).Contains("not behind"), "the card does not follow the soldier");
            Must(g.MeetAnswer() && g.BannerSub == Answers.Advice(AnswerKind.Wall) && !g.MeetAnswer(), "the first look: no banner, or two");
            Scene(); med = Foe("MEDIC", AnswerKind.Aid, 11, 5); m = Foe("BRUISER", AnswerKind.Aid, 9, 5); Vision.Enabled = true; Vision.Refresh(g.Grid, g.Players); Vision.Contacts.Clear();
            for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) Vision.Tile[x, y] = x >= 10 ? Vision.Unseen : Vision.Visible;
            string dark = g.AnswerLine(m); med.X = 16; Must(dark == g.AnswerLine(m) && dark.Contains("may"), "the card says where a hidden medic is"); m.X = 12; Must(!g.MeetAnswer(), "a banner for a pod in the fog"); Vision.Enabled = false;
            foreach (var (kind, lead, rest, up, down) in new[] { (AnswerKind.Nest, "SNIPER", "GRUNT", "its sniper is the danger", "its sniper is down"), (AnswerKind.Wall, "SHIELD", "GRUNT", "shield", "its shield is down"), (AnswerKind.Battery, "SPOTTER", "BOMBARD", "shells those", "its spotter is down"), (AnswerKind.Battery, "BOMBARD", "SPOTTER", "sees for the gun", "its gun is down"), (AnswerKind.Battery, "BOMBARD", "GRUNT", "kill the spotter", "its gun is down"), (AnswerKind.Aid, "MEDIC", "BRUISER", "medic", "its medic is down") })
            {
                Scene(); var head = Foe(lead, kind, 12, 5); m = Foe(rest, kind, 11, 8); string alive = g.AnswerLine(m);
                Vision.Enabled = true; for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) Vision.Tile[x, y] = Vision.Unseen; Vision.Contacts.Clear(); g._fellSeen.Clear();
                string hidden = g.AnswerLine(m); head.Alive = false; string unseen = g.AnswerLine(m); g._fellSeen.Add(head); string fell = g.AnswerLine(m); Vision.Enabled = false; g._fellSeen.Clear();
                Must(alive.Contains(up) && fell.Contains(down) && unseen == hidden, $"{kind} {rest}: with its {lead} '{alive}', dead unseen '{unseen}', seen to die '{fell}'");
            }
            // ── the map ──
            var seen = new Dictionary<AnswerKind, int>(); int same = 0, edges = 0;
            for (int seed = 1; seed <= 60; seed++)
            {
                var run = new Run(); run.GenerateMap(seed);
                foreach (var n in run.Map)
                {
                    int want = n.Kind is not (NodeKind.Combat or NodeKind.Elite) || n.Mission < 3 || n.Mission >= Run.MaxMissions ? 0 : n.Mission < 7 ? 1 : 2;
                    if (n.Answers.Length != want || n.Answers.Distinct().Count() != want) fails.Add($"map {seed}: mission {n.Mission} {n.Kind} holds {n.Answers.Length}");
                    foreach (var k in n.Answers) { seen[k] = seen.GetValueOrDefault(k) + 1; if (!Hud.NodeHoverLines(run, n).Any(l => l.StartsWith(Answers.Name(k)) && l.Contains(Answers.Advice(k)))) fails.Add($"map {seed}: the card is silent about {k}"); }
                    if (n.Mission < 6) foreach (int i in n.Next) if (n.Answers.Length == 1 && run.Map[i].Answers.Length == 1) { edges++; if (n.Answers[0] == run.Map[i].Answers[0]) same++; }
                }
                var back = SaveGame.Copy(run); if (!back.Map.Zip(run.Map).All(p => p.First.Answers.SequenceEqual(p.Second.Answers))) fails.Add($"map {seed}: a saved run holds other pods");
            }
            legs += 3; Must(Answers.Kinds.All(k => seen.GetValueOrDefault(k) > 50), "the map leaves a kind out"); Must(edges > 100 && same * 50 <= edges, $"{same} of {edges} roads lead from a kind to the same one");
            // ── the force ──
            BoardCurve = true; int asked = 0, held = 0;
            for (int seed = 1; seed <= 24; seed++)
            {
                var kind = Answers.Kinds[seed % 5]; int n = 3 + seed % 7;
                Game Build(bool on) { Answers.On = on; Answers.Forced = on ? kind : AnswerKind.None; Util.Reseed(900 + seed); var b = new Game { NoPersist = true, ForcedObjective = seed % 3 == 0 ? Sightline.Objective.Decapitate : null }; b.StartMission(n); return b; }
                var off = Build(false); string Shape(Game b) => string.Join(",", b.Enemies.Select(e => e.PodId).OrderBy(p => p)); string plain = Shape(off); int elites = off.Enemies.Count(e => e.Cls == "ELITE");
                var with = Build(true); var pod = with.Enemies.Where(e => e.Answer != AnswerKind.None).ToList(); asked++; if (pod.Count > 0) held++;
                Must(Shape(with) == plain && with.Enemies.Count(e => e.Cls == "ELITE") == elites, $"seed {seed} m{n} {kind}: the pod changes the headcount"); Must(with.Hvt?.Name == off.Hvt?.Name && with.Hvt?.PodId == off.Hvt?.PodId, $"seed {seed} m{n} {kind}: the HVT was {off.Hvt?.Name}, is {with.Hvt?.Name}");
                if (pod.Count > 0) { Must(pod.Select(e => e.PodId).Distinct().Count() == 1 && pod.Count >= 2 && !pod.Contains(with.Hvt), $"seed {seed} m{n} {kind}: {pod.Count} in {pod.Select(e => e.PodId).Distinct().Count()} pods, hvt {with.Hvt?.Name} {with.Objective} of {with.Enemies.Count}"); Must(with.Enemies.Count(e => e.Cls == "BOMBARD") <= 1 || kind != AnswerKind.Battery, "two guns"); }
                if (pod.Count > 0 && kind == AnswerKind.Wall) { var sh = pod.Find(e => e.HasShieldArc); Must(pod.All(e => with.Grid.Near(sh.X, sh.Y, e.X, e.Y, WallReach)), $"seed {seed} m{n}: the wall is not by its shield"); }
            }
            Must(held >= asked - 2, $"{held} of {asked} missions hold what was asked");
            Answers.On = true; Answers.Forced = AnswerKind.None; Unit Raw(int pod, int hp, int x) { var e = Mission.Hostile("R", "GRUNT", WeaponKind.Rifle, hp, 60, 6, x, 5); e.PodId = pod; return e; }
            var small = new List<Unit> { Raw(0, 5, 1), Raw(1, 20, 2), Raw(1, 5, 3) }; Answers.Pending = new[] { AnswerKind.Pack }; Answers.Compose(small, 0, 0, true); Must(small.All(e => e.Answer == AnswerKind.None), "the HVT's own pod is recast when no other will do");
            Answers.Pending = new[] { AnswerKind.Pack }; Answers.Compose(small, 0, 0, false); Must(small.Count(e => e.Answer == AnswerKind.Pack) == 2, "without an HVT it is not");
            // ── the bump ──
            Must(Answers.Growth(1) == 0 && Answers.Growth(2) == 1 && Answers.Growth(6) == 2, "the growth is not capped"); Answers.StatBump = true; Must(Answers.Growth(6) == 5, "SIGHTLINE_STATBUMP does not restore it"); Answers.StatBump = false;
        }
        catch (Exception ex) { fails.Add("threw " + ex); }
        finally { Answers.On = on0; Answers.StatBump = bump0; Answers.Forced = forced0; AiFog = fog0; BoardCurve = curve0; Vision.Enabled = vis0; Cfg.SetBoard(w0, h0, t0); Combat.EndMission(null); Util.Reseed(0); }
        return fails.Count == 0 ? $"ANSWERTEST: PASS [{legs} checks]" : "ANSWERTEST: FAIL\n  " + string.Join("\n  ", fails.Distinct().Take(30));
    }
}
