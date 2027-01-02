using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_SPECIALISTTEST: what counts towards a line, the two steps where they are paid (the shot, the hit taken, the armor
    /// limit), the two doctrines that left the offers but not the saves, the words on the cards, and the shape of the late campaign.
    public static string SpecialistSelfTest()
    {
        var fails = new List<string>(); int legs = 0;
        void Must(bool ok, string what) { legs++; if (!ok) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool on0 = Specialist.On, curve0 = BoardCurve; int cut0 = Mission.EarlyCut; var hp0 = Mission.LateHp;
        var out0 = Upgrades.Out.ToArray(); int cap0 = Combat.ArmorCap;
        try
        {
            Upgrades.ClearOff(); Util.Reseed(77); BoardCurve = false;
            var g = new Game { NoPersist = true }; g.StartMission(3);
            var run = g._run; run.Doctrines.Clear(); foreach (var p in g.Players) p.Ups.Clear(); Combat.RefreshRunBoons(run.ActiveBoons);
            var u = g.Players.First(p => !p.IsVip); var foe = g.Enemies.First(); foe.Armor = 0;

            // ---- (A) what counts ----
            var kill = Upgrades.All.Where(r => r.Kind is UpKind.Talent or UpKind.Mod && !r.Retired && (r.Tags & Tag.Kill) != 0 && Upgrades.Works(r.Id)).Select(r => r.Id).ToArray();
            Must(kill.Length >= Specialist.Need[1], $"only {kill.Length} KILL talents and mods to test with");
            var other = g.Players.First(p => !p.IsVip && p != u);
            int need = Specialist.Need[0], more = Specialist.Need[1];
            Must(Specialist.Level(u) == 0, "a soldier with nothing is a specialist");
            u.Ups.AddRange(kill.Take(need - 1));
            Must(Specialist.Of(u, run.Doctrines) is (Tag.Kill, var n0) && n0 == need - 1 && Specialist.Level(u) == 0, $"{need - 1} KILL pieces: {Specialist.Of(u, run.Doctrines)}, level {Specialist.Level(u)}");
            var pocket = Upgrades.All.First(r => r.Kind == UpKind.Utility && r.Tags != Tag.None && Upgrades.Works(r.Id)).Id;
            other.Ups.Add(pocket); Must(Specialist.Of(other, run.Doctrines).Count == 0, "a pocket item counts"); other.Ups.Remove(pocket);

            // ---- (B) a doctrine counts for whoever has its line, and only for them ----
            var doc = Upgrades.All.First(r => r.Kind == UpKind.Doctrine && (r.Tags & Tag.Kill) != 0 && r.Id < UpId.IncRounds).Id;
            run.Doctrines.Add(doc); Combat.RefreshRunBoons(run.ActiveBoons);
            Must(Specialist.Level(u) == 1, "the KILL doctrine is not the fourth piece");
            Must(Specialist.Of(other, run.Doctrines).Count == 0, "a doctrine alone starts a line");
            Must(Specialist.Standing(run, u) == $"KILL SPECIALIST {need}/{more}", $"standing says '{Specialist.Standing(run, u)}'");

            // ---- (B2) doctrines are at most half of a line, the rest is the soldier's own (red with SIGHTLINE_LINEHALF=0) ----
            var docs = Upgrades.All.Where(r => r.Kind == UpKind.Doctrine && (r.Tags & Tag.Kill) != 0 && !Upgrades.Out.Contains(r.Id) && Upgrades.Works(r.Id)).Select(r => r.Id).ToArray();
            Must(docs.Length >= 4, $"only {docs.Length} KILL doctrines to test with");
            var had = other.Ups.ToList(); other.Ups.Clear(); other.Ups.Add(kill[0]);
            string Where() => $"{Specialist.Of(other, run.Doctrines)} level {Specialist.Level(other)}";
            void Doc(int n) { run.Doctrines.Clear(); run.Doctrines.AddRange(docs.Take(n)); Combat.RefreshRunBoons(run.ActiveBoons); }
            Doc(4); Must(Specialist.Of(other, run.Doctrines).Count == 2 && Specialist.Level(other) == 0, $"one KILL perk under four KILL doctrines: {Where()}");
            Must(Specialist.Card(run, kill[1], other) == $"KILL {need}/{need}: SPECIALIST (+1 doctrine)", $"the second own piece says '{Specialist.Card(run, kill[1], other)}'");
            other.Ups.Add(kill[1]); Must(Specialist.Of(other, run.Doctrines).Count == 4 && Specialist.Level(other) == 1, $"two own under four doctrines: {Where()}");
            other.Ups.Add(kill[2]); Must(Specialist.Level(other) == 1, $"three own under four doctrines are a MASTER already: {Where()}");      // red with SIGHTLINE_SPECIALIST=4,6:2:1
            other.Ups.Add(kill[3]); Must(Specialist.Level(other) == 2, $"four own under four doctrines: {Where()}"); other.Ups.Remove(kill[3]);
            Doc(1); Must(Specialist.Of(other, run.Doctrines).Count == 4, $"three own and one doctrine: {Where()}");
            var worn = u.Ups.ToList(); u.Ups.Clear(); other.Ups.Clear(); other.Ups.Add(kill[0]);
            Must(Specialist.DoctrineCard(run, docs[^1])?.StartsWith(Specialist.NoStep) == true, $"a doctrine too many says '{Specialist.DoctrineCard(run, docs[^1])}'");
            Must(Specialist.Helps(run, docs[^1])?.StartsWith("STILL HELPS THE WHOLE SQUAD") == true, $"a doctrine that is no step and helps everybody says '{Specialist.Helps(run, docs[^1])}'");
            {
                var rank = run.Squad.Select(s => (s, s.Rank, Gear: s.UtilGear.ToArray())).ToList(); var ups = run.Squad.Select(s => s.Ups.ToList()).ToList(); var docsWere = run.Doctrines.ToList(); run.Doctrines.Clear();
                foreach (var s in run.Squad) { s.Ups.Clear(); s.Rank = 0; s.UtilGear[0] = s.UtilGear[1] = UpId.None; }
                string none = Specialist.Helps(run, UpId.FieldStores), brace = Specialist.Helps(run, UpId.ShockDoctrine); u.Rank = 2; string one = Specialist.Helps(run, UpId.FieldStores);
                Must(none?.StartsWith("NOBODY CARRIES") == true && brace == "NOBODY HAS BRACE YET" && one == $"STILL HELPS {u.Name}", $"whom it helps: '{none}', '{brace}', with a smoke in {u.Name}'s pocket '{one}'");
                for (int i = 0; i < rank.Count; i++) { rank[i].s.Rank = rank[i].Rank; rank[i].Gear.CopyTo(rank[i].s.UtilGear, 0); rank[i].s.Ups.Clear(); rank[i].s.Ups.AddRange(ups[i]); } run.Doctrines.AddRange(docsWere);
            }
            Must(Specialist.Rule.Contains("at most half"), "the manual does not say how much a doctrine counts");
            u.Ups.AddRange(worn); other.Ups.Clear(); other.Ups.AddRange(had); run.Doctrines.Clear(); run.Doctrines.Add(doc); Combat.RefreshRunBoons(run.ActiveBoons);

            // ---- (B3) no line owns the doctrines, and three are worth planning (red with SIGHTLINE_DOCLINES=0, and with HOLDLINES=0) ----
            int Has(Tag t, params UpKind[] of) => Upgrades.All.Count(r => of.Contains(r.Kind) && !r.Retired && !Upgrades.Out.Contains(r.Id) && (r.Tags & t) != 0);
            int kd = Has(Tag.Kill, UpKind.Doctrine), wd = Has(Tag.Watch, UpKind.Doctrine), ad = Has(Tag.Armor, UpKind.Doctrine);
            Must(kd <= 4 && wd >= 5 && ad >= 2, $"doctrines: KILL {kd}, WATCH {wd}, ARMOR {ad}");
            string Kit(Tag line, UpId[] own, params UpId[] squad)
            {
                var kit = other.Ups.ToList(); other.Ups.Clear(); other.Ups.AddRange(own); run.Doctrines.Clear(); run.Doctrines.AddRange(squad); Combat.RefreshRunBoons(run.ActiveBoons);
                var got = Specialist.Of(other, run.Doctrines); int lv = Specialist.Level(other); other.Ups.Clear(); other.Ups.AddRange(kit);
                return got.Line == line && lv > 0 ? null : $"{string.Join("+", own)} under {string.Join("+", squad)} is {got}, level {lv}, not a {line} specialist";
            }
            foreach (var bad in new[]
            {
                Kit(Tag.Armor, new[] { UpId.Hardened, UpId.Tank }, UpId.Scavenger, UpId.Pyromaniacs),       // what heals and what protects
                Kit(Tag.Watch, new[] { UpId.Reflexes, UpId.Guardian }, UpId.Venom, UpId.Fervor),            // what bleeds whoever moves
                Kit(Tag.Watch, new[] { UpId.AreaDenial, UpId.LeadStorm, UpId.Bipod, UpId.Reflexes }),       // three of four act on the squad's own turn
            }) Must(bad == null, bad);
            bool dl = Upgrades.DocLines, hl = Upgrades.HoldLines; var now = Upgrades.All.Select(r => r.Tags).ToArray();
            Upgrades.SetLines(false, false); Must(Tags.Of(UpId.Scavenger) == (Tag.Kill | Tag.Heal) && Tags.Of(UpId.AreaDenial) == Tag.Pin && Has(Tag.Kill, UpKind.Doctrine) == 6, "the old table does not come back");
            Upgrades.SetLines(dl, hl); Must(Upgrades.All.Select(r => r.Tags).SequenceEqual(now), "the table does not come back");
            run.Doctrines.Clear(); run.Doctrines.Add(doc); Combat.RefreshRunBoons(run.ActiveBoons);

            // ---- (C) what it pays ----
            int Dmg() { var o = Combat.ComputeOdds(g.Grid, u, foe); return o.DmgMax; }
            Specialist.On = false; int plain = Dmg(), plainTaken = Combat.HardenedReduce(u, 9, false); Specialist.On = true;
            Must(Dmg() == plain + Specialist.Damage, $"specialist damage {plain} -> {Dmg()}");
            Must(Combat.HardenedReduce(u, 9, false) == plainTaken - Specialist.Armor, $"specialist takes {plainTaken} -> {Combat.HardenedReduce(u, 9, false)}");
            u.Ups.AddRange(kill.Skip(need - 1).Take(more - need));
            Specialist.On = false; plain = Dmg(); Specialist.On = true;
            Must(Specialist.Level(u) == 2 && Dmg() == plain + Specialist.MasterDamage, $"master: level {Specialist.Level(u)}, damage {plain} -> {Dmg()}");
            Must(Specialist.Level(foe) == 0, "a hostile is a specialist");
            u.Armor = 5; Must(Combat.HardenedReduce(u, 9, false) == 9 - Combat.ArmorCap, $"armor beyond the limit: 9 -> {Combat.HardenedReduce(u, 9, false)}"); u.Armor = 0;

            // ---- (D) the cards ----
            u.Ups.Clear(); run.Doctrines.Clear(); u.Ups.AddRange(kill.Take(need - 1)); var next = kill[need - 1];
            string card = Specialist.Card(run, next, u);
            Must(card == $"KILL {need}/{need}: SPECIALIST", $"the fourth card says '{card}'");
            Must(u.Ups.Count == need - 1, "reading a card changed the soldier");
            Must(Specialist.Card(run, kill[0], u) == null, "a piece already worn has a line");
            Must(Specialist.DoctrineCard(run, doc)?.StartsWith($"{u.Name} KILL {need}/{need}: SPECIALIST") == true, $"the doctrine card says '{Specialist.DoctrineCard(run, doc)}'");
            var before = Specialist.Levels(run); u.Ups.Add(next);
            Must(Specialist.News(run, before).Count() == 1, "becoming a specialist is not reported");
            {
                var wore = u.Ups.ToList(); u.Ups.Clear(); var plates = Upgrades.All.Where(r => r.Kind is UpKind.Talent or UpKind.Mod && !r.Retired && r.Tags == Tag.Armor && Upgrades.Works(r.Id)).Take(need).Select(r => r.Id).ToList();
                before = Specialist.Levels(run); u.Ups.AddRange(plates); string told = Specialist.News(run, before).FirstOrDefault();
                Must(told?.Contains(" is now an ARMOR") == true, $"{plates.Count} pieces of ARMOR, and the report says '{told}'"); u.Ups.Clear(); u.Ups.AddRange(wore);
            }

            // ---- (D2) only the best line pays, and the card says so before the pick (red with the card that went by the line alone) ----
            Combat.RefreshRunBoons(run.ActiveBoons);
            UpId[] Pieces(Tag t) => Upgrades.All.Where(r => r.Kind is UpKind.Talent or UpKind.Mod && !r.Retired && (r.Tags & t) != 0 && (r.Tags & Tag.Kill) == 0 && Upgrades.Works(r.Id)).Select(r => r.Id).ToArray();
            var side = Enumerable.Range(0, Tags.Count).Select(i => (Tag)(1 << i)).First(t => Pieces(t).Length >= need && Upgrades.All.Any(r => r.Kind == UpKind.Doctrine && r.Tags == t && Upgrades.Works(r.Id)));
            var mark = Pieces(side); u.Ups.AddRange(mark.Take(need - 1));
            var (lv, dmg) = (Specialist.Level(u), Dmg()); card = Specialist.Card(run, mark[need - 1], u);
            Must(card == $"{Specialist.Name(side)} {need}/{more}, KILL leads" && !Specialist.Rises(card), $"the fourth of a second line says '{card}'");
            var sideDoc = Upgrades.All.First(r => r.Kind == UpKind.Doctrine && r.Tags == side && Upgrades.Works(r.Id)).Id; string dcard = Specialist.DoctrineCard(run, sideDoc);
            Must(dcard == $"{u.Name} {Specialist.Name(side)} {need}/{more}, KILL leads" && !Specialist.Rises(dcard), $"the doctrine of a second line says '{dcard}'");
            before = Specialist.Levels(run); u.Ups.Add(mark[need - 1]);
            Must(Specialist.Level(u) == lv && Dmg() == dmg && !Specialist.News(run, before).Any(), "a second line pays: the card is the one that lies");
            u.Ups.Clear(); u.Ups.AddRange(kill.Take(more - 1)); card = Specialist.Card(run, kill[more - 1], u); Must(card == $"KILL {more}/{more}: MASTER" && Specialist.Rises(card), $"the last piece says '{card}'");
            u.Ups.Add(kill[more - 1]);
            foreach (var id in mark.Concat(kill.Skip(more)))
                if (Specialist.Card(run, id, u) is var c && (Specialist.Rises(c) || c?.EndsWith(Specialist.Full) != true)) Must(false, $"a MASTER is offered '{c}'"); else if (c != Specialist.Standing(run, u) + ": COUNT IS FULL") Must(false, $"a {Specialist.Standing(run, u)} reads '{c}'");
            foreach (var r in Upgrades.All)         // every card there is: green if and only if the level rises
                for (int k = 0; k <= more; k++)
                {
                    u.Ups.Clear(); u.Ups.AddRange(kill.Take(k)); if (u.Ups.Contains(r.Id) || r.Kind == UpKind.Doctrine || Specialist.Card(run, r.Id, u) is not { } said) continue;
                    int was = Specialist.Level(u); u.Ups.Add(r.Id); bool rose = Specialist.Level(u) > was;
                    Must(rose == Specialist.Rises(said), $"{r.Name} with {k} KILL pieces says '{said}', the level {(rose ? "rises" : "stays")}");
                    float ui = Cfg.UiScale; try { Cfg.UiScale = 1.2f; Must(Cfg.Measure(said, Hud.WorksFs, 1f).X <= 233, $"'{said}' is too wide for the card at 120%"); } finally { Cfg.UiScale = ui; }
                }
            Must(Specialist.Rule.Contains("Only the best line counts"), "nobody is told that a second line adds nothing");
            Must(Specialist.Short.Contains("SPECIALIST") && Specialist.Short.Contains("MASTER") && Specialist.Short.Length < 108, $"under every offer {Specialist.Short.Length} letters: '{Specialist.Short}'");

            // ---- (E) FORTIFIED and RAPID DEPLOY: never offered, still owned ----
            var r2 = new Run { AtBarracks = true }; r2.GenerateMap(10); bool seen = false;
            for (int i = 0; i < 120; i++) { r2.BoonOffer.Clear(); r2.GenerateBoonOffer(); seen |= r2.BoonOffer.Any(b => b is Boon.Fortified or Boon.RapidDeploy); seen |= Run.GenerateDraftBoonOffer().Any(b => b is Boon.Fortified or Boon.RapidDeploy); }
            Must(!seen, "FORTIFIED or RAPID DEPLOY was offered");
            r2.ActiveBoons.Add(Boon.Fortified); r2.ActiveBoons.Add(Boon.RapidDeploy); var back = SaveGame.Copy(r2);
            Must(back.HasBoon(Boon.Fortified) && back.HasBoon(Boon.RapidDeploy), "an old save lost its doctrine");
            u.Ups.Clear(); Combat.RefreshRunBoons(new List<Boon>()); int bare = Combat.HardenedReduce(u, 9, false); Combat.RefreshRunBoons(back.ActiveBoons);
            Must(Combat.HardenedReduce(u, 9, false) == bare - 1, "an owned FORTIFIED does nothing");

            // ---- (F) the campaign's shape: fewer in missions 3-6, tougher from 7, nowhere else ----
            (int N, float Hp) Force(int m)
            {
                int n = 0; float hp = 0;
                for (int s = 0; s < 6; s++) { Util.Reseed(900 + s); var x = new Game { NoPersist = true }; x.StartMission(m); n += x.Enemies.Count; hp += x.Enemies.Sum(e => e.MaxHp); }
                return (n, hp / n);
            }
            BoardCurve = true;
            var a5 = Force(5); var a9 = Force(9);
            Mission.EarlyCut = 0; Mission.LateHp = new int[4]; var b5 = Force(5); var b9 = Force(9); Mission.EarlyCut = cut0; Mission.LateHp = hp0;
            if (cut0 > 0) Must(a5.N < b5.N * 0.9f && a5.N > b5.N * 0.6f, $"mission 5 fields {a5.N}, was {b5.N}");
            Must(a9.Hp - b9.Hp > hp0[2] - 1.5f && a9.Hp - b9.Hp < hp0[2] + 1.5f, $"mission 9 HP {b9.Hp:0.0} -> {a9.Hp:0.0}, dial {hp0[2]}");
            int Adds(int act) { Util.Reseed(901); var x = new Game { NoPersist = true }; x.StartMission(1); x._run.Act = act; x.SetupMission(9); return Mission.LateToughness; }
            Must(Adds(1) - Adds(2) == 2, $"mission 9 adds {Adds(1)} HP in act 1 and {Adds(2)} in act 2");       // red with SIGHTLINE_ACT2LATE=0
            Force(9); Util.Reseed(5); new Game { NoPersist = true }.BeginSkirmish(Objective.Eliminate, 0); Must(Mission.LateToughness == 0 && Mission.CurveMission == 0, "the late curve reaches a skirmish");
        }
        catch (Exception ex) { fails.Add("exception: " + ex); }
        finally
        {
            Specialist.On = on0; BoardCurve = curve0; Mission.EarlyCut = cut0; Mission.LateHp = hp0; Upgrades.Out.Clear(); Upgrades.Out.UnionWith(out0); Combat.ArmorCap = cap0;
            Cfg.SetBoard(w0, h0, t0); Combat.RefreshRunBoons(new List<Boon>());
        }
        return fails.Count == 0 ? $"SPECIALISTTEST: PASS ({legs} checks)" : "SPECIALISTTEST: FAIL " + string.Join(" | ", fails.Take(8));
    }
}

/// For a self-test that measures something else on a board: the force as the pace seats it, without the campaign's shape on top.
public sealed class PlainForce : IDisposable
{
    readonly int _cut = Mission.EarlyCut; readonly int[] _hp = Mission.LateHp; readonly bool _on = Specialist.On; readonly int _cap = Combat.ArmorCap;
    public PlainForce(bool specialists = true) { Mission.EarlyCut = 0; Mission.LateHp = new int[4]; if (!specialists) { Specialist.On = false; Combat.ArmorCap = 99; } }
    public void Dispose() { Mission.EarlyCut = _cut; Mission.LateHp = _hp; Specialist.On = _on; Combat.ArmorCap = _cap; }
}
