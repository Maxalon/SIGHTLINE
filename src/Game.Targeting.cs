using System;
using System.Collections.Generic;
using System.Linq;
using Raylib_cs;

namespace Sightline;

/// What a verb is pointed at.
/// Self: nothing to point at. The key shows what would happen; the key again, a click or Space does it.
public enum Aimed { Foe, Ally, Tile, Ground, Lane, Self }

/// One verb that needs a target: a row of data and its handlers. Arming it, hovering, clicking, cancelling, the
/// hint over the bar and the preview on the board all read the row, so a new verb adds no state to Game.
public sealed class TargetVerb
{
    public string Id;                                          // the row
    public string Slot;                                        // the action-bar button that arms it
    public Aimed At;
    public Func<Game, Unit, bool> Can;                         // may it be armed now
    public Func<Game, Unit, int, int, bool> Ok;                // is that tile (or who stands on it) a legal target
    public Action<Game, Unit, int, int> Do;                    // the order
    public Action<Game, Unit> Again;                           // its key a second time; null = put it away
    public Func<Game, Unit, string> Hint;
    // the preview
    public Func<Color> Ink;
    public int Range;                                          // throw ring in tiles, 0 = none
    public Func<Game, Unit, int> Radius;                       // footprint round the target; null = none
    /// The footprint's own rule; null = hands and blasts (Grid.Near).
    public Func<Game, Unit, int, int, bool> Covers;
    public Func<Game, Unit, Unit, (int dx, int dy)> Push;      // which way it moves the target
    public bool Arc, Line;
    /// The tiles the order changes (walls and cover it takes down, ground it opens).
    public Func<Game, Unit, int, int, IEnumerable<(int x, int y)>> Tiles;
    /// Cover it breaks: what is gone, and what is only knocked down to half its height (`low`).
    public Func<Game, Unit, int, int, IEnumerable<(int x, int y, bool low)>> Breaks;
    /// The way it sends its target, or its owner.
    public Func<Game, Unit, int, int, IEnumerable<(int x, int y)>> Path;
    /// It goes on past its target, in tiles: draws the whole line.
    public Func<Game, Unit, float> Through;
    /// How far a lane reaches, 0 = the weapon's range.
    public int Reach;
    /// Walls it takes down.
    public Func<Game, Unit, int, int, IEnumerable<Grid.EdgeRef>> Walls;
    /// Everybody it touches that the operator can see, and what happens to them, in a word.
    public Func<Game, Unit, int, int, IEnumerable<(Unit who, string say)>> Marks;
    /// It is free, needs no target and takes nothing away now: the first press does it. Whoever pressed once and went on to shoot had their turn without it.
    public Func<Unit, bool> Once;
    /// The upgrade that teaches it (a second verb or a capstone).
    public UpId Up;
}

public partial class Game
{
    /// The armed verb, or null. FIRE keeps its own mode (AimMode), which carries the shot's odds.
    public TargetVerb Arming;
    public int TgtX, TgtY;
    public Unit TgtUnit;          // who stands there, as far as the operator can see
    public bool TgtOk;

    public bool Armed(string id) => Arming != null && Arming.Id == id;
    public bool Targeting => AimMode || Arming != null;

    /// Drop every aim and targeting state. The one reset.
    public void ClearModes()
    {
        AimMode = false; SnapShot = false; _callArmed = 0;
        Arming = null; TgtUnit = null; TgtOk = false;
    }

    public static TargetVerb VerbRow(string id) => Array.Find(TargetVerbs, v => v.Id == id);

