using System.Collections.Generic;
using System;
using System.Linq;

namespace Sightline;

// THE WAY OUT IS HELD. In a STEAL or a HACK the first shots brought the patrol to the squad, everybody died at the first wall, and the
// mission ended with the task untouched. So one of the groups waits at the EVAC from the start (src/Mission.Garrison.cs) and no call fetches it, and the
// squad lands nearer to the task (Mission.LandingShift), because the patrol it used to meet on the way in is the group that waits. Nobody is added.
// It is a guard like any other: it fights whoever it sees, and goes back to its posts when it has lost them. SIGHTLINE_WAYHELD=0 is the old rule.
// In a tower the EVAC is on the roof, over the task: there half of the group at the task waits at the pad, and neither the terminal nor a fight on the floor below
// wakes it, because LinkRange and HackNoiseRange know nothing of floors (Mission.HoldTheRoof, SIGHTLINE_WAYTOWER=0).
public partial class Game
{
    internal bool HoldsTheExit(Unit e) => _jobs.TryGetValue(e.PodId, out var j) && j.Site == Mission.AtTheExit;
    /// Somebody still waits there; once awake they are in the fight like the rest, and no banner makes an exception of them.
    bool WayOutHeld => Enemies.Any(e => e.Alive && !e.Active && HoldsTheExit(e));

    // ── SABOTAGE ──
    /// A charge that is set shocks every hostile within this many tiles, walls or not, and wakes it. A charge used to be a bell: it was set where nobody was, or not at all
    /// because everybody was dead first. SIGHTLINE_SABSHOCK=0: the old mission, three charges that are only heard.
    public static int SabShock = 6;
    /// ... and any so many of the three machines will do. SIGHTLINE_SABNEED=3: all.
    public static int SabNeed = 2;
    /// The rule is in force: on the big boards outside towers.
    internal bool SabRule => SabShock > 0 && Objective == Objective.Sabotage && TaskExtractRules && !Atlas.Tall;
    /// The charges this mission asks for.
    public int ChargesAsked => SabRule ? Math.Min(SabNeed, SabotageSites.Count) : SabotageSites.Count;
    /// This machine still waits for a charge. Once the mission has all it asks for, the spare one is left alone.
    public bool ChargeWaits(int site) => !SabotageBlown.Contains(site) && !(SabRule && TaskDone);
    /// The machine the selected soldier can set a charge at now, or -1.
    public int ChargeAtHand => HasSabotage && CanHack(Selected) ? NearestSabotageSite(Selected) : -1;
    /// Whom a charge at this machine would shock, were it set now.
    public bool ChargeShocks(Unit e, int site) => SabRule && site >= 0 && e.Alive && Util.TileDist(e.X, e.Y, SabotageSites[site].x, SabotageSites[site].y) <= SabShock;
    string ShockRule => $"every hostile within {SabShock} tiles, walls or not, is shocked: {ShockWhat} on its next turn. One that sleeps wakes";
    /// "any two of the three machines".
    string ChargesWord => ChargesAsked < SabotageSites.Count ? "any two of the three machines" : "all three machines";
    string ChargesBrief => $"Set a charge at {ChargesWord}. The first gives you away; each shocks every hostile within {SabShock} tiles.";
    /// For the button that sets it. Empty where the rule is not in force.
    public string ChargeHint
    {
        get
        {
            if (!SabRule) return "";
            int n = ChargeAtHand is >= 0 and var at ? Enemies.Count(e => Vision.Shows(e) && ChargeShocks(e, at)) : 0;
            return $" It goes loud, and {ShockRule}." + (n > 0 ? $" In the ring now: {n} that you see." : "");
        }
    }
    /// The ring round a machine that still waits: true while the selected soldier can set the charge there now, false while it only shows how far it would reach.
    /// Null: no ring. Drawn once the squad has seen the machine.
    public bool? ShockRing(int site) => !SabRule || !ChargeWaits(site) || Vision.At(SabotageSites[site].x, SabotageSites[site].y) == Vision.Unseen ? null : ChargeAtHand == site;
    void ChargeShock(int site)
    {
        using var _t = Truth(); var hit = Enemies.Where(e => ChargeShocks(e, site)).ToList(); if (hit.Count == 0) return;
        foreach (int pod in hit.Where(e => !e.Active && e.PodId >= 0).Select(e => e.PodId).Distinct()) ActivatePod(pod);
        foreach (var e in hit) Shock(e);
    }
    /// The bot: 0 never looks at the ring; 1 sets the charge before it shoots as soon as it sees a hostile in the ring of a machine that one of its soldiers stands at, or can
    /// step to with an action to spare; 2 does it in the old mission too, where nothing comes of it: the control. SIGHTLINE_BOTSHOCK
    public static int BotShock = 1;
    bool ShockFirst(List<Unit> squad)
    {
        if (BotShock == 0 || Objective != Objective.Sabotage || EvacOpen || !(SabRule || BotShock == 2 && TaskExtractRules)) return false;
        for (int i = 0; i < SabotageSites.Count; i++)
        {
            var (sx, sy) = SabotageSites[i]; if (SabotageBlown.Contains(i) || !Enemies.Any(e => e.Alive && !e.HasStatus(StatusKind.Stun) && Util.TileDist(e.X, e.Y, sx, sy) <= (SabRule ? SabShock : 6))) continue;
            if (squad.FirstOrDefault(p => CanHack(p) && NearestSabotageSite(p) == i) is { } at) { Selected = at; DoHack(); return true; }
            foreach (var p in squad.Where(p => p.ActionsLeft >= 2).OrderBy(p => Util.TileDist(p.X, p.Y, sx, sy)))
            {
                int[,] cm; using (Truth()) cm = Grid.CostMap(p.X, p.Y, (x, y) => IsOccupiedByOther(x, y, p), out _, p.MoveBudget, CanTraverse(p));
                var to = Enumerable.Range(0, 9).Select(k => (x: sx + k % 3 - 1, y: sy + k / 3 - 1)).Where(t => Grid.InBounds(t.x, t.y) && cm[t.x, t.y] > 0 && cm[t.x, t.y] <= p.MoveBudget && Grid.Near(t.x, t.y, sx, sy, 1)).OrderBy(t => cm[t.x, t.y]).ToList();
                if (to.Count == 0) continue; Selected = p; RecomputeMoveCost(); if (TryMoveTowardTile(p, to[0].x, to[0].y)) return true;
            }
        }
        return false;
    }
    /// One action less, worse aim, no overwatch in its next turn.
    void Shock(Unit e)
    {
        e.AddStatus(StatusKind.Stun, 1); e.AddStatus(StatusKind.Disoriented, FlashAnim.DisorientTurns);
        e.OnOverwatch = e.OwFocused = e.OwBrace = false;
        if (Vision.Shows(e)) { e.Flash = 1f; Fx.PopText(e.Pos + new System.Numerics.Vector2(0, -28), "SHOCKED", Pal.RGBA(225, 205, 95), 18f); }
    }
}
