using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// SIGHTLINE_SHOPTELE=1: is there a choice at the requisition? It reads the run and changes nothing.
///   SHOP   as the shop opens: intel in hand, what the slate as dealt costs in full, and what of it is WANTED.
///   SDONE  as the bot leaves it: what is left. EVT an event answered: which, how, and what the squad was like.
/// WANTED, in the bots' terms: treatment for as many wounded as it takes to fill the next squad with the healthy, training if somebody can
/// take it, every piece that makes a slot of somebody who goes better (BotWants' own threshold), and counter-prep only where every way on has that force.
public static class ShopTele
{
    public static bool On;
    public static void Print(string s) { if (On) Console.WriteLine(s); }
}
public partial class Game
{
    (int cost, int rows, int cheap) Wanted()
    {
        int cost = 0, rows = 0, cheap = 999; void Add(int c) { cost += c; rows++; cheap = Math.Min(cheap, c); }
        var men = Crew.ToList(); int need = _run.NextDeployCap - men.Count(u => u.Wound == 0);
        foreach (var u in men.Where(u => u.Wound > 0).OrderBy(u => CostFor(0, u)).Take(Math.Max(0, need))) Add(CostFor(0, u));
        foreach (int i in ShopOffer().Where(i => i != 0))
            if (i is ScoutItem or LoadsItem) { if (i == LoadsItem && !SupportTaken) Add(SupportCost); }       // one of them, the dearest
            else if (IsPrepItem(i)) { if (!SupportHere && PrepSure && _run.PrepFaction == Faction.None) Add(ShopCostAt(i)); }
            else if (GearOf(i) is var id && id == UpId.None) { if (Crew.Any(u => ShopTakes(i, u))) Add(ShopCostAt(i)); }
            else if (BotRecipient(id) is { u: { Benched: false }, gain: > 1f }) Add(ShopCostAt(i));
        return (cost, rows, cheap);
    }
    void TeleShop(string what)
    {
        if (!ShopTele.On) return;
        var (cost, rows, cheap) = Wanted(); var s = ShopOffer();
        Console.WriteLine($"{what} slot {Stats.Slot} act {_run.Act} heat {_run.StartHeat} m {_run.Mission} intel {_run.Intel} slate {s.Where(i => i != 0 && !IsSupport(i)).Sum(ShopCostAt)} rows {s.Count} wants {rows} cost {cost} men {Crew.Count()} hurt {Crew.Count(u => u.Wound > 0)} rerolls {_shopReroll} support {_run.Support} cheap {cheap}");
    }
}