    public void ArmVerb(string id)
    {
        var v = VerbRow(id); var u = Selected;
        if (v == null || u == null) return;
        if (Arming == v)
        {
            ClearModes();
            if (v.At == Aimed.Self && VerbTakes(v, u, u.X, u.Y)) v.Do(this, u, u.X, u.Y);
            v.Again?.Invoke(this, u);
            return;
        }
        if (!v.Can(this, u)) { SayNo(WhyNoArm(v, u)); return; }
        ClearModes();
        if (v.Once?.Invoke(u) == true) { v.Do(this, u, u.X, u.Y); return; }
        Arming = v;
        AimVerbAt(HoverX, HoverY, HoverValid);
        // nothing on the board changes at the first press, and the line over the bar is easily missed
        if (v.Id == "patch" && MostWoundedAdjacentAlly(u) is { } worst) Fx.PopText(worst.Pos + new System.Numerics.Vector2(0, -34), $"PATCH {(worst == u ? "YOURSELF" : worst.Name)}: [5] AGAIN", Pal.Good, 18f);
        if (v.At == Aimed.Self) Fx.PopText(u.Pos + new System.Numerics.Vector2(0, -34), $"[{(v.Slot == "capstone" ? 8 : 7)}] AGAIN TO DO IT", Pal.Accent, 18f);
    }

    /// [4] and [6]: whatever the soldier carries in that utility slot.
    void ArmUtility(int slot)
    {
        var u = Selected; if (u == null) return;
        var k = u.UtilityIn(slot);
        if (k == ItemKind.None) return;
        if (k == ItemKind.Frag) { ArmVerb("grenade"); return; }
        if (Armed("item") && u.ItemSlot != slot) ClearModes();
        u.ItemSlot = slot;
        ArmVerb("item");
    }

    /// The pointer moved: what is it on, and would the armed verb take it?
    void AimVerbAt(int x, int y, bool valid)
    {
        if (Arming.At == Aimed.Self) (x, y, valid) = (Selected?.X ?? 0, Selected?.Y ?? 0, true);
        TgtX = x; TgtY = y;
        TgtUnit = valid ? SeenUnitAt(x, y) : null;
        TgtOk = valid && VerbTakes(Arming, Selected, x, y);
    }

    public bool VerbTakes(TargetVerb v, Unit u, int x, int y)
    {
        if (v == null || u == null || !Grid.InBounds(x, y)) return false;
        if (v.At is Aimed.Foe or Aimed.Ally && SeenUnitAt(x, y) == null) return false;
        return v.Ok(this, u, x, y);
    }

    /// A click (or Space) with a verb armed: do it, or put it away.
    void CommitVerb(int x, int y)
    {
        var v = Arming; var u = Selected;
        if (v.At == Aimed.Self && u != null) (x, y) = (u.X, u.Y);
        if (!VerbTakes(v, u, x, y))
        {
            if (VerbRefusal(v, u, x, y) is { } why) Refuse(why); else ClearModes();      // it stays in hand: another target may do
            return;
        }
        v.Do(this, u, x, y);
        ClearModes();
    }

    /// Why this throw cannot land there, for the pointer. Null: it can, or it is no throw.
    public string ThrowRefusal(TargetVerb v, Unit u, int x, int y)
    {
        if (v is not { Arc: true } || u == null || !Grid.InBounds(x, y)) return null;
        if (!InReach(u, x, y, v.Range)) return "TOO FAR TO THROW";
        if (!Grid.ThrowOpen(u.X, u.Y, x, y))
            return Grid.WhyNoSight(u.X, u.Y, x, y) switch
            {
                { } s when s.StartsWith("too far from the edge") => "TOO FAR FROM THE EDGE",
                { } s when s.Contains("smoke") => "NO THROW THROUGH SMOKE TO ANOTHER FLOOR",
                { } s when s.Contains("steam") => "NO THROW THROUGH STEAM TO ANOTHER FLOOR",
                { } s when s.Contains("wall") || s.Contains("cover") => "NO OPEN LINE TO THAT FLOOR",
                _ => "THE FLOOR STOPS IT",
            };
        return v.Ok(this, u, x, y) ? null : "NO ROOM THERE";
    }

    /// The one place that says no to a click on the board: the reason, in capitals, where the pointer is.
    public void Refuse(string why)
    {
        if (why == null || !Grid.InBounds(HoverX, HoverY)) return;
        LastRefusal = why;
        Fx.PopText(Util.TileCenter(HoverX, HoverY) + new System.Numerics.Vector2(0, -20), why, Pal.Accent, 18f);
    }
    public string LastRefusal;      // self-tests read it

