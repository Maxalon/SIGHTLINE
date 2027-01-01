using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_SYNERGYTEST: the pieces of Synergy.All, each rule where it acts (walls, hills, floors, fog, SIGHTLINE_UPOFF),
    /// the rules that keep them from running away, the offers, the words on the cards, and that a bot's price is only a read.
    public static string SynergySelfTest()
    {
        var fails = new List<string>(); int legs = 0;
        void Must(bool ok, string what) { legs++; if (!ok) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, vis0 = Vision.Enabled, lead0 = Synergy.Lead; string build0 = BuildOverride;
        var off0 = string.Join(",", Upgrades.Off);
        Game g = null; Unit u = null, near = null, far = null;
        Unit Foe(int x, int y, int hp = 30, bool active = true)
        {
            var e = new Unit { Name = "F" + g.Enemies.Count, Cls = "SOLDIER", Team = Team.Enemy, X = x, Y = y, Hp = hp, MaxHp = hp, Aim = 65, Mobility = 6, Weapon = Weapon.Make(WeaponKind.Rifle), Ammo = 4, PodId = active ? 1 : 2,
                                Alert = active ? AlertLevel.Alert : AlertLevel.Unaware };
            e.SyncPos(); g.Enemies.Add(e); return e;
        }
        Unit Mate(string cls, int x, int y, params UpId[] ups)
        {
            var p = new Unit { Name = "P" + g.Players.Count, Cls = cls, Team = Team.Player, X = x, Y = y, Hp = 9, MaxHp = 9, Aim = 70, Mobility = 6, Weapon = Weapon.Make(WeaponKind.Rifle), Rank = 7 };
            p.Ammo = p.Weapon.Clip; p.Ups.AddRange(ups); p.SyncPos(); p.BeginTurn(); g.Players.Add(p); return p;
        }
        void Doctrine(params UpId[] ids) { g._run.Doctrines.Clear(); g._run.Doctrines.AddRange(ids); Combat.RefreshRunBoons(g._run.ActiveBoons); }
        void Scene(params UpId[] ups)
        {
            Upgrades.ClearOff(); Vision.Enabled = false; Util.Reseed(4242);
            g = new Game { NoPersist = true }; g.StartMission(3);
            g._anims.Clear(); g.Players.Clear(); g.Enemies.Clear(); g.EvacZone.Clear(); g.Objective = Objective.Eliminate; g.Vip = null; g.Hvt = null; g.TutStep = -1; g._tutPending = false;
            g.SquadConcealed = false; g.CachePresent = false; g._refundedThisTurn.Clear();
            for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) { g.Grid.Tiles[x, y] = TileType.Floor; g.Grid.CoverHp[x, y] = 0; g.Grid.Height[x, y] = 0; g.Grid.Barrel[x, y] = false; g.Grid.Fire[x, y] = 0; g.Grid.Smoke[x, y] = 0; }
            g.Grid.ClearGround(); g.Grid.ClearLevels(); g.Grid.ClearEdges(); Combat.MissionFaction = Faction.None;
            u = Mate("RANGER", 5, 5, ups); g.Selected = u; g.Phase = Phase.PlayerTurn; Doctrine();
            g.RefreshCombatRoster(); Combat.AllUnits = new Both(g); g.RecomputeMoveCost();
        }
        void Play() { for (int i = 0; i < 6000 && g._anims.Count > 0; i++) { var a = g._anims[0]; if (!a.Started) { a.Started = true; a.OnStart(g); } if (a.Update(g, 1f / 60f) && g._anims.Count > 0 && g._anims[0] == a) g._anims.RemoveAt(0); } g._anims.Clear(); }
        ShotOdds O(Unit a, Unit d) => Combat.ComputeOdds(g.Grid, a, d);
        // a shot that lands, through the game's own anim; `dmg` fixes what it does
        void Hit(Unit a, Unit d, int dmg = 0, bool reaction = false)
        {
            ShotResult r; int n = 0;
            do { r = Combat.Resolve(g.Grid, a, d, 40); } while (!r.Hit && n++ < 200);
            if (dmg > 0) r.Damage = dmg;
            g.Enqueue(new ShotAnim(a, d, r, reaction), Team.Player); Play();
        }
        void Wall(int x) { for (int y = 0; y < g.Grid.H; y++) g.Grid.SetEdgeV(x, y, EdgeKind.High); }      // between x-1 and x
        void Hill(int x0, int x1, int h) { g.Grid.Levels = true; for (int x = x0; x <= x1; x++) for (int y = 0; y < g.Grid.H; y++) g.Grid.Height[x, y] = h; }
        try
        {
            BoardCurve = false; Cfg.SetBoard(18, 11, Cfg.HomeTile);
            // ── INCENDIARY ROUNDS, PYROMANIACS ──
            Scene(UpId.IncRounds); var f = Foe(9, 5); Hit(u, f); Must(f.HasStatus(StatusKind.Burning), "INCENDIARY ROUNDS: a hit lights nothing");
            int hp = f.Hp; g.TickStatuses(f); Must(f.Hp == hp - 2 && !f.HasStatus(StatusKind.Burning), $"INCENDIARY ROUNDS: did {hp - f.Hp}, or burns on");
            Doctrine(UpId.Pyromaniacs); Hit(u, f); hp = f.Hp; for (int i = 0; i < 4; i++) g.TickStatuses(f); Must(f.Hp == hp - 6, $"INCENDIARY ROUNDS + PYROMANIACS: did {hp - f.Hp}");
            Scene(UpId.IncRounds); f = Foe(9, 5); Upgrades.SetOff("IRD"); Hit(u, f); Must(!f.HasStatus(StatusKind.Burning), "INCENDIARY ROUNDS: work while off");
            // ── PYRE ──
            Scene(UpId.Pyre); f = Foe(9, 5); var cold = O(u, f); f.AddStatus(StatusKind.Burning, 1); var hot = O(u, f);
            Must(cold.DmgMin == u.Weapon.DmgMin && hot.DmgMin == cold.DmgMin + 2 && hot.DmgMax == cold.DmgMax + 2 && hot.DmgMinEff == cold.DmgMinEff + 2 && hot.HitChance == cold.HitChance, "PYRE: +2 to a burning foe only");
            Must(Combat.ExpectedDamage(f, hot) > Combat.ExpectedDamage(f, cold) + 1f, "PYRE: not in the price");
            var lines = new List<ShotLine>(); Combat.ComputeOdds(g.Grid, u, f, lines); Must(lines.Any(l => l.Label == "PYRE" && l.Note == "+2 damage"), "PYRE: no line on the aim card");
            Upgrades.SetOff("PYE"); Must(O(u, f).DmgMin == cold.DmgMin && !O(u, f).Pyre, "PYRE: works while off");
            // ── TRACER ROUNDS ──
            Scene(UpId.Tracer); f = Foe(9, 5); var by = Mate("GUNNER", 5, 7); int aim = O(by, f).HitChance; Hit(u, f); Must(f.Marked && O(by, f).HitChance > aim, "TRACER ROUNDS: a hit marks nobody");
            g.StartPlayerTurn(); Must(!f.Marked, "TRACER ROUNDS: the mark outlives the round");
            Scene(UpId.Tracer); f = Foe(9, 5); Upgrades.SetOff("TRC"); Hit(u, f); Must(!f.Marked, "TRACER ROUNDS: work while off");
            // ── LEAD STORM ──
            Scene(UpId.LeadStorm); f = Foe(9, 5); int back = O(f, u).HitChance; Hit(u, f); Must(f.Pinned > 0 && O(f, u).HitChance <= back - 25, "LEAD STORM: a hit pins nobody");
            g.StartPlayerTurn(); Must(f.Pinned == 0, "LEAD STORM: the pin outlives the round");
            Scene(UpId.LeadStorm); f = Foe(9, 5); near = Foe(11, 5); far = Foe(12, 5); var back2 = Foe(9, 7); g.Grid.SetEdgeH(9, 6, EdgeKind.High); Hit(u, f); Must(near.Pinned > 0 && far.Pinned == 0 && back2.Pinned == 0, $"LEAD STORM: beside it {near.Pinned}, three off {far.Pinned}, behind a wall {back2.Pinned}");
            Scene(UpId.LeadStorm); f = Foe(9, 5); Upgrades.SetOff("LDS"); Hit(u, f); Must(f.Pinned == 0, "LEAD STORM: works while off");
            // ── KILL BOX ──
            foreach (var cover in new[] { TileType.LowCover, TileType.HighCover })
            {
                Scene(); f = Foe(9, 5); int open = O(u, f).HitChance, crit = O(u, f).CritChance; g.Grid.Tiles[8, 5] = cover; g.Grid.ResetCoverHp(); int hid = O(u, f).HitChance;
                Doctrine(UpId.KillBox); Must(O(u, f).HitChance == hid && hid < open, $"KILL BOX {cover}: works on a foe nobody pinned"); f.Pinned = 1;
                Must(O(u, f) is { Boxed: true, CoverLevel: 0 } o && o.HitChance == open && o.CritChance == crit, $"KILL BOX {cover}: {O(u, f).HitChance}/{O(u, f).CritChance}, in the open {open}/{crit}");
                Upgrades.SetOff("KBX"); Must(O(u, f).HitChance == hid, "KILL BOX: works while off"); Upgrades.ClearOff();
                g.Grid.Tiles[8, 5] = TileType.Floor; g.Grid.Tiles[6, 5] = cover; g.Grid.ResetCoverHp(); int them = O(f, u).HitChance; u.Pinned = 1; Must(!O(f, u).Boxed && O(f, u).HitChance == them, "KILL BOX: turns on the squad");
            }
            Scene(); Doctrine(UpId.KillBox); f = Foe(9, 5); f.Pinned = 1; Must(!O(u, f).Boxed, "KILL BOX: takes credit in the open");
            Scene(); Doctrine(UpId.KillBox); f = Foe(9, 5, 1); near = Foe(12, 5); far = Foe(13, 5); var asleep = Foe(9, 8, 30, false); Hit(u, f); Must(near.Pinned > 0 && far.Pinned == 0 && asleep.Pinned == 0, $"KILL BOX: pins {near.Pinned}/{far.Pinned}/{asleep.Pinned}");
            Scene(); Doctrine(UpId.KillBox); f = Foe(9, 5, 1); near = Foe(11, 5); Wall(10); Hit(u, f); Must(near.Pinned == 0, "KILL BOX: pins through a wall");
            Scene(); Doctrine(UpId.KillBox); f = Foe(9, 5, 1); near = Foe(10, 5); far = Foe(9, 6); Hill(10, 17, 2); Hit(u, f); Must(near.Pinned == 0 && far.Pinned > 0, "KILL BOX: pins two levels up");
            Scene(); g.Grid = House(out int R0); Doctrine(UpId.KillBox); (u.X, u.Y) = (R0, 4); f = Foe(R0 + 2, 4, 1); near = Foe(R0 + 3, 4); far = Foe(9, 4); Hit(u, f); Must(near.Pinned > 0 && far.Pinned == 0, "KILL BOX: pins under the floor");
            Scene(); f = Foe(9, 5, 1); near = Foe(11, 5); Hit(u, f); Must(near.Pinned == 0, "KILL BOX: pins without the doctrine");
            Scene(); Doctrine(UpId.KillBox); f = Foe(9, 5); by = Mate("GUNNER", 10, 5); g.BoxIn(by); Must(f.Pinned == 0, "KILL BOX: the squad's own dead pin");
            Scene(); Doctrine(UpId.KillBox); f = Foe(9, 5, 1); near = Foe(11, 5); Vision.Enabled = true; Vision.Refresh(g.Grid, g.Players); Vision.Contacts.Clear(); for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) Vision.Tile[x, y] = x >= 10 ? Vision.Unseen : Vision.Visible;
            g.BoxIn(f); Must(near.Pinned == 0, "KILL BOX: gives away a foe in the fog"); Vision.Enabled = false;
            // ── PACK HUNT ──
            Unit gun = null, idle = null;
            void Pack(bool mark = true, string offs = null)
            {
                Scene(); Doctrine(UpId.PackHunt); f = Foe(9, 5, 1); near = Foe(12, 8); f.Marked = mark; by = Mate("GUNNER", 5, 7); gun = Mate("GUNNER", 5, 3); idle = Mate("GUNNER", 4, 5);
                foreach (var p in g.Players) { p.ActionsLeft = 0; p.FiredThisTurn = true; } gun.ActionsLeft = 2; if (offs != null) Upgrades.SetOff(offs); g.XpTouch(by, f); g.XpTouch(gun, f); Hit(u, f);
            }
            Pack(); Must(!f.Alive && u.ActionsLeft == 1 && by.ActionsLeft == 1 && !by.FiredThisTurn && idle.ActionsLeft == 0 && gun.ActionsLeft == 2, $"PACK HUNT: {u.ActionsLeft}/{by.ActionsLeft}/{idle.ActionsLeft}/{gun.ActionsLeft}, not 1/1/0/2");
            f = Foe(9, 5, 1); f.Marked = true; g.XpTouch(by, f); u.ActionsLeft = by.ActionsLeft = 0; Hit(u, f); Must(!f.Alive && u.ActionsLeft == 0 && by.ActionsLeft == 0, "PACK HUNT: twice in a turn");
            Pack(mark: false); Must(u.ActionsLeft == 0 && by.ActionsLeft == 0, "PACK HUNT: without a mark"); Pack(offs: "PKH"); Must(u.ActionsLeft == 0 && by.ActionsLeft == 0, "PACK HUNT: works while off");
            Scene(); Doctrine(UpId.PackHunt); f = Foe(9, 5); near = Foe(9, 7); Hit(u, f); Hit(u, near); Must(f.Marked && !near.Marked, $"PACK HUNT: marks {f.Marked}, {near.Marked}, not the first only"); g.StartPlayerTurn(); Hit(u, near); Must(near.Marked, "PACK HUNT: marks once a mission");
            Scene(); Doctrine(UpId.PackHunt); f = Foe(9, 5); g.Phase = Phase.EnemyTurn; Hit(u, f, 0, true); Must(!f.Marked, "PACK HUNT: marks on the enemy's turn"); Scene(); f = Foe(9, 5); Hit(u, f); Must(!f.Marked, "PACK HUNT: marks without the doctrine");
            Scene(); Doctrine(UpId.PackHunt); f = Foe(9, 5, 1); u.ActionsLeft = 0; Hit(u, f); Must(!f.Alive && u.ActionsLeft == 0, "PACK HUNT: a kill in one shot pays");
            Scene(); Doctrine(UpId.PackHunt); f = Foe(9, 5, 1); f.Marked = true; u.ActionsLeft = 0; g.Phase = Phase.EnemyTurn; Hit(u, f); Must(u.ActionsLeft == 0, "PACK HUNT: pays on the enemy's turn");
            // ── RELAY ──
            Scene(UpId.Relay); f = Foe(9, 5, 1); near = Foe(11, 5); far = Foe(9, 10); f.Marked = f.MarkedByHeadhunter = true; Hit(u, f); Must(near.Marked && near.MarkedByHeadhunter && !far.Marked, "RELAY: the mark goes elsewhere");
            Scene(UpId.Relay); f = Foe(9, 5, 1); near = Foe(12, 5); far = Foe(9, 10); Wall(11); f.Marked = true; Hit(u, f); Must(!near.Marked && far.Marked, "RELAY: marks through a wall");
            Scene(UpId.Relay); f = Foe(9, 5, 1); near = Foe(11, 5, 30, false); far = Foe(9, 10); f.Marked = true; Hit(u, f); Must(!near.Marked && far.Marked, "RELAY: names a patrol that knows nothing");
            Scene(UpId.Relay); f = Foe(9, 5, 1); near = Foe(11, 5); Hit(u, f); Must(!near.Marked, "RELAY: a mark out of nothing");
            Scene(UpId.Relay); f = Foe(9, 5, 1); near = Foe(11, 5); f.Marked = true; Upgrades.SetOff("RLY"); Hit(u, f); Must(!near.Marked, "RELAY: works while off");
            Scene(UpId.Relay); f = Foe(9, 5, 1); near = Foe(12, 5); far = Foe(9, 9); Hill(11, 17, 2); f.Marked = true; Hit(u, f); Must(!near.Marked && far.Marked, "RELAY: sees back from the edge of a hill");
            Scene(UpId.Relay); f = Foe(9, 5, 1); near = Foe(11, 5); f.Marked = true; Vision.Enabled = true; Vision.Refresh(g.Grid, g.Players); Vision.Contacts.Clear();
            for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) Vision.Tile[x, y] = x >= 10 ? Vision.Unseen : Vision.Visible; g.RelayMark(f); Must(!near.Marked, "RELAY: gives away a foe in the fog"); Vision.Enabled = false;
            // ── VANISH ──
            Scene(UpId.Vanish); f = Foe(9, 5, 1); u.Shadowed = 2; for (int i = 0; i < 30 && f.Alive; i++) { u.Shadowed = 2; u.Ammo = 4; u.ActionsLeft = 2; u.FiredThisTurn = false; g.Selected = u; g.IssueShoot(f); Play(); }
            Must(!f.Alive && u.Shadowed == 2, "VANISH: an ambush kill does not hide the killer"); near = Foe(12, 5); Must(O(u, near).Ambush && HiddenFrom(u, near) && !g.CanTarget(near, u), "VANISH: the next shot is no ambush");
            Scene(UpId.Vanish); f = Foe(9, 5, 1); g.Grid.Tiles[8, 5] = TileType.LowCover; g.Grid.ResetCoverHp(); Hit(u, f); Must(!f.Alive && u.Shadowed == 0, "VANISH: any kill hides");
            Scene(UpId.Vanish); f = Foe(9, 5, 1); g.Grid.Tiles[10, 5] = TileType.LowCover; g.Grid.ResetCoverHp(); Must(O(u, f).Flanked, "VANISH: the flank is none"); Hit(u, f); Must(u.Shadowed == 2, "VANISH: not from a flank");
            Scene(UpId.Vanish); f = Foe(9, 5, 1); u.FiredFromConcealment = true; g.Phase = Phase.EnemyTurn; Hit(u, f); Must(u.Shadowed == 0, "VANISH: hides on the enemy's turn");
            Scene(UpId.Vanish); f = Foe(9, 5, 1); u.FiredFromConcealment = true; Upgrades.SetOff("VNS"); Hit(u, f); Must(u.Shadowed == 0, "VANISH: works while off");
            // ── WILDFIRE ──
            Scene(); Doctrine(UpId.Wildfire); f = Foe(9, 5, 1); near = Foe(12, 5); far = Foe(13, 5); by = Mate("GUNNER", 9, 6); f.AddStatus(StatusKind.Burning, 1); Hit(u, f);
            Must(near.Hp == 27 && near.HasStatus(StatusKind.Burning) && far.Hp == 30 && by.Hp == 9 && !by.HasStatus(StatusKind.Burning), $"WILDFIRE: three tiles off lost {30 - near.Hp}, four {30 - far.Hp}, the squad {9 - by.Hp}");
            Must(g._hands.TryGetValue(near, out var who) && who.Contains(u), "WILDFIRE: nobody had a hand in it");
            Scene(); Doctrine(UpId.Wildfire); f = Foe(9, 5, 1); near = Foe(11, 5); Hit(u, f); Must(near.Hp == 30, "WILDFIRE: out of a cold body");
            Scene(); Doctrine(UpId.Wildfire); f = Foe(9, 5); back = O(f, u).HitChance; f.AddStatus(StatusKind.Burning, 1); Must(O(f, u).HitChance == back - 20, "WILDFIRE: a burning foe aims as before"); u.AddStatus(StatusKind.Burning, 1); aim = O(u, f).HitChance; Doctrine(); Must(O(u, f).HitChance == aim && O(f, u).HitChance == back, "WILDFIRE: burns the squad, or without the doctrine");
            Scene(UpId.IncRounds); Doctrine(UpId.Wildfire); f = Foe(9, 5, 1); near = Foe(11, 5); Hit(u, f); Must(near.Hp == 27, "WILDFIRE: the killing round's fire does not count");
            Scene(); Doctrine(UpId.Wildfire); f = Foe(9, 5, 1); near = Foe(11, 5); Wall(10); f.AddStatus(StatusKind.Burning, 1); Hit(u, f); Must(near.Hp == 30, "WILDFIRE: through a wall");
            Scene(); Doctrine(UpId.Wildfire); f = Foe(9, 5, 1); near = Foe(10, 5); far = Foe(9, 6); Hill(10, 17, 2); f.AddStatus(StatusKind.Burning, 1); Hit(u, f); Must(near.Hp == 30 && far.Hp == 27, "WILDFIRE: climbs two levels");
            Scene(); Doctrine(UpId.Wildfire); f = Foe(9, 5, 1); var row = Enumerable.Range(1, 3).Select(i => Foe(9 + 2 * i, 5, 2)).ToList(); f.AddStatus(StatusKind.Burning, 1); Hit(u, f); Must(row.All(e => !e.Alive) && g._fires.Count == 0, "WILDFIRE: does not run down a line");
            Scene(); Doctrine(UpId.Wildfire); f = Foe(9, 5, 2); near = Foe(10, 5); f.AddStatus(StatusKind.Burning, 1); g.TickStatuses(f); Must(!f.Alive && near.Hp == 27, "WILDFIRE: not from a foe the fire itself killed");
            Scene(); Doctrine(UpId.Wildfire); f = Foe(9, 5, 1); near = Foe(10, 5, 30, false); f.AddStatus(StatusKind.Burning, 1); Hit(u, f); Must(near.Hp == 27 && near.Active, "WILDFIRE: a patrol burns and sleeps on");
            foreach (bool fog in new[] { true, false })
            {
                Scene(); Doctrine(UpId.Wildfire); f = Foe(9, 5, 1); near = Foe(11, 5); f.AddStatus(StatusKind.Burning, 1); Vision.Enabled = true; Vision.Refresh(g.Grid, g.Players); Vision.Contacts.Clear(); for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) Vision.Tile[x, y] = fog && x >= 10 ? Vision.Unseen : Vision.Visible;
                g.QueueFire(f); f.Hp = 0; f.Alive = false; g.SpreadFire(); bool said = g.Fx.Texts.Any(t => t.Text == "WILDFIRE"); Vision.Enabled = false; Must(near.Hp == 27 && said == !fog, $"WILDFIRE: the word shows {said} with the only foe near {(fog ? "hidden" : "in sight")}");
            }
            Scene(); Doctrine(UpId.Wildfire); f = Foe(9, 5, 1); near = Foe(10, 5); f.AddStatus(StatusKind.Burning, 1); Upgrades.SetOff("WLD"); Hit(u, f); Must(near.Hp == 30, "WILDFIRE: works while off");
            Scene(); g.Grid = House(out int R); Doctrine(UpId.Wildfire); (u.X, u.Y) = (R, 4); f = Foe(R + 2, 4, 1); near = Foe(R + 3, 4); far = Foe(9, 4); f.AddStatus(StatusKind.Burning, 1); Hit(u, f); Must(near.Hp == 27 && far.Hp == 30, $"WILDFIRE upstairs: beside {30 - near.Hp}, under the floor {30 - far.Hp}");
            // ── VOLLEY ──
            void Watch(Unit w) { w.OnOverwatch = true; w.ReactedThisTurn = false; w.Aim = 300; }
            void Walk(Unit e, params (int, int)[] way) { g.Phase = Phase.EnemyTurn; g.EnqueuePath(e, way.ToList(), Team.Enemy); Play(); }
            // ── FERVOR: reaction shots crit, and an aimed shot after one, in the squad's own turn, is none ──
            Scene(); Doctrine(UpId.Fervor); f = Foe(12, 5, 90); u.OnOverwatch = false; int calm = Combat.ComputeOdds(g.Grid, u, f).CritChance; Watch(u); u.Ammo = 4; g._anims.Clear(); f.Y = 6; g.OnUnitEnteredTile(f); var snap = g._anims.OfType<ShotAnim>().FirstOrDefault();
            Must(Upgrades.Of(UpId.Fervor).Text.Contains($"+{Combat.BoonFervorCrit} crit"), $"FERVOR: the card says '{Upgrades.Of(UpId.Fervor).Text}', and it is a chance");
            Must(snap != null && u.ReactedThisTurn && snap.Res.Odds.CritChance >= calm + Combat.BoonFervorCrit, $"FERVOR: a reaction at {snap?.Res.Odds.CritChance}% crit, aimed {calm}%"); g._anims.Clear(); f.Y = 5; u.ActionsLeft = 1; Must(Combat.ComputeOdds(g.Grid, u, f).CritChance == calm, $"FERVOR: an aimed shot after a reaction crits at {Combat.ComputeOdds(g.Grid, u, f).CritChance}%, before it {calm}%");
            Scene(); Doctrine(UpId.Volley); by = Mate("GUNNER", 5, 7); by.Aim = 300; f = Foe(12, 5, 90); Watch(u); int am = by.Ammo; for (int i = 0; i < 6 && g._volleys == 0; i++) { Watch(u); u.Ammo = 4; Walk(f, (12 + (i & 1), 6)); }
            Must(by.Ammo == am && g._volleys == 1 && !by.ReactedThisTurn, $"VOLLEY: the mate fired {am - by.Ammo} rounds"); for (int i = 0; i < 4; i++) { Watch(u); u.Ammo = 4; by.Ammo = am; Walk(f, (12, 7 - i % 2)); } Must(g._volleys == VolleyCap && by.Ammo == am, $"VOLLEY: {g._volleys} in a round");
            g.StartPlayerTurn(); Must(g._volleys == 0, "VOLLEY: twice a mission");
            Scene(); Doctrine(UpId.Volley); by = Mate("GUNNER", 5, 7); f = Foe(12, 5, 90); am = by.Ammo; g._anims.Add(new ShotAnim(u, f, new ShotResult(), true)); Play(); Must(g._volleys == 1 && by.Ammo == am, "VOLLEY: only after a hit");
            int Volleys(Action<Unit> setup) { Scene(); Doctrine(UpId.Volley); var m = Mate("GUNNER", 5, 7); m.Aim = 300; f = Foe(12, 5, 90); setup(m); for (int i = 0; i < 6; i++) { Watch(u); u.Ammo = 4; Walk(f, (12 + (i & 1), 6)); } return g._volleys; }
            Must(Volleys(_ => { }) == VolleyCap, "VOLLEY: vacuous"); Must(Volleys(m => m.Ammo = 0) == 0, "VOLLEY: out of an empty gun"); Must(Volleys(m => m.Shadowed = 2) == 0, "VOLLEY: gives a hidden soldier away");
            Must(Volleys(m => m.Downed = true) == 0, "VOLLEY: the downed fire"); Must(Volleys(m => { m.Y = 9; for (int x = 0; x < 18; x++) g.Grid.SetEdgeH(x, 8, EdgeKind.High); }) == 0, "VOLLEY: through a wall");
            Must(Volleys(m => { m.OnOverwatch = false; Upgrades.SetOff("VLY"); }) == 0, "VOLLEY: works while off");
            Must(Volleys(m => { g.Grid.Levels = true; for (int x = 0; x < 18; x++) for (int y = 8; y < 11; y++) g.Grid.Height[x, y] = 2; m.Y = 10; }) == 0, "VOLLEY: back from the edge of a hill");
            Scene(); Doctrine(UpId.Volley); by = Mate("GUNNER", 5, 7); by.Aim = 300; f = Foe(9, 5, 90); Hit(u, f); Must(g._volleys == 0, "VOLLEY: on an ordinary shot");
            // the added round re-arms no watch
            Scene(); Doctrine(UpId.Volley, UpId.Reclaimer); by = Mate("GUNNER", 5, 7); by.OwFocused = true; by.OwDirX = 1; by.OwDirY = 0; f = Foe(9, 7, 1); g._anims.Add(new ShotAnim(by, f, new ShotResult { Hit = true, Damage = 5 }, true) { Volley = true }); Play(); Must(!f.Alive && !by.OnOverwatch, "VOLLEY + RECLAIMER: a loop");
            // RECLAIMER is a chain with an end: a round a kill, nothing gives rounds back in between, and with the clip it is over
            int longest = 0, over = 0, wide = 0;
            for (int run = 0; run < 30; run++)
            {
                Scene(); Doctrine(UpId.Reclaimer, UpId.Adrenaline, UpId.Scavenger); by = Mate("GUNNER", 5, 7); by.Weapon = Weapon.Make(WeaponKind.Lmg); by.Ammo = by.Weapon.Clip; Util.Reseed(9100 + run);
                Watch(by); by.OwFocused = run % 3 != 2; by.OwDirX = 1; by.OwDirY = 0;
                var line = Enumerable.Range(0, by.Weapon.Clip + 4).Select(i => Foe(14, i % 11, 1)).ToList(); foreach (var e in line) (e.X, e.Y) = (16, 7);
                foreach (var e in line) { u.X = 0; u.Y = 0; Walk(e, (12, 7)); if (e.Alive) (e.X, e.Y) = (16, 0); }
                int kills = line.Count(e => !e.Alive); if (!by.OwFocused) { wide = Math.Max(wide, kills); continue; }
                longest = Math.Max(longest, kills); if (kills > by.Weapon.Clip || by.Ammo < 0) over++;
            }
            Must(longest == Weapon.Make(WeaponKind.Lmg).Clip && over == 0, $"RECLAIMER: a clip of {Weapon.Make(WeaponKind.Lmg).Clip} killed {longest}, {over} chains past the clip"); Must(wide == 1, $"RECLAIMER: a wide watch killed {wide}");
            // ── what stops a chain ──
            Scene(UpId.Vanish, UpId.Adrenal); Doctrine(UpId.Adrenaline, UpId.Wildfire, UpId.Grenadier); u.ActionsLeft = 1; u.Grenades = 0; for (int i = 0; i < 3; i++) { u.FiredFromConcealment = true; f = Foe(9, 5 + i % 2, 1); f.AddStatus(StatusKind.Burning, 1); Foe(9, 6 + i % 2, 1); Hit(u, f); }
            Must(u.ActionsLeft == 2, $"one bonus action a turn: {u.ActionsLeft - 1}"); Must(u.Grenades <= 1, "GRENADIER: more than one a turn");
            Scene(UpId.Tracer, UpId.LeadStorm, UpId.IncRounds); u.Ups.Add(UpId.Fury); u.CapUsed = true; u.VerbCd = 3; f = Foe(9, 5); Hit(u, f); Must(u.CapUsed && u.VerbCd == 3, "a hit restores an ability");
            int acts = f.ActionsLeft; Hit(u, f); Must(f.ActionsLeft == acts && !f.HasStatus(StatusKind.Stun), "a state takes an action away");
            // ── a price is a read ──
            Scene(UpId.IncRounds, UpId.Tracer, UpId.LeadStorm, UpId.Vanish, UpId.Relay, UpId.Guardian); Doctrine(UpId.Wildfire, UpId.PackHunt, UpId.KillBox, UpId.Volley); u.Shadowed = 1; by = Mate("SHARPSHOOTER", 4, 7, UpId.Pyre); Foe(10, 5); Foe(11, 6); Foe(9, 8); g.BotSearch = true; float watch0 = BotWatch;
            try
            {
                string before = Dump(g); g.PriceLeftBehind(g.Players); g.PriceApproaches(); BotWatch = 0; float worth = g.WatchWorth(u, 6, 5); BotWatch = watch0; float seen = g.WatchWorth(u, 6, 5); int n1 = g._afterHit.Count, n2 = g._afterKill.Count; g._afterHit.Clear(); g._afterKill.Clear();
                Must(Dump(g) == before, $"pricing changed the board: {Differs(before, Dump(g))}"); Must(n1 >= 3 && n2 >= 3 && worth > 1.6f, $"nothing priced: {n1} hits, {n2} kills, a watch {worth:0.0}");
                float bare; { var ups = u.Ups.ToList(); u.Ups.Clear(); Doctrine(); bare = g.WatchWorth(u, 6, 5); u.Ups.AddRange(ups); } Must(bare > 0 && seen > bare, $"a watch with VOLLEY and GUARDIAN is worth {seen:0.0}, without them {bare:0.0}");
                Doctrine(); u.Ups.Clear(); by.Ups.Clear(); g.PriceLeftBehind(g.Players); Must(g._afterHit.Count == 0 && g._afterKill.Count == 0, "a squad without a piece is priced differently"); BotWatch = 0; Must(g.WatchWorth(u, 6, 5) == 1.6f, "SIGHTLINE_BOTWATCH=0 is not the flat price");
            }
            finally { g.BotSearch = false; BotWatch = watch0; }

            // ── THE TABLE ──
            foreach (var y in Synergy.All)
            {
                Must(y.Make.Concat(y.Pay).All(i => Upgrades.Of(i) is { Retired: false }) && !y.Make.Intersect(y.Pay).Any(), $"{y.Name}: a dead piece, or one on both sides");
                var kinds = y.Make.Concat(y.Pay).Select(i => Upgrades.Of(i).Kind switch { UpKind.Doctrine => 0, UpKind.Mod or UpKind.Utility or UpKind.Rig => 1, _ => 2 }).Append(y.Sig != null ? 2 : -1).Where(k => k >= 0).Distinct().Count();
                Must(kinds >= 2, $"{y.Name}: comes from one source");
            }
            for (var i = UpId.IncRounds; i <= UpId.Volley; i++) Must(Synergy.Knows(i) && Upgrades.Of(i) != null, $"{i}: works with nothing");
            // ── THE WORDS ──
            Scene(); g._run.Squad.Clear(); var nox = Mate("SHARPSHOOTER", 1, 1); nox.Name = "NOX"; var kress = Mate("RANGER", 1, 2); kress.Name = "KRESS"; g._run.Squad.AddRange(new[] { nox, kress });
            Must(Synergy.PartnerTexts(g._run, UpId.PackHunt, null) == $"MARK: {nox.AbilityDesc}.", $"PACK HUNT does not say what MARK does: '{Synergy.PartnerTexts(g._run, UpId.PackHunt, null)}'");
            Must(Synergy.WorksWith(g._run, UpId.PackHunt) == "WORKS WITH NOX'S MARK", $"PACK HUNT says '{Synergy.WorksWith(g._run, UpId.PackHunt)}'");
            Must(Synergy.WorksWith(g._run, UpId.KillBox) == null, "KILL BOX has a partner without a gunner"); kress.Ups.Add(UpId.LeadStorm); Must(Synergy.WorksWith(g._run, UpId.KillBox) == "WORKS WITH KRESS'S LEAD STORM", "KILL BOX does not see LEAD STORM");
            Must(Synergy.WorksWith(g._run, UpId.Vanish, nox) == null, "VANISH: works with nothing NOX has"); kress.Ups.Add(UpId.Shadow); Must(Synergy.WorksWith(g._run, UpId.Vanish, kress) == "WORKS WITH SHADOW" && Synergy.WorksWith(g._run, UpId.Vanish, nox) == null, "VANISH: somebody else's shadow counts");
            nox.Rank = 0; Must(Synergy.WorksWith(g._run, UpId.PackHunt) == null, "a MARK nobody has learned counts"); nox.Rank = 7;
            Must(Synergy.WorksWith(g._run, UpId.Adrenal, kress)?.StartsWith(Synergy.NoUse) != true, "MOMENTUM is called useless without ADRENALINE"); g._run.Doctrines.Add(UpId.Adrenaline); Must(Synergy.WorksWith(g._run, UpId.Adrenal, kress)?.StartsWith(Synergy.NoUse) == true, $"MOMENTUM beside ADRENALINE says '{Synergy.WorksWith(g._run, UpId.Adrenal, kress)}'"); g._run.Doctrines.Remove(UpId.Adrenaline);
            g._run.Doctrines.Add(UpId.PackHunt); Must(Synergy.WorksWith(g._run, UpId.Tracer, kress) == "WORKS WITH PACK HUNT", "TRACER ROUNDS do not see the doctrine"); Upgrades.SetOff("PKH"); Must(Synergy.WorksWith(g._run, UpId.Tracer, kress) == null, "a piece that is off still counts"); Upgrades.ClearOff();
            Must(Synergy.Reached(g._run).Any(r => r.Syn.Key == "PACK"), "WOLF PACK: never reached"); nox.Benched = true; Must(!Synergy.Reached(g._run).Any(r => r.Syn.Key == "PACK"), "WOLF PACK: reached from the bench"); nox.Benched = false;
            // ── THE OFFERS ──
            (int hits, int all) Offers(bool lead, string offs)
            {
                Upgrades.ClearOff(); Upgrades.SetOff(offs); Synergy.Lead = lead; int hits = 0, n = 0; Util.Reseed(99);
                for (int i = 0; i < 300; i++)
                {
                    g._run.Doctrines.Clear(); g._run.Mission = 2; g._run.GenerateBoonOffer(); var owned = Synergy.Owned(g._run);
                    if (g._run.BoonOffer.Count != 3 || g._run.BoonOffer.Distinct().Count() != 3) fails.Add("doctrine hand is not three");
                    if (offs != "" && g._run.BoonOffer.Any(b => UpIds.Of(b) >= UpId.IncRounds)) fails.Add("a row that is off is offered");
                    n++; if (g._run.BoonOffer.Any(b => Synergy.Partners(owned, UpIds.Of(b), null).Count > 0)) hits++;
                }
                return (hits, n);
            }
            {
                var kept = new Run { AtBarracks = true }; kept.GenerateMap(10); kept.BoonOffer.AddRange(BoonDef.All); Must(SaveGame.Copy(kept).BoonOffer.SequenceEqual(BoonDef.All), "a doctrine on offer is lost when the window closes");
                for (int i = 0; i < 60; i++) if (Run.GenerateDraftBoonOffer().Any(b => UpIds.Of(b) >= UpId.IncRounds)) fails.Add("the draft offers a doctrine nobody has a partner for");
            }
            { var sq = g._run.Squad.ToList(); g._run.Squad.Clear(); g._run.Doctrines.Clear(); for (int i = 0; i < 60; i++) { Synergy.Lead = i % 2 == 0; g._run.GenerateBoonOffer(); if (g._run.BoonOffer.Any(b => UpIds.Of(b) >= UpId.IncRounds)) fails.Add("a doctrine without a partner is offered"); } Synergy.Lead = true; Upgrades.SetOff("IRD,TRC,PYE,RLY,LDS,VNS,WLD,PKH,KBX,VLY"); int rolls = 0; Must(Synergy.LeadPick(new List<int> { 1 }, new[] { 2 }, k => k == 2, n => { rolls++; return 0; }) == -1 && rolls == 0, "offers lead while every piece is off"); Upgrades.ClearOff(); Must(!g._run.BoonWorks(UpIds.PackHunt) && g._run.BoonWorks(Boon.Venom), "BoonWorks"); g._run.Squad.AddRange(sq); }
            kress.Ups.Clear(); var with = Offers(true, ""); var without = Offers(false, ""); Must(with.hits > without.hits + 25 && with.hits < with.all * 9 / 10, $"doctrine offers lead {with.hits} of {with.all}, without {without.hits}");
            { Synergy.Lead = true; var hand = new List<int> { 1, 2, 3 }; Must(Synergy.LeadPick(hand, new[] { 1, 2, 3, 4 }, i => i is 2 or 4, n => 0) == -1 && hand[2] == 3, "a hand that leads already is changed");
              Must(Synergy.LeadPick(hand, new[] { 1, 2, 3, 4 }, i => i == 4, n => 0) == 2 && hand[2] == 4, "a hand that could lead is not"); }
            kress.Ups.Add(UpId.Flush);      // FERVOR, older than this wave, has a partner now
            const string All = "IRD,TRC,PYE,RLY,LDS,VNS,WLD,PKH,KBX,VLY"; Offers(true, All); int d1 = Util.RandInt(0, 1 << 30); Offers(false, All); Must(d1 == Util.RandInt(0, 1 << 30), "with every piece off an offer still draws a die");
            Must(!Synergy.Live, "Live with every piece off"); Upgrades.ClearOff(); Synergy.Lead = true;
            g._run.Doctrines.Clear(); g._run.Doctrines.Add(UpId.PackHunt); int slates = 0, partnered = 0;
            for (int i = 0; i < 200; i++) { g._run.MapSeed = i * 7 + 1; g.RefreshShopOffer(); var s = g.ShopOffer(); if (s.Distinct().Count() != s.Count || s.Any(k => k >= ShopRows) || s[0] != 0) fails.Add($"slate {i} is broken"); slates++; if (s.Any(k => GearOf(k) == UpId.Tracer)) partnered++; }
            Must(partnered > slates / 2 && partnered < slates, $"the shop shows TRACER ROUNDS to a pack {partnered} times in {slates}");
            int vanish = 0; for (int i = 0; i < 200; i++) { kress.Ups.Clear(); kress.Ups.Add(UpId.Shadow); g._run.PendingPerks.Clear(); g._run.Doctrines.Clear(); var o = g._run.MakeTalentOffer(kress); if (o.A == o.B || o.B == o.C || o.A == o.C) fails.Add("talent hand repeats"); if (new[] { o.A, o.B, o.C }.Any(p => p is UpIds.Vanish or Perk.GiantSlayer)) vanish++; }
            Must(vanish is > 100 and < 200, $"a ranger with SHADOW is shown a partner {vanish} times in 200");
            // ── THE FOCUSED BUILD ──
            BuildOverride = "focus"; kress.Ups.Clear(); Must(g.SynGain(UpId.PackHunt, null) > g.SynGain(UpId.Volley, null) + 0.4f * SynWeight, "focus does not see the pack"); BuildOverride = "random"; Must(g.SynGain(UpId.PackHunt, null) == 0, "random builds on purpose");
        }
        catch (Exception ex) { fails.Add("threw " + ex); }
        finally { Upgrades.ClearOff(); Upgrades.SetOff(off0); BuildOverride = build0; Synergy.Lead = lead0; BoardCurve = curve0; Vision.Enabled = vis0; Cfg.SetBoard(w0, h0, t0); Combat.EndMission(null); Util.Reseed(0); }
        return fails.Count == 0 ? $"SYNERGYTEST: PASS [{legs} checks]" : "SYNERGYTEST: FAIL\n  " + string.Join("\n  ", fails.Distinct().Take(25));
    }
}
