using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// The PROMOTIONS screen: every perk, fork and second ability the squad has to choose, on one card. A click chooses, another click chooses something
/// else, and nothing is given before TAKE ALL. The picks live here and nowhere else: a quit starts the visit again from its save, as it always did.
/// Bots never come here, they pick one by one (ChoosePerk, ChooseSpec).
public sealed class Promotions
{
    readonly Run _run; readonly object[] _dealt;
    readonly Run.Picked _picks = new();
    /// Every choice, by soldier, a bonus perk after all the others: the way NEXT goes.
    public List<Run.Choice> All { get; private set; }
    /// The choice on the table, and the squad as it is when its turn comes. No choice: a soldier who has none.
    public Run.Choice Now { get; private set; }
    public Run Seen { get; private set; }
    public int Who { get; private set; }
    public Unit Soldier => Seen.Squad[Who];
    /// Who the bonus perk on the table can go to, and a word about the others.
    public List<int> CanHave { get; private set; } = new();
    public string NoRoom { get; private set; }

    public (float scale, int h) CardsH;      // Hud.Promotions: how high the cards of this visit are drawn

    public int Open => All.Count(c => c.Taken == UpId.None);
    public IEnumerable<Run.Choice> Of(int who) => All.Where(c => c.Who == who);
    public bool AnyBonus => Run.BonusPerkPick && All.Any(c => c.Bonus);

    /// The bonus perk this soldier has already been given, seen from one of their own perks: that one comes first, so its cards know nothing of the bonus.
    public UpId? BonusAfter => Now is { Perk: not null, Bonus: false } && All.Find(c => c.Bonus && c.Who == Who && c.Taken != UpId.None) is { } b ? b.Taken : null;

    /// `best`: the emergency squad, and every choice is made already.
    public readonly bool Relief; public string Says;
    public Promotions(Run run, Func<Unit, UpId[], UpId> best = null)
    {
        Relief = best != null;
        _run = run; _dealt = Dealt(run); Hud.ForgetPromotions();
        Reckon(null); foreach (var c in All.Where(c => c.Bonus).ToList()) Try(c); Reckon(null);
        while (best != null && NextOpen() is { } c) { Show(c); _picks.Card[c.Key] = best(Soldier, Now.Cards); Reckon(c.Key); }
        Show(NextOpen() ?? All.FirstOrDefault());
    }
    /// What the others would be dealt for a bonus perk: the frame has room for that from the start, or it moves when the perk goes to somebody else.
    public readonly HashSet<UpId> Elsewhere = new();
    void Try(Run.Choice c)
    {
        Reckon(c.Key); foreach (int who in CanHave.ToList()) { _picks.To[c.Key] = who; foreach (var id in _run.Copy().Promote(_picks).Find(o => o.Key == c.Key)?.Cards ?? Array.Empty<UpId>()) Elsewhere.Add(id); }
        _picks.To.Remove(c.Key);
    }
    static object[] Dealt(Run r) => r.PendingPerks.Concat<object>(r.PendingSpecs).ToArray();
    /// Still about these offers and these soldiers.
    public bool Holds(Run run) => run == _run && run.Squad.Count == Seen.Squad.Count && Dealt(run).SequenceEqual(_dealt);
    /// A tag was written while this was open.
    public void Reread() { if (_run.Squad.Zip(Seen.Squad).Any(p => p.First.CustomTag != p.Second.CustomTag)) { int who = Who; Reckon(Now?.Key); Who = who; } }

    void Reckon(string key)
    {
        All = _run.Copy().Promote(_picks).OrderBy(c => c.Bonus).ThenBy(c => c.Who).ToList();
        Seen = _run.Copy(); var at = Seen.Promote(_picks, key ?? "");
        Now = key == null ? null : All.Find(c => c.Key == key); if (Now != null) Who = Now.Who;
        CanHave.Clear(); NoRoom = null;
        if (Now is not { Bonus: true } || !Run.BonusPerkPick) return;
        // asked of the squad before anybody has picked: the room a soldier has is the same then and later
        var bare = _run.Copy(); var none = new Run.Picked(); foreach (var (k, v) in _picks.To) none.To[k] = v;
        var offer = bare.Promote(none).Find(c => c.Key == key).Perk;
        CanHave = bare.BonusPerkCandidates(offer).Select(u => bare.Squad.IndexOf(u)).ToList(); NoRoom = bare.NoRoomLine(offer);
    }