    /// Harness: arm a row and point it at a tile as the keyboard cursor would.
    public void ArmAt(string id, int x, int y)
    {
        ClearModes();
        Arming = VerbRow(id);
        KbCursor = true; CurX = x; CurY = y; HoverX = x; HoverY = y; HoverValid = true;
        AimVerbAt(x, y, true);
    }

    static bool InReach(Unit u, int x, int y, int range) => Util.TileDist(u.X, u.Y, x, y) <= range;

    // THE TABLE. Second verbs and capstones are the rows of Game.ClassVerbs.cs.
    public static readonly TargetVerb[] TargetVerbs = BaseVerbs().Concat(ClassVerbs()).ToArray();
    /// The barrels a blast on this tile sets off, one after the other, in the order they go: GrenadeAnim.Explode and DetonateBarrel. Only those on the picture.
    List<(int x, int y)> BarrelsSetOff(int x, int y)
    {
        var gone = new List<(int x, int y)>();
        IEnumerable<(int x, int y)> Round(int cx, int cy, int r)
        {
            for (int i = cx - r; i <= cx + r; i++)
                for (int j = cy - r; j <= cy + r; j++)
                    if (Grid.IsBarrel(i, j) && !gone.Contains((i, j)) && Vision.At(i, j) != Vision.Unseen) yield return (i, j);
        }
        void Go(int bx, int by, int depth)
        {
            if (gone.Contains((bx, by))) return;
            gone.Add((bx, by));
            if (depth < 6) foreach (var (cx, cy) in Round(bx, by, BarrelRadius).Where(b => Grid.Near(bx, by, b.x, b.y, BarrelRadius)).ToList()) Go(cx, cy, depth + 1);
        }
        foreach (var (bx, by) in Round(x, y, GrenadeAnim.Radius).ToList()) Go(bx, by, 0);
        return gone;
    }

    /// The cover a frag on this tile breaks, with the barrels it sets off: each blast takes one step off (Grid.DamageCover), HIGH to LOW, LOW to nothing. Only what has been scanned; a drum that goes off
    /// is marked as one that does. So the player sees before the throw whether the wall a hostile sits behind is gone after it, or their own.
    public List<(int x, int y, bool low)> FragBreaks(int x, int y)
    {
        var off = BarrelsSetOff(x, y); var steps = new Dictionary<(int x, int y), int>();
        foreach (var (cx, cy, r) in off.Select(b => (b.x, b.y, BarrelRadius)).Prepend((x, y, GrenadeAnim.Radius)))
            for (int i = cx - r; i <= cx + r; i++) for (int j = cy - r; j <= cy + r; j++)
                if (Grid.IsCover(i, j) && Vision.At(i, j) != Vision.Unseen && !off.Contains((i, j)) && Grid.Near(cx, cy, i, j, r)) steps[(i, j)] = steps.GetValueOrDefault((i, j)) + 1;
        return steps.Select(s => (s.Key.x, s.Key.y, low: s.Value == 1 && Grid.Tiles[s.Key.x, s.Key.y] == TileType.HighCover)).ToList();
    }
    string BreaksWord()
    {
        if (!TgtOk) return ""; var b = FragBreaks(TgtX, TgtY); int gone = b.Count(t => !t.low), low = b.Count - gone; if (b.Count == 0) return "";
        return " COVER: " + (gone == 0 ? "" : $"{gone} gone") + (gone > 0 && low > 0 ? ", " : "") + (low == 0 ? "" : $"{low} down to LOW") + ".";
    }

