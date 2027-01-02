using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

public partial class Game
{
    /// Part of SIGHTLINE_SETTINGSTEST: one press, one effect. Real frames through `Update`, with the input fed as the monkey feeds it.
    static void PressLegs(List<string> fails)
    {
        void Must(bool ok, string what) { if (!ok) fails.Add("press: " + what); }
        var feed0 = Inp.Feed; var pin0 = Hud.MousePin; double clock = 100; Game g = null; var (w0, h0, t0, cam0) = (Cfg.GridW, Cfg.GridH, Cfg.Tile, Display.AutoCam);
        void Frame(KeyboardKey? key = null, Vector2? at = null, MouseButton? click = null)
        {
            var f = new Inp.Frame { Dt = 1f / 60f, Time = clock += 1.0 / 60, Mouse = at ?? new Vector2(640, 400) };
            if (key is { } k) { f.Pressed.Add(k); f.Keys.Enqueue((int)k); }
            if (click is { } b) { f.Clicked.Add(b); f.Held.Add(b); }
            Inp.Feed = f; Hud.MousePin = f.Mouse; g.Update(f.Dt);
        }
        string Now() => string.Join(" ", g.Players.Select(p => $"{p.X},{p.Y},{p.ActionsLeft},{p.OnOverwatch},{p.AbilityCd}")) + $" {g.Phase} {g._orders.Count} {g.Paused} {g.Targeting} {g.EndTurnArmed} {View3D.Zoom:0.00} {g.Players.IndexOf(g.Selected)}";
        void Quiet() { for (int i = 0; i < 400 && g._anims.Count > 0; i++) Frame(); }
        try
        {
            Display.AutoCam = false;
            // ── the briefing ──
            g = new Game { NoPersist = true }; g.StartMission(1); g.CalloutText = null; g.BannerTimer = 0; Frame(); Quiet();
            foreach (var k in new[] { KeyboardKey.Space, KeyboardKey.Enter, KeyboardKey.Tab, KeyboardKey.Escape, KeyboardKey.One, KeyboardKey.Two, KeyboardKey.Three, KeyboardKey.C, KeyboardKey.I })
            {
                g.BriefAgain(); View3D.Zoom = 1.3f; Frame(); var was = Now(); Must(g.BriefLines != null, $"{k}: no card to close");
                Frame(k); Must(g.BriefLines == null, $"{k} leaves the briefing up"); Must(Now() == was, $"{k} closed the briefing and did more: {was} > {Now()}");
            }
            foreach (var (b, at) in new[] { (MouseButton.Left, new Vector2(700, 300)), (MouseButton.Left, new Vector2(Hud.EndTurnRect.X + 5, Hud.EndTurnRect.Y + 5)), (MouseButton.Right, new Vector2(700, 300)) })
            {
                g.BriefAgain(); Frame(at: at); var was = Now(); Frame(at: at, click: b);
                Must(g.BriefLines == null && Now() == was, $"a {b} click at {at} closed the briefing and did more");
            }
            g.BriefAgain(); Frame(KeyboardKey.LeftShift); Must(g.BriefLines != null, "SHIFT closed the briefing"); Frame(KeyboardKey.Space); View3D.ResetCamera();
            Frame(KeyboardKey.Escape); Must(g.Paused, "the next Escape does not open the card"); Frame(KeyboardKey.Escape); Must(!g.Paused, "nor close it");

            // ── a stance put away ──
            var u = g.Players.First(p => p.Cls == "RANGER"); u.Rank = Math.Max(u.Rank, 1); u.AbilityCd = 0; g.SelectUnit(u); Must(u.Ability == AbilityKind.Slipstream, "no ranger with SLIPSTREAM");
            void Stance() { Frame(KeyboardKey.Five); Must(u.Slipstreaming && u.AbilityCd > 0 && g.StanceOpen, "[5] does not ready SLIPSTREAM"); }
            void Away(string how) { Must(!u.Slipstreaming && u.AbilityCd == 0 && !g.Paused, $"{how} does not put SLIPSTREAM away"); g.Paused = false; }
            Stance(); Frame(KeyboardKey.Escape); Away("Escape"); Stance(); Frame(click: MouseButton.Right); Away("a right click"); Stance(); Frame(KeyboardKey.Five); Away("[5] again");
            Frame(KeyboardKey.Escape); Must(g.Paused, "with nothing in hand Escape does not open the card"); Frame(KeyboardKey.Escape);
            Stance(); u.ActionsLeft--; Frame(KeyboardKey.Escape); Must(u.Slipstreaming && u.AbilityCd > 0, "a stance is given back after an action"); g.Paused = false; u.Slipstreaming = false;
            foreach (var spec in new[] { Spec.Phantom }) { u.Spec = spec; u.AbilityCd = 0; u.ActionsLeft = 2; bool was = u.FiredFromConcealment; Stance(); Must(u.FiredFromConcealment == (was || !PhantomWalks), "PHANTOM has its ambush before a step"); Frame(KeyboardKey.Escape); Must(u.FiredFromConcealment == was, "PHANTOM keeps the ambush of a stance put away"); u.FiredFromConcealment = false; Stance(); g.OnUnitEnteredTile(u); Must(u.FiredFromConcealment, "PHANTOM has no ambush after a step"); u.Slipstreaming = u.FiredFromConcealment = false; u.AbilityCd = 0; }

            // somebody else first, and back: the key is pressed to make sure, and what is ready stays ready
            u.Spec = Spec.None; u.AbilityCd = 0; u.ActionsLeft = 2; g.Paused = false; Stance(); g.SelectUnit(g.Players.First(p => p != u && p.CanAct)); Frame(); g.SelectUnit(u); Frame();
            Frame(KeyboardKey.Five); Must(u.Slipstreaming && u.AbilityCd > 0, "[5] after another soldier puts SLIPSTREAM away without a word"); Frame(KeyboardKey.Five); Away("[5] once more");

            // ── a stance nobody used is not spent: watch, hunker or the end of the turn give it back; a shot from ambush has used it ──
            {
                var spec0 = u.Spec; bool dark = u.FiredFromConcealment;
                foreach (var sp in new[] { Spec.None, Spec.Phantom }) foreach (string how in new[] { "watch", "hunker", "end", "shot" })
                {
                    u.Spec = sp; u.AbilityCd = 3; u.ActionsLeft = 2; u.Ammo = 3; u.OnOverwatch = u.Hunkered = false; g.SelectUnit(u); g.ClearModes();
                    u.Slipstreaming = true; u.FiredFromConcealment = !PhantomWalks && sp == Spec.Phantom && how != "shot";
                    if (how == "watch") g.DoOverwatch(); else if (how == "hunker") g.DoHunker(); else if (how == "end") g.StanceUnused(u); else { if (sp != Spec.Phantom) continue; g.StanceUnused(u); }
                    bool kept = how != "shot" || PhantomWalks; Must(u.AbilityCd == (kept ? 0 : 3) && HasStance(u) != kept && !(kept && u.FiredFromConcealment), $"{u.AbilityName} and then {how}: cooldown {u.AbilityCd}");
                }
                (u.Spec, u.FiredFromConcealment, u.AbilityCd, u.ActionsLeft, u.Slipstreaming, u.OnOverwatch, u.Hunkered) = (spec0, dark, 0, 2, false, false, false); g.Phase = Phase.PlayerTurn; Quiet(); g.SelectUnit(u);
            }

            // ── a verb that is its own target takes two presses, and says so after the first ──
            g.ClearModes(); g.Fx.Texts.Clear(); u.Ups.Add(UpId.Shadow); u.ResetVerbs(); g.ArmVerb("shadow"); Must(g.Arming != null && AgainLabel(g.Arming) == "CONFIRM?" && g.Fx.Texts.Any(p => p.Text.Contains("AGAIN")), "SHADOW is armed and nothing asks for the second press"); g.ClearModes();
            // ── PATCH asks whom: the first press shows, the second does it for the worst hurt, a click for whoever is clicked ──
            {
                var doc = g.Players.First(p => p != u && !p.IsVip); var (pa, pb) = (u, g.Players.First(p => p != u && p != doc && !p.IsVip)); var keep = (doc.Cls, doc.X, doc.Y, ax: pa.X, ay: pa.Y, bx: pb.X, by: pb.Y);
                int x0 = 0, y0 = 0; for (int x = 2; x < g.Grid.W - 2 && x0 == 0; x++) for (int y = 2; y < g.Grid.H - 2; y++) if (Enumerable.Range(x - 1, 3).All(i => g.Grid.IsFloor(i, y) && g.UnitAt(i, y) == null)) { (x0, y0) = (x, y); break; }
                void Hurt() { doc.Cls = "CORPSMAN"; doc.Rank = Math.Max(doc.Rank, 1); (doc.X, doc.Y, doc.AbilityCd, doc.ActionsLeft) = (x0, y0, 0, 2); (pa.X, pa.Y, pa.Hp) = (x0 - 1, y0, pa.MaxHp - 1); (pb.X, pb.Y, pb.Hp) = (x0 + 1, y0, 2); foreach (var p in new[] { doc, pa, pb }) p.SyncPos(); g.ClearModes(); g.SelectUnit(doc); g.Fx.Texts.Clear(); Frame(at: new Vector2(640, 20)); }
                Hurt(); Must(x0 > 0 && g.CanAbility(doc), "PATCH: no stage"); Frame(KeyboardKey.Five);
                Must(pb.Hp == 2 && doc.AbilityCd == 0 && g.Armed("patch") && AgainLabel(g.Arming) == "CONFIRM?" && g.Fx.Texts.Any(p => p.Text.Contains(pb.Name) && p.Text.Contains("AGAIN")), "PATCH acts at the first press, or does not say on whom");
                Frame(KeyboardKey.Five); Quiet(); Must(pb.Hp > 2 && pa.Hp == pa.MaxHp - 1 && doc.AbilityCd > 0 && doc.ActionsLeft == 1, $"PATCH: the second press does not mend the worst hurt: {pb.Hp} HP");
                Hurt(); Frame(KeyboardKey.Five); var on = View3D.MarkerAt(g.Grid, pa, g.Cam3D).Plate; Frame(at: on); Must(g.TgtOk && g.TgtUnit == pa, "PATCH: pointing at a hurt mate is not taken"); Frame(at: on, click: MouseButton.Left); Quiet(); Must(pa.Hp == pa.MaxHp && pb.Hp == 2 && doc.AbilityCd > 0, $"PATCH: a click on {pa.Name} mends {(pb.Hp > 2 ? pb.Name : "nobody")}");
                Hurt(); Frame(KeyboardKey.Five); Frame(click: MouseButton.Right); Must(!g.Targeting && doc.AbilityCd == 0 && pb.Hp == 2, "PATCH: a right click does not put it away"); pa.Hp = pa.MaxHp; g.ArmAt("patch", pa.X, pa.Y); Must(!g.TgtOk && g.VerbRefusal(g.Arming, doc, pa.X, pa.Y) == $"{pa.Name} IS NOT HURT", "PATCH: no reason for somebody who is not hurt"); g.ClearModes();
                pb.Hp = pb.MaxHp; (doc.Cls, doc.X, doc.Y, pa.X, pa.Y, pb.X, pb.Y) = keep; foreach (var p in new[] { doc, pa, pb }) { p.SyncPos(); p.ActionsLeft = 2; p.AbilityCd = 0; } g.KbCursor = false; g.SelectUnit(u); Frame();
            }
            // ── BREAK COVER: a tall piece knocked down to a low one is broken, also by a frag; a drum counts once ──
            {
                int x0 = 0, y0 = 0; for (int x = 4; x < g.Grid.W - 3 && x0 == 0; x++) for (int y = 2; y < g.Grid.H - 2; y++) if (Enumerable.Range(x - 1, 3).All(i => Enumerable.Range(y - 1, 3).All(j => g.Grid.IsFloor(i, j) && g.UnitAt(i, j) == null))) { (x0, y0) = (x, y); break; }
                Must(x0 > 0, "BREAK COVER: no stage"); int was = g.DemoProgress; foreach (int i in new[] { -1, 0, 1 }) { g.Grid.Tiles[x0 + i, y0 - 1] = TileType.HighCover; g.Grid.SetCoverHp(x0 + i, y0 - 1); }
                g.Enqueue(new GrenadeAnim(u, x0, y0), Team.Player); Quiet(); Must(g.Grid.Tiles[x0, y0 - 1] == TileType.LowCover && g.DemoProgress == was + 3, $"BREAK COVER: a frag knocks three tall crates down and {g.DemoProgress - was} count");
                foreach (int i in new[] { -1, 0, 1 }) g.Grid.Tiles[x0 + i, y0 - 1] = TileType.Floor; g.Grid.Tiles[x0, y0] = TileType.HighCover; g.Grid.Barrel[x0, y0] = true; g.Grid.SetCoverHp(x0, y0); was = g.DemoProgress; g._barrelCreditTeam = Team.Player; g.DetonateBarrel(x0, y0); Quiet(); Must(g.DemoProgress == was + 1, $"BREAK COVER: a drum alone counts {g.DemoProgress - was}");
                Must(g.SecondaryCard != null, ""); foreach (var p in g.Players) { p.Hp = p.MaxHp; p.Statuses.Clear(); } for (int x = 0; x < g.Grid.AW; x++) for (int y = 0; y < g.Grid.H; y++) g.Grid.Fire[x, y] = 0; g.Grid.Tiles[x0, y0] = TileType.Floor; g.DemoProgress = 0;
            }
            // ── a throw says beforehand that it is the turn's attack ──
            u.ActionsLeft = 2; u.Grenades = 1; g.ArmVerb("grenade"); Must(g.ThrowCost() != null, "a frag in hand and nothing about the shot it costs");
            u.ActionsLeft = 1; Must(g.ThrowCost() == null, "with one action left there is no shot to lose"); u.ActionsLeft = 2; g.ClearModes(); Must(g.ThrowCost() == null, "nothing is in hand");
            // ── the terminal: who can, from where, what is missing ──
            {
                var (obj, term, done) = (g.Objective, g.Terminal, g.HackedThisTurn); var pal = g.Players.First(p => p != u && !p.IsVip); var (ux, uy, px, py, pa) = (u.X, u.Y, pal.X, pal.Y, pal.ActionsLeft);
                g.Objective = Objective.Hack; g.Terminal = (3, 3); g.HackProgress = 0; g.HackedThisTurn = false; foreach (var p in g.Players) (p.X, p.Y) = (12, 2 + g.Players.IndexOf(p));
                string Note() => g.WorkNote(3, 3, "HACK");
                Must(!g.WorkAtHand && g.WhyNoHack(u) == "STAND BESIDE THE TERMINAL" && Note() == "HACK [H] FROM BESIDE IT", $"far off: '{g.WhyNoHack(u)}', '{Note()}'");
                (pal.X, pal.Y, pal.ActionsLeft) = (3, 4, 2); Must(g.WorkAtHand && g.WhyNoHack(u).StartsWith(pal.Name) && Note() == $"{pal.Name} CAN HACK", $"a mate beside it: '{g.WhyNoHack(u)}', '{Note()}'");
                pal.ActionsLeft = 0; Must(g.WhyNoHack(pal) == "NO ACTIONS LEFT" && Note() == "HACK [H] NEXT TURN", $"a spent mate: '{g.WhyNoHack(pal)}', '{Note()}'");
                (u.X, u.Y) = (4, 3); Must(g.WhyNoHack(u) == null && Note() == "HACK [H]", $"beside it: '{g.WhyNoHack(u)}', '{Note()}'");
                g.HackedThisTurn = true; Must(g.WhyNoHack(u).Contains("NEXT TURN") && Note() == "AGAIN NEXT TURN", $"done this turn: '{g.WhyNoHack(u)}', '{Note()}'");
                g.LastRefusal = null; g.DoHack(); Must(g.LastRefusal != null, "[H] that does nothing says nothing");
                g.HackedThisTurn = false; (u.X, u.Y, u.ActionsLeft) = (4 + u.MoveBudget / 2, 3, 2); (pal.X, pal.Y) = (12, 9); g.Selected = u; foreach (int i in Enumerable.Range(0, 14)) g.Grid.Tiles[i, 3] = TileType.Floor; g.RecomputeMoveCost();
                g.PathPreview = new() { (3, 3) }; Must(g.MoveActions(3, 3) == 2 && g.WorkNextTurn(3, 3) == "HACK" && g.WorkFromBeside(3, 3), $"pointed at the thing itself: {g.MoveActions(3, 3)} actions, '{g.WorkNextTurn(3, 3)}', and no word that it goes this turn from the tile before it"); u.ActionsLeft = 1; Must(!g.WorkFromBeside(3, 3), "this turn, with one action and that one for the way"); u.ActionsLeft = 2; g.PathPreview.Clear();
                Must(Hud.VerbHelp("hack", g).Contains("Loud"), "the card of HACK does not say that it is loud");
                // the squad walks past a terminal: it stops for it, and not when this turn's hack is done already
                (u.X, u.Y) = (4, 3); g._orders[u] = new MarchOrder { Goal = (16, 9), Slot = (16, 9) }; bool near = g.InReach().Any(b => (b.x, b.y) == (3, 3)); g.HackedThisTurn = true; bool still = g.InReach().Any(b => (b.x, b.y) == (3, 3)); g._orders.Clear(); g.HackedThisTurn = false;
                Must(near && !still, $"a march past the terminal: in reach {near}, and after this turn's hack {still}");
                (g.Objective, g.Terminal, g.HackedThisTurn, g.HackProgress) = (obj, term, done, 0); (u.X, u.Y, pal.X, pal.Y, pal.ActionsLeft) = (ux, uy, px, py, pa);
            }

            // ── a verb in hand has its own odds: the plain shot's refusal is not said beside them, and is with nothing in hand ──
            {
                var e = g.Enemies.First(q => q.Alive); var (en, ammo, ax, ay) = (Vision.Enabled, u.Ammo, e.X, e.Y); Vision.Enabled = false; (e.X, e.Y) = (u.X + 2, u.Y); u.ActionsLeft = 2; u.Ammo = 0;
                Must(g.NoShotLine(e) != null, "no shot and no word why"); g.Arming = VerbRow("pierce"); Must(g.NoShotLine(e) == null, $"PIERCE in hand and the card says '{g.NoShotLine(e)}'");
                g.ClearModes(); u.Ammo = Math.Max(1, ammo); u.ActionsLeft = 0; Must(g.NoShotLine(e) != null, "no actions left and no word"); u.ActionsLeft = 2; (Vision.Enabled, u.Ammo, e.X, e.Y) = (en, ammo, ax, ay);
                // ── fire on the way: PYROMANIACS are seared and do not catch it ──
                var boons = Combat.RunBoons; var (fx, fy) = (u.X, u.Y); int was = g.Grid.Fire[fx, fy]; g.Grid.Fire[fx, fy] = 2; g.PathPreview = new() { (fx, fy) };
                Combat.RunBoons = new(); Must(View3D.HotWay(g)?.EndsWith($"-{Unit.BurnDamage} HP, THEN IT BURNS") == true, $"fire on the way: '{View3D.HotWay(g)}'");
                Combat.RunBoons = new() { Boon.Pyromaniacs }; Must(View3D.HotWay(g)?.EndsWith($"-{Unit.BurnDamage} HP") == true, $"fire on the way of PYROMANIACS: '{View3D.HotWay(g)}'");
                Combat.RunBoons = boons; g.Grid.Fire[fx, fy] = was; g.PathPreview = new();
            }

            // ── a click meant for a hostile that is not there any more ──
            Unit foe = null; (int x, int y) stood = default, open = default;
            bool Free(int x, int y) => g.Grid.InBounds(x, y) && g.Grid.IsFloor(x, y) && g.UnitAt(x, y) == null && View3D.TilePoint(g, x, y) is { X: > 260 and < 940, Y: > 140 and < 560 };
            (int x, int y) Near(Func<int, int, bool> ok) { for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) if (Free(x, y) && g.MoveCost[x, y] > 0 && g.MoveCost[x, y] <= u.MoveBudget && ok(x, y)) return (x, y); return (-1, -1); }
            void Put(int x, int y) { foe.X = x; foe.Y = y; foe.Pos = Util.TileCenter(x, y); }
            void Set()                                      // a soldier with two actions, a hostile one action off, and the pointer on neither
            {
                g = new Game { NoPersist = true }; g.StartMission(1); g.BriefLines = null; g.CalloutText = null; g.BannerTimer = 0; Frame(); Quiet();
                foe = g.Enemies[0]; foreach (var e in g.Enemies.Skip(1).ToList()) g.Enemies.Remove(e); g.Enemies.Add(foe.Ghost()); g.Enemies[1].X = g.Grid.W - 1; g.Enemies[1].Y = 0;      // the last one down would win it
                u = g.Selected = g.Players.First(p => p.CanAct); Put(g.Grid.W - 1, g.Grid.H - 1); Frame(at: new Vector2(640, 20));
                stood = Near((x, y) => Util.TileDist(x, y, u.X, u.Y) >= 2); open = Near((x, y) => Util.TileDist(x, y, stood.x, stood.y) >= 4); Must(stood.x >= 0 && open.x >= 0, "no room for a hostile beside the squad");
                Put(stood.x, stood.y); Frame(at: new Vector2(640, 20));
            }
            Vector2 On((int x, int y) t) => View3D.TilePoint(g, t.x, t.y);
            bool Click((int x, int y) t) { var was = (u.X, u.Y); g.LastRefusal = null; Frame(at: On(t), click: MouseButton.Left); Quiet(); return (u.X, u.Y) != was; }
            void Later(double s, (int x, int y) t) { clock += s; Frame(at: On(t)); }
            Set(); Frame(at: On(stood)); g._fellSeen.Add(foe); foe.Alive = false; foe.Hp = 0; Later(9, stood);
            Must(!Click(stood) && g.LastRefusal == $"{foe.Name} IS DEAD. CLICK AGAIN TO GO THERE", $"a click where a hostile died under the pointer: {g.LastRefusal ?? "somebody walked"}"); Must(!Click(stood) && g._orders.Count == 0, "a double click on a dead hostile walks there"); Later(1, stood); Must(Click(stood), "the next click there does not go either");
            Set(); foe.Alive = false; Frame(at: On(open)); Must(!Click(stood) && g.LastRefusal?.Contains("IS OUT OF SIGHT") == true, $"a death nobody saw, told or walked over: {g.LastRefusal ?? "somebody walked"}");
            Set(); Put(g.Grid.W - 1, g.Grid.H - 1); Frame(at: On(open)); Must(!Click(stood) && g.LastRefusal?.Contains("HAS MOVED") == true, $"a click where a hostile stood a moment ago: {g.LastRefusal ?? "somebody walked"}");
            Set(); Frame(at: On(stood)); View3D.Zoom = 2.2f; View3D.Pan += new Vector2(3, 0); { var was = (u.X, u.Y); g.LastRefusal = null; var at = g._aimedAt.Value.at; Frame(at: at, click: MouseButton.Left); Quiet(); if (g.SeenUnitAt(g.HoverX, g.HoverY) == null) Must((u.X, u.Y) == was, "the picture slid away under the pointer, and the click walks"); } View3D.ResetCamera();
            // the same click with the next soldier, however long after the death
            Set(); foe.Alive = false; Frame(at: On(open)); Later(GoneSeconds + 0.5, open); { var mate = g.Players.First(p => p != u && p.CanAct); g.SelectUnit(mate); u = mate; Frame(at: On(open)); Must(!Click(stood) && g._orders.Count == 0 && g.LastRefusal?.StartsWith(foe.Name) == true, $"the next soldier walks to where the last one's target died: {g.LastRefusal ?? "somebody walked"}, {g._orders.Count} orders"); }
            // where its marker was drawn, after the picture has gone elsewhere
            Set(); { var plate = View3D.MarkerAt(g.Grid, foe, g.Cam3D).Plate; Frame(at: On(open)); foe.Alive = false; bool found = false; for (int i = 0; i < 40 && !found; i++) { View3D.Pan = new Vector2(i % 8 - 4, i / 8 - 2); found = View3D.PickTile(g.Grid, plate, g.Cam3D, out int px, out int py) && (px, py) != stood && !View3D.OnMarker(g.Grid, foe, plate, g.Cam3D) && g.MoveCost[px, py] > 0 && g.UnitAt(px, py) == null; }
                Must(found, "no other ground under the old marker"); var was = (u.X, u.Y); g.LastRefusal = null; Frame(at: plate, click: MouseButton.Left); Quiet(); Must((u.X, u.Y) == was && g.LastRefusal?.StartsWith(foe.Name) == true, $"a click where the marker of the dead was drawn: {g.LastRefusal ?? "somebody walked"}"); View3D.ResetCamera(); }
            // the second click of a throw, and one after FIRE with nothing to fire at
            Set(); u.Grenades = 1; u.ActionsLeft = 2; var spotOf = Near((x, y) => Util.TileDist(x, y, u.X, u.Y) is > 2.5f and < 5 && Util.TileDist(x, y, stood.x, stood.y) > 3 && g.Grid.ThrowOpen(u.X, u.Y, x, y)); Must(spotOf.x >= 0, "nowhere to throw to"); foreach (var p in g.Players) if (p != u) p.Hp = p.MaxHp = 90;
            Frame(at: On(spotOf)); g.ArmVerb("grenade"); Frame(at: On(spotOf)); Must(!Click(spotOf) && u.Grenades == 0 && u.CanAct, "the frag was not thrown"); Must(!Click(spotOf) && g._orders.Count == 0 && g.LastRefusal?.StartsWith("ALREADY DONE") == true, $"the second click of a throw walks into it: {g.LastRefusal ?? "somebody walked"}"); Later(1, spotOf); Must(Click(spotOf), $"nor does the next one go: {g.LastRefusal}");
            Set(); Put(g.Grid.W - 1, g.Grid.H - 1); Frame(at: On(open)); clock += GoneSeconds + 1; Frame(at: On(open)); Frame(KeyboardKey.One, at: On(open)); Must(!Click(open) && g.LastRefusal?.StartsWith("NO TARGET") == true && !Click(open), $"FIRE with no target, and the click after it: {g.LastRefusal ?? "somebody walked"}"); Later(1, open); Must(Click(open), $"nor does the next one go: {g.LastRefusal}");
            // one that ran off and is still on the picture: where its marker was before it ran
            Set(); { var plate = View3D.MarkerAt(g.Grid, foe, g.Cam3D).Plate; Frame(at: On(open)); var ran = Near((x, y) => Util.TileDist(x, y, stood.x, stood.y) >= 4 && (x, y) != open); Put(ran.x, ran.y); Frame(at: On(open)); Must(Vision.Shows(foe) && g._gone.ContainsKey(foe), "nobody ran off in sight"); bool found = false;
                for (int i = 0; i < 40 && !found; i++) { View3D.Pan = new Vector2(i % 8 - 4, i / 8 - 2); found = View3D.PickTile(g.Grid, plate, g.Cam3D, out int px, out int py) && (px, py) != stood && !View3D.OnMarker(g.Grid, foe, plate, g.Cam3D) && !View3D.OnMarker(g.Grid, g._gone[foe], plate, g.Cam3D) && g.MoveCost[px, py] > 0 && g.UnitAt(px, py) == null; } Must(found, "no other ground under the marker of the one who ran");
                Frame(at: new Vector2(640, 20)); var was = (u.X, u.Y); g.LastRefusal = null; Frame(at: plate, click: MouseButton.Left); Quiet(); Must((u.X, u.Y) == was && g.LastRefusal?.EndsWith("HAS MOVED. CLICK AGAIN TO GO THERE") == true, $"a click where the marker of one who ran was drawn: {g.LastRefusal ?? "somebody walked"}"); View3D.ResetCamera(); }
            // and a walk of both actions onto the tile it left asks once, however late in the turn; one action does not
            foreach (bool both in new[] { true, false })
            {
                Set(); if (both) { Put(g.Grid.W - 1, g.Grid.H - 1); Frame(at: new Vector2(640, 20)); u.ActionsLeft = 2; stood = (-1, -1); for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) if (stood.x < 0 && Free(x, y) && g.MoveCost[x, y] > u.MoveBudget && g.MoveCost[x, y] <= 2 * u.MoveBudget) stood = (x, y); Must(stood.x >= 0, "no tile two actions off"); Put(stood.x, stood.y); Frame(at: new Vector2(640, 20)); }
                Put(g.Grid.W - 1, g.Grid.H - 1); Frame(at: On(open)); Later(GoneSeconds + 3, open); bool went = Click(stood);
                if (!both) Must(went, $"a short walk there, late, is held back: {g.LastRefusal}"); else { Must(!went && g._orders.Count == 0 && g.LastRefusal?.Contains("CLICK AGAIN") == true, $"both actions spent on the tile a hostile left: {g.LastRefusal ?? "somebody walked"}"); Later(1, stood); Must(Click(stood), $"nor does the second click go: {g.LastRefusal}"); }
            }
            // and it is nobody's brake: other ground at once, that ground a little later
            Set(); foe.Alive = false; Frame(at: On(open)); Must(Click(open), $"other ground does not answer at once: {g.LastRefusal}");
            Set(); foe.Alive = false; Frame(at: On(open)); Later(GoneSeconds + 0.5, open); Must(Click(stood), $"where one died long ago still says no: {g.LastRefusal}");
            Set(); g.HoverX = stood.x; Frame(at: On(stood)); foe.Alive = false; Frame(at: On(open)); Later(GoneSeconds + 0.5, open); Must(Click(stood), $"a pointer that has been elsewhere is still held to be on the hostile: {g.LastRefusal}");

