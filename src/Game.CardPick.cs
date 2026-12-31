using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// A doctrine lasts the whole run and cannot be taken back (promotions can, until TAKE ALL: src/Game.Promotions.cs). The first click on such a card picks it, the second takes it: a double
/// click does both. A card that has only just come up takes no click at all, or the second half of a double click on the last one would answer it.
public partial class Game
{
    /// SIGHTLINE_CARDCONFIRM=0: one click takes it, at once.
    public static bool CardConfirm = true;
    const double CardSettles = 0.4;
    (object, object, object) _cardsUp; double _cardsSince;

    /// The left click of this frame on one of these cards, or null. `what` is the offer: another one starts from nothing picked.
    Vector2? CardClick((object, object, object) what)
    {
        if (!_cardsUp.Equals(what)) { _cardsUp = what; _cardsSince = Inp.GetTime(); Hud.PickedCard = default; }
        return Inp.IsMouseButtonPressed(MouseButton.Left) && (!CardConfirm || Inp.GetTime() >= _cardsSince + CardSettles) ? Inp.GetMousePosition() : null;
    }

    /// The same, or one of the keys 1, 2 and 3 for the card `at` that place: a point on it, so that a key is what a click there is, slips included.
    /// Enter is a second press on the card that is picked, and nothing while none is.
    Vector2? CardPress((object, object, object) what, System.Func<int, Rectangle?> at)
    {
        var click = CardClick(what); if (click != null || CardConfirm && Inp.GetTime() < _cardsSince + CardSettles) return click;
        int slot = Inp.IsKeyPressed(KeyboardKey.One) ? 0 : Inp.IsKeyPressed(KeyboardKey.Two) ? 1 : Inp.IsKeyPressed(KeyboardKey.Three) ? 2 : -1;
        if (slot < 0 && Hud.PickedCard.Width > 0 && Inp.IsKeyPressed(KeyboardKey.Enter)) { var p = Hud.PickedCard; return new Vector2(p.X + p.Width / 2, p.Y + p.Height / 2); }
        return slot >= 0 && at(slot) is { } r ? new Vector2(r.X + r.Width / 2, r.Y + r.Height / 2) : null;
    }

    static string _asked; static double _askedAt;
    /// What a slip would cost and nothing gives back asks for a second press on the same thing: a sector of the map, an unlock, a new campaign over a saved
    /// one, Enter out of a shop with something left to buy. The button itself says so while `Asks`; four seconds later it has forgotten.
    public static bool Asks(string what) => _asked == what && Inp.GetTime() - _askedAt is >= 0 and < 4;
    void AskNow(string what) => (_asked, _askedAt) = (what, Inp.GetTime());
    bool Sure(string what)
    {
        if (AutoPlay || !CardConfirm || Asks(what)) { _asked = null; return true; }
        AskNow(what); Audio.Play("select"); return false;
    }

    /// True: this click takes the card.
    static bool Takes(Rectangle card, Vector2 m)
    {
        if (!Raylib.CheckCollisionPointRec(m, card)) return false;
        if (!CardConfirm || card.Equals(Hud.PickedCard)) { Hud.PickedCard = default; return true; }
        Hud.PickedCard = card; Audio.Play("select"); return false;
    }
}

public static partial class Hud
{
    public static Rectangle PickedCard;      // clicked once
    const string TakeIt = "CLICK AGAIN TO TAKE IT", TakeItKey = "ENTER TAKES IT, OR";
}