    /// What a frag and the barrels it sets off do to one body: GrenadeAnim.Explode's own numbers, then DetonateBarrel's.
    static string BlastWord(Unit p, bool frag, int barrels)
    {
        string why = barrels == 0 ? "" : barrels == 1 ? " (BARREL)" : $" ({barrels} BARRELS)";
        if (p.Downed) return "DOWN: KILLED";       // nobody goes down twice
        var (lo, hi) = BlastTakes(p, frag, barrels);
        return Against(lo, hi, p) + why;
    }
    /// What a hit does to what they have left, in the same words on every card and label: "3-5 OF 9 HP", and when the least of it is enough "3-5 DAMAGE: DIES".
    /// `row`: in the DMG row of the shot card, which has said DAMAGE already. `kept`: an AID STATION's medic does not let it die (KeeperOf).
    public static string Against(int lo, int hi, Unit p, bool row = false, bool kept = false) =>
        (lo == hi ? $"{lo}" : $"{lo}-{hi}") + (lo < p.Hp ? $" OF {p.Hp} HP" : (row ? "" : " DAMAGE") + (p.Team == Team.Player && !p.IsVip ? ": GOES DOWN" : kept ? ": KEPT ON 1 HP" : ": DIES"));
    /// The fire on it is enough: nobody has to spend a shot.
    public static bool BurnsOut(Unit u) => u.Hp <= Unit.BurnDamage && u.HasStatus(StatusKind.Burning) && !Bosses.Is(u);
    static (int lo, int hi) BlastTakes(Unit p, bool frag, int barrels)
    {
        int Sum(int thrown, int barrel)
        {
            int hp = p.Hp; bool holds = Bosses.Holds(p), shut = false;
            void Hit(int d)
            {
                if (shut) return;
                d = Combat.HardenedReduce(p, d, crit: false, telegraph: false);
                if (p.Team == Team.Player && p.MaxHp >= 2 && hp >= p.MaxHp) d = Math.Min(d, p.MaxHp - 1);
                if (holds && hp - d <= Bosses.Mark(p)) { d = hp - Bosses.Mark(p); holds = false; shut = p.Stands && MidWard > 0; }      // it holds once: the next blow goes on, unless a ward comes with it
                hp -= d;
            }
            if (frag) Hit(thrown);
            for (int i = 0; i < barrels; i++) Hit(barrel);
            return p.Hp - hp;
        }
        return (Sum(3, BarrelDmg), Sum(5, BarrelDmg + 2));
    }

    static string FragWord(Unit p) => BlastWord(p, true, 0);

    /// Everybody on the picture whom a blast on this tile reaches, own soldiers too, and the hostiles who only look as if it did.
    /// `hit`: the word for one body, for how many barrels go off beside it, and whether the blast itself takes it.
    IEnumerable<(Unit who, string say)> BlastMarks(int x, int y, Func<Unit, bool, int, string> hit, bool cooks = true)
    {
        var off = cooks ? BarrelsSetOff(x, y) : new();
        foreach (var p in Players.Concat(Enemies))
        {
            if (!p.Alive || p.CarriedBy != null || p == Vip && CaptiveLocked || !Vision.Shows(p)) continue;
            int by = off.Count(b => Grid.Near(p.X, p.Y, b.x, b.y, BarrelRadius)); bool caught = Grid.Near(p.X, p.Y, x, y, GrenadeAnim.Radius);
            if (caught || by > 0) yield return (p, Warded(p) ? "WARDED" : hit(p, caught, by));
            else if (p.Team == Team.Enemy && Math.Max(Math.Abs(Atlas.Dx(x, p.X)), Math.Abs(p.Y - y)) <= GrenadeAnim.Radius)
                yield return (p, Grid.FloorAt(p.X) != Grid.FloorAt(x) ? "OTHER FLOOR: MISSED" : Grid.HeightAt(p.X, p.Y) > Grid.HeightAt(x, y) ? "TOO HIGH: MISSED" : "TOO LOW: MISSED");
        }
    }