            GhostLegs();
            // one of ours on another floor shows through: a tile the soldier in hand can go to is clicked, not them; where there is none, they are
            void GhostLegs()
            {
                var (tower, act, curve) = (Storeys.Tower, Storeys.Act2, BoardCurve); BoardCurve = true; int went = 0, own = 0, picked = 0;
                try
                {
                    for (int seed = 0; seed < 4; seed++)
                    {
                        Storeys.Tower = 4; g = StageBoard(7000 + seed, 6, Objective.Hack); g.BriefLines = null; g.CalloutText = null; g.BannerTimer = 0; Frame(); Quiet(); foreach (var e in g.Enemies.Skip(1)) e.Alive = false; g.Enemies[0].Alert = AlertLevel.Unaware;
                        u = g.Players.First(p => p.CanAct); var mate = g.Players.First(p => p != u && p.CanAct); var gr = g.Grid; var ways = g.TowerWays.Where(w => gr.FloorAt(w.ox) == 0).ToList();
                        var tiles = Enumerable.Range(0, gr.AW * gr.H).Select(i => (x: i % gr.AW, y: i / gr.AW)).Where(t => gr.InBounds(t.x, t.y) && gr.IsFloor(t.x, t.y) && g.UnitAt(t.x, t.y) == null).ToList(); var home = (mate.X, mate.Y);
                        void At(Unit p, (int x, int y) t) { (p.X, p.Y) = t; p.SyncPos(); p.ActionsLeft = 2; }
                        bool Look(Unit hand, int floor) { g.SelectUnit(hand); Vision.Stamp = g._turnCount; Vision.Refresh(gr, g.Players); g.RecomputeMoveCost(); View3D.Observe(g); View3D.CheckFloors(g); View3D.LookAt(floor); View3D.KeepFloor(g); Frame(at: new Vector2(640, 20)); return View3D.Floor == floor && g.Selected == hand; }
                        // the mate below, the soldier in hand above; then the mate where nothing can be reached
                        foreach (bool use in new[] { true, false })
                        {
                            At(u, tiles.Where(t => gr.FloorAt(t.x) == 1).OrderBy(t => Util.TileDist(t.x, t.y, ways[0].x, ways[0].y)).Skip(6).First()); bool hit = false; Vector2 plate = default; (int x, int y) to = default;
                            foreach (var t in tiles.Where(t => gr.FloorAt(t.x) == 0))
                            {
                                At(mate, t); if (!Look(u, 1)) continue; plate = View3D.MarkerAt(gr, mate, g.Cam3D).Plate; if (plate is not { X: > 260 and < 940, Y: > 140 and < 560 } || !g.PointsAtBoard(plate)) continue;
                                bool any = View3D.PickTile(gr, plate, g.Cam3D, out int px, out int py) && gr.IsFloor(px, py) && g.MoveCost[px, py] > 0 && g.UnitAt(px, py) == null; if (any != use || (px, py) == (u.X, u.Y) || g.UnitAt(px, py) != null) continue; hit = true; to = (px, py); break;
                            }
                            if (!hit) continue; Frame(at: plate); g._gone.Clear();      // the stage moved the squad, and a hostile that went out of sight with it is the guard's business, not this leg's
                            Frame(at: plate, click: MouseButton.Left); int floor = View3D.Floor; Quiet();
                            if (use) { went++; Must((u.X, u.Y) == to && floor == 1, $"ghost, seed {seed}: {mate.Name} below took the click on {to}: {u.Name} at {u.X},{u.Y}, {g.Selected?.Name} in hand, floor {floor}"); }
                            else { picked++; Must(g.Selected == mate, $"ghost, seed {seed}: no use for the tile under {mate.Name}, and the click does not pick them: {g.Selected?.Name}, {g.LastRefusal}"); }
                        }
                        // the soldier in hand is the one who shows through: at the foot of the stair, looking at the floor above
                        At(mate, home); foreach (var t in tiles.Where(t => gr.FloorAt(t.x) == 0).OrderBy(t => ways.Min(w => Util.TileDist(t.x, t.y, w.ox, w.oy))).Take(30))
                        {
                            At(u, t); if (!Look(u, 1)) continue; var plate = View3D.MarkerAt(gr, u, g.Cam3D).Plate; if (!g.PointsAtBoard(plate) || !View3D.PickTile(gr, plate, g.Cam3D, out int px, out int py) || !gr.IsFloor(px, py) || g.MoveCost[px, py] <= 0 || g.UnitAt(px, py) != null || gr.FloorAt(px) != 1) continue;
                            Frame(at: plate); Frame(at: plate, click: MouseButton.Left); Quiet(); own++; Must((u.X, u.Y) == (px, py), $"ghost, seed {seed}: {u.Name}, in hand and a floor below, took the click on {px},{py} for themselves"); break;
                        }
                        // the last action on a stair head, with somebody below who could still come: the card of the shot says so
                        var head = ways[0]; At(u, (head.x, head.y)); At(mate, (head.ox, head.oy)); u.ActionsLeft = 1; string Says() => g.CorksTheWay(u); bool told = Says()?.StartsWith("BLOCKS THE") == true; u.ActionsLeft = 2; bool two = Says() == null; u.ActionsLeft = 1; mate.ActionsLeft = 0; foreach (var p in g.Players) if (p != u && gr.FloorAt(p.X) == 0) p.ActionsLeft = 0; bool spent = Says() == null;
                        Must(told && two && spent, $"stair head, seed {seed}: said {told}, with another action nothing {two}, with nobody who could come nothing {spent}");
                        mate.ActionsLeft = 2; u.Ammo = 3; var foe = g.Enemies[0]; At(foe, tiles.First(t => gr.FloorAt(t.x) == 1 && Util.TileDist(t.x, t.y, head.x, head.y) is > 2 and < 6)); Look(u, 1); (g.HoverX, g.HoverY, g.HoverValid) = (foe.X, foe.Y, true); g.HoverOdds = g.OddsWithReasons(u, foe); g.ShowOdds = true;
                        var card = new List<string>(); Cfg.InkProbe = (t, _, _, _, _) => card.Add(t); Raylib.BeginDrawing(); try { Hud.DebugDrawTooltip(g); } finally { Cfg.InkProbe = null; Raylib.EndDrawing(); } g.ShowOdds = false; Must(card.Contains(Says() ?? "?"), $"stair head, seed {seed}: the card of the shot says {string.Join(" / ", card)}");
                        // and so does the pointer, before a last move ends there; not with an action left to step aside
                        foe.Alive = false; At(u, tiles.Where(t => gr.FloorAt(t.x) == 1 && t != (head.x, head.y)).OrderBy(t => Util.TileDist(t.x, t.y, head.x, head.y)).First()); string Points(int acts) { u.ActionsLeft = acts; Look(u, 1); g.PathPreview = g.WayTo(head.x, head.y); return g.PathPreview.Count == 0 ? "no way" : View3D.LevelLine(g, head.x, head.y) ?? ""; }
                        string last = Points(1), first = Points(2); Must(last.Contains("LAST ACTION, BLOCKS THE ") && !first.Contains("BLOCKS THE") && first != "no way", $"stair head, seed {seed}: a last move onto it says '{last}', one with an action left '{first}'");
                    }
                    Must(went > 1 && own > 0 && picked > 1, $"ghost: vacuous, {went} tiles under a mate, {own} under the soldier in hand, {picked} mates picked");
                }
                finally { (Storeys.Tower, Storeys.Act2, BoardCurve) = (tower, act, curve); Cfg.SetBoard(w0, h0, t0); View3D.ResetCamera(); }
            }

