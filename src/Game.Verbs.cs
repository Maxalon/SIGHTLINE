using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

// The rookie bar's rules (docs/POWER-CURVE.md section 2): one attack a turn, carrying the wounded, traverse.
public partial class Game
{
    /// A throw costs one action and is the turn's attack. SIGHTLINE_THROWCOST=0: it ends the turn.
    public static bool ThrowIsAction = true;
    /// TEND lifts a downed soldier and carries them. SIGHTLINE_CARRY=0: STABILIZE in place, and DRAG.
    public static bool Carry = true;
    /// A Ranger's path crosses low cover. SIGHTLINE_TRAVERSE=0: VAULT, for everybody.
    public static bool Traverse = true;
    /// SHOVE is half of GRAPPLE, FOCUS half of OVERWATCH, BRACE a talent; no BEACON, no EXTRACT.
    /// SIGHTLINE_VERBMERGE=0 gives the five buttons back.
    public static bool VerbMerge = true;

    /// Smoke and a barricade are shelter, not an attack: they cost the action and leave the shot.
    public static bool IsAttack(ItemKind k) => k is ItemKind.Flash or ItemKind.Incendiary;

    /// The soldier threw this turn and has no shot left. Only the squad's own turn asks: a watch set after a
    /// throw still fires.
    public bool AttackSpent(Unit u)
        => u != null && u.ThrewThisTurn && !u.RunGun && u.Team == Team.Player && Phase == Phase.PlayerTurn;

    bool MayThrow(Unit u, bool attack) => u != null && u.CanAct && (!attack || !ThrowIsAction || !(u.FiredThisTurn || u.ThrewThisTurn));
    public bool CanThrowFrag(Unit u) => u != null && u.Grenades > 0 && MayThrow(u, true);
    public bool CanUseItem(Unit u) => u != null && u.Item != ItemKind.None && u.ItemCharge > 0 && MayThrow(u, IsAttack(u.Item));

    void SpendThrow(Unit u, bool attack)
    {
        if (!ThrowIsAction) { u.ActionsLeft = 0; return; }
        u.ActionsLeft = Math.Max(0, u.ActionsLeft - 1);
        if (!attack) return;
        u.ThrewThisTurn = u.FiredThisTurn = true;
        u.MovedAfterFire = false;   // exposed until they move, as after a shot
    }
}
