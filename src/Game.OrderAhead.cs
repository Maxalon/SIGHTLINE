using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// AN ORDER GIVEN WHILE SOMETHING PLAYS IS KEPT. A click or a key used to be lost whenever one of ours was walking or a round was flying, which is
/// after every single order. The last one is kept now: a mark on the tile says so, what is playing runs at the fastest speed to its end, and then it
/// is carried out as if it had been given then. Two that belong together are both kept: the next soldier and what they are to do, [2] twice, [4] and the square. It is dropped, with a word, when there is news first: somebody was hurt, a hostile came into view or woke, a card or
/// a march came up, the turn is over. It is an order for the soldier in hand: if somebody else is in hand by then, only what asks for a soldier counts.
/// And the second half of a double click is no order. Rules, odds and dice know nothing of it: no bot ever presses a key.
public partial class Game
{
    /// SIGHTLINE_FEEL97=0: orders given meanwhile are lost, nobody waits less for hostiles out of sight, SPACE hurries nothing.
    public static bool Swift = true;
    public const float HurrySpeed = 3f;                     // the fastest ANIM SPEED there is
    const double DoubleClick = 0.35;

    /// SIGHTLINE_AHEADCHAIN=0: only the very last order is kept. Of the next soldier's card and a click for them, of [2] [2], of [4] and the square to throw at,
    /// the first half was lost and the second carried out alone: the throw became a walk. And what was dropped was dropped without a word, a mere choice of a soldier too.
    public static bool AheadChain = true;
    sealed class Ahead
    {
        public KeyboardKey? Key; public Vector2 At; public (int x, int y)? Tile, Ground; public Unit Who, On, Pick; public string Button; public int Turn; public List<int> Hurt; public HashSet<(Unit, bool)> Foes;
        /// Asks for a soldier and for nothing else: no news makes that wrong, and what comes after it is for them.
        public bool Choice; public bool Anybody;
        /// The second half of an order that the first one puts in hand: [2] again, or the square for a throw.
        public bool Second;
        public bool Arms => Key is >= KeyboardKey.One and <= KeyboardKey.Nine || Button != null;
    }
    readonly List<Ahead> _ahead = new();
    (double at, Vector2 mouse) _orderBegan; bool _wasFree = true;
    double _hurried = -9;                                   // when SPACE last hurried the hostiles: a last tap of it is no order to walk

    public bool OrderKept => _ahead.Count > 0;
    /// SPACE, or the mouse button held on the plate that says so, while the hostiles act.
    public bool Hurrying => Swift && !AutoPlay && Phase == Phase.EnemyTurn && !Frozen && (Inp.IsKeyDown(KeyboardKey.Space) || Inp.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(Hud.Mouse(), Hud.EndTurnRect));

    static readonly KeyboardKey[] KeptKeys = { KeyboardKey.Enter, KeyboardKey.Tab, KeyboardKey.One, KeyboardKey.Two, KeyboardKey.Three, KeyboardKey.Four, KeyboardKey.Five, KeyboardKey.Six, KeyboardKey.Seven,
        KeyboardKey.Eight, KeyboardKey.Nine, KeyboardKey.H, KeyboardKey.E, KeyboardKey.J, KeyboardKey.R, KeyboardKey.I };
    static bool AsksForSomebody(KeyboardKey k) => k is KeyboardKey.Tab or KeyboardKey.Enter or KeyboardKey.I;

    static string ButtonAt(Vector2 m) { var bar = Surface.PointerIn(Surface.Slot.ActionBar, m); foreach (var b in Hud.ActionButtons) if (Raylib.CheckCollisionPointRec(bar, b.Rect)) return b.Id; return null; }
    List<int> HurtSig() => Players.Select(p => p.Hp * 4 + (p.Alive ? 1 : 0) + (p.Downed ? 2 : 0)).ToList();
    /// What has happened since that makes the order one to think about again. Null: nothing.
    string NewsSince(Ahead a) => a.Turn != _turnCount * 2 + (CalloutText == null ? 0 : 1) ? "" : !a.Hurt.SequenceEqual(HurtSig()) ? "ORDER NOT CARRIED OUT: SOMEBODY WAS HURT"
        : FoesKnown() is var now && now.IsSubsetOf(a.Foes) ? null : now.Any(f => !a.Foes.Any(was => was.Item1 == f.Item1)) ? "ORDER NOT CARRIED OUT: HOSTILE SEEN" : "ORDER NOT CARRIED OUT: A HOSTILE WOKE";
    HashSet<(Unit, bool)> FoesKnown() => Enemies.Where(e => e.Alive && Vision.Shows(e)).Select(e => (e, e.Active)).ToHashSet();
    bool TakesAhead => Swift && !AutoPlay && Phase == Phase.PlayerTurn && Ending == null && !Frozen && !Walking && BriefLines == null && !_cardPress;