            // what stands behind a button or a card is not pointed at: a click there is for the card
            Set(); var chips = Hud.RosterChips.ToList(); var over = On(stood); Frame(at: over); bool plain = g.HoverValid; Hud.RosterChips.Add((new Rectangle(over.X - 20, over.Y - 20, 40, 40), u)); Frame(at: over);
            Must(plain && !g.HoverValid, "a hostile behind a roster card is aimed at"); Hud.RosterChips.Clear(); Hud.RosterChips.AddRange(chips);

            // ── SPACE on a field tip ──
            bool Space() { var was = (u.X, u.Y); Frame(KeyboardKey.Space, at: On(open)); Quiet(); return (u.X, u.Y) != was; }
            Set(); g.CalloutText = "x"; g.CalloutTimer = 9; Must(!Space() && g.CalloutText == null, "SPACE on a tip walks somebody, or leaves it up");
            Set(); g.CalloutText = "x"; g.CalloutTimer = 0.01f; Frame(at: On(open)); Must(g.CalloutText == null && !Space(), "SPACE pressed as the tip runs out walks somebody"); Must(g.KbCursor && (g.CurX, g.CurY) == open && Space(), "SPACE does not take hold of the tile, or the next one does not walk there");
            // the same with a hostile under the pointer, or with a weapon in hand: nobody fires for a card
            int Rounds() => g.Players.Sum(p => p.Ammo); void Press() { Frame(KeyboardKey.Space, at: On(stood)); Quiet(); } bool Can() => g.SeenUnitAt(stood.x, stood.y) == foe && g.CanTarget(u, foe);
            Set(); foe.Hp = foe.MaxHp = 90; g.CalloutText = "x"; g.CalloutTimer = 0.01f; Frame(at: On(stood)); int had = Rounds(); Must(Can(), "no hostile in sight to fire at"); Press(); Must(Rounds() == had && g.KbCursor && (g.CurX, g.CurY) == stood, "SPACE pressed as the tip runs out fires at the hostile under the pointer"); Press(); Must(Rounds() == had - 1, "the next SPACE does not fire at it");
            Set(); foe.Hp = foe.MaxHp = 90; g.ToggleAim(); g.CalloutText = "x"; g.CalloutTimer = 0.01f; Frame(at: On(stood)); had = Rounds(); Must(g.AimMode, "FIRE is not in hand"); Press(); Must(Rounds() == had && g.AimMode, "SPACE pressed as the tip runs out fires what is in hand"); Press(); Must(Rounds() == had - 1, "the next SPACE does not fire what is in hand");