    /// A throw is the turn's attack: said while it is in hand, to whoever would have had a shot left after it.
    public string ThrowCost() => Selected is { ActionsLeft: > 1 } u && (Armed("grenade") || Armed("item") && IsAttack(u.Item)) ? "THE THROW IS THIS TURN'S ATTACK: NO SHOT AFTER IT, OVERWATCH STILL WORKS" : null;
    /// What a second press of its key would do, for the button of the verb in hand. Null: it has to be pointed at something.
    public static string AgainLabel(TargetVerb v) => v?.At == Aimed.Self ? "CONFIRM?" : v?.Id == "watch" ? "ALL ROUND?" : v?.Id == "patch" ? "CONFIRM?" : null;

    /// Who hears it, while that is still a choice: nobody has fired this turn, or the squad is not seen yet.
    string LoudNote() => SquadConcealed ? " LOUD: it gives the squad away." : PatrolsLive && _loudSaid != _turnCount && (_loud.turn != _turnCount || _loud.quiet) ? " LOUD: patrols near it come to look." : "";
    string FragHint()
    {
        int off = TgtOk ? BarrelsSetOff(TgtX, TgtY).Count : 0; string cover = BreaksWord();
        return HitsNobody() ? "FRAG: NOBODY YOU CAN SEE IS HIT THERE." + cover + LoudNote()
            : off > 0 ? $"FRAG: sets off {(off == 1 ? "the barrel" : off + " barrels")} too." + cover + LoudNote()
            : LoudNote() is { Length: > 0 } loud ? (cover.Length > 0 ? "FRAG: hits yours too." : "FRAG: hits everyone in the square, yours too.") + cover + loud
            : cover.Length > 0 ? "FRAG: hits everyone in the square." + cover
            : "FRAG: click a tile inside the ring. Hits everyone in the square, one level up or down.";
    }
    bool HitsNobody() => TgtOk && Selected is { } u && Arming?.Marks is { } m && !m(this, u, TgtX, TgtY).Any(p => !p.say.EndsWith("MISSED"));

