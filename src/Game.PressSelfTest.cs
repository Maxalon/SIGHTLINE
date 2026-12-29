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
            foreach (var spec in new[] { Spec.Phantom }) { u.Spec = spec; u.AbilityCd = 0; u.ActionsLeft = 2; bool was = u.FiredFromConcealment; Stance(); Must(u.FiredFromConcealment, "PHANTOM is not staged"); Frame(KeyboardKey.Escape); Must(u.FiredFromConcealment == was, "PHANTOM keeps the ambush of a stance put away"); }

            // somebody else first, and back: the key is pressed to make sure, and what is ready stays ready
            u.Spec = Spec.None; u.AbilityCd = 0; u.ActionsLeft = 2; g.Paused = false; Stance(); g.SelectUnit(g.Players.First(p => p != u && p.CanAct)); Frame(); g.SelectUnit(u); Frame();
            Frame(KeyboardKey.Five); Must(u.Slipstreaming && u.AbilityCd > 0, "[5] after another soldier puts SLIPSTREAM away without a word"); Frame(KeyboardKey.Five); Away("[5] once more");

            // ── a verb that is its own target takes two presses, and says so after the first ──
            g.ClearModes(); g.Fx.Texts.Clear(); u.Ups.Add(UpId.Shadow); u.ResetVerbs(); g.ArmVerb("shadow"); Must(g.Arming != null && AgainLabel(g.Arming) == "CONFIRM?" && g.Fx.Texts.Any(p => p.Text.Contains("AGAIN")), "SHADOW is armed and nothing asks for the second press"); g.ClearModes();
            // ── a throw says beforehand that it is the turn's attack ──
            u.ActionsLeft = 2; u.Grenades = 1; u.RunGun = false; g.ArmVerb("grenade"); Must((g.ThrowCost() != null) == ThrowIsAction, "a frag in hand and nothing about the shot it costs");
            u.RunGun = true; Must(g.ThrowCost() == null, "RUN AND GUN shoots after a throw and is told it cannot"); u.RunGun = false; u.ActionsLeft = 1; Must(g.ThrowCost() == null, "with one action left there is no shot to lose"); u.ActionsLeft = 2; g.ClearModes(); Must(g.ThrowCost() == null, "nothing is in hand");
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
                (g.Objective, g.Terminal, g.HackedThisTurn, g.HackProgress) = (obj, term, done, 0); (u.X, u.Y, pal.X, pal.Y, pal.ActionsLeft) = (ux, uy, px, py, pa);
            }

            // ── a verb in hand has its own odds: the plain shot's refusal is not said beside them, and is with nothing in hand ──
            {
                var e = g.Enemies.First(q => q.Alive); var (en, ammo, ax, ay) = (Vision.Enabled, u.Ammo, e.X, e.Y); Vision.Enabled = false; (e.X, e.Y) = (u.X + 2, u.Y); u.ActionsLeft = 2; u.Ammo = 0;
                Must(g.NoShotLine(e) != null, "no shot and no word why"); g.Arming = VerbRow("pierce"); Must(g.NoShotLine(e) == null, $"PIERCE in hand and the card says '{g.NoShotLine(e)}'");
                g.ClearModes(); u.Ammo = Math.Max(1, ammo); u.ActionsLeft = 0; Must(g.NoShotLine(e) != null, "no actions left and no word"); u.ActionsLeft = 2; (Vision.Enabled, u.Ammo, e.X, e.Y) = (en, ammo, ax, ay);
                // ── fire on the way: PYROMANIACS are seared and do not catch it ──
                var boons = Combat.RunBoons; var (fx, fy) = (u.X, u.Y); int was = g.Grid.Fire[fx, fy]; g.Grid.Fire[fx, fy] = 2; g.PathPreview = new() { (fx, fy) };
                Combat.RunBoons = new(); Must(View3D.HotWay(g)?.EndsWith("IT BURNS") == true, $"fire on the way: '{View3D.HotWay(g)}'");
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
            Must(!Click(stood) && g.LastRefusal == $"{foe.Name} IS DEAD. CLICK AGAIN TO GO THERE", $"a click where a hostile died under the pointer: {g.LastRefusal ?? "somebody walked"}"); Must(Click(stood), "the second click there does not go either");
            Set(); foe.Alive = false; Frame(at: On(open)); Must(!Click(stood) && g.LastRefusal?.Contains("IS OUT OF SIGHT") == true, $"a death nobody saw, told or walked over: {g.LastRefusal ?? "somebody walked"}");
            Set(); Put(g.Grid.W - 1, g.Grid.H - 1); Frame(at: On(open)); Must(!Click(stood) && g.LastRefusal?.Contains("HAS MOVED") == true, $"a click where a hostile stood a moment ago: {g.LastRefusal ?? "somebody walked"}");
            Set(); Frame(at: On(stood)); View3D.Zoom = 2.2f; View3D.Pan += new Vector2(3, 0); { var was = (u.X, u.Y); g.LastRefusal = null; var at = g._aimedAt.Value.at; Frame(at: at, click: MouseButton.Left); Quiet(); if (g.SeenUnitAt(g.HoverX, g.HoverY) == null) Must((u.X, u.Y) == was, "the picture slid away under the pointer, and the click walks"); } View3D.ResetCamera();
            // and it is nobody's brake: other ground at once, that ground a little later
            Set(); foe.Alive = false; Frame(at: On(open)); Must(Click(open), $"other ground does not answer at once: {g.LastRefusal}");
            Set(); foe.Alive = false; Frame(at: On(open)); Later(GoneSeconds + 0.5, open); Must(Click(stood), $"where one died long ago still says no: {g.LastRefusal}");
            Set(); g.HoverX = stood.x; Frame(at: On(stood)); foe.Alive = false; Frame(at: On(open)); Later(GoneSeconds + 0.5, open); Must(Click(stood), $"a pointer that has been elsewhere is still held to be on the hostile: {g.LastRefusal}");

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