            // ── a pointer to something out of view ──
            Cfg.SetBoard(40, 24, Cfg.HomeTile); g = new Game { NoPersist = true }; g.StartMission(3); g.BriefLines = null; g.CalloutText = null; Frame(); Quiet();
            u = g.Selected = g.Players.First(p => p.CanAct); View3D.Zoom = 2.4f; View3D.Pan = new Vector2(u.WX + 0.5f, u.Y + 0.5f) - new Vector2(g.Grid.W, g.Grid.H) * 0.5f; View3D.ClampPan(g.Grid);
            // a place far off, pointed at from the middle of the picture, over ground the soldier could walk to
            var spot = new Vector2(640, 400); int far = u.WX < g.Grid.W / 2 ? g.Grid.W - 2 : 1; View3D.StagePointer(new Rectangle(spot.X - 40, spot.Y - 20, 80, 40), far, 12);
            var pan = View3D.Pan; var before = Now(); Frame(at: spot); Must(!g.HoverValid && g.PathPreview.Count == 0, "the board under a pointer is still aimed at");
            Frame(at: spot, click: MouseButton.Left); Must(Now().Split(' ')[..^2].SequenceEqual(before.Split(' ')[..^2]) && g._anims.Count == 0, "a click on a pointer gave an order");
            View3D.StagePointer(null, 0, 0); for (int i = 0; i < 240; i++) Frame(at: spot);
            var seen = View3D.TilePoint(g, far, 12); Must(View3D.Pan != pan && seen.X is > 100 and < 1180 && seen.Y is > 80 and < 720, $"the camera did not go where the pointer points: {seen}"); Must(!View3D.Glancing, "the camera never comes to rest");