    /// Every frame, before the freeze of a blow can swallow it.
    void NoteOrder()
    {
        if (Hurrying) _hurried = Inp.GetTime();
        if (!TakesAhead) { _ahead.Clear(); _wasFree = true; return; }
        bool free = _anims.Count == 0 && HitStop <= 0f;
        if (!free && _wasFree) _orderBegan = (Inp.GetTime(), Hud.Mouse());
        _wasFree = free;
        if (free) return;
        if (Inp.IsKeyPressed(KeyboardKey.Escape) || Inp.IsMouseButtonPressed(MouseButton.Right)) { _ahead.Clear(); return; }
        var last = AheadChain ? _ahead.LastOrDefault() : null; var asked = AheadChain ? _ahead.LastOrDefault(q => q.Choice) : null;
        var hand = asked?.Pick ?? Selected; bool able = asked is { Anybody: true } || (hand?.CanAct ?? false);      // whom the order is for: the one who was asked for meanwhile
        var a = new Ahead { Who = hand, Anybody = asked is { Anybody: true }, At = Hud.Mouse() };
        foreach (var k in KeptKeys) if (Inp.IsKeyPressed(k)) a.Key = k;
        if (a.Key is { } key && !AsksForSomebody(key) && !able) return;
        if (a.Key == null)
        {
            bool cursor = KbCursor && Inp.IsKeyPressed(KeyboardKey.Space) && CalloutText == null && Inp.GetTime() - _hurried > 0.6;
            if (!cursor && !Inp.IsMouseButtonPressed(MouseButton.Left)) return;
            if (Inp.GetTime() - _orderBegan.at < DoubleClick && (cursor || Vector2.Distance(a.At, _orderBegan.mouse) < 24f)) return;
            a.Button = cursor ? null : ButtonAt(a.At);
            if (cursor) a.Tile = (CurX, CurY);
            else if (!OnButton(a.At))
            {
                // the picture may slide before it is carried out, so the tile is what counts; flags, arrows and cards are asked for again
                if (!PointsAtBoard(a.At) || FlagPointed(a.At) != null || Hud.Panels.Concat(Hud.Cards).Any(p => Raylib.CheckCollisionPointRec(a.At, p)) || !PickTile(a.At, out int x, out int y)) return;
                a.Tile = (x, y); if (View3D.PickTile(Grid, a.At, Cam3D, out int gx, out int gy)) a.Ground = (gx, gy);
            }
            if (a.Tile is { } t)
            {
                a.On = SeenUnitAt(t.x, t.y) is { Team: Team.Enemy } foe ? foe : null;
                if (SeenUnitAt(t.x, t.y) is not { Team: Team.Player, Alive: true, Downed: false } && !able) return;
                Fx.ReticleSnap(Util.TileCenter(t.x, t.y), Pal.Friend, 30f, 15f, 0.9f, 0.3f);
            }
        }
        (a.Turn, a.Hurt, a.Foes) = (_turnCount * 2 + (CalloutText == null ? 0 : 1), HurtSig(), FoesKnown()); Audio.Play("select");
        if (!AheadChain) { _ahead.Clear(); _ahead.Add(a); return; }
        if (!SquadPicked)
        {
            var mate = a.Tile is { } at ? SeenUnitAt(at.x, at.y) : a.Key == null && a.Button == null && Hud.RosterChips.Find(c => Raylib.CheckCollisionPointRec(a.At, c.rect)) is { unit: not null } chip ? chip.unit : null;
            if (mate is { Team: Team.Player, CanAct: true } && !(last is { Arms: true } && a.Tile != null)) (a.Pick, a.Choice) = (mate, true);      // a mate's tile after [4] is the square of the throw
            if (a.Key is KeyboardKey.Tab or KeyboardKey.I) a.Choice = a.Anybody = true;
        }
        a.Second = last is { Arms: true } && (a.Tile != null && last.Key != KeyboardKey.Three && last.Button != "hunker" || a.Key != null && a.Key == last.Key || a.Button != null && a.Button == last.Button);
        if (a.Choice) _ahead.Clear(); else if (!a.Second) _ahead.RemoveAll(q => !q.Choice); else if (last.Second) return;
        _ahead.Add(a);
    }

