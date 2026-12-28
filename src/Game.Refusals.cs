using System;
using System.Linq;
using System.Numerics;

namespace Sightline;

/// The words for a verb that says no: to a target, or to its own key. Only what the squad can see is named.
public partial class Game
{
    /// Why the armed verb does not take this tile, for the pointer and for the click. Null: it does, or nothing is there to talk about.
    public string VerbRefusal(TargetVerb v, Unit u, int x, int y)
    {
        if (v == null || u == null || !Grid.InBounds(x, y) || VerbTakes(v, u, x, y)) return null;
        if (v.Arc) return ThrowRefusal(v, u, x, y);
        if (WhyNoArm(v, u) is { } spent) return spent;
        if (v.At is Aimed.Foe or Aimed.Ally)
        {
            if (SeenUnitAt(x, y) is not { } t) return null;
            if (v.At == Aimed.Foe && t.Team != Team.Enemy) return "THAT IS ONE OF YOURS";
            if (v.At == Aimed.Ally && t.Team != Team.Player) return "SQUADMATES ONLY";
            if (t == u) return "NOT ON YOURSELF";
            if (t == Vip && CaptiveLocked) return "STILL CAGED";
            return v.Id switch
            {
                "surge" => t.IsVip ? "SOLDIERS ONLY" : t.Downed ? $"{t.Name} IS DOWN" : t.Carrying != null ? $"{t.Name} IS CARRYING SOMEBODY"
                    : _refundedThisTurn.Contains(t) ? $"{t.Name} HAD AN EXTRA ACTION THIS TURN" : HandsOff(u, t, 1 + Upgrades.Sum(u, Stat.PatchReach)),
                "drag" => HandsOff(u, t, DragReach) ?? (Util.ChebyDist(u.X, u.Y, t.X, t.Y) <= 1 ? $"{t.Name} IS BESIDE YOU ALREADY" : "NO ROOM TO PULL THEM"),
                "shove" => HandsOff(u, t, ShoveReach),
                "grapple" => HandsOff(u, t, GrappleReachFor(u)) ?? "NOTHING PULLS THEM FROM THERE",
                "mark" => t.Marked ? "MARKED ALREADY" : Sight(u, t),
                "pin" => Far(u, t, PinRange) ?? Sight(u, t),
                "flush" => Warded(t) ? "WARDED: NOTHING MOVES IT YET" : t.IsVip || t.IsBoss || t.Mobility <= 0 ? "IT DOES NOT RUN" : !t.Active ? "NOT ALERT: IT DOES NOT RUN" : t.Pinned > 0 ? "PINNED: IT DOES NOT RUN"
                    : Far(u, t, MathF.Min(FlushRange, u.Weapon.MaxRange)) ?? Sight(u, t) ?? "IT HAS NOWHERE TO RUN",
                "pierce" => Warded(t) ? "WARDED: NOTHING HURTS IT YET" : Far(u, t, u.Weapon.MaxRange) ?? Sight(u, t) ?? "NO LINE TO THEM",
                "certain" => Warded(t) ? "WARDED: NOTHING HURTS IT YET" : null,
                _ => null,
            } ?? "NOT THIS ONE";
        }
        if ((x, y) == (u.X, u.Y)) return null;
        return v.Id switch
        {
            "sweep" => "NOBODY YOU CAN SEE THAT WAY",
            "breach" => !Grid.IsCover(x, y) && !WallsOf(x, y).Any() ? "NO COVER OR WALL TO BLOW THERE" : Grid.Near(u.X, u.Y, x, y, BreachReach) ? "YOU CANNOT SEE IT FROM HERE" : LevelsApart(u.X, u.Y, x, y, BreachReach) ?? $"TOO FAR: WITHIN {BreachReach}",
            "vault" => "TWO TILES STRAIGHT OVER A PIECE OF COVER",
            "scythe" => ScythePath(u, x, y).Count == 0 ? "NO DASH ENDS THERE" : "THAT DASH PASSES NOBODY WITHIN 2",
            _ => null,
        };
    }

    string HandsOff(Unit u, Unit t, int reach) => Grid.Near(u.X, u.Y, t.X, t.Y, reach) ? null
        : LevelsApart(u.X, u.Y, t.X, t.Y, reach) ?? (reach <= 1 ? $"{t.Name} IS NOT BESIDE YOU" : $"TOO FAR: WITHIN {reach}");
    /// Near enough on the map, and it is the height that is against it.
    string LevelsApart(int x, int y, int tx, int ty, int reach) => Math.Max(Math.Abs(Atlas.Dx(x, tx)), Math.Abs(y - ty)) > reach ? null : Grid.FloorAt(x) != Grid.FloorAt(tx) ? "ON ANOTHER FLOOR" : "ON ANOTHER LEVEL";
    static string Far(Unit u, Unit t, float reach) => Util.TileDist(u.X, u.Y, t.X, t.Y) > reach ? $"TOO FAR: WITHIN {reach:0.#}" : null;
    string Sight(Unit u, Unit t) => Grid.WhyNoSight(u.X, u.Y, t.X, t.Y)?.ToUpperInvariant();