            // ── a doctrine lasts the whole run: one click picks, the second takes (the promotions have their own test, PROMOTEST) ──
            Cfg.SetBoard(w0, h0, t0); g = new Game { NoPersist = true }; g.DebugDebrief("6:long"); g._reportOpen = false; g._run.PendingSpecs.Clear(); g._run.PendingPerks.Clear(); g._run.BoonOffer.Clear(); g._run.Doctrines.Clear(); g._shopDone = true;
            var two = new[] { Boon.Fortified, Boon.Scavenger }; g._run.BoonOffer.AddRange(two); Vector2 a = new(300, 380), b2 = new(540, 380); int Left() => g._run.BoonOffer.Count;
            Hud.BoonBtns.Clear(); Hud.BoonBtns.Add((two[0], new(200, 300, 200, 150))); Hud.BoonBtns.Add((two[1], new(440, 300, 200, 150)));
            void Tap(Vector2 at, double after = 0.1) { clock += after; Frame(at: at, click: MouseButton.Left); }
            Frame(at: a); Tap(a); Tap(a); Must(Left() == 2, "a doctrine that has just come up takes a click"); clock += 1; Tap(a); Must(Left() == 2, "one click takes a doctrine for good"); Tap(b2); Must(Left() == 2, "a click on the other card takes it");
            Tap(b2); Must(Left() == 0 && g._run.HasBoon(two[1]) && !g._run.HasBoon(two[0]), "the second click does not take it");
            // the same with the keys, as on the promotions
            g = new Game { NoPersist = true }; g.DebugDebrief("6:long"); g._reportOpen = false; g._run.PendingSpecs.Clear(); g._run.PendingPerks.Clear(); g._run.BoonOffer.Clear(); g._run.Doctrines.Clear(); g._shopDone = true; g._run.BoonOffer.AddRange(two);
            void Key(KeyboardKey k, double after = 0.1) { clock += after; Frame(k, at: new Vector2(10, 10)); }
            Frame(at: a); Key(KeyboardKey.One); Key(KeyboardKey.One); Must(Left() == 2 && Hud.PickedCard.Width == 0, "a doctrine that has just come up takes a key"); Key(KeyboardKey.Three, 1); Must(Left() == 2 && Hud.PickedCard.Width == 0, "[3] takes one of two");
            Key(KeyboardKey.One); Must(Left() == 2 && Hud.PickedCard.Equals(Hud.BoonBtns[0].rect), "[1] does not pick the first doctrine"); Key(KeyboardKey.Two); Must(Left() == 2, "[2] after [1] takes one"); Key(KeyboardKey.Two); Must(Left() == 0 && g._run.HasBoon(two[1]) && !g._run.HasBoon(two[0]), "[2] twice does not take the second doctrine");

