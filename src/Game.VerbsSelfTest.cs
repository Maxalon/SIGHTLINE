using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// The test of the cut VAULT runs it with its restore flag set.
    sealed class OldVerbsScope : IDisposable
    {
        readonly bool _was = Traverse;
        public OldVerbsScope() => Traverse = false;
        public void Dispose() => Traverse = _was;
    }
    static IDisposable OldVerbs() => new OldVerbsScope();

    /// SIGHTLINE_VERBTEST — the merged verbs do what the bar says. TRAVERSE=0 makes part C red.
    public static string VerbSelfTest()
    {
        var fails = new List<string>();
        void Is(bool ok, string what) { if (!ok) fails.Add(what); }
        var boons = Combat.RunBoons;
        Unit Man(Team t, int x, int y, string cls = "ASSAULT", int rank = 2)
        {
            var u = new Unit { Team = t, X = x, Y = y, MaxHp = 10, Hp = 10, Aim = 65, Mobility = 6, Cls = cls, Rank = rank, Name = $"{t}{x}{y}", Grenades = 1, ItemCharge = 1, Weapon = Weapon.Make(WeaponKind.Rifle) };
            u.Ammo = u.Weapon.Clip; u.Alert = AlertLevel.Alert; u.SyncPos(); u.BeginTurn(); return u;
        }
        Game Scene(params Unit[] all)
        {
            Util.Reseed(9);
            var g = new Game { NoPersist = true, Grid = new Grid(), Fx = new Fx(), Phase = Phase.PlayerTurn, SquadConcealed = false };
            g.Players = all.Where(u => u.Team == Team.Player).ToList(); g.Enemies = all.Where(u => u.Team == Team.Enemy).ToList();
            g.Selected = g.Players[0];
            return g;
        }
        void Pump(Game g) { for (int i = 0; i < 600 && g._anims.Count > 0; i++) g.Update(0.05f); }
        try
        {
            Combat.RunBoons = new HashSet<Boon>();
            // (A) a throw is one action and the turn's attack; smoke is neither
            {
                var u = Man(Team.Player, 5, 5); var far = Man(Team.Enemy, 14, 9); far.Hp = far.MaxHp = 40; var g = Scene(u, far);
                g.IssueGrenade(9, 5); Pump(g);
                Is(u.ActionsLeft == 1, $"A:frag left {u.ActionsLeft} actions");
                Is(!g.CanTarget(u, far) && u.FiredThisTurn, "A:shot after a throw");
                u.BeginTurn(); u.Grenades = 1;
                Is(g.CanTarget(u, far) && g.CanThrowFrag(u), "A:the next turn is not clean");
                u.FiredThisTurn = true;
                Is(!g.CanThrowFrag(u), "A:throw after a shot");
                var r = Man(Team.Player, 5, 5, "RANGER"); g = Scene(r, far);
                g.IssueItem(8, 5); Pump(g);
                Is(r.ActionsLeft == 1 && !g.AttackSpent(r) && !r.FiredThisTurn, "A:smoke took the shot");
            }
            // (B) TEND: lift, carry, set down; the body is out of harm's way and falls with its carrier
            {
                var u = Man(Team.Player, 5, 5); var b = Man(Team.Player, 6, 5); b.Hp = 0; b.Downed = true; b.DownedTurns = 2;
                var foe = Man(Team.Enemy, 14, 9); var third = Man(Team.Player, 1, 9); var g = Scene(u, b, foe, third);
                int full = u.MoveBudget;
                g.DoAction("stabilize");
                Is(u.Carrying == b && b.Stabilized && u.ActionsLeft == 1, "B:not lifted");
                Is(u.MoveBudget * 2 == full, $"B:carrier moves {u.MoveBudget} of {full}");
                Is(!g.CanTarget(u, foe) && !g.CanThrowFrag(u) && !CanWatch(u), "B:attacks with full hands");
                Is(!View3D.AllUnitsPublic(g).Contains(b), "B:a carried body is drawn on its own");
                g.EnqueuePath(u, new List<(int x, int y)> { (5, 6), (5, 7) }, Team.Player); Pump(g);
                Is((b.X, b.Y) == (u.X, u.Y) && u.Y == 7, "B:left behind on a walk");
                g.EnvDamage(b, 5, "BURN", Pal.Foe); Is(b.Alive, "B:hurt on a shoulder");
                g.DoAction("stabilize");
                Is(u.Carrying == null && b.CarriedBy == null && Util.ChebyDist(u.X, u.Y, b.X, b.Y) == 1 && b.Stabilized, "B:not set down");
                Is(u.ActionsLeft == 1, "B:setting down cost an action");
                u.BeginTurn(); g.Selected = u; g.DoAction("stabilize"); g.KillUnit(u); Pump(g);
                Is(b.Alive && b.Downed && b.CarriedBy == null, "B:the carrier's fall took the body");
                Is(g.Players.Where(p => p.Alive).GroupBy(p => (p.X, p.Y)).All(k => k.Count() == 1), "B:two on one tile");
            }
            // (B2) where the body goes: never a narrow place, a fire or the far side of a wall while there is another tile, cover before the open, and on the
            //      tile that is marked. The bots keep the rule they were measured with.
            {
                var u = Man(Team.Player, 5, 5); var b = Man(Team.Player, 5, 5); b.Hp = 0; b.Downed = b.Stabilized = true; b.DownedTurns = 2;
                var g = Scene(u, b, Man(Team.Enemy, 16, 9)); u.Carrying = b; b.CarriedBy = u; g.Phase = Phase.PlayerTurn; g.Selected = u; g.EvacZone.Clear(); var gr = g.Grid;
                g.Enemies[0].Alert = AlertLevel.Unaware; gr.Tiles[6, 4] = gr.Tiles[6, 6] = TileType.HighCover;                            // (6,5) is a gap one tile wide between two crates
                g.AutoPlay = true; Is(g.LayTile(u, b) == (6, 5), $"B2:the bots' rule has moved, to {g.LayTile(u, b)}"); 
                g._anims.Add(new MoveStepAnim(g.Enemies[0], 6, 5)); Is(g.LayTile(u, b) is { } free && free != (6, 5), $"B2:laid where a hostile is walking to, at {g.LayTile(u, b)}"); g._anims.Clear(); g.AutoPlay = false;
                Is(g.LayTile(u, b) is { } t && t != (6, 5) && t.x is 4 or 5, $"B2:laid down in the gap or round the corner of a crate, at {g.LayTile(u, b)}");
                gr.Tiles[3, 4] = gr.Tiles[4, 3] = TileType.HighCover; Is(g.LayTile(u, b) == (4, 4), $"B2:not in the corner of two crates, at {g.LayTile(u, b)}");
                g.Enemies[0].Alert = AlertLevel.Alert; Is(g.LayTile(u, b) == (5, 4), $"B2:in the open to the hostile and not behind the crate, at {g.LayTile(u, b)}"); g.Enemies[0].Alert = AlertLevel.Unaware;
                gr.Fire[4, 4] = 3; Is(g.LayTile(u, b) is { } f && f != (4, 4) && f != (6, 5), $"B2:into the fire, at {g.LayTile(u, b)}"); gr.Fire[4, 4] = 0;
                Is(g.LayMark is { } m && (m.x, m.y) == (4, 4) && m.trouble == null, $"B2:marked {g.LayMark}");
                g.DoAction("stabilize"); Is(u.Carrying == null && (b.X, b.Y) == (4, 4) && g.LayMark == null, $"B2:marked (4,4), laid down at {(b.X, b.Y)}");
                u.Carrying = b; b.CarriedBy = u; for (int x = 4; x <= 6; x++) for (int y = 4; y <= 6; y++) if ((x, y) != (5, 5) && (x, y) != (6, 5)) gr.Tiles[x, y] = TileType.HighCover;
                Is(g.LayMark is { x: 6, y: 5, trouble: "IN THE WAY" }, $"B2:only the gap is left, and the mark says {g.LayMark}");
            }
            // (C) TRAVERSE: over one low block for a tile more, a ranger only, never high cover
            {
                (int c, Unit u, Game g) Walk(string cls, TileType wall)
                {
                    var u = Man(Team.Player, 5, 5, cls); var g = Scene(u, Man(Team.Enemy, 16, 9));
                    for (int y = 0; y < g.Grid.H; y++) { g.Grid.Tiles[6, y] = wall; g.Grid.SetCoverHp(6, y); }
                    g.RecomputeMoveCost(); return (g.MoveCost[7, 5], u, g);
                }
                var (c, who, gm) = Walk("RANGER", TileType.LowCover);
                Is(c == 6, $"C:hop costs {c} half-tiles, not 6");
                if (c > 0)
                {
                    gm.IssueMove(8, 5);
                    Is(gm._anims.OfType<MoveStepAnim>().Count(a => a.Hop > 0) == 1, "C:the hop is not a leap");
                    Pump(gm); Is((who.X, who.Y) == (8, 5), "C:did not arrive");
                }
                Is(Walk("GUNNER", TileType.LowCover).c < 0, "C:a gunner hops");
                Is(Walk("RANGER", TileType.HighCover).c < 0, "C:over high cover");
                Combat.RunBoons = new HashSet<Boon> { Boon.FieldDrills };
                Is(Walk("GUNNER", TileType.LowCover).c == 6, "C:FIELD DRILLS does not teach it");
                Combat.RunBoons = new HashSet<Boon>();
            }
            // (D) GRAPPLE pushes who stands beside you and pulls who stands two off
            foreach (var (from, to) in new[] { (6, 7), (7, 6) })
            {
                var u = Man(Team.Player, 5, 5); var e = Man(Team.Enemy, from, 5); e.OnOverwatch = true; var g = Scene(u, e);
                g.IssueGrapple(u, e); Pump(g);
                Is(e.X == to && e.Hp == e.MaxHp && !e.OnOverwatch, $"D:foe at {from} went to {e.X}, hp {e.Hp}");
            }
            // (E) OVERWATCH: once arms, twice is all round, a click is a lane
            {
                var u = Man(Team.Player, 5, 5); var g = Scene(u, Man(Team.Enemy, 14, 9));
                g.DoAction("overwatch"); Is(g.Armed("watch") && !u.OnOverwatch, "E:the first press did not arm");
                g.DoAction("overwatch"); Is(u.OnOverwatch && !u.OwFocused && !g.Targeting, "E:the second press is not all round");
                u.BeginTurn(); g.DoAction("overwatch"); g.CommitVerb(9, 5);
                Is(u.OnOverwatch && u.OwFocused && g.InOwCone(u, 9, 6) && !g.InOwCone(u, 2, 5), "E:a click is not a lane");
                // dazed, and with an empty gun: the button is grey, and both the key and the grey button say why
                foreach (bool dazed in new[] { true, false })
                {
                    u.BeginTurn(); u.Statuses.Clear(); u.OnOverwatch = false; u.Ammo = dazed ? 3 : 0; if (dazed) u.AddStatus(StatusKind.Disoriented, 1); g.LastRefusal = null;
                    bool lit = Hud.ProbeActionBar(g).Any(b => b.Id == "overwatch" && b.Enabled); g.DoAction("overwatch");
                    Is(!lit && !g.Targeting && !u.OnOverwatch && g.LastRefusal == (dazed ? "DAZED: NO WATCH THIS TURN" : "RELOAD FIRST") && g.WhyNoButton("overwatch", u) == g.LastRefusal, $"E:dazed {dazed}: lit {lit}, '{g.LastRefusal}'");
                }
            }
            // (E2) a watch works in concealment, and one that holds fire says why
            foreach (string how in new[] { "clear", "wall", "far", "lane", "caged" })
            {
                var u = Man(Team.Player, 5, 5); var eye = Man(Team.Player, 12, 7); var e = Man(Team.Enemy, how is "far" or "caged" ? 17 : 10, 5); e.Hp = e.MaxHp = 60; var g = Scene(u, eye, e); g.SquadConcealed = true;
                if (how is "far" or "caged") { u.Weapon = Weapon.Make(WeaponKind.Shotgun); u.Ammo = u.Weapon.Clip; }
                if (how == "wall") for (int y = 0; y < g.Grid.H; y++) g.Grid.SetEdgeV(8, y, EdgeKind.High);
                bool vis0 = Vision.Enabled; if (how == "caged") { eye.NoScan = true; Vision.Enabled = true; Vision.Reset(g.Grid); Vision.Refresh(g.Grid, g.Players); g.RefreshContacts(); }      // nobody but the captive of a guarded room sees it: the squad does not
                g.DoOverwatch(); if (how == "lane") { u.OwFocused = true; u.OwDirX = 0; u.OwDirY = 1; }
                int log = Stats.CombatLog.Count; g.Phase = Phase.EnemyTurn; g.OnUnitEnteredTile(e);
                bool fired = !u.OnOverwatch; g._anims.Clear(); g.SayHeldFire(); Vision.Enabled = vis0; Vision.Contacts.Clear();
                string said = Stats.CombatLog.Skip(Math.Min(log, Stats.CombatLog.Count)).Select(l => l.Text).LastOrDefault(t => t.Contains("held fire"));
                string want = how switch { "wall" => "no line", "far" => "out of range", "lane" => "outside the lane", _ => null };
                Is(fired == (how == "clear") && (want == null ? said == null : said != null && said.EndsWith(want)), $"E2:{how}: fired {fired}, said {said}");
            }
            // (F) BRACE is a talent on every watch, and survives a save
            {
                var u = Man(Team.Player, 5, 5); var g = Scene(u, Man(Team.Enemy, 14, 9));
                g.DoOverwatch(); Is(!u.OwBrace, "F:braces without it");
                u.BeginTurn(); u.Perks.Add(UpIds.Brace); g.DoOverwatch(); Is(u.OwBrace, "F:the talent does nothing");
                Is(u.Perks.Count == 1 && u.Perks[0] == UpIds.Brace, "F:not a perk");
                Is(PerkDef.IsOffered(UpIds.Brace), "F:never offered");
            }
            // (G) the bar: a rookie's five, all live at the start of a fight, and no key does what was cut
            {
                var u = Man(Team.Player, 5, 5, "GUNNER", 0); var foe = Man(Team.Enemy, 9, 5); var g = Scene(u, foe);
                foreach (var id in new[] { "shove", "drag", "vault", "focusow", "brace", "beacon", "extract" })
                { g.DoAction(id); Is(!g.Targeting && !u.OnOverwatch && u.ActionsLeft == 2, $"G:{id} still acts"); }
                Is(Hud.VerbTable.Length == 13, $"G:{Hud.VerbTable.Length} verbs in the manual");
            }
        }
        catch (Exception x) { fails.Add(x.GetType().Name + " " + x.StackTrace?.Split('\n').FirstOrDefault()); }
        finally { Combat.RunBoons = boons; Util.Reseed(0); }
        return fails.Count == 0 ? "VERBTEST: PASS" : "VERBTEST: FAIL " + string.Join(" | ", fails);
    }

    /// SIGHTLINE_WAYOUTTEST — every objective is won, on 18x11 and on a big board, by a player who has only the
    /// verbs that are left. The licence for having cut BEACON and EXTRACT.
    public static string WayOutSelfTest()
    {
        var fails = new List<string>(); var rows = new List<string>();
        bool curve = BoardCurve, vis = Vision.Enabled; var board = (Cfg.GridW, Cfg.GridH);
        try
        {
            foreach (bool big in new[] { false, true })
                foreach (var obj in Enum.GetValues<Objective>())
                {
                    int tries = 0; bool won = false; string size = "";
                    while (!won && tries < 16)
                    {
                        var g = StageMission("search", 4, 88000 + tries++, obj, curve: big);
                        size = $"{g.Grid.W}x{g.Grid.H}";
                        if (g.Grid.W <= 18 == big) { fails.Add($"{obj}: staged on {size}"); break; }
                        if (g.Objective != obj) { rows.Add($"{obj} {size}: there it is {g.Objective}"); won = true; size = null; break; }
                        g.RunFrames(60, cap: 90000);
                        won = g.Phase != Phase.Lose && g._run.Mission > 4;
                    }
                    if (size == null) continue;
                    rows.Add($"{obj} {size} won on try {(won ? tries : -1)}");
                    if (!won) fails.Add($"{obj} on {size}: no win in {tries}");
                }
        }
        finally { BoardCurve = curve; Vision.Enabled = vis; Cfg.SetBoard(board.GridW, board.GridH); Util.Reseed(0); }
        Console.WriteLine("WAYOUT " + string.Join("\nWAYOUT ", rows));
        return fails.Count == 0 ? "WAYOUTTEST: PASS" : "WAYOUTTEST: FAIL " + string.Join(" | ", fails);
    }
}