    static TargetVerb[] BaseVerbs() => new TargetVerb[]
    {
        new()
        {
            Id = "watch", Slot = "overwatch", At = Aimed.Lane, Ink = () => Pal.VipGold,
            Can = (g, u) => g.WatchFree(u),
            Ok = (g, u, x, y) => (x, y) != (u.X, u.Y),
            Do = (g, u, x, y) => g.IssueFocusWatch(u, Atlas.Dx(u.X, x), y - u.Y),
            Again = (g, u) => g.DoOverwatch(),
            Hint = (g, u) => $"OVERWATCH: [2] again to watch all round, or click a tile to watch that way (+{Combat.FocusOwAim} aim)",
        },
        new()
        {
            Id = "grenade", Slot = "grenade", At = Aimed.Tile, Ink = () => Pal.Accent, Range = GrenadeRange, Arc = true,
            Can = (g, u) => g.CanThrowFrag(u),
            Ok = (g, u, x, y) => InReach(u, x, y, GrenadeRange) && g.Grid.ThrowOpen(u.X, u.Y, x, y),
            Do = (g, u, x, y) => g.IssueGrenade(x, y),
            Radius = (g, u) => GrenadeAnim.Radius,
            Marks = (g, u, x, y) => g.BlastMarks(x, y, BlastWord),
            Tiles = (g, u, x, y) => g.BarrelsSetOff(x, y),
            Breaks = (g, u, x, y) => g.FragBreaks(x, y),
            Hint = (g, u) => g.FragHint(),
        },
        new()
        {
            Id = "item", Slot = "item", At = Aimed.Tile, Ink = () => Pal.Friend, Range = ItemRange, Arc = true,
            Can = (g, u) => g.CanUseItem(u),
            Ok = (g, u, x, y) => InReach(u, x, y, ItemRange) && g.ItemTargetOk(u, x, y) && g.Grid.ThrowOpen(u.X, u.Y, x, y),
            Do = (g, u, x, y) => g.IssueItem(x, y),
            Radius = (g, u) => u.Item == ItemKind.Barricade ? 0 : SmokeAnim.Radius,
            Marks = (g, u, x, y) => IsAttack(u.Item) ? g.BlastMarks(x, y, (p, caught, by) => u.Item == ItemKind.Flash ? "DAZED" : by == 0 ? "BURNS" : BlastWord(p, false, by), u.Item == ItemKind.Incendiary) : Array.Empty<(Unit, string)>(),
            Hint = (g, u) => IsAttack(u.Item) && g.HitsNobody() ? $"{u.ItemName}: NOBODY YOU CAN SEE IS HIT THERE." : $"{u.ItemName}: click a tile inside the ring",
        },
        new()
        {
            Id = "mark", Slot = "ability", At = Aimed.Foe, Ink = () => Pal.Good, Line = true,
            Can = (g, u) => u.Ability == AbilityKind.Mark && g.CanAbility(u),
            Ok = (g, u, x, y) => g.MarkTargetOk(u, g.SeenUnitAt(x, y)),
            Do = (g, u, x, y) => g.IssueMark(u, g.SeenUnitAt(x, y)),
            Hint = (g, u) => "MARK: click a foe in sight" + (g.SquadConcealed ? ". It gives the squad away and wakes the group" : ""),
        },
        new()
        {
            // the only ability that spends itself on somebody and cannot be taken back: it asks whom, as every order that has a target does
            Id = "patch", Slot = "ability", At = Aimed.Ally, Ink = () => Pal.Good, Line = true,
            Can = (g, u) => u.Ability == AbilityKind.Heal && g.CanAbility(u),
            Ok = (g, u, x, y) => g.PatientAt(u, x, y) != null,
            Do = (g, u, x, y) => { if (g.CanAbility(u)) g.DoAbility(g.PatientAt(u, x, y)); },
            Again = (g, u) => { if (g.CanAbility(u)) g.DoAbility(); },
            Marks = (g, u, x, y) => g.PatientAt(u, x, y) is { } p ? new[] { (p, p.Downed ? "GETS UP" : $"+{g.PatchGives(u, p)} HP") } : Array.Empty<(Unit, string)>(),
            Hint = (g, u) => $"PATCH: [5] again for {(g.MostWoundedAdjacentAlly(u) is not { } p ? "the worst hurt" : p == u ? "yourself" : p.Name)}, or click who is to get it.",
        },
        new()
        {
            Id = "grapple", Slot = "ability", At = Aimed.Foe, Ink = () => Pal.Friend,
            Can = (g, u) => u.Ability == AbilityKind.Grapple && g.CanAbility(u),
            Ok = (g, u, x, y) => g.GrappleTargetOk(u, g.SeenUnitAt(x, y)),
            Do = (g, u, x, y) => g.IssueGrapple(u, g.SeenUnitAt(x, y)),
            Push = (g, u, t) => g.GrappleDir(u, t),
            Hint = (g, u) => "GRAPPLE: click a foe. Beside you: shoved away. Two tiles off: hauled in.",
        },
        new()
        {
            Id = "pin", Slot = "ability", At = Aimed.Foe, Ink = () => Pal.Foe, Line = true,
            Can = (g, u) => u.Ability == AbilityKind.Pin && g.CanAbility(u),
            Ok = (g, u, x, y) => g.PinTargetOk(u, g.SeenUnitAt(x, y)),
            Do = (g, u, x, y) => g.IssuePin(u, g.SeenUnitAt(x, y)),
            Radius = (g, u) => 1 + Upgrades.Sum(u, Stat.PinRadius),
            Hint = (g, u) => "SUPPRESSING FIRE: click a foe in sight. Ends the turn.",
        },
        new()
        {
            Id = "vault", Slot = "vault", At = Aimed.Ground, Ink = () => Pal.Good,
            Can = (g, u) => g.CanVault(u),
            Ok = (g, u, x, y) => g.VaultTargetOk(u, x, y),
            Do = (g, u, x, y) => g.IssueVault(x, y),
            Radius = (g, u) => 0,
            Hint = (g, u) => "VAULT: pick the tile beyond the cover",
        },
    };
}
