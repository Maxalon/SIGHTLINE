using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_MARCHTEST — orders to march (src/Game.March.cs) on real boards, big ones and towers, through the real Update:
    ///   (a) a march and the same moves given by hand leave the same mission behind, to the last die and hit point
    ///   (b) every reason to stop stops it, before another step is taken, and says so; and no step is ever onto a known danger
    ///   (c) hostiles nobody sees and ground nobody has scanned change neither the route, nor what is refused, nor the stop
    ///   (d) no order outlives its mission, bots give none, and Esc, a new order or another deed ends one
    public static string MarchSelfTest()
    {
        var fails = new List<string>(); void Fail(string s) { if (fails.Count < 16) fails.Add(s); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile, tower0 = Storeys.Tower; bool curve0 = BoardCurve, scan0 = Vision.Enabled, act0 = Storeys.Act2;
        int marches = 0, steps = 0, turns = 0, stops = 0, twins = 0, plans = 0, tasks = 0, climbed = 0; string queue = "", heads12 = "";
        try
        {
            BoardCurve = true; Vision.Enabled = true;

            Game Stage(int seed, int floors, Objective obj = Objective.Hack)
            {
                Storeys.Tower = floors; var g = StageBoard(7000 + seed, 6, obj); Look(g); return g;
            }
            static void Look(Game g) { Vision.Stamp = g._turnCount; Vision.Refresh(g.Grid, g.Players); g.RefreshContacts(); }
            static void Frame(Game g) { g.Update(0.05f); Look(g); }
            // until nothing moves in the player's turn
            void Settle(Game g, Action<Game> each = null) { for (int i = 0; i < 6000 && (i < 2 || g._anims.Count > 0 || g._walking || g.Phase == Phase.EnemyTurn); i++) { Frame(g); each?.Invoke(g); } Agree(g); }
            // what the note says is on the picture too
            void Agree(Game g) { if (g.Phase == Phase.PlayerTurn && g.MarchNote?.Contains("HOSTILE IN SIGHT") == true && !g.Enemies.Any(e => e.Alive && Vision.Shows(e))) Fail($"(b) HOSTILE IN SIGHT beside {g.FoeCountHud}"); }
            // the key, long after whatever has just stopped (the pauses against a key pressed twice are real seconds)
            static void Press(Game g) { g._walkEnd = g._armedAt = -9; g.RequestEndTurn(); }
            // the player's end of turn, whether it wants to be asked twice or not
            void Enter(Game g) { int t = g._turnCount; Press(g); Settle(g); if (g._turnCount == t && g.Phase == Phase.PlayerTurn && g._orders.Count > 0 && !g.MarchWaits) { Press(g); Settle(g); } }
            // nobody about: the last hostile is walled into the furthest corner, or the mission would be won
            void Alone(Game g, Unit keep = null)
            {
                g.CachePresent = false; var last = g.Enemies[^1]; foreach (var e in g.Enemies) if (e != last && e != keep) { e.Alive = false; e.Hp = 0; }
                for (int x = g.Grid.W - 1; x >= 0; x--) for (int y = 0; y < g.Grid.H; y += g.Grid.H - 1) if (Vision.At(x, y) == Vision.Unseen && !g.MustReach().Any(q => Util.ChebyDist(q.x, q.y, x, y) < 3))
                {
                    for (int i = x - 1; i <= x + 1; i++) for (int j = y - 1; j <= y + 1; j++) if (g.Grid.InBounds(i, j)) g.Grid.Tiles[i, j] = (i, j) == (x, y) ? TileType.Floor : TileType.HighCover;
                    (last.X, last.Y) = (x, y); last.SyncPos(); last.PodId = 78; last.Alert = AlertLevel.Unaware; Look(g); return;
                }
            }
            // a tile some turns off, on the squad's floor
            (int x, int y) Far(Game g, int min, int max)
            {
                var u = g.MarchSquad[0]; var k = g.Known(); var c = k.CostMap(u.X, u.Y, null, out _, 99999); var d = g.Dangers(k); var l = new List<(int x, int y)>();
                for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) if (c[x, y] >= min && c[x, y] <= max && d[x, y] == 0 && g.Grid.IsFloor(x, y) && !g.Players.Any(p => p.X == x && p.Y == y)) l.Add((x, y));
                return l.Count == 0 ? (-1, -1) : l[l.Count / 2];
            }
            bool Send(Game g, (int x, int y) to, bool all = true) { g.Selected = g.MarchSquad[0]; g.SquadPicked = all; if (!all) g.RecomputeMoveCost(); g.MarchClick(to.x, to.y); return g._orders.Count > 0; }

            int.TryParse(Environment.GetEnvironmentVariable("SIGHTLINE_MARCHSEEDS"), out int wideSeeds); int.TryParse(Environment.GetEnvironmentVariable("SIGHTLINE_MARCHONE"), out int onlySeed); if (wideSeeds > 0) goto Stairs; if (Environment.GetEnvironmentVariable("SIGHTLINE_MARCHLEG") == "e") goto Towers; if (Environment.GetEnvironmentVariable("SIGHTLINE_MARCHLEG") == "w") goto Words;
            // ── (a) by order and by hand
            // (a walk that ends where a hostile comes into sight cannot be given by hand: the leg on the halt has that)
            bool halts0 = MarchHalts; MarchHalts = false;
            foreach (int floors in new[] { 0, 5 }) for (int seed = 0; seed < 16; seed++) foreach (bool alone in new[] { true, false })
            {
                string at = $"seed{seed} x{floors}{(alone ? "" : " with hostiles")}"; var g = Stage(seed, floors, Objective.Hack); if (alone) Alone(g);
                var to = floors > 0 && seed % 2 == 0 ? g.MainSite.Low : Far(g, 40, 70); if (to.Item1 < 0) continue;
                var log = new List<(int turn, int who, int x, int y)>(); var hashes = new Dictionary<int, ulong>(); var left = g.Players.Select(p => p.ActionsLeft).ToList(); int shy = 0;
                bool tasked = false;                        // whoever is let go for a task on the way stays with it
                void Watch(Game h)
                {
                    tasked |= h._marchNote?.Contains("IN REACH OF") == true;
                    for (int i = 0; i < h.Players.Count; i++)
                    {
                        var p = h.Players[i]; if (h.Phase == Phase.PlayerTurn && p.ActionsLeft == left[i] - 1 && h._anims.OfType<MoveStepAnim>().LastOrDefault(a => a.Unit == p) is { } last) log.Add((h._turnCount, i, last.Tx, last.Ty));
                        else if (h.Phase == Phase.PlayerTurn && p.ActionsLeft < left[i]) shy++;
                        left[i] = p.ActionsLeft;
                    }
                }
                if (!Send(g, to)) { if (alone && g._plan?.No == null && g.MarchNote == null) Fail($"(a) {at}: no order and no word"); continue; }
                marches++; Settle(g, Watch); int guard = 0;
                while (g._orders.Count > 0 && g.Phase == Phase.PlayerTurn && guard++ < 14) { int t = g._turnCount; hashes[t] = 0; Press(g); Settle(g, Watch); if (g._turnCount == t && g._orders.Count > 0) { Press(g); Settle(g, Watch); } }
                if (g._orders.Count > 0) Fail($"(a) {at}: still marching after {guard} turns, {g.Phase}: {string.Join(" ", g._orders.Select(o => $"{o.Key.X},{o.Key.Y}>{o.Value.Slot}"))}");
                if (alone && g._orders.Count == 0 && g.MarchNoteBad && !g._marchNote.Contains("IN REACH") && !g._marchNote.Contains("NEW CONTACT")) Fail($"(a) {at}: an empty board stopped it: {g._marchNote}");
                if (alone && !g.MarchNoteBad && !tasked) { var sq = g.MarchSquad; if (sq.Any(p => sq.Any(q => Util.TileDist(p.X, p.Y, q.X, q.Y) > 9))) Fail($"(a) {at}: they did not end near each other"); if (sq.Select(p => (p.X, p.Y)).Distinct().Count() != sq.Count) Fail($"(a) {at}: two on one tile"); }
                if (shy > 0) Fail($"(a) {at}: a stretch cost more than one action");
                steps += log.Count; turns += g._turnCount - 1; int end = g._turnCount; string Say(Game h) => $"t{h._turnCount} {h.Phase} p{h.Pressure} c{h.SquadConcealed} " + string.Join(" ", h.Players.Concat(h.Enemies).Select(p => $"{p.X},{p.Y}:{p.Hp}/{p.ActionsLeft}")) + $" rng{Util.Rng.Next()}";
                if (g.Phase != Phase.PlayerTurn) continue;
                string mine = Say(g);
                var b = Stage(seed, floors, Objective.Hack); if (alone) Alone(b); Settle(b); int n = 0;
                for (guard = 0; guard < 16 && b.Phase == Phase.PlayerTurn; guard++)
                {
                    for (; n < log.Count && log[n].turn == b._turnCount; n++) { var w = b.Selected = b.Players[log[n].who]; b.RecomputeMoveCost(); if (b.Grid.ReconstructPath(b._cameFrom, w.X, w.Y, log[n].x, log[n].y).Any(t => b.Dangers(b.Known())[t.x, t.y] != 0)) b.MoveCost = b.Grid.CostMap(w.X, w.Y, (x, y) => b.KnownOccupied(x, y, w) || b.Dangers(b.Known())[x, y] != 0, out b._cameFrom, w.MoveBudget, CanTraverse(w)); b.IssueMove(log[n].x, log[n].y); Settle(b); }
                    if (b._turnCount >= end) break;
                    b.EndPlayerTurn(); Settle(b);
                }
                if (n != log.Count) Fail($"(a) {at}: {n} of {log.Count} moves could be given by hand");
                else if (Say(b) is var hand && hand != mine) Fail($"(a) {at}: by hand it ends elsewhere\n      march {mine}\n      hand  {hand}"); else twins++;
            }

            MarchHalts = halts0;
            // a flat, scanned board with nothing on it; the last hostile stays walled in
            Game Bare(int seed)
            {
                var g = Stage(seed, 0, Objective.Eliminate); Alone(g); var gr = g.Grid; var last = g.Enemies[^1]; gr.ClearEdges(); gr.ClearHazards(); gr.ClearLevels(); gr.ClearGround(); g.CachePresent = false;
                for (int x = 0; x < gr.W; x++) for (int y = 0; y < gr.H; y++) { if (Util.ChebyDist(x, y, last.X, last.Y) > 1) gr.Tiles[x, y] = TileType.Floor; gr.Height[x, y] = 0; Vision.Tile[x, y] = Vision.Remembered; }
                int i = 0; foreach (var p in g.Players) { (p.X, p.Y) = (2 + i % 2, 4 + i++ * 2); p.SyncPos(); } Look(g); return g;
            }
            void Wall(Game g, int x, int gapY) { for (int y = 0; y < g.Grid.H - 1; y++) if (y != gapY) g.Grid.Tiles[x, y] = TileType.HighCover; }

            // ── (b) what stops it
            void Stop(string name, string say, Action<Game> happens, bool all = true, int floors = 0, bool foe = false)
            {
                int tried = 0;
                for (int seed = 0; seed < 5; seed++)
                {
                    var g = Stage(seed, floors); Settle(g); Alone(g, foe ? g.Enemies[0] : null);
                    if (foe) { var e = g.Enemies[0]; e.PodId = 77; Hide(g, e); g._mkFoes.Remove(e); }      // nobody has seen it yet, even where it stood in view of the landing
                    var to = Far(g, 55, 90); if (to.x < 0 || !Send(g, to, all)) continue; Enter(g); if (g._orders.Count == 0) continue;
                    tried++; g._marchNote = null; happens(g); var was = g.Players.Select(p => (p.X, p.Y, p.ActionsLeft)).ToList(); var spent = g.Players.Sum(p => p.ActionsLeft);
                    if (g._orders.Count > 0) { g.MarchWatch(); if (g._orders.Count > 0) { g._anims.Clear(); g._tickTurn = -1; g._walking = true; g.MarchTick(); } }
                    bool some = MarchPart && g._marchNote is { } told && told.Contains(" STAY") && told.Contains(say);      // it waits, says who stays, and only the others can go on
                    if (g._orders.Count > 0 && !some) Fail($"(b) {name}, seed{seed}: it marches on"); else if (g._marchNote?.Contains(say) != true) Fail($"(b) {name}, seed{seed}: it says '{g._marchNote}'"); else stops++;
                    if (!was.SequenceEqual(g.Players.Select(p => (p.X, p.Y, p.ActionsLeft)))) Fail($"(b) {name}, seed{seed}: somebody took another step");
                }
                if (tried == 0) Fail($"(b) {name}: never tried");
            }
            static void Hide(Game g, Unit e) { for (int x = g.Grid.W - 1; x >= 0; x--) for (int y = 0; y < g.Grid.H; y++) if (g.Grid.IsFloor(x, y) && Vision.At(x, y) == Vision.Unseen) { (e.X, e.Y) = (x, y); e.SyncPos(); e.Alert = AlertLevel.Unaware; Look(g); return; } }
            static void Show(Game g, Unit e, AlertLevel a)
            {
                (int x, int y) at = (-1, -1); float far = 0;
                for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++)
                    if (g.Grid.IsFloor(x, y) && Vision.At(x, y) == Vision.Visible && !g.Players.Any(p => p.X == x && p.Y == y) && g.Players.Min(p => Util.TileDist(p.X, p.Y, x, y)) is var d && d > far) { far = d; at = (x, y); }
                (e.X, e.Y) = at; e.SyncPos(); e.Alert = a; Look(g);
            }
            Unit Foe(Game g) => g.Enemies[0];
            Stop("an awake hostile", "HOSTILE IN SIGHT", g => Show(g, Foe(g), AlertLevel.Alert), foe: true);
            Stop("a new sleeper", "NEW CONTACT", g => Show(g, Foe(g), AlertLevel.Unaware), foe: true);
            Stop("a sleeper stirs", "NOTICED", g => { Show(g, Foe(g), AlertLevel.Unaware); g.Remember(); Foe(g).Alert = AlertLevel.Suspicious; }, foe: true);
            {   // one who sleeps, far off and told of once, walks to and fro: no news, however often. It is when it comes nearer or into sight of the way, and when it notices something
                bool calm0 = MarchCalm;
                foreach (bool calm in new[] { calm0, false })
                {
                    MarchCalm = calm; var g = Bare(1); var e = g.Enemies[0]; void At(int x, int y) { (e.X, e.Y) = (x, y); e.SyncPos(); e.Scanned = 9; Look(g); g._tickTurn = g._turnCount; }
                    e.Hp = e.MaxHp = 9; e.Alive = true; e.PodId = 77; e.Alert = AlertLevel.Unaware; g.SquadConcealed = false; At(30, 20); int cost = 0;
                    if (!Send(g, (14, 8))) { Fail($"(b) a patrol far off: '{g._marchNote}'"); break; }
                    foreach (var (x, y) in new[] { (31, 20), (32, 20), (31, 21), (30, 21), (30, 20) }) { At(x, y); g.MarchWatch(); if (g._orders.Count == 0) { cost++; Send(g, (14, 8)); } }
                    if (calm ? cost > 0 : cost < 4) Fail($"(b) a patrol far off, calm {calm}: {cost} of 5 steps stopped the march, '{g._marchNote}'"); if (!calm) continue;
                    foreach (var (x, y, a, say) in new[] { (24, 17, AlertLevel.Unaware, "COMES NEARER"), (28, 20, AlertLevel.Suspicious, "NOTICED"), (30, 21, AlertLevel.Alert, "HOSTILE IN SIGHT") })
                    {
                        e.Alert = AlertLevel.Unaware; At(30, 20); g.ResetMarch(); if (!Send(g, (14, 8))) { Fail($"(b) a patrol, {say}: no order, '{g._marchNote}'"); continue; }
                        e.Alert = a; At(x, y); g.MarchWatch(); if (g._orders.Count > 0 || g._marchNote?.Contains(say) != true) Fail($"(b) a patrol, {say}: {g._orders.Count} orders, '{g._marchNote}'"); else stops++;
                    }
                    // creeping up a tile at a time adds up, and stepping to where it sees the way is news although it came no nearer
                    e.Alert = AlertLevel.Unaware; At(30, 16); g.ResetMarch(); Send(g, (14, 8)); int crept = 0; while (g._orders.Count > 0 && crept < 12) { crept++; At(30 - crept, 16); g.MarchWatch(); } if (crept is < 3 or > 8) Fail($"(b) a patrol creeping up: told after {crept} tiles, '{g._marchNote}'");
                    g.Grid.ClearHazards(); At(24, 19); g.ResetMarch(); if (!Send(g, (13, 19))) Fail($"(b) a patrol by the way: no order, '{g._marchNote}'"); At(22, 19); g.MarchWatch(); if (g._orders.Count > 0 || g._marchNote?.Contains("NEAR THE WAY") != true) Fail($"(b) a patrol by the way: {g._orders.Count} orders, '{g._marchNote}'"); else stops++;
                    // and somebody else of its kind, told of by nobody, is
                    e.Alert = AlertLevel.Unaware; At(30, 20); g.ResetMarch(); Send(g, (14, 8)); g._mkFoes.Remove(e); g.MarchWatch(); if (g._orders.Count > 0) Fail("(b) a hostile nobody has told of did not stop the march");
                }
                MarchCalm = calm0;
            }
            {   // short of a sleeper that is shown, and short of the mark of one that is not any more
                var g = Bare(1); var e = g.Enemies[0]; e.Hp = e.MaxHp = 9; e.Alive = true; e.PodId = 77; e.Alert = AlertLevel.Unaware; g.SquadConcealed = false; (e.X, e.Y) = (24, 8); e.SyncPos(); e.Scanned = 9; Look(g); View3D.TrackSightings(g.Enemies);
                var who = new List<Unit> { g.MarchSquad[0] }; string seen = g.PlanMarch(who, (24, 9), null, false).But; if (seen != "SHORT OF THE HOSTILE") Fail($"(b) short of a sleeper: '{seen}'");
                (e.X, e.Y) = (30, 20); e.SyncPos(); e.Scanned = 0; Look(g); foreach (int x in Enumerable.Range(20, 9)) for (int y = 4; y < 13; y++) Vision.Tile[x, y] = Vision.Remembered; View3D.TrackSightings(g.Enemies);
                string mark = g.PlanMarch(who, (24, 9), null, false).But; if (Vision.Shows(e) || !View3D.LastSeen().Contains((24, 8))) Fail("(b) short of a mark: no mark to try it on"); else if (mark != "SHORT OF WHERE ONE WAS SEEN") Fail($"(b) short of the mark of one: '{mark}'");
            }
            Stop("a hit", "IS HIT", g => g.MarchSquad[1].Hp--);
            Stop("a soldier down", "IS DOWN", g => { var p = g.MarchSquad[1]; p.Hp = 0; p.Downed = true; });
            Stop("a soldier lost", "IS LOST", g => { var p = g.MarchSquad[1]; p.Hp = 0; p.Alive = false; });
            Stop("a shot that misses", "SHOT AT", g => g._anims.Add(new ShotAnim(Foe(g), g.MarchSquad[0], default)));
            Stop("concealment gone", "CONCEALED", g => { g._mkHidden = true; g.SquadConcealed = false; });
            Stop("somebody heard", "HEARD", g => g._heard.Add(2), floors: 5);
            Stop("a banner", "ARTILLERY INCOMING", g => g.ShowBanner("ARTILLERY INCOMING", true));
            Stop("reinforcements", "REINFORCEMENTS", g => { g.SpawnReinforcements(2, 99, "REINFORCEMENTS"); });
            Stop("bleeding", MarchAils ? "BLEEDS: -" : "IS HURT", g => g.MarchSquad[0].AddStatus(StatusKind.Bleed, 3));
            Stop("burning", MarchAils ? "BURNS: -" : "IS HURT", g => g.MarchSquad[0].AddStatus(StatusKind.Burning, 3));
            {   // whoever burned when the order was given can still be ordered to walk
                var g = Bare(3); g.SquadConcealed = false; g.MarchSquad[1].AddStatus(StatusKind.Burning, 9); var was = g.Players.Select(p => (p.X, p.Y)).ToList();
                if (!Send(g, (30, 8))) Fail($"(b) burning already: no order, '{g._marchNote}'"); Press(g); Settle(g); if (MarchAils) { Press(g); Settle(g); }      // it is said first, and the second press walks
                if (g._marchNote?.Contains("IS HURT") == true || was.SequenceEqual(g.Players.Select(p => (p.X, p.Y)))) Fail($"(b) burning already: nobody walks, '{g._marchNote}'"); else stops++;
            }
            {   // an order to one of them that has waited a turn: what MARCH ON would do is said by name, and not beside an order to everybody
                var g = Bare(3); var u = g.Players[1]; g._marchNote = null; g._walkedTurn = -1; g._orders[u] = new MarchOrder { Goal = (30, 8), Slot = (30, 8) };
                if (g.MarchNote?.Contains($"WALKS {u.Name},") != true) Fail($"(b) an old order: '{g.MarchNote}'"); g._orders[u].Squad = true; if (g.MarchNote != null) Fail($"(b) an order to everybody: '{g.MarchNote}'"); else stops++;
            }
            {   // the rearmost has no action left: said once, with the turn still there, and the same key then ends it
                var g = Bare(4); g.SquadConcealed = false; var last = g.MarchSquad[^1]; foreach (var p in g.MarchSquad) if (p != last) { p.X += 8; p.SyncPos(); } Look(g); last.ActionsLeft = 0;
                Send(g, (24, 8)); int t = g._turnCount, had = g.Players.Sum(p => p.ActionsLeft); Press(g); Settle(g);
                if (g._turnCount != t || g.MarchNote?.Contains($"WAITS FOR {last.Name}") != true || g.Players.Sum(p => p.ActionsLeft) != had || g._orders.Count < 4 || !g.MarchWaits) Fail($"(b) waiting for one without actions: turn {t} > {g._turnCount}, '{g.MarchNote}', {g._orders.Count} orders");
                Press(g); Settle(g); if (g._turnCount != t + 1 || g._orders.Count < 4) Fail($"(b) waiting for one without actions: the key then leaves turn {t} > {g._turnCount}, {g._orders.Count} orders, '{g.MarchNote}'"); else stops++;
            }
            for (int seed = 0; seed < 5; seed++)
            {   // a pickup: whoever can have it this turn is the one in hand, the others go on; MARCH ON leaves it and takes them along again
                var g = Stage(seed, 0); Settle(g); Alone(g); var to = Far(g, 55, 90); if (to.x < 0 || !Send(g, to)) continue; Enter(g); if (g._orders.Count < 4) continue;
                g.CachePresent = false; g._mkNear.Clear(); var u = g.MarchSquad[2]; var c = g.Grid.CostMap(u.X, u.Y, (x, y) => g.KnownOccupied(x, y, u), out _, u.MoveBudget); (g.CacheX, g.CacheY) = (-1, -1);
                for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) if (c[x, y] > 0 && !g.Standing().Legs.Any(l => l.Path.Contains((x, y)))) (g.CacheX, g.CacheY) = (x, y);
                if (g.CacheX < 0) continue; g.CachePresent = true; g.CacheTurnsLeft = 5; int had = g.Players.Sum(p => p.ActionsLeft), t = g._turnCount; Press(g); Settle(g); var who = g.Selected;
                if (g.MarchNote?.Contains($"INTEL IN REACH OF {who.Name}") != true || g._turnCount != t) { if (!g._orders.Values.Any()) continue; Fail($"(b) a pickup, seed{seed}: '{g.MarchNote}', {who.Name} in hand, turn {t} > {g._turnCount}"); continue; }
                g.RecomputeMoveCost(); if (!who.CanAct || g.MoveCost[g.CacheX, g.CacheY] is not > 0 || g.MoveCost[g.CacheX, g.CacheY] > who.MoveBudget) Fail($"(b) a pickup, seed{seed}: {who.Name} is in hand and cannot have it in one action");
                bool stopper = g._orders.Any(o => g.Leg(o.Key, o.Value.Slot, o.Value.Via, g.Known(), g.Dangers(g.Known()), new HashSet<Unit>(g.Players))?.Path.Contains((who.X, who.Y)) == true);      // in the only gap: they wait for them
                if (g.OnMarch(who) || g._orders.Count != 3 || !stopper && g.Players.Sum(p => p.ActionsLeft) >= had) Fail($"(b) a pickup, seed{seed}: {g._orders.Count} orders, and the others stood still: {string.Join(" ", g.Players.Select(p => $"{p.Name} {p.X},{p.Y}:{p.ActionsLeft}{(g._orders.TryGetValue(p, out var q) ? ">" + q.Slot : "")}"))}, cache {g.CacheX},{g.CacheY}, '{g._marchNote}'");
                if (!g.MarchWaits) Fail($"(b) a pickup, seed{seed}: END TURN ends the turn instead of marching on"); Press(g); Settle(g); if (!g.OnMarch(who) && g._turnCount == t && g._orders.Count > 0) Fail($"(b) a pickup, seed{seed}: marched on without {who.Name}"); stops++;
            }
            Stop("fire all round", "FIRE ON THE WAY", g => { foreach (var u in g.MarchSquad) for (int x = u.X - 1; x <= u.X + 1; x++) for (int y = u.Y - 1; y <= u.Y + 1; y++) if (g.Grid.InBounds(x, y) && (x, y) != (u.X, u.Y)) g.Grid.Fire[x, y] = 3; });
            bool wasPart = MarchPart; MarchPart = false;           // with it whoever stands under shells walks out from under them: leg (p) in MarchPartTest
            Stop("shells on the way", "ARTILLERY ON THE WAY", g =>
            {
                var u = g.MarchSquad[0]; int i = 0;
                foreach (var e in g.Enemies.Take(8)) { e.Alive = true; e.Hp = 3; e.Alert = AlertLevel.Unaware; Hide(g, e); }
                foreach (var p in g.MarchSquad) if (i < g.Enemies.Count) { var e = g.Enemies[i++]; e.HasSiege = true; e.ChargeTurns = 1; (e.ChargeX, e.ChargeY) = (p.X, p.Y); }
            });
            MarchPart = wasPart;
            Stop("sealed in", "NO WAY ON", g => { foreach (var u in g.MarchSquad) for (int x = u.X - 1; x <= u.X + 1; x++) for (int y = u.Y - 1; y <= u.Y + 1; y++) if (g.Grid.InBounds(x, y) && !g.Players.Any(p => p.X == x && p.Y == y)) g.Grid.Tiles[x, y] = TileType.HighCover; Look(g); });
            for (int seed = 0; seed < 5; seed++)
            {   // longer than it looked: a pause, before another step; the orders stand and the same key goes on
                var g = Stage(seed, 0); Settle(g); Alone(g); var to = Far(g, 55, 90); if (to.x < 0 || !Send(g, to)) continue; Enter(g); if (g._orders.Count < 4) continue;
                foreach (var o in g._orders.Values) (o.Left, o.LeftTo) = (-Detour, o.Slot); var was = g.Players.Select(p => (p.X, p.Y, p.ActionsLeft)).ToList(); int t = g._turnCount; Press(g); Settle(g);
                if (g.MarchNote?.Contains("LONGER THAN IT LOOKED. MARCH ON TAKES IT") != true || g._orders.Count != 4 || !g.MarchWaits || !was.SequenceEqual(g.Players.Select(p => (p.X, p.Y, p.ActionsLeft)))) Fail($"(b) a dead end, seed{seed}: '{g.MarchNote}', {g._orders.Count} orders, waits {g.MarchWaits}");
                Press(g); Settle(g); if (g._turnCount == t && was.SequenceEqual(g.Players.Select(p => (p.X, p.Y, p.ActionsLeft)))) Fail($"(b) a dead end, seed{seed}: the key did not go on"); stops++;
            }
            {   // after a stop with actions left the key asks, says who can still act, and pressed twice in a hurry it is one press
                var g = Stage(3, 0); Alone(g); Settle(g); Send(g, Far(g, 60, 95)); g.StopMarch("TESTED"); int t = g._turnCount; g._walkEnd = -9;
                g.RequestEndTurn(); if (!g.EndTurnArmed || g.MarchNote?.Contains("4 CAN STILL ACT") != true) Fail($"(b) a key press after a stop: '{g.MarchNote}'");
                g.RequestEndTurn(); if (g._turnCount != t || g.Phase != Phase.PlayerTurn) Fail("(b) a hurried double press after a stop ended the turn");
                g._armedAt = -9; g.RequestEndTurn(); if (g._turnCount == t && g.Phase == Phase.PlayerTurn) Fail("(b) a second press after a stop does not end the turn");
            }
            {   // seen in their turn and gone again: the note says so, and who
                var g = Stage(3, 5); Settle(g); Alone(g, g.Enemies[0]); Hide(g, g.Enemies[0]); Send(g, Far(g, 40, 90)); if (g._orders.Count == 0) Fail("(b) seen in their turn: no order"); g.Phase = Phase.EnemyTurn; Show(g, Foe(g), AlertLevel.Alert); g.MarchWatch();
                if (g._marchNote?.Contains($"{Foe(g).Name} CAME INTO SIGHT IN THEIR TURN, ") != true) Fail($"(b) seen in their turn: '{g._marchNote}'");
                // gone when it is the player's turn: the note names them and the floor, also with another one awake in sight, who would be taken for them
                string floor = View3D.FloorName(g.Grid.FloorAt(Foe(g).X)), gone = $"{Foe(g).Name} WAS SEEN IN THEIR TURN, {floor}, OUT OF SIGHT AGAIN"; var other = g.Enemies[^1]; Hide(g, Foe(g)); Show(g, other, AlertLevel.Alert);
                g._anims.Clear(); g._turnCount++; g.Phase = Phase.PlayerTurn; if (!g.AwakeInSight || g.Spotted(Foe(g))) Fail("(b) seen in their turn: nothing to test"); if (g.MarchNote?.Contains(gone) != true) Fail($"(b) seen in their turn and gone: '{g.MarchNote}', not '{gone}'");
            }
            {   // the first of its kind has a banner of its own: the march still says that it was their turn, and the floor
                string was = Environment.GetEnvironmentVariable("SIGHTLINE_NEWCONTACT"); Environment.SetEnvironmentVariable("SIGHTLINE_NEWCONTACT", "1");
                try
                {
                    var g = Stage(3, 5); Settle(g); Alone(g, g.Enemies[0]); Hide(g, g.Enemies[0]); Send(g, Far(g, 40, 90)); if (g._orders.Count == 0) Fail("(b) a first contact in their turn: no order"); g.Phase = Phase.EnemyTurn; g._midMet = true; Foe(g).Cls = "GRUNT"; g._seenArchetypes.Clear(); Show(g, Foe(g), AlertLevel.Alert);
                    g.CheckNewContact(); if (g.BannerText?.StartsWith("NEW CONTACT: ") != true) Fail($"(b) a first contact in their turn: the banner is '{g.BannerText}'"); if (g._orders.Count > 0 || g._marchNote?.Contains($"{Foe(g).Name} CAME INTO SIGHT IN THEIR TURN, ") != true) Fail($"(b) a first contact in their turn: '{g._marchNote}'");
                }
                finally { Environment.SetEnvironmentVariable("SIGHTLINE_NEWCONTACT", was); }
            }
            foreach (bool seen in new[] { true, false })
            {   // a death on the picture leaves no mark, also past the scan's reach where only the line of fire shows it; one nobody saw does, and it still stops
                var g = Bare(1); var e = g.Enemies[0]; var u = g.MarchSquad[0]; e.Alive = true; e.Hp = 1; e.PodId = 77; e.Alert = AlertLevel.Unaware; e.Scanned = 2; (e.X, e.Y) = (u.X + 13, u.Y); e.SyncPos(); View3D.Observe(g);
                if (!Vision.Shows(e) || Vision.At(e.X, e.Y) == Vision.Visible) Fail("(b) the marksman's target: not beyond the scan, or not shown"); var spot = (e.X, e.Y);
                if (!seen) { (e.X, e.Y) = (g.Grid.W - 1, g.Grid.H - 1); Wall(g, g.Grid.W - 3, -1); e.Scanned = 0; e.SyncPos(); View3D.Observe(g); if (Vision.Shows(e)) Fail("(b) the hidden target is shown"); }
                e.Hp = 0; g.KillUnit(e); View3D.Observe(g); g._anims.Clear(); bool mark = View3D.LastSeen().Contains(spot), near = g.Dangers(g.Known())[spot.X, spot.Y] != 0;
                if (mark == seen || near == seen) Fail($"(b) a death {(seen ? "everybody saw" : "nobody saw")}: mark {mark}, danger {near}");
            }
            Stop("called off", "CALLED OFF", g => g.OnEscape());
            {
                var g = Stage(1, 5); Settle(g); Alone(g); var s = g.MainSite; g.Selected = g.MarchSquad[0];
                foreach (var w in g.TowerWays) g._wiresKnown.Add(w);
                var p = g.PlanMarch(g.MarchSquad, (s.Upper.Doors[0].x, s.Upper.Doors[0].y), null, true); if (p.No?.Contains("LIVE WIRE") != true) Fail($"(b) known wires on every way: '{p.No}'");
                g._wiresKnown.Clear(); var one = s.Upper.Doors[0]; g._wiresKnown.Add(one);
                p = g.PlanMarch(g.MarchSquad, (one.x, one.y), null, true); if (p.No != null) Fail($"(b) one wired way of several: '{p.No}'");
                foreach (var l in p.Legs) { var at = (x: l.U.X, y: l.U.Y); foreach (var t in l.Path) { if (g.WireShown(at.x, at.y, t.x, t.y)) Fail("(b) the route goes through a known wire"); at = t; } }
            }
            // danger beside the way: the route goes round it, and so does every step
            for (int seed = 0; seed < 6; seed++)
            {
                var g = Stage(seed, 0); Alone(g); Settle(g); var to = Far(g, 45, 80); if (to.x < 0) continue;
                var r = new Random(seed); for (int i = 0; i < 60; i++) { int x = r.Next(g.Grid.W), y = r.Next(g.Grid.H); if (g.Grid.IsFloor(x, y) && (x, y) != to && !g.Players.Any(p => Util.ChebyDist(p.X, p.Y, x, y) < 2)) { g.Grid.Fire[x, y] = 99; Vision.Tile[x, y] = Vision.Remembered; } }
                if (!Send(g, to)) continue; bool burnt = false; int hp = g.Players.Sum(p => p.Hp);
                for (int t = 0; t < 8 && g._orders.Count > 0; t++) { Settle(g, h => burnt |= h.MarchSquad.Any(p => h.Grid.IsFire(p.X, p.Y) && Vision.At(p.X, p.Y) != Vision.Unseen)); Enter(g); }
                if (burnt || g.Players.Sum(p => p.Hp) < hp) Fail($"(b) seed{seed}: somebody walked through a fire everybody sees");
            }
            {   // others can still act: the first press walks and asks, the second ends the turn
                var g = Stage(3, 0); Alone(g); Settle(g); var to = Far(g, 60, 95); Send(g, to, all: false); Settle(g); int t = g._turnCount;
                if (g._orders.Count != 1) Fail($"(b) one soldier's order: {g._orders.Count} orders, '{g._marchNote}'");
                Press(g); Settle(g); if (!g.EndTurnArmed || g.Phase != Phase.PlayerTurn || g._turnCount != t) Fail($"(b) three soldiers with actions, and the turn ended unasked {g.EndTurnArmed} {g._turnCount} {t} {g._marchNote}");
                Press(g); Settle(g); if (g._turnCount == t) Fail("(b) the second press did not end the turn"); if (!g.MarchWaits) Fail("(b) the new turn does not offer to march on");
                Press(g); Settle(g); if (g._turnCount != t + 1 || !g.EndTurnArmed && g._orders.Count > 0) Fail("(b) MARCH ON ended the turn over three idle soldiers");
            }

            {   // a band of vents with one gap far off; then no gap at all
                foreach (bool gap in new[] { true, false })
                {
                    var g = Bare(1); int far = g.Grid.H - 2; bool inside = false; int hp = g.Players.Sum(p => p.Hp);
                    for (int y = 0; y < g.Grid.H; y++) if (!gap || y < far) g.Grid.Ground[9, y] = g.Grid.Ground[10, y] = GroundKind.Vent; g.Grid.AnyVent = true;
                    bool sent = Send(g, (17, 6)); if (sent != gap) Fail($"(b) vents, gap {gap}: ordered {sent}, '{g._marchNote}'"); if (!gap && g._marchNote?.Contains("VENT ON THE WAY") != true) Fail($"(b) vents all across: '{g._marchNote}'");
                    for (int t = 0; t < 12 && g._orders.Count > 0; t++) { Press(g); Settle(g, h => inside |= h.Players.Any(p => h.Grid.IsVent(p.X, p.Y))); }
                    if (inside || g.Players.Sum(p => p.Hp) < hp) Fail($"(b) vents, gap {gap}: somebody walked over a vent");
                    if (gap && g.MarchSquad.Any(p => p.X < 11)) Fail($"(b) vents with a gap: they did not get past, '{g._marchNote}'");
                }
            }
            {   // vents all across but one dry tile, and a comrade stands on it: the comrade is named, not the vents
                var g = Bare(1); var sq = g.MarchSquad; for (int y = 0; y < g.Grid.H; y++) if (y != 3) g.Grid.Ground[8, y] = GroundKind.Vent; g.Grid.AnyVent = true; (sq[0].X, sq[0].Y) = (5, 3); (sq[1].X, sq[1].Y) = (8, 3); sq[0].SyncPos(); sq[1].SyncPos(); Look(g);
                g.Selected = sq[0]; g.SquadPicked = false; var p = g.PlanMarch(new() { sq[0] }, (22, 3), null, false); if (p.No != null || p.But != $"BUT {sq[1].Name} HAS TO MAKE WAY") Fail($"(b) a comrade on the one dry tile: '{p.No}', '{p.But}'");
                Stats.ClearLog(); g.LogMarch("March: ", $"INTEL IN REACH OF {sq[0].Name}. MARCH ON LEAVES IT"); string log = Stats.CombatLog.LastOrDefault().Text ?? ""; if (!log.Contains($"INTEL in reach of {sq[0].Name}. MARCH ON leaves it")) Fail($"(b) the log says '{log}'");
            }
            {   // a watched lane: no order while the watcher is seen, no step once they are, and the plan itself keeps out of the lane
                var g = Bare(1); var e = g.Enemies[0]; Send(g, (24, 6)); e.Alive = true; e.Hp = 5; e.Ammo = 3; e.Alert = AlertLevel.Alert; (e.X, e.Y) = (12, 2); e.SyncPos(); e.OnOverwatch = true; Look(g);
                var was = g.Players.Select(p => (p.X, p.Y)).ToList(); Press(g); for (int i = 0; i < 30; i++) Frame(g);
                if (g._orders.Count > 0 || !was.SequenceEqual(g.Players.Select(p => (p.X, p.Y)))) Fail("(b) somebody marched on under a watcher's eye");
                if (Send(g, (24, 6))) Fail("(b) an order was taken with a watcher in sight");
                var d = g.Dangers(g.Known()); int lane = 0; for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) if (g.WatchCovers(e, x, y)) { lane++; if (d[x, y] == 0) { Fail($"(b) {x},{y} is watched and counts as safe"); x = 999; break; } }
                if (lane == 0) Fail("(b) the watcher watches nothing");
            }
            foreach (bool down in new[] { false, true })
            {   // a comrade in the only gap: named, not walked round by way of the whole board. Whoever can step aside is no reason to refuse; whoever lies there is
                var g = Bare(1); Wall(g, 8, 3); var sq = g.MarchSquad; (sq[0].X, sq[0].Y) = (5, 3); (sq[1].X, sq[1].Y) = (8, 3); sq[0].SyncPos(); sq[1].SyncPos(); var by = sq[1]; if (down) { by.Hp = 0; by.Downed = by.Stabilized = true; by.DownedTurns = 9; } Look(g);
                (g.HoverX, g.HoverY) = (22, 3); g.HoverValid = true; g.Selected = sq[0]; g.SquadPicked = false; g.RecomputeMoveCost(); g._plan = g.OrderFor(22, 3, out _, out _); string line = g.MarchLine(22, 3);
                if (!down && line != null) { bool scan = Vision.Enabled; Vision.Enabled = true; byte was = Vision.Tile[22, 3]; Vision.Tile[22, 3] = Vision.Remembered; for (int x = 0; x < 22; x++) for (int y = 0; y < g.Grid.H; y++) if (Vision.Tile[x, y] == Vision.Unseen) Vision.Tile[x, y] = Vision.Remembered; string known = g.MarchLine(22, 3); Vision.Tile[22, 3] = Vision.Unseen; string dark = g.MarchLine(22, 3); (Vision.Tile[22, 3], Vision.Enabled) = (was, scan); if (known.Contains("OR MORE") || dark?.Contains(" OR MORE") != true) Fail($"(b) over scanned ground '{known}', into the dark '{dark}'"); }
                bool sent = Send(g, (22, 3), all: false);
                if (down) { if (sent || g._marchNote?.Contains($"{by.Name} IS IN THE WAY") != true) Fail($"(b) a body in the gap: {g._orders.Count} orders, '{g._marchNote}'"); continue; }
                if (!sent || line?.EndsWith($"BUT {by.Name} HAS TO MAKE WAY") != true) { Fail($"(b) a comrade in the gap: {g._orders.Count} orders, '{line}'"); continue; }
                Press(g); Settle(g); if (g.Phase != Phase.PlayerTurn) Fail("(b) a comrade in the gap: the turn ended"); (by.X, by.Y) = (10, 6); by.SyncPos(); Look(g);
                for (int t = 0; t < 9 && g._orders.Count > 0; t++) Enter(g); if ((sq[0].X, sq[0].Y) != (22, 3)) Fail($"(b) the gap is free again and {sq[0].Name} stands at {sq[0].X},{sq[0].Y}: '{g._marchNote}'");
                g = Bare(1); Wall(g, 8, 3); if (!Send(g, (22, 3))) Fail($"(b) the whole squad through the same gap: '{g._marchNote}'");
            }
            foreach (int dx in new[] { 0, 4 })
            {   // a hostile asleep where they are sent, or a little before it: they go as far as is safe
                var g = Bare(1); var e = g.Enemies[0]; e.Alive = true; e.Hp = 4; e.PodId = 77; e.Alert = AlertLevel.Unaware; (e.X, e.Y) = (24, 8); e.SyncPos(); for (int y = 0; y < g.Grid.H - 1; y++) if (y is < 6 or > 10) g.Grid.Tiles[20, y] = TileType.HighCover;
                e.Scanned = 9; Look(g); if (!Vision.Shows(e)) { Fail("(b) the sleeper is not shown"); continue; }
                if (!Send(g, (25 + dx, 9))) { Fail($"(b) sent to a sleeper: '{g._marchNote}'"); continue; }
                var goal = g._orders.Values.First().Goal; var d = g.Dangers(g.Known()); if (g._orders.Values.Any(o => d[o.Slot.x, o.Slot.y] != 0) || Util.TileDist(goal.x, goal.y, 24, 8) > 9) Fail($"(b) short of a sleeper at 24,8 means {goal}");
                (e.X, e.Y) = (9, 8); e.SyncPos(); Look(g); g.Drop(); if (Send(g, (9, 9))) Fail("(b) a hostile a few steps off, and an order to walk there was taken");
            }
            {   // one who stays: a click on their card. The rest go, and somebody always does
                var g = Bare(1); var sq = g.MarchSquad; g.PickSquad(); g.ToggleStay(sq[2]); g._plan = null; g.MarchClick(24, 8);
                if (g._orders.Count != sq.Count - 1 || g.OnMarch(sq[2])) Fail($"(b) {sq[2].Name} stays: {g._orders.Count} orders of {sq.Count}"); var at = (sq[2].X, sq[2].Y); for (int t = 0; t < 9 && g._orders.Count > 0; t++) Enter(g);
                if ((sq[2].X, sq[2].Y) != at || sq.Where((_, i) => i != 2).Any(p => p.X < 18)) Fail($"(b) {sq[2].Name} stays: {string.Join(" ", sq.Select(p => (p.X, p.Y)))}, '{g._marchNote}'");
                if (g.SquadPicked || g.StayTag != "ALL BUT 1" || !g.LeftOut(sq[2]) || g.LeftOut(sq[0]) || g.StayHow?.StartsWith($"{sq[2].Name} STAYS") != true) Fail($"(b) {sq[2].Name} still stays, and before anybody is picked that reads '{g.StayTag}', card {g.LeftOut(sq[2])}, '{g.StayHow}'");
                g.PickSquad(); var free = sq[0]; bool vip = free.IsVip; free.IsVip = true; if (!g.Goes(free) || g.Goes(sq[2])) Fail("(b) a freed captive walks along and the card does not say GOES"); free.IsVip = vip;
                g.ToggleStay(sq[2]); if (g.StayTag != null || g.LeftOut(sq[2])) Fail($"(b) nobody stays any more: '{g.StayTag}'"); g.ToggleStay(sq[2]); g.PickSquad();
                foreach (var p in sq) if (!g._stay.Contains(p)) g.ToggleStay(p); if (g.MarchSquad.Count != 1) Fail($"(b) everybody stays: {g.MarchSquad.Count} left to go");
                var last = g.MarchSquad[0]; last.Hp = 0; last.Alive = false; if (g.MarchSquad.Count != sq.Count - 1 || !Send(g, (4, 8))) Fail($"(b) the only one who was to go has fallen: {g.MarchSquad.Count} go, '{g._marchNote}'");
            }
            {   // an awake one it has stopped for once this turn: a gap they are seen through in passing is no news, their sight at the end of a walk is, and so is a lane they watch
                var g = Bare(1); var e = g.Enemies[0]; e.Alive = true; e.Hp = 4; e.PodId = 77; e.Alert = AlertLevel.Alert; (e.X, e.Y) = (12, 2); e.SyncPos(); Look(g); Send(g, (24, 8)); foreach (var p in g.MarchSquad) g._orders[p] = new MarchOrder { Goal = (24, 8), Slot = (24, 8), Squad = true, Acts = 2 };
                if (g.News() == null) Fail("(b) an awake hostile in sight is no news"); g.StopMarch("TESTED"); g._anims.Add(new WaitAnim(1f)); string passing = g.News(); e.OnOverwatch = true; string watches = g.News(); e.OnOverwatch = false; e.X++; string moved = g.News(); e.X--; g._anims.Clear();
                if (passing != null || watches == null || moved == null || g.News() == null) Fail($"(b) told once: in passing '{passing}', on watch '{watches}', moved '{moved}', at rest '{g.News()}'");
            }
            {   // broken and running: it stops a march once, then forbids none and stops none, until it shoots or is about to rally; SIGHTLINE_MARCHROUTED=0 as before
                bool runs0 = MarchRouted;
                foreach (bool on in new[] { runs0, false })
                {
                    MarchRouted = on; var g = Bare(1); var e = g.Enemies[0]; Look(g); if (!Send(g, (24, 8))) { Fail($"(b) routed: no order, '{g._marchNote}'"); break; }
                    e.Alive = true; e.Hp = e.MaxHp = 9; e.PodId = 77; e.Alert = AlertLevel.Alert; e.Routed = 3; (e.X, e.Y) = (12, 2); e.SyncPos(); Look(g); if (!g.Runs(e) == on) Fail($"(b) routed: it runs {g.Runs(e)}");
                    g._tickTurn = g._turnCount; g.MarchWatch(); if (g._orders.Count > 0 || g._marchNote?.Contains(on ? "FLEEING" : "HOSTILE IN SIGHT") != true) Fail($"(b) routed, first seen, {on}: {g._orders.Count} orders, '{g._marchNote}'");
                    bool sent = Send(g, (24, 8)); if (sent != on) Fail($"(b) routed, in sight, {on}: {g._orders.Count} orders, '{g._marchNote}'"); if (!on) continue;
                    g._tickTurn = g._turnCount; (e.X, e.Y) = (15, 2); e.SyncPos(); Look(g); g.MarchWatch(); if (g._orders.Count == 0) Fail($"(b) routed and running on: '{g._marchNote}'");
                    e.Routed = 1; g.MarchWatch(); if (g.Runs(e) || g._orders.Count > 0) Fail("(b) it rallies next, and the march goes on"); if (Send(g, (24, 8))) Fail("(b) it rallies next, and a march sets out");
                }
                MarchRouted = runs0;
            }
            {   // a pod with a trick: the march says who it was
                var g = Bare(1); Send(g, (24, 8)); var e = g.Enemies[0]; e.Alive = true; e.Hp = 4; e.PodId = 77; e.Alert = AlertLevel.Alert; e.Answer = AnswerKind.Aid; (e.X, e.Y) = (9, 8); e.SyncPos(); Look(g); g.MeetAnswer();
                if (g._marchNote?.Contains($"{e.Name} IN SIGHT ({Answers.Name(AnswerKind.Aid)})") != true) Fail($"(b) an aid station stops it: '{g._marchNote}'");
            }
            {   // whoever has the drive goes neither first nor alone, and the last action of nobody is spent beside ground nobody has looked at
                var g = Bare(1); var sq = g.MarchSquad; for (int i = 0; i < sq.Count; i++) { sq[i].Cls = i == 0 ? "RANGER" : "GUNNER"; sq[i].Mobility = i == 0 ? 7 : 6; } (sq[0].X, sq[0].Y) = (6, 8); sq[0].SyncPos(); g.Carrier = sq[0];
                for (int x = 14; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) Vision.Tile[x, y] = Vision.Unseen; Look(g); for (int x = 16; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) if (Vision.Tile[x, y] == Vision.Remembered) Vision.Tile[x, y] = Vision.Unseen;
                if (!Send(g, (g.Grid.W - 6, 8))) Fail($"(b) the drive: '{g._marchNote}'"); int spent = 0, front = 0;
                for (int t = 0; t < 14 && g._orders.Count > 0; t++)
                {
                    var acts = sq.ToDictionary(p => p, p => p.ActionsLeft);
                    Press(g); Settle(g, h => { if (h.Phase != Phase.PlayerTurn || h._anims.Count > 0) return; foreach (var p in sq) { if (p.ActionsLeft == 0 && acts[p] == 1 && h.BesideTheDark(h.Known(), p.X, p.Y)) spent++; acts[p] = p.ActionsLeft; } front = Math.Max(front, sq[0].X < 9 ? 0 : sq[0].X - sq.Skip(1).Max(p => p.X)); });
                    if (g._orders.Count > 0 && !g.MarchWaits && g.Phase == Phase.PlayerTurn) { Press(g); Settle(g); }
                }
                if (spent > 0 || front > 1) Fail($"(b) the drive and the last action: {spent} spent beside the dark, {sq[0].Name} {front} tiles in front"); if (sq.Any(p => Util.TileDist(p.X, p.Y, g.Grid.W - 6, 8) > 6)) Fail($"(b) the drive: not all there, '{g._marchNote}'");
            }
            {   // a hostile comes into sight while the foremost walks on the last action: the walk ends there, in cover if there is some beside it, and not at its end. SIGHTLINE_MARCHHALTS=0 fails
                var far = new int[2]; bool was = MarchHalts;
                for (int k = 0; k < 2; k++)
                {
                    MarchHalts = k == 1 && was; var g = Bare(1); Look(g); var sq = g.MarchSquad; foreach (var p in sq) p.Mobility = 6; if (!Send(g, (g.Grid.W - 4, 8))) Fail($"(b) the halt: '{g._marchNote}'"); foreach (var p in sq) p.ActionsLeft = 1;
                    g.Grid.Tiles[12, 2] = TileType.Floor; Unit walks = null; int x0 = 0; var e = g.Enemies[0];
                    for (int i = 0; i < 400 && g._orders.Count > 0 && g.Phase == Phase.PlayerTurn; i++)
                    {
                        if (i == 0) { g._walkEnd = g._armedAt = -9; g.RequestEndTurn(); }
                        g.Update(0.05f); Look(g); if (walks == null && g._anims.FirstOrDefault(a => a is MoveStepAnim) is MoveStepAnim m) { walks = m.Unit; x0 = walks.X; }
                        if (walks != null && walks.X > x0 && !e.Alive) { e.Alive = true; e.Hp = 4; e.Alert = AlertLevel.Alert; (e.X, e.Y) = (walks.X + 9, walks.Y); e.SyncPos(); Look(g); }
                    }
                    for (int i = 0; i < 100 && g._anims.Count > 0; i++) { g.Update(0.05f); Look(g); } far[k] = walks == null ? -1 : walks.X - x0;
                    if (!e.Alive || g._marchNote?.Contains("IN SIGHT") != true) Fail($"(b) the halt: nobody came into sight, '{g._marchNote}'");
                }
                MarchHalts = was; if (far[0] < 4 || far[1] < 1 || far[1] > far[0] - 2) Fail($"(b) a hostile in sight after one step of the last action: the walk goes on for {far[1]} tiles, {far[0]} without the rule");
            }
            foreach (int seed in new[] { 0, 1, 2, 3, 4, 5 })
            {   // at the task: it says so while the others are still on their way
                var g = Stage(seed, 0); Alone(g); Settle(g); foreach (var (x, y, what) in View3D.Wanted(g).Take(1).ToList())
                {
                    if (!Send(g, (x, y)) && !Send(g, (x + 1, y)) && !Send(g, (x, y + 1)) && !Send(g, (x - 1, y))) { if (g.Grid.FloorAt(x) == 0 || g._marchNote?.Contains("NO WAY UP SCANNED") != true) Fail($"(b) task, seed{seed}: no order, '{g._marchNote}'"); continue; }
                    bool told = false; void Hear(Game h) { if (h._marchNote?.Contains($"{what} IN REACH OF {h.Selected?.Name}") == true) told = true; }
                    for (int t = 0; t < 14 && g._orders.Count > 0; t++) { Hear(g); Press(g); Settle(g); Hear(g); }
                    if (!told || !g.Grid.Near(g.Selected.X, g.Selected.Y, x, y, 1)) Fail($"(b) task, seed{seed}: at the {what} it says '{g._marchNote}'"); else tasks++;
                }
            }
            foreach (bool carry in new[] { false, true })
            {   // the captive, or a body on the shoulder: behind the guns all the way, and nobody left behind
                var g = Bare(1); var sq = g.MarchSquad; var weak = sq[0]; if (carry) { var b = sq[3]; b.Hp = 0; b.Downed = b.Stabilized = true; b.DownedTurns = 9; if (Send(g, (26, 8))) Fail("(b) the squad marched away from somebody who is down"); weak.Carrying = b; b.CarriedBy = weak; (b.X, b.Y) = (weak.X, weak.Y); } else { weak.IsVip = true; g.Vip = weak; g.CaptiveLocked = false; }
                (weak.X, weak.Y) = (6, 8); weak.SyncPos(); Look(g); var guns = g.MarchSquad.Where(p => p != weak).ToList();
                if (!Send(g, (26, 8))) { Fail($"(b) carry {carry}: '{g._marchNote}'"); continue; }
                if (g.Foremost() == weak) Fail($"(b) carry {carry}: nearest the goal, {weak.Name} is the one in hand when it pauses");
                for (int t = 0; t < 14 && g._orders.Count > 0; t++)
                {
                    Press(g); Settle(g, h => { if (h._anims.Count == 0 && weak.X > 7 && weak.X < 22 && guns.All(p => p.X < weak.X - 1)) Fail($"(b) carry {carry}, turn {h._turnCount}: {weak.Name} at {weak.X} in front of everybody ({string.Join(",", guns.Select(p => p.X))})"); });
                    if (g._orders.Count > 0 && g.MarchSquad.Max(p => p.X) - g.MarchSquad.Min(p => p.X) > 11) Fail($"(b) carry {carry}: strung out {string.Join(",", g.MarchSquad.Select(p => p.X))}");
                }
                if (g.MarchSquad.Any(p => Util.TileDist(p.X, p.Y, 26, 8) > 6)) Fail($"(b) carry {carry}: not all there, {string.Join(" ", g.MarchSquad.Select(p => (p.X, p.Y)))} '{g._marchNote}'");
            }
            {   // a click on the tile of one of their own sends the squad there, it does not pick them
                var g = Bare(1); var p = g.MarchSquad[3]; (p.X, p.Y) = (20, 8); p.SyncPos(); Look(g); g.SquadPicked = true; g.BoardAct(20, 8);
                if (!g._orders.Values.Any(o => o.Squad && o.Goal == (20, 8))) Fail($"(b) the squad sent to where {p.Name} stands: {g._orders.Count} orders, '{g._marchNote}'");
            }
            {   // the whole squad sent into a wall: told why, and still asked where to
                var g = Bare(1); g.Grid.Tiles[14, 8] = TileType.HighCover; Look(g); g.SquadPicked = true; (g.HoverX, g.HoverY, g.HoverValid) = (14, 8, true);
                g.MarchHover(); if (g.MarchLine(14, 8)?.Contains("NOBODY CAN STAND THERE") != true) Fail($"(b) the squad pointed at a wall: the line at the pointer is '{g.MarchLine(14, 8)}'");
                if (!g.MarchClick(14, 8) || g.MarchNote?.Contains("NOBODY CAN STAND THERE") != true || !g.SquadPicked || g._orders.Count > 0) Fail($"(b) the squad into a wall: '{g.MarchNote}', {g._orders.Count} orders");
            }
            {   // an order alone costs nothing, and Esc takes it back
                var g = Bare(1); var was = g.Players.Select(p => (p.X, p.Y, p.ActionsLeft)).ToList(); Send(g, (26, 8), all: false); Settle(g);
                if (g._orders.Count != 1 || !was.SequenceEqual(g.Players.Select(p => (p.X, p.Y, p.ActionsLeft)))) Fail("(b) the click alone moved somebody"); g.OnEscape(); if (g._orders.Count > 0) Fail("(b) Esc did not take the order back");
            }

            {   // what is in the way stands beside the way: only a diagonal is open, and one of its two corners is taken
                Game Corner() { var g = Bare(1); for (int x = 3; x < 10; x++) for (int y = 3; y < 10; y++) g.Grid.Tiles[x, y] = x is 5 or 6 && y is 5 or 6 ? TileType.Floor : TileType.HighCover; var u = g.Players[0]; (u.X, u.Y) = (5, 5); u.SyncPos(); return g; }
                foreach (bool fire in new[] { true, false })
                {
                    var g = Corner(); var u = g.Players[0]; var a = g.Players[1]; var b = g.Players[2];
                    if (fire) g.Grid.Fire[5, 6] = g.Grid.Fire[6, 5] = 3; else { (a.X, a.Y, b.X, b.Y) = (6, 5, 5, 6); a.SyncPos(); b.SyncPos(); }
                    Look(g); string no; try { var p = g.PlanMarch(new() { u }, (6, 6), null, false); no = p.No ?? p.But; } catch (Exception e) { no = e.GetType().Name; }
                    if (fire ? no != "FIRE ON THE WAY" : no != $"BUT {a.Name} HAS TO MAKE WAY" && no != $"BUT {b.Name} HAS TO MAKE WAY") Fail($"(b) both corners of the only step {(fire ? "burn" : "are taken")}: '{no}'");
                }
            }

            // ── (c) nothing about what is hidden
            static string Plan(Game g, (int x, int y) to, (int, int, int, int)? via, bool all)
            {
                var p = g.PlanMarch(all ? g.MarchSquad : new() { g.MarchSquad[0] }, to, via, all);
                return p.No + "|" + string.Join(";", p.Legs.Select(l => $"{l.U.Name}>{l.Slot} {string.Join(" ", l.Path)} [{string.Join(",", l.Ends)}]"));
            }
            for (int seed = 0; seed < 24; seed++)
            {
                var g = Stage(seed, seed % 2 * 5); Settle(g); var gr = g.Grid; var r = new Random(seed);
                var goals = new List<((int x, int y) t, (int, int, int, int)? via)>(); for (int i = 0; i < 12; i++) { int x = r.Next(gr.AW), y = r.Next(gr.H); if (gr.InBounds(x, y)) goals.Add(((x, y), null)); }
                foreach (var w in g.TowerWays) goals.Add(((w.x, w.y), w));
                var before = goals.Select((q, i) => Plan(g, q.t, q.via, i % 2 == 0)).ToList(); string news = g.News();
                foreach (var e in g.Enemies) if (!Vision.Shows(e)) for (int k = 0; k < 400; k++)
                { int x = r.Next(gr.AW), y = r.Next(gr.H); if (!gr.IsFloor(x, y) || Vision.At(x, y) == Vision.Visible) continue; (e.X, e.Y) = (x, y); e.SyncPos(); e.Alert = (AlertLevel)r.Next(3); e.OnOverwatch = r.Next(2) == 0; break; }
                var ways = new HashSet<(int, int)>(g.Sites.SelectMany(s => s.Floors).Where(s => s.Upper != null).SelectMany(s => s.Ladders.Select(l => (l.x, l.y)).Append(s.Foot).Append(s.Low).Append(s.High)));
                for (int x = 0; x < gr.AW; x++) for (int y = 0; y < gr.H; y++) if (gr.InBounds(x, y) && Vision.At(x, y) == Vision.Unseen && !ways.Contains((x, y)))
                { if (r.Next(3) == 0) gr.Tiles[x, y] = (TileType)r.Next(3); if (r.Next(9) == 0) gr.Fire[x, y] = 3; if (x < gr.W && r.Next(6) == 0) gr.Height[x, y] = r.Next(3); }
                for (int x = 1; x < gr.AW; x++) for (int y = 0; y < gr.H; y++) if (Vision.FaceVAt(x, y, 0) == Vision.Unseen && Vision.FaceVAt(x, y, 1) == Vision.Unseen && r.Next(4) == 0) gr.EdgeV[x, y] = EdgeKind.High;
                var after = goals.Select((q, i) => Plan(g, q.t, q.via, i % 2 == 0)).ToList(); plans += goals.Count;
                for (int i = 0; i < goals.Count; i++) if (before[i] != after[i]) { Fail($"(c) seed{seed}: the hidden board shows in the order to {goals[i].t}\n      {before[i]}\n      {after[i]}"); break; }
                if (g.News() != news) Fail($"(c) seed{seed}: hostiles nobody sees are news: {g.News()}");
            }

            // ── (e) four soldiers and a tower with nobody in it: floor after floor to the drive, by orders and one deed. They queue at the ladders
            // and arrive together; nobody is told that a comrade blocks the way, and whoever is put in the player's hand can do what is in reach
            static List<(int x, int y)> FeetOf(Game g, int f) { var l = new List<(int x, int y)>(); for (int x = 0; x < g.Grid.AW; x++) for (int y = 0; y < g.Grid.H; y++) if (g.Grid.InBounds(x, y) && g.Grid.FloorAt(x) == f && g.WayUpAt(x, y) != null) l.Add((x, y)); return l; }
            // one soldier beside a way up, with the actions for it: the click climbs now and spends nobody else's turn. From further off it is a march like any other
            int now = 0, later = 0; for (int seed = 0; seed < 12; seed++) foreach (bool far in new[] { false, true })
            {
                var g = Stage(seed, 5); Alone(g); Settle(g); var u = g.MarchSquad[0]; var foot = FeetOf(g, 0).First(); var c = g.Known().CostMap(foot.x, foot.y, null, out _, 99999);
                var from = Enumerable.Range(0, g.Grid.W * g.Grid.H).Select(i => (x: i % g.Grid.W, y: i / g.Grid.W)).Where(q => g.Grid.FloorAt(q.x) == 0 && g.Grid.IsFloor(q.x, q.y) && g.UnitAt(q.x, q.y) == null && c[q.x, q.y] is > 0 and var d && (far ? d > 60 : d <= 4)).FirstOrDefault((-1, -1)); if (from.Item1 < 0) continue;
                (u.X, u.Y) = from; u.SyncPos(); Look(g); int t = g._turnCount, rest = g.Players.Where(p => p != u).Sum(p => p.ActionsLeft); g.Selected = u; g.RecomputeMoveCost(); (g.HoverX, g.HoverY, g.HoverValid) = (foot.x, foot.y, true); g._plan = g.OrderFor(foot.x, foot.y, out _, out _); string line = g.MarchLine(foot.x, foot.y);
                g.SquadPicked = false; g.MarchClick(foot.x, foot.y); Settle(g); bool climbed1 = g.Grid.FloorAt(u.X) == 1;
                bool says = line?.Contains("THIS TURN") == true; if (says != climbed1 || climbed1 == g._orders.Count > 0 || far && says) Fail($"(e) seed{seed}, one {(far ? "far from" : "beside")} the way up: on floor {g.Grid.FloorAt(u.X)}, the line said '{line}', the note '{g._marchNote}'"); else if (says) now++; else later++;
                if (g._turnCount != t || g.Players.Where(p => p != u).Sum(p => p.ActionsLeft) != rest) Fail($"(e) seed{seed}: the climb of one ended the turn");
            }
            if (now < 3 || later < 3) Fail($"(e) vacuous: {now} climbs of one at once, {later} by march");
            Towers:
            // the last four boards are those where the squad, whoever stood nearest going first, closed up behind the one set aside and walled them in
            bool rank0 = MarchRank; var heads = new HeadCount();
            for (int run = 0; run < 16; run++)
            {
                int seed = run < 12 ? run : new[] { 1, 5, 7, 9 }[run - 12]; MarchRank = rank0 && run < 12;
                var g = Stage(seed, 5, Objective.Steal); Alone(g); Settle(g); string log = ""; int turn0 = g._turnCount; var drive = g.LootTile; int up = g.Grid.FloorAt(drive.x); Unit told = null;
                for (int guard = 0; guard < 40 && g.Phase == Phase.PlayerTurn; guard++)
                {
                    int low = g.MarchSquad.Min(p => g.Grid.FloorAt(p.X)); if (low == up && told != null) break;
                    if (g.MarchNote?.Contains("DRIVE IN REACH OF") == true && told == null)
                    {
                        told = g.Selected; g.RecomputeMoveCost(); (int x, int y) at = (-1, -1); if (g.Grid.Near(told.X, told.Y, drive.x, drive.y, 1)) at = (told.X, told.Y);
                        for (int x = drive.x - 1; x <= drive.x + 1 && at.x < 0; x++) for (int y = drive.y - 1; y <= drive.y + 1; y++) if (g.Grid.InBounds(x, y) && g.Grid.Near(x, y, drive.x, drive.y, 1) && g.MoveCost?[x, y] is > 0 and var c && c <= told.MoveBudget) { at = (x, y); break; }
                        if (!g.MarchNote.Contains($"OF {told.Name}") || at.x < 0 || told.ActionsLeft < (at == (told.X, told.Y) ? 1 : 2)) { Fail($"(e) seed{seed}: '{g.MarchNote}', but {told.Name} is in hand with {told.ActionsLeft} actions"); break; }
                        if (at != (told.X, told.Y)) { g.IssueMove(at.x, at.y); Settle(g); } if (!g.CanGrab(told)) Fail($"(e) seed{seed}: {told.Name} got there and cannot take it");
                    }
                    if (g._orders.Count == 0 && low < up)
                    {
                        var aim = FeetOf(g, low).OrderBy(w => Util.TileDist(w.x, w.y, g.MarchSquad[0].X, g.MarchSquad[0].Y)).First(); if (!Send(g, aim)) { Fail($"(e) seed{seed}, turn {g._turnCount}: no order up from {low}, '{g._marchNote}'"); break; }
                    }
                    else if (g._orders.Count == 0) { if (!Send(g, drive)) foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) if (g._orders.Count == 0 && g.Grid.InBounds(drive.x + dx, drive.y + dy)) Send(g, (drive.x + dx, drive.y + dy)); }
                    int t = g._turnCount; g._marchNote = null; Press(g); Settle(g, h => { if (run < 12) heads.Look(h, run); });
                    if (g.MarchNote is { } n) { log += $" t{t} {n} [{string.Join(" ", g.MarchSquad.Select(p => $"{g.Grid.FloorAt(p.X)}:{p.ActionsLeft}"))}];"; if (n.Contains("IN THE WAY") || n.Contains("NO WAY") || n.Contains("BLOCKED")) Fail($"(e) seed{seed}: {n}"); }
                    if (g._turnCount == t && g.Phase == Phase.PlayerTurn && !g.MarchWaits && !(g.MarchNote?.Contains("DRIVE IN REACH") == true && told == null)) { g.EndPlayerTurn(); Settle(g); }
                }
                if (run < 12) climbed += g._turnCount - turn0; if (told == null || g.MarchSquad.Any(p => g.Grid.FloorAt(p.X) != up)) Fail($"(e) seed{seed}: after {g._turnCount - turn0} turns on floors {string.Join(",", g.MarchSquad.Select(p => g.Grid.FloorAt(p.X)))} of {up}, told {told?.Name};{log}");
                if (Environment.GetEnvironmentVariable("SIGHTLINE_AILOG") == "1") Console.WriteLine($"  climb seed{seed}: {g._turnCount - turn0} turns;{log}");
            }

            MarchRank = rank0; heads12 = $"; there {heads.Heads} times somebody spent on a head with others below, {heads.Alone} of them alone"; if (heads.Heads > 0) Fail($"(e) somebody without an action on the head of a way that others have still to come up:{heads.Log}"); if (Environment.GetEnvironmentVariable("SIGHTLINE_AILOG") == "1") Console.WriteLine(heads.Log);

            Stairs:
            if (Environment.GetEnvironmentVariable("SIGHTLINE_MARCHLEG") is null or "u") { var pace = MarchPaceTest(wideSeeds, g => Alone(g), (g, to) => Send(g, to), (g, w) => Settle(g, w), Look); heads12 += pace.sum; foreach (var t in pace.bad) Fail(t); }
            if (Environment.GetEnvironmentVariable("SIGHTLINE_MARCHLEG") is null or "t") { var head = MarchHeadTest(wideSeeds, g => Alone(g), (g, to) => Send(g, to), (g, w) => Settle(g, w), Look); heads12 += head.sum; foreach (var t in head.bad) Fail(t); }
            // ── (f) six soldiers and one stair. In an empty building of five floors nobody on foot needs more than a turn for a floor, so a squad that takes much
            // longer queues; and whoever is up first does not end a turn far in front.
            // SIGHTLINE_MARCHMEET=0 fails on seed 36: two who want past each other in a passage wait until nobody else has anywhere to go. Many seeds end 409 turns for 144 floors, 19 tiles
            int queued = 0, floorsUp = 0, apart = 0;
            if (Environment.GetEnvironmentVariable("SIGHTLINE_MARCHLEG") is null or "f") foreach (int seed in onlySeed > 0 ? new[] { onlySeed } : wideSeeds > 0 ? Enumerable.Range(0, wideSeeds) : Enumerable.Range(0, 8).Append(36))
            {
                int apartHere = 0, turnsHere = 0; string tale = "";
                Storeys.Tower = 5; var g = StageBoard(7300 + seed, 9, Objective.Steal); while (g._run.Squad.Count < 6) g._run.Squad.Add(Mission.MakeRecruit());
                foreach (var u in g._run.Squad) u.Benched = false; g.SetupMission(9); Look(g); Alone(g); Settle(g); int men = g.MarchSquad.Count; if (men != 6) Fail($"(f) seed{seed}: {men} soldiers");
                for (int up = 1; up <= 2; up++)
                {
                    int turn0 = g._turnCount; floorsUp++;
                    for (int guard = 0; guard < 12 && g.Phase == Phase.PlayerTurn && g.MarchSquad.Any(p => g.Grid.FloorAt(p.X) < up); guard++)
                    {
                        if (g._orders.Count == 0)
                        {
                            var last = g.MarchSquad.OrderBy(p => g.Grid.FloorAt(p.X)).First(); var way = g.Grid.CostMap(last.X, last.Y, null, out _, 99999);
                            if (!Send(g, FeetOf(g, g.Grid.FloorAt(last.X)).OrderBy(w => way[w.x, w.y]).First())) { Fail($"(f) seed{seed}: no order up, '{g._marchNote}'"); break; }
                        }
                        int t = g._turnCount; Enter(g); if (g._turnCount == t && g.Phase == Phase.PlayerTurn && !g.MarchWaits) { g.EndPlayerTurn(); Settle(g); }
                        if (g._orders.Count == 0) continue;
                        var to = g.Grid.CostMap(g._orders.First().Value.Goal.x, g._orders.First().Value.Goal.y, null, out _, 99999, toward: true); var over = g.Grid.CostMap(g._orders.First().Value.Goal.x, g._orders.First().Value.Goal.y, null, out _, 99999, true, toward: true); var far = g.MarchSquad.Select(p => (CanTraverse(p) ? over : to)[p.X, p.Y] / 2).ToList(); apart = Math.Max(apart, far.Max() - far.Min()); apartHere = Math.Max(apartHere, far.Max() - far.Min()); if (wideSeeds > 0) tale += $"\n      t{t} up{up} apart {far.Max() - far.Min()}: {string.Join(" ", g.MarchSquad.Select(p => $"{p.Cls[..3]} {p.X},{p.Y} F{g.Grid.FloorAt(p.X)} d{to[p.X, p.Y] / 2}"))} goal {g._orders.First().Value.Goal} '{g._marchNote}'"; if (onlySeed > 0) { var kk = g.Known(); foreach (var (uu, oo) in g._orders) if (g.Leg(uu, oo.Slot, oo.Via, kk, g.Dangers(kk), new HashSet<Unit>(g._orders.Keys)) is { } ll) tale += $"\n         {uu.Cls[..3]} a{uu.ActionsLeft} {uu.X},{uu.Y}>{oo.Slot} cost {ll.Cost}: {string.Join(" ", ll.Path.Zip(ll.Cum).Take(26).Select(z => $"{z.First.x},{z.First.y}:{z.Second}"))}"; }
                    }
                    queued += g._turnCount - turn0; turnsHere += g._turnCount - turn0; if (g.MarchSquad.Any(p => g.Grid.FloorAt(p.X) < up)) Fail($"(f) seed{seed}: not all on floor {up} after {g._turnCount - turn0} turns, '{g._marchNote}'");
                    if (g.Phase == Phase.PlayerTurn && g.MarchSquad.Any(p => p.ActionsLeft < 2)) { g.Drop(); g.EndPlayerTurn(); Settle(g); }
                }
                if (wideSeeds > 0) Console.WriteLine($"  (f) seed{seed} turns {turnsHere} apart {apartHere}{(apartHere > 20 ? tale : "")}");
            }
            queue = $"six soldiers {floorsUp} floors in {queued} turns, {apart} tiles apart at worst";
            if (queued > 50 && wideSeeds == 0) Fail($"(f) {queued} turns for {floorsUp} floors: they queue at the stairs");
            if (apart > 20) Fail($"(f) a turn ended with one of them {apart} tiles in front of the last");

            if (onlySeed > 0) goto Out; if (wideSeeds > 0 && Environment.GetEnvironmentVariable("SIGHTLINE_MARCHLEG") is not ("f" or "o" or "p" or "q" or "r" or "s")) { queue += MarchStairTest(g => Alone(g), (g, to) => Send(g, to), (g, w) => Settle(g, w), Look).sum; } if (wideSeeds > 0 && Environment.GetEnvironmentVariable("SIGHTLINE_MARCHLEG") is null or "o") { queue += MarchSplitTest(wideSeeds, g => Alone(g), (g, to) => Send(g, to), (g, w) => Settle(g, w), Look).sum; }
            if (wideSeeds > 0 && Environment.GetEnvironmentVariable("SIGHTLINE_MARCHLEG") is null or "p" or "q" or "r" or "s") { var wideParts = MarchPartTest(wideSeeds, g => Alone(g), (g, to) => Send(g, to), (g, w) => Settle(g, w), Look); queue += wideParts.sum; foreach (var t in wideParts.bad) Fail(t); }
            if (wideSeeds > 0) goto Out;
            // ── (h) into the dark those made for close range walk in front, however near the sharpshooter stands; on scanned ground whoever stands nearest.
            foreach (var (dark, rule, hurt) in new[] { (true, true, false), (true, false, false), (false, true, false), (true, true, true) })
            {
                var g = Bare(1); var sq = g.MarchSquad; string at = $"(h) dark {dark}, rule {rule}, hurt {hurt}"; bool was = MarchPoint, close = MarchClose; MarchPoint = rule; MarchClose &= rule;
                for (int i = 0; i < sq.Count; i++) { sq[i].Cls = i switch { 0 => "SHARPSHOOTER", 1 => "GUNNER", 2 => "ASSAULT", _ => "CORPSMAN" }; sq[i].Wound = 0; sq[i].Hp = sq[i].MaxHp; (sq[i].X, sq[i].Y) = (i == 0 ? 6 : 2 + i % 2, 5 + i * 2); sq[i].SyncPos(); }
                if (hurt) sq[2].Wound = 1;      // nobody is fit to go first: as if there were no rule
                Look(g); if (dark) { for (int x = 9; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) if (Vision.Tile[x, y] == Vision.Remembered) Vision.Tile[x, y] = Vision.Unseen; }
                int worst = 0;          // tiles somebody else ended a turn in front of the ASSAULT
                if (!Send(g, (g.Grid.W - 6, 8))) Fail($"{at}: '{g._marchNote}'");
                for (int t = 0; t < 14 && g._orders.Count > 0; t++)
                {
                    Enter(g); if (g._orders.Count == 0) break;
                    worst = Math.Max(worst, sq.Max(p => p.X) - sq[2].X);
                }
                (MarchPoint, MarchClose) = (was, close); bool first = dark && rule && !hurt;
                if (first ? worst > 2 : worst < 3) Fail($"{at}: at worst somebody ended a turn {worst} tiles in front of the ASSAULT");      // two tiles are the places they are sent to
                if (sq.Any(p => Util.TileDist(p.X, p.Y, g.Grid.W - 6, 8) > 6)) Fail($"{at}: not all there, {string.Join(" ", sq.Select(p => (p.X, p.Y)))} '{g._marchNote}'");
            }

            {   // looking at a floor, a soldier on the one below is a small mark: the tiles behind the rest of them take the pointer
                var g = Stage(1, 5, Objective.Steal); Alone(g); Settle(g); var u = g.MarchSquad[0]; g.Selected = g.MarchSquad[1]; (u.X, u.Y) = Enumerable.Range(0, g.Grid.AW * g.Grid.H).Select(i => (i % g.Grid.AW, i / g.Grid.AW)).Where(t => g.Grid.FloorAt(t.Item1) == 1 && g.Grid.IsFloor(t.Item1, t.Item2)).Skip(20).First(); u.SyncPos(); View3D.Observe(g); View3D.CheckFloors(g); View3D.LookAt(2); var cam = g.Cam3D; var b = View3D.MarkerAt(g.Grid, u, cam);
                if (!b.Away || View3D.PickUnit(g.Grid, new() { u }, b.Plate, cam) != u || View3D.PickUnit(g.Grid, new() { u }, b.Ground, cam) != null) Fail($"(e) a soldier a floor below takes the pointer from the floor in view: away {b.Away}");
                View3D.LookAt(1); cam = g.Cam3D; b = View3D.MarkerAt(g.Grid, u, cam); if (b.Away || View3D.PickUnit(g.Grid, new() { u }, b.Ground, cam) != u) Fail($"(e) a soldier on the floor in view cannot be pointed at: away {b.Away}, {View3D.OtherFloor(g, u)}");
            }

            var part = MarchPartTest(0, g => Alone(g), (g, to) => Send(g, to), (g, w) => Settle(g, w), Look); queue += part.sum; foreach (var t in part.bad) Fail(t);
            var split = MarchSplitTest(0, g => Alone(g), (g, to) => Send(g, to), (g, w) => Settle(g, w), Look); queue += split.sum; foreach (var t in split.bad) Fail(t);
            var (stairs, told2) = MarchStairTest(g => Alone(g), (g, to) => Send(g, to), (g, w) => Settle(g, w), Look); queue += told2; foreach (var t in stairs) Fail(t);
            foreach (var t in MarchTellsTest(Stage, g => Alone(g), (g, to) => Send(g, to), (g, to) => Send(g, to, false), Bare, g => Settle(g), Look)) Fail(t);

            Words: if (wideSeeds == 0) foreach (var t in MarchWordsTest(Stage, g => Alone(g), (g, to) => Send(g, to), Bare, g => Settle(g), Look)) Fail(t);
            // ── (d) how it ends
            Out:
            if (wideSeeds == 0) {
                var g = Stage(3, 0); Alone(g); Settle(g); var to = Far(g, 60, 95); Send(g, to); Settle(g); if (g._orders.Count == 0) Fail("(d) no order to lose");
                g.SetupMission(7); if (g._orders.Count > 0 || g._walking || g.SquadPicked) Fail("(d) an order outlived its mission");
                g = Stage(3, 0); Alone(g); Settle(g); Send(g, to); Settle(g); g.EndPlayerTurn(); Settle(g); Frame(g); var u = g._orders.Keys.FirstOrDefault(p => p.CanAct);
                if (u == null) Fail("(d) nobody marches in turn 2"); else { u.ActionsLeft--; g.MarchTick(); if (g.OnMarch(u)) Fail("(d) told to do something else, and still under orders"); }
                g = Stage(3, 0); Alone(g); Settle(g); g.AutoPlay = true; g.SquadPicked = true; g.MarchClick(to.x, to.y); if (g._orders.Count > 0 || g.MarchOpen) Fail("(d) a bot marches");
            }
        }
        finally { Storeys.Tower = tower0; Storeys.Act2 = act0; BoardCurve = curve0; Vision.Enabled = scan0; Cfg.SetBoard(w0, h0, t0); }
        string sum = $"{marches} marches of {steps} stretches over {turns} turns, {twins} the same by hand; {stops} stops, {tasks} tasks reached; 12 towers climbed in {climbed} turns{heads12}; {queue}; {plans} plans blind to the hidden board";
        return fails.Count == 0 ? $"MARCHTEST: PASS ({sum})" : $"MARCHTEST: FAIL ({sum})\n   " + string.Join("\n   ", fails);
    }
}
