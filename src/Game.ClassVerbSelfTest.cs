using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_CLASSVERBTEST: second verbs and capstones. The rules every one of them obeys (button, key
    /// twice, Esc, cooldown or charge, nothing in the fog given away, SIGHTLINE_UPOFF), then what each does.
    public static string ClassVerbSelfTest()
    {
        var fails = new List<string>(); int legs = 0;
        void Must(bool ok, string what) { legs++; if (!ok) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, vis0 = Vision.Enabled;
        Game g = null; Unit u = null;
        Unit Foe(int x, int y, int hp = 30, bool active = true)
        {
            var e = new Unit { Name = "F" + g.Enemies.Count, Cls = "SOLDIER", Team = Team.Enemy, X = x, Y = y, Hp = hp, MaxHp = hp, Aim = 65, Mobility = 6, Weapon = Weapon.Make(WeaponKind.Rifle), Ammo = 4, PodId = active ? 1 : 2,
                                Alert = active ? AlertLevel.Alert : AlertLevel.Unaware };
            e.SyncPos(); g.Enemies.Add(e); return e;
        }
        Unit Mate(string cls, int x, int y, UpId up = UpId.None)
        {
            var p = new Unit { Name = "P" + g.Players.Count, Cls = cls, Team = Team.Player, X = x, Y = y, Hp = 9, MaxHp = 9, Aim = 70, Mobility = 6, Weapon = Weapon.Make(Weapon.ArmoryOptions(cls)[0]), Rank = 7 };
            p.Ammo = p.Weapon.Clip; p.SyncPos(); if (up != UpId.None) p.Ups.Add(up);
            p.BeginTurn(); g.Players.Add(p); return p;
        }
        // a bare 18x11 floor, one soldier of the class at (5,5)
        void Scene(UpId up)
        {
            Upgrades.ClearOff(); Vision.Enabled = false; Util.Reseed(4242);
            g = new Game { NoPersist = true }; g.StartMission(3);
            g._anims.Clear(); g.Players.Clear(); g.Enemies.Clear(); g.EvacZone.Clear(); g.Objective = Objective.Eliminate; g.Vip = null; g.TutStep = -1; g._tutPending = false;
            g.SquadConcealed = false; g.CachePresent = false; g._refundedThisTurn.Clear();
            for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) { g.Grid.Tiles[x, y] = TileType.Floor; g.Grid.CoverHp[x, y] = 0; g.Grid.Height[x, y] = 0; g.Grid.Barrel[x, y] = false; g.Grid.Fire[x, y] = 0; g.Grid.Smoke[x, y] = 0; }
            g.Grid.ClearGround(); g.Grid.ClearLevels(); g.Grid.ClearEdges();
            u = Mate(Upgrades.Of(up).Classes, 5, 5, up); g.Selected = u; g.Phase = Phase.PlayerTurn;
            Combat.AllUnits = new Both(g); g.RecomputeMoveCost();
        }
        void Play() { for (int i = 0; i < 4000 && g._anims.Count > 0; i++) { var a = g._anims[0]; if (!a.Started) { a.Started = true; a.OnStart(g); } if (a.Update(g, 1f / 60f) && g._anims.Count > 0 && g._anims[0] == a) g._anims.RemoveAt(0); } g._anims.Clear(); }
        string Slot() => Upgrades.Of(u.Verb2 != UpId.None ? u.Verb2 : u.Capstone).Kind == UpKind.Verb ? "verb2" : "capstone";
        void Use(int x, int y) { g.ClearModes(); g.DoAction(Slot()); if (g.Arming == null) { Play(); return; } g.CommitVerb(x, y); Play(); }
        // something each verb takes, at a tile returned; the general legs below need one of each
        (int x, int y) Stage(UpId id) { Scene(id); return StageVerb(g, u, id); }
        try
        {
            BoardCurve = false; Cfg.SetBoard(18, 11, Cfg.HomeTile);
            foreach (var row in Upgrades.All.Where(r => r.Kind is UpKind.Verb or UpKind.Capstone))
            {
                string n = row.Name; bool cap = row.Kind == UpKind.Capstone;
                var v = VerbOf(row.Id);
                if (v == null || (cap ? row.Cd != 0 : row.Cd < 1)) { fails.Add($"{n}: no button, or a bad cooldown"); continue; }
                var (tx, ty) = Stage(row.Id);
                Must(g.VerbTakes(v, u, tx, ty), $"{n}: the stage has no target");
                Must(Hud.ProbeActionBar(g).Any(b => b.Id == v.Slot && b.Enabled), $"{n}: no live button");
                // armed and put away again costs nothing
                if (v.Once != null) u.FiredThisTurn = true;       // with nothing to lose by it the first press does it: see RUN & GUN below
                string before = Dump(g); g.DoAction(v.Slot); g.AimVerbAt(tx, ty, true);
                Must(g.Arming == v && g.TgtOk, $"{n}: its key does not arm it");
                Must(v.Hint(g, u).Length is > 20 and <= 92, $"{n}: hint of {v.Hint(g, u).Length}");
                v.Marks?.Invoke(g, u, tx, ty).ToList(); v.Tiles?.Invoke(g, u, tx, ty).ToList(); v.Walls?.Invoke(g, u, tx, ty).ToList();
                g.ClearModes(); Must(Dump(g) == before, $"{n}: looking at it changed the board: {Differs(before, Dump(g))}");
                // the order, once
                int acts = u.ActionsLeft; Use(tx, ty);
                Must(cap ? u.CapUsed : u.VerbCd == row.Cd, $"{n}: used and not spent");
                Must(!g.VerbReady(u, row.Id) && !v.Can(g, u), $"{n}: can be used twice");
                Must(!Hud.ProbeActionBar(g).Any(b => b.Id == v.Slot && b.Enabled), $"{n}: a spent button is live");
                g.LastRefusal = null; g.DoAction(v.Slot); Must(g.Arming == null && g.LastRefusal != null && g.WhyNoButton(v.Slot, u) == g.LastRefusal, $"{n}: a spent key says nothing");
                if (!cap) { for (int i = 1; i < row.Cd; i++) u.BeginTurn(); Must(u.VerbCd == 1, $"{n}: cooldown {u.VerbCd} a turn early"); u.BeginTurn(); Must(g.VerbReady(u, row.Id), $"{n}: never ready again"); }
                else { u.BeginTurn(); Must(!g.VerbReady(u, row.Id), $"{n}: a capstone came back"); u.ResetVerbs(); Must(g.VerbReady(u, row.Id), $"{n}: not back for the next mission"); }
                // switched off it is owned, shown and dead
                (tx, ty) = Stage(row.Id); Upgrades.SetOff($"{row.Kind}:{row.Code}"); before = Dump(g); Use(tx, ty);
                Must(Dump(g) == before && !v.Can(g, u), $"{n}: works while switched off"); Upgrades.ClearOff();
                // a bot's price is a read
                (tx, ty) = Stage(row.Id); if (g.Enemies.Count == 0) Foe(9, 5); Mate("GUNNER", 5, 7); before = Dump(g); int priced = 0;
                g.PriceClassVerb(row.Id, u, g.Players.ToList(), g.BotTiles(u, out float duck), duck, (_, _, _, _, _) => priced++);
                Must(Dump(g) == before, $"{n}: pricing it changed the board: {Differs(before, Dump(g))}");
                // no hostile the picture hides may change what the verb says
                (tx, ty) = Stage(row.Id); Vision.Enabled = true; Vision.Refresh(g.Grid, g.Players); g.RefreshContacts();
                string Says() { g.Selected = u; return $"{v.Can(g, u)} {v.Hint(g, u)} " + string.Join(";", Enumerable.Range(0, g.Grid.W * g.Grid.H).Select(i => (x: i % g.Grid.W, y: i / g.Grid.W)).Select(t => !g.VerbTakes(v, u, t.x, t.y) ? "-"
                    : string.Join(",", v.Marks?.Invoke(g, u, t.x, t.y).Select(m => m.who.Name + m.say) ?? Array.Empty<string>()))); }
                string open = Says(); Unit ghost = null;
                foreach (var (hx, hy) in new[] { (7, 6), (6, 6), (8, 5) })
                {
                    if (!g.Grid.IsFloor(hx, hy) || g.UnitAt(hx, hy) != null) continue;
                    ghost = Foe(hx, hy); Vision.Contacts.Remove(ghost); ghost.X = hx; Vision.Tile = new byte[g.Grid.W, g.Grid.H];
                    Must(!Vision.Shows(ghost), $"{n}: the stage shows the hidden foe");
                    var shown = g.Enemies.Where(e => e != ghost).ToList(); foreach (var e in shown) Vision.Contacts.Add(e);
                    string with = Says(); g.Enemies.Remove(ghost); string without = Says();
                    Must(with == without, $"{n}: a hidden foe at {hx},{hy} shows in its preview");
                }
                Vision.Enabled = false;
            }
            // ── BREACH ──
            Scene(UpId.Breach); g.Grid.SetEdgeV(7, 5, EdgeKind.High); g.Grid.SetEdgeH(7, 5, EdgeKind.Low); g.Grid.Tiles[7, 5] = TileType.HighCover; g.Grid.ResetCoverHp(); g.Grid.ResetEdgeHp();
            var f1 = Foe(8, 5); f1.OnOverwatch = true; var f2 = Foe(9, 5); f2.OnOverwatch = true; var far = Mate("GUNNER", 5, 7);
            Must(g.BreachOk(u, 7, 5) && !g.BreachOk(u, 6, 6) && !g.BreachOk(u, 10, 5), "BREACH: reach or target rule");
            Use(7, 5);
            Must(g.Grid.IsFloor(7, 5) && g.Grid.EdgeVAt(7, 5) == EdgeKind.None && g.Grid.EdgeHAt(7, 5) == EdgeKind.None, "BREACH: something still stands");
            Must(!f1.OnOverwatch && f1.HasStatus(StatusKind.Disoriented) && f2.OnOverwatch && !f2.HasStatus(StatusKind.Disoriented), "BREACH: dazed the wrong hostiles");
            Must(u.ActionsLeft == 1 && !u.FiredThisTurn && g.Grid.HasLineOfSight(5, 5, 9, 5), "BREACH: cost, or no way through");
            // ── RUN & GUN ──
            Scene(UpId.RunAndGun); f1 = Foe(9, 5); g.ClearModes(); g.DoAction("verb2"); Must(g.Arming == null && u.ActionsLeft == 3, $"RUN & GUN: one press leaves {u.ActionsLeft} actions, armed {g.Arming != null}"); Play();
            Must(g.Fx.Texts.Any(f => f.Text.Contains("3 ACTIONS, ONE SHOT")), "RUN & GUN: does not say what it gave");
            Must(u.ActionsLeft == 3 && g.CanTarget(u, f1), "RUN & GUN: no third action");
            g.IssueShoot(f1); Play(); Must(u.ActionsLeft == 2 && !g.CanTarget(u, f1) && u.CanAct, "RUN & GUN: a second shot");
            Must(!RefundKill(g, u), "RUN & GUN: a second bonus action in one turn");
            // ── FLUSH ──
            Scene(UpId.Flush); f1 = Foe(8, 5); f1.OnOverwatch = true; far = Mate("GUNNER", 10, 9); far.OnOverwatch = true; int hp0 = f1.Hp, am = u.Ammo, wam = far.Ammo;
            Must(g.FlushMarks(u, f1).Any(m => m.Item1 == far && m.Item2 == "FIRES"), "FLUSH: the preview does not name the watcher");
            var way = g.FleePath(5, 5, f1, true); Use(8, 5);
            Must((f1.X, f1.Y) == way[^1] && Util.TileDist(5, 5, f1.X, f1.Y) > 4.5f, $"FLUSH: it ran to {f1.X},{f1.Y}");
            Must(!f1.OnOverwatch && u.Ammo == am - 1 && u.FiredThisTurn && u.ActionsLeft == 1, "FLUSH: cost, or its watch held");
            Must(far.Ammo == wam - 1 && far.ReactedThisTurn && f1.Hp <= hp0, "FLUSH: no reaction fire on the run");
            Scene(UpId.Flush); f1 = Foe(8, 5); hp0 = f1.Hp; Use(8, 5); Must(f1.Hp == hp0, "FLUSH: the burst itself hurt");
            f1 = Foe(6, 5, active: false); u.ResetVerbs(); u.BeginTurn(); Must(!g.FlushOk(u, f1), "FLUSH: takes a hostile that does not know yet");
            // ── SHADOW ──
            Scene(UpId.Shadow); f1 = Foe(10, 5); f2 = Foe(5, 9); Must(g.CanTarget(f1, u), "SHADOW: vacuous"); Use(5, 5);
            Must(u.Shadowed == 2 && !g.CanTarget(f1, u) && !g.CanTarget(f2, u), "SHADOW: still a target");
            g.EnemyObserve(); Must(!g.Mind(1).InSight.Contains(u), "SHADOW: still in sight");
            Must(Combat.ComputeOdds(g.Grid, u, f1).Ambush, "SHADOW: no ambush");
            f2.Y = 7; Must(g.CanTarget(f2, u), "SHADOW: unseen at two tiles"); g.EnemyObserve(); Must(u.Shadowed == 0 && g.Mind(1).InSight.Contains(u), "SHADOW: walked past");
            g.Enemies.Remove(f2); u.Shadowed = 2; u.BeginTurn(); Must(u.Shadowed == 1, "SHADOW: gone after a turn"); g.IssueShoot(f1); Play(); Must(u.Shadowed == 0, "SHADOW: a shot keeps it");
            u.Shadowed = 2; u.BeginTurn(); u.BeginTurn(); Must(u.Shadowed == 0, "SHADOW: for ever");
            // ── PIERCE ──
            Scene(UpId.Pierce); g.Grid.SetEdgeV(8, 5, EdgeKind.High); f1 = Foe(9, 5); f2 = Foe(12, 5); var off = Foe(12, 7); u.Aim = 300; am = u.Ammo;
            Must(!g.CanTarget(u, f1) && g.PierceOk(u, f1), "PIERCE: the wall stops it");
            Must(VerbRow("pierce").Marks(g, u, 9, 5).Count() == 2 && g.PierceOdds(u, f1).CoverLevel == 0, "PIERCE: preview");
            Use(9, 5); Must(f1.Hp < 30 && f2.Hp < 30 && off.Hp == 30 && u.Ammo == am - 1 && u.ActionsLeft == 1 && u.FiredThisTurn && !u.Piercing, $"PIERCE: {f1.Hp} {f2.Hp} {off.Hp}");
            // ── KILL LANE ──
            Scene(UpId.KillLane); u.Aim = 300; f1 = Foe(10, 5, 60); am = u.Ammo; Use(10, 5);
            Must(u.OnOverwatch && u.OwFocused && u.ActionsLeft == 0, "KILL LANE: no watch"); g.Phase = Phase.EnemyTurn;
            g.EnqueuePath(f1, new List<(int, int)> { (10, 4), (10, 5), (10, 6) }, Team.Enemy); Play();
            Must(u.Ammo == am - 2 && !u.OnOverwatch, $"KILL LANE: fired {am - u.Ammo} times");
            Scene(UpId.KillLane); u.Aim = 300; f1 = Foe(5, 9, 60); am = u.Ammo; Use(10, 5); g.Phase = Phase.EnemyTurn; g.EnqueuePath(f1, new List<(int, int)> { (5, 10), (4, 10) }, Team.Enemy); Play();
            Must(u.Ammo == am, "KILL LANE: fired outside the lane"); u.BeginTurn(); Must(u.ExtraReacts == 0 && !u.LaneAim, "KILL LANE: carries over");
            Scene(UpId.KillLane); Use(10, 5); u.ActionsLeft = 1; g.DoOverwatch(); Must(u.OnOverwatch && u.ExtraReacts == 0 && !u.LaneAim && !u.OwFocused, "KILL LANE: a SURGE and a plain overwatch keep the lane");
            // ── SWEEP ──
            Scene(UpId.Sweep); u.Aim = 300; f1 = Foe(9, 5); f2 = Foe(10, 7); off = Foe(5, 9); var past = Foe(17, 8); am = u.Ammo;
            Must(VerbRow("sweep").Marks(g, u, 9, 5).Select(m => m.who).ToHashSet().SetEquals(new[] { f1, f2 }), "SWEEP: preview"); Use(9, 5);
            Must(f1.Hp < 30 && f2.Hp < 30 && off.Hp == 30 && past.Hp == 30 && u.Ammo == am - SweepRounds && u.ActionsLeft == 1 && u.FiredThisTurn, "SWEEP: hit the wrong people, or the wrong price");
            Scene(UpId.Sweep); u.Aim = 300; for (int i = 0; i < 6; i++) Foe(9 + i % 2, 3 + i); Use(9, 5); Must(g.Enemies.Count(e => e.Hp < 30) == SweepShots, "SWEEP: more or fewer than four");
            // ── DIG IN ──
            Scene(UpId.DigIn); f1 = Foe(10, 5); var by = Mate("RANGER", 6, 6); far = Mate("RANGER", 8, 5); Use(5, 5);
            ShotOdds O(Unit d) => Combat.ComputeOdds(g.Grid, f1, d);
            Must(u.DugIn && u.OnOverwatch && u.ActionsLeft == 0 && O(u).CoverLevel == 1 && !O(u).Flanked && O(by).CoverLevel == 1 && O(far).CoverLevel == 0, "DIG IN: cover on the wrong people");
            Must(Combat.HardenedReduce(u, 6, false, false) == 4 && Combat.HardenedReduce(by, 6, false, false) == 6, "DIG IN: armour"); u.Armor = 3; Must(Combat.HardenedReduce(u, 8, false, false) <= 4 && Combat.HardenedReduce(u, 9, false, false) == 5, "DIG IN: armour cap"); u.Armor = 0;
            u.BeginTurn(); Must(u.DugIn, "DIG IN: gone by itself"); g.EnqueuePath(u, new List<(int, int)> { (5, 4) }, Team.Player); Play(); Must(!u.DugIn && O(by).CoverLevel == 0, "DIG IN: walks along");
            // ── no silent refusals: every verb that takes somebody says why it does not take this one, and stays in hand ──
            string Hears(string id, int x, int y) { g.LastRefusal = null; g.ArmAt(id, x, y); g.CommitVerb(x, y); string said = g.LastRefusal; if (g.Arming?.Id != id) said = $"put away ({said})"; g.ClearModes(); return said; }
            void Refused(string id, int x, int y, string word) => Must(Hears(id, x, y) == word, $"{id} at ({x},{y}): said '{g.LastRefusal}', not '{word}'");
            Scene(UpId.Surge); by = Mate("RANGER", 6, 5); far = Mate("RANGER", 8, 8); f1 = Foe(5, 4);
            Refused("surge", 8, 8, $"{far.Name} IS NOT BESIDE YOU"); Refused("surge", 5, 4, "SQUADMATES ONLY"); Refused("surge", 5, 5, "NOT ON YOURSELF");
            by.Downed = true; Refused("surge", 6, 5, $"{by.Name} IS DOWN"); by.Downed = false; g._refundedThisTurn.Add(by); Refused("surge", 6, 5, $"{by.Name} HAD AN EXTRA ACTION THIS TURN"); g._refundedThisTurn.Clear();
            Hill(6, 17, 0, 10, 2); Refused("surge", 6, 5, "ON ANOTHER LEVEL");
            g.ArmAt("surge", 12, 5); g.LastRefusal = null; g.CommitVerb(12, 5); Must(g.Arming == null && g.LastRefusal == null, "SURGE: a click on empty ground does not put it away");
            Vision.Enabled = true; f2 = Foe(17, 10); Vision.Refresh(g.Grid, g.Players); if (!Vision.Shows(f2)) { g.ArmAt("surge", 17, 10); g.LastRefusal = null; g.CommitVerb(17, 10); Must(g.LastRefusal == null, "SURGE: the refusal names a hostile nobody sees"); } Vision.Enabled = false;
            Scene(UpId.Flush); f1 = Foe(13, 5); f2 = Foe(8, 5, active: false); Refused("flush", 13, 5, $"TOO FAR: WITHIN {MathF.Min(FlushRange, u.Weapon.MaxRange):0.#}"); Refused("flush", 8, 5, "NOT ALERT: IT DOES NOT RUN");
            Scene(UpId.Sweep); f1 = Foe(9, 5); Refused("sweep", 2, 5, "NOBODY YOU CAN SEE THAT WAY");
            Scene(UpId.Breach); Refused("breach", 6, 5, "NO COVER OR WALL TO BLOW THERE");
            Scene(UpId.Pierce); f1 = Foe(9, 5); for (int y = 0; y < 11; y++) g.Grid.Tiles[7, y] = TileType.HighCover; g.LastRefusal = null; if (Hears("mark", 9, 5) == null) Must(false, "MARK: a foe behind a wall is refused in silence");
            foreach (var row in TargetVerbs.Where(r => r.At is Aimed.Foe or Aimed.Ally))
            {
                Scene(row.Up == UpId.None ? UpId.Pierce : row.Up); Foe(17, 0); Mate("RANGER", 0, 10); u.Grenades = 1;
                foreach (var (x, y) in new[] { (17, 0), (0, 10), (5, 5) }) if (!g.VerbTakes(row, u, x, y)) Must(Hears(row.Id, x, y) is { Length: > 0 } t && !t.StartsWith("put") && t.Length <= 40, $"{row.Id}: a refused target at ({x},{y}) hears '{g.LastRefusal}'");
            }
            // ── SURGE ──
            Scene(UpId.Surge); f1 = Foe(9, 5); by = Mate("RANGER", 6, 5); far = Mate("RANGER", 8, 8); by.ActionsLeft = 0; by.FiredThisTurn = true; by.ThrewThisTurn = true;
            foreach (int left in new[] { 0, 3 }) { by.Ammo = left; g.ArmAt("surge", by.X, by.Y); Must(VerbRow("surge").Marks(g, u, by.X, by.Y).Any(k => k.Item2.Contains("GUN EMPTY")) == (left == 0), $"SURGE: a mate with {left} rounds, and the mark says nothing of it, or a lie"); } g.ClearModes();
            Must(!g.SurgeOk(u, far) && !g.SurgeOk(u, u), "SURGE: reach"); Use(6, 5);
            Must(by.ActionsLeft == 1 && g.CanTarget(by, f1) && u.ActionsLeft == 1, "SURGE: no fresh action");
            u.ResetVerbs(); Must(!g.SurgeOk(u, by) && !RefundKill(g, by), "SURGE: two bonus actions in one turn");
            // ── SCAN PULSE ──
            Scene(UpId.ScanPulse); f1 = Foe(12, 5); f2 = Foe(16, 5); f1.OnOverwatch = f2.OnOverwatch = true; g.Grid.Tiles[8, 5] = TileType.HighCover;
            int aim0 = Combat.ComputeOdds(g.Grid, u, f1).HitChance; Vision.Enabled = true; Vision.Tile = new byte[g.Grid.W, g.Grid.H]; g.RefreshContacts(); Vision.Contacts.Remove(f1);
            Must(!Vision.Shows(f1), "SCAN PULSE: vacuous"); g.SquadConcealed = true; Use(5, 5);
            Must(Vision.Shows(f1) && !f1.OnOverwatch && f2.OnOverwatch && g.SquadConcealed, "SCAN PULSE: did not find it, or found too much");
            Must(Combat.ComputeOdds(g.Grid, u, f1).HitChance == aim0 + Combat.ScanAim, "SCAN PULSE: aim"); Vision.Enabled = false; g.SquadConcealed = false;
            g.TickScans(); Must(f1.Scanned == 1, "SCAN PULSE: one turn"); g.TickScans(); Must(f1.Scanned == 0, "SCAN PULSE: for ever");
            // ── FURY ──
            Scene(UpId.Fury); u.Aim = 300; u.Ammo = 9; for (int i = 0; i < 5; i++) Foe(8, 3 + i, 1); var row5 = g.Enemies.ToList(); Use(5, 5);
            Must(u.Fury == 3 && u.ActionsLeft == 2 && !RefundKill(g, u), "FURY: not free, or it stacks with a refund");
            for (int i = 0; i < 5; i++) { while (row5[i].Alive && g.CanTarget(u, row5[i]) && u.CanAct) { int sd = 0; do Util.Reseed(++sd); while (Util.Rng.NextDouble() > 0.5); Util.Reseed(sd); g.IssueShoot(row5[i]); Play(); } if (i == 2) Must(u.ActionsLeft == 2 && u.Fury == 0 && !u.FiredThisTurn, $"FURY: after three kills {u.ActionsLeft} actions, {u.Fury} left"); }
            Must(u.ActionsLeft == 0 && !row5[4].Alive, $"FURY: after five kills {u.ActionsLeft} actions");
            u.Fury = 2; u.BeginTurn(); Must(u.Fury == 0, "FURY: carries over");
            // ── SCYTHE ──
            Scene(UpId.Scythe); u.Aim = 300; u.Ammo = 4; u.Mobility = 6; f1 = Foe(7, 6); f2 = Foe(9, 4); off = Foe(10, 9); var f4 = Foe(11, 6); var f5 = Foe(12, 4); g.RecomputeMoveCost();
            var run = g.RunShots(u, g.ScythePath(u, 13, 5));
            Must(run.Count == 3 && run.Select(s => s.e).SequenceEqual(new[] { f1, f2, f4 }), $"SCYTHE: aims at {string.Join(",", run.Select(s => s.e.Name))}");
            Use(13, 5); Must((u.X, u.Y) == (13, 5) && u.ActionsLeft == 0 && u.Ammo == 1, $"SCYTHE: ended at {u.X},{u.Y} with {u.Ammo}");
            Must(f1.Hp < 30 && f2.Hp < 30 && f4.Hp < 30 && off.Hp == 30 && f5.Hp == 30, "SCYTHE: hit the wrong foes");
            Scene(UpId.Scythe); u.Ammo = 4; f1 = Foe(10, 5); f1.OnOverwatch = true; f1.Aim = u.Aim = 300; u.Hp = 1; f2 = Foe(8, 6); g.RecomputeMoveCost(); Use(13, 5);
            Must(u.X < 13 && f2.Hp == 30 && u.Ammo == 4, $"SCYTHE: a felled runner at {u.X} fired {4 - u.Ammo}");
            // ── CERTAIN SHOT ──
            Scene(UpId.CertainShot); u.Aim = -200; g.Grid.SetEdgeV(8, 5, EdgeKind.High); f1 = Foe(17, 5, 60); f1.Armor = 2; u.Weapon = Weapon.Make(WeaponKind.Shotgun); u.Ammo = 7; int sure = g.CertainDamage(u, f1); am = u.Ammo;
            Must(Util.TileDist(5, 5, 17, 5) > u.Weapon.MaxRange && !g.CanTarget(u, f1) && g.CertainOk(u, f1) && sure == (int)MathF.Ceiling(Combat.ComputeOdds(g.Grid, u, f1).DmgMax * 1.5f) - 1, $"CERTAIN SHOT: {sure} through armour 2");
            for (int i = 0; i < 6; i++) { f1.Hp = 60; u.ResetVerbs(); u.BeginTurn(); Util.Reseed(50 + i); Use(17, 5); Must(f1.Hp == 60 - sure, $"CERTAIN SHOT: did {60 - f1.Hp}, said {sure}"); }
            Must(u.ActionsLeft == 0 && u.Ammo == am - 6, "CERTAIN SHOT: cost");
            // ── FINAL FIRE ──
            Scene(UpId.FinalFire); u.Ammo = 0; f1 = Foe(10, 5, 90); f2 = Foe(10, 7, 90); Use(5, 5); int clip = u.Weapon.Clip;
            Must(u.Ammo == clip && u.OnOverwatch && u.ExtraReacts == clip - 1 && u.ActionsLeft == 0, "FINAL FIRE: not loaded, or no watch"); g.Phase = Phase.EnemyTurn;
            for (int i = 0; i < clip + 2; i++) { var m = i % 2 == 0 ? f1 : f2; m.X = m.X == 10 ? 9 : 10; g.OnUnitEnteredTile(m); Play(); if (i < clip) Must(u.Ammo == clip - 1 - i, $"FINAL FIRE: {u.Ammo} rounds after move {i + 1}"); }
            Must(u.Ammo == 0 && !u.OnOverwatch, "FINAL FIRE: fires on an empty clip"); u.BeginTurn(); Must(u.ExtraReacts == 0, "FINAL FIRE: carries over");
            // ── MASS TRIAGE ──
            Scene(UpId.MassTriage); by = Mate("RANGER", 7, 5); far = Mate("GUNNER", 11, 5); var body = Mate("ASSAULT", 5, 8); u.Hp = 8; by.Hp = 2; far.Hp = 2; body.Hp = 0; body.Downed = true; body.DownedTurns = 1; Use(5, 5);
            Must(u.Hp == 9 && by.Hp == 5 && far.Hp == 2, $"MASS TRIAGE: healed to {u.Hp}, {by.Hp}, {far.Hp}");
            Must(!body.Downed && body.Hp == 3 && body.ActionsLeft == 0 && body.Alive && u.ActionsLeft == 1, "MASS TRIAGE: the downed stay down, or act at once");
            Scene(UpId.MassTriage); Mate("RANGER", 7, 5); Must(!VerbRow("triage").Can(g, u), "MASS TRIAGE: offered to a healthy squad");
            // ── RAISED GROUND (docs/DESIGN.md §6.7) ──
            void Hill(int x0, int x1, int y0, int y1, int h) { g.Grid.Levels = true; for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) g.Grid.Height[x, y] = h; g.RecomputeMoveCost(); }
            Scene(UpId.Breach); Hill(8, 17, 0, 10, 2); f1 = Foe(8, 5); f2 = Foe(7, 6); g.Grid.Tiles[8, 4] = g.Grid.Tiles[7, 5] = TileType.LowCover; g.Grid.ResetCoverHp();
            Must(!g.BreachOk(u, 8, 4) && g.BreachOk(u, 7, 5), "BREACH: thrown up two levels"); Must(!VerbRow("breach").Marks(g, u, 7, 5).Any(m => m.who == f1), "BREACH: marks a foe two levels up");
            Use(7, 5); Must(f2.HasStatus(StatusKind.Disoriented) && !f1.HasStatus(StatusKind.Disoriented), "BREACH: the blast climbs two levels");
            Scene(UpId.Flush); Hill(9, 17, 0, 10, 1); f1 = Foe(8, 5); way = g.FleePath(5, 5, f1, true); Must(way.All(t => t.x <= 8), "FLUSH: runs up a step without a ramp");
            g.Grid.Ways[8, 5] = WayUp.RampE; way = g.FleePath(5, 5, f1, true); Must(way.Count > 0 && way[^1].x >= 9, "FLUSH: will not take the ramp"); Use(8, 5); Must((f1.X, f1.Y) == way[^1], "FLUSH: runs another way than shown");
            Scene(UpId.Flush); Hill(8, 17, 0, 10, 2); f1 = Foe(9, 5); Must(!g.FlushOk(u, f1), "FLUSH: takes a foe back from the edge");
            Scene(UpId.Shadow); Hill(7, 17, 0, 10, 2); Must(VerbRow("shadow").Covers(g, u, 7, 5) && !VerbRow("shadow").Covers(g, u, 8, 5), "SHADOW: the square and the sight differ");
            Scene(UpId.Pierce); u.Aim = 300; Hill(8, 9, 0, 10, 2); f1 = Foe(12, 5); Must(!g.PierceOk(u, f1), "PIERCE: goes through a hill");
            Scene(UpId.Pierce); u.Aim = 300; Hill(5, 17, 0, 10, 2); Hill(9, 17, 0, 10, 0); g.Grid.Height[5, 5] = 2; f1 = Foe(9, 5); f2 = Foe(7, 5); Must(g.PierceOk(u, f2) && !g.OnLine(u, 7, 5).Contains(f1), "PIERCE: hits a foe far under the line");
            Scene(UpId.Sweep); u.Aim = 300; Hill(10, 17, 0, 10, 2); f1 = Foe(12, 5); f2 = Foe(10, 5); Use(9, 5); Must(f1.Hp == 30 && f2.Hp < 30, "SWEEP: hits back from the edge, or not the edge");
            Scene(UpId.Sweep); Hill(0, 5, 0, 10, 2); g.Grid.Tiles[7, 5] = TileType.HighCover; f1 = Foe(9, 5); Must(g.InSweep(u, 1, 0).Contains(f1), "SWEEP: high cover two levels down blocks it");
            Scene(UpId.KillLane); u.Aim = 300; Hill(9, 17, 0, 10, 2); f1 = Foe(12, 5, 60); am = u.Ammo; Use(12, 5); g.Phase = Phase.EnemyTurn;
            g.EnqueuePath(f1, new List<(int, int)> { (12, 6) }, Team.Enemy); Play(); Must(u.Ammo == am, "KILL LANE: fires back from the edge");
            Scene(UpId.DigIn); Hill(6, 17, 0, 10, 2); f1 = Foe(5, 9); by = Mate("RANGER", 6, 5); far = Mate("RANGER", 4, 5); Must(!VerbRow("digin").Marks(g, u, 5, 5).Any(m => m.who == by), "DIG IN: promises cover two levels up"); Use(5, 5);
            Must(Combat.DugCover(g.Grid, far) && !Combat.DugCover(g.Grid, by), "DIG IN: covers a mate two levels up");
            Scene(UpId.DigIn); Hill(8, 17, 0, 10, 1); f1 = Foe(8, 5); Use(5, 5); Must(O(u).CoverLevel == 0, "DIG IN: a low bank stops fire from above"); f1.X = 7; Must(O(u).CoverLevel == 1, "DIG IN: vacuous");
            Scene(UpId.Surge); Hill(6, 17, 0, 10, 2); by = Mate("RANGER", 6, 5); by.ActionsLeft = 0; Must(!g.SurgeOk(u, by), "SURGE: reaches two levels up"); Hill(6, 17, 0, 10, 1); Must(g.SurgeOk(u, by), "SURGE: does not reach one level up");
            Scene(UpId.Scythe); u.Ammo = 4; Hill(9, 17, 0, 10, 1); f1 = Foe(11, 5); Must(g.ScythePath(u, 10, 5).Count == 0, "SCYTHE: climbs a step without a ramp");
            g.Grid.Ways[8, 5] = WayUp.RampE; g.RecomputeMoveCost(); Use(10, 5); Must((u.X, u.Y) == (10, 5) && u.Ammo == 3, $"SCYTHE: up the ramp to {u.X},{u.Y} with {u.Ammo}");
            Scene(UpId.Scythe); u.Ammo = 4; Hill(7, 17, 7, 10, 2); f1 = Foe(9, 8); Must(!g.RunShots(u, g.ScythePath(u, 9, 6)).Any(), "SCYTHE: aims back from the edge");
            Scene(UpId.FinalFire); Hill(9, 17, 0, 10, 2); f1 = Foe(12, 5); f2 = Foe(9, 5); var may = VerbRow("finalfire").Marks(g, u, 5, 5).Select(m => m.who).ToList(); Must(may.Contains(f2) && !may.Contains(f1), "FINAL FIRE: preview and sight differ");
            Scene(UpId.MassTriage); Hill(6, 17, 0, 10, 2); by = Mate("RANGER", 7, 5); far = Mate("RANGER", 4, 5); by.Hp = far.Hp = 2; Use(5, 5); Must(by.Hp == 2 && far.Hp == 5, "MASS TRIAGE: reaches two levels up");
            // ── WHAT IS SAID BEFORE THE CLICK is what happens ──
            string Mark(Unit who, int x, int y) => VerbRow("grenade").Marks(g, u, x, y).Where(m => m.who == who).Select(m => m.say).FirstOrDefault();
            for (int lift = 0; lift <= 2; lift++)
            {   // a frag beside a raised roof: hit one level up, missed two levels up; a comrade in the square is named as well
                Scene(UpId.Breach); Hill(9, 17, 0, 10, lift); f1 = Foe(9, 5); f2 = Foe(8, 6); by = Mate("RANGER", 8, 4); u.Grenades = 1; string up = Mark(f1, 8, 5);
                Must(up?.Contains("MISSED") == (lift == 2) && Mark(f2, 8, 5) == "3-5 OF 30 HP" && Mark(by, 8, 5) == "3-5 OF 9 HP" && Mark(u, 8, 5) == null, $"FRAG: preview at {lift} levels: {up}, {Mark(f2, 8, 5)}, {Mark(by, 8, 5)}");
                g.ArmVerb("grenade"); g.AimVerbAt(9, 6, true); Must(!g.TgtOk || !g.HitsNobody(), "FRAG: says nobody is hit"); g.ClearModes();
                g.IssueGrenade(8, 5); Play(); Must((f1.Hp < 30) == (lift < 2) && f2.Hp < 30 && by.Hp < 9, $"FRAG: hits others than shown at {lift} levels");
            }
            Scene(UpId.Breach); Hill(8, 17, 0, 10, 2); f1 = Foe(8, 5); u.Grenades = 1; g.ArmVerb("grenade"); g.AimVerbAt(7, 5, true); Must(g.HitsNobody() && g.Arming.Hint(g, u).Contains("NOBODY"), $"FRAG: a throw that hits nobody is not called one: {g.Arming?.Hint(g, u)}");
            // a grey FIRE has a reason, and a hostile that cannot be shot too
            Scene(UpId.RunAndGun); f1 = Foe(9, 5); Must(g.WhyNoFire(u) == null && g.WhyNoShot(u, f1) == null, "NO SHOT: a reason for a good shot"); g.IssueShoot(f1); Play();
            Must(VerbRow("rungun").Hint(g, u).Contains("NO MORE SHOTS") && VerbRow("rungun").Marks(g, u, 5, 5).First().say.Contains("NO SHOT"), "RUN & GUN: does not say that the shot is gone");
            Use(5, 5); Must(u.CanAct && !g.CanTarget(u, f1) && g.WhyNoFire(u)?.Contains("ONE SHOT A TURN") == true && g.WhyNoShot(u, f1) == g.WhyNoFire(u), $"RUN & GUN: grey without a reason: {g.WhyNoFire(u)}");
            Scene(UpId.RunAndGun); f1 = Foe(17, 5); if (g.CanTarget(u, f1)) f1.X = 5 + (int)u.Weapon.MaxRange + 1; Must(!g.CanTarget(u, f1) && g.WhyNoShot(u, f1)?.StartsWith("OUT OF RANGE") == true && g.MoveRefusal(f1.X, 5)?.StartsWith("NO SHOT: OUT OF RANGE") == true, $"NO SHOT: out of range says {g.WhyNoShot(u, f1)}");
            Scene(UpId.RunAndGun); f1 = Foe(9, 5); u.Ammo = 0; Must(g.WhyNoShot(u, f1) == "RELOAD FIRST", "NO SHOT: an empty gun"); { int fx = f1.X; f1.X = g.Grid.W - 1; float mr = Util.TileDist(u.X, u.Y, f1.X, f1.Y); Must(mr <= u.Weapon.MaxRange || g.WhyNoShot(u, f1) is { } both && both.Contains("OUT OF RANGE") && both.Contains("EMPTY"), $"NO SHOT: an empty gun and too far: '{g.WhyNoShot(u, f1)}'"); f1.X = fx; } u.Ammo = 2; u.ThrewThisTurn = true; Must(g.WhyNoFire(u)?.StartsWith("THREW") == true, "NO SHOT: after a throw");
            // the number at the pointer is the number rolled: the shot that breaks concealment too
            foreach (bool hidden in new[] { false, true })
            {
                Scene(UpId.RunAndGun); u.Aim = 50; f1 = Foe(12, 5, active: false); g.SquadConcealed = hidden; int shown = g.OddsWithReasons(u, f1).HitChance; bool named = g.HoverLines.Any(l => l.Label == "AMBUSH");
                g.IssueShoot(f1); int rolled = g._anims.OfType<ShotAnim>().First().Res.Rolled; Must(shown == rolled && named == hidden && !u.FiredFromConcealment, $"HOVER: {shown}% shown, {rolled}% rolled, hidden {hidden}, ambush named {named}"); g._anims.Clear();
            }
            // deaths without a shot get their line, and one nobody saw gets none
            foreach (bool seen in new[] { true, false })
            {
                Scene(UpId.Breach); f1 = Foe(8, 5, 1); f2 = Foe(12, 9, 1); Vision.Enabled = !seen; if (!seen) { for (int x = 7; x <= 9; x++) for (int y = 0; y < 11; y++) if (x == 7) g.Grid.Tiles[x, y] = TileType.HighCover; Vision.Refresh(g.Grid, g.Players); }
                if (Vision.Shows(f1) != seen) { Must(false, $"LOG: staged seen {seen}"); continue; } int lines = Stats.CombatLog.Count(l => l.Text.Contains(" KILL "));
                g._anims.Add(new GrenadeAnim(u, 8, 5)); Play(); g.EnvDamage(f2, 3, "BLEED", Pal.Foe); Vision.Enabled = false;
                int more = Stats.CombatLog.Count(l => l.Text.Contains(" KILL ")) - lines; Must(!f1.Alive && !f2.Alive && more == (seen ? 2 : 0), $"LOG: {more} lines for a frag kill and a bleed kill, seen {seen}");
            }
            // and so does every other loss of HP that is no shot, for both sides, with its cause
            Scene(UpId.Breach); f1 = Foe(9, 5); f2 = Foe(9, 6); by = Mate("RANGER", 13, 5); Stats.ClearLog();
            void Told(string line, Action hurt) { int n = Stats.CombatLog.Count; hurt(); Must(Stats.CombatLog.Skip(n).Any(l => l.Text.StartsWith(line) && l.Outcome == "HIT"), $"LOG: no '{line}', but {string.Join(" / ", Stats.CombatLog.Skip(n).Select(l => l.Text))}"); }
            by.AddStatus(StatusKind.Burning, 2); Told($"FIRE > {by.Name}  HIT ", () => g.TickStatuses(by)); Told($"BLEEDING > {f1.Name}  HIT ", () => g.EnvDamage(f1, 1, "BLEED", Pal.Foe));
            Told($"{f2.Name}'s FRAG > {by.Name}  HIT ", () => { g._anims.Add(new GrenadeAnim(f2, 13, 5)); Play(); }); Told($"BARREL > {f1.Name}  HIT ", () => { g.Grid.Barrel[9, 6] = true; g.Grid.Tiles[9, 6] = TileType.HighCover; g.DetonateBarrel(9, 6, 0); });
            Vision.Enabled = true; for (int y = 0; y < 11; y++) g.Grid.Tiles[7, y] = g.Grid.Tiles[8, y] = TileType.HighCover; by.Hp = 9; (by.X, by.Y) = (4, 5); by.SyncPos(); Vision.Refresh(g.Grid, g.Players);
            Must(!Vision.Shows(f2), "LOG: the thrower is not hidden"); Told($"A FRAG > {by.Name}  HIT ", () => { g._anims.Add(new GrenadeAnim(f2, 4, 5)); Play(); }); Vision.Enabled = false;
            // ── A HOUSE WITH A FLOOR (§6.8): drawn by StoreySelfTest.House, `R` is its first column upstairs ──
            int R = 0; void In(UpId id, int x, int y) { Scene(id); g.Grid = House(out R); if (x < 0) x = R - 1 - x; (u.X, u.Y) = (x, y); u.SyncPos(); u.Aim = 300; g.RecomputeMoveCost(); }
            In(UpId.Breach, -5, 4); f1 = Foe(R + 5, 5); Must(g.BreachOk(u, R + 5, 4), "BREACH: no window can be blown out upstairs"); Use(R + 5, 4);
            Must(g.Grid.EdgeV[R + 6, 4] == EdgeKind.None && f1.HasStatus(StatusKind.Disoriented), "BREACH: the window upstairs stands");
            In(UpId.Flush, -1, 4); f1 = Foe(R + 2, 4); Must(g.FlushOk(u, f1), "FLUSH: nobody upstairs runs"); Use(R + 2, 4); Must(f1.X > R + 2 && f1.X < R + 6, $"FLUSH: ran from upstairs to {f1.X},{f1.Y}");
            In(UpId.Sweep, 15, 4); f1 = Foe(R + 5, 4); f2 = Foe(11, 4); Use(R + 5, 4); Must(f1.Hp < 30 && f2.Hp == 30, "SWEEP: from the street misses the window, or goes under the floor");
            In(UpId.KillLane, 15, 4); f1 = Foe(R + 5, 3, 60); am = u.Ammo; Use(R + 5, 4); Must(u.OwFocused && u.OwDirX == -4 && u.OwDirY == 0, $"KILL LANE: at a window looks along {u.OwDirX},{u.OwDirY}");
            In(UpId.Pierce, 15, 4); f1 = Foe(R + 5, 4); f2 = Foe(11, 4); off = Foe(R + 3, 4); am = u.Ammo; Must(g.PierceOk(u, f1), "PIERCE: no shot at a window"); Use(R + 5, 4);
            Must(f1.Hp < 30 && f2.Hp == 30 && off.Hp == 30, "PIERCE: from the street hits under the floor, or back from the window");
            Must(!g.PierceOk(u, off), "PIERCE: up through the floor");
            In(UpId.Pierce, -1, 4); f1 = Foe(R + 2, 4); f2 = Foe(R + 4, 4); off = Foe(9, 4); Use(R + 2, 4); Must(f1.Hp < 30 && f2.Hp < 30 && off.Hp == 30, "PIERCE: along an upper floor");
            In(UpId.DigIn, -2, 4); by = Mate("RANGER", 7, 4); far = Mate("RANGER", R + 2, 4); Use(R + 1, 4); Must(Combat.DugCover(g.Grid, far) && !Combat.DugCover(g.Grid, by), "DIG IN: covers a mate under the floor");
            In(UpId.Scythe, -6, 4); u.Ammo = 4; f1 = Foe(14, 5); g.RecomputeMoveCost(); Use(12, 5); Must((u.X, u.Y) == (12, 5) && f1.Hp < 30, $"SCYTHE: off the balcony to {u.X},{u.Y}");
            In(UpId.Scythe, -1, 4); g.RecomputeMoveCost(); Must(g.BotTiles(u, out _).Any(t => t.x >= R), "the bots price no tile upstairs");
        }
        catch (Exception ex) { fails.Add("threw " + ex); }
        finally { Upgrades.ClearOff(); BoardCurve = curve0; Vision.Enabled = vis0; Cfg.SetBoard(w0, h0, t0); Combat.EndMission(null); Util.Reseed(0); }
        return fails.Count == 0 ? $"CLASSVERBTEST: PASS [{legs} checks]" : "CLASSVERBTEST: FAIL\n  " + string.Join("\n  ", fails.Take(25));
    }

    /// Both rosters, read live.
    sealed class Both : IReadOnlyList<Unit>
    {
        readonly Game _g; public Both(Game g) => _g = g;
        public int Count => _g.Players.Count + _g.Enemies.Count;
        public Unit this[int i] => i < _g.Players.Count ? _g.Players[i] : _g.Enemies[i - _g.Players.Count];
        public IEnumerator<Unit> GetEnumerator() { for (int i = 0; i < Count; i++) yield return this[i]; }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    /// On a bare board, with `u` at (5,5): what the verb needs in front of it. Returns the tile to click. JUICETEST stages from here too.
    public static (int x, int y) StageVerb(Game g, Unit u, UpId id)
    {
        Unit Put(Unit n, int x, int y)
        {
            (n.X, n.Y) = (x, y); n.Ammo = n.Weapon.Clip; n.SyncPos(); n.BeginTurn(); (n.Team == Team.Enemy ? g.Enemies : g.Players).Add(n); return n;
        }
        Unit Foe(int x, int y) => Put(new Unit { Name = "STAGED", Cls = "SOLDIER", Team = Team.Enemy, Hp = 30, MaxHp = 30, Aim = 65, Mobility = 6, PodId = -1, Alert = AlertLevel.Alert, Weapon = Weapon.Make(WeaponKind.Rifle) }, x, y);
        switch (id)
        {
            case UpId.Breach: g.Grid.Tiles[7, 5] = TileType.HighCover; g.Grid.SetCoverHp(7, 5); Foe(8, 5); return (7, 5);
            case UpId.Flush: Foe(8, 5); return (8, 5);
            case UpId.Shadow: Foe(10, 5); return (u.X, u.Y);
            case UpId.Pierce: g.Grid.Tiles[7, 5] = TileType.HighCover; g.Grid.SetCoverHp(7, 5); Foe(9, 5); Foe(12, 5); return (9, 5);
            case UpId.KillLane: Foe(10, 5); return (10, 5);
            case UpId.Sweep: Foe(9, 5); Foe(10, 6); return (9, 5);
            case UpId.DigIn: Foe(10, 5); return (u.X, u.Y);
            case UpId.Surge: { var p = Put(new Unit { Name = "MATE", Cls = "RANGER", Team = Team.Player, Hp = 8, MaxHp = 8, Aim = 70, Mobility = 6, Weapon = Weapon.Make(WeaponKind.Smg) }, 6, 5); p.ActionsLeft = 0; p.FiredThisTurn = true; Foe(9, 5); return (6, 5); }
            case UpId.ScanPulse: Foe(10, 5); return (u.X, u.Y);
            case UpId.Fury: Foe(9, 5); return (u.X, u.Y);
            case UpId.Scythe: Foe(8, 6); Foe(9, 4); g.Selected = u; g.RecomputeMoveCost(); return (12, 5);
            case UpId.CertainShot: g.Grid.Tiles[7, 5] = TileType.HighCover; g.Grid.SetCoverHp(7, 5); Foe(9, 5); return (9, 5);
            case UpId.FinalFire: Foe(10, 5); return (u.X, u.Y);
            case UpId.MassTriage: { var p = Put(new Unit { Name = "MATE", Cls = "RANGER", Team = Team.Player, Hp = 3, MaxHp = 8, Aim = 70, Mobility = 6, Weapon = Weapon.Make(WeaponKind.Smg) }, 7, 6); p.Hp = 3; return (u.X, u.Y); }
            default: return (u.X, u.Y);
        }
    }

    static string Differs(string a, string b)
    {
        var x = a.Split(';'); var y = b.Split(';'); int i = 0; while (i < x.Length && i < y.Length && x[i] == y[i]) i++;
        return $"'{(i < x.Length ? x[i] : "-")}' to '{(i < y.Length ? y[i] : "-")}'";
    }

    /// Everything a verb could touch, as text.
    static string Dump(Game g) => string.Join(";", g.RulesTrace().Where(l => !l.Contains("Selected") && !l.StartsWith("Tgt")));
}