            // ── the map in the barracks: the keys do what the clicks do, Enter goes where the question stands ──
            {
                g = new Game { NoPersist = true }; g.StartMission(1); g.BriefLines = null; g.DebugCampaignMap(); g._reportOpen = false; g._run.PendingSpecs.Clear(); g._run.PendingPerks.Clear(); g._run.BoonOffer.Clear(); g._shopDone = true; Hud.BoonBtns.Clear();
                Hud.NodeBtns.Clear(); var ways = g._run.NextNodes(); foreach (var q in ways) Hud.NodeBtns.Add((q.Id, new Rectangle(500 + 60 * Hud.NodeBtns.Count, 600, 40, 40))); _asked = null; clock += 9;
                Key(KeyboardKey.Enter, 5); bool one = ways.Count == 1; Must(ways.Count > 0 && g.Phase == Phase.Barracks && Asks("node" + ways[0].Id) == one, $"map: Enter with nothing chosen and {ways.Count} ways on");
                _asked = null; Key(KeyboardKey.One); Must(g.Phase == Phase.Barracks && Asks("node" + ways[0].Id), "map: [1] does not choose the first"); for (int k = 0; k < 4; k++) { clock += 3; Frame(at: new Vector2(10, 10)); } Must(Asks("node" + ways[0].Id), "map: the place chosen by key is forgotten while its card is read"); int at = g._run.EventAt, pos = g._run.MapPos; Key(KeyboardKey.Enter);
                Must(g._run.MapPos != pos || g._run.EventAt != at || g.Phase != Phase.Barracks, "map: Enter on the one that is chosen does nothing"); _asked = null; Hud.NodeBtns.Clear();
            }