    /// The rest of what was kept is not for now. Said, or the click is taken for lost.
    bool DropAhead(string why) { bool lost = _ahead.Any(q => !q.Choice); _ahead.Clear(); if (AheadChain && lost && !string.IsNullOrEmpty(why)) SayNo(why); return false; }

    /// The picture is free: what was kept is carried out. True: this frame has had its order.
    bool CarryOut()
    {
        if (_ahead.Count == 0) return false;
        var a = _ahead[0]; _ahead.RemoveAt(0);
        if (NewsSince(a) is { } news && !(AheadChain && a.Choice && _turnCount == a.Turn / 2)) { _ahead.Insert(0, a); return DropAhead(news); }
        if (a.Pick is { } pick)
        {
            if (!pick.CanAct) return DropAhead($"{pick.Name} CANNOT ACT NOW");
            if (pick != Selected) { _autoCamManual = false; SelectUnit(pick); }
            return true;
        }
        if (a.Second && !_firstTook) return DropAhead(null);      // the first half was refused, and it has said so
        var before = Took(); try { return CarryOut(a); } finally { _firstTook = Targeting || Took() != before || Selected is { } u && Asks(HunkerAsk(u)); }
    }
    /// The first half of an order had an effect: something is in hand, was spent, or asks for a second press.
    bool _firstTook;
    (Unit, int, int, int, bool) Took() => (Selected, Selected?.ActionsLeft ?? 0, Selected?.AbilityCd ?? 0, Selected?.VerbCd ?? 0, Selected?.OneShot ?? false);
    bool CarryOut(Ahead a)
    {
        bool other = Selected != a.Who && !(a.Anybody && !a.Choice);
        if (a.Key is { } k)
        {
            if (other && (!AsksForSomebody(k) || k == KeyboardKey.Tab)) return false;      // the next one is in hand already: that is what TAB asked for
            Inp.Late = (k, null);
        }
        else if (a.Tile is { } t)
        {
            if (a.Second && Arming is { At: Aimed.Ground } && a.Ground is { } ground) (t, a.On) = (ground, SeenUnitAt(ground.x, ground.y) is { Team: Team.Enemy } there0 ? there0 : null);      // thrown at the ground that was pointed at, not at whoever's marker stands before it
            if (other && SeenUnitAt(t.x, t.y) is not { Team: Team.Player }) return false;
            var there = SeenUnitAt(t.x, t.y) is { Team: Team.Enemy } foe ? foe : null;
            if (there != a.On) { if (a.On != null && MeantFor(t.x, t.y) is { } why) SayNo(why); return false; }       // it was meant for a hostile that is gone, or for ground where one stands now
            if (there != null) Hud.ClickedToFire(a.At);
            (HoverX, HoverY, HoverValid) = (t.x, t.y, true); PressBoard(t.x, t.y); return true;
        }
        else
        {
            if (ButtonAt(a.At) != a.Button) return false;       // the bar has other buttons now
            if (other && !Hud.RosterChips.Any(c => Raylib.CheckCollisionPointRec(a.At, c.rect)) && !Raylib.CheckCollisionPointRec(a.At, Hud.EndTurnRect) && !Raylib.CheckCollisionPointRec(a.At, Hud.SquadChip)) return false;
            Inp.Late = (null, a.At);
        }
        try { HandlePlayerInput(); } finally { Inp.Late = null; }
        return true;
    }

    /// A hostile that walks where nobody is looking: it takes its steps in its turn, and no time.
    public bool WalksUnseen(Unit u, int tx, int ty) => Swift && !AutoPlay && u.Team == Team.Enemy && !Vision.Shows(u) && Vision.At(tx, ty) != Vision.Visible;
}
