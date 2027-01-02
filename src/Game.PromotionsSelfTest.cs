using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_SYNSHOT=promo:<what> and SIGHTLINE_PROMOTEST: a squad with something to choose, dealt by the rules that always deal it.
    /// one = a soldier and one perk; five = five forks; mixed = a fork, a second ability and a perk for one, more for others, nothing for one, and a bonus perk; done = that, all chosen.
    public void DebugPromotions(string what, int seed = 4242)
    {
        Util.Reseed(seed); if (_run == null || _run.Squad.Count == 0) { _run = new Run(); _run.Start(); }
        _run.Mission = what == "five" ? 2 : 5; _run.PendingPerks.Clear(); _run.PendingSpecs.Clear(); _run.BoonOffer.Clear();
        var squad = _run.Squad; while (squad.Count < 6) { var r = Mission.MakeRecruit(_run.TakenCallsigns()); squad.Add(r); }
        void Up(Unit u, int rank) { Xp.Bank(u, rank); _run.PromoteEligible(u); }
        void Has(Unit u, int rank) { Up(u, rank); foreach (var o in _run.PendingSpecs.Where(o => o.Unit == u).ToList()) _run.Take(o, o.IsVerb ? o.VA : UpIds.Of(o.A)); foreach (var o in _run.PendingPerks.Where(o => o.Unit == u).ToList()) _run.Take(o, o.A); }
        foreach (var u in squad) Has(u, 1);
        if (what == "one") { Has(squad[0], 3); foreach (var u in squad.Skip(1)) Has(u, 2); Up(squad[0], 4); }
        else if (what == "five") foreach (var u in squad.Take(5)) Up(u, 2);
        else
        {
            Up(squad[0], 4); Has(squad[1], 2); Up(squad[1], 4); Has(squad[2], 4); Up(squad[2], 7); Up(squad[3], 2); Has(squad[4], 6); squad[4].Perks.Add(PerkDef.All.First(p => !squad[4].Perks.Contains(p))); squad[4].Perks.Add(PerkDef.All.First(p => !squad[4].Perks.Contains(p)));
            _run.TryQueueBonusPerk("ELITE"); _run.Doctrines.Clear(); _run.Doctrines.AddRange(new[] { UpId.Volley, UpId.Fervor });
        }
        _run.Report.Clear(); _reportOpen = false; _shopDone = true; Phase = Phase.Barracks; _promo = null;
        if (what == "done" && Promo is { } p) for (int i = 0; p.Open > 0 && i < 30; i++) { p.Pick(i % 2); if (p.NextOpen() is { } n) p.Show(n); }
    }

    /// SIGHTLINE_PROMOTEST: everything can be chosen and changed, is given once and only by TAKE ALL, and no way of clicking deals another card.
    public static string PromotionsSelfTest()
    {
        var fails = new List<string>(); void Must(bool ok, string what) { if (!ok) fails.Add(what); }
        var feed0 = Inp.Feed; var pin0 = Hud.MousePin; double clock = 100; Game g = null; string save = SaveGame.SavePathPublic, meta = SaveGame.MetaPathPublic; var (ss, sm) = (SaveGame.StashForSelfTest(save), SaveGame.StashForSelfTest(meta));
        void Frame(KeyboardKey? key = null, Vector2? at = null, bool click = false, double after = 1.0 / 60)
        {
            var f = new Inp.Frame { Dt = 1f / 60f, Time = clock += after, Mouse = at ?? new Vector2(5, 5) };
            if (key is { } k) { f.Pressed.Add(k); f.Keys.Enqueue((int)k); }
            if (click) { f.Clicked.Add(MouseButton.Left); f.Held.Add(MouseButton.Left); }
            Inp.Feed = f; Hud.MousePin = f.Mouse; g.Update(f.Dt); Raylib.BeginDrawing(); Hud.Draw(g); Raylib.EndDrawing();
        }
        static Vector2 Mid(Rectangle r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);
        void Tap(Rectangle r, double after = 0.5) => Frame(at: Mid(r), click: true, after: after);
        void Open(string what, int seed = 4242) { g = new Game { NoPersist = true }; g.StartMission(1); g.BriefLines = null; g.CalloutText = null; g._anims.Clear(); g.DebugPromotions(what, seed); Frame(); }
        static string Kit(Unit u) => $"{u.Name} {string.Join("+", u.Ups)} {u.Hp}/{u.MaxHp} {u.Mobility} {u.Aim}";
        static string Squad(Run r) => string.Join(" ; ", r.Squad.Select(Kit)) + " | " + string.Join(" ; ", r.PendingPerks.Select(o => $"{o.Unit.Name} {o.A} {o.B} {(o.HasC ? o.C : null)}")) + " | " + string.Join(" ; ", r.PendingSpecs.Select(o => $"{o.Unit.Name} {o.A} {o.B} {o.VA} {o.VB}"));
        static string Hands(Promotions p) => string.Join(" ; ", p.All.OrderBy(c => c.Key).Select(c => $"{c.Key}@{c.Who}:{string.Join("/", c.Cards)}={c.Taken}"));
        try
        {
            // (A) the whole visit with the mouse: every soldier, tab and card can be reached, nothing is given before the button, and then all of it once
            Open("mixed"); var p = g.Promo; int all = p.All.Count; string before = Squad(g._run); Util.Reseed(77); int die = Util.Rng.Next(); Util.Reseed(77);
            Must(all >= 9 && p.AnyBonus && p.All.Count(c => c.Who == 0) >= 3, $"A:the stage has {all} choices");
            var told = new HashSet<string>(); int clicks = 0;
            for (int i = 0; i < 6; i++)
            {
                Tap(Hud.PromoChips.Find(q => q.who == i).r); Must(p.Who == i, $"A:a click on soldier {i} shows {p.Who}");
                for (int t = 0; t < Hud.PromoTabs.Count; t++) { Tap(Hud.PromoTabs[t].r); told.Add(p.Now.Key); Must(Hud.PromoCards.Count == p.Now.Cards.Length, "A:a choice without its cards"); }
                if (p.Of(i).Any() != Hud.PromoTabs.Count > 0) fails.Add("A:a soldier with a choice and no tab, or the other way round");
            }
            Must(told.Count == all, $"A:{told.Count} of {all} choices can be reached");
            // the rest at one press: what is picked stays, everything else has a card, nothing is given yet, each can be changed; and with little left it is not offered
            {
                var (g0, p0) = (g, p); Open("mixed"); p = g.Promo; string bare = Squad(g._run); Frame(KeyboardKey.Two, after: 1); var own = p.All.Find(c => c.Taken != UpId.None); for (int i = 0; i < 60; i++) Frame();
                Must(own != null && Hud.PromoRestBtn.Width > 0, "A:nothing picked, or the rest is not offered"); Tap(Hud.PromoRestBtn, 1);
                Must(p.Open == 0 && p.All.Find(c => c.Key == own.Key).Taken == own.Taken && Squad(g._run) == bare, $"A:the rest: {p.Open} open, {own.Taken} became {p.All.Find(c => c.Key == own.Key)?.Taken}");
                Frame(); Must(Hud.PromoRestBtn.Width == 0, "A:the rest is offered with nothing open"); var now = p.Now; Frame(now.Taken == now.Cards[0] ? KeyboardKey.Two : KeyboardKey.One, after: 1); Must(p.All.Find(c => c.Key == now.Key).Taken != now.Taken, "A:what was suggested cannot be changed");
                Open("one"); Must(g.Promo.Open < 3 && Hud.PromoRestBtn.Width == 0 || g.Promo.Open >= 3, "A:offered for one or two"); (g, p) = (g0, p0); Frame(); Util.Reseed(77);
            }
            // the soldier of the last chip is gone when the next visit starts, and the click comes before its first picture
            {
                var (g0, p0) = (g, p); Open("mixed"); var gone = Hud.PromoChips[^1].r; g._run.Squad.RemoveAt(g._run.Squad.Count - 1); Tap(gone); Must(g.Promo.Who < g._run.Squad.Count, "A:a click on a soldier who is gone");
                (g, p) = (g0, p0); Frame(); Util.Reseed(77);
            }
            Tap(Hud.PromoChips.Find(q => q.who == 0).r);
            while (p.Open > 0 && clicks < 40) { int was = p.Open; Tap(Hud.PromoCards[clicks % Hud.PromoCards.Count]); clicks++; Must(p.Open <= was, "A:a pick opened another"); for (int f = 0; f < 45; f++) Frame(); }
            Must(p.Open == 0 && clicks == all, $"A:{clicks} clicks for {all} choices"); Must(Squad(g._run) == before, "A:something was given before TAKE ALL");
            var want = p.All.ToDictionary(c => c.Key, c => (c.Who, c.Taken)); var kits = g._run.Squad.Select(u => u.Ups.Count).ToList(); int guard = p.All.Count(c => c.Taken == UpId.Sentinel && g._run.Squad[c.Who].Perks.Contains(Perk.Guardian));
            // changed twice and back: the last word counts
            var first = p.All[0]; p.Show(first); Frame(); int slot = Array.IndexOf(first.Cards, first.Taken), other = (slot + 1) % first.Cards.Length; string hands = Hands(p);
            Tap(Hud.PromoCards[other]); Must(p.Now.Taken == p.Now.Cards[other], "A:a choice cannot be changed"); Tap(Hud.PromoCards[slot]); Must(Hands(p) == hands, "A:there and back is not where it was");
            Tap(Hud.PromoGoBtn); Must(g._run.PendingPerks.Count + g._run.PendingSpecs.Count == 0 && g.Promo == null, "A:TAKE ALL leaves offers behind");
            foreach (var (key, (who, id)) in want) Must(g._run.Squad[who].Ups.Count(u => u == id) == 1, $"A:{g._run.Squad[who].Name} has {id} {g._run.Squad[who].Ups.Count(u => u == id)} times");
            for (int i = 0; i < 6; i++) Must(g._run.Squad[i].Ups.Count == kits[i] + want.Values.Count(v => v.Who == i) - (i == 0 ? guard : 0) || guard > 0, $"A:{g._run.Squad[i].Name} was given {g._run.Squad[i].Ups.Count - kits[i]} for {want.Values.Count(v => v.Who == i)} choices");
            Must(g._run.Report.Count(l => l.Contains(" gains ") || l.Contains("specializes") || l.Contains(" learned ")) == all, "A:the report does not name each choice once");
            Must(Util.Rng.Next() == die, "A:the screen moved the dice");

            // (B) no way of clicking deals another card: the hands are a matter of the answers alone, and a card taken elsewhere is the only one dealt again
            int redealt = 0, given = 0;
            for (int seed = 1; seed <= 25; seed++)
            {
                g = new Game { NoPersist = true }; g._run = new Run(); g._run.Start(); g.DebugPromotions("mixed", seed); p = g.Promo; var r = new Random(seed); var seen = new Dictionary<string, string>(); string bare = Hands(p); var dealt = p.All.ToDictionary(c => c.Key, c => c.Cards);
                Util.Reseed(500 + seed); die = Util.Rng.Next(); Util.Reseed(500 + seed);
                for (int i = 0; i < 120; i++)
                {
                    p.Show(p.All[r.Next(p.All.Count)]); if (p.Now.Bonus && r.Next(2) == 0) { if (p.CanHave.Count > 0 && p.Give(p.CanHave[r.Next(p.CanHave.Count)])) given++; } else p.Pick(r.Next(p.Now.Cards.Length));
                    string key = string.Join(" ", p.All.OrderBy(c => c.Key).Select(c => $"{c.Key}{c.Who}{c.Taken}")), now = string.Join(" ", p.All.OrderBy(c => c.Key).Select(c => string.Join("/", c.Cards)));
                    if (seen.TryGetValue(key, out var then) && then != now) { fails.Add($"B:{seed}: the same answers, other cards: {then} > {now}"); break; }
                    seen[key] = now;
                    if (p.All.Any(c => c.Cards.Distinct().Count() < c.Cards.Length)) { fails.Add($"B:{seed}: a hand with the same card twice"); break; }
                    foreach (var w in p.All.GroupBy(c => c.Who)) if (w.Where(c => c.Taken != UpId.None).GroupBy(c => c.Taken).Any(q => q.Count() > 1)) fails.Add($"B:{seed}: one soldier learns the same twice");
                    foreach (var c in p.All.Where(c => !c.Bonus && dealt.ContainsKey(c.Key)))
                    {
                        var gone = dealt[c.Key].Except(c.Cards).ToList(); redealt += gone.Count; var u = g._run.Squad[c.Who];
                        if (gone.Any(id => !p.All.Any(o => o.Who == c.Who && o.Key != c.Key && (o.Taken == id || o.Taken == UpId.Sentinel && id == UpId.Guardian)))) fails.Add($"B:{seed}: {c.Key} lost {string.Join(",", gone)} and nobody took it");
                    }
                }
                Must(Util.Rng.Next() == die, $"B:{seed}: the dice moved");
            }
            Must(redealt > 0 && given > 0, $"B:vacuous, {redealt} cards dealt again, {given} bonus perks moved");

            // (C) taken together is what was taken one by one
            for (int seed = 1; seed <= 25; seed++)
            {
                Run New() { var q = new Game { NoPersist = true }; q._run = new Run(); q._run.Start(); q.DebugPromotions("mixed", seed); return (g = q)._run; }
                var one = New(); var bonus = one.PendingPerks.Where(o => o.Bonus).ToList(); one.PendingPerks.RemoveAll(o => o.Bonus); one.PendingPerks.AddRange(bonus); int k = 0;
                while (one.PendingPerks.Count + one.PendingSpecs.Count > 0) { if (one.PendingPerks.Count > 0 && !one.ForkFirst) { if (one.PendingPerks[0].Bonus) k = 0; g.ChoosePerk(k++ % 2); } else g.ChooseSpec(k++ % 2); }
                var two = New(); p = g.Promo;
                k = 0; foreach (var key in p.All.OrderBy(c => c.Bonus).ThenBy(c => c.Perk != null).ThenBy(c => c.Spec != null ? two.PendingSpecs.FindIndex(o => two.Squad.IndexOf(o.Unit) == c.Who && o.IsVerb == c.Spec.IsVerb) : int.Parse(c.Key[1..])).Select(c => c.Key).ToList()) { p.Show(p.All.Find(c => c.Key == key)); if (p.Now.Bonus) k = 0; p.Pick(k++ % 2); }
                if (p.Open > 0) continue;       // a perk given back for a fork: the order differs
                p.TakeAll(); Must(Squad(one) == Squad(two), $"C:{seed}: one by one {Squad(one)} , together {Squad(two)}"); Must(one.Report.SequenceEqual(two.Report), $"C:{seed}: another report");
            }

            // (D) the fork that gives a perk back: the pick for it comes and goes with the fork
            {
                g = new Game { NoPersist = true }; g._run = new Run { Mission = 5 }; g._run.Squad.Clear(); var u = new Unit { Name = "S", Cls = "SHARPSHOOTER", Rank = 2, Hp = 8, MaxHp = 8, Aim = 60, Mobility = 6, Weapon = Sightline.Mission.NewRunSquad()[0].Weapon }; u.Perks.Add(Perk.Guardian); g._run.Squad.Add(u);
                g._run.PendingSpecs.Add(new SpecOffer { Unit = u, A = Spec.Sentinel, B = Spec.Headhunter }); g.Phase = Phase.Barracks; g._shopDone = true; g._reportOpen = false; p = g.Promo;
                Must(p.All.Count == 1, "D:stage"); p.Pick(0); Must(p.All.Count == 2 && p.Open == 1, "D:SENTINEL does not give the pick back"); string hand = Hands(p); p.Pick(1); Must(p.All.Count == 1 && p.Open == 0, "D:the pick stays though the fork is another"); p.Pick(0); Must(Hands(p) == hand, "D:another hand the second time");
                p.Show(p.NextOpen()); var id = p.Now.Cards[1]; p.Pick(1); p.TakeAll(); Must(u.Spec == Spec.Sentinel && !u.Perks.Contains(Perk.Guardian) && u.Ups.Contains(id) && u.Ups.Count == 2 && g._run.PendingPerks.Count == 0, $"D:ends as {Kit(u)}");
            }

            // (E) keys, double clicks, the manual and the pause menu
            Open("mixed"); p = g.Promo; all = p.Open; var k0 = p.Now.Key; clock += 1;
            Frame(KeyboardKey.Two); Must(p.All.Find(c => c.Key == k0).Taken == p.All.Find(c => c.Key == k0).Cards[1], "E:[2] does not choose"); Must(p.Now.Key == k0, "E:the next choice is there before the pick was seen");
            for (int f = 0; f < 24; f++) Frame(); Must(p.Now.Key != k0, "E:the next open choice does not come up"); Frame(KeyboardKey.One, after: 0.02); Must(p.Open == all - 1, "E:a card that has just come up takes a key");
            Tap(Hud.PromoCards[0]); Tap(Hud.PromoCards[0], 0.1); for (int f = 0; f < 60; f++) Frame(); Must(p.Open == all - 2, $"E:a double click answers {all - 1 - p.Open}");
            string mine = Hands(p); Frame(KeyboardKey.K); Must(g.Phase == Phase.Codex, "E:[K] does not open the manual"); Frame(); Frame(KeyboardKey.K); Must(g.Phase == Phase.Barracks && g.Promo == p && Hands(p) == mine, "E:the manual costs the picks");
            Frame(KeyboardKey.Escape); Must(g.Paused, "E:Escape does not open the menu"); Frame(KeyboardKey.One); Must(Hands(p) == mine, "E:a key chooses under the menu"); Frame(KeyboardKey.Escape); Must(!g.Paused && Hands(g.Promo) == mine, "E:the menu costs the picks");
            var now0 = p.Now.Key; Frame(KeyboardKey.Tab); Must(p.Now.Key != now0, "E:[Tab] stays"); Frame(KeyboardKey.Left); Must(p.Now.Key == now0, "E:[Left] does not go back");
            Tap(Hud.PromoTagBtn); Must(g.EditingTag && g.TagTarget == g._run.Squad[p.Who], "E:EDIT TAG edits nobody"); Frame(KeyboardKey.A); g.TagBuffer = "ACE"; Frame(KeyboardKey.Enter); Frame(); Must(g._run.Squad[p.Who].CustomTag == "ACE" && g.Promo == p && Hands(p) == mine && p.Soldier.CustomTag == "ACE", "E:a tag costs the picks or is not shown");
            clock += 1; var asked = p.Now.Key; Must(p.Now.Taken == UpId.None, "E:no open choice"); Frame(KeyboardKey.Enter); Must(p.Now.Key == asked && p.Open > 0 && g._run.PendingPerks.Count > 0, "E:[Enter] walks past somebody who has to choose");
            for (int i = 0; i < 30 && p.Open > 0; i++) { p.Pick(0); if (p.NextOpen() is { } n) p.Show(n); } clock += 1; Frame(); Frame(KeyboardKey.Enter); Must(g.Promo == null && g._run.PendingPerks.Count == 0, "E:[Enter] does not take all");
            g._run.BoonOffer.Clear(); int map = g._run.MapPos; Hud.NodeBtns.Clear(); foreach (var n in g._run.NextNodes()) Hud.NodeBtns.Add((n.Id, new Rectangle(0, 0, 1280, 800))); Inp.Feed = new Inp.Frame { Dt = 1f / 60f, Time = clock += 0.1, Mouse = new(640, 700) }; Inp.Feed.Clicked.Add(MouseButton.Left); g.Update(1f / 60f); Must(g.Phase == Phase.Barracks && g._run.MapPos == map, "E:a double click on TAKE ALL starts a mission");

            // (F) the bonus perk: who gets it is asked, a full soldier is not among them, and two of them can change places
            Open("mixed"); p = g.Promo; p.Show(p.All.Find(c => c.Bonus)); Frame(); int had = p.Now.Who, to = p.CanHave.First(i => i != had); Must(!p.CanHave.Contains(4) && p.NoRoom?.Contains(g._run.Squad[4].Name) == true, "F:a soldier with four perks can have a fifth");
            string rolled = string.Join("/", p.Now.Cards); Tap(Hud.PromoWhoBtns.Find(q => q.who == to).r); Must(p.Now.Who == to && p.Who == to && p.Now.Bonus, "F:the bonus perk does not move"); Tap(Hud.PromoWhoBtns.Find(q => q.who == had).r); Must(p.Now.Who == had && string.Join("/", p.Now.Cards) == rolled, "F:back with the first it is another hand");
            p.Pick(0); var ownPerk = p.All.Find(c => !c.Bonus && c.Perk != null && p.All.Any(b => b.Bonus && b.Taken != UpId.None && b.Who == c.Who)); if (ownPerk != null) { p.Show(ownPerk); Must(p.BonusAfter == p.All.Find(c => c.Bonus && c.Who == ownPerk.Who && c.Taken != UpId.None).Taken, "F:nothing says that the bonus perk is not counted yet"); } else Must(false, "F:no soldier with a perk and the bonus");

            // (G) a quit in the middle: the visit starts again, with the same cards and nothing given
            {
                g = new Game(); g.StartMission(4); g.BriefLines = null; foreach (var u in g._run.Squad) u.Xp = 40 + 30 * g._run.Squad.IndexOf(u); g._run.CurrentCard.Reward = RewardKind.BonusPerk; foreach (var e in g.Enemies) { e.Hp = 0; e.Alive = false; }
                g.EnterBarracks(); string arrived = Squad(g._run); g._reportOpen = false; g._shopDone = true; p = g.Promo; Must(p.All.Count >= 5, $"G:stage, {p.All.Count}"); string cards = Hands(p); p.Pick(1); p.Show(p.NextOpen()); p.Pick(0);
                var c = new Game(); Must(c.ContinueRun() && c.Phase == Phase.Barracks && Squad(c._run) == arrived, "G:CONTINUE is another visit"); c._reportOpen = false; c._shopDone = true; Must(Hands(c.Promo) == cards, "G:other cards after CONTINUE");
                p = c.Promo; for (int i = 0; i < 30 && p.Open > 0; i++) { p.Pick(0); if (p.NextOpen() is { } n) p.Show(n); } c.TakePromotions(p); Must(c.Promo == null && c._run.PendingPerks.Count + c._run.PendingSpecs.Count == 0, "G:the resumed visit cannot be finished");
            }

            // (H) LAST STAND: the choices between two waves, and back into the fight
            g = new Game { NoPersist = true }; g.BeginEndless(); g.DebugEndlessOffer(); g._run.BoonOffer.Clear(); Frame(); p = g.Promo; Must(g.Phase == Phase.Barracks && p != null, "H:no promotions between the waves"); int wave = g.Wave;
            for (int i = 0; i < 30 && p?.Open > 0; i++) { Tap(Hud.PromoCards[0]); for (int f = 0; f < 45; f++) Frame(); } if (p != null) Tap(Hud.PromoGoBtn); for (int f = 0; f < 60; f++) Frame(); Must(g.Phase != Phase.Barracks && g.Wave == wave + 1, $"H:after the promotions {g.Phase}, wave {g.Wave}");

            // (I) the cards are as high as this visit needs, and no soldier or tab moves the frame
            Open("five"); Must(Hud.PromoCards[0].Height < Hud.PromoCardH - 8, $"I:five forks stand in cards of {Hud.PromoCards[0].Height}, the longest there is takes {Hud.PromoCardH}");
            foreach (string what in new[] { "five", "mixed" })
            {
                Open(what); p = g.Promo; for (int f = 0; f < 30; f++) Frame(); float at = Hud.PromoGoBtn.Y, tall = Hud.PromoCards[0].Height;
                foreach (var key in p.All.Select(c => c.Key).ToList()) { p.Show(p.All.Find(c => c.Key == key)); Frame(); Must(Hud.PromoGoBtn.Y == at && Hud.PromoCards[0].Height == tall, $"I:{what}: the frame moves at {key}"); foreach (var id in p.Now.Spec != null ? p.Now.Cards : Array.Empty<UpId>()) Must(Hud.SpecCardNeeds(Upgrades.Of(id), p.Soldier) <= tall, $"I:{id} does not fit"); }
            }
            int moved = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                Open("mixed", seed); p = g.Promo; p.Show(p.All.Find(c => c.Bonus)); for (int f = 0; f < 30; f++) Frame(); float at = Hud.PromoWhoBtns[0].r.Y;
                foreach (int who in p.CanHave.ToList()) { if (p.Give(who)) moved++; Frame(); Must(Hud.PromoWhoBtns[0].r.Y == at, $"I:seed {seed}: GIVE IT TO jumps {Hud.PromoWhoBtns[0].r.Y - at} px with {p.Soldier.Name}"); }
            }
            Must(moved > 20, $"I:vacuous, given {moved} times");
        }
        catch (Exception ex) { fails.Add("threw " + ex); }
        finally { Inp.Feed = feed0; Hud.MousePin = pin0; SaveGame.RestoreForSelfTest(ss); SaveGame.RestoreForSelfTest(sm); SaveGame.InvalidateExistsCachePublic(); Combat.EndMission(null); }
        return fails.Count == 0 ? "PROMOTEST: PASS" : "PROMOTEST: FAIL " + string.Join(" | ", fails.Distinct().Take(12));
    }
}
