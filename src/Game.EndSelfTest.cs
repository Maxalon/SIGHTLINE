using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_ENDTEST=1: how a fight ends and what is said on the way. Real frames through `Update`, input fed as the monkey feeds it.
    /// (a) the last blow, a beat, the word, then the sheet; longer for a boss, longest for the finale; a key ends it, its double presses nothing; faster with
    /// ANIM SPEED, none for a bot; a quit in the middle settles. (b) the banner that ends the hiding says why, and names nobody unseen. (c) the mark of a shot from out of sight goes
    /// with a death the squad saw, and stays with one it did not. (d) what a slip would cost is asked for twice. (e) CONFIRM? names who can still act.
    /// (f) the picture goes to the hostile a banner names, floor and all.
    public static string EndSelfTest()
    {
        var fails = new List<string>(); void Must(bool ok, string what) { if (!ok) fails.Add(what); }
        var feed0 = Inp.Feed; var pin0 = Hud.MousePin; var (w0, h0, t0) = (Cfg.GridW, Cfg.GridH, Cfg.Tile); var (scan0, end0, exists0, tower0, act0) = (Vision.Enabled, EndMoments, SaveGame.ExistsPin, Storeys.Tower, Storeys.Act2);
        bool curve0 = BoardCurve; float ui0 = Cfg.UiScale; double clock = 100; Game g = null; string lengths = "";
        void Frame(KeyboardKey? key = null, Vector2? at = null, MouseButton? click = null)
        {
            var f = new Inp.Frame { Dt = 1f / 60f, Time = clock += 1.0 / 60, Mouse = at ?? new Vector2(640, 400) };
            if (key is { } k) { f.Pressed.Add(k); f.Keys.Enqueue((int)k); }
            if (click is { } b) { f.Clicked.Add(b); f.Held.Add(b); }
            Inp.Feed = f; Hud.MousePin = f.Mouse; g.Update(f.Dt);
        }
        static void Fell(Game g, Unit u, Unit by) { for (int i = 0; i < 4 && u.Alive; i++) { u.Hp = 0; u.WasDownedThisMission = true; g.KillUnit(u); } if (by != null) g.CreditKill(by); }
        Game New(int mission, Objective? o = Objective.Eliminate)
        {
            g = new Game { NoPersist = true, AnimSpeedOverride = 1f }; g.StartMission(mission); g.BriefLines = null; g.CalloutText = null; g.SquadConcealed = false; g.Pressure = 0;
            if (o is { } ob) { g.Objective = ob; g.Secondary = SecondaryKind.None; } for (int i = 0; i < 600 && g._anims.Count > 0; i++) Frame(); return g;
        }
        // the seconds from the blow to the sheet, and the word
        (float t, string word, string sub) Play(Func<bool> sheet, KeyboardKey? key = null)
        {
            float t = 0; string word = null, sub = null;
            for (int i = 0; i < 1500 && !sheet(); i++) { Frame(key != null && i > 60 ? key : null); t += 1f / 60f; if (g.Ending is { } e) (word, sub) = (e.Word, e.Sub); }
            return (t, word, sub);
        }
        void Clear(Unit by, Unit last = null) { foreach (var e in g.Enemies.Where(e => e.Alive && e != last).ToList()) Fell(g, e, by); if (last != null) Fell(g, last, by); }
        bool Home() => g.Phase == Phase.Barracks; bool Lost() => g.Phase == Phase.Lose; bool Won() => g.Phase == Phase.Win;
        try
        {
            SaveGame.ExistsPin = false;
            // ── (a) ──
            EndMoments = false; New(2); Clear(g.Players[0]); var (plain, no, _) = Play(Home); Must(no == null && plain < 1.5f, $"(a) switched off: {plain:0.0} s, '{no}'");
            EndMoments = true; New(2); var gun = g.Players[0]; Clear(gun); var (won, word, sub) = Play(Home); lengths += $"field {won:0.0}";
            Must(word == "FIELD CLEARED" && sub?.Contains(gun.Name) == true && won is > 2f and < 4f, $"(a) a field cleared: {won:0.0} s, '{word}', '{sub}'");
            New(2); Clear(g.Players[0]); var (cut, _, _) = Play(Home, KeyboardKey.Space); Must(cut < 1.5f && Home(), $"(a) a key does not lead to the sheet: {cut:0.0} s"); g._reportOpen = true;
            Hud.ReportBtn = new Rectangle(0, 0, 1280, 800); Frame(click: MouseButton.Left); Must(g._reportOpen, "(a) the second half of a double click closes the sheet"); clock += 1; Frame(click: MouseButton.Left); Must(!g._reportOpen, "(a) the sheet takes no click at all"); Hud.ReportBtn = default;
            New(2); g.AnimSpeedOverride = 3f; Clear(g.Players[0]); var (fast, _, _) = Play(Home); Must(fast < won * 0.6f, $"(a) ANIM SPEED 3: {fast:0.0} s, {won:0.0} at 1");
            New(2); g.AutoPlay = true; Clear(g.Players[0]); bool held = false; for (int i = 0; i < 30; i++) { Frame(); held |= g.Ending != null; } Must(!held, "(a) a bot waits for the moment"); g.AutoPlay = false;
            New(2); Clear(g.Players[0]); for (int i = 0; i < 40 && g.Ending == null; i++) Frame(); int paid = g._run.Mission; Must(g.Ending != null && g.Phase == Phase.PlayerTurn, "(a) no moment to cut"); g.CloseEnding(); Must(Home() && g.Ending == null, "(a) closed in the middle it settles nothing");

            {   // the picture it ends on: the last one fell in a corner, and the squad that did it is in the picture too, clear of the word
                New(2); var zoom = (View3D.Zoom, View3D.Pan); gun = g.Players[0]; var end = g.Enemies.First(e => e.Alive); (end.X, end.Y) = (g.Grid.W - 1, g.Grid.H - 1); end.SyncPos();
                foreach (var (p, i) in g.Players.Select((p, i) => (p, i))) { (p.X, p.Y) = (g.Grid.W - 16 + i, g.Grid.H - 9); p.SyncPos(); }
                Clear(gun, end); for (int i = 0; i < 150 && !(g.Ending is { } en && en.T > 1.9f); i++) Frame();
                int seen = g.Players.Count(p => { var c = View3D.TilePoint(g, p.X, p.Y); return c.X > 40 && c.X < Cfg.ScreenW - 40 && c.Y > Cfg.HudTopInset + 20 && c.Y < Cfg.ScreenH * 0.66f; }); var spot = View3D.TilePoint(g, end.X, end.Y);
                Must(g.Ending != null && seen == g.Players.Count && spot.X > 0 && spot.X < Cfg.ScreenW && spot.Y < Cfg.ScreenH * 0.66f, $"(a) the last picture has {seen} of {g.Players.Count} in it, and the last blow at {spot.X:0},{spot.Y:0}"); (View3D.Zoom, View3D.Pan) = zoom;
            }

            New(Run.MaxMissions, null); gun = g.Players[1]; var boss = g.Hvt; Must(boss != null && g.Objective == Objective.Decapitate, "(a) no boss in the finale");
            if (boss != null)
            {
                string whom = Bare(boss.Name).ToUpperInvariant(); Fell(g, boss, gun); if (g.Enemies.Find(e => e.Alive) is { } near) Fell(g, near, gun); var (last, w2, s2) = Play(Won); lengths += $", finale {last:0.0}";
                Must(last > won + 3f && w2 == $"THE {whom} IS DOWN" && s2?.Contains(gun.Name) == true, $"(a) the finale: {last:0.0} s, '{w2}', '{s2}'");
                Must(g.LastBlowBy == gun.Name && !string.IsNullOrEmpty(g.LastBlowOn) && g.EndHome?.Count == g.Players.Count(p => p.Alive && !p.IsVip), $"(a) the sheet: '{g.LastBlowBy}' on '{g.LastBlowOn}', {g.EndHome?.Count} home");
            }
            New(1); g._run.CheckpointUsed = true; foreach (var p in g.Players.ToList()) Fell(g, p, null);
            var (over, w3, s3) = Play(Lost); if (Lost()) lengths += $", squad gone {over:0.0}"; Must(Lost() && over > 3f && w3 == "THE SQUAD IS GONE" && s3?.Contains("last to fall") == true, $"(a) a lost squad: {g.Phase}, {over:0.0} s, '{w3}', '{s3}'");
            // the ground of a DEFEND lost: nothing "got away" there. With all of them bleeding it is the squad, with one up it is the ground
            foreach (bool oneUp in new[] { false, true })
            {
                New(5, Objective.Defend); g.HoldZone.Clear(); g.HoldZone.Add((3, 3)); g.GroundLeft = 0; g._run.MissionsLost = FailLimit; g._run.CheckpointUsed = false; foreach (var p in g.Players.Skip(oneUp ? 1 : 0)) { p.Hp = 1; p.Downed = true; p.DownedTurns = 3; }
                g.CheckEnd(); var (w4, s4) = (g.Ending?.Word, g.Ending?.Sub); Must(w4 == (oneUp ? "GROUND LOST" : "THE SQUAD IS GONE") && s4?.Contains("An emergency squad gets one last try") == true, $"(a) the ground lost, one up {oneUp}: '{w4}', '{s4}'");
            }

            // ── (b) ──
            Vision.Enabled = true; Util.Reseed(7); New(3); var me = g.Players[0]; var foe = g.Enemies.First(e => e.Alive);
            string Hear(Action a) { g.SquadConcealed = true; g.BannerSub = null; g.BannerTimer = 0; a(); return $"{g.BannerText}|{g.BannerSub}"; }
            Vision.Refresh(g.Grid, g.Players); foreach (var e in g.Enemies) if (!Vision.Shows(e)) { foe = e; break; } Must(!Vision.Shows(foe), "(b) nobody hidden to come near");
            string dark = Hear(() => g.BreakConcealment(target: me, seenBy: foe)), loud = Hear(() => g.BreakConcealment()), hit = Hear(() => g.BreakConcealment(me));
            Must(dark.Contains("SEEN") && !dark.Contains("AMBUSH") && !dark.Contains(Codex.Called(foe)) && !dark.Contains(foe.Name), $"(b) too near one nobody sees: '{dark}'");
            Must(loud.Contains("HEARD") && !loud.Contains("AMBUSH"), $"(b) a noise: '{loud}'"); Must(hit.StartsWith("AMBUSH!"), $"(b) an attack out of hiding: '{hit}'");
            // the way it comes about in play: a step beside a hostile who is awake
            (foe.X, foe.Y) = (me.X, Math.Clamp(me.Y + (me.Y > 3 ? -2 : 2), 0, g.Grid.H - 1)); foe.SyncPos(); foe.Alert = AlertLevel.Alert; Vision.Refresh(g.Grid, g.Players);
            string step = Hear(() => g.OnUnitEnteredTile(me)); if (!g.SquadConcealed) Must(step.StartsWith("THE SQUAD IS SEEN") && step.Contains(Codex.Called(foe)) == Vision.Shows(foe), $"(b) a step beside a hostile: '{step}', in sight {Vision.Shows(foe)}"); else fails.Add("(b) a step beside a hostile and still hidden");

            // ── (c) ──
            New(3); Vision.Refresh(g.Grid, g.Players); foreach (bool seen in new[] { true, false })
            {
                foe = g.Enemies.First(e => e.Alive && !Vision.Shows(e)); int x = foe.X, y = foe.Y; bool Marked() => View3D.ShotMarks(g).Any(m => (m.FromX, m.FromY) == (x, y)); View3D.NoteShot(foe, g.Players[0], g.Turn); Must(Marked(), "(c) no mark to begin with");
                if (seen) { View3D.SawFall(foe); foe.Alive = false; } else foe.Alive = false;
                Must(Marked() != seen, seen ? "(c) seen to die, and the mark stays" : "(c) dead unseen, and the mark tells it by going");
            }

            // ── (d) ──
            EndMoments = false; g = new Game { NoPersist = true }; g.DebugDebrief("6:long"); g._run.PendingPerks.Clear(); g._run.PendingSpecs.Clear(); g._run.BoonOffer.Clear(); g._reportOpen = false; g._shopDone = false; g._run.Intel = 200; clock += 5; Frame();
            Must(g.ShopSlots().Any(g.CanBuy), "(d) nothing to buy"); Frame(KeyboardKey.Enter); Must(!g._shopDone && Asks("shop"), "(d) one Enter leaves a shop with something left to buy"); Frame(KeyboardKey.Enter); Must(g._shopDone, "(d) nor does the second");
            g._shopDone = false; g._run.Intel = 0; clock += 5; Frame(KeyboardKey.Enter); Must(g._shopDone, "(d) with nothing to spend Enter asks all the same");
            g._run = new Run(); g._run.Start(); g.Phase = Phase.Barracks;
            if (g._run.NextNodes().Count > 0 && !g.EventPending)
            {
                int pos = g._run.MapPos; clock += 5; Hud.NodeBtns.Clear(); Hud.NodeBtns.Add((g._run.NextNodes()[0].Id, new Rectangle(600, 380, 80, 40)));
                Frame(click: MouseButton.Left); Must(g._run.MapPos == pos && g.Phase == Phase.Barracks, "(d) one click on a sector is a mission"); clock += 5; Frame(click: MouseButton.Left); Must(g._run.MapPos == pos, "(d) a click long after the first one is the second"); Frame(click: MouseButton.Left); Must(g._run.MapPos != pos, "(d) the second click does not go there");
            }
            else fails.Add("(d) no map to click on");

            // ── (e) ──
            Vision.Enabled = false; New(2); foreach (var p in g.Players) p.ActionsLeft = 0; g.Players[1].ActionsLeft = 1; g._lastSig = g.TurnSig; g.RequestEndTurn();
            Must(g.EndTurnArmed && g.MarchNote?.StartsWith($"{g.Players[1].Name} CAN STILL ACT") == true, $"(e) CONFIRM? and it says '{g.MarchNote}'"); Must(g.MarchFoe == null, "(e) it points at somebody");
            g.EndTurnArmed = false; Must(g.MarchNote == null, "(e) the line outlives the question");

            // ── (e2) HUNKER takes the rest of a turn: one press of its key or its button asks, for that soldier alone and for four seconds ──
            New(2); foreach (var p in g.Players) p.ActionsLeft = 2; var (h1, h2) = (g.Players[0], g.Players[1]); g.Selected = h1; Frame(KeyboardKey.Three); Must(!h1.Hunkered && h1.ActionsLeft == 2 && HunkerAsks(h1), "(e2) one press of [3] is a turn gone");
            g.Selected = h2; Frame(KeyboardKey.Three); Must(!h2.Hunkered && !HunkerAsks(h1), "(e2) the question put to one is answered by the next"); clock += 5; Frame(KeyboardKey.Three); Must(!h2.Hunkered, "(e2) a press long after the first one is the second");
            Frame(KeyboardKey.Three); Must(h2.Hunkered && h2.ActionsLeft == 0, "(e2) the second press does nothing"); g.Selected = h1; var bar = Hud.ActionButtons; Vector2 on3 = new(500, 730); Hud.ActionButtons = new[] { new UiButton { Id = "hunker", Rect = new(on3.X - 30, on3.Y - 20, 60, 40), Enabled = true } };
            for (int i = 0; i < 30; i++) Frame(at: on3); Frame(at: on3, click: MouseButton.Left); Must(!h1.Hunkered && HunkerAsks(h1), "(e2) one click on the button is a turn gone"); Frame(at: on3); Frame(at: on3, click: MouseButton.Left); Must(h1.Hunkered, "(e2) the second click does nothing"); Hud.ActionButtons = bar;
            // the card with the odds is there before the shot, and nothing lies over the picture of it while it flies
            New(2); gun = g.Players[0]; foe = g.Enemies.First(e => e.Alive); (foe.X, foe.Y) = Enumerable.Range(0, g.Grid.W * g.Grid.H).Select(i => (i % g.Grid.W, i / g.Grid.W)).First(t => { (foe.X, foe.Y) = t; return g.CanTarget(gun, foe) && g.UnitAt(t.Item1, t.Item2) == foe; });
            foe.SyncPos(); foe.Hp = foe.MaxHp = 90; foe.Alert = AlertLevel.Alert; gun.ActionsLeft = 2; g.Selected = gun;
            string Card() { var says = new List<(string, float)>(); Cfg.CaptureText = says; Raylib.BeginDrawing(); Hud.DebugDrawTooltip(g); Raylib.EndDrawing(); Cfg.CaptureText = null; return string.Join("/", says.Select(t => t.Item1)); }
            var over_ = View3D.MarkerAt(g.Grid, foe, g.Cam3D).Plate; g.AimMode = true; g.AimTarget = foe; Frame(at: over_); Must(Card() is var odds && odds.Contains("CRIT") && odds.Contains(" OF 90 HP"), $"(e2) aimed, and the card says '{Card()}'"); foe.Hp = 1; Must(Card().Contains(": DIES"), $"(e2) a shot that kills, and the card says '{Card()}'"); foe.Hp = 90; g.IssueShoot(foe); int shown = 0, flew = 0;
            for (int i = 0; i < 300 && g._anims.Count > 0; i++) { Frame(at: over_); if (g._anims.Exists(q => q is ShotAnim)) { flew++; if (Card() != "") shown++; } } Must(flew > 10 && shown == 0, $"(e2) a card lay over {shown} of the shot's {flew} frames");

            // ── (f) ──
            Vision.Enabled = true; BoardCurve = true; Storeys.Tower = 4; g = StageBoard(7401, 6, Objective.Steal); g.NoPersist = true; g.BriefLines = null; for (int i = 0; i < 600 && g._anims.Count > 0; i++) Frame(); me = g.Players[0]; foe = g.Enemies.First(e => e.Alive);
            var up = Enumerable.Range(0, g.Grid.AW * g.Grid.H).Select(i => (x: i % g.Grid.AW, y: i / g.Grid.AW)).Where(t => g.Grid.FloorAt(t.x) == 1 && g.Grid.IsFloor(t.x, t.y)).Take(2).ToList(); var mate = g.Players[1];
            (mate.X, mate.Y) = up[0]; (foe.X, foe.Y) = up[1]; mate.SyncPos(); foe.SyncPos(); foe.Alert = AlertLevel.Alert; Vision.Refresh(g.Grid, g.Players); g.Selected = me; g.Phase = Phase.PlayerTurn; View3D.CheckFloors(g);
            Must(Vision.Shows(foe) && View3D.Floor == 0, $"(f) stage: shown {Vision.Shows(foe)}, floor {View3D.Floor}");
            (g._announced, g._announcedPicks) = (foe, g._picks); g.ShowBanner("NEW CONTACT", true, null); View3D.CheckFloors(g); Must(View3D.Floor == 1, $"(f) announced upstairs, and the picture is on floor {View3D.Floor}");
            g.SelectUnit(me); View3D.CheckFloors(g); Must(View3D.Floor == 0, "(f) somebody was asked for, and the picture stays with the banner");

            // ── (g) the sheets, and what is asked: no word on another at any text size. SIGHTLINE_ENDPICS=1 keeps the pictures ──
            Vision.Enabled = false; BoardCurve = curve0; Storeys.Tower = tower0; Cfg.SetBoard(w0, h0, t0); Inp.Feed = feed0; int sheets = 0, counted = 0; bool pics = Environment.GetEnvironmentVariable("SIGHTLINE_ENDPICS") == "1";
            foreach (var sc in ScreenCases.Where(c => c.Name.StartsWith("WIN") || c.Name.StartsWith("LOSE") || c.Name.EndsWith("-SURE") || c.Name == "CONFIRM").Append(new ScreenCase("MAP-SURE",     g => { g.StartMission(1); g.BriefLines = null; g.DebugCampaignMap(); if (g._run.NextNodes().Count > 0) g.AskNow("node" + g._run.NextNodes()[0].Id); })))
                foreach (float ui in Display.UiScaleLevels)
                {
                    Util.Reseed(FitScreenSeed); Cfg.UiScale = ui; Hud.MousePin = new Vector2(-4000, -4000); _asked = null; g = new Game { NoPersist = true }; sc.Stage(g); for (int i = 0; i < 3; i++) g.Update(1f / 60f);
                    bool ended = (sc.Name.StartsWith("WIN") || sc.Name.StartsWith("LOSE")) && g.Mode == GameMode.Campaign && g._run is { Mission: > 2 }; if (ended) { g._run.MissionsLost = 1; g._run.LostAt = new() { 2 }; }      // one was lost on the way: it is not counted as won
                    var ink = new List<(string s, Rectangle r)>(); Hud.AnimPin = 1f; Hud.TimePin = Renderer.TimePin = 1000.0;
                    try
                    {
                        for (int i = 0; i < 40; i++)        // the parts settle apart
                        {
                            ink.Clear(); Raylib.BeginDrawing(); Raylib.ClearBackground(Pal.Bg); Cfg.InkProbe = null; g.DrawBoardLayer();
                            Cfg.InkProbe = (t, p, box, _, alpha) => { if (alpha > 0.1f && !string.IsNullOrWhiteSpace(t)) ink.Add((t, new Rectangle(p.X + 1, p.Y + box.Y * 0.2f, box.X - 2, box.Y * 0.6f))); };
                            g.DrawHudLayer(); Cfg.InkProbe = null; Raylib.EndDrawing();
                        }
                        if (pics) Raylib.TakeScreenshot($"end_{sc.Name}_{ui * 100:0}.png");
                    }
                    finally { Cfg.InkProbe = null; Hud.AnimPin = -1f; Hud.TimePin = Renderer.TimePin = -1.0; }
                    sheets++; if (sc.Name.StartsWith("WIN") || sc.Name.StartsWith("LOSE"))
                        for (int i = 0; i < ink.Count; i++) for (int j = 0; j < i; j++) if (ink[i].s != ink[j].s && Raylib.CheckCollisionRecs(ink[i].r, ink[j].r)) fails.Add($"(g) {sc.Name} at {ui * 100:0}%: '{ink[i].s}' on '{ink[j].s}'");
                    if (ended) { Must(ink.Count(t => t.s == "LOST") == 1, $"(g) {sc.Name} at {ui * 100:0}%: the lost mission is not called so on the road"); counted++; int had = g.Phase == Phase.Win ? Run.MaxMissions - 1 : g._run.Mission - 2; Must(ink.Any(t => t.s.Contains($"{had} of {Run.MaxMissions} missions won")), $"(g) {sc.Name} at {ui * 100:0}%, one mission lost on the way: '{string.Join(", ", ink.Where(t => t.s.Contains("missions")).Select(t => t.s))}', want {had}"); }
                    string asks = sc.Name switch { "SHOP-SURE" => "KEEP 24 INTEL?", "DRAFT-SURE" => "OVERWRITE THE SAVED RUN?", "MAP-SURE" => "AGAIN TO GO", "WARROOM-SURE" => "SURE?", "CONFIRM" => "CAN STILL ACT", _ => null };
                    if (asks != null) Must(ink.Any(t => t.s.Contains(asks)), $"(g) {sc.Name} at {ui * 100:0}%: '{asks}' is not on the screen");
                    if (sc.Name != "MAP-SURE") continue;
                    // the pointer rests on the place: the card over the map covers that line and says it itself, in the window, and the question does not run out
                    Must(Hud.NodeBtns.Count > 0, "(g) no place to go on the map"); var on = Hud.NodeBtns.FirstOrDefault(b => Asks("node" + b.Item1)).Item2; Hud.MousePin = on.Position + on.Size / 2; _askedAt = Inp.GetTime() - 3.5; g.HandleNodeClick(); Must(Inp.GetTime() - _askedAt < 1, "(g) the map forgets its question under the pointer");
                    for (int i = 0; i < 3; i++) { ink.Clear(); Raylib.BeginDrawing(); Raylib.ClearBackground(Pal.Bg); Cfg.InkProbe = (t, p, box, _, alpha) => ink.Add((t, new Rectangle(p, box))); g.DrawHudLayer(); Cfg.InkProbe = null; Raylib.EndDrawing(); }
                    if (pics) Raylib.TakeScreenshot($"end_MAP-HOVER_{ui * 100:0}.png");
                    int at = ink.FindIndex(t => t.s == "CLICK IT AGAIN TO GO"); Must(at >= 0 && ink[at].r.Y > 0 && ink[at].r.X + ink[at].r.Width < Cfg.ScreenW && !ink.Skip(at + 1).Any(t => Raylib.CheckCollisionRecs(t.r, ink[at].r)), $"(g) MAP-SURE at {ui * 100:0}%, pointer on it: the card does not say that a second click goes");
                }
            lengths += $"; {sheets} screens, {counted} that count the missions won"; if (counted == 0) fails.Add("(g) no screen counted the missions won");
        }
        catch (Exception e) { fails.Add(e.ToString()); }
        finally
        {
            Inp.Feed = feed0; Hud.MousePin = pin0; Vision.Enabled = scan0; EndMoments = end0; SaveGame.ExistsPin = exists0; Storeys.Tower = tower0; Storeys.Act2 = act0; BoardCurve = curve0;
            Cfg.UiScale = ui0; _asked = null; Hud.NodeBtns.Clear(); View3D.EndOver(); View3D.ForgetFloors(); View3D.ResetCamera(); Cfg.SetBoard(w0, h0, t0);
        }
        return fails.Count == 0 ? $"ENDTEST: PASS (seconds: {lengths})" : "ENDTEST: FAIL\n   " + string.Join("\n   ", fails);
    }
}