            // ── the shop's KEEP n INTEL? waits for the second Enter however slow it is, and anything else takes it back ──
            {
                g = new Game { NoPersist = true }; g.DebugDebrief("6:long"); g._run.PendingPerks.Clear(); g._run.PendingSpecs.Clear(); g._run.BoonOffer.Clear(); g._reportOpen = false; g._shopDone = false; g._run.Intel = 200; _asked = null; clock += 5; Frame(); Frame();
                Key(KeyboardKey.Enter); Must(!g._shopDone && Asks("shop"), "shop: Enter does not ask"); for (int k = 0; k < 40; k++) Key(KeyboardKey.LeftShift, 0.5); Must(Asks("shop") && !g._shopDone, "shop: the question is forgotten after twenty seconds"); Key(KeyboardKey.Enter); Must(g._shopDone, "shop: a slow second Enter asks again");
                g._shopDone = false; _asked = null; Key(KeyboardKey.Enter, 1); Tap(new Vector2(3, 3)); Must(!Asks("shop") && !g._shopDone, "shop: the question outlives a click on something else"); Key(KeyboardKey.Enter); Must(!g._shopDone, "shop: Enter after it leaves at once");
            }
            // ── with the squad picked a click beside the board says so; on a panel it is no order and no news ──
            Cfg.SetBoard(40, 24, Cfg.HomeTile); g = new Game { NoPersist = true }; g.StartMission(3); g.BriefLines = null; g.CalloutText = null; g.BannerTimer = 0; Frame(); Quiet(); View3D.Zoom = 0.6f; View3D.Pan = new Vector2(20, 12); View3D.ClampPan(g.Grid); Frame();
            {
                var off = Enumerable.Range(0, 40 * 25).Select(i => new Vector2(20 + i % 40 * 31, 20 + i / 40 * 31)).FirstOrDefault(p => { Frame(at: p); return !g.HoverValid && !Hud.Panels.Any(r => Raylib.CheckCollisionPointRec(p, r)) && View3D.PointerAt(p) == null && g.FlagPointed(p) == null && !Raylib.CheckCollisionPointRec(p, Hud.EndTurnRect) && !Raylib.CheckCollisionPointRec(p, Hud.ObjectiveRect) && !Raylib.CheckCollisionPointRec(p, Hud.SquadChip) && !Hud.RosterChips.Any(c => Raylib.CheckCollisionPointRec(p, c.rect)) && View3D.SectionAt(p) < 0 && !Hud.ActionButtons.Any(b => Raylib.CheckCollisionPointRec(Surface.PointerIn(Surface.Slot.ActionBar, p), b.Rect)); });
                Must(off != default, "march: no place beside the board to click on"); foreach (var e in g.Enemies) e.Alert = AlertLevel.Unaware; g._marchNote = null; if (!g.SquadPicked) Frame(KeyboardKey.I); Must(g.SquadPicked, $"march: [I] does not pick the squad: '{g._marchNote}'");
                Frame(at: off, click: MouseButton.Left); Must(g._marchNote?.Contains("OFF THE BOARD") == true && g.SquadPicked && g._orders.Count == 0, $"march: a click beside the board says '{g._marchNote}', picked {g.SquadPicked}"); g._marchNote = null; g.SquadPicked = false;
                Frame(at: off, click: MouseButton.Left); Must(g._marchNote == null, "march: with nobody picked a click beside the board talks");
            }
            // ── a frag: what it says it breaks is what it breaks; and who dies of it out of sight is a line in the log, whoever is only hurt is not ──
            {
                bool eyes = Vision.Enabled; Vision.Enabled = true; u = g.Players[0]; Vision.Refresh(g.Grid, g.Players); int x0 = 0, y0 = 0; bool DarkFloor(int i, int j) => g.Grid.IsFloor(i, j) && g.Grid.HeightAt(i, j) == 0 && g.UnitAt(i, j) == null && Vision.At(i, j) != Vision.Visible && !g.Grid.IsBarrel(i, j);
                for (int x = g.Grid.W - 3; x > 3 && x0 == 0; x--) for (int y = 2; y < g.Grid.H - 2; y++) if (Enumerable.Range(x - 1, 3).All(i => Enumerable.Range(y - 1, 3).All(j => DarkFloor(i, j)))) { (x0, y0) = (x, y); break; }
                Must(x0 > 0, "frag: no dark ground"); void Lay(int i, int j, TileType t) { g.Grid.Tiles[i, j] = t; g.Grid.SetCoverHp(i, j); }
                Lay(x0 - 1, y0 - 1, TileType.HighCover); Lay(x0, y0 - 1, TileType.LowCover); Lay(x0 + 1, y0 - 1, TileType.HighCover); Must(g.FragBreaks(x0, y0).Count == 0, "frag: it tells of cover nobody has scanned");
                for (int i = x0 - 1; i <= x0 + 1; i++) for (int j = y0 - 1; j <= y0 + 1; j++) Vision.Tile[i, j] = Vision.Remembered;
                var say = g.FragBreaks(x0, y0); Must(say.Count == 3 && say.Count(t => t.low) == 2 && say.Contains((x0, y0 - 1, false)), $"frag: of two HIGH and one LOW it says {string.Join(" ", say)}"); (g.TgtOk, g.TgtX, g.TgtY) = (true, x0, y0); Must(g.FragHint().Contains("COVER: 1 gone, 2 down to LOW"), $"frag: the hint says '{g.FragHint()}'"); g.TgtOk = false;
                foreach (bool dies in new[] { false, true })
                {
                    var e = g.Enemies.First(q => q.Alive && !q.IsBoss); (e.X, e.Y, e.Hp, e.MaxHp) = (x0, y0, dies ? 1 : 60, 60); e.SyncPos(); Must(!Vision.Shows(e), "frag: the hostile was to stand out of sight"); int lines = Stats.CombatLog.Count;
                    g.Enqueue(new GrenadeAnim(u, x0, y0), Team.Player); Quiet(); var told = Stats.CombatLog.Skip(lines).Where(l => l.Text.Contains("FRAG")).Select(l => l.Text).ToList();
                    Must(e.Alive != dies && (dies ? told.Count == 1 && told[0].Contains("OUT OF SIGHT") && !told[0].Contains(e.Name) : told.Count == 0), $"frag: out of sight, {(dies ? "dead" : "hurt")}, and the log says '{string.Join(" | ", told)}'");
                    if (!dies) foreach (var (bx, by, low) in say) Must(g.Grid.Tiles[bx, by] == (low ? TileType.LowCover : TileType.Floor), $"frag: it said {(low ? "LOW" : "gone")} of {bx},{by} and it is {g.Grid.Tiles[bx, by]}");
                }
                Vision.Enabled = eyes;
            }

