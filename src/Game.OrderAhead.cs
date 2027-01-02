using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// AN ORDER GIVEN WHILE SOMETHING PLAYS IS KEPT. A click or a key used to be lost whenever one of ours was walking or a round was flying, which is
/// after every single order. The last one is kept now: a mark on the tile says so, what is playing runs at the fastest speed to its end, and then it
/// is carried out as if it had been given then. It is dropped when there is news first: somebody was hurt, a hostile came into view or woke, a card or
/// a march came up, the turn is over. It is an order for the soldier in hand: if somebody else is in hand by then, only what asks for a soldier counts.
/// And the second half of a double click is no order. Rules, odds and dice know nothing of it: no bot ever presses a key.
public partial class Game
{
    /// SIGHTLINE_FEEL97=0: orders given meanwhile are lost, nobody waits less for hostiles out of sight, SPACE hurries nothing.
    public static bool Swift = true;
    public const float HurrySpeed = 3f;                     // the fastest ANIM SPEED there is
    const double DoubleClick = 0.35;

    sealed class Ahead { public KeyboardKey? Key; public Vector2 At; public (int x, int y)? Tile; public Unit Who, On; public string Button; public int News; public HashSet<(Unit, bool)> Foes; }
    Ahead _ahead;
    (double at, Vector2 mouse) _orderBegan; bool _wasFree = true;
    double _hurried = -9;                                   // when SPACE last hurried the hostiles: a last tap of it is no order to walk

    public bool OrderKept => _ahead != null;
    /// SPACE, or the mouse button held on the plate that says so, while the hostiles act.
    public bool Hurrying => Swift && !AutoPlay && Phase == Phase.EnemyTurn && !Frozen && (Inp.IsKeyDown(KeyboardKey.Space) || Inp.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(Hud.Mouse(), Hud.EndTurnRect));

    static readonly KeyboardKey[] KeptKeys = { KeyboardKey.Enter, KeyboardKey.Tab, KeyboardKey.One, KeyboardKey.Two, KeyboardKey.Three, KeyboardKey.Four, KeyboardKey.Five, KeyboardKey.Six, KeyboardKey.Seven,
        KeyboardKey.Eight, KeyboardKey.Nine, KeyboardKey.H, KeyboardKey.E, KeyboardKey.J, KeyboardKey.R, KeyboardKey.I };
    static bool AsksForSomebody(KeyboardKey k) => k is KeyboardKey.Tab or KeyboardKey.Enter or KeyboardKey.I;

    static string ButtonAt(Vector2 m) { var bar = Surface.PointerIn(Surface.Slot.ActionBar, m); foreach (var b in Hud.ActionButtons) if (Raylib.CheckCollisionPointRec(bar, b.Rect)) return b.Id; return null; }
    int NewsSig() => Players.Aggregate(_turnCount * 31 + (CalloutText == null ? 0 : 7), (h, p) => h * 31 + p.Hp * 4 + (p.Alive ? 1 : 0) + (p.Downed ? 2 : 0));
    HashSet<(Unit, bool)> FoesKnown() => Enemies.Where(e => e.Alive && Vision.Shows(e)).Select(e => (e, e.Active)).ToHashSet();
    bool TakesAhead => Swift && !AutoPlay && Phase == Phase.PlayerTurn && Ending == null && !Frozen && !Walking && BriefLines == null && !_cardPress;

    /// Every frame, before the freeze of a blow can swallow it.
    void NoteOrder()
    {
        if (Hurrying) _hurried = Inp.GetTime();
        if (!TakesAhead) { _ahead = null; _wasFree = true; return; }
        bool free = _anims.Count == 0 && HitStop <= 0f;
        if (!free && _wasFree) _orderBegan = (Inp.GetTime(), Hud.Mouse());
        _wasFree = free;
        if (free) return;
        if (Inp.IsKeyPressed(KeyboardKey.Escape) || Inp.IsMouseButtonPressed(MouseButton.Right)) { _ahead = null; return; }
        var a = new Ahead { Who = Selected, At = Hud.Mouse() };
        foreach (var k in KeptKeys) if (Inp.IsKeyPressed(k)) a.Key = k;
        if (a.Key is { } key && !AsksForSomebody(key) && !(Selected?.CanAct ?? false)) return;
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
                a.Tile = (x, y);
            }
            if (a.Tile is { } t)
            {
                a.On = SeenUnitAt(t.x, t.y) is { Team: Team.Enemy } foe ? foe : null;
                if (SeenUnitAt(t.x, t.y) is not { Team: Team.Player, Alive: true, Downed: false } && !(Selected?.CanAct ?? false)) return;
                Fx.ReticleSnap(Util.TileCenter(t.x, t.y), Pal.Friend, 30f, 15f, 0.9f, 0.3f);
            }
        }
        (a.News, a.Foes) = (NewsSig(), FoesKnown()); _ahead = a; Audio.Play("select");
    }

    /// The picture is free: what was kept is carried out. True: this frame has had its order.
    bool CarryOut()
    {
        if (_ahead is not { } a) return false;
        _ahead = null;
        if (a.News != NewsSig() || !FoesKnown().IsSubsetOf(a.Foes)) return false;
        bool other = Selected != a.Who;
        if (a.Key is { } k)
        {
            if (other && (!AsksForSomebody(k) || k == KeyboardKey.Tab)) return false;      // the next one is in hand already: that is what TAB asked for
            Inp.Late = (k, null);
        }
        else if (a.Tile is { } t)
        {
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
