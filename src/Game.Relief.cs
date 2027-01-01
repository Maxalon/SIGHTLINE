using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE EMERGENCY SQUAD (Game.TryReinforcements), once a run. Until wave 85 it came with half the XP of the best soldier and with
// nothing its ranks give: the fork, the second ability and the perks were dealt, and waited for a barracks that lies behind the
// very mission the squad was sent to win. From mission 7 on it won that mission one time in five.
// Now a recruit who comes in the middle of a mission's second try has two thirds of the best soldier's XP and has made those
// choices. No gear, no scars and bonds: less than half the upgrades of the squad that was lost, and a mission it loses more often than not.
// From mission 4 to 9, n 600 and 600 paired campaigns: 28 -> 40% at heat 4, 30 -> 46% on RECRUIT. Measured in docs/measurements/relief85. SIGHTLINE_RELIEF=0 restores the squad that had half the XP and no upgrade.
public partial class Game
{
    public static bool Relief = true;
    /// The player makes the recruits' choices (the PROMOTIONS screen, before the second try); what a bot would take stands there already. The player's launch sets it.
    public static bool ReliefAsks;
    Action _reliefGo;            // the second try, once the choices are made
    public bool Relieving => _reliefGo != null;
    /// The best XP, as Run.CatchUp halves it, so that two thirds of it come out.
    static int ReliefXp(int best) => Relief ? best * 4 / 3 : best;

    /// `u` answers everything it is owed, the fork first. No draw from any dice: what it takes goes with its class and with the squad's doctrines.
    void Train(Unit u)
    {
        for (int guard = 0; guard < 16; guard++)
        {
            if (_run.PendingSpecs.Find(o => o.Unit == u) is { } fork)
                _run.Take(fork, Best(u, fork.IsVerb ? new[] { fork.VA, fork.VB } : new[] { UpIds.Of(fork.A), UpIds.Of(fork.B) }));
            else if (_run.PendingPerks.Find(o => o.Unit == u) is { } perk)
                _run.Take(perk, (Perk)(Best(u, (perk.HasC ? new[] { perk.A, perk.B, perk.C } : new[] { perk.A, perk.B }).Select(UpIds.Of).ToArray()) - UpIds.PerkBase));
            else return;
        }
    }
    UpId Best(Unit u, UpId[] cards) => cards.MaxBy(id => Suits(u, id) + (Upgrades.Of(id).Kind == UpKind.Talent ? SmartPerkValue(u, (Perk)(id - UpIds.PerkBase)) : 0f));

    /// The seats are filled: `go` starts the second try, for the player after the recruits' choices. `says`: what became of the squad before.
    void ThenGo(Action go, string says = null)
    {
        if (!ReliefAsks || AutoPlay || _run.PendingPerks.Count + _run.PendingSpecs.Count == 0) { go(); return; }
        (_promo, _promoSince, _promoGoOn, _reliefGo, Phase) = (new Promotions(_run, Best) { Says = says }, Inp.GetTime(), 0, go, Phase.Barracks);
    }
    /// The recruits go with what is picked, and with what a bot would take where nothing is.
    void ReliefGoes()
    {
        var go = _reliefGo; _reliefGo = null; _promo = null;
        foreach (var u in _run.Squad) Train(u);
        go();
    }

    /// How well it goes with the soldier and the doctrines; of two alike, each name has its own.
    float Suits(Unit u, UpId id) => SharedTags(TagWeights(u), Tags.Of(id)) + (Util.Hash3(_run.MapSeed, Run.StrHash(u.Name), (int)id) & 255) / 2560f;

    /// What became of the squad before, and who comes, under THE EMERGENCY SQUAD IS HERE. `home`: alive when it ended, on the bench or on their feet. They are not
    /// among the fallen, and the run goes on without them.
    static string ReliefSays(List<Unit> kept, List<Unit> bled, List<Unit> home, List<Unit> came)
    {
        static string Names(List<Unit> l) => l.Count == 1 ? l[0].Name : string.Join(", ", l.SkipLast(1).Select(u => u.Name)) + " and " + l[^1].Name;
        var says = new List<string>();
        if (kept.Count > 0) says.Add($"{Names(kept)} got out and {(kept.Count == 1 ? "is" : "are")} back with them");
        if (bled.Count > 0) says.Add($"{Names(bled)} bled out");
        if (home.Count > 0) says.Add($"{Names(home)} {(home.Count == 1 ? "leaves" : "leave")} the squad");
        if (came.Count > 0 && came.All(u => u.Ups.Count > 0) && !ReliefAsks) says.Add("The recruits are trained");
        if (says.Count == 0) return null;
        string all = string.Join(". ", says); return char.ToUpperInvariant(all[0]) + all[1..];
    }
}