    /// Why this verb cannot be taken in hand now. Null: it can, or there is no plain word for it.
    public string WhyNoArm(TargetVerb v, Unit u)
    {
        if (v == null || u == null || v.Can(this, u)) return null;
        var row = v.Up == UpId.None ? null : Upgrades.Of(v.Up);
        if (WhyNoHand(u, v.Slot == "ability" ? u.AbilityCd : row?.Kind == UpKind.Verb ? u.VerbCd : 0) is { } no) return no;
        if (row?.Kind == UpKind.Capstone && u.CapUsed) return "ONCE A MISSION, AND IT IS SPENT";
        if (v.Id is "certain" or "scythe" && u.ActionsLeft < 2) return "NEEDS 2 ACTIONS";
        if (v.Id is "flush" or "pierce" or "sweep" or "certain" or "scythe" && AttackSpent(u)) return WhyNoAttack(u);
        if (v.Id is "flush" or "pierce" or "sweep" or "certain" or "scythe" or "fury" or "pin" && u.Ammo < (v.Id == "sweep" ? SweepRounds : 1)) return "RELOAD FIRST";
        return v.Id switch
        {
            "grenade" => u.Grenades <= 0 ? "NO FRAG LEFT" : u.Carrying != null ? WhyNoAttack(u) : "ONE ATTACK A TURN, AND IT IS SPENT",
            "item" => u.ItemCharge <= 0 ? $"NO {u.ItemName} LEFT" : u.Carrying != null ? WhyNoAttack(u) : "ONE ATTACK A TURN, AND IT IS SPENT",
            "rungun" => "ONE EXTRA ACTION A TURN",
            "shadow" => u.Shadowed > 0 ? "UNSEEN ALREADY" : "A FOE SEES YOU FROM TOO NEAR",
            "triage" => "NOBODY IN REACH IS HURT",
            "mark" => "NO UNMARKED FOE IN SIGHT",
            "pin" => "NO FOE IN SIGHT AND REACH",
            "grapple" => u.ShovedThisTurn ? "ONE GRAPPLE A TURN" : "NO FOE IN REACH",
            "shove" => u.ShovedThisTurn ? "ONE SHOVE A TURN" : "NO FOE IN REACH",
            _ => null,
        };
    }

    /// What stops any verb: hands, actions, cooldown.
    string WhyNoHand(Unit u, int cd) => u.Downed ? $"{u.Name} IS DOWN" : u.ActionsLeft <= 0 ? "NO ACTIONS LEFT" : u.Carrying != null ? WhyNoAttack(u) : cd > 0 ? $"READY IN {cd} TURN{(cd == 1 ? "" : "S")}" : null;

    /// Why a grey button of the bar does nothing.
    public string WhyNoButton(string id, Unit u)
    {
        if (u == null) return null;
        if (id == "stabilize") return WhyNoTend(u);
        if (id == "callevac") return ExtractionLive ? WhyNoCall() : null;
        if (id != "ability") return Array.Find(TargetVerbs, v => v.Slot == id && (v.Up == UpId.None || v.Up == u.Verb2 || v.Up == u.Capstone)) is { } row && !VerbCut(id) ? WhyNoArm(row, u) : null;
        if (CanAbility(u)) return null;
        return WhyNoHand(u, u.AbilityCd) ?? u.Ability switch
        {
            AbilityKind.Mark => WhyNoArm(VerbRow("mark"), u),
            AbilityKind.Grapple => WhyNoArm(VerbRow("grapple"), u),
            AbilityKind.Pin => WhyNoArm(VerbRow("pin"), u),
            AbilityKind.Heal => "NOBODY IN REACH IS HURT",
            AbilityKind.Suppress => WhyNoFire(u),
            AbilityKind.RunGun or AbilityKind.Blitz or AbilityKind.Steady or AbilityKind.Slipstream => "READY ALREADY",
            _ => null,
        };
    }

    /// The same, said over the soldier's head.
    void SayNo(string why)
    {
        if (why == null || Selected == null) return;
        LastRefusal = why; Fx.PopText(Selected.Pos + new Vector2(0, -34), why, Pal.Accent, 18f);
    }
}