    public void Show(Run.Choice c) { if (c != null) Reckon(c.Key); }
    public void ShowSoldier(int who)
    {
        if (Of(who).FirstOrDefault(c => c.Taken == UpId.None) is { } open) Show(open);
        else if (Of(who).FirstOrDefault() is { } first) { if (Who != who || Now == null) Show(first); }
        else { Reckon(null); Who = who; }
    }
    /// The next choice nobody has made, from the one on the table on.
    public Run.Choice NextOpen()
    {
        int at = Now == null ? -1 : All.IndexOf(Now);
        return Enumerable.Range(1, All.Count).Select(i => All[(at + i) % All.Count]).FirstOrDefault(c => c.Taken == UpId.None && c != Now);
    }
    public void Step(int by) { if (All.Count > 0) Show(All[((Now == null ? 0 : All.IndexOf(Now) + by) + All.Count) % All.Count]); }
    public bool Pick(int slot)
    {
        if (Now == null || slot < 0 || slot >= Now.Cards.Length) return false;
        _picks.Card[Now.Key] = Now.Cards[slot]; Reckon(Now.Key); return true;
    }
    /// Every choice still open gets what a seasoned player would take. Nothing is given yet: each one is on its tab, to look at and to change.
    public void FillRest(Func<Unit, UpId[], UpId> best)
    {
        var first = Now is { Taken: UpId.None } ? Now : NextOpen();
        for (var c = first; c != null; c = NextOpen()) { Show(c); _picks.Card[Now.Key] = best(Soldier, Now.Cards); Reckon(Now.Key); }
        if (first != null) Show(All.Find(c => c.Key == first.Key));
    }
    /// From three on it is offered: one or two are read faster than they are checked.
    public bool OffersRest => !Relief && Open >= 3;
    public bool Give(int who)
    {
        if (Now is not { Bonus: true } || who == Now.Who || !CanHave.Contains(who)) return false;
        _picks.To[Now.Key] = who; Reckon(Now.Key); return true;
    }
    /// Into the run, once. What was given.
    public List<Run.Choice> TakeAll() => Open > 0 ? new() : _run.Promote(_picks);
}

public partial class Game
{
    Promotions _promo;
    /// What there is to choose, once the report and the shop are done; null: nothing.
    public Promotions Promo
    {
        get
        {
            if (Relieving) { _promo.Reread(); return _promo; }
            if (Phase != Phase.Barracks || _reportOpen || !_shopDone || _run == null) return null;      // the manual was opened, say: the picks wait
            if (_run.PendingPerks.Count + _run.PendingSpecs.Count == 0) return _promo = null;
            if (_promo?.Holds(_run) == true) _promo.Reread();
            else (_promo, _promoSince, _promoGoOn) = (new Promotions(_run), Inp.GetTime(), 0);
            return _promo;
        }
    }
    double _promoSince, _promoGoOn;
    /// A card that has just come up takes no click, or the second half of a double click would answer it.
    const double PromoSettles = 0.3;
    /// How long a pick is seen before the next open choice comes up by itself.
    const double PromoBeat = 0.35;

    void HandlePromotions()
    {
        if (Promo is not { } p) return;
        double now = Inp.GetTime(); bool deaf = now < _promoSince + PromoSettles, click = Inp.IsMouseButtonPressed(MouseButton.Left); var m = Inp.GetMousePosition();
        bool On(Rectangle r) => click && Raylib.CheckCollisionPointRec(m, r);
        void Turn(Action to) { _promoGoOn = 0; to(); Audio.Play("select"); }

        if (Inp.IsKeyPressed(KeyboardKey.Tab) || Inp.IsKeyPressed(KeyboardKey.Right)) { Turn(() => p.Step(1)); return; }
        if (Inp.IsKeyPressed(KeyboardKey.Left)) { Turn(() => p.Step(-1)); return; }
        foreach (var (r, who) in Hud.PromoChips) if (On(r)) { Turn(() => p.ShowSoldier(who)); return; }
        foreach (var (r, c) in Hud.PromoTabs) if (On(r)) { Turn(() => p.Show(c)); return; }
        foreach (var (r, who) in Hud.PromoWhoBtns) if (On(r)) { if (p.Give(who)) Turn(() => { }); return; }
        if (!deaf && p.OffersRest && (On(Hud.PromoRestBtn) || Inp.IsKeyPressed(KeyboardKey.Four))) { Turn(() => p.FillRest(Best)); return; }
        if (On(Hud.PromoTagBtn)) { _promoGoOn = 0; OpenTagEditor(_run.Squad[p.Who]); return; }

        int slot = Inp.IsKeyPressed(KeyboardKey.One) ? 0 : Inp.IsKeyPressed(KeyboardKey.Two) ? 1 : Inp.IsKeyPressed(KeyboardKey.Three) ? 2 : Hud.PromoCards.FindIndex(On);
        if (slot >= 0 && !deaf)
        {
            bool answered = p.Now is { } n && slot < n.Cards.Length && n.Taken == n.Cards[slot];
            if (!answered && p.Pick(slot)) { _promoGoOn = p.NextOpen() != null ? now + PromoBeat : 0; Audio.Play("select"); }
            return;
        }
        if (!deaf && (On(Hud.PromoGoBtn) || Inp.IsKeyPressed(KeyboardKey.Enter)))
        {
            if (p.Open == 0) TakePromotions(p);
            else if (!click && p.Now is { Taken: UpId.None }) Audio.Cue(Audio.GameEvent.ShopNo);      // Enter does not walk past somebody who has to choose; NEXT and Tab do
            else if (p.NextOpen() is { } next) { Turn(() => p.Show(next)); _promoSince = now; }
            return;
        }
        if (_promoGoOn > 0 && now >= _promoGoOn) { (_promoGoOn, _promoSince) = (0, now); p.Show(p.NextOpen()); }
    }

    void TakePromotions(Promotions p)
    {
        foreach (var c in p.TakeAll())
            if (c.Perk != null) Stats.RecordPerk(Upgrades.Of(c.Taken).Code);
            else if (!c.Spec.IsVerb) Stats.RecordSpec(Upgrades.Of(c.Taken).Code);
        if (Relieving) { ReliefGoes(); Audio.Play("select"); return; }
        _promo = null; _reportShut = Inp.GetTime();      // the map's sectors lie under this button: a double click is not a mission
        Audio.Play("select");
    }
}