            // ── the barracks: training is bought without a question that the next screen asks again, and the whole debrief can be read once more ──
            Cfg.SetBoard(w0, h0, t0); g = new Game { NoPersist = true }; g.DebugDebrief("6:long"); g._run.PendingPerks.Clear(); g._run.PendingSpecs.Clear(); g._run.BoonOffer.Clear(); g._reportOpen = false;
            Hud.DebriefBtn = new Rectangle(200, 480, 200, 22); Frame(at: new Vector2(210, 490)); Must(!g.ReportOpen, "the debrief opens by itself"); Frame(at: new Vector2(210, 490), click: MouseButton.Left); Must(g.ReportOpen && g.Phase == Phase.Barracks, "a click on DEBRIEF does not show all of it");
            Frame(KeyboardKey.Enter); Must(!g.ReportOpen && g.Phase == Phase.Barracks, "Enter does not close the debrief, or does more"); Hud.DebriefBtn = default;
            g._run.Intel = 100; int cost = g.CostFor(2, g.Crew.First(p => g.ShopTakes(2, p))); g.StartPurchase(2);
            Must(!g.ArmoryMode && g.Hand == null && g._run.Intel == 100 - cost && g._run.PendingPerks is [{ Bonus: true }], $"training asks who before its own screen does: loadout {g.ArmoryMode}, {g._run.Intel} intel, {g._run.PendingPerks.Count} offers");
        }
        finally { Inp.Feed = feed0; Hud.MousePin = pin0; View3D.StagePointer(null, 0, 0); View3D.ResetCamera(); Cfg.SetBoard(w0, h0, t0); Display.AutoCam = cam0; }
    }
}
